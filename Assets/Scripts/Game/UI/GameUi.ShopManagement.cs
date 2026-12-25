using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private sealed class ShopManagementView
        {
            private GameSession _session;
            public string ShopId, CompanyId, Search = "";
            public bool Procurement, OnlyShort;

            public void Bind(GameSession session)
            {
                if (_session == session) return;
                _session = session;
                CompanyId = null;
                Select(null);
            }

            public void Select(string shopId)
            {
                ShopId = shopId;
                Procurement = OnlyShort = false;
                Search = "";
            }
        }

        private readonly ShopManagementView _managementShops = new ShopManagementView();
        private readonly ShopManagementView _workbenchShops = new ShopManagementView();

        private void BuildShopManagementTools(RectTransform bar)
        {
            Ui.Size(Ui.Rect(bar, "Space"), 0, -1, 1);
            Ui.Size(WithArt(Ui.Button(bar, GameText.Translate("补货预算"), OpenProcurementBudget, 18), UiIcon.Procurement), 168, 40).name = "ProcurementBudget";
            Ui.Size(WithArt(Ui.Button(bar, GameText.Translate("直供与账款"), OpenProcurementAgreement, 18), UiIcon.Ledger), 188, 40);
        }

        private void BuildManagedShops(Transform parent, Window w, ShopManagementView view)
        {
            view.Bind(S);
            var scope = S.Company(view.CompanyId);
            var shops = (scope == null ? S.MyShops.Where(shop => shop.Rented) : S.CompanyShops(scope)).ToArray();
            var selected = shops.FirstOrDefault(shop => shop.Place.Id == view.ShopId);
            if (selected == null && view.ShopId != null) view.Select(null);
            if (shops.Length == 0)
            {
                Line(parent, GameText.Translate("还没有自营门店。"), 19, Ui.Dim);
                return;
            }

            var columns = Ui.Row(parent, 0, 12);
            Ui.Size(columns).GetComponent<LayoutElement>().flexibleHeight = 1;
            var left = Ui.Size(Ui.FlatPanel(columns, "ManagedShopList", Ui.FlatBand, Ui.FlatCardEdge),
                selected == null ? 0 : 630, -1, selected == null ? 1 : 0).rectTransform;
            Ui.VList(left, 4, 8);
            var header = Ui.Row(left, 39);
            if (scope != null)
                Ui.FitButtonWidth(Ui.Button(header, GameText.Translate("全部门店"), () =>
                {
                    view.CompanyId = null;
                    view.Select(null);
                    w.Rebuild();
                }, 15), 34);
            Ui.Size(Ui.Label(header, GameText.Translate("自营门店"), 21, color: Ui.Accent), 0, 38, 1).fontStyle = FontStyle.Bold;
            if (selected == null)
                Ui.Size(Ui.Label(header, GameText.Format("{0} 家店 · {1} 家营业中", shops.Length,
                    shops.Count(shop => S.IsPlaceOpen(shop.Place))), 15, TextAnchor.MiddleRight, Ui.Dim), 205, 35);
            else
                Ui.Size(WithArt(Ui.Button(header, GameText.Translate("返回全部门店"), () => { view.Select(null); w.Rebuild(); }, 17), UiIcon.Shop), 188, 40);

            var list = PhoneFlexibleScroll(left, "ManagedShopRows");
            var today = S.Clock.Today;
            var from = new GameDate(Math.Max(0, today.TotalDays - 6));
            var tasks = S.ShopEventTasks.ToLookup(task => task.ShopId);
            var roster = S.Employees.ToLookup(row => row.Shop);
            int peak = selected != null ? 1 : shops.Where(x => !S.IsOwnedVenue(x.Place))
                .Select(x => Math.Max(ShopVisitTotal(x,false),ShopVisitTotal(x,true))).DefaultIfEmpty(1).Max();
            var names = Ui.Row(list, 32, 6);
            names.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(16,16,0,0);
            BuildManagedShopCells(names, selected != null, "门店", "营业状态", "补货", Ui.Emphasize(GameText.Translate("进店"), Ui.Good) + "  /  " + Ui.Emphasize(GameText.Translate("流失"), Ui.Warn), "今日收入", "待处理");
            foreach (var shop in shops)
            {
                string id = shop.Place.Id;
                bool active = shop == selected;
                var staff = roster[shop].ToArray();
                var buyers = staff.Where(row => row.Role == EmployeeRole.Buyer).ToArray();
                var methods = S.ShopProcurementSummary(shop);
                var receipt = S.LatestShopPurchaseReceipt(id);
                string status = ManagedShopStatus(shop, staff);
                string task = ManagedShopTask(shop, status, buyers, methods.Employee, methods.Short, tasks[id].Count());
                var button = Ui.Size(Ui.Button(list, "", () =>
                {
                    bool procurement = view.Procurement;
                    view.Select(active ? null : id);
                    view.Procurement = !active && procurement;
                    w.Rebuild();
                }, 17, Ui.SelectedButton(active)), -1, 92);
                button.name = "ManagedShop_" + id;
                var row = Ui.Row(button.transform, 76, 6).Anchor(0, 0, 1, 1, 16, 8, 16, 8);
                string sales = selected == null ? S.GetCityFinance(today, today, id).OperatingIn.ToString() : "";
                bool showTraffic = selected == null && !S.IsOwnedVenue(shop.Place);
                BuildManagedShopCells(row, selected != null, S.ShopTitle(shop, GameText.Render) + "\n" + S.City.StreetName(shop.Place.StreetId),
                    status, BuyerText(buyers, methods, receipt), "—", sales, task,
                    status == "营业中" ? Ui.Good : status == "已打烊" ? Ui.Dim : Ui.Warn, methods.Employee && buyers.Length == 0,
                    string.IsNullOrEmpty(task) ? Ui.Dim : Ui.Warn, shop, showTraffic ? peak : -1);
            }

            if (selected == null) return;
            var right = Ui.Size(Ui.FlatPanel(columns, "ManagedShopDetails", Ui.PanelBg2, Ui.FlatCardEdge), 0, -1, 1).rectTransform;
            Ui.VList(right, 6, 10);
            var selectedStaff = roster[selected].ToArray();
            var title = Ui.Row(right, 35);
            Ui.Size(Ui.Label(title, S.ShopTitle(selected, GameText.Render), 23, color: Ui.Accent), 0, 34, 1).fontStyle = FontStyle.Bold;
            var selectedStatus = ManagedShopStatus(selected, selectedStaff);
            Ui.Size(Ui.Label(title, GameText.Translate(selectedStatus), 16, TextAnchor.MiddleRight, selectedStatus == "营业中" ? Ui.Good : Ui.Dim), 108, 33);
            string kind = S.IsOwnedVenue(selected.Place) ? S.VenueBusinessName(selected.Place) : RetailShopTypes.Name(selected.RetailKind);
            Line(right, GameText.Translate(S.City.StreetName(selected.Place.StreetId)) + " · " + GameText.Translate(kind), 15, Ui.Dim);
            string shopId = selected.Place.Id;
            Line(right, GameText.Format("今日收入 {0} · 近7日现金收支 {1}",
                S.GetCityFinance(today, today, shopId).OperatingIn, SignedReportCash(S.GetCityFinance(from, today, shopId).OperatingNet)), 16);
            if(!S.PlayerManagesShop(selected))
            {
                Line(right,GameText.Translate("公司管理层经营"),20,Ui.Accent);BuildGovernanceStore(right,selected);
                CompanyButton(right,GameText.Translate("查看股权与交接"),()=>OpenCompanyGovernance(S.CompanyTicker(S.CompanyOfShop(selected)), page: 3), GameText.Translate(S.CompanyGovernanceGate));return;
            }
            if(S.CompanyOfShop(selected)!=null)Line(right,GameText.Format("公司经营资金 {0}", S.ShopAvailableCash(selected)),15,Ui.Dim);

            var tabs = Ui.Row(right, 38);
            WithArt(Ui.Tab(tabs, GameText.Translate("概况"), () => { view.Procurement = false; w.Rebuild(); }, !view.Procurement, 140), UiIcon.Report);
            WithArt(Ui.Tab(tabs, GameText.Translate("采购"), () => { view.Procurement = true; w.Rebuild(); }, view.Procurement, 140), UiIcon.Procurement);
            var detail = PhoneFlexibleScroll(right, "ManagedShopDetailContent");
            if (view.Procurement)
            {
                S.VisitQuestTarget(QuestTarget.Restock);
                BuildShopProcurement(w, detail, selected, view);
            }
            else
                BuildManagedShopOverview(w, detail, selected, selectedStaff, selectedStatus, tasks[shopId].Count(), view, from);
        }

        private void BuildManagedShopCells(Transform row, bool compact, string name, string status, string buyer,
            string traffic, string sales, string task, Color? statusColor = null, bool buyerMissing = false, Color? taskColor = null,
            OwnedShop shop = null, int trafficPeak = -1)
        {
            bool heading = !statusColor.HasValue;
            int size = heading ? 14 : 16;
            Color? label = heading ? Ui.Dim : (Color?)null;
            void Cell(string value, int width, Color? color = null, bool bold = false, bool number = false)
            {
                var text = Ui.Size(Ui.Label(row, GameText.Dialogue(value), size, number ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft,
                    color ?? label), width, -1, width == 0 ? 1 : 0);
                text.raycastTarget = false;
                if (bold) text.fontStyle = FontStyle.Bold;
            }

            int width = compact ? 236 : 282;
            if (heading) Cell(name, width);
            else
            {
                var tile = Ui.Size(Ui.Rect(row,"ShopIdentity"), width);
                if (!S.IsOwnedVenue(shop.Place) && RetailShopTypes.All.Contains(shop.RetailKind))
                    FillItemPortrait(tile, OpeningKindPortrait(shop.RetailKind)).Anchor(0,.5f,0,.5f,4,-27,-58,-27);
                else if (Ui.PlaceArtwork(tile, S.PlaceCategoryOf(shop.Place), S.PlaceTierOf(shop.Place), 54) == null)
                    Ui.Artwork(tile,UiIcon.Shop)?.rectTransform.Anchor(0,.5f,0,.5f,4,-24,-52,-24);
                var title = Ui.Label(tile, GameText.Dialogue(name), size);
                title.rectTransform.Anchor(0,0,1,1,68,0,4,0);
                FitText(title,14,17);
            }
            Cell(status, compact ? 102 : 120, statusColor, !heading);
            if (!compact) Cell(buyer, 150, buyerMissing ? Ui.Warn : label, !heading);
            if (!compact && trafficPeak >= 0)
                TrafficBars(Ui.Size(Ui.Rect(row,"Traffic"),212),ShopVisitTotal(shop,false),ShopVisitTotal(shop,true),trafficPeak);
            else if (!compact) Cell(traffic, 212);
            if (!compact)
            {
                Cell(sales, 164, heading ? Ui.Dim : Ui.Good, bold: !heading, number: true);
                Ui.Size(Ui.Rect(row, "Gap"), 24);
            }
            Cell(string.IsNullOrEmpty(task) && !heading ? "—" : task, 0, taskColor);
        }

        private string ManagedShopStatus(OwnedShop shop, EmployeeAssignment[] staff)
        {
            if (S.IsPlaceOpen(shop.Place)) return "营业中";
            if (S.ShopFinishingService(shop)) return "打烊收尾";
            if (S.IsOwnedVenue(shop.Place))
            {
                var venue = S.VenueOperation(shop.Place.Id);
                if (!GameSession.CityWithinHours(S.Clock.MinuteOfDay, venue.Open, venue.Close)) return "已打烊";
                if (!venue.Accepting) return "暂停接客";
                return S.VenueHasAttendant(shop) ? "暂未接客" : "无人值守";
            }
            if (!shop.Sim.InHours(S.Clock.Now)) return "已打烊";
            if (shop.Sim.NotFitted) return "未布置完成";
            if (shop.Sim.ForcedClosed || !shop.Sim.TradingEnabled) return "暂停营业";
            bool attended = S.CityPlayerCanWork(shop) || (S.IsSpecialBusiness(shop)
                ? staff.Any(row => row.Role != EmployeeRole.Buyer && S.CityEmployeeAvailable(row.Person, shop))
                : shop.Sim.EmployeeOnDuty(S.Clock.Now));
            return attended ? "暂未接客" : "无人值守";
        }

        private string BuyerText(EmployeeAssignment[] buyers, (bool Employee, bool Online, int Short) methods, (long Minute, string Channel)? receipt)
        {
            if (buyers.Length == 0)
            {
                if (methods.Employee) return "未安排";
                if (methods.Online) return "自动网购";
                return receipt?.Channel == "货车送达" ? "自行补货" : "—";
            }
            var buyer = buyers.FirstOrDefault(row => S.EmployeeTrip(row.Person.Id) != null)
                ?? buyers.FirstOrDefault(row => row.Person.PurchasePlan?.Daily == true) ?? buyers[0];
            string name = GameText.Translate(buyer.Person.Name);
            if (buyers.Length > 1) name = GameText.Format("{0} 等 {1} 人", name, buyers.Length);
            string status = S.EmployeeTrip(buyer.Person.Id) != null ? "外出进货"
                : buyer.Person.PurchasePlan?.Daily == true ? "定期采购" : "未设采购";
            return name + "\n" + status;
        }

        private string ArrivalText((long Minute, string Channel)? receipt)
        {
            if (!receipt.HasValue) return "暂无到货记录";
            var time = new GameTimestamp(receipt.Value.Minute);
            int days = S.Clock.Today.TotalDays - time.Date.TotalDays;
            string hours = Ui.Hm(time.MinuteOfDay);
            return days == 0 ? GameText.Format("今天 {0}", hours) : days == 1 ? GameText.Format("昨天 {0}", hours)
                : days > 1 ? GameText.Format("{0} 天前 {1}", days, hours)
                : GameText.Format("第{0}年{1}月{2}日 {3}", time.Date.Year, time.Date.Month, time.Date.Day, hours);
        }

        private string ManagedShopTask(OwnedShop shop, string status, EmployeeAssignment[] buyers, bool needsBuyer, int shortage, int tasks)
        {
            if (status == "无人值守") return "无人值守";
            if (needsBuyer && buyers.Length == 0) return "安排进货员";
            int ready = S.ModelCommissions(shop).Count(order => order.Stage == ModelCommissionStage.Ready);
            if (ready > 0) return GameText.Format("{0} 单模型待交付", ready);
            if (shop.RetailKind == "computer" && shop.Layout.Any(f => FurnitureCatalog.Get(f.Id)?.Fixture == FixtureKind.Shelf)
                && !shop.Layout.Where(f => FurnitureCatalog.Get(f.Id)?.Fixture == FixtureKind.Shelf)
                    .Any(f => PCShopSell.Core.Inventory.ShelfKinds.Get(f.Item) is { } kind && shop.Sim.ShelfFillOf(kind).Total > 0))
                return "货架全空";
            if (shortage > 0) return GameText.Format("清单缺 {0} 种", shortage);
            if (tasks > 0) return GameText.Format("{0} 项经营待办", tasks);
            return "";
        }

        private void OpenManagementShopEmployees(OwnedShop shop)
        {
            if (S.CompanyOfShop(shop) is CompanyRecord company)
            {
                OpenCompanyGovernance(S.CompanyTicker(company), page: 1);
                _companyRosterOpen = true;
                _companyManagers = false;
                _companyUnit = shop.Place.Id;
                _companyPerson = null;
                CompanyWorkspaceWindow?.Rebuild();
                return;
            }
            OpenEmployeesPanel();
            if (_managementExpandedShops.Add(shop.Place.Id)) _managementWindow.Rebuild();
        }

        private void BuildManagedShopOverview(Window w, RectTransform parent, OwnedShop shop, EmployeeAssignment[] staff,
            string status, int eventTasks, ShopManagementView view, GameDate from)
        {
            bool venue = S.IsOwnedVenue(shop.Place);
            var venueState = venue ? S.VenueOperation(shop.Place.Id) : null;
            var sim = shop.Sim;
            string Hours(int start, int close) => Ui.Hm(start) + "–" + (close < start
                ? GameText.Format("次日 {0}", Ui.Hm(close)) : Ui.Hm(close));
            Line(parent, GameText.Translate("营业与值守"), 19, Ui.Accent);
            string hours = venue ? Hours(venueState.Open, venueState.Close)
                : sim.AllDay ? GameText.Translate("全天营业") : Hours(sim.OpenMinute, sim.CloseMinute);
            Line(parent, hours, 17);
            var onDuty = staff.Where(row => S.CityEmployeeAvailable(row.Person, shop))
                .Select(row => GameText.Translate(row.Person.Name) + " · " + GameText.Translate(EmployeeRoleLabel(row.Role, shop))).ToArray();
            Line(parent, onDuty.Length == 0 ? GameText.Translate("当前没有员工在岗")
                : GameText.Format("在岗 {0} 人 · {1}", onDuty.Length, string.Join(GameText.Translate("、"), onDuty)), 16, Ui.Dim);
            if (S.CityPlayerCanWork(shop)) Line(parent, GameText.Translate("店主在店"), 16, Ui.Dim);
            var storeActions = Ui.Row(parent, 39);
            Ui.Size(Ui.Button(storeActions, GameText.Translate("员工与排班"), () => OpenManagementShopEmployees(shop), 16), 0, 35, 1);
            if (venue)
                Ui.Size(Ui.Button(storeActions, GameText.Translate("场馆管理"), () => OpenVenueManagement(shop.Place), 16), 0, 35, 1);
            else
                Ui.Size(Ui.Button(storeActions, GameText.Translate("营业时间"), () => OpenManagedShopHours(w, shop), 16), 0, 35, 1);

            if (shop.Place.Id == CityLifeCatalog.PachinkoVenue && venue)
                BuildPachinkoMachineSettings(parent, w, venueState);
            if (S.CompanyOfShop(shop) is CompanyRecord owner)
            {
                Line(parent, $"{S.CompanyName(owner)} · 门店口碑 {sim.ShopReputation:0.#} / 100", 17, Ui.Accent);
                string managerId = S.CompanyStoreManager(shop);
                if (managerId != null && S.FindEmployee(managerId) is EmployeeAssignment manager)
                    Line(parent, $"公司任命店长　{manager.Person.Name}", 16);
                double traffic = S.CompanyPromotionTraffic(shop);
                if (traffic > 0) Line(parent, $"宣传客流 +{traffic:P0}", 16, Ui.Good);
                if ((shop.RetailKind is "computer" or "models") && S.CompanyResearchDelivered(shop, CompanyProject.Workflow))
                    Line(parent, shop.RetailKind == "computer" ? "流程优化 · 员工装机工时 −10%"
                        : "流程优化 · 员工模型制作工时 −10%", 16, Ui.Good);
                if (S.CompanyResearchDelivered(shop, CompanyProject.NewProduct) && shop.RetailKind == "computer")
                    Line(parent, "自有装机套餐 · 顾客可下单", 16, Ui.Good);
                if (S.CompanyRetailProduct(shop) is { } product)
                    CompanyButton(parent, $"生产 10 件{product.Name} · {product.WholesalePrice * 10}", () =>
                    {
                        if (S.MakeCompanyProduct(shop, 10)) w.Rebuild();
                    });
            }


            var procurement = S.ShopProcurementSummary(shop);
            var buyers = staff.Where(row => row.Role == EmployeeRole.Buyer).ToArray();
            string task = ManagedShopTask(shop, status, buyers, procurement.Employee, procurement.Short, eventTasks);
            if (!string.IsNullOrEmpty(task)) Line(parent, GameText.Translate(task), 17, Ui.Warn);
            if (procurement.Short > 0)
                Ui.Size(Ui.Button(parent, GameText.Translate("查看缺货商品"), () =>
                {
                    view.Procurement = true;
                    view.OnlyShort = true;
                    w.Rebuild();
                }, 16), -1, 34);
            if (eventTasks > 0)
                Ui.Size(Ui.Button(parent, GameText.Translate("查看经营待办"), OpenShopEventTasks, 16), -1, 34);
            if (shop == S.ShopAt(S.CurrentPlace) && shop.RetailKind == "model")
                Ui.Size(Ui.Button(parent, GameText.Translate("查看模型委托"), OpenModelCommissions, 16), -1, 34);

            Line(parent, GameText.Translate("本店经营"), 19, Ui.Accent);
            if (!venue)
            {
                int lost = ShopVisitTotal(shop, true), visits = ShopVisitTotal(shop,false);
                var traffic = Ui.Row(parent, 62, 8);
                var inside = Ui.Size(Ui.Button(traffic, GameText.Format("进店 {0} 人  ›",visits),
                    () => OpenShopVisitDetails(shop,false),19),0,62,1);
                inside.name = "ManagedShopTraffic";
                WithArt(inside, UiIcon.Walk, 36);
                var left = Ui.Size(Ui.Button(traffic, GameText.Format("流失 {0} 人  ›",lost),
                    () => OpenShopVisitDetails(shop,true),19),0,62,1);
                WithArt(left, UiIcon.Door, 36);
                if (lost > 0)
                {
                    var records = shop.RetailKind == "restaurant" ? S.RestaurantVisitsToday(shop,true) : shop.Sim.TodayVisitDetails(true);
                    var top = records.GroupBy(v => v.Reason).OrderByDescending(g => g.Count()).FirstOrDefault();
                    if (top != null) Line(parent,GameText.Format("流失最多　{0}　{1} 人",GameText.Translate(ShopLossText(top.Key)),top.Count()),17,Ui.Warn);
                }
            }
            var latest = S.LatestShopPurchaseReceipt(shop.Place.Id);
            if (latest.HasValue) Line(parent, GameText.Format("最近到货  {0}", ArrivalText(latest)), 15, Ui.Dim);
            var actions = Ui.Row(parent, 39);
            Ui.Size(Ui.Button(actions, GameText.Translate("本店采购"), () => { view.Procurement = true; w.Rebuild(); }, 16), 0, 35, 1);
            Ui.Size(Ui.Button(actions, GameText.Translate("本店收支"), () =>
            {
                var scope = S.AssetStoreReports(from, S.Clock.Today, false).Where(entry => entry.Id == shop.Place.Id).ToArray();
                if (scope.Length > 0) OpenAssetSources(scope, from, S.Clock.Today);
                else Toast(GameText.Translate("本店暂无收支记录。"));
            }, 16), 0, 35, 1);
            if (!venue && S.CanUseHomeWorkbench)
                Ui.Size(Ui.Button(actions, GameText.Translate("货架与定价"), () =>
                    OpenWindow(GameText.Format("货架与定价 · {0}", GameText.Translate(S.ShopTitle(shop))), 1100, 800,
                        detail => BuildWorkbenchShopDetail(detail.Content, detail, shop)), 16), 0, 35, 1);
            else if (!venue && shop == S.ShopAt(S.CurrentPlace))
                Ui.Size(Ui.Button(actions, GameText.Translate(shop.RetailKind == "restaurant" ? "管理食材" : "本店库存"), () =>
                {
                    w.Close();
                    if (shop.RetailKind == "restaurant") OpenFridgeWindow();
                    else { OpenDock(); SelectTab(ShopTab.Stock); }
                }, 16), 0, 35, 1);
        }

        private void OpenManagedShopHours(Window parent, OwnedShop shop, Action saved = null)
        {
            OpenWindow("营业时间 · " + S.ShopTitle(shop), 650, 240, w =>
            {
                w.TitleText.text = GameText.Format("营业时间 · {0}", GameText.Translate(S.ShopTitle(shop)));
                var row = Ui.Row(w.Content, 44, 6);
                var label = Ui.Label(row, GameText.Translate("营业时间"), 16);
                Ui.Size(label, Mathf.Max(76, label.preferredWidth + 8), 36);
                BuildShopHoursControls(row, shop.Sim, () => { w.Rebuild(); parent.Rebuild(); RebuildDock(); });
                BuildShopHoursNotice(w.Content, shop);
            }, onClosed: saved);
        }
    }
}
