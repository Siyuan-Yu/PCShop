using System;
using System.Linq;
using NUnit.Framework;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.Trade;
using PCShopSell.Core.World;

namespace PCShopSell.Tests
{
    public class GameSessionTests
    {
        internal static CityLayoutData Layout() => new CityLayoutData
        {
            distanceScale = 1,
            nodes = new[]
            {
                new LayoutNodeData { id = "st", x = 0, y = 0 },
                new LayoutNodeData { id = "s1", x = 10, y = 0 },
                new LayoutNodeData { id = "pc", x = 20, y = 0 },
                new LayoutNodeData { id = "home", x = 20, y = -50 },
                new LayoutNodeData { id = "mk", x = -100, y = 0 },
                new LayoutNodeData { id = "dl", x = -100, y = 10 },
                new LayoutNodeData { id = "st2", x = -100, y = -10 },
            },
            edges = new[]
            {
                new LayoutEdgeData { a = "st", b = "s1" },
                new LayoutEdgeData { a = "s1", b = "pc" },
                new LayoutEdgeData { a = "pc", b = "home", length = 500 },
                new LayoutEdgeData { a = "st", b = "mk", length = 2000 },
                new LayoutEdgeData { a = "mk", b = "dl" },
                new LayoutEdgeData { a = "mk", b = "st2" },
            },
            places = new[]
            {
                new LayoutPlaceData { id = "metro_a", name = "商业街站", kind = "station", node = "st" },
                new LayoutPlaceData { id = "tea", name = "奶茶店", kind = "shop", node = "s1", size = "large" },
                new LayoutPlaceData { id = "pc", name = "电脑店", kind = "shop", node = "pc", size = "small", player = true },
                new LayoutPlaceData { id = "flat", name = "出租屋", kind = "home", node = "home" },
                new LayoutPlaceData { id = "stall", name = "CPU 档口", kind = "wholesaler", node = "mk", sells = "Cpu,Gpu" },
                new LayoutPlaceData { id = "dealer", name = "车行", kind = "dealer", node = "dl" },
                new LayoutPlaceData { id = "metro_b", name = "市场站", kind = "station", node = "st2" },
                new LayoutPlaceData { id = "agency", name = "房产中介", kind = "agency", node = "st" },
            },
            patrols = new[] { new LayoutPatrolData { id = "p1", nodes = new[] { "s1", "st" } } },
        };

        internal static GameSession Make(long cash = 5000, int minute = 8 * 60, bool emptyBag = true, bool fixedStreetShop = false)
        {
            var layout = Layout();
            if (fixedStreetShop) layout.places.First(place => place.id == "tea").business = GameSession.PhoneBusiness;
            CityLayout city = CityLayout.FromData(layout);
            var s = new GameSession(city, 7, Money.FromYuan(cash), GameTimestamp.From(new GameDate(0), minute));
            if (emptyBag) PackTests.EmptyBag(s);
            return s;
        }

        /// <summary>按 1 倍速一帧帧推进直到到达（或超时）。</summary>
        internal static void RunTrip(GameSession s, int maxFrames = 20000)
        {
            for (int i = 0; i < maxFrames && s.Trip != null; i++) s.Tick(0.05);
        }

        internal static void Teleport(GameSession s, string placeId)
        {
            Place p = s.City.GetPlace(placeId);
            s.Leave();
            s.ArriveAtNode(p.NodeId);
            WaitUntilOpen(s, p);
            s.Enter(p);
        }

        internal static void PostFirstRecruitmentNotice(GameSession s)
        {
            s.Ledger.Credit(s.Clock.Today, ShopSimulation.SalesCategory, Money.FromYuan(100), "测试首单");
            s.RefreshQuestProgress();
            s.ConfirmOpeningSaleCompletion();
            s.VisitOpeningStaffTab();
            Assert.True(s.FinishOpeningStaffRoles());
            Assert.True(s.PostRecruitmentNotice());
        }

