using System;
using System.Linq;
using System.Collections.Generic;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private readonly Dictionary<string, EmployeePurchasePlan> _purchaseDrafts = new Dictionary<string, EmployeePurchasePlan>();

        private Window _managementWindow;
        private GameSession _managementSession;
        private int _managementTab;
        private bool _managementCompanyShown;
        private Window CompanyWorkspaceWindow => _managementTab == 2 ? _managementWindow : null;
        private readonly HashSet<string> _managementExpandedShops = new HashSet<string>();
        private const string UnassignedRoster = "__unassigned";
        private static readonly Color[] EmployeeShopAccents =
        {
            new Color32(166, 115, 54, 255), new Color32(66, 122, 111, 255),
            new Color32(94, 112, 151, 255), new Color32(132, 96, 132, 255),
            new Color32(106, 126, 73, 255), new Color32(150, 94, 78, 255)
        };

        public void OpenEmployeesPanel() => OpenManagementPanel(true);

        public void OpenStoreManagement()
        {
            if (_managementWindow == null || _managementWindow.Closed)
            {
                _managementShops.CompanyId = null;
                _managementShops.Select(null);
            }
            OpenManagementPanel(false);
        }

        private void OpenManagementPanel(bool employees) => OpenManagementPanel(employees ? 1 : 0);

        private void OpenManagementPanel(int tab)
        {
            BindManagementSession();
            ShowManagementTab(tab);
        }

        private void BindManagementSession()
        {
            if (_managementSession == S) return;
            _managementSession = S;
            _managementExpandedShops.Clear();
            ResetCompanyWorkspace();
            var personal = S.Employees.Where(row => S.CompanyOfEmployee(row.Person.Id) == null).ToArray();
            var focused = personal.FirstOrDefault(row => row.Person.Id == _employeeFocus) ?? personal.FirstOrDefault();
            _employeeFocus = focused?.Person.Id;
            if (focused != null) _managementExpandedShops.Add(EmployeeShopKey(focused.Shop));
            var here = S.ShopAt(S.CurrentPlace);
            if (here != null) _managementExpandedShops.Add(EmployeeShopKey(here));
            foreach (var row in personal)
                if (S.MyShops.Count <= 2 || S.EmployeeNeedsAttention(row))
                    _managementExpandedShops.Add(EmployeeShopKey(row.Shop));
        }

        private void ShowManagementTab(int tab)
        {
            bool changed = _managementTab != tab;
            if (changed && _managementTab == 2)
            {
                CloseDepartmentPopover();
                FinishCompanyMotion();
                _companyWindowContent = null;
            }
            _managementTab = tab;
            if (_managementWindow != null && !_managementWindow.Closed)
            {
                _managementWindow.Root.SetAsLastSibling();
                if (_windows.Count > 0 && _windows[_windows.Count - 1] != _managementWindow)
                {
                    _windows.Remove(_managementWindow);
                    _windows.Add(_managementWindow);
                }
                _managementWindow.ResetScrollOnRebuild |= changed;
                _managementWindow.Rebuild();
                return;
            }
            _managementCompanyShown = false;
            _managementWindow = OpenWindow("经营", 1510, 960, BuildManagementPanel, scrollContent: false, onClosed: () =>
            {
                _managementWindow = null;
                _governanceStockOrigin = null;
                _companyWindowContent = null;
                CloseDepartmentPopover();
                FinishCompanyMotion();
            });
            _managementWindow.Root.name = "Workspace_management";
        }

        private void BuildManagementPanel(Window w)
        {
            var tabs = Ui.Row(w.Content, 42, 8);
            tabs.name = "ManagementTabs";
            var labels = new[] { "店", "员工", "公司" };
            var names = new[] { "ManagementShops", "ManagementEmployees", "ManagementCompanies" };
            var tabButtons = new Button[labels.Length];
            for (int i = 0; i < tabButtons.Length; i++)
            {
                int tab = i;
                var button = Ui.Tab(tabs, GameText.Translate(labels[i]), () => OpenManagementPanel(tab), _managementTab == tab);
                WithArt(button, i == 0 ? UiIcon.Shop : i == 1 ? UiIcon.Employees : UiIcon.Brand);
                button.name = names[i];
                Ui.DisableButtonScaleFeedback(button);
                tabButtons[i] = button;
            }
            var shopTools = Ui.Size(Ui.Row(tabs, 42, 8), 0, -1, 1);
            BuildShopManagementTools(shopTools);
            var body = Ui.Rect(w.Content, "ManagementPage");
            Ui.VList(body, 8, 0);
            Ui.Size(body).GetComponent<LayoutElement>().flexibleHeight = 1;
            var language = MenuLocalization.Current;
            w.RebuildContent = () =>
            {
                if (language != MenuLocalization.Current)
                {
                    language = MenuLocalization.Current;
                    for (int i = 0; i < tabButtons.Length; i++)
                    {
                        var caption = tabButtons[i].GetComponentInChildren<Text>();
                        caption.font = Ui.Font;
                        caption.text = GameText.Translate(labels[i]);
                    }
                    Ui.Clear(shopTools);
                    BuildShopManagementTools(shopTools);
                }
                RefreshManagementPage(w, body, shopTools, tabButtons);
            };
            w.RebuildContent();
        }

        private void RefreshManagementPage(Window w, RectTransform body, RectTransform shopTools, Button[] tabs)
        {
            var scrolled = w.ResetScrollOnRebuild ? null : Ui.SaveScroll(body);
            w.ResetScrollOnRebuild = false;
            for (int i = 0; i < tabs.Length; i++) Ui.SetButtonFill(tabs[i], Ui.TabFill(i == _managementTab));
            shopTools.gameObject.SetActive(_managementTab == 0);
            Ui.Clear(body);
            if (_managementTab == 0) BuildManagedShops(body, w, _managementShops);
            else if (_managementTab == 1) BuildEmployeesContent(w, body);
            else
            {
                bool firstOpen = !_managementCompanyShown;
                _managementCompanyShown = true;
                BuildCompanyOperationsWorkspace(w, body, firstOpen);
            }
            Ui.RestoreScroll(w.Content, body, scrolled);
            if (UiFx.RecentTab && !w.Closed) UiFx.Stagger(body, 8, .018f, .14f);
        }

        private void BuildEmployeesContent(Window w, Transform parent)
        {
            var rows = S.Employees.Where(row => S.CompanyOfEmployee(row.Person.Id) == null).ToArray();
            foreach(var row in rows) S.EmployeeWellbeingOf(row.Person.Id);
            var overview = Ui.FlatPanel(parent, "EmployeeOverview", Ui.FlatWell).rectTransform;
            Ui.VList(overview, 6, 8);
            var top=Ui.Row(overview,56,8);
            Ui.Size(Ui.Artwork(top, UiIcon.Employees), 56, 56);
            Ui.Size(Ui.Label(top,GameText.Format("个人员工 {0} 人 · 基础日薪 ¥{1:N0}", rows.Length, rows.Sum(x=>x.Person.DailyWageYuan)),22,color:Ui.TextColor),0,56,1).fontStyle=FontStyle.Bold;
            Ui.Tab(top,GameText.Translate("全部"),()=>{_employeeAttentionOnly=false;w.Rebuild();},!_employeeAttentionOnly);
            Ui.Tab(top,GameText.Format("需处理 {0}", rows.Count(S.EmployeeNeedsAttention)),()=>{_employeeAttentionOnly=true;w.Rebuild();},_employeeAttentionOnly);
            Ui.FitButtonWidth(Ui.Button(top,GameText.Translate("在本店招人"),()=>{w.Close();if(S.IsOwnedVenue(S.CurrentPlace))OpenVenueManagement(S.CurrentPlace);else{OpenDock();SelectTab(ShopTab.Staff);}},16,Ui.ButtonSecondary,S.InPlayerShop),34);
            if(rows.Length==0){Para(parent,GameText.Translate("暂无个人经营员工。公司员工在「公司 → 人事管理」查看。"),18);return;}
            var visible=rows.Where(r=>!_employeeAttentionOnly||S.EmployeeNeedsAttention(r)).ToArray();
            if(!visible.Any(r=>r.Person.Id==_employeeFocus))_employeeFocus=visible.FirstOrDefault()?.Person.Id;
            var split=Ui.Row(parent,-1,12);Ui.Size(split).GetComponent<LayoutElement>().flexibleHeight=1;
            var left=Ui.Panel(split,"EmployeeRoster",Ui.PanelBg2).rectTransform;Ui.VList(left,5,8);Ui.Size(left,0,-1,.8f);
            var tools = Ui.Row(left, 32, 6);
            Ui.FitButtonWidth(Ui.Button(tools, GameText.Translate("全部收起"), () =>
            {
                _managementExpandedShops.Clear();
                w.RequestRebuild();
            }, 15), 32);
            Ui.FitButtonWidth(Ui.Button(tools, GameText.Translate("全部展开"), () =>
            {
                foreach (var row in rows) _managementExpandedShops.Add(EmployeeShopKey(row.Shop));
                w.RequestRebuild();
            }, 15), 32);
            var list=PhoneFlexibleScroll(left,"EmployeeRosterList");
            list.GetComponent<VerticalLayoutGroup>().spacing = 4;
            foreach(var group in visible.GroupBy(row=>row.Shop))
            {
                var shop = group.Key;
                string key = EmployeeShopKey(shop);
                bool open = _managementExpandedShops.Contains(key);
                var accent = EmployeeShopAccent(shop);
                BuildEmployeeShopHeader(list, shop, rows.Count(row => row.Shop == shop),
                    group.Count(S.EmployeeNeedsAttention), accent, open, w);
                if (!open) continue;
                var members = Ui.Rect(list, "EmployeeShopMembers");
                Ui.VList(members, 1, 0).padding = new RectOffset(16, 0, 0, 2);
                EmployeeRosterRule(members, "ShopAccent", accent, 5, 2);
                foreach (var row in group) BuildEmployeeRosterRow(members, row, w);
            }
            Ui.Size(Ui.Button(left,GameText.Translate("查看车辆与占用"),OpenFleetPanel,15,Ui.ButtonSecondary),-1,34);
            var right=Ui.Panel(split,"EmployeeDetailPanel",Ui.PanelBg2).rectTransform;Ui.VList(right,5,10);Ui.Size(right,0,-1,1.2f);
            var detail=PhoneFlexibleScroll(right,"EmployeeDetailContent");
            var current=visible.FirstOrDefault(row=>row.Person.Id==_employeeFocus)??visible.FirstOrDefault();
            if(current==null){Line(detail,GameText.Translate("当前没有需处理的员工"),18,Ui.Dim);return;}
            _employeeFocus=current.Person.Id;
            var title=Ui.Row(detail,60,10);PortraitThumb(title,S.PersonIdOf(current.Person),56,()=>OpenPersonDialogue(S.PersonIdOf(current.Person)));
            var text=Ui.Rect(title,"Identity");Ui.VList(text,2,0);Ui.Size(text,0,-1,1);
            var identity = Ui.Row(text, 30, 8);
            var name = Ui.Label(identity, GameText.Translate(current.Person.Name), 21, color: Ui.Accent);
            name.fontStyle = FontStyle.Bold;
            Ui.Size(name, Mathf.Min(152, name.preferredWidth + 4), 30);
            name.verticalOverflow = VerticalWrapMode.Truncate;
            EmployeeRosterChip(identity, GameText.Translate(EmployeeRoleLabel(current.Role, current.Shop)), Ui.FlatBand, 130);
            if (current.Shop != null)
                EmployeeRosterChip(identity, S.ShopTitle(current.Shop, GameText.Render),
                    Color.Lerp(Ui.PanelBg, EmployeeShopAccent(current.Shop), .23f), 230);
            Line(text,GameText.Dialogue(S.EmployeeStatus(current)),15,Ui.Dim);
            BuildEmployeeDetails(detail,current,w);
        }

        private static string EmployeeShopKey(OwnedShop shop) => shop?.Place.Id ?? UnassignedRoster;

        private static Color EmployeeShopAccent(OwnedShop shop)
        {
            if (shop == null) return Ui.Dim;
            uint hash = 2166136261;
            foreach (char ch in shop.Place.Id) hash = unchecked((hash ^ ch) * 16777619);
            return EmployeeShopAccents[hash % EmployeeShopAccents.Length];
        }

        private static void EmployeeRosterRule(Transform parent, string name, Color color, int left, int width)
        {
            var rule = Ui.Rect(parent, name);
            var image = rule.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            rule.Anchor(0, 0, 0, 1, left, 2, -left - width, 2);
            rule.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        }

        private static void EmployeeRosterChip(Transform parent, string caption, Color tint, float maxWidth)
        {
            var chip = Ui.FlatPanel(parent, "RosterChip", tint, Ui.FlatCardEdge);
            chip.raycastTarget = false;
            var label = Ui.Label(chip.transform, caption, 15, TextAnchor.MiddleCenter, Ui.Dim);
            label.rectTransform.Fill(1);
            label.verticalOverflow = VerticalWrapMode.Truncate;
            Ui.Size(chip, Mathf.Min(maxWidth, Mathf.Ceil(label.preferredWidth) + 16), 22);
        }

        private void BuildEmployeeShopHeader(Transform parent, OwnedShop shop, int employees, int attention,
            Color accent, bool open, Window w)
        {
            var row = Ui.Row(parent, 40, 5);
            var fill = Color.Lerp(Ui.PanelBg, accent, .18f);
            var header = Ui.Size(Ui.Button(row, "", () =>
            {
                string key = EmployeeShopKey(shop);
                if (!_managementExpandedShops.Add(key)) _managementExpandedShops.Remove(key);
                w.RequestRebuild();
            }, 17, fill), 0, 40, 1);
            header.name = "EmployeeShop_" + EmployeeShopKey(shop);
            EmployeeRosterRule(header.transform, "ShopAccent", accent, 2, 4);
            var content = Ui.Row(header.transform, 40, 5).Anchor(0, 0, 1, 1, 10, 0, 8);
            Ui.Size(Ui.Label(content, open ? "▾" : "▸", 19, TextAnchor.MiddleCenter), 18);
            if (shop != null)
            {
                var icon = Ui.Size(Ui.Artwork(content, UiIcon.Shop), 24, 24);
                icon.raycastTarget = false;
            }
            string title = shop == null ? GameText.Translate("待安排") : S.ShopTitle(shop, GameText.Render);
            var label = Ui.Size(Ui.Label(content, title, 18), 0, 40, 1);
            label.fontStyle = FontStyle.Bold;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.Tip(title);
            EmployeeRosterChip(content, shop == null ? GameText.Format("{0} 人", employees) :
                GameText.Format("{0}/{1} 人", S.StaffCommitted(shop), GameSession.StaffLimit(shop.Place.Size)), Ui.PanelBg, 102);
            if (attention > 0)
            {
                var badge = Ui.Size(Ui.FlatPanel(content, "AttentionCount", Ui.Warn, Ui.Warn), 24, 22);
                badge.raycastTarget = false;
                Ui.Label(badge.transform, attention.ToString(), 15, TextAnchor.MiddleCenter, Color.white).rectTransform.Fill();
            }
            if (shop?.Assembler != null)
                Ui.Size(Ui.Button(row, GameText.Format("装机 {0}", GameText.Translate(shop.AutoBuild ? "开" : "关")), () =>
                {
                    S.ToggleAutoBuildAt(shop);
                    w.RequestRebuild();
                }, 15, Ui.SelectedButton(shop.AutoBuild)), 82, 32);
        }

        private void BuildEmployeeRosterRow(Transform parent, EmployeeAssignment row, Window w)
        {
            var employee = row.Person;
            bool selected = _employeeFocus == employee.Id;
            Action select = () => { _employeeFocus = employee.Id; _employeeToolId = null; w.RequestRebuild(); };
            var button = Ui.Size(Ui.Button(parent, "", select, 18, Ui.SelectedButton(selected)), -1, 62);
            button.name = "EmployeeDetails_" + employee.Id;
            if (selected) EmployeeRosterRule(button.transform, "SelectedAccent", Ui.Accent, 2, 3);
            var content = Ui.Row(button.transform, 62, 8).Anchor(0, 0, 1, 1, 8, 4, 10, 4);
            PortraitThumb(content, S.PersonIdOf(employee), 42, select);
            var text = Ui.Size(Ui.Rect(content, "RosterIdentity"), 0, -1, 1);
            Ui.VList(text, 0, 0);
            var identity = Ui.Row(text, 24, 5);
            if (S.EmployeeNeedsAttention(row))
            {
                var dot = Ui.Size(Ui.FlatPanel(identity, "NeedsAttention", Ui.Warn, Ui.Warn), 8, 8);
                dot.raycastTarget = false;
            }
            var name = Ui.Label(identity, GameText.Translate(employee.Name), 18);
            name.fontStyle = FontStyle.Bold;
            name.verticalOverflow = VerticalWrapMode.Truncate;
            Ui.Size(name, Mathf.Min(150, name.preferredWidth + 4), 24);
            EmployeeRosterChip(identity, GameText.Translate(EmployeeRoleLabel(row.Role, row.Shop)), Ui.FlatBand, 132);
            BuildEmployeeMorale(text, employee, w, compact: true);
        }

        private void RevealEmployeeRosterRow(string id)
        {
            var list = _managementWindow?.Root.GetComponentsInChildren<ScrollRect>()
                .FirstOrDefault(scroll => scroll.name == "EmployeeRosterList");
            if (list == null) return;
            var item = list.content.GetComponentsInChildren<RectTransform>()
                .FirstOrDefault(rect => rect.name == "EmployeeDetails_" + id);
            if (item == null) return;
            Canvas.ForceUpdateCanvases();
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(list.viewport, item);
            float overflow = list.content.rect.height - list.viewport.rect.height;
            if (overflow <= 0) return;
            float delta = bounds.min.y < list.viewport.rect.yMin ? list.viewport.rect.yMin - bounds.min.y
                : bounds.max.y > list.viewport.rect.yMax ? list.viewport.rect.yMax - bounds.max.y : 0;
            list.StopMovement();
            list.verticalNormalizedPosition = Mathf.Clamp01(list.verticalNormalizedPosition - delta / overflow);
        }

        private void BuildEmployeeCard(Transform parent, EmployeeAssignment row, Window w, HashSet<string> expandedEmployees)
        {
            var e = row.Person;
            bool expanded = expandedEmployees.Contains(e.Id);
            var card = Ui.Panel(parent, "EmployeeCard_" + e.Id, Ui.PanelBg2).rectTransform;
            Ui.VList(card, 4, 8);
            var header = Ui.Row(card, 54, 10);
            void ToggleDetails()
            {
                if (!expandedEmployees.Add(e.Id)) expandedEmployees.Remove(e.Id);
                w.Rebuild();
            }
            PortraitThumb(header, S.PersonIdOf(e), 52, ToggleDetails);
            var summary = Ui.Size(Ui.Rect(header, "EmployeeSummary"), -1, -1, 1);
            Ui.VList(summary, 0, 0);
            string role = GameText.Translate(EmployeeRoleLabel(row.Role, row.Shop));
            Ui.Size(Ui.Label(summary, $"<b>{GameText.Translate(e.Name)} · {role}</b>", 19, TextAnchor.MiddleLeft, Ui.Accent), -1, 26);
            var (duties, _, _) = EmployeeRolePreview(e, row.Role, row.Shop);
            string status = row.Role == EmployeeRole.Unassigned ? duties : $"{duties} · {S.EmployeeStatus(row, GameText.Render)}";
            Ui.Size(Ui.Label(summary, GameText.Format("{0} · 日薪 {1}", status, e.DailyWage), 16, TextAnchor.MiddleLeft, Ui.Dim), -1, 24);
            Ui.Size(Ui.Button(header, GameText.Translate(expanded ? "收起详情" : "展开详情"), ToggleDetails, 16,
                Ui.SelectedButton(expanded)), 130, 34).name = "EmployeeDetails_" + e.Id;
            if (expanded) BuildEmployeeDetails(card, row, w);
        }

        private void BuildEmployeeDetails(RectTransform card, EmployeeAssignment row, Window w)
        {
            var e = row.Person;
            if (row.Shop != null) Line(card, GameText.Format("工作地点 · {0}", S.ShopTitle(row.Shop, GameText.Render)), 16);
            if (row.Role != EmployeeRole.Cashier)
                BuildWorkAttributeRow(card, (e.Intelligence, GameSession.EmployeeCharm(e), e.Dexterity, e.Stamina));
            var (_, effect, _) = EmployeeRolePreview(e, row.Role, row.Shop);
            Para(card, GameText.Format("效果 · {0}", effect), 17, Ui.Accent);
            Para(card, S.EmployeePaySummary(e, GameText.Render), 15, Ui.Dim);
            BuildEmployeeWellbeingDetails(card,row,w);
            var destination = S.ShopAt(e.TransferShopId);
            if (destination != null)
                Line(card, GameText.Format("明天调往 {0} · {1}", S.ShopTitle(destination, GameText.Render), GameText.Translate(EmployeeRoleLabel(S.PlannedEmployeeRole(row), destination))), 17, Ui.Good);
            var actions = Ui.Row(card, 44, 8);
            WithArt(Ui.Size(Ui.Button(actions, GameText.Translate("安排工作"), () => OpenEmployeeWork(e.Id, w), 16, Ui.ButtonBg), 0,42,1),UiIcon.Employees);
            WithArt(Ui.Size(Ui.Button(actions, GameText.Translate("交谈"), () => OpenPersonDialogue(S.PersonIdOf(e)), 16, Ui.ButtonBg),0,42,1),UiIcon.Contacts);
            Ui.Size(Ui.Button(actions, GameText.Translate("辞退…"), () => ConfirmAction(GameText.Translate("辞退员工"), GameText.Format("辞退{0}，结清工资和加班费，同时取消未生效安排。正在进货时需先等人和货回店。", GameText.Translate(e.Name)), GameText.Translate("确认辞退"), () => { S.DismissEmployee(e.Id); w.RequestRebuild(); }, danger: true), 16, Ui.ButtonDanger),0,36,1);
            if(destination!=null)Ui.Size(Ui.Button(card,GameText.Translate("取消明日安排"),()=>{S.CancelEmployeeTransfer(e.Id);w.RequestRebuild();},15,Ui.ButtonSecondary),-1,32);
            if(row.Role==EmployeeRole.Buyer)Ui.Size(Ui.Button(card,GameText.Translate("安排进货"),()=>OpenEmployeePurchase(e.Id,w),16,Ui.ButtonSecondary),-1,34);
            if (row.Role != EmployeeRole.Buyer) return;
            Line(card, e.PurchasePlan.Daily ? GameText.Format("采购频率：{0} · {1}", GameText.Translate(e.PurchasePlan.FrequencyText), S.EmployeePurchaseNextText(e.Id, GameText.Render)) : GameText.Translate("定期采购：未启用或已暂停"), 15, Ui.Dim);
            if (!string.IsNullOrEmpty(e.LastPurchaseNote)) Para(card, e.LastPurchaseNote, 15, Ui.Dim);
        }

        private static RectTransform BuildWorkAttributeRow(Transform parent, (int Intelligence, int Charm, int Dexterity, int Stamina) ratings)
        {
            var attributes = Ui.Row(parent, 54, 6);
            WorkAttribute(attributes, "智力", ratings.Intelligence);
            WorkAttribute(attributes, "魅力", ratings.Charm);
            WorkAttribute(attributes, "动手能力", ratings.Dexterity);
            WorkAttribute(attributes, "体能", ratings.Stamina);
            return attributes;
        }

        private static void WorkAttribute(Transform parent, string label, int score)
        {
            var card = Ui.Size(Ui.FlatPanel(parent, label, Ui.FlatBand), 0, -1, 1);
            Ui.Label(card.transform, GameText.Translate(label), 15, TextAnchor.MiddleCenter, Ui.Dim)
                .rectTransform.Anchor(0, .53f, 1, 1, 8, 0, 8, 4);
            var value = Ui.Label(card.transform, score.ToString(), 22, TextAnchor.MiddleCenter);
            value.fontStyle = FontStyle.Bold;
            value.rectTransform.Anchor(0, 0, 1, .53f, 8, 6, 8);
        }

        public void OpenEmployeeWork(string employeeId, Window parent = null)
        {
            var row = S.FindEmployee(employeeId);
            if (row == null) return;
            EmployeeRole role = row.Role;
            string destination = (row.Shop ?? S.CurrentShop)?.Place.Id;
            int destinationRows = Mathf.Clamp((S.MyShops.Count + 1) / 2, 1, 4);
            RectTransform footer = null;
            OpenWindow(GameText.Format("安排工作 · {0}", GameText.Translate(row.Person.Name)), 1040, EmployeeWorkDialogHeight + (destinationRows - 1) * 52, w =>
            {
                var work = w.Content;
                BuildEmployeeWorkHeader(work, row.Person, role);
                var shop = S.ShopAt(destination);
                Line(work, GameText.Translate("选择岗位"), 20);
                BuildEmployeeRoleChoices(work, role, choice => { role = choice; w.Rebuild(); },
                    venue: S.IsDedicatedVenue(shop?.Place));
                BuildEmployeeRolePreview(work, row.Person, role, shop);
                BuildEmployeeDestinationChoices(work, role, destination, target => { destination = target; w.Rebuild(); });
                bool tomorrow = role != EmployeeRole.Unassigned && row.Shop != null && row.Shop.Place.Id != destination;
                string blocker = S.EmployeeAssignmentBlocker(employeeId, destination, role);
                string status = blocker != null ? GameText.Translate(blocker) : role == EmployeeRole.Unassigned ? GameText.Translate("待安排期间照常发薪。")
                    : tomorrow ? GameText.Format("今天仍在{0}做{1}，明天到新店做{2}。", S.ShopTitle(row.Shop, GameText.Render), GameText.Translate(GameSession.RoleName(row.Role)), GameText.Translate(GameSession.RoleName(role)))
                    : GameText.Translate("确认后今天生效。");
                var actions = EmployeeWorkFooter(w, ref footer, "AssignmentFooter", status, blocker == null ? Ui.Dim : Ui.Warn);
                var occupant = S.EmployeeInPosition(destination, role);
                if (blocker!=null&&occupant != null && occupant.Person.Id != employeeId && S.EmployeeAssignmentBlocker(employeeId, destination, role, true) == null)
                    Ui.Size(Ui.Button(actions, GameText.Translate("替换安排…"), () => ConfirmAction("替换工作安排",
                        GameText.Format("{0}将改为待安排，工资照发。{1}将于{2}到岗。", GameText.Translate(occupant.Person.Name), GameText.Translate(row.Person.Name), GameText.Translate(tomorrow ? "明天" : "今天")), GameText.Translate("确认替换"), () =>
                        {
                            if (S.ReplaceEmployeeWork(employeeId, destination, role)) { w.Close(); parent?.Rebuild(); RebuildDock(); }
                        }), 18, Ui.ButtonSecondary), 160, 48);
                string label = role == EmployeeRole.Unassigned ? GameText.Translate("确认设为待安排")
                    : GameText.Format(tomorrow ? "确认明天到新店做{0}" : "确认今天起做{0}", GameText.Translate(GameSession.RoleName(role)));
                Ui.Size(Ui.Button(actions, label, () =>
                {
                    if (S.ArrangeEmployeeWork(employeeId, destination, role)) { w.Close(); parent?.Rebuild(); RebuildDock(); }
                }, 19, Ui.ButtonHot, blocker == null), 0, 48, 1);
            });
        }

        public void OpenFleetPanel()
        {
            OpenWindow("车辆与占用", 940, 730, w =>
            {
                Para(w.Content,GameText.Translate("通勤车辆与入库车辆可供员工临时使用；管理具体车辆请到赛场旁的车库建筑按 F。"),16,Ui.Dim);
                Ui.Size(Ui.Button(w.Content,GameText.Translate("湖区四大赛车场"),OpenRacingDestinations,18),-1,40);
                Para(w.Content, GameText.Translate("每台车同时只能给一个人用。员工外出进货占用车辆，返店后释放；老板选中的出行车辆也占一台。"), 18);
                foreach (var v in Vehicles.All.Where(x => x.Purchasable))
                {
                    var card = Ui.FlatPanel(w.Content, "FleetVehicle").rectTransform;
                    Ui.VList(card, 4, 6);
                    MotorIdentity(card, MotorCatalog.Legacy(v.Kind)?.Id,
                        GameText.Format("<b>{0}</b> · 载货 {1:0} 千克", GameText.Translate(v.Name), v.CargoCapacity * 2), GameText.Translate(S.VehicleUsage(v.Kind)));
                }
                Ui.Size(Ui.Button(w.Content, GameText.Translate("去车行买车"), () =>
                {
                    CloseModalWindows();
                    _ctrl.GoToPlace(S.City.FirstOfKind(PlaceKind.Dealer));
                }, 19, Ui.ButtonHot), -1, 52);
            }, fitContent: true);
        }

        public void OpenEmployeePurchase(string employeeId, Window parent = null, int? importedOrderId = null)
        {
            var worker = S.FindEmployee(employeeId);
            if (worker == null || worker.Role != EmployeeRole.Buyer) return;
            bool guided = worker.Shop == S.CurrentShop && S.OpeningStaffStep == OpeningStaffLesson.Purchase;
            var catalog = S.EmployeePurchaseCatalog();
            var offersByDestination = catalog.ToLookup(o => S.PurchaseDestination(o.Source));
            var draft = _purchaseDrafts.TryGetValue(employeeId, out var savedDraft) ? savedDraft.Copy() : worker.Person.PurchasePlan.Copy();
            S.PrepareEmployeePurchaseDraft(draft, catalog);
            if (guided) draft.InventoryThreshold = false;
            _purchaseDrafts[employeeId] = draft;
            string browseSource = draft.BrowseSourceSelected ? S.EmployeePurchaseBrowseSource(draft, catalog) : null;
            if (!draft.BrowseSourceSelected || (draft.BrowseSourceId != null && browseSource == null))
            {
                string defaultSource = S.ShopSupplyMarketId(worker.Shop.RetailKind);
                if (defaultSource != null && offersByDestination.Contains(S.City.GetPlace(defaultSource)))
                    browseSource = defaultSource;
            }
            string category = PurchaseFacets.All, search = "";
            // 筛选维度选择保留在窗口外，重建界面时不会丢掉。
            var facets = new Dictionary<string, string>();
            void BrowseSource(string sourceId)
            {
                if (!S.RememberEmployeePurchaseSource(employeeId, sourceId)) return;
                browseSource = draft.BrowseSourceId = sourceId;
                draft.BrowseSourceSelected = true;
            }
            var starter = importedOrderId.HasValue ? null : S.StarterShelfOffer(employeeId, catalog);
            // A new buyer has no existing plan to clear. Preview the shelf suggestion, then confirm once.
            bool useShelf = starter != null && draft.Items.Length == 0 &&
                (savedDraft == null || draft.InventoryThreshold || !worker.Person.PurchasePlan.Daily);
            if (useShelf) draft.InventoryThreshold = true;
            // 首次安排采购时，米按近期需求预填，配菜从起订量开始。确认保存前不改变员工计划。
            bool kitchen = worker.Shop.RetailKind == "restaurant" && importedOrderId == null && savedDraft == null
                && draft.Items.Length == 0 && !draft.InventoryThreshold && !worker.Person.PurchasePlan.Daily;
            if (kitchen)
            {
                var basics = catalog.Where(x => x.Source.Id == browseSource && x.Id is "produce:rice" or "produce:egg" or "produce:veg" or "produce:pork")
                    .GroupBy(x => x.Id).Select(g => g.First()).ToArray();
                if (basics.Length == 4)
                {
                    draft.FollowMenu = true;
                    draft.Items = basics.Select(x => x.Line(x.Id == "produce:rice"
                        ? Math.Max(S.PurchaseMinimum(x), Math.Min(S.PurchaseLimit(x), S.SuggestedRiceBags(worker.Shop)))
                        : S.PurchaseMinimum(x))).ToArray();
                }
            }
            if (draft.FollowMenu && !importedOrderId.HasValue && draft.Items.Length > 0 &&
                draft.Items.All(x => x.PartId is "produce:rice" or "produce:veg" or "produce:egg" or "produce:pork"))
                category = "米与生鲜";
            bool selectedOnly = importedOrderId.HasValue;
            var selected = draft.Items.ToDictionary(GameSession.PurchaseKey, x => x.Copy());
            var order = draft.Items.Select(GameSession.PurchaseKey).ToList();
            void Sync()
            {
                order.RemoveAll(key => !selected.ContainsKey(key));
                foreach (string key in selected.Keys) if (!order.Contains(key)) order.Add(key);
                draft.Items = order.Where(key => selected[key].Count > 0).Select(key => selected[key].Copy()).ToArray();
            }
            Sync();
            OpenWindow(GameText.Format("定期采购清单 · {0} · {1}", GameText.Translate(worker.Person.Name), S.ShopTitle(worker.Shop, GameText.Render)), 1560, 880, w =>
            {
                var activeSource = browseSource == null ? null : S.City.GetPlace(browseSource);
                var sourceOffers = (activeSource == null ? catalog : offersByDestination[activeSource]).Where(offer =>
                    !GameSession.IsFarmFishWholesale(offer.Source, offer.Id) || selected.ContainsKey(offer.Key)
                    || S.CityRetailGoodsAvailable(offer.Source, Gifts.Get(offer.Id))).ToArray();
                var categories = new[] { PurchaseFacets.All }.Concat(sourceOffers.Select(o => o.Category)).Distinct().ToArray();
                if (!categories.Contains(category)) category = PurchaseFacets.All;
                var savedPlan = worker.Person.PurchasePlan;
                bool threshold = draft.InventoryThreshold;
                bool shelfPlan = useShelf && threshold && starter != null && draft.Items.Length == 0;
                bool needsTarget = threshold && !shelfPlan && !S.HasEmployeeRestockTarget(worker.Shop, employeeId);
                bool emptyPlan = !threshold && draft.Items.Length == 0;
                var previewPlan = draft;
                ProcurementCoverage coverage = null;
                if (shelfPlan)
                {
                    coverage = S.ProcurementCoverageFor(worker.Shop.Place.Id, starter.Kind, starter.Id, employeeId);
                    coverage.Target = GameSession.StarterStockTarget;
                    coverage.Lower = GameSession.StarterStockLower;
                    previewPlan = draft.Copy();
                    previewPlan.InventoryThreshold = false;
                    previewPlan.Items = coverage.Uncovered > 0 ? new[] { starter.Line(coverage.Uncovered) } : Array.Empty<PurchaseLine>();
                }
                var quote = S.EstimateEmployeePurchase(employeeId, previewPlan, catalog);
                bool ownVehicle = draft.Transport == VehicleKind.EBike || draft.Transport == VehicleKind.Tricycle || draft.Transport == VehicleKind.Van;
                bool releaseVehicle = ownVehicle && S.Vehicle == draft.Transport && S.FreeVehicleCount(draft.Transport) == 0;

                var split = Ui.Row(w.Content, 100, 12);
                split.name = "BuyerSplit";
                var splitSize = split.GetComponent<LayoutElement>(); splitSize.flexibleHeight = 1; splitSize.minHeight = 300;
                split.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = true;

                // ---- 左：店家和商品 ----
                var left = Ui.Rect(split, "BuyerCatalog");
                Ui.VList(left, 6, 0);
                Ui.Size(left, 0, -1, 1).GetComponent<LayoutElement>().minWidth = 0;

                // ---- 右：采购了什么 + 怎么跑 ----
                var right = Ui.FlatPanel(split, "BuyerSide", Ui.FlatBand, Ui.Clipboard).rectTransform;
                Ui.VList(right, 6, 12);
                var rightSize = Ui.Size(right, 540, -1, 0).GetComponent<LayoutElement>(); rightSize.minWidth = 540; rightSize.flexibleWidth = 0;

                string intro = importedOrderId.HasValue ? GameText.Format("订单 #{0} 缺件已合并到清单。", importedOrderId.Value) : S.EmployeePurchaseStorageText(employeeId, GameText.Render);
                if (!shelfPlan || importedOrderId.HasValue) Ui.Size(Ui.Label(left, intro, 14, TextAnchor.MiddleLeft, Ui.Accent), -1, 22);
                if (!threshold && draft.Items.Length == 0 && (guided || !savedPlan.Daily && !importedOrderId.HasValue))
                {
                    string example = GameText.Translate(worker.Shop.RetailKind == "restaurant" ? "例如从农贸市场选大米和配菜。" : "选和本店货架品类相同的商品。");
                    Para(left, GameText.Translate("选货源和数量，把商品加入采购清单。") + "\n" + example, 15, guided ? Ui.Accent : Ui.Dim);
                }
                if (starter != null && draft.Items.Length == 0)
                {
                    var bar = Ui.FlatPanel(left, "ShelfSuggestion", Ui.FlatBand, Ui.FlatCardEdge).rectTransform;
                    Ui.VList(bar, 4, 10); Ui.Size(bar, -1, 108);
                    var row = Ui.Row(bar, 42, 8);
                    ItemPortrait(row, starter.Id, 38);
                    string source = worker.Shop.Sim.WeeklyStockCount(starter.Id) > 0 ? "货架上"
                        : worker.Shop.Sim.ActiveCustomers.Any(c => (c.Item?.Id ?? c.GoodsId) == starter.Id) ? "顾客已取" : "最近售罄";
                    var suggestion = Ui.Size(Ui.Label(row, GameText.Format("{0}  {1}   ·   {2} / 件", source, GameText.Translate(starter.Name), starter.Price),
                        17, TextAnchor.MiddleLeft, Ui.Accent), 0, 40, 1);
                    FitText(suggestion, 14, 17);
                    Ui.Size(Ui.Button(row, shelfPlan ? "改为手选" : "按这款自动补", () =>
                    {
                        useShelf = draft.InventoryThreshold = !shelfPlan;
                        w.Rebuild();
                    }, 16, shelfPlan ? Ui.ButtonBg : Ui.ButtonHot), 162, 40).name = "BuyerUseShelf";
                    Ui.Size(Ui.Label(bar, GameText.Format("库存和在途合计 ≤ {0} 件时，补到 {1} 件。", GameSession.StarterStockLower, GameSession.StarterStockTarget), 15, TextAnchor.MiddleLeft, Ui.Dim), -1, 38);
                }
                if (shelfPlan)
                {
                    var example = Ui.FlatPanel(left, "ShelfPreview", Ui.PaperStock, Ui.FlatCardEdge).rectTransform;
                    Ui.VList(example, 10, 22); Ui.Size(example, -1, 286);
                    Line(example, GameText.Format("{0}的补货单", worker.Person.Name), 23, Ui.Accent);
                    Line(example, GameText.Format("可售 {0} 件    ·    在途或已安排 {1} 件    ·    还需补 {2} 件",
                        coverage.FreeStock, coverage.InTransit + coverage.Claimed, coverage.Uncovered), 18);
                    var samples = Ui.Row(example, 108, 12);
                    int after = Math.Max(coverage.Effective, coverage.Target);
                    bool buys = coverage.Effective <= coverage.Lower;
                    for (int i = 0; i < coverage.Target; i++)
                    {
                        bool has = i < coverage.Effective;
                        var sample = Ui.FlatPanel(samples, "ShelfSlot", Ui.FlatBand, Ui.FlatCardEdge).rectTransform;
                        Ui.Size(sample, 0, 108, 1);
                        Ui.VList(sample, 4, 6).childAlignment = TextAnchor.MiddleCenter;
                        var portrait = ItemPortrait(sample, starter.Id, 62);
                        portrait.gameObject.AddComponent<CanvasGroup>().alpha = has ? 1 : buys ? .65f : .18f;
                        var caption = i < coverage.FreeStock ? "有货" : has ? "已安排" : buys ? "这趟补" : "暂不补";
                        Ui.Size(Ui.Label(sample, GameText.Translate(caption), 16, TextAnchor.MiddleCenter, has ? Ui.Good : Ui.Accent), -1, 24);
                    }
                    if (buys) Line(example, GameText.Format("补齐后约有 {0} 件可卖。", after), 17, Ui.Good);
                    Para(left, worker.Shop.RetailKind == "computer"
                        ? "只补这一款。周五会按销量多备周末用量，其他商品可在「经营 → 采购」安排。"
                        : "只补这一款。其他商品可在「经营 → 采购」安排。", 16, Ui.Dim);
                }
                else if (threshold)
                {
                    var note = Ui.FlatPanel(left, "BuyerThresholdNote", Ui.FlatBand, Ui.FlatCardEdge).rectTransform;
                    Ui.VList(note, 8, 16); Ui.Size(note, -1, 170);
                    Ui.Size(Ui.Label(note, "<b>" + GameText.Translate("快用完再补") + "</b>", 20, TextAnchor.MiddleLeft, Ui.Accent), -1, 30);
                    Ui.Size(Ui.Label(note, GameText.Translate("只补清单里的商品。库存到下限后，补到目标数量。"), 16, TextAnchor.UpperLeft, Ui.Dim), -1, 80);
                    Ui.Size(Ui.Button(note, GameText.Translate("去调整补货清单 ›"), () => { w.Close(); OpenCityProcurementFor(worker.Shop); }, 17, Ui.ButtonBg), 200, 38).name = "BuyerOpenRestock";
                }
                else
                {
                    var filters = Ui.Row(left, 38, 6);
                    string sourceName = GameText.Translate(browseSource == null ? "全部货源" : S.City.GetPlace(browseSource).Name);
                    Ui.Size(Ui.Button(filters, sourceName + "  ▼", () => OpenWindow("浏览货源", 740, 660, picker =>
                    {
                        Ui.Size(Ui.Button(picker.Content, GameText.Translate("全部货源"), () => { BrowseSource(null); picker.Close(); w.Rebuild(); }, 18), -1, 42);
                        foreach (var destination in offersByDestination)
                        {
                            var source = destination.Key;
                            Ui.Size(Ui.Button(picker.Content, GameText.Translate(source.Name), () => { BrowseSource(source.Id); picker.Close(); w.Rebuild(); }, 18), -1, 42);
                        }
                    }), 16, Ui.ButtonBg), 255, 36);
                    Ui.Size(Ui.Button(filters, GameText.Translate(category) + " ▼", () => OpenWindow("商品分类", 620, 620, picker =>
                    {
                        foreach (string name in categories)
                        {
                            string choice = name;
                            Ui.Size(Ui.Button(picker.Content, GameText.Translate(choice), () => { category = choice; picker.Close(); w.Rebuild(); }, 17), -1, 38);
                        }
                    }), 16), 175, 36);
                    Ui.Size(Ui.TextInput(filters, search, GameText.Translate("搜索商品"), v => { search = v; w.RequestRebuild(); }), -1, 36, 1);
                    Ui.Size(Ui.Button(filters, GameText.Translate("只看已选") + (selectedOnly ? " ✓" : ""), () => { selectedOnly = !selectedOnly; w.Rebuild(); }, 15), 130, 36);
                    if (category != "米与生鲜") BuildPurchaseSupplyBrief(left, activeSource);
                    var facetOffers = sourceOffers.Where(o => category == PurchaseFacets.All || o.Category == category).ToArray();
                    bool clothingBrief = activeSource?.Id == "clothing_wholesale"
                        || (activeSource == null && worker.Shop.RetailKind == "clothing");
                    // 维度选项只取上一级筛选后仍可见的商品。
                    void FacetBar(string key)
                    {
                        var values = facetOffers.Select(o => o.Facet(key)).Where(v => !string.IsNullOrEmpty(v))
                            .SelectMany(v => v.Split(PurchaseOffer.FacetSeparator)).Distinct().ToArray();
                        if (values.Length == 0 || (values.Length == 1 && facetOffers.All(o => o.Facet(key) != null)))
                        {
                            facets.Remove(key);
                            if (key == PurchaseFacets.Season && clothingBrief)
                                BuildClothingPurchaseBrief(Ui.Row(left, 36, 6));
                            return;
                        }
                        if (!facets.TryGetValue(key, out string picked) || !values.Contains(picked))
                        {
                            facets.Remove(key);
                            picked = PurchaseFacets.All;
                        }
                        var bar = Ui.Row(left, 36, 6);
                        bar.name = "BuyerFacetBar_" + key;
                        string label = PurchaseFacets.Label(key);
                        Ui.Size(Ui.Label(bar, GameText.Translate(label), 15, TextAnchor.MiddleLeft, Ui.Dim), 68);
                        void Select(string choice)
                        {
                            if (choice == PurchaseFacets.All) facets.Remove(key);
                            else facets[key] = choice;
                            w.Rebuild();
                        }
                        var choices = new[] { PurchaseFacets.All }.Concat(values).ToArray();
                        if (values.Length > 5 || values.Any(value => value.Length > 8))
                        {
                            Ui.Size(Ui.Button(bar, GameText.Translate(picked) + " ▼", () => OpenWindow(GameText.Format("筛选 · {0}", GameText.Translate(label)), 620, 580, picker =>
                            {
                                var options = Ui.Scroll(picker.Content, 440);
                                foreach (string choice in choices)
                                    Ui.Size(Ui.Button(options, GameText.Translate(choice), () => { picker.Close(); Select(choice); }, 17,
                                        Ui.SelectedButton(choice == picked)), -1, 40);
                            }), 16), 252, 36);
                        }
                        else
                            foreach (string choice in choices)
                            {
                                var chip = Ui.Button(bar, choice, () => Select(choice), 15,
                                    Ui.SelectedButton(choice == picked));
                                chip.name = "BuyerFacet_" + key + "_" + choice;
                                Ui.Size(chip, Mathf.Max(78, choice.Length * 17 + 30));
                            }
                        if (key == PurchaseFacets.Season && clothingBrief) BuildClothingPurchaseBrief(bar);
                        if (picked != PurchaseFacets.All)
                            facetOffers = facetOffers.Where(o => o.HasFacet(key, picked)).ToArray();
                    }
                    foreach (string key in PurchaseFacets.Order)
                        if (key != PurchaseFacets.Category) FacetBar(key);
                    var filtered = facetOffers.Where(o => (!selectedOnly || selected.TryGetValue(o.Key, out var selectedLine) && selectedLine.Count > 0)
                        && (string.IsNullOrWhiteSpace(search) || o.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                            || o.SupplierName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                            || S.PurchaseDestination(o.Source).Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)).ToArray();
                    if (filtered.Length == 0)
                        Line(left, GameText.Translate("没有符合筛选条件的商品。"), 16, Ui.Dim);
                    var goods = Ui.Scroll(left, autoSize: false);
                    var goodsFrame = (RectTransform)goods.parent.parent;
                    goodsFrame.name = "PurchaseCatalog";
                    var goodsLayout = Ui.Size(goodsFrame, -1, 160).GetComponent<LayoutElement>();
                    goodsLayout.preferredHeight = 280; goodsLayout.flexibleHeight = 1;
                    PurchaseListViewport.Bind(goods, filtered.Length, 74, (index, card) =>
                    {
                        var offer = filtered[index];
                        string offerKey = offer.Key;
                        int count = selected.TryGetValue(offerKey, out var lineItem) ? lineItem.Count : 0;
                        var capacity = S.SupplierAllocationPreview(employeeId, draft, offer);
                        int minimum = S.PurchaseMinimum(offer);
                        bool weeklyFish = GameSession.IsFarmFishWholesale(offer.Source, offer.Id);
                        int fixedMaximum = Math.Min(100, capacity.FixedMaximum);
                        int SelectedCount() => selected.TryGetValue(offerKey, out var item) ? item.Count : 0;
                        void Set(int value, bool maximumSelection = false)
                        {
                            var currentCapacity = S.SupplierAllocationPreview(employeeId, draft, offer);
                            int room = maximumSelection ? currentCapacity.Maximum : currentCapacity.FixedMaximum;
                            value = Math.Min(value, room);
                            if (value > 0 && value < minimum) value = room < minimum || value < SelectedCount() ? 0 : minimum;
                            if (value <= 0) selected.Remove(offerKey);
                            else
                            {
                                var updated = offer.Line(Math.Min(100, value));
                                updated.BuyMaximum = maximumSelection;
                                selected[offerKey] = updated;
                            }
                            Sync(); w.RequestRebuild();
                        }
                        var line = Ui.Row(card, 66, 8);
                        line.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                        if (count > 0) Ui.StylePaperRow(line.gameObject.AddComponent<Image>());
                        string details = GameText.Translate(offer.SupplierName) + (minimum > 1 ? " · " + GameText.Format("起订 {0} 件", minimum) : "");
                        if (offer.Kind == PurchaseGoodsKind.Part)
                            details += " · " + GameText.Format("库存 {0}", worker.Shop.Sim.Stock.CountAll(PartCatalog.Get(offer.Id)));
                        else if (offer.Kind == PurchaseGoodsKind.Gift)
                            details += " · " + GameText.Format("库存 {0}", worker.Shop.RetailKind == "restaurant" ? S.ProcurementCoverageFor(worker.Shop.Place.Id, offer.Kind, offer.Id).FreeStock : worker.Shop.Sim.Stock.GoodsCount(offer.Id));
                        if (weeklyFish) details += " · " + S.WholesaleRemainingText(offer.Source.Id, offer.Id);
                        string availability = weeklyFish ? GameText.Format("周限 {0} 条 · {1}", S.PurchaseLimit(offer), S.WholesaleRemainingText(offer.Source.Id, offer.Id))
                            : GameText.Format("该货源本型号日上限 {0} · 今日实货剩余 {1}", S.PurchaseLimit(offer), S.PurchaseRemaining(offer))
                                + "\n" + GameText.Translate(capacity.Allocation);
                        string productKey = offer.Kind switch
                        {
                            PurchaseGoodsKind.Furniture => "furn:" + offer.Id,
                            PurchaseGoodsKind.Gift => "gift:" + offer.Id,
                            PurchaseGoodsKind.Rice => "rice",
                            PurchaseGoodsKind.Ingredient => "gift:produce:" + offer.Id,
                            _ => offer.Id
                        };
                        string unit = GameText.Translate(weeklyFish ? "/条" : offer.Kind == PurchaseGoodsKind.Rice ? "/袋" : offer.Kind == PurchaseGoodsKind.Ingredient ? "/份" : "/件");
                        string price = GameSession.EmployeePurchasePrice(worker.Person, offer) + unit;
                        CompactProduct(line, offer.Id, GameText.Translate(offer.Name), offer.UnitKg, details, false,
                            inspect: () => OpenProductDetails(productKey, offer.Name, offer.UnitKg, price, null, minimum), hoverText: availability);
                        Ui.Size(Ui.Label(line, price, Ui.BodyTextSize, TextAnchor.MiddleLeft, Ui.Good), 110);
                        PurchaseQuantity(w, line, offerKey, count, 0, fixedMaximum,
                            value => Set((int)value), canAdd: fixedMaximum >= minimum, minimumOrder: minimum, readValue: () => SelectedCount());
                        bool buyMaximum = lineItem?.BuyMaximum == true;
                        string maximumText = GameText.Translate(weeklyFish ? "买满余量" : "按日买满");
                        // The selected button already has an amber fill and underline.
                        var maximum = Ui.Button(line, maximumText, () => Set(100, true),
                            17, Ui.SelectedButton(buyMaximum), capacity.Maximum >= minimum);
                        Ui.UseCaptionWeight(maximum, FontStyle.Normal);
                        Ui.FitButtonWidth(maximum, QuantityControlHeight);
                        var maximumLayout = maximum.GetComponent<LayoutElement>();
                        maximumLayout.minWidth = maximumLayout.preferredWidth;
                        maximum.name = "PurchaseMaximum_" + offerKey;
                        maximum.Tip(GameText.Translate(weeklyFish ? "采购时按本周实际余量购买。" : "按各采购日可用额度买满。滑杆用于设置固定件数。"));
                    });
                }

                // ---- 右侧内容 ----
                var head = Ui.Row(right, 34, 8);
                Ui.Size(Ui.Label(head, GameText.Translate("<b>采购清单</b>"), 20, TextAnchor.MiddleLeft), -1, 32, 1);
                if (!threshold) Ui.Size(Ui.Button(head, GameText.Translate("清空"), () => { selected.Clear(); Sync(); w.Rebuild(); }, 14, Ui.ButtonSecondary), 64, 30);
                bool menuMode = worker.Shop.RetailKind == "restaurant" && !threshold && !importedOrderId.HasValue;
                if (menuMode && draft.FollowMenu)
                    Line(right, S.KitchenPlanHint(worker.Shop), 16, Ui.Accent);
                if (guided && !menuMode) Line(right, GameText.Translate("教学 · 固定清单"), 17, Ui.Accent);
                else if (!shelfPlan)
                {
                    var modes = Ui.Row(right, 36, 6);
                    Ui.Size(Ui.Button(modes, GameText.Translate("每次买固定数量"), () => { useShelf = draft.InventoryThreshold = draft.FollowMenu = false; w.Rebuild(); }, 15, Ui.SelectedButton(!threshold && !draft.FollowMenu)), -1, 34, 1).name = "BuyerModeFixed";
                    if (worker.Shop.RetailKind == "restaurant" && !importedOrderId.HasValue)
                        Ui.Size(Ui.Button(modes, GameText.Translate("按菜单补货"), () => { draft.InventoryThreshold = false; draft.FollowMenu = true; w.Rebuild(); }, 15, Ui.SelectedButton(draft.FollowMenu)), -1, 34, 1).name = "BuyerModeMenu";
                    if (!menuMode || S.HasEmployeeRestockTarget(worker.Shop, employeeId))
                        Ui.Size(Ui.Button(modes, GameText.Translate("快用完再补"), () => { draft.FollowMenu = false; useShelf = starter != null && draft.Items.Length == 0; draft.InventoryThreshold = true; w.Rebuild(); }, 15, Ui.SelectedButton(threshold)), -1, 34, 1).name = "BuyerModeThreshold";
                }

                var chosenList = GoodsList(right, 140);
                var listFrame = (RectTransform)chosenList.parent.parent;
                listFrame.name = "PurchaseSelected";
                var paper = listFrame.GetComponent<Image>();
                paper.color = Ui.PaperStock;
                Ui.ApplyPaper(paper, lifted: true);
                if (threshold)
                {
                    var preview = quote.Preview;
                    if (shelfPlan && previewPlan.Items.Length == 0)
                    {
                        var item = Ui.Row(chosenList, 56, 8);
                        ItemPortrait(item, starter.Id, 46);
                        Ui.Size(Ui.Label(item, GameText.Translate(starter.Name), 17), 0, 52, 1);
                        Ui.Size(Ui.Label(item, GameText.Translate("库存充足"), 16, TextAnchor.MiddleRight, Ui.Good), 115, 52);
                    }
                    else if (preview.Count == 0) Para(chosenList, GameText.Translate(quote.Error ?? "目前没有需要补的货。"), 16, Ui.Dim);
                    foreach (var item in preview)
                    {
                        var row = Ui.Row(chosenList, 50, 6);
                        row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                        ItemPortrait(row, item.ItemId, 42);
                        var label = Ui.Label(row, $"{GameText.Translate(item.Name)} <color=#80551F>{GameText.Format("需补 {0} 件", item.Count)}</color>\n" + Ui.SecondaryText(GameText.Translate(item.SourceName)),
                            Ui.BodyTextSize, TextAnchor.MiddleLeft);
                        label.verticalOverflow = VerticalWrapMode.Truncate;
                        Ui.Size(label, -1, 46, 1); { var le = label.GetComponent<LayoutElement>(); le.minWidth = 0; le.preferredWidth = 0; }
                        Ui.Size(Ui.Label(row, item.Total.ToString(), Ui.BodyTextSize, TextAnchor.MiddleRight, Ui.Good), 100, 46);
                    }
                }
                else
                {
                    var chosen = draft.Items;
                    if (chosen.Length == 0) Para(chosenList, GameText.Translate("还没选商品。在左边商品目录加数量，会集中显示在这里。"), 16, Ui.Dim);
                    var rows = new RectTransform[chosen.Length];
                    var scroll = chosenList.parent.parent.GetComponent<ScrollRect>();
                    Image insertLine = null;
                    if (chosen.Length > 1)
                    {
                        insertLine = Ui.Panel(chosenList, "PurchasePriorityInsertLine", Ui.Good);
                        insertLine.raycastTarget = false;
                        insertLine.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                        insertLine.gameObject.SetActive(false);
                    }
                    for (int i = 0; i < chosen.Length; i++)
                    {
                        var choice = chosen[i];
                        var offer = S.EmployeePurchaseOffer(choice, catalog: catalog);
                        string key = GameSession.PurchaseKey(choice);
                        bool weeklyFish = offer != null && GameSession.IsFarmFishWholesale(offer.Source, offer.Id);
                        string count = choice.BuyMaximum ? GameText.Translate(weeklyFish ? "买满余量" : "按日买满") : "×" + choice.Count;
                        var row = rows[i] = Ui.Row(chosenList, 50, 4);
                        row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                        Ui.Trim(row, "PurchaseRowRule", Ui.FlatCardEdge, 0);
                        if (insertLine != null)
                        {
                            var grip = Ui.Size(Ui.Panel(row, "PurchasePriorityGrip", Color.clear), 27, 36);
                            for (int dot = 0; dot < 6; dot++)
                            {
                                float x = -4 + dot % 2 * 6;
                                float y = -7 + dot / 2 * 6;
                                var mark = Ui.Panel(grip.transform, "GripDot", Ui.Dim);
                                mark.raycastTarget = false;
                                mark.rectTransform.Anchor(.5f, .5f, .5f, .5f, x, y, -x - 2, -y - 2);
                            }
                            grip.Tip("拖动调整采购优先级");
                            grip.gameObject.AddComponent<PurchasePriorityDrag>().Bind(scroll, rows, i, insertLine, slot =>
                            {
                                int from = order.IndexOf(key);
                                int to = slot == chosen.Length ? order.Count : order.IndexOf(GameSession.PurchaseKey(chosen[slot]));
                                if (from < 0 || to < 0) return;
                                if (to > from) to--;
                                if (to == from) return;
                                order.RemoveAt(from);
                                order.Insert(to, key);
                                Sync();
                                w.Rebuild();
                            });
                        }
                        ItemPortrait(row, offer?.Id ?? choice.PartId, 42);
                        var label = Ui.Label(row, $"{GameText.Translate(GameSession.PurchaseItemName(choice))} <color=#80551F>{count}</color>\n"
                            + Ui.SecondaryText(GameText.Translate(offer?.SupplierName ?? (S.City.HasPlace(choice.SourceId) ? S.City.GetPlace(choice.SourceId).Name : choice.SourceId) ?? "自动选货源")), Ui.BodyTextSize, TextAnchor.MiddleLeft);
                        label.verticalOverflow = VerticalWrapMode.Truncate;
                        Ui.Size(label, -1, 46, 1); { var le = label.GetComponent<LayoutElement>(); le.minWidth = 0; le.preferredWidth = 0; }
                        Ui.Size(Ui.Label(row, offer == null ? GameText.Translate("不可用") : (GameSession.EmployeePurchasePrice(worker.Person, offer) * choice.Count).ToString(), Ui.BodyTextSize,
                            TextAnchor.MiddleRight, offer == null ? Ui.Warn : Ui.Good), 100, 46);
                        var remove = Ui.FitButtonWidth(
                            Ui.Button(row, GameText.Translate("移出"), () => { selected.Remove(key); Sync(); w.Rebuild(); }, 17, Ui.ButtonSecondary),
                            QuantityControlHeight);
                        var removeLayout = remove.GetComponent<LayoutElement>();
                        removeLayout.minWidth = removeLayout.preferredWidth;
                    }
                    if (insertLine != null)
                    {
                        insertLine.transform.SetAsLastSibling();
                    }
                }

                string schedule = shelfPlan ? GameText.Translate("补货安排") : savedPlan.Daily ? GameText.Format("当前安排 · {0} · {1}", GameText.Translate(savedPlan.FrequencyText), S.EmployeePurchaseNextText(employeeId, GameText.Render)) : GameText.Translate("尚未启用定期采购");
                if (!shelfPlan && !savedPlan.Daily && draft.Items.Length > 0)
                    schedule = GameText.Translate("保存后最早明天上班时进货。");
                string statusHint = shelfPlan ? "" : guided && draft.Items.Length == 0 ? "\n" + GameText.Translate("先从左侧至少加一种商品")
                    : draft.Schedule != savedPlan.Schedule ? "\n" + GameText.Format("待保存频率 · {0}", GameText.Translate(draft.FrequencyText)) : "";
                var scheduleStatus = Ui.Size(Ui.Label(right, schedule + statusHint, 14, TextAnchor.MiddleLeft, Ui.Dim), -1, 38);
                scheduleStatus.name = "BuyerStatus";
                var frequency = Ui.Row(right, 36, 6);
                Ui.Size(Ui.Label(frequency, GameText.Translate("频率"), 15, TextAnchor.MiddleLeft, Ui.Dim), 44, 34);
                foreach (PurchaseFrequency choice in Enum.GetValues(typeof(PurchaseFrequency)))
                {
                    var picked = choice;
                    string label = GameText.Translate(choice == PurchaseFrequency.Daily ? "每天" : choice == PurchaseFrequency.MondayWednesdayFriday ? "周一三五" : "每周三");
                    var button = Ui.Button(frequency, label, () => { draft.HasWeeklySchedule = true; draft.Frequency = picked; w.Rebuild(); }, 15,
                        Ui.SelectedButton(draft.Schedule == choice));
                    button.name = "PurchaseFrequency_" + choice;
                    Ui.Size(button, -1, 34, 1);
                }
                var transport = Ui.Row(right, 36, 4);
                transport.name = "PurchaseTransport";
                Ui.Size(Ui.Label(transport, GameText.Translate("交通"), 15, TextAnchor.MiddleLeft, Ui.Dim), 44, 34);
                foreach (var kind in new[] { VehicleKind.Walk, VehicleKind.Taxi, VehicleKind.EBike, VehicleKind.Tricycle, VehicleKind.Van })
                {
                    VehicleKind mode = kind;
                    bool hired = mode == VehicleKind.Walk || mode == VehicleKind.Taxi;
                    if ((shelfPlan || kitchen) && !hired && S.VehicleCount(mode) == 0 && draft.Transport != mode) continue;
                    string label = GameText.Translate(mode == VehicleKind.Walk ? "步行" : mode == VehicleKind.Taxi ? "打车" : Vehicles.Get(mode).Name);
                    var button = Ui.Button(transport, label, () => { draft.Transport = mode; w.Rebuild(); }, 14,
                        Ui.SelectedButton(draft.Transport == mode), hired || S.VehicleCount(mode) > 0);
                    button.Tip(hired ? GameText.Translate("步行 / 打车：由货车把货送回店。") : GameText.Format("自有车辆，当前空闲 {0} 台。", S.FreeVehicleCount(mode)));
                    Ui.Size(button, -1, 34, 1);
                }
                if (releaseVehicle)
                    Ui.Size(Ui.Button(right, GameText.Translate("老板改为步行，释放这台车"), () => { S.SetVehicle(VehicleKind.Walk); w.Rebuild(); }, 14), -1, 32);
                if (quote.NeedsMultipleLoads)
                    Line(right, GameText.Translate("超过单趟载重，返店卸货后继续采购。"), 14, Ui.Accent);
                var budget = Ui.Row(right, 40, 6);
                bool stocked = threshold && quote.Total.Cents == 0 && quote.Preview.Count == 0 && (shelfPlan ? previewPlan.Items.Length == 0 : !needsTarget && string.IsNullOrEmpty(quote.Error));
                var budgetLabel = Ui.Size(Ui.Label(budget, stocked ? GameText.Translate("按采购当天的进价结算。") : GameText.Format("货款 {0}（已省 {1:P0}）\n车费 {2} · 运费 {3}", quote.Goods, GameSession.EmployeePurchaseDiscount(worker.Person), quote.Travel, quote.Freight), 14, TextAnchor.MiddleLeft, Ui.Dim), -1, 38, 1);
                budgetLabel.name = "EmployeePurchaseBudget";
                Ui.Size(Ui.Label(budget, stocked ? GameText.Translate("本次不出发") : (threshold ? "本次约 <b>" : draft.FollowMenu ? "整单约 <b>" : "每趟约 <b>") + quote.Total + "</b>", 20, TextAnchor.MiddleRight, Ui.Accent), 215, 38);

                var actions = Ui.Row(right, 50, 8);
                actions.name = "PurchaseActions";
                Ui.Size(Ui.Button(actions, GameText.Translate(shelfPlan ? "启用自动补货" : "保存采购安排"), () =>
                {
                    Sync();
                    if (needsTarget || emptyPlan) return;
                    draft.Daily = draft.InventoryThreshold || draft.Items.Length > 0;
                    var session = S;
                    string failure = null;
                    void CaptureFailure(string reason) => failure = reason;
                    session.Failed += CaptureFailure;
                    bool saved;
                    try { saved = shelfPlan ? session.SaveStarterShelfPlan(employeeId, draft, starter)
                        : session.CompleteEmployeePurchase(employeeId, draft); }
                    finally { session.Failed -= CaptureFailure; }
                    if (!saved)
                    {
                        scheduleStatus.text = GameText.Translate("未保存") + " · " + GameText.Translate(failure ?? "请检查采购清单") + " · " + schedule;
                        scheduleStatus.color = Ui.Warn;
                        return;
                    }
                    _purchaseDrafts.Remove(employeeId);
                    Toast(draft.Daily ? GameText.Format("采购安排已保存 · {0} · {1}", GameText.Translate(draft.FrequencyText), S.EmployeePurchaseNextText(employeeId, GameText.Render)) : GameText.Translate("已清空采购安排，不再自动进货。"));
                    if (guided) { w.Close(); S.RefreshQuestProgress(); RebuildDock(); }
                    else if (parent != null) { w.Close(); parent.Rebuild(); RebuildDock(); }
                    else CloseModalWindows();
                }, 20, Ui.ButtonHot, !needsTarget && !emptyPlan), -1, 48, 1).name = "PurchaseDone";
                if (savedPlan.Daily && !guided)
                    Ui.Size(Ui.Button(actions, GameText.Translate("暂停采购"), () =>
                    {
                        var plan = savedPlan.Copy(); plan.Daily = false;
                        if (S.ConfigureEmployeePurchase(employeeId, plan))
                        {
                            _purchaseDrafts.Remove(employeeId);
                            if (parent != null) { w.Close(); parent.Rebuild(); RebuildDock(); }
                            else CloseModalWindows();
                        }
                    }, 15, Ui.ButtonSecondary), 110, 48);
            }, closable: !guided, scrollContent: false);
        }

    }

    internal sealed class PurchasePriorityDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private ScrollRect _scroll;
        private RectTransform[] _rows;
        private CanvasGroup _source;
        private Image _insertLine;
        private Action<int> _moveToSlot;
        private int _rowIndex, _pointerId, _slot = -1;
        private Vector2 _pointer;
        private Camera _camera;
        private bool _dragging;

        public void Bind(ScrollRect scroll, RectTransform[] rows, int index, Image insertLine, Action<int> moveToSlot)
        {
            _scroll = scroll;
            _rows = rows;
            _rowIndex = index;
            _source = rows[index].gameObject.AddComponent<CanvasGroup>();
            _insertLine = insertLine;
            _moveToSlot = moveToSlot;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || _insertLine.gameObject.activeSelf) return;
            _dragging = true;
            _pointerId = eventData.pointerId;
            _camera = eventData.pressEventCamera;
            _source.alpha = .55f;
            _scroll.StopMovement();
            _insertLine.gameObject.SetActive(true);
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!_dragging || _pointerId != eventData.pointerId) return;
            _pointer = eventData.position;
            UpdateSlot();
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!_dragging || _pointerId != eventData.pointerId) return;
            OnDrag(eventData);
            int slot = _slot;
            ClearDrag();
            if (slot >= 0) _moveToSlot(slot);
        }

        private void Update()
        {
            if (!_dragging || !InsideViewport(out var point)) return;
            var bounds = _scroll.viewport.rect;
            float range = _scroll.content.rect.height - bounds.height;
            if (range <= 0) return;
            float edge = Mathf.Min(36, bounds.height * .25f);
            float speed = Mathf.InverseLerp(bounds.yMax - edge, bounds.yMax, point.y)
                - Mathf.InverseLerp(bounds.yMin + edge, bounds.yMin, point.y);
            if (speed == 0) return;
            _scroll.verticalNormalizedPosition = Mathf.Clamp01(_scroll.verticalNormalizedPosition
                + speed * 440 * Time.unscaledDeltaTime / range);
            UpdateSlot();
        }

        private bool InsideViewport(out Vector2 point) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_scroll.viewport, _pointer, _camera, out point)
            && _scroll.viewport.rect.Contains(point);

        private void UpdateSlot()
        {
            var list = _scroll.content;
            _slot = -1;
            _insertLine.enabled = false;
            if (!InsideViewport(out _) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(list, _pointer, _camera, out var point)) return;

            int slot = 0;
            while (slot < _rows.Length && point.y < _rows[slot].localPosition.y) slot++;
            if (slot == _rowIndex || slot == _rowIndex + 1) return;

            bool atEnd = slot == _rows.Length;
            var row = _rows[atEnd ? slot - 1 : slot];
            float edge = atEnd ? row.rect.yMin - 2 : row.rect.yMax + 2;
            float y = row.localPosition.y + edge - list.rect.yMin;
            _insertLine.rectTransform.Anchor(0, 0, 1, 0, 8, y - 2, 8, -y - 2);
            _insertLine.enabled = true;
            _slot = slot;
        }

        private void OnDisable() => ClearDrag();

        private void ClearDrag()
        {
            if (!_dragging) return;
            _dragging = false;
            _slot = -1;
            if (_source != null) _source.alpha = 1f;
            if (_insertLine != null) _insertLine.gameObject.SetActive(false);
        }
    }

    internal sealed class PurchaseListViewport : MonoBehaviour
    {
        private RectTransform _content, _viewport;
        private Action<int, RectTransform> _build;
        private int _count, _first = -1, _end = -1;
        private float _rowHeight;
        private readonly Dictionary<int, RectTransform> _visibleRows = new Dictionary<int, RectTransform>();
        private readonly List<int> _leavingRows = new List<int>();

        public static void Bind(RectTransform content, int count, float rowHeight, Action<int, RectTransform> build)
        {
            var list = content.gameObject.AddComponent<PurchaseListViewport>();
            list._content = content;
            list._viewport = (RectTransform)content.parent;
            list._count = count;
            list._rowHeight = rowHeight;
            list._build = build;
            // The scrollbar keeps the full range even when only nearby rows exist.
            content.sizeDelta = new Vector2(0, count * rowHeight);
            content.anchoredPosition = Vector2.zero;
            list.Refresh();
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            float height = _viewport.rect.height;
            float offset = Mathf.Clamp(_content.anchoredPosition.y, 0, Mathf.Max(0, _content.rect.height - height));
            // 筛选后列表可能短于窗口。显示位置也要跟着校正，不能只校正行号。
            if (height > 0 && Mathf.Abs(_content.anchoredPosition.y - offset) > .01f)
                _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, offset);
            int first = Mathf.Max(0, Mathf.FloorToInt(offset / _rowHeight) - 1);
            int end = Mathf.Min(_count, Mathf.CeilToInt((offset + height) / _rowHeight) + 1);
            if (_first == first && _end == end) return;
            _first = first;
            _end = end;
            _leavingRows.Clear();
            foreach (var entry in _visibleRows)
                if (entry.Key < first || entry.Key >= end) _leavingRows.Add(entry.Key);
            foreach (int index in _leavingRows)
            {
                var row = _visibleRows[index];
                row.gameObject.SetActive(false);
                Kill.It(row.gameObject);
                _visibleRows.Remove(index);
            }
            for (int index = first; index < end; index++)
            {
                if (_visibleRows.ContainsKey(index)) continue;
                var row = Ui.Rect(_content, "PurchaseRow_" + index)
                    .Anchor(0, 1, 1, 1, 6, -(index + 1) * _rowHeight, 6, index * _rowHeight + 4);
                Ui.VList(row, 4, 0);
                _visibleRows.Add(index, row);
                _build(index, row);
            }
        }
    }
}
