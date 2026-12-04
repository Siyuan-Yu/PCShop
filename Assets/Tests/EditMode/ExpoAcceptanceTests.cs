using System.Linq;
using NUnit.Framework;
using UnityEngine;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.World;

namespace PCShopSell.Tests
{
    public sealed class ExpoAcceptanceTests
    {
        private static GameSession Make() => GameSession.CreateCityLifePreset(
            CityLayout.FromData(JsonUtility.FromJson<CityLayoutData>(Resources.Load<TextAsset>("Data/city_layout").text)), "quarter_expo");

        [Test] public void PresetOpensOnlyCommunityAndPreparesActualBrandStockAndPeople()
        {
            using (var s = Make())
            {
                Assert.True(s.IsCityLifeTest && s.IsBrandExpoAcceptance);
                Assert.AreEqual(1, s.DistrictAccessTier);
                Assert.True(s.DistrictRoadOpen(1)); Assert.False(s.DistrictRoadOpen(2));
                Assert.AreEqual(68, s.Clock.Today.TotalDays);
                Assert.AreEqual("acceptance-expo", s.BrandBusiness.Brands.Single().Id);
                Assert.AreEqual(320, s.BrandBusiness.Brands.Single().Influence);
                Assert.IsEmpty(s.BrandBusiness.Exhibits); Assert.IsEmpty(s.BrandBusiness.Orders);
                Assert.AreEqual(150, s.MainShop.Sim.Stock.Count(PartCatalog.Get("cpu0")));
                Assert.AreEqual(150, s.MainShop.Sim.Stock.Count(PartCatalog.Get("gpu0")));
                Assert.NotNull(s.MainShop.Employee);
                Assert.GreaterOrEqual(s.Relation("life_creator"), 20);
                Assert.IsNull(s.DistrictAccessBlocker(s.City.GetPlace("life_expo")));
                Assert.AreEqual(s.City.GetPlace("life_expo").NodeId, s.PlayerNodeId);
                Assert.IsNull(s.CurrentPlace); // Start at the actual entrance; the player still enters.
                Assert.True(s.HasSmartphone);
                Assert.AreEqual(6,s.MyShopCount);Assert.AreEqual(5,s.DistrictOperatingShops(0));Assert.AreEqual(1,s.DistrictOperatingShops(1));
                Assert.IsNull(s.DistrictPrerequisiteBlocker(1));Assert.True(s.DebugExpoBusinessBaseReady);
                Assert.AreEqual(150000000,s.Ledger.Balance.Cents);
                Assert.AreEqual("home_tier1",s.Home.Id);Assert.AreEqual(1,s.HomeTier);Assert.AreEqual(28000,s.CurrentHomeRent.Cents);
                Assert.AreEqual(6,s.BrandBusiness.Brands.Single().ShopIds.Length);
                Assert.True(s.DistrictNodeCompleted("community.trial"));Assert.True(s.DistrictStoryState.CommunityMapDelivered);
                Assert.AreEqual(6,s.MyShops.Select(shop=>shop.Employee.PersonId).Distinct().Count());
                foreach(var shop in s.MyShops)
                {
                    Assert.False(shop.Sim.NotFitted);Assert.Less(shop.RenovationDay,s.Clock.Today.TotalDays);
                    Assert.True(shop.Sim.IsOpenAt(s.Clock.Now),shop.Place.Id);
                    Assert.True(s.CityEmployeeAvailable(shop.Employee,shop),shop.Place.Id);
                    Assert.Greater(shop.Sim.Stock.Count(PartCatalog.Get("cpu0")),0);
                    if(shop!=s.MainShop)Assert.Greater(shop.Lease.Deposit.Cents,0);
                }
            }
        }

