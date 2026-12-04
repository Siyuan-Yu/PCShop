using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Home;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private static IEnumerable<GiftDef> MarketFood => Gifts.Available.Where(g =>
            (g.SoldAt == FarmBusiness || RetailProducts.IsDrink(g.Id))
            && (g.IngredientId == null || !FishingCatalog.HasCatchBonus(g.IngredientId)));
        public IEnumerable<GiftDef> MarketFoodProducts => MarketFood;
        public double MarketGoodsQuote(GiftDef item, int day) =>
            item.Price.Scale(IndustryCycles.GoodsFactor(item, day, Market.CommoditySeed) * ExpoGoodsRetailFactor(item.Id, day)).Yuan;
        public double MarketModelAverage(string series, int day) =>
            ModelProducts.All.Where(item => item.ModelSeries == series).Average(item => MarketGoodsQuote(item, day));

        public IEnumerable<(Place Place, double Value)> MarketPropertyListings(int index)
        {
            if (index == 3)
            {
                foreach (var listing in Listings.Where(listing => City.HasPlace(listing.PlaceId)))
                    yield return (City.GetPlace(listing.PlaceId), listing.Rent.Yuan);
                yield break;
            }
            var places = index < 2 ? City.OfKind(PlaceKind.Home).Where(place => place != Home && PropertyAt(place.Id) == null)
                : City.Places.Where(place => IsCommercialPremises(place) && IsVacant(place));
            foreach (var place in places)
            {
                if (index == 1 && (HasResidentialLease(place) || HasResidentialOccupants(place.Id))) continue;
                var value = index switch
                {
                    0 => ResidentialPrice(place),
                    1 => ResidentialRent(place),
                    _ => CityPropertyPrice(place.Id)
                };
                if (value.IsPositive) yield return (place, value.Yuan);
            }
        }

        private readonly double[] _marketPropertyReference = new double[4];
        private int _marketPropertyReferenceDay = -1;

        private double MarketPropertyBase(int index)
        {
            int day = Clock.Today.TotalDays;
            if (_marketPropertyReferenceDay != day)
            {
                _marketPropertyReferenceDay = day;
                for (int i = 0; i < 4; i++)
                {
                    int group = i;
                    var places = i < 2 ? City.OfKind(PlaceKind.Home) : City.Places.Where(IsCommercialPremises);
                    var values = places.Select(place => group switch
                    {
                        0 => ResidentialPrice(place).Yuan, 1 => ResidentialRent(place).Yuan,
                        2 => CityPropertyPrice(place.Id).Yuan, _ => ShopRentQuote(place).Yuan
                    }).Where(value => value > 0);
                    _marketPropertyReference[i] = values.DefaultIfEmpty(0).Average() / _propertyPriceFactors[i];
                }
            }
            return _marketPropertyReference[index];
        }

        public double? MarketPropertyAverage(PriceDay snapshot, int index)
        {
            if (snapshot == null) return null;
            if (snapshot.PropertyListingCents?.Length == 4)
                return snapshot.PropertyListingCents[index] > 0 ? snapshot.PropertyListingCents[index] / 100 : null;
            if (snapshot.Prices?.Length != PriceGroups.Length) return null;
            double reference = MarketPropertyBase(index);
            return reference > 0 ? reference * snapshot.Prices[PropertyPriceGroupStart + index] / 10000 : null;
        }

        public bool ComparableMarketPropertyQuotes(PriceDay first, PriceDay second) => first != null && second != null
            && (first.PropertyListingCents?.Length == 4) == (second.PropertyListingCents?.Length == 4);

        private double[] CurrentPropertyListingCents() => Enumerable.Range(0, 4)
            .Select(i => 100 * MarketPropertyListings(i).Select(quote => quote.Value).DefaultIfEmpty(0).Average()).ToArray();
    }
}
