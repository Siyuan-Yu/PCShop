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

        private static void Share(GameSession s, string id, string game, double progress = 1, bool participated = true, bool acted = false)
        {
            var def = CityLifeCatalog.Activity(game);
            var state = s.CityPersonState(id);
            state.Route = null;
            state.LocationPlaceId = def.VenueId;
            typeof(GameSession).GetProperty("CurrentPlace").SetValue(s, s.City.GetPlace(def.VenueId));
            var activity = new CityActivity
            {
                // Practice results survive reloading and are keyed by appointment, not by sport.
                Id = $"finished-{game}-{s.Clock.Now.TotalMinutes}", DefinitionId = def.LogicalId ?? def.Id, ServiceDefinitionId = def.Id,
                VenueId = def.VenueId, State = CityActivityPhase.Completed, RewardApplied = true,
                HasPartialSettlement = progress < 1, PartialSettlementProgress = progress,
                WalkHits = acted && game == "hike" ? GameSession.WalkGoal(s.NextWalk(id).Game) : 0, TablePlayed = acted && game == "dinner",
                KaraokeSang = acted && game == "ktv", KaraokeAccuracy = acted && game == "ktv" ? .5 : 0, ServiceChoice = 0,
                Participants = new[] { new CityActivityParticipant { PersonId = id, Phase = CityParticipantPhase.Participating } }
            };
            if (acted)
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                if (game == "oldmarket_visit")
                {
                    var item = s.VenueSpecialty(id,game);
                    activity.StallPlay = item.Play;
                    activity.StallEncore = item.Encore;
                    Assert.AreEqual(item.Play,activity.Copy().StallPlay);
                }
                if (game == CityLifeCatalog.FootballPenaltyId)
                    typeof(CityActivity).GetField("DuelFinished",flags).SetValue(activity,true);
                if (game == "fishing")
                    typeof(GameSession).GetField("_fishing",flags).SetValue(s,new FishingState { ActivityId=activity.Id, Casts=1 });
                if (game == "golf_pass_2h")
                    ((List<OnsitePlayState>)typeof(GameSession).GetField("_onsitePlays",flags).GetValue(s))
                        .Add(new OnsitePlayState { ActivityId=activity.Id, Round=1 });
            }
            if (participated && s.OutingStory(activity, id) is { } story)
            {
                var activities = (List<CityActivity>)typeof(GameSession).GetField("_cityActivities",
                    BindingFlags.Instance | BindingFlags.NonPublic).GetValue(s);
                activity.State = CityActivityPhase.Running;
                activities.Add(activity);
                Assert.AreEqual(story.Scene, s.HearOutingStory(activity, id));
                activities.Remove(activity);
                activity.State = CityActivityPhase.Completed;
            }
            typeof(GameSession).GetMethod("RememberOuting", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(s, new object[] { activity, id });
        }

        private static IEnumerable<TestCaseData> Residents()
        {
            foreach (var person in CityLifeCatalog.People.Where(p => GameSession.IsRomanceCandidate(p.Id)))
                yield return new TestCaseData(person.Id);
        }

        [TestCaseSource(nameof(Residents))]
        public void LongFriendshipChangesLifeAndOnlyRecallsSharedOutings(string id)
        {
            using var s = DistrictProgressionTests.Make();
            s.Meet(id, 40);
            var start = s.Clock.Today;
            var chat = typeof(GameSession).GetMethod("LifeChat", BindingFlags.NonPublic | BindingFlags.Instance);
            string Read(GameSession game) => (string)chat.Invoke(game, new object[]{ id });
            Assert.IsNull(Read(s));
            var lines = new HashSet<string>();
            int phase = 0;
            foreach (int days in new[]{21, 45, 80})
            {
                phase++;
                s.Clock.Restore(start.AddDays(days), 660);
                string news = Read(s);
                Assert.IsNotEmpty(news, id);
                Assert.True(lines.Add(news), id);
                Assert.IsNull(Read(s));
                string game = s.FriendOutingPreference(id);
                Assert.NotNull(CityLifeCatalog.Activity(game), game);
                Share(s, id, game, .4);
                Assert.Zero(s.CreateSave().townFriends.Single(f => f.Person == id).LifeReplyDay);
                if (game is "hike" or "dinner" or "ktv")
                {
                    Share(s, id, game);
                    Assert.Zero(s.CreateSave().townFriends.Single(f => f.Person == id).LifeReplyDay,
                        "只到场没参与互动，不该编出共同经历");
                }
                Share(s, id, game, acted: true);
                Assert.AreEqual(phase, s.CreateSave().townFriends.Single(f => f.Person == id).SharedLife);
                Assert.IsNull(Read(s));
                s.Clock.Restore(s.Clock.Today.AddDays(1), 660);
                using var copy = Reload(s);
                var reply = Read(copy);
                Assert.IsNotEmpty(reply);
                Assert.True(lines.Add(reply));
                Assert.IsNull(Read(copy));
                Assert.AreEqual(reply, Read(s));
            }
        }

        [TestCaseSource(nameof(Residents))]
        public void RecurringActivitiesRememberParticipationAcrossSeasons(string id)
        {
            using var fresh = DistrictProgressionTests.Make();
            fresh.Meet(id, 40);
            var start = fresh.Clock.Today;
            void On(GameSession session, int elapsed) => session.Clock.Restore(start.AddDays(elapsed), 700);
            var chat = typeof(GameSession).GetMethod("LifeChat", BindingFlags.NonPublic | BindingFlags.Instance);
            string Read(GameSession session) => (string)chat.Invoke(session, new object[]{id});
            On(fresh, 112);
            string game = fresh.FriendOutingPreference(id);
            Assert.That(game, Is.EqualTo("hike").Or.EqualTo("dinner"));
            var rule = game == "hike" ? fresh.NextWalk(id).Rule : fresh.NextTable(id, game).Rule;
            Assert.AreNotEqual(GameSession.OutingRule.Classic, rule);
            using var skipped = Reload(fresh);
            Share(skipped, id, game);
            Share(fresh, id, game, acted: true);
            using var joined = Reload(fresh);
            On(joined, 113);
            if (game == "hike") Assert.AreNotEqual(rule, joined.NextWalk(id).Rule);
            Assert.IsNotEmpty(Read(joined));
            Assert.IsNull(Read(joined));
            On(skipped, 202);
            On(joined, 202);
            string casual = skipped.FriendOutingPreference(id);
            string special = joined.FriendOutingPreference(id);
            string first = skipped.RecentOutingTopic(id, casual);
            string second = joined.RecentOutingTopic(id, special);
            Assert.IsNotEmpty(first);
            Assert.IsNotEmpty(second);
            Assert.AreNotEqual(first, second);
            Share(joined, id, special, acted: true);
            using var yearTwo = Reload(joined);
            On(yearTwo, 390);
            Assert.IsNotEmpty(Read(yearTwo), "聚会的回信");
            string change = Read(yearTwo);
            Assert.IsNotEmpty(change, "第二年的定期聚点");
            Assert.AreNotEqual(change, Read(yearTwo));
            var topics = new HashSet<string>();
            for (int m = 0; m < 12; ++m)
            {
                On(yearTwo, 390 + m * GameDate.DaysPerMonth);
                var idea = yearTwo.FriendOutingPreference(id);
                string label = yearTwo.RecentOutingTopic(id, idea);
                Assert.IsNotEmpty(label);
                topics.Add(label);
            }
            Assert.GreaterOrEqual(topics.Count, 4);
        }

        [Test]
        public void GolfHostCanOnlyServeThePracticeTheyAttended()
        {
            using var s = DistrictProgressionTests.Make();
            const string id = "life_golfer";
            var range = s.City.GetPlace(CityLifeCatalog.GolfVenueId);
            var coach = s.CityPersonState(id);
            foreach (var other in s.PeopleInPlace(range.Id).Where(p => p.PersonId != id).ToList())
                other.LocationPlaceId = null;
            coach.Route = null;
            coach.LocationPlaceId = range.Id;
            coach.ActivityId = "practice";
            var pass = new CityActivity
            {
                Id = "practice", DefinitionId = "golf", ServiceDefinitionId = "golf_pass_2h", VenueId = range.Id,
                State = CityActivityPhase.Gathering,
                Participants = new[] { new CityActivityParticipant { PersonId=id, Phase=CityParticipantPhase.Waiting } }
            };
            Assert.IsNull(s.NpcVenueStaffingBlocker(range,pass));
            Assert.IsNotNull(s.NpcVenueStaffingBlocker(range));
            pass.Id = "other";
            Assert.IsNotNull(s.NpcVenueStaffingBlocker(range,pass));
            pass.Id = "practice";
            pass.Participants[0].Phase = CityParticipantPhase.Travelling;
            Assert.IsNotNull(s.NpcVenueStaffingBlocker(range,pass));
        }

        [Test]
        public void GolfSuggestionFollowsDistrictAccess()
        {
            using var s = DistrictProgressionTests.Make();
            const string partner = "life_golfer";
            s.Meet(partner,40);
            s.Clock.Restore(s.Clock.Today.AddDays(390),660);
            Assert.AreEqual("fishing", s.FriendOutingPreference(partner));
            var district = (DistrictProgress)typeof(GameSession).GetField("_district",BindingFlags.Instance | BindingFlags.NonPublic).GetValue(s);
            district.UnlockedTier = 3;
            Assert.AreEqual("golf_pass_2h", s.FriendOutingPreference(partner));
        }

        [TestCaseSource(nameof(Residents))]
        public void LaterYearsKeepTheActualOutingAfterSaving(string id)
        {
            using var s = DistrictProgressionTests.Make();
            s.Meet(id,40);
            var start = s.Clock.Today;
            var chat = typeof(GameSession).GetMethod("LifeChat", BindingFlags.Instance | BindingFlags.NonPublic);
            var lines = new HashSet<string>();
            var topics = new HashSet<string>();
            var district = (DistrictProgress)typeof(GameSession).GetField("_district",BindingFlags.Instance | BindingFlags.NonPublic).GetValue(s);
            district.UnlockedTier = 3;
            GameSession.ParkPlay original = GameSession.ParkPlay.None;
            foreach (int elapsed in new[] {390,540,750,1110})
            {
                s.Clock.Restore(start.AddDays(elapsed),660);
                var game = s.FriendOutingPreference(id);
                string topic = s.RecentOutingTopic(id,game);
                Assert.IsNotEmpty(topic);
                Assert.IsTrue(topics.Add(topic));
                string news = (string)chat.Invoke(s,new object[]{id});
                Assert.IsNotEmpty(news);
                Assert.IsTrue(lines.Add(news));
                if (elapsed == 390 || elapsed == 750)
                {
                    var offer = s.VenueSpecialty(id,game);
                    Assert.GreaterOrEqual(CityLifeCatalog.Activity(game).WalkInCapacity(0),2);
                    Assert.AreEqual(game=="hike",s.NextWalk(id).Game == GameSession.WalkGame.Personal);
                    if (game=="hike") Assert.AreEqual(offer.Play,s.NextWalk(id).Play);
                    if (game=="dinner") Assert.IsTrue(s.NextTable(id,game).Rule is GameSession.OutingRule.FoodColours
                        or GameSession.OutingRule.FoodCards or GameSession.OutingRule.LunchBox);
                    Assert.AreEqual(topic,offer.Title);
                    Assert.AreNotEqual(GameSession.ParkPlay.None,offer.Play);
                    if (elapsed == 390) original=offer.Play;
                    Assert.AreEqual(original,offer.Play);
                    Assert.AreEqual(elapsed == 750,offer.Encore);
                    using var left=Reload(s);
                    Share(left,id,game,acted:false);
                    left.Clock.Restore(start.AddDays(elapsed+1),660);
                    Assert.AreEqual(topic,left.RecentOutingTopic(id,game));
                    left.Clock.Restore(start.AddDays(elapsed+30),660);
                    Assert.AreEqual(topic,left.RecentOutingTopic(id,game));
                }
                Share(s,id,game,acted:true);
                using var copy=Reload(s);
                copy.Clock.Restore(start.AddDays(elapsed+1),660);
                string after=(string)chat.Invoke(copy,new object[]{id});
                Assert.IsNotEmpty(after);
                Assert.IsTrue(lines.Add(after));
                Assert.IsNull(copy.RecentOutingTopic(id,game));
                s.Clock.Restore(start.AddDays(elapsed+1),660);
                Assert.AreEqual(after,(string)chat.Invoke(s,new object[]{id}));
            }
        }

        [Test]
        public void RecentDestinationsSurviveAnotherOutingAndReload()
        {
            using var s = DistrictProgressionTests.Make();
            Share(s,"life_ming","park_walk");
            Share(s,"life_ming","ktv");
            using var loaded = Reload(s);
            var recent = typeof(GameSession).GetMethod("RecentSuggestion",BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.True((bool)recent.Invoke(loaded,new object[]{"park_walk"}));
            Assert.True((bool)recent.Invoke(loaded,new object[]{"ktv"}));
            Assert.False((bool)recent.Invoke(loaded,new object[]{"bar"}));
        }

        [TestCase("res_grandpa", "hike", GameSession.WalkGame.Pass, 3)]
        [TestCase("life_ming", "park_walk", GameSession.WalkGame.Plane, 2)]
        [TestCase("momo", "hike", GameSession.WalkGame.Bird, 1)]
        [TestCase("landlady", "park_walk", GameSession.WalkGame.Butterfly, 1)]
        public void OnlyTheActiveWalkingCompanionCanScore(string id, string walk, GameSession.WalkGame expected, int goal)
        {
            using var s = DistrictProgressionTests.Make();
            var park = CityLifeCatalog.Activity(walk);
            var friend = new CityActivityParticipant { PersonId = id, Phase = CityParticipantPhase.Travelling };
            var activity = new CityActivity
            {
                Id = "walk", DefinitionId = park.Id, VenueId = park.VenueId, State = CityActivityPhase.Running,
                Participants = new[] { friend }
            };
            typeof(GameSession).GetProperty("CurrentPlace").SetValue(s, s.City.GetPlace(park.VenueId));
            var activities = (List<CityActivity>)typeof(GameSession).GetField("_cityActivities",
                BindingFlags.Instance | BindingFlags.NonPublic).GetValue(s);
            activities.Add(activity);
            Assert.False(s.RecordWalkHit(activity, id));
            friend.Phase = CityParticipantPhase.Participating;
            Assert.AreEqual(expected, GameSession.WalkGameFor(GameSession.WalkPartner(activity)));
            Assert.False(s.RecordWalkHit(activity, "res_coder"));
            Assert.False(s.RecordWalkHit(activity.Copy(), id));
            for (int i = 0; i < goal; ++i) Assert.True(s.RecordWalkHit(activity, id));
            Assert.False(s.RecordWalkHit(activity, id));
            Assert.AreEqual(goal, activity.Copy().WalkHits);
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
            // 平常邀约一直可见，过早离开不能解锁章节。
            Assert.AreNotEqual(chapter.Opener, s.FriendChapterHint(id));
            Assert.Null(s.AnswerFriendChapter(id, chapter, answer, true));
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
            if (route.Game is "oldmarket_visit" or "park_walk" or "hike" or "dinner" or "ktv")
            {
                Share(pending, id, route.Game, participated: false);
                Assert.NotNull(pending.ChapterRoute(id));
                Assert.Null(pending.FriendChapterMemory(id));
                Assert.False(pending.CreateSave().townFriends.Single(f => f.Person == id).ChapterReferralDue);
            }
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

        [TestCaseSource(nameof(Routes))]
        public void ProjectFollowsTheChosenActionAndOnlyRemembersWhatWeDid(string id, int answer)
        {
            using var s = DistrictProgressionTests.Make();
            s.Meet(id, 35);
            Share(s,id,"park_walk");
            var chapter = FriendChapter.For(id);
            Assert.NotNull(s.AnswerFriendChapter(id,chapter,answer,true));
            var route = s.ChapterRoute(id);
            Share(s,id,route.Game);
            s.Clock.Restore(s.Clock.Today.AddDays(1),660);
            var report = s.CasualConversation(id,true);
            Assert.AreEqual(route.Later,report);
            var question = s.ProjectReply(id,report);
            Assert.NotNull(question);
            var before = s.Ledger.Balance;
            var scene = s.DecideProject(id,question,answer,true);
            Assert.NotNull(scene);
            Assert.Null(s.DecideProject(id,question,3-answer,true));
            Assert.AreEqual(before,s.Ledger.Balance);
            using var resumed = Reload(s);
            Assert.AreEqual(scene.Game,resumed.FriendOutingPreference(id));
            Assert.AreEqual(scene.Prompt,answer == 1 ? resumed.NextWalk(id).Prompt : resumed.NextTable(id,"dinner").Ask);
            Share(resumed,id,scene.Game);
            Assert.False(resumed.CreateSave().townFriends.Single(f => f.Person == id).HelpedProject);
            Share(resumed,id,scene.Game,acted:true);
            using var done = Reload(resumed);
            Assert.True(done.CreateSave().townFriends.Single(f => f.Person == id).HelpedProject);
            Assert.AreNotEqual(scene.Later,done.CasualConversation(id,true));
            done.Clock.Restore(done.Clock.Today.AddDays(1),660);
            Assert.AreEqual(scene.Later,done.CasualConversation(id,true));
            Assert.AreNotEqual(scene.Later,done.CasualConversation(id,true));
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
            Assert.AreNotEqual(chapter.Opener, s.FriendChapterHint(id));
            Assert.Null(s.AnswerFriendChapter(id, chapter, 1, true));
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
