using System;
using System.Linq;
using NUnit.Framework;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Finance;
using UnityEngine;

namespace PCShopSell.Tests
{
    public class BusinessRegressionTests
    {
        private static GameSession Make(bool withMotorDealer = false)
        {
            var layout = GameSessionTests.Layout();
            if (withMotorDealer)
                layout.places = layout.places.Append(new LayoutPlaceData { id="motor_cars", name="汽车城", kind="dealer", node="dl" }).ToArray();
            var s=new GameSession(CityLayout.FromData(layout),91,Money.FromYuan(1000000),GameTimestamp.From(new GameDate(0),540),false);
            s.EventsEnabled=false; s.PlayerShop.Settings.BaseCustomersPerHour=0; s.PlayerShop.Reputation=40;
            s.Meet(Npcs.Zhou,80); GameSessionTests.Teleport(s,"agency"); return s;
        }
        private static GameSession Reload(GameSession s)
        {
            var json=JsonUtility.ToJson(s.CreateSave());
            var load=GameSession.Load(s.City,JsonUtility.FromJson<SaveData>(json));
            load.EventsEnabled=false;load.PlayerShop.Settings.BaseCustomersPerHour=0;return load;
        }
        private static void Midnight(GameSession s,int day)
        {s.Clock.Restore(new GameDate(day-1),1439);s.Clock.Advance(1);}
        private static void ListUnit(GameSession s) => s.DebugAddListing("tea",0,100,Money.FromYuan(1000));
        [Test] public void DirectCreditTracksGoodsDebtAndCash_AndJsonResumesOnce()
        {
            using(var s=Make())
            {
                Assert.True(s.SignDirectAgreement());var cash=s.Ledger.Balance;
                var total=s.DirectPrice(PartCatalog.Get("cpu0"))*3;
                Assert.True(s.OrderDirect("cpu0",3,true));
                Assert.True(s.QuestCompleted("direct"));
                Assert.AreEqual(cash-total.Scale(.3)+Quests.CompletionCashReward,s.Ledger.Balance);
                Assert.AreEqual(total-total.Scale(.3),s.SupplierDebtTotal);
                Assert.AreEqual(3,s.PendingOnlineCount("cpu0"));
                using(var l=Reload(s))
                {
                    Assert.AreEqual(s.NetWorth(),l.NetWorth());
                    l.Clock.Advance(25*60); Assert.AreEqual(3,l.PlayerShop.Stock.CountAll(PartCatalog.Get("cpu0")));
                    Assert.Zero(l.DirectShipments.Count); Assert.True(l.RepaySupplier(l.SupplierDebts[0].Id));
                    Assert.Zero(l.SupplierDebts.Count); l.Clock.Advance(60);
                    Assert.AreEqual(3,l.PlayerShop.Stock.CountAll(PartCatalog.Get("cpu0")));
                }
            }
        }
        [Test] public void DirectAndOnlineShareIncomingCapacity()
        {
            using(var s=Make())
            {
                Assert.True(s.SignDirectAgreement());s.PlayerShop.Stock.Capacity=3;
                Assert.True(s.OrderDirect("cpu0",3,false));
                Assert.False(s.OrderDirect("cpu0",3,false));
                var store=s.Online.DiscoveredIds.First();
                Assert.False(s.PlaceOnlineOrder(store,new[]{(PartCatalog.Get("cpu0"),1)}));
                Assert.AreEqual(3,s.PendingOnlineCount("cpu0"));
            }
        }
        [Test] public void SupplierDueAutoPays_WithoutDoubleChargingAfterLoad()
        {
            using(var s=Make())
            {
                s.SignDirectAgreement();s.OrderDirect("cpu0",3,true);var debt=s.SupplierDebtTotal;
                var balance=s.Ledger.Balance;Midnight(s,14);
                Assert.Zero(s.SupplierDebts.Count);Assert.AreEqual(balance-debt,s.Ledger.Balance);
                using(var l=Reload(s)){var cash=l.Ledger.Balance;l.Clock.Advance(1);Assert.AreEqual(cash,l.Ledger.Balance);}
            }
        }
        [Test] public void OverdueCreditBlocksSupply_AccruesOnce_AndCanBeRepaid()
        {
            using(var s=Make())
            {
                s.SignDirectAgreement();s.OrderDirect("cpu0",3,true);
                s.Ledger.ForceDebit(s.Clock.Today,"测试",s.Ledger.Balance);
                Midnight(s,14); Assert.True(s.HasOverdueDebt);Assert.False(s.OrderDirect("ram0",3,true));
                Midnight(s,15);long fees=s.SupplierDebts[0].Fees;Assert.Greater(fees,0);
                using(var l=Reload(s)) {l.Clock.Advance(5);Assert.AreEqual(fees,l.SupplierDebts[0].Fees);l.Ledger.Credit(l.Clock.Today,"测试",Money.FromYuan(10000));Assert.True(l.RepaySupplier(l.SupplierDebts[0].Id));Assert.False(l.HasOverdueDebt);}
            }
        }
        [Test] public void EnterpriseBatchUsesNormalAssembly_PaysOnce_RefundsBond()
        {
            using(var s=Make())
            {
                s.RefreshEnterpriseOffer();var c=s.EnterpriseContracts.Single();var before=s.Ledger.Balance;
                Assert.True(s.AcceptEnterprise(c.Id)); Assert.False(s.AcceptEnterprise(c.Id));
                Assert.AreEqual(s.Clock.Now.TotalMinutes + (c.Count + 4) * GameTimestamp.MinutesPerDay, c.DueMinute);
                foreach(var p in PartCatalog.BuildList(c.Tier)) s.PlayerShop.Stock.ForceAdd(p,c.Count);
                double reputation = s.PlayerShop.Reputation;
                var orders = s.PlayerShop.Orders.ToArray();
                Assert.True(orders.All(order => order.DueAt.TotalMinutes == c.DueMinute));
                foreach (var order in orders.Take(orders.Length - 1)) Assert.True(s.PlayerShop.CompleteBuild(order.Id));
                Assert.AreEqual(reputation, s.PlayerShop.Reputation);
                Assert.True(s.PlayerShop.CompleteBuild(orders.Last().Id));
                Assert.AreEqual(reputation + .4, s.PlayerShop.Reputation, 1e-9);
                Assert.True(c.Settled);Assert.AreEqual(c.Count,c.Completed);
                Assert.True(s.QuestCompleted("build"));
                Assert.True(s.QuestCompleted("enterprise"));
                Assert.AreEqual(before+c.Total+c.Total.Scale(.03)+2*Quests.CompletionCashReward,s.Ledger.Balance);
                Assert.Zero(s.ContractDeposits.Cents);
                using(var l=Reload(s)){Assert.True(l.EnterpriseContracts.Single().Settled);Assert.False(l.CancelEnterprise(c.Id));Assert.AreEqual(s.Ledger.Balance,l.Ledger.Balance);}
            }
        }
        [Test] public void CancellingReservedEnterpriseReturnsParts_AndForfeitsUnfulfilledBond()
        {
            using(var s=Make())
            {
                s.RefreshEnterpriseOffer();var c=s.EnterpriseContracts.Single();var before=s.Ledger.Balance;s.AcceptEnterprise(c.Id);
                foreach(var p in PartCatalog.BuildList(c.Tier))s.PlayerShop.Stock.ForceAdd(p,1);
                Assert.True(s.PlayerShop.ReserveBuild(s.PlayerShop.Orders[0].Id));
                using(var l=Reload(s))
                {
                    Assert.True(l.CancelEnterprise(c.Id));Assert.AreEqual(6,l.PlayerShop.Stock.Lines().Sum(x=>x.Count));
                    Assert.True(l.EnterpriseContracts.Single().Settled);Assert.AreEqual(before-c.Total.Scale(.05),l.Ledger.Balance);
                    Assert.False(l.CancelEnterprise(c.Id));Assert.Zero(l.PlayerShop.Orders.Count);
                }
            }
        }
        [Test] public void EnterpriseExpiredOrdersResolveContractWithoutLosingReservedParts()
        {
            using(var s=Make())
            {
                s.RefreshEnterpriseOffer();var c=s.EnterpriseContracts.Single();s.AcceptEnterprise(c.Id);
                foreach(var p in PartCatalog.BuildList(c.Tier))s.PlayerShop.Stock.ForceAdd(p,1);
                s.PlayerShop.ReserveBuild(s.PlayerShop.Orders[0].Id);
                s.Clock.Restore(new GameTimestamp(c.DueMinute).Date,new GameTimestamp(c.DueMinute).MinuteOfDay-1);s.Clock.Advance(1);
                Assert.True(c.Settled);Assert.AreEqual(c.Count,c.Failed);Assert.AreEqual(6,s.PlayerShop.Stock.Lines().Sum(x=>x.Count));
            }
        }
        [Test] public void ReadingOffersDoesNotRerollPricesOrIssueMoreContracts()
        {
            using(var s=Make()) {s.RefreshEnterpriseOffer();var c=s.EnterpriseContracts[0];for(int i=0;i<10;i++)s.RefreshEnterpriseOffer();Assert.AreSame(c,s.EnterpriseContracts.Single());using(var l=Reload(s)){l.RefreshEnterpriseOffer();Assert.AreEqual(c.UnitCents,l.EnterpriseContracts.Single().UnitCents);}}
        }
        [Test] public void CafeConsumesRealHardware_AndCannotBeLeasedAsMainShop()
        {
            using(var s=Make())
            {
                ListUnit(s);Assert.False(s.OpenVenture("tea","cafe"));
                foreach(var p in PartCatalog.BuildList(1))s.PlayerShop.Stock.ForceAdd(p,6);
                Assert.True(s.OpenVenture("tea","cafe"));Assert.True(s.PlayerShop.Stock.IsEmpty);Assert.False(s.SignLease("tea"));
                Assert.AreEqual("社区网吧",s.PlaceTitle(s.City.GetPlace("tea")));Assert.False(s.IsVacant(s.City.GetPlace("tea")));
                using(var l=Reload(s)){Assert.AreEqual(s.VentureValue,l.VentureValue);Assert.AreEqual("cafe",l.ManagedVentures.Single().Kind);}
            }
        }
        [Test] public void VentureOperationsStayInSubaccount_TransfersPreserveNetWorth()
        {
            using(var s=Make())
            {
                ListUnit(s);Assert.True(s.OpenVenture("tea","branch"));var cash=s.Ledger.Balance;var v=s.ManagedVentures.Single();
                Midnight(s,1);Assert.AreEqual(cash,s.Ledger.Balance);Assert.Greater(v.LastSalesCents,0);
                Assert.AreEqual(500000+v.LastSalesCents-v.LastCostsCents,v.ReserveCents);
                var worth=s.NetWorth();Assert.True(s.TransferVentureCash(v.PlaceId,1000,true));Assert.AreEqual(worth,s.NetWorth());
                Assert.True(s.TransferVentureCash(v.PlaceId,1000,false));Assert.AreEqual(worth,s.NetWorth());
                using(var l=Reload(s)){var reserve=l.VentureReserve;l.Clock.Advance(1);Assert.AreEqual(reserve,l.VentureReserve);}
            }
        }
        [Test] public void EmptyVenturePauses_HeadquartersPaysRetainer_ClosingIsIdempotent()
        {
            using(var s=Make())
            {
                ListUnit(s);s.OpenVenture("tea","branch");s.TransferVentureCash("tea",5000,true);var cash=s.Ledger.Balance;
                Midnight(s,1);var v=s.ManagedVentures.Single();Assert.True(v.Paused);Assert.Zero(v.ReserveCents);Assert.Less(s.Ledger.Balance.Cents,cash.Cents);
                var worth=s.NetWorth();Assert.True(s.CloseVenture("tea"));Assert.AreEqual(worth,s.NetWorth());Assert.False(s.CloseVenture("tea"));Assert.True(s.IsVacant(s.City.GetPlace("tea")));
            }
        }
        [Test] public void CashPropertyPurchaseStopsRentAndLegacyMortgageIsRemovedOnReload()
        {
            using(var s=Make())
            {
                var cashBefore=s.Ledger.Balance;Assert.False(s.BuyProperty("pc",true));Assert.AreEqual(cashBefore,s.Ledger.Balance);
                var worth=s.NetWorth();var purchase=s.PreviewCityPropertyPurchase("pc",false);Assert.True(s.BuyProperty("pc",false));Assert.AreEqual(worth-purchase.Fee+purchase.PrepaidCredit,s.NetWorth());Assert.Zero(s.CurrentShopRent.Cents);
                var p=s.OwnedProperties.Single();var cash=s.Ledger.Balance;
                Midnight(s,30);Assert.Zero(p.MortgageCents);Assert.Zero(p.MonthlyPrincipalCents);
                Assert.AreEqual(cash-Money.FromCents(p.PriceCents).Scale(.001)-s.HomeUtilities,s.Ledger.Balance);
                p.MortgageCents=10000000;p.MonthlyPrincipalCents=300000;
                using(var l=Reload(s)){Assert.Zero(l.CurrentShopRent.Cents);Assert.Zero(l.PropertyAt("pc").MortgageCents);Assert.Zero(l.PropertyAt("pc").MonthlyPrincipalCents);Assert.AreEqual(s.Ledger.Balance,l.Ledger.Balance);Assert.False(l.RepayMortgage("pc"));Assert.Zero(l.MortgageDebt.Cents);}
            }
        }
        [Test] public void ClosingOwnedVentureKeepsProperty_AndRentalRequiresExplicitRegistration()
        {
            using(var s=Make())
            {
                ListUnit(s);s.OpenVenture("tea","branch");Assert.True(s.BuyProperty("tea",false));Assert.True(s.CloseVenture("tea"));
                Assert.NotNull(s.PropertyAt("tea"));Assert.False(s.IsVacant(s.City.GetPlace("tea")));Assert.False(s.Listings.Any(x=>x.PlaceId=="tea"));
                var property = s.PropertyAt("tea");
                var unit = s.City.GetPlace("tea");
                Assert.AreEqual("vacant", property.UseMode);
                Assert.True(s.ListPropertyForRent("tea", s.PropertyMinimumAskingRent(unit)));
                Assert.AreEqual("vacant", property.UseMode);
                for (int day = 1; day <= 14 && property.UseMode == "vacant"; day++) Midnight(s, day);
                Assert.AreEqual("leased", property.UseMode);
                Assert.True(s.Ledger.Entries.Any(e => e.Category == "物业租金" && e.Date == s.Clock.Today));
                using(var l=Reload(s)){var count=l.Ledger.Entries.Count(e=>e.Category=="物业租金");l.Clock.Advance(1);Assert.AreEqual(count,l.Ledger.Entries.Count(e=>e.Category=="物业租金"));}
                Assert.True(s.SellProperty("tea"));Assert.Null(s.PropertyAt("tea"));
            }
        }
        [Test] public void CashHomePurchaseAndSaleRetainFurniture()
        {
            using(var s=Make())
            {
                var furniture=s.HomeLayout.Count;double quality=s.HomeSleepQuality;
                Assert.True(s.ChangeHomeTier(1));Assert.Greater(s.HomeSleepQuality,quality);Assert.AreEqual(Money.FromYuan(280),s.CurrentHomeRent);
                var worth=s.NetWorth();Assert.True(s.BuyHome(false));Assert.AreEqual(worth,s.NetWorth());Assert.Zero(s.CurrentHomeRent.Cents);
                using(var l=Reload(s)){Assert.AreEqual(1,l.HomeTier);Assert.AreEqual(furniture,l.HomeLayout.Count);Assert.True(l.SellHome());Assert.Zero(l.HomeMortgageCents);Assert.AreEqual(Money.FromYuan(280),l.CurrentHomeRent);}
            }
        }
        [Test] public void ExistingIndexHoldingsCanBeSoldButCannotBeIncreased()
        {
            using var s = Make();
            s.SetSmartphone(true);
            var save = s.CreateSave();
            save.business.FundUnits = 10;
            save.cityFundCostCents = s.CityInvestmentTradeTotal("hardware", 10, buy: true).Cents;
            using var loaded = GameSession.Load(s.City, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save)));
            var cash = loaded.Ledger.Balance;
            Assert.That(loaded.FundUnits, Is.EqualTo(10));
            Assert.That(loaded.TradeFund(10, buy: true), Is.False);
            Assert.That(loaded.Ledger.Balance, Is.EqualTo(cash));
            var proceeds = loaded.CityInvestmentTradeTotal("hardware", 10, buy: false);
            Assert.That(loaded.TradeFund(10, buy: false), Is.True);
            Assert.That(loaded.TradeFund(10, buy: false), Is.False);
            Assert.That(loaded.FundUnits, Is.Zero);
            Assert.That(loaded.Ledger.Balance, Is.EqualTo(cash + proceeds));
        }
        [Test] public void PreviouslyPaidStoreCampaignContinuesUntilItsSavedExpiry()
        {
            using (var s = Make())
            {
                var save = s.CreateSave();
                save.cityPromotions = null;
                var creator = save.business.Creators.Single(c => c.Id == "momo");
                creator.CampaignShopId = s.MainShop.Place.Id;
                creator.CampaignUntilDay = 7;
                using (var loaded = GameSession.Load(s.City, save))
                {
                    Assert.Greater(loaded.CreatorTrafficMultiplier, 1);
                    Assert.True(loaded.SupportCreator("momo"));
                    Assert.False(loaded.SupportCreator("momo"));
                    Midnight(loaded, 7);
                    Assert.AreEqual(1, loaded.CreatorTrafficMultiplier);
                }
            }
        }
        [Test] public void VanPersistedInProcurementFleetCannotCommuteAndCanBeSold()
        {
            using(var s=Make(withMotorDealer:true))
            {
                GameSessionTests.Teleport(s,"motor_cars");
                string model=MotorCatalog.Legacy(VehicleKind.Van).Id;
                Assert.True(s.BuyMotor(model),s.MotorPurchaseBlocker(model));
                Assert.False(s.SetVehicle(VehicleKind.Van));
                Assert.AreEqual(1,s.FreeVehicleCount(VehicleKind.Van));
                using var l=Reload(s);
                Assert.AreEqual(VehicleKind.Walk,l.Vehicle);
                Assert.AreEqual(1,l.FreeVehicleCount(VehicleKind.Van));
                Assert.True(l.SellVehicle(VehicleKind.Van));Assert.False(l.Owns(VehicleKind.Van));
                Assert.False(l.SellVehicle(VehicleKind.Van));
            }
        }
        [Test] public void AutoRestockReservesDueBillsAndPropertyMaintenance()
        {
            using(var s=Make())
            {
                s.SignDirectAgreement(); s.OrderDirect("cpu0",3,true); var debt=s.SupplierDebtTotal;
                s.Clock.Restore(new GameDate(10),540);
                Assert.AreEqual(debt,s.UpcomingBusinessPayments(7));
                Assert.GreaterOrEqual(s.EffectiveRestockReserve.Cents,debt.Cents+50000);
                s.BuyProperty("pc",false);s.Clock.Restore(new GameDate(29),540);
                var property=s.OwnedProperties.Single();
                var expected=debt+Money.FromCents(property.PriceCents).Scale(.001);
                Assert.AreEqual(expected,s.UpcomingBusinessPayments(1));
            }
        }
        [Test] public void PromotionRevenueDoesNotDoubleCountWhenMidnightIsCrossed()
        {
            using(var s=Make())
            {
                s.Ledger.Credit(s.Clock.Today,"零售",Money.FromYuan(1000),attribution:LedgerAttribution.ForShop("another-shop"));
                s.Ledger.Credit(s.Clock.Today,"零售",Money.FromYuan(500),attribution:LedgerAttribution.ForShop(s.MainShop.Place.Id));
                var creator = s.Creator("momo");
                creator.CampaignShopId = s.MainShop.Place.Id;
                creator.CampaignUntilDay = 7;
                creator.LastSalesCents = 50000;
                Assert.AreEqual(0,s.Creator("momo").AttributedSalesCents,"Pre-campaign sales are not attributable");
                s.Ledger.Credit(s.Clock.Today,"零售",Money.FromYuan(9000),attribution:LedgerAttribution.ForShop("another-shop"));
                s.Ledger.Credit(s.Clock.Today,"零售",Money.FromYuan(7000),"old unassigned sale");
                s.Ledger.Credit(s.Clock.Today,"贷款到账",Money.FromYuan(50000));
                s.Ledger.Credit(s.Clock.Today,"零售",Money.FromYuan(4000),attribution:LedgerAttribution.ForShop(s.MainShop.Place.Id));s.Clock.Advance(1);
                Assert.AreEqual(400000,s.Creator("momo").AttributedSalesCents);
                Midnight(s,1);Assert.AreEqual(400000,s.Creator("momo").AttributedSalesCents);
                Assert.Greater(s.Creator("momo").Relationship,0);
            }
        }
        [TestCase("branch")][TestCase("cafe")][TestCase("esports")][TestCase("food")]
        [TestCase("flowers")][TestCase("stay")][TestCase("cars")]
        public void EveryVentureCanOperateSaveResumeAndExitOverNinetyDays(string kind)
        {
            using(var s=Make())
            {
                ListUnit(s);var d=Ventures.Get(kind);
                if (kind=="cars")
                    ((DistrictProgress)typeof(GameSession).GetField("_district",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s)).UnlockedTier=1;
                if(d.HardwareCount>0)foreach(var p in PartCatalog.BuildList(d.HardwareTier))s.PlayerShop.Stock.ForceAdd(p,d.HardwareCount);
                Assert.True(s.OpenVenture("tea",kind));
                for(int day=1;day<=45;day++)Midnight(s,day);
                using(var l=Reload(s))
                {
                    for(int day=46;day<=90;day++)Midnight(l,day);
                    var v=l.ManagedVentures.Single();
                    Assert.GreaterOrEqual(v.ReserveCents,0);Assert.GreaterOrEqual(v.Condition,.4);Assert.IsFalse(double.IsNaN(v.LastDemand));
                    Assert.Greater(l.Ledger.Balance.Cents,0);var worth=l.NetWorth();Assert.True(l.CloseVenture("tea"));Assert.AreEqual(worth,l.NetWorth());
                }
            }
        }
        [Test] public void ParkConstructionLayoutSynergyAndExitSurviveJson()
        {
            using(var s=Make())
            {
                ListUnit(s);Assert.True(s.BuyPark("tea"));Assert.False(s.OpenParkUnit(0,"flowers"));
                s.Clock.Restore(new GameDate(7),540);
                Assert.True(s.OpenParkUnit(0,"flowers"));Assert.True(s.OpenParkUnit(1,"food"));Assert.True(s.OpenParkUnit(3,"food"));
                Assert.AreEqual(1.16,s.ParkTrafficBonus(s.ParkUnit(0)),1e-9);
                Assert.False(s.SellProperty("tea"));Assert.False(s.OpenVenture("tea","branch"));
                var worth=s.NetWorth();Assert.True(s.MoveParkUnit(0,5));Assert.AreEqual(worth-Money.FromYuan(1000),s.NetWorth());
                Assert.IsNull(s.ParkUnit(0));Assert.AreEqual(1,s.ParkTrafficBonus(s.ParkUnit(5)));
                using(var l=Reload(s))
                {
                    Assert.True(l.HasPark);Assert.AreEqual("flowers",l.ParkUnit(5).Kind);Assert.AreEqual(s.NetWorth(),l.NetWorth());
                    Midnight(l,8);Assert.Greater(l.ParkUnit(5).LastSalesCents,0);
                    foreach(var v in l.ManagedVentures.ToArray())Assert.True(l.CloseVenture(v.PlaceId));
                    Assert.False(l.Listings.Any(x=>x.PlaceId.Contains("/unit/")));
                    Assert.True(l.SellProperty("tea"));Assert.False(l.HasPark);
                }
            }
        }
        [Test] public void McnContractSettlesOnceAndStopsAfterCancellation()
        {
            using(var s=Make())
            {
                Assert.True(s.FoundMcn());var c=s.Creator("momo");c.Relationship=40;c.Resources=60;
                Assert.True(s.SignMcnCreator(c.Id));Assert.False(s.SignMcnCreator(c.Id));Assert.False(s.CloseMcn());
                Midnight(s,1);Assert.Greater(c.McnIncomeCents,0);Assert.AreEqual(90,s.McnDailyWages);
                using(var l=Reload(s))
                {
                    var cash=l.Ledger.Balance;l.Clock.Advance(1);Assert.AreEqual(cash,l.Ledger.Balance);
                    Assert.True(l.EndMcnContract(c.Id));Assert.True(l.CloseMcn());long income=l.Creator(c.Id).McnIncomeCents;
                    Midnight(l,2);Assert.AreEqual(income,l.Creator(c.Id).McnIncomeCents);Assert.Zero(l.McnDailyWages);
                }
            }
        }
        [Test] public void CreatorStoryMemoryAndExclusiveRomancePersistSeparatelyFromContract()
        {
            using(var s=Make())
            {
                var c=s.Creator("ake");c.Relationship=40;c.Affection=60;c.Resources=60;
                Assert.False(s.ResolveCreatorStory(c.Id,true),"Private stories cannot be resolved remotely from the agency");
                Assert.AreEqual(0,c.StoryStage);
                var person=s.CityPersonState(c.Id);Assert.NotNull(person);Assert.NotNull(person.LocationPlaceId);
                GameSessionTests.Teleport(s,person.LocationPlaceId);
                Assert.True(s.CitySamePlace(c.Id),"The same persistent creator is physically present before the conversation");
                Assert.True(s.ResolveCreatorStory(c.Id,true));Assert.True(s.ResolveCreatorStory(c.Id,true));
                Assert.True(s.StartRomance(c.Id));
                s.Creator("qiao").Affection=80;s.Creator("qiao").StoryStage=2;
                Assert.False(s.StartRomance("qiao"),"A second relationship cannot replace the existing one");
                Assert.True(s.FoundMcn());Assert.True(s.SignMcnCreator(c.Id));
                using(var l=Reload(s))
                {
                    Assert.AreEqual(c.Id,l.RomanceId);Assert.AreEqual(2,l.Creator(c.Id).StoryStage);
                    Assert.True(l.Flags.Contains("creator-story:ake:0:respect"));
                    Assert.True(l.EndRomance());Assert.Greater(l.Creator(c.Id).McnUntilDay,l.Clock.Today.TotalDays);
                    Assert.IsNull(l.RomanceId);
                }
            }
        }
        [Test] public void LegacySaveDoesNotInventBusinessAssetsOrLiabilities()
        {
            using(var s=Make())
            {
                var save=s.CreateSave();save.hasBusiness=false;save.business=null;
                using(var l=GameSession.Load(s.City,JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save)))) {Assert.Zero(l.TotalDebt.Cents);Assert.Zero(l.ManagedVentures.Count);Assert.False(l.DirectAgreement);Assert.Zero(l.HomeTier);Assert.AreEqual(3,l.CreatorPartners.Count);Assert.AreEqual(s.NetWorth(),l.NetWorth());}
            }
        }
    }
}
