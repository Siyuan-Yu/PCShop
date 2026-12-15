using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private const string AllStoreOffers = PurchaseFacets.All;
        private const string HomeFurnitureFilter = "家里";
        private const string OpeningFurnitureFilter = "开店必备";
        private const string TodayClothingFilter = "今天能穿";

        private sealed class StoreFilterSpec
        {
            public string Label, Default;
            public bool RequirePrimary;
            public int SearchThreshold = 13;
            public IEnumerable<string> Options;
            public Func<CarryOffer, string, bool> Includes;
            public Func<string, IEnumerable<CarryOffer>, IEnumerable<CarryOffer>> Order;
            public Func<string, List<CarryOffer>, StoreFilterRow> Secondary;
        }

        private sealed class StoreFilterRow
        {
            public string Key, Label, Default;
            public IEnumerable<string> Options;
            public bool Required;
            public Func<string, string> Hint;
            public Func<string, int> Badge;
        }

        private readonly Dictionary<string, string> _storeSearch = new Dictionary<string, string>();

        private StoreFilterSpec StoreFilters(List<CarryOffer> offers, bool mall, bool wholesale)
        {
            if (mall) return FurnitureFilterSpec();
            if (wholesale) return WholesaleFilterSpec(offers);
            if (offers.Any(offer => offer.Part != null)) return PartsFilterSpec();
            if (offers.Any(offer => offer.Outfit != null)) return ClothingFilterSpec();
            return new StoreFilterSpec { Options = offers.Select(offer => offer.Group), Includes = (offer, tab) => offer.Group == tab };
        }

        private List<CarryOffer> FilterStoreOffers(Window w, Place source, List<CarryOffer> offers, StoreFilterSpec spec, out string primary)
        {
            var primaryTabs = new[] { AllStoreOffers }.Concat(spec.Options.Distinct()
                .Where(tab => offers.Any(offer => spec.Includes(offer, tab)))).ToArray();
            primary = (offers.Count > 6 || spec.RequirePrimary) && primaryTabs.Length > 1
                ? ShopTabs(w, source, primaryTabs, spec.Default, label: spec.Label) : AllStoreOffers;
            string tab = primary;
            var selected = tab == AllStoreOffers ? offers : offers.Where(offer => spec.Includes(offer, tab)).ToList();
            if (spec.Order != null) selected = spec.Order(tab, selected).ToList();
            var secondary = spec.Secondary?.Invoke(tab, selected);
            if (secondary == null || !secondary.Required && (offers.Count <= 12 || selected.Count <= 6)) return selected;
            var secondaryTabs = new[] { AllStoreOffers }.Concat(secondary.Options.Distinct()
                .Where(tag => selected.Any(offer => offer.Tags.Contains(tag)))).ToArray();
            if (secondaryTabs.Length < 2) return selected;
            string filter = ShopTabs(w, source, secondaryTabs, secondary.Default, secondary.Key, secondary.Label,
                badge: secondary.Badge, hint: secondary.Hint);
            if (filter == AllStoreOffers) return selected;
            var matches = selected.Where(offer => offer.Tags.Contains(filter)).ToList();
            return matches.Any(offer => offer.Rank.ContainsKey(filter))
                ? matches.OrderByDescending(offer => offer.Rank.TryGetValue(filter, out var rank) ? rank : (0d, 0d)).ToList()
                : matches;
        }

        private static readonly (FurnitureFunction Function, string Label)[] ShopFurnitureUses =
        {
            (FurnitureFunction.Opening, OpeningFurnitureFilter), (FurnitureFunction.Checkout, "货架收银"),
            (FurnitureFunction.Traffic, "客流"), (FurnitureFunction.PurchaseIntent, "购买意愿"), (FurnitureFunction.Climate, "冷暖"),
            (FurnitureFunction.Storage, "储物"), (FurnitureFunction.Specialist, "专用设备")
        };

        private static readonly (FurnitureFunction Function, string Label)[] HomeFurnitureUses =
        {
            (FurnitureFunction.Sleep, "睡眠"), (FurnitureFunction.Climate, "冷暖"), (FurnitureFunction.Storage, "储物"),
            (FurnitureFunction.Fridge, "冰箱"), (FurnitureFunction.Decoration, "装饰"), (FurnitureFunction.Seating, "坐卧")
        };

        private static string FurnitureShopKind(string tab) => FurnitureShops.AllKinds.FirstOrDefault(kind => RetailShopTypes.Name(kind) == tab);

        private StoreFilterSpec FurnitureFilterSpec() => new StoreFilterSpec
        {
            Label = "适用",
            Options = new[] { HomeFurnitureFilter }.Concat(FurnitureShops.Tabs()),
            Default = S.MainShop.Rented && S.PendingShopKindPlaceId == null ? RetailShopTypes.Name(S.MainShop.RetailKind) : AllStoreOffers,
            Includes = (offer, tab) => tab == HomeFurnitureFilter
                ? offer.Furniture != null && FurnitureFunctions.AtHome(offer.Furniture)
                : offer.Furniture == null || FurnitureFunctions.InShop(offer.Furniture, FurnitureShopKind(tab)),
            Order = (tab, selected) => FurnitureShops.GroupPurchaseVariants(FurnitureShopKind(tab) is string kind
                ? selected.OrderBy(offer => FurnitureShops.ShopOrder(kind, offer.Furniture) is int order && order >= 0 ? order : int.MaxValue)
                : selected, offer => offer.Furniture),
            Secondary = FurniturePurposeRow
        };

        private StoreFilterRow FurniturePurposeRow(string tab, List<CarryOffer> selected)
        {
            bool home = tab == HomeFurnitureFilter;
            string kind = FurnitureShopKind(tab);
            var uses = home ? HomeFurnitureUses : ShopFurnitureUses;
            if (tab == AllStoreOffers) uses = ShopFurnitureUses.Skip(1).Concat(HomeFurnitureUses)
                .GroupBy(item => item.Function).Select(group => group.First()).ToArray();
            string[] missing = kind == null ? Array.Empty<string>() : S.MissingOpeningFurnitureForKind(kind);
            foreach (var offer in selected)
            {
                var furniture = offer.Furniture;
                var functions = furniture != null
                    ? kind != null || home ? FurnitureFunctions.Of(furniture, kind)
                        : FurnitureShops.AllKinds.Aggregate(FurnitureFunctions.Of(furniture, null),
                            (value, shop) => value | FurnitureFunctions.Of(furniture, shop))
                    : offer.Key switch
                    {
                        "upgrade:" + ShopUpgrades.Sign => FurnitureFunction.Traffic,
                        _ => FurnitureFunction.None
                    };
                int required = furniture == null ? -1 : Array.FindIndex(missing, id => GameSession.MatchesOpeningFurniture(id, furniture));
                foreach (var use in uses)
                    if ((functions & use.Function) != 0 && (use.Function != FurnitureFunction.Opening || required >= 0))
                        offer.Tags.Add(use.Label);
                offer.Rank[OpeningFurnitureFilter] = (-required, -(double)offer.Price.Cents);
                offer.Rank["睡眠"] = (furniture?.BedQuality ?? 0, furniture?.SleepBonus ?? 0);
                offer.Rank["客流"] = (furniture != null ? FurnitureFunctions.TrafficBonus(furniture) : ShopUpgrades.SignTrafficBonus - 1, 0);
                offer.Rank["购买意愿"] = (furniture != null ? FurnitureFunctions.PurchaseIntentBonus(furniture) : 0, 0);
                offer.Rank["储物"] = (furniture == null ? 0 : FurnitureFunctions.Capacity(furniture), 0);
            }
            return new StoreFilterRow
            {
                Key = "purpose", Label = "用途", Options = uses.Select(use => use.Label),
                Default = missing.Length > 0 ? OpeningFurnitureFilter : AllStoreOffers,
                Required = missing.Length > 0,
                Badge = filter => filter == OpeningFurnitureFilter ? missing.Length : 0,
                Hint = filter => filter switch
                {
                    OpeningFurnitureFilter => GameText.Format("开业还缺 {0} 件：{1}", missing.Length,
                        string.Join(GameText.Translate("、"), missing.Select(id => GameText.Translate(GameSession.OpeningFurnitureName(id))))),
                    "睡眠" => GameText.Translate("按睡眠质量从高到低排"),
                    "客流" => GameText.Translate("按客流加成从高到低排"),
                    "购买意愿" => GameText.Translate("按购买意愿加成从高到低排"),
                    "储物" => GameText.Translate("按容量从大到小排"),
                    _ => null
                }
            };
        }

        private StoreFilterSpec PartsFilterSpec() => new StoreFilterSpec
        {
            RequirePrimary = true,
            Default = S.OpeningPartFilter ?? AllStoreOffers,
            Options = PartCatalog.Categories.Select(PartCatalog.CategoryName),
            Includes = (offer, tab) => offer.Group == tab,
            Order = (_, offers) => offers.OrderBy(offer => offer.Price.Cents),
            Secondary = (tab, offers) =>
            {
                if (tab == AllStoreOffers)
                {
                    foreach (var offer in offers) if (offer.Part != null) offer.Tags.Add(PartCatalog.TierName(offer.Part.Tier));
                    return new StoreFilterRow { Key = "tier", Label = "档次", Options = Enumerable.Range(0, PartCatalog.TierCount).Select(PartCatalog.TierName) };
                }
                bool cpu = tab == PartCatalog.CategoryName(PartCategory.Cpu);
                if (!cpu && tab != PartCatalog.CategoryName(PartCategory.Motherboard)) return null;
                var complement = cpu ? PartCategory.Motherboard : PartCategory.Cpu;
                var sockets = offers.Select(offer => offer.Part?.Socket).Where(socket => !string.IsNullOrEmpty(socket)).Distinct().ToArray();
                foreach (var offer in offers) if (offer.Part?.Socket != null) offer.Tags.Add(offer.Part.Socket);
                var inCart = S.Cart.AsEnumerable().Reverse().Where(line => line.Amount > 0 && line.Key.StartsWith("part:", StringComparison.Ordinal))
                    .Select(line => PartCatalog.Exists(line.Key.Substring(5)) ? PartCatalog.Get(line.Key.Substring(5)) : null);
                var inStorage = PartCatalog.All.Where(part => part.Category == complement
                    && (S.WarehousePartsHere.Count(part) > 0 || S.MainShop.Sim.Stock.Count(part) > 0));
                var compatible = inCart.Concat(inStorage).FirstOrDefault(part => part != null && part.Category == complement && sockets.Contains(part.Socket));
                return new StoreFilterRow
                {
                    Key = "socket", Label = "接口", Required = true, Options = sockets, Default = compatible?.Socket,
                    Hint = filter => compatible != null && filter == compatible.Socket
                        ? GameText.Format("按你的{0}接口 {1} 筛选", GameText.Translate(PartCatalog.CategoryName(complement)), filter) : null
                };
            }
        };

        private StoreFilterSpec ClothingFilterSpec() => new StoreFilterSpec
        {
            Label = "品质", Options = Outfits.All.OrderBy(outfit => outfit.Tier).Select(outfit => outfit.TierName),
            SearchThreshold = 12,
            Includes = (offer, tab) => offer.Group == tab,
            Secondary = (_, offers) =>
            {
                double temperature = S.CityOutdoorTemperature(S.Clock.Now.TotalMinutes);
                var occasions = new[] { (Key: "daily", Label: "日常"), (Key: "business", Label: "商务"), (Key: "sport", Label: "运动") };
                foreach (var offer in offers)
                {
                    var outfit = offer.Outfit;
                    if (outfit == null) continue;
                    if (temperature >= outfit.ComfortMinC && temperature <= outfit.ComfortMaxC) offer.Tags.Add(TodayClothingFilter);
                    foreach (var entry in occasions)
                        if (outfit.IsOccasion(entry.Key)) offer.Tags.Add(entry.Label);
                    foreach (string filter in offer.Tags) offer.Rank[filter] = (outfit.CharmBonus, 0);
                }
                return new StoreFilterRow
                {
                    Key = "suitable", Label = "适合", Options = new[] { TodayClothingFilter }.Concat(occasions.Select(entry => entry.Label)),
                    Required = true,
                    Hint = filter => filter == AllStoreOffers ? null : filter == TodayClothingFilter
                        ? GameText.Format("今天 {0:0.#}℃ 能穿的，按魅力从高到低排", temperature)
                        : GameText.Translate("按魅力从高到低排")
                };
            }
        };

        private StoreFilterSpec WholesaleFilterSpec(List<CarryOffer> catalogue)
        {
            bool clothing = catalogue.Any(offer => offer.Season != null);
            return new StoreFilterSpec
            {
                Label = clothing ? "品质" : "品类",
                Options = clothing ? Outfits.All.OrderBy(outfit => outfit.Tier).Select(outfit => outfit.TierName)
                    : catalogue.Select(offer => offer.Group),
                Includes = (offer, tab) => offer.Group == tab,
                Secondary = (_, offers) =>
                {
                    const string sells = "我的店能卖的", available = "现在能买";
                    string kind = S.MainShop.RetailKind;
                    bool someCanSell = offers.Any(offer => RetailShopTypes.Sells(kind, offer.WholesaleId));
                    bool someCannotSell = offers.Any(offer => !RetailShopTypes.Sells(kind, offer.WholesaleId));
                    foreach (var offer in offers)
                    {
                        if (someCanSell && someCannotSell && RetailShopTypes.Sells(kind, offer.WholesaleId)) offer.Tags.Add(sells);
                        if (offer.AvailableNow) offer.Tags.Add(available);
                        if (offer.Season != null) offer.Tags.Add(offer.Season);
                    }
                    return new StoreFilterRow
                    {
                        Key = "range", Label = clothing ? "季节 / 范围" : "范围",
                        Required = clothing,
                        Options = offers.Select(offer => offer.Season).Where(season => season != null).Concat(new[] { sells, available })
                    };
                }
            };
        }

        private static bool MatchesStoreSearch(CarryOffer offer, string query) =>
            string.IsNullOrWhiteSpace(query) || new[] { offer.Name, offer.Detail, GameText.Translate(offer.Name), GameText.Dialogue(offer.Detail) }
                .Any(value => value?.IndexOf(query.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0);
    }
}
