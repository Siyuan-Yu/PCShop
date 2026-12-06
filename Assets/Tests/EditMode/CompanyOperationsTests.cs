using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;

namespace PCShopSell.Tests
{
    public sealed class CompanyOperationsTests
    {
        private static GameSession Ready()
        {
            var session = CompanyWellbeingRegressionTests.Ready();
            session.Flags.Add("tutorial:opening-guides-finished");
            return session;
        }

        private static CompanyGovernance SetStockholding(GameSession session, string ticker, long shares, bool control)
        {
            var governance = session.GovernanceOf(ticker);
            governance.Holders = new[]
            {
                new CompanyShareholder { OwnerId = GameSession.PlayerShareholderId, Shares = shares },
                new CompanyShareholder { OwnerId = "capital_qing", Shares = governance.TotalShares - shares }
            };
            session.StockState(ticker).Units = shares;
            governance.ControllerId = control ? GameSession.PlayerShareholderId : "capital_qing";
            return governance;
        }

        [Test]
        public void AppointmentAndTakeoverThresholdsAreDistinctFromStockOwnership()
        {
            using var s = Ready();
            var g = SetStockholding(s, "rival_pc", 10000, false);
            Assert.That(s.CompanyRoleOf(g), Is.EqualTo(CompanyRole.Shareholder));
            long onePercent = (g.TotalShares + 99) / 100;
            g.Holders[0].Shares = onePercent;
            Assert.That(s.CompanySharesToThreshold(g, 1), Is.Zero);
            g.Holders[0].Shares = (g.TotalShares + 19) / 20;
            g.PlayerDirector = true;
            g.Trust = 59;
            Assert.That(s.CompanyRoleOf(g), Is.EqualTo(CompanyRole.Shareholder));
            g.Trust = 60;
            Assert.That(s.CompanyRoleOf(g), Is.EqualTo(CompanyRole.Director));
            g.Holders[0].Shares = g.TotalShares / 2;
            Assert.That(s.CompanySharesToThreshold(g, 50), Is.EqualTo(1));
            g.Holders[0].Shares++;
            Assert.That(s.CompanySharesToThreshold(g, 50), Is.Zero);
            Assert.That(s.CompanyRoleOf(g), Is.EqualTo(CompanyRole.Director));
        }

        [Test]
        public void BudgetSplitsRemainWholeAndSumToOneHundred()
        {
            var initial = new[] { 30, 15, 35, 20 };
            foreach (int index in Enumerable.Range(0, 4))
            foreach (int value in Enumerable.Range(0, 101))
            {
                var result = GameSession.RedistributeCompanyBudget(initial, index, value);
                Assert.That(result.Sum(), Is.EqualTo(100));
                Assert.That(result[index], Is.EqualTo(value));
                Assert.That(result, Is.All.InRange(0, 100));
            }
            Assert.That(GameSession.RedistributeCompanyBudget(new[] { 100, 0, 0, 0 }, 0, 45).Sum(), Is.EqualTo(100));
        }

        [Test]
        public void MonthClosePaysAtMostAvailableCashAndDoesNotPayTwice()
        {
            using var s = Ready();
            var stock = s.StockState("rival_pc");
            var g = SetStockholding(s, stock.Id, s.GovernanceOf(stock.Id).TotalShares * 3 / 4, true);
            s.Clock.Restore(new GameDate(30), 0);
            stock.YesterdayRevenueCents = 20_000;
            stock.YesterdayProfitCents = 10_000;
            g.CashCents = 71_000;
            g.MonthRevenue = 800_000;
            g.MonthProfit = 400_000;
            g.BrandPower = 10;
            Assert.True(s.SetCompanyBudget(g.Ticker, 0, 0, 100, 0));
            Assert.True(s.SetCompanyDraw(g.Ticker, 5));
            long available = s.PreviewCompanyDraw(g, g.MonthRevenue, g.MonthProfit, 5);
            Assert.That(available, Is.LessThanOrEqualTo(40_000));
            Assert.That(s.PreviewCompanyDraw(g, g.MonthRevenue, -10_000, 5), Is.Zero);
            Assert.That(s.PreviewCompanyDraw(g, g.MonthRevenue, 1_000, 5), Is.EqualTo(600));
            var close = typeof(GameSession).GetMethod("SettleCompanyBudgetMonth", BindingFlags.Instance | BindingFlags.NonPublic);
            close.Invoke(s, new object[] { 30 });
            long settled = s.Ledger.Balance.Cents;
            Assert.That(g.MonthlyReport.Draw, Is.EqualTo(available));
            Assert.That(g.BrandPower, Is.EqualTo(8.5).Within(.0001));
            close.Invoke(s, new object[] { 30 });
            Assert.That(s.Ledger.Balance.Cents, Is.EqualTo(settled));
        }

