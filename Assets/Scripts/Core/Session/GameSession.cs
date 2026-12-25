using System;
using System.Linq;
using System.Collections.Generic;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Market;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.Trade;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    /// <summary>
    /// 一局游戏的运行状态：世界时钟、账本、行情、城市、玩家（位置、载具、货、身体）、玩家的店、进货、员工。
    /// 界面层每帧调用 <see cref="Tick"/>；玩家的操作都走这里的方法，成功与否通过返回值和 <see cref="Notice"/> 反馈。
    /// </summary>
    public sealed partial class GameSession : IDisposable
    {
        public const int WakeUpMinute = 8 * 60;
        public const int BedtimeReminderMinute = 23 * 60;
        public const int FaintMinute = 4 * 60;
        public const int WholesalerOpenMinute = 6 * 60;
        public const int WholesalerCloseMinute = 20 * 60;
        public const int DealerOpenMinute = 9 * 60;
        public const int DealerCloseMinute = 19 * 60;
        public const int MonthGoalDay = 30;
        public static readonly Money MonthGoalNetWorth = Money.FromYuan(8000);
        public static readonly Money ShopRent = RealEstate.SmallBaseRent;
        public static readonly Money HomeRent = Money.FromYuan(500);
        public static readonly Money MetroFare = Money.FromYuan(3);
        public const int MetroMinutes = 12;
        public const int BankruptDays = 3;

        public GameRandom Random { get; }
        public GameClock Clock { get; }
        public Ledger Ledger { get; }
        public HardwareMarket Market { get; }
        public CityLayout City { get; }
        public TimeController Time { get; }
        /// <summary>当前这家店（人在哪家店就是哪家，出门后还是最后进过的那家）的营业模拟。</summary>
        public ShopSimulation PlayerShop => _focus.Sim;

        /// <summary>当前这家店的铺面（还没租时是开局那间街尾空铺）。</summary>
        public Place PlayerShopPlace
        {
            get => _focus.Place;
            private set
            {
                _focus.Place = value;
                _focus.Sim.SetShopId(value.Id);
            }
        }

        private readonly List<OwnedShop> _shops = new List<OwnedShop>();
        private OwnedShop _focus;
        private readonly Place _initialHome;
        public Place Home => City.HasPlace(_residentialHomeId)?City.GetPlace(_residentialHomeId):HomeTier>0 && City.HasPlace("home_tier"+HomeTier)?City.GetPlace("home_tier"+HomeTier):_initialHome;
        public PoliceSystem Police { get; }
        public Online1788 Online { get; }
        public PlayerStats Player { get; } = new PlayerStats();

        /// <summary>随身（载具上）的货。容量随出行方式变化。</summary>
        public Stock Cargo { get; }

        /// <summary>玩家当前所在（或最后经过）的路径图节点。</summary>
        public string PlayerNodeId { get; private set; }

        /// <summary>玩家所在的地点；在街上时为 null。</summary>
        public Place CurrentPlace { get; private set; }

        public Trip Trip { get; private set; }

        public bool IsGameOver { get; private set; }
        public string GameOverReason { get; private set; }
        public bool MonthGoalEvaluated { get; private set; }
        public bool MonthGoalPassed { get; private set; }
        public int NegativeCashDays { get; private set; }

        /// <summary>小提示（右上角飘字）。</summary>
        public event Action<string> Notice;
        public Func<string, FormattableString, string> NoticeRenderer { get; set; }

        /// <summary>需要玩家看一眼的事件（标题，正文）。</summary>
        public event Action<string, string> Popup;

        /// <summary>出行到达目的地。</summary>
        public event Action<string> TripArrived;

        private bool _sleeping;
        private bool _pendingFaint;
        private bool _pendingHospital;

        /// <param name="startWithShop">假 = 新游戏：还没有店，要先去房产中介租铺子（starterStock 此时无效）。</param>
        public GameSession(CityLayout city, ulong seed, Money openingCash, GameTimestamp start, bool starterStock = true, bool smartphone = true,
            bool startWithShop = true, bool startWithCookingTutorial = false)
        {
            City = city ?? throw new ArgumentNullException(nameof(city));
            _focus = new OwnedShop { Place = city.PlayerShop() ?? throw new ArgumentException("布局里没有玩家的店。", nameof(city)) };
            // Prebuilt sessions are used by the legacy PC shop fixtures and specialised acceptance scenarios.
            if (startWithShop) _focus.RetailKind = "computer";
            _shops.Add(_focus);
            _initialHome = city.FirstOfKind(PlaceKind.Home) ?? throw new ArgumentException("布局里没有住所。", nameof(city));

            SetSmartphone(smartphone);
            Random = new GameRandom(seed);
            Clock = new GameClock(start.Date, start.MinuteOfDay);
            _homeLeaseSignedDay = start.Date.TotalDays;
            using (RuntimePerformanceProbe.Measure("Init.PropertyMarket")) InitializePropertyMarket(seed);
            Player.EnergyChanged = SynchronizeEnergyExhaustion;
            Ledger = new Ledger(openingCash) { SalesAccountOfShop = id => ShopAt(id)?.SalesAccountId };
            Ledger.SalesRetailKindOfShop = id => ShopAt(id) is { Rented: true } shop && !IsDedicatedVenue(shop.Place) ? shop.RetailKind : null;
            ConfigureCompanyCashAccounts();
            Time = new TimeController();
            using (RuntimePerformanceProbe.Measure("Init.Market")) Market = new HardwareMarket(Random, start.Date.TotalDays);
            using (RuntimePerformanceProbe.Measure("Init.Outlook")) Market.EnsureOutlook(start.Date);
            Online = new Online1788();
            Police = new PoliceSystem(city);
            Cargo = new Stock(Vehicles.Walk.CargoCapacity);

            using (RuntimePerformanceProbe.Measure("Init.ShopSim")) _focus.Sim = CreateShopSim(_focus);

            _realtyRng = new GameRandom(seed ^ 0x5EA1E57A7EUL);
            if (startWithShop)
            {
                Lease = new ShopLease { PlaceId = PlayerShopPlace.Id, Rent = ShopRentQuote(PlayerShopPlace), Deposit = Money.Zero, StartDay = start.Date.TotalDays, SignedDay = start.Date.TotalDays };
                if (starterStock) AddStarterStock();
                using (RuntimePerformanceProbe.Measure("Init.FitStarterShop")) FitStarterShop();
                SkipOpeningQuests();
            }
            else
            {
                _vacant.Add(PlayerShopPlace.Id);
            }
            using (RuntimePerformanceProbe.Measure("Init.SeedListings")) SeedListings(start.Date.TotalDays);
            HomeBox.Food.RiceKg = Pantry.StartRiceKg;

            if (startWithCookingTutorial && !startWithShop)
            {
                Flags.Add(OpeningMealTutorialFlag);
                Flags.Add(StreetOpeningFlag);
                Player.Hunger = 25;
            }
            else
            {
                Backpack.Food.Packed.Add(new FoodBatch { Id = "rice", Name = "白米饭", Hunger = Pantry.BaseBowlHunger, Count = StartLunchboxes, ExpireDay = start.Date.TotalDays + Pantry.CookedShelfDays });
            }
            ApplyCargoLimit();

            PlayerNodeId = Home.NodeId;
            CurrentPlace = Home;
            Police.RollDuty(Random);
            using (RuntimePerformanceProbe.Measure("Init.RecordPriceDay")) RecordPriceDay();
            Clock.TimeAdvanced += OnTimeAdvanced;
            Clock.DayAdvanced += OnDayAdvanced;
            using (RuntimePerformanceProbe.Measure("Init.InitializeCityPeople")) InitializeCityPeople();
            using (RuntimePerformanceProbe.Measure("Init.AssignCityHomes")) AssignCityHomes();
            using (RuntimePerformanceProbe.Measure("Init.InitializeExpansionResidents")) InitializeExpansionResidents();
            using (RuntimePerformanceProbe.Measure("Init.InitializeStartingContacts")) InitializeStartingContacts();
            using (RuntimePerformanceProbe.Measure("Init.InitializeCityClimate")) InitializeCityClimate();
            using (RuntimePerformanceProbe.Measure("Init.TickCityRetail")) TickCityRetail();
            using (RuntimePerformanceProbe.Measure("Init.TickSpecialBusinesses")) TickSpecialBusinesses(start,start);
            using (RuntimePerformanceProbe.Measure("Init.RecordWorkbenchPrices")) RecordWorkbenchPrices();
            using (RuntimePerformanceProbe.Measure("Init.InitializeStockMarket")) InitializeStockMarket(seed);
        }

        /// <summary>玩家的画面坐标。</summary>
        public MapPoint PlayerPosition => Trip != null ? Trip.Position : CityActivityPlayerPosition() ?? (OffNode ? _free.Value : CurrentPlace!=null?StandOf(CurrentPlace):City.ViewPosition(PlayerNodeId));

        public bool InPlayerShop => Lease != null && CurrentPlace == PlayerShopPlace && (_companySystemDepth>0||PlayerManagesShop(_focus));
        private double _activeCheckoutSeconds;

        /// <summary>开局做饭教学期间（锅没在焖饭时）世界时钟不自己走。</summary>
        public bool OpeningClockFrozen => OpeningMealTutorialPending && Pantry.Cooking == null;

        /// <summary>按真实时间推进世界：移动和静止都按同一个真实时间与倍速推进时钟。返回推进的整分钟数。</summary>
        public int Tick(double realSeconds)
        {
            if (IsTimeAdvancing || HospitalAdmissionPending) return 0;
            _manualMoving = false;
            if (Racing || IsGameOver || InLayoutHistoryPlace || realSeconds <= 0 || double.IsNaN(realSeconds)) return 0;
            if (CurrentPlace != null && !_sleeping && !IsWorking && PendingEvent == null
                && !RequiredTutorialPaused && TryCompleteAutomaticMeal()) return 0;
            if (ManualActivityClockPaused)
            {
                TickManualActivity(realSeconds);
                return 0;
            }
            if (!Time.IsRunning) return 0;
            // 开局做饭教学：世界时钟不自己走，玩家可以慢慢看；只有锅在焖饭时才走，否则饭永远焖不好。吃饭、装包这些操作自己会推进相应的分钟。
            if (OpeningClockFrozen || RequiredTutorialPaused) return 0;
            if (!_sleeping && !IsWorking && !CityActivityExclusive && !BrandExpoExclusive && PendingEvent == null && Trip == null
                && (TryShowRelativeOverdue() || TryShowLinOverdue() || TryShowMingAfterRace()
                    || TryShowRacingBatchFollowup() || TryOfferRelationshipStoryInvitation() || TryOfferLeisureInvitation()
                    || TryRollDeferredDailyEvent())) return 0;
            double frameSeconds = Math.Min(realSeconds, TimeController.MaxTickSeconds);
            _activeCheckoutSeconds += frameSeconds;
            double scaled = frameSeconds * Time.Speed * TimeController.WorldRate;

            int minutes = Time.Tick(realSeconds);
            bool waitingForWallet = minutes > 0 && AtWalletReturnStation && !_sleeping && !IsWorking;
            string arrived = null;
            if (SteerActive && Trip != null) BreakTripToEdge();
            if (Trip != null) arrived = StepTrip(scaled);
            else if (SteerActive) _manualMoving = StepManual(scaled);
            if (minutes > 0)
            {
                // Only count time ticks that started inside the station.
                long before = Clock.Now.TotalMinutes;
                AdvanceClock(minutes);
                if (waitingForWallet && AtWalletReturnStation)
                    _walletWaitedMinutes = Math.Min(WalletReturnWaitMinutes, _walletWaitedMinutes + (int)(Clock.Now.TotalMinutes - before));
            }
            if (arrived != null && !IsGameOver && CurrentPlace == null && PlayerNodeId == arrived) TripArrived?.Invoke(arrived);

            if (!IsGameOver && !HospitalAdmissionPending) StepPolice(scaled);
            return minutes;
        }

        /// <summary>推进时钟并处理推进中触发的晕倒、住院。所有改变时间的操作都走这里。</summary>
        public void AdvanceClock(int minutes)
        {
            if (IsTimeAdvancing || HospitalAdmissionPending) return;
            using (var advance = AdvanceClockSteps(minutes))
                while (advance.MoveNext()) { }
        }

        // One minute remains atomic: payroll, NPCs and events retain their original order.
        private IEnumerator<int> AdvanceClockSteps(int minutes)
        {
            if (BrandExpoExclusive && !ExpoTimeAdvancing || ActiveRace?.PaidPractice == true
                || ManualActivityClockPaused && !_settlingManualActivity) yield break;
            if (minutes <= 0) yield break;
            int interruption = _bodyInterruptVersion;
            int generation = _timeAdvanceGeneration;
            SynchronizeEnergyExhaustion();
            while (minutes > 0)
            {
                if (IsWorking && WorkMinutesLeft <= 0) UpdatePlayerWork(Clock.Now);
                int step = Math.Min(1, IsWorking ? Math.Min(minutes, Math.Max(1, WorkMinutesLeft)) : minutes);
                if (IsContractWorking && !WorkContract.Days[WorkContract.WorkingIndex].LunchServed)
                    step = (int)Math.Min(step, Math.Max(1, WorkMealAt - Clock.Now.TotalMinutes));
                Clock.Advance(step); minutes -= step;
                if (!_settlingManualActivity) ProcessPending();
                if (_bodyInterruptVersion != interruption || generation != _timeAdvanceGeneration
                    || ManualActivityClockPaused && !_settlingManualActivity) break;
                yield return step;
            }
            // A deferred recovery owns the final timestamp. Do not start temporary
            // storage timers early while its parent clock request is yielding.
            if (generation == _timeAdvanceGeneration) TrackTempClocks();
        }

        // ---------- 地点 ----------

        /// <summary>跳过做饭教学的预设开局自带的饭盒。</summary>
        public const int StartLunchboxes = 2;

        /// <summary>进入地点（玩家必须站在它的入口节点上、没在路上）。进入自己的店即开门营业。背包里的东西不会自动放下，要打开背包一键放。</summary>
        public bool Enter(Place place, string activityId = null)
        {
            if (place == null) throw new ArgumentNullException(nameof(place));
            if(Racing)return Fail("请先完成或退出当前比赛。");
            if(BrandExpoExclusive)return Fail("正在参加展会，闭展后才能前往其他地点。");
            if (IsWorking) return Fail("正在打工，收工后才能离开或去其他地方。");
            if (Trip != null) return Fail("还在路上。");
            if (OffNode && (place.NodeId != PlayerNodeId || Dist(PlayerPosition, DoorOf(place)) > DoorEnterRadius(place)))
                return Fail("还没走到门口。");
            if (place.NodeId != PlayerNodeId)
                throw new InvalidOperationException($"玩家不在 {place.Name} 门口。");
            string closed = ShopfrontEntryBlocker(place) ?? EntryClosedReason(place, activityId);
            if (closed != null) return Fail(closed);
            if (OffNode) ClearEdge();
            SetFocus(ShopAt(place));
            CurrentPlace = place;
            if (AtBank) Flags.Add(BankVisitedFlag);
            CourierDest = null;
            _truckDestinationId = null;
            CloseCourierRuns();
            ClearCarts();
            if (InPlayerShop)
            {
                PlayerShop.PlayerPresent = true;
                ExpireCandidates();
                RefreshRecruitmentCandidates();
            }
            else if (place.Kind == PlaceKind.Wholesaler)
            {
                MeetStallOwner(place);
            }
            UpdatePlayerWork(Clock.Now);
            if (HasWorkContract && place == WorkPlace) StartPlayerWork();
            PrepareVenueCompanions(place, activityId);
            if (HasUnloadable && !Backpack.FurnitureLines.Any() && (QuestCompleted("sale") || !IsRenovating))
                Say($"按 B 可把随身物品放到{UnloadTarget}。");
            return true;
        }

        /// <summary>离开当前地点回到街上。离开自己的店且没有员工值守时关门。</summary>
        public void Leave()
        {
            if (CurrentPlace == null) return;
            string blocker = LeaveBlocker;
            if (blocker != null)
            {
                Fail(blocker);
                return;
            }
            if (InPlayerShop) PlayerShop.PlayerPresent = false;
            CancelPlayerRestaurantWork();
            Place left = CurrentPlace;
            if (left.Id == VenueSponsorGuidePlaceId) _sponsorGuideRequested = false;
            _gardenPartyActivityId = null;
            CurrentPlace = null;
            MapPoint stand = StandOf(left);
            if (left.NodeId == PlayerNodeId && Dist(stand, City.ViewPosition(left.NodeId)) > 1e-3) _free = stand;
            _mallCart.Clear();
            CloseCourierRuns();
            ClearCarts();
        }

        /// <summary>玩家直接站到某个节点（读档、测试用）。</summary>
        public void ArriveAtNode(string nodeId)
        {
            City.Map.GetNode(nodeId);
            PlayerNodeId = nodeId;
            ClearEdge();
        }

        public bool IsWholesalerOpen => IsOpenWeekday(WholesalerOpenMinute, WholesalerCloseMinute);

        public bool IsDealerOpen
        {
            get
            {
                int m = Clock.MinuteOfDay;
                return m >= DealerOpenMinute && m < DealerCloseMinute && ListedOutletBlocker(CurrentPlace) == null;
            }
        }

        /// <summary>街上普通店铺 / 中介的营业时间。</summary>
        public const int StreetShopOpenMinute = 9 * 60;
        public const int StreetShopCloseMinute = 21 * 60;

        /// <summary>
        /// 别人家的店打烊了就进不去，返回原因（null = 能进）。自己的店、家、地铁站、空铺、自己的生意和房产不拦。
        /// </summary>
        public string ClosedReason(Place p) => ClosedReason(p, null);

        public string EntryClosedReason(Place place, string activityId = null) =>
            ClosedReason(place, UsesNpcVenueRoster(place) ? FindPendingVenueActivity(place, activityId) : null);

        private string ClosedReason(Place p, CityActivity appointment)
        {
            string districtBlock = DistrictAccessBlocker(p);
            if (districtBlock != null) return districtBlock;
            if (ListedOutletBlocker(p) is string outletBlocker) return outletBlocker;
            if (p?.Business == BankBusiness) return BankClosureReason(p);
            if (p != null && RaceTracks.Get(p.Id) != null && RacingAccessBlocker is string racingBlock) return racingBlock;
            if (RacingGarageEntryBlocker(p?.Id) is string garageBlock) return garageBlock;
            if (p?.Kind == PlaceKind.Home && CanSleepAt(p)) return null;
            if(City.LayoutVersion>=7 && p?.Kind==PlaceKind.Home && p!=Home)return HomeVisitBlocker(p);
            if (WorkStaffEntry(p)) return null;
            if (p == null || ShopAt(p) != null || VentureAt(p.Id) != null || IsPlayerPropertyOccupied(p.Id)) return null;
            if (p.Kind == PlaceKind.Shop && IsVacant(p)) return null;
            if (UsesNpcVenueRoster(p) && CityVenueFits(p, Clock.Now.TotalMinutes, 1))
                return NpcVenueStaffingBlocker(p, appointment);
            string hours = OpeningHoursText(p);
            if (hours == null || IsPlaceOpen(p)) return null;
            if (SupplierClosesOnWeekend(p) && Clock.Today.IsWeekend)
                return $"{p.Name}周末休息（{hours}营业）。";
            return $"{p.Name}已经打烊了（{hours}营业）。";
        }

        /// <summary>这个地点的营业时间说明；不限时的地方返回 null。</summary>
        public string OpeningHoursText(Place p)
        {
            if (p == null) return null;
            var track=RaceTracks.Get(p.Id);if(track!=null)return CurrentRaceMeeting == RaceMeeting.None ? track.OpeningHours : "比赛日全天开放";
            if (SupplierClosesOnWeekend(p)) return $"周一至周五 {Hm(WholesalerOpenMinute)}–{Hm(WholesalerCloseMinute)}";
            if(p.ExplicitEntrance&&p.OpenMinute==0&&p.CloseMinute==1440)return "24小时";
            if(p.ExplicitEntrance && p.OpenMinute!=p.CloseMinute)return $"每天 {Hm(p.OpenMinute)}–{Hm(p.CloseMinute)}";
            switch (p.Kind)
            {
                case PlaceKind.Dealer: return $"每天 {Hm(DealerOpenMinute)}–{Hm(DealerCloseMinute)}";
                case PlaceKind.Shop when p.Business == FarmBusiness: return $"每天 {Hm(FarmOpenMinute)}–{Hm(FarmCloseMinute)}";
                case PlaceKind.Shop:
                case PlaceKind.Agency: return $"每天 {Hm(StreetShopOpenMinute)}–{Hm(StreetShopCloseMinute)}";
                default: return null;
            }
        }

        public int? MarketClosingWithinHour(Place market)
        {
            if (!IsPlaceOpen(market)) return null;
            CityVenueHours(market, out int open, out int close);
            if (open == close) return null;
            int remaining = (close - Clock.MinuteOfDay + 1440) % 1440;
            return remaining > 0 && remaining <= 60 ? close : (int?)null;
        }

        private static string Hm(int minute) => $"{minute / 60}:{minute % 60:00}";

        /// <summary>这个地点现在看起来是不是在营业：自己的店看实际状态，批发 / 车行看营业时间，空铺和停业的分店一直关着。</summary>
        public bool IsPlaceOpen(Place p)
        {
            if (p == null) return false;
            if (ListedOutletBlocker(p) != null) return false;
            if (p.Business == BankBusiness) return BankTellerOnDuty(p) != null;
            if(NeighborhoodVenueFits(p,Clock.Now.TotalMinutes,1))return true;
            var track=RaceTracks.Get(p.Id);if(track!=null)return RacingUnlocked && (CurrentRaceMeeting != RaceMeeting.None || track.IsOpenAt(Clock.MinuteOfDay));
            if (RacingGarageEntryBlocker(p.Id) != null) return false;
            OwnedShop mine = ShopAt(p);
            if (mine != null) return IsDedicatedVenue(p)?VenueOpen(p):mine.Sim.IsOpen;
            if (UsesNpcVenueRoster(p)) return CityVenueFits(p, Clock.Now.TotalMinutes, 1) && VenueHasNpcOnDuty(p);
            if (SupplierClosesOnWeekend(p)) return IsWholesalerOpen;
            if(p.ExplicitEntrance && p.OpenMinute!=p.CloseMinute)return CityWithinHours(Clock.MinuteOfDay,p.OpenMinute,p.CloseMinute);
            var venture = VentureAt(p.Id);
            if (venture != null && venture.Paused) return false;
            switch (p.Kind)
            {
                case PlaceKind.Dealer: return Clock.MinuteOfDay >= DealerOpenMinute && Clock.MinuteOfDay < DealerCloseMinute;
                case PlaceKind.Shop when p.Business == FarmBusiness: return IsFarmMarketOpen;
                case PlaceKind.Shop:
                case PlaceKind.Agency:
                    if (IsVacant(p)) return false;
                    int m = Clock.MinuteOfDay;
                    return m >= StreetShopOpenMinute && m < StreetShopCloseMinute;
                default: return true;
            }
        }

        private bool IsOpenWeekday(int open, int close)
        {
            GameTimestamp now = Clock.Now;
            return !now.Date.IsWeekend && now.MinuteOfDay >= open && now.MinuteOfDay < close;
        }

        // ---------- 身家 / 目标 ----------

        /// <summary>库存按市场价 9 折计。</summary>
        public Money InventoryValue()
        {
            double sum = 0;
            foreach (OwnedShop shop in _shops)
            {
                if(ListedCompanyAsset(shop.Place.Id))continue;
                ShopSimulation sim = shop.Sim;
                foreach (StockLine l in sim.Stock.Lines()) sum += Market.PriceOf(l.Part).Yuan * l.Count;
                foreach (var kv in sim.Stock.GoodsLines()) sum += (Gifts.Get(kv.Key)?.Price.Yuan ?? 0) * kv.Value;
                foreach (var order in sim.Orders)
                    foreach (var p in order.ReservedParts) sum += Market.PriceOf(p).Yuan;
                foreach (int tier in sim.DisplayPcs)
                    foreach (var p in PartCatalog.BuildList(tier)) sum += Market.PriceOf(p).Yuan;
                if(shop.PendingDisplayTier>=0)foreach(var p in PartCatalog.BuildList(shop.PendingDisplayTier))sum+=Market.PriceOf(p).Yuan;
                foreach (var c in sim.Queue)
                {
                    if (c.DisplayTier >= 0) foreach (var p in PartCatalog.BuildList(c.DisplayTier)) sum += Market.PriceOf(p).Yuan;
                    else if (c.Item != null) sum += Market.PriceOf(c.Item).Yuan;
                    else if (c.GoodsId != null) sum += Gifts.Get(c.GoodsId)?.Price.Yuan ?? 0;
                }
            }
            foreach (StockLine l in Cargo.Lines()) sum += Market.PriceOf(l.Part).Yuan * l.Count;
            foreach (var l in HomeBoxParts.Lines()) sum += Market.PriceOf(l.Part).Yuan * l.Count;
            foreach (var storage in _residenceFreight.Values)
                foreach (var l in storage.Parts.Lines()) sum += Market.PriceOf(l.Part).Yuan * l.Count;
            foreach (var o in Online.Pending.Where(o=>!ListedCompanyAsset(OnlineOrderDestination(o)?.Place.Id))) foreach (var l in o.Lines) sum += Market.PriceOf(PartCatalog.Get(l.PartId)).Yuan * l.Count;
            foreach (var r in Couriers.Where(r=>!r.ToShop||!ListedCompanyAsset(r.ShopId))) foreach (var l in r.Items)
                if (l.Kind == CourierItemKind.Part) sum += Market.PriceOf(PartCatalog.Get(l.Id)).Yuan * l.Count;
            foreach (var o in DirectShipments.Where(o=>!ListedCompanyAsset(o.ShopId))) sum += Market.PriceOf(PartCatalog.Get(o.PartId)).Yuan * o.Count;
            foreach (var trip in _employeeTrips.Where(t => !t.Delivered&&!ListedCompanyAsset(t.ShopId)))
                foreach (var line in trip.Items) sum += PurchaseInventoryValue(line).Yuan;
            return Money.FromYuan((long)Math.Round((sum + VenueSponsorInventoryYuan()) * 0.9));
        }

        /// <summary>身家：现金 + 库存九折 + 铺子押金（退租能拿回来）。</summary>
        public Money VehicleValue => Money.FromYuan(Garage.Sum(v => (long)(MotorCatalog.Get(v.ModelId).Price * .6 * v.Condition / 100)));
        public Money ContractDeposits => Money.FromCents(_contracts.Where(x => x.Accepted && !x.Settled&&!ListedCompanyAsset(x.ShopId))
            .Sum(x => Money.FromCents(x.DepositCents).Scale((double)(x.Count - x.Failed) / Math.Max(1, x.Count)).Cents)
            + _cityReferrals.Where(x => x.ShopId != null && x.ContractId == x.Id && !x.Settled&&!ListedCompanyAsset(x.ShopId)).Sum(x => x.DepositCents));
        public Money TotalDebt => SupplierDebtTotal-Money.FromCents(_supplierDebts.Where(d=>ListedCompanyAsset(d.ShopId)).Sum(d=>d.Amount.Cents)) + MortgageDebt + AppLoanDebt + ChangeRefundDebt;
        public Money ShopDeposits => Money.FromCents(_shops.Where(s => s.Rented&&!ListedCompanyAsset(s.Place.Id)).Sum(s => s.Lease.Deposit.Cents));

        public Money NetWorth() => Ledger.Balance + CompanyReserves + InventoryValue() + ShopDeposits + (PendingLease?.Deposit ?? Money.Zero) + ContractDeposits
            + VehicleValue + GaragePropertyValue + UsedMotorAssetValue + VentureValue + PropertyValue + (HomePriceCents > 0 ? HomePurchasePrice : Money.Zero) + FundValue + CityEquityValue + ShortPositionEquity + BankDeposit + EventMoneyAssets - TotalDebt;

        public void Dispose()
        {
            _restAdvance?.Dispose();
            _restAdvance = null;
            _restFinished = null;
            Clock.TimeAdvanced -= OnTimeAdvanced;
            Clock.DayAdvanced -= OnDayAdvanced;
            foreach (OwnedShop s in _shops) s.Sim.Dispose();
        }

        // ---------- 时间事件 ----------

        private void OnTimeAdvancedCore(GameTimestamp from, GameTimestamp to)
        {
            bool dailyEventDue = false;
            bool competitionSlotDue = false;
            foreach (int eventMinute in EventMinutes)
            {
                if (Crosses(from, to, eventMinute)) dailyEventDue = true;
                long slot = (long)from.Date.TotalDays * GameTimestamp.MinutesPerDay + eventMinute;
                if (from.TotalMinutes < slot && slot <= to.TotalMinutes) competitionSlotDue = true;
            }
            bool activityAtEventTime = (dailyEventDue || competitionSlotDue) && CityActivityExclusive;
            using (RuntimePerformanceProbe.Measure("Minute.TickCityAssets")) TickCityAssets();
            using (RuntimePerformanceProbe.Measure("Minute.TickKolStreams")) TickKolStreams(from.TotalMinutes,to.TotalMinutes);
            using (RuntimePerformanceProbe.Measure("Minute.TickEmployeePayroll")) TickEmployeePayroll(from.TotalMinutes, to.TotalMinutes);
            using (RuntimePerformanceProbe.Measure("Minute.TickCompanyWork")) TickCompanyWork(from, to);
            using (RuntimePerformanceProbe.Measure("Minute.SettleEmployeeWellbeing")) SettleEmployeeWellbeing(to.TotalMinutes);
            using (RuntimePerformanceProbe.Measure("Minute.PreparePetVisits")) PreparePetVisits(to.TotalMinutes);
            using (RuntimePerformanceProbe.Measure("Minute.TickCityPeople")) TickCityPeople(to.TotalMinutes);
            TickBarSeating();
            using (RuntimePerformanceProbe.Measure("Minute.TickPetShopStaff")) TickPetShopStaff();
            using (RuntimePerformanceProbe.Measure("Minute.TickBrandDeliveries")) TickBrandDeliveries(to.TotalMinutes);
            using (RuntimePerformanceProbe.Measure("Minute.TickDistrictNarrative")) TickDistrictNarrative(from.TotalMinutes, to.TotalMinutes);
            using (RuntimePerformanceProbe.Measure("Minute.TickCityActivities")) TickCityActivities(to.TotalMinutes);
            if (BrandExpoExclusive) TickWalkableExpo(to.TotalMinutes);
            using (RuntimePerformanceProbe.Measure("Minute.TickVenueSponsorships")) TickVenueSponsorships(to.TotalMinutes);
            using (RuntimePerformanceProbe.Measure("Minute.TickVenueBusinesses")) TickVenueBusinesses(to.TotalMinutes);
            using (RuntimePerformanceProbe.Measure("Minute.NormalizeWarehouses")) NormalizeWarehouses();
            using (RuntimePerformanceProbe.Measure("Minute.TickCityStories")) TickCityStories(to.TotalMinutes);
            using (RuntimePerformanceProbe.Measure("Minute.TickCityRetail")) TickCityRetail();
            using (RuntimePerformanceProbe.Measure("Minute.TickSpecialBusinesses")) TickSpecialBusinesses(from,to);
            using (RuntimePerformanceProbe.Measure("Minute.TickModelCommissions")) TickModelCommissions(from, to);
            using (RuntimePerformanceProbe.Measure("Minute.TickEventFollowups")) TickEventFollowups(to);
            foreach(var shop in _shops)shop.Sim.PlayerPresent=CityPlayerCanWork(shop);
            int minutes = (int)from.MinutesUntil(to);
            using (RuntimePerformanceProbe.Measure("Minute.UpdateBody")) UpdateBody(minutes);
            if(_manualDisplayShop!=null&&CityPlayerCanWork(_manualDisplayShop))_manualDisplayShop.PendingDisplayMinutes=Math.Max(0,_manualDisplayShop.PendingDisplayMinutes-minutes);
            using (RuntimePerformanceProbe.Measure("Minute.UpdateCooking")) UpdateCooking(to);
            using (RuntimePerformanceProbe.Measure("Minute.CheckCalendarReminders")) CheckCalendarReminders(from, to);
            if (Crosses(from, to, RestockCheckMinute)) RunAutoRestock();
            using (RuntimePerformanceProbe.Measure("Minute.CheckHomeVisits")) CheckHomeVisits(from, to);

            if (!_sleeping)
            {
                if (!CityActivityExclusive && Crosses(from, to, 12 * 60)) EatMeal("午饭");
                if (!CityActivityExclusive && Crosses(from, to, 18 * 60 + 30)) EatMeal("晚饭");
                if (!CityActivityExclusive && !IsContractWorking && Player.Hunger < 25 && (HasAutomaticHomeMeal
                    || HasFridgeMeal || HasMeal(Backpack.Food.Packed) || RestaurantMealChoices().Length>0
                    || (MealDeliveryEnabled && HasSmartphone && Ledger.CanAfford(Money.FromYuan(SelectedDeliveryMeal.Price))))) EatMeal("加餐");
            }

            using (RuntimePerformanceProbe.Measure("Minute.TickEnergyExhaustion")) TickEnergyExhaustion();
            if (!_pendingFaint) UpdatePlayerWork(to);
            using (RuntimePerformanceProbe.Measure("Minute.ExpireCandidates")) ExpireCandidates();
            using (RuntimePerformanceProbe.Measure("Minute.RefreshRecruitmentCandidates")) RefreshRecruitmentCandidates();
            if (competitionSlotDue && _activeMarketCompetition != null) _activeMarketCompetition.PopupDue = true;
            bool competitionRaised = _activeMarketCompetition?.PopupDue == true
                && TryRaiseScheduledCompetition(to.Date, activityAtEventTime);
            if (dailyEventDue && !competitionRaised) RollDailyEvent(to.Date, activityAtEventTime);
            using (RuntimePerformanceProbe.Measure("Minute.CheckAppointments")) CheckAppointments(to);
            using (RuntimePerformanceProbe.Measure("Minute.DeliverOnlineOrders")) DeliverOnlineOrders(to);
            using (RuntimePerformanceProbe.Measure("Minute.DeliverCouriers")) DeliverCouriers(to);
            using (RuntimePerformanceProbe.Measure("Minute.TickHomeWorkbench")) TickHomeWorkbench(from,to);
            if (Crosses(from, to, 15 * 60)) CheckFridayAfternoonStock();
            using (RuntimePerformanceProbe.Measure("Minute.UpdateEmployeePurchases")) UpdateEmployeePurchases(to);
            using (RuntimePerformanceProbe.Measure("Minute.UpdateImpoundedVehicles")) UpdateImpoundedVehicles(to.TotalMinutes);
            using (RuntimePerformanceProbe.Measure("Minute.DeliverDirect")) DeliverDirect(to);
            if (from.Date == to.Date) TrackCreatorCampaigns(to);

            if (!_sleeping && Player.Health < HospitalHealthThreshold) _pendingHospital = true;
        }

        /// <summary>昨日营业小结：成交和流失情况。</summary>
        public static string DayReportText(DayReport r) => DayReportText(r,null);

        private static string DayReportText(DayReport r, Func<string, FormattableString, string> render)
        {
            string Format(FormattableString text) => PresentText(render,text);
            string s = Format($"昨日营业：进店 {r.Customers} 人，成交 {r.Paid} 单，营业额 {r.Revenue}");
            if (r.Reservations > 0) s += Format($"（含预订 {r.Reservations} 单）");
            if (r.Orders > 0) s += Format($"，装机单 {r.Orders} 个");
            if (r.Lost > 0)
            {
                var why = new System.Collections.Generic.List<string>();
                if (r.LostNoTable > 0) why.Add(Format($"满座 {r.LostNoTable}"));
                if (r.LostTooExpensive > 0) why.Add(Format($"价格或预算 {r.LostTooExpensive}"));
                if (r.LostImpatient > 0) why.Add(Format($"等太久 {r.LostImpatient}"));
                if (r.LostNoStock > 0) why.Add(Format($"没货 {r.LostNoStock}"));
                if (r.LostNoCash > 0) why.Add(Format($"没带现金 {r.LostNoCash}"));
                if (r.LostClosed > 0) why.Add(Format($"关门 {r.LostClosed}"));
                s += Format($"，走了 {r.Lost} 人（{string.Join(PresentText(render,"、"), why)}）");
            }
            s += PresentText(render,"。");

            return s;
        }

        private void OnDayAdvancedCore(GameDate previous, GameDate today)
        {
            using (RuntimePerformanceProbe.Measure("Day.TickPropertyMarket")) TickPropertyMarket();
            using (RuntimePerformanceProbe.Measure("Day.Market")) Market.OnNewDay(today);
            var commodityNews = IndustryCycles.CommodityEventOn(today.TotalDays, Market.CommoditySeed);
            if (commodityNews.IsActive(today.TotalDays) && commodityNews.StartDay == today.TotalDays)
                Popup?.Invoke("行业大事件", commodityNews.Headline + "。");
            using (RuntimePerformanceProbe.Measure("Day.RecordPriceDay")) RecordPriceDay(announceMoves: true);
            if (Market.News.Count > 0)
            {
                NewsItem last = Market.News[Market.News.Count - 1];
                if (last.Date == today)
                {
                    if (last.Headline.StartsWith("【头条】")) Popup?.Invoke("今日新闻", last.Headline);
                    else Notice?.Invoke("新闻：" + last.Headline);
                }
            }
            Police.RollDuty(Random);
            ResolveTips(today);
            if (today.Weekday == GameWeekday.Friday)
                foreach (var shop in MyShops)
                    if (WeekendStockHint(shop) is string weekend) Say(ShopTitle(shop) + " · " + weekend);
            using (RuntimePerformanceProbe.Measure("Day.OnHomeDayAdvanced")) OnHomeDayAdvanced(today);
            using (RuntimePerformanceProbe.Measure("Day.SpoilRetailGoods")) SpoilRetailGoods(today.TotalDays);

            using (RuntimePerformanceProbe.Measure("Day.PayWages")) PayWages(previous);
            ApplyEmployeeTransfers(today);
            ProcessScheduledCredits(today);
            CheckRelativeRepayment(today);
            CheckLinRepayment(today);
            CheckInspectionFollowups(today);
            AccrueBankInterest();
            CollectDueAppLoans();
            DecayRelations();
            ChargeResidentialRent(today);
            CollectWeeklyShopRent(today);
            if (today.IsMonthStart)
            {
                if (HomeUtilities.IsPositive) ChargeRecordedBill("utilities", Home.Id, 0, "home:utilities:" + today.TotalDays, HomeUtilities, "水电", "住处固定水电",new LedgerAttribution(LedgerBusinessKind.Personal,sourceEventId:"home:utilities:"+today.TotalDays,transactionKind:"固定水电"));
            }
            using (RuntimePerformanceProbe.Measure("Day.OnRealtyDay")) OnRealtyDay(today.TotalDays);
            using (RuntimePerformanceProbe.Measure("Day.OnBusinessDay")) OnBusinessDay(previous, today);

            UpdateDirectSupplyIntroduction(today.TotalDays);

            if (!MonthGoalEvaluated && today.TotalDays >= MonthGoalDay) using (RuntimePerformanceProbe.Measure("Day.EvaluateMonthGoal")) EvaluateMonthGoal();
            using (RuntimePerformanceProbe.Measure("Day.EvaluateCampaign")) EvaluateCampaign(today);

            if (Ledger.Balance.IsNegative)
            {
                NegativeCashDays++;
                if (NegativeCashDays >= 2 && TryFriendBailout() && !Ledger.Balance.IsNegative)
                {
                    NegativeCashDays = 0;
                    return;
                }
                if (WorkPayGrace) { Say("现金为负，请按时打工，工资每天收工后到账；也可以处置持仓和合格资产。"); return; }
                if (BankPlace == null && (NegativeCashDays == 1 || NegativeCashDays % 3 == 0))
                    Popup?.Invoke("资金告急", $"账上是负数（{Ledger.Balance}），已持续 {NegativeCashDays} 天。请暂停非必要采购、卖出持仓、处置可售资产或打工恢复现金。关系与经营经历会保留，真实到期账单仍需支付。");
            }
            else
            {
                NegativeCashDays = 0;
            }
        }

        private void EvaluateMonthGoal()
        {
            MonthGoalEvaluated = true;
            Money worth = NetWorth();
            bool hired = Employee != null || EverHired;
            MonthGoalPassed = worth >= MonthGoalNetWorth && hired;
            string body = $"身家（现金 + 库存 + 押金 + 经营及投资资产 − 负债）：{worth}（目标 {MonthGoalNetWorth}）\n" +
                          $"雇到员工：{(hired ? "是" : "否")}\n\n" +
                          (MonthGoalPassed ? "第一个月站稳了脚跟！可以继续经营。" : "第一个月没达标。可以继续经营，但房东和同行都在看着你。");
            Popup?.Invoke(MonthGoalPassed ? "第一个月：达标" : "第一个月：未达标", body);
        }

        private void SetGameOver(string reason)
        {
            InterruptPlayerWork("游戏结束，打工已中断。");
            IsGameOver = true;
            GameOverReason = reason;
            Trip = null;
            Popup?.Invoke("游戏结束", reason);
        }

        private void ProcessPending()
        {
            if (_pendingHospital)
            {
                _bodyInterruptVersion++;
                _pendingHospital = false;
                _pendingFaint = false;
                Hospitalize();
            }
            else if (_pendingFaint)
            {
                _bodyInterruptVersion++;
                _pendingFaint = false;
                Faint();
            }
            else ProcessWorkbenchSleep();
        }

        private static bool Crosses(GameTimestamp from, GameTimestamp to, int minuteOfDay)
        {
            long mark = (long)from.Date.TotalDays * GameTimestamp.MinutesPerDay + minuteOfDay;
            return from.TotalMinutes <= mark && mark < to.TotalMinutes;
        }

        /// <summary>操作失败（界面据此出提示音）。</summary>
        public event Action<string> Failed;

        private bool Fail(string message)
        {
            Failed?.Invoke(message);
            Notice?.Invoke(message);
            return false;
        }

        /// <summary>大于 0 时 Say 不出声（结账时一件件买，最后只报一次总账）。</summary>
        private int _quiet;

        private void Say(string message)
        {
            if (_quiet == 0) Notice?.Invoke(message);
        }

        private void SayFormatted(FormattableString message)
        {
            if (_quiet == 0 && Notice != null) Notice.Invoke(PresentText(NoticeRenderer, message));
        }

        private void Show(string title, string body) => Popup?.Invoke(title, body);


    }
}