        /// <summary>别人的店打烊了进不去：把钟拨到当天开门的整点（不跑模拟）。</summary>
        internal static void WaitUntilOpen(GameSession s, Place p)
        {
            while (s.ClosedReason(p) != null && s.Clock.Now.MinuteOfDay < 23 * 60)
                s.Clock.Restore(s.Clock.Now.Date, (s.Clock.Now.MinuteOfDay / 60 + 1) * 60);
        }

        [Test]
        public void StartsAtHome_ShopClosed_WithStarterStock()
        {
            GameSession s = Make();
            Assert.AreEqual(s.Home, s.CurrentPlace);
            Assert.IsFalse(s.PlayerShop.IsOpen);
            Assert.IsFalse(s.PlayerShop.Stock.IsEmpty);
        }

        [Test]
        public void ShopLocationUsesEstimatedDailyPassingPeople()
        {
            using var s = Make();
            var place = s.PlayerShopPlace;
            double expected = s.ShopArrivalDemand(place) / (600.0 * ShopSettings.SizeFactor(place.Size));
            Assert.AreEqual(expected, s.PlayerShop.LocationFactor, 1e-9);
        }

        [Test]
        public void EnterShop_OpensIt_LeaveClosesIt()
        {
            GameSession s = Make();
            Teleport(s, "pc");
            Assert.IsTrue(s.PlayerShop.IsOpen);
            s.Leave();
            Assert.IsFalse(s.PlayerShop.IsOpen);
            Assert.IsNull(s.CurrentPlace);
        }

        [Test]
        public void UnleasedShopStaysClosedToVisitors_AndOwnShopCanBeEnteredAfterHours()
        {
            GameSession s = Make(minute: 22 * 60);
            Place tea = s.City.GetPlace("tea");
            s.Leave();
            s.ArriveAtNode(tea.NodeId);
            Assert.IsNotNull(s.ClosedReason(tea));
            Assert.IsFalse(s.Enter(tea), "晚上 10 点街上的店打烊了");
            Assert.IsNull(s.CurrentPlace);

            s.Clock.Restore(s.Clock.Now.Date, 10 * 60);
            Assert.IsFalse(s.Enter(tea), "正在营业的普通可租铺位也不能进入");
            Assert.IsTrue(s.BeginCityTravel(tea.Id));
            RunTrip(s);
            Assert.IsNull(s.CurrentPlace, "快捷前往只能停在未承租的铺位门口");
            Assert.IsNull(s.CityIntent, "到门口后不等待自动进店");
            Assert.IsTrue(s.SignPlayerWork(tea), "营业时仍可在门口签打工合同");

            s.Leave();
            s.Clock.Restore(s.Clock.Now.Date, 23 * 60);
            s.ArriveAtNode(s.PlayerShopPlace.NodeId);
            Assert.IsNull(s.ClosedReason(s.PlayerShopPlace));
            Assert.IsTrue(s.Enter(s.PlayerShopPlace), "自己的店半夜也能进");
        }

        [Test]
        public void Enter_RequiresStandingAtEntrance()
        {
            GameSession s = Make();
            s.Leave();
            s.ArriveAtNode("s1");
            Assert.Throws<InvalidOperationException>(() => s.Enter(s.PlayerShopPlace));
        }

        [Test]
        public void Walking_UsesTheSameClockAsStanding()
        {
            GameSession s = Make();
            Assert.IsTrue(s.GoTo("pc"));
            Assert.IsNull(s.CurrentPlace);
            using (var stationary = Make())
            {
                for (int i = 0; i < 20000 && s.Trip != null; i++) { s.Tick(.05); stationary.Tick(.05); }
                Assert.AreEqual(stationary.Clock.Now, s.Clock.Now);
            }
            Assert.AreEqual("pc", s.PlayerNodeId);
        }

