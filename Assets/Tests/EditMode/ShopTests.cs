using System;
using System.Linq;
using NUnit.Framework;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Market;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Tests
{
    public class TimeControllerTests
    {
        [Test]
        public void Tick_AccumulatesFractionalMinutes()
        {
            var t = new TimeController(0.25);
            t.SetSpeed(1);
            Assert.AreEqual(0, t.Tick(0.1));
            Assert.AreEqual(0, t.Tick(0.1));
            Assert.AreEqual(1, t.Tick(0.1));
        }

        [TestCase(1, "0.5×")]
        [TestCase(2, "1×")]
        [TestCase(4, "2×")]
        [TestCase(8, "4×")]
        public void Speed_LabelMatchesTheWorldRate(int speed, string label)
        {
            var t = new TimeController(0.25);
            t.SetSpeed(speed);
            Assert.AreEqual(label, TimeController.SpeedLabel(t.Speed));
            Assert.AreEqual(speed, t.Tick(0.25));
        }

        [Test]
        public void HoldAndPause_StopTime()
        {
            var t = new TimeController(0.25);
            t.Hold();
            Assert.AreEqual(0, t.Tick(0.25));
            t.Release();
            t.SetPaused(true);
            Assert.AreEqual(0, t.Tick(0.25));
            t.SetSpeed(1);
            Assert.IsTrue(t.IsRunning);
            Assert.AreEqual(1, t.Tick(0.25));
        }

        [Test]
        public void LongFrame_IsClamped()
        {
            var t = new TimeController(0.25);
            Assert.AreEqual("1×", TimeController.SpeedLabel(t.Speed));
            Assert.AreEqual(2, t.Tick(5.0));
        }

        [Test]
        public void Release_WithoutHold_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => new TimeController().Release());
        }
    }

    public class ShopSimulationTests
    {
        internal static ShopSettings BusySettings() => new ShopSettings
        {
            BaseCustomersPerHour = 600,
            HourFactors = Enumerable.Repeat(1.0, 24).ToArray(),
            CashCarryChance = 1.0,
            MinBrowseMinutes = 2,
            MaxBrowseMinutes = 2,
            PatienceMinutes = 5,
            BuildOrderChance = 0,
        };

        private sealed class Rig
        {
            public GameClock Clock;
            public Ledger Ledger;
            public HardwareMarket Market;
            public ShopSimulation Shop;
        }

        private static Rig Make(ShopSettings settings, ulong seed = 1, bool stock = true)
        {
            var rng = new GameRandom(seed);
            var r = new Rig
            {
                Clock = new GameClock(new GameDate(0), 10 * 60),
                Ledger = new Ledger(),
            };
            r.Market = new HardwareMarket(rng);
            r.Shop = new ShopSimulation("s", ShopSize.Large, r.Clock, r.Ledger, r.Market, rng, settings);
            r.Shop.Markup = 1.0;
            if (stock)
            {
                foreach (PartDef p in PartCatalog.All) r.Shop.Stock.ForceAdd(p, 20);
            }
            return r;
        }

        [Test]
        public void ClosedShop_GetsNoCustomers()
        {
            Rig r = Make(BusySettings());
            r.Clock.Advance(120);
            Assert.AreEqual(0, r.Shop.TodayCustomers);
        }

        [Test]
        public void OpenShop_CustomersPickStockThenQueue()
        {
            Rig r = Make(BusySettings());
            int before = r.Shop.Stock.Lines().Sum(l => l.Count);
            r.Shop.PlayerPresent = true;
            r.Clock.Advance(3);
            Assert.Greater(r.Shop.TodayCustomers, 0);
            Assert.Greater(r.Shop.Queue.Count, 0);
            Assert.IsTrue(r.Shop.Queue.All(c => c.State == CustomerState.WaitingCheckout && c.Item != null));
            Assert.AreEqual(before - r.Shop.Queue.Count, r.Shop.Stock.Lines().Sum(l => l.Count));
        }

        [Test]
        public void Checkout_CreditsLedgerAndReturnsMinutes()
        {
            Rig r = Make(BusySettings());
            r.Shop.PlayerPresent = true;
            r.Clock.Advance(3);
            ShopCustomer c = r.Shop.Queue[0];

            int minutes = r.Shop.Checkout(c.Id);

            Assert.AreEqual(r.Shop.Settings.CheckoutMinutesCash, minutes);
            Assert.AreEqual(c.Spend, r.Ledger.Balance);
            Assert.AreEqual(r.Shop.PriceOf(c.Item), c.Spend);
            Assert.AreEqual(CustomerState.Paid, c.State);
            Assert.AreEqual(-1, r.Shop.Checkout(c.Id));
        }

        [Test]
        public void WaitingTooLong_CustomerLeaves_ItemReturned()
        {
            Rig r = Make(BusySettings());
            r.Shop.PlayerPresent = true;
            r.Clock.Advance(3);
            ShopCustomer c = r.Shop.Queue[0];
            PartDef item = c.Item;
            int stockBefore = r.Shop.Stock.Count(item);
            r.Shop.Settings.BaseCustomersPerHour = 0;
            r.Clock.Advance(10);
            Assert.AreEqual(CustomerState.Left, c.State);
            Assert.AreEqual(LeaveReason.Impatient, c.Reason);
            Assert.Greater(r.Shop.Stock.Count(item), stockBefore);
        }

        [Test]
        public void DisplayPc_AssembleUsesParts_DisassembleReturnsParts_SlotsLimited()
        {
            Rig r = Make(BusySettings());
            PartDef cpu = PartCatalog.BuildList(1).First();
            int before = r.Shop.Stock.CountAll(cpu);
            Assert.IsTrue(r.Shop.AssembleForDisplay(1));
            Assert.AreEqual(before - 1, r.Shop.Stock.CountAll(cpu));
            Assert.AreEqual(1, r.Shop.DisplayCount(1));
            Assert.IsTrue(r.Shop.DisassembleDisplay(1));
            Assert.AreEqual(before, r.Shop.Stock.CountAll(cpu));
            Assert.IsFalse(r.Shop.DisassembleDisplay(1));

            for (int i = 0; i < r.Shop.DisplaySlots; i++) Assert.IsTrue(r.Shop.AssembleForDisplay(0));
            Assert.IsFalse(r.Shop.AssembleForDisplay(0));

            Rig empty = Make(BusySettings(), stock: false);
            Assert.IsFalse(empty.Shop.AssembleForDisplay(0));
        }

        [Test]
        public void DisplayPc_RaisesBuildChance()
        {
            var settings = BusySettings();
            settings.BuildOrderChance = 0.06;
            Rig r = Make(settings);
            double baseChance = r.Shop.BuildChance;
            r.Shop.AssembleForDisplay(0);
            r.Shop.AssembleForDisplay(1);
            Assert.AreEqual(0.06, baseChance, 1e-9);
            Assert.Greater(r.Shop.BuildChance, baseChance * 1.9);
        }

        [Test]
        public void BuildCustomer_BuysDisplayPcDirectly_LeavingPutsItBack()
        {
            var settings = BusySettings();
            settings.BuildOrderChance = 1.0;
            Rig r = Make(settings);
            for (int i = 0; i < 3; i++)
            {
                r.Shop.AssembleForDisplay(0);
                r.Shop.AssembleForDisplay(1);
            }
            r.Shop.AssembleForDisplay(2);
            r.Shop.AssembleForDisplay(2);
            r.Shop.PlayerPresent = true;
            r.Clock.Advance(3);

            var buyers = r.Shop.Queue.Where(c => c.DisplayTier >= 0).ToList();
            Assert.Greater(buyers.Count, 0);
            Assert.AreEqual(8 - buyers.Count, r.Shop.DisplayPcs.Count);
            ShopCustomer b = buyers[0];
            Assert.IsTrue(b.FromDisplay);
            Assert.AreEqual(r.Shop.BuildPrice(b.DisplayTier).Scale(1.10), b.Spend);
            StringAssert.Contains("整机", b.ItemName);

            r.Shop.Checkout(b.Id);
            Assert.AreEqual(b.Spend, r.Ledger.Balance);
            Assert.AreEqual(CustomerState.Paid, b.State);

            int waiting = r.Shop.Queue.Count(c => c.DisplayTier >= 0);
            int shown = r.Shop.DisplayPcs.Count;
            r.Shop.Settings.BaseCustomersPerHour = 0;
            r.Clock.Advance(10);
            Assert.AreEqual(0, r.Shop.Queue.Count);
            Assert.AreEqual(shown + waiting, r.Shop.DisplayPcs.Count);
        }

        [Test]
        public void DayClosed_ReportsPaidAndLostByReason()
        {
            Rig r = Make(BusySettings(), stock: false);
            DayReport report = null;
            r.Shop.DayClosed += d => report = d;
            r.Shop.PlayerPresent = true;
            r.Clock.Advance(5);
            r.Shop.PlayerPresent = false;
            r.Clock.Advance(24 * 60);
            Assert.IsNotNull(report, "过了零点要结算昨天");
            Assert.Greater(report.Customers, 0);
            Assert.Greater(report.LostNoStock, 0);
            Assert.AreEqual(0, report.Paid);
            StringAssert.Contains("没货", PCShopSell.Core.Session.GameSession.DayReportText(report));
            StringAssert.Contains("进货", PCShopSell.Core.Session.GameSession.DayReportText(report));
            Assert.AreEqual(0, r.Shop.TodayCustomers, "新的一天从零开始");
        }

        [Test]
        public void EmptyShop_CustomersLeaveForNoStock()
        {
            Rig r = Make(BusySettings(), stock: false);
            int noStock = 0;
            r.Shop.CustomerLeft += c => { if (c.Reason == LeaveReason.NoStock) noStock++; };
            r.Shop.PlayerPresent = true;
            r.Clock.Advance(5);
            Assert.Greater(noStock, 0);
            Assert.AreEqual(0, r.Shop.Queue.Count);
        }

        [Test]
        public void CashOnly_CustomersWithoutCashLeave()
        {
            ShopSettings s = BusySettings();
            s.CashCarryChance = 0.0;
            Rig r = Make(s);
            int noCash = 0;
            r.Shop.CustomerLeft += c => { if (c.Reason == LeaveReason.NoCash) noCash++; };
            r.Shop.PlayerPresent = true;
            r.Clock.Advance(5);
            Assert.Greater(noCash, 0);
            Assert.AreEqual(0, r.Shop.Queue.Count);
        }

        [Test]
        public void QrCode_LetsCashlessCustomersPay()
        {
            ShopSettings s = BusySettings();
            s.CashCarryChance = 0.0;
            Rig r = Make(s);
            r.Shop.Accepted = PaymentMethods.Cash | PaymentMethods.QrCode;
            r.Shop.PlayerPresent = true;
            r.Clock.Advance(3);
            Assert.Greater(r.Shop.Queue.Count, 0);
            Assert.AreEqual(s.CheckoutMinutesQr, r.Shop.Checkout(r.Shop.Queue[0].Id));
        }

        [Test]
        public void HighMarkup_ScaresCustomersAway()
        {
            Rig cheap = Make(BusySettings(), 5);
            Rig pricey = Make(BusySettings(), 5);
            pricey.Shop.Markup = 1.6;
            int lostCheap = 0, lostPricey = 0;
            cheap.Shop.CustomerLeft += c => { if (c.Reason == LeaveReason.TooExpensive) lostCheap++; };
            pricey.Shop.CustomerLeft += c => { if (c.Reason == LeaveReason.TooExpensive) lostPricey++; };
            cheap.Shop.PlayerPresent = pricey.Shop.PlayerPresent = true;
            cheap.Clock.Advance(30);
            pricey.Clock.Advance(30);
            Assert.Greater(lostPricey, lostCheap);
        }

        [Test]
        public void ModelUsesOneRetailPrice()
        {
            Rig r = Make(BusySettings());
            PartDef p = PartCatalog.Get("gpu1");
            var max = r.Shop.PartPriceRange(p).max;
            Assert.IsTrue(r.Shop.SetPartSalePrice(p,max));
            Assert.AreEqual(max,r.Shop.PriceOf(p).Yuan);
        }

        [Test]
        public void Closing_SendsEveryoneAway_AndReturnsStock()
        {
            Rig r = Make(BusySettings());
            int before = r.Shop.Stock.Lines().Sum(l => l.Count);
            r.Shop.PlayerPresent = true;
            r.Clock.Advance(3);
            r.Shop.PlayerPresent = false;
            r.Clock.Advance(1);
            Assert.AreEqual(0, r.Shop.ActiveCustomers.Count);
            Assert.AreEqual(0, r.Shop.Queue.Count);
            Assert.AreEqual(before, r.Shop.Stock.Lines().Sum(l => l.Count));
        }

        [Test]
        public void Employee_ChecksOutWhenPlayerAway()
        {
            Rig r = Make(BusySettings());
            r.Shop.EmployeeOnDuty = _ => true;
            r.Clock.Advance(30);
            Assert.IsTrue(r.Ledger.Balance > Money.Zero);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void Employee_CheckoutTakesThreeMinutesPerCustomerAcrossSave(int workers)
        {
            var settings = BusySettings();
            settings.BaseCustomersPerHour = 0;
            var r = Make(settings);
            r.Shop.EmployeeOnDuty = _ => true;
            r.Shop.EmployeeCheckoutWorkerCount = () => workers;

            long now = r.Clock.Now.TotalMinutes;
            var state = r.Shop.SaveCityCustomers();
            state.queue = Enumerable.Range(1, workers + 1).ToArray();
            state.customers = state.queue.Select(id => new CitySavedCustomer
            {
                id = id, intent = (int)CustomerIntent.Retail, category = (int)PartCategory.Memory,
                state = (int)CustomerState.WaitingCheckout, itemId = "ram0", spendCents = 3000,
                arrived = now, ready = now, waiting = now, cash = true
            }).ToArray();
            r.Shop.RestoreCityCustomers(state);

            r.Clock.Advance(2);
            Assert.AreEqual(Money.Zero, r.Shop.TodaySales);
            var restored = UnityEngine.JsonUtility.FromJson<CitySavedShopVisits>(
                UnityEngine.JsonUtility.ToJson(r.Shop.SaveCityCustomers()));
            r.Shop.RestoreCityCustomers(restored);

            r.Clock.Advance(1);
            Assert.AreEqual(Money.FromCents(3000 * workers), r.Shop.TodaySales);
            Assert.AreEqual(1, r.Shop.Queue.Count);
            r.Clock.Advance(2);
            Assert.AreEqual(1, r.Shop.Queue.Count);
            r.Clock.Advance(1);
            Assert.IsEmpty(r.Shop.Queue);
            Assert.AreEqual(Money.FromCents(3000 * (workers + 1)), r.Shop.TodaySales);
        }

        [Test]
        public void BuildOrder_PlacedAndCompleted()
        {
            ShopSettings s = BusySettings();
            s.BuildOrderChance = 1.0;
            Rig r = Make(s);
            r.Shop.Settings.BaseCustomersPerHour = 60;
            r.Shop.PlayerPresent = true;
            r.Clock.Advance(20);
            Assert.Greater(r.Shop.Orders.Count, 0);
            BuildOrder o = r.Shop.Orders[0];
            Assert.AreEqual(4 * GameTimestamp.MinutesPerDay, o.PlacedAt.MinutesUntil(o.DueAt));
            Assert.AreEqual(0, r.Shop.MissingParts(o).Count);
            Assert.IsTrue(r.Shop.CompleteBuild(o.Id));
            Assert.AreEqual(o.Price, r.Ledger.Balance);
        }

        [Test]
        public void BuildOrder_ExpiresAfterDueDays()
        {
            ShopSettings s = BusySettings();
            s.BuildOrderChance = 1.0;
            Rig r = Make(s);
            int expired = 0;
            r.Shop.OrderExpired += _ => expired++;
            r.Shop.PlayerPresent = true;
            r.Clock.Advance(5);
            r.Shop.PlayerPresent = false;
            Assert.Greater(r.Shop.Orders.Count, 0);
            r.Clock.Advance(3 * 1440);
            Assert.Greater(r.Shop.Orders.Count, 0);
            r.Clock.Advance(1440);
            Assert.AreEqual(0, r.Shop.Orders.Count);
            Assert.Greater(expired, 0);
        }

        [TestCase(false, false, 1)]
        [TestCase(false, true, 2)]
        [TestCase(true, false, 0)]
        [TestCase(true, true, 0)]
        public void UnfulfilledBuildOrdersOnlyAffectCustomerOrderShopReputation(
            bool contract, bool overdue, double expectedLoss)
        {
            var r = Make(BusySettings());
            r.Shop.Settings.BaseCustomersPerHour = 0;
            var order = new BuildOrder(1, 0, Money.FromYuan(3000), r.Clock.Now, r.Clock.Now.AddMinutes(2))
                { ContractId = contract ? "contract-fixture" : null };
            r.Shop.RestoreOrders(new[] { order }, 2);
            r.Shop.Reputation = 10;
            double awareness = r.Shop.Awareness;
            double reputation = r.Shop.ShopReputation;

            if (overdue) r.Clock.Advance(2);
            else Assert.IsTrue(r.Shop.CancelBuild(order.Id));

            Assert.IsEmpty(r.Shop.Orders);
            Assert.AreEqual(10, r.Shop.Reputation);
            Assert.AreEqual(awareness, r.Shop.Awareness);
            Assert.AreEqual(reputation - expectedLoss, r.Shop.ShopReputation);
        }

        [Test]
        public void CustomerBuildCooldownSurvivesCancellationAndSave()
        {
            var settings = BusySettings();
            settings.BuildOrderChance = 1;
            var r = Make(settings);
            r.Shop.PlayerPresent = true;
            r.Clock.Advance(20);
            var first = r.Shop.Orders.Single();
            Assert.True(r.Shop.CancelBuild(first.Id));
            var state = UnityEngine.JsonUtility.FromJson<CitySavedShopVisits>(
                UnityEngine.JsonUtility.ToJson(r.Shop.SaveCityCustomers()));
            int nextDay = state.nextCustomerBuildOrderDay;
            Assert.That(nextDay - first.PlacedAt.Date.TotalDays, Is.InRange(1, 2));

            r.Shop.RestoreOrders(Array.Empty<BuildOrder>(), r.Shop.NextOrderId);
            r.Shop.RestoreCityCustomers(state);
            r.Clock.Advance(120);
            Assert.IsEmpty(r.Shop.Orders);
            for (int day = first.PlacedAt.Date.TotalDays + 1; day < nextDay; day++)
            {
                r.Clock.Restore(new GameDate(day), 600);
                r.Clock.Advance(120);
                Assert.IsEmpty(r.Shop.Orders);
            }
            r.Clock.Restore(new GameDate(nextDay), 600);
            r.Clock.Advance(120);
            Assert.AreEqual(nextDay, r.Shop.Orders.Single().PlacedAt.Date.TotalDays);
        }

        [Test]
        public void ShopLimitsCustomerOrdersSeparatelyFromTotalBuildUnits()
        {
            var settings = BusySettings();
            settings.BuildOrderChance = 1;
            var r = Make(settings);
            r.Shop.Settings.BaseCustomersPerHour = 60;
            r.Shop.PlayerPresent = true;
            r.Clock.Restore(new GameDate(1), 600);
            r.Shop.RestoreOrders(Enumerable.Range(1, 5).Select(id => new BuildOrder(id, 0, Money.FromYuan(5000),
                r.Clock.Now.AddMinutes(-1440), r.Clock.Now.AddMinutes(3 * 1440))), 6);
            r.Clock.Advance(120);
            Assert.AreEqual(5, r.Shop.CustomerBuildOrders);
            for (int i = 0; i < 7; i++)
                r.Shop.AddContractOrder("test-batch", 0, Money.FromYuan(5000), r.Clock.Now.AddMinutes(1440));
            Assert.AreEqual(12, r.Shop.Orders.Count);
            Assert.False(r.Shop.CanTakeBuildOrders(1));
            Assert.True(r.Shop.CompleteBuild(r.Shop.Orders.First().Id));
            Assert.True(r.Shop.CanTakeBuildOrders(1));
            r.Clock.Advance(30);
            Assert.AreEqual(12, r.Shop.Orders.Count);
            Assert.AreEqual(5, r.Shop.CustomerBuildOrders);
        }

        [Test]
        public void SameSeed_SameCustomers()
        {
            Rig a = Make(new ShopSettings(), 42);
            Rig b = Make(new ShopSettings(), 42);
            a.Shop.PlayerPresent = true;
            b.Shop.PlayerPresent = true;
            a.Clock.Advance(600);
            b.Clock.Advance(600);
            Assert.AreEqual(a.Shop.TodayCustomers, b.Shop.TodayCustomers);
            Assert.AreEqual(a.Shop.TodayLost, b.Shop.TodayLost);
        }

        [Test]
        public void ArrivalRate_DependsOnLocationReputationAndWeekend()
        {
            Rig r = Make(new ShopSettings());
            GameTimestamp weekday = GameTimestamp.From(new GameDate(0), 11 * 60);
            double baseRate = r.Shop.ArrivalRatePerMinute(weekday);

            r.Shop.LocationFactor = 0.4;
            Assert.AreEqual(baseRate * 0.4, r.Shop.ArrivalRatePerMinute(weekday), 1e-9);

            r.Shop.Reputation = 50;
            Assert.AreEqual(baseRate * 0.4 * 1.5, r.Shop.ArrivalRatePerMinute(weekday), 1e-9);

            GameTimestamp saturday = GameTimestamp.From(new GameDate(5), 11 * 60);
            Assert.Greater(r.Shop.ArrivalRatePerMinute(saturday), r.Shop.ArrivalRatePerMinute(weekday));
        }

        [Test]
        public void LocationFactor_FarthestIsFortyPercent()
        {
            Assert.AreEqual(1.0, ShopSettings.LocationFactor(0, 100), 1e-9);
            Assert.AreEqual(0.4, ShopSettings.LocationFactor(100, 100), 1e-9);
        }
    }

    public class CityLayoutTests
    {
        internal static CityLayoutData SampleData() => new CityLayoutData
        {
            distanceScale = 2,
            nodes = new[]
            {
                new LayoutNodeData { id = "station", x = 0, y = 0 },
                new LayoutNodeData { id = "a", x = 10, y = 0 },
                new LayoutNodeData { id = "b", x = 20, y = 0 },
                new LayoutNodeData { id = "home", x = 20, y = -50 },
            },
            edges = new[]
            {
                new LayoutEdgeData { a = "station", b = "a" },
                new LayoutEdgeData { a = "a", b = "b" },
                new LayoutEdgeData { a = "b", b = "home" },
            },
            places = new[]
            {
                new LayoutPlaceData { id = "metro", name = "地铁站", kind = "station", node = "station" },
                new LayoutPlaceData { id = "tea", name = "奶茶店", kind = "shop", node = "a", size = "large" },
                new LayoutPlaceData { id = "pc", name = "电脑店", kind = "shop", node = "b", size = "small", player = true },
                new LayoutPlaceData { id = "flat", name = "出租屋", kind = "home", node = "home" },
            },
        };

        [Test]
        public void FromData_ScalesDistancesAndParsesPlaces()
        {
            CityLayout city = CityLayout.FromData(SampleData());
            Assert.AreEqual(20, city.Map.StraightDistance("station", "a"), 1e-9);
            Assert.AreEqual(ShopSize.Large, city.GetPlace("tea").Size);
            Assert.AreEqual("pc", city.PlayerShop().Id);
            Assert.AreEqual(PlaceKind.Home, city.GetPlace("flat").Kind);
        }

        [Test]
        public void EdgeLengthOverride_IsScaled()
        {
            CityLayoutData d = SampleData();
            d.edges[2].length = 400;
            CityLayout city = CityLayout.FromData(d);
            PathResult p = Pathfinder.FindPath(city.Map, "b", "home");
            Assert.AreEqual(800, p.Distance, 1e-9);
        }

        [Test]
        public void SellsAndPatrols_AreParsed()
        {
            CityLayoutData d = SampleData();
            d.places[1].kind = "wholesaler";
            d.places[1].sells = "Cpu, gpu";
            d.patrols = new[] { new LayoutPatrolData { id = "p", nodes = new[] { "station", "b" } } };
            CityLayout city = CityLayout.FromData(d);
            CollectionAssert.AreEqual(new[] { PartCategory.Cpu, PartCategory.Gpu }, city.GetPlace("tea").Sells.ToArray());
            Assert.AreEqual(1, city.Patrols.Count);
        }

        [Test]
        public void NearestNode_UsesViewCoordinates()
        {
            CityLayout city = CityLayout.FromData(SampleData());
            Assert.AreEqual("a", city.NearestNode(11, 1));
            MapPoint p = city.ViewPosition("b");
            Assert.AreEqual(20, p.X, 1e-9);
        }

        [Test]
        public void PlaceWithMissingNode_Throws()
        {
            CityLayoutData data = SampleData();
            data.places[0].node = "nope";
            Assert.Throws<ArgumentException>(() => CityLayout.FromData(data));
        }
    }

    public class StockAndCatalogTests
    {
        [Test]
        public void SpaceDependsOnModelSize()
        {
            PartDef gpu = PartCatalog.Get("gpu0");
            Assert.AreEqual(2.0, Stock.SpaceOf(gpu, 1), 1e-9);
            Assert.AreEqual(1.0, Stock.SpaceOf(PartCatalog.Get("cpu0"), 1), 1e-9);
        }

        [Test]
        public void CapacityIsReleasedByRemovingStock()
        {
            var s = new Stock(4);
            PartDef gpu = PartCatalog.Get("gpu0");
            Assert.IsTrue(s.TryAdd(gpu, 2));
            Assert.IsFalse(s.TryAdd(gpu, 1));
            Assert.IsTrue(s.TryRemove(gpu, 1));
            Assert.AreEqual(2.0, s.UsedSpace, 1e-9);
            Assert.IsTrue(s.TryAdd(gpu, 1));
            Assert.AreEqual(2, s.Count(gpu));
        }

        [Test]
        public void TakeOneRemovesExactlyOneUnit()
        {
            var s = new Stock(10);
            PartDef p = PartCatalog.Get("ram0");
            s.TryAdd(p, 1);
            s.TryAdd(p, 1);
            Assert.AreEqual(true, s.TakeOne(p));
            Assert.AreEqual(true, s.TakeOne(p));
            Assert.AreEqual(false, s.TakeOne(p));
        }

        [Test]
        public void Catalog_HasSixCategoriesTimesThreeTiers()
        {
            Assert.AreEqual(18, PartCatalog.All.Count);
            foreach (PartCategory c in PartCatalog.Categories)
            {
                for (int t = 0; t < 3; t++) Assert.IsNotNull(PartCatalog.Find(c, t));
            }
        }

        [Test]
        public void BuildLists_AreCompatible()
        {
            for (int t = 0; t < 3; t++)
                Assert.IsNull(PartCatalog.CheckCompatibility(PartCatalog.BuildList(t)), $"tier {t}");
        }

        [Test]
        public void Compatibility_CatchesSocketAndPower()
        {
            var list = PartCatalog.BuildList(2);
            list[1] = PartCatalog.Get("mb1");
            StringAssert.Contains("不匹配", PartCatalog.CheckCompatibility(list));

            list = PartCatalog.BuildList(2);
            list[5] = PartCatalog.Get("psu0");
            StringAssert.Contains("功率", PartCatalog.CheckCompatibility(list));
        }
    }

    public class MarketTests
    {
        [Test]
        public void ScriptedMiningRestock_IsReportedWithoutASuddenGpuPriceJump()
        {
            var m = new HardwareMarket(new GameRandom(3));
            for (int d = 1; d <= 8; d++) m.OnNewDay(new GameDate(d));
            double before = m.Index(PartCategory.Gpu);
            m.OnNewDay(new GameDate(9));
            Assert.IsTrue(m.News.Any(n => n.Date.TotalDays == 9 && n.Headline.Contains("矿场")));
            Assert.Less(Math.Abs(m.Index(PartCategory.Gpu) / before - 1), .08);
        }

        [Test]
        public void Index_StaysInRange()
        {
            var m = new HardwareMarket(new GameRandom(9));
            for (int d = 1; d < 400; d++)
            {
                m.OnNewDay(new GameDate(d));
                foreach (PartCategory c in PartCatalog.Categories)
                {
                    Assert.That(m.Index(c), Is.InRange(0.6, 1.8));
                }
            }
            Assert.AreEqual(HardwareMarket.HistoryDays, m.History(PartCategory.Cpu).Count);
        }

        [Test]
        public void Random_IsDeterministic()
        {
            var a = new GameRandom(77);
            var b = new GameRandom(77);
            for (int i = 0; i < 100; i++) Assert.AreEqual(a.NextULong(), b.NextULong());
            var c = new GameRandom(1) { State = a.State };
            Assert.AreEqual(a.NextDouble(), c.NextDouble());
        }
    }
}
