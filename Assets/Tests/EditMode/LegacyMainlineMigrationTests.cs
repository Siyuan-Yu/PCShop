using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using UnityEngine;

namespace PCShopSell.Tests
{
    public sealed class LegacyMainlineMigrationTests
    {
        [TestCase("tender.invitation", "capital.invitation")]
        [TestCase("tender.prepare", "capital.holdings")]
        [TestCase("tender.trial", "capital.holdings")]
        [TestCase("tender.decision", "capital.holdings")]
        [TestCase("tender.fulfilment", "capital.holdings")]
        [TestCase("tender.review", "capital.review")]
        public void LegacyNodesAreMappedWithoutGrantingHoldings(string previous, string current)
        {
            using var s = DistrictProgressionTests.Make();
            var data = s.CreateSave();
            data.districtProgress = new DistrictProgress
            {
                Chapter = 3, UnlockedTier = 2, NodeId = previous,
                Completed = new[] { "tender.prepare", "tender.trial", "tender.decision", "tender.fulfilment" }
            };
            using var loaded = GameSession.Load(s.City, RoundTrip(data));
            Assert.AreEqual(current, loaded.CurrentDistrictNode.Id);
            Assert.False(loaded.DistrictNodeCompleted("capital.holdings"));
            Assert.Zero(loaded.CapitalStakeCount);
            Assert.AreEqual(2, loaded.DistrictAccessTier);
        }

        [Test]
        public void ShippedOrderSettlesOnceAndExistingAwardSurvivesMigration()
        {
            using var s = DistrictProgressionTests.Make();
            var data = s.CreateSave();
            data.districtProgress = new DistrictProgress
            {
                Chapter = 3, UnlockedTier = 2, NodeId = "tender.trial", Completed = new[] { "tender.invitation", "tender.prepare" }
            };
            string product = ClothingProducts.All.First().Id;
            long arrival = s.Clock.Now.TotalMinutes + 15;
            data.brandBusiness.Orders = new[]
            {
                new BrandOrder { Id = "dispatched", Source = "trial", Shipped = true, Arrival = arrival, ProductId = product, Count = 10, UnitCents = 1000 },
                new BrandOrder { Id = "unshipped", Source = "contract", ProductId = product, Count = 30 },
                new BrandOrder { Id = "historical", Source = "contract", Done = true, ProductId = product, Count = 30 },
                new BrandOrder { Id = "expo", Source = "expo", ProductId = product, Count = 10 }
            };
            data.earnedAchievements = new[] { "ACH_SUPPLY_TENDER" };
            var restored = RoundTrip(data);
            JsonUtility.FromJsonOverwrite("{\"Tenders\":[{\"Id\":\"older-state\",\"Stage\":1}]}", restored.brandBusiness);
            using var loaded = GameSession.Load(s.City, restored);
            Assert.AreEqual("capital.holdings", loaded.CurrentDistrictNode.Id);
            Assert.True(loaded.DistrictNodeCompleted("capital.invitation"));
            Assert.True(loaded.HasAchievement("ACH_FOUR_STAKES"));
            CollectionAssert.AreEquivalent(new[] { "dispatched", "historical", "expo" }, loaded.BrandBusiness.Orders.Select(order => order.Id));
            Assert.AreEqual(s.Ledger.Entries.Count, loaded.Ledger.Entries.Count);

            var settle = typeof(GameSession).GetMethod("TickBrandDeliveries", BindingFlags.Instance | BindingFlags.NonPublic);
            settle.Invoke(loaded, new object[] { arrival });
            settle.Invoke(loaded, new object[] { arrival });
            Assert.True(loaded.BrandBusiness.Orders.Single(order => order.Id == "dispatched").Done);
            Assert.AreEqual(1, loaded.Ledger.Entries.Count(entry => entry.SourceEventId == "dispatched"));
        }

        [Test]
        public void UnlockedGardenStaysOpen()
        {
            using var s = DistrictProgressionTests.Make();
            var data = s.CreateSave();
            data.districtProgress = new DistrictProgress
            {
                Chapter = 3, UnlockedTier = 3, Completed = new[] { "tender.invitation", "tender.fulfilment", "tender.review" }
            };
            using var loaded = GameSession.Load(s.City, RoundTrip(data));
            Assert.AreEqual(3, loaded.DistrictAccessTier);
            Assert.IsNull(loaded.CurrentDistrictNode);
            Assert.True(loaded.DistrictNodeCompleted("capital.review"));
        }

        private static SaveData RoundTrip(SaveData data) => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data));
    }
}
