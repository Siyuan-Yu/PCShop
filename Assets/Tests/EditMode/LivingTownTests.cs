using System.Linq;
using System.Reflection;
using PCShopSell.Core.Inventory;
using NUnit.Framework;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using UnityEngine;

namespace PCShopSell.Tests
{
    public class LivingTownTests
    {
        private static GameSession SecondShop(string kind)
        {
            var s = GameSessionTests.Make(200000);
            s.EventsEnabled = false;
            s.PlayerShop.Reputation = 80;
            s.DebugAddListing("tea", 0, 60, Money.FromYuan(3000));
            GameSessionTests.Teleport(s,"agency");
            Assert.True(s.SignRetailLease("tea",true,kind),kind);
            GameSessionTests.Teleport(s,"tea");
            Assert.True(s.CanPrepareBranch);
            return s;
        }

        [TestCase("computer")]
        [TestCase("restaurant")]
        [TestCase("clothing")]
        [TestCase("models")]
        [TestCase("pet")]
        [TestCase("secondhand")]
        public void StandardProposalIsOptionalAndCanOnlyBeBuiltOnce(string kind)
        {
            using var s = SecondShop(kind);
            var cash = s.Ledger.Balance;
            var boxes = s.ShopLayout.Count(x => x.Id == FurnitureCatalog.ShopBox);
            var plan = s.QuoteBranch();
            Assert.Null(plan.Error);
            Assert.AreEqual(cash,s.Ledger.Balance);
            int entries = s.Ledger.Entries.Count;
            Assert.True(s.PrepareBranch(plan));
            // RefreshQuestProgress may independently credit an opening reward.
            var payment = s.Ledger.Entries.Skip(entries).Single(e => e.Category == "家具");
            Assert.AreEqual(-plan.Due.Cents,payment.Amount.Cents);
            var after = s.Ledger.Balance;
            Assert.True(s.ShopFitted,s.ShopFitGap());
            Assert.AreEqual(boxes,s.ShopLayout.Count(x => x.Id == FurnitureCatalog.ShopBox));
            Assert.False(s.PrepareBranch(plan));
            Assert.AreEqual(after,s.Ledger.Balance);
        }

        [TestCase("models")]
        [TestCase("clothing")]
        public void MatchingDisplayQuotesBothProductsAndShortagesNeverConsumeHalfASet(string kind)
        {
            using var s = SecondShop(kind);
            Assert.True(s.PrepareBranch(s.QuoteBranch()));
            var items = kind == "models" ? ModelProducts.All.Where(x => x.ModelSeries == "garden").Take(2).ToArray()
                : ClothingProducts.All.Where(x => ClothingProducts.IsInSeason(x.Id,s.Clock.Now.TotalMinutes)).Take(2).ToArray();
            Assert.AreEqual(2,items.Length);
            var shelves = s.ShopLayout.Select((part,index) => (part,index)).Where(p => p.part.Id == FurnitureCatalog.Shelf).ToArray();
            for (int i=0; i<2; i++)
            {
                s.PlayerShop.Stock.ForceAddGoods(items[i].Id,4);
                Assert.True(s.SetShelfKind(shelves[i].index,ShelfKinds.ForGift(items[i].Id).Id));
            }
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var offer = (CityReferralOffer)typeof(GameSession).GetMethod("QuoteIndustryReferral",flags).Invoke(s,new object[]{s.CurrentShop,3});
            typeof(GameSession).GetMethod("SpecializeFriendQuote",flags).Invoke(s,new object[]{offer,s.CurrentShop});
            Assert.False(string.IsNullOrEmpty(offer.PairProductId),s.DisplayPairHint(s.CurrentShop));
            offer.Id = "friend:test:bundle"; offer.Client = "同好会"; offer.ReplyBy = s.Clock.Now.TotalMinutes + 1440;
            ((System.Collections.Generic.List<CityReferralOffer>)typeof(GameSession).GetField("_cityReferrals",flags).GetValue(s)).Add(offer);
            Assert.True(s.AcceptCityReferral(offer.Id));
            Assert.True(s.PlayerShop.Stock.TryRemoveGoods(offer.PairProductId,2));
            Assert.False(s.DeliverIndustryReferral(offer.Id));
            Assert.AreEqual(4,s.PlayerShop.Stock.GoodsCount(offer.ProductId));
            s.PlayerShop.Stock.ForceAddGoods(offer.PairProductId,2);
            Assert.True(s.DeliverIndustryReferral(offer.Id));
            Assert.False(s.DeliverIndustryReferral(offer.Id));
            foreach (var item in items) Assert.AreEqual(1,s.PlayerShop.Stock.GoodsCount(item.Id));
        }

