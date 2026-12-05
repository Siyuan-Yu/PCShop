using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private Employee _departmentSelectedEmployee;

        private void CloseDepartmentPopover()
        {
            if (_departmentOverlay != null)
            {
                _departmentOverlay.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_departmentOverlay.gameObject);
            }
            if (_departmentHighlight != null)
            {
                _departmentHighlight.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_departmentHighlight.gameObject);
            }
            _departmentSelectedEmployee = null;
            _departmentHighlight = null;
            _departmentOverlay = _departmentAnchor = null;
        }

        private void OpenDepartmentPopover(Window owner, CompanyGovernance g, CompanyRecord company, CompanyDepartmentState department,
            RectTransform anchor, string selectedId = null)
        {
            bool same = _departmentAnchor == anchor && _departmentOverlay != null;
            var previous = same ? _departmentSelectedEmployee : null;
            CloseDepartmentPopover();
            _departmentAnchor = anchor;
            var canvas = _companyWindowContent.GetComponentInParent<Canvas>();
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Canvas.ForceUpdateCanvases();
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(camera, anchor.TransformPoint(anchor.rect.center));
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_companyWindowContent, screen, camera, out var point);
            _departmentOverlay = Ui.Rect(_companyWindowContent, "DepartmentPopover").Fill();
            _departmentOverlay.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var rect = _companyWindowContent.rect;
            var veil = Ui.Panel(_departmentOverlay, "DepartmentShade", new Color(.15f, .13f, .09f, .22f));
            veil.rectTransform.Fill();
            veil.raycastTarget = false;

            const float width = 746;
            int seatCount = department.OrdinarySeats + 1;
            float height = seatCount <= 4 ? 531 : seatCount <= 8 ? 655 : 777;
            var card = Ui.FlatPanel(_departmentOverlay, "DepartmentCard", Ui.FlatWindow).rectTransform;
            card.anchorMin = card.anchorMax = _companyWindowContent.pivot;
            card.pivot = new Vector2(0, .5f);
            card.sizeDelta = new Vector2(width, height);
            float x = Mathf.Clamp(point.x + 30, rect.xMin + 20, rect.xMax - width - 8);
            float y = Mathf.Clamp(point.y, rect.yMin + height * .5f + 5, rect.yMax - height * .5f - 5);
            card.anchoredPosition = new Vector2(x, y);
            var pointer = Ui.Label(_departmentOverlay, "◀", 23, TextAnchor.MiddleCenter, Ui.Accent);
            pointer.rectTransform.anchorMin = pointer.rectTransform.anchorMax = _companyWindowContent.pivot;
            pointer.rectTransform.anchoredPosition = new Vector2(x - 9, Mathf.Clamp(point.y, y - height * .5f + 21, y + height * .5f - 21));
            pointer.rectTransform.sizeDelta = new Vector2(25, 26);
            pointer.raycastTarget = false;

            var top = Ui.Panel(card, "DepartmentTitle", Ui.Chrome);
            top.rectTransform.Anchor(0, 1, 1, 1, 0, -48, 0, 0);
            Ui.StyleWindow(card.GetComponent<Image>(), top);
            Ui.Label(top.transform, GameText.Translate(GameSession.CompanyDepartmentName(department.Department)), 22, color: Ui.ChromeInk)
                .rectTransform.Anchor(0, 0, 1, 1, 15, 0, 52, 0);
            var close = Ui.Button(top.transform, "×", CloseDepartmentPopover, 22, Ui.Chrome);
            close.GetComponent<RectTransform>().Anchor(1, 0, 1, 1, -48, 4, 7, 4);
            var content = Ui.Rect(card, "DepartmentDetails").Anchor(0, 0, 1, 1, 10, 8, 10, 55);
            Ui.VList(content, 5, 0);

            var reveal = NewUiReveal();
            if (!same)
            {
                reveal?.Pop(card);
                var tint = veil.color;
                if (reveal != null)
                {
                    veil.color = new Color(tint.r, tint.g, tint.b, 0);
                    reveal.Lerp(veil, tint, duration: .15f);
                    reveal.Pop(pointer.transform);
                }
            }
            var posts = company.Posts.Where(p => p.InDepartment(department.Department)).OrderByDescending(p => p.Leader).ToArray();
            var members = posts.Select(post => (post, employee: S.FindEmployee(post.EmployeeId)?.Person))
                .Where(row => row.employee != null).ToArray();
            var selected = members.FirstOrDefault(row => row.employee.Id == selectedId).employee ?? members.FirstOrDefault().employee;
            _departmentSelectedEmployee = selected;
            int seatsToShow = Math.Max(members.Length, department.OrdinarySeats + 1);
            var memberArea = Ui.Size(Ui.Rect(content, "DepartmentMembers"), -1, Mathf.Min(3, (seatsToShow + 3) / 4) * 125);
            Ui.VList(memberArea, 0, 0);
            var roster = seatsToShow <= 12 ? memberArea : PhoneFlexibleScroll(memberArea, "DepartmentMembersScroll");
            for (int first = 0; first < seatsToShow; first += 4)
            {
                var row = Ui.Row(roster, 123, 5);
                for (int i = first; i < Math.Min(first + 4, seatsToShow); i++)
                {
                    var member = members.ElementAtOrDefault(i);
                    var tile = CompanyCard(row, null, 1);
                    var image = tile.GetComponent<Image>();
                    image.color = member.employee == selected && selected != null ? Ui.SelectionSurface : Ui.PanelBg2;
                    if (member.employee == null)
                    {
                        string button = i == 0 && members.All(m => !m.post.Leader) ? "＋ 负责人" : "＋ 空缺";
                        CompanyButton(tile, button, () =>
                        {
                            CloseDepartmentPopover();
                            if (button == "＋ 负责人") OpenCompanyAppointment(owner, g, company, false, department.Department);
                            else OpenCompanyStaffPicker(owner, company, department.Department, false);
                        });
                        continue;
                    }
                    var employee = member.employee;
                    var faceRow = Ui.Row(tile, 69, 0);
                    faceRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
                    var face = Ui.Size(Ui.Rect(faceRow, "MemberPortrait"), 68, 68);
                    CompanySeat(face, employee, member.post.Leader,
                        () => OpenDepartmentPopover(owner, g, company, department, anchor, employee.Id), 70);
                    Line(tile, employee.Name + " · " + GameText.Translate(member.post.Leader ? "负责人" : "专员"), 15);
                    DepartmentMeter(tile, (float)(employee.Wellbeing?.Energy ?? 100) / 100, 5, null, 0, false);
                    if (!same) reveal?.Pop(tile, .04f * (i % 4));
                }
                for (int unused = seatsToShow - first; unused is > 0 and < 4; unused++)
                    Ui.Size(Ui.Rect(row, "UnusedSeatSpace"), 0, 126, 1);
            }

            if (selected != null)
            {
                var stats = Ui.Row(content, 63, 5);
                string[] names = { "见识", "魅力", "动手", "体能" };
                int[] values = { selected.Intelligence, selected.Charm, selected.Dexterity, selected.Stamina };
                int[] previousValues = previous == null ? null : new[] { previous.Intelligence, previous.Charm, previous.Dexterity, previous.Stamina };
                for (int i = 0; i < names.Length; i++)
                {
                    bool preferred = GameSession.DepartmentPreferredStat(department.Department) == i;
                    var stat = CompanyCard(stats, null, 1);
                    Line(stat, (preferred ? "★ " : "") + GameText.Translate(names[i]) + " " + values[i], 15, preferred ? Ui.Accent : Ui.TextColor);
                    DepartmentMeter(stat, values[i] / 100f, 5, reveal, same ? 0 : .03f * i, false,
                        (previousValues?[i] ?? 0) / 100f);
                }
                var request = selected.Wellbeing?.Request;
                Line(content, GameText.Format("日薪 {0} · {1}—{2}{3}", selected.DailyWage, GameSession.ClockText(selected.ShiftStart),
                    GameSession.ClockText(selected.ShiftEnd), request?.Outstanding == true ? " · " + GameText.Translate(GameSession.EmployeeRequestName(request.Kind)) : ""),
                    15, Ui.Dim);
            }
            var metrics = S.CompanyDepartmentMetrics(company, department.Department);
            ShowDepartmentHighlight(anchor, metrics.Efficiency, same ? null : reveal);
            var efficiency = CompanyCard(content, GameText.Format("效率 {0:P0}", metrics.Efficiency));
            efficiency.Tip(GameText.Format("在岗 {0}/{1} · 技能匹配 {2:P0} · 满意度系数 {3:0.00} · 精力系数 {4:0.00}",
                metrics.OnDuty, metrics.Seats, metrics.Skill, metrics.Morale, metrics.Energy));
            DepartmentMeter(efficiency, (float)metrics.Efficiency, 8, same ? null : reveal, .08f, true);
            var projects = S.CompanyDepartmentProjects(department.Department).ToArray();
            if (department.Project >= 0)
            {
                var project = projects.First(x => (int)x.Id == department.Project);
                float amount = (float)department.WorkMinutes / project.Minutes;
                Line(content, GameText.Format("{0} · {1:P0}", GameText.Translate(project.Name), amount), 16, Ui.Accent);
                DepartmentMeter(content, amount, 6, reveal, .12f, false);
            }
            var actions = Ui.Row(content, 37, 5);
            void Act(string title, Action action, bool enabled = true, bool primary = false)
            {
                Ui.Size(Ui.Button(actions, GameText.Translate(title), () => { CloseDepartmentPopover(); action(); }, 15,
                    primary ? Ui.ButtonHot : Ui.ButtonSecondary, enabled), 0, 36, 1);
            }
            if (selected != null)
            {
                var row = S.FindEmployee(selected.Id);
                Act("调岗", () => OpenCompanyPostOptions(owner, company, row));
                Act("培训", () => ConfirmAction("岗位培训", S.CompanyTrainingCost(company).ToString(), "安排培训", () =>
                {
                    if (S.TrainCompanyEmployee(company.BrandId, selected.Id)) owner.Rebuild();
                }), S.CompanyDepartmentLeader(company, CompanyDepartment.Personnel) != null);
                Act("休假", () => ConfirmAction("带薪休假", GameText.Translate("下一班开始带薪休假一天。"), "安排休假", () =>
                {
                    if (S.ApproveEmployeeLeave(selected.Id)) owner.Rebuild();
                }), S.EmployeeLeaveBlocker(selected.Id) == null);
                Act("员工档案", () => { _companyPerson = selected.Id; _companyRosterOpen = true; owner.Rebuild(); });
            }
            Act(department.Project >= 0 ? "查看项目" : "批准项目", () => OpenDepartmentProjectDetail(owner, company, department), primary: true);
            var permissions = Ui.Row(content, 32, 5);
            if (department.Department == CompanyDepartment.Personnel)
            {
                Ui.Size(Ui.Button(permissions, GameText.Translate("核准招聘"), () => { CloseDepartmentPopover(); OpenCompanyRecruiting(company); }, 15), 146, 31);
                Ui.Size(Ui.Button(permissions, GameText.Translate("员工请求"), () => { CloseDepartmentPopover(); OpenCompanyShiftRequests(owner, company); }, 15), 146, 31);
            }
            if (department.Department == CompanyDepartment.Finance || department.Department == CompanyDepartment.Marketing)
                Ui.Size(Ui.Button(permissions, GameText.Translate(department.Department == CompanyDepartment.Finance ? "核定单项预算" : "展会、竞标与 KOL"),
                    () => { CloseDepartmentPopover(); OpenDepartmentProjectDetail(owner, company, department); }, 15), 174, 31);
            Ui.Size(Ui.Button(permissions, GameText.Translate("任命负责人"), () =>
            {
                CloseDepartmentPopover();
                OpenCompanyAppointment(owner, g, company, false, department.Department);
            }, 15), 146, 31);
            PlayCompanyMotion(reveal);
            ArmCompanyMotionSkip(card);
        }

        private void ShowDepartmentHighlight(RectTransform anchor, double efficiency, UiReveal reveal)
        {
            _departmentHighlight = Ui.Rect(anchor, "SelectedDepartment").Fill();
            var group = _departmentHighlight.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var gold = new Color32(244, 192, 92, 255);
            Ui.Panel(_departmentHighlight, "TopEdge", gold).rectTransform.Anchor(0, 1, 1, 1, 0, -3, 0, 0);
            Ui.Panel(_departmentHighlight, "BottomEdge", gold).rectTransform.Anchor(0, 0, 1, 0, 0, 0, 0, -3);
            Ui.Panel(_departmentHighlight, "LeftEdge", gold).rectTransform.Anchor(0, 0, 0, 1, 0, 0, -3, 0);
            Ui.Panel(_departmentHighlight, "RightEdge", gold).rectTransform.Anchor(1, 0, 1, 1, -3, 0, 0, 0);
            var tag = Ui.Panel(_departmentHighlight, "SelectedEfficiency", Ui.Chrome);
            Ui.Round(tag);
            tag.rectTransform.Anchor(0, 1, 0, 1, 10, -28, -66, 0);
            Ui.Label(tag.transform, efficiency.ToString("P0"), 16, TextAnchor.MiddleCenter, gold).rectTransform.Fill();
            reveal?.Fade(_departmentHighlight, 0, .15f, 0);
            var idle = anchor.GetComponentInParent<CompanyBuildingIdleMotion>();
            if (idle != null) idle.Selection = group;
        }

        private void OpenDepartmentProjectDetail(Window parent, CompanyRecord company, CompanyDepartmentState department)
        {
            OpenWindow(GameText.Translate(GameSession.CompanyDepartmentName(department.Department)), 840, 720, w =>
            {
                var projects = S.CompanyDepartmentProjects(department.Department).ToArray();
                if (department.Department == CompanyDepartment.Finance || department.Department == CompanyDepartment.Personnel)
                {
                    string id = S.CompanyDepartmentLeader(company, department.Department);
                    var leader = company.Posts.FirstOrDefault(p => p.EmployeeId == id);
                    BuildCompanyDepartmentWork(w.Content, w, company, department, leader);
                    return;
                }
                if (department.Department == CompanyDepartment.Marketing)
                    CompanyButton(w.Content, "展会、竞标与 KOL", () => { _brandId = company.BrandId; OpenBrandBusiness(); });
                foreach (var project in projects)
                {
                    var row = CompanyCard(w.Content, project.Name);
                    Line(row, GameText.Format("{0} · {1}", GameText.Translate(project.Benefit), Money.FromYuan(project.Cost)), 16);
                    if (department.Project == (int)project.Id)
                        DepartmentMeter(row, (float)department.WorkMinutes / project.Minutes, 9, null, 0, false);
                    else CompanyButton(row, "批准项目", () => OpenCompanyProject(w, company, project), S.CompanyProjectBlocker(company, project));
                }
            }, onClosed: () => parent.RequestRebuild());
        }
    }
}
