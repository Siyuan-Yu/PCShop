using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;

namespace PCShopSell.Tests
{
    public sealed class OnsitePlayTests
    {
        private static GameSession Make()
        {
            using var f=DistrictProgressionTests.Make();using var first=new GameSession(f.City,1221,Money.FromYuan(1000000),GameTimestamp.From(new GameDate(42),660),false,true,true);first.Tick(0);
            var d=first.CreateSave();d.districtProgress=new DistrictProgress{UnlockedTier=3};var s=GameSession.Load(first.City,d);s.EventsEnabled=false;s.SetSmartphone(true);s.Player.Health=s.Player.Hunger=s.Player.Energy=100;s.MainShop.Sim.Settings.BaseCustomersPerHour=0;s.MainShop.Sim.NotFitted=false;s.MainShop.Sim.SetHours(0,1440);return s;
        }
        private static void At(GameSession s,string id){s.StopTrip();typeof(GameSession).GetProperty("CurrentPlace").SetValue(s,id==null?null:s.City.GetPlace(id));if(id!=null)typeof(GameSession).GetProperty("PlayerNodeId").SetValue(s,s.City.GetPlace(id).NodeId);}
        private static GameSession Reload(GameSession s)=>GameSession.Load(s.City,JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave())));
        private static CityActivity Book(GameSession s,int n,int choice=0)
        {
            string id = n switch
            {
                51 => "act_bar_bartender", 52 => "act_bar_taoran", 53 => "act_bar_zengyu",
                57 => "act_golf_golfer", 58 => "act_golf_enterprise", _ => "act_comic_ningxi"
            };
            s.RaiseEvent(id);Assert.NotNull(s.PendingEvent,id);Assert.IsTrue(s.ResolveEvent(choice));return s.CityActivities.Last(x=>GameSession.OnsiteNumber(x.DefinitionId)==n);
        }
        private static void Attend(GameSession s,CityActivity a)
        {
            // 跳时后仍需实际推进世界，让值班人员完成通勤；不能假定 NPC 会瞬移到柜台。
            long approach=a.ScheduledStart-120;
            s.Clock.Restore(new GameDate((int)(approach/1440)),(int)(approach%1440));
            CompanyWellbeingRegressionTests.Advance(s,120);
            s.Player.Health=s.Player.Hunger=s.Player.Energy=100;At(s,a.VenueId);Assert.IsTrue(s.PrepareVenueCompanions(s.CurrentPlace),"集合失败："+a.State+" "+a.EndReason);
            bool? treat=GameSession.OnsiteNumber(a.DefinitionId)==56?false:(bool?)null;
            for(int minute=0;minute<GameSession.CityArrivalWindowMinutes && a.Active && s.NpcVenueStaffingBlocker(s.CurrentPlace,a)!=null;minute++)
                CompanyWellbeingRegressionTests.Advance(s,1);
            Assert.AreEqual(CityActivityPhase.Gathering,a.State,a.EndReason);
            Assert.IsTrue(s.StartOnsiteActivity(a.Id,treat),(s.OnsiteStartBlocker(a,treat)??a.EndReason)+" 时间="+s.Clock.Now+" 场所="+a.VenueId+" 人员="+
                string.Join(";",s.CityPeople.Where(p=>p.WorkPlaceId==a.VenueId).Select(p=>$"{p.PersonId} at={p.LocationPlaceId} task={p.Task} activity={p.ActivityId} arrive={p.Route?.ArriveMinute} now={s.Clock.Now.TotalMinutes}")));
            Assert.AreEqual(CityActivityPhase.Running,a.State,a.EndReason);Assert.NotNull(s.CurrentOnsite);
        }
        private static void Finish(GameSession s,CityActivity a)
        {
            if (GameSession.IsOnsiteSport(a)) Assert.True(s.FinishOnsiteSport());
            else Assert.True(s.FinishManualCityActivity(a.Id));
        }
        [TestCase(57)]
        public void InstructorCanServeOwnLessonButCannotBypassUnrelatedVenueStaffing(int number)
        {
            using var s=Make();var a=Book(s,number);long approach=a.ScheduledStart-120;
            s.Clock.Restore(new GameDate((int)(approach/1440)),(int)(approach%1440));
            CompanyWellbeingRegressionTests.Advance(s,120);
            var instructor=s.CityPersonState("life_golfer");
            var participant = a.Participants.Single(p => p.PersonId == instructor.PersonId);
            for (int minute = 0; minute < GameSession.CityArrivalWindowMinutes && a.Active
                && participant.Phase != CityParticipantPhase.Waiting; minute++)
                CompanyWellbeingRegressionTests.Advance(s,1);
            var venue = s.City.GetPlace(a.VenueId);
            // 有其他教练或店员在场时，场馆可以正常接待普通顾客。本例只验证预约教练的例外。
            foreach (var other in s.PeopleInPlace(a.VenueId).Where(p => p.PersonId != instructor.PersonId
                && s.IsOnDutyVenueNpc(venue, p)))
                other.LocationPlaceId = null;
            Assert.IsNull(s.NpcVenueStaffingBlocker(venue,a),
                $"当前 {s.Clock.Now}，预约 {new GameTimestamp(a.ScheduledStart)}，"
                + $"教练在 {instructor.LocationPlaceId}，工作地 {instructor.WorkPlaceId}，"
                + $"行程 {instructor.Route?.TargetPlaceId}，项目 {instructor.ActivityId}，"
                + $"在场状态 {participant.Phase}");
            Assert.IsNotNull(s.ClosedReason(venue),"不能因此让其他消费者绕过值班检查");
            s.StopTrip();
            s.Leave();
            s.ArriveAtNode(venue.NodeId);
            Assert.IsNull(s.EntryClosedReason(venue, a.Id));
            Assert.True(s.Enter(venue, a.Id));
            var location=instructor.LocationPlaceId;instructor.LocationPlaceId=null;
            Assert.IsNotNull(s.NpcVenueStaffingBlocker(s.CurrentPlace,a),"教练未到场不能开课");
            instructor.LocationPlaceId=location;
            var definition=a.DefinitionId;a.DefinitionId="social_56";
            Assert.IsNotNull(s.NpcVenueStaffingBlocker(s.CurrentPlace,a),"普通约球不能视为授课值班");
            a.DefinitionId=definition;
            Assert.True(s.StartOnsiteActivity(a.Id));
        }
        internal static void StepManualActivity(GameSession session, int steps)
        {
            var start = session.Clock.Now;
            for (int i = 0; i < steps; i++) Assert.Zero(session.Tick(.25));
            Assert.AreEqual(start, session.Clock.Now);
        }
        private static void Shot(GameSession s,int mode,double power=.615,double angle=0)
        {
            Assert.IsTrue(s.SelectOnsiteSportMode(mode));Assert.IsTrue(s.AimOnsiteSport(angle));Assert.IsTrue(s.BeginOnsiteCharge());for(int i=0;i<(int)Math.Round(power*1000);i++)s.StepOnsiteSport(.001);Assert.IsTrue(s.ReleaseOnsiteShot());for(int i=0;i<3100;i++)s.StepOnsiteSport(.001);Assert.AreEqual("result",s.CurrentOnsite.Phase);
        }

        [Test]
        public void FootballBeginsInOldTowerAndUsesUnlockedClubGrounds()
        {
            using var outskirts = DistrictProgressionTests.Make();
            var penalty = CityLifeCatalog.SportPasses(CityLifeCatalog.PenaltyVenueId);
            Assert.AreEqual(CityLifeCatalog.FootballPenaltyId, penalty.Single().Id);
            Assert.True(outskirts.FootballUnlocked);
            Assert.True(outskirts.JoinLeague(LeagueSport.Football, "青湾队"));
            var opening = outskirts.Season(LeagueSport.Football, outskirts.Clock.Today.Year);
            Assert.True(opening.Rounds.All(round => round.Venue == CityLifeCatalog.OldTowerFootballVenue));

            var save = outskirts.CreateSave();
            save.districtProgress = new DistrictProgress { UnlockedTier = 1 };
            using var community = GameSession.Load(outskirts.City, save);
            Assert.True(community.FootballUnlocked);
            var venue = CityLifeCatalog.FiveAsideVenueId;
            Assert.IsEmpty(CityLifeCatalog.SportPasses(venue));
            foreach (var id in new[] { "court", "social_54", "social_55", "social_56" })
                Assert.IsNull(CityLifeCatalog.Activity(id), id);
            var rounds = community.Season(LeagueSport.Football, community.Clock.Today.Year).Rounds;
            Assert.AreEqual(venue, rounds.Single(round => round.Number == 11).Venue);
            Assert.AreEqual(CityLifeCatalog.OldTowerFootballVenue, rounds.Single(round => round.Number == 13).Venue);
        }

        [Test]
        public void LoadingARetiredCourtSessionRefundsItOnceAndReleasesTheActivity()
        {
            using var s = Make();
            var save = s.CreateSave();
            var venue = CityLifeCatalog.FiveAsideVenueId;
            save.cityActivities = new[]
            {
                new CityActivity { Id = "old-court", VenueId = venue, DefinitionId = "court_pass_2h",
                    EntryPaid = true, EntryCostCents = 30000, State = CityActivityPhase.Running }
            };
            save.onsitePlays = new[] { new OnsitePlayState { ActivityId = "old-court", Number = 54 } };
            using var loaded = GameSession.Load(s.City, save);
            Assert.IsNull(loaded.RunningCityActivity);
            Assert.IsNull(loaded.OnsiteState("old-court"));
            Assert.AreEqual(CityActivityPhase.Interrupted, loaded.CityActivities.Single().State);
            Assert.AreEqual(s.Ledger.Balance + Money.FromYuan(300), loaded.Ledger.Balance);
            using var again = Reload(loaded);
            Assert.AreEqual(loaded.Ledger.Balance, again.Ledger.Balance);
        }

        [TestCase("life_golf", 57, 150)]
        public void VenuePassChargesOnceAndSettlesTimeAfterTheLastAttempt(string venue, int sport, int price)
        {
            using var s = Make();
            At(s, venue);
            var passes = CityLifeCatalog.SportPasses(venue).Where(pass=>pass.LogicalId is "court" or "golf").ToArray();
            Assert.That(passes.Select(pass => pass.Minutes), Is.EqualTo(new[] { 120, 240, 360, 480 }));
            Assert.That(passes.Select(pass => CityLifeCatalog.ManualPlayAttempts(pass.Minutes)), Is.EqualTo(new[] { 3, 6, 9, 12 }));
            var cash = s.Ledger.Balance;
            Assert.That(s.SelectVenueService(passes[0].Id, 0), Is.True);
            Assert.That(s.Ledger.Balance, Is.EqualTo(cash - Money.FromYuan(price)));
            Assert.That(s.CurrentOnsite.Number, Is.EqualTo(sport));
            Assert.That(s.SelectVenueService(passes[0].Id, 0), Is.False);
            var start = s.Clock.Now;
            Shot(s, 0);
            s.Time.SetSpeed(8);
            Assert.Zero(s.Tick(600));
            s.AdvanceClock(600);
            Assert.AreEqual(start, s.Clock.Now);
            using var loaded = Reload(s);
            Assert.That(loaded.CurrentOnsite.Round, Is.EqualTo(1));
            Assert.That(loaded.ManualAttemptsLeft, Is.EqualTo(2));
            Assert.That(loaded.Ledger.Balance, Is.EqualTo(s.Ledger.Balance));
            var activity = loaded.RunningCityActivity;
            Shot(loaded, 0);
            Shot(loaded, 0);
            Assert.That(loaded.BeginOnsiteCharge(), Is.False);
            Assert.That(activity.State, Is.EqualTo(CityActivityPhase.Running));
            Assert.AreEqual(start, loaded.Clock.Now);
            Assert.That(loaded.FinishOnsiteSport(), Is.True);
            Assert.That(activity.State, Is.EqualTo(CityActivityPhase.Completed));
            Assert.That(loaded.CurrentOnsite, Is.Null);
            Assert.That(loaded.Clock.Now.TotalMinutes, Is.EqualTo(start.TotalMinutes + 120));
            Assert.That(loaded.FinishOnsiteSport(), Is.False);
        }

        [Test]
        public void LateSportsPurchaseIsBlockedAndEarlySettlementChargesOnlyUsedTime()
        {
            using var s = Make();
            At(s, "life_golf");
            s.Clock.Restore(s.Clock.Today, 16 * 60);
            Assert.That(s.VenueServiceBlocker("golf_pass_4h", 0), Does.Contain("闭店"));
            Assert.That(s.SelectVenueService("golf_pass_2h", 0), Is.True);
            var start = s.Clock.Now;
            Shot(s, 0);
            Assert.That(s.FinishOnsiteSport(), Is.True);
            Assert.That(s.Clock.Now.TotalMinutes, Is.EqualTo(start.TotalMinutes + 40));
            Assert.That(s.CurrentOnsite, Is.Null);
        }
        [TestCase(51)] [TestCase(52)] [TestCase(53)] [TestCase(57)] [TestCase(58)] [TestCase(76)]
        public void InvitationsNeedRealMeetingAndDoNotRewardOrOfferOrdersOnBooking(int n)
        {
            using var s=Make();var cash=s.Ledger.Balance;int orders=s.CityReferrals.Count;var a=Book(s,n);Assert.IsNull(s.CurrentOnsite);Assert.AreEqual(cash,s.Ledger.Balance);Assert.AreEqual(orders,s.CityReferrals.Count);Attend(s,a);Assert.AreEqual(n,s.CurrentOnsite.Number);
        }
        [Test] public void StandingStillDoesNotCompleteTheMissingOnsiteTask()
        {
            using var s = Make(); var a = Book(s, 52); Attend(s, a);
            var start = s.Clock.Now;
            s.Time.SetPaused(false);
            StepManualActivity(s, 100);
            s.AdvanceClock(180);
            Assert.AreEqual(start, s.Clock.Now);
            Assert.IsFalse(s.FinishManualCityActivity(a.Id));
            Assert.AreEqual(CityActivityPhase.Running, a.State);
            Assert.IsFalse(a.RewardApplied);
        }
        [Test] public void TastingFreezesTimeUntilThreeDifferentDrinksThenSettlesNinetyMinutesOnce()
        {
            using var s = Make();
            var activity = Book(s, 51);
            Attend(s, activity);
            var start = s.Clock.Now;
            s.Time.SetPaused(false);
            Assert.That(s.Tick(10), Is.Zero);
            Assert.That(s.SipOnsiteDrink(2), Is.True);
            Assert.That(s.SipOnsiteDrink(2), Is.False);
            s.AdvanceClock(180);
            Assert.That(s.Clock.Now, Is.EqualTo(start));
            Assert.That(activity.State, Is.EqualTo(CityActivityPhase.Running));
            Assert.That(activity.RewardApplied, Is.False);

            using var loaded = Reload(s);
            Assert.That(loaded.SipOnsiteDrink(2), Is.False, "重新载入后记得已尝过哪杯");
            Assert.That(loaded.SipOnsiteDrink(0), Is.True);
            Assert.That(loaded.Clock.Now, Is.EqualTo(start));
            Assert.That(loaded.SipOnsiteDrink(1), Is.True);
            Assert.That(loaded.Clock.Now, Is.EqualTo(start.AddMinutes(90)));
            var result = loaded.CityActivities.Single(a => a.Id == activity.Id);
            Assert.That(result.State, Is.EqualTo(CityActivityPhase.Completed));
            Assert.That(result.RewardApplied, Is.True);
            Assert.That(result.SettlementSummary, Does.Contain("莓果气泡"));
            Assert.That(loaded.SipOnsiteDrink(1), Is.False);
            Assert.That(loaded.Clock.Now, Is.EqualTo(start.AddMinutes(90)));
        }

        [Test] public void OlderTastingSaveResumesAnUnfinishedSipAndCreditsElapsedTime()
        {
            using var s = Make();
            var activity = Book(s, 51);
            Attend(s, activity);
            Assert.That(s.SipOnsiteDrink(0), Is.True);
            var start = s.Clock.Now;
            var savedAt = start.AddMinutes(10);
            s.Clock.Restore(savedAt.Date, savedAt.MinuteOfDay);
            var data = s.CreateSave();
            data.cityActivities.Single(a => a.Id == activity.Id).Duration = 60;
            var state = data.onsitePlays.Single(p => p.ActivityId == activity.Id);
            state.Pending = "sip";
            state.Selected = 1;
            state.ReadyAt = savedAt.TotalMinutes + 2;

            using var loaded = GameSession.Load(s.City, data);
            Assert.That(loaded.CurrentOnsite.Pending, Is.Null);
            Assert.That(loaded.SipOnsiteDrink(0), Is.False);
            Assert.That(loaded.SipOnsiteDrink(1), Is.True);
            Assert.That(loaded.Clock.Now, Is.EqualTo(savedAt));
            Assert.That(loaded.SipOnsiteDrink(2), Is.True);
            Assert.That(loaded.Clock.Now, Is.EqualTo(start.AddMinutes(90)));
        }

        [Test] public void LeavingTastingEarlyDoesNotChargeTheReservedTime()
        {
            using var s = Make();
            var activity = Book(s, 51);
            Attend(s, activity);
            var start = s.Clock.Now;
            Assert.That(s.SipOnsiteDrink(0), Is.True);
            Assert.That(s.CancelCityActivity(activity.Id, early: true), Is.True);
            Assert.That(s.Clock.Now, Is.EqualTo(start));
            Assert.That(activity.State, Is.EqualTo(CityActivityPhase.Interrupted));
            Assert.That(activity.RewardApplied, Is.False);
            Assert.That(activity.PartialSettlementProgress, Is.EqualTo(1d / 3).Within(1e-9));
            var participant = activity.Participants.Single();
            var fullReward = s.CityActivityService(activity).Service(activity.ServiceChoice).Relation;
            Assert.That(participant.RelationAfter - participant.RelationBefore, Is.EqualTo(fullReward / 3d).Within(1e-9));
        }
        [TestCase(0,600)] [TestCase(1,2400)] [TestCase(2,0)] [TestCase(3,1800)]
        public void GroupPaymentUsesActualFourPersonBillAndCorrectHost(int choice,int fee)
        {
            using var s=Make();var a=Book(s,52,choice);var cash=s.Ledger.Balance;Attend(s,a);Assert.AreEqual(3,a.Participants.Length);Assert.AreEqual(cash-Money.FromYuan(fee),s.Ledger.Balance);Assert.AreEqual(choice==2,a.HostPays);Assert.AreEqual(choice==1,a.PlayerTreat);
        }
        [Test] public void GroupTopicsBindTheActualPersonAndCannotBeSpammed()
        {
            using var s = Make(); var a = Book(s, 52, 2); Attend(s, a);
            var start = s.Clock.Now;
            string person = a.Participants[0].PersonId;
            int before = s.Relation(person);
            Assert.IsTrue(s.TalkOnsiteGuest(0, 0));
            StepManualActivity(s, 3);
            Assert.AreEqual(before + 3, s.Relation(person));
            Assert.IsFalse(s.TalkOnsiteGuest(0, 2));
            for (int i = 1; i < 3; i++)
            {
                Assert.IsTrue(s.TalkOnsiteGuest(i, i));
                StepManualActivity(s, 3);
            }
            Finish(s, a);
            Assert.AreEqual(start.AddMinutes(a.Duration), s.Clock.Now);
            Assert.AreEqual(CityActivityPhase.Completed, a.State);
            Assert.IsFalse(s.FinishManualCityActivity(a.Id));
            foreach (var guest in a.Participants) Assert.That(guest.RelationAfter - guest.RelationBefore, Is.EqualTo(7));
        }
        [TestCase(1,0,0,true)] [TestCase(0,0,0,false)] [TestCase(1,1,0,false)] [TestCase(1,0,1,false)]
        public void MixingRequiresRealPreparationAndForcedTastingWithWrongRecipePenalty(int basis,int flavor,int sweet,bool correct)
        {
            using var s=Make();var a=Book(s,53);Attend(s,a);s.SetOnsiteRecipe(0,basis);s.SetOnsiteRecipe(1,flavor);s.SetOnsiteRecipe(2,sweet);Assert.IsTrue(s.MixOnsiteDrink());Assert.IsFalse(s.TasteOnsiteMix());StepManualActivity(s,5);Assert.AreEqual("mixed",s.CurrentOnsite.Phase);Assert.IsFalse(s.MixOnsiteDrink());
            s.Player.Health=80;Assert.IsTrue(s.TasteOnsiteMix());StepManualActivity(s,2);Assert.AreEqual(correct?1:0,s.CurrentOnsite.Success);Assert.AreEqual(1,s.CurrentOnsite.Attempts);Assert.IsFalse(s.TasteOnsiteMix());if(!correct)Assert.Less(s.Player.Health,79);Finish(s,a);Assert.AreEqual(CityActivityPhase.Completed,a.State);
        }
        [Test] public void MixedDrinkAndRemainingTasteTimeSurviveJson()
        {
            using var s=Make();var a=Book(s,53);Attend(s,a);s.SetOnsiteRecipe(0,1);s.MixOnsiteDrink();StepManualActivity(s,5);s.TasteOnsiteMix();StepManualActivity(s,1);using var loaded=Reload(s);Assert.AreEqual("taste",loaded.CurrentOnsite.Pending);StepManualActivity(loaded,1);Assert.AreEqual(1,loaded.CurrentOnsite.Success);Assert.IsFalse(loaded.TasteOnsiteMix());
        }
        [Test] public void GolfClubPowerAndAngleChangeRealLandingAndFiveShotsComplete()
        {
            using var s=Make();var a=Book(s,57);Attend(s,a);Shot(s,0,.5);double iron=s.CurrentOnsite.LandingZ;Shot(s,1,.5);Assert.Greater(s.CurrentOnsite.LandingZ,iron+15);Shot(s,2,.8,15);Assert.Greater(s.CurrentOnsite.LandingX,0);Shot(s,0,.7);Shot(s,1,.7);Finish(s,a);Assert.AreEqual(CityActivityPhase.Completed,a.State);
        }
        [Test] public void AFlightCanBeSavedAndResumedWithoutRerollingItsLanding()
        {
            using var s=Make();var a=Book(s,57);Attend(s,a);s.BeginOnsiteCharge();for(int i=0;i<60;i++)s.StepOnsiteSport(.01);s.ReleaseOnsiteShot();s.StepOnsiteSport(.1);var expected=s.CurrentOnsite.LandingZ;using var loaded=Reload(s);Assert.AreEqual(expected,loaded.CurrentOnsite.LandingZ,1e-9);for(int i=0;i<300;i++)loaded.StepOnsiteSport(.01);Assert.AreEqual(1,loaded.CurrentOnsite.Round);Assert.AreEqual(expected,loaded.CurrentOnsite.LandingZ,1e-9);
        }
        [Test] public void LowIntelligenceCanNegotiateButFailsAndNeverCreatesAnInstantOrder()
        {
            using var s=Make();var a=Book(s,58);Attend(s,a);Assert.IsFalse(s.DecideOnsiteProcurement(0));for(int i=0;i<3;i++)Shot(s,0);int before=s.CityReferrals.Count;s.Player.Intelligence=49;s.Meet("life_enterprise",100);Assert.IsTrue(s.DecideOnsiteProcurement(0));Assert.AreEqual(before,s.CityReferrals.Count);Assert.IsFalse(s.DecideOnsiteProcurement(1));Finish(s,a);Assert.AreEqual(CityActivityPhase.Completed,a.State);
        }
        [Test] public void SuccessfulProcurementCreatesOneRealOfferOnlyAfterShotsAndDiscussion()
        {
            using var s=Make();var a=Book(s,58);Attend(s,a);for(int i=0;i<3;i++)Shot(s,0);int before=s.CityReferrals.Count;s.Player.Intelligence=100;s.Meet("life_enterprise",100);Assert.IsTrue(s.DecideOnsiteProcurement(1));Assert.AreEqual(before+1,s.CityReferrals.Count);Assert.IsFalse(s.DecideOnsiteProcurement(1));using var loaded=Reload(s);Assert.AreEqual(before+1,loaded.CityReferrals.Count);Assert.IsFalse(loaded.DecideOnsiteProcurement(0));
        }
        [Test] public void PhotoInvitationUsesRealExhibitionDatesAndRequiresSavedDifferentSubjects()
        {
            using var s=Make();var a=Book(s,76);Assert.That((int)(a.ScheduledStart/1440)%30+1,Is.InRange(22,24));Attend(s,a);Assert.IsFalse(s.RecordOnsitePhoto("../escape.png",1600,900));
            Assert.IsTrue(s.SetOnsitePhotoFrame(0,20,30,4,0,1));Assert.IsTrue(s.RecordOnsitePhoto("frame-1.png",1600,900));Assert.IsFalse(s.RecordOnsitePhoto("frame-1.png",1600,900));
            s.SetOnsitePhotoFrame(1,35,30,4,0,1);Assert.IsTrue(s.RecordOnsitePhoto("frame-2.png",1600,900));s.SetOnsitePhotoFrame(2,0,75,1,2,0);Assert.IsTrue(s.RecordOnsitePhoto("frame-3.png",1600,900));Assert.AreEqual(2,s.CurrentOnsite.GoodPhotos);Finish(s,a);Assert.AreEqual(CityActivityPhase.Completed,a.State);
            using var loaded=Reload(s);Assert.AreEqual(3,loaded.OnsitePhotos.Length);Assert.AreEqual("frame-2.png",loaded.OnsitePhotos[1].File);
        }
        [TestCase(0,true)] [TestCase(1,false)] [TestCase(2,false)]
        public void TastingDialogueUsesNaturalFeelingsAndAppliesAttributesAfterDrinking(int choice,bool pleasant)
        {
            using var s=Make();var a=Book(s,53);Attend(s,a);s.Player.Intelligence=20;
            Assert.IsTrue(s.ChooseTastingDialogue(choice));Assert.IsFalse(s.ChooseTastingDialogue(0));Assert.IsFalse(s.TasteOnsiteMix());StepManualActivity(s,5);
            Assert.IsFalse(s.ChooseTastingDialogue(0));Assert.IsTrue(s.TasteOnsiteMix());Assert.AreEqual(20,s.Player.Intelligence);s.Player.Health=80;StepManualActivity(s,2);
            string result=s.CurrentOnsite.Message;Assert.That(result,Does.Contain(pleasant?"味道简直完美":"味道有点奇怪"));
            foreach(string text in new[]{"正确","错误","配方不符","剩余材料","已试喝"})Assert.That(result,Does.Not.Contain(text));
            Assert.AreEqual(pleasant?21:20,s.Player.Intelligence);if(!pleasant)Assert.Less(s.Player.Health,79);
            int intelligence=s.Player.Intelligence;Finish(s,a);Assert.AreEqual(CityActivityPhase.Completed,a.State);Assert.AreEqual(intelligence,s.Player.Intelligence);
            Assert.That(a.EventSettlementNote,Does.Not.Contain("实际回合"));Assert.That(a.EventSettlementNote,Does.Not.Contain("成功"));
        }
        [Test] public void PleasantTastingLearningIsNotGrantedTwiceAfterSaveOrRepeat()
        {
            using var s=Make();var a=Book(s,53);Attend(s,a);s.Player.Intelligence=20;s.ChooseTastingDialogue(0);StepManualActivity(s,5);s.TasteOnsiteMix();StepManualActivity(s,2);Assert.AreEqual(21,s.Player.Intelligence);
            using var loaded=Reload(s);Assert.IsTrue(loaded.ChooseTastingDialogue(0));StepManualActivity(loaded,5);loaded.TasteOnsiteMix();StepManualActivity(loaded,2);Assert.AreEqual(21,loaded.Player.Intelligence);
        }
    }
}
