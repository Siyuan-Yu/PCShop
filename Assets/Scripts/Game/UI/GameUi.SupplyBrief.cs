using System;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private const int SupplyBriefHeight = 44;
        private const int SupplyTileHeight = 38;

        private void BuildClothingPurchaseBrief(Transform row)
        {
            long minute = S.Clock.Now.TotalMinutes;
            string season = CityWeather.Season(minute);
            double temperature = S.CityAirTemperature;
            string category = season switch { "夏" => "夏装", "冬" => "冬装", _ => "春秋装" };
            var suggested = Outfits.All.Where(item => !item.StarterOnly && ClothingProducts.IsInSeason(item.ProductId, minute))
                .OrderBy(item => Math.Max(0, Math.Max(item.ComfortMinC - temperature, temperature - item.ComfortMaxC)))
                .ThenBy(item => item.WholesaleBasePrice.Cents).FirstOrDefault();
            string advice = suggested?.VisualPreset switch
            {
                "jacket" => " · 优先看夹克",
                "short" or "sport" => " · 优先看轻薄短袖",
                "winter" => " · 优先看保暖厚外套",
                "long" or "sport_long" => " · 优先看长袖",
                _ => ""
            };
            var card = Ui.Size(Ui.FlatPanel(row, "ClothingPurchaseBrief", Ui.SuccessSurface, Ui.Good), 0, 34, 1);
            card.raycastTarget = false;
            var content = Ui.Row(card.transform, 34, 9).Anchor(0, 0, 1, 1, 3, 3, 9, 3);
            AddSupplyBriefHeading(content, $"{season}季 {temperature:0}°C", 110, 28);
            string summary = Ui.Emphasize(category + "更好卖", Ui.Good) + advice;
            Ui.Size(Ui.Label(content, summary, 17), 0, 28, 1);
        }

        private void BuildPurchaseSupplyBrief(Transform parent, Place source)
        {
            if (source == null) return;
            if (source.Kind == PlaceKind.Wholesaler || source.Business == ModelProducts.Business)
                BuildDailySupplyMovers(parent, source.Business == ModelProducts.Business);
            else if (source.Business == GameSession.FarmBusiness)
            {
                var row = BuildSupplyBriefRow(parent, "FarmFishOfTheWeek",
                    $"本周鱼货\n<size=15>每种限 {GameSession.FarmFishWeeklyLimit} 条</size>", 130);
                foreach (var fish in S.FarmFishThisWeek)
                {
                    int remaining = S.CitySupplierRemaining(source.Id, "produce:" + fish.Id);
                    var (surface, ink) = remaining switch
                    {
                        0 => (Ui.WarningSurface, Ui.Warn),
                        <= 3 => (Ui.PendingSurface, Ui.Accent),
                        _ => (Ui.SuccessSurface, Ui.Good)
                    };
                    var tile = AddSupplyBriefTile(row, "FishStock_" + fish.Id, surface, ink);
                    var content = SupplyTileContent(tile);
                    ItemPortrait(content, fish.Id, 32);
                    Ui.Size(Ui.Label(content, fish.Name, 17), 0, SupplyTileHeight, 1).fontStyle = FontStyle.Bold;
                    string stock = remaining > 0 ? $"剩 {remaining} 条" : "售罄";
                    Ui.Size(Ui.Label(content, stock, 19, TextAnchor.MiddleRight, ink), 77, SupplyTileHeight)
                        .fontStyle = FontStyle.Bold;
                }
            }
        }

        private static RectTransform BuildSupplyBriefRow(Transform parent, string name, string heading, int headingWidth)
        {
            var band = Ui.Size(Ui.FlatPanel(parent, name, Ui.FlatBand, Ui.SelectionEdge), -1, SupplyBriefHeight);
            band.raycastTarget = false;
            var row = Ui.Row(band.transform, SupplyTileHeight, 6).Anchor(0, 0, 1, 1, 4, 3, 4, 3);
            AddSupplyBriefHeading(row, heading, headingWidth, SupplyTileHeight);
            return row;
        }

        private static void AddSupplyBriefHeading(Transform parent, string heading, int width, int height)
        {
            var plate = Ui.Size(Ui.FlatPanel(parent, "SupplyBriefHeading", Ui.Chrome), width, height);
            plate.raycastTarget = false;
            var label = Ui.Label(plate.transform, heading, 18, TextAnchor.MiddleCenter, Ui.ChromeInk);
            label.fontStyle = FontStyle.Bold;
            label.lineSpacing = .9f;
            label.rectTransform.Fill();
        }

        private static Image AddSupplyBriefTile(Transform parent, string name, Color surface, Color ink)
        {
            var tile = Ui.Size(Ui.FlatPanel(parent, name, surface, Color.Lerp(surface, ink, .45f)), 0, SupplyTileHeight, 1);
            tile.raycastTarget = false;
            return tile;
        }

        private static RectTransform SupplyTileContent(Image tile)
        {
            var content = Ui.Row(tile.transform, SupplyTileHeight, 6).Anchor(0, 0, 1, 1, 8, 0, 8, 0);
            content.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            return content;
        }

        private void BuildDailySupplyMovers(Transform parent, bool models, bool refreshWithCounter = false)
        {
            var row = BuildSupplyBriefRow(parent, "DailySupplyMovers",GameText.Translate("今日行情"),108);
            var rise = AddMoveTile("TopGainer");
            var fall = AddMoveTile("TopLoser");
            int shownDay = -1;
            void Refresh()
            {
                int day = S.Clock.Today.TotalDays;
                if (day == shownDay) return;
                shownDay = day;
                var yesterday = S.PriceDays.LastOrDefault(price => price.Day == day - 1);
                if (day == 0 || !models && yesterday == null)
                {
                    SetMove(rise, true, emptyText: "暂无昨日行情");
                    fall.tile.gameObject.SetActive(false);
                    return;
                }

                fall.tile.gameObject.SetActive(true);
                var moves = models
                    ? ModelProducts.SeriesIds.Select(series => (Name: ModelProducts.SeriesName(series), Change:
                        IndustryCycles.ModelFactor(series, day, S.Market.CommoditySeed) /
                        IndustryCycles.ModelFactor(series, day - 1, S.Market.CommoditySeed) - 1))
                    : PartCatalog.Categories.Select((category, i) => (Name: PartCatalog.CategoryName(category), Change:
                        PartCatalog.All.Where(part => part.Category == category).Average(part => (double)S.Market.PriceOf(part).Cents)
                        / yesterday.Prices[i] - 1));
                var sorted = moves.OrderBy(move => move.Change).ToArray();
                SetMove(rise, true, sorted[sorted.Length - 1]);
                SetMove(fall, false, sorted[0]);
            }
            Refresh();
            if (refreshWithCounter) _counterRefresh.Add(Refresh);

            (Image tile, Text caption, Text amount) AddMoveTile(string name)
            {
                var tile = AddSupplyBriefTile(row, name, Ui.FlatWell, Ui.FlatWellEdge);
                var content = SupplyTileContent(tile);
                var caption = Ui.Size(Ui.Label(content, "", 17), 0, SupplyTileHeight, 1);
                caption.lineSpacing = .9f;
                var amount = Ui.Size(Ui.Label(content, "", 19, TextAnchor.MiddleRight), 90, SupplyTileHeight);
                amount.fontStyle = FontStyle.Bold;
                return (tile, caption, amount);
            }

            static void SetMove((Image tile, Text caption, Text amount) card, bool rising,
                (string Name, double Change) move = default, string emptyText = null)
            {
                bool exists = rising ? move.Change >= .00005 : move.Change <= -.00005;
                Color ink = exists ? (rising ? Ui.Good : Ui.Warn) : Ui.Dim;
                Color surface = exists ? (rising ? Ui.SuccessSurface : Ui.WarningSurface) : Ui.FlatWell;
                card.tile.color = surface;
                Ui.FlatBorder(card.tile, Color.Lerp(surface, ink, .45f));
                card.caption.text = exists ? $"<size=15>{GameText.Translate(rising ? "领涨" : "领跌")}</size>\n<b>{GameText.Translate(move.Name)}</b>"
                    : GameText.Translate(emptyText ?? (rising ? "今日无上涨" : "今日无下跌"));
                card.caption.color = ink;
                card.amount.text = exists ? PriceMovement(move.Change * 100) : "";
                card.amount.color = ink;
                card.amount.gameObject.SetActive(exists);
            }
        }
    }
}