        [Test]
        public void CompressedConnector_UsesTheSameClockAsStanding_AndKeepsFare()
        {
            GameSession s = Make();
            s.SetVehicle(VehicleKind.Taxi);
            Money before = s.Ledger.Balance;
            Assert.IsTrue(s.GoTo("mk"));
            using (var stationary = Make())
            {
                for (int i = 0; i < 20000 && s.Trip != null; i++) { s.Tick(.05); stationary.Tick(.05); }
                Assert.AreEqual(stationary.Clock.Now, s.Clock.Now);
            }
            Assert.AreEqual("mk", s.PlayerNodeId);
            Assert.AreEqual(Money.FromYuan(12), before - s.Ledger.Balance);
        }

        [Test]
        public void Retarget_MidTrip_CanReverseAgainBeforeReachingAJunction()
        {
            GameSession s = Make();
            Assert.IsTrue(s.GoTo("st"));
            for (int i = 0; i < 30; i++) s.Tick(0.05);
            Assert.IsNotNull(s.Trip);
            var start = s.PlayerPosition;
            Assert.That(start.Y, Is.GreaterThan(s.City.ViewPosition("home").Y).And.LessThan(0));
            Assert.IsTrue(s.GoTo("home"));
            Assert.AreEqual(start, s.PlayerPosition);
            Assert.Less(s.Trip.DirY, 0);
            Assert.IsTrue(s.GoTo("st"));
            Assert.AreEqual(start, s.PlayerPosition);
            Assert.Greater(s.Trip.DirY, 0);
            Assert.IsTrue(s.GoTo("home"));
            RunTrip(s);
            Assert.AreEqual("home", s.PlayerNodeId);
        }

        [Test]
        public void Sleep_AtHomeInDaytimeOrNight_WakesAtSelectedTime()
        {
            GameSession s = Make();
            Assert.IsTrue(s.SleepUntil(10*60));
            s.Clock.Restore(new GameDate(0),22*60);
            Assert.IsTrue(s.Sleep());
            Assert.AreEqual(8 * 60, s.Clock.MinuteOfDay);
            Assert.AreEqual(1, s.Clock.Today.TotalDays);
            s.Leave();
            s.Clock.AdvanceTo(22 * 60);
            Assert.IsFalse(s.Sleep());
        }

        [Test]
        public void StayingUpPast4_WithPositiveEnergy_DoesNotFaint()
        {
            GameSession s = Make();
            Teleport(s, "pc");
            string title = null;
            s.Popup += (t, _) => title = t;
            s.Clock.Restore(s.Clock.Today,3*60+50);s.Player.Energy=50;
            s.AdvanceClock(20);
            Assert.AreNotEqual("你晕倒了", title);
            Assert.AreEqual(s.City.GetPlace("pc"), s.CurrentPlace);
            Assert.AreEqual(4*60+10, s.Clock.MinuteOfDay);
        }

        [Test]
        public void Meals_EatTheStartingLunchboxes_WithoutPaying()
        {
            GameSession s = Make(emptyBag: false);
            Assert.AreEqual(GameSession.StartLunchboxes, s.Backpack.Lunchboxes);
            s.Player.Hunger = 30;
            s.AdvanceClock(5 * 60);
            Assert.AreEqual(Money.FromYuan(5000), s.Ledger.Balance, "吃的是背包里的饭盒");
            Assert.Less(s.Backpack.Lunchboxes, GameSession.StartLunchboxes);
            Assert.Greater(s.Player.Hunger, 30);
        }

        [Test]
        public void ExhaustionReminder_UsesEnergyRatherThanBedtime()
        {
            GameSession s = Make();
            s.Leave();
            s.Clock.Restore(s.Clock.Today,22*60+55);s.Player.Energy=50;
            int notices = 0;
            s.Notice += m => { if (m.Contains("精力已耗尽")) notices++; };
            s.AdvanceClock(10);
            Assert.AreEqual(0, notices);
            s.Player.Energy=0;Assert.AreEqual(1,notices);
        }