        [Test] public void ProtectedBuildingsRejectStaleListingsAndPropertyTransactions()
        {
            using (var s = Make())
            {
                var ids = new[] { "life_mcn", "life_service", "agency", "agency_s_services", "life_expo",
                    "life_company", "life_studio", "model_market", "clothing_wholesale", "shop12", "shop04",
                    "shop10", "life_court", "life_restaurant", "metro_community", "race_0", "dealer" };
                int day = s.Clock.Today.TotalDays;
                foreach (string id in ids)
                {
                    var place = s.City.GetPlace(id);
                    Assert.False(GameSession.IsCommercialPremises(place), id);
                    Assert.IsNull(s.DebugAddListing(id, day, day + 30), id);
                    Assert.NotNull(s.LeaseBlocker(new ShopListing { PlaceId = id }, true), id);
                    Assert.NotNull(s.CityPropertyPurchaseBlocker(id, false), id);
                    Assert.NotNull(s.VentureBlocker(id, "branch"), id);
                }
                var communityCommerce = s.CityCommercialProperties.Where(place => s.DistrictTierOf(place) == 1).ToArray();
                Assert.GreaterOrEqual(communityCommerce.Length, 6);
                Assert.False(communityCommerce.Any(place => ids.Contains(place.Id)));

                var save = s.CreateSave();
                save.pendingPlace = "life_mcn";
                save.pendingRentCents = 100000;
                save.pendingDepositCents = 200000;
                save.pendingStartDay = day + 2;
                save.pendingSignedDay = day;
                save.listings = save.listings.Concat(new[] { new SaveListing { place = "life_service", openDay = day, closeDay = day + 30 } }).ToArray();
                using (var loaded = GameSession.Load(s.City, save))
                {
                    Assert.IsNull(loaded.PendingLease);
                    Assert.AreEqual(s.Ledger.Balance.Cents + 300000, loaded.Ledger.Balance.Cents);
                    Assert.False(loaded.Listings.Any(l => l.PlaceId == "life_service"));
                    Assert.False(loaded.IsMyShop(s.City.GetPlace("life_mcn")));
                    using (var again = GameSession.Load(s.City, loaded.CreateSave()))
                        Assert.AreEqual(loaded.Ledger.Balance.Cents, again.Ledger.Balance.Cents);
                }
            }
        }

        [Test] public void ShortcutRequiresRegistrationAndCannotChangeAnOrdinarySave()
        {
            using (var s = DistrictProgressionTests.Make())
            {
                long time = s.Clock.Now.TotalMinutes, cash = s.Ledger.Balance.Cents;int shopsBefore=s.MyShopCount;
                Assert.False(s.DebugAdvanceToExpoOpening());
                Assert.AreEqual(time, s.Clock.Now.TotalMinutes); Assert.AreEqual(cash, s.Ledger.Balance.Cents);
                Assert.False(s.DebugPrepareExpoBusinessBase());Assert.AreEqual(cash,s.Ledger.Balance.Cents);Assert.AreEqual(shopsBefore,s.MyShopCount);
            }
            using (var s = Make())
            {
                long time = s.Clock.Now.TotalMinutes;
                Assert.False(s.DebugAdvanceToExpoOpening()); Assert.AreEqual(time, s.Clock.Now.TotalMinutes);
            }
        }

