using System;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void BuildClothingPurchaseBrief(Transform row)
        {
            long minute = S.Clock.Now.TotalMinutes;
            string season = CityWeather.Season(minute);
            double temperature = S.CityAirTemperature;
            string category = season switch { "夏" => "夏装", "冬" => "冬装", _ => "春秋装" };
            var suggested = Outfits.All.Where(item => item.Id != Outfits.Default && ClothingProducts.IsInSeason(item.ProductId, minute))
                .OrderBy(item => Math.Max(0, Math.Max(item.ComfortMinC - temperature, temperature - item.ComfortMaxC)))
                .ThenBy(item => item.WholesaleBasePrice.Cents).FirstOrDefault();
            string advice = suggested?.VisualPreset switch
            {
                "jacket" when temperature < 16 => " · 今天偏凉，优先看夹克",
                "jacket" => " · 优先看夹克",
                "short" or "sport" => " · 优先看轻薄短袖",
                "winter" => " · 优先看保暖厚外套",
                "long" or "sport_long" => " · 优先看长袖",
                _ => ""
            };
            var card = Ui.Size(Ui.FlatPanel(row, "ClothingPurchaseBrief", Ui.SuccessSurface, Ui.FlatWellEdge), 0, 34, 1);
            card.raycastTarget = false;
            string summary = Ui.Emphasize($"{season}季 {temperature:0}°C", Ui.Good) + $" · <b>{category}更好卖</b>{advice}";
            var text = Ui.Label(card.transform, summary, 15);
            text.rectTransform.Anchor(0, 0, 1, 1, 8, 0, 8, 0);
        }

        private void BuildPurchaseSupplyBrief(Transform parent, Place source)
        {
            if (source == null) return;
            if (source.Kind == PlaceKind.Wholesaler || source.Business == ModelProducts.Business)
                BuildDailySupplyMovers(parent, source.Business == ModelProducts.Business);
            else if (source.Business == GameSession.FarmBusiness)
            {
                var row = BuildSupplyBriefRow(parent, "FarmFishOfTheWeek", $"本周鱼货 · 每种限 {GameSession.FarmFishWeeklyLimit} 条", 178);
                foreach (var fish in S.FarmFishThisWeek)
                {
                    int remaining = S.CitySupplierRemaining(source.Id, "produce:" + fish.Id);
                    string stock = remaining > 0 ? $"剩 {remaining} 条" : "售罄";
                    Ui.Size(Ui.Label(row, $"<b>{fish.Name}</b> · {stock}", 15, color: remaining > 0 ? Ui.TextColor : Ui.Dim),
                        0, 32, 1);
                }
            }
        }

        private static RectTransform BuildSupplyBriefRow(Transform parent, string name, string heading, int headingWidth)
        {
            var band = Ui.Size(Ui.FlatPanel(parent, name, Ui.FlatWell, Ui.FlatWellEdge), -1, 34);
            band.raycastTarget = false;
            var row = Ui.Row(band.transform, 34, 8).Anchor(0, 0, 1, 1, 8, 0, 8, 0);
            Ui.Size(Ui.Label(row, heading, 15, color: Ui.Accent), headingWidth, 32);
            return row;
        }

        private void BuildDailySupplyMovers(Transform parent, bool models, bool refreshWithCounter = false)
        {
            var row = BuildSupplyBriefRow(parent, "DailySupplyMovers", "今日行情", 75);
            var rise = Ui.Size(Ui.Label(row, "", 15), 0, 32, 1);
            var fall = Ui.Size(Ui.Label(row, "", 15), 0, 32, 1);
            int shownDay = -1;
            void Refresh()
            {
                int day = S.Clock.Today.TotalDays;
                if (day == shownDay) return;
                shownDay = day;
                var yesterday = S.PriceDays.LastOrDefault(price => price.Day == day - 1);
                if (day == 0 || !models && yesterday == null)
                {
                    rise.text = "暂无昨日行情";
                    rise.color = Ui.Dim;
                    fall.text = "";
                    return;
                }

                var moves = models
                    ? ModelProducts.SeriesIds.Select(series => (Name: ModelProducts.SeriesName(series), Change:
                        IndustryCycles.ModelFactor(series, day, S.Market.CommoditySeed) /
                        IndustryCycles.ModelFactor(series, day - 1, S.Market.CommoditySeed) - 1))
                    : PartCatalog.Categories.Select((category, i) => (Name: PartCatalog.CategoryName(category), Change:
                        PartCatalog.All.Where(part => part.Category == category).Average(part => (double)S.Market.PriceOf(part).Cents)
                        / yesterday.Prices[i] - 1));
                var sorted = moves.OrderBy(move => move.Change).ToArray();
                SetMove(rise, sorted[sorted.Length - 1], true);
                SetMove(fall, sorted[0], false);
            }
            Refresh();
            if (refreshWithCounter) _counterRefresh.Add(Refresh);

            static void SetMove(Text text, (string Name, double Change) move, bool rising)
            {
                bool exists = rising ? move.Change >= .00005 : move.Change <= -.00005;
                string heading = rising ? "领涨" : "领跌";
                text.text = exists ? $"{heading}  <b>{move.Name}</b>  {PriceMovement(move.Change * 100)}" : rising ? "今日无上涨" : "今日无下跌";
                text.color = exists ? (rising ? Ui.Good : Ui.Warn) : Ui.Dim;
            }
        }
    }
}
