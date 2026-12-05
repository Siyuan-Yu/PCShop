using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private const int CompanyMeetingFirstDay = 15;
        private const int CompanyMeetingDays = 7;
        private const int CompanyMeetingGrace = 3;
        public CompanyGovernance MandatoryCompanyMeeting => _companyGovernance.FirstOrDefault(g => g.MeetingState?.Required == true);

        public GameDate CompanyAnnualMeetingDate(CompanyGovernance g, int year)
        {
            int day = g.MeetingDateYear == year ? g.MeetingDateDay : 0;
            if (day == 0 && CompanyRoleOf(g) == CompanyRole.Controller && CompanyCanMeet(g))
                day = CompanyMeetingSlots(year).FirstOrDefault(row => row.Company == g).Day;
            if (day == 0) day = PreferredCompanyMeetingDay(g);
            return GameDate.FromYmd(year, 12, day);
        }

        public GameDate NextCompanyAnnualMeeting(CompanyGovernance g)
        {
            int year = Math.Max(Clock.Today.Year, g.LastMeetingYear + 1);
            var date = CompanyAnnualMeetingDate(g, year);
            return g.MeetingState == null && Clock.Today > CompanyMeetingDeadline(date)
                ? CompanyAnnualMeetingDate(g, year + 1) : date;
        }

        private static GameDate CompanyMeetingDeadline(GameDate date) =>
            GameDate.FromYmd(date.Year, 12, Math.Min(24, date.Day + CompanyMeetingGrace));

        private int PreferredCompanyMeetingDay(CompanyGovernance g) =>
            CompanyMeetingFirstDay + (int)((uint)ConversationSeed(g.Ticker) % CompanyMeetingDays);

        private IEnumerable<(CompanyGovernance Company, int Day)> CompanyMeetingSlots(int year)
        {
            var controlled = _companyGovernance.Where(g => CompanyCanMeet(g) && CompanyRoleOf(g) == CompanyRole.Controller)
                .OrderBy(g => g.Ticker, StringComparer.Ordinal).ToArray();
            var taken = new HashSet<int>(controlled.Where(g => g.MeetingDateYear == year).Select(g => g.MeetingDateDay));
            foreach (var g in controlled)
            {
                if (g.MeetingDateYear == year)
                {
                    yield return (g, g.MeetingDateDay);
                    continue;
                }
                int preferred = PreferredCompanyMeetingDay(g);
                int day = Enumerable.Range(0, CompanyMeetingDays + CompanyMeetingGrace)
                    .Select(i => i < CompanyMeetingDays
                        ? CompanyMeetingFirstDay + (preferred - CompanyMeetingFirstDay + i) % CompanyMeetingDays
                        : CompanyMeetingFirstDay + i)
                    .FirstOrDefault(d => !taken.Contains(d));
                if (day == 0) day = preferred;
                taken.Add(day);
                yield return (g, day);
            }
        }

        private void AssignCompanyMeetingDates(int year)
        {
            foreach (var (company, day) in CompanyMeetingSlots(year))
            {
                company.MeetingDateYear = year;
                company.MeetingDateDay = day;
            }
        }

        public bool CompanyHasAnnualReminder(CompanyGovernance g) =>
            CompanyCanMeet(g) && ShareholderRatio(g, PlayerShareholderId) >= CompanyMeetingThreshold
            && Clock.Today.DaysUntil(NextCompanyAnnualMeeting(g)) is >= -CompanyMeetingGrace and <= 15;

        private void DayCompanyMeetings(GameDate today)
        {
            EnsureGovernanceCompanies();
            if (today.Month == 12 || today.Month == 11 && today.Day == 30) AssignCompanyMeetingDates(today.Year);
            foreach (var g in _companyGovernance)
            {
                if (today.IsMonthStart && today.Month == 1 && today.Year > 1)
                {
                    g.PreviousYearProfit = g.YearProfit;
                    g.YearRevenue = g.YearProfit = g.YearDividends = g.YearDistributable = 0;
                    g.YearOpeningTrust = g.Trust;
                    foreach (var holder in g.Holders) holder.ThisYearDividends = 0;
                }
                if (today.Month < 11 || !CompanyCanMeet(g) || g.LastMeetingYear >= today.Year) continue;
                var meetingDate = CompanyAnnualMeetingDate(g, today.Year);
                int until = today.DaysUntil(meetingDate);
                if (today > CompanyMeetingDeadline(meetingDate) && g.MeetingState == null && CompanyRoleOf(g) == CompanyRole.Controller)
                {
                    RecordMissedCompanyMeeting(g, today.Year);
                    continue;
                }
                if (ShareholderRatio(g, PlayerShareholderId) < CompanyMeetingThreshold) continue;
                bool early = until == 15 && g.LastMeetingNoticeYear != today.Year;
                bool soon = until == 3 && g.LastMeetingSoonYear != today.Year;
                if (!early && !soon) continue;
                if (early) g.LastMeetingNoticeYear = today.Year;
                if (soon) g.LastMeetingSoonYear = today.Year;
                SayFormatted($"{GovernanceName(g.Ticker)}年度大会 · {CompanyAnnualMeetingDate(g, today.Year)} 09:00");
            }
        }

        public bool TryRaiseAnnualMeeting()
        {
            if (!EventsEnabled || IsGameOver || PendingEvent != null || _sleeping || IsTimeAdvancing || IsWorking
                || CityActivityExclusive || BrandExpoExclusive || InLayoutHistoryPlace || Trip != null || CityIntent != null
                || RequiredTutorialPaused || Racing || FiveAsideInProgress || _pendingHospital || _pendingFaint) return false;
            if (MandatoryCompanyMeeting != null) return true;
            var today = Clock.Today;
            if (today.Month != 12 || Clock.MinuteOfDay < 540) return false;
            EnsureGovernanceCompanies();
            AssignCompanyMeetingDates(today.Year);
            if (_companyGovernance.Any(g => g.Meetings.Any(m => m.Required && m.Year == today.Year && m.SettledDay == today.TotalDays))) return false;
            var next = _companyGovernance.Where(g => CompanyRoleOf(g) == CompanyRole.Controller && CompanyCanMeet(g)
                    && g.HandoverAt < 0 && g.LastMeetingYear < today.Year)
                .OrderBy(g => CompanyAnnualMeetingDate(g, today.Year)).ThenBy(g => g.Ticker, StringComparer.Ordinal)
                .FirstOrDefault(g =>
                {
                    GameDate date = CompanyAnnualMeetingDate(g, today.Year);
                    return today >= date && today <= CompanyMeetingDeadline(date);
                });
            if (next == null) return false;
            next.MeetingState = BuildCompanyMeeting(next, true, today.Year);
            return true;
        }

        public string CompanyAnnualMeetingBlocker(CompanyGovernance g)
        {
            if (!CompanyCanMeet(g)) return "公司有其他股东后才会召开年度大会";
            if (g.MeetingState != null) return null;
            if (CompanyRoleOf(g) == CompanyRole.Controller) return "会议日 09:00 后自动召开";
            if (CompanyMeetingBlocker(g) is string why) return why;
            var today = Clock.Today;
            var date = CompanyAnnualMeetingDate(g, today.Year);
            int delay = date.DaysUntil(today);
            if (g.LastMeetingYear >= today.Year || today.Month != 12 || delay < 0
                || delay == 0 && Clock.MinuteOfDay < 540)
                return "大会尚未开放";
            if (today > CompanyMeetingDeadline(date)) return "本届大会已经结束";
            return null;
        }

        public bool BeginCompanyAnnualMeeting(CompanyGovernance g)
        {
            if (CompanyAnnualMeetingBlocker(g) is string why) return Fail(why);
            g.MeetingState ??= BuildCompanyMeeting(g, false, Clock.Today.Year);
            return true;
        }

        private CompanyMeetingState BuildCompanyMeeting(CompanyGovernance g, bool required, int year)
        {
            var current = CompanyCurrentMonth(g);
            var company = GovernanceOwnedCompany(g);
            var roster = CompanyRoster(company).ToArray();
            double satisfaction = roster.Length == 0 ? g.Trust : roster.Average(row => row.Person.Wellbeing?.Satisfaction ?? 65);
            long profit = g.YearProfit + current.Profit;
            bool profitPassed = profit >= g.PreviousYearProfit;
            bool staffPassed = satisfaction >= 60;
            bool reviewsPay = g.DrawPercent >= 3;
            bool payoutPassed = !reviewsPay && g.YearDividends >= (g.YearDistributable + Math.Max(0, current.Profit)) * .20;
            int checks = (profitPassed ? 1 : 0) + (staffPassed ? 1 : 0) + (payoutPassed ? 1 : 0);
            string industryKey = StockDefinition(g.Ticker)?.Industry;
            int rank = 1 + _companyGovernance.Count(other => other != g && CompanyHasPublicShares(other)
                && StockDefinition(other.Ticker)?.Industry == industryKey && CompanyMarketValue(other) > CompanyMarketValue(g));
            return new CompanyMeetingState {
                Year = year, Required = required, Revenue = g.YearRevenue + current.Revenue, Profit = profit,
                Dividends = g.YearDividends, TrustSinceLastYear = g.Trust - g.YearOpeningTrust,
                ProfitPassed = profitPassed, StaffPassed = staffPassed, ReviewsPay = reviewsPay, PayoutPassed = payoutPassed,
                Review = checks == 3 ? 1 : checks == 2 ? 0 : -1, SharePrice = CityInvestmentPrice(g.Ticker).Cents, IndustryRank = rank
            };
        }

        public static string CompanyReviewName(int review) => review > 0 ? "好评" : review < 0 ? "低迷" : "一般";

        public bool CompanyShareholderWantsPayout(CompanyGovernance g, string owner) =>
            (uint)ConversationSeed(g.Ticker + "/" + owner) % 100 < (g.DrawPercent >= 5 ? 75 : 48);

        private bool CompanyShareholderDissent(CompanyGovernance g)
        {
            long seekPayout = 0, seekReserve = 0;
            foreach (var h in g.Holders.Where(h => h.OwnerId != PlayerShareholderId && h.OwnerId != PublicShareholderId && h.Shares > 0))
                if (CompanyShareholderWantsPayout(g, h.OwnerId)) seekPayout += h.Shares;
                else seekReserve += h.Shares;
            return seekPayout > seekReserve ? g.PayoutPercent < 20 : seekReserve > seekPayout && g.PayoutPercent > g.BudgetReserve;
        }

        public bool AdvanceCompanyMeeting(CompanyGovernance g)
        {
            if (g?.MeetingState == null || g.MeetingState.Step is < 0 or >= 2) return false;
            g.MeetingState.Step++;
            return true;
        }

        public bool CompanyCanSpeak => Player.Energy >= 15;

        public bool ToggleCompanyMeetingObjection(CompanyGovernance g)
        {
            if (CompanyRoleOf(g) != CompanyRole.Director || g.MeetingState?.Step != 1) return false;
            g.MeetingState.RaisedObjection = !g.MeetingState.RaisedObjection;
            return true;
        }

        public bool ChooseCompanyMeetingSpeech(CompanyGovernance g, CompanyMeetingSpeech speech, CompanyMeetingProposal proposal = CompanyMeetingProposal.None)
        {
            var meeting = g?.MeetingState;
            if (meeting == null || meeting.Step != 2 || !Enum.IsDefined(typeof(CompanyMeetingSpeech), speech)
                || speech != CompanyMeetingSpeech.Skip && !CompanyCanSpeak
                || !Enum.IsDefined(typeof(CompanyMeetingProposal), proposal)
                || proposal != CompanyMeetingProposal.None && (CompanyRoleOf(g) != CompanyRole.Director || g.Resolutions.Count(r => !r.Closed) >= 3))
                return false;
            double payoutScore = g.YearDistributable <= 0 ? 0 : Math.Clamp(g.YearDividends * 2.5 / g.YearDistributable, 0, 1);
            double chance = speech switch
            {
                CompanyMeetingSpeech.Stability => Player.Intelligence / 100d,
                CompanyMeetingSpeech.Growth => Player.Charm / 100d,
                CompanyMeetingSpeech.ReturnToShareholders => payoutScore,
                _ => 0
            };
            uint roll = (uint)ConversationSeed(g.Ticker + ":" + meeting.Year + ":" + speech);
            bool success = speech != CompanyMeetingSpeech.Skip && roll % 10000 < Math.Clamp(chance + meeting.Review * .10, 0, 1) * 10000;
            meeting.Speech = speech;
            meeting.SpeechSucceeded = success;
            meeting.Proposal = proposal;
            if (proposal != CompanyMeetingProposal.None)
                meeting.ProposalPassed = DraftCompanyMeetingResolution(g, proposal).Passed;
            meeting.Dissent = meeting.Required && CompanyShareholderDissent(g);
            meeting.StockChange = meeting.Review * .004;
            if (speech != CompanyMeetingSpeech.Skip)
                meeting.StockChange += success ? (speech == CompanyMeetingSpeech.Growth ? .018 : .008)
                    : speech == CompanyMeetingSpeech.Growth ? -.012 : -.004;
            meeting.TrustChange = !meeting.Required ? 0 : (success
                ? speech == CompanyMeetingSpeech.Stability ? 3 : speech == CompanyMeetingSpeech.ReturnToShareholders ? 2 : 0 : 0)
                + meeting.Review;
            if (meeting.Dissent) { meeting.TrustChange -= 2; meeting.StockChange -= .01; }
            meeting.Step = 3;
            return true;
        }

        private void RecordMissedCompanyMeeting(CompanyGovernance g, int year)
        {
            var meeting = BuildCompanyMeeting(g, true, year);
            meeting.Step = 3;
            meeting.Missed = true;
            meeting.TrustChange = -2;
            meeting.StockChange = -.01;
            ApplyMeetingResult(g, meeting);
        }

        public bool CompleteCompanyAnnualMeeting(CompanyGovernance g)
        {
            var meeting = g?.MeetingState;
            if (meeting == null || meeting.Step != 3 || g.LastMeetingYear >= meeting.Year) return false;
            if (meeting.Speech != CompanyMeetingSpeech.Skip)
            {
                Player.Energy -= 15;
                Player.ChangeStress(5);
            }
            if (meeting.Proposal != CompanyMeetingProposal.None && CompanyRoleOf(g) == CompanyRole.Director)
                ResolveMeetingProposal(g, meeting);
            ApplyMeetingResult(g, meeting);
            return true;
        }

        private CompanyResolution DraftCompanyMeetingResolution(CompanyGovernance g, CompanyMeetingProposal proposalType)
        {
            var kind = proposalType == CompanyMeetingProposal.MoreDividends ? CompanyResolutionKind.Dividend : CompanyResolutionKind.Manager;
            string alternative = CompanyInvestors.Where(i => i.Id.StartsWith("capital_", StringComparison.Ordinal) && i.Id != g.ManagerId)
                .Select(i => i.Id).FirstOrDefault();
            var proposal = new CompanyResolution {
                Kind = kind, CandidateId = kind == CompanyResolutionKind.Manager ? alternative : null,
                Value = kind == CompanyResolutionKind.Dividend ? GovernanceAvailableDistribution(g) : 0,
                CreatedAt = Clock.Now.TotalMinutes, DueAt = Clock.Now.TotalMinutes, PlayerVote = CompanyVote.Support, Closed = true
            };
            var votes = CompanyVotePreview(g, proposal);
            proposal.VotesFor = votes.support;
            proposal.VotesAgainst = votes.oppose;
            proposal.VotingShares = g.TotalShares;
            string error = votes.support <= g.TotalShares / 2 ? "支持票未过半"
                : CompanyResolutionTermsBlocker(g, kind, proposal.Value, proposal.CandidateId);
            proposal.Passed = error == null;
            proposal.Result = error;
            return proposal;
        }

        private void ResolveMeetingProposal(CompanyGovernance g, CompanyMeetingState meeting)
        {
            var proposal = DraftCompanyMeetingResolution(g, meeting.Proposal);
            proposal.Id = g.NextResolutionId++;
            if (proposal.Passed)
            {
                string error = ApplyCompanyResolution(g, proposal);
                proposal.Passed = error == null;
                proposal.Result = error ?? "已通过并执行";
            }
            g.Resolutions = g.Resolutions.Append(proposal).TakeLast(24).ToArray();
            meeting.ProposalId = proposal.Id;
            meeting.ProposalPassed = proposal.Passed;
        }

        private void ApplyMeetingResult(CompanyGovernance g, CompanyMeetingState meeting)
        {
            if (g.LastMeetingYear >= meeting.Year) return;
            g.LastMeetingYear = meeting.Year;
            meeting.SettledDay = Clock.Today.TotalDays;
            g.MeetingState = null;
            g.Meetings = g.Meetings.Append(meeting.Copy()).TakeLast(10).ToArray();
            g.Trust = Math.Clamp(g.Trust + meeting.TrustChange, 0, 100);
            if (StockState(g.Ticker) is CityEquityState stock)
            {
                stock.PriceCents = Math.Max(100, (long)Math.Round(stock.PriceCents * (1 + meeting.StockChange)));
                stock.Quotes = AppendStockQuote(stock.Quotes, Clock.Now.TotalMinutes, stock.PriceCents);
                stock.History = stock.Quotes.Select(q => q.PriceCents).ToArray();
                AddStockNews(g.Ticker, Clock.Now.TotalMinutes, "年度股东大会",
                    meeting.Missed ? "今年的股东大会没能召开。" : CompanyReviewName(meeting.Review) + " · 股价反应 " + meeting.StockChange.ToString("+0.0%;-0.0%;0%"));
            }
            if (meeting.Missed) SayFormatted($"{GovernanceName(g.Ticker)}今年的股东大会没能召开。");
            else SayFormatted($"{GovernanceName(g.Ticker)}年度大会已结束。公司信任 {meeting.TrustChange:+0;-0;0}，股价 {meeting.StockChange:+0.0%;-0.0%;0%}。");
        }
    }
}
