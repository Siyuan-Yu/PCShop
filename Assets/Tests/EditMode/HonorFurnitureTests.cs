using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using UnityEngine;

namespace PCShopSell.Tests
{
    public sealed class HonorFurnitureTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly MethodInfo DailyGrowth = typeof(GameSession).GetMethod("ApplyHonorGrowth", PrivateInstance);

        private static void Place(GameSession session, string id) =>
            ((List<PlacedFurniture>)session.HomeLayout).Add(new PlacedFurniture { Id = id, X = 1.25, Z = 1.25 });

        private static void Grow(GameSession session) => DailyGrowth.Invoke(session, Array.Empty<object>());

        [Test]
        public void FurnitureGrowthStopsAtItsCapAndClearsTheFraction()
        {
            using var session = DistrictProgressionTests.Make();
            Place(session, FurnitureCatalog.HonorRacePlate);
            session.Player.Skill = 59;
            for (int i = 0; i < 7; i++) Grow(session);
            Assert.That(session.Player.Skill, Is.EqualTo(60));
            Assert.That(session.CreateSave().honorGrowthTenths[(int)HonorAttribute.Skill], Is.Zero);
        }

        [Test]
        public void TotalGrowthPerAttributeIsLimitedToThreePointsPerDay()
        {
            using var session = DistrictProgressionTests.Make();
            foreach (string id in new[] { FurnitureCatalog.HonorRacePlate, FurnitureCatalog.HonorRaceCup,
                FurnitureCatalog.HonorFootballBall, FurnitureCatalog.HonorFootballCabinet }) Place(session, id);
            session.Player.Stamina = 50;
            Grow(session);
            Assert.That(session.Player.Stamina, Is.EqualTo(53));
            Assert.That(session.CreateSave().honorGrowthTenths[(int)HonorAttribute.Stamina], Is.Zero);
        }

        [Test]
        public void SavedFractionAccumulatesAndAnOlderSaveDefaultsToZero()
        {
            using var session = DistrictProgressionTests.Make();
            Place(session, FurnitureCatalog.HonorExpoFrame);
            session.Player.Intelligence = 10;
            Grow(session);
            var save = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(session.CreateSave()));
            using var restored = GameSession.Load(session.City, save);
            Grow(restored);
            Assert.That(restored.Player.Intelligence, Is.EqualTo(11));
            Assert.That(restored.CreateSave().honorGrowthTenths[(int)HonorAttribute.Intelligence], Is.EqualTo(2));

            save.honorGrowthTenths = null;
            using var legacy = GameSession.Load(session.City, save);
            Grow(legacy);
            Assert.That(legacy.Player.Intelligence, Is.EqualTo(10));
        }

        [Test]
        public void MainResidenceGrowsWhileAwayAndSecondaryResidenceFurnitureDoesNotCount()
        {
            using var session = DistrictProgressionTests.Make();
            typeof(GameSession).GetProperty(nameof(GameSession.CurrentPlace)).SetValue(session, session.City.GetPlace("life_bar"));
            var store = typeof(GameSession).GetMethod("FreightStorageAt", PrivateInstance).Invoke(session, new object[] { "other-home" });
            store.GetType().GetField("Layout").SetValue(store, new List<PlacedFurniture>
            {
                new PlacedFurniture { Id = FurnitureCatalog.HonorExpoCabinet }
            });
            Place(session, FurnitureCatalog.HonorRaceCup);
            session.Player.Intelligence = 10;
            session.Player.Stamina = 50;
            Grow(session);
            Assert.That(session.Player.Intelligence, Is.EqualTo(10));
            Assert.That(session.Player.Stamina, Is.EqualTo(51));
        }
    }
}
