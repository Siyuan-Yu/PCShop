using System.Collections.Generic;
using PCShopSell.Core.Common;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Finance
{
    /// <summary>某一天的营业收款和支出。</summary>
    public sealed class DayFinance
    {
        public GameDate Date;
        public Money Revenue;
        public Money Expense;
        public Money OtherIncome;
        public Money CashChange => Revenue + OtherIncome - Expense;

        public Money Net => Revenue - Expense;
    }

    public sealed class CashPeriodSummary
    {
        public Money Income, Expense, ClosingBalance, InternalIn, InternalOut;
        public Money InternalNet => InternalIn - InternalOut;
        public Money Net => Income - Expense;
        public Money OpeningBalance => ClosingBalance - Net - InternalNet;
        public Money FinancingIn, FinancingOut;
        public long[] IncomeDays, ExpenseDays;
        public readonly Dictionary<string, long> IncomeSources = new Dictionary<string, long>();
        public readonly Dictionary<string, long> ExpenseSources = new Dictionary<string, long>();
    }

    /// <summary>从账本里按天汇总，给“经营报表”画图用。</summary>
    public static partial class FinanceReport
    {
        /// <summary>按入账日期汇总玩家钱包现金收付，内部调拨单列以便核对余额。</summary>
        public static CashPeriodSummary CashSummary(Ledger ledger, GameDate from, GameDate to)
        {
            int days = System.Math.Max(0, to.TotalDays - from.TotalDays + 1);
            var result = new CashPeriodSummary
            {
                ClosingBalance = ledger.Balance, IncomeDays = new long[days], ExpenseDays = new long[days]
            };
            foreach (var entry in ledger.Entries)
            {
                if (!entry.IsPlayerCash) continue;
                if (entry.Date > to) { result.ClosingBalance -= entry.Amount; continue; }
                if (entry.Date < from || entry.Amount == Money.Zero) continue;
                if (entry.BusinessKind == LedgerBusinessKind.InternalTransfer)
                {
                    if (entry.Amount.IsPositive) result.InternalIn += entry.Amount;
                    else result.InternalOut -= entry.Amount;
                    continue;
                }

                bool income = entry.Amount.IsPositive;
                var amount = entry.Amount.Abs();
                if (entry.BusinessKind == LedgerBusinessKind.Financing)
                {
                    if (income) result.FinancingIn += amount;
                    else result.FinancingOut += amount;
                }
                int day = entry.Date.TotalDays - from.TotalDays;
                if (income)
                {
                    result.Income += amount;
                    result.IncomeDays[day] += amount.Cents;
                }
                else
                {
                    result.Expense += amount;
                    result.ExpenseDays[day] += amount.Cents;
                }
                var sources = income ? result.IncomeSources : result.ExpenseSources;
                string category = entry.Category ?? "未分类";
                sources.TryGetValue(category, out long previous);
                sources[category] = previous + amount.Cents;
            }
            return result;
        }

        /// <summary>经营现金口径；内部划转、借贷本金、投资交易永远不计入销售或经营净额。</summary>
        public static CityFinanceSummary CitySummary(Ledger ledger, GameDate from, GameDate to, string shopId = null, string salesAccountId = null, bool playerCashOnly = false)
        {
            var result = new CityFinanceSummary { From = from, To = to, ShopId = shopId };
            foreach (var e in ledger.Entries)
            {
                if (e.Date < from || e.Date > to || playerCashOnly && !e.IsPlayerCash) continue;
                if (shopId != null && !MatchesShopScope(e, shopId, salesAccountId)) continue;
                switch (e.BusinessKind)
                {
                    case LedgerBusinessKind.Operating:
                        if (e.Amount.IsPositive) result.OperatingIn += e.Amount; else result.OperatingOut -= e.Amount;
                        if (e.Amount.IsPositive && IsOperatingSale(e)) result.Sales += e.Amount;
                        if (e.ShopId == null) { if (e.Amount.IsPositive) result.UnassignedOperatingIn += e.Amount; else result.UnassignedOperatingOut -= e.Amount; }
                        break;
                    case LedgerBusinessKind.Personal: result.PersonalNet += e.Amount; break;
                    case LedgerBusinessKind.AssetInvestment: result.InvestmentNet += e.Amount; break;
                    case LedgerBusinessKind.Financing: result.FinancingNet += e.Amount; break;
                    case LedgerBusinessKind.InternalTransfer: result.InternalNet += e.Amount; break;
                    default: result.HistoricalNet += e.Amount; break;
                }
            }
            return result;
        }
        public const string RetailCategory = "零售";
        public const string BuildCategory = "装机";
        public const string PetBoardingCategory = "宠物代养";

        public static bool IsOperatingSale(LedgerEntry entry) => IsOperatingSale(entry.Category, entry.Attribution);

        internal static bool IsOperatingSale(string category, LedgerAttribution attribution) =>
            attribution?.BusinessKind == LedgerBusinessKind.Operating
            && (category == RetailCategory || category == BuildCategory || category == PetBoardingCategory || category == "二手车销售"
                || attribution.TransactionKind == "销售");

        public static bool IsPlayerIncomeAndSpending(LedgerEntry entry)
        {
            if (!entry.IsPlayerCash || entry.Amount == Money.Zero) return false;
            if (entry.BusinessKind == LedgerBusinessKind.InternalTransfer) return false;
            if (entry.BusinessKind == LedgerBusinessKind.Financing)
                return entry.Amount.IsNegative && entry.Category is ("贷款利息" or "房贷利息");
            if (entry.BusinessKind == LedgerBusinessKind.AssetInvestment)
                return entry.Amount.IsPositive ? entry.Category is ("店长工资" or "物业租金" or "股票分红")
                    : entry.Category == "物业维护";
            if (entry.Category is "借款借出" or "借款已收回" or "企业清算") return false;
            return entry.Amount.IsNegative || !(entry.Category?.EndsWith("退款", System.StringComparison.Ordinal) == true
                || entry.Category is "退还预付租金和押金" or "账单抵扣退回" or "运费" or "维修");
        }

        public static bool IsShopSale(LedgerEntry entry, string shopId, string salesAccountId) =>
            entry.Amount.IsPositive && IsOperatingSale(entry)
            && (salesAccountId == null ? entry.ShopId == shopId : entry.Attribution.SalesAccountId == salesAccountId);

        public static bool MatchesShopScope(LedgerEntry entry, string shopId, string salesAccountId) =>
            entry.Amount.IsPositive && IsOperatingSale(entry)
                ? IsShopSale(entry, shopId, salesAccountId) : entry.ShopId == shopId;

        public static List<DayFinance> OperatingDaily(Ledger ledger, GameDate today, int days, string shopId = null, string salesAccountId = null)
        {
            var result = new List<DayFinance>();
            for (int i = days - 1; i >= 0; i--)
            {
                int day = today.TotalDays - i; if (day < 0) continue;
                var date = new GameDate(day); var summary = CitySummary(ledger, date, date, shopId, salesAccountId);
                result.Add(new DayFinance { Date = date, Revenue = summary.Sales, Expense = summary.OperatingOut,
                    OtherIncome = summary.OperatingIn - summary.Sales });
            }
            return result;
        }

        /// <summary>截止 today（含）的最近 days 天，按日期从早到晚。</summary>
        public static List<DayFinance> Daily(Ledger ledger, GameDate today, int days)
        {
            var list = new List<DayFinance>();
            for (int i = days - 1; i >= 0; i--)
            {
                int d = today.TotalDays - i;
                if (d < 0) continue;
                list.Add(new DayFinance { Date = new GameDate(d) });
            }
            if (list.Count == 0) return list;
            int first = list[0].Date.TotalDays;
            foreach (LedgerEntry e in ledger.Entries)
            {
                int idx = e.Date.TotalDays - first;
                if (idx < 0 || idx >= list.Count) continue;
                if (e.Amount.IsPositive)
                {
                    if (e.Category == RetailCategory || e.Category == BuildCategory) list[idx].Revenue += e.Amount;
                    else list[idx].OtherIncome += e.Amount;
                }
                else
                {
                    list[idx].Expense += -e.Amount;
                }
            }
            return list;
        }
    }
}