        [Test]
        public void Wholesaler_ClosedOnWeekendAndAtNight()
        {
            GameSession s = Make();
            s.Clock.AdvanceTo(10 * 60);
            Assert.IsTrue(s.IsWholesalerOpen);
            s.Clock.AdvanceTo(20 * 60);
            Assert.IsFalse(s.IsWholesalerOpen);
            s.Clock.Restore(new GameDate(5), 10 * 60);
            Assert.IsFalse(s.IsWholesalerOpen);
        }

        [Test]
        public void StallPurchase_GoesToCargo_UnloadsInShop()
        {
            GameSession s = Make();
            s.Clock.AdvanceTo(10 * 60);
            Teleport(s, "stall");
            Place stall = s.CurrentPlace;
            PartDef cpu = PartCatalog.Get("cpu1");
            Assert.IsTrue(s.StallPrice(stall, cpu) < s.Market.PriceOf(cpu));
            Assert.IsTrue(s.BuyAtStall(stall, cpu, 2));
            Assert.AreEqual(2, s.Cargo.Count(cpu));
            Assert.IsFalse(s.BuyAtStall(stall, PartCatalog.Get("ram0"), 1), "这家不卖内存");
            Assert.IsFalse(s.BuyAtStall(stall, PartCatalog.Get("gpu0"), 5), "走路带不了这么多显卡");

            Teleport(s, "pc");
            Assert.AreEqual(2, s.Cargo.Count(cpu), "进店不会自动卸货");
            Assert.IsTrue(s.UnloadBackpack());
            Assert.AreEqual(0, s.Cargo.Count(cpu));
            Assert.AreEqual(2, s.PlayerShop.Stock.Count(cpu));
        }

        [Test]
        public void StallPurchase_ByCourier_ArrivesAtShop()
        {
            GameSession s = Make();
            s.Clock.AdvanceTo(10 * 60);
            Teleport(s, "stall");
            Place stall = s.CurrentPlace;
            PartDef cpu = PartCatalog.Get("cpu1");
            s.SendByCourier = true;
            (Money fee, int minutes) = s.CourierQuote(true);
            Assert.IsTrue(fee.IsPositive);
            Assert.IsTrue(s.BuyAtStall(stall, cpu, 2));
            Assert.AreEqual(0, s.Cargo.Count(cpu), "叫车的不上身");
            int before = s.PlayerShop.Stock.Count(cpu);
            s.Leave();
            s.AdvanceClock(minutes + 1);
            Assert.AreEqual(before + 2, s.PlayerShop.Stock.Count(cpu));
        }

        [Test]
        public void Bargain_OncePerDay()
        {
            GameSession s = Make();
            s.Clock.AdvanceTo(10 * 60);
            Teleport(s, "stall");
            BargainResult r = s.Bargain(s.CurrentPlace);
            Assert.That(r, Is.EqualTo(BargainResult.Success).Or.EqualTo(BargainResult.Failed));
            Assert.AreEqual(BargainResult.AlreadyTried, s.Bargain(s.CurrentPlace));
        }

        [Test]
        public void Online_FromPhoneAnywhere_DeliveredNextMorning()
        {
            using var s = Make();
            s.EventsEnabled = false;
            PartDef ram = PartCatalog.Get("ram1");
            int before = s.PlayerShop.Stock.CountAll(ram);
            Assert.IsFalse(s.InPlayerShop, "不在店里也能用手机下单");
            Assert.IsTrue(s.PlaceOnlineOrder(Online1788.Shopping.Id, new[] { (ram, 2) }));
            var tomorrow = s.Clock.Today.AddDays(1);
            int deliveryMinute = Online1788.DeliveryMinuteOfDay;
            Assert.AreEqual(GameTimestamp.From(tomorrow, deliveryMinute).TotalMinutes, s.Online.Pending.Single().DeliverAtMinute);
            s.Clock.Restore(tomorrow, deliveryMinute - 2);
            s.AdvanceClock(1);
            Assert.AreEqual(before, s.PlayerShop.Stock.CountAll(ram));
            s.AdvanceClock(1);
            Assert.IsEmpty(s.Online.Pending);
            Assert.AreEqual(before + 2, s.PlayerShop.Stock.CountAll(ram));
        }

