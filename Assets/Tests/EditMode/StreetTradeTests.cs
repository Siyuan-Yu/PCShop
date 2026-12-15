using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using UnityEngine;

namespace PCShopSell.Tests
{
    public sealed class StreetTradeTests
    {
        private static GameSession Start()
        {
            var layout = GameSessionTests.Layout();
            layout.places.First(x => x.id == "tea").business = GameSession.PhoneBusiness;
            layout.places.First(x => x.id == "stall").sells = "Cpu,Gpu,Memory";
            var s = new GameSession(CityLayout.FromData(layout), 23, Money.FromYuan(60000),
                GameTimestamp.From(new GameDate(0), 660), false);
            s.EventsEnabled = false;
            s.PlayerShop.Settings.BaseCustomersPerHour = 0;
            s.Flags.Add("tutorial:sale");
            return s;
        }

        private static GameSession Reload(GameSession session) => GameSession.Load(session.City,
            JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.CreateSave())));

        [Test]
        public void OneBatchAcrossDestinationsAndSaves()
        {
            using var s = Start();
            Assert.False(s.InspectBox(1));
            GameSessionTests.Teleport(s, "stall");
            Assert.False(s.BuyClearance(s.MainShop));
            Assert.True(s.InspectBox(1));
            var batch = s.MarketBatch();
            Assert.That(batch.Good, Is.InRange(2,4));
            Assert.False(s.InspectBox(2));
            using var loaded = Reload(s);
            Assert.AreEqual(batch.BadMask, loaded.MarketBatch().BadMask);
            Assert.False(loaded.InspectBox(0));
            GameSessionTests.Teleport(loaded, "stall");
            var before = loaded.Ledger.Balance;
            Assert.True(loaded.BuyClearance(loaded.MainShop), loaded.ClearanceBlocker(loaded.MainShop));
            Assert.False(loaded.BuyClearance(loaded.MainShop));
            Assert.AreEqual(before - batch.Cost, loaded.Ledger.Balance);
            Assert.AreEqual(batch.Good, loaded.PendingOnlineCount(batch.PartId));
            using var again = Reload(loaded);
            Assert.True(again.MarketBatch().Sold);
            Assert.AreEqual(batch.Good, again.PendingOnlineCount(batch.PartId));
        }

        [Test]
        public void HandoutsAreBoundedByStockAndDoNotMintMoney()
        {
            using var s = Start();
            GameSessionTests.Teleport(s, "tea");
            var part = PartCatalog.Get("ram0");
            s.PlayerShop.SetShelfCapacity(new Dictionary<string,double> { { "memory", 60 } });
            var before = s.Ledger.Balance;
            long price = s.PlayerShop.PriceOf(part).Scale(.75).Cents;
            Assert.False(s.HandOutPrices(s.MainShop, part, price));
            s.PlayerShop.Stock.ForceAdd(part, 1);
            Assert.False(s.HandOutPrices(s.MainShop, part, 1));
            Assert.True(s.HandOutPrices(s.MainShop, part, price));
            Assert.AreEqual(1, s.PitchFor(s.MainShop).Invited);
            Assert.False(s.HandOutPrices(s.MainShop, part, price));
            Assert.AreEqual(before, s.Ledger.Balance);
            Assert.AreEqual(1, s.PlayerShop.Stock.CountAll(part));
            using var again = Reload(s);
            Assert.AreEqual(price, again.PitchFor(again.MainShop).PriceCents);
            Assert.NotNull(again.PitchBlocker(again.MainShop));
        }

        [Test]
        public void DelegatedBuyerCannotIncreaseQuantityOrOverrideAnOpenedLot()
        {
            using var s = Start();
            var buyer = new Employee { Name = "小罗", DailyWageYuan = 130, PurchaseMinutes = 7 };
            s.MainShop.Buyer = buyer;
            CityTestPeople.AtAssignedWork(s, buyer);
            s.DelegateStreetTrade(s.MainShop, true);
            var batch = s.MarketBatch();
            var part = PartCatalog.Get(batch.PartId);
            s.SetRestockTarget(part.Id, 1);
            s.RunAutoRestock();
            Assert.False(batch.Sold);
            Assert.That(s.StockAndPending(part), Is.LessThanOrEqualTo(1));
            GameSessionTests.Teleport(s, "stall");
            Assert.True(s.InspectBox(0));
            s.SetRestockTarget(part.Id, 9);
            s.RunAutoRestock();
            Assert.False(batch.Sold);
            using var loaded = Reload(s);
            Assert.True(loaded.PitchFor(loaded.MainShop).Delegate);
            loaded.DelegateStreetTrade(loaded.MainShop, false);
            Assert.False(loaded.PitchFor(loaded.MainShop).Delegate);
        }

        [Test]
        public void DelegatedSellerImprovesTheOfferWithoutSpendingOrSigning()
        {
            using var s = Start();
            s.PlayerShop.Reputation = 40;
            s.RefreshEnterpriseOffer();
            var contract = s.EnterpriseContracts.Single();
            long unit = contract.UnitCents;
            var seller = new Employee { Name = "小唐", DailyWageYuan = 160 };
            s.MainShop.Salesperson = seller;
            CityTestPeople.AtAssignedWork(s, seller);
            var before = s.Ledger.Balance;
            Assert.AreEqual(unit, s.EnterpriseTerms(contract, false).UnitCents);
            s.DelegateStreetTrade(s.MainShop, true);
            var negotiated = s.EnterpriseTerms(contract, false);
            Assert.Greater(negotiated.UnitCents, unit);
            Assert.False(contract.Accepted);
            Assert.AreEqual(before, s.Ledger.Balance);
            s.DelegateStreetTrade(s.MainShop, false);
            Assert.False(s.AcceptEnterpriseQuote(negotiated, false));
            Assert.AreEqual(before, s.Ledger.Balance);
        }

        private static PartDef OpenCounter(GameSession s, int count = 6)
        {
            GameSessionTests.Teleport(s, s.PlayerShopPlace.Id);
            var sim = s.PlayerShop;
            sim.Stock.Clear();
            sim.SetShelfCapacity(new Dictionary<string, double> { { "memory", 60 }, { "gpu", 60 } });
            sim.Markup = 1.05;
            sim.NotFitted = sim.ForcedClosed = false;
            sim.PlayerPresent = true;
            sim.SetHours(0, 1440);
            var part = PartCatalog.Get("ram0");
            sim.Stock.ForceAdd(part, count);
            return part;
        }

        [Test]
        public void ShelfSuggestionOnlyActivatesOnSaveAndStopsWhenCovered()
        {
            using var s = Start();
            var part = OpenCounter(s, 1);
            var buyer = s.MainShop.Buyer = new Employee { Name = "小吴", DailyWageYuan = 120 };
            var before = s.Ledger.Balance;
            var offer = s.StarterShelfOffer(buyer.Id, s.EmployeePurchaseCatalog());
            Assert.AreEqual(part.Id, offer?.Id);
            Assert.False(buyer.PurchasePlan.Daily);
            Assert.False(s.HasEmployeeRestockTarget(s.MainShop, buyer.Id));
            Assert.True(s.SaveStarterShelfPlan(buyer.Id, buyer.PurchasePlan.Copy(), offer));
            Assert.True(s.OpeningBuyerPlanReady(s.MainShop));
            Assert.AreEqual(before, s.Ledger.Balance);
            Assert.AreEqual(2, s.ProcurementCoverageFor(s.MainShop.Place.Id, offer.Kind, part.Id).Uncovered);
            s.PlayerShop.Stock.ForceAdd(part, 1);
            Assert.AreEqual(0, s.ProcurementCoverageFor(s.MainShop.Place.Id, offer.Kind, part.Id).Uncovered);
            Assert.IsNull(s.StarterShelfOffer(buyer.Id, s.EmployeePurchaseCatalog()));
            using var reloaded = Reload(s);
            Assert.True(reloaded.OpeningBuyerPlanReady(reloaded.MainShop));
            Assert.AreEqual(before, reloaded.Ledger.Balance);
        }

        [Test]
        public void SoldOutSellerIsSuggestedOnlyWhileItsShelfStillFits()
        {
            using var s = Start();
            var part = OpenCounter(s);
            s.PlayerShop.Stock.Clear();
            var data = s.CreateSave();
            data.cityShopVisits.Single(x => x.shopId == s.MainShop.Place.Id).weeklyProducts = new[]
            {
                new WeeklyProductDay { productId = part.Id, sold = 3 },
                new WeeklyProductDay { productId = "gpu0", stockouts = 8 }
            };
            using var loaded = GameSession.Load(s.City, data);
            var buyer = loaded.MainShop.Buyer = new Employee { Name = "小吴", DailyWageYuan = 120 };
            loaded.PlayerShop.SetShelfCapacity(new Dictionary<string, double> { { "memory", 60 }, { "gpu", 60 } });
            var offer = loaded.StarterShelfOffer(buyer.Id, loaded.EmployeePurchaseCatalog());
            Assert.AreEqual(part.Id, offer?.Id);
            loaded.PlayerShop.SetShelfCapacity(new Dictionary<string, double> { { "gpu", 60 } });
            Assert.IsNull(loaded.StarterShelfOffer(buyer.Id, loaded.EmployeePurchaseCatalog()));
            Assert.False(loaded.SaveStarterShelfPlan(buyer.Id, buyer.PurchasePlan.Copy(), offer));
        }

        [Test]
        public void ChangedShelfDoesNotStartAStalePurchasePlan()
        {
            using var s = Start();
            OpenCounter(s);
            var buyer = s.MainShop.Buyer = new Employee { Name = "小吴", DailyWageYuan = 120 };
            var offer = s.StarterShelfOffer(buyer.Id, s.EmployeePurchaseCatalog());
            Assert.NotNull(offer);
            s.PlayerShop.Stock.Clear();
            Assert.False(s.SaveStarterShelfPlan(buyer.Id, buyer.PurchasePlan.Copy(), offer));
            Assert.False(s.HasEmployeeRestockTarget(s.MainShop, buyer.Id));
            Assert.False(buyer.PurchasePlan.Daily);
        }

        [Test]
        public void PromotionNeedsRealStockAndRespondsToPricesAndMarket()
        {
            using var s = Start();
            var part = OpenCounter(s);
            var shop = s.MainShop;
            var light = s.PromotionQuote(shop, part, false);
            var rush = s.PromotionQuote(shop, part, true);
            Assert.Greater(rush.Count, light.Count);
            Assert.Less(rush.Price, light.Price);
            s.Market.ScheduleShock(s.Clock.Today, part.Category, .08, 0, 0, 3);
            Assert.Greater(s.StreetMove(part), 0);
            Assert.Greater(s.PromotionQuote(shop, part, false).Count, light.Count);
            Assert.False(s.LaunchPromotion(shop, part, false, light.Price, light.Count));
            s.PlayerShop.Stock.Clear();
            Assert.AreEqual(0, s.PromotionQuote(shop, part, true).Count);
            Assert.False(s.LaunchPromotion(shop, part, true, rush.Price, rush.Count));
        }

        [Test]
        public void PromotionCustomersPayAtCounterAndResultsSurviveReload()
        {
            using var s = Start();
            var part = OpenCounter(s);
            var shop = s.MainShop;
            s.PlayerShop.Stock.ForceAdd(PartCatalog.Get("gpu0"), 3);
            var q = s.PromotionQuote(shop, part, true);
            var before = s.Ledger.Balance;
            Assert.True(s.LaunchPromotion(shop, part, true, q.Price, q.Count));
            Assert.False(s.LaunchPromotion(shop, part, true, q.Price, q.Count));
            Assert.AreEqual(before, s.Ledger.Balance);
            var pitch = s.PitchFor(shop);
            int paid = 0;
            long receipts = 0;
            for (int i = 0; i < 90; i++)
            {
                s.AdvanceClock(1);
                foreach (var customer in s.PlayerShop.Queue.ToArray())
                {
                    if (customer.StreetQuoteCents <= 0 && !customer.StreetCompanion) continue;
                    if (!customer.StreetCompanion) Assert.LessOrEqual(customer.Spend.Cents, q.Price);
                    Assert.GreaterOrEqual(s.PlayerShop.Checkout(customer.Id), 0);
                    paid++;
                    receipts += customer.Spend.Cents;
                }
            }
            Assert.Positive(paid);
            Assert.Positive(pitch.Companions);
            Assert.Positive(pitch.Visitors);
            Assert.AreEqual(paid, pitch.Paid);
            Assert.AreEqual(receipts, pitch.RevenueCents);
            Assert.Positive(pitch.CostCents);
            Assert.True(pitch.Finished(s.Clock.Now.TotalMinutes));
            using var loaded = Reload(s);
            var restored = loaded.PitchFor(loaded.MainShop);
            Assert.AreEqual(pitch.RevenueCents, restored.RevenueCents);
            Assert.AreEqual(pitch.CostCents, restored.CostCents);
            Assert.AreEqual(pitch.Visitors, restored.Visitors);
            Assert.NotNull(loaded.PitchBlocker(loaded.MainShop));
        }

        [Test]
        public void StockOnTheWayDoesNotLaunchOrGetPurchasedTwice()
        {
            using var s = Start();
            var part = OpenCounter(s, 1);
            s.SetSmartphone(true);
            var q = s.QuoteOnlinePartOrder(part, 3, s.MainShop);
            Assert.IsNull(q.Blocker);
            Assert.False(s.RestockPromotion(s.MainShop, part, 3, Money.Zero));
            Assert.True(s.RestockPromotion(s.MainShop, part, 3, q.Total));
            Assert.False(s.RestockPromotion(s.MainShop, part, 3, q.Total));
            Assert.AreEqual(0, s.PromotionShortfall(s.MainShop, part));
            Assert.AreEqual(3, s.PromotionIncoming(s.MainShop, part));
            Assert.AreEqual(1, s.PromotionQuote(s.MainShop, part, true).Count);
        }

        [Test]
        public void AStoreThatSellsOutBeforeTheFirstVisitorDoesNotAdvertiseGhostStock()
        {
            using var s = Start();
            var part = OpenCounter(s, 2);
            var shop = s.MainShop;
            var quote = s.PromotionQuote(shop, part, false);
            var cash = s.Ledger.Balance;
            Assert.True(s.LaunchPromotion(shop, part, false, quote.Price, quote.Count));
            s.PlayerShop.Stock.Clear();
            s.AdvanceClock(15);
            var pitch = s.PitchFor(shop);
            Assert.Zero(pitch.Sent);
            Assert.True(pitch.Finished(s.Clock.Now.TotalMinutes));
            Assert.AreEqual(cash, s.Ledger.Balance);
            Assert.NotNull(s.PitchBlocker(shop));
        }

        [Test]
        public void PickedUpStockKeepsBargainedPriceAcrossSaves()
        {
            using var s = Start();
            GameSessionTests.Teleport(s, "stall");
            var part = PartCatalog.Get("ram0");
            var stall = s.CurrentPlace;
            var price = s.StallPrice(stall, part);
            Assert.True(s.BuyAtStall(stall, part, 1));
            using var loaded = Reload(s);
            Assert.AreEqual(price.Cents, loaded.StreetCost(loaded.MainShop, part).Cents);
            Assert.AreEqual("上次档口价", loaded.StreetCost(loaded.MainShop, part).Source);
        }

        [Test]
        public void MarketStockCannotBePromotedUntilDeliveredAndPriced()
        {
            using var s = Start();
            var part = OpenCounter(s, 1);
            s.PlayerShop.Stock.Clear();
            s.PlayerShop.SetShelfCapacity(new Dictionary<string, double> { { "memory", 60 } });
            var batch = s.MarketBatch();
            Assert.AreEqual(part.Id, batch.PartId);
            GameSessionTests.Teleport(s, "stall");
            Assert.True(s.InspectBox(1));
            Assert.True(s.BuyClearance(s.MainShop));
            Assert.AreEqual(batch.Good, s.PromotionIncoming(s.MainShop, part));
            Assert.Zero(s.PromotionQuote(s.MainShop, part, false).Count);
            s.Clock.Restore(new GameDate(1), 599);
            s.AdvanceClock(2);
            Assert.AreEqual(batch.Good, s.PlayerShop.Stock.CountAll(part));
            Assert.AreEqual("上次尾货均价", s.StreetCost(s.MainShop, part).Source);
            Assert.That(s.StreetCost(s.MainShop, part).Cents * batch.Good, Is.EqualTo(batch.Cost.Cents).Within(2));
        }

        [Test]
        public void DelegatedPromotionUsesStockAndCanBeSwitchedOff()
        {
            using var s = Start();
            var part = OpenCounter(s);
            s.PlayerShop.Markup = 1.15;
            var seller = new Employee { Name = "小唐", DailyWageYuan = 160 };
            s.MainShop.Salesperson = seller;
            CityTestPeople.AtAssignedWork(s, seller);
            s.DelegateStreetTrade(s.MainShop, true);
            // Simulation steps [from, to), so run through the noon minute.
            s.AdvanceClock(61);
            var pitch = s.PitchFor(s.MainShop);
            Assert.True(pitch.AutoIssued);
            Assert.AreEqual(part.Id, pitch.PartId);
            Assert.AreEqual(s.PlayerShop.PriceOf(part).Scale(.95).Cents, pitch.PriceCents);
            Assert.Greater(pitch.PriceCents, pitch.UnitCostCents);
            s.DelegateStreetTrade(s.MainShop, false);
            Assert.False(pitch.Delegate);
        }

        [Test]
        public void TrialReplacesRegularOfferAndUsesRealDepositAndDeadline()
        {
            using var s = Start();
            s.PlayerShop.Reputation = 40;
            s.RefreshEnterpriseOffer();
            var c = s.EnterpriseContracts.Single();
            var before = s.Ledger.Balance;
            var trial = s.EnterpriseTerms(c, true);
            Assert.Greater(c.Count, trial.Count);
            Assert.Greater(trial.UnitCents, c.UnitCents);
            Assert.True(s.AcceptEnterpriseQuote(trial, true));
            Assert.AreEqual(2, s.PlayerShop.Orders.Count(o => o.ContractId == c.Id));
            Assert.AreEqual(before - trial.Total.Scale(.05), s.Ledger.Balance);
            Assert.AreEqual(s.Clock.Now.TotalMinutes + (2 + ShopSettings.DefaultBuildOrderDueDays) * 1440, c.DueMinute);
            Assert.False(s.AcceptEnterprise(c.Id));
            using var loaded = Reload(s);
            Assert.AreEqual(2, loaded.EnterpriseContracts.Single().Count);
            Assert.AreEqual(s.Ledger.Balance, loaded.Ledger.Balance);
        }
    }
}
