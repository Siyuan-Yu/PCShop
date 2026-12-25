using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;

namespace PCShopSell.Tests
{
    public sealed class WeeklyShopReportTests
    {
        private static WeeklyShopDay Day(int date, int visits = 8, int sales = 4, int stockouts = 0, int expensive = 0,
            int queue = 0, int closed = 0, params WeeklyProductDay[] products) =>
            new WeeklyShopDay { day = date, opened = true, visits = visits, sales = sales, stockouts = stockouts,
                expensive = expensive, impatient = queue, closed = closed, closedInHours = closed, products = products };

        [Test]
        public void FullTablesAreNotAnInventoryShortage()
        {
            var day = Day(2, visits: 16, sales: 6);
            day.noTable = 12;
            day.reservations = 2;
            var report = WeeklyShopReport.Aggregate(new[] { Day(0), Day(1), day }, 0, 2,
                new Dictionary<int, (Money, Money)>());
            Assert.AreEqual(WeeklyDayStatus.FullTables, report.Days[2].Status);
            Assert.AreEqual(12, report.Days[2].Lost);
            Assert.AreEqual(2, report.Days[2].Activity.reservations);
            Assert.IsEmpty(report.Issues);
        }

        [Test]
        public void CapacityAndStockRemainSeparateWhenBothCauseLosses()
        {
            var crowded = Day(0, visits: 119, sales: 21, stockouts: 7);
            crowded.noTable = 89;
            var shortOnRice = Day(1, visits: 90, sales: 15, stockouts: 47);
            shortOnRice.noTable = 28;
            var report = WeeklyShopReport.Aggregate(new[] { crowded, shortOnRice }, 0, 1,
                new Dictionary<int, (Money, Money)>());
            Assert.AreEqual(WeeklyDayStatus.FullTables, report.Days[0].Status);
            Assert.AreEqual(96, report.Days[0].Lost);
            Assert.AreEqual(WeeklyDayStatus.Stockout, report.Days[1].Status);
            Assert.AreEqual(75, report.Days[1].Lost);
        }

        [Test]
        public void DepletionAfterAReceiptCreatesStockActionsAndSelectsTheFirstProblemDay()
        {
            var friday = new WeeklyProductDay { productId = "jacket", received = 34, remaining = 10, sold = 24 };
            var saturday = new WeeklyProductDay { productId = "jacket", remaining = 1, sold = 9 };
            var sunday = new WeeklyProductDay { productId = "jacket", sold = 1, stockouts = 25 };
            var days = new[] { Day(4, products: new[] { friday }), Day(5, products: new[] { saturday }), Day(6, stockouts: 29, products: new[] { sunday }) };
            var cash = new Dictionary<int, (Money, Money)> { [6] = (Money.FromYuan(100), Money.Zero) };
            var report = WeeklyShopReport.Aggregate(days, 0, 6, cash);
            Assert.That(report.Days[0].Status, Is.EqualTo(WeeklyDayStatus.Missing));
            Assert.That(report.Days[5].Status, Is.EqualTo(WeeklyDayStatus.TightStock));
            Assert.That(report.Days[6].Status, Is.EqualTo(WeeklyDayStatus.Stockout));
            Assert.That(report.DefaultDay, Is.EqualTo(5));
            Assert.That(report.Issues.Select(issue => issue.Kind), Is.EqualTo(new[] { WeeklyIssueKind.Procurement, WeeklyIssueKind.StockAlert }));
            Assert.That(report.Issues[0].Date, Is.EqualTo(5));
            Assert.That(report.Issues[0].Count, Is.EqualTo(25));
            Assert.That(report.Issues[0].SuggestedTarget, Is.EqualTo(59));
            var withAlert = WeeklyShopReport.Aggregate(days, 0, 6, cash, _ => 5);
            Assert.That(withAlert.Issues.Select(issue => issue.Kind), Is.EqualTo(new[] { WeeklyIssueKind.Procurement }));
        }

