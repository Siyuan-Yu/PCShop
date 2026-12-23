using System;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void OpenWeeklyIssue(Window report, WeeklyStore store, WeeklyIssue issue, WeeklyShopAction saved)
        {
            if (S.ShopAuthorityBlocker(store.Shop) is string blocker)
            {
                Toast(Wt(blocker));
                return;
            }

            void Finish(int value, string selectedProductId)
            {
                store.Shop.Sim.SaveWeeklyAction(new WeeklyShopAction
                {
                    id = issue.ProductId, kind = (int)issue.Kind, value = value, selectedProductId = selectedProductId,
                    firstDay = store.Period.Days[0].Day, lastDay = store.Period.Days.Last().Day
                });
                report.Rebuild();
            }

            switch (issue.Kind)
            {
                case WeeklyIssueKind.Procurement:
                    OpenWeeklyProcurement(store.Shop, issue, value => Finish(value, null));
                    break;
                case WeeklyIssueKind.StockAlert:
                    OpenWeeklyAlert(store.Shop, issue, value => Finish(value, null));
                    break;
                case WeeklyIssueKind.Expensive:
                    OpenWeeklyPrice(store.Shop, issue, saved, Finish);
                    break;
                case WeeklyIssueKind.Queue:
                    OpenWeeklyStaff(report, store.Shop, value => Finish(value, null));
                    break;
                case WeeklyIssueKind.Closed:
                    var sim = store.Shop.Sim;
                    int open = sim.OpenMinute, close = sim.CloseMinute;
                    OpenManagedShopHours(report, store.Shop, () =>
                    {
                        if (sim.OpenMinute == open && sim.CloseMinute == close) return;
                        Finish(0, null);
                    });
                    break;
            }
        }

        private void OpenWeeklyProcurement(OwnedShop shop, WeeklyIssue issue, Action<int> finish)
        {
            string id = issue.ProductId;
            int target = shop.Sim.WeeklySetting(id)?.fridayTarget ?? 0;
            target = Math.Clamp(target == 0 ? issue.SuggestedTarget : target, 1, 100);
            bool early = false;
            OpenWindow("调整进货", 660, 405, w =>
            {
                WeeklyHeading(w.Content, Wt(GameSession.WeeklyProductName(id)));
                var buyer = S.WeeklyFridayBuyer(shop, id);
                WeeklyText(w.Content, Wt("周五到货后库存目标"), 18, bold: true);
                WeeklyStepper(w.Content, Wt("{0} 件", target), target, 1, 100, 1,
                    newValue => { target = newValue; w.Rebuild(); });
                WeeklyText(w.Content, Wt("按三天用量估算，建议 {0} 件。", issue.SuggestedTarget) + Wt(S.FridayBudgetHint(shop, id, target)), 15, Ui.Dim, 38);

                if (shop.Sim.WeeklySetting(id)?.fridayTarget > 0)
                WeeklyButton(w.Content, Wt("恢复自动估算"), () =>
                {
                    if (!S.SaveWeeklyFridayTarget(shop, id, 0, false)) return;
                    w.Close();
                    finish(0);
                });
            if (buyer == null)
                {
                    WeeklyText(w.Content, Wt("先为本店安排周五采购，再保存库存目标。"), 17, Ui.Warn, 40);
                    WeeklyButton(w.Content, Wt("安排进货"), () => OpenShopBuyers(shop));
                    WeeklyButton(w.Content, Wt("刷新采购安排"), w.Rebuild);
                    return;
                }

                int start = buyer.Schedule?.PendingAt >= 0 ? buyer.Schedule.PendingStart : buyer.ShiftStart;
                int end = buyer.Schedule?.PendingAt >= 0 ? buyer.Schedule.PendingEnd : buyer.ShiftEnd;
                WeeklyText(w.Content, Wt("原排班：{0} · {1}–{2}", Wt(buyer.Name), Ui.Hm(start), Ui.Hm(end)), 16);
                WeeklyButton(w.Content, (early ? "☑ " : "☐ ") + Wt("进货员提前 1 小时到岗"),
                    () => { early = !early; w.Rebuild(); }, paper: Ui.SelectedButton(early));
                if (early) WeeklyText(w.Content, Wt("下次排班从 {0} 开始。", Ui.Hm((start + 1380) % 1440)), 15, Ui.Dim);
                var buttons = Ui.Row(w.Content, 42);
                WeeklyButton(buttons, Wt("取消"), w.Close);
                WeeklyButton(buttons, Wt("保存"), () =>
                {
                    if (!S.SaveWeeklyFridayTarget(shop, id, target, early)) return;
                    w.Close();
                    finish(target);
                }, paper: Ui.ButtonHot);
            }, fitContent: true);
        }

        private void OpenWeeklyAlert(OwnedShop shop, WeeklyIssue issue, Action<int> finish)
        {
            string id = issue.ProductId;
            int quantity = shop.Sim.WeeklySetting(id)?.alert ?? 0;
            if (quantity == 0) quantity = 5;
            OpenWindow("设置提醒", 540, 285, w =>
            {
                WeeklyHeading(w.Content, Wt(GameSession.WeeklyProductName(id)));
                WeeklyText(w.Content, Wt("库存低于设置的数量时通知。"), 17);
                WeeklyText(w.Content, Wt("当前库存 {0} 件", shop.Sim.WeeklyStockCount(id)), 16, Ui.Dim);
                WeeklyStepper(w.Content, Wt("{0} 件", quantity), quantity, 1, 30, 1,
                    newValue => { quantity = newValue; w.Rebuild(); });
                var buttons = Ui.Row(w.Content, 42);
                WeeklyButton(buttons, Wt("取消"), w.Close);
                WeeklyButton(buttons, Wt("保存"), () =>
                {
                    shop.Sim.SetWeeklyStockAlert(id, quantity);
                    w.Close();
                    finish(quantity);
                }, paper: Ui.ButtonHot);
            }, fitContent: true);
        }

        private void OpenWeeklyPrice(OwnedShop shop, WeeklyIssue issue, WeeklyShopAction saved, Action<int, string> finish)
        {
            var sim = shop.Sim;
            var available = sim.Stock.Lines().Select(line => line.Part.Id).Concat(sim.Stock.GoodsLines().Select(line => line.Key))
                .Prepend(issue.ProductId).Prepend(saved?.selectedProductId)
                .Where(id => id != null && (PartCatalog.Exists(id) || Gifts.Get(id) != null)).Distinct().ToArray();
            if (shop.RetailKind == "restaurant" || available.Length == 0)
            {
                OpenWeeklyBasePrice(shop, value => finish(value, null));
                return;
            }

            int selected = 0;
            OpenWindow("去调价", 590, 320, w =>
            {
                string id = available[selected];
                var part = PartCatalog.Get(id);
                var evidence = WeeklyPanel(w.Content, "WeeklyPriceEvidence", WeeklyAmberPaper);
                WeeklyText(evidence, WeeklyIssueTitle(issue), 17, WeeklyAmber, 28, bold: true);
                var options = available.Select(sku => Wt(GameSession.WeeklyProductName(sku)));
                Ui.Size(Ui.Choice(w.Content, options, selected, index => { selected = index; w.Rebuild(); }), -1, 43);
                long current = part == null ? sim.GoodsPriceOf(id).Yuan : sim.PriceOf(part).Yuan;
                long reference = part == null ? (long)Math.Round(sim.GoodsReferencePrice(id)) : S.Market.PriceOf(part).Yuan;
                WeeklyText(w.Content, Wt("行情参考价 {0}", WeeklyMoney(Money.FromYuan(reference))), 18, Ui.Dim);
                var limits = part == null ? sim.GoodsPriceRange(id) : sim.PartPriceRange(part);
                var tag = ShelfSaleTag(w, w.Content, part == null ? "goods_" + id : id, current, limits,
                    price => part == null ? sim.GoodsPurchaseEstimateAtPrice(id, price) : sim.PartPurchaseIntentAtPrice(part, price),
                    price =>
                    {
                        bool ok = part == null ? sim.SetGoodsSalePrice(id, price) : sim.SetPartSalePrice(part, price);
                        if (!ok) return;
                        w.Close();
                        finish(0, id);
                        RebuildDock();
                    }, sim, Wt("保存"));
                Ui.Size(tag, -1, 110);
                WeeklyButton(w.Content, Wt("取消"), w.Close);
            }, fitContent: true);
        }

        private void OpenWeeklyBasePrice(OwnedShop shop, Action<int> finish)
        {
            var sim = shop.Sim;
            var restaurant = shop.RetailKind == "restaurant" ? S.SpecialBusiness(shop.Place.Id) : null;
            double Markup() => restaurant?.MenuMarkup ?? sim.Markup;
            int percent = (int)Math.Round(Markup() * 100);
            OpenWindow("去调价", 530, 270, w =>
            {
                WeeklyText(w.Content, Wt("本店基准标价"), 19, bold: true);
                WeeklyText(w.Content, Wt("行情参考价为 100%。"), 16, Ui.Dim);
                WeeklyStepper(w.Content, Wt("{0}%", percent), percent, (int)(ShopSettings.MinMarkup * 100),
                    (int)(ShopSettings.MaxMarkup * 100), 5, value => { percent = value; w.Rebuild(); });
                WeeklyButton(w.Content, Wt("保存"), () =>
                {
                    if (restaurant != null) restaurant.MenuMarkup = percent / 100.0;
                    else sim.Markup = percent / 100.0;
                    w.Close();
                    finish(0);
                    RebuildDock();
                }, paper: Ui.ButtonHot, enabled: percent != (int)Math.Round(Markup() * 100));
            }, fitContent: true);
        }

        private void OpenWeeklyStaff(Window report, OwnedShop shop, Action<int> finish)
        {
            var role = shop.RetailKind == "restaurant" ? EmployeeRole.Waiter : EmployeeRole.Cashier;
            string Cashiers() => string.Join("|", S.ShopStaff(shop, role).OrderBy(person => person.Id).Select(person =>
                person.Id + ":" + (person.Schedule?.PendingAt >= 0 ? person.Schedule.PendingStart : person.ShiftStart) + ":"
                + (person.Schedule?.PendingAt >= 0 ? person.Schedule.PendingEnd : person.ShiftEnd)));
            string baseline = Cashiers();
            OpenManagementShopEmployees(shop);
            var staff = _managementWindow;
            if (staff == null || staff.Closed) return;
            staff.OnClosed += () =>
            {
                if (!report.Closed && baseline != Cashiers()) finish(0);
            };
        }

        private void OpenWeeklyInventory(WeeklyStore store)
        {
            if (store == null) return;
            if (S.CanUseHomeWorkbench)
            {
                OpenWindow("本店库存", 1100, 780, w => BuildWorkbenchShopDetail(w.Content, w, store.Shop));
                return;
            }

            OpenWindow("本店库存", 660, 600, w =>
            {
                WeeklyHeading(w.Content, store.Name);
                var stock = store.Shop.Sim.Stock;
                var products = stock.Lines().Select(line => (id: line.Part.Id, line.Count))
                    .Concat(stock.GoodsLines().Select(line => (id: line.Key, Count: line.Value))).ToArray();
                if (products.Length == 0) WeeklyText(w.Content, Wt("库存为空"), 16, Ui.Dim);
                foreach (var product in products)
                {
                    var row = Ui.Row(w.Content, 30);
                    Ui.Size(WeeklyText(row, Wt(GameSession.WeeklyProductName(product.id)), 16), 0, 30, 1);
                    Ui.Size(WeeklyText(row, Wt("{0} 件", product.Count), 16, Ui.Dim, 30, TextAnchor.MiddleRight), 95);
                }
            });
        }

        private static void WeeklyStepper(Transform parent, string label, int value, int min, int max, int step, Action<int> change)
        {
            var row = Ui.Row(parent, 40);
            if (max >= 100) WeeklyButton(row, "−10", () => change(Math.Max(min, value - 10)), 65, enabled: value > min);
            WeeklyButton(row, "−", () => change(Math.Max(min, value - step)), 52, enabled: value > min);
            Ui.Size(WeeklyText(row, label, 23, Ui.Accent, 39, TextAnchor.MiddleCenter, true), 0, 39, 1);
            WeeklyButton(row, "+", () => change(Math.Min(max, value + step)), 52, enabled: value < max);
            if (max >= 100) WeeklyButton(row, "+10", () => change(Math.Min(max, value + 10)), 65, enabled: value < max);
        }

        private static string WeeklyActionDescription(WeeklyShopAction saved) => (WeeklyIssueKind)saved.kind switch
        {
            WeeklyIssueKind.Procurement => Wt("周五库存目标已设为 {0} 件。", saved.value),
            WeeklyIssueKind.StockAlert => Wt("库存低于 {0} 件时通知。", saved.value),
            WeeklyIssueKind.Expensive => Wt("已保存标价调整。"),
            WeeklyIssueKind.Queue => Wt("已更新收银人员或排班。"),
            _ => Wt("已保存营业时间。")
        };
    }
}
