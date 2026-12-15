using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    /// <summary>
    /// 租铺子：商业街上的房产中介挂着在租的铺面（大小、位置、周租各不相同）。
    /// 有的铺子现租户还有几个月才到期（先挂出来，到期才能签）；挂牌过期没人签就被别人租走了。
    /// 新游戏没有店，要先去中介签一间；已经开着店再签就是搬过去（货、储物柜跟着走，旧铺押金退还）。
    /// </summary>
    public sealed partial class GameSession
    {
        public const string VacantTitle = "旺铺招租";
        public const int MaxListings = 6;
        public const double DailyListingChance = 0.12;
        private const int CurrentShopFootfallVersion = 3;

        private readonly GameRandom _realtyRng;
        private readonly List<ShopListing> _listings = new List<ShopListing>();
        private readonly HashSet<string> _vacant = new HashSet<string>();

        /// <summary>当前这家店的租约；还没租铺子时为 null。</summary>
        public ShopLease Lease
        {
            get => _focus.Lease;
            private set => _focus.Lease = value;
        }

        public bool HasShop => _focus != null && _focus.Rented;

        /// <summary>提前签下、现租户还没搬走的铺子：租金照交，到 StartDay 那天才自动搬进去。没有则为 null。</summary>
        public ShopLease PendingLease { get; private set; }

        /// <summary>提前签的那间是开新店（否则是把当前店搬过去）。</summary>
        public bool PendingIsNewShop { get; private set; }

        public bool IsPendingShop(Place p) => PendingLease != null && p != null && p.Id == PendingLease.PlaceId;

        public IReadOnlyList<ShopListing> Listings => _listings;
        public bool LookingForFirstShop => !QuestCompleted("rent") && !_shops.Any(s=>s.Rented) && PendingLease==null;

        public string AgencyStreetOf(Place p) => string.IsNullOrEmpty(p?.StreetId) ? "s_start" : p.StreetId;
        public bool AgencyServes(Place agency, Place unit) => agency != null && unit != null
            && agency.Kind == PlaceKind.Agency && (City.AgencyDistricts.Count>0
                ? City.AgencyDistrictFor(unit.StreetId)?.agencyId==agency.Id
                : AgencyStreetOf(agency)==AgencyStreetOf(unit));
        public Place AgencyFor(Place unit) => City.OfKind(PlaceKind.Agency).FirstOrDefault(a => AgencyServes(a, unit));

        public CityPersonDefinition AgencyAgent(Place agency) => agency?.Id switch
        {
            "agency" => CityPerson(Rosters.AgentChen.Id),
            "agency_s_services" => CityPerson(CityLifeCatalog.TangWei),
            "agency_s_night" => CityPerson(CityLifeCatalog.LiangJing),
            _ => null
        };

        public int AgencyRapport(Place agency) => AgencyAgent(agency) is CityPersonDefinition agent ? StaffRapport(agent.Id) : 0;
        public Money AgentFeeFor(Money rent, Place property) => RealEstate.AgentFeeAfter(rent, AgencyRapport(AgencyFor(property)));

        public bool InAgency => CurrentPlace != null && CurrentPlace.Kind == PlaceKind.Agency;

        public bool IsMyShop(Place p) => ShopAt(p) != null;

        /// <summary>空着、门上贴着“旺铺招租”的铺面。</summary>
        public bool IsVacant(Place p) => IsCommercialPremises(p) && _vacant.Contains(p.Id) && !IsMyShop(p) && VentureAt(p.Id) == null && PropertyAt(p.Id) == null;

        /// <summary>街上名牌显示的名字：我的店 / 旺铺招租 / 原来的店名。</summary>
        public string PlaceTitle(Place p) => p == null ? "" : p.IsElectronicsCounter ? "电子批发市场" : IsMyShop(p) ? ShopTitle(ShopAt(p)) : p == Home ? HomeTitle : p.Id == ParkPlaceId ? "电脑乐园" : VentureAt(p.Id) != null ? Ventures.Get(VentureAt(p.Id).Kind).Name : PropertyAt(p.Id) != null ? CityPropertyTitle(p) : IsVacant(p) ? VacantTitle : p.Name;

        public Place ListingPlace(ShopListing l) => City.GetPlace(l.PlaceId);

        /// <summary>
        /// 签这一间当场要付多少。newShop = 已经有店、再开一家（不搬）；否则已开着店就是搬店：
        /// 加搬家费、减去退回的旧押金（提前签的铺子搬家那天再结算这两项）。
        /// </summary>
        public Money LeaseCost(ShopListing l, bool newShop = false)
        {
            Money cost = l.Rent + RealEstate.Deposit(l.Rent) + AgentFeeFor(l.Rent, ListingPlace(l));
            if (Lease != null && !newShop && !IsAdvance(l)) cost = cost + RealEstate.MoveFee - Lease.Deposit;
            return cost;
        }

        /// <summary>现租户还没搬走：签了也要等到 OpenDay 才能搬进去。</summary>
        public bool IsAdvance(ShopListing l) => l.OpenDay > Clock.Today.TotalDays;

        public string ShopHandoverText(int handoverDay)
        {
            int days = handoverDay - Clock.Today.TotalDays;
            return days > 0 ? $"还有 {days} 天交房" : "今天交房";
        }

        /// <summary>为什么现在签不了这一间；能签返回 null。newShop 见 <see cref="LeaseCost"/>。</summary>
        public string LeaseBlocker(ShopListing l, bool newShop = false) =>
            LeaseTermsBlocker(l, newShop, InAgency ? CurrentPlace : null)
            ?? (Ledger.Balance < LeaseCost(l, newShop) ? "钱不够" : null);

        private string LeaseTermsBlocker(ShopListing l, bool newShop, Place agency)
        {
            if (l == null || !City.HasPlace(l.PlaceId)) return "该铺位当前无法签约";
            var place = ListingPlace(l);
            string protection = CommercialPremisesBlocker(place);
            if (protection != null) return protection;
            if(Lease!=null&&!newShop&&(IsDedicatedVenue(place)||IsDedicatedVenue(PlayerShopPlace)))return "专用场馆需要独立接手，不能与普通店铺搬店混用";
            if (agency != null && !AgencyServes(agency, place))
                return "这家中介只办理" + City.AgencyCoverageName(agency) + "的房源，请到房源所属片区的中介";
            if (VentureAt(l.PlaceId) != null || PropertyAt(l.PlaceId) != null) return "这间铺子已纳入你的经营资产";
            if (PendingLease != null) return $"你已提前签下{City.GetPlace(PendingLease.PlaceId).Name}，{ShopHandoverText(PendingLease.StartDay)}。交房前不能再签";
            if (ShopAt(l.PlaceId) != null) return "这已经是你的店了";
            double rep = RealEstate.MinReputation(l.Size);
            if (PlayerShop.Reputation < rep) return PresentText(NoticeRenderer, (FormattableString)$"签约要求名望达到 {rep:0}");
            if (Lease != null && !newShop)
            {
                if(IsSpecialBusiness(_focus)&&SpecialBusinessBusy(_focus))return "请先处理专用店铺订单和旧物库存，再搬店";
                if(PetsStaying(_focus))return "还有宠物在店代养，请先交接结算再搬店";
                if(StaffCommitted(_focus)>StaffLimit(l.Size))return "新铺最多可雇 "+StaffLimit(l.Size)+" 人，请先调整员工安排再搬店";
                double cap = ShopSettings.Capacity(l.Size) + ShopUpgrades.ExtraCapacity(_upgrades);
                if (PlayerShop.Stock.UsedSpace + IncomingShopSpace > cap + 1e-9) return $"铺子太小，放不下现在的 {PlayerShop.Stock.UsedSpace:0.#} 格货";
            }
            return null;
        }

        /// <summary>
        /// 在房产中介签下一间铺子。还没店就是开第一家；已有店时 newShop = 再开一家（几家店同时经营），
        /// 否则把当前这家店搬过去：旧铺退押金，摆在店里的家具收回“我的”。
        /// </summary>
        public bool SignLease(string placeId, bool newShop = false, string retailKind = null)
        {
            if (!InAgency) return Fail("要在房产中介签约。");
            ShopListing l = _listings.FirstOrDefault(x => x.PlaceId == placeId);
            if (l == null) return Fail("这间铺子已经不在挂牌了。");
            string blocker = LeaseBlocker(l, newShop);
            if (blocker != null) return Fail(blocker + "。");
            newShop = newShop && HasShop;
            string openingKind = Workshop.Shop(retailKind) != null && Workshop.Usable(retailKind) ? retailKind : RetailShopTypes.Valid(retailKind);

            Place place = City.GetPlace(placeId);
            Money deposit = RealEstate.Deposit(l.Rent);
            Money signingCost = LeaseCost(l, newShop);
            if (IsAdvance(l))
            {
                PendingRetailKind = newShop || Lease == null ? openingKind : RetailKind;
                PaySigning(l.Rent, place);
                PendingLease = new ShopLease { PlaceId = place.Id, Rent = l.Rent, Deposit = deposit, StartDay = l.OpenDay, SignedDay = Clock.Today.TotalDays };
                PendingIsNewShop = newShop;
                _listings.Remove(l);
                ShowShopLeaseSigned(l.Rent, deposit, signingCost, ShopHandoverText(l.OpenDay));
                return true;
            }
            if (newShop)
            {
                PaySigning(l.Rent, place);
                OpenNewShop(place, l.Rent, deposit);
                SetOpeningShopKind(openingKind);
                if (IsDedicatedVenue(place)) ShowVenueHandover(place);
                else ShowShopLeaseSigned(l.Rent, deposit, signingCost);
                RefreshQuestProgress();
                return true;
            }
            bool moving = Lease != null;
            if (moving && Lease.Deposit.IsPositive) Ledger.Credit(Clock.Today, "押金", Lease.Deposit, "退还旧铺押金");
            PaySigning(l.Rent, place);
            if (moving) Ledger.ForceDebit(Clock.Today, "搬家", RealEstate.MoveFee, "搬店");
            MoveInto(place, l.Rent, deposit);
            if(!moving)SetOpeningShopKind(openingKind);
            if (IsDedicatedVenue(place)) ShowVenueHandover(place);
            else if (moving)
                Show("搬店完成",
                    $"{ShopTitle(_focus)}已租下{SizeName(place.Size)}（{RealEstate.SizeArea(place.Size)}），周租 {l.Rent}，押金 {deposit}。\n" +
                    "货、储物柜、展示机都搬过去了；原来店里摆的家具、货架、收银台都收回了“我的”，要在新店里重新摆。\n" +
                    "首周租金已付，之后周日扣租。");
            else ShowShopLeaseSigned(l.Rent, deposit, signingCost);
            RefreshQuestProgress();
            return true;
        }

        private void ShowShopLeaseSigned(Money rent, Money deposit, Money cost, string handover = null)
        {
            string summary = $"本次实付 {cost}（含中介费）\n首周租金 {rent} · 押金 {deposit}";
            if (handover != null) summary += "\n" + handover;
            if (StreetOpening && PendingShopKindPlaceId != null) Say(summary);
            else Show("签约成功", summary);
        }

        /// <summary>提前签的铺子到了交房日：开新店，或者自动搬进去（搬店：退旧押金、收搬家费）。</summary>
        private void MoveIntoPending(int today)
        {
            if (PendingLease == null || today < PendingLease.StartDay) return;
            if (CancelProtectedPendingLease()) return;
            ShopLease p = PendingLease;
            Place place = City.GetPlace(p.PlaceId);
            if (!PendingIsNewShop && PetsStaying(_focus))
            {
                if (Flags.Add($"shop-handover-wait:{p.PlaceId}:{p.SignedDay}:{p.StartDay}"))
                    Show(ShopHandoverWaitingPopupTitle,
                        $"{City.StreetName(place.StreetId)} · {place.Name}已到交房日。旧店还有宠物在代养，全部交接后才能搬店。");
                return;
            }
            PendingLease = null;
            if (PendingIsNewShop && HasShop)
            {
                PendingIsNewShop = false;
                OpenNewShop(place, p.Rent, p.Deposit);
                Lease.SignedDay = p.SignedDay;
                SetOpeningShopKind(PendingRetailKind);
                PendingRetailKind = RetailShopTypes.Default;
                ShowShopHandover(place, moving: false);
                RefreshQuestProgress();
                return;
            }
            PendingIsNewShop = false;
            bool moving = Lease != null;
            if (moving)
            {
                if (Lease.Deposit.IsPositive) Ledger.Credit(Clock.Today, "押金", Lease.Deposit, "退还旧铺押金");
                Ledger.ForceDebit(Clock.Today, "搬家", RealEstate.MoveFee, "搬店");
            }
            MoveInto(place, p.Rent, p.Deposit);
            Lease.SignedDay = p.SignedDay;
            if(!moving)SetOpeningShopKind(PendingRetailKind);
            PendingRetailKind = RetailShopTypes.Default;
            ShowShopHandover(place, moving);
            RefreshQuestProgress();
        }

        private void ShowShopHandover(Place place, bool moving)
        {
            string next = moving ? "店铺已搬入新址，请重新摆放收银台和家具。" : "现在可以进店布置开业所需的设施。";
            Show(ShopHandoverPopupTitle, $"{ShopTitle(_focus)}已交房\n{City.StreetName(place.StreetId)} · {place.Name}\n{next}");
        }

        private void PaySigning(Money rent, Place place)
        {
            GameDate today = Clock.Today;
            string street = City.StreetName(place.StreetId);
            Ledger.ForceDebit(today, "房租", rent, $"{street} · 商铺首周租金",
                LedgerAttribution.ForShop(place.Id, transactionKind: "租金"));
            Ledger.ForceDebit(today, "押金", RealEstate.Deposit(rent), $"{street} · 商铺押金");
            var agency = AgencyFor(place);
            string agencyName = agency?.Name ?? "房产中介";
            int rapport = AgencyRapport(agency);
            double off = RealEstate.AgentDiscount(rapport);
            Money fee = RealEstate.AgentFeeAfter(rent, rapport);
            Ledger.ForceDebit(today, "中介费", fee, off > 0 ? $"{agencyName}（减免 {off * 100:0.#}%）" : agencyName,
                LedgerAttribution.ForShop(place.Id, transactionKind: "中介费"));
        }

        private const string ResidentialRentPopupTitle = "周日住宅租金已扣款";
        private const string CommercialRentPopupTitle = "周日商铺租金已扣款";
        private const string ShopHandoverPopupTitle = "商铺已交房";
        private const string ShopHandoverWaitingPopupTitle = "商铺已到交房日";

        public static bool IsScheduledPropertyPopup(string title) => title is ResidentialRentPopupTitle or CommercialRentPopupTitle
            or ShopHandoverPopupTitle or ShopHandoverWaitingPopupTitle;

        private static string ShopRentSource(string placeId, int day) => $"rent:{placeId}:{day}";

        // 旧存档里工作日缴纳的租金也覆盖完整的一周。
        private bool CommercialRentDue(ShopLease lease, int day) => lease?.RentDue(day) == true
            && LatestCommercialRentPaymentDay(lease, day - 1) <= day - GameDate.DaysPerWeek;

        private int LatestCommercialRentPaymentDay(ShopLease lease, int throughDay)
        {
            int firstDay = Math.Max(lease.SignedDay + 1, throughDay - GameDate.DaysPerWeek + 1);
            for (int day = throughDay; day >= firstDay; day--)
            {
                string source = ShopRentSource(lease.PlaceId, day);
                if (Ledger.HasSource(source) || Flags.Contains(source + ":prepaid") || _eventBills.Any(b => b.Id == source && b.SignedDay == lease.SignedDay))
                    return day;
            }
            return lease.SignedDay;
        }

        private void CollectWeeklyShopRent(GameDate today)
        {
            var charges = new List<string>();
            Money total = Money.Zero;
            int day = today.TotalDays;
            foreach (var shop in _shops) Charge(shop.Lease, RentOf(shop), ShopTitle(shop));
            if (PendingLease != null)
                Charge(PendingLease, PendingLease.Rent, City.GetPlace(PendingLease.PlaceId).Name + "（待交房）");
            if (charges.Count > 0)
                ShowEventCg(CommercialRentPopupTitle, VisualResult(string.Join("\n", charges) + $"\n合计 {-total}",
                    "event_rent_commercial"));

            void Charge(ShopLease lease, Money rent, string name)
            {
                if (!rent.IsPositive || !CommercialRentDue(lease, day)) return;
                rent = ApplyCompetitionRentCredit(lease, rent, day);
                if (!rent.IsPositive) return;
                string source = ShopRentSource(lease.PlaceId, day);
                var paid = ChargeRecordedBill("rent-shop", lease.PlaceId, lease.SignedDay, source, rent, "房租", name + "周租",
                    LedgerAttribution.ForShop(lease.PlaceId, source, "租金"));
                if (!paid.IsPositive) return;
                total += paid;
                charges.Add($"{name} {-paid}");
            }
        }

        private void MigrateWeeklyCommercialRent()
        {
            int day = Clock.Today.TotalDays;
            foreach (var shop in _shops)
            {
                if (shop.Lease == null || shop.OwnsProperty || !shop.Lease.Rent.IsPositive) continue;
                shop.Lease.Rent = ShopRentQuote(shop.Place);
                shop.Lease.SignedDay = day;
            }
            foreach (var venture in _ventures)
                if (venture.RentCents > 0 && City.HasPlace(venture.PlaceId))
                {
                    venture.RentCents = ShopRentQuote(City.GetPlace(venture.PlaceId)).Cents;
                    venture.RentStartDay = day;
                }
            foreach (var property in _properties)
                if (City.HasPlace(property.PlaceId) && City.GetPlace(property.PlaceId).Kind != PlaceKind.Home)
                {
                    property.WeeklyRentCents = ShopRentQuote(City.GetPlace(property.PlaceId)).Cents;
                    property.CommercialRentFromDay = day;
                }
        }

        private void MoveInto(Place place, Money rent, Money deposit)
        {
            if (Lease != null && PlayerShopPlace != place)
            {
                _petBoarding.Remove(PlayerShopPlace.Id);
                _vacant.Add(PlayerShopPlace.Id);
                foreach (var f in _shopLayout) AddFurniture(f.Id, 1);
                _shopLayout.Clear();
                foreach (var kv in _focus.Locker.GiftLines.ToList()) _focus.Temp.AddGift(kv.Key, kv.Value);
                foreach (var kv in _focus.Locker.FurnitureLines.ToList()) _focus.Temp.AddFurniture(kv.Key, kv.Value);
                _focus.Temp.Food.RiceKg += _focus.Locker.Food.RiceKg;
                _focus.Temp.Food.Ingredient.AddRange(_focus.Locker.Food.Ingredient);
                _focus.Temp.Food.Packed.AddRange(_focus.Locker.Food.Packed);
                _focus.Locker.ClearGifts();
                _focus.Locker.ClearFurniture();
                _focus.Locker.Food.RiceKg = 0;
                _focus.Locker.Food.Ingredient.Clear();
                _focus.Locker.Food.Packed.Clear();
                _focus.BoxesGiven = false;
            }
            Lease = new ShopLease { PlaceId = place.Id, Rent = rent, Deposit = deposit, StartDay = Clock.Today.TotalDays, SignedDay = Clock.Today.TotalDays };
            foreach(var id in _employeeHireShops.Where(p=>p.Value==PlayerShopPlace.Id).Select(p=>p.Key).ToArray())_employeeHireShops[id]=place.Id;
            foreach(var row in Employees.Where(e=>e.Person.TransferShopId==PlayerShopPlace.Id))row.Person.TransferShopId=place.Id;
            MoveSpecialBusinessState(PlayerShopPlace.Id,place.Id);
            MoveModelCommissionBook(PlayerShopPlace.Id, place.Id);
            PlayerShopPlace = place;
            PlayerShop.TradingEnabled=!IsDedicatedVenue(place)&&RetailKind!="restaurant";
            _vacant.Remove(place.Id);
            _listings.RemoveAll(x => x.PlaceId == place.Id);
            PlayerShop.Size = place.Size;
            PlayerShop.LocationFactor = LocationFactorOf(place);
            GiveStarterBoxes(_focus);
            ApplyUpgrades();
            RefreshCityCompetitionDay(Clock.Today.TotalDays);
            ShopExpanded?.Invoke(place.Size);
        }

        private void AddStarterStock()
        {
            PlayerShop.Stock.ForceAdd(PartCatalog.Get("ram0"), 3);
            PlayerShop.Stock.ForceAdd(PartCatalog.Get("ssd0"), 3);
            PlayerShop.Stock.ForceAdd(PartCatalog.Get("cpu0"), 1);
        }

        /// <summary>
        /// 作弊 / 验收用：直接签下街尾小店，按店型配置设施和首批货。
        /// </summary>
        public bool DebugRentStarterShop(bool computerScenario = false)
        {
            if (Lease != null) return false;
            Flags.Add(AchievementDebugFlag);
            Place start = City.PlayerShop();
            Money rent=ShopRentQuote(start);
            PaySigning(rent, start);
            MoveInto(start, rent, RealEstate.Deposit(rent));
            SetOpeningShopKind(computerScenario ? "computer" : RetailShopTypes.Default);
            FitStarterShop();
            if (computerScenario)
            {
                if (PlayerShop.Stock.IsEmpty) AddStarterStock();
            }
            else if (!PlayerShop.Stock.GoodsLines().Any(line => PetShopCatalog.IsProduct(line.Key))) AddStarterPetStock();
            SkipOpeningQuests();
            Say($"（作弊）已开设{RetailShopTypes.Name(RetailKind)}，设施和首批商品已备好。");
            return true;
        }

        /// <summary>直接给了一间摆好的店（旧开局 / 作弊）：租铺、家具城两个任务算完成，不再发奖励。</summary>
        private void SkipOpeningQuests()
        {
            Flags.Remove(OpeningMealTutorialFlag);
            Flags.Add("tutorial:rent");
            Flags.Add("tutorial:mall");
            Flags.Add("tutorial:reward:rent:" + RetailKind);
            Flags.Add("tutorial:reward:mall:" + RetailKind);
        }

        /// <summary>测试 / 冒烟用：让中介挂出一间指定的铺子。</summary>
        public ShopListing DebugAddListing(string placeId, int openDay, int closeDay, Money? rent = null)
        {
            Place p = City.GetPlace(placeId);
            _listings.RemoveAll(x => x.PlaceId == placeId);
            return AddListing(p, openDay, closeDay, rent);
        }

        // ---------- 挂牌 ----------

        public static bool IsCommercialPremises(Place place)
        {
            if (place == null || place.Kind != PlaceKind.Shop || !place.IsTradable) return false;
            if ((place.Business ?? "").StartsWith("venue_", StringComparison.Ordinal)) return false;
            switch (place.Business)
            {
                case MallBusiness:
                case PhoneBusiness:
                case FarmBusiness:
                case FastFoodBusiness:
                case Gifts.TobaccoBusiness:
                case "药店":
                case "电脑":
                case "mcn":
                case "房产中介":
                case "社区服务":
                case "企业服务":
                case "原创设计":
                    return false;
            }
            switch (place.Id)
            {
                case "shop02":
                case "clothing_boutique":
                case "clothing_wholesale":
                case "model_workshop":
                case "model_market":
                    return false;
                default:
                    return true;
            }
        }

        public static string CommercialPremisesBlocker(Place place) => IsCommercialPremises(place) ? null
            : place?.Id == "life_expo" ? "会展中心请从品牌展会页预订摊位"
            : "该地点保留原有用途，不开放商铺租购";

        public string ShopfrontEntryBlocker(Place place)
        {
            if (!IsCommercialPremises(place)) return null;
            if (ShopAt(place) is OwnedShop shop) return ShopAuthorityBlocker(shop);
            if (IsPendingShop(place)) return "已签约，" + ShopHandoverText(PendingLease.StartDay) + "。交房后才能进店。";
            if (WorkStaffEntry(place) || VentureAt(place.Id) != null || IsPlayerPropertyOccupied(place.Id)
                || place.Id == ParkPlaceId || HasRetailWholesale(place) || IsCityActivityVenue(place))
                return null;
            return IsVacant(place) ? "铺位待租，请到所属片区的中介签约。" : "这间铺位目前无法进店，可到中介查看房源。";
        }

        // Give a first-time tenant an explicit way out before handover. Existing shops,
        // relocations and protected premises have separate settlement rules.
        public bool CanReleaseFirstLease(string placeId) =>
            InAgency && !HasShop && !PendingIsNewShop && PendingLease != null && PendingLease.PlaceId == placeId &&
            Clock.Today.TotalDays < PendingLease.StartDay && IsCommercialPremises(City.GetPlace(placeId)) &&
            AgencyServes(CurrentPlace, City.GetPlace(placeId));

        public bool ReleaseFirstLease(string placeId)
        {
            if (!CanReleaseFirstLease(placeId)) return false;
            var contract = PendingLease;
            var unit = City.GetPlace(placeId);
            PendingLease = null;
            PendingRetailKind = RetailShopTypes.Default;
            Flags.Remove(OpeningChoicePrefix + placeId);
            Flags.Remove("shop:choose-first:" + placeId);
            if (!Listed(unit)) AddListing(unit, contract.StartDay, contract.StartDay + 30, contract.Rent);
            EnsureFirstShopListings(Clock.Today.TotalDays);
            Say("已解除预租。已付租金、押金和中介费不退，之后不再计租。现在可以另选铺面。");
            return true;
        }

        private bool CancelProtectedPendingLease()
        {
            if (PendingLease == null || IsCommercialPremises(City.GetPlace(PendingLease.PlaceId))) return false;
            var lease = PendingLease;
            PendingLease = null;
            PendingIsNewShop = false;
            PendingRetailKind = RetailShopTypes.Default;
            Ledger.Credit(Clock.Today, "退还预付租金和押金", lease.Rent + lease.Deposit, City.GetPlace(lease.PlaceId).Name);
            Say("专用场所的待交房租约已取消，已退回预付首周租金和押金。");
            return true;
        }

        /// <summary>本来就是空铺（开局那间）：没人租也一直空着，不会“被别人租走”。</summary>
        private bool IsBareUnit(Place p) => p.IsPlayerShop || p.Business == RealEstate.VacantBusiness;

        private IEnumerable<Place> RentableUnits() => City.Places.Where(IsCommercialPremises);

        private void EnsureFirstShopListings(int today)
        {
            if(!LookingForFirstShop)return;
            // Existing saves can contain leisure venues from the old random pool.
            _listings.RemoveAll(l=>IsDedicatedVenue(ListingPlace(l)));
            _vacant.RemoveWhere(id=>City.HasPlace(id)&&IsDedicatedVenue(City.GetPlace(id))
                &&ShopAt(id)==null&&VentureAt(id)==null&&PropertyAt(id)==null);
            var start=City.PlayerShop();
            if(!IsCommercialPremises(start)||VentureAt(start.Id)!=null||PropertyAt(start.Id)!=null)return;
            var listing=_listings.FirstOrDefault(l=>l.PlaceId==start.Id)??AddListing(start,today,today+120);
            listing.OpenDay=Math.Min(listing.OpenDay,today);
            listing.CloseDay=Math.Max(listing.CloseDay,today+120);
            _vacant.Add(start.Id);
            _listings.Remove(listing);_listings.Insert(0,listing);
        }

        private bool Listed(Place p) => _listings.Any(l => l.PlaceId == p.Id);

        private ShopListing AddListing(Place p, int openDay, int closeDay, Money? rent = null)
        {
            if (!IsCommercialPremises(p)) return null;
            var l = new ShopListing
            {
                PlaceId = p.Id, Size = p.Size, OpenDay = openDay, CloseDay = closeDay,
                Rent = rent ?? ShopRentQuote(p),
            };
            _listings.Add(l);
            if (openDay <= Clock.Today.TotalDays) _vacant.Add(p.Id);
            return l;
        }

        private List<Place> FreeUnits()
        {
            // 查询当时建立快照，不跨结算缓存，签约、到期和资产交接会立即生效。
            var listed = new HashSet<string>(_listings.Select(l => l.PlaceId));
            return RentableUnits().Where(p => !_competitionOpenings.Contains(p.Id) && !listed.Contains(p.Id) && !IsMyShop(p) && !IsPendingShop(p)
                && VentureAt(p.Id) == null && PropertyAt(p.Id) == null).ToList();
        }

        private Place Pick(List<Place> pool)
        {
            if (pool.Count == 0) return null;
            Place p = pool[_realtyRng.Next(0, pool.Count)];
            pool.Remove(p);
            return p;
        }

        // 160 个等可能的格子，80% 一两周，15% 半个月到一个月，5% 更久。
        // 保持每次挂牌只抽一次随机数，读档不重抽交付日。
        internal static int ListingWaitDays(int roll) => roll < 128 ? 7 + roll % 8
            : roll < 152 ? 15 + (roll - 128) * 16 / 24 : 31 + (roll - 152) * 29 / 7;

        private int NextListingWait() => ListingWaitDays(_realtyRng.Next(0, 160));

        private int RestoreHandoverDay(int saved, int signedDay)
        {
            int today = Clock.Today.TotalDays;
            if (saved <= today || saved <= signedDay + 60) return saved;
            return Math.Max(today + 1, Math.Min(today + 14, signedDay + 60));
        }

        // 街尾空铺保留现租，五金店十天后交接。
        private void SeedListings(int today)
        {
            _listings.Clear();
            Place start = City.PlayerShop();
            if (Lease == null) AddListing(start, today, today + 120);
            List<Place> pool = FreeUnits().Where(p => !IsBareUnit(p) && AgencyStreetOf(p) == "s_start" &&
                !City.ExpansionResidents.Any(resident => resident.workId == p.Id)).ToList();

            Place hardware = pool.FirstOrDefault(p => p.Business == "五金");
            if (hardware != null)
            {
                pool.Remove(hardware);
                AddListing(hardware, today + 10, today + 50);
            }
            Place small = Pick(pool.Where(p => p.Size == ShopSize.Small).ToList());
            if (small != null)
            {
                pool.Remove(small);
                AddListing(small, today, today + 45);
            }
            Place medium = Pick(pool.Where(p => p.Size == ShopSize.Medium).ToList());
            if (medium != null)
            {
                int available = today + NextListingWait();
                AddListing(medium, available, available + 45);
            }
            SeedStreetListings(today);
            EnsureVacantUnitListings(today);
            EnsureFirstShopListings(today);
        }

        private void EnsureVacantUnitListings(int today)
        {
            foreach(var place in FreeUnits().Where(IsBareUnit).ToArray())
                AddListing(place,today,today+120);
        }

        private void SeedStreetListings(int today)
        {
            foreach (var group in FreeUnits().Where(p => AgencyStreetOf(p) != "s_start" && p.Id.StartsWith("life_unit_", StringComparison.Ordinal)).GroupBy(AgencyStreetOf))
            {
                if (_listings.Any(l => AgencyStreetOf(ListingPlace(l)) == group.Key)) continue;
                var units = group.OrderBy(p => p.Id).Take(2).ToArray();
                for (int i = 0; i < units.Length; i++)
                    AddListing(units[i], today + (i == 0 ? 0 : 14), today + 90);
            }
        }

        private void AddRandomListing(int today, string street = null)
        {
            List<Place> pool = FreeUnits().Where(p => street == null || AgencyStreetOf(p) == street).ToList();
            if (pool.Count == 0) return;
            double r = _realtyRng.NextDouble();
            ShopSize want = r < 0.55 ? ShopSize.Small : r < 0.9 ? ShopSize.Medium : ShopSize.Large;
            List<Place> sized = pool.Where(p => p.Size == want).ToList();
            List<Place> vacantFirst = (sized.Count > 0 ? sized : pool).Where(IsVacant).ToList();
            Place p = Pick(vacantFirst.Count > 0 ? vacantFirst : sized.Count > 0 ? sized : pool);
            int open = IsVacant(p) ? today : today + NextListingWait();
            AddListing(p, open, open + _realtyRng.Next(20, 51));
        }

        /// <summary>每天：到期的老租户搬走（铺子空出来）、过期没人签的挂牌下架、偶尔挂出新铺子。</summary>
        private void OnRealtyDay(int today)
        {
            EnsureFirstShopListings(today);
            MoveIntoPending(today);
            foreach (ShopListing l in _listings.ToList())
            {
                Place p = ListingPlace(l);
                if (l.OpenDay <= today && !_vacant.Contains(l.PlaceId) && today <= l.CloseDay)
                {
                    _vacant.Add(l.PlaceId);
                    Say($"房产中介：{p.Name}的租户搬走了，{SizeName(l.Size)}空出来了（周租 {l.Rent}），可以去签约。");
                }
                if (today > l.CloseDay)
                {
                    _listings.Remove(l);
                    if (!IsBareUnit(p) && !IsMyShop(p)) _vacant.Remove(l.PlaceId);
                }
            }
            EnsureVacantUnitListings(today);
            var streetCounts = new Dictionary<string, int>();
            foreach (var listing in _listings)
            {
                string street = AgencyStreetOf(ListingPlace(listing));
                streetCounts.TryGetValue(street, out int count);
                streetCounts[street] = count + 1;
            }
            // 保持街道遍历和随机数调用顺序；每条街只处理一次，避免逐街反复扫描挂牌。
            foreach (var street in RentableUnits().Select(AgencyStreetOf).Distinct())
                if ((!streetCounts.TryGetValue(street, out int count) || count < MaxListings) && _realtyRng.Chance(DailyListingChance))
                    AddRandomListing(today, street);
            if (Lease == null && PendingLease == null && !_listings.Any(l => l.OpenDay <= today && l.Size == ShopSize.Small))
            {
                Place start = City.PlayerShop();
                if (!Listed(start)) AddListing(start, today, today + 60);
            }
        }

        // ---------- 存档 ----------

        private void SaveRealty(SaveData d)
        {
            d.agencyStreetVersion = 1;
            d.shopFootfallVersion = CurrentShopFootfallVersion;
            d.shopState = Lease != null ? 1 : 2;
            if (Lease != null)
            {
                d.leasePlace = Lease.PlaceId;
                d.leaseRentCents = Lease.Rent.Cents;
                d.leaseDepositCents = Lease.Deposit.Cents;
                d.leaseStartDay = Lease.StartDay;
                d.leaseSignedDay = Lease.SignedDay;
            }
            if (PendingLease != null)
            {
                d.pendingPlace = PendingLease.PlaceId;
                d.pendingRentCents = PendingLease.Rent.Cents;
                d.pendingDepositCents = PendingLease.Deposit.Cents;
                d.pendingStartDay = PendingLease.StartDay;
                d.pendingSignedDay = PendingLease.SignedDay;
                d.pendingNewShop = PendingIsNewShop;
            }
            d.listings = _listings.Select(l => new SaveListing
            {
                place = l.PlaceId, size = (int)l.Size, rentCents = l.Rent.Cents, openDay = l.OpenDay, closeDay = l.CloseDay,
            }).ToArray();
            d.vacantPlaces = _vacant.ToArray();
            d.realtyRng = _realtyRng.State.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private void RestoreRealty(SaveData d)
        {
            Place start = City.PlayerShop();
            if (d.shopState == 2)
            {
                Lease = null;
                PlayerShopPlace = start;
            }
            else
            {
                bool saved = d.shopState == 1 && City.HasPlace(d.leasePlace);
                PlayerShopPlace = saved ? City.GetPlace(d.leasePlace) : start;
                Lease = new ShopLease
                {
                    PlaceId = PlayerShopPlace.Id,
                    Rent = saved && d.shopFootfallVersion >= 2 ? Money.FromCents(d.leaseRentCents) : ShopRentQuote(PlayerShopPlace),
                    Deposit = saved ? Money.FromCents(d.leaseDepositCents) : Money.Zero,
                    StartDay = saved ? d.leaseStartDay : 0,
                    SignedDay = d.shopFootfallVersion >= 2 ? d.leaseSignedDay : Clock.Today.TotalDays,
                };
            }
            PlayerShop.LocationFactor = LocationFactorOf(PlayerShopPlace);
            PendingLease = !string.IsNullOrEmpty(d.pendingPlace) && City.HasPlace(d.pendingPlace)
                ? new ShopLease
                {
                    PlaceId = d.pendingPlace, Rent = d.shopFootfallVersion >= 2 ? Money.FromCents(d.pendingRentCents) : ShopRentQuote(City.GetPlace(d.pendingPlace)),
                    Deposit = Money.FromCents(d.pendingDepositCents),
                    StartDay = RestoreHandoverDay(d.pendingStartDay, d.shopFootfallVersion >= 2 ? d.pendingSignedDay : Clock.Today.TotalDays), SignedDay = d.shopFootfallVersion >= 2 ? d.pendingSignedDay : Clock.Today.TotalDays,
                }
                : null;
            PendingIsNewShop = PendingLease != null && d.pendingNewShop;

            if (!string.IsNullOrEmpty(d.realtyRng) && ulong.TryParse(d.realtyRng, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out ulong st))
                _realtyRng.State = st;
            _vacant.Clear();
            foreach (string id in d.vacantPlaces ?? Array.Empty<string>())
                if (City.HasPlace(id) && IsCommercialPremises(City.GetPlace(id))) _vacant.Add(id);
            _listings.Clear();
            if (d.listings == null)
            {
                SeedListings(Clock.Today.TotalDays);
                return;
            }
            foreach (SaveListing l in d.listings)
            {
                if (!City.HasPlace(l.place)) continue;
                var place = City.GetPlace(l.place);
                if (!IsCommercialPremises(place)) continue;
                int open = RestoreHandoverDay(l.openDay, Clock.Today.TotalDays);
                _listings.Add(new ShopListing
                {
                    PlaceId = l.place, Size = place.Size, OpenDay = open, CloseDay = l.closeDay - (l.openDay - open),
                    Rent = d.shopFootfallVersion < CurrentShopFootfallVersion
                        ? ShopRentQuote(place) : Money.FromCents(l.rentCents),
                });
            }
            if (d.agencyStreetVersion < 1) SeedStreetListings(Clock.Today.TotalDays);
        }
    }
}
