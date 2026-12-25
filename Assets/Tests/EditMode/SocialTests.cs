using System.Linq;
using NUnit.Framework;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Tests
{
    /// <summary>进货渠道上的固定人物：认识、折扣与额度、约会、行情消息。</summary>
    public class SocialTests
    {
        private const string Stall = "stall_cpu";

        private static GameSession Make(long cash = 30000, int minute = 10 * 60)
        {
            CityLayoutData data = GameSessionTests.Layout();
            data.places = data.places.Concat(new[]
            {
                new LayoutPlaceData { id = Stall, name = "李承业 CPU 档口", kind = "wholesaler", node = "mk", sells = "Cpu,Motherboard" },
            }).ToArray();
            var s = new GameSession(CityLayout.FromData(data), 7, Money.FromYuan(cash), GameTimestamp.From(new GameDate(0), minute));
            GameDate d = new GameDate(0);
            while (d.IsWeekend) d = d.AddDays(1);
            s.Clock.Restore(d, minute);
            return s;
        }

        private static PartDef CpuPart() => PartCatalog.All.First(p => p.Category == PartCategory.Cpu);

        private static GameSession MakeCitySocial()
        {
            var data=UnityEngine.JsonUtility.FromJson<CityLayoutData>(UnityEngine.Resources.Load<UnityEngine.TextAsset>("Data/city_layout").text);
            var s=new GameSession(CityLayout.FromData(data),7,Money.FromYuan(100000),GameTimestamp.From(new GameDate(5),10*60),false);
            s.EventsEnabled=false;s.MainShop.Sim.Settings.BaseCustomersPerHour=0;s.Time.SetSpeed(8);
            return s;
        }
        private static string _socialRouteTrace;
        private static long _socialTraceMinute=-1;
        private static void TraceSocialRoute(GameSession s)
        {
            if(_socialTraceMinute==s.Clock.Now.TotalMinutes)return;_socialTraceMinute=s.Clock.Now.TotalMinutes;
            var a=s.CityActivities.FirstOrDefault(x=>x.Active);if(a==null)return;
            _socialRouteTrace="minute="+s.Clock.Now.TotalMinutes+" start="+a.ScheduledStart+" activity="+a.State+" "+
                string.Join("; ",a.Participants.Select(x=>
                {
                    var p=s.CityPersonState(x.PersonId);return x.PersonId+" phase="+x.Phase+" selected="+x.TravelTransport+
                        " place="+p?.LocationPlaceId+" task="+p?.Task+" activityId="+p?.ActivityId+" route="+p?.Route?.TargetPlaceId+
                        " arrival="+p?.Route?.ArriveMinute+" mode="+p?.Route?.Transport;
                }));
        }
        private static void AdvanceSocial(GameSession s,int minutes)
        {
            for(int i=0;i<minutes;i++){TraceSocialRoute(s);s.Player.Hunger=100;s.Player.Energy=100;s.AdvanceClock(1);}
        }
        private static void StepSocial(GameSession s)
        {TraceSocialRoute(s);s.Player.Hunger=100;s.Player.Energy=100;s.Tick(.025);}
        private static CityActivity MigrateLegacyInvite(GameSession s)
        {
            s.Meet(Npcs.Li,90);Assert.IsTrue(ForceInvite(s,Npcs.Li,OutingSlot.Evening));
            AdvanceSocial(s,1);
            return s.CityActivities.Single(a=>a.SourceId!=null&&a.SourceId.StartsWith("legacy_appointment:"+Npcs.Li+":"));
        }

        private static void GoToStall(GameSession s) => GameSessionTests.Teleport(s, Stall);

        [Test]
        public void StartingContactsAndFirstConversationDetermineWhoCanSendInvitations()
        {
            using var s = MakeCitySocial();
            CollectionAssert.AreEquivalent(new[] { "res_coder", Npcs.Lin, Npcs.Jie, Npcs.Landlady, "res_cook", "res_grandpa", "life_cousin", "life_chef" },
                s.SavedConversationContacts().Select(contact => contact.Id).ToArray());
            var contactCheck = typeof(GameSession).GetMethod("HasIncomingInvitationContact",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            bool HasInviter(string eventId) => (bool)contactCheck.Invoke(s, new object[] { eventId });
            Assert.IsTrue(HasInviter("friend_meal"));
            const string hostId = "life_golfer";
            Assert.IsFalse(HasInviter("act_golf_golfer"));
            s.Flags.Add("heard:" + hostId);
            Assert.IsFalse(HasInviter("act_golf_golfer"));
            var host = s.CityPersonState(hostId);
            host.Route = null;
            host.LocationPlaceId = s.CurrentPlace.Id;
            Assert.IsNotEmpty(s.CasualConversation(hostId));
            Assert.IsTrue(HasInviter("act_golf_golfer"));
            Assert.That(s.CityInviteBlocker(hostId), Does.Contain("熟悉度 10"));
        }

        [Test]
        public void EnteringOwnersStallOnlyMakesYouFamiliarUntilFirstConversation()
        {
            GameSession s = Make();
            string popup = null;
            s.Popup += (title, body) => popup = title;
            Assert.IsFalse(s.IsMet(Npcs.Li));
            GoToStall(s);
            Assert.IsFalse(s.IsMet(Npcs.Li), "进了档口、买了东西也不会自动有联系方式");
            Assert.AreEqual(10, s.Relation(Npcs.Li), "只是脸熟");
            Assert.IsNull(popup, "没有弹“认识了”");
            Place stall = s.City.GetPlace(Stall);
            s.BuyAtStall(stall, CpuPart(), 1);
            Assert.IsFalse(s.IsMet(Npcs.Li), "买东西不会存联系方式");

            var owner = s.CityPersonState(Npcs.Li);
            owner.Route = null;
            owner.LocationPlaceId = s.CurrentPlace.Id;
            Assert.IsNotEmpty(s.CasualConversation(Npcs.Li));
            Assert.IsTrue(s.IsMet(Npcs.Li));
            Assert.AreEqual(10, s.Relation(Npcs.Li));
            Assert.IsTrue(s.SavedConversationContacts().Any(c => c.Id == Npcs.Li));
        }

        [Test]
        public void Owner_IsFoundByStallId()
        {
            Assert.AreEqual(Npcs.Li, Npcs.OwnerOf("stall_cpu").Id);
            Assert.AreEqual(Npcs.Wang, Npcs.OwnerOf("stall_gpu").Id);
            Assert.AreEqual(Npcs.Qian, Npcs.OwnerOf("stall_mem").Id);
            Assert.AreEqual(Npcs.Sun, Npcs.OwnerOf("stall_psu").Id);
            Assert.IsNull(Npcs.OwnerOf("nope"));
        }

        [Test]
        public void HigherRelation_GivesCheaperPrice()
        {
            GameSession s = Make();
            GoToStall(s);
            Place stall = s.City.GetPlace(Stall);
            Money strangers = s.StallPrice(stall, CpuPart());
            s.AddRelation(Npcs.Li, 90);
            Money friends = s.StallPrice(stall, CpuPart());
            Assert.Less(friends.Cents, strangers.Cents);
            Assert.AreEqual(0.06, NpcPerks.OwnerDiscount(s.Relation(Npcs.Li)), 1e-9);
        }

        [Test]
        public void MerchantModelStock_LimitsDailyPurchase_AndDoesNotGrowWithRelation()
        {
            GameSession s = Make(200000);
            GoToStall(s);
            Place stall = s.City.GetPlace(Stall);
            PartDef cpu = CpuPart();
            int limit=s.SupplierCapacity(stall.Id,cpu.Id);Assert.AreEqual(limit,s.StallRemaining(stall,cpu));
            Assert.IsFalse(s.BuyAtStall(stall, cpu, limit+1), "超出库存不能买");
            Assert.AreEqual(0, s.StallBoughtToday(stall, cpu));

            Assert.IsTrue(s.BuyAtStall(stall, cpu, 2));
            Assert.AreEqual(limit-2, s.StallRemaining(stall, cpu));
            Assert.IsFalse(s.BuyAtStall(stall, cpu, limit-1));

            s.AddRelation(Npcs.Li, 60);
            Assert.AreEqual(limit,s.SupplierCapacity(stall.Id,cpu.Id),"交情不增加物理库存");

            s.Clock.Restore(s.Clock.Today.AddDays(1), 10 * 60);
            Assert.AreEqual(limit, s.StallRemaining(stall, cpu), "第二天库存重置");
        }

        [Test]
        public void Invite_NeedsEnoughRelation_AndMeeting()
        {
            GameSession s = Make();
            Assert.IsNotNull(s.InviteBlocker(Npcs.Li, OutingSlot.Evening), "没认识");
            s.Meet(Npcs.Li, 5);
            Assert.IsNotNull(s.InviteBlocker(Npcs.Li, OutingSlot.Evening), "交情不够");
            s.AddRelation(Npcs.Li, 30);
            Assert.IsNull(s.InviteBlocker(Npcs.Li, OutingSlot.Evening));
        }

        [Test]
        public void NextSlotDate_EveningAndWeekend()
        {
            GameSession s = Make(minute: 10 * 60);
            Assert.AreEqual(s.Clock.Today, s.NextSlotDate(OutingSlot.Evening));
            s.Clock.Restore(s.Clock.Today, 18 * 60);
            Assert.AreEqual(s.Clock.Today.AddDays(1), s.NextSlotDate(OutingSlot.Evening), "太晚了约明晚");
            Assert.IsTrue(s.NextSlotDate(OutingSlot.Weekend).IsWeekend);
        }

        private static bool ForceInvite(GameSession s, string id, OutingSlot slot)
        {
            for (int i = 0; i < 30; i++)
            {
                if (s.Invite(id, slot)) return true;
                s.Clock.Restore(s.Clock.Today.AddDays(1), 10 * 60);
            }
            return false;
        }

        [Test]
        public void Appointment_TravelDoesNotGrantRelationAndDinnerSettlesAfterChoosingService()
        {
            using(var s=MakeCitySocial())
            {
                var before=s.Ledger.Balance;var a=MigrateLegacyInvite(s);int relation=s.Relation(Npcs.Li);
                Assert.AreEqual(1,s.Appointments.Count);Assert.IsNotNull(s.InviteBlocker(Npcs.Li,OutingSlot.Evening));
                Assert.AreEqual(before,s.Ledger.Balance);Assert.AreEqual(90,relation);Assert.IsNull(s.PendingEvent,"No instant date event bypasses the city activity");
                var venue=s.City.GetPlace(a.VenueId);
                long departure=a.ScheduledStart-s.CityTravelMinutes(venue)-15;
                AdvanceSocial(s,(int)System.Math.Max(0,departure-s.Clock.Now.TotalMinutes));
                long minuteBefore=s.Clock.Now.TotalMinutes;
                Assert.IsTrue(s.GoToCityActivity(a.Id));Assert.AreNotEqual(venue,s.CurrentPlace,"Accepting does not teleport to the meal");
                for(int i=0;i<20000&&s.CurrentPlace!=venue&&a.Active;i++)StepSocial(s);
                Assert.AreEqual(venue, s.CurrentPlace, _socialRouteTrace);
                Assert.False(a.EntryPaid, "抵达餐馆不应该替玩家点菜");
                Assert.AreEqual(relation, s.Relation(Npcs.Li), "仅到场不应增加交情");
                Assert.True(s.SelectVenueService(a.DefinitionId, 0, a.Id), s.VenueServiceBlocker(a.DefinitionId, 0, a.Id));
                StepSocial(s);
                Assert.AreEqual(CityActivityPhase.Running,a.State,a.EndReason+" | "+_socialRouteTrace);Assert.AreEqual(venue,s.CurrentPlace);
                Assert.AreEqual(relation, a.Participants.Single().RelationBefore, "用餐应从见面前的交情开始结算");
                var participant=a.Participants.Single();Assert.IsTrue(participant.TravelTransportChosen);
                var saved=s.CreateSave();
                using(var restored=GameSession.Load(s.City,UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(saved))))
                {
                    var loaded=restored.CityActivities.Single(x=>x.Id==a.Id).Participants.Single();
                    Assert.IsTrue(loaded.TravelTransportChosen);Assert.AreEqual(participant.TravelTransport,loaded.TravelTransport,"Chosen transport survives an active-activity save");
                }
                Assert.AreEqual(0, a.ServiceChoice);
                Assert.IsTrue(s.FinishManualCityActivity(a.Id));
                Assert.AreEqual(CityActivityPhase.Completed,a.State,a.EndReason);Assert.Greater(s.Relation(Npcs.Li),relation);
                Assert.Less(s.Ledger.Balance.Cents,before.Cents);Assert.Greater(s.Clock.Now.TotalMinutes,minuteBefore);
                Assert.AreEqual(1,s.Ledger.Entries.Count(e=>e.SourceEventId==a.Id+":entry"));
                Assert.AreEqual(0,s.Appointments.Count);Assert.IsNull(s.PendingEvent);Assert.AreEqual(venue,s.CurrentPlace,"Finishing leaves the player at the actual venue");
                Assert.IsNotNull(s.InviteBlocker(Npcs.Li,OutingSlot.Evening));
            }
        }

        [Test]
        public void LikedActivity_GivesMoreRelation()
        {
            // 李承业最爱钓鱼；同样的魅力下，钓鱼的收益比同价位其它周末活动高。
            ActivityDef fishing = Activities.Get(Activities.Fishing);
            Assert.AreEqual(Activities.Fishing, Npcs.Get(Npcs.Li).Likes);
            Assert.Greater(fishing.BaseGain * 1.5, Activities.Get(Activities.MarketWalk).BaseGain);
        }

        [Test]
        public void AnAcceptedAppointmentCannotBeCancelledBeforeArrival()
        {
            using(var s=MakeCitySocial())
            {
                var a=MigrateLegacyInvite(s);int relation=s.Relation(Npcs.Li);var cash=s.Ledger.Balance;
                Assert.False(s.CancelCityActivity(a.Id));Assert.True(a.Active);
                Assert.AreEqual(relation,s.Relation(Npcs.Li));Assert.AreEqual(cash,s.Ledger.Balance);
                Assert.IsFalse(a.EntryPaid);Assert.IsFalse(a.RewardApplied);Assert.AreEqual(1,s.Appointments.Count);
            }
        }

        [Test]
        public void MissedAppointmentReducesRelationOnceWithoutChargingForTheMeal()
        {
            using(var s=MakeCitySocial())
            {
                var a=MigrateLegacyInvite(s);var cash=s.Ledger.Balance;int relation=s.Relation(Npcs.Li);
                AdvanceSocial(s,(int)(a.ScheduledStart+GameSession.CityArrivalWindowMinutes+1-s.Clock.Now.TotalMinutes));
                Assert.AreEqual(CityActivityPhase.NoShow,a.State,a.EndReason+" | "+_socialRouteTrace);Assert.AreEqual(0,s.Appointments.Count);
                Assert.AreEqual(relation-8,s.Relation(Npcs.Li));
                Assert.AreEqual(relation,a.Participants.Single().RelationBefore);
                Assert.AreEqual(relation-8,a.Participants.Single().RelationAfter);
                Assert.IsNotEmpty(a.SettlementSummary);
                Assert.IsFalse(a.NoShowNoticeRead);
                Assert.IsTrue(s.MemoriesOf(Npcs.Li).Any(m=>m.Text.Contains("未赴约")));
                Assert.AreEqual(cash,s.Ledger.Balance);Assert.IsFalse(a.EntryPaid);Assert.IsFalse(a.MealApplied);Assert.IsFalse(a.RewardApplied);
                AdvanceSocial(s,30);Assert.AreEqual(relation-8,s.Relation(Npcs.Li));Assert.AreEqual(cash,s.Ledger.Balance,"No replay on later ticks");
            }
        }

        [Test]
        public void AskForTip_NeedsRelation_CostsMoney_AndHasCooldown()
        {
            GameSession s = Make();
            Assert.IsNotNull(s.TipBlocker(Npcs.Li), "没认识");
            s.Meet(Npcs.Li, 5);
            Assert.IsNotNull(s.TipBlocker(Npcs.Li), "交情不够");
            s.AddRelation(Npcs.Li, 20);
            Assert.IsNotNull(s.TipBlocker(Npcs.Li), "没带烟");
            s.Backpack.AddGift(PCShopSell.Core.Home.Gifts.Cig, 1);
            Money before = s.Ledger.Balance;
            Assert.IsTrue(s.AskForTip(Npcs.Li));
            Assert.AreEqual(0, s.Backpack.CigaretteCount, "递出去一包烟");
            Assert.AreEqual(before.Cents, s.Ledger.Balance.Cents);
            Assert.AreEqual(1, s.Tips.Count);
            Assert.IsFalse(s.AskForTip(Npcs.Li), "冷却中");
            Assert.IsNotNull(s.TipBlocker(Npcs.Zhang), "张绍文不爱聊这个");
        }

        [Test]
        public void Tip_IsResolvedAfterFiveDays_AndCounted()
        {
            GameSession s = Make();
            s.Meet(Npcs.Li, 30);
            s.Backpack.AddGift(PCShopSell.Core.Home.Gifts.Cig, 1);
            s.AskForTip(Npcs.Li);
            Assert.AreEqual(TipOutcome.Pending, s.Tips[0].Outcome);
            for (int i = 0; i < GameSession.TipResolveDays + 1; i++)
            {
                s.Clock.Restore(s.Clock.Today, 23 * 60 + 30);
                s.AdvanceClock(60);
            }
            Assert.AreNotEqual(TipOutcome.Pending, s.Tips[0].Outcome);
            Assert.AreEqual(1, s.TipsRight(Npcs.Li) + s.TipsWrong(Npcs.Li));
        }

        [Test]
        public void TipTruthChance_RisesWithRelation_AndDiffersBetweenPeople()
        {
            GameSession s = Make();
            s.Meet(Npcs.Li, 10);
            s.Meet(Npcs.Wang, 10);
            Assert.Greater(s.TipTruthChance(Npcs.Get(Npcs.Li)), s.TipTruthChance(Npcs.Get(Npcs.Wang)));
            double before = s.TipTruthChance(Npcs.Get(Npcs.Li));
            s.AddRelation(Npcs.Li, 50);
            Assert.Greater(s.TipTruthChance(Npcs.Get(Npcs.Li)), before);
            Assert.LessOrEqual(s.TipTruthChance(Npcs.Get(Npcs.Li)), 0.95);
        }

        [Test]
        public void MarketShock_MovesCategoryPrice_ThenFades()
        {
            GameSession s = Make();
            s.Market.OutlookEnabled = false;
            s.Market.RestoreBias(new double[6], new (int day, PartCategory category, double delta)[0]);
            double start = s.Market.Index(PartCategory.Cpu);
            s.Market.ScheduleShock(s.Clock.Today.AddDays(1), PartCategory.Cpu, 0.15);
            s.Clock.Restore(s.Clock.Today.AddDays(1), 23 * 60 + 30);
            s.AdvanceClock(60);
            double peak = s.Market.Index(PartCategory.Cpu);
            Assert.AreEqual(0.15, s.Market.BiasOf(PartCategory.Cpu), 1e-9);
            for (int i = 0; i < 15; i++)
            {
                s.Clock.Restore(s.Clock.Today, 23 * 60 + 30);
                s.AdvanceClock(60);
            }
            Assert.Less(s.Market.BiasOf(PartCategory.Cpu), 0.05, "冲击会逐渐消退");
            Assert.AreNotEqual(start, peak);
        }

        [Test]
        public void SaveLoad_KeepsSocialState()
        {
            GameSession s = Make();
            GoToStall(s);
            Place stall = s.City.GetPlace(Stall);
            var owner = s.CityPersonState(Npcs.Li);
            owner.Route = null;
            owner.LocationPlaceId = s.CurrentPlace.Id;
            s.CasualConversation(Npcs.Li);
            Assert.IsTrue(s.IsMet(Npcs.Li));
            s.AddRelation(Npcs.Li, 80);
            s.BuyAtStall(stall, CpuPart(), 3);
            s.Backpack.AddGift(PCShopSell.Core.Home.Gifts.Cig, 1);
            s.AskForTip(Npcs.Li);
            s.Leave();
            Assert.IsTrue(ForceInvite(s, Npcs.Li, OutingSlot.Weekend));
            s.Market.ScheduleShock(s.Clock.Today.AddDays(2), PartCategory.Gpu, 0.12);

            SaveData d = s.CreateSave();
            string json = UnityEngine.JsonUtility.ToJson(d);
            GameSession l = GameSession.Load(s.City, UnityEngine.JsonUtility.FromJson<SaveData>(json));

            Assert.AreEqual(s.Relation(Npcs.Li), l.Relation(Npcs.Li));
            Assert.AreEqual(1, l.Appointments.Count);
            Assert.AreEqual(s.Appointments[0].Day, l.Appointments[0].Day);
            Assert.AreEqual(OutingSlot.Weekend, l.Appointments[0].Slot);
            Assert.AreEqual(1, l.Tips.Count);
            Assert.AreEqual(s.Tips[0].Category, l.Tips[0].Category);
            Assert.AreEqual(s.StallBoughtToday(stall, CpuPart()), l.StallBoughtToday(l.City.GetPlace(Stall), CpuPart()));
            Assert.AreEqual(s.Market.PendingShocks.Count, l.Market.PendingShocks.Count);
            foreach (PartCategory c in PartCatalog.Categories)
                Assert.AreEqual(s.Market.Index(c), l.Market.Index(c), 1e-9);
        }

        [Test]
        public void OldSaves_WithoutSocialData_StillLoad()
        {
            GameSession s = Make();
            SaveData d = s.CreateSave();
            d.social = null;
            GameSession l = GameSession.Load(s.City, d);
            Assert.AreEqual(0, l.Appointments.Count);
            Assert.AreEqual(0, l.Tips.Count);
        }

        // ---------- 点人物后的交谈选项 ----------

        [Test]
        public void SmallTalk_OncePerDay_GainsRelation_WithoutSkippingTime()
        {
            GameSession s = Make();
            Assert.IsNotNull(s.SmallTalkBlocker(Npcs.Li), "没认识不能聊");
            s.Meet(Npcs.Li, 20);
            Assert.IsNull(s.SmallTalkBlocker(Npcs.Li));
            double before = s.Relation(Npcs.Li);
            GameTimestamp t0 = s.Clock.Now;
            string line = s.SmallTalk(Npcs.Li);
            Assert.IsNotEmpty(line);
            Assert.AreEqual(t0.TotalMinutes, s.Clock.Now.TotalMinutes);
            Assert.AreEqual(before + System.Math.Floor(NpcTalk.SmallTalkGain), s.Relation(Npcs.Li));
            Assert.AreEqual("今天聊过了", s.SmallTalkBlocker(Npcs.Li));
            Assert.IsNull(s.SmallTalk(Npcs.Li));
            s.AdvanceClock(24 * 60);
            Assert.IsNull(s.SmallTalkBlocker(Npcs.Li));
            Assert.IsNotEmpty(s.SmallTalk(Npcs.Li));
            Assert.AreEqual(before + System.Math.Floor(NpcTalk.SmallTalkGain * 2), s.Relation(Npcs.Li), "不足一点的交情应保留到次日");
        }

        [Test]
        public void SmallTalk_StopsGainingAtTheCap()
        {
            GameSession s = Make();
            s.Meet(Npcs.Li, NpcTalk.SmallTalkMaxRelation);
            int rel = s.Relation(Npcs.Li);
            s.SmallTalk(Npcs.Li);
            Assert.AreEqual(rel, s.Relation(Npcs.Li));
        }

        [Test]
        public void LifeTalk_UnlocksChapterByChapter_WithRelation()
        {
            GameSession s = Make();
            s.Meet(Npcs.Li, 20);
            StringAssert.Contains("30", s.LifeBlocker(Npcs.Li));
            Assert.IsNull(s.LifeTalk(Npcs.Li));

            s.AddRelation(Npcs.Li, 10);
            Assert.IsNull(s.LifeBlocker(Npcs.Li));
            string story = s.LifeTalk(Npcs.Li);
            Assert.AreEqual(NpcTalk.LifeStory(Npcs.Li, 0), story);
            Assert.AreEqual(1, s.LifeChaptersHeard(Npcs.Li));
            // 第二天交情不到 50，不肯讲下一段
            s.AdvanceClock(24 * 60);
            StringAssert.Contains("50", s.LifeBlocker(Npcs.Li));
            s.AddRelation(Npcs.Li, 30);
            Assert.AreEqual(NpcTalk.LifeStory(Npcs.Li, 1), s.LifeTalk(Npcs.Li));
            s.AdvanceClock(24 * 60);
            s.AddRelation(Npcs.Li, 30);
            Assert.AreEqual(NpcTalk.LifeStory(Npcs.Li, 2), s.LifeTalk(Npcs.Li));
            s.AdvanceClock(24 * 60);
            s.AddRelation(Npcs.Li, 30);
            Assert.AreEqual("他的故事你都听过了", s.LifeBlocker(Npcs.Li));
        }

        [Test]
        public void EveryNpc_HasSmallTalkAndThreeLifeChapters()
        {
            foreach (NpcDef n in Npcs.All)
            {
                for (int d = 0; d < 4; d++) Assert.IsNotEmpty(NpcTalk.SmallTalkLine(n.Id, d), n.Id);
                for (int c = 0; c < NpcTalk.LifeChapterTotal; c++) Assert.IsNotNull(NpcTalk.LifeStory(n.Id, c), n.Id + c);
            }
        }

        [Test]
        public void Insider_UnlocksAtThirtyWithoutCigarettes_AndRespectsCooldown()
        {
            GameSession s = Make();
            s.Meet(Npcs.Li, 29);
            StringAssert.Contains("30", s.InsiderBlocker(Npcs.Li));
            Assert.IsNull(s.AskInsider(Npcs.Li));

            s.AddRelation(Npcs.Li, 1);
            Assert.IsNull(s.InsiderBlocker(Npcs.Li), "不用带烟");
            int shocksBefore = s.Market.PendingShocks.Count;
            string text = s.AskInsider(Npcs.Li);
            Assert.IsNotEmpty(text);
            Assert.AreEqual(shocksBefore, s.Market.PendingShocks.Count, "询问消息不能制造行情");
            Assert.AreEqual(1, s.Tips.Count);
            StringAssert.Contains("天后再问", s.InsiderBlocker(Npcs.Li));

            s.Meet(Npcs.Zhang, 90);
            Assert.AreEqual("他不爱聊这个", s.InsiderBlocker(Npcs.Zhang));
        }

        [Test]
        public void TalkProgress_SurvivesSaveAndLoad()
        {
            GameSession s = Make();
            s.Meet(Npcs.Li, 60);
            s.SmallTalk(Npcs.Li);
            s.LifeTalk(Npcs.Li);
            s.AskInsider(Npcs.Li);
            GameSession l = GameSession.Load(s.City, s.CreateSave());
            Assert.AreEqual("今天聊过了", l.SmallTalkBlocker(Npcs.Li));
            Assert.AreEqual(1, l.LifeChaptersHeard(Npcs.Li));
            Assert.IsNotNull(l.InsiderBlocker(Npcs.Li));
        }

        // ---------- 店里的人：店员接待，老板交情够了才见得到 ----------

        [Test]
        public void StallRoster_ClerkGreets_BossNeedsRelation()
        {
            GameSession s = Make();
            PlaceRoster r = Rosters.For(s.City.GetPlace(Stall));
            Assert.IsNotNull(r);
            Assert.AreEqual("staff_cpu", r.Greeter.Id);
            Assert.AreEqual(Npcs.Li, r.BossNpcId);
            Assert.AreEqual(Rosters.StallBossGate, r.BossGate);

            Assert.IsFalse(s.BossReachable(r), "交情不够，老板不出来");
            Assert.IsNull(s.StaffBossBlocker(r), "不用先存联系方式，直接找店员聊老板");
            Assert.IsFalse(s.IsMet(Npcs.Li));
            s.AddRelation(Npcs.Li, 10);
            Assert.IsFalse(s.BossReachable(r), "交情不够，老板不出来");
            Assert.IsNull(s.StaffBossBlocker(r));

            int before = s.Relation(Npcs.Li);
            StringAssert.Contains("李承业", s.AskStaffAboutBoss(r));
            Assert.AreEqual("今天问过了", s.StaffBossBlocker(r));
            Assert.IsNull(s.AskStaffAboutBoss(r));

            for (int i = 0; i < 6 && !s.BossReachable(r); i++)
            {
                s.AdvanceClock(24 * 60);
                s.AskStaffAboutBoss(r);
            }
            Assert.IsTrue(s.BossReachable(r), "跟店员聊几天，老板肯见了");
            Assert.Greater(s.Relation(Npcs.Li), before);
            StringAssert.Contains("直接找他", s.StaffBossBlocker(r));
        }

        [Test]
        public void Roster_NullForNoPlace_AndEveryStallHasClerk()
        {
            Assert.IsNull(Rosters.For(null));
            foreach (string id in new[] { Stalls.Cpu, Stalls.Gpu, Stalls.Memory, Stalls.PowerCase })
            {
                Assert.IsNotNull(Npcs.OwnerOf(id), id);
            }
            Assert.IsNotEmpty(Rosters.CpuClerk.LineFor(5));
            Assert.IsNotEmpty(Rosters.GpuClerk.LineFor(-1));
        }

        [Test]
        public void StaffTalkProgress_SurvivesSaveAndLoad()
        {
            GameSession s = Make();
            PlaceRoster r = Rosters.For(s.City.GetPlace(Stall));
            s.Meet(Npcs.Li, 10);
            s.AskStaffAboutBoss(r);
            GameSession l = GameSession.Load(s.City, s.CreateSave());
            Assert.AreEqual("今天问过了", l.StaffBossBlocker(r));
        }

        // ---------- 店员的熟络度 ----------

        [Test]
        public void StaffChat_OncePerDay_RaisesRapportUpToCap()
        {
            GameSession s = Make();
            StaffDef c = Rosters.CpuClerk;
            Assert.AreEqual(0, s.StaffRapport(c.Id));
            StringAssert.Contains("许慧", s.StaffChat(c));
            Assert.AreEqual(1, s.StaffRapport(c.Id));
            Assert.AreEqual("今天聊过了", s.StaffChatBlocker(c.Id));
            Assert.IsNull(s.StaffChat(c));
            for (int i = 0; i < 40; i++) { s.AdvanceClock(24 * 60); s.StaffChat(c); }
            Assert.LessOrEqual(s.StaffRapport(c.Id), StaffTalk.ChatMaxRapport + 1, "光闲聊涨到 40 就停");
        }

        [Test]
        public void StaffGift_NeedsGiftInBackpack_NoMoneyDebited_AndHasCooldown()
        {
            GameSession s = Make(cash: 1000);
            StaffDef c = Rosters.CpuClerk;
            StringAssert.Contains("背包里没有", s.StaffGiftBlocker(c.Id), "没买东西不能送");
            Assert.IsFalse(s.GiveStaffGift(c, Gifts.Soda));
            s.Backpack.AddGift(Gifts.Soda, 2);
            Money before = s.Ledger.Balance;
            Assert.IsTrue(s.GiveStaffGift(c, Gifts.Soda));
            Assert.AreEqual(before, s.Ledger.Balance, "送礼不扣钱，送的是背包里买好的东西");
            Assert.AreEqual(1, s.Backpack.GiftCount(Gifts.Soda));
            Assert.GreaterOrEqual(s.StaffRapport(c.Id), 2);
            Assert.IsNotNull(s.StaffGiftBlocker(c.Id));
            Assert.IsFalse(s.GiveStaffGift(c, Gifts.Soda));
            // This checks a calendar cooldown, not a three-day continuous awake action.
            s.Clock.Restore(s.Clock.Today.AddDays(StaffTalk.GiftCooldownDays),s.Clock.MinuteOfDay);
            Assert.IsNull(s.StaffGiftBlocker(c.Id));
            s.Backpack.AddGift(Gifts.VisitHamper, 1);
            int r0 = s.StaffRapport(c.Id);
            Assert.IsTrue(s.GiveStaffGift(c, Gifts.VisitHamper));
            Assert.GreaterOrEqual(s.StaffRapport(c.Id) - r0, 9, "贵的礼涨得多");
        }

        [Test]
        public void StaffStories_UnlockWithRapport_AndEveryStaffHasThree()
        {
            foreach (StaffDef st in Rosters.All)
            {
                Assert.AreEqual(3, Rosters.StoriesOf(st.Id)?.Length, st.Id);
                Assert.AreSame(st, Rosters.Get(st.Id));
            }
            GameSession s = Make(cash: 100000);
            StaffDef c = Rosters.GpuClerk;
            StringAssert.Contains("解锁", s.StaffStoryBlocker(c.Id));
            for (int i = 0; i < 12; i++) { s.AdvanceClock(24 * 60); s.StaffChat(c); s.Backpack.AddGift(Gifts.Snack, 1); s.GiveStaffGift(c, Gifts.Snack); }
            Assert.GreaterOrEqual(s.StaffRapport(c.Id), StaffTalk.StoryUnlock[0]);
            Assert.IsNull(s.StaffStoryBlocker(c.Id));
            Assert.IsNotEmpty(s.StaffStory(c));
            Assert.AreEqual(1, s.StaffStoriesHeard(c.Id));
            Assert.AreEqual("今天聊过了", s.StaffStoryBlocker(c.Id));
        }

        [Test]
        public void StaffRapport_SurvivesSave_AndMakesBossTalkWorthMore()
        {
            GameSession s = Make(cash: 100000);
            PlaceRoster r = Rosters.For(s.City.GetPlace(Stall));
            s.Meet(Npcs.Li, 10);
            for (int i = 0; i < 25; i++) { s.AdvanceClock(24 * 60); s.StaffChat(r.Greeter); s.Backpack.AddGift(Gifts.Snack, 1); s.GiveStaffGift(r.Greeter, Gifts.Snack); }
            int rapport = s.StaffRapport(r.Greeter.Id);
            Assert.GreaterOrEqual(rapport, 30);
            GameSession l = GameSession.Load(s.City, s.CreateSave());
            Assert.AreEqual(rapport, l.StaffRapport(r.Greeter.Id));
            Assert.AreEqual("今天聊过了", l.StaffChatBlocker(r.Greeter.Id));

            int before = s.Relation(Npcs.Li);
            s.AdvanceClock(24 * 60);
            s.AskStaffAboutBoss(r);
            Assert.GreaterOrEqual(s.Relation(Npcs.Li) - before, 1, "熟络之后替你说话更有分量");
        }

        [Test]
        public void Roster_ExtraStaffShareTheTier()
        {
            var phone = new Place("phone", "手机店", PlaceKind.Shop, "mk", business: GameSession.PhoneBusiness);
            Assert.AreSame(Rosters.PhoneApprentice, Rosters.For(phone).Others.Single());
            var counter = new Place(Stalls.Gpu, "电子柜台", PlaceKind.Wholesaler, "mk", model: "electronics_counter");
            Assert.AreEqual(Npcs.Li, Rosters.For(counter).BossNpcId);
            Assert.AreEqual(0, Rosters.For(MakePlace(Stalls.Cpu)).Others.Length);
        }

        private static Place MakePlace(string id) => new Place(id, id, PlaceKind.Wholesaler, "mk");
    }
}