        [Test]
        public void Recommendation_RevealsHiddenStore()
        {
            GameSession s = Make();
            Assert.IsFalse(s.Online.IsDiscovered("s_zhou"));
            s.Clock.Restore(new GameDate(3), 23 * 60);
            s.AdvanceClock(60);
            Assert.IsTrue(s.Online.IsDiscovered("s_zhou"));
        }

        [Test]
        public void Tricycle_BuyAndCargoLimit()
        {
            GameSession s = Make();
            s.Clock.AdvanceTo(10 * 60);
            Teleport(s, "dealer");
            Assert.IsTrue(s.BuyVehicle(VehicleKind.Tricycle));
            Assert.IsTrue(s.SetVehicle(VehicleKind.Tricycle));
            Assert.AreEqual(40, s.Cargo.Capacity, 1e-9);
            s.Cargo.TryAdd(PartCatalog.Get("gpu0"), 10);
            Assert.IsFalse(s.SetVehicle(VehicleKind.Walk), "货太多不能改走路");
        }

        [Test]
        public void Police_CatchesTricycleInSight()
        {
            var layout = Layout();
            // Start within both the officer's sight and the distance they can cover before giving up.
            layout.nodes.Single(n => n.id == "s1").x = 5;
            using var s = new GameSession(CityLayout.FromData(layout), 7, Money.FromYuan(5000),
                GameTimestamp.From(new GameDate(0), 10 * 60));
            s.EventsEnabled = false;
            Teleport(s, "dealer");
            Assert.True(s.BuyVehicle(VehicleKind.Tricycle));
            Assert.True(s.SetVehicle(VehicleKind.Tricycle));
            foreach (Officer o in s.Police.Officers) o.OnDutyToday = true;
            s.Leave();
            s.ArriveAtNode("st");
            string title = null;
            s.Popup += (t, _) => title = t;
            for (int i = 0; i < 400 && title == null; i++) s.Tick(0.05);
            Assert.AreEqual("被交警抓到了", title);
        }

        [TestCase(1, 8)]
        [TestCase(2, 4)]
        [TestCase(4, 2)]
        [TestCase(8, 1)]
        public void Police_CloseScooterEncounterLeavesTimeToReact(int speed, int reactionSeconds)
        {
            var layout = Layout();
            layout.nodes.Single(n => n.id == "s1").x = .8;
            using var s = new GameSession(CityLayout.FromData(layout), 7, Money.FromYuan(5000),
                GameTimestamp.From(new GameDate(0), 10 * 60));
            s.EventsEnabled = false;
            s.Time.SetSpeed(speed);
            Teleport(s, "dealer");
            s.Flags.Add(GameSession.ScooterGuideCompleted);
            Assert.IsTrue(s.BuyVehicle(VehicleKind.EBike));
            Assert.IsTrue(s.SetVehicle(VehicleKind.EBike));
            s.Police.Officers.Single().OnDutyToday = true;
            s.Leave();
            s.ArriveAtNode("st");
            var before = s.Ledger.Balance;

            const double frame = 1.0 / 16;
            int reactionFrames = reactionSeconds * 16;
            s.Tick(frame);
            Assert.IsTrue(s.Police.AnyChasing);
            for (int i = 0; i < reactionFrames - 1; i++) s.Tick(frame);
            Assert.IsTrue(s.Police.AnyChasing);
            Assert.AreEqual(before, s.Ledger.Balance);

            s.Tick(frame);
            s.Tick(frame);
            Assert.IsFalse(s.Police.AnyChasing);
            Assert.AreEqual(before - PoliceSystem.Fine, s.Ledger.Balance);
        }

