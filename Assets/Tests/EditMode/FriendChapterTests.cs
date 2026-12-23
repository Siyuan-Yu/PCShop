using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using UnityEngine;

namespace PCShopSell.Tests
{
    public sealed class FriendChapterTests
    {
        private static IEnumerable<TestCaseData> Routes()
        {
            foreach (var person in CityLifeCatalog.People.Where(p => GameSession.IsRomanceCandidate(p.Id)))
                foreach (int answer in new[] { 1, 2 }) yield return new TestCaseData(person.Id, answer);
        }

        private static GameSession Reload(GameSession s) =>
            GameSession.Load(s.City, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave())));

        private static void Share(GameSession s, string id, string game, double progress = 1)
        {
            var def = CityLifeCatalog.Activity(game);
            var state = s.CityPersonState(id);
            state.Route = null;
            state.LocationPlaceId = def.VenueId;
            typeof(GameSession).GetProperty("CurrentPlace").SetValue(s, s.City.GetPlace(def.VenueId));
            var activity = new CityActivity
            {
                Id = "finished-" + game, DefinitionId = def.LogicalId ?? def.Id, ServiceDefinitionId = def.Id,
                VenueId = def.VenueId, State = CityActivityPhase.Completed, RewardApplied = true,
                HasPartialSettlement = progress < 1, PartialSettlementProgress = progress,
                Participants = new[] { new CityActivityParticipant { PersonId = id, Phase = CityParticipantPhase.Participating } }
            };
            typeof(GameSession).GetMethod("RememberOuting", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(s, new object[] { activity, id });
        }

        [TestCaseSource(nameof(Routes))]
        public void ASharedOutingUnlocksBothPathsAndOnlyTheChosenTripSettles(string id, int answer)
        {
            using var s = DistrictProgressionTests.Make();
            var chapter = FriendChapter.For(id);
            Assert.NotNull(chapter);
            Assert.AreNotEqual(chapter.Work.Game, chapter.Personal.Game);
            Assert.True(GameSession.IsRomanceCandidate(chapter.Neighbor));
            Assert.AreNotEqual(id, chapter.Neighbor);
            var interest = CityLifeCatalog.Activities.First(a => GameSession.LikesPersonalActivity(id, a.Id));
            Assert.GreaterOrEqual(interest.WalkInCapacity(0), 2, interest.Id);
            s.Meet(id, 3);
            Share(s, id, "park_walk", .1);
            Assert.Null(s.FriendChapterHint(id));
            Share(s, id, "park_walk");
            Assert.AreEqual(chapter.Opener, s.FriendChapterHint(id));
            Assert.AreEqual(chapter.Question, s.CasualConversation(id, true, out _, out var asked));
            Assert.AreSame(chapter, asked);
            var route = s.FriendRouteOption(id, answer);
            var other = s.FriendRouteOption(id, 3 - answer);
            Assert.AreNotEqual(route.Game, other.Game);
            Assert.GreaterOrEqual(CityLifeCatalog.Activity(route.Game).WalkInCapacity(0), 2);
            var cash = s.Ledger.Balance;
            Assert.AreEqual(route.Plan, s.AnswerFriendChapter(id, chapter, answer, true));
            Assert.Null(s.AnswerFriendChapter(id, chapter, answer, true));
            Assert.AreEqual(cash, s.Ledger.Balance);
            using var pending = Reload(s);
            Assert.AreEqual(route.Plan, pending.ChapterRoute(id).Plan);
            Share(pending, id, other.Game);
            Assert.AreEqual(route.Plan, pending.ChapterRoute(id).Plan);
            Share(pending, id, route.Game);
            Assert.Null(pending.ChapterRoute(id));
            Assert.Null(pending.AnswerFriendChapter(id, chapter, 1, true));
            Assert.IsNull(pending.RomanceId);
            using var loaded = Reload(pending);
            Assert.That(loaded.FriendChapterMemory(id), Does.Contain(route.Scene));
            Assert.AreEqual(answer == 2, loaded.CreateSave().townFriends.Single(f => f.Person == id).ChapterReferralDue);
            if (answer == 1)
            {
                Assert.True(loaded.PersonCircle(id).Any(l => l.PersonId == chapter.Neighbor && l.Relationship.Contains(chapter.Title)));
                if (!loaded.IsMet(chapter.Neighbor)) Assert.True(loaded.MakeFriendIntroduction(id, chapter.Neighbor));
                Assert.AreEqual(chapter.Echo, loaded.CasualConversation(chapter.Neighbor, true));
                Assert.AreNotEqual(chapter.Echo, loaded.CasualConversation(chapter.Neighbor, true));
            }
            loaded.Clock.Restore(new GameDate(loaded.Clock.Today.TotalDays + 1), 660);
            Assert.AreEqual(route.Later, loaded.CasualConversation(id, true));
            Assert.AreNotEqual(route.Later, loaded.CasualConversation(id, true));
            Assert.That(loaded.FriendChapterMemory(id), Does.Contain(route.Later));
            var project = loaded.FriendOutingPreference(id);
            Assert.NotNull(project);
            Assert.GreaterOrEqual(CityLifeCatalog.Activity(project).WalkInCapacity(0), 2);
            Share(loaded,id,project,.75);
            Assert.False(loaded.CreateSave().townFriends.Single(f => f.Person == id).HelpedProject);
            Share(loaded,id,project);
            using var helped = Reload(loaded);
            Assert.True(helped.CreateSave().townFriends.Single(f => f.Person == id).HelpedProject);
            var proposal = helped.PartnerProposal(id);
            Assert.NotNull(proposal);
            Assert.AreNotEqual(proposal.Name,helped.ProjectName(id,proposal.Id));
            if (id == "life_singer") Assert.AreEqual("温音的甜品店",helped.ProjectName(id,proposal.Id));
        }

        [Test]
        public void WenYinOpensARealShopAndRemembersHerFirstCustomers()
        {
            using var town = DistrictProgressionTests.Make();
            using var s = new GameSession(town.City, 7, Money.FromYuan(120000), town.Clock.Now);
            s.EventsEnabled = false;
            s.PlayerShop.Reputation = 80;
            const string id = "life_singer";
            s.Meet(id, 40);
            Share(s,id,"park_walk");
            var chapter = FriendChapter.For(id);
            Assert.NotNull(s.AnswerFriendChapter(id,chapter,1,true));
            Share(s,id,chapter.Personal.Game);
            s.Clock.Restore(s.Clock.Today.AddDays(1),660);
            Assert.NotNull(s.ProjectInvitation(id));
            Share(s,id,"dinner");
            CollectionAssert.Contains(s.VenturePartners("food"),id);
            int day = s.Clock.Today.TotalDays;
            s.DebugAddListing("shop16",day,day+14,Money.FromYuan(2100));
            GameSessionTests.Teleport(s,"agency");
            var listing = s.Listings.First(l => l.PlaceId == "shop16");
            Assert.Null(s.VentureBlocker("shop16","food",partner:id));
            var cash = s.Ledger.Balance;
            var due = s.VentureOpeningCost(listing,Ventures.Get("food")) - GameSession.PartnerContribution(Ventures.Get("food"));
            Assert.True(s.OpenVenture("shop16","food",id));
            Assert.AreEqual(-due.Cents,s.Ledger.Entries.Last(e => e.Category == "企业投资").Amount.Cents);
            Assert.Less(s.Ledger.Balance.Cents,cash.Cents);
            using var saved = Reload(s);
            Assert.AreEqual("温音的甜品店",saved.PlaceTitle(saved.City.GetPlace("shop16")));
            CollectionAssert.DoesNotContain(saved.VenturePartners(),id);
            saved.AdvanceClock(1440);
            Assert.That(saved.FriendVisit(id), Does.Contain("最后四拍"));
        }

        [Test]
        public void MarketConversationKeepsItsActualNameInTheRecap()
        {
            using var s = DistrictProgressionTests.Make();
            s.Flags.Add("friends:handover");
            const string id = "res_coder";
            Assert.NotNull(s.AnswerFriendChapter(id, FriendChapter.For(id), 2, true));
            var def = CityLifeCatalog.Activity("oldmarket_visit");
            typeof(GameSession).GetProperty("CurrentPlace").SetValue(s, s.City.GetPlace(def.VenueId));
            var state = s.CityPersonState(id);
            state.Route = null;
            state.LocationPlaceId = def.VenueId;
            var activity = new CityActivity { Id = "market", DefinitionId = def.Id, VenueId = def.VenueId,
                State = CityActivityPhase.Running, ServiceConfirmed = true, ServiceChoice = 0, MidApplied = true,
                Participants = new[] { new CityActivityParticipant { PersonId = id, Phase = CityParticipantPhase.Participating } } };
            var activities = (List<CityActivity>)typeof(GameSession).GetField("_cityActivities",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(s);
            activities.Add(activity);
            int topic = System.Array.IndexOf(def.Choices, "听旧设备故事");
            Assert.True(s.ChooseCityActivity(activity.Id, topic, out _));
            Assert.AreEqual(id, activity.MarketStorySpeaker);
            Assert.AreEqual("帮忙拍示范", GameSession.CityActivityChoiceText(def, topic.ToString(), activity.Copy().MarketStorySpeaker));
            Assert.AreEqual("听旧设备故事", GameSession.CityActivityChoiceText(def, topic.ToString()));
        }

        [Test]
        public void OriginalGamesStillWorkAfterOpeningTheBridge()
        {
            if (GameSession.FirstChapterTrial) Assert.Ignore("试玩版只开放旧塔。");
            using var seed = DistrictProgressionTests.Make();
            var save = seed.CreateSave();
            save.districtProgress.UnlockedTier = 3;
            using var s = GameSession.Load(seed.City, save);
            var residents = CityLifeCatalog.People.Where(p => GameSession.IsRomanceCandidate(p.Id)).ToArray();
            Assert.AreEqual(25, residents.Length);
            foreach (var person in residents)
            {
                var chapter = FriendChapter.For(person.Id);
                Assert.AreSame(chapter.Personal, s.FriendRouteOption(person.Id, 1), person.Id);
                Assert.AreSame(chapter.Work, s.FriendRouteOption(person.Id, 2), person.Id);
            }
        }

        [Test]
        public void EstablishedFriendsCanPassAndReconsiderWithoutBookingOrPaying()
        {
            using var s = DistrictProgressionTests.Make();
            s.Flags.Add("friends:handover");
            const string id = "res_coder";
            var chapter = FriendChapter.For(id);
            Assert.AreEqual(chapter.Opener, s.FriendChapterHint(id));
            Assert.NotNull(s.AnswerFriendChapter(id, chapter, 0, true));
            Assert.Null(s.FriendChapterHint(id));
            s.Clock.Restore(new GameDate(s.Clock.Today.TotalDays + 1), 660);
            Assert.NotNull(s.AnswerFriendChapter(id, chapter, 1, true));
            Assert.IsEmpty(s.CityActivities);
            long start = s.SuggestCityActivityStart("oldmarket_visit", id);
            Assert.Null(s.ScheduleCityActivityInvitation("oldmarket_visit", id, 0, false));
            Assert.AreSame(chapter.Personal, s.ChapterRoute(id));
            Assert.NotNull(s.ScheduleCityActivityInvitation("oldmarket_visit", id, start, false));
            Assert.AreSame(chapter.Work, s.ChapterRoute(id));
            Assert.Null(FriendChapter.For("landlady"));
        }
    }
}
