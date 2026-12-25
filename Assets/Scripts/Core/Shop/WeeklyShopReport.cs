using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Shop
{
    public enum WeeklyDayStatus { Missing, Closed, Normal, TightStock, Expensive, Queue, Stockout, FullTables }
    public enum WeeklyIssueKind { Procurement, StockAlert, Expensive, Queue, Closed }

    public sealed class WeeklyIssue
    {
        public WeeklyIssueKind Kind;
        public string ProductId;
        public int Count, Date, Remaining, SuggestedTarget;
    }

    public sealed class WeeklyReportDay
    {
        public int Day;
        public WeeklyShopDay Activity;
        public WeeklyDayStatus Status;
        public Money Sales, Expenses;
        public WeeklyProductDay LimitedStock;
        public int DisplayMisses => Math.Min(Activity?.stockouts ?? 0, Activity?.products?.Sum(row => row.displayMisses) ?? 0);
        public int Received => Activity?.products?.Sum(row => row.received) ?? 0;
        public int Lost => Activity == null ? 0 : Activity.stockouts + Activity.expensive + Activity.impatient
            + Activity.closed + Activity.noCash + Activity.other + Activity.noTable;
    }

    public sealed class WeeklyShopPeriod
    {
        public WeeklyReportDay[] Days;
        public WeeklyIssue[] Issues;
        public int OpenDays, DefaultDay;
        public bool HasPriorPeriod;
        public bool Insufficient => OpenDays < 3;
        public Money Sales, PreviousSales;
    }

    public static class WeeklyShopReport
    {
        public static WeeklyShopPeriod Aggregate(IReadOnlyList<WeeklyShopDay> history, int first, int last,
            IReadOnlyDictionary<int, (Money sales, Money expenses)> finance,
            Func<string, int> alertFor = null)
        {
            int duration = last - first + 1;
            return Aggregate(history, first, last, Math.Max(0, first - duration), finance, alertFor);
        }

        public static WeeklyShopPeriod Aggregate(IReadOnlyList<WeeklyShopDay> history, int first, int last, int priorFirst,
            IReadOnlyDictionary<int, (Money sales, Money expenses)> finance, Func<string, int> alertFor = null)
        {
            var records = history.Where(day => day.day >= first && day.day <= last).ToDictionary(day => day.day);
            var days = Enumerable.Range(first, last - first + 1).Select(date =>
            {
                records.TryGetValue(date, out var record);
                finance.TryGetValue(date, out var cash);
                return new WeeklyReportDay { Day = date, Activity = record, Sales = cash.sales, Expenses = cash.expenses };
            }).ToArray();
            var result = new WeeklyShopPeriod
            {
                Days = days, OpenDays = days.Count(d => IsOpen(d.Activity) || d.Activity != null && d.Sales.IsPositive),
                HasPriorPeriod = history.Any(d => d.day >= priorFirst && d.day < first) ||
                    finance.Any(kv => kv.Key >= priorFirst && kv.Key < first && kv.Value.sales.IsPositive),
                Sales = Money.FromCents(days.Sum(d => d.Sales.Cents)),
                PreviousSales = Money.FromCents(finance.Where(kv => kv.Key >= priorFirst && kv.Key < first).Sum(kv => kv.Value.sales.Cents))
            };

            var salesByProduct = days.Where(d => d.Activity?.products != null).SelectMany(d => d.Activity.products)
                .GroupBy(p => p.productId).ToDictionary(group => group.Key, group => group.Sum(p => p.sold));
            for (int i = 0; i < days.Length; i++)
            {
                var day = days[i];
                var activity = day.Activity;
                var next = i + 1 < days.Length ? days[i + 1].Activity?.products : null;
                day.LimitedStock = activity?.products?.Where(p => p.remaining <= 1 && (p.remaining == 1
                    || next?.Any(row => row.productId == p.productId && row.stockouts > 0) == true)
                    && salesByProduct[p.productId] >= 2).OrderBy(p => p.remaining).ThenByDescending(p => salesByProduct[p.productId])
                    .ThenBy(p => p.productId, StringComparer.Ordinal).FirstOrDefault();
                if (activity == null) day.Status = WeeklyDayStatus.Missing;
                else if (activity.noTable >= 3 && activity.noTable * 2 >= activity.visits && activity.noTable > activity.stockouts)
                    day.Status = WeeklyDayStatus.FullTables;
                else if (activity.stockouts >= 3) day.Status = WeeklyDayStatus.Stockout;
                else if (!IsOpen(activity) && !day.Sales.IsPositive) day.Status = WeeklyDayStatus.Closed;
                else if (day.LimitedStock != null) day.Status = WeeklyDayStatus.TightStock;
                else if (IsExpensive(activity.expensive, day.Lost)) day.Status = WeeklyDayStatus.Expensive;
                else if (activity.impatient >= 2) day.Status = WeeklyDayStatus.Queue;
                else day.Status = WeeklyDayStatus.Normal;
            }
            result.DefaultDay = days.FirstOrDefault(d => IsProblem(d.Status) || d.Activity?.closedInHours >= 2)?.Day ?? last;
            result.Issues = result.Insufficient ? Array.Empty<WeeklyIssue>() : Issues(days, salesByProduct, alertFor).ToArray();
            return result;
        }

        public static bool IsProblem(WeeklyDayStatus status) => status >= WeeklyDayStatus.TightStock;
        private static bool IsOpen(WeeklyShopDay day) => day != null && (day.opened || day.visits > day.closed || day.sales > 0);
        private static bool IsExpensive(int expensive, int lost) => expensive >= 3 && expensive * 4 >= lost;

        private static IEnumerable<WeeklyIssue> Issues(WeeklyReportDay[] days, Dictionary<string, int> salesByProduct,
            Func<string, int> alertFor)
        {
            var productDays = days.Where(d => d.Activity?.products != null)
                .SelectMany(d => d.Activity.products.Select(p => (Day: d.Day, Product: p))).ToArray();
            int stockouts = days.Sum(d => d.Activity?.stockouts ?? 0);
            WeeklyIssue procurement = null;
            WeeklyIssue alert = null;
            foreach (var group in productDays.GroupBy(row => row.Product.productId).OrderByDescending(g => salesByProduct[g.Key])
                         .ThenBy(g => g.Key, StringComparer.Ordinal))
            {
                var rows = group.ToArray();
                var received = rows.FirstOrDefault(row => row.Product.received > 0);
                var depleted = rows.FirstOrDefault(row => row.Product.remaining == 0
                    && (row.Product.stockouts > 0 || row.Product.sold > 0));
                if (depleted.Product == null) continue;
                if (procurement == null && stockouts >= 3 && received.Product != null)
                {
                    var sellout = rows.FirstOrDefault(row => row.Day >= received.Day && row.Product.remaining == 0 && row.Product.sold > 0);
                    int missed = sellout.Product == null ? 0 : rows.Where(row => row.Day >= sellout.Day).Sum(row => row.Product.stockouts);
                    if (missed > 0)
                    {
                        var tight = rows.LastOrDefault(row => row.Day >= received.Day && row.Day <= sellout.Day && row.Product.remaining == 1);
                        int sold = salesByProduct[group.Key];
                        int openDays = Math.Max(1, days.Count(day => day.Activity?.opened == true));
                        int expected = (int)Math.Ceiling(3d * (sold + Math.Min(sold, missed)) / openDays);
                        procurement = new WeeklyIssue { Kind = WeeklyIssueKind.Procurement, ProductId = group.Key,
                            Date = tight.Product != null ? tight.Day : sellout.Day, Count = missed,
                            Remaining = tight.Product?.remaining ?? sellout.Product.remaining,
                            SuggestedTarget = Math.Clamp(expected, 1, 100) };
                    }
                }
                if (alert == null && salesByProduct[group.Key] >= 2
                    && (alertFor?.Invoke(group.Key) ?? 0) == 0)
                    alert = new WeeklyIssue { Kind = WeeklyIssueKind.StockAlert, ProductId = group.Key,
                        Date = depleted.Day, Count = rows.Sum(row => row.Product.stockouts) };
            }
            if (procurement != null) yield return procurement;
            if (alert != null) yield return alert;
            int expensive = days.Sum(d => d.Activity?.expensive ?? 0);
            if (IsExpensive(expensive, days.Sum(d => d.Lost)))
                yield return new WeeklyIssue { Kind = WeeklyIssueKind.Expensive, Count = expensive,
                    ProductId = productDays.Where(row => row.Product.priceLosses > 0).GroupBy(row => row.Product.productId)
                        .OrderByDescending(group => group.Sum(row => row.Product.priceLosses))
                        .ThenBy(group => group.Key, StringComparer.Ordinal).FirstOrDefault()?.Key };
            int impatient = days.Sum(d => d.Activity?.impatient ?? 0);
            if (impatient >= 2) yield return new WeeklyIssue { Kind = WeeklyIssueKind.Queue, Count = impatient };
            int closed = days.Sum(d => d.Activity?.closedInHours ?? 0);
            if (closed >= 2) yield return new WeeklyIssue { Kind = WeeklyIssueKind.Closed, Count = closed };
        }
    }
}
