using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Finance
{
    public sealed class WeeklyPlayerCash
    {
        public CityFinanceSummary City;
        public CashPeriodSummary Wallet;
        public Money Rewards, HistoricalRewards, PersonalSpending, PersonalLoanPrincipal, Interest, LargestExpense, DailyFixed;
        public string LargestExpenseCategory;
        public bool HasFixedExpenses => DailyFixed.IsPositive;
        public double CashDays => Wallet.ClosingBalance.Cents <= 0 ? 0
            : HasFixedExpenses ? Wallet.ClosingBalance.Cents / (double)DailyFixed.Cents : double.PositiveInfinity;
        public Money FinancingPrincipal => City.FinancingNet - Interest + PersonalLoanPrincipal;
        public Money PersonalNet => City.PersonalNet + HistoricalRewards - PersonalLoanPrincipal;
        public Money Other => City.HistoricalNet - HistoricalRewards + PersonalNet - Rewards - PersonalSpending;
        public Money CashChange => Wallet.ClosingBalance - Wallet.OpeningBalance;
    }

    public static partial class FinanceReport
    {
        public static WeeklyPlayerCash WeeklyCash(Ledger ledger, GameDate from, GameDate to, int firstKnownDay)
        {
            var result = new WeeklyPlayerCash { City = CitySummary(ledger, from, to, playerCashOnly: true), Wallet = CashSummary(ledger, from, to) };
            int recent = Math.Max(Math.Max(0, firstKnownDay), to.TotalDays - 6);
            long fixedCosts = 0;
            var expenseByCategory = new Dictionary<string, long>();
            foreach (var entry in ledger.Entries)
            {
                if (!entry.IsPlayerCash || entry.Date > to || entry.Date.TotalDays < Math.Min(from.TotalDays, recent)) continue;
                bool interest = entry.BusinessKind == LedgerBusinessKind.Financing && entry.Category is ("贷款利息" or "房贷利息");
                bool personalLoan = entry.BusinessKind == LedgerBusinessKind.Personal && entry.Category is ("借款借出" or "借款已收回");
                bool personal = entry.BusinessKind == LedgerBusinessKind.Personal && !personalLoan;
                if (entry.Amount.IsNegative && entry.Date.TotalDays >= recent &&
                    (interest || personal || entry.Category is ("工资" or "房租"))) fixedCosts -= entry.Amount.Cents;
                if (entry.Date < from) continue;
                if (entry.Amount.IsPositive && entry.Category == "任务奖励")
                {
                    result.Rewards += entry.Amount;
                    if (entry.BusinessKind == LedgerBusinessKind.Historical) result.HistoricalRewards += entry.Amount;
                }
                if (personal && entry.Amount.IsNegative) result.PersonalSpending += entry.Amount;
                if (interest) result.Interest += entry.Amount;
                if (personalLoan) result.PersonalLoanPrincipal += entry.Amount;
                if (!entry.Amount.IsNegative || entry.BusinessKind is LedgerBusinessKind.AssetInvestment or LedgerBusinessKind.InternalTransfer
                    || entry.BusinessKind == LedgerBusinessKind.Financing && !interest || personalLoan) continue;
                string category = entry.Category ?? "未分类";
                expenseByCategory.TryGetValue(category, out long previous);
                expenseByCategory[category] = previous - entry.Amount.Cents;
            }
            result.DailyFixed = Money.FromCents((long)Math.Ceiling(fixedCosts / (double)Math.Max(1, to.TotalDays - recent + 1)));
            var largest = expenseByCategory.OrderByDescending(e => e.Value).ThenBy(e => e.Key, StringComparer.Ordinal).FirstOrDefault();
            result.LargestExpenseCategory = largest.Key;
            result.LargestExpense = Money.FromCents(largest.Value);
            return result;
        }
    }
}