        [Test]
        public void StoreWideLossesAndMissingDisplaysDoNotInflateIndividualPurchaseAdvice()
        {
            var sales = new WeeklyProductDay { productId = "cpu0", sold = 1, received = 1, displayMisses = 7 };
            var days = new[] { Day(0, stockouts: 99, products: new[] { sales }), Day(1), Day(2) };
            var cash = new Dictionary<int, (Money, Money)>();
            Assert.IsFalse(WeeklyShopReport.Aggregate(days, 0, 6, cash).Issues.Any(i => i.Kind == WeeklyIssueKind.Procurement));
            sales.stockouts = 2;
            var issue = WeeklyShopReport.Aggregate(days, 0, 6, cash).Issues.Single(i => i.Kind == WeeklyIssueKind.Procurement);
            Assert.That(issue.Count, Is.EqualTo(2));
            Assert.That(issue.SuggestedTarget, Is.EqualTo(2));
        }

        [Test]
        public void MissingDaysDoNotTriggerAdviceAndPriorCashIsKept()
        {
            var cash = new Dictionary<int, (Money, Money)>
            {
                [5] = (Money.FromYuan(300), Money.Zero),
                [7] = (Money.FromYuan(400), Money.FromYuan(200))
            };
            var report = WeeklyShopReport.Aggregate(new[] { Day(7, stockouts: 19), Day(8, queue: 4) }, 7, 13, cash);
            Assert.That(report.Issues, Is.Empty);
            Assert.That(report.Insufficient, Is.True);
            Assert.That(report.HasPriorPeriod, Is.True);
            Assert.That(report.PreviousSales, Is.EqualTo(Money.FromYuan(300)));
            Assert.That(report.Sales, Is.EqualTo(Money.FromYuan(400)));
            Assert.That(report.Days[6].Status, Is.EqualTo(WeeklyDayStatus.Missing));
        }

        [Test]
        public void PriceThresholdUsesItsShareOfAllLossesAndCheckoutAndHoursAreIndependent()
        {
            var cash = new Dictionary<int, (Money, Money)>();
            var below = new[] { Day(1, expensive: 3), Day(2, stockouts: 6, queue: 2), Day(3, closed: 2) };
            var report = WeeklyShopReport.Aggregate(below, 0, 6, cash);
            Assert.That(report.Issues.Select(issue => issue.Kind), Is.EqualTo(new[] { WeeklyIssueKind.Queue, WeeklyIssueKind.Closed }));
            below[1].stockouts--;
            report = WeeklyShopReport.Aggregate(below, 0, 6, cash);
            Assert.That(report.Issues.Select(issue => issue.Kind), Is.EqualTo(new[] { WeeklyIssueKind.Expensive, WeeklyIssueKind.Queue, WeeklyIssueKind.Closed }));
        }

        [Test]
        public void RunwayUsesFixedCostsAndKeepsPrincipalAndTransfersOutOfSpending()
        {
            var ledger = new Ledger(Money.FromYuan(1000));
            var day = new GameDate(6);
            ledger.ForceDebit(day, "工资", Money.FromYuan(70), "");
            ledger.ForceDebit(day, "房租", Money.FromYuan(70), "");
            ledger.ForceDebit(day, "餐饮", Money.FromYuan(140), "");
            ledger.ForceDebit(day, "贷款利息", Money.FromYuan(70), "");
            ledger.ForceDebit(day, "进货", Money.FromYuan(200), "");
            ledger.ForceDebit(day, "指数投资", Money.FromYuan(100), "");
            ledger.ForceDebit(day, "偿还贷款", Money.FromYuan(100), "");
            ledger.ForceDebit(day, "银行存入", Money.FromYuan(20), "");

            var report = FinanceReport.WeeklyCash(ledger, new GameDate(0), day, 0);
            Assert.That(report.DailyFixed, Is.EqualTo(Money.FromYuan(50)));
            Assert.That(report.Interest, Is.EqualTo(Money.FromYuan(-70)));
            Assert.That(report.FinancingPrincipal, Is.EqualTo(Money.FromYuan(-100)));
            Assert.That(report.City.InternalNet, Is.EqualTo(Money.FromYuan(-20)));
            Assert.That(report.CashChange, Is.EqualTo(Money.FromYuan(-770)));
        }
    }
}
