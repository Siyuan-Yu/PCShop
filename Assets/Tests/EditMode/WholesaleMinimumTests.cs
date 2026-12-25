using System.Linq;
using NUnit.Framework;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using UnityEngine;

namespace PCShopSell.Tests
{
    public sealed class WholesaleMinimumTests
    {
        private static GameSession Make(int day = 0)
        {
            var city=CityLayout.FromData(JsonUtility.FromJson<CityLayoutData>(Resources.Load<TextAsset>("Data/city_layout").text));
            var s=new GameSession(city,7,Money.FromYuan(500000),GameTimestamp.From(new GameDate(day),9*60));
            s.EventsEnabled=false;s.MainShop.Sim.Settings.BaseCustomersPerHour=0;PackTests.EmptyBag(s);return s;
        }
        private static Place Source(GameSession s,string id)=>s.City.Places.First(p=>s.HasRetailWholesale(p)&&s.CityRetailGoodsAvailable(p,Gifts.Get(id)));

        [Test]
        public void FarmRotatesThreeFishPerWeekAndSharesTheQuotaWithEmployeePurchasing()
        {
            using var s = Make();
            var farm = Source(s, "produce:rice");
            var expected = new[] { "fish_crucian", "fish_carp", "fish_bass" };
            CollectionAssert.AreEquivalent(expected, FishingCatalog.Fish
                .Where(fish => s.CityRetailGoodsAvailable(farm, Gifts.Get("produce:" + fish.Id))).Select(fish => fish.Id));
            var planOffers = s.EmployeePurchaseCatalog().Where(offer => offer.Source == farm && offer.Id.StartsWith("produce:fish_")).ToArray();
            CollectionAssert.AreEquivalent(expected, planOffers.Where(offer => s.PurchaseRemaining(offer) > 0)
                .Select(offer => Gifts.Get(offer.Id).IngredientId));
            CollectionAssert.AreEquivalent(FishingCatalog.Fish.Select(fish => fish.Id), planOffers.Select(offer => Gifts.Get(offer.Id).IngredientId));
            GameSessionTests.Teleport(s, farm.Id);
            var cash = s.Ledger.Balance;
            Assert.False(s.BuyIngredient("fish_farmed_sturgeon", 10));
            Assert.False(s.CartAddRetailWholesale(farm, "produce:fish_farmed_sturgeon", 10));
            Assert.AreEqual(cash, s.Ledger.Balance);

            const string crucian = "produce:fish_crucian";
            var offer = planOffers.Single(line => line.Id == crucian);
            Assert.AreEqual(1, s.PurchaseMinimum(offer));
            Assert.True(s.BuyIngredient("fish_crucian", 1));
            Assert.AreEqual(9, s.PurchaseRemaining(offer));
            Assert.False(s.CartAddRetailWholesale(farm, crucian, 10));
            Assert.True(s.CartAddRetailWholesale(farm, crucian, 9));
            Assert.True(s.Checkout(false));
            Assert.Zero(s.PurchaseRemaining(offer));
            foreach (var market in s.City.Places.Where(place => place.Business == GameSession.FarmBusiness))
                Assert.Zero(s.CitySupplierRemaining(market.Id, crucian));

            using var restored = GameSession.Load(s.City, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave())));
            restored.Clock.AdvanceDay();
            Assert.Zero(restored.CitySupplierRemaining(farm.Id, crucian));
            using var followingWeek = Make(GameDate.DaysPerWeek);
            Assert.False(followingWeek.CityRetailGoodsAvailable(farm, Gifts.Get(crucian)));
            Assert.AreEqual(10, followingWeek.CitySupplierRemaining(farm.Id, "produce:fish_white_stripe"));
            CollectionAssert.AreEquivalent(FishingCatalog.Fish.Select(fish => fish.Id),
                Enumerable.Range(0, FishingCatalog.MarketRotationWeeks).SelectMany(FishingCatalog.MarketFishForWeek).Select(fish => fish.Id).Distinct());
        }

        [TestCase("produce:rice",5)]
        [TestCase("produce:egg",10)]
        [TestCase(Gifts.Cig,10)]
        public void DirectWholesaleRequiresTenRetailUnitsAndDoesNotChargeBelowMinimum(string id,int minimum)
        {
            using(var s=Make())
            {
                var source=Source(s,id);GameSessionTests.Teleport(s,source.Id);
                Assert.AreEqual(minimum,s.CitySupplierMinimum(source.Id,id));var cash=s.Ledger.Balance;
                Assert.False(s.BuyRetailWholesale(source.Id,id,minimum-1,true,null));Assert.AreEqual(cash,s.Ledger.Balance);
                Assert.True(s.BuyRetailWholesale(source.Id,id,minimum,false,s.MainShop.Place.Id));
                Assert.Less(s.Ledger.Balance.Cents,cash.Cents);
                if(id=="produce:rice")StringAssert.Contains("2.5 千克",s.WholesaleMinimumText(source.Id,id));
            }
        }

        [TestCase(Gifts.Soda)]
        [TestCase(Gifts.Beer)]
        public void FarmOffersRestaurantDrinksAndShipsThemAsRegularShelfStock(string id)
        {
            using var s = Make();
            var shop = s.MainShop;
            GameSessionTests.Teleport(s, shop.Place.Id);
            Assert.True(s.SetShopMainCategory("restaurant"));
            var farm = Source(s, "produce:rice");
            var drink = Gifts.Get(id);
            var offers = s.EmployeePurchaseCatalog().Where(offer => offer.Id == id).ToArray();
            var farmOffer = offers.Single(offer => offer.Source == farm);
            Assert.AreEqual("饮料", farmOffer.Category);
            Assert.True(offers.Any(offer => offer.Source.Business == Gifts.TobaccoBusiness));
            Assert.That(Gifts.Get("wine"), Is.Null);
            Assert.That(Gifts.Get("baijiu"), Is.Null);
            Assert.That(drink.WholesalePrice.Yuan, Is.EqualTo(id == Gifts.Soda ? 3 : 6));
            Assert.That(drink.Price.Yuan, Is.EqualTo(id == Gifts.Soda ? 4 : 8));

            GameSessionTests.Teleport(s, farm.Id);
            Assert.AreSame(shop, s.CourierShop(true));
            int minimum = s.PurchaseMinimum(farmOffer);
            Assert.AreEqual(10, minimum);
            int quota = s.CitySupplierRemaining(farm.Id, id);
            int before = shop.Sim.Stock.GoodsCount(id);
            Assert.True(s.CartAddRetailWholesale(farm, id, minimum));
            Assert.AreEqual(s.CityRetailWholesalePrice(farm, drink) * minimum, s.CartGoods);
            s.CartAllToTruck();
            int minutes = s.CourierQuote(shop).minutes;
            Assert.True(s.Checkout(true));
            Assert.AreEqual(quota - minimum, s.CitySupplierRemaining(farm.Id, id));
            s.AdvanceClock(minutes + 5);
            Assert.AreEqual(before + minimum, shop.Sim.Stock.GoodsCount(id));
        }

        [Test]
        public void RetailCanStillBuyOneAndDifferentWholesaleProductsCannotMixToMeetMinimum()
        {
            using(var s=Make())
            {
                var source=Source(s,Gifts.Cig);GameSessionTests.Teleport(s,source.Id);
                Assert.True(s.CartAddGift(Gifts.Cig));Assert.True(s.Checkout(false));Assert.AreEqual(1,s.Backpack.GiftCount(Gifts.Cig));
                var cash=s.Ledger.Balance;
                Assert.True(s.CartAddRetailWholesale(source,Gifts.Cig,5));Assert.True(s.CartAddRetailWholesale(source,Gifts.CigHi,5));
                Assert.NotNull(s.CheckoutBlocker(true));Assert.False(s.Checkout(true));Assert.AreEqual(cash,s.Ledger.Balance);
                Assert.AreEqual(1,s.Backpack.GiftCount(Gifts.Cig));
            }
        }

        [Test]
        public void WholesaleMinimumUsesCartTotalAcrossBackpackAndFreight()
        {
            using(var s=Make())
            {
                var source=Source(s,Gifts.Beer);GameSessionTests.Teleport(s,source.Id);
                Assert.True(s.CartAddRetailWholesale(source,Gifts.Beer,10));
                // 这批饮品如今能全部背走。明确分成两路，验证跨背包与配送的起订量。
                s.CartFillBag();
                Assert.True(s.CartToTruck(s.Cart.Single().Key, 4));
                Assert.Greater(s.CartBagKg,0);Assert.Greater(s.CartTruckKg,0);
                Assert.IsNull(s.CheckoutBlocker(true));Assert.True(s.Checkout(true));
                s.AdvanceClock(180);
                Assert.AreEqual(10,s.Backpack.GiftCount(Gifts.Beer)+s.MainShop.Sim.Stock.GoodsCount(Gifts.Beer));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RestaurantWholesaleUsesFridgeOrFallsBackToWarehouse(bool hasFridge)
        {
            using var template = HomeTests.Make();
            var city = template.City;
            using var s = new GameSession(city, 7, Money.FromYuan(50000), GameTimestamp.From(new GameDate(0), 600),
                startWithShop: false) { EventsEnabled = false };
            GameSessionTests.Teleport(s, "agency");
            Assert.True(s.SignRetailLease("pc", false, "restaurant"));
            GameSessionTests.Teleport(s, "pc");
            foreach (string id in GameSession.OpeningFurniture("restaurant"))
                s.CurrentShop.Layout.Add(new PlacedFurniture { Id = id });
            typeof(GameSession).GetMethod("UpdateShopFit", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(s, null);
            Assert.AreEqual("shelf", s.CurrentQuest().Id);
            int shelf = s.CurrentShop.Layout.FindIndex(p => p.Id == FurnitureCatalog.Shelf);
            Assert.True(s.SetShelfKind(shelf, "drink"));
            GameSessionTests.Teleport(s, "farm");
            var farm = s.CurrentPlace;
            Assert.AreSame(s.MainShop, s.CourierShop(true));
            Assert.AreEqual("stock", s.CurrentQuest().Id);
            Assert.False(s.BuyGift(Gifts.Fruit));
            Assert.False(s.CartAddRetailWholesale(farm, Gifts.Fruit, 10));
            Assert.False(s.EmployeePurchaseCatalog().Any(offer => offer.Source == farm && offer.Id == Gifts.Fruit));
            var fridge = s.MainShop.Fridge;
            // 冰箱现在不限容量，直接填到容量上限会生成无穷大，随后重量差为 NaN。
            if (hasFridge)
            {
                Assert.True(double.IsPositiveInfinity(GameSession.FridgeCapacityOf(s.MainShop.Layout)));
                fridge.Food.RiceKg += 121.5;
            }
            else s.MainShop.Layout.RemoveAll(p => FurnitureCatalog.Get(p.Id)?.Role == FurnitureRole.Fridge);
            Assert.True(s.CartAddRetailWholesale(farm, "produce:rice", 5));
            Assert.True(s.CartAddRetailWholesale(farm, "produce:egg", 10));
            s.CartAllToTruck();
            var payment = s.CartGoods + s.CartFreight(true);
            var cash = s.Ledger.Balance;
            var locker = s.MainShop.Locker.Food;
            var riceBefore = locker.RiceKg;
            var eggsBefore = locker.IngredientCount("egg");
            var chilledRice = fridge.Food.RiceKg;
            var chilledEggs = fridge.Food.IngredientCount("egg");
            Assert.IsNull(s.CheckoutBlocker(true));
            Assert.True(s.Checkout(true));
            Assert.AreEqual(payment, cash - s.Ledger.Balance);
            Assert.AreNotEqual("stock", s.CurrentQuest().Id);
            s.AdvanceClock(s.CourierQuote(s.MainShop).minutes + 5);
            Assert.AreEqual(riceBefore + (hasFridge ? 0 : 2.5), locker.RiceKg, 1e-9);
            Assert.AreEqual(eggsBefore + (hasFridge ? 0 : 10), locker.IngredientCount("egg"));
            Assert.AreEqual(chilledRice + (hasFridge ? 2.5 : 0), fridge.Food.RiceKg, 1e-9);
            Assert.AreEqual(chilledEggs + (hasFridge ? 10 : 0), fridge.Food.IngredientCount("egg"));
        }

        [Test]
        public void EmployeeDeliversRiceToRestaurantWarehouseWithoutAFridge()
        {
            using var s = Make();
            GameSessionTests.Teleport(s, s.MainShop.Place.Id);
            Assert.True(s.SetShopMainCategory("restaurant"));
            var shop = s.MainShop;
            shop.Layout.RemoveAll(p => FurnitureCatalog.Get(p.Id)?.Role == FurnitureRole.Fridge);
            shop.Buyer = new Employee { Name = "进货员", DailyWageYuan = 100 };
            CityTestPeople.AtAssignedWork(s, shop.Buyer);
            var rice = s.EmployeePurchaseCatalog().First(o => o.Id == "produce:rice");
            string employeeId = shop.Buyer.Id;
            var plan = new EmployeePurchasePlan { Items = new[] { rice.Line(5) }, Transport = VehicleKind.Taxi };
            Assert.True(s.ConfigureEmployeePurchase(employeeId, plan));
            Assert.IsNull(s.QuoteEmployeePurchase(employeeId).Error);
            Assert.True(s.DispatchEmployeePurchase(employeeId));
            var trip = s.EmployeePurchaseTrips.Single();
            double before = shop.Locker.Food.RiceKg;
            s.AdvanceClock((int)(trip.DeliveryAt - s.Clock.Now.TotalMinutes) + 1);
            Assert.AreEqual(before + 2.5, shop.Locker.Food.RiceKg);
            Assert.Zero(s.KitchenRice(shop));
            Assert.Zero(shop.Fridge.Food.RiceKg);
            Assert.AreEqual((int)(before / .5) + 5, s.ProcurementCoverageFor(shop.Place.Id, rice.Kind, rice.Id).FreeStock);
        }

        [Test]
        public void EmployeeCatalogUsesWholesaleOnlyForFarmAndEnforcesMinimum()
        {
            using(var s=Make())
            {
                s.MainShop.Buyer=new Employee{Name="进货员",DailyWageYuan=100};
                CityTestPeople.AtAssignedWork(s,s.MainShop.Buyer);
                var offers=s.EmployeePurchaseCatalog();
                var wholesale=offers.First(o=>o.Kind==PurchaseGoodsKind.Gift&&o.Id==Gifts.Cig);
                var farm=offers.Where(o=>o.Source.Business==GameSession.FarmBusiness).ToArray();
                Assert.That(farm, Is.Not.Empty);
                Assert.True(farm.All(o=>o.Kind==PurchaseGoodsKind.Gift));
                var vegetables=farm.First(o=>o.Id=="produce:veg");
                var rice=offers.First(o=>o.Kind==PurchaseGoodsKind.Gift&&o.Id=="produce:rice");
                var clothing=offers.First(o=>o.Kind==PurchaseGoodsKind.Gift&&ClothingProducts.IsClothing(o.Id));
                Assert.AreEqual(10,s.PurchaseMinimum(wholesale));Assert.AreEqual(5,s.PurchaseMinimum(rice));
                Assert.AreEqual(10,s.PurchaseMinimum(vegetables));Assert.AreEqual(1,s.PurchaseMinimum(clothing));
                Assert.AreEqual(10,s.ProcurementSources(PurchaseGoodsKind.Gift,Gifts.Cig).First(o=>o.SupplierId==wholesale.Source.Id).Minimum);
                string id=s.MainShop.Buyer.Id;
                Assert.True(s.ConfigureEmployeePurchase(id,new EmployeePurchasePlan{Items=new[]{wholesale.Line(9)}}));
                var before=s.Ledger.Balance;Assert.False(s.DispatchEmployeePurchase(id));Assert.AreEqual(before,s.Ledger.Balance);
                Assert.IsEmpty(s.EmployeePurchaseTrips);
                Assert.True(s.ConfigureEmployeePurchase(id,new EmployeePurchasePlan{Items=new[]{wholesale.Line(10)}}));
                Assert.True(s.DispatchEmployeePurchase(id));Assert.AreEqual(10,s.EmployeePurchaseTrips.Single().Items.Single().Count);
            }
        }

        [Test]
        public void PartialEmployeePurchaseSkipsBelowMinimumWithoutBlockingOtherValidItems()
        {
            using(var s=Make())
            {
                s.MainShop.Buyer=new Employee{Name="进货员",DailyWageYuan=100};CityTestPeople.AtAssignedWork(s,s.MainShop.Buyer);
                var offers=s.EmployeePurchaseCatalog();
                var wholesale=offers.First(o=>o.Kind==PurchaseGoodsKind.Gift&&o.Id==Gifts.Cig);
                var part=offers.First(o=>o.Kind==PurchaseGoodsKind.Part&&o.Id=="cpu0");
                string id=s.MainShop.Buyer.Id;
                Assert.True(s.ConfigureEmployeePurchase(id,new EmployeePurchasePlan{Items=new[]{wholesale.Line(9),part.Line(1)}}));
                Assert.True(s.DispatchEmployeePurchase(id));var trip=s.EmployeePurchaseTrips.Single();
                Assert.AreEqual(1,trip.Items.Length);Assert.AreEqual("cpu0",trip.Items[0].PartId);
                StringAssert.Contains("起订量为10",trip.SkippedNote);
            }
        }
    }
}