        [Test] public void OldAcceptanceSaveCanAddRealShopsAndHousingWithoutLosingBookedExpoOrDuplicatingCosts()
        {
            using(var s=GameSession.CreateCityLifePreset(CityLayout.FromData(JsonUtility.FromJson<CityLayoutData>(Resources.Load<TextAsset>("Data/city_layout").text)),"brand_expo"))
            {
                Assert.AreEqual(1,s.MyShopCount);Assert.AreEqual(0,s.HomeTier);Assert.False(s.DebugExpoBusinessBaseReady);
                Assert.True(McnSigningTest.Sign(s,"acceptance-expo","momo"));s.MainShop.Sim.Stock.ForceAdd(PartCatalog.Get("cpu0"),90);
                Assert.True(s.RegisterBrandExpo("acceptance-expo",s.MainShop.Place.Id,"cpu0","buyers"));
                string exhibit=s.BrandBusiness.Exhibits.Single().Id,contract=s.KolStreaming.Contracts.Single().Id;
                int stock=s.MainShop.Sim.Stock.Count(PartCatalog.Get("cpu0"));long minute=s.Clock.Now.TotalMinutes;
                Assert.True(s.DebugPrepareExpoBusinessBase());Assert.True(s.DebugExpoBusinessBaseReady);
                Assert.AreEqual(stock,s.MainShop.Sim.Stock.Count(PartCatalog.Get("cpu0")));Assert.AreEqual(minute,s.Clock.Now.TotalMinutes);
                Assert.AreEqual(exhibit,s.BrandBusiness.Exhibits.Single().Id);Assert.AreEqual(contract,s.KolStreaming.Contracts.Single().Id);
                Assert.Zero(s.BrandBusiness.Exhibits.Single().Decision);Assert.IsEmpty(s.BrandBusiness.Orders);
                long cash=s.Ledger.Balance.Cents;int entries=s.Ledger.Entries.Count;var shops=s.MyShops.Select(shop=>shop.Place.Id).ToArray();
                Assert.True(s.DebugPrepareExpoBusinessBase());Assert.AreEqual(cash,s.Ledger.Balance.Cents);Assert.AreEqual(entries,s.Ledger.Entries.Count);
                CollectionAssert.AreEqual(shops,s.MyShops.Select(shop=>shop.Place.Id));
                using(var loaded=GameSession.Load(s.City,JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave()))))
                {
                    Assert.True(loaded.DebugExpoBusinessBaseReady);Assert.AreEqual("home_tier1",loaded.Home.Id);
                    CollectionAssert.AreEqual(shops,loaded.MyShops.Select(shop=>shop.Place.Id));Assert.AreEqual(cash,loaded.Ledger.Balance.Cents);
                    Assert.AreEqual(exhibit,loaded.BrandBusiness.Exhibits.Single().Id);Assert.AreEqual(contract,loaded.KolStreaming.Contracts.Single().Id);
                    Assert.AreEqual(6,loaded.MyShops.Select(shop=>shop.Employee.PersonId).Distinct().Count());
                }
            }
        }

        [Test] public void RegistrationFastForwardAndSaveKeepRealCostsAndUnfinishedReception()
        {
            using (var s = Make())
            {
                Assert.True(McnSigningTest.Sign(s,"acceptance-expo","momo"));
                long cash = s.Ledger.Balance.Cents;
                Assert.True(s.RegisterBrandExpo("acceptance-expo", s.MainShop.Place.Id, "cpu0", "buyers"));
                Assert.AreEqual(cash - 2_500_000, s.Ledger.Balance.Cents);
                Assert.AreEqual(50, s.MainShop.Sim.Stock.Count(PartCatalog.Get("cpu0")));
                var exhibit = s.BrandBusiness.Exhibits.Single();
                Assert.False(s.AssignBrandExpoPerson(exhibit.Id, "life_creator", false));
                Assert.AreEqual("momo",exhibit.KolIds.Single());
                Assert.True(s.DebugAdvanceToExpoOpening());
                Assert.False(s.DebugExpoFastForwarding);
                Assert.AreEqual(exhibit.Day * 1440L + 540, s.Clock.Now.TotalMinutes);
                Assert.False(s.IsGameOver); Assert.Greater(s.Player.Health, 90);
                Assert.AreEqual(0, s.BrandBusiness.Exhibits.Single().Stage);
                Assert.IsEmpty(s.BrandBusiness.Orders);
                Assert.False(s.DebugAdvanceToExpoOpening());
                Assert.GreaterOrEqual(s.BrandBusiness.Brands.Single().Influence,320); // Scheduled livestreams still progress during the week.
                using (var loaded = GameSession.Load(s.City, s.CreateSave()))
                {
                    Assert.True(loaded.IsBrandExpoAcceptance);
                    Assert.AreEqual(1, loaded.DistrictAccessTier);
                    Assert.AreEqual(exhibit.Id, loaded.BrandBusiness.Exhibits.Single().Id);
                    Assert.AreEqual(0, loaded.BrandBusiness.Exhibits.Single().Stage);
                }
            }
        }

        [Test] public void PlayerMustEnterAndCompleteFourDaysBeforeRealOrderAppears()
        {
            using (var s = Make())
            {
                Assert.True(McnSigningTest.Sign(s,"acceptance-expo","momo"));
                Assert.True(s.RegisterBrandExpo("acceptance-expo", s.MainShop.Place.Id, "cpu0", "buyers"));
                string id = s.BrandBusiness.Exhibits.Single().Id;
                Assert.True(s.DebugAdvanceToExpoOpening());
                Assert.False(s.ActBrandExpo(id, "buyers"));
                Assert.True(s.Enter(s.City.GetPlace("life_expo")));
                Assert.False(s.StartQuarterlyExpo(id));
                ExpoTestFlow.AtZone(s, "reception");
                Assert.True(s.StartQuarterlyExpo(id));
                for (int i = 0; i < QuarterlyExpoRules.Rounds; i++)
                {
                    ExpoTestFlow.Choose(s, id, ExpoTestFlow.Best);
                    ExpoTestFlow.AdvanceDayIfDone(s);
                }
                var order = s.BrandBusiness.Orders.Single();
                Assert.AreEqual(20, order.Count); Assert.False(order.Done); Assert.False(order.Shipped);
                s.MainShop.Sim.Stock.ForceAdd(PartCatalog.Get("cpu0"),20);
                int stock = s.MainShop.Sim.Stock.Count(PartCatalog.Get("cpu0"));
                Assert.True(s.FulfilBrandOrder(order.Id));
                Assert.AreEqual(stock - 20, s.MainShop.Sim.Stock.Count(PartCatalog.Get("cpu0")));
                Assert.False(s.BrandBusiness.Orders.Single().Done);
                Assert.False(s.FulfilBrandOrder(order.Id));
            }
        }
    }
}
