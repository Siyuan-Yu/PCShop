using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private const string ExpoHardwarePrefix = "hardware:";
        private readonly Dictionary<string, List<ExpoPriceLift>> _expoLifts = new(StringComparer.Ordinal);

        public Money ExpoRetailQuote(string product) => Money.FromCents(BrandProductPrice(product));
        public Money ExpoEstimatedUnitCost(string shopId, string product) => Money.FromCents(CreateExpoStock(shopId, product).UnitCostCents);
        public IReadOnlyList<ExpoPriceLift> ExpoNewsOn(int day) => _brands.ExpoPrices
            .Where(lift => lift.Remaining(day) > 0).Select(lift => lift.Copy()).ToArray();

        public string ExpoPriceNews(string product, int day)
        {
            string key = PartCatalog.Exists(product) ? ExpoHardwarePrefix + PartCatalog.Get(product).Category : product;
            return ExpoPriceNewsForKey(key, day);
        }

        public string ExpoPriceNewsForKey(string key, int day) =>
            key != null && _expoLifts.TryGetValue(key, out var lifts) && lifts.Any(lift => lift.Remaining(day) > 0)
                ? "展会宣传带动需求，参考报价高于原来的行情，热度正在逐步消退。" : null;

        public double ExpoGoodsRetailFactor(string product, int day) => 1 + ExpoLift(product, day, lift => lift.Retail);
        public double ExpoGoodsWholesaleFactor(string product, int day) => 1 + ExpoLift(product, day, lift => lift.Wholesale);
        public double ExpoProductIntent(string product) => PartCatalog.Exists(product)
            ? Market.ExpoIntent(PartCatalog.Get(product).Category)
            : ExpoLift(product, BrandDay, lift => lift.Intent);

        private double ExpoLift(string key, int day, Func<ExpoPriceLift, double> select)
        {
            if (key == null || !_expoLifts.TryGetValue(key, out var lifts)) return 0;
            double value = 0;
            foreach (var lift in lifts) value = Math.Max(value, select(lift) * lift.Remaining(day));
            return value;
        }

        public double ExpoShopTraffic(string shopId)
        {
            double value = 0;
            foreach (var e in _brands.Exhibits)
                if (e.TierRecorded && e.ShopId == shopId && BrandDay >= e.ImpactDay)
                    value = Math.Max(value, e.LocalTrafficBoost * Math.Max(0, 1 - (BrandDay - e.ImpactDay) / (double)QuarterlyExpoRules.TrafficDays));
            return value;
        }

        private void RestoreExpoPrices()
        {
            _expoLifts.Clear();
            foreach (var lift in _brands.ExpoPrices) TrackExpoPrice(lift);
        }

        private void TrackExpoPrice(ExpoPriceLift lift)
        {
            if (string.IsNullOrEmpty(lift.Key) || lift.Duration <= 0) return;
            if (!_expoLifts.TryGetValue(lift.Key, out var list)) _expoLifts.Add(lift.Key, list = new List<ExpoPriceLift>());
            list.Add(lift);
            if (lift.Key.StartsWith(ExpoHardwarePrefix, StringComparison.Ordinal)
                && Enum.TryParse(lift.Key.Substring(ExpoHardwarePrefix.Length), out PartCategory category))
                Market.ScheduleShock(new GameDate(lift.Starts), category, lift.Retail, lift.Wholesale, lift.Intent, lift.Duration);
        }

        private ExpoProduct CreateExpoStock(string shopId, string productId)
        {
            var purchase = Ledger.Entries.LastOrDefault(entry => entry.ShopId == shopId
                && entry.Attribution?.ProductId == productId && entry.Amount.IsNegative && entry.Attribution.UnitCostCents > 0);
            bool estimated = purchase.Attribution?.UnitCostCents <= 0 || purchase.Attribution == null;
            long cost = !estimated ? purchase.Attribution.UnitCostCents
                : PartCatalog.Exists(productId) ? DirectPrice(PartCatalog.Get(productId)).Cents
                : Gifts.Get(productId)?.WholesalePrice.Cents ?? 0;
            return new ExpoProduct { ProductId = productId, Reserved = QuarterlyExpoRules.ReservePerProduct, UnitCents = BrandProductPrice(productId), UnitCostCents = cost, CostEstimated = estimated };
        }

        private void ApplyExpoImpact(BrandExhibit e, BrandRecord brand)
        {
            if (e.HypeApplied) return;
            e.HypeApplied = e.TierRecorded = true;
            e.ImpactDay = BrandDay;
            int reserved = e.Products.Sum(p => p.Reserved);
            e.Tier = QuarterlyExpoRules.Rate(e.Score, e.Trust, reserved == 0 ? 0 : e.Products.Sum(p => p.Sold) / (double)reserved);
            AwardExpoFurniture(e);
            int level = (int)e.Tier;
            var publicity = QuarterlyExpoRules.PublicityReward(e.Booth, e.Tier);
            brand.Influence += publicity.BrandInfluence;
            if (HasShop)
            {
                double before = PlayerShop.Reputation;
                PlayerShop.AdjustPersonalReputation(publicity.Fame);
                e.FameGain = PlayerShop.Reputation - before;
            }
            else
            {
                e.BrandInfluenceBonus = (int)Math.Round(publicity.Fame * 1.5);
                brand.Influence += e.BrandInfluenceBonus;
            }
            e.InfluenceAfter = brand.Influence;
            if (ShopAt(e.ShopId) is OwnedShop shop && shop.Rented)
            {
                e.LocalTrafficBoost = publicity.Traffic;
                double before = shop.Sim.Awareness;
                shop.Sim.AdjustShopAwareness(publicity.ShopAwareness);
                e.StoreAwarenessGain = shop.Sim.Awareness - before;
            }

            foreach (var p in e.Products)
            {
                int dispatchDays = e.Dispatches.Where(d => d.ProductId == p.ProductId && d.Zone is "booth" or "stage")
                    .Select(d => d.Day).Distinct().Count();
                double sold = p.Reserved <= 0 ? 0 : p.Sold / (double)p.Reserved;
                p.PerformanceScore = Math.Clamp((int)Math.Round(sold * 65 + Math.Min(20, p.Showcases * 5 + dispatchDays * 4)
                    + Math.Clamp(7 + p.EventPoints, 0, 15)), 0, 100);
            }
            foreach (var group in e.Products.GroupBy(p => PartCatalog.Exists(p.ProductId)
                ? ExpoHardwarePrefix + PartCatalog.Get(p.ProductId).Category : p.ProductId))
            {
                int band = QuarterlyExpoRules.ProductBand(group.Max(p => p.PerformanceScore));
                if (band == 0) continue;
                bool hardware = group.Key.StartsWith(ExpoHardwarePrefix, StringComparison.Ordinal);
                double retail = (hardware ? QuarterlyExpoRules.HardwareRise[band] : QuarterlyExpoRules.RetailRise[band])
                    * QuarterlyExpoRules.RatingMultiplier[level];
                bool repeat = _expoLifts.TryGetValue(group.Key, out var previous)
                    && previous.Any(lift => BrandDay > lift.Announced && BrandDay - lift.Announced < QuarterlyExpoRules.RepeatDays);
                if (repeat) retail *= QuarterlyExpoRules.RepeatFactor;
                int delay = 1 + (int)(ExpoStableSeed(e.Day.ToString(System.Globalization.CultureInfo.InvariantCulture), group.Key) % 3);
                var current = new ExpoPriceLift
                {
                    Key = group.Key, Announced = BrandDay, Starts = BrandDay + delay,
                    Duration = 14 + band * 2,
                    Retail = Math.Min(QuarterlyExpoRules.RetailCap, retail),
                    Wholesale = Math.Min(QuarterlyExpoRules.WholesaleCap, retail * .5),
                    Intent = Math.Min(QuarterlyExpoRules.IntentCap, retail * .45)
                };
                _brands.ExpoPrices = AppendBrand(_brands.ExpoPrices, current);
                TrackExpoPrice(current);
                foreach (var p in group)
                {
                    p.LiftStarts = current.Starts;
                    p.LiftDuration = current.Duration;
                    p.RetailLift = current.Retail;
                    p.WholesaleLift = current.Wholesale;
                }
            }
            e.Journal = AppendBrand(e.Journal, $"展后评级：{QuarterlyExpoRules.RatingName(e.Tier)}。玩家名望 +{e.FameGain:0.##}，门店知名度 +{e.StoreAwarenessGain:0.##}，14 天客流起始加成 {e.LocalTrafficBoost:P0}。");
            foreach (var p in e.Products.Where(product => product.RetailLift > 0))
                e.Journal = AppendBrand(e.Journal, $"{BrandProductName(p.ProductId)}表现分 {p.PerformanceScore}。宣传从{new GameDate(p.LiftStarts)}开始拉动价格，{p.LiftDuration} 天内回落。");
        }

        private static uint ExpoStableSeed(string exhibit, string product)
        {
            uint state = 2166136261;
            foreach (char c in exhibit + ":" + product) state = unchecked((state ^ c) * 16777619);
            return state;
        }
    }
}