        [Test]
        public void RequiredMeetingResumesAtSavedStepAndSettlesOnce()
        {
            using var s = Ready();
            var g = SetStockholding(s, "rival_pc", 750000, true);
            s.EventsEnabled = true;
            var day = s.CompanyAnnualMeetingDate(g, 1);
            Assert.That(day.Day, Is.InRange(15, 21));
            s.Clock.Restore(day, 539);
            Assert.False(s.TryRaiseAnnualMeeting());
            s.Clock.Restore(day.AddDays(1), 540);
            Assert.True(s.TryRaiseAnnualMeeting());
            Assert.That(s.MandatoryCompanyMeeting, Is.SameAs(g));
            Assert.True(s.AdvanceCompanyMeeting(g));
            Assert.True(s.AdvanceCompanyMeeting(g));
            g.MeetingState.SelectedSpeech = CompanyMeetingSpeech.Growth;
            s.Player.Energy = 14;
            Assert.False(s.ChooseCompanyMeetingSpeech(g, CompanyMeetingSpeech.Growth));
            Assert.True(s.ChooseCompanyMeetingSpeech(g, CompanyMeetingSpeech.Skip));
            using var loaded = CompanyWellbeingRegressionTests.Reload(s);
            var restored = loaded.MandatoryCompanyMeeting;
            Assert.That(restored.MeetingState.Step, Is.EqualTo(3));
            Assert.That(restored.MeetingState.SelectedSpeech, Is.EqualTo(CompanyMeetingSpeech.Growth));
            double energy = loaded.Player.Energy;
            Assert.True(loaded.CompleteCompanyAnnualMeeting(restored));
            Assert.False(loaded.CompleteCompanyAnnualMeeting(restored));
            Assert.That(restored.LastMeetingYear, Is.EqualTo(1));
            Assert.That(loaded.Player.Energy, Is.EqualTo(energy));
        }

        [Test]
        public void ControlledCompaniesHaveSeparateMeetingDatesAndFullOwnershipIsExempt()
        {
            using var s = Ready();
            var companies = s.GovernanceCompanies.Where(s.CompanyHasPublicShares).Take(4).ToArray();
            Assert.That(companies.Length, Is.EqualTo(4));
            foreach (var company in companies)
                SetStockholding(s, company.Ticker, company.TotalShares * 3 / 4, true);
            var days = companies.Select(g => s.CompanyAnnualMeetingDate(g, 1).Day).ToArray();
            Assert.That(days, Is.All.InRange(15, 21));
            Assert.That(days.Distinct().Count(), Is.EqualTo(companies.Length));
            SetStockholding(s, companies[0].Ticker, companies[0].TotalShares, true);
            Assert.False(s.CompanyCanMeet(companies[0]));
        }

        [Test]
        public void MissedControllerMeetingSettlesAfterGraceButOptionalMeetingDoesNot()
        {
            using var s = Ready();
            var mandatory = SetStockholding(s, "rival_pc", 750000, true);
            var optional = s.GovernanceCompanies.First(g => g != mandatory && s.CompanyHasPublicShares(g));
            SetStockholding(s, optional.Ticker, optional.TotalShares / 30, false);
            var day = GameDate.FromYmd(1, 12, 25);
            s.Clock.Restore(day, 540);
            int trust = mandatory.Trust;
            var daily = typeof(GameSession).GetMethod("DayCompanyMeetings", BindingFlags.Instance | BindingFlags.NonPublic);
            daily.Invoke(s, new object[] { day });
            Assert.That(mandatory.Meetings.Single().Missed, Is.True);
            Assert.That(mandatory.Trust, Is.EqualTo(trust - 2));
            Assert.That(optional.Meetings, Is.Empty);
            daily.Invoke(s, new object[] { day });
            Assert.That(mandatory.Trust, Is.EqualTo(trust - 2));
        }

        [Test]
        public void LegacySaveUsesFormerPayoutAndDoesNotOpenADecemberMeetingOnLoad()
        {
            using var s = Ready();
            s.Clock.Restore(GameDate.FromYmd(2, 12, 17), 700);
            var old = s.CreateSave();
            old.companyGovernanceVersion = 1;
            using var loaded = GameSession.Load(s.City, old);
            var g = loaded.GovernanceOf("rival_pc");
            CollectionAssert.AreEqual(new[] { 30, 20, 25, 25 }, g.Budget);
            Assert.That(g.DrawPercent, Is.Zero);
            Assert.That(g.LastMeetingYear, Is.EqualTo(2));
        }
    }
}
