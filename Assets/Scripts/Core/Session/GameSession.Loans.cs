using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Session
{
    [Serializable]
    public sealed class AppLoan
    {
        public int Id, StartDay, Months;
        public long PrincipalCents;
        public bool Repaid;
        /// <summary>true = 在银行柜台办的（没有智能手机也能借）；利息和还款规则与手机借款完全一样。</summary>
        public bool AtBank;
        /// <summary>朋友借的无息款（事件给的）：不收利息，到期仍自动扣款；Lender 是出借人的人物 id。</summary>
        public bool NoInterest;
        public string Lender;
        public int RepaidDay;
        public int ExtensionDays;
        public long PaidInterestCents;
        public int DueDay => StartDay + Months * GameDate.DaysPerMonth + ExtensionDays;
        public Money Principal => Money.FromCents(PrincipalCents);
        public Money MonthlyInterest => NoInterest ? Money.Zero : Money.FromCents(PrincipalCents * GameSession.AppLoanMonthlyRatePercent / 100);
        public Money TermInterest => MonthlyInterest * Months;
        public Money TotalDue => Principal + TermInterest;
        public int InterestMonthsAt(int day)
        {
            int days = Math.Max(0, day - StartDay);
            return Math.Min(Months, Math.Max(1, (days + GameDate.DaysPerMonth - 1) / GameDate.DaysPerMonth));
        }
        public AppLoan Copy() => (AppLoan)MemberwiseClone();
    }

    public enum LoanGesture { Nod, ShakeHead, Wave }

    public sealed class LoanApplication
    {
        public const int GestureCount = 2;
        public long AmountYuan { get; }
        public int Months { get; }
        public bool AtBank { get; }
        public int CompletedGestures { get; internal set; }

        private readonly LoanGesture _first, _second;
        public LoanGesture? NextGesture => CompletedGestures == 0 ? _first :
            CompletedGestures == 1 ? _second : (LoanGesture?)null;

        internal LoanApplication(long yuan, int months, bool atBank, LoanGesture first, LoanGesture second)
        {
            AmountYuan = yuan;
            Months = months;
            AtBank = atBank;
            _first = first;
            _second = second;
        }
    }

    public sealed partial class GameSession
    {
        public const int AppLoanAmountStep = 100;
        public const int AppLoanBaseCreditYuan = 50000;
        public const int AppLoanCreditPerReputationYuan = 10000;
        public const int AppLoanMaximumYuan = 500000;
        private const int SavedAppLoanMaximumYuan = 10000000;
        public const int AppLoanMaximumMonths = 12;
        public const int AppLoanMonthlyRatePercent = 20;
        private readonly List<AppLoan> _appLoans = new List<AppLoan>();
        private int _nextAppLoanId = 1;
        private LoanApplication _loanApplication;
        private int _loanChallengeVariant = 1;
        public IReadOnlyList<AppLoan> AppLoans => _appLoans;
        public long AppLoanCreditLimitYuan => Math.Min(AppLoanMaximumYuan, AppLoanBaseCreditYuan
            + (long)Math.Floor(Math.Max(0, Math.Min(PlayerShop.Reputation, AppLoanMaximumYuan / AppLoanCreditPerReputationYuan)))
                * AppLoanCreditPerReputationYuan);
        public Money AppLoanUsedCredit => Money.FromCents(_appLoans.Where(l => !l.Repaid && !l.NoInterest).Sum(l => l.PrincipalCents));
        public long AppLoanAvailableYuan => Math.Max(0,
            (AppLoanCreditLimitYuan * 100 - AppLoanUsedCredit.Cents) / (AppLoanAmountStep * 100)) * AppLoanAmountStep;
        public Money LoanPayoff(AppLoan loan) => loan.Principal + loan.MonthlyInterest * loan.InterestMonthsAt(Clock.Today.TotalDays);
        public Money AppLoanDebt => Money.FromCents(_appLoans.Where(l => !l.Repaid).Sum(l => LoanPayoff(l).Cents));
        public bool HasOutstandingLoans => _appLoans.Any(loan => !loan.Repaid) || MortgageDebt.IsPositive;
        public LoanApplication BeginLoanApplication(long yuan, int months, bool atBank = false)
        {
            string blocker = AppLoanOfferBlocker(yuan, months, atBank);
            if (blocker != null) { Fail(blocker); return null; }
            int first = _loanChallengeVariant / 2;
            int second = (first + 1 + _loanChallengeVariant % 2) % 3;
            _loanChallengeVariant = (_loanChallengeVariant + 1) % 6;
            _loanApplication = new LoanApplication(yuan, months, atBank, (LoanGesture)first, (LoanGesture)second);
            return _loanApplication;
        }

        public bool PerformLoanGesture(LoanApplication application, LoanGesture gesture)
        {
            if (application == null || _loanApplication != application || application.NextGesture != gesture) return false;
            application.CompletedGestures++;
            return true;
        }

        public void CancelLoanApplication(LoanApplication application)
        {
            if (_loanApplication == application) _loanApplication = null;
        }

        public bool BorrowAppLoan(LoanApplication application)
        {
            if (application == null || _loanApplication != application || application.NextGesture.HasValue)
                return Fail("请先完成本次借款的动作验证。");
            long yuan = application.AmountYuan;
            int months = application.Months;
            bool atBank = application.AtBank;
            string blocker = AppLoanOfferBlocker(yuan, months, atBank);
            if (blocker != null) return Fail(blocker);
            _loanApplication = null;
            var loan = new AppLoan { Id = _nextAppLoanId++, StartDay = Clock.Today.TotalDays, Months = months,
                PrincipalCents = Money.FromYuan(yuan).Cents, AtBank = atBank };
            _appLoans.Add(loan);
            Ledger.Credit(Clock.Today, "贷款到账", loan.Principal, (atBank ? "银行周转借款 #" : "周转借款 #") + loan.Id);
            Say($"{(atBank ? "银行" : "")}贷款 #{loan.Id} 已到账 {loan.Principal}。今天结清需 {LoanPayoff(loan)}，{new GameDate(loan.DueDay)} 到期自动扣款 {loan.TotalDue}。");
            return true;
        }

        public string AppLoanOfferBlocker(long yuan, int months, bool atBank, Func<string, FormattableString, string> render = null)
        {
            string Message(string copy, FormattableString template = null) => render == null ? copy : render(copy, template);
            string Formatted(FormattableString copy) => Message(copy.ToString(), copy);
            if (IsGameOver || IsWorking) return Message("当前不能办理贷款。");
            string blocker = atBank ? BankBlocker() : AppBlocker(PhoneApps.Loans);
            if (blocker != null) return Message(blocker);
            long available = AppLoanAvailableYuan;
            if (available == 0) return Message("暂无可借额度。结清已有贷款或提高名望后可再申请。");
            if (yuan < AppLoanAmountStep || yuan % AppLoanAmountStep != 0 || months < 1 || months > AppLoanMaximumMonths)
                return Formatted($"金额按 ¥{AppLoanAmountStep} 调整，期限为 1–{AppLoanMaximumMonths} 个月。");
            return yuan > available ? Formatted($"超出可借额度，当前最多可借 {Money.FromYuan(available)}。") : null;
        }
        /// <summary>事件里朋友借钱给玩家：到账本金，无息，期限 months 个月（1 个月 = 30 天），到期自动扣款，和手机借款共用还款提醒。</summary>
        internal string AcceptFriendLoan(string personId, long yuan, int months) => AcceptFriendLoan(personId, yuan, months, out _);

        private string AcceptFriendLoan(string personId, long yuan, int months, out FormattableString copy)
        {
            string who = CityPerson(personId)?.Name ?? personId;
            var loan = new AppLoan { Id = _nextAppLoanId++, StartDay = Clock.Today.TotalDays, Months = Math.Max(1, months),
                PrincipalCents = Money.FromYuan(yuan).Cents, NoInterest = true, Lender = personId };
            _appLoans.Add(loan);
            Ledger.Credit(Clock.Today, "贷款到账", loan.Principal, $"{who}无息借款 #{loan.Id}");
            copy = $"{who}借给你 {loan.Principal}，不要利息；{new GameDate(loan.DueDay)} 自动扣回 {loan.TotalDue}（提前还也行）。";
            return copy.ToString();
        }


        public bool RepayAppLoan(int id)
        {
            if (IsGameOver || IsWorking) return Fail("当前不能办理还款。");
            var loan = _appLoans.FirstOrDefault(l => l.Id == id && !l.Repaid);
            if (loan == null) return Fail("这笔贷款已结清或不存在。");
            Money due = LoanPayoff(loan);
            if (!Ledger.CanAfford(due)) return Fail($"结清需 {due}，当前现金不足。");
            SettleAppLoan(loan, due - loan.Principal, false);
            return true;
        }
        public bool IsClassmateLoan(AppLoan loan) => loan?.NoInterest == true && loan.Lender == ClassmateId;

        public string FriendLoanExtensionBlocker(AppLoan loan)
        {
            if (!IsClassmateLoan(loan) || loan.Repaid)
                return "仅适用于陈志衡的未结清借款";
            if (loan.ExtensionDays > 0) return "这笔借款已经延期过一次";
            if (Relation(loan.Lender) < 55) return "与陈志衡的交情需要达到 55";
            if (loan.DueDay - Clock.Today.TotalDays > 7) return "到期前 7 天可以商量";
            return null;
        }

        public bool ExtendFriendLoan(int id)
        {
            var loan = _appLoans.FirstOrDefault(entry => entry.Id == id);
            string blocker = FriendLoanExtensionBlocker(loan);
            if (blocker != null) return Fail(blocker);
            loan.ExtensionDays = 30;
            RememberSocial(loan.Lender, "同意把无息借款还款日延后30天。");
            Show("借款已延期", $"陈志衡同意延后 30 天，仍为无息。新的还款日是 {new GameDate(loan.DueDay)}。");
            return true;
        }
        private void SettleAppLoan(AppLoan loan, Money interest, bool automatic)
        {
            if (loan.Repaid) return;
            loan.Repaid = true; loan.RepaidDay = Clock.Today.TotalDays; loan.PaidInterestCents = interest.Cents;
            if (automatic) CoverFromBankDeposit(loan.Principal + interest);
            string memo = (loan.NoInterest ? "无息借款" : loan.AtBank ? "银行周转借款" : "周转借款") + $" #{loan.Id}" + (automatic ? "到期自动扣款" : "提前结清");
            Ledger.ForceDebit(Clock.Today, "偿还贷款", loan.Principal, memo + "本金");
            if (interest.IsPositive) Ledger.ForceDebit(Clock.Today, "贷款利息", interest, memo + "利息");
            Say($"{memo}：本金 {loan.Principal} · 利息 {interest} · 扣款 {-(loan.Principal + interest)}，当前现金 {Ledger.Balance}。");
        }
        private void CollectDueAppLoans()
        {
            foreach (var loan in _appLoans.Where(l => !l.Repaid && l.DueDay <= Clock.Today.TotalDays).OrderBy(l => l.DueDay).ThenBy(l => l.Id))
                SettleAppLoan(loan, loan.TermInterest, true);
        }
        private void RestoreAppLoans(SaveData data)
        {
            _appLoans.Clear();
            foreach (var loan in data.appLoans ?? Array.Empty<AppLoan>())
                if (loan != null && loan.Id > 0 && loan.StartDay >= 0 && loan.StartDay <= Clock.Today.TotalDays
                    && loan.Months >= 1 && loan.Months <= AppLoanMaximumMonths
                    && loan.PrincipalCents >= AppLoanAmountStep * 100L && loan.PrincipalCents <= SavedAppLoanMaximumYuan * 100L
                    && !_appLoans.Any(l => l.Id == loan.Id)) _appLoans.Add(loan.Copy());
            _nextAppLoanId = _appLoans.Count == 0 ? 1 : _appLoans.Max(l => l.Id) + 1;
            CollectDueAppLoans();
        }
    }
}
