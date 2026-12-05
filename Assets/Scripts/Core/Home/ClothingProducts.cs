using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Session;
namespace PCShopSell.Core.Home
{
    public static class ClothingProducts
    {
        public const string Business="服装";
        public const double SeasonalCustomerShare = .9;
        internal const double StoreSalePriceFactor = .95;
        public static readonly IReadOnlyList<GiftDef> All=Outfits.All.Where(x=>!x.StarterOnly).Select(x=>
            new GiftDef(x.ProductId,x.Name,x.FictionalBrandId+" · "+x.TierName+" · "+x.OccasionName+" · "+x.ComfortMinC+"—"+x.ComfortMaxC+"℃。"+x.Description,
                x.WholesaleBasePrice.Yuan,x.WeightKg,Business,retailPriceFactor:.95)).ToArray();
        public static OutfitDef Outfit(string productId)=>productId!=null&&productId.StartsWith("clothing:")&& Outfits.Get(productId.Substring(9)) is OutfitDef outfit && !outfit.StarterOnly ? outfit : null;
        public static bool IsClothing(string id)=>Outfit(id)!=null;
        public static string SeasonGroup(string productId)
        {
            var outfit=Outfit(productId);
            if(outfit==null)return null;
            return outfit.SeasonTags.Split(',').Contains("winter")?"冬装"
                :outfit.SeasonTags.Split(',').Contains("summer")?"夏装":"春秋装";
        }
        public static bool IsInSeason(string productId,long minute)
        {
            if (productId == RetailProducts.CompanyApparel.Id) return true;
            var outfit=Outfit(productId);
            if(outfit==null)return false;
            string season=CityWeather.Season(minute);
            string tag=season=="春"?"spring":season=="夏"?"summer":season=="秋"?"autumn":"winter";
            return outfit.SeasonTags.Split(',').Contains(tag);
        }
        public static double SeasonDemandAt(string productId,double temperature)
        {
            var o=Outfit(productId); if(o==null)return 1;
            if(temperature>=o.ComfortMinC&&temperature<=o.ComfortMaxC)return 1.25;
            double distance=Math.Max(o.ComfortMinC-temperature,temperature-o.ComfortMaxC);
            return distance>=6?.65:1;
        }
    }
}
