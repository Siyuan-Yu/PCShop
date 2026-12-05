using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using UnityEngine;

namespace PCShopSell.Tests
{
    public sealed class BarRoomTests
    {
        private const string BarId = "life_bar";
        private static readonly string[] Guests = { "ake", "life_creator", "life_singer", "life_ming", "life_chef" };

        private static GameSession Prepare(bool owned = false)
        {
            var seed = DistrictProgressionTests.Make();
            seed.Clock.Restore(seed.Clock.Today, 21 * 60);
            GameSession session = seed;
            if (owned)
            {
                var save = seed.CreateSave();
                save.shopState = 1;
                save.leasePlace = BarId;
                save.leaseRentCents = 100;
                save.leaseDepositCents = 200;
                session = GameSession.Load(seed.City, save);
                seed.Dispose();
            }
            session.EventsEnabled = false;
            var bar = session.City.GetPlace(BarId);
            typeof(GameSession).GetProperty(nameof(GameSession.CurrentPlace)).SetValue(session, bar);
            session.ArriveAtNode(bar.NodeId);
            typeof(GameSession).GetProperty(nameof(GameSession.CurrentPlace)).SetValue(session, bar);
            var bartender = session.CityPersonState("life_bartender");
            bartender.Route = null;
            bartender.ActivityId = bartender.VisitId = null;
            bartender.WorkPlaceId = bartender.LocationPlaceId = BarId;
            bartender.Task = CityPersonTask.Working;
            return session;
        }

        private static void Arrive(GameSession session, string id, int stay)
        {
            var person = session.CityPersonState(id);
            Assert.NotNull(person, id);
            person.ActivityId = person.VisitId = null;
            person.Route = null;
            person.LocationPlaceId = person.LeisureTargetId = BarId;
            person.LeisureNextMove = session.Clock.Now.TotalMinutes + stay;
            person.Task = CityPersonTask.Leisure;
        }

        [Test]
        public void BarSeatsOnlyResidentsAndKeepsOccupiedSeatsWhenQueueMoves()
        {
            using var s = Prepare();
            foreach (string id in Guests) Arrive(s, id, 60);
            var bar = s.CurrentPlace;
            var seats = s.BarPatrons(bar).ToDictionary(p => p.PersonId, p => p.Seat);
            Assert.That(seats.Count, Is.EqualTo(4));
            Assert.That(seats.Values, Is.EquivalentTo(new[] { 1, 2, 3, 4 }));
            Assert.False(seats.ContainsKey("life_bartender"));
            string departed = seats.Keys.First();
            s.CityPersonState(departed).LeisureNextMove = s.Clock.Now.TotalMinutes + 1;
            s.Clock.Restore(s.Clock.Today, s.Clock.MinuteOfDay + 1);
            var next = s.BarPatrons(bar).ToDictionary(p => p.PersonId, p => p.Seat);
            Assert.False(next.ContainsKey(departed));
            Assert.That(next.Count, Is.EqualTo(4));
            foreach (var old in seats.Where(p => p.Key != departed)) Assert.That(next[old.Key], Is.EqualTo(old.Value));
        }

        [TestCase("life_bar")]
        [TestCase("life_bar_tier2")]
        [TestCase("life_bar_tier3")]
        [TestCase("life_bar_tier4")]
        public void EachBarOffersBeerAndNonAlcoholicDrinks(string venue)
        {
            var drinks = CityLifeCatalog.Activities.Where(d => d.VenueId == venue && !d.EventOnly && GameSession.IsBarDrinkService(d))
                .SelectMany(d => Enumerable.Range(0, d.ServiceCount).Select(d.Service)).ToArray();
            Assert.That(drinks.Where(d => d.Alcohol > 0).Select(d => d.BarDrink), Is.EqualTo(new[] { BarDrinkStyle.Beer }));
            Assert.That(drinks.Count(d => d.Alcohol == 0), Is.EqualTo(6));
            Assert.That(drinks.All(d => d.PriceYuan > 0), Is.True);
            Assert.That(CityLifeCatalog.Activity("bar").Service(0).BarDrink, Is.EqualTo(BarDrinkStyle.LemonSoda));
            Assert.That(CityLifeCatalog.Activity("bar").Service(1).BarDrink, Is.EqualTo(BarDrinkStyle.HotOolong));
            Assert.That(CityLifeCatalog.Activity("bar_drink_berry_soda").Service(0).Alcohol, Is.Zero);
        }

