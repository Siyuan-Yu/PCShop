using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using UnityEngine;

namespace PCShopSell.Tests
{
    public sealed class PartnerDateTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        private static IEnumerable<TestCaseData> Routes()
        {
            foreach (var person in CityLifeCatalog.People.Where(p => GameSession.IsRomanceCandidate(p.Id)))
                for (int answer = 0; answer < 2; answer++)
                    yield return new TestCaseData(person.Id, answer).SetName("续约两章_" + person.Id + "_回答" + answer);
        }

        [TestCaseSource(nameof(Routes))]
        public void BothChaptersCommitOnlyAfterCompletionAndSurviveReload(string person, int answer)
        {
            using var s = DistrictProgressionTests.Make();
            typeof(GameSession).GetProperty("RomanceId").SetValue(s, person);
            s.Flags.Add("relationship-cg:" + person);
            s.Flags.Add("personal-moment:" + person + ":date:0");
            var definition = CityLifeCatalog.Activities.First(a => GameSession.LikesPersonalActivity(person, a.Id));
            var current = s.CityPersonState(person);
            Assert.NotNull(current, person);
            current.Route = null;
            current.LocationPlaceId = definition.VenueId;
            typeof(GameSession).GetProperty("CurrentPlace").SetValue(s, s.City.GetPlace(definition.VenueId));
            var activities = (List<CityActivity>)typeof(GameSession).GetField("_cityActivities", Hidden).GetValue(s);
            string previousRecall = null;
            for (int chapter = 0; chapter < 2; chapter++)
            {
                var activity = new CityActivity
                {
                    Id = "date-check-" + chapter, DefinitionId = definition.Id, VenueId = definition.VenueId,
                    State = CityActivityPhase.Running, EntryPaid = true,
                    Participants = new[] { new CityActivityParticipant { PersonId = person, Phase = CityParticipantPhase.Participating } }
                };
                activities.Add(activity);
                var offered = s.PartnerDate(activity);
                Assert.AreEqual(person, offered.PersonId);
                Assert.AreEqual(chapter, offered.Chapter);
                Assert.NotNull(offered.Scene);
                if (chapter > 0) Assert.AreEqual(previousRecall, offered.Recall);
                Assert.False(s.FinishPartnerDateScene(activity, person, chapter, 2, offered.Recall));
                Assert.False(s.FinishPartnerDateScene(activity, person, chapter, answer, "过期回忆"));
                Assert.True(s.FinishPartnerDateScene(activity, person, chapter, answer, offered.Recall));
                Assert.False(s.FinishPartnerDateScene(activity, person, chapter, answer, offered.Recall));
                Assert.AreEqual(chapter, s.PartnerDateMemories(person).Count(), "看完演出尚不能提交回忆");
                activity.State = CityActivityPhase.Interrupted;
                activity.RewardApplied = true;
                Commit(s, activity);
                Assert.AreEqual(chapter, s.PartnerDateMemories(person).Count(), "中断不提交");
                activity.State = CityActivityPhase.Completed;
                Commit(s, activity);
                Commit(s, activity);
                var memory = s.PartnerDateMemories(person).Single(m => m.Chapter == chapter);
                Assert.AreEqual(answer, memory.Choice);
                Assert.AreEqual(offered.Recall, memory.OpeningRecall);
                Assert.AreEqual(chapter + 1, s.PartnerDateMemories(person).Count(), "不能重复提交");
                previousRecall = memory.Scene.Reply(answer).Recall;
                using (var loaded = GameSession.Load(s.City, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave()))))
                {
                    var restored = loaded.PartnerDateMemories(person).Single(m => m.Chapter == chapter);
                    Assert.AreEqual(answer, restored.Choice);
                    Assert.AreEqual(offered.Recall, restored.OpeningRecall);
                    Assert.AreEqual(memory.Scene.Title, restored.Scene.Title);
                }
                activity.State = CityActivityPhase.Running;
                activity.Choices = new string[0];
                Assert.IsNull(s.PartnerDate(activity).Scene, "同一天不能接着消费下一章");
                activity.State = CityActivityPhase.Completed;
                s.Clock.Restore(new GameDate(s.Clock.Today.TotalDays + 1), 600);
            }
            Assert.IsNull(s.NextPartnerDateHint(person), "两章结束后没有第三章入口");
        }

        [TestCase(0, "sun")]
        [TestCase(1, "stars")]
        public void ReplayKeepsItsOwnClothVariant(int choice, string variant)
        {
            using var s = DistrictProgressionTests.Make();
            s.Flags.Add("personal-moment:keeper_phone:friend:" + choice);
            Assert.AreEqual(variant, s.PartnerDateVisualVariant("keeper_phone"));
            s.Flags.Add("partner-date-visual:keeper_phone:0:" + variant);
            s.Flags.Remove("personal-moment:keeper_phone:friend:" + choice);
            s.Flags.Add("personal-moment:keeper_phone:friend:" + (1 - choice));
            Assert.AreEqual(variant, s.PartnerDateReplayVariant("keeper_phone", 0));
        }

        private static void Commit(GameSession s, CityActivity activity) =>
            typeof(GameSession).GetMethod("CompletePartnerDate", Hidden).Invoke(s, new object[] { activity });
    }
}
