using System;
using System.Linq;

namespace PCShopSell.Core.Session
{
    public enum CompanyRole { None, Shareholder, Director, Controller }
    public enum CompanyManagerSpecialty { Marketing, Research, Finance }
    public enum CompanyMeetingSpeech { Skip, Stability, Growth, ReturnToShareholders }
    public enum CompanyMeetingProposal { None, MoreDividends, ReplaceManager }

    [Serializable]
    public sealed class CompanyMonthReport
    {
        public int Month, Trust;
        public long Revenue, Profit, Marketing, Research, Reserve, Dividend, Draw, Cash, Valuation;
        public double BrandGain, ResearchGain;
        public CompanyMonthReport Copy() => (CompanyMonthReport)MemberwiseClone();
    }

    [Serializable]
    public sealed class CompanyMeetingState
    {
        public int Year, Step, Review, TrustChange, ProposalId, SettledDay;
        public bool Required, ProfitPassed, StaffPassed, PayoutPassed, ReviewsPay, SpeechSucceeded, Dissent, Missed, ProposalPassed, RaisedObjection;
        public CompanyMeetingSpeech Speech;
        public CompanyMeetingSpeech SelectedSpeech = CompanyMeetingSpeech.Stability;
        public CompanyMeetingProposal Proposal;
        public long Revenue, Profit, Dividends, SharePrice;
        public int TrustSinceLastYear, IndustryRank;
        public double StockChange;
        public CompanyMeetingState Copy() => (CompanyMeetingState)MemberwiseClone();
    }

    public sealed partial class CompanyGovernance
    {
        public int BudgetMarketing = 30, BudgetResearch = 15, BudgetReserve = 35, PayoutPercent = 20;
        public bool BudgetConfirmed;
        public double BrandPower, ResearchPower;
        public int DrawPercent, LastDrawMonth = -1, LastMeetingYear, MeetingDateYear, MeetingDateDay;
        public int LastMeetingNoticeYear, LastMeetingSoonYear, LegacyQuarterUntilDay;
        public CompanyManagerSpecialty GmSpecialty;
        public int ManagerReviewDay = -1;
        public long MonthRevenue, MonthProfit, QuarterDividendBudget, PlayerDividendTotal, PlayerLastDividend;
        public long YearRevenue, YearProfit, YearDividends, YearDistributable, PreviousYearProfit;
        public int YearOpeningTrust = 60;
        public CompanyMonthReport MonthlyReport;
        public CompanyMonthReport[] MonthlyHistory = Array.Empty<CompanyMonthReport>();
        public CompanyMeetingState MeetingState;
        public CompanyMeetingState[] Meetings = Array.Empty<CompanyMeetingState>();

        public int[] Budget => new[] { BudgetMarketing, BudgetResearch, BudgetReserve, PayoutPercent };
        private void CopyOperationsTo(CompanyGovernance copy)
        {
            copy.MeetingState = MeetingState?.Copy();
            copy.Meetings = (Meetings ?? Array.Empty<CompanyMeetingState>()).Select(m => m.Copy()).ToArray();
            copy.MonthlyReport = MonthlyReport?.Copy();
            copy.MonthlyHistory = (MonthlyHistory ?? Array.Empty<CompanyMonthReport>()).Select(report => report.Copy()).ToArray();
        }
    }
}
