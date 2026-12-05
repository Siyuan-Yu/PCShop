using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;

namespace PCShopSell.Core.Home
{
    /// <summary>可采购、储存、零售或赠送的通用商品。</summary>
    public sealed class GiftDef
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public Money Price { get; }
        public double WeightKg { get; }

        /// <summary>线下销售地点的 Business。没有线下货源时为 null。</summary>
        public string SoldAt { get; }
        public bool IsSoldAt(string business) => SoldAt != null && SoldAt == business;
        public string IngredientId, MealId;
        public int ShelfDays;
        public string ModelSeries;
        public bool LimitedEdition;
        public Money WholesalePrice { get; }

        public GiftDef(string id, string name, string description, long priceYuan, double weightKg, string soldAt,
            double retailPriceFactor = 1, double wholesalePriceFactor = 1, long? wholesalePriceYuan = null)
        {
            Id = id;
            Name = name;
            Description = description;
            var basis = Money.FromYuan(priceYuan);
            Price = basis.Scale(retailPriceFactor);
            WholesalePrice = wholesalePriceYuan is long yuan ? Money.FromYuan(yuan) : basis.Scale(.65).Scale(wholesalePriceFactor);
            WeightKg = weightKg;
            SoldAt = soldAt;
        }
    }

    public static class Gifts
    {
        public const string Cig = "cig";
        public const string CigHi = "cig_hi";
        public const string Fruit = "fruit";
        public const string Beer = "beer";
        public const string Snack = "snack";
        public const string Soda = "soda";
        public const string VisitHamper = "visit_hamper";

        public const string TobaccoBusiness = "烟酒";
        public const string FarmBusiness = "农贸";

        public static readonly IReadOnlyList<GiftDef> All = new[]
        {
            new GiftDef(Cig, "一条好烟", "递给熟人的硬通货。也能拿来向档口老板打听行情（一次一条）。", 100, 0.2, TobaccoBusiness),
            new GiftDef(CigHi, "一条名烟", "更体面的烟，老档口老板就认这个。也能拿来打听行情。", 150, 0.2, TobaccoBusiness),
            new GiftDef(Snack, "一盒点心", "精致的点心盒。", 120, 0.8, TobaccoBusiness),
            new GiftDef(Soda, "可乐（瓶）", "自己喝：饥饿 +2、心情 +8、营养 −3。也能请店员喝。", 4, 0.5, TobaccoBusiness, wholesalePriceYuan: 3),
            new GiftDef(Beer, "啤酒（瓶）", "瓶装啤酒，可摆上饮料货架按瓶出售。", 8, 0.5, TobaccoBusiness, wholesalePriceYuan: 6),
            new GiftDef(Fruit, "一箱水果", "一箱时令水果，可在手机网购。", 120, 3.0, null),
            new GiftDef(VisitHamper, "家常臻选礼盒", "精选茶点和时令干货的做客伴手礼，可带去家宴或当面赠送。", 1000, 1.5, TobaccoBusiness),
        }.Concat(RetailProducts.All).ToArray();

        public static GiftDef Get(string id) => All.FirstOrDefault(g => g.Id == id)
            ?? (id == RetailProducts.CompanyModel.Id ? RetailProducts.CompanyModel : id == RetailProducts.CompanyApparel.Id ? RetailProducts.CompanyApparel : null)
            ?? PCShopSell.Core.Session.OldMarketCatalog.Gifts.FirstOrDefault(g => g.Id == id)
            ?? PCShopSell.Core.Session.LifeEventGoods.Get(id) ?? PCShopSell.Core.Session.NeighborhoodGoods.Get(id)
            ?? PCShopSell.Core.Session.WorkshopContent.Active.Product(id);

        public static IEnumerable<GiftDef> Available => All.Concat(PCShopSell.Core.Session.WorkshopContent.Active.AvailableProducts);

        public static bool IsCigarette(string id) => id == Cig || id == CigHi;

        internal static (string id, int units) RetailSaveReplacement(string id) => id switch
        {
            "drink" => (Beer, 12), // 一箱 6 千克，折合 12 瓶。
            "wine" or "baijiu" => (Snack, 1),
            _ => (id, 1)
        };

        public static IEnumerable<GiftDef> SoldAtBusiness(string business) => Available.Where(g => g.IsSoldAt(business));
    }

    /// <summary>
    /// 出门背着的背包：有承重（和载具的载货一起算，1 格 = 2 千克）。
    /// 装着刚买的米和菜、从电饭锅装的饭盒、送人的礼品；进货的配件在载具的 <c>Cargo</c> 里，两边合计受承重限制。
    /// 背包里的东西不会自己消失：回到家或自己的店里，打开背包一键放下。
    /// </summary>
    public sealed class Backpack
    {
        /// <summary>每格货折合多少千克（配件和背包里的东西共用一个承重）。</summary>
        public const double KgPerSpace = 2.0;

public const double LunchboxKg = 0.5;

        /// <summary>背包里的大米、配菜和饭盒。</summary>
        public readonly Pantry Food = new Pantry { RiceKg = 0 };

        public int Lunchboxes => Food.PackedBowls;

        private readonly Dictionary<string, int> _gifts = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _furniture = new Dictionary<string, int>();

        /// <summary>背着的轻便家具（带回家 / 带回店里才放进家具库）。</summary>
        public IEnumerable<KeyValuePair<string, int>> FurnitureLines => _furniture.Where(kv => kv.Value > 0);

        public int FurnitureCount(string id) => _furniture.TryGetValue(FurnitureCatalog.Canonical(id), out int n) ? n : 0;

        public void AddFurniture(string id, int count)
        {
            id = FurnitureCatalog.Canonical(id);
            if (count <= 0 || FurnitureCatalog.Get(id) == null) return;
            _furniture[id] = FurnitureCount(id) + count;
        }

        public bool TakeFurniture(string id, int count)
        {
            id = FurnitureCatalog.Canonical(id);
            int have = FurnitureCount(id);
            if (count <= 0 || have < count) return false;
            if (have == count) _furniture.Remove(id);
            else _furniture[id] = have - count;
            return true;
        }

        public void ClearFurniture() => _furniture.Clear();

        public IEnumerable<KeyValuePair<string, int>> GiftLines => _gifts.Where(kv => kv.Value > 0);

        public int GiftCount(string id) => _gifts.TryGetValue(id, out int n) ? n : 0;

        public int CigaretteCount => GiftCount(Gifts.Cig) + GiftCount(Gifts.CigHi);

        public void AddGift(string id, int count)
        {
            if (count <= 0 || Gifts.Get(id) == null) return;
            _gifts[id] = GiftCount(id) + count;
        }

        public bool TakeGift(string id) => TakeGift(id, 1);

        public bool TakeGift(string id, int count)
        {
            int have = GiftCount(id);
            if (count <= 0 || have < count) return false;
            if (have == count) _gifts.Remove(id);
            else _gifts[id] = have - count;
            return true;
        }

        /// <summary>拿走一条烟（先用便宜的）。</summary>
        public bool TakeCigarette() => TakeGift(Gifts.Cig) || TakeGift(Gifts.CigHi);

        public static double IngredientKg(string id)
        {
            switch (id)
            {
                case "veg": return 0.5;
                case "egg": return 0.3;
                case "tofu": return 0.4;
                case "pork": return 0.5;
                default: return PCShopSell.Core.Session.FishingCatalog.Get(id)?.Kg ?? 0.4;
            }
        }

        public double WeightKg =>
            Food.RiceKg
            + Food.Ingredient.Sum(b => b.Count * IngredientKg(b.Id))
            + Food.Packed.Sum(b => b.Count * FoodBatch.WeightOf(b.Id))
            + _gifts.Sum(kv => kv.Value * (Gifts.Get(kv.Key)?.WeightKg ?? 0))
            + _furniture.Sum(kv => kv.Value * (FurnitureCatalog.Get(kv.Key)?.WeightKg ?? 0));

        /// <summary>折合成“格”（和载具的载货容量同一单位）。</summary>
        public double Space => WeightKg / KgPerSpace;

        public bool IsEmpty => Food.RiceKg <= 0 && Food.Ingredient.Count == 0 && Food.Packed.Count == 0
            && (_gifts.Count == 0 || !GiftLines.Any()) && (_furniture.Count == 0 || !FurnitureLines.Any());

        public void ClearGifts() => _gifts.Clear();
    }
}