        [Test]
        public void Police_GivesUpWhenPlayerHidesInPlace()
        {
            GameSession s = Make();
            s.Clock.AdvanceTo(10 * 60);
            Teleport(s, "dealer");
            s.BuyVehicle(VehicleKind.Tricycle);
            s.SetVehicle(VehicleKind.Tricycle);
            foreach (Officer o in s.Police.Officers) o.OnDutyToday = true;
            s.Leave();
            s.ArriveAtNode("st");
            for (int i = 0; i < 400 && !s.Police.AnyChasing; i++) s.Tick(0.05);
            Assert.IsTrue(s.Police.AnyChasing);
            s.Enter(s.City.PlaceAtNode("st"));
            s.Tick(0.05);
            Assert.IsFalse(s.Police.AnyChasing);
        }

        [Test]
        public void Police_IgnoresWalkers()
        {
            GameSession s = Make();
            s.Clock.AdvanceTo(10 * 60);
            foreach (Officer o in s.Police.Officers) o.OnDutyToday = true;
            s.Leave();
            s.ArriveAtNode("st");
            for (int i = 0; i < 400; i++) s.Tick(0.05);
            Assert.IsFalse(s.Police.AnyChasing);
        }

        [Test]
        public void Metro_MovesBetweenStations()
        {
            GameSession s = Make();
            Teleport(s, "metro_a");
            Assert.IsTrue(s.TakeMetro());
            Assert.AreEqual("metro_b", s.CurrentPlace.Id);
            Assert.AreEqual(8 * 60 + GameSession.MetroMinutes, s.Clock.MinuteOfDay);
        }

        [Test]
        public void Hiring_CandidatesNextMorning_EmployeeKeepsShopOpen()
        {
            GameSession s = Make();
            Teleport(s, "pc");
            PostFirstRecruitmentNotice(s);
            s.Leave();
            s.Clock.Restore(new GameDate(1), 8 * 60 + 50);
            s.AdvanceClock(20);
            Assert.AreEqual(4, s.Candidates.Count);
            Assert.IsTrue(s.Hire(0));
            Assert.AreEqual(3, s.Candidates.Count);
            Assert.AreEqual(s.CityEmployeeAvailable(s.Employee,s.MainShop),s.PlayerShop.IsOpen,"雇佣本身不能绕过真实到岗");
            for(int i=0;i<180&&!s.CityEmployeeAvailable(s.Employee,s.MainShop);i++)s.AdvanceClock(1);
            Assert.IsTrue(s.CityEmployeeAvailable(s.Employee,s.MainShop),"录用后沿真实路线到岗");
            Assert.AreEqual(s.PlayerShopPlace.Id,s.CityPersonState(s.PersonIdOf(s.Employee)).LocationPlaceId);
            Assert.IsTrue(s.PlayerShop.IsOpen, "员工在岗，玩家不在也营业");
            Money before = s.Ledger.Balance;
            s.Clock.Restore(new GameDate(1), 23 * 60);
            s.AdvanceClock(120);
            Assert.IsTrue(s.Ledger.Balance < before, "发了工资");
        }

        [Test]
        public void WeekBoundaryChargesShopAndHomeRent_MonthBoundaryDoesNotChargeHomeAgain()
        {
            GameSession s = Make();
            s.EventsEnabled = false;
            int chargeDay = s.Lease.SignedDay + GameDate.DaysPerWeek;
            while (new GameDate(chargeDay).Weekday != GameWeekday.Sunday) chargeDay++;
            s.Clock.Restore(new GameDate(chargeDay - 1), 23 * 60);
            Money beforeWeek = s.Ledger.Balance;
            s.AdvanceClock(61);
            Assert.AreEqual(s.CurrentShopRent + Money.FromYuan(500), beforeWeek - s.Ledger.Balance);

            s.Clock.Restore(new GameDate(29), 23 * 60);
            Money before = s.Ledger.Balance;
            s.AdvanceClock(61);
            Assert.AreEqual(Money.Zero, before - s.Ledger.Balance);
            Assert.IsTrue(s.MonthGoalEvaluated);
        }

