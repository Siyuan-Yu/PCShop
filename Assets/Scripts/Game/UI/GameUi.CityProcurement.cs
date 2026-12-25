using System;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        public void OpenCityProcurement()
        {
            var shops = S.MyShops.Where(shop => shop.Rented).ToArray();
            OpenCityProcurementFor(shops.Length == 1 ? shops[0] : null);
        }

        public void OpenCityProcurementFor(OwnedShop shop)
        {
            _managementShops.Bind(S);
            _managementShops.Select(shop?.Rented == true ? shop.Place.Id : null);
            _managementShops.Procurement = true;
            S.VisitQuestTarget(QuestTarget.Restock);
            OpenManagementPanel(false);
        }

        public void OpenProcurementAgreement()
        {
            S.VisitQuestTarget(QuestTarget.Direct);
            OpenWindow("直供协议与账款", 1000, 760, BuildDirectSupply, fitContent:true);
        }

        private void OpenProcurementBudget()
        {
            int days=S.RestockReserveDays;long cash=S.RestockReserveYuan,budget=S.RestockDailyBudgetYuan;
            OpenWindow("全店补货预算",930,675,w=>
            {
                w.TitleText.text = GameText.Translate("全店补货预算");
                var reserve = S.GetCityCashReserve(days);
                var extra = Money.FromYuan(Math.Max(500,cash));
                var bills = reserve.KnownMandatory + reserve.EstimatedDaily;
                var protect = bills + extra;
                var rest = reserve.Balance - protect;
                var totals = Ui.Row(w.Content,77,8);
                Reading(totals,UiIcon.Cash,"手头现金",reserve.Balance.ToString(),Ui.Accent);
                Reading(totals,UiIcon.Calendar,GameText.Format("{0} 天账单及开销",days),bills.ToString(),Ui.Accent);
                Reading(totals,UiIcon.Ledger,rest.Cents<0 ? "预留缺口" : "预留后剩余", (rest.Cents<0 ? Money.Zero-rest : rest).ToString(),rest.Cents<0?Ui.Warn:Ui.Good);
                var sheet = CompanyCard(w.Content,"全店共用 · 保存后生效");
                void Number(string title,string key,long value,long max,long step,Action<long> set)
                {
                    var row=Ui.Row(sheet,42,12);
                    var label = Ui.Label(row, GameText.Translate(title), 17);
                    Ui.Size(label, UnityEngine.Mathf.Max(140, label.preferredWidth + 6));
                    bool floor = key=="reserveCash";
                    QuantityStepper(w,row,key,value,floor?500:0,max,step,n=>set((long)n));
                    string hint = floor ? "账单以外至少保留 ¥500" : key=="reserveDays" ? "按已知账单及日常开销估算" : budget==0 ? "不限额，仍会预留账单" : "每天补货的支出上限";
                    Ui.Size(Ui.Label(row,GameText.Translate(hint),16,color:Ui.Dim),0,42,1);
                }
                Number("预留账单天数","reserveDays",days,365,1,n=>days=(int)n);
                Number("现金底线（元）","reserveCash",cash,10000000,100,n=>cash=n);
                Number("每日预算（元）","dailyBudget",budget,10000000,100,n=>budget=n);
                double scale = Math.Max(1, Math.Max(protect.Cents,reserve.Balance.Cents));
                ReadBar(w.Content,"账单及现金底线",protect.ToString(),protect.Cents/scale,Ui.Accent);
                var cap = Money.FromCents(Math.Max(0,budget>0 ? Math.Min(rest.Cents,budget*100) : rest.Cents));
                ReadBar(w.Content,"单日补货上限",cap.ToString(),cap.Cents/scale,Ui.Good);
                Line(w.Content, "按当前现金估算，实际采购还受在途安排和运费影响。",16,Ui.Dim);
                Ui.Size(Ui.Button(w.Content,GameText.Translate("保存补货设置"),()=>
                {
                    S.RestockReserveDays=days;S.RestockReserveYuan=cash;S.RestockDailyBudgetYuan=budget;S.RestockStoreId=null;
                    w.Close();RebuildWindows();
                },18,Ui.ButtonHot),-1,42).name="SaveProcurementBudget";
                DraftQuantityHints(w.Content);
            },fitContent:true);
        }

        private void OpenCityProcurementPolicy(string shopId, PurchaseGoodsKind kind, string productId, string title, Window parent)
        {
            var draft = S.ProcurementPolicyFor(shopId, kind, productId);
            bool oldAutomatic = draft.Target > 0 && (draft.Primary == ProcurementMethod.Online1788 || draft.AllowFallback);
            OpenWindow("补货设置 · " + title, 760, 570, w =>
            {
                w.TitleText.text = GameText.Format("补货设置 · {0}", GameText.Translate(title));
                var workers = S.Employees.Where(e => e.Shop?.Place.Id == shopId && e.Role == EmployeeRole.Buyer).ToArray();
                if (!workers.Any(worker => worker.Person.Id == draft.EmployeeId))
                    draft.EmployeeId = workers.FirstOrDefault()?.Person.Id;
                Para(w.Content, GameText.Translate("库存低于下限时，按所设方式补到目标。"), 17, Ui.Dim);
                if (oldAutomatic) Para(w.Content, GameText.Translate("原自动补货设置仍在生效，可改由员工负责或清除补货目标。"), 16, Ui.Warn);
                var target = Ui.Row(w.Content, 42); Ui.Size(Ui.Label(target, GameText.Translate("常备目标"), 17), 150);
                PurchaseQuantity(w, target, "city_target_" + productId, draft.Target, 0, kind == PurchaseGoodsKind.Part ? GameSession.RestockMaxTarget : 100,
                    n => { draft.Target = (int)n; if (draft.Lower > draft.Target) draft.Lower = draft.Target; });
                var lower = Ui.Row(w.Content, 42); Ui.Size(Ui.Label(lower, GameText.Translate("补货下限"), 17), 150);
                PurchaseQuantity(w, lower, "city_lower_" + productId, draft.Lower < 0 ? (int)(draft.Target * .4) : draft.Lower,
                    0, draft.Target, n => draft.Lower = (int)n);
                foreach (var worker in workers)
                {
                    var person = worker.Person;
                    var row = PersonSummary(w.Content, S.PersonIdOf(person), GameText.Translate(person.Name), GameText.Translate("进货员"), 50);
                    bool selected = draft.Primary == ProcurementMethod.Employee && draft.EmployeeId == person.Id;
                    Ui.FitButtonWidth(Ui.Button(row, GameText.Translate(selected ? "已选 ✓" : "选择"), () =>
                    { draft.Primary = ProcurementMethod.Employee; draft.AllowFallback = false; draft.EmployeeId = person.Id; w.Rebuild(); }, 17, Ui.SelectedButton(selected)), 38);
                }
                if (draft.Primary == ProcurementMethod.Employee && workers.Length == 0)
                    Para(w.Content, GameText.Translate("请先到员工管理安排本店进货员。"), 16, Ui.Dim);
                else Para(w.Content, GameText.Dialogue(S.ProcurementExecutorStatus(draft)), 16, Ui.Accent);
                void Save()
                {
                    if (S.SetProcurementPolicy(draft)) { w.Close(); parent?.Rebuild(); }
                }
                var actions = Ui.Row(w.Content, 46, 8);
                Ui.Size(Ui.Button(actions, GameText.Translate("清除补货目标"), () =>
                {
                    draft.Target = 0; draft.Lower = 0; Save();
                }, 16, Ui.ButtonSecondary), -1, -1, 1);
                Ui.Size(Ui.Button(actions, GameText.Translate("保存补货设置"), Save, 18, Ui.ButtonHot, draft.Primary == ProcurementMethod.Online1788 || workers.Length > 0), -1, -1, 1);
                DraftQuantityHints(w.Content);
            });
        }

        private void AddProcurementCancellation(Window parent, string shopId, UnityEngine.RectTransform content)
        {
            var claims = S.ProcurementClaims.Where(c => c.State == ProcurementClaimState.Claimed && c.ShopId == shopId).ToArray();
            var orderIds = S.ProcurementOrders.Where(o => o.ShopId == shopId && o.OnlineOrderId > 0)
                .Select(o => o.OnlineOrderId).ToHashSet();
            var orders = S.Online.Pending.Where(o => orderIds.Contains(o.Id) && o.DeliverAtMinute > S.Clock.Now.TotalMinutes).ToArray();
            if (claims.Length == 0 && orders.Length == 0) return;

            Ui.Size(Ui.Button(content, "取消采购…", () => OpenWindow("取消采购", 760, 540, w =>
            {
                foreach (var claim in claims)
                {
                    var item = new PurchaseLine { Kind = claim.Kind, PartId = claim.ProductId, Count = claim.Count };
                    var row = Ui.Row(w.Content, 42, 8);
                    Ui.Size(Ui.Label(row, $"认领 · {GameSession.PurchaseItemName(item)} ×{item.Count}", 16), -1, -1, 1);
                    Ui.Size(Ui.Button(row, "取消认领", () =>
                    {
                        S.CancelProcurementClaim(claim.Id);
                        w.Close();
                        parent.Rebuild();
                    }, 16, Ui.ButtonSecondary), 124, 36);
                }

                foreach (var order in orders)
                {
                    var items = string.Join("、", order.Lines.Select(line => PartCatalog.Get(line.PartId).Name + " ×" + line.Count));
                    var row = Ui.Row(w.Content, 54, 8);
                    Ui.Size(Ui.Label(row, $"网购 #{order.Id} · {items}", 16), -1, -1, 1);
                    Ui.Size(Ui.Button(row, "取消并退款…", () => ConfirmAction("取消采购",
                        $"取消网购 #{order.Id}，退还货款和运费 {Money.FromCents(order.TotalCents)}。", "确认取消", () =>
                        {
                            S.CancelOnlineProcurementOrder(order.Id);
                            w.Close();
                            parent.Rebuild();
                        }), 16, Ui.Warn), 124, 36);
                }
            }), 16), -1, 38);
        }
    }
}
