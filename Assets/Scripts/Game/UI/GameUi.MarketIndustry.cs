using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using UnityEngine;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private static (string Label, int Direction, bool Strong) IndustryImpact(double deviation) => deviation switch
        {
            >= .25 => ("大幅推高", 1, true), >= .05 => ("小幅推高", 1, false),
            <= -.25 => ("大幅压低", -1, true), <= -.05 => ("小幅压低", -1, false), _ => ("几乎无影响", 0, false)
        };

        private void BuildIndustryNews(Window window, PriceDay today, Action openCompetition)
        {
            var title = Ui.Row(window.Content, 34, 6);
            Ui.Size(Ui.Label(title, "什么在火，什么在凉", 24, color: Ui.TextColor), 0, 34, 1);
            foreach (double example in new[] { .3, .1, 0, -.1, -.3 })
            {
                var impact = IndustryImpact(example);
                MarketBadge(title, impact.Label, impact.Direction, impact.Strong, 88);
            }
            ReportText(window.Content, "热度看接下来的方向，影响看现价与平时的差距。", 16, Ui.Dim, 25);
            var news = IndustryCycles.CommodityEventOn(today.Day, S.Market.CommoditySeed);
            bool hasNews = news.IsActive(today.Day);
            var banner = ReportPanel(Ui.Row(window.Content, 60), "MajorIndustryEvent", 60);
            ReportText(banner, hasNews ? "行业大事件 · " + news.Name : "行业大事件 · 目前没有", 18, Ui.TextColor, 22);
            ReportText(banner, hasNews ? news.Headline + "。出现时会弹窗通知。" : "缺货、过剩等行业大事件出现时会弹窗通知。", 15, Ui.Dim, 21);

            var rows = new List<(MarketQuote Quote, int Heat, bool Strong, double Impact, string Reason, string Next, bool Sold)>();
            foreach (var model in MarketQuoteRows(QuoteCategory.Models, today))
            {
                int phase = IndustryCycles.ModelPhase(model.Id, today.Day);
                int heat = phase < 8 ? 0 : phase is >= 22 and < 34 ? -1 : 1;
                int milestones = heat < 0 ? (34 - phase + 40) % 40 : phase < 8 ? 8 - phase : (19 - phase + 40) % 40;
                string next = heat < 0 ? $"{milestones} 天后到周期低位。" : phase < 8 ? $"{milestones} 天后进入升温期。"
                    : phase >= 34 ? "已过低位，档口逐渐恢复常规报价。" : milestones <= 2 || phase is >= 19 and < 22
                        ? "近期处于周期高位。" : $"{milestones} 天后到周期高位。";
                string reason = MarketQuoteNews(model, today.Day);
                string prefix = model.Name + "：";
                if (reason.StartsWith(prefix, StringComparison.Ordinal)) reason = reason.Substring(prefix.Length);
                rows.Add((model, heat, phase is >= 14 and < 22 or >= 28 and < 34, MajorIndustryImpact(hasNews && news.Key == model.Id, news, model.Value(today.Day).Value / model.Normal.Value - 1),
                    reason, next, S.MyShops.Any(shop => shop.RetailKind == "models" && shop.Sim.GoodsOnShelves().Any(g => Gifts.Get(g.Key)?.ModelSeries == model.Id))));
            }

            foreach (var hardware in MarketQuoteRows(QuoteCategory.Hardware, today))
            {
                var confirmed = HardwareQuoteNews(hardware.Id, today.Day);
                bool commodity = hasNews && news.Key == hardware.Id;
                if (!commodity && confirmed == null) continue;
                double deviation = hardware.Value(today.Day).Value / hardware.Normal.Value - 1;
                double move = MarketQuoteChange(hardware, today, 1) ?? 0;
                if (!commodity && Math.Abs(move) < .5 && Math.Abs(deviation) < .05) continue;
                rows.Add((hardware, Math.Sign(move), commodity && news.IsVolatile(today.Day), MajorIndustryImpact(commodity, news, deviation),
                    commodity ? news.Headline : confirmed.Headline,
                    commodity ? IndustryEventOutlook(news, today.Day) : "这轮需求变化的影响会随时间逐渐减弱。",
                    S.MyShops.Any(shop => shop.RetailKind == "computer" && PartCatalog.All.Any(part => part.Category.ToString() == hardware.Id && shop.Sim.OnShelf(part) > 0))));
            }

            foreach (var category in new[] { QuoteCategory.Clothing, QuoteCategory.Food })
            {
                var quote = MarketQuoteRows(category, today).Single();
                string key = category == QuoteCategory.Food ? Gifts.FarmBusiness : ClothingProducts.Business;
                bool commodity = hasNews && news.Key == key;
                bool changingSeason = category == QuoteCategory.Clothing && Enumerable.Range(-6, 13)
                    .Any(offset => CityWeather.Season((long)Math.Max(0, today.Day + offset) * 1440) != CityWeather.Season((long)today.Day * 1440));
                if (!commodity && !changingSeason) continue;
                double deviation = quote.Value(today.Day).Value / quote.Normal.Value - 1;
                double move = MarketQuoteChange(quote, today, 1) ?? 0;
                rows.Add((quote, Math.Sign(move), commodity && news.IsVolatile(today.Day), MajorIndustryImpact(commodity, news, deviation),
                    commodity ? news.Headline : MarketQuoteNews(quote, today.Day),
                    commodity ? IndustryEventOutlook(news, today.Day) : "顾客会优先选当季款。",
                    S.MyShops.Any(shop => category == QuoteCategory.Clothing
                        ? shop.RetailKind == "clothing" && shop.Sim.GoodsOnShelves().Any(g => ClothingProducts.IsClothing(g.Key))
                        : shop.RetailKind == "restaurant")));
            }

            const int rowHeight = 58;
            var table = ReportPanel(Ui.Row(window.Content, 506), "MarketIndustryTable", 506);
            var head = Ui.Row(table, 28, 8);
            IndustryColumns(head, "品类", "热度", "对价格的影响", "走势", "为什么 · 接下来");
            Transform list = rows.Count > 7 ? Ui.Scroll(table, 446) : table;
            foreach (var entry in rows.OrderByDescending(row => row.Heat).ThenByDescending(row => row.Impact))
            {
                var row = Ui.Row(list, rowHeight, 8);
                Ui.Trim(row, "MarketIndustryRule", Ui.FlatCardEdge, 0);
                var identity = Ui.Rect(row, "IndustryQuote");
                Ui.Size(identity, 192, rowHeight, 0);
                Ui.VList(identity, 1, 0);
                string category = entry.Quote.Category == QuoteCategory.Models ? "模型 · "
                    : entry.Quote.Category == QuoteCategory.Hardware ? "电脑配件 · " : "";
                ReportText(identity, category + entry.Quote.Name, 17, Ui.TextColor, entry.Sold ? 29 : 52).fontStyle = FontStyle.Bold;
                if (entry.Sold)
                {
                    var badgeRow = Ui.Row(identity, 20);
                    var badge = Ui.Size(Ui.FlatPanel(badgeRow, "IndustrySoldBadge", Ui.PendingSurface, Ui.FlatHotEdge), 111, 20, 0);
                    Ui.Label(badge.transform, "★ 你的店在卖", 13, TextAnchor.MiddleCenter).rectTransform.Fill();
                }
                MarketBadge(row, entry.Heat == 0 ? "→ 平稳" : entry.Heat > 0 ? entry.Strong ? "↗ 走红" : "↗ 升温"
                    : entry.Strong ? "↘ 退潮" : "↘ 降温", entry.Heat, entry.Strong, 104);
                var impact = IndustryImpact(entry.Impact);
                MarketBadge(row, impact.Label, impact.Direction, impact.Strong, 124);
                if (entry.Quote.Category == QuoteCategory.Models)
                {
                    int[] days = Enumerable.Range(Math.Max(0, today.Day - 11), 34).ToArray();
                    var chart = Ui.Size(Ui.Rect(row, "IndustryMiniTrend"), 120, 43).gameObject.AddComponent<ReportPriceTrendGraphic>();
                    chart.Initialize(days, days.Select(day => entry.Quote.Value(day).Value).ToArray(), today.Day, entry.Quote.Normal, true);
                }
                else Ui.Size(Ui.Label(row, "—", 15, TextAnchor.MiddleCenter, Ui.Dim), 120, 43);
                var copy = Ui.Rect(row, "IndustryOutlook");
                Ui.Size(copy, 0, rowHeight, 1);
                Ui.VList(copy, 1, 0);
                ReportText(copy, entry.Reason, 16, Ui.TextColor, 26);
                ReportText(copy, entry.Next, 15, Ui.Dim, 24);
            }
            if (rows.Count == 0) ReportText(table, "近期没有明显变化。", 17, Ui.Dim);
            var active = S.CityCompetitions.Where(e => e.Scheduled && S.CompetitionActive(e)).ToArray();
            if (active.Length > 0)
            {
                var footer = Ui.Row(window.Content, 56, 12);
                var status = Ui.Size(Ui.FlatPanel(footer, "CompetitionIndustryStatus", Ui.PendingSurface, Ui.FlatHotEdge), 0, 52, 1);
                Ui.Label(status.transform, $"同行动作 · 进行中 {active.Length} 件    {S.CityCompetitionTitle(active[0])} · {S.CompetitionStatus(active[0])}",
                    18).rectTransform.Fill(10);
                Ui.Size(Ui.Button(footer, "去应对", openCompetition, 17, Ui.ButtonHot), 128, 42);
            }
        }

        private static double MajorIndustryImpact(bool affected, CommodityPriceEvent news, double deviation) =>
            !affected ? deviation : news.RaisesPrice ? Math.Max(.25, deviation) : Math.Min(-.25, deviation);

        private static string IndustryEventOutlook(CommodityPriceEvent news, int day) => news.IsVolatile(day)
            ? "供需仍在变动，随后会逐步回到常态。" : "冲击正在消化，行情会逐步回到常态。";

        private static void IndustryColumns(Transform row, string category, string heat, string impact, string trend, string reason)
        {
            foreach (var column in new[] { (category, 192), (heat, 104), (impact, 124), (trend, 120) })
                Ui.Size(Ui.Label(row, column.Item1, 15, color: Ui.Dim), column.Item2, 28);
            Ui.Size(Ui.Label(row, reason, 15, color: Ui.Dim), 0, 28, 1);
        }
    }
}