        [Test]
        public void ThreeNegativeDays_ContinueLifeAndKeepProgress()
        {
            GameSession s = Make(cash: 0);
            s.EventsEnabled=false;
            s.Ledger.ForceDebit(s.Clock.Today, "测试", Money.FromYuan(10000));
            Teleport(s, "flat");
            for (int i = 0; i < 4 && !s.IsGameOver; i++)
            {
                s.Clock.Restore(new GameDate(i), 22 * 60);
                s.Sleep();
            }
            Assert.IsFalse(s.IsGameOver,"现金短缺不清档，仍可休息、打工和处置资产");
            Assert.Less(s.Ledger.Balance.Cents,0,"欠款仍保留，不能免费抹掉债务");
            var saved=s.CreateSave();
            using(var restored=GameSession.Load(s.City,saved))
            {
                Assert.False(restored.IsGameOver);Assert.AreEqual(s.Ledger.Balance,restored.Ledger.Balance);
                foreach(var line in s.PlayerShop.Stock.Lines())Assert.AreEqual(line.Count,restored.PlayerShop.Stock.Count(line.Part));
            }
        }

        [Test]
        public void SaveAndLoad_RoundTrips()
        {
            GameSession s = Make();
            s.Clock.AdvanceTo(10 * 60);
            Teleport(s, "stall");
            s.BuyAtStall(s.CurrentPlace, PartCatalog.Get("cpu0"), 2);
            Teleport(s, "pc");
            s.SetMarkup(1.3);
            s.PlaceOnlineOrder("s_mid", new[] { (PartCatalog.Get("ssd1"), 3) });

            SaveData data = s.CreateSave();
            GameSession l = GameSession.Load(s.City, data);

            Assert.AreEqual(s.Ledger.Balance, l.Ledger.Balance);
            Assert.AreEqual(s.Ledger.Entries.Count, l.Ledger.Entries.Count);
            Assert.AreEqual(s.Clock.Now, l.Clock.Now);
            Assert.AreEqual(s.PlayerShop.Stock.UsedSpace, l.PlayerShop.Stock.UsedSpace, 1e-9);
            Assert.AreEqual(1.3, l.PlayerShop.Markup, 1e-9);
            Assert.AreEqual(1, l.Online.Pending.Count);
            Assert.AreEqual("pc", l.CurrentPlace.Id);
            Assert.IsTrue(l.PlayerShop.IsOpen);
            Assert.AreEqual(s.Market.Index(PartCategory.Gpu), l.Market.Index(PartCategory.Gpu), 1e-12);
            Assert.AreEqual(s.Random.State, l.Random.State);
        }

        [Test]
        public void DisplayPc_AssembledInShop_SurvivesSave()
        {
            GameSession s = Make();
            s.Clock.AdvanceTo(10 * 60);
            Teleport(s, "pc");
            foreach (PartDef p in PartCatalog.BuildList(0)) s.PlayerShop.Stock.ForceAdd(p, 1);
            var t0 = s.Clock.Now;
            Assert.IsTrue(s.AssembleDisplayPc(0));
            Assert.Greater(t0.MinutesUntil(s.Clock.Now), 0);
            Assert.IsFalse(s.AssembleDisplayPc(0));

            GameSession l = GameSession.Load(s.City, s.CreateSave());
            Assert.AreEqual(1, l.PlayerShop.DisplayPcs.Count);
            Assert.AreEqual(0, l.PlayerShop.DisplayPcs[0]);
        }

