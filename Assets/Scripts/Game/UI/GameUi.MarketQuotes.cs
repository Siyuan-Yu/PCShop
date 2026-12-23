using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;
using PCShopSell.Core.Market;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private enum QuoteCategory { Ranking, Hardware, Models, Clothing, Food, Furniture, Vehicles, HomePrice, HomeRent, ShopPrice, ShopRent }
        private static readonly string[] QuoteCategoryNames =
            { "今日变化排行", "电脑配件", "模型", "服装", "食材", "家具", "载具", "住宅售价", "住宅周租", "商铺售价", "商铺周租" };
        private static readonly Color UpSurface = new Color32(0xdc, 0xe7, 0xd4, 255);
        private static readonly Color DownSurface = new Color32(0xf1, 0xdd, 0xd5, 255);
        private static readonly Color NeutralSurface = new Color32(0xe7, 0xe2, 0xd8, 255);
        private QuoteCategory _quoteCategory = QuoteCategory.Models;
        private string _quoteSelection;

        private void OpenPartQuotes(PartCategory category)
        {
            _quoteCategory = QuoteCategory.Hardware;
            _quoteSelection = category.ToString();
            OpenMarketView(3);
        }

        private sealed class MarketQuote
        {
            public string Name, Id;
            public QuoteCategory Category;
            public int Group = -1;
            public double? Normal;
            public Func<int, double?> Value;
        }

        private sealed class MarketQuoteItem
        {
            public string Name, Note;
            public double? Normal, Price, Cost;
        }

        private static string QuoteYuan(double? value) => value.HasValue ? $"¥{value.Value:#,0.##}" : "—";
        private static double? QuoteChange(double? current, double? before) =>
            before > 0 && current.HasValue ? (current.Value / before.Value - 1) * 100 : null;
        private PriceDay QuoteDay(int day) => S.PriceDays.FirstOrDefault(p => p.Day == day);

        private IEnumerable<MarketQuote> MarketQuoteRows(QuoteCategory category, PriceDay today)
        {
            if (category == QuoteCategory.Hardware)
            {
                foreach (var part in PartCatalog.Categories.Select((key, index) => (key, index)))
                    yield return new MarketQuote { Id = part.key.ToString(), Category = category, Name = PartCatalog.CategoryName(part.key),
                        Group = part.index, Normal = PartCatalog.All.Where(p => p.Category == part.key).Average(p => p.BasePrice.Yuan),
                        Value = day => ReportPriceValue(day == today.Day ? today : QuoteDay(day), part.index) };
                yield break;
            }
            if (category == QuoteCategory.Models)
            {
                foreach (string series in ModelProducts.SeriesIds)
                    yield return new MarketQuote { Id = series, Category = category, Name = ModelProducts.SeriesName(series),
                        Normal = ModelProducts.All.Where(p => p.ModelSeries == series).Average(p => p.Price.Yuan),
                        Value = day => S.MarketModelAverage(series, day) };
                yield break;
            }
            int property = (int)category - (int)QuoteCategory.HomePrice;
            if (property >= 0)
            {
                var current = S.MarketPropertyAverage(today, property);
                yield return new MarketQuote { Id = category.ToString(), Category = category, Name = QuoteCategoryNames[(int)category],
                    Group = GameSession.PropertyPriceGroupStart + property,
                    Normal = today.Prices[GameSession.PropertyPriceGroupStart + property] > 0 && current.HasValue
                        ? current.Value / (today.Prices[GameSession.PropertyPriceGroupStart + property] / 10000) : null,
                    Value = day => S.MarketPropertyAverage(day == today.Day ? today : QuoteDay(day), property) };
                yield break;
            }
            var items = MarketQuoteItems(category, null, today.Day).ToArray();
            var goods = category == QuoteCategory.Clothing ? ClothingProducts.All.AsEnumerable()
                : category == QuoteCategory.Food ? S.MarketFoodProducts : null;
            yield return new MarketQuote { Id = category.ToString(), Category = category, Name = QuoteCategoryNames[(int)category],
                Normal = items.Where(i => i.Normal.HasValue).Select(i => i.Normal).DefaultIfEmpty().Average(),
                Value = day => goods != null ? goods.Select(item => S.MarketGoodsQuote(item, day)).DefaultIfEmpty(0).Average()
                    : items.Select(item => item.Price).DefaultIfEmpty().Average() };
        }

        private IEnumerable<MarketQuoteItem> MarketQuoteItems(QuoteCategory category, string selected, int day)
        {
            if (category == QuoteCategory.Hardware)
            {
                var offers = S.EmployeePurchaseCatalog().Where(o => o.Kind == PurchaseGoodsKind.Part).ToLookup(o => o.Id);
                var local = S.InPlayerShop && S.CurrentShop.RetailKind == "computer" ? S.CurrentShop : null;
                foreach (var item in PartCatalog.All.Where(part => part.Category.ToString() == selected))
                {
                    int count = local?.Sim.Stock.CountAll(item) ?? S.MyShops.Sum(shop => shop.Sim.Stock.CountAll(item));
                    var offer = offers[item.Id].OrderBy(o => o.Price.Cents).FirstOrDefault();
                    yield return new MarketQuoteItem { Name = item.Name, Cost = offer?.Price.Yuan,
                        Price = (local?.Sim.PriceOf(item) ?? S.Market.PriceOf(item)).Yuan, Note = $"{count} 件" };
                }
                yield break;
            }
            if (category is QuoteCategory.Models or QuoteCategory.Food or QuoteCategory.Clothing)
            {
                var goods = category == QuoteCategory.Models ? ModelProducts.All.Where(item => item.ModelSeries == selected)
                    : category == QuoteCategory.Clothing ? ClothingProducts.All.AsEnumerable() : S.MarketFoodProducts;
                foreach (var item in goods)
                    yield return new MarketQuoteItem { Name = item.Name + (item.LimitedEdition ? " · 漫展限定" : ""),
                        Price = S.MarketGoodsQuote(item, day), Normal = item.Price.Yuan,
                        Cost = item.WholesalePrice.IsPositive
                            ? item.WholesalePrice.Scale(IndustryCycles.GoodsFactor(item, day, S.Market.CommoditySeed) * S.ExpoGoodsWholesaleFactor(item.Id, day)).Yuan : null };
                yield break;
            }
            if (category == QuoteCategory.Furniture)
            {
                foreach (var item in FurnitureCatalog.All.Where(item => !item.Starter && !item.Honor))
                    yield return new MarketQuoteItem { Name = item.Name, Normal = item.Price.Yuan, Price = item.Price.Yuan };
                yield break;
            }
            if (category == QuoteCategory.Vehicles)
            {
                foreach (var item in Vehicles.All.Where(item => item.Purchasable))
                    yield return new MarketQuoteItem { Name = item.Name, Normal = item.Price.Yuan, Price = item.Price.Yuan };
                yield break;
            }
            foreach (var (place, value) in S.MarketPropertyListings((int)category - (int)QuoteCategory.HomePrice))
                yield return new MarketQuoteItem { Name = place.Name, Price = value };
        }

        private double? MarketQuoteChange(MarketQuote row, PriceDay today, int days)
        {
            int before = today.Day - days;
            if (before < 0) return null;
            if (IsPropertyPriceGroup(row.Group) && !S.ComparableMarketPropertyQuotes(today, QuoteDay(before))) return null;
            return QuoteChange(row.Value(today.Day), row.Value(before));
        }

        private double? MarketCategoryChange(QuoteCategory category, PriceDay today)
        {
            var rows = MarketQuoteRows(category, today).ToArray();
            return rows.Select(row => MarketQuoteChange(row, today, 1)).DefaultIfEmpty().Average();
        }

        private void BuildMarketQuoteMenu(Transform parent, PriceDay today, Action<QuoteCategory> select, Action close)
        {
            var overlay = Ui.Rect(parent, "MarketQuoteMenuOverlay").Fill();
            overlay.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Ui.Button(overlay, "", close, 16, Color.clear).GetComponent<RectTransform>().Fill();
            var menu = Ui.FlatPanel(overlay, "MarketQuoteMenu", Ui.FlatBand, Ui.FlatHotEdge).rectTransform
                .Anchor(.75f, 1, .75f, 1, -249, -502, -81, 42);
            Ui.VList(menu, 1, 9);
            for (int i = 0; i < QuoteCategoryNames.Length; i++)
            {
                if (i is 1 or 7) ReportText(menu, i == 1 ? "零售与批发" : "房产", 14, Ui.Dim, 19);
                var category = (QuoteCategory)i;
                var row = Ui.Row(menu, 34, 4);
                var button = Ui.Size(Ui.Button(row, "", () => select(category), 16, Ui.SelectedButton(category == _quoteCategory)), 0, -1, 1);
                var label = Ui.Row(button.transform, 30, 4).Anchor(0, 0, 1, 1, 8, 0, 8, 0);
                Ui.Size(Ui.Label(label, QuoteCategoryNames[i], 16), 0, 30, 1).raycastTarget = false;
                if (i != 0) QuoteMoveCell(label, MarketCategoryChange(category, today), 98);
            }
        }

        private static void QuoteMoveCell(Transform row, double? value, float width)
        {
            var label = ReportCell(row, value.HasValue ? PriceMovement(value.Value) : "—", width);
            label.color = value.HasValue ? PriceMovementColor(value.Value) : Ui.Dim;
        }

        private static void MarketBadge(Transform parent, string text, int direction, bool strong = false, float width = 108)
        {
            Color ink = direction > 0 ? Ui.Good : direction < 0 ? Ui.Warn : Ui.Dim;
            Color background = strong && direction != 0 ? ink : direction > 0 ? UpSurface : direction < 0 ? DownSurface : NeutralSurface;
            var badge = Ui.Size(Ui.FlatPanel(parent, "MarketBadge", background, ink), width, 25, 0);
            if (parent.TryGetComponent<HorizontalLayoutGroup>(out var row)) row.childForceExpandHeight = false;
            badge.raycastTarget = false;
            var label = Ui.Label(badge.transform, text, 14, TextAnchor.MiddleCenter, strong && direction != 0 ? Color.white : ink);
            label.rectTransform.Anchor(0, 0, 1, 1, 3, 0, 3, 0);
            label.color = strong && direction != 0 ? Color.white : ink;
            label.raycastTarget = false;
        }

        private static (string Label, int Direction, bool Strong) ModelPhaseLabel(string series, int day) =>
            IndustryCycles.ModelPhase(series, day) switch
            {
                < 8 => ("预告期", 0, false), < 14 => ("升温期", 1, false), < 22 => ("走红期", 1, true),
                < 28 => ("回落期", -1, false), < 34 => ("退潮期", -1, true), _ => ("恢复期", 1, false)
            };

        private void BuildMarketQuotes(Window window, PriceDay today)
        {
            bool ranking = _quoteCategory == QuoteCategory.Ranking;
            var rows = ranking
                ? Enumerable.Range(1, QuoteCategoryNames.Length - 1).SelectMany(i => MarketQuoteRows((QuoteCategory)i, today))
                    .OrderByDescending(row => Math.Abs(MarketQuoteChange(row, today, 1) ?? 0)).ToArray()
                : MarketQuoteRows(_quoteCategory, today).ToArray();
            if (_modelSeries != null && _quoteCategory == QuoteCategory.Models) { _quoteSelection = _modelSeries; _modelSeries = null; }
            var current = rows.FirstOrDefault(row => row.Id == _quoteSelection) ?? rows.FirstOrDefault();
            if (current == null) return;
            var body = Ui.Row(window.Content, 694, 10);
            var left = ReportPanel(body, "MarketQuoteList", 694, .83f);
            var right = ReportPanel(body, "MarketQuoteDetail", 694, 1.17f);
            var header = Ui.Row(left, 32, 4);
            Ui.Size(Ui.Label(header, "品类", 15, color: Ui.Dim), 0, 32, 1);
            ReportCell(header, "参考均价", 108, Ui.Dim);
            ReportCell(header, "较昨日", 88, Ui.Dim);
            ReportCell(header, "较 7 日前", 88, Ui.Dim);
            Transform list = rows.Length > 9 ? Ui.Scroll(left, 489) : left;
            foreach (var row in rows)
            {
                var line = Ui.Row(list, 54, 4);
                var button = Ui.Size(Ui.Button(line, "", () => { _quoteSelection = row.Id; window.Rebuild(); }, 16,
                    Ui.SelectedButton(row == current)), 0, 54, 1);
                var cells = Ui.Row(button.transform, 54, 4).Anchor(0, 0, 1, 1, 8, 0, 6, 0);
                var identity = Ui.Rect(cells, "MarketQuoteName");
                Ui.Size(identity, 0, 52, 1);
                Ui.VList(identity, 0, 0);
                ReportText(identity, row.Name, 17, Ui.TextColor, row.Category == QuoteCategory.Models ? 24 : 49).raycastTarget = false;
                if (row.Category == QuoteCategory.Models)
                {
                    var phase = ModelPhaseLabel(row.Id, today.Day);
                    MarketBadge(Ui.Row(identity, 25), phase.Label, phase.Direction, phase.Strong, 70);
                }
                ReportCell(cells, QuoteYuan(row.Value(today.Day)), 106);
                QuoteMoveCell(cells, MarketQuoteChange(row, today, 1), 88);
                QuoteMoveCell(cells, MarketQuoteChange(row, today, 7), 88);
            }

            ReportText(left, "这个品类怎么看", 19, Ui.TextColor, 30);
            Para(left, (IsPropertyPriceGroup(current.Group) ? "参考均价为当前挂牌的平均报价。"
                : "参考均价为这类款式今天报价的平均。") + " 绿表示上涨或偏高，红表示下跌或偏低。", 16, Ui.Dim);
            if (current.Category == QuoteCategory.Models)
            {
                var next = today.Day - today.Day % GameDate.DaysPerMonth + 21;
                if (next <= today.Day) next += GameDate.DaysPerMonth;
                Para(left, $"价格每 40 天一轮。低位可以考虑进货，高位可以考虑出货。\n漫展限定款每月 22–24 日在会展中心发售，下次 {new GameDate(next)}。", 16, Ui.Dim);
            }

            bool model = current.Category == QuoteCategory.Models;
            bool hardware = current.Category == QuoteCategory.Hardware;
            var title = Ui.Row(right, 52, 8);
            var identityDetail = Ui.Rect(title, "MarketQuoteDetailName");
            Ui.Size(identityDetail, 0, 52, 1);
            Ui.VList(identityDetail, 1, 0);
            ReportText(identityDetail, current.Name, 24, Ui.TextColor, 29).fontStyle = FontStyle.Bold;
            if (model)
            {
                var phase = ModelPhaseLabel(current.Id, today.Day);
                MarketBadge(Ui.Row(identityDetail, 25), phase.Label, phase.Direction, phase.Strong, 78);
            }
            else ReportText(identityDetail, IsPropertyPriceGroup(current.Group) ? "平均挂牌价 · 近 30 天" : "实际参考报价 · 近 30 天", 15, Ui.Dim, 20);
            var totals = Ui.Rect(title, "MarketQuoteAverage");
            Ui.Size(totals, 150, 52, 0);
            Ui.VList(totals, 0, 0);
            ReportCell(totals, QuoteYuan(current.Value(today.Day)), 150).fontSize = 23;
            var average = Ui.Row(totals, 25, 4);
            average.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
            double? position = QuoteChange(current.Value(today.Day), current.Normal);
            int direction = position >= 5 ? 1 : position <= -5 ? -1 : 0;
            MarketBadge(average, direction > 0 ? "比平时偏高" : direction < 0 ? "比平时偏低" : position.HasValue ? "接近平时" : "参考均价",
                direction, width: 144);
            int first = Math.Max(0, today.Day - (model ? 12 : 29));
            var points = Enumerable.Range(first, today.Day - first + (model ? 41 : 1)).Select(day => (day, Value: current.Value(day)))
                .Where(point => point.Value.HasValue).Select(point => (point.day, Value: point.Value.Value)).ToArray();
            var chart = Ui.Size(Ui.Rect(right, "MarketQuoteTrend"), -1, 146).gameObject.AddComponent<ReportPriceTrendGraphic>();
            chart.Initialize(points.Select(point => point.day).ToArray(), points.Select(point => point.Value).ToArray(), today.Day, current.Normal);
            if (model)
            {
                var outlook = points.Where(point => point.day >= today.Day).ToArray();
                int peak = outlook.OrderByDescending(point => point.Value).First().day - today.Day;
                int low = outlook.OrderBy(point => point.Value).First().day - today.Day;
                var markers = Ui.Row(right, 24, 4);
                QuoteExtreme(markers, "谷底", low, Ui.Warn);
                QuoteExtreme(markers, "高位", peak, Ui.Good);
                void QuoteExtreme(Transform parent, string name, int delta, Color color) =>
                    Ui.Size(Ui.Label(parent, $"{name} 约 {QuoteYuan(current.Value(today.Day + delta))} · {(delta == 0 ? "今天" : delta + " 天后")}",
                        15, color: color), 0, 24, 1);
            }
            string heard = current.Category switch
            {
                QuoteCategory.Hardware when Enum.TryParse<PartCategory>(current.Id, out var category) => S.HeardPartPrice(category),
                QuoteCategory.Models => S.HeardModelPrice(current.Id),
                QuoteCategory.Food => S.HeardSupplyPrice(Gifts.FarmBusiness),
                QuoteCategory.Clothing => S.HeardSupplyPrice(ClothingProducts.Business),
                _ when IsPropertyPriceGroup(current.Group) => S.HeardPropertyPrice(current.Group - GameSession.PropertyPriceGroupStart),
                _ => null
            };
            string headline = MarketQuoteNews(current, today.Day);
            Para(right, heard == null ? "相关消息：" + headline : "听说 · " + heard + "。  " + headline, 15, Ui.Dim);

            var items = MarketQuoteItems(current.Category, current.Id, today.Day).ToArray();
            bool wholesale = items.Any(item => item.Cost.HasValue);
            bool property = IsPropertyPriceGroup(current.Group);
            var itemHeader = Ui.Row(right, 29, 5);
            Ui.Size(Ui.Label(itemHeader, hardware ? "具体型号" : property ? "当前挂牌" : "款式", 15, color: Ui.Dim), 0, 29, 1);
            if (!property) ReportCell(itemHeader, hardware ? "最低进价" : model ? "今日卖价" : "平时价", 106, Ui.Dim);
            ReportCell(itemHeader, hardware ? (S.InPlayerShop && S.CurrentShop.RetailKind == "computer" ? "本店标价" : "参考售价") : model ? "今日进货价" : "今日价", 106, Ui.Dim);
            if (model || hardware) ReportCell(itemHeader, model ? "每件毛利" : S.InPlayerShop && S.CurrentShop.RetailKind == "computer" ? "本店库存" : "总库存", 104, Ui.Dim);
            else if (wholesale) ReportCell(itemHeader, "今日批发价", 104, Ui.Dim);
            Transform itemList = items.Length > 7 ? Ui.Scroll(right, 287) : right;
            foreach (var item in items)
            {
                var row = Ui.Row(itemList, 39, 5);
                Ui.Trim(row, "MarketQuoteItemRule", Ui.FlatCardEdge, 0);
                Ui.Size(Ui.Label(row, item.Name, 16), 0, 39, 1);
                if (!property) ReportCell(row, QuoteYuan(hardware ? item.Cost : model ? item.Price : item.Normal), 106);
                ReportCell(row, QuoteYuan(model ? item.Cost : item.Price), 106);
                if (model) ReportCell(row, QuoteYuan(item.Price - item.Cost), 104, Ui.ChangeColor((item.Price - item.Cost) ?? 0));
                else if (hardware) ReportCell(row, item.Note, 104, item.Note == "0 件" ? Ui.Dim : Ui.TextColor);
                else if (wholesale) ReportCell(row, QuoteYuan(item.Cost), 104);
            }
            if (items.Length == 0) ReportText(right, "暂无挂牌。", 15, Ui.Dim);
            string sources = MarketQuoteSources(current.Category);
            if (sources.Length > 0) Para(right, "货源：" + sources, 15, Ui.Dim);
        }

        private string MarketQuoteSources(QuoteCategory category)
        {
            var places = S.City.Places.Where(place => !S.IsMyShop(place) && (category switch
            {
                QuoteCategory.Models => place.Business == ModelProducts.Business,
                QuoteCategory.Clothing => place.Id == "clothing_wholesale",
                QuoteCategory.Hardware => place.Kind == PCShopSell.Core.World.PlaceKind.Wholesaler && !place.IsElectronicsCounter,
                QuoteCategory.Food => place.Business == Gifts.FarmBusiness || place.Business == Gifts.TobaccoBusiness,
                QuoteCategory.Furniture => place.Business == GameSession.MallBusiness,
                QuoteCategory.Vehicles => place.Business == "车行",
                _ => false
            }));
            return string.Join(" · ", places.Select(place => place.Name).Distinct().Take(4));
        }

        private string MarketQuoteNews(MarketQuote row, int day)
        {
            var news = IndustryCycles.CommodityEventOn(day, S.Market.CommoditySeed);
            string key = row.Category switch { QuoteCategory.Food => Gifts.FarmBusiness, QuoteCategory.Clothing => ClothingProducts.Business, _ => row.Id };
            if (news.Key == key && news.IsActive(day)) return news.Headline;
            if (row.Category == QuoteCategory.Models)
            {
                string expo = ModelProducts.All.Where(p => p.ModelSeries == row.Id)
                    .Select(p => S.ExpoPriceNews(p.Id, day)).FirstOrDefault(note => note != null);
                return expo ?? IndustryCycles.ModelNews(row.Id, day);
            }
            string hardwareExpo = row.Category == QuoteCategory.Hardware ? S.ExpoPriceNewsForKey("hardware:" + row.Id, day) : null;
            if (hardwareExpo != null) return hardwareExpo;
            if (row.Category == QuoteCategory.Clothing)
                return $"当前是{CityWeather.Season(S.Clock.Now.TotalMinutes)}季，应季款更受顾客欢迎。";
            if (row.Category == QuoteCategory.Hardware)
            {
                var headline = HardwareQuoteNews(row.Id, day);
                if (headline != null) return headline.Headline;
            }
            return "暂无已确认的相关公开消息。";
        }

        private NewsItem HardwareQuoteNews(string id, int day) => S.Market.News.LastOrDefault(news =>
            day - news.Date.TotalDays is >= 0 and <= 7 &&
            (id == nameof(PartCategory.Gpu) || (news.Factor == MacroFactor.Crypto && id == nameof(PartCategory.Storage))
                || (news.Factor == MacroFactor.AiDemand && id == nameof(PartCategory.Memory))));
    }
}
