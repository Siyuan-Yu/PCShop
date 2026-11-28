using NUnit.Framework;
using System;
using System.Linq;
using System.Reflection;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;

namespace PCShopSell.Tests
{
    /// <summary>WASD 自由走路：走廊内任意方向、贴边滑动、移动和静止统一计时、进门、接管自动前往。</summary>
    public class SteerTests
    {
        // 测试地图：st(0,0) — s1(10,0) — pc(20,0) — home(20,-50)；st — mk(-100,0)。
        private static GameSession AtStreet(string node = "st", long cash = 5000)
        {
            GameSession s = GameSessionTests.Make(cash, 10 * 60, fixedStreetShop: true);
            s.Leave();
            s.ArriveAtNode(node);
            return s;
        }

        private static void Walk(GameSession s, double dx, double dy, int ticks, double dt = 0.1)
        {
            s.SetSteer(dx, dy);
            for (int i = 0; i < ticks; i++) s.Tick(dt);
            s.SetSteer(0, 0);
        }

        [TestCase(5)] [TestCase(7)]
        public void LakeRoadAndPavingFormOneContinuousWalkableSurface(int roadWidth)
        {
            using(var s=DistrictProgressionTests.Make())
            {
                var edge=s.City.Map.Nodes.SelectMany(n=>s.City.Map.NeighborsOf(n.Id).Select(e=>new {A=s.City.ViewPosition(n.Id),B=s.City.ViewPosition(e.To)}))
                    .First(e=>GameSession.CityRoadWidth(e.A,e.B)==roadWidth && Math.Abs(e.A.X-e.B.X)+Math.Abs(e.A.Y-e.B.Y)>5);
                double dx=edge.B.X-edge.A.X,dy=edge.B.Y-edge.A.Y,length=Math.Sqrt(dx*dx+dy*dy);
                var middle=new MapPoint((edge.A.X+edge.B.X)/2,(edge.A.Y+edge.B.Y)/2);
                var constrain=typeof(GameSession).GetMethod("Constrain",BindingFlags.Instance|BindingFlags.NonPublic);
                // Probe the full crossing, including both old curb lines and outer paving.
                for(double offset=-roadWidth/2.0-1.3;offset<=roadWidth/2.0+1.3;offset+=.2)
                {
                    var want=new MapPoint(middle.X-dy/length*offset,middle.Y+dx/length*offset);
                    var actual=(MapPoint)constrain.Invoke(s,new object[]{want});
                    Assert.That(actual.X,Is.EqualTo(want.X).Within(.00001),"Street width "+roadWidth+" offset "+offset);
                    Assert.That(actual.Y,Is.EqualTo(want.Y).Within(.00001),"Street width "+roadWidth+" offset "+offset);
                }
            }
        }

        [Test]
        public void RiverParkFootpathReachesTheWholeRingAndLeavesTheWaterClosed()
        {
            using(var session=DistrictProgressionTests.Make())
            {
                var place=session.City.GetPlace("life_park");
                var walk=new ParkPondWalk(place.Width,place.Depth,place.Heading,session.DoorOf(place));
                var constrain=typeof(GameSession).GetMethod("Constrain",BindingFlags.Instance|BindingFlags.NonPublic);
                double Deviation(MapPoint desired)
                {
                    var actual=(MapPoint)constrain.Invoke(session,new object[]{desired});
                    return Math.Abs(actual.X-desired.X)+Math.Abs(actual.Y-desired.Y);
                }
                var entry=walk.Centerline(3*ParkPondWalk.Segments/4);
                Assert.That(Deviation(walk.World(new MapPoint(0,entry.Y*.5))),Is.LessThan(.001));
                for(int i=0;i<ParkPondWalk.Segments;i++)
                {
                    var point=walk.World(walk.Centerline(i));
                    Assert.That(Deviation(point),Is.LessThan(.001));
                    Assert.That(walk.HeightAt(point.X,point.Y),Is.EqualTo(ParkPondWalk.Top).Within(.001));
                }
                var water=walk.World(new MapPoint(0,walk.CenterZ));
                Assert.That(Deviation(water),Is.GreaterThan(1));
                Assert.That(walk.HeightAt(water.X,water.Y),Is.Zero);
                var outerBend=walk.World(new MapPoint(12.208,19.405));
                Assert.That(walk.HeightAt(outerBend.X,outerBend.Y),Is.EqualTo(ParkPondWalk.Top).Within(.001));
                Assert.That(session.SetVehicle(VehicleKind.Taxi),Is.True);
                Assert.That(Deviation(walk.World(walk.Centerline(ParkPondWalk.Segments/4))),Is.GreaterThan(1));
            }
        }

