using System;
using System.Linq;
using PCShopSell.Core.Session;

namespace PCShopSell.Core.Home
{
    [Flags]
    public enum FurnitureFunction
    {
        None = 0, Opening = 1, Checkout = 2, Traffic = 4, PurchaseIntent = 8, Climate = 16,
        Storage = 32, Specialist = 64, Sleep = 128, Fridge = 256, Decoration = 512, Seating = 1024
    }

    public static class FurnitureFunctions
    {
        public static bool AtHome(FurnitureDef furniture) => !furniture.ForShop || furniture.Role == FurnitureRole.Fridge;

        public static bool InShop(FurnitureDef furniture, string kind) => furniture != null
            && (FurnitureShops.ShopOrder(kind, furniture) >= 0
            || furniture.Role == FurnitureRole.Fridge || CityWeather.IsDevice(furniture.Id)
            || furniture.ForShop && (furniture.Role == FurnitureRole.Storage || furniture.Appeal > 0 || furniture.PurchaseIntentBonus > 0));

        public static FurnitureFunction Of(FurnitureDef furniture, string shopKind)
        {
            bool home = shopKind == null;
            if (home ? !AtHome(furniture) : !InShop(furniture, shopKind)) return FurnitureFunction.None;
            var functions = FurnitureFunction.None;
            if (furniture.Role == FurnitureRole.Climate || CityWeather.IsDevice(furniture.Id))
                functions |= FurnitureFunction.Climate;
            if (furniture.Role is FurnitureRole.Storage or FurnitureRole.Fridge || furniture.StockBonus > 0 || furniture.ShelfKg > 0)
                functions |= FurnitureFunction.Storage;
            if (home)
            {
                if (furniture.Role == FurnitureRole.Fridge) functions |= FurnitureFunction.Fridge;
                if (furniture.Role == FurnitureRole.Bed || furniture.SleepBonus > 0) functions |= FurnitureFunction.Sleep;
                if (furniture.Role is FurnitureRole.Bed or FurnitureRole.Seat) functions |= FurnitureFunction.Seating;
                if (furniture.Role == FurnitureRole.Wardrobe) functions |= FurnitureFunction.Storage;
                if (furniture.Appeal > 0 || functions == FurnitureFunction.None) functions |= FurnitureFunction.Decoration;
                return functions;
            }

            if (GameSession.OpeningFurniture(shopKind).Any(required => GameSession.MatchesOpeningFurniture(required, furniture)))
                functions |= FurnitureFunction.Opening;
            if (furniture.Fixture is FixtureKind.Shelf or FixtureKind.Counter) functions |= FurnitureFunction.Checkout;
            if (TrafficBonus(furniture) > 0) functions |= FurnitureFunction.Traffic;
            if (PurchaseIntentBonus(furniture) > 0) functions |= FurnitureFunction.PurchaseIntent;
            if (FurnitureShops.ShopOrder(shopKind, furniture) >= 0
                && furniture.Fixture is not (FixtureKind.Shelf or FixtureKind.Counter) && furniture.Role != FurnitureRole.Fridge)
                functions |= FurnitureFunction.Specialist;
            return functions;
        }

        public static double TrafficBonus(FurnitureDef furniture) => furniture.Id == FurnitureCatalog.AirConditioner
            ? FurnitureCatalog.AirConditionerTrafficBonus : furniture.Appeal * GameSession.DecorTrafficPerPoint;

        public static double PurchaseIntentBonus(FurnitureDef furniture) => furniture.Id == FurnitureCatalog.FittingMirror
            ? FurnitureCatalog.FittingMirrorPurchaseIntentBonus : furniture.PurchaseIntentBonus;

        public static double Capacity(FurnitureDef furniture) => furniture.Role == FurnitureRole.Fridge
            ? furniture.FridgeCapacityKg : furniture.ShelfKg > 0 ? furniture.ShelfKg : furniture.StockBonus;
    }
}
