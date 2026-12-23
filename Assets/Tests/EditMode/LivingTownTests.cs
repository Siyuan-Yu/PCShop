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
