using System;
using System.Linq;
using NUnit.Framework;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;

namespace PCShopSell.Tests
{
    public sealed class CityFinanceTests
    {
        [Test]
        public void PeriodCashSummaryClosesBeforeTheNewWeekAndReconcilesTransfers()
        {
            var ledger = new Ledger(Money.FromYuan(1000));
            var from = new GameDate(7);
            var to = new GameDate(13);
            ledger.Credit(new GameDate(6), "零售", Money.FromYuan(200));
            ledger.Credit(from, "打工", Money.FromYuan(150));
            ledger.ForceDebit(to, "工资", Money.FromYuan(80));
            ledger.ForceDebit(to, "企业周转金", Money.FromYuan(20));
            ledger.ForceDebit(new GameDate(14), "房租", Money.FromYuan(100));

            var report = FinanceReport.CashSummary(ledger, from, to);
            Assert.AreEqual(Money.FromYuan(1200), report.OpeningBalance);
            Assert.AreEqual(Money.FromYuan(150), report.Income);
            Assert.AreEqual(Money.FromYuan(80), report.Expense);
            Assert.AreEqual(Money.FromYuan(-20), report.InternalNet);
            Assert.AreEqual(Money.FromYuan(1250), report.ClosingBalance);
        }

        [Test]
        public void WalletReportIgnoresCompanyCashAndSeparatesFinancingAndTransfers()
        {
            var from = new GameDate(7);
            var to = new GameDate(13);
            Money Amount(long yuan) => Money.FromYuan(yuan);
            var ledger = new Ledger();
            ledger.Restore(Amount(1100), new[]
            {
                new LedgerEntry(from, "打工", Amount(100), null, Amount(1100)),
                new LedgerEntry(from, "零售", Amount(500), null, Amount(1100), cashAccountId: "company"),
                new LedgerEntry(from, "贷款到账", Amount(300), null, Amount(1400)),
                new LedgerEntry(to, "银行存入", Amount(-50), null, Amount(1350)),
                new LedgerEntry(to, "银行取出", Amount(50), null, Amount(1400)),
                new LedgerEntry(to.AddDays(1), "工资", Amount(-70), null, Amount(1400), cashAccountId: "company"),
                new LedgerEntry(to.AddDays(1), "偿还贷款", Amount(-300), null, Amount(1100))
            });

            var report = FinanceReport.CashSummary(ledger, from, to);
            Assert.AreEqual(Amount(1000), report.OpeningBalance);
            Assert.AreEqual(Amount(1400), report.ClosingBalance);
            Assert.AreEqual(Amount(400), report.Income);
            Assert.AreEqual(Amount(300), report.FinancingIn);
            Assert.AreEqual(Amount(50), report.InternalIn);
            Assert.AreEqual(Amount(50), report.InternalOut);
        }

        [Test]
        public void PlayerIncomeRecognizesOldWagesRentAndDividendsWithoutCountingPrincipal()
        {
            using var session = GameSessionTests.Make(200000);
            var date = session.Clock.Today;
            session.Ledger.Credit(date, "店长工资", Money.FromYuan(200), attribution: LedgerAttribution.ForAsset("company"));
            session.Ledger.Credit(date, "物业租金", Money.FromYuan(250), attribution: LedgerAttribution.ForAsset("home"));
            session.Ledger.Credit(date, "股票分红", Money.FromYuan(60), attribution: LedgerAttribution.ForAsset("stock"));
            session.Ledger.Credit(date, "贷款到账", Money.FromYuan(1000));
            session.Ledger.Credit(date, "银行取出", Money.FromYuan(300));
            session.Ledger.Credit(date, "进货退款", Money.FromYuan(200));
            session.Ledger.ForceDebit(date, "贷款利息", Money.FromYuan(80));

            var before = session.Ledger.Balance;
            int entryCount = session.Ledger.Entries.Count;
            var save = session.CreateSave();
            Assert.That(session.Ledger.Balance, Is.EqualTo(before), "保存不应触发任务奖励");
            Assert.That(session.Ledger.Entries.Count, Is.EqualTo(entryCount));
            using var loaded = GameSession.Load(session.City, save);
            Assert.That(loaded.Ledger.Balance, Is.EqualTo(before));
            var cash = loaded.WorkbenchPersonalCash(date, date);
            Assert.AreEqual(Money.FromYuan(510), cash.income);
            Assert.AreEqual(Money.FromYuan(80), cash.expense);
        }

        [Test]
        public void FastFoodPriceSnapshotsMatchFixedMenuPrices()
        {
            using var session = GameSessionTests.Make(200000);
            session.EventsEnabled = false;
            int group = System.Array.IndexOf(GameSession.PriceGroups, GameSession.FastFoodBusiness);
            double menuPrice = GameSession.FastFoodMenu.Average(item => (double)item.Price.Cents);
            Assert.That(group, Is.GreaterThanOrEqualTo(0));
            Assert.AreEqual(menuPrice, session.CurrentMarketPriceSnapshot.Prices[group]);

            session.Clock.Restore(new GameDate(10), 23 * 60 + 59);
            session.Clock.Advance(1);
            Assert.AreEqual(menuPrice, session.PriceDays.Last().Prices[group]);
        }