        [Test]
        public void TreatChargesOncePerNightAndRejectsAnAbsentPatronOrInsufficientCash()
        {
            using var s = Prepare();
            string id = Guests[0];
            var bar = s.CurrentPlace;
            Arrive(s, id, 60);
            var cash = s.Ledger.Balance;
            Assert.True(s.TreatBarPatron(bar, id, out var reply, out double gain));
            Assert.That(reply, Is.Not.Empty);
            Assert.Positive(gain);
            Assert.True(s.HasGreeted(id));
            Assert.That(s.Ledger.Balance, Is.EqualTo(cash - GameSession.BarTreatPrice));
            Assert.That(s.BarTreatBlocker(bar, id), Is.EqualTo("今晚已请过"));
            var save = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave()));
            using var restored = GameSession.Load(s.City, save);
            typeof(GameSession).GetProperty(nameof(GameSession.CurrentPlace)).SetValue(restored, bar);
            restored.Clock.Restore(s.Clock.Today.AddDays(1), 60);
            Arrive(restored, id, 60);
            Assert.That(restored.BarTreatBlocker(bar, id), Is.EqualTo("今晚已请过"));
            s.CityPersonState(id).LocationPlaceId = null;
            Assert.That(s.BarTreatBlocker(bar, id), Is.EqualTo("对方已离开"));
            s.Clock.Restore(s.Clock.Today.AddDays(1), 21 * 60);
            Arrive(s, id, 60);
            s.Ledger.ForceDebit(s.Clock.Today, "测试", s.Ledger.Balance);
            Assert.That(s.BarTreatBlocker(bar, id), Is.EqualTo("现金不足"));
        }

        [Test]
        public void AlcoholAppliesOnCompletionAndExpiresWithoutBlockingTaxi()
        {
            using var s = Prepare();
            var drink = CityLifeCatalog.Activity("bar_drink_beer");
            Assert.True(s.OrderBarDrink(drink, 0), s.BarOrderBlocker(drink, 0));
            for (int i = 0; i < 15 && !GameSession.IsBarWalkIn(s.RunningCityActivity); i++) s.AdvanceClock(1);
            Assert.That(s.RunningCityActivity, Is.Not.Null);
            Assert.False(s.BarBuzzed);
            Assert.True(s.FinishBarDrink());
            Assert.True(s.BarBuzzed);
            Assert.False(s.SetVehicle(VehicleKind.EBike));
            Assert.False(s.SetVehicle(VehicleKind.Tricycle));
            Assert.False(s.SetVehicle(VehicleKind.Car));
            Assert.True(s.SetVehicle(VehicleKind.Walk));
            Assert.True(s.SetVehicle(VehicleKind.Taxi));
            var save = s.CreateSave();
            using var restored = GameSession.Load(s.City, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save)));
            Assert.True(restored.BarBuzzed);
            var expiry = restored.Clock.Now.AddMinutes(180);
            restored.Clock.Restore(expiry.Date, expiry.MinuteOfDay);
            Assert.False(restored.BarBuzzed);
            save.barBuzzUntil = 0;
            save.barTreats = null;
            using var legacy = GameSession.Load(s.City, save);
            Assert.False(legacy.BarBuzzed);
        }

        [Test]
        public void OwnedBarUsesTheSameSeatsAndBooksResidentPurchasesOnce()
        {
            using var s = Prepare(owned: true);
            var bar = s.CurrentPlace;
            Assert.True(s.ConfigureVenue(bar.Id, true, 1080, 120, 4500));
            Assert.That(s.VenuePlayerPrice(CityLifeCatalog.Activity("bar_drink_beer"), 0), Is.EqualTo(Money.Zero));
            var state = s.VenueOperation(bar.Id);
            Assert.Zero(state.TotalRevenueCents);
            foreach (string id in Guests.Take(3)) Arrive(s, id, 60);
            void TickRevenue() => typeof(GameSession).GetMethod("TickVenueBusinesses", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(s, new object[] { s.Clock.Now.TotalMinutes });
            TickRevenue();
            int patrons = s.BarPatrons(bar).Count;
            Assert.Positive(patrons);
            Assert.That(state.Customers, Is.EqualTo(patrons));
            Assert.That(state.TotalRevenueCents, Is.EqualTo(patrons * state.PriceCents));
            Assert.That(state.CustomersHere, Is.Empty);
            string idToTreat = s.BarPatrons(bar)[0].PersonId;
            Assert.True(s.TreatBarPatron(bar, idToTreat, out _, out _));
            TickRevenue();
            Assert.That(state.TotalRevenueCents, Is.EqualTo(s.BarPatrons(bar).Count * state.PriceCents));
        }
    }
}
