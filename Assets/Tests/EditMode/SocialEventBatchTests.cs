using System;
using System.Linq;
using NUnit.Framework;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Game;
using PCShopSell.Game.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Tests
{
    public sealed class SocialEventBatchTests
    {
        private static GameSession Make()
        {
            using var fixture = DistrictProgressionTests.Make();
            using var first = new GameSession(fixture.City, 17, Money.FromYuan(10000000), GameTimestamp.From(new GameDate(42), 600), true, false, false);
            At(first, GameSession.StarterRaceGarageId);
            Assert.IsTrue(first.UnlockRacingAtGarage());
            At(first, first.Home.Id);
            var data = first.CreateSave(); data.districtProgress = new DistrictProgress { UnlockedTier = 3 };
            return GameSession.Load(first.City, data);
        }
        private static GameSession Reload(GameSession s) => GameSession.Load(s.City, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave())));
        private static void At(GameSession s, string place)
        {
            s.StopTrip();
            typeof(GameSession).GetProperty("CurrentPlace").SetValue(s, s.City.GetPlace(place));
            typeof(GameSession).GetProperty("PlayerNodeId").SetValue(s, s.City.GetPlace(place).NodeId);
        }
        private static void Attend(GameSession s, CityActivity activity)
        {
            CityTestPeople.ApproachAppointment(s,activity);
            At(s, activity.VenueId); s.Player.Health = 100; s.Player.Hunger = 100; s.Player.Energy = 100;
            Assert.IsTrue(s.PrepareVenueCompanions(s.CurrentPlace));
            CityTestPeople.WaitForVenueStaff(s,activity);
            if(activity.State==CityActivityPhase.Gathering && !GameSession.IsAutomaticMeal(activity))
                Assert.True(s.StartVenueAppointment(activity.Id),s.VenueAppointmentStartBlocker(activity));
            s.AdvanceClock(1);
            Assert.AreEqual(CityActivityPhase.Running, activity.State, activity.EndReason);
        }
        private static CityActivity Accept(GameSession s, string eventId, int choice = 0)
        {
            s.RaiseEvent(eventId); Assert.NotNull(s.PendingEvent, eventId);
            string body = s.PendingEvent.Body;
            Assert.IsTrue(s.ResolveEvent(choice), body);
            return s.CityActivities.Last(a => a.Active);
        }

        private static void MissAppointment(GameSession session, CityActivity activity)
        {
            At(session, session.Home.Id);
            CityTestPeople.ApproachAppointment(session, activity);
            CompanyWellbeingRegressionTests.Advance(session, GameSession.CityArrivalWindowMinutes + 1);
            Assert.AreEqual(CityActivityPhase.NoShow, activity.State, activity.EndReason);
        }

        [TestCase("act_ktv_singer", 0)]
        [TestCase("act_dinner_linhe", 1000)]
        [TestCase("act_oldmarket_guwen", 0)]
        [TestCase("act_expo_curator", 0)]
        public void ConfirmedAppointmentStartsFromPausedReceptionAndChargesOnlyOnce(string eventId, int fare)
        {
            using var s = Make();
            var appointment = Accept(s, eventId);
            Assert.That(s.StartVenueAppointment(appointment.Id), Is.False);
            s.Clock.Restore(new GameTimestamp(appointment.ScheduledStart).Date, (int)(appointment.ScheduledStart % 1440));
            At(s, appointment.VenueId);
            s.Time.SetPaused(true);
            var cash = s.Ledger.Balance;
            var root = new GameObject("ReservedVenueReceptionTest");
            root.SetActive(false);
            var controller = root.AddComponent<GameController>();
            typeof(GameController).GetProperty("Session").SetValue(controller, s);
            typeof(GameController).GetProperty("City").SetValue(controller, s.City);
            var previous = UnityEngine.EventSystems.EventSystem.current;
            var ui = new GameUi(controller);
            try
            {
                ui.OnEnteredPlace(s.CurrentPlace);
                var button = ui.Canvases.SelectMany(canvas => canvas.GetComponentsInChildren<Button>())
                    .Single(item => item.name == "StartVenueAppointment");
                Assert.That(button.interactable, Is.True);
                Assert.That(button.GetComponentInChildren<Text>().text, Does.Contain(fare == 0 ? "免费" : Money.FromYuan(fare).ToString()));
                Assert.That(s.Time.IsHeld, Is.True);
                Assert.That(appointment.State, Is.EqualTo(CityActivityPhase.Gathering));
                Assert.That(s.Ledger.Balance, Is.EqualTo(cash));

                var start = s.Clock.Now;
                button.onClick.Invoke();
                Assert.That(s.RunningCityActivity, Is.SameAs(appointment));
                Assert.That(s.Clock.Now, Is.EqualTo(start));
                Assert.That(s.Time.IsRunning, Is.True);
                Assert.That(ui.AnyModalOpen, Is.False);
                Assert.That(s.Ledger.Balance, Is.EqualTo(cash - Money.FromYuan(fare)));
                Assert.That(s.StartVenueAppointment(appointment.Id), Is.False);
                Assert.That(s.Ledger.Balance, Is.EqualTo(cash - Money.FromYuan(fare)));
            }
            finally
            {
                ui.CloseAllWindows();
                foreach (var canvas in ui.Canvases) UnityEngine.Object.DestroyImmediate(canvas.gameObject);
                UnityEngine.Object.DestroyImmediate(root);
                if (previous == null && UnityEngine.EventSystems.EventSystem.current != null)
                    UnityEngine.Object.DestroyImmediate(UnityEngine.EventSystems.EventSystem.current.gameObject);
            }
        }

        [Test]
        public void EveryOrdinaryActivityGetsTwiceTheConsumptionChoicesWithHigherTiers()
        {
            // The independent market visit is free companionship; purchases happen at real stalls.
            // It was added after the paid venue expansion and has no bundled premium consumption.
            foreach (var basic in CityLifeCatalog.Activities.Where(d => !d.EventOnly && d.LogicalId == null && d.Id != "oldmarket_visit"))
            {
                var menu = CityLifeCatalog.Activities.Where(d => !d.EventOnly &&
                    (d.Id == basic.Id || d.LogicalId == basic.Id && !GameSession.IsBarDrinkService(d))).ToArray();
                Assert.AreEqual(basic.ServiceCount * 2, menu.Sum(d => d.ServiceCount), basic.Id);
                Assert.IsTrue(menu.Any(d => d.Minutes > basic.Minutes), basic.Id);
                Assert.IsTrue(menu.Any(d => d.PriceYuan > basic.PriceYuan), basic.Id);
            }
            Assert.AreEqual(4, CityLifeCatalog.Activities.Where(d => !d.EventOnly && d.VenueId == "life_ktv").Sum(d => d.ServiceCount));
            var barMenu = CityLifeCatalog.Activities.Where(d => !d.EventOnly && d.VenueId == "life_bar").ToArray();
            Assert.AreEqual(8, barMenu.Sum(d => d.ServiceCount));
            Assert.AreEqual(6, barMenu.Where(GameSession.IsBarDrinkService).Sum(d => d.ServiceCount));
            Assert.AreEqual(8, CityLifeCatalog.Activities.Where(d => !d.EventOnly && d.VenueId == "life_restaurant").Sum(d => d.ServiceCount));
            Assert.AreEqual(0, CityLifeCatalog.Activity("oldmarket_visit").PriceYuan);
            Assert.AreEqual(100, CityLifeCatalog.Activity("dinner").ServicePriceYuan(0));
            Assert.AreEqual("聊近况", CityLifeCatalog.Activity("dinner").Choices[2], "Do not reinterpret saved social choices");
        }

        [Test]
        public void PremiumKtvUsesItsRealPriceDurationAndSavedServiceWithoutChangingActivityKind()
        {
            using var s = Make(); s.Clock.Restore(new GameDate(42), 900); At(s, "life_ktv"); var balance = s.Ledger.Balance;
            Assert.IsTrue(s.SelectVenueService("ktv_premium1", 0), s.VenueServiceBlocker("ktv_premium1", 0));
            var a = s.CityActivities.Single(x => x.Active);
            Assert.AreEqual("ktv", a.DefinitionId); Assert.AreEqual("ktv_premium1", a.ServiceDefinitionId);
            Assert.AreEqual(120, a.Duration); Assert.AreEqual(balance - Money.FromYuan(1800), s.Ledger.Balance);
            Assert.IsTrue(s.SelectKaraokeSong(a.Id, 1, 2));
            using var loaded = Reload(s); var saved = loaded.CityActivities.Single(x => x.Active);
            Assert.AreEqual("ktv_premium1", loaded.CityActivityService(saved).Id);
            Assert.AreEqual(1, saved.KaraokeSongIndex);
            Assert.AreEqual(2, saved.KaraokeDifficulty);
            double charmBefore = loaded.Player.Charm;
            loaded.AdvanceClock(10);
            Assert.AreEqual(saved.ActualStart, loaded.Clock.Now.TotalMinutes);
            Assert.IsFalse(loaded.AdvanceKaraokePlayback(saved.Id, .5));
            Assert.AreEqual(saved.ActualStart + 60, loaded.Clock.Now.TotalMinutes);
            Assert.IsFalse(loaded.AdvanceKaraokePlayback(saved.Id, .5));
            Assert.AreEqual(saved.ActualStart + 60, loaded.Clock.Now.TotalMinutes);
            Assert.IsTrue(loaded.AdvanceKaraokePlayback(saved.Id, 1, sang: true));
            Assert.AreEqual(saved.ActualStart + 120, loaded.Clock.Now.TotalMinutes);
            Assert.AreEqual(Math.Min(100, charmBefore + 7), loaded.Player.Charm);
            Assert.AreEqual(CityActivityPhase.Completed, saved.State);
            Assert.AreEqual(balance - Money.FromYuan(1800), loaded.Ledger.Balance);
        }

        [TestCase(false, 900)]
        [TestCase(true, 1800)]
        public void PremiumRoomIsChargedOnceAndCanBeSplitOrTreated(bool treat, int cost)
        {
            using var s = Make();
            long start = s.SuggestCityActivityStart("ktv_premium1", "life_ning");
            var a = s.ScheduleCityActivity("ktv_premium1", new[] { "life_ning" }, start);
            Assert.NotNull(a); a.ServiceConfirmed = true; a.ServiceChoice = 0; a.PlayerTreat = treat;
            Assert.AreEqual(Money.FromYuan(cost), s.CityActivityEntryPrice(s.CityActivityService(a), 0, a));
            var balance = s.Ledger.Balance; Attend(s, a);
            Assert.AreEqual(balance - Money.FromYuan(cost), s.Ledger.Balance);
            Assert.IsTrue(s.AdvanceKaraokePlayback(a.Id, 1));
            Assert.AreEqual(balance - Money.FromYuan(cost), s.Ledger.Balance);
        }

        [Test]
        public void KaraokeVenuesAreOpenAllDayAndAcceptAnAppointmentAcrossMidnight()
        {
            using var s = Make();
            var venues = s.City.Places.Where(p => p.Business == "venue_ktv").ToArray();
            Assert.That(venues, Has.Length.EqualTo(4));
            foreach (var venue in venues)
            {
                Assert.That(s.OpeningHoursText(venue), Is.EqualTo("24小时"), venue.Name);
                foreach (int minute in new[] { 0, 180, 645, 1439 })
                {
                    s.Clock.Restore(new GameDate(26), minute);
                    Assert.That(s.IsPlaceOpen(venue), Is.True, $"{venue.Name} at {minute}");
                }
            }
            At(s, "life_ktv");
            s.Clock.Restore(new GameDate(26), 23 * 60);
            long nearMidnight = GameTimestamp.From(s.Clock.Today, 23 * 60 + 45).TotalMinutes;
            Assert.That(s.CityActivityBlocker("ktv", Array.Empty<string>(), nearMidnight), Is.Null);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void WenYinCanBookAndFinishKaraokeInTheMorningBeforeHerShift(bool singerNearby)
        {
            using var s = Make();
            const string singer = "life_singer";
            s.Meet(singer, 21);
            At(s, "player_shop");
            s.Clock.Restore(new GameDate(26), 9 * 60 + 34);
            Assert.That(s.SetVehicle(VehicleKind.Taxi), Is.True);
            if (singerNearby)
            {
                var venue = s.City.GetPlace("life_ktv");
                var singerState = s.CityPersonState(singer);
                var position = s.StandOf(venue);
                singerState.Route = null;
                singerState.LocationPlaceId = venue.Id;
                singerState.X = position.X;
                singerState.Y = position.Y;
                long midMorning = GameTimestamp.From(s.Clock.Today, 10 * 60 + 45).TotalMinutes;
                Assert.That(s.CityActivityInvitationBlocker("ktv", singer, midMorning, false), Is.Null);
            }
            long workingTime = GameTimestamp.From(s.Clock.Today, 16 * 60).TotalMinutes;
            Assert.That(s.CityActivityInvitationBlocker("ktv", singer, workingTime, false), Does.Contain("还在工作"));
            long start = s.SuggestCityActivityStart("ktv", singer);
            var time = new GameTimestamp(start);
            if (singerNearby) Assert.That(time.Date, Is.EqualTo(s.Clock.Today));
            Assert.That(time.MinuteOfDay + CityLifeCatalog.Activity("ktv").Minutes, Is.LessThanOrEqualTo(14 * 60));
            Assert.That(s.CityActivityInvitationBlocker("ktv", singer, start, false), Is.Null);
            var invitation = s.ScheduleCityActivityInvitation("ktv", singer, start, false);
            Assert.That(invitation, Is.Not.Null);

            At(s, "life_ktv");
            s.Clock.Restore(time.Date, time.MinuteOfDay);
            s.Player.Health = s.Player.Hunger = s.Player.Energy = 100;
            Assert.That(s.PrepareVenueCompanions(s.CurrentPlace), Is.True);
            Assert.That(s.SelectVenueService("ktv", 0), Is.True);
            Assert.That(s.RunningCityActivity, Is.SameAs(invitation));
            Assert.That(s.AdvanceKaraokePlayback(invitation.Id, 1), Is.True);
            Assert.That(invitation.State, Is.EqualTo(CityActivityPhase.Completed));
        }

        [Test]
        public void SingerInvitationRegistersContactOnArrivalAndAwardsSevenAfterSinging()
        {
            using var s = Make();
            var a = Accept(s, "act_ktv_singer");
            const string singer = "life_singer";
            int before = s.Relation(singer);
            Attend(s, a);
            Assert.That(s.IsMet(singer), Is.True);
            Assert.That(s.Relation(singer), Is.EqualTo(before));

            Assert.That(s.AdvanceKaraokePlayback(a.Id, 1), Is.True);
            Assert.That(a.State, Is.EqualTo(CityActivityPhase.Completed));
            Assert.That(s.Relation(singer) - before, Is.EqualTo(7));
            Assert.That(a.Participants.Single().RelationAfter - before, Is.EqualTo(7));
        }

        [TestCase("ktv_premium1", 8)]
        [TestCase("ktv_premium2", 10)]
        public void PremiumKtvScalesTotalByServiceAndKeepsPriorInteractionsAfterReload(string service, int expected)
        {
            using var s = Make();
            const string guest = "life_ning";
            long start = s.SuggestCityActivityStart(service, guest);
            var a = s.ScheduleCityActivity(service, new[] { guest }, start);
            Assert.That(a, Is.Not.Null);
            a.ServiceConfirmed = true;
            a.ServiceChoice = 0;
            int before = s.Relation(guest);
            Attend(s, a);
            Assert.That(s.Relation(guest) - before, Is.EqualTo(1));

            using var loaded = Reload(s);
            var saved = loaded.RunningCityActivity;
            Assert.That(loaded.AdvanceKaraokePlayback(saved.Id, 1), Is.True);
            Assert.That(saved.State, Is.EqualTo(CityActivityPhase.Completed));
            Assert.That(loaded.Relation(guest) - before, Is.EqualTo(expected));
            Assert.That(saved.Participants.Single().RelationAfter - before, Is.EqualTo(expected));
        }

        [Test]
        public void LegacyInProgressInvitationAlreadyAboveTheLimitGrantsNoMoreRelation()
        {
            using var s = Make();
            var a = Accept(s, "act_ktv_singer");
            Attend(s, a);
            const string singer = "life_singer";
            s.AddRelation(singer, 14);
            int beforeReload = s.Relation(singer);
            a.Participants.Single().RelationGainTracked = false;

            using var loaded = Reload(s);
            var saved = loaded.RunningCityActivity;
            Assert.That(loaded.AdvanceKaraokePlayback(saved.Id, 1), Is.True);
            Assert.That(saved.State, Is.EqualTo(CityActivityPhase.Completed));
            Assert.That(loaded.Relation(singer), Is.EqualTo(beforeReload));
        }

        [TestCase("race_ning_study", "life_ning", 43, 0)]
        [TestCase("act_dinner_cook", "res_cook", 44, 0)]
        [TestCase("act_dinner_chef", "life_chef", 45, 0)]
        [TestCase("act_dinner_linhe", "resident_linhe", 46, 1000)]
        [TestCase("act_dinner_farm", "keeper_farm", 47, 0)]
        [TestCase("act_ktv_singer", "life_singer", 48, 0)]
        [TestCase("act_ktv_fuzhi", "resident_fuzhi", 49, -1500)]
        [TestCase("act_ktv_luoya", "resident_luoya", 50, 0)]
        public void InvitationsSettleAtTheirRealVenue(string eventId, string personId, int number, int netCost)
        {
            using var s = Make(); s.Meet(personId, 3);
            var balance = s.Ledger.Balance; var activity = Accept(s, eventId);
            Assert.AreEqual(balance, s.Ledger.Balance);
            if (number is 44 or 45 or 46 or 48 or 49) Assert.AreEqual(s.CityPersonState(personId).WorkPlaceId, activity.VenueId);
            if (number == 47) Assert.AreEqual(s.CityPersonState(personId).HomePlaceId, activity.VenueId);
            if (number == 43) Assert.IsEmpty(s.RaceInvitations);
            using var loaded = Reload(s); var a = loaded.CityActivities.Single(x => x.Id == activity.Id);
            Assert.AreEqual(a.VenueId, loaded.CityActivityService(a).VenueId);
            Attend(loaded, a); Assert.IsTrue(loaded.IsMet(personId));
            int relation = loaded.Relation(personId);
            if (number == 44)
            {
                Assert.IsFalse(loaded.CanFinishManualCityActivity(a.Id));
                Assert.IsFalse(loaded.TasteCooksDish(a.Id, 1));
                for (int dish = 0; dish < GameSession.CookTastingDishes.Count; dish++)
                {
                    var mood = loaded.Player.Mood;
                    var familiarity = loaded.Relation(personId);
                    Assert.IsNull(loaded.ReviewCooksDish(a.Id, dish, 0));
                    Assert.IsTrue(loaded.TasteCooksDish(a.Id, dish));
                    Assert.IsFalse(loaded.TasteCooksDish(a.Id, dish));
                    Assert.IsNotNull(loaded.ReviewCooksDish(a.Id, dish, dish == 1 ? 2 : 0));
                    if (dish == 1)
                    {
                        Assert.Less(loaded.Player.Mood, mood);
                        Assert.Less(loaded.Relation(personId), familiarity);
                    }
                    if (dish + 1 < GameSession.CookTastingDishes.Count)
                        Assert.IsTrue(loaded.ServeNextCooksDish(a.Id, dish));
                }
                Assert.IsTrue(loaded.FinishManualCityActivity(a.Id));
            }
            else if (GameSession.IsKaraokeActivity(a))
                Assert.IsTrue(loaded.AdvanceKaraokePlayback(a.Id, 1));
            else if (loaded.CanFinishManualCityActivity(a.Id))
                Assert.IsTrue(loaded.FinishManualCityActivity(a.Id));
            else loaded.AdvanceClock(a.Duration + 1);
            Assert.AreEqual(CityActivityPhase.Completed, a.State, a.EndReason);
            Assert.Greater(loaded.Relation(personId), relation);
            Assert.AreEqual(balance - Money.FromYuan(netCost), loaded.Ledger.Balance);
            if (number == 45) Assert.IsTrue(loaded.LearnedPersonStories(personId).Any(story => story.Contains("招牌炖菜")));
            if (number == 50) Assert.IsTrue(a.Participants.All(p => loaded.IsMet(p.PersonId)));
            loaded.RaiseEvent(eventId);
            Assert.NotNull(loaded.PendingEvent, "Already acquainted friends remain eligible for later invitations");
        }

        [Test]
        public void CelebrationUsesRealWinGuestsAndCosts3000ForTheWholeTable()
        {
            using var s = Make(); s.RaiseEvent("race_prize_dinner"); Assert.IsNull(s.PendingEvent);
            var data = s.CreateSave(); data.celebrationRaceKey = "race_0:600"; data.celebrationRacePeople = new[] { "racer_0", "racer_1" };
            using var loaded = GameSession.Load(s.City, data); var balance = loaded.Ledger.Balance;
            var a = Accept(loaded, "race_prize_dinner"); Assert.AreEqual(2, a.Participants.Length);
            Assert.AreEqual(balance, loaded.Ledger.Balance); Attend(loaded, a);
            Assert.AreEqual(balance - Money.FromYuan(3000), loaded.Ledger.Balance);
            loaded.AdvanceClock(91); loaded.RaiseEvent("race_prize_dinner"); Assert.IsNull(loaded.PendingEvent);
        }

        [Test]
        public void LinheTreatCosts2000AndDecliningNeverChangesRelations()
        {
            using var s = Make(); var balance = s.Ledger.Balance;
            var a = Accept(s, "act_dinner_linhe", 1); Attend(s, a);
            Assert.AreEqual(balance - Money.FromYuan(2000), s.Ledger.Balance);
            s.CancelCityActivity(a.Id); int relation = s.Relation("resident_linhe");
            s.RaiseEvent("act_dinner_linhe"); Assert.IsTrue(s.ResolveEvent(s.PendingEvent.Choices.Count - 1));
            Assert.AreEqual(relation, s.Relation("resident_linhe"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FamilyGiftIsARealItemAndMissingTheAppointmentDoesNotConsumeIt(bool miss)
        {
            using var s = Make(); var balance = s.Ledger.Balance;
            var a = Accept(s, "act_dinner_farm", 1);
            Assert.AreEqual(balance - Money.FromYuan(1000), s.Ledger.Balance);
            Assert.AreEqual(1, s.Backpack.GiftCount(Gifts.VisitHamper));
            using var loaded = Reload(s); var saved = loaded.CityActivities.Single(x => x.Id == a.Id);
            if (miss)
            {
                Assert.IsFalse(loaded.CancelCityActivity(saved.Id));
                MissAppointment(loaded, saved);
                Assert.AreEqual(1, loaded.Backpack.GiftCount(Gifts.VisitHamper));
            }
            else
            {
                Attend(loaded, saved);
                Assert.IsTrue(saved.EventGiftDelivered); Assert.AreEqual(0, loaded.Backpack.GiftCount(Gifts.VisitHamper));
                Assert.True(loaded.FinishManualCityActivity(saved.Id)); Assert.That(saved.SettlementSummary, Does.Contain("礼盒"));
                Assert.AreEqual(balance - Money.FromYuan(1000), loaded.Ledger.Balance);
            }
        }

        [TestCase(49, false)]
        [TestCase(100, true)]
        public void AudioInspectionRemainsSelectableBelowThresholdAndPaysOnlyOnceAtCompletion(int intelligence, bool findsProblem)
        {
            using var s = Make(); s.Player.Intelligence = intelligence;
            var a = Accept(s, "act_ktv_fuzhi"); var balance = s.Ledger.Balance;
            Attend(s, a);
            Assert.IsTrue(s.ChooseCityActivity(a.Id, 1)); Assert.IsTrue(s.ChooseCityActivity(a.Id, 2)); Assert.IsTrue(s.ChooseCityActivity(a.Id, 3));
            Assert.AreEqual(findsProblem, a.Choices.Contains("audio-finding"));
            Assert.AreEqual(balance, s.Ledger.Balance);
            using var loaded = Reload(s); var saved = loaded.CityActivities.Single(x => x.Id == a.Id);
            Assert.IsTrue(loaded.AdvanceKaraokePlayback(saved.Id, 1));
            Assert.AreEqual(balance + Money.FromYuan(1500), loaded.Ledger.Balance);
            Assert.IsFalse(loaded.AdvanceKaraokePlayback(saved.Id, 1));
            loaded.AdvanceClock(20); Assert.AreEqual(balance + Money.FromYuan(1500), loaded.Ledger.Balance);
            Assert.That(saved.SettlementSummary, Does.Contain("1,500"));
        }

        [Test]
        public void AudioHostServicesOnlyHisOwnOnSiteReservation()
        {
            using var s=Make();
            var appointment=Accept(s,"act_ktv_fuzhi");
            CityTestPeople.ApproachAppointment(s,appointment);
            At(s,appointment.VenueId);
            Assert.True(s.PrepareVenueCompanions(s.CurrentPlace));
            var host=s.CityPersonState("resident_fuzhi");
            foreach(var staff in s.CityPeople.Where(p=>p.WorkPlaceId==appointment.VenueId && p!=host))
            { staff.Task=CityPersonTask.Home;staff.LocationPlaceId=staff.HomePlaceId;staff.Route=null; }
            Assert.NotNull(s.NpcVenueStaffingBlocker(s.CurrentPlace),"预约主持人不应给普通散客算作在岗店员");
            Assert.IsNull(s.NpcVenueStaffingBlocker(s.CurrentPlace,appointment));
            string location=host.LocationPlaceId;
            host.LocationPlaceId=host.HomePlaceId;
            Assert.NotNull(s.NpcVenueStaffingBlocker(s.CurrentPlace,appointment),"离场后不能远程提供服务");
            host.LocationPlaceId=location;
            Assert.True(s.StartVenueAppointment(appointment.Id),s.VenueAppointmentStartBlocker(appointment));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void WetPracticeUsesRealReducedGripCosts1000AndKeepsOrdinaryRecordsSeparate(bool abandon)
        {
            using var s = Make(); At(s, "dealer"); Assert.IsTrue(s.BuyMotor("e_range")); var id = s.Garage.Single().Id;
            At(s, "garage_0"); Assert.IsTrue(s.AcquireGarage("garage_0")); Assert.IsTrue(s.ParkCommuteMotor(id, "garage_0"));
            s.RaiseEvent("race_track_visit_rain"); Assert.IsTrue(s.ResolveEvent(0));
            using var loaded = Reload(s); var b = loaded.EventRaceBookings.Single();
            loaded.Clock.Restore(new GameDate(b.Day), 600); At(loaded, "race_0"); var balance = loaded.Ledger.Balance;
            var motor = MotorCatalog.Performance(loaded.Garage.Single()); Assert.IsTrue(loaded.StartEventRace("wet", id));
            Assert.IsTrue(loaded.ActiveRace.WetSurface); Assert.AreEqual(motor.Grip * .6, loaded.ActiveRace.Model.Grip, .001);
            Assert.AreEqual(motor.Braking * .8, loaded.ActiveRace.Model.Braking, .001);
            Assert.AreEqual(balance - Money.FromYuan(1000), loaded.Ledger.Balance);
            loaded.ActiveRace.Finished = true; loaded.ActiveRace.Abandoned = abandon; loaded.ActiveRace.Elapsed = 100; loaded.ActiveRace.Damage = 25;
            loaded.FinishRace();
            Assert.AreEqual(73, loaded.Garage.Single().Condition); Assert.IsEmpty(loaded.EventRaceBookings);
            Assert.IsTrue(loaded.RacingRecords.Single().Key.EndsWith(":event:wet")); Assert.AreEqual(0, loaded.RacingWins);
            Assert.AreEqual(balance - Money.FromYuan(1000), loaded.Ledger.Balance);
        }

        [Test]
        public void BatchAcceptancePrepares41Through50WithoutChangingTheirNumbers()
        {
            using var fixture = DistrictProgressionTests.Make();
            using var s = GameSession.CreateCityLifePreset(fixture.City, "events");
            for (int number = 41; number <= 50; number++)
            {
                Assert.IsTrue(s.DebugRaiseNumberedEvent(number), "Event " + number);
                Assert.AreEqual(GameSession.DebugNumberedEvent(number).Id, s.PendingEvent.Id);
                Assert.IsTrue(s.ResolveEvent(s.PendingEvent.Choices.Count - 1));
            }
        }

        [Test]
        public void LeavingAudioWorkEarlyDoesNotPayAndChefStoryWaitsForCompletion()
        {
            using var s = Make(); var a = Accept(s, "act_ktv_fuzhi"); var balance = s.Ledger.Balance;
            Attend(s, a);
            Assert.IsFalse(s.AdvanceKaraokePlayback(a.Id, .25));
            long exitMinute = s.Clock.Now.TotalMinutes;
            Assert.AreEqual(a.ActualStart + a.Duration / 4, exitMinute);
            Assert.IsTrue(s.CancelCityActivity(a.Id));
            Assert.AreEqual(exitMinute, s.Clock.Now.TotalMinutes);
            Assert.AreEqual(CityActivityPhase.Interrupted, a.State);
            Assert.AreEqual(balance, s.Ledger.Balance);
            using var other = Make(); var meal = Accept(other, "act_dinner_chef"); Attend(other, meal);
            Assert.IsTrue(other.ChooseCityActivity(meal.Id, 1)); Assert.IsFalse(other.Flags.Contains("social:chef-story"));
            Assert.IsTrue(other.CancelCityActivity(meal.Id)); Assert.IsFalse(other.Flags.Contains("social:chef-story"));
        }

        [Test]
        public void MissingPromisedGiftBlocksTheMealWithoutChargingAgain()
        {
            using var s = Make(); var a = Accept(s, "act_dinner_farm", 1);
            Assert.IsTrue(s.Backpack.TakeGift(Gifts.VisitHamper)); var balance = s.Ledger.Balance;
            s.Clock.Restore(new GameDate((int)(a.ScheduledStart / 1440)), (int)(a.ScheduledStart % 1440));
            At(s, a.VenueId); Assert.IsTrue(s.PrepareVenueCompanions(s.CurrentPlace)); s.AdvanceClock(1);
            Assert.AreEqual(CityActivityPhase.Blocked, a.State); Assert.AreEqual(balance, s.Ledger.Balance);
            Assert.IsFalse(a.EntryPaid); Assert.IsFalse(a.EventGiftDelivered);
        }

        [Test]
        public void RetriedCelebrationCannotReuseTheSameWinAfterCompletion()
        {
            using var s = Make(); var data = s.CreateSave();
            data.celebrationRaceKey = "race_0:600"; data.celebrationRacePeople = new[] { "racer_0" };
            using var loaded = GameSession.Load(s.City, data);
            var first = Accept(loaded, "race_prize_dinner"); MissAppointment(loaded, first);
            var retry = Accept(loaded, "race_prize_dinner"); Assert.That(retry.SourceId, Does.Contain(":retry:"));
            Attend(loaded, retry); loaded.AdvanceClock(91);
            loaded.RaiseEvent("race_prize_dinner"); Assert.IsNull(loaded.PendingEvent);
        }

        [Test]
        public void ActualFormalVictoryCreatesTheCelebrationInvitationAndPersistsItsParticipants()
        {
            using var s = Make(); At(s, "dealer"); Assert.IsTrue(s.BuyMotor("e_range")); var id = s.Garage.Single().Id;
            At(s, "garage_0"); Assert.IsTrue(s.AcquireGarage("garage_0")); Assert.IsTrue(s.ParkCommuteMotor(id, "garage_0"));
            At(s, "race_0"); var coach = s.CityPersonState("racer_0"); coach.Route = null; coach.LocationPlaceId = "race_0";
            Assert.IsTrue(s.StartRace("race_0", id, false));
            var race = s.ActiveRace; Assert.Greater(race.Opponents.Count, 0);
            for (int i = 0; i < race.RivalFinishTime.Length; i++) race.RivalFinishTime[i] = 120 + i;
            race.Elapsed = 100; race.Finished = true; s.FinishRace();
            using var loaded = Reload(s); var a = Accept(loaded, "race_prize_dinner");
            CollectionAssert.AreEquivalent(race.Opponents.Select(o => o.PersonId).Distinct().Take(5), a.Participants.Select(p => p.PersonId));
        }
    }
}
