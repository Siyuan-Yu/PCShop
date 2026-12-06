using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        public static readonly int[] CompanyDrawRates = { 0, 1, 2, 3, 5 };
        public const int CompanyDrawProfitLimitPercent = 60;
        public event Action<string> CompanyMonthlyNotice;

        public CompanyRole CompanyRoleOf(CompanyGovernance g)
        {
            if (g == null) return CompanyRole.None;
            if (g.ControllerId == PlayerShareholderId) return CompanyRole.Controller;
            double stake = ShareholderRatio(g, PlayerShareholderId);
            if (stake >= CompanyDirectorThreshold && g.Trust >= 60 && g.PlayerDirector) return CompanyRole.Director;
            return stake > 0 ? CompanyRole.Shareholder : CompanyRole.None;
        }

        public bool CompanyHasPublicShares(CompanyGovernance g) => g != null && StockState(g.Ticker) is CityEquityState stock
            && !stock.Delisted && !stock.PendingListing;

        public bool CompanyCanMeet(CompanyGovernance g) => CompanyHasPublicShares(g)
            && g.Holders.Count(h => h.Shares > 0) > 1;

        public long CompanySharesToThreshold(CompanyGovernance g, int percent)
        {
            if (g == null) return 0;
            long threshold = percent == 50 ? g.TotalShares / 2 + 1 : (g.TotalShares * percent + 99) / 100;
            return Math.Max(0, threshold - ShareholderShares(g, PlayerShareholderId));
        }

        public string CompanyOperationBlocker(CompanyGovernance g) => IsGameOver ? "当前不能操作"
            : CompanyRoleOf(g) != CompanyRole.Controller ? "需要先取得公司经营权" : g.HandoverAt >= 0 ? "请先完成控制权交接" : null;

        public static int[] RedistributeCompanyBudget(int[] current, int index, int value)
        {
            var shares = (int[])current.Clone();
            shares[index] = Math.Clamp(value, 0, 100);
            int remaining = 100 - shares[index], oldRemaining = 100 - current[index];
            int assigned = 0;
            var fractions = new double[4];
            for (int i = 0; i < shares.Length; i++)
            {
                if (i == index) continue;
                double exact = oldRemaining == 0 ? remaining / 3d : (double)remaining * current[i] / oldRemaining;
                shares[i] = (int)exact;
                fractions[i] = exact - shares[i];
                assigned += shares[i];
            }
            foreach (int i in Enumerable.Range(0, 4).Where(i => i != index).OrderByDescending(i => fractions[i]).Take(remaining - assigned))
                shares[i]++;
            return shares;
        }

        public bool SetCompanyBudget(string ticker, int marketing, int research, int reserve, int payout)
        {
            var g = GovernanceOf(ticker);
            if (CompanyOperationBlocker(g) is string why) return Fail(why);
            if (new[] { marketing, research, reserve, payout }.Any(p => p < 0 || p > 100)
                || marketing + research + reserve + payout != 100) return Fail("预算合计必须为 100%");
            g.BudgetMarketing = marketing;
            g.BudgetResearch = research;
            g.BudgetReserve = reserve;
            g.PayoutPercent = payout;
            g.BudgetConfirmed = true;
            return true;
        }

        public bool SetCompanyDraw(string ticker, int rate)
        {
            var g = GovernanceOf(ticker);
            if (CompanyOperationBlocker(g) is string why) return Fail(why);
            if (!CompanyDrawRates.Contains(rate)) return false;
            g.DrawPercent = rate;
            return true;
        }

        public bool FundCompanyOperations(CompanyGovernance g, int yuan)
        {
            if (CompanyOperationBlocker(g) is string why) return Fail(why);
            if (GovernanceOwnedCompany(g) is CompanyRecord company) return FundCompany(company.BrandId, yuan);
            if (yuan <= 0) return false;
            var amount = Money.FromYuan(yuan);
            if (!Ledger.TryDebit(Clock.Today, "企业周转金", amount, GovernanceName(g.Ticker),
                new LedgerAttribution(LedgerBusinessKind.InternalTransfer, activityId: g.Ticker))) return Fail("个人现金不足");
            ChangeGovernanceCash(g, amount.Cents);
            return true;
        }

        public static int CompanyDrawTrustPenalty(int rate) => rate >= 5 ? 8 : rate >= 3 ? 3 : rate >= 2 ? 1 : 0;

        private long CompanySevenDayCash(CompanyGovernance g)
        {
            if (GovernanceOwnedCompany(g) is CompanyRecord own) return CompanyCashRequirement(own).Cents;
            if (OutletForStock(g.Ticker) is ListedOutlet outlet) return outlet.ArrearsCents + DailyOutletBills(outlet) * 7;
            var stock = StockState(g.Ticker);
            return Math.Max(0, (stock?.YesterdayRevenueCents - stock?.YesterdayProfitCents ?? 0) * 7);
        }

        private long CompanyOperatingCash(CompanyGovernance g) =>
            g == null ? 0 : Math.Max(0, GovernanceCash(g).Cents - CompanySevenDayCash(g) - g.QuarterDividendBudget);

        public long PreviewCompanyDraw(CompanyGovernance g, long revenue, long profit, int rate) =>
            Math.Min(CompanyOperatingCash(g), Math.Min(PercentOf(revenue, rate), PercentOf(profit, CompanyDrawProfitLimitPercent)));

        private static long PercentOf(long value, int percent) => (long)(Math.Max(0, value) * (decimal)Math.Clamp(percent, 0, 100) / 100);

        public (long Revenue, long Profit) CompanyCurrentMonth(CompanyGovernance g)
        {
            var own = GovernanceOwnedCompany(g);
            if (own == null) return (g.MonthRevenue, g.MonthProfit);
            int firstDay = Clock.Today.TotalDays / GameDate.DaysPerMonth * GameDate.DaysPerMonth;
            var accounts = CompanyAccounts(own, firstDay, Clock.Today.TotalDays + 1);
            return (accounts.Revenue.Cents, accounts.Revenue.Cents - accounts.Costs.Cents);
        }

        public long CompanyMarketValue(CompanyGovernance g) => CompanyHasPublicShares(g)
            ? CityInvestmentPrice(g.Ticker).Cents * g.TotalShares : Math.Max(0, GovernanceCash(g).Cents)
                + Math.Max(0, (g.MonthlyReport?.Profit ?? 0) * 72);

        public CompanyManagerSpecialty CompanyManagerSpecialtyOf(CompanyGovernance g, string managerId)
        {
            var employee = FindEmployee(managerId)?.Person;
            if (employee == null) return (CompanyManagerSpecialty)((uint)ConversationSeed(g.Ticker + "/" + managerId) % 3);
            if (employee.Charm >= employee.Intelligence && employee.Charm >= employee.Dexterity) return CompanyManagerSpecialty.Marketing;
            return employee.Dexterity > employee.Intelligence ? CompanyManagerSpecialty.Research : CompanyManagerSpecialty.Finance;
        }

        public static string CompanySpecialtyName(CompanyManagerSpecialty specialty) => specialty switch
        {
            CompanyManagerSpecialty.Marketing => "营销型",
            CompanyManagerSpecialty.Research => "研发型",
            _ => "理财型"
        };

        public bool CompanyManagerMatchesBudget(CompanyGovernance g, CompanyManagerSpecialty specialty)
        {
            int largest = g.Budget.Max();
            return specialty switch
            {
                CompanyManagerSpecialty.Marketing => g.BudgetMarketing == largest,
                CompanyManagerSpecialty.Research => g.BudgetResearch == largest,
                _ => g.BudgetReserve == largest || g.PayoutPercent == largest
            };
        }

        public (int Intelligence, int Charm, int Skill, int Stamina) CompanyManagerStats(CompanyGovernance g, string candidate)
        {
            if (candidate == PlayerShareholderId) return (Player.Intelligence, Player.Charm, Player.Skill, Player.Stamina);
            if (FindEmployee(candidate)?.Person is Employee employee)
                return (employee.Intelligence, employee.Charm, employee.Dexterity, employee.Stamina);
            uint key = (uint)ConversationSeed(g.Ticker + candidate);
            return (50 + (int)(key % 38), 51 + (int)(key / 29 % 38), 48 + (int)(key / 97 % 40), 54 + (int)(key / 431 % 34));
        }

        public string CompanyManagerAppointmentBlocker(CompanyGovernance g, string candidate)
        {
            if (CompanyOperationBlocker(g) is string why) return why;
            if (g.ManagerId == candidate) return "已在该岗位";
            if (candidate != PlayerShareholderId && GovernanceOwnedCompany(g) is CompanyRecord own
                && CompanyRoster(own).Any(r => r.Person.Id == candidate))
            {
                if (PendingCompanyPostOf(candidate) != null || FindEmployee(candidate).Person.TransferDay >= 0) return "请先处理该员工的待定调岗";
                if (EmployeeTrip(candidate) != null || BrandExpoPersonReserved(PersonIdOf(FindEmployee(candidate).Person))) return "该员工还有店外安排";
            }
            else if (candidate != PlayerShareholderId) return CompanyManagerCandidateBlocker(g.Ticker, candidate);
            return null;
        }

        public bool AppointCompanyManager(string ticker, string candidate)
        {
            var g = GovernanceOf(ticker);
            if (CompanyManagerAppointmentBlocker(g, candidate) is string why) return Fail(why);
            SetGeneralManager(g, candidate);
            SayFormatted($"{GovernanceName(ticker)}已任命总经理。");
            return true;
        }

        public bool RenewCompanyManager(CompanyGovernance g)
        {
            if (CompanyOperationBlocker(g) is string why) return Fail(why);
            if (string.IsNullOrEmpty(g.ManagerId)) return false;
            g.ManagerReviewDay = Clock.Today.TotalDays + GameDate.DaysPerYear;
            return true;
        }

        private void SetGeneralManager(CompanyGovernance g, string candidate)
        {
            if (GovernanceOwnedCompany(g) is CompanyRecord own && FindEmployee(candidate)?.Person is Employee employee &&
                CompanyRoster(own).Any(row => row.Person.Id == candidate))
            {
                UnassignCompanyEmployeeForManagement(own, employee);
            }
            g.ManagerId = candidate;
            g.GmSpecialty = CompanyManagerSpecialtyOf(g, candidate);
            g.ManagerReviewDay = Clock.Today.TotalDays + 360;
            g.RetainedShopIds = Array.Empty<string>();
        }

        public string GovernanceManagerName(CompanyGovernance g) => g == null || string.IsNullOrEmpty(g.ManagerId) ? "空缺"
            : FindEmployee(g.ManagerId)?.Person.Name ?? ShareholderName(g.ManagerId);

        public (string Label, int Page)[] CompanyOperationsTodos(CompanyGovernance g)
        {
            if (g == null) return Array.Empty<(string, int)>();
            var todos = new System.Collections.Generic.List<(string, int)>();
            if (g.HandoverAt >= 0 || CompanyTakeoverBlocker(g) == null) todos.Add(("控制权交接", 3));
            if (g.Resolutions.Any(m => !m.Closed)) todos.Add(("方案待投票", 2));
            if (CompanyRoleOf(g) == CompanyRole.Controller)
            {
                if (!g.BudgetConfirmed) todos.Add(("预算分配待确认", 0));
                if (string.IsNullOrEmpty(g.ManagerId)) todos.Add(("总经理空缺", 1));
                else if (g.ManagerReviewDay >= 0 && g.ManagerReviewDay - Clock.Today.TotalDays <= 15)
                    todos.Add(("总经理任期待确认", 1));
                if (CompanyRoster(GovernanceOwnedCompany(g)).Any(EmployeeNeedsAttention)) todos.Add(("员工请求", 1));
            }
            if (CompanyHasAnnualReminder(g)) todos.Add(("年度大会提醒", 2));
            return todos.ToArray();
        }

        private void SettleCompanyBudgetMonth(int day)
        {
            int month = day / GameDate.DaysPerMonth;
            foreach (var g in _companyGovernance)
            {
                if (g.LastDrawMonth >= month || StockState(g.Ticker)?.Delisted == true || StockState(g.Ticker)?.PendingListing == true) continue;
                g.LastDrawMonth = month;
                var company = GovernanceOwnedCompany(g);
                var operating = company == null ? (g.MonthRevenue, g.MonthProfit) : CompanyAccountsForMonth(company, day);
                bool controls = CompanyRoleOf(g) == CompanyRole.Controller;
                bool listed = CompanyHasPublicShares(g);
                long draw = controls ? PreviewCompanyDraw(g, operating.Item1, operating.Item2, g.DrawPercent) : 0;
                long net = operating.Item2 - draw;
                long profit = Math.Max(0, net);
                long usable = CompanyOperatingCash(g) - draw;
                if (!controls) usable = Math.Max(0, usable);
                long marketing = controls ? Math.Min(usable, profit * g.BudgetMarketing / 100) : 0;
                long research = controls ? Math.Min(usable - marketing, profit * g.BudgetResearch / 100) : 0;
                long dividend = Math.Min(usable - marketing - research, profit * g.PayoutPercent / 100);
                dividend = Math.Max(0, dividend);
                double brandBefore = Math.Max(0, g.BrandPower - 1.5);
                double researchBefore = Math.Max(0, g.ResearchPower - 1.0);
                double brandGain = BudgetPower(g, CompanyManagerSpecialty.Marketing, company, CompanyDepartment.Marketing, marketing, profit);
                double researchGain = BudgetPower(g, CompanyManagerSpecialty.Research, company, CompanyDepartment.Research, research, profit);
                g.BrandPower = Math.Min(100, brandBefore + brandGain);
                g.ResearchPower = Math.Min(100, researchBefore + researchGain);
                ChangeGovernanceCash(g, -(draw + marketing + research));
                if (draw > 0) PayCompanyOwner(g, day, draw, "公司报酬");
                if (listed) g.QuarterDividendBudget += dividend;
                else if (controls && dividend > 0)
                {
                    ChangeGovernanceCash(g, -dividend);
                    PayCompanyOwner(g, day, dividend, "留给自己");
                }
                if (company != null && draw + marketing + research > 0)
                    company.Expenses = company.Expenses.Append(new CompanyExpense {
                        Day = day - 1, Cents = draw + marketing + research, Label = "月度报酬与预算支出"
                    }).ToArray();
                if (controls && g.GmSpecialty == CompanyManagerSpecialty.Finance && CompanyManagerMatchesBudget(g, g.GmSpecialty))
                    g.Trust = Math.Min(100, g.Trust + 1);
                g.YearRevenue += operating.Item1;
                g.YearProfit += net - marketing - research;
                g.YearDistributable += profit;
                g.MonthlyReport = new CompanyMonthReport {
                    Month = month - 1, Revenue = operating.Item1, Profit = net, Marketing = marketing, Research = research,
                    Reserve = Math.Max(0, profit - marketing - research - dividend), Dividend = dividend,
                    Draw = draw, Cash = GovernanceCash(g).Cents, BrandGain = g.BrandPower - brandBefore, ResearchGain = g.ResearchPower - researchBefore,
                    Trust = g.Trust, Valuation = CompanyMarketValue(g)
                };
                g.MonthlyHistory = g.MonthlyHistory.Append(g.MonthlyReport).TakeLast(12).ToArray();
                g.MonthRevenue = g.MonthProfit = 0;
                if (controls && _quiet == 0)
                    CompanyMonthlyNotice?.Invoke(PresentText(NoticeRenderer, $"{GovernanceName(g.Ticker)}月报已出。公司报酬 {Money.FromCents(draw)}，可在公司经营查看。"));
            }
            RefreshBrandTraffic();
        }

        private (long, long) CompanyAccountsForMonth(CompanyRecord company, int day)
        {
            var accounts = CompanyAccounts(company, day - GameDate.DaysPerMonth, day);
            return (accounts.Revenue.Cents, accounts.Revenue.Cents - accounts.Costs.Cents);
        }

        private double BudgetPower(CompanyGovernance g, CompanyManagerSpecialty specialty, CompanyRecord company,
            CompanyDepartment department, long funding, long profit)
        {
            if (funding <= 0 || profit <= 0) return 0;
            double expertise = g.GmSpecialty == specialty && CompanyManagerMatchesBudget(g, specialty) ? 1.2 : 1;
            double departmentRate = company == null ? .70 : Enumerable.Range(8, 12).Max(hour =>
                CompanyDepartmentMetrics(company, department, GameTimestamp.From(Clock.Today.AddDays(-1), hour * 60)).Efficiency);
            double efficiency = .5 + .5 * Math.Min(1, departmentRate / .70);
            return Math.Min(15, 100d * funding / profit / 6) * expertise * efficiency;
        }

        private void PayCompanyOwner(CompanyGovernance g, int day, long cents, string label) =>
            Ledger.Credit(new GameDate(day), label, Money.FromCents(cents), GovernanceName(g.Ticker),
                new LedgerAttribution(LedgerBusinessKind.Personal, activityId: g.Ticker,
                    sourceEventId: "company:month:" + g.Ticker + ":" + day + ":" + label, transactionKind: label));

        private void SettleCompanyQuarter(CompanyGovernance g, CityEquityState stock, int day, long minute)
        {
            long funds = g.BudgetConfirmed || g.LegacyQuarterUntilDay < day
                ? g.QuarterDividendBudget : Math.Max(0, stock.QuarterProfitCents / 4);
            if (CompanyRoleOf(g) != CompanyRole.Controller && funds == 0)
                funds = Math.Max(0, stock.QuarterProfitCents / 4);
            funds = Math.Min(funds, Math.Max(0, GovernanceCash(g).Cents - CompanySevenDayCash(g)));
            g.QuarterDividendBudget = 0;
            PayCompanyDividend(g, funds / g.TotalShares, day);
            AddStockNews(g.Ticker, minute, StockName(g.Ticker) + "季度分红",
                g.LastDividendDay == day ? "已按股东名册派发。" : "本次现金或利润不足，未派息。");
        }

        public string DirectCompanyDecisionBlocker(string ticker, CompanyResolutionKind kind, long value, string candidate)
        {
            var g = GovernanceOf(ticker);
            if (CompanyOperationBlocker(g) is string why) return why;
            if (!CompanyHasPublicShares(g)) return "公司上市后可办理";
            return CompanyResolutionTermsBlocker(g, kind, value, candidate);
        }

        public bool ExecuteCompanyDecision(string ticker, CompanyResolutionKind kind, long value, string candidate)
        {
            if (kind is not (CompanyResolutionKind.Issue or CompanyResolutionKind.Dividend or CompanyResolutionKind.Expansion)) return false;
            if (DirectCompanyDecisionBlocker(ticker, kind, value, candidate) is string why) return Fail(why);
            var g = GovernanceOf(ticker);
            var decision = new CompanyResolution {
                Id = g.NextResolutionId++, Kind = kind, Value = value, CandidateId = candidate,
                CreatedAt = Clock.Now.TotalMinutes, DueAt = Clock.Now.TotalMinutes, PriceCents = CityInvestmentPrice(ticker).Cents,
                Closed = true, Passed = true, Result = "经营决定已执行"
            };
            if (ApplyCompanyResolution(g, decision) is string error) return Fail(error);
            g.Resolutions = g.Resolutions.Append(decision).TakeLast(24).ToArray();
            return true;
        }
    }
}
