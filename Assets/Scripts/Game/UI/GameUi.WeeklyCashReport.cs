using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Shop;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void BuildWeeklyOverview(Window w, WeeklyView view, WeeklyStore[] stores, WeeklyPlayerCash cash)
        {
            bool tight = cash.CashDays < 10;
            int problemCount = stores.Count(store => store.Unhandled > 0);
            int severe = stores.Count(store => store.Priority == 0);
            int openings = stores.Count(store => store.Period.Insufficient);
            Color ink = tight || severe > 0 ? Ui.Warn : problemCount > 0 ? WeeklyAmber : Ui.Good;
            Color paper = tight || severe > 0 ? WeeklyRedPaper : problemCount > 0 ? WeeklyAmberPaper : WeeklyGreenPaper;
            var headline = tight ? Wt("现金偏紧，先看固定开销")
                : severe > 0 ? Wt("{0} 家门店出现缺货问题", severe) : null;
            var top = Ui.Row(w.Content,77,8);
            Reading(top, UiIcon.Cash, WeeklyChangeTitle, WeeklyDelta(cash.CashChange), WeeklySign(cash.CashChange));
            Reading(top, UiIcon.Shop,"门店经营净额", WeeklyDelta(cash.City.OperatingNet), WeeklySign(cash.City.OperatingNet));
            Reading(top, UiIcon.Procurement, cash.LargestExpenseCategory==null ? "最大支出" : Wt("最大支出 · {0}", Wt(cash.LargestExpenseCategory)),
                cash.LargestExpenseCategory==null ? "—" : WeeklyMoney(cash.LargestExpense), Ui.Accent);
            string aside = tight ? WeeklyRunwayDays(cash)
                : problemCount > 0 ? Wt("{0} 家店里有 {1} 家待处理", stores.Length, problemCount)
                : openings > 0 ? Wt("{0} 家门店经营数据不足", openings) : Wt("经营平稳");
            string balances = Wt("现金 {0} → {1}", WeeklyMoney(cash.Wallet.OpeningBalance),WeeklyMoney(cash.Wallet.ClosingBalance));
            if (headline != null) WeeklyConclusion(w.Content,headline,balances,aside,ink,paper);
            else
            {
                var status = Ui.Row(w.Content,29,8);
                Ui.Size(WeeklyText(status,balances,16,Ui.Dim),0,29,1);
                Ui.Size(WeeklyText(status,aside,17,ink,29,TextAnchor.MiddleRight,true),0,29,1);
            }

            var columns = WeeklyColumns(w.Content, view.Narrow, "WeeklyOverviewColumns");
            var left = WeeklyStack(columns, "WeeklyMoneyColumn");
            BuildWeeklyCashMovement(left, w, view, stores, cash);
            BuildWeeklyRunway(left, cash);
            var right = WeeklyStack(columns, "WeeklyStoreColumn");
            BuildWeeklyStoreSummary(right, w, view, stores);
            BuildWeeklyOverviewTasks(right, w, view, stores, cash);
        }

        private void BuildWeeklyCashMovement(Transform parent, Window w, WeeklyView view, WeeklyStore[] stores, WeeklyPlayerCash cash)
        {
            var panel = WeeklyPanel(parent, "WeeklyCashMovement");
            WeeklyHeading(panel, Wt("钱从哪来、到哪去"));
            var amounts = new (string label, Money sum, Color? color)[]
            {
                (Wt("门店经营净额"), cash.City.OperatingNet, null),
                (Wt("任务奖励"), cash.Rewards, null),
                (Wt("个人开销"), cash.PersonalSpending, null),
                (Wt("投资"), cash.City.InvestmentNet, WeeklyBlue),
                (Wt("借贷利息"), cash.Interest, null)
            };
            double max = Math.Max(1, amounts.Select(row => Math.Abs((double)row.sum.Cents))
                .Concat(stores.Select(store => Math.Abs((double)store.Finance.OperatingNet.Cents))).Max());
            WeeklyMovementRow(panel, amounts[0].label, amounts[0].sum, max);
            if (stores.Length > 4)
                WeeklyButton(panel, view.StoresExpanded ? Wt("收起门店明细") : Wt("展开 {0} 家店（可滚动）", stores.Length),
                    () => { view.StoresExpanded = !view.StoresExpanded; w.Rebuild(); });
            if (stores.Length <= 4 || view.StoresExpanded)
            {
                Transform list = stores.Length > 4 && !view.Narrow ? Ui.Scroll(panel, 200) : panel;
                foreach (var store in stores)
                    WeeklyMovementRow(list, store.Name, store.Finance.OperatingNet, max, open: () => EnterWeeklyStore(w, view, store.Id));
            }
            foreach (var entry in amounts.Skip(1))
            {
                if (entry.sum == Money.Zero) continue;
                WeeklyMovementRow(panel, entry.label, entry.sum, max, entry.color);
                if (entry.color.HasValue) WeeklyText(panel, Wt("现金换成了资产，不算花掉。"), 15, WeeklyBlue, 20);
            }
            if (cash.Other != Money.Zero) WeeklyMovementRow(panel, Wt("其他收支"), cash.Other, max);
            if (cash.CashChange != cash.City.OperatingNet + cash.Rewards + cash.PersonalSpending + cash.City.InvestmentNet + cash.Interest + cash.Other)
                WeeklyText(panel, Wt("现金总变动含本金和划转，详见收支明细。"), 15, Ui.Dim, 20);
            WeeklyHeading(panel, WeeklyChangeTitle, WeeklyDelta(cash.CashChange), WeeklySign(cash.CashChange));
        }

        private static void WeeklyMovementRow(Transform parent, string label, Money value, double max, Color? color = null, Action open = null)
        {
            int height = open == null ? 27 : 36;
            var row = Ui.Row(parent, height, 6);
            if (open != null)
            {
                var button = WeeklyButton(row, label + " ›", open);
                Ui.Size(button, 188, height, 0);
                FitText(button.GetComponentInChildren<Text>(),14,15);
            }
            else Ui.Size(WeeklyText(row, label, 16), 188);
            var bar = Ui.Size(Ui.Rect(row, "WeeklyDivergingBar"), 0, height, 1);
            Ui.FlatPanel(bar, "Axis", Ui.FlatCardEdge).rectTransform.Anchor(.5f, .2f, .5f, .8f, 0, 0, -1, 0);
            float width = (float)Math.Min(.5, Math.Abs((double)value.Cents) / max / 2);
            if (width > 0)
                Ui.FlatPanel(bar, "Movement", color ?? WeeklySign(value)).rectTransform.Anchor(value.IsNegative ? .5f - width : .5f,
                    .29f, value.IsNegative ? .5f : .5f + width, .71f);
            Ui.Size(WeeklyText(row, WeeklyDelta(value), 16, color ?? WeeklySign(value), height, TextAnchor.MiddleRight), 112);
        }

        private static string WeeklyRunwayDays(WeeklyPlayerCash cash) => cash.CashDays > 30
            ? Wt("30 天以上") : Wt("约 {0} 天", Math.Floor(cash.CashDays));

        private static void BuildWeeklyRunway(Transform parent, WeeklyPlayerCash cash)
        {
            double days = cash.CashDays;
            Color ink = days < 10 ? Ui.Warn : days <= 20 ? WeeklyAmber : Ui.Good;
            bool unknown = !cash.HasFixedExpenses && cash.Wallet.ClosingBalance.IsPositive;
            var panel = WeeklyPanel(parent, "WeeklyCashSafety", unknown ? WeeklyPaper
                : days < 10 ? WeeklyRedPaper : days <= 20 ? WeeklyAmberPaper : WeeklyGreenPaper);
            WeeklyHeading(panel, Wt("现金安全"));
            if (!unknown) WeeklyText(panel, WeeklyRunwayDays(cash), 29, ink, 32, bold: true);
            if (!unknown)
            {
                var bar = Ui.FlatPanel(panel, "CashRunwayTrack", Ui.PanelBg2).rectTransform;
                Ui.Size(bar, -1, 9);
                Ui.FlatPanel(bar, "CashRunwayFill", ink).rectTransform.Anchor(0, 0, (float)Math.Min(1, days / 30), 1);
                WeeklyText(panel, Wt(days < 10 ? "现金偏紧，建议先看开销" : days <= 20 ? "注意控制固定开销" : "现金充足"), 16, ink);
            }
            WeeklyText(panel, unknown ? Wt("近 7 天没有可识别的固定开销记录。")
                : Wt("按每天约 {0} 的固定开销估算（以已记账的工资、房租、利息、个人开销为准，不含进货和投资）", WeeklyMoney(cash.DailyFixed)),
                15, Ui.Dim, 38);
        }

        private void BuildWeeklyStoreSummary(Transform parent, Window w, WeeklyView view, WeeklyStore[] stores)
        {
            var panel = WeeklyPanel(parent, "WeeklyMyStores");
            panel.GetComponent<VerticalLayoutGroup>().spacing = 3;
            var heading = Ui.Row(panel, 36);
            Ui.Size(WeeklyText(heading, Wt("我的门店 · {0} 家", stores.Length), 20, bold: true), 0, 34, 1);
            if (stores.Length > 0) WeeklyButton(heading, Wt("全部门店 ›"), () => EnterWeeklyStore(w, view, null), 144);
            if (stores.Length == 0) WeeklyText(panel, Wt("还没有自营门店。"), 16, Ui.Dim);
            var attention = stores.Where(store => store.Unhandled > 0).ToArray();
            foreach (var store in stores.Length <= 4 ? stores : attention.Take(5))
            {
                var row = WeeklyPanel(panel, "WeeklyStoreSummary_" + store.Id, Ui.FlatWell);
                row.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(6, 6, 2, 2);
                var line = Ui.Row(row, 36, 5);
                if (store.Shop != null && PCShopSell.Core.Home.RetailShopTypes.All.Contains(store.Shop.RetailKind))
                    ItemPortrait(line,OpeningKindPortrait(store.Shop.RetailKind),32);
                Ui.Size(WeeklyText(line, store.Name, 16, bold: true), 0, 34, 1);
                Ui.Size(WeeklyText(line, WeeklyMoney(store.Period.Sales), 15, align: TextAnchor.MiddleRight), 83);
                var change = store.Period.Sales - store.Period.PreviousSales;
                string delta = !store.Period.HasPriorPeriod ? Wt(S.EconomicReportPeriodDays == 7 ? "首周" : "首期")
                    : store.Period.PreviousSales.Cents == 0 ? WeeklyDelta(change)
                    : Wt(change.IsNegative ? "↓ {0:P0}" : change.IsPositive ? "↑ {0:P0}" : "{0:P0}",
                        Math.Abs(change.Cents) / (double)store.Period.PreviousSales.Cents);
                Ui.Size(WeeklyText(line, delta, 14, store.Period.HasPriorPeriod ? WeeklySign(change) : Ui.Dim, align: TextAnchor.MiddleRight), 76);
                WeeklyChip(line, WeeklyStoreState(store), WeeklyStoreInk(store), 104);
                WeeklyButton(line, "›", () => EnterWeeklyStore(w, view, store.Id), 36).Tip(Wt("查看门店周报"));
                var link = row.gameObject.AddComponent<Button>();
                link.targetGraphic = row.GetComponent<Image>();
                link.targetGraphic.raycastTarget = true;
                link.onClick.AddListener(() => EnterWeeklyStore(w, view, store.Id));
            }
            if (stores.Length <= 4) return;
            if (attention.Length > 5)
                WeeklyButton(panel, Wt("其余 {0} 家待处理 ›", attention.Length - 5),
                    () => EnterWeeklyStore(w, view, null, WeeklyShopFilter.Issues));
            var normal = stores.Where(store => store.Unhandled == 0 && !store.Period.Insufficient).ToArray();
            if (normal.Length > 0)
                WeeklyButton(panel, Wt("其余 {0} 家正常 · 合计营业额 {1} ›", normal.Length,
                        WeeklyMoney(Money.FromCents(normal.Sum(store => store.Period.Sales.Cents)))),
                    () => EnterWeeklyStore(w, view, null, WeeklyShopFilter.Normal));
            int missing = stores.Count(store => store.Period.Insufficient);
            if (missing > 0) WeeklyText(panel, Wt("{0} 家门店经营数据不足", missing), 15, Ui.Dim);
        }

        private void BuildWeeklyOverviewTasks(Transform parent, Window w, WeeklyView view, WeeklyStore[] stores, WeeklyPlayerCash cash)
        {
            var queue = stores.SelectMany(store => store.Period.Issues
                .Select(issue => (Store: store, Issue: issue, Done: store.Action(issue))))
                .OrderBy(row => row.Done != null).ThenBy(row => WeeklyIssuePriority(row.Issue.Kind))
                .ThenByDescending(row => row.Store.Period.Sales.Cents).ToArray();
            bool cashTask = cash.CashDays < 10;
            int total = queue.Length + (cashTask ? 1 : 0);
            int done = queue.Count(row => row.Done != null) + (cashTask && view.CashReviewed ? 1 : 0);
            var panel = WeeklyPanel(parent, "WeeklyOverviewTasks", WeeklyAmberPaper, WeeklyAmber);
            WeeklyHeading(panel, WeeklyTaskTitle, Wt("已处理 {0} / {1}", done, total));
            if (total == 0)
            {
                bool missing = stores.Any(store => store.Period.Insufficient);
                WeeklyText(panel, missing ? Wt("再营业 3 天后给出建议") : Wt(S.ReportCadence == PCShopSell.Core.Session.EconomicReportCadence.Weekly
                    ? "✓ 本周没有需要处理的问题" : "✓ 本期没有需要处理的问题"), 16, missing ? Ui.Dim : Ui.Good);
                return;
            }

            int visible = view.TasksExpanded ? total : Math.Min(3, total);
            if (cashTask && !view.CashReviewed) DrawCashTask();
            foreach (var item in queue.Take(visible))
            {
                DrawWeeklyTask(panel, Wt("{0} · {1}", item.Store.Name, WeeklyIssueTitle(item.Issue)), WeeklyIssueEvidence(item.Issue),
                    item.Done == null ? Wt("去处理") : Wt("查看"), item.Done != null,
                    () => EnterWeeklyStore(w, view, item.Store.Id, focus: item.Issue));
                visible--;
            }
            if (cashTask && view.CashReviewed) DrawCashTask();
            if (total > 3)
                WeeklyButton(panel, view.TasksExpanded ? Wt("收起事项") : Wt("还有 {0} 项 ▾", total - 3),
                    () => { view.TasksExpanded = !view.TasksExpanded; w.Rebuild(); });

            void DrawCashTask()
            {
                if (visible-- <= 0) return;
                DrawWeeklyTask(panel, Wt("现金偏紧"), Wt("按已记账的固定开销，现金可支撑{0}。", WeeklyRunwayDays(cash)),
                    view.CashReviewed ? Wt("查看") : Wt("看收支明细"), view.CashReviewed, () =>
                    {
                        view.CashReviewed = true;
                        view.Tab = WeeklyTab.Cash;
                        w.Rebuild();
                        WeeklyScrollTo(w, false);
                    }, Ui.Warn);
            }
        }

        private void BuildWeeklyCashDetails(Window w, WeeklyView view, WeeklyStore[] stores, WeeklyPlayerCash cash)
        {
            var totals = Ui.Row(w.Content,77,8);
            Reading(totals,UiIcon.Cash,"门店经营流入",WeeklyMoney(cash.City.OperatingIn),Ui.Good);
            Reading(totals,UiIcon.Procurement,"门店经营支出",WeeklyMoney(cash.City.OperatingOut),Ui.Warn);
            Reading(totals,UiIcon.Ledger,WeeklyChangeTitle,WeeklyDelta(cash.CashChange),WeeklySign(cash.CashChange));
            var columns = WeeklyColumns(w.Content, view.Narrow, "WeeklyCashDetailColumns");
            var left = WeeklyStack(columns, "WeeklyCashOperating");
            var operating = WeeklyPanel(left, "WeeklyOperating");
            WeeklyHeading(operating, Wt("门店经营"), WeeklyDelta(cash.City.OperatingNet), WeeklySign(cash.City.OperatingNet));
            if (stores.Length == 0) WeeklyText(operating, Wt("还没有自营门店。"), 16, Ui.Dim);
            if (stores.Length > 0)
            {
                StoreCashLine(operating, Wt("门店"), Wt("营业额"), Wt("其他收款"), Wt("经营支出"), Wt("净额"));
                Transform list = stores.Length > 6 && !view.Narrow ? Ui.Scroll(operating, 210) : operating;
                double peak = Math.Max(1, stores.Max(store=>Math.Max(store.Finance.OperatingIn.Cents,store.Finance.OperatingOut.Cents)));
                foreach (var store in stores)
                {
                    StoreCashLine(list, store.Name, WeeklyMoney(store.Finance.Sales),
                        WeeklyMoney(store.Finance.OperatingIn - store.Finance.Sales), WeeklyMoney(store.Finance.OperatingOut),
                        WeeklyDelta(store.Finance.OperatingNet), WeeklySign(store.Finance.OperatingNet));
                    var lanes = Ui.Size(Ui.Rect(list,"StoreInOut"),-1,21);
                    var inside = ScaleBar(lanes,"Receipts",(float)(store.Finance.OperatingIn.Cents/peak),Ui.Good);
                    ((RectTransform)inside.transform.parent).Anchor(0,.56f,1,1);
                    var outside = ScaleBar(lanes,"Payments",(float)(store.Finance.OperatingOut.Cents/peak),Ui.Warn);
                    ((RectTransform)outside.transform.parent).Anchor(0,0,1,.44f);
                }
            }
            if (cash.City.UnassignedOperatingIn != Money.Zero || cash.City.UnassignedOperatingOut != Money.Zero)
                WeeklyText(operating, Wt("未归属门店 · 收款 {0} · 支出 {1}", WeeklyMoney(cash.City.UnassignedOperatingIn),
                    WeeklyMoney(cash.City.UnassignedOperatingOut)), 15, Ui.Dim);

            var personal = WeeklyPanel(left, "WeeklyPersonal");
            WeeklyHeading(personal, Wt("个人"), WeeklyDelta(cash.PersonalNet), WeeklySign(cash.PersonalNet));
            SummaryAmount(personal, Wt("任务奖励"), cash.Rewards);
            SummaryAmount(personal, Wt("个人开销"), cash.PersonalSpending);
            Money otherPersonal = cash.PersonalNet - cash.Rewards - cash.PersonalSpending;
            if (otherPersonal != Money.Zero) SummaryAmount(personal, Wt("其他个人变动"), otherPersonal);
            Money historical = cash.City.HistoricalNet - cash.HistoricalRewards;
            if (historical != Money.Zero) SummarySection(left, "WeeklyHistorical", Wt("其他收支"), historical);

            var right = WeeklyStack(columns, "WeeklyCashOther");
            SummarySection(right, "WeeklyInvestment", Wt("投资（资产转换）"), cash.City.InvestmentNet, WeeklyBlue, WeeklyBluePaper);
            var loan = SummarySection(right, "WeeklyLoans", Wt("借贷 · 利息"), cash.Interest);
            if (cash.FinancingPrincipal != Money.Zero)
                SummaryAmount(loan, Wt("本金变动（不计入收支）"), cash.FinancingPrincipal);
            var transfer = SummarySection(right, "WeeklyTransfers", Wt("内部划转（不计入收支）"), cash.City.InternalNet);
            if (cash.Wallet.InternalIn != Money.Zero || cash.Wallet.InternalOut != Money.Zero)
                WeeklyText(transfer, Wt("转入 {0} · 转出 {1}", WeeklyMoney(cash.Wallet.InternalIn), WeeklyMoney(cash.Wallet.InternalOut)), 16, Ui.Dim);
            var change = SummarySection(right, "WeeklyWalletChange", WeeklyChangeTitle, cash.CashChange);
            WeeklyText(change, Wt("期初 {0} → 期末 {1}", WeeklyMoney(cash.Wallet.OpeningBalance),
                WeeklyMoney(cash.Wallet.ClosingBalance)), 17, Ui.Dim);

            var note = WeeklyPanel(w.Content, "WeeklyInventoryNote", WeeklyBluePaper, WeeklyBlue);
            var noteRow = Ui.Row(note, 39);
            Ui.Size(WeeklyText(noteRow, Wt("进货付款当天计入支出，货还在库里没卖完，支出大不代表亏钱。"), 16, WeeklyBlue, 39), 0, 39, 1);
            WeeklyButton(noteRow, Wt("去看库存"), () => OpenWeeklyInventory(stores.FirstOrDefault(store => store.Id == view.ShopId)
                ?? stores.FirstOrDefault(store => store.Shop == S.CurrentShop) ?? stores.FirstOrDefault()), 135, enabled: stores.Length > 0);
        }

        private static void StoreCashLine(Transform parent, string name, string sales, string other, string expense, string net, Color? ink = null)
        {
            var row = Ui.Row(parent, 28, 4);
            Ui.Size(WeeklyText(row, name, 16), 0, 28, 2);
            Amount(sales);
            Amount(other);
            Amount(expense);
            Amount(net, ink);
            void Amount(string value, Color? color = null) =>
                Ui.Size(WeeklyText(row, value, 15, color, align: TextAnchor.MiddleRight), 0, 28, 1);
        }

        private static RectTransform SummarySection(Transform parent, string name, string title, Money value, Color? ink = null, Color? paper = null)
        {
            var panel = WeeklyPanel(parent, name, paper);
            WeeklyHeading(panel, title, WeeklyDelta(value), ink ?? WeeklySign(value));
            return panel;
        }

        private static void SummaryAmount(Transform parent, string label, Money value)
        {
            var row = Ui.Row(parent, 27);
            Ui.Size(WeeklyText(row, label, 16), 0, 27, 1);
            Ui.Size(WeeklyText(row, WeeklyDelta(value), 16, WeeklySign(value), align: TextAnchor.MiddleRight), 120);
        }
    }
}