        [TestCase("computer", "models")]
        [TestCase("secondhand", "models")]
        [TestCase("models", "clothing")]
        [TestCase("pet", "clothing")]
        [TestCase("clothing", "pet")]
        [TestCase("restaurant", "pet")]
        public void NeighborsVisitTheRightDisplayOnceAndOnlyAfterTheSale(string source, string destination)
        {
            using var s = SecondShop(destination);
            Assert.True(s.PrepareBranch(s.QuoteBranch()));
            s.MainShop.RetailKind = source;
            s.MainShop.Sim.RetailKind = source;
            var item = Gifts.All.First(g => RetailShopTypes.Sells(destination, g.Id)
                && (destination != "clothing" || ClothingProducts.IsInSeason(g.Id, s.Clock.Now.TotalMinutes + 1440))
                && ShelfKinds.ForGift(g.Id) != null);
            int shelf = s.ShopLayout.Select((part,i) => (part,i)).First(p => p.part.Id == FurnitureCatalog.Shelf).i;
            s.PlayerShop.Stock.ForceAddGoods(item.Id, 3);
            Assert.True(s.SetShelfKind(shelf, ShelfKinds.ForGift(item.Id).Id));
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var suggest = typeof(GameSession).GetMethod("SuggestNextStop", flags);
            var queue = (System.Collections.Generic.List<GameSession.EventReferral>)typeof(GameSession).GetField("_eventReferrals", flags).GetValue(s);
            s.EventsEnabled = true;
            var before = s.Ledger.Balance;
            suggest.Invoke(s, new object[] { s.MainShop });
            suggest.Invoke(s, new object[] { s.MainShop });
            Assert.AreEqual(1, queue.Count);
            Assert.AreEqual("tea", queue.Single().ShopId);
            Assert.AreEqual(item.Id, queue.Single().Product.Id);
            Assert.Greater(queue.Single().Earliest, s.Clock.Now.TotalMinutes);
            Assert.AreEqual(before, s.Ledger.Balance);
            Assert.AreEqual(3, s.PlayerShop.Stock.GoodsCount(item.Id));
        }

        [Test]
        public void DinersNeedAnActualDisplayAndNeverPayForAVisitInAdvance()
        {
            using var s = SecondShop("restaurant");
            Assert.True(s.PrepareBranch(s.QuoteBranch()));
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var suggest = typeof(GameSession).GetMethod("SuggestNextStop",flags);
            var queue = (System.Collections.Generic.List<GameSession.EventReferral>)typeof(GameSession).GetField("_eventReferrals",flags).GetValue(s);
            s.EventsEnabled = true;
            var before = s.Ledger.Balance;
            s.MainShop.Sim.Stock.Clear();
            void Visit() => suggest.Invoke(s,new object[]{s.ShopAt("tea")});
            Visit();
            Assert.IsEmpty(queue);
            var cpu = PartCatalog.Get("cpu0");
            s.MainShop.Sim.Stock.ForceAdd(cpu,3);
            Visit();
            Visit();
            Assert.AreEqual(1,queue.Count);
            Assert.AreEqual(cpu.Id,queue.Single().Product.Id);
            Assert.AreEqual(before,s.Ledger.Balance);
            Assert.AreEqual(3,s.MainShop.Sim.Stock.CountAll(cpu));
        }