        [Test]
        public void Steer_FreeDirection_MovesDiagonally()
        {
            GameSession s = AtStreet("s1");
            Walk(s, 1, 1, 3); // 斜着走，x、y 都变
            Assert.IsTrue(s.OffNode);
            Assert.Greater(s.PlayerPosition.X, 10);
            Assert.Greater(s.PlayerPosition.Y, 0);
            Assert.IsNull(s.Trip, "手动走路不产生 Trip");
        }

        [TestCase(1)]
        [TestCase(8)]
        public void ApproachingNumber22StopsAtTheWallAndKeepsTheDoorReachable(int speed)
        {
            using var s = DistrictProgressionTests.Make();
            var residence = s.City.GetPlace("residence_s_oldhomes_22");
            var door = s.DoorOf(residence);
            var street = s.City.ViewPosition(residence.NodeId);
            s.Leave();
            s.ArriveAtNode(residence.NodeId);
            s.Time.SetSpeed(speed);
            Walk(s, door.X - street.X, door.Y - street.Y, 30);

            var stop = s.PlayerPosition;
            double yaw = residence.Heading * Math.PI / 180;
            double depth = (stop.X - door.X) * Math.Sin(yaw) + (stop.Y - door.Y) * Math.Cos(yaw);
            Assert.That(depth, Is.InRange(-.3, -.001));
            Assert.AreSame(residence, s.NearbyPlace);
        }

