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

        private static CoasterMatch PlayTable(GameSession session, string id)
        {
            var match = session.StartCoasters(id);
            Assert.NotNull(match);
            for (int i = 0; i < 2000 && !match.Done; ++i)
            {
                if (match.Aiming)
                    match.Aim(System.Math.Atan2(match.TargetY - CoasterMatch.StartY, match.TargetX - CoasterMatch.StartX));
                match.Step(.02, match.Aiming && match.Power < .62);
            }
            Assert.True(match.Done);
            Assert.AreEqual(3, match.Round);
            return match;
        }

        [Test]
        public void CoastersRequireARealGuestAndOnlyGrantOneIntroductionPerNight()
        {
            using var s = Prepare();
            string id = Guests[0];
            Arrive(s, id, 60);
            var cash = s.Ledger.Balance;
            Assert.IsNull(s.StartCoasters("life_bartender"));
            Assert.IsNull(s.FinishCoasters(s.StartCoasters(id)));
            Assert.False(s.PlayedCoasters(id));
            var result = PlayTable(s, id);
            Assert.IsNotEmpty(s.FinishCoasters(result));
            Assert.IsNull(s.FinishCoasters(result));
            Assert.IsTrue(s.IsMet(id));
            Assert.AreEqual(cash, s.Ledger.Balance);
            Assert.IsFalse(s.PersonBarBuzzed(id));
            var after = s.Relation(id);
            StringAssert.Contains("推杯垫", s.SharedMemory(id));
            var rematch = PlayTable(s, id);
            Assert.AreNotEqual(result.TargetX, rematch.TargetX);
            Assert.IsNotEmpty(s.FinishCoasters(rematch));
            Assert.AreEqual(after, s.Relation(id));
            using var restored = GameSession.Load(s.City, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave())));
            Assert.AreEqual(s.SharedMemory(id), restored.SharedMemory(id));
            Assert.True(restored.PlayedCoasters(id));
            restored.Clock.Restore(s.Clock.Today.AddDays(1), 21 * 60);
            Assert.False(restored.PlayedCoasters(id));
        }

        [Test]
        public void CanAdjustAimWithoutLosingCoasterPower()
        {
            using var s = Prepare();
            Arrive(s, Guests[0], 60);
            var match = s.StartCoasters(Guests[0]);
            for (int i = 0; i < 300 && !match.Aiming; i++) match.Step(.02, false);
            match.Step(.04, true);
            double power = match.Power;
            match.Aim(.1);
            Assert.AreEqual(.1, match.Angle);
            Assert.AreEqual(power, match.Power);
            Assert.True(match.Charging);
            match.CancelCharge();
            Assert.True(match.Aiming);
            Assert.AreEqual(0, match.Power);
        }

        [Test]
        public void SharedGameAloneDoesNotUnlockDetailsButABuzzedGuestWillTalk()
        {
            using var s = Prepare();
            string id = Guests[0];
            Arrive(s, id, 60);
            s.FinishCoasters(PlayTable(s, id));
            Assert.Less(s.Relation(id), NpcTalk.InsiderRelation);
            Assert.False(s.PersonBarBuzzed(id));
            s.ExchangeMarketTalk(id);
            s.ExchangeMarketTalk(id, remote: true);
            Assert.False(s.CreateSave().marketTalkNotes.Any(note => note.PersonId == id));
            Assert.True(s.TreatBarPatron(s.CurrentPlace, id, out _, out _));
            Assert.True(s.PersonBarBuzzed(id));
            Assert.Less(s.Relation(id), NpcTalk.InsiderRelation);
            s.ExchangeMarketTalk(id);
            Assert.True(s.CreateSave().marketTalkNotes.Any(note => note.PersonId == id));
        }

        [Test]
        public void SameMarketQuestionUnlocksAtThirtyForAnOrdinarySoberResident()
        {
            using var s = Prepare();
            const string id = "life_chef";
            Arrive(s, id, 60);
            s.Meet(id, 29);
            Assert.False(s.PersonBarBuzzed(id));
            s.ExchangeMarketTalk(id);
            Assert.False(s.CreateSave().marketTalkNotes.Any(note => note.PersonId == id));
            s.AddRelation(id, 1);
            string reply = s.ExchangeMarketTalk(id, remote: true);
            Assert.IsNotEmpty(reply);
            Assert.True(s.CreateSave().marketTalkNotes.Any(note => note.PersonId == id));
            Assert.AreEqual(reply, s.ExchangeMarketTalk(id));
            s.AddRelation(id, -1);
            Assert.AreNotEqual(reply, s.ExchangeMarketTalk(id), "缓存不能绕过交情判断");
        }

        [Test]
        public void FamiliarDealerSharesWeeklyTipWithinDailyMarketTalk()
        {
            using var s = Prepare();
            const string id = Npcs.Li;
            s.Meet(id, 30);
            Assert.False(s.PersonBarBuzzed(id));
            int before = s.Tips.Count;
            string reply = s.ExchangeMarketTalk(id, remote: true);
            Assert.IsNotEmpty(reply);
            Assert.AreEqual(before + 1, s.Tips.Count);
            Assert.IsNotEmpty(s.HeardPartPrice(s.Tips.Last().Category));
            Assert.AreEqual(reply, s.ExchangeMarketTalk(id, remote: true));
            using var restored = GameSession.Load(s.City, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave())));
            Assert.AreEqual(reply, restored.ExchangeMarketTalk(id, remote: true));
            restored.Clock.Restore(s.Clock.Today.AddDays(1), 21 * 60);
            restored.ExchangeMarketTalk(id, remote: true);
            Assert.True(restored.CreateSave().marketTalkNotes.Any(note => note.PersonId == id));
            Assert.AreEqual(before + 1, restored.Tips.Count);
            restored.Clock.Restore(s.Clock.Today.AddDays(7), 21 * 60);
            restored.ExchangeMarketTalk(id, remote: true);
            Assert.AreEqual(before + 2, restored.Tips.Count);
        }

        [Test]
        public void InvitedCompanionCanBeTreatedAndAskedAtTheSameBarTable()
        {
            using var s = Prepare();
            string id = Guests[0];
            Arrive(s, id, 90);
            s.Meet(id, 5);
            Assert.True(s.StartQuickOuting("bar", id));
            Assert.NotNull(s.RunningCityActivity);
            Assert.True(s.CanPlayCoasters(id));
            Assert.False(s.WillDiscussPrices(id), "柠檬气泡不含酒精");
            var before = s.Ledger.Balance;
            Assert.True(s.TreatBarPatron(s.CurrentPlace, id, out _, out _));
            Assert.True(s.WillDiscussPrices(id));
            Assert.IsNotEmpty(s.ExchangeMarketTalk(id));
            Assert.False(s.TreatBarPatron(s.CurrentPlace, id, out _, out _));
            Assert.AreEqual(before - GameSession.BarTreatPrice, s.Ledger.Balance);
        }

        [Test]
        public void RecordedPriceRumorsKeepTheirDirectionUntilTheyExpire()
        {
            using var s = Prepare();
            int day = s.Clock.Today.TotalDays;
            var data = s.CreateSave();
            data.marketTalkNotes = new[]
            {
                new MarketTalkNote { PersonId = Guests[0], Day = day, QuoteId = "stock:test", Prediction = -1, Text = "传闻" },
                new MarketTalkNote { PersonId = Guests[1], Day = day, QuoteId = "model:test", Prediction = 1, Text = "传闻" },
                new MarketTalkNote { PersonId = Guests[2], Day = day, QuoteId = "model:test", Prediction = -1, Text = "传闻" }
            };
            using var first = GameSession.Load(s.City, data);
            Assert.IsNull(first.HeardStockPrice("other"));
            first.Clock.Restore(s.Clock.Today.AddDays(1), 600);
            using var second = GameSession.Load(s.City, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(first.CreateSave())));
            StringAssert.Contains("昨天说可能会跌", second.HeardStockPrice("test"));
            StringAssert.Contains("有涨有跌", second.HeardModelPrice("test"));
            second.Clock.Restore(s.Clock.Today.AddDays(4), 600);
            Assert.IsNull(second.HeardStockPrice("test"));
            Assert.IsEmpty(second.CreateSave().marketTalkNotes);
        }

        [Test]
        public void PassingOnAQuickInvitationDoesNotCreateAnAppointmentOrLoseFamiliarity()
        {
            using var s = Prepare();
            var data = s.CreateSave();
            string id = Guests[0];
            data.townFriends = new[] { new TownFriend { Person = id, Unread = true, Until = s.Clock.Now.TotalMinutes + 90,
                InvitationGame = "bar", InvitationText = "推杯垫？" } };
            using var loaded = GameSession.Load(s.City, data);
            loaded.SetInvitationMode(InvitationMode.More);
            Assert.AreEqual("bar", loaded.InvitedGame(id));
            int before = loaded.Relation(id);
            int count = loaded.CityActivities.Count;
            loaded.PassOnFriendInvitation(id);
            Assert.IsNull(loaded.FriendInvitation(id));
            Assert.IsNull(loaded.LatestFriendMessage);
            Assert.AreEqual(before, loaded.Relation(id));
            Assert.AreEqual(count, loaded.CityActivities.Count);
        }

        [Test]
        public void InviterCanChangeCasualRouteButNotAnAssignedJourney()
        {
            using var s = Prepare();
            const string id = "res_grandpa";
            var data = s.CreateSave();
            data.townFriends = new[] { new TownFriend { Person = id, Until = s.Clock.Now.TotalMinutes + 120,
                InvitationGame = "fishing", InvitationText = "去青湾？" } };
            using var loaded = GameSession.Load(s.City, data);
            loaded.SetInvitationMode(InvitationMode.More);
            loaded.Meet(id, 15);
            var p = loaded.CityPersonState(id);
            p.LocationPlaceId = p.ActivityId = p.VisitId = null;
            p.Task = CityPersonTask.Travelling;
            p.LeisureTargetId = BarId;
            p.Route = new CityRoute { TargetPlaceId = BarId, IntentId = "npc:" + id + ":1:" + BarId,
                ArriveMinute = loaded.Clock.Now.TotalMinutes + 38 };
            Assert.IsNull(loaded.FriendBusy(id));
            Assert.AreEqual(BarId, p.Route.TargetPlaceId, "查看状态不改目的地");
            p.VisitId = "shopping";
            Assert.IsNotNull(loaded.FriendBusy(id));
            p.VisitId = null;
            p.Route.IntentId = "assigned";
            StringAssert.Contains("38 分钟", loaded.FriendBusy(id));
            p.Route.IntentId = "npc:" + id + ":1:" + BarId;
            loaded.PassOnFriendInvitation(id);
            Assert.IsNotNull(loaded.FriendBusy(id));
        }

        [Test]
        public void OutingCabRequiresAnExplicitUnchangedQuoteAndRestoresWalking()
        {
            using var s = Prepare();
            string id = "res_grandpa";
            s.Meet(id, 15);
            Arrive(s, id, 180);
            var door = s.StandOf(s.City.GetPlace(BarId));
            var guest = s.CityPersonState(id);
            guest.X = door.X;
            guest.Y = door.Y;
            var start = s.City.PlayerShop();
            typeof(GameSession).GetProperty(nameof(GameSession.CurrentPlace)).SetValue(s, null);
            s.ArriveAtNode(start.NodeId);
            typeof(GameSession).GetProperty(nameof(GameSession.CurrentPlace)).SetValue(s, start);
            Assert.True(s.SetVehicle(VehicleKind.Walk));
            var cash = s.Ledger.Balance;
            var offer = s.QuickOutings(id).Single(q => q.Game.Id == "bar");
            Assert.IsNull(offer.Blocker);
            Assert.True(offer.OfferTaxi && offer.Fare.IsPositive);
            Assert.AreEqual(VehicleKind.Walk, s.Vehicle);
            Assert.False(s.StartQuickOuting("bar", id));
            var fare = offer.Fare;
            offer.Fare = Money.Zero;
            Assert.False(s.ConfirmQuickOuting(offer, id));
            Assert.AreEqual(cash, s.Ledger.Balance);
            Assert.False(s.CityActivities.Any(a => a.Active));
            var current = s.QuickOutings(id).Single(q => q.Game.Id == "bar");
            Assert.True(s.ConfirmQuickOuting(current, id));
            Assert.AreEqual(cash - fare, s.Ledger.Balance);
            Assert.AreEqual(VehicleKind.Taxi, s.Vehicle);
            s.StopTrip();
            Assert.AreEqual(VehicleKind.Walk, s.Vehicle);
        }

        [Test]
        public void QuickPlansNeverChargeOrBookUntilThePlayerChooses()
        {
            using var s = Prepare();
            var id = Guests[0];
            Arrive(s, id, 60);
            var balance = s.Ledger.Balance;
            int before = s.CityActivities.Count;
            var plans = s.QuickOutings(id).ToArray();
            Assert.True(plans.Any(p => p.Game.Id == "bar"));
            Assert.AreEqual(before, s.CityActivities.Count);
            Assert.AreEqual(balance, s.Ledger.Balance);
            Assert.False(s.StartQuickOuting("bar", id, id));
            s.CityPersonState(id).Task = CityPersonTask.Working;
            Assert.False(s.StartQuickOuting("bar", id));
            Assert.AreEqual(before, s.CityActivities.Count);
            Assert.AreEqual(balance, s.Ledger.Balance);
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