        [Test]
        public void CrossShopMealIsOnlyAnOfferAndCanBeDeclined()
        {
            using var s = SecondShop("restaurant");
            Assert.True(s.PrepareBranch(s.QuoteBranch()));
            s.EventsEnabled = true;
            var before = s.Ledger.Balance;
            var suggest = typeof(GameSession).GetMethod("SuggestNextStop", BindingFlags.Instance | BindingFlags.NonPublic);
            suggest.Invoke(s,new object[]{s.MainShop});
            var meal = s.CityReferrals.Single(x=>x.Id.StartsWith("friend:shop:"));
            Assert.AreEqual("tea",meal.ShopId);
            Assert.AreEqual(1,meal.Count);
            Assert.True(s.DeclineIndustryReferral(meal.Id));
            Assert.AreEqual(before,s.Ledger.Balance);
        }

        [Test]
        public void TradeInSurvivesReloadAndCostsNothingUntilPurchase()
        {
            using var s = SecondShop("secondhand");
            Assert.True(s.PrepareBranch(s.QuoteBranch()));
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var refer = typeof(GameSession).GetMethod("ReferTradeIn",flags);
            refer.Invoke(s,new object[]{s.MainShop,PartCatalog.Get("cpu1")});
            refer.Invoke(s,new object[]{s.MainShop,PartCatalog.Get("gpu1")});
            using var loaded = GameSession.Load(s.City,JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave())));
            var state = loaded.SpecialBusiness("tea");
            Assert.AreEqual("cpu0",state.TradePart);
            var before = loaded.Ledger.Balance;
            var seller = (UsedItem)typeof(GameSession).GetMethod("NextUsedSeller",flags)
                .Invoke(loaded,new object[]{loaded.ShopAt("tea"),state,loaded.Clock.Now.TotalMinutes});
            Assert.True(seller.WaitingForPurchase);
            Assert.AreEqual("cpu0",seller.TradePart);
            Assert.IsNotEmpty(seller.TradeFrom);
            Assert.Greater(seller.Asking,0);
            Assert.IsNull(state.TradePart);
            refer.Invoke(loaded,new object[]{loaded.MainShop,PartCatalog.Get("gpu1")});
            Assert.IsNull(state.TradePart);
            Assert.AreEqual(before,loaded.Ledger.Balance);
        }

        [Test]
        public void CopyAndShipOnceEvenAcrossSave()
        {
            using var s = SecondShop("computer");
            var original = s.MainShop;
            original.Sim.Markup = .32;
            var q = s.QuoteBranch(original.Place.Id);
            Assert.Null(q.Error);
            Assert.True(s.PrepareBranch(q));
            Assert.AreEqual(original.Sim.Markup,s.PlayerShop.Markup);
            Assert.False(q.Layout.Any(x => x.Id == FurnitureCatalog.ShopBox));
            var cpu = PartCatalog.Get("cpu1");
            original.Sim.Stock.ForceAdd(cpu,6);
            var trip = s.BranchSupplies().First(x => x.Items.Any(i => i.Id == cpu.Id));
            int count = trip.Items.Single(i => i.Id == cpu.Id).Count;
            int before = original.Sim.Stock.CountAll(cpu);
            var cash = s.Ledger.Balance;
            Assert.True(s.SendBranchShipment(trip));
            Assert.False(s.SendBranchShipment(trip));
            Assert.AreEqual(cash-trip.Fee,s.Ledger.Balance);
            Assert.AreEqual(before-count,original.Sim.Stock.CountAll(cpu));
            Assert.Zero(s.PlayerShop.Stock.CountAll(cpu));
            using var loaded = GameSession.Load(s.City,JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave())));
            loaded.AdvanceClock(trip.Minutes + 2);
            Assert.AreEqual(count,loaded.ShopAt("tea").Sim.Stock.CountAll(cpu));
            Assert.AreEqual(before-count,loaded.MainShop.Sim.Stock.CountAll(cpu));
        }
    }
}