        [Test]
        public void SaveInsideNumber22RestoresOutsideTheWall()
        {
            using var s = DistrictProgressionTests.Make();
            var residence = s.City.GetPlace("residence_s_oldhomes_22");
            var door = s.DoorOf(residence);
            double yaw = residence.Heading * Math.PI / 180;
            var save = s.CreateSave();
            save.currentPlace = null;
            save.playerNode = residence.NodeId;
            save.cityPlayerOffNode = true;
            save.cityPlayerX = door.X + Math.Sin(yaw);
            save.cityPlayerY = door.Y + Math.Cos(yaw);
            using var restored = GameSession.Load(s.City, save);

            var stop = restored.PlayerPosition;
            double depth = (stop.X - door.X) * Math.Sin(yaw) + (stop.Y - door.Y) * Math.Cos(yaw);
            Assert.That(depth, Is.InRange(-.3, -.001));
            Assert.AreSame(residence, restored.NearbyPlace);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Walking_ManualAndAutomatic_UseTheSamePhysicalMetersPerMinute(bool automatic)
        {
            using (var s = AtStreet("st"))
            {
                s.Time.SetSpeed(1);
                if (automatic) Assert.IsTrue(s.GoTo("mk"));
                else s.SetSteer(-1, 0);
                for (int i = 0; i < 10; i++) s.Tick(.1);
                double lane = automatic ? GameSession.ShoppingFrontY - GameSession.SidewalkInset : 0;
                double physical = CityTravelTiming.PlayerScaledSecondsMeters(Vehicles.Walk, PCShopSell.Core.Time.TimeController.WorldRate, s.Time.SecondsPerMinuteAt1x);
                double roadScale = CityTravelTiming.EdgeMeters(s.City, "st", "mk") / 100;
                Assert.That(s.PlayerPosition.X, Is.EqualTo(-(physical - lane * s.City.DistanceScale) / roadScale).Within(.0001));
                Assert.That(s.PlayerPosition.Y, Is.EqualTo(lane).Within(.0001));
            }
        }

        [Test]
        public void Steer_AcrossStreet_StopsAtCorridorEdge()
        {
            GameSession s = AtStreet("s1");
            Walk(s, 0, 1, 100); // 垂直街道一路走：到人行道边就停
            Assert.AreEqual(GameSession.MainStreetHalfWidth, s.PlayerPosition.Y, 1e-6);
            Assert.AreEqual(10.0, s.PlayerPosition.X, 1e-6);
        }

        [Test]
        public void Steer_AgainstEdge_SlidesAlong()
        {
            // Leave enough straight road for the calibrated pace: s1 is close enough to the
            // rounded terminal cap that a five-tick diagonal now reaches that cap instead.
            GameSession s = AtStreet("st");
            Walk(s, 0, 1, 100);
            double x = s.PlayerPosition.X;
            Walk(s, 1, 1, 5); // 斜着顶边：y 不再增加，x 继续
            Assert.AreEqual(GameSession.MainStreetHalfWidth, s.PlayerPosition.Y, 1e-6);
            Assert.Greater(s.PlayerPosition.X, x + 1);
        }

        [Test] public void DiagonalWallSlideDoesNotConvertBlockedMotionIntoExtraHorizontalSpeed()
        {
            using(var s=AtStreet("st"))
            {
                s.Time.SetSpeed(1);
                Walk(s,0,1,100);double x=s.PlayerPosition.X;
                Walk(s,1,1,2);
                double intended=CityTravelTiming.PlayerScaledSecondsMeters(Vehicles.Walk,
                    .2*PCShopSell.Core.Time.TimeController.WorldRate,s.Time.SecondsPerMinuteAt1x)/System.Math.Sqrt(2);
                Assert.AreEqual(x+intended,s.PlayerPosition.X,.01);
                Assert.AreEqual(GameSession.MainStreetHalfWidth,s.PlayerPosition.Y,1e-6);
            }
        }

        [Test]
        public void Steer_PastEndOfRoad_StopsAtEndCap()
        {
            GameSession s = AtStreet("st");
            Walk(s, 1, 0, 100);
            Assert.AreEqual(20.0 + GameSession.MainStreetHalfWidth, s.PlayerPosition.X, 1e-6);
            Assert.AreEqual("pc", s.PlayerNodeId);
        }

        [Test]
        public void Steer_Time_MatchesStandingEvenOnCompressedRoad()
        {
            using (var s = AtStreet("pc"))
            using (var idle = AtStreet("pc"))
            {
                s.SetSteer(0, -1);
                for (int i = 0; i < 300 && s.PlayerPosition.Y > -49.99; i++) { s.Tick(.1); idle.Tick(.1); }
                Assert.AreEqual("home", s.PlayerNodeId);
                Assert.AreEqual(idle.Clock.Now, s.Clock.Now);
            }
        }

        [Test]
        public void Steer_CanStopAnywhere_AndTurnBack()
        {
            GameSession s = AtStreet("st");
            Walk(s, 1, 0, 2, .02);
            double x = s.PlayerPosition.X;
            Assert.Greater(x, 0);
            Walk(s, 1, 0, 2, .02);
            Assert.Greater(s.PlayerPosition.X, x, "继续走");
            double mid = s.PlayerPosition.X;
            Walk(s, -1, 0, 3, .02);
            Assert.Less(s.PlayerPosition.X, mid, "掉头往回走");
        }

        [Test]
        public void Taxi_CannotBeSteered()
        {
            GameSession s = AtStreet("st");
            Assert.IsTrue(s.SetVehicle(VehicleKind.Taxi));
            Assert.IsFalse(s.CanSteer);
            Walk(s, 1, 0, 20);
            Assert.AreEqual("st", s.PlayerNodeId);
            Assert.IsFalse(s.OffNode);
        }

        [Test]
        public void EnterNearby_FromStorefrontSide_SnapsToDoor()
        {
            GameSession s = AtStreet("s1");
            Walk(s, 0, 1, 100); // 贴着店面一侧的人行道站着，离门口 4 米多
            Walk(s, -1, 0, 1, 0.02); // 往西走一点，仍留在真实门口半径内
            Assert.IsNotNull(s.NearbyPlace);
            Assert.AreEqual("tea", s.NearbyPlace.Id);
            Assert.IsTrue(s.EnterNearby());
            Assert.AreEqual("tea", s.CurrentPlace.Id);
            Assert.AreEqual("s1", s.PlayerNodeId);
            Assert.IsFalse(s.OffNode);
        }

        [Test]
        public void EnterNearby_ClosedShop_StaysAtDoor()
        {
            GameSession s = AtStreet("s1");
            Walk(s, 0, 1, 100);
            Walk(s, -1, 0, 1, 0.02);
            Assert.AreEqual("tea", s.NearbyPlace.Id);
            s.Clock.Restore(s.Clock.Now.Date, 22 * 60);
            MapPoint before = s.PlayerPosition;
            Assert.IsFalse(s.EnterNearby(), "打烊了进不去，只提示");
            Assert.IsNull(s.CurrentPlace);
            Assert.IsTrue(s.OffNode, "人还站在门口的人行道上");
            Assert.AreEqual(before.X, s.PlayerPosition.X, 1e-9, "没被挪到马路中间");
            Assert.AreEqual(before.Y, s.PlayerPosition.Y, 1e-9);
        }

        [Test]
        public void EnterNearby_FromMiddleOfRoad_Fails()
        {
            GameSession s = AtStreet("s1");
            Walk(s, 0, 1, 2, .01); // 店门正前方，但人还在马路中间
            Assert.Less(s.PlayerPosition.Y, GameSession.ShoppingFrontY - GameSession.EnterRadius);
            Assert.IsNull(s.NearbyPlace);
        }

        [Test]
        public void EnterNearby_FarFromDoors_Fails()
        {
            GameSession s = AtStreet("st");
            Walk(s, -1, 0, 20); // 往 mk 方向走一小段（画面 100 米的长路）
            Assert.IsNull(s.NearbyPlace);
            Assert.IsFalse(s.EnterNearby());
        }

        [Test]
        public void GoTo_FromFreePosition_StillArrives()
        {
            GameSession s = AtStreet("st");
            Walk(s, 1, 1, 5);
            Assert.IsTrue(s.OffNode);
            Assert.IsTrue(s.GoTo("pc"));
            GameSessionTests.RunTrip(s);
            Assert.AreEqual("pc", s.PlayerNodeId);
            Assert.AreEqual(20, s.PlayerPosition.X, 1e-6);
            Assert.AreEqual(GameSession.ShoppingFrontY - GameSession.SidewalkInset, s.PlayerPosition.Y, 1e-6, "步行停在人行道上");
        }

        [Test]
        public void GoToPlace_WalksOnSidewalk_AndStopsAtDoor()
        {
            GameSession s = AtStreet("st");
            Place pc = s.City.GetPlace("pc");
            Assert.IsTrue(s.GoTo(pc));
            double sidewalk = GameSession.ShoppingFrontY - GameSession.SidewalkInset;
            for (int i = 0; i < 200 && s.Trip != null; i++)
            {
                s.Tick(0.05);
                if (s.Trip != null && s.PlayerPosition.X > 1) Assert.GreaterOrEqual(s.PlayerPosition.Y, sidewalk - 1e-6, "不走马路中间");
            }
            Assert.IsNull(s.Trip);
            MapPoint door = s.DoorOf(pc);
            Assert.Less(System.Math.Abs(s.PlayerPosition.X - door.X) + System.Math.Abs(s.PlayerPosition.Y - door.Y), 1.0, "停在门口");
            Assert.AreSame(pc, s.NearbyPlace);
            Assert.IsTrue(s.Enter(pc));
        }

        [Test]
        public void Leave_PutsPlayerAtDoor_NotRoadCentre()
        {
            GameSession s = AtStreet("s1");
            Place tea = s.City.GetPlace("tea");
            Assert.IsTrue(s.Enter(tea));
            s.Leave();
            Assert.IsTrue(s.OffNode);
            Assert.Greater(s.PlayerPosition.Y, GameSession.ShoppingFrontY - 1);
            Assert.AreSame(tea, s.NearbyPlace);
        }

        [Test]
        public void GoToPlace_FromInsideAnotherShop_LeavesByTheDoor()
        {
            GameSession s = AtStreet("s1");
            Assert.IsTrue(s.Enter(s.City.GetPlace("tea")));
            Place pc = s.City.GetPlace("pc");
            Assert.IsTrue(s.GoTo(pc));
            Assert.Greater(s.PlayerPosition.Y, GameSession.ShoppingFrontY - 1, "从店门口出发");
            GameSessionTests.RunTrip(s);
            Assert.AreSame(pc, s.NearbyPlace);
        }

        [Test]
        public void Steer_TakesOverFromAutoTravel()
        {
            GameSession s = AtStreet("st");
            Assert.IsTrue(s.GoTo("home"));
            for (int i = 0; i < 5; i++) s.Tick(0.1);
            Assert.IsNotNull(s.Trip);

            Walk(s, -1, 0, 100); // 反方向走：应当接管
            Assert.IsNull(s.Trip);
            Assert.Less(s.PlayerPosition.X, 0);
        }

        [Test]
        public void Enter_WhileFree_IsRefused()
        {
            GameSession s = AtStreet("st");
            Walk(s, 1, 0, 5);
            Assert.IsTrue(s.OffNode);
            Assert.IsFalse(s.Enter(s.City.GetPlace("tea")));
        }
    }
}
