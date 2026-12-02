using PCShopSell.Game.Runtime;
using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private sealed class ReportPriceViewState { public int Filter; public int Selected = -1; public int? AlertDay; }
        private const int ModelPriceFilter = 4;
        private static int ModelPriceGroupStart => GameSession.PriceGroups.Length;
        private static bool IsModelPriceGroup(int group) => group >= ModelPriceGroupStart;
        private static bool IsPropertyPriceGroup(int group) => group >= GameSession.PropertyPriceGroupStart && !IsModelPriceGroup(group);
        private static string ModelPriceSeries(int group) => ModelProducts.SeriesIds[group - ModelPriceGroupStart];
        private static string ReportPriceGroupName(int group) => IsModelPriceGroup(group)
            ? GameSession.ModelPriceReportName(ModelPriceSeries(group)) : GameSession.PriceGroups[group];
        private static string PriceMovement(double change) => Math.Abs(change) < .005 ? "—"
            : (change > 0 ? "↑ " : "↓ ") + Math.Abs(change).ToString("0.00") + "%";
        private static Color PriceMovementColor(double change) => Ui.ChangeColor(change, .004999999);
        private static void EconomicStoreCell(Transform row, string text, Color color) => ReportCell(row, text, 118, color);
        private static string ReportMoney(long cents) => Money.FromCents(cents).ToString();
        private static Text ReportText(Transform parent, string text, int size = 17, Color? color = null, float height = 26)
            => Ui.Size(Ui.Label(parent, text, size, color: color), -1, height);
        private static RectTransform ReportPanel(Transform parent, string name, float height, float flex = 1)
        {
            var panel = Ui.Size(Ui.FlatPanel(parent, name, Ui.FlatBand), 0, height, flex).rectTransform;
            Ui.VList(panel, 5, 12);
            return panel;
        }
        private static void ReportCard(Transform parent, string title, string value, string note, Color color, UiIcon icon = UiIcon.None)
        {
            var card = ReportPanel(parent, "ReportCard", 106);
            Transform text = card;
            if (icon != UiIcon.None)
            {
                var row = Ui.Row(card, 83, 10);
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                Ui.Size(Ui.Artwork(row, icon), 56, 56);
                var details = Ui.Rect(row, "ReportCardDetails");
                Ui.Size(details, 0, 81, 1);
                Ui.VList(details, 1, 0);
                text = details;
            }
            ReportText(text, title, 17, Ui.Dim, 22);
            ReportText(text, value, 28, color, 32).fontStyle = FontStyle.Bold;
            ReportText(text, note, 17, Ui.Dim, 23);
        }
        private static void ReportCell(Transform parent, string text, float width, Color? color = null)
            => Ui.Size(Ui.Label(parent, text, 16, TextAnchor.MiddleRight, color), width, 30);

        private void BuildCashDashboard(Transform parent, GameDate from, GameDate to, int selectedDay, Action<int> selectDay)
        {
            var cash = FinanceReport.CashSummary(S.Ledger, from, to);
            var entries = S.Ledger.Entries.Where(e => e.IsPlayerCash && e.Date >= from && e.Date <= to
                && e.Amount != Money.Zero && e.BusinessKind != LedgerBusinessKind.InternalTransfer).ToArray();
            var cards = Ui.Row(parent, 106, 8);
            ReportCard(cards, "钱包现金变化", SignedReportCash(cash.Net + cash.InternalNet), "期初 " + cash.OpeningBalance + " → 期末 " + cash.ClosingBalance,
                (cash.Net + cash.InternalNet).IsNegative ? Ui.Warn : Ui.Good);
            ReportCard(cards, "现金流入", cash.Income.ToString(), "其中融资流入 " + cash.FinancingIn, Ui.Good);
            ReportCard(cards, "现金流出", cash.Expense.ToString(), "其中融资流出 " + cash.FinancingOut, Ui.Warn);
            var largest = entries.Where(e => e.Amount.IsNegative).OrderBy(e => e.Amount.Cents).ToArray();
            string insight = largest.Length == 0 ? "本期没有现金支出记录。" :
                $"本期最大单笔支出：{largest[0].Date.Month}/{largest[0].Date.Day} · {largest[0].Category} · {ReportMoney(-largest[0].Amount.Cents)}。";
            if (cash.InternalIn != Money.Zero || cash.InternalOut != Money.Zero)
                insight += " 内部调拨净额 " + SignedReportCash(cash.InternalNet) + "，单列计入余额。";
            ReportText(parent, insight, 17, Ui.Accent, 36);
            var body = Ui.Row(parent, 460, 10);
            var left = ReportPanel(body, "CashOverview", 460, 1.65f);
            var right = ReportPanel(body, "CashDetails", 460);
            ReportText(left, "每日收支", 18, Ui.Accent, 28);
            ReportText(left, "<color=#" + ColorUtility.ToHtmlStringRGB(Ui.Good) + ">● 流入</color>                         <color=#"
                + ColorUtility.ToHtmlStringRGB(Ui.Warn) + ">● 流出</color>   / 元", 14, Ui.Dim, 20);
            var chart = Ui.Size(Ui.Rect(left, "EconomicCashTrend"), -1, 160).gameObject.AddComponent<AssetTrendGraphic>();
            chart.Tip("点击柱状图查看当天");
            chart.DaySelected = selectDay;
            chart.Initialize(cash.IncomeDays, cash.ExpenseDays, from.TotalDays, false, true);
            var heading = Ui.Row(left, 32);
            Ui.Size(Ui.Label(heading, GameText.Translate("门店收支"), 18, color: Ui.Accent), 0, 32, 1);
            Ui.Size(Ui.Button(heading, "总账分类明细", () => OpenEconomicCashSources(cash, from, to), 15), 132, 30);
            var headers = Ui.Row(left, 30, 4);
            Ui.Trim(headers, "ReportHeadingRule", Ui.FlatWellEdge, 0);
            Ui.Size(Ui.Label(headers, GameText.Translate("门店"), 15, color: Ui.Dim), 0, 30, 1);
            foreach (var name in new[] { "收入", "总支出", "现金差额" }) ReportCell(headers, name, 108, Ui.Dim);
            var reports = S.AssetStoreReports(from, to);
            Transform list = left;
            if (reports.Length > 3) list = Ui.Scroll(left, 112);
            foreach (var report in reports.OrderByDescending(r => r.IncomeCents + r.ExpenseCents))
            {
                var row = Ui.Row(list, 32, 4);
                Ui.Trim(row, "ReportRowRule", Ui.FlatCardEdge, 0);
                string label = report.IncompleteHistory ? report.Name + " · 记录不全" : report.Name;
                Ui.Size(Ui.Button(row, label, () => OpenAssetSources(new[] { report }, from, to), 15), 0, 32, 1);
                ReportCell(row, ReportMoney(report.IncomeCents), 108, Ui.Good);
                ReportCell(row, ReportMoney(report.ExpenseCents), 108, Ui.Warn);
                ReportCell(row, SignedReportCash(Money.FromCents(report.IncomeCents - report.ExpenseCents)), 108,
                    Ui.ChangeColor(report.IncomeCents - report.ExpenseCents));
            }
            if (reports.Length == 0) ReportText(left, "本期暂无门店记录。", 16, Ui.Dim);
            ReportText(right, "钱主要花在哪里", 19, Ui.Accent, 28);
            long topTotal = 0;
            foreach (var source in cash.ExpenseSources.OrderByDescending(s => s.Value).Take(3))
            {
                topTotal += source.Value;
                var row = Ui.Row(right, 28);
                Ui.Size(Ui.Label(row, source.Key, 16), 0, 28, 1);
                ReportCell(row, ReportMoney(source.Value) + $"  {source.Value / (double)Math.Max(1, cash.Expense.Cents):0%}", 175, Ui.Warn);
            }
            if (topTotal < cash.Expense.Cents) ReportText(right, "其余支出  " + ReportMoney(cash.Expense.Cents - topTotal), 15, Ui.Dim);
            if (cash.ExpenseSources.Count == 0) ReportText(right, "暂无支出", 16, Ui.Dim);
            int day = selectedDay >= from.TotalDays && selectedDay <= to.TotalDays ? selectedDay
                : largest.Length > 0 ? largest[0].Date.TotalDays : to.TotalDays;
            var date = new GameDate(day);
            ReportText(right, $"{date.Month}/{date.Day} · 当天明细", 19, Ui.Accent, 30);
            int index = day - from.TotalDays;
            ReportText(right, "流入 " + ReportMoney(cash.IncomeDays[index]) + "    流出 " + ReportMoney(cash.ExpenseDays[index]), 16);
            var daily = entries.Where(e => e.Date.TotalDays == day).OrderByDescending(e => Math.Abs(e.Amount.Cents)).ToArray();
            Transform detail = daily.Length > 4 ? Ui.Scroll(right, 124) : right;
            foreach (var e in daily)
            {
                var row = Ui.Row(detail, 27);
                Ui.Size(Ui.Label(row, e.Category, 15), 0, 27, 1);
                ReportCell(row, SignedReportCash(e.Amount), 140, e.Amount.IsNegative ? Ui.Warn : Ui.Good);
            }
            if (daily.Length == 0) ReportText(detail, "当天没有收支记录。", 16, Ui.Dim);
            ReportText(parent, "钱包流入和流出按实际收付统计，内部调拨单列。门店收支按各门店账户统计。", 15, Ui.Dim, 28);
        }

        private double? ReportPriceValue(PriceDay day, int group)
        {
            if (!GameSession.HasComparablePriceQuote(day, group)) return null;
            // Series indices are reproducible from the day and the saved commodity seed.
            if (IsModelPriceGroup(group))
                return IndustryCycles.ModelFactor(ModelPriceSeries(group), day.Day, S.Market.CommoditySeed) * 100;
            return day.Prices[group] / 100;
        }

        private double? ComparePrice(PriceDay current, PriceDay baseline, int group)
        {
            double? before = ReportPriceValue(baseline, group);
            return before > 0 ? (ReportPriceValue(current, group) / before - 1) * 100 : null;
        }

        private string PriceQuote(PriceDay day, int group)
        {
            double? value = ReportPriceValue(day, group);
            if (!value.HasValue) return "—";
            return IsPropertyPriceGroup(group) || IsModelPriceGroup(group) ? value.Value.ToString("0.00")
                : "¥" + value.Value.ToString("#,0.##");
        }
        private void BuildPriceDashboard(Transform parent, int start, int end, ReportPriceViewState state, Action rebuild, bool live)
        {
            var history = S.PriceDays;
            var alertSnapshot = live && state.AlertDay.HasValue && state.AlertDay.Value < S.Clock.Today.TotalDays
                ? history.FirstOrDefault(d => d.Day == state.AlertDay.Value) : null;
            var current = live ? alertSnapshot ?? S.CurrentMarketPriceSnapshot
                : end == S.Clock.Today.TotalDays ? S.CurrentMarketPriceSnapshot : history.FirstOrDefault(d => d.Day == end);
            if (current == null) { ReportText(parent, "本期暂无价格记录。", 18, Ui.Dim); return; }
            // Do not substitute an arbitrarily old observation for a missing previous close.
            var baseline = history.FirstOrDefault(d => d.Day == (live ? current.Day - 1 : start - 1));
            if (!live && start == 0) baseline = history.FirstOrDefault(d => d.Day == 0);
            var week = history.FirstOrDefault(d => d.Day == current.Day - 7);
            var groups = Enumerable.Range(0, ModelPriceGroupStart + ModelProducts.SeriesIds.Length).ToArray();
            var changes = groups.Select(g => ComparePrice(current, baseline, g)).ToArray();
            var comparable = groups.Where(g => !IsPropertyPriceGroup(g) && changes[g].HasValue).ToArray();
            int[] up = comparable.Where(g => changes[g] >= .005).OrderByDescending(g => changes[g]).ToArray();
            int[] down = comparable.Where(g => changes[g] <= -.005).OrderBy(g => changes[g]).ToArray();
            string dailyChangeLabel = alertSnapshot == null ? "今日变化" : "当日变化";
            if (alertSnapshot != null)
            {
                var date = Ui.Row(parent, 32);
                Ui.Size(Ui.Label(date, $"异动当日 · {new GameDate(current.Day)}    |    对比前一日 / 7 日前", 17, color: Ui.Dim), 0, 32, 1);
                Ui.Size(Ui.Button(date, "查看今日", () => { state.AlertDay = null; rebuild(); }, 15), 112, 32);
            }
            else if (live) ReportText(parent, $"实时报价 · {S.Clock.Today}  {S.Clock.Now.Hour:00}:{S.Clock.Now.Minute:00}    |    对比昨日 / 7 日前", 17, Ui.Dim, 32);
            var cards = Ui.Row(parent, 106, 8);
            ReportCard(cards, live ? dailyChangeLabel : "本期变化", $"<color=#{ColorUtility.ToHtmlStringRGB(Ui.Good)}>↑ {up.Length}</color>     <color=#{ColorUtility.ToHtmlStringRGB(Ui.Warn)}>↓ {down.Length}</color>     — {comparable.Length - up.Length - down.Length}",
                comparable.Length == 0 ? "暂无相邻基准日记录" : "同口径品类数量 · 房产单列", Ui.Accent, UiIcon.Pricing);
            void Extreme(int[] indices, string title, Color tint)
            {
                int g = indices.FirstOrDefault();
                ReportCard(cards, title + (indices.Length == 0 ? "" : " · " + ReportPriceGroupName(g)), indices.Length == 0 ? "—" : PriceMovement(changes[g].Value),
                    indices.Length == 0 ? "暂无符合条件的品类" : PriceQuote(baseline, g) + " → " + PriceQuote(current, g), tint, UiIcon.Report);
            }
            Extreme(up, "↑ 最大变化", Ui.Good); Extreme(down, "↓ 最大变化", Ui.Warn);
            ReportText(parent, baseline == null ? "缺少相邻基准日记录，变化显示 —；仍可查看已有报价与历史走势。"
                : $"对比基准：{new GameDate(baseline.Day)}。点击品类可查看实际报价走势、公开消息和报价口径。", 16, Ui.Accent, 34);
            int bodyHeight = live ? 472 : 402;
            var body = Ui.Row(parent, bodyHeight, 10);
            var left = ReportPanel(body, "PriceTable", bodyHeight, 1.65f);
            var right = ReportPanel(body, "PriceDetail", bodyHeight);
            var filters = Ui.Row(left, 32, 4);
            string[] names = { live ? dailyChangeLabel : "本期变化", "商品与生活", "电脑配件", "房产与租金", "模型行情" };
            for (int i = 0; i < names.Length; i++)
            {
                int f = i;
                Ui.Size(Ui.Button(filters, names[i], () => { state.Filter = f; state.Selected = -1; rebuild(); }, 15,
                    Ui.SelectedButton(state.Filter == f)), 0, 32, 1);
            }
            int property = GameSession.PropertyPriceGroupStart;
            var visible = groups.Where(g => state.Filter switch
                {
                    1 => g >= 6 && g < property,
                    2 => g < 6,
                    3 => IsPropertyPriceGroup(g),
                    ModelPriceFilter => IsModelPriceGroup(g),
                    _ => !IsPropertyPriceGroup(g) && changes[g].HasValue && Math.Abs(changes[g].Value) >= .005
                })
                .OrderByDescending(g => state.Filter == 0 ? Math.Abs(changes[g] ?? 0) : 0).ToArray();
            var header = Ui.Row(left, 28, 4);
            Ui.Size(Ui.Label(header, "品类", 15, color: Ui.Dim), 0, 28, 1);
            ReportCell(header, state.Filter == ModelPriceFilter ? "系列指数" : "参考报价", 112, Ui.Dim);
            ReportCell(header, live ? alertSnapshot == null ? "较昨日" : "较前一日" : "较期初", 96, Ui.Dim);
            if (live) ReportCell(header, "较 7 日前", 96, Ui.Dim);
            else ReportCell(header, "基准报价", 112, Ui.Dim);
            if (!visible.Contains(state.Selected)) state.Selected = (visible.Length == 0 ? -1 : visible[0]);
            const int priceRowHeight = 56;
            int listHeight = bodyHeight - 94;
            bool overflow = visible.Length * (priceRowHeight + 5) - 5 > listHeight;
            Transform list = overflow ? Ui.Scroll(left, listHeight) : left;
            foreach (int g in visible)
            {
                var row = Ui.Row(list, priceRowHeight, 8);
                Ui.Size(Ui.Button(row, ReportPriceGroupName(g) + "  ›", () => { state.Selected = g; rebuild(); }, 18,
                    Ui.SelectedButton(state.Selected == g)), 0, priceRowHeight, 1).name = "EconomicPriceGroup_" + g;
                ReportCell(row, PriceQuote(current, g), 112);
                ReportCell(row, changes[g].HasValue ? PriceMovement(changes[g].Value) : "—", 96,
                    changes[g].HasValue ? PriceMovementColor(changes[g].Value) : Ui.Dim);
                var secondary = live ? ComparePrice(current, week, g) : null;
                ReportCell(row, live ? secondary.HasValue ? PriceMovement(secondary.Value) : "—" : PriceQuote(baseline, g),
                    live ? 96 : 112, live && secondary.HasValue ? PriceMovementColor(secondary.Value) : Ui.Dim);
            }
            if (visible.Length == 0)
            {
                ReportText(left, "本期暂无可比较的变化。", 17, Ui.Dim);
                Ui.Size(Ui.Button(left, "查看商品与生活", () => { state.Filter = 1; rebuild(); }, 17), -1, 40);
            }
            int selected = state.Selected;
            if (selected >= 0)
            {
                bool isModel = IsModelPriceGroup(selected);
                string series = isModel ? ModelPriceSeries(selected) : null;
                ReportText(right, ReportPriceGroupName(selected), 21, Ui.Accent, 26);
                ReportText(right, PriceQuote(current, selected), 28, Ui.Accent, 30).fontStyle = FontStyle.Bold;
                ReportText(right, isModel ? "系列价格指数 · 100 = 基准价 · 同系列一起涨跌"
                    : IsPropertyPriceGroup(selected) ? "挂牌指数 · 100 = 基准水平"
                    : GameSession.IsWholesalePriceGroup(selected) ? "标准批发均价 · 供货条件以供应商为准"
                    : "零售参考均价 · 按品类统计", 14, Ui.Dim, 20);
                var points = history.Where(d => d.Day >= (live ? Math.Max(0, current.Day - 29) : start - 1) && d.Day <= current.Day
                    && d.Day != current.Day).Append(current)
                    .Select(d => (d.Day, Value: ReportPriceValue(d, selected)))
                    .Where(p => p.Value.HasValue).ToArray();
                var trend = Ui.Size(Ui.Rect(right, "SelectedPriceTrend"), -1, 94).gameObject.AddComponent<ReportPriceTrendGraphic>();
                trend.Initialize(points.Select(p => p.Day).ToArray(), points.Select(p => p.Value.Value).ToArray());
                var news = IndustryCycles.CommodityEventOn(current.Day, S.Market.CommoditySeed);
                bool relevant = news.IsActive(current.Day) && (isModel ? news.Key == series : news.Name == ReportPriceGroupName(selected));
                ReportText(right, "相关公开消息", 17, Ui.Accent, 22);
                ReportText(right, relevant ? news.Headline : isModel ? IndustryCycles.ModelNews(series, current.Day)
                    : "暂无已确认的相关公开消息。", 15, Ui.Dim, 32);
                ReportText(right, changes[selected].HasValue ? "基准 " + PriceQuote(baseline, selected) + " → " + PriceQuote(current, selected)
                    + "  " + PriceMovement(changes[selected].Value) : "—  缺少同口径基准报价", 15, Ui.Dim, 24);
                if (isModel)
                {
                    var models = ModelProducts.All.Where(p => p.ModelSeries == series).Select(p => p.Name);
                    ReportText(right, "系列款式", 17, Ui.Accent, 22);
                    ReportText(right, string.Join("、", models), 15, Ui.Dim, 46);
                }
            }
            else ReportText(right, "选择左侧品类查看详情。", 17, Ui.Dim);
            var actions = Ui.Row(parent, 34);
            Ui.Size(Ui.Label(actions, "模型系列与房产显示指数，其他商品显示元。", 14, color: Ui.Dim), 0, 34, 1);
            if (selected >= 0 && IsModelPriceGroup(selected))
                Ui.Size(Ui.Button(actions, "查看系列商品", () =>
                {
                    _modelSeries = ModelPriceSeries(selected);
                    OpenCityModelCatalog();
                }, 15), 132, 32);
            else Ui.Size(Ui.Button(actions, "查看具体商品", OpenCityProcurement, 15), 132, 32);
            Ui.Size(Ui.Button(actions, "查看我的资产", () => OpenAssetWorkspace(), 15), 132, 32);
        }
    }
}
