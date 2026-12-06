using System.Linq;
using NUnit.Framework;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using UnityEngine;

namespace PCShopSell.Tests
{
    public sealed class CityActivityTests
    {
        [Test] public void GardenRingTossSettlesOnceAndKeepsTheSamePartyForTheNextRide()
        {
            if (GameSession.FirstChapterTrial) Assert.Ignore("花园游乐园在完整地图中开放。");
            using var session = DistrictProgressionTests.Make();
            typeof(GameSession).GetField("_district", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(session, new DistrictProgress { UnlockedTier = 3 });
            session.Clock.Restore(session.Clock.Today, 14 * 60);
            const string garden = CityLifeCatalog.GardenAmusementVenue;
            GameSessionTests.Teleport(session, garden);
            var attendant = session.CityPersonState("life_leisure_staff_amusement_day");
            attendant.WorkPlaceId = attendant.LocationPlaceId = garden;
            attendant.Task = CityPersonTask.Working;
            attendant.Route = null;
            var guest = session.CityPersonState("landlady");
            guest.LocationPlaceId = garden;
            guest.Task = CityPersonTask.Leisure;
            guest.Route = null;
            guest.ActivityId = guest.VisitId = null;
            var party = new[] { guest.PersonId };
            var before = session.Ledger.Balance;
            Assert.True(session.SelectVenueService("garden_ringtoss", 1, walkInCompanions: party, playerTreat: true));
            var round = session.RunningCityActivity;
            Assert.AreEqual(Money.FromYuan(200), before - session.Ledger.Balance);
            Assert.AreEqual(6, GameSession.RingsPerPerson(round));
            Assert.AreEqual(7, round.Duration);
            Assert.False(session.FinishManualCityActivity(round.Id));
            Assert.AreEqual(GameSession.RingGrandPrize, session.ThrowParkRing(round.Id, 0, 6.8)?.PrizeId);
            Assert.AreEqual(RingThrowKind.Miss, session.ThrowParkRing(round.Id, 0, 6.8)?.Kind);
            Assert.IsNull(session.ThrowCompanionParkRing(round.Id));
            Assert.AreEqual(RingThrowKind.Hit, session.ThrowParkRing(round.Id, -1.18, 6.4)?.Kind);
            Assert.IsNull(session.ThrowParkRing(round.Id, 0, 3.2));
            for (int i = 0; i < 3; i++) Assert.NotNull(session.ThrowCompanionParkRing(round.Id));
            for (int i = 0; i < 3; i++) Assert.NotNull(session.ThrowParkRing(round.Id, 0, 3.2));
            for (int i = 0; i < 3; i++) Assert.NotNull(session.ThrowCompanionParkRing(round.Id));
            Assert.True(session.FinishManualCityActivity(round.Id));
            Assert.False(session.FinishManualCityActivity(round.Id));
            CollectionAssert.AreEqual(party, session.GardenParty);
            Assert.AreEqual(1, session.Backpack.GiftCount("model:garden:mushroom"));
            Assert.AreEqual(1, session.Backpack.GiftCount(GameSession.RingGrandPrize));
            Assert.AreEqual("本次游园沿用原来的同行名单。",
                session.VenueServiceBlocker("garden_ferris", 0, walkInCompanions: System.Array.Empty<string>()));
        }

        [Test] public void RingPredictionUsesEachPrizeRadiusAndRespectsTakenItems()
        {
            var taken = new System.Collections.Generic.HashSet<int>();
            var prizes = GameSession.RingTossLayout;
            Assert.AreEqual(17, prizes.Count);
            for (int i = 0; i < prizes.Count; i++)
            {
                var prize = prizes[i];
                double fit = GameSession.RingInnerRadius - prize.Radius;
                Assert.AreEqual(i, GameSession.ClassifyRing(prize.X + fit, prize.Z, taken).ItemIndex);
                Assert.AreEqual(RingThrowKind.NearMiss, GameSession.ClassifyRing(prize.X + fit + .001, prize.Z, taken).Kind);
                taken.Add(i);
                Assert.AreEqual(RingThrowKind.Miss, GameSession.ClassifyRing(prize.X, prize.Z, taken).Kind);
            }
            taken.Clear();
            Assert.AreEqual(RingThrowKind.Miss, GameSession.ClassifyRing(0, 6.8, taken, companion: true).Kind);
            var legacy = new CityActivity { Choices = new[] { "ring:0:hit", "ring:1:miss" } };
            CollectionAssert.AreEqual(new[] { PCShopSell.Core.Home.Gifts.Snack, null }, GameSession.RingThrowHistory(legacy).Select(x => x.Prize));
        }

        [Test] public void AllAuthoredWorkersRespectClosedVenuesOnInitializationAndDailyTicks()
        {
            using(var s=Make())
            {
                void Check()
                {
                    var employees=s.Employees.Select(e=>s.PersonIdOf(e.Person)).ToArray();
                    foreach(var p in s.CityPeople.Where(p=>p.Task==CityPersonTask.Working&&p.WorkPlaceId!=null
                        &&p.WorkPlaceId!=p.HomePlaceId&&!employees.Contains(p.PersonId)))
                    {
                        if (p.TaskLabel == "正在直播")
                        {
                            Assert.IsNull(s.GetKolRoom(p.PersonId, false).Blocker, p.PersonId + "直播状态应与实际直播间一致");
                            continue;
                        }
                        var venue=s.City.GetPlace(p.WorkPlaceId);
                        var track=RaceTracks.Get(venue.Id);
                        // NPC 的值班时段不以玩家是否办理赛车登记为条件。
                        bool open=track!=null ? s.CurrentRaceMeeting!=RaceMeeting.None || track.IsOpenAt(s.Clock.MinuteOfDay) : s.IsPlaceOpen(venue);
                        Assert.True(open,p.PersonId+" working in closed "+p.WorkPlaceId+" at "+s.Clock.Now);
                    }
                }
                Check();
                foreach(int day in new[]{0,5,6})
                    foreach(int minute in new[]{60,8*60,10*60,19*60,21*60,23*60})
                    {
                        s.Clock.Restore(new GameDate(day),minute);
                        s.Player.Health=100;s.Player.Hunger=100;s.Player.Energy=100;
                        s.AdvanceClock(1);Check();
                    }
            }
        }

        [TestCase(0,true)] [TestCase(5,false)] [TestCase(6,false)]
        public void WorkAvailabilityUsesWholesaleRestDays(int day,bool expected)
        {
            using(var s=Make())
            {
                var p=s.CityPersonState("zhou");p.WorkPlaceId="stall_cpu";
                var method=typeof(GameSession).GetMethod("AuthoredCityWorkOverlaps",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                Assert.AreEqual(expected,method.Invoke(s,new object[]{p,(long)day*1440+600,(long)day*1440+660}));
                Assert.False((bool)method.Invoke(s,new object[]{p,(long)day*1440+21*60,(long)day*1440+22*60}));
            }
        }

        [TestCase(21*60+42)] [TestCase(23*60+42)] [TestCase(60)]
        public void NeighborhoodRestaurantAcceptsAndCompletesLateMeals(int minute)
        {
            using(var s=Make(minute))
            {
                // 在目标时间正常初始化排班；只改时钟会留下上午的人员状态。
                var venue=s.City.GetPlace("life_restaurant");
                typeof(GameSession).GetProperty("CurrentPlace").SetValue(s,venue);
                typeof(GameSession).GetProperty("PlayerNodeId").SetValue(s,venue.NodeId);
                Assert.True(s.IsPlaceOpen(venue));Assert.IsNull(s.ClosedReason(venue));
                Assert.AreEqual("24小时",s.OpeningHoursText(venue));
                Assert.IsNull(s.VenueServiceBlocker("dinner",0));
                Assert.True(s.SelectVenueService("dinner",0));
                var activity=s.CityActivities.Last();
                for(int i=0;i<180&&activity.Active&&activity.State!=CityActivityPhase.Running;i++)
                {s.Player.Health=100;s.Player.Hunger=100;s.Player.Energy=100;s.AdvanceClock(1);}
                Assert.AreEqual(CityActivityPhase.Running,activity.State,activity.EndReason);
                // 餐厅现在在用餐场景保留交谈时间，结束用餐按钮才结算，不能靠空转时钟代替操作。
                Assert.True(GameSession.IsRestaurantMeal(activity));
                Assert.True(s.FinishManualCityActivity(activity.Id));
                Assert.AreEqual(CityActivityPhase.Completed,activity.State,activity.EndReason);
                Assert.True(activity.RewardApplied);
                Assert.False(s.FinishManualCityActivity(activity.Id),"同一餐不能重复结算");
                Assert.AreEqual(1,s.Ledger.Entries.Count(e=>e.SourceEventId==activity.Id+":entry"));
            }
        }

        [TestCase(5,600)] [TestCase(0,20*60+30)]
        public void ZhouLeavesClosedWholesaleWorkplaceAndDoesNotKeepItAsLeisureTarget(int day,int minute)
        {
            using(var s=Make())
            {
                s.Clock.Restore(new GameDate(day),minute);
                var venue=s.City.GetPlace("stall_cpu");Assert.False(s.IsPlaceOpen(venue));
                var p=s.CityPersonState("zhou");p.Route=null;p.ActivityId=null;p.VisitId=null;
                p.LocationPlaceId=venue.Id;p.WorkPlaceId=venue.Id;p.Task=CityPersonTask.Working;
                p.LeisureTargetId=venue.Id;p.LeisureNextMove=s.Clock.Now.TotalMinutes+120;
                var point=s.StandOf(venue);p.X=point.X;p.Y=point.Y;
                s.AdvanceClock(1);
                Assert.AreNotEqual(CityPersonTask.Working,p.Task);
                Assert.AreNotEqual(venue.Id,p.Route?.TargetPlaceId);
                Assert.AreNotEqual(venue.Id,p.LeisureTargetId);
                Assert.False(s.CityPersonInside(p)&&p.LocationPlaceId==venue.Id);
            }
        }

        private static GameSession Make(int minute=600)
        {
            var city=CityLayout.FromData(JsonUtility.FromJson<CityLayoutData>(Resources.Load<TextAsset>("Data/city_layout").text));
            var s=new GameSession(city,1234,Money.FromYuan(100000),GameTimestamp.From(new GameDate(5),minute),true);
            s.EventsEnabled=false;s.MainShop.Sim.Settings.BaseCustomersPerHour=0;s.Time.SetSpeed(8);
            return s;
        }
        private static void Step(GameSession s,int frames)
        {
            for(int i=0;i<frames;i++){s.Player.Hunger=100;s.Player.Energy=100;s.Tick(.025);}
        }
        [Test] public void FutureAcceptanceAndCancellationNeverChargeOrGrantCompletion()
        {
            using(var s=Make())
            {
                var cash=s.Ledger.Balance;var now=s.Clock.Now;
                var a=s.ScheduleCityActivity("dinner",new string[0],now.TotalMinutes+180);
                Assert.NotNull(a);Assert.AreEqual(cash,s.Ledger.Balance);Assert.AreEqual(now,s.Clock.Now);
                Assert.True(s.CancelCityActivity(a.Id));Assert.False(s.CancelCityActivity(a.Id));
                Assert.False(a.EntryPaid);Assert.False(a.RewardApplied);Assert.AreEqual(cash,s.Ledger.Balance);
            }
        }
        [Test] public void AppointmentTravelWaitsForTheDepartureWindowWithoutChargingTaxiFare()
        {
            using (var s = Make())
            {
                s.Clock.Restore(new GameDate(6), 21 * 60 + 53);
                Assert.True(s.SetVehicle(VehicleKind.Taxi));
                var appointment = GameTimestamp.From(s.Clock.Today.AddDays(1), 18 * 60 + 15);
                var activity = s.ScheduleCityActivity("dinner", System.Array.Empty<string>(), appointment.TotalMinutes);
                Assert.NotNull(activity);
                var departure = appointment.AddMinutes(-6 * 60);
                var cash = s.Ledger.Balance;
                var location = s.CurrentPlace;

                string hint = s.CityActivityTravelBlocker(activity.Id);
                StringAssert.Contains("可提前 6 小时出发", hint);
                StringAssert.Contains(departure.ToString(), hint);
                Assert.False(s.GoToCityActivity(activity.Id));
                Assert.IsNull(s.CityIntent);
                Assert.IsNull(s.Trip);
                Assert.AreEqual(cash, s.Ledger.Balance);
                Assert.AreSame(location, s.CurrentPlace);
                Assert.True(activity.Active);

                var justBefore = departure.AddMinutes(-1);
                s.Clock.Restore(justBefore.Date, justBefore.MinuteOfDay);
                Assert.False(s.GoToCityActivity(activity.Id));
                s.Clock.Restore(departure.Date, departure.MinuteOfDay);
                Assert.IsNull(s.CityActivityTravelBlocker(activity.Id));
                Assert.True(s.GoToCityActivity(activity.Id));
                Assert.AreEqual(activity.Id, s.CityIntent?.ActivityId);
                Assert.NotNull(s.Trip);
            }
        }
        [Test] public void RealTravelMealAndReloadSettleEachStageOnce()
        {
            using(var s=Make())
            {
                var venue=s.City.GetPlace("life_restaurant");var initial=s.CurrentPlace;
                long start=s.Clock.Now.TotalMinutes+s.CityTravelMinutes(venue)+10;
                var a=s.ScheduleCityActivity("dinner",new string[0],start);Assert.NotNull(a);
                Assert.True(s.GoToCityActivity(a.Id));Assert.AreNotEqual(venue,s.CurrentPlace);
                Assert.False(s.CityPlayerCanWork(s.MainShop));
                for(int i=0;i<16000&&s.CurrentPlace!=venue&&a.Active;i++)Step(s,1);
                Assert.AreEqual(venue,s.CurrentPlace);Assert.False(a.EntryPaid,"Arrival alone must not order a meal");
                Assert.True(s.SelectVenueService("dinner",0),s.VenueServiceBlocker("dinner",0));
                for(int i=0;i<16000&&a.State!=CityActivityPhase.Running&&a.Active;i++)Step(s,1);
                Assert.AreEqual(CityActivityPhase.Running,a.State,a.EndReason);Assert.AreEqual(venue,s.CurrentPlace);
                Assert.True(a.EntryPaid);var cash=s.Ledger.Balance;
                Step(s,30);Assert.True(s.ChooseCityActivity(a.Id,0));
                var save=JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave()));
                using(var restored=GameSession.Load(s.City,save))
                {
                    restored.EventsEnabled=false;restored.Time.SetSpeed(8);
                    var loaded=restored.CityActivities.Single(x=>x.Id==a.Id);
                    Assert.True(loaded.EntryPaid);Assert.AreEqual(s.Ledger.Balance,restored.Ledger.Balance);
                    Assert.True(restored.ChooseCityActivity(loaded.Id,0));
                    Assert.True(restored.FinishManualCityActivity(loaded.Id));
                    Assert.AreEqual(CityActivityPhase.Completed,loaded.State,loaded.EndReason);
                    Assert.AreEqual(venue.Id,restored.CurrentPlace.Id);
                    Assert.AreEqual(cash,restored.Ledger.Balance,"Only the one entry payment is due for this meal");
                    Assert.AreEqual(1,restored.Ledger.Entries.Count(e=>e.SourceEventId==a.Id+":entry"));
                    Assert.False(restored.CancelCityActivity(loaded.Id));
                }
            }
        }
        [Test] public void FutureAppointmentWithEmptyJsonSeatRouteStillWalksToTheVenueAfterLoad()
        {
            using(var s=Make())
            {
                var venue=s.City.GetPlace("life_restaurant");
                var activity=s.ScheduleCityActivity("dinner",new string[0],s.Clock.Now.TotalMinutes+s.CityTravelMinutes(venue)+20);
                Assert.NotNull(activity);
                var save=JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave()));
                save.cityActivities.Single(x=>x.Id==activity.Id).PlayerVenueRoute=new CityRoute();
                using(var loaded=GameSession.Load(s.City,save))
                {
                    loaded.EventsEnabled=false;loaded.Time.SetSpeed(8);loaded.MainShop.Sim.Settings.BaseCustomersPerHour=0;
                    var a=loaded.CityActivities.Single(x=>x.Id==activity.Id);
                    Assert.IsNull(a.PlayerVenueRoute);Assert.True(loaded.GoToCityActivity(a.Id));
                    for(int i=0;i<16000&&loaded.CurrentPlace?.Id!=venue.Id&&a.Active;i++)Step(loaded,1);
                    Assert.AreEqual(venue.Id,loaded.CurrentPlace?.Id);
                    Assert.True(loaded.SelectVenueService("dinner",0),loaded.VenueServiceBlocker("dinner",0));
                    for(int i=0;i<16000&&a.State!=CityActivityPhase.Running&&a.Active;i++)Step(loaded,1);
                    Assert.AreEqual(CityActivityPhase.Running,a.State,a.EndReason);
                    Assert.AreEqual(venue.Id,loaded.CurrentPlace.Id);Assert.NotNull(a.PlayerVenueRoute);
                    var entrance=loaded.StandOf(loaded.City.GetPlace(venue.Id));
                    double dx=loaded.PlayerPosition.X-entrance.X,dy=loaded.PlayerPosition.Y-entrance.Y;
                    Assert.Less(dx*dx+dy*dy,100,"The restored actor remains at the actual restaurant in the current map, not the origin");
                }
            }
        }
        [Test] public void TenStreetNetworkHasRoutesToEveryConfiguredEntrance()
        {
            using(var s=Make())
            {
                Assert.GreaterOrEqual(s.City.Streets.Count,10);
                foreach(var place in s.City.Places)Assert.GreaterOrEqual(s.CityTravelMinutes(place),0,place.Id);
                Assert.GreaterOrEqual(s.CityCommercialProperties.Count(),20);
                Assert.GreaterOrEqual(s.CityPeople.Count(),40);
                Assert.AreEqual(s.CityPeople.Count(),s.CityPeople.Select(p=>p.PersonId).Distinct().Count());
            }
        }
    }
}
