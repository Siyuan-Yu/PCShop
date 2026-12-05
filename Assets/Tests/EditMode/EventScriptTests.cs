using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Tests
{
    /// <summary>Resources/Data/events.json 的格式和加载。</summary>
    public class EventScriptTests
    {
        [Test]
        public void EventsJson_IsValid_AndEveryCodeEventIsListed()
        {
            var file = EventLoader.ReadFile();
            Assert.NotNull(file, "Resources/Data/events.json 读不出来");
            var codeIds = EventCatalog.CodeEvents.Select(e => e.Id).ToList();
            var errors = EventScript.Validate(file, codeIds);
            Assert.IsEmpty(errors, string.Join("\n", errors));
            foreach (string id in codeIds) Assert.IsTrue(file.events.Any(e => e.id == id && e.code), "C# 事件没在 json 里排位：" + id);
        }

        [Test]
        public void Catalog_FollowsJsonOrder_AndOverridesCodeEventNumbers()
        {
            var file = EventLoader.ReadFile();
            CollectionAssert.AreEqual(file.events.Select(e => e.id).ToArray(), EventCatalog.All.Select(e => e.Id).ToArray());
            Assert.AreEqual(8, EventCatalog.Get("inspection").Weight);
            Assert.AreEqual(5, EventCatalog.Get("inspection").MinDay);
            Assert.GreaterOrEqual(EventCatalog.All.Count, 22);
        }

        [Test]
        public void BarQuestBooksAfterSecuritiesAndCompletesWithASuccessfulTreatAfterRebooking()
        {
            using var fixture = DistrictProgressionTests.Make();
            using var session = new GameSession(fixture.City, 7, Money.FromYuan(100_000), fixture.Clock.Now);
            session.SetInvitationMode(InvitationMode.DoNotDisturb);
            session.EventsEnabled = false;
            foreach (var prerequisite in Quests.All.TakeWhile(q => q.Id != "bank_securities"))
                session.Flags.Add("tutorial:" + prerequisite.Id);
            var bank = session.BankPlace;
            var day = session.Clock.Today;
            GameSessionTests.Teleport(session, bank.Id);
            StationWorker(session, CityLifeCatalog.BankTellerId, bank.Id);
            session.VisitQuestTarget(QuestTarget.BankSecurities);
            Assert.True(session.CompleteQuestLesson("bank_securities"));
            Assert.False(session.RebookBarStockInvite());
            Assert.False(session.Schedule().Any(entry => entry.Kind == GameSession.BarStockInviteKind));
            using var loaded = GameSession.Load(session.City, session.CreateSave());
            var invitationDay = day.AddDays(1);
            loaded.Clock.Restore(invitationDay, 8 * 60 - 1);
            Assert.False(loaded.Schedule().Any(entry => entry.Kind == GameSession.BarStockInviteKind));
            loaded.Clock.Restore(invitationDay, 8 * 60);
            var quest = loaded.CurrentQuest();
            Assert.AreEqual(GameSession.BarStockInviteKind, quest?.Id);
            StringAssert.Contains("张淑琴", quest.Short);
            CollectionAssert.IsEmpty(loaded.OtherIssuedQuests(quest.Id, null).Where(q => q.Id == "second_shop"));
            Assert.Null(loaded.PendingEvent);
            Assert.False(loaded.RebookBarStockInvite());
            var booking = loaded.Schedule().Single(entry => entry.Kind == GameSession.BarStockInviteKind);
            Assert.AreEqual(invitationDay.TotalDays * 1440L + 18 * 60, booking.Minute);
            Assert.AreEqual("18:00–次日 02:00", booking.TimeText);

            var oldSave = loaded.CreateSave();
            oldSave.barStockInviteDayNumber = 0;
            using var migrated = GameSession.Load(loaded.City, oldSave);
            Assert.AreEqual(booking.Minute, migrated.Schedule().Single(entry => entry.Kind == GameSession.BarStockInviteKind).Minute);

            const string bartender = "life_bartender";
            var lastMinute = invitationDay.AddDays(1);
            loaded.Clock.Restore(lastMinute, 2 * 60 - 1);
            StationWorker(loaded, bartender, booking.DestinationId);
            GameSessionTests.Teleport(loaded, booking.DestinationId);
            Assert.False(loaded.BarStockInviteMissed);
            Assert.True(loaded.BarInviteInProgress);
            Assert.False(loaded.TreatBarPatron(loaded.CurrentPlace, bartender, out _, out _));
            Assert.False(loaded.QuestCompleted(GameSession.BarStockInviteKind));
            Assert.False(loaded.RebookBarStockInvite());

            loaded.Clock.Restore(lastMinute, 2 * 60);
            using var rescheduled = GameSession.Load(loaded.City, loaded.CreateSave());
            Assert.True(rescheduled.BarStockInviteMissed);
            Assert.False(rescheduled.Schedule().Any(entry => entry.Kind == GameSession.BarStockInviteKind));
            Assert.AreEqual(booking.Minute, rescheduled.MissedBarStockInvites(invitationDay.TotalDays, invitationDay.TotalDays + 1).Single().Minute);
            Assert.True(rescheduled.RebookBarStockInvite());
            var nextBooking = rescheduled.Schedule().Single(entry => entry.Kind == GameSession.BarStockInviteKind);
            Assert.AreEqual(booking.Minute + 1440, nextBooking.Minute);
            rescheduled.Clock.Restore(invitationDay.AddDays(2), 2 * 60 - 1);
            GameSessionTests.Teleport(rescheduled, nextBooking.DestinationId);
            var patron = rescheduled.CityPersonState("life_ming");
            patron.Route = null;
            patron.ActivityId = patron.VisitId = null;
            patron.Task = CityPersonTask.Leisure;
            patron.LocationPlaceId = patron.LeisureTargetId = nextBooking.DestinationId;
            patron.LeisureNextMove = rescheduled.Clock.Now.TotalMinutes + 1;
            Assert.True(rescheduled.TreatBarPatron(rescheduled.CurrentPlace, patron.PersonId, out var reply, out var relationGain));
            Assert.IsNotEmpty(reply);
            Assert.Positive(relationGain);
            Assert.True(rescheduled.QuestCompleted(GameSession.BarStockInviteKind));
            Assert.AreNotEqual(GameSession.BarStockInviteKind, rescheduled.PendingQuestCompletion()?.Id);
            Assert.False(rescheduled.BarInviteInProgress);
            Assert.False(rescheduled.TreatBarPatron(rescheduled.CurrentPlace, patron.PersonId, out _, out _));
            Assert.False(rescheduled.Schedule().Any(entry => entry.Kind == GameSession.BarStockInviteKind));
            using var completed = GameSession.Load(rescheduled.City, rescheduled.CreateSave());
            Assert.AreEqual(booking.Minute, completed.MissedBarStockInvites(invitationDay.TotalDays, invitationDay.TotalDays + 1).Single().Minute);
        }

        private static void StationWorker(GameSession session, string personId, string placeId)
        {
            var worker = session.CityPersonState(personId);
            worker.Route = null;
            worker.ActivityId = worker.VisitId = null;
            worker.Task = CityPersonTask.Working;
            worker.WorkPlaceId = worker.LocationPlaceId = placeId;
        }

        [Test]
        public void DebugEventPresetCanRaiseTheFirstTenInOrder()
        {
            using var fixture = DistrictProgressionTests.Make();
            using var session = GameSession.CreateCityLifePreset(fixture.City, "events");
            var expected = new[] { "inspection", "regulars", "blackout", "thief", "students",
                "rival", "wallet", "friend_meal", "lend", "classmate_help" };
            for (int number = 1; number <= expected.Length; number++)
            {
                Assert.IsTrue(session.DebugRaiseNumberedEvent(number), $"#{number:00} {expected[number - 1]}");
                Assert.AreEqual(expected[number - 1], session.PendingEvent.Id);
                int choice = Enumerable.Range(0, session.PendingEvent.Choices.Count)
                    .Last(index => session.IsChoiceEnabled(session.PendingEvent.Choices[index]));
                Assert.IsTrue(session.ResolveEvent(choice));
            }
            Assert.IsNull(GameSession.DebugNumberedEvent(102));
            Assert.AreEqual("money_win_lottery", GameSession.DebugNumberedEvent(103).Id);
            Assert.AreEqual("life_festival_lantern", GameSession.DebugNumberedEvent(124).Id);
        }

        [Test]
        public void DailyVenueEventsUseTheCurrentDistrictEvenAfterOtherDistrictsOpen()
        {
            using var s = DistrictProgressionTests.Make();
            CompanyWellbeingRegressionTests.Tier(s, 3);
            var policy = typeof(GameSession).GetMethod("DailyEventFitsLocation", BindingFlags.Instance | BindingFlags.NonPublic);
            var currentDistrict = typeof(GameSession).GetMethod("CurrentEventDistrict", BindingFlags.Instance | BindingFlags.NonPublic);
            bool Fits(string id) => (bool)policy.Invoke(s, new[] { EventCatalog.Get(id), currentDistrict.Invoke(s, null) });

            GameSessionTests.Teleport(s, "metro_a");
            Assert.False(Fits("life_book_swap"));
            GameSessionTests.Teleport(s, "life_service");
            Assert.True(Fits("life_book_swap"));
            GameSessionTests.Teleport(s, "life_park");
            Assert.False(Fits("life_book_swap"));
            Assert.True(Fits("wallet"));
            s.RaiseEvent("wallet");
            Assert.That(s.PendingEvent?.Id, Is.EqualTo("wallet"));
            Assert.True(s.ResolveEvent(0));
            Assert.That(s.WalletReturnStation?.Id, Is.EqualTo("metro_park"));
        }

        [Test]
        public void WalletReturnNeedsRealTravelAndStationTimeSurvivesSave()
        {
            using var s = GameSessionTests.Make(5000, 600);
            s.EventsEnabled = false;
            s.RaiseEvent("wallet");
            var start = s.Clock.Now;
            Assert.That(s.ResolveEvent(0), Is.True);
            var station = s.WalletReturnStation;
            Assert.That(station, Is.Not.Null);
            Assert.That(s.Clock.Now, Is.EqualTo(start));
            Assert.That(s.Trip?.TargetNode, Is.EqualTo(station.NodeId));
            Assert.That(s.CityIntent?.TargetPlaceId, Is.EqualTo(station.Id));
            Assert.That(s.Schedule().Single(e => e.Kind == "wallet_return").DestinationId, Is.EqualTo(station.Id));
            Assert.That(s.HandOverWallet(false), Is.False);

            TravelToWalletStation(s, station);
            Assert.That(s.WalletWaitLeft, Is.EqualTo(30));
            s.AdvanceClock(30);
            Assert.That(s.WalletWaitLeft, Is.EqualTo(30), "离开实时循环的跳时操作不算在站内等候");
            TickWalletMinutes(s, 12);
            Assert.That(s.WalletWaitLeft, Is.EqualTo(18));
            Assert.That(s.TakeMetro(), Is.True);
            TickWalletMinutes(s, 5);
            Assert.That(s.WalletWaitLeft, Is.EqualTo(18));
            Assert.That(s.HandOverWallet(false), Is.False);

            var save = UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(s.CreateSave()));
            using var loaded = GameSession.Load(s.City, save);
            Assert.That(loaded.WalletWaitLeft, Is.EqualTo(18));
            GameSessionTests.Teleport(loaded, station.Id);
            TickWalletMinutes(loaded, 17);
            Assert.That(loaded.HandOverWallet(false), Is.False);
            TickWalletMinutes(loaded, 1);
            var readyAt = loaded.Clock.Now;
            Assert.That(loaded.HandOverWallet(false), Is.True);
            Assert.That(loaded.Clock.Now, Is.EqualTo(readyAt));
            Assert.That(loaded.HandOverWallet(false), Is.False);
            Assert.That(loaded.Schedule().Any(e => e.Kind == "wallet_return"), Is.False);
        }

        [Test]
        public void WalletOwnerComesToTheStationBeforeAwardingRelationship()
        {
            using var s = GameSessionTests.Make(5000, 390);
            s.EventsEnabled = false;
            s.RaiseEvent("wallet");
            Assert.That(s.IsChoiceEnabled(s.PendingEvent.Choices[1]), Is.True);
            var start = s.Clock.Now;
            Assert.That(s.ResolveEvent(1), Is.True);
            Assert.That(s.Clock.Now, Is.EqualTo(start));
            var station = s.WalletReturnStation;
            Assert.That(s.Trip?.TargetNode, Is.EqualTo(station.NodeId));
            Assert.That(s.HandOverWallet(true), Is.False);
            TravelToWalletStation(s, station);
            Assert.That(s.WalletWaitLeft, Is.EqualTo(30));
            var ownerId = s.CreateSave().walletOwnerId;
            int relation = s.Relation(ownerId);
            var owner = s.CityPersonState(ownerId);
            owner.Route = null;
            owner.LocationPlaceId = s.Home.Id;
            var home = s.StandOf(s.Home);
            owner.X = home.X;
            owner.Y = home.Y;
            Assert.That(s.WalletOwnerAtStation, Is.False);
            TickWalletMinutes(s, 1);
            Assert.That(owner.Route?.TargetPlaceId, Is.EqualTo(station.Id));
            long ownerArrival = owner.Route.ArriveMinute;
            Assert.That(s.HandOverWallet(true), Is.False);
            Assert.That(s.Relation(ownerId), Is.EqualTo(relation));

            TickWalletMinutes(s, 29);
            Assert.That(s.WalletWaitLeft, Is.Zero);
            if (s.Clock.Now.TotalMinutes < ownerArrival)
            {
                Assert.That(s.HandOverWallet(true), Is.False);
                TickWalletMinutes(s, (int)(ownerArrival - s.Clock.Now.TotalMinutes));
            }
            Assert.That(s.WalletOwnerAtStation, Is.True, $"失主 {ownerId}，当前在 {owner.LocationPlaceId}，预定到站时刻 {ownerArrival}");
            Assert.That(s.HandOverWallet(true), Is.True);
            Assert.That(s.Relation(ownerId), Is.EqualTo(System.Math.Max(relation, 10) + 3));
            Assert.That(s.HandOverWallet(true), Is.False);
        }

        [Test]
        public void LegacyWalletDropOffLoadsAsAnUnfinishedStationReturn()
        {
            using var s = GameSessionTests.Make(5000, 600);
            var save = s.CreateSave();
            save.walletDropOff = "metro_a";
            using var loaded = GameSession.Load(s.City, save);
            Assert.That(loaded.WalletReturnStation.Id, Is.EqualTo("metro_a"));
            Assert.That(loaded.WalletWaitLeft, Is.EqualTo(30));
            loaded.RaiseEvent("wallet");
            Assert.That(loaded.PendingEvent, Is.Null);
        }

        private static void TravelToWalletStation(GameSession s, Place station)
        {
            Assert.That(s.CurrentPlace, Is.Not.EqualTo(station));
            for (int frame = 0; frame < 2000 && s.CurrentPlace != station; frame++) s.Tick(.05);
            Assert.That(s.CurrentPlace, Is.EqualTo(station));
        }

        private static void TickWalletMinutes(GameSession s, int minutes)
        {
            s.Time.SecondsPerMinuteAt1x = .5;
            s.Time.SetSpeed(2);
            s.Time.RestoreFractionalMinute(0);
            for (int i = 0; i < minutes; i++) s.Tick(.25);
        }

        [Test]
        public void Reader_ReportsTypos_AndBadJson()
        {
            var typo = EventScriptReader.Read("{\"events\":[{\"id\":\"x\",\"titel\":\"a\",\"choices\":[{\"text\":\"t\",\"effects\":[{\"type\":\"pay\",\"yaun\":5}]}]}]}");
            var errors = EventScript.Validate(typo, new string[0]);
            Assert.IsTrue(errors.Any(e => e.Contains("titel")), string.Join("\n", errors));
            Assert.IsTrue(errors.Any(e => e.Contains("yaun")), string.Join("\n", errors));
            Assert.IsTrue(EventScriptReader.Read("{\"events\":[").readErrors.Count > 0);
            Assert.IsEmpty(EventCatalog.LoadErrors, string.Join("\n", EventCatalog.LoadErrors));
        }

        [Test]
        public void InspectionBelowCharmThresholdRemainsSelectableAndSettlesFailure()
        {
            using (var s = new GameSession(PCShopSell.Core.World.CityLayout.FromData(PCShopSell.Tests.GameSessionTests.Layout()), 3, Money.FromYuan(100), PCShopSell.Core.Time.GameTimestamp.From(new PCShopSell.Core.Time.GameDate(5), 600), true))
            {
                s.DebugRentStarterShop(true);
                s.PlayerShop.NotFitted = true;
                s.Player.Charm += 44 - s.EffectiveCharm;
                s.RaiseEvent("inspection");
                Assert.AreEqual(2, s.PendingEvent.Choices.Count);
                Assert.That(s.PendingEvent.Choices[1].Text, Does.Contain("魅力判定（44）"));
                Assert.IsFalse(s.IsChoiceEnabled(s.PendingEvent.Choices[0]));
                Assert.IsTrue(s.IsChoiceEnabled(s.PendingEvent.Choices[1]));
                var balance = s.Ledger.Balance;
                var reputation = s.PlayerShop.ShopReputation;
                Assert.IsTrue(s.ResolveEvent(1));
                Assert.IsNull(s.PendingEvent);
                Assert.AreEqual(balance - Money.FromYuan(500), s.Ledger.Balance);
                Assert.AreEqual(reputation - 2, s.PlayerShop.ShopReputation);
                s.Player.Charm += 45 - s.EffectiveCharm;
                s.RaiseEvent("inspection");
                Assert.That(s.PendingEvent.Choices[1].Text, Does.Contain("魅力判定（45）"));
                Assert.IsTrue(s.IsChoiceEnabled(s.PendingEvent.Choices[1]));
            }
        }

        [TestCase(44, 35)]
        [TestCase(45, 34)]
        public void RentNegotiationBelowEitherThresholdRemainsSelectableAndFails(int charm, int relation)
        {
            using var s = GameSessionTests.Make(8000, 600);
            s.Player.Charm += charm - s.EffectiveCharm;
            s.Meet("landlady", relation);
            s.AddRelation("landlady", relation - s.Relation("landlady"));
            s.RaiseEvent("landlady_rent");
            var choice = s.PendingEvent.Choices[1];
            Assert.That(choice.Text, Does.Contain($"当前魅力 {charm}、与房东的交情 {relation}"));
            Assert.IsTrue(s.IsChoiceEnabled(choice));
            Assert.IsTrue(s.ResolveEvent(1));
            Assert.IsNull(s.PendingEvent);
            Assert.AreEqual(relation - 3, s.Relation("landlady"));
        }

        [Test]
        public void EventChoicesShowCurrentAttributesInsteadOfOdds()
        {
            using var s = GameSessionTests.Make(8000, 600);
            void ExpectRentAttributes(int charm, int relation)
            {
                s.RaiseEvent("landlady_rent");
                var text = s.PendingEvent.Choices[1].Text;
                Assert.That(text, Does.Contain($"当前魅力 {charm}、与房东的交情 {relation}"));
                Assert.That(text, Does.Not.Contain("%"));
                Assert.IsTrue(s.IsChoiceEnabled(s.PendingEvent.Choices[1]));
            }
            s.Player.Charm += 44 - s.EffectiveCharm;
            s.Meet("landlady", 35);
            s.AddRelation("landlady", 35 - s.Relation("landlady"));
            ExpectRentAttributes(44, 35);
            s.Player.Charm++;
            s.AddRelation("landlady", -1);
            ExpectRentAttributes(45, 34);
            s.AddRelation("landlady", 1);
            ExpectRentAttributes(45, 35);
            s.Player.Charm += 2;
            s.AddRelation("landlady", 3);
            ExpectRentAttributes(47, 38);

            void ExpectLoanAttributes(int relation)
            {
                s.RaiseEvent("lin_loan");
                var text = s.PendingEvent.Choices[0].Text;
                Assert.That(text, Does.Contain($"当前与林远航的交情 {relation}"));
                Assert.That(text, Does.Not.Contain("%"));
            }
            s.Meet("lin", 69);
            s.AddRelation("lin", 69 - s.Relation("lin"));
            ExpectLoanAttributes(69);
            s.AddRelation("lin", 1);
            ExpectLoanAttributes(70);
            s.AddRelation("lin", 1);
            ExpectLoanAttributes(71);
        }

        [Test]
        public void EachDistrictHasAHospitalAndDischargeUsesItsDoor()
        {
            var map = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Data/city_layout");
            var city = CityLayout.FromData(UnityEngine.JsonUtility.FromJson<CityLayoutData>(map.text));
            using var s = new GameSession(city, 3, Money.FromYuan(8000), GameTimestamp.From(new GameDate(5), 600));
            var hospitals = city.PublicPlaces.Where(p => p.Business == GameSession.HospitalBusiness).ToArray();
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, hospitals.Select(s.DistrictTierOf));
            Assert.IsTrue(hospitals.All(p => Pathfinder.FindPath(city.Map, city.PlayerShop().NodeId, p.NodeId).Found));
            var hospital = hospitals.Single(p => s.DistrictTierOf(p) == 0);
            GameSessionTests.Teleport(s, hospital.Id);
            s.Player.Health = 60;
            Assert.AreEqual(hospital, s.NearbyHospital());
            var balance = s.Ledger.Balance;
            Assert.IsTrue(s.ReceiveOutpatientCare());
            Assert.AreEqual(balance - GameSession.OutpatientFee, s.Ledger.Balance);
            Assert.IsNull(s.CurrentPlace);
            Assert.AreEqual(s.StandOf(hospital), s.PlayerPosition);
            s.Player.Health = 10;
            s.AdvanceClock(1);
            Assert.AreEqual(80, s.Player.Health);
            Assert.AreEqual(s.StandOf(hospital), s.PlayerPosition);
        }

        [Test]
        public void ZhangInvitationAndLinAddressPersistWithoutRequiring60Familiarity()
        {
            var map = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Data/city_layout");
            var city = CityLayout.FromData(UnityEngine.JsonUtility.FromJson<CityLayoutData>(map.text));
            using var s = new GameSession(city, 3, Money.FromYuan(8000), GameTimestamp.From(new GameDate(5), 360));
            s.RaiseEvent("intro_zhang");
            Assert.IsTrue(s.ResolveEvent(0));
            s.RaiseEvent("intro_lin");
            Assert.IsTrue(s.ResolveEvent(1));
            using var loaded = GameSession.Load(city, s.CreateSave());
            var zhang = loaded.CityPersonState(Npcs.Zhang);
            var lin = loaded.CityPersonState(Npcs.Lin);
            Assert.IsTrue(loaded.IsMet(Npcs.Zhang));
            Assert.IsTrue(loaded.IsMet(Npcs.Lin));
            CollectionAssert.Contains(zhang.KnownTopics, "life");
            CollectionAssert.Contains(lin.KnownTopics, "life");
            Assert.IsTrue(loaded.Flags.Contains("home-invitation:" + Npcs.Zhang));
            Assert.Less(loaded.Relation(Npcs.Zhang), GameSession.HomeVisitMinRelation);
        }

        [Test]
        public void FlyersCharge200AndSaveRealVisitsForTheNextDay()
        {
            using var s = GameSessionTests.Make(8000, 660);
            s.EventsEnabled = false;
            GameSessionTests.Teleport(s, "pc");
            s.PlayerShop.NotFitted = false;
            s.PlayerShop.SetHours(0, 1440);
            var balance = s.Ledger.Balance;
            s.RaiseEvent("flyer");
            Assert.IsTrue(s.ResolveEvent(0));
            Assert.AreEqual(balance - Money.FromYuan(200), s.Ledger.Balance);
            var save = s.CreateSave();
            var campaign = save.flyerCampaigns.Single();
            Assert.AreEqual(s.Clock.Today.TotalDays + 1, campaign.StartDay);
            Assert.That(campaign.Remaining, Is.InRange(2, 4));
            Assert.That(s.FlyerPromoterShops().Select(p => p.Id), Is.EqualTo(new[] { "pc" }));
            using var loaded = GameSession.Load(s.City, save);
            Assert.That(loaded.FlyerPromoterShops().Select(p => p.Id), Is.EqualTo(new[] { "pc" }));
            int arrivals = 0;
            loaded.ShopCustomerArrived += (_, _) => arrivals++;
            loaded.Clock.Restore(new GameDate(campaign.StartDay), 660);
            loaded.AdvanceClock(1);
            Assert.GreaterOrEqual(arrivals, 1);
            Assert.AreEqual(campaign.Remaining - 1, loaded.CreateSave().flyerCampaigns.Single().Remaining);
            loaded.Clock.Restore(new GameDate(campaign.StartDay + 2), 660);
            Assert.IsEmpty(loaded.FlyerPromoterShops());
        }

        [Test]
        public void Writer_RoundTrips_AndMatchesTheFileOnDisk()
        {
            string text = EventCatalog.JsonSource().Replace("\r\n", "\n");
            string written = EventScriptWriter.Write(EventScriptReader.Read(text));
            Assert.AreEqual(text, written, "events.json 不是编辑器的标准格式——用外部事件编辑器打开并保存，或运行 EventEditor.exe --reformat");
            Assert.AreEqual(written, EventScriptWriter.Write(EventScriptReader.Read(written)));
        }

        [Test]
        public void Compile_CarriesMaxDay_AndTriggerChance()
        {
            var plain = EventScript.Compile(new EventEntry { id = "a", title = "t", body = "b" });
            Assert.AreEqual(-1, plain.MaxDay);
            Assert.AreEqual(1.0, plain.TriggerChance);
            var limited = EventScript.Compile(new EventEntry { id = "b", title = "t", body = "b", maxDay = 30, triggerChance = 0.25 });
            Assert.AreEqual(30, limited.MaxDay);
            Assert.AreEqual(0.25, limited.TriggerChance, 1e-9);
            var bad = EventScript.Validate(EventScriptReader.Read("{\"events\":[{\"id\":\"x\",\"title\":\"a\",\"body\":\"b\",\"minDay\":9,\"maxDay\":3,\"triggerChance\":1.5,\"choices\":[{\"text\":\"t\"}]}]}"), new string[0]);
            Assert.IsTrue(bad.Any(e => e.Contains("maxDay")) && bad.Any(e => e.Contains("triggerChance")), string.Join("\n", bad));
        }

        [Test]
        public void ClassmateHelp_AfterThreeNegativeDays_LendsFiveThousandWithoutInterest()
        {
            var def = EventCatalog.Get("classmate_help");
            Assert.AreEqual(30, def.MaxDay);
            using (var s = new GameSession(PCShopSell.Core.World.CityLayout.FromData(PCShopSell.Tests.GameSessionTests.Layout()), 3, Money.FromYuan(1000), PCShopSell.Core.Time.GameTimestamp.From(new PCShopSell.Core.Time.GameDate(0), 600), true))
            {
                Assert.IsFalse(def.When(s), "账户是正的，不该触发");
                s.Ledger.ForceDebit(s.Clock.Today, "测试", Money.FromYuan(3000), "透支");
                Assert.IsFalse(def.When(s), "刚透支，还没连续 3 天");
                long target = s.Clock.Now.TotalMinutes + 3 * 1440L;
                for (int i = 0; i < 100000 && s.Clock.Now.TotalMinutes < target; i++) s.AdvanceClock((int)System.Math.Min(1440, target - s.Clock.Now.TotalMinutes));
                Assert.GreaterOrEqual(s.NegativeCashDays, 3);
                Assert.IsTrue(s.Ledger.Balance < Money.Zero);
                Assert.IsTrue(def.When(s));

                Money before = s.Ledger.Balance;
                s.RaiseEvent("classmate_help");
                Assert.IsTrue(s.ResolveEvent(0));
                Assert.AreEqual(before + Money.FromYuan(5000), s.Ledger.Balance);
                var loan = s.AppLoans.Single(l => l.NoInterest);
                Assert.AreEqual("res_coder", loan.Lender);
                Assert.AreEqual(Money.FromYuan(5000), loan.TotalDue, "无息：到期只还本金");
            }
        }

        [Test]
        public void RetiredWeekendWorkCannotStartButLegacySavedShiftStillSettlesOnce()
        {
            var city = CityLayout.FromData(GameSessionTests.Layout());
            var start = GameTimestamp.From(new GameDate(5), 11 * 60);
            using (var session = new GameSession(city, 3, Money.FromYuan(30000), start, true))
            {
                session.RaiseEvent("money_parttime_offer");
                Assert.IsNull(session.PendingEvent);
                Assert.AreEqual(start, session.Clock.Now);
                Assert.IsFalse(session.IsWeekendWorking);
                Assert.IsFalse(session.Ledger.Entries.Any(e => e.Memo == "周末搬货兼职"));
                var legacy = session.CreateSave();
                legacy.weekendWorkEnds = start.AddMinutes(GameSession.WeekendWorkHours * 60).TotalMinutes;
                using (var restored = GameSession.Load(city, legacy))
                {
                    Assert.IsTrue(restored.IsWeekendWorking);
                    Assert.AreEqual(GameSession.WeekendWorkHours * 60, restored.WorkMinutesLeft);
                    restored.AdvanceClock(restored.WorkMinutesLeft - 1);
                    Assert.IsFalse(restored.Ledger.Entries.Any(e => e.Memo == "周末搬货兼职"));
                    restored.AdvanceClock(1);
                    Assert.IsFalse(restored.IsWeekendWorking);
                    restored.AdvanceClock(1);
                    Assert.AreEqual(1, restored.Ledger.Entries.Count(e => e.Memo == "周末搬货兼职"));
                }
            }
        }

        [Test]
        public void EveryJsonEvent_EveryChoice_RunsWithoutErrors()
        {
            var failures = new System.Collections.Generic.List<string>();
            foreach (var def in EventCatalog.All.Where(e => e.Group != null && e.Group != "npc" || e.Id.StartsWith("classmate")).ToList())
            {
                using (var s = new GameSession(PCShopSell.Core.World.CityLayout.FromData(PCShopSell.Tests.GameSessionTests.Layout()), 3, Money.FromYuan(30000), PCShopSell.Core.Time.GameTimestamp.From(new PCShopSell.Core.Time.GameDate(12), 600), true))
                {
                    for (int i = 0; i < def.Choices.Count; i++)
                    {
                        try
                        {
                            s.RaiseEvent(def.Id);
                            s.ResolveEvent(i);
                        }
                        catch (System.Exception e) { failures.Add(def.Id + " 选项" + (i + 1) + "：" + e.GetType().Name + " " + e.Message); break; }
                    }
                }
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [Test]
        public void EventCatalog_Has_AtLeastOneHundredJsonEvents()
        {
            Assert.GreaterOrEqual(EventCatalog.All.Count(e => !e.Id.StartsWith("zzz")), 120);
            CollectionAssert.AllItemsAreUnique(EventCatalog.All.Select(e => e.Id).ToList());
        }

        [Test]
        public void RandomEvents_RespectDayAndWeekCaps_AndStartSlowly()
        {
            using (var s = new GameSession(PCShopSell.Core.World.CityLayout.FromData(PCShopSell.Tests.GameSessionTests.Layout()), 21, Money.FromYuan(500000), PCShopSell.Core.Time.GameTimestamp.From(new PCShopSell.Core.Time.GameDate(0), 600), true))
            {
                s.DebugRentStarterShop(true);
                s.EventsEnabled = true;
                var days = new System.Collections.Generic.List<int>();
                s.EventRaised += def => days.Add(s.Clock.Today.TotalDays);
                long target = s.Clock.Now.TotalMinutes + 140 * 1440L;
                for (int i = 0; i < 500000 && s.Clock.Now.TotalMinutes < target; i++)
                {
                    if (s.PendingEvent != null) s.ResolveEvent(s.PendingEvent.Choices.Count - 1);
                    s.AdvanceClock((int)System.Math.Min(60, target - s.Clock.Now.TotalMinutes));
                }
                string log = string.Join(",", days);
                foreach (int d in days.Distinct())
                    Assert.LessOrEqual(days.Count(x => x == d), GameSession.EventDayCap, "一天超过上限：" + log);
                foreach (int d in days)
                    Assert.LessOrEqual(days.Count(x => x >= d && x < d + 7), GameSession.EventWeekCap, "7 天内超过上限：" + log);
                Assert.GreaterOrEqual(days.Count, 40, "140 天里随机事件太少：" + log);
            }
        }
        [Test]
        public void RandomEvents_FirstFourteenDays_AreRoughlyHalf()
        {
            int early = 0, later = 0;
            for (ulong seed = 31; seed < 41; seed++)
            {
                using (var s = new GameSession(PCShopSell.Core.World.CityLayout.FromData(PCShopSell.Tests.GameSessionTests.Layout()), seed, Money.FromYuan(500000), PCShopSell.Core.Time.GameTimestamp.From(new PCShopSell.Core.Time.GameDate(0), 600), true))
                {
                    s.DebugRentStarterShop(true);
                    s.EventsEnabled = true;
                    s.EventRaised += def => { if (s.Clock.Today.TotalDays < GameSession.EventEarlyDays) early++; else later++; };
                    long target = s.Clock.Now.TotalMinutes + 28 * 1440L;
                    for (int i = 0; i < 200000 && s.Clock.Now.TotalMinutes < target; i++)
                    {
                        if (s.PendingEvent != null) s.ResolveEvent(s.PendingEvent.Choices.Count - 1);
                        s.AdvanceClock((int)System.Math.Min(60, target - s.Clock.Now.TotalMinutes));
                    }
                }
            }
            Assert.Less(early, later, "前 14 天应该比后 14 天少：前 " + early + " 个，后 " + later + " 个");
            Assert.Greater(later, 0);
        }
    }
}