        [Test]
        public void RealLayout_MatchesDesign()
        {
            string json = System.IO.File.ReadAllText("Assets/Resources/Data/city_layout.json");
            CityLayout city = CityLayout.FromData(UnityEngine.JsonUtility.FromJson<CityLayoutData>(json));
            var shops = city.OfKind(PlaceKind.Shop).ToList();
            var original=shops.Where(p=>p.StreetId=="s_start").ToList();
            Assert.AreEqual(18, original.Count, "保留原商业街18间商铺及独立中介/车行");
            Assert.AreEqual(10,city.Streets.Count,"十个互联街区");
            Assert.GreaterOrEqual(shops.Count(p=>p.IsTradable),20,"全城可规划收购至少20个具体单元");
            foreach(var street in city.Streets)Assert.GreaterOrEqual(city.Places.Count(p=>p.StreetId==street.id),2,street.id+"至少两个功能点");
            Assert.AreEqual(1, city.OfKind(PlaceKind.Agency).Count());
            Place dealer = city.FirstOfKind(PlaceKind.Dealer);
            Assert.IsNotNull(dealer);
            Assert.AreEqual(0, city.Map.GetNode(dealer.NodeId).Y, 1e-9, "车行在商业街上，不在电子市场");
            Assert.AreEqual(4, original.Count(p => p.Size == PCShopSell.Core.Shop.ShopSize.Large));
            Assert.AreEqual(7, original.Count(p => p.Size == PCShopSell.Core.Shop.ShopSize.Medium));
            Assert.AreEqual(7, original.Count(p => p.Size == PCShopSell.Core.Shop.ShopSize.Small));

            var s = new GameSession(city, 1, Money.FromYuan(5000), GameTimestamp.From(new GameDate(0), 480));
            Assert.AreEqual(s.LocationFactorOf(s.PlayerShopPlace), s.PlayerShop.LocationFactor, 1e-9, "模拟使用每日经过人数计算的位置影响");
            foreach(var unit in shops.Where(p=>p.StreetId!="s_start"&&p.IsTradable))
            {
                var paths=city.OfKind(PlaceKind.Station).Select(station=>Pathfinder.FindPath(city.Map,station.NodeId,unit.NodeId)).Where(path=>path.Found).ToArray();
                Assert.IsNotEmpty(paths,unit.Id+"应有实际可达地铁");
                Assert.AreEqual(paths.Min(path=>path.Distance),s.StationDistance(unit),1e-9,unit.Id+"使用最近可达地铁");
                Assert.Greater(s.FootfallOf(unit).DailyPassers,0);
            }
            double toMarket = Pathfinder.FindPath(city.Map, s.PlayerShopPlace.NodeId, city.GetPlace("stall_cpu").NodeId).Distance;
            double toHome = Pathfinder.FindPath(city.Map, s.PlayerShopPlace.NodeId, s.Home.NodeId).Distance;
            Assert.That(toMarket, Is.InRange(1800, 2400), "电子市场约 2 公里");
            Assert.That(toHome, Is.InRange(450, 750), "出租屋约 5 条街");
            Assert.AreEqual(3, city.Patrols.Count);
            foreach (Place p in city.OfKind(PlaceKind.Wholesaler)) Assert.Greater(p.Sells.Count, 0);
            foreach (PartCategory c in PartCatalog.Categories)
                Assert.IsTrue(city.OfKind(PlaceKind.Wholesaler).Any(p => p.Sells.Contains(c)), $"有档口卖 {c}");
        }

        [Test]
        public void FullDay_Simulation_IsStable()
        {
            GameSession s = Make();
            Teleport(s, "pc");
            for (int i = 0; i < 300; i++)
            {
                s.AdvanceClock(2);
                if (s.PlayerShop.Queue.Count > 0) s.Checkout(s.PlayerShop.Queue[0].Id);
            }
            Assert.GreaterOrEqual(s.PlayerShop.TodayCustomers, 0);
            Assert.IsFalse(s.IsGameOver);
        }
    }
}
