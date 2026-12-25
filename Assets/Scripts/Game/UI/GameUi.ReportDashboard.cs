using PCShopSell.Game.Runtime;
using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Catalog;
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
        private static Text ReportText(Transform parent, string text, int size = 17, Color? color = null, float height = 26)
            => Ui.Size(Ui.Label(parent, text, size, color: color), -1, height);
        private static RectTransform ReportPanel(Transform parent, string name, float height, float flex = 1)
        {
            var panel = Ui.Size(Ui.FlatPanel(parent, name, Ui.FlatBand), 0, height, flex).rectTransform;
            Ui.VList(panel, 5, 12);
            return panel;
        }
        private static void ReportCard(Transform parent, string title, string value, string note, Color color, UiIcon icon = UiIcon.None, string item = null)
        {
            var card = ReportPanel(parent, "ReportCard", 106);
            Transform text = card;
            if (icon != UiIcon.None)
            {
                var row = Ui.Row(card, 83, 10);
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                if (item != null) ItemPortrait(row, item, 56);
                else Ui.Size(Ui.Artwork(row, icon), 56, 56);
                var details = Ui.Rect(row, "ReportCardDetails");
                Ui.Size(details, 0, 81, 1);
                Ui.VList(details, 1, 0);
                text = details;
            }
            ReportText(text, title, 17, Ui.Dim, 22);
            ReportText(text, value, 28, color, 32).fontStyle = FontStyle.Bold;
            ReportText(text, note, 17, Ui.Dim, 23);
        }
        private static Text ReportCell(Transform parent, string text, float width, Color? color = null)
            => Ui.Size(Ui.Label(parent, text, 16, TextAnchor.MiddleRight, color), width, 30);

        private double? ReportPriceValue(PriceDay day, int group)
        {
            if (!GameSession.HasComparablePriceQuote(day, group)) return null;
            if (IsModelPriceGroup(group))
                return S.MarketModelAverage(ModelPriceSeries(group), day.Day);
            if (IsPropertyPriceGroup(group)) return S.MarketPropertyAverage(day, group - GameSession.PropertyPriceGroupStart);
            return day.Prices[group] / 100;
        }

        private double? ComparePrice(PriceDay current, PriceDay baseline, int group)
        {
            if (IsPropertyPriceGroup(group) && !S.ComparableMarketPropertyQuotes(current, baseline)) return null;
            double? before = ReportPriceValue(baseline, group);
            return before > 0 ? (ReportPriceValue(current, group) / before - 1) * 100 : null;
        }

        private static string PricePartArt(int group) => group >= 0 && group < PartCatalog.Categories.Length
            ? PartCatalog.Find(PartCatalog.Categories[group], 0).Id : null;

        private static UiIcon PriceGroupArt(int group)
        {
            if (IsModelPriceGroup(group)) return UiIcon.Display;
            if (group < 6) return UiIcon.Assembly;
            return GameSession.MarketPriceCategories[group].Id switch
            {
                "furniture" => UiIcon.Shelves, "vehicles" => UiIcon.Car, "smartphone" => UiIcon.Phone,
                "home-price" or "home-rent" => UiIcon.Home, "shop-price" or "shop-rent" => UiIcon.Shop,
                GameSession.FarmBusiness => UiIcon.Cooker, GameSession.FastFoodBusiness => UiIcon.Hunger,
                ClothingProducts.Business => UiIcon.Wardrobe, _ => UiIcon.Backpack
            };
        }

        private string PriceQuote(PriceDay day, int group)
        {
            double? value = ReportPriceValue(day, group);
            if (!value.HasValue) return "—";
            return "¥" + value.Value.ToString("#,0.##");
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
            bool quiet = up.Length + down.Length == 0;
            if (quiet && state.Filter == 0) state.Filter = 1;
            var cards = Ui.Row(parent, 106, 8);
            ReportCard(cards, live ? dailyChangeLabel : "本期变化", $"<color=#{ColorUtility.ToHtmlStringRGB(Ui.Good)}>↑ {up.Length}</color>     <color=#{ColorUtility.ToHtmlStringRGB(Ui.Warn)}>↓ {down.Length}</color>     — {comparable.Length - up.Length - down.Length}",
                comparable.Length == 0 ? "暂无相邻基准日记录" : "同口径品类数量 · 房产单列", Ui.Accent, UiIcon.Pricing);
            void Extreme(int[] indices, string title, Color tint)
            {
                int g = indices.FirstOrDefault();
                ReportCard(cards, title + (indices.Length == 0 ? "" : " · " + ReportPriceGroupName(g)), indices.Length == 0 ? "—" : PriceMovement(changes[g].Value),
                    indices.Length == 0 ? "暂无符合条件的品类" : PriceQuote(baseline, g) + " → " + PriceQuote(current, g), tint, indices.Length == 0 ? UiIcon.Report : PriceGroupArt(g),
                    indices.Length == 0 ? null : PricePartArt(g));
            }
            if (quiet)
            {
                // With no baseline the opening page should still show useful prices.
                void Basket(int group)
                {
                    ReportCard(cards, ReportPriceGroupName(group), PriceQuote(current,group),
                        "参考均价", Ui.Accent, PriceGroupArt(group), PricePartArt(group));
                }
                Basket(6);
                Basket(0);
            }
            else
            {
                Extreme(up, "↑ 最大变化", Ui.Good);
                Extreme(down, "↓ 最大变化", Ui.Warn);
            }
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
                if (i == 0 && quiet) continue;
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
            ReportCell(header, "参考均价", 112, Ui.Dim);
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
                var group = Ui.Size(Ui.Button(row, ReportPriceGroupName(g) + "  ›", () => { state.Selected = g; rebuild(); }, 18,
                    Ui.SelectedButton(state.Selected == g)), 0, priceRowHeight, 1);
                group.name = "EconomicPriceGroup_" + g;
                if (PricePartArt(g) is string part)
                {
                    var caption = group.GetComponentInChildren<Text>();
                    caption.alignment = TextAnchor.MiddleLeft;
                    caption.rectTransform.Anchor(0,0,1,1,57,0,6,0);
                    FillItemPortrait(group.transform, part).Anchor(0,.5f,0,.5f,8,-21,-50,-21);
                }
                else Ui.ButtonArtwork(group,PriceGroupArt(g),size:36);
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
                ReportText(right, isModel ? "系列款式参考均价"
                    : IsPropertyPriceGroup(selected) ? "平均挂牌价"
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
            Ui.Size(Ui.Rect(actions, "PriceActionsSpacer"), 0, 34, 1);
            if (selected >= 0 && IsModelPriceGroup(selected))
                Ui.Size(Ui.Button(actions, "查看系列商品", () =>
                {
                    _modelSeries = ModelPriceSeries(selected);
                    OpenCityModelCatalog();
                }, 15), 132, 32);
            else if (selected >= 0 && selected < PartCatalog.Categories.Length)
                Ui.Size(Ui.Button(actions, "查看具体商品", () => OpenPartQuotes(PartCatalog.Categories[selected]), 15), 132, 32);
            else if (selected >= 0)
            {
                QuoteCategory? category = GameSession.MarketPriceCategories[selected].Id switch
                {
                    GameSession.FarmBusiness => QuoteCategory.Food, ClothingProducts.Business => QuoteCategory.Clothing,
                    "furniture" => QuoteCategory.Furniture, "vehicles" => QuoteCategory.Vehicles,
                    "home-price" => QuoteCategory.HomePrice, "home-rent" => QuoteCategory.HomeRent,
                    "shop-price" => QuoteCategory.ShopPrice, "shop-rent" => QuoteCategory.ShopRent,
                    _ => null
                };
                if (category.HasValue)
                    Ui.Size(Ui.Button(actions, "查看明细", () => {
                        _quoteCategory = category.Value;
                        _quoteSelection = null;
                        OpenMarketView(3);
                    }, 15), 132, 32);
                else Ui.Size(Ui.Button(actions, "门店采购", OpenCityProcurement, 15), 132, 32);
            }
            Ui.Size(Ui.Button(actions, "查看我的资产", () => OpenAssetWorkspace(), 15), 132, 32);
        }
    }
}