        [Test]
        public void ManagedStoreHistorySurvivesLaterSettlementClosureAndReload()
        {
            using var session = GameSessionTests.Make(200000);
            session.EventsEnabled = false;
            session.Clock.Restore(new GameDate(40), 23 * 60 + 59);
            var save = session.CreateSave();
            save.business.Ventures = new[]
            {
                new ManagedVenture
                {
                    Kind = "flowers", PlaceId = "tea", OpenDay = 0, LastSettledDay = 40, ReserveCents = 500000,
                    FinanceDays = new[] { new VentureFinanceDay { Day = 1, SalesCents = 10000, WageCents = 1500 } }
                }
            };
            using var loaded = GameSession.Load(session.City, save);
            loaded.EventsEnabled = false;
            loaded.Clock.Advance(1);
            Assert.True(loaded.CloseVenture("tea"));
            using var reopened = GameSession.Load(loaded.City, loaded.CreateSave());
            var report = reopened.AssetStoreReports(new GameDate(1), new GameDate(1)).Single(r => r.Id == "tea");
            Assert.AreEqual(10000, report.IncomeCents);
            Assert.AreEqual(1500, report.ExpenseCents);
            Assert.False(report.IncompleteHistory);
        }

        [Test]
        public void EconomicReportDefaultsToWeeklyAndKeepsRecordingWhenPopupIsDisabled()
        {
            using (var session = GameSessionTests.Make(200000))
            {
                session.EventsEnabled = false;
                session.Clock.Restore(new GameDate(6), 23 * 60 + 59);
                session.Clock.Advance(1);
                Assert.True(session.EconomicReportPending);

                session.SetEconomicReportCadence(null);
                session.Clock.Restore(new GameDate(13), 23 * 60 + 59);
                session.Clock.Advance(1);
                Assert.False(session.EconomicReportPending);
                Assert.AreEqual(14, session.PriceDays.Last().Day);
                using (var loaded = GameSession.Load(session.City, session.CreateSave()))
                {
                    Assert.False(loaded.EconomicReportAutomatic);
                    loaded.SetEconomicReportCadence(EconomicReportCadence.Biweekly);
                    loaded.Clock.Restore(new GameDate(20), 23 * 60 + 59);
                    loaded.Clock.Advance(1);
                    Assert.False(loaded.EconomicReportPending);
                    loaded.Clock.Restore(new GameDate(27), 23 * 60 + 59);
                    loaded.Clock.Advance(1);
                    Assert.True(loaded.EconomicReportPending);
                }
            }
        }

        [Test]
        public void OperatingCashExcludesLoanAndInternalTransfers()
        {
            var day = new GameDate(0); var ledger = new Ledger(Money.FromYuan(1000));
            ledger.Credit(day, "零售", Money.FromYuan(1000), attribution: LedgerAttribution.ForShop("shop-a"));
            ledger.TryDebit(day, "进货", Money.FromYuan(600), attribution: LedgerAttribution.ForShop("shop-a"));
            ledger.TryDebit(day, "工资", Money.FromYuan(100), attribution: LedgerAttribution.ForShop("shop-a"));
            ledger.Credit(day, "贷款到账", Money.FromYuan(5000));
            ledger.Credit(day, "企业资金转回", Money.FromYuan(2000));
            var combined = FinanceReport.CitySummary(ledger, day, day);
            var shop = FinanceReport.CitySummary(ledger, day, day, "shop-a");
            Assert.AreEqual(Money.FromYuan(300), combined.OperatingNet);
            Assert.AreEqual(Money.FromYuan(300), shop.OperatingNet);
            Assert.AreEqual(Money.FromYuan(5000), combined.FinancingNet);
            Assert.AreEqual(Money.FromYuan(2000), combined.InternalNet);
            Assert.AreEqual(5, ledger.Entries.Count, "Reading reports does not add transactions.");
        }

        [Test]
        public void ASettledSourceRemainsIdempotentAfterLedgerRestore()
        {
            var day = new GameDate(0); var ledger = new Ledger(Money.FromYuan(100));
            var source = LedgerAttribution.ForShop("shop-a", "wage:employee:0", "工资");
            Assert.IsTrue(ledger.TryDebit(day, "工资", Money.FromYuan(100), attribution: source));
            var saved = ledger.Entries.ToArray(); var balance = ledger.Balance;
            ledger.Restore(balance, saved);
            Assert.IsTrue(ledger.TryDebit(day, "工资", Money.FromYuan(100), attribution: source));
            Assert.AreEqual(balance, ledger.Balance);
            Assert.AreEqual(1, ledger.Entries.Count);
            Assert.Throws<InvalidOperationException>(() => ledger.ForceDebit(day, "工资", Money.FromYuan(101), attribution: source));
        }

        [Test]
        public void FailedPaymentDoesNotClaimItsSource()
        {
            var ledger = new Ledger(); var day = new GameDate(0);
            var source = LedgerAttribution.ForShop("shop-a", "purchase:1");
            Assert.IsFalse(ledger.TryDebit(day, "进货", Money.FromYuan(10), attribution: source));
            Assert.IsFalse(ledger.HasSource("purchase:1"));
            ledger.Credit(day, "贷款到账", Money.FromYuan(10));
            Assert.IsTrue(ledger.TryDebit(day, "进货", Money.FromYuan(10), attribution: source));
        }

        [Test]
        public void LegacyMemoNeverInventsShopOwnership()
        {
            var ledger = new Ledger(); var day = new GameDate(0);
            ledger.Restore(Money.FromYuan(100), new[] { new LedgerEntry(day, "零售", Money.FromYuan(100), "我的电脑店 shop-a", Money.FromYuan(100)) });
            Assert.AreEqual(Money.FromYuan(100), FinanceReport.CitySummary(ledger, day, day).OperatingNet);
            Assert.AreEqual(Money.Zero, FinanceReport.CitySummary(ledger, day, day, "shop-a").OperatingNet);
            Assert.IsNull(ledger.Entries[0].ShopId);
        }
    }
}
