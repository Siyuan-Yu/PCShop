using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Market;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Shop
{
    public enum ShopSize
    {
        Small,
        Medium,
        Large,
    }

    [Flags]
    public enum PaymentMethods
    {
        None = 0,
        Cash = 1,
        QrCode = 2,
        SelfCheckout = 4,
    }

    /// <summary>顾客这一单实际的付款方式。</summary>
    public enum PayChannel
    {
        Cash,
        QrCode,
        SelfCheckout,
    }

    public enum CustomerIntent
    {
        Retail,
        Build,
        Goods,
    }

    public enum CustomerState
    {
        Browsing,
        WaitingCheckout,
        Paid,
        Left,
    }

    public enum LeaveReason
    {
        None,
        Impatient,
        NoCash,
        ShopClosed,
        NoStock,
        TooExpensive,
        OrderPlaced,
        MealWaitTimeout,
        MenuUnavailable,
        OverBudget,
        NoTable,
    }

    /// <summary>一天营业结束时的小结（给“昨日营业”提示用）。</summary>
    public sealed class DayReport
    {
        public GameDate Date;
        public int Customers;
        public int Paid;
        public Money Revenue;
        public int Orders;
        public int LostTooExpensive;
        public int LostImpatient;
        public int LostNoStock;
        public int LostNoCash;
        public int LostClosed;
        public int LostNoTable;
        public int Reservations;

        public int Lost => LostNoTable + LostTooExpensive + LostImpatient + LostNoStock + LostNoCash + LostClosed;
    }

    public sealed class ShopCustomer
    {
        public string PersonId, VisitId;
        public bool CountedBrandVisit;
        public int Id { get; }
        public CustomerIntent Intent { get; }
        public PartCategory DesiredCategory { get; }
        public int BuildTier { get; }

        /// <summary>散件顾客点名要的型号（想要的品类 + 档次）；货架上有就拿这款，没有才挑同类别的。</summary>
        public PartDef DesiredPart => PartCatalog.Find(DesiredCategory, BuildTier);
        public GameTimestamp ArrivedAt { get; }
        public GameTimestamp ReadyAt { get; }
        internal long BrowseStartedMinute = -1;
        public bool CarriesCash { get; }

        /// <summary>结账时用的付款方式（结账后才有值）。</summary>
        public PayChannel PaidWith { get; internal set; }
        public bool PaidByPlayer { get; internal set; }

        public CustomerState State { get; internal set; }
        public LeaveReason Reason { get; internal set; }
        public GameTimestamp WaitingSince { get; internal set; }
        internal double CheckoutStartedSeconds = double.NaN;
        internal int EmployeeCheckoutMinutesWorked;

        /// <summary>挑中的货（排队时已从货架上拿下）。</summary>
        public PartDef Item { get; internal set; }

        /// <summary>顺手挑了一件杂货（礼品 id）；没有就是 null。杂货和配件不会同时拿。</summary>
        public string GoodsId { get; internal set; }
        public int ResaleId { get; internal set; }
        public string ResaleName { get; internal set; }
        public string RetailInterestSeries;
        public long RetailBudgetCents;
        internal bool RetailPreferenceAssigned;
        public long StreetQuoteCents { get; internal set; }
        public bool StreetCompanion { get; internal set; }
        public string ReferralProductId { get; internal set; }
        public string ReferredBy { get; internal set; }
        public string ReferrerName { get; internal set; }
        public bool FriendReturn { get; internal set; }
        public bool RepairVisit { get; internal set; }
        internal bool ReferralReserved;
        internal bool StoryReferral, ReferralStockReturned;
        public bool Neighborhood { get; internal set; }
        public int GoodsExpiryDay = -1;
        public bool GoodsChilled;

        public Money Spend { get; internal set; }
        public Money MemberDiscount { get; internal set; }
        public bool FromDisplay { get; internal set; }
        public int? PickupShelfIndex { get; internal set; }

        /// <summary>从展示台上直接抱走的整机档次；-1 表示不是买展示机。</summary>
        public int DisplayTier { get; internal set; } = -1;

        /// <summary>排队时手里拿的东西的名字（配件或整机）。</summary>
        public string ItemName => ResaleId>0?ResaleName:DisplayTier >= 0 ? PartCatalog.TierName(DisplayTier) + "整机" : GoodsId != null ? Gifts.Get(GoodsId)?.Name : Item?.Name;

        internal ShopCustomer(int id, CustomerIntent intent, PartCategory category, int buildTier,
            GameTimestamp arrivedAt, GameTimestamp readyAt, bool carriesCash)
        {
            Id = id;
            Intent = intent;
            DesiredCategory = category;
            BuildTier = buildTier;
            ArrivedAt = arrivedAt;
            ReadyAt = readyAt;
            CarriesCash = carriesCash;
            State = CustomerState.Browsing;
        }
    }

    /// <summary>装机订单：顾客下单后离开，玩家装好后自动交付收款；超过期限顾客取消。</summary>
    public sealed class BuildOrder
    {
        public int Id { get; }
        public int Tier { get; }
        public Money Price { get; }
        public GameTimestamp PlacedAt { get; }
        public GameTimestamp DueAt { get; }
        public string ContractId;
        public bool CompanyBuildPackage;
        public string ProductName => CompanyBuildPackage ? "自有装机套餐" : PartCatalog.TierName(Tier) + "整机";
        public bool PartsReserved;
        internal int ReservedPartMask;
        private static readonly int FullKitMask = PartCatalog.Categories.Aggregate(0, (mask, category) => mask | (1 << (int)category));
        public int Mistakes;
        public int EmployeeMinutesLeft;
        internal int EmployeeAssemblyAptitude;

        public double ReputationReward => ContractId == null ? ShopSimulation.BuildOrderReputation : 0;

        public BuildOrder(int id, int tier, Money price, GameTimestamp placedAt, GameTimestamp dueAt)
        {
            Id = id;
            Tier = tier;
            Price = price;
            PlacedAt = placedAt;
            DueAt = dueAt;
        }

        public static Money LaborFee(int tier) => Money.FromYuan(tier == 0 ? 150 : tier == 1 ? 220 : 320);

        public bool HasReservedPart(PartDef part) =>
            part.Tier == Tier && PartCatalog.Find(part.Category, Tier).Id == part.Id &&
            (PartsReserved || (ReservedPartMask & (1 << (int)part.Category)) != 0);

        public IEnumerable<PartDef> ReservedParts => PartCatalog.BuildList(Tier).Where(HasReservedPart);

        internal void HoldPart(PartDef part)
        {
            int bit = 1 << (int)part.Category;
            ReservedPartMask |= bit;
            PartsReserved = ReservedPartMask == FullKitMask;
        }
    }

    /// <summary>营业参数。数值均为占位，等原型试玩后平衡。</summary>
    public sealed class ShopSettings
    {
        public const double MinMarkup = .9;
        public const double MaxMarkup = 3.0;
        internal const double BaseFootfallMultiplier = 3.0;
        /// <summary>地段、面积及营业加成均为 1 时，高峰时段每小时进店人数。</summary>
        public double BaseCustomersPerHour = 2 * BaseFootfallMultiplier;

        public double WeekendMultiplier = 1.5;
        /// <summary>逛店时间（游戏分钟）。1 倍速下 1 游戏分钟只有 0.25 秒，给顾客留够走到货架、拿货的时间。</summary>
        public int MinBrowseMinutes = 8;
        public int MaxBrowseMinutes = 25;

        /// <summary>排队等结账超过这么多分钟就走。</summary>
        public int PatienceMinutes = 40;

        /// <summary>顾客身上带现金的概率；只收现金时，没带的人挑完就走。</summary>
        public double CashCarryChance = 0.8;

        /// <summary>进店顾客里想装整机的比例（展示台空着时）。</summary>
        public double BuildOrderChance = 0.06;
        internal bool CompanyBuildProduct;
        public int BuildOrdersStartDay;

        /// <summary>展示台上每摆一台整机，想装整机的顾客比例多这么多倍（曝光度）。</summary>
        public double DisplayExposurePerPc = 0.5;

        public const int DefaultBuildOrderDueDays = 4;
        public int BuildOrderDueDays = DefaultBuildOrderDueDays;

        public int CheckoutMinutesCash = 2;
        public int CheckoutMinutesQr = 1;

        /// <summary>零售顾客逛店时，顺手看一眼杂货架的概率（只有杂货架上有货才算）。他们是来买电脑配件的，所以很低。</summary>
        public double GoodsImpulseChance = 0.08;

        /// <summary>想买的配件没货时，改看杂货架的概率。</summary>
        public double GoodsFallbackChance = 0.2;

        /// <summary>杂货的“愿买概率”要再乘这个系数：来买配件的人，多半不买别的。</summary>
        public double GoodsBuyFactor = 0.5;

        /// <summary>每小时客流系数（0~23 点）。营业时间由店主决定，夜里几乎没人。</summary>
        public double[] HourFactors =
        {
            0.01, 0.01, 0.01, 0.01, 0.01, 0.02, 0.05, 0.15,
            0.35, 0.6, 0.9, 1.0, 1.0, 0.9, 0.85, 0.9,
            1.0, 1.0, 1.0, 0.9, 0.7, 0.4, 0.15, 0.05,
        };

        /// <summary>展示台能摆几台整机（店中间的展示桌，每张两台）。</summary>
        public static int DisplaySlots(ShopSize size)
        {
            switch (size)
            {
                case ShopSize.Medium: return 4;
                case ShopSize.Large: return 8;
                default: return 2;
            }
        }

        public static double SizeFactor(ShopSize size)
        {
            switch (size)
            {
                case ShopSize.Medium: return 1.6;
                case ShopSize.Large: return 2.5;
                default: return 1.0;
            }
        }

        /// <summary>库存容量（格）。</summary>
        public static double Capacity(ShopSize size)
        {
            return double.MaxValue;
        }

        /// <summary>离地铁站越远客流越低：最近为 1，最远为 0.4。</summary>
        public static double LocationFactor(double distanceToStation, double maxDistance)
        {
            if (maxDistance <= 0) return 1.0;
            double t = Math.Max(0, Math.Min(1, distanceToStation / maxDistance));
            return 1.0 - 0.6 * t;
        }

        /// <summary>按加价倍率算顾客愿意买的概率（加价越高越低）。</summary>
        public static double BuyChance(double markup)
        {
            return Math.Max(0, Math.Min(0.97, 0.95 - (markup - 1.0) * 1.6));
        }
    }

    /// <summary>
    /// 一家店的营业模拟：按世界时钟逐分钟生成顾客。
    /// 散件顾客挑货（从货架拿下）后排队等结账，结账（玩家点击或员工）后才入账；
    /// 等太久、付不了钱或嫌贵就离开，拿下的货放回货架。
    /// 装机顾客下订单后离开，由玩家装好交付。没人值守时关门。
    /// </summary>
    public sealed partial class ShopSimulation : IDisposable
    {
        /// <summary>知名度涨幅：每笔散件成交、每单整机交付。数值偏小，让知名度要经营大半年才满。</summary>
        public const double SaleAwarenessGain = 0.012;
        public const double BuildAwarenessGain = 0.4;
        public const double BuildOrderReputation = 0.2;
        public const double CustomerBuildCancellationReputationLoss = 1;
        public const double CustomerBuildOverdueReputationLoss = 2;

        /// <summary>知名度每天自然衰减，不经营就会掉。</summary>
        public const double DailyReputationRetention = 0.998;

        public const string SalesCategory = "零售";
        public const string BuildCategory = "装机";
        public const int DisplayPremiumPercent = 10;

        public static Money DisplaySalePrice(Money price) => price.Scale(1 + DisplayPremiumPercent / 100.0);

        private readonly GameClock _clock;
        private readonly Ledger _ledger;
        private readonly HardwareMarket _market;
        private readonly List<ShopCustomer> _active = new List<ShopCustomer>();
        private readonly List<ShopVisitDetail> _completedVisits = new List<ShopVisitDetail>();
        private readonly List<ShopCustomer> _queue = new List<ShopCustomer>();
        private readonly List<BuildOrder> _orders = new List<BuildOrder>();
        private int _nextCustomerBuildOrderDay;
        private int _nextCustomerId = 1;
        private double _reputation;
        private double _markup = 1.15;

        public string ShopId { get; private set; }
        internal void SetShopId(string shopId) => ShopId = shopId;
        public ShopSettings Settings { get; }
        public GameRandom Random { get; }
        public Stock Stock { get; }
        public ShopSize Size { get; set; }
        public double LocationFactor { get; set; } = 1.0;
        public Func<double> CompetitionFactorOf;
        internal Func<GameTimestamp, bool> RetailDemandSharedByMarket;

        /// <summary>招牌灯箱之类的升级带来的客流倍数。</summary>
        public double TrafficMultiplier { get; set; } = 1.0;
        public double CityRetailDemandMultiplier { get; set; } = 1.0;
        public Func<ShopCustomer, string> RetailInterestOf;
        public Func<string, bool> CustomRetailSelection;
        public Func<ShopCustomer, long> RetailBudgetOf;
        public Func<double> RetailTemperature;

        private ShopSimulation _reputationOwner;
        public const double NeutralShopReputation = 50;
        public const double OwnerOnSiteBonus = .20;
        public const double PaidPromotionBonus = .20;
        internal Func<bool> OwnerOnSiteOf;
        internal Func<long> PaidPromotionUntilOf;
        public bool OwnerOnSite => OwnerOnSiteOf?.Invoke() ?? PlayerPresent;
        public double OwnerTrafficMultiplier => OwnerOnSite ? 1 + OwnerOnSiteBonus : 1;
        public double Awareness { get; private set; }
        public double ShopReputation { get; private set; } = NeutralShopReputation;
        public long PaidPromotionUntil => PaidPromotionUntilOf?.Invoke() ?? 0;
        private double PaidStandingMultiplier => PaidPromotionUntil > 0 ? 1 + PaidPromotionBonus : 1;
        public double EffectiveShopAwareness => Awareness * PaidStandingMultiplier;
        public double EffectiveShopReputation => ShopReputation * PaidStandingMultiplier * (OwnerOnSite ? 1 + OwnerOnSiteBonus : 1);
        public double StandingArrivalMultiplier => (1 + EffectiveShopAwareness / 100.0) * OwnerTrafficMultiplier;

        /// <summary>原有的共用知名度用于解锁。变动同时计入发生业务的门店，客流读取该店的知名度。</summary>
        public double Reputation
        {
            get => _reputationOwner != null ? _reputationOwner.Reputation : _reputation;
            set
            {
                var owner = _reputationOwner ?? this;
                Awareness = ClampStanding(Awareness + (value - owner._reputation));
                owner.RestoreBusinessAwareness(value);
            }
        }

        /// <summary>这家店的知名度跟 main 共用（开第二家店时用）。</summary>
        public void ShareReputationWith(ShopSimulation main) => _reputationOwner = main == this ? null : main;
        private static double ClampStanding(double value) => Math.Max(0, value);
        internal void RestoreBusinessAwareness(double value) => _reputation = ClampStanding(value);
        internal void RestoreShopStanding(double awareness, double reputation)
        {
            Awareness = ClampStanding(awareness);
            ShopReputation = ClampStanding(reputation);
        }
        internal void AdjustShopReputation(double delta) => ShopReputation = ClampStanding(ShopReputation + delta);
        internal void AdjustShopAwareness(double delta) => Awareness = ClampStanding(Awareness + delta);
        internal void AdjustPersonalReputation(double delta) =>
            (_reputationOwner ?? this).RestoreBusinessAwareness(Reputation + delta);

        /// <summary>售价 = 市场价 × 加价倍率。范围 0.9~3.0。</summary>
        public double Markup
        {
            get => _markup;
            set => _markup = Math.Max(ShopSettings.MinMarkup, Math.Min(ShopSettings.MaxMarkup, value));
        }

        private readonly Dictionary<string, double> _partMarkups = new Dictionary<string, double>();

        /// <summary>单独定过价的配件（配件 id → 加价倍率）；没单独定的跟全局加价。</summary>
        public IReadOnlyDictionary<string, double> PartMarkups => _partMarkups;

        public bool HasPartMarkup(PartDef part) => _partMarkups.ContainsKey(part.Id);

        /// <summary>这件配件现在用的加价倍率。</summary>
        public double MarkupOf(PartDef part) => _partMarkups.TryGetValue(part.Id, out double m) ? m : _markup;

        /// <summary>给一件配件单独定价；null = 恢复跟随全局加价。</summary>
        public void SetPartMarkup(PartDef part, double? markup)
        {
            ClearFixedPartPrices(part);
            if (markup == null) _partMarkups.Remove(part.Id);
            else _partMarkups[part.Id] = Math.Max(ShopSettings.MinMarkup, Math.Min(ShopSettings.MaxMarkup, markup.Value));
        }

        // ---------- 杂货 ----------

        // ---------- 货架 ----------

        private Dictionary<string, double> _shelfKg;

        /// <summary>
        /// 每类货的货架总载重（千克，会话按摆放更新）。设了以后顾客只买货架上摆着的：
        /// 某类货没有货架就买不到。没设（null，单元测试里）= 后仓的货都能买。
        /// </summary>
        private IReadOnlyDictionary<string,int> _shelfItemLimits;
        private Dictionary<string, (int index, double kg, int items, bool display)[]> _shelfSlots;
        public void SetShelfCapacity(IReadOnlyDictionary<string, double> kgByKind,IReadOnlyDictionary<string,int> itemLimits=null,
            IReadOnlyList<(int index, string kind, double kg, int items, bool display)> slots = null)
        {
            _shelfItemLimits=itemLimits;
            _shelfSlots = slots?.GroupBy(s => s.kind).ToDictionary(g => g.Key,
                g => g.OrderByDescending(s => s.display).Select(s => (s.index, s.kg, s.items, s.display)).ToArray());
            _shelfKg = kgByKind == null ? null : new Dictionary<string, double>(kgByKind.Count);
            if (kgByKind != null)
                foreach (var kv in kgByKind) _shelfKg[kv.Key] = kv.Value;
        }

        public bool ShelvesManaged => _shelfKg != null;

        /// <summary>这类货的货架总载重（千克）。</summary>
        public double ShelfCapacityOf(ShelfKind kind)
        {
            if (_shelfKg == null) return double.PositiveInfinity;
            return _shelfKg.TryGetValue(kind.Id, out double kg) ? kg : 0;
        }

        internal int? ShelfItemLimitOf(ShelfKind kind) =>
            _shelfItemLimits != null && _shelfItemLimits.TryGetValue(kind.Id, out int limit) ? limit : (int?)null;

        /// <summary>这类货现在在货架上摆着哪些（后仓里没摆上去的不算）。</summary>
        public ShelfFill ShelfFillAt(int layoutIndex, ShelfKind kind)
        {
            if (kind == null || _shelfSlots == null || !_shelfSlots.TryGetValue(kind.Id,out var slots)) return null;
            int index = Array.FindIndex(slots,s=>s.index==layoutIndex);
            return index < 0 ? null : AllocateShelfSlots(kind,slots)[index];
        }

        public Dictionary<int, ShelfFill> ShelfFillsByIndex(ShelfKind kind)
        {
            var byIndex = new Dictionary<int, ShelfFill>();
            if (_shelfSlots == null || !_shelfSlots.TryGetValue(kind.Id, out var slots)) return byIndex;
            var fills = AllocateShelfSlots(kind, slots);
            for (int i = 0; i < fills.Length; i++) byIndex.Add(slots[i].index, fills[i]);
            return byIndex;
        }

        private ShelfFill[] AllocateShelfSlots(ShelfKind kind, (int index, double kg, int items, bool display)[] slots)
        {
            var fills = slots.Select(s=>new ShelfFill(kind,s.kg,s.items)).ToArray();
            if (kind.Id == "secondhand") FillResaleShelves(fills);
            else ShelfPlanner.FillShelves(Stock,kind,fills);
            return fills;
        }

        private (int? ShelfIndex, bool FromDisplay) PickShelfSource(ShelfKind kind, Func<ShelfFill, int> units)
        {
            if (kind == null || _shelfSlots == null || !_shelfSlots.TryGetValue(kind.Id, out var slots)
                || !slots.Any(slot => slot.display)) return default;

            var counts = AllocateShelfSlots(kind, slots).Select(units).ToArray();
            int total = counts.Sum();
            if (total == 0) return default;

            // 同款商品同时摆在多个陈列位时，按各处实际陈列的件数选拿货位置。
            int pick = counts.Count(count => count > 0) > 1 ? Random.Next(0, total) : 0;
            for (int i = 0; i < slots.Length; i++)
            {
                pick -= counts[i];
                if (pick < 0) return (slots[i].index, slots[i].display);
            }
            return default;
        }

        internal (int? ShelfIndex, bool FromDisplay) GoodsPickup(string id) =>
            PickShelfSource(ShelfKinds.ForGift(id), fill => fill.GoodsCount(id));

        public ShelfFill ShelfFillOf(ShelfKind kind)
        {
            if (kind == null) return new ShelfFill(null,0,0);
            int limit = ShelfItemLimitOf(kind) ?? int.MaxValue;
            if (_shelfSlots != null && _shelfSlots.TryGetValue(kind.Id,out var slots) && slots.Length > 1)
            {
                var fills = AllocateShelfSlots(kind,slots);
                var combined = new ShelfFill(kind,ShelfCapacityOf(kind),limit) { UsedKg = fills.Sum(f=>f.UsedKg) };
                foreach (var group in fills.SelectMany(f=>f.Parts).GroupBy(l=>l.Part))
                    combined.Parts.Add(new StockLine(group.Key,group.Sum(l=>l.Count)));
                foreach (var group in fills.SelectMany(f=>f.Goods).GroupBy(l=>l.Key))
                    combined.Goods.Add(new KeyValuePair<string,int>(group.Key,group.Sum(l=>l.Value)));
                combined.Resale.AddRange(fills.SelectMany(f=>f.Resale));
                return combined;
            }
            if (kind.Id != "secondhand") return ShelfPlanner.Fill(Stock,kind,ShelfCapacityOf(kind),limit);
            var resale = new ShelfFill(kind,ShelfCapacityOf(kind),limit);
            FillResaleShelves(new[]{resale});
            return resale;
        }

        public ShelfFill ShelfFillOf(PartCategory cat) => ShelfFillOf(ShelfKinds.ForCategory(cat));

        /// <summary>货架上摆着的所有杂货（各类杂货架加起来）。</summary>
        public List<KeyValuePair<string, int>> GoodsOnShelves()
        {
            var list = new List<KeyValuePair<string, int>>();
            foreach (ShelfKind k in ShelfKinds.GoodsKinds) list.AddRange(ShelfFillOf(k).Goods);
            return list;
        }

        /// <summary>某种配件在货架上摆着几件。</summary>
        public int OnShelf(PartDef part) => ShelfFillOf(part.Category).PartCount(part);

        public int OnShelfGoods(string giftId)
        {
            ShelfKind k = ShelfKinds.ForGift(giftId);
            return k == null ? 0 : ShelfFillOf(k).GoodsCount(giftId);
        }

        private static string GoodsKey(string id) => "g:" + id;

        public bool HasGoodsMarkup(string id) => _partMarkups.ContainsKey(GoodsKey(id));

        public double MarkupOfGoods(string id) => _fixedSalePrices.TryGetValue("g:"+id,out var fixedPrice)&&GoodsReferencePrice(id)>0?fixedPrice/GoodsReferencePrice(id):_partMarkups.TryGetValue(GoodsKey(id), out double m) ? m : _markup;

        public void SetGoodsMarkup(string id, double? markup)
        {
            _fixedSalePrices.Remove("g:"+id);
            if (markup == null) _partMarkups.Remove(GoodsKey(id));
            else _partMarkups[GoodsKey(id)] = Math.Max(ShopSettings.MinMarkup, Math.Min(ShopSettings.MaxMarkup, markup.Value));
        }

        /// <summary>杂货现在的售价 = 进价（礼品标价）× 加价倍率。</summary>
        public Money GoodsPriceOf(string id) => GoodsPriceOf(id, _markup);

        public Money GoodsPriceOf(string id, double globalMarkup)
        {
            GiftDef g = Gifts.Get(id);
            if (g == null) return Money.Zero;
            double promotion = TemporaryPriceFactorOf?.Invoke(id) ?? 1;
            if(_fixedSalePrices.TryGetValue("g:"+id,out var fixedPrice))return Money.FromYuan(fixedPrice).Scale(promotion);
            double markup = _partMarkups.TryGetValue(GoodsKey(id), out double individual) ? individual : globalMarkup;
            return Money.FromYuan(Math.Max(1, (long)Math.Round(GoodsReferencePrice(id) * markup))).Scale(promotion);
        }

        public void RestorePartMarkups(IEnumerable<KeyValuePair<string, double>> items)
        {
            _partMarkups.Clear();
            if (items == null) return;
            foreach (var kv in items) _partMarkups[kv.Key] = Math.Max(ShopSettings.MinMarkup, Math.Min(ShopSettings.MaxMarkup, kv.Value));
        }

        public PaymentMethods Accepted { get; set; } = PaymentMethods.Cash;

        /// <summary>玩家是否在店里。</summary>
        public bool PlayerPresent { get; set; }

        /// <summary>员工此刻是否在岗（由会话按值班时间提供）。</summary>
        public Func<GameTimestamp, bool> EmployeeOnDuty { get; set; } = _ => false;
        public const int EmployeeCheckoutCycleMinutes = 3;
        public Func<int> EmployeeCheckoutWorkerCount;

        public IReadOnlyList<ShopCustomer> ActiveCustomers => _active;
        public Func<ShopCustomer,bool> CustomerCanBrowse;
        public Func<ShopCustomer, bool> CustomerFinishedBrowsingView;
        // A finite value is the active, unscaled clock of the shop the player is currently observing.
        // Unobserved/background simulations keep their ordinary game-time patience.
        public Func<double> CheckoutClock;
        public const double MinimumCheckoutWaitSeconds = 15;
        public IReadOnlyList<ShopCustomer> Queue => _queue;
        public string RetailKind = "computer";
        public bool IsGoodsShop => RetailKind != "computer";
        public IReadOnlyList<BuildOrder> Orders => _orders;
        public const int CustomerBuildOrderLimit = 5;
        public const int BuildOrderLimit = 12;
        public int CustomerBuildOrders => _orders.Count(order => order.ContractId == null);
        public bool CanTakeBuildOrders(int count) => count > 0 && count <= BuildOrderLimit - _orders.Count;
        public int NextOrderId { get; private set; } = 1;

        public int TodayCustomers { get; private set; }
        public int TodayLost { get; private set; }

        public IEnumerable<ShopVisitDetail> TodayVisitDetails(bool lossesOnly)
        {
            long dayStart = (long)_clock.Today.TotalDays * GameTimestamp.MinutesPerDay;
            foreach (var visit in _completedVisits)
                if (lossesOnly ? visit.CountedAsLost : visit.ArrivalMinute >= dayStart)
                    yield return visit;
            if (lossesOnly) yield break;
            foreach (var customer in _active)
                if (customer.ArrivedAt.TotalMinutes >= dayStart)
                    yield return VisitDetail(customer);
        }

        private static ShopVisitDetail VisitDetail(ShopCustomer customer, bool countedAsLost = false) => new ShopVisitDetail
        {
            CustomerId = customer.Id,
            PersonId = customer.PersonId,
            ArrivalMinute = customer.ArrivedAt.TotalMinutes,
            State = customer.State,
            Reason = customer.Reason,
            ProductName = customer.Reason == LeaveReason.OrderPlaced
                ? PartCatalog.TierName(customer.BuildTier) + "整机"
                : customer.ItemName ?? (customer.Reason == LeaveReason.NoStock && customer.Intent == CustomerIntent.Retail
                    ? customer.DesiredPart?.Name : null),
            PaidCents = customer.State == CustomerState.Paid ? customer.Spend.Cents : 0,
            CountedAsLost = countedAsLost,
        };
        public Money TodaySales { get; private set; }

        public event Action<ShopCustomer> CustomerArrived;
        public event Action<ShopCustomer> CustomerReadyToPay;
        public event Action<ShopCustomer> CustomerPaid;
        public event Action<int, string, Money> BulkSalePaid;
        public event Action<ShopCustomer> CustomerLeft;

        /// <summary>每天零点前触发一次：昨天的营业小结（当天有顾客才触发）。</summary>
        internal Action<DayReport> IncludeDiningDay;
        public event Action<DayReport> DayClosed;
        private DayReport _day = new DayReport();
        public event Action<BuildOrder> OrderPlaced;
        public event Action<BuildOrder> OrderExpired;
        public event Action<BuildOrder> OrderCompleted;
        public event Action<BuildOrder> OrderCancelled;

        public BuildOrder AddContractOrder(string contractId, int tier, Money price, GameTimestamp due)
        {
            if (tier < 0 || tier >= PartCatalog.TierCount || !price.IsPositive || due <= _clock.Now) throw new ArgumentException("合同订单参数无效");
            if (!CanTakeBuildOrders(1)) throw new InvalidOperationException("该门店的待交付装机订单已满。");
            var order = new BuildOrder(NextOrderId++, tier, price, _clock.Now, due) { ContractId = contractId };
            AddBuildOrder(order);
            return order;
        }

        public ShopSimulation(string shopId, ShopSize size, GameClock clock, Ledger ledger, HardwareMarket market,
            GameRandom random, ShopSettings settings = null)
        {
            ShopId = shopId;
            Size = size;
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            _market = market ?? throw new ArgumentNullException(nameof(market));
            Random = random ?? throw new ArgumentNullException(nameof(random));
            Settings = settings ?? new ShopSettings();
            Stock = new Stock(ShopSettings.Capacity(size));
            Stock.PartAdded += ReserveIncomingBuildPart;
            _clock.TimeAdvanced += OnTimeAdvanced;
            _clock.DayAdvanced += OnDayAdvanced;
        }

        /// <summary>装修歇业：当天不营业。</summary>
        public bool ForcedClosed { get; set; }

        /// <summary>店里还没摆好必需的设施（收银台、货架）：不能营业。</summary>
        public bool NotFitted { get; set; }

        public const int DefaultOpenMinute = 8 * 60;
        public const int DefaultCloseMinute = 22 * 60;

        /// <summary>店主定的营业时间（一天里的分钟）。开门 0、关门 1440 = 不限时，有人看店就开。关门比开门早表示过夜营业。</summary>
        public int OpenMinute { get; private set; } = DefaultOpenMinute;
        public int CloseMinute { get; private set; } = DefaultCloseMinute;

        public bool AllDay => OpenMinute == 0 && CloseMinute == 24 * 60;

        public void SetHours(int open, int close)
        {
            open = Math.Max(0, Math.Min(24 * 60 - 1, open));
            close = Math.Max(1, Math.Min(24 * 60, close));
            if (open == close) close = open + 60 > 24 * 60 ? open + 60 - 24 * 60 : open + 60;
            OpenMinute = open;
            CloseMinute = close;
        }

        public int CompetitionClosingMinutes { get; set; }
        public string CompetitionUnfeaturedProduct { get; set; }

        public bool InHours(GameTimestamp t)
        {
            int duration = CloseMinute > OpenMinute ? CloseMinute - OpenMinute : CloseMinute + 1440 - OpenMinute;
            int offset = (t.MinuteOfDay - OpenMinute + 1440) % 1440;
            return offset < duration - Math.Min(CompetitionClosingMinutes, Math.Max(0, duration - 60));
        }

        public bool TradingEnabled = true;
        public Func<GameTimestamp, double> PowerTrafficOf;
        public Func<ShopCustomer, Money> FinalSalePrice;
        public Func<string, double> TemporaryPriceFactorOf;
        public bool IsOpenAt(GameTimestamp t) => IsOpenAt(t, PlayerPresent);
        public bool IsOpenAt(GameTimestamp t, bool playerPresent) => InHours(t) && CanServeAt(t, playerPresent);
        internal bool CanServeAt(GameTimestamp t, bool playerPresent) =>
            TradingEnabled && !ForcedClosed && !NotFitted && (playerPresent || EmployeeOnDuty(t))
            && (PowerTrafficOf?.Invoke(t) ?? 1) > 0;

        public Func<GameTimestamp,bool> OpenStatusOf;
        public bool IsOpen => OpenStatusOf?.Invoke(_clock.Now)??IsOpenAt(_clock.Now);

        /// <summary>当前售价。</summary>
        public Money PriceOf(PartDef part) => PriceOf(part, _markup);

        public Money PriceOf(PartDef part, double globalMarkup)
        {
            double promotion = TemporaryPriceFactorOf?.Invoke(part.Id) ?? 1;
            if(_fixedSalePrices.TryGetValue(FixedPartKey(part),out var fixedPrice))return Money.FromYuan(fixedPrice).Scale(promotion);
            double markup = _partMarkups.TryGetValue(part.Id, out double individual) ? individual : globalMarkup;
            return Money.FromYuan((long)Math.Round(_market.PriceOf(part).Yuan * markup)).Scale(promotion);
        }

        /// <summary>同一套配件按本店当前零售价分卖的合计。</summary>
        public Money BuildPartsRetailValue(int tier)
        {
            Money total = Money.Zero;
            foreach (var part in PartCatalog.BuildList(tier)) total += PriceOf(part);
            return total;
        }

        /// <summary>整机成交价：配件分卖合计 + 20% 整机服务溢价 + 手工费。</summary>
        public Money BuildPrice(int tier) => BuildPartsRetailValue(tier).Scale(1.20) + BuildOrder.LaborFee(tier);

        /// <summary>装机订单报价：配件市场价合计 + 手工费。</summary>
        public Money QuoteBuild(int tier)
        {
            Money sum = Money.Zero;
            foreach (PartDef p in PartCatalog.BuildList(tier)) sum += _market.PriceOf(p);
            return sum + BuildOrder.LaborFee(tier);
        }

        /// <summary>当前时刻每分钟来客的期望人数。</summary>
        public double ArrivalRatePerMinute(GameTimestamp at) => ArrivalRatePerMinute(Settings, at, Size, LocationFactor,
            (CompetitionFactorOf?.Invoke() ?? 1.0) * ArrivalTrafficMultiplier * (PowerTrafficOf?.Invoke(at) ?? 1));

        public Func<double> StreetTrafficFactorOf;
        internal Func<double> FacilityTrafficFactorOf;
        internal double ArrivalTrafficMultiplier => (StreetTrafficFactorOf?.Invoke() ?? 1.0)
            * (FacilityTrafficFactorOf?.Invoke() ?? 1.0) * TrafficMultiplier
            * Math.Max(.5, Math.Min(1.5, CityRetailDemandMultiplier)) * StandingArrivalMultiplier;

        internal static double ArrivalRatePerMinute(ShopSettings settings, GameTimestamp at, ShopSize size, double location, double traffic)
        {
            double perHour = settings.BaseCustomersPerHour * settings.HourFactors[at.Hour]
                * ShopSettings.SizeFactor(size) * location * (at.Date.IsWeekend ? settings.WeekendMultiplier : 1.0);
            return Math.Max(0, Math.Min(1, perHour * traffic / 60.0));
        }

        /// <summary>
        /// 玩家给排队的顾客结账：入账，返回这次结账耗费的游戏分钟（由调用方推进时钟）。
        /// 顾客不在队列中时返回 -1。
        /// </summary>
        public int Checkout(int customerId)
        {
            ShopCustomer c = _queue.Find(x => x.Id == customerId);
            if (c == null) return -1;
            bool cash = c.CarriesCash && (Accepted & PaymentMethods.Cash) != 0;
            CompleteSale(c, playerCheckout: true);
            return cash ? Settings.CheckoutMinutesCash : Settings.CheckoutMinutesQr;
        }

        /// <summary>装这单还缺哪些配件（空列表表示配件齐了）。</summary>
        private void AddBuildOrder(BuildOrder order)
        {
            _orders.Add(order);
            foreach (var part in PartCatalog.BuildList(order.Tier)) ReserveIncomingBuildPart(part);
        }

        private void ReserveIncomingBuildPart(PartDef part)
        {
            if (_orders.Count == 0 || Stock.CountAll(part) == 0 ||
                PartCatalog.Find(part.Category, part.Tier).Id != part.Id) return;
            foreach (var order in _orders.Where(o => o.Tier == part.Tier && !o.HasReservedPart(part))
                         .OrderBy(o => o.DueAt.TotalMinutes).ThenBy(o => o.Id))
            {
                if (!Stock.TakeOne(part)) break;
                order.HoldPart(part);
            }
        }

        public List<PartDef> MissingParts(BuildOrder order) =>
            PartCatalog.BuildList(order.Tier).Where(p => !order.HasReservedPart(p)).ToList();

        /// <summary>交付装好的整机并收款。配件不齐返回 false。</summary>
        public bool CompleteBuild(int orderId, GameTimestamp? completedAt = null) =>
            CompleteBuild(orderId, completedAt ?? _clock.Now, 0, out _);

        internal bool CompleteBuild(int orderId, GameTimestamp at, double assemblyPriceBonus, out Money payment)
        {
            payment = Money.Zero;
            BuildOrder o = _orders.Find(x => x.Id == orderId);
            if (o == null || at >= o.DueAt || !o.PartsReserved) return false;
            _orders.Remove(o);
            payment = o.ContractId == null ? o.Price + o.Price.Scale(assemblyPriceBonus) : o.Price;
            string orderScope = _ledger.SalesAccountOfShop?.Invoke(ShopId) ?? ShopId;
            _ledger.Credit(at.Date, BuildCategory, payment, o.ProductName, LedgerAttribution.ForShop(ShopId, "build:" + orderScope + ":" + o.Id, "销售"));
            TodaySales += payment;
            AdjustShopAwareness(BuildAwarenessGain);
            AdjustPersonalReputation(o.ReputationReward);
            AdjustShopReputation(.5);
            OrderCompleted?.Invoke(o);
            return true;
        }

        public bool ReserveBuild(int id)
        {
            BuildOrder o = _orders.Find(x => x.Id == id);
            if (o == null || !o.PartsReserved) return false;
            return true;
        }

        public bool CancelBuild(int id)
        {
            BuildOrder o = _orders.Find(x => x.Id == id);
            if (o == null) return false;
            _orders.Remove(o);
            ReturnReservedParts(o);
            if (o.ContractId == null) AdjustShopReputation(-CustomerBuildCancellationReputationLoss);
            OrderCancelled?.Invoke(o);
            return true;
        }

        private void ReturnReservedParts(BuildOrder order)
        {
            foreach (PartDef part in order.ReservedParts)
                Stock.ForceAdd(part, 1);
            order.PartsReserved = false;
            order.ReservedPartMask = 0;
        }

        public Action<GameTimestamp> WorkMinute;
        public Func<bool> EmployeeBusy = () => false;
        private readonly List<int> _display = new List<int>();

        /// <summary>摆在展示台上的整机（档次），顾客能直接买走。</summary>
        public IReadOnlyList<int> DisplayPcs => _display;

        /// <summary>店里实际摆出来的整机展示桌数（每张两个机位）；没设置时按铺面大小。</summary>
        public int? FixedDisplayDesks { get; set; }

        public int DisplaySlots => FixedDisplayDesks.HasValue ? FixedDisplayDesks.Value * 2 : ShopSettings.DisplaySlots(Size);

        public int DisplayCount(int tier) => _display.FindAll(t => t == tier).Count;

        /// <summary>现在进店顾客里想装整机的比例：展示台上的整机越多越高。</summary>
        public bool BuildOrdersUnlocked => !IsGoodsShop && _clock.Today.TotalDays >= Settings.BuildOrdersStartDay;
        public double BuildChance => IsGoodsShop || (!BuildOrdersUnlocked && _display.Count == 0) ? 0
            : Math.Min(1.0, Settings.BuildOrderChance * (Settings.CompanyBuildProduct ? 1.25 : 1) * (1.0 + Settings.DisplayExposurePerPc * _display.Count));

        /// <summary>装一台整机摆到展示台上：从库存扣一套配件。没空位或缺配件返回 false。</summary>
        public bool AssembleForDisplay(int tier)
        {
            if (_display.Count >= DisplaySlots) return false;
            var parts = PartCatalog.BuildList(tier);
            foreach (PartDef p in parts)
                if (Stock.CountAll(p) == 0) return false;
            foreach (PartDef p in parts) Stock.TakeOne(p);
            _display.Add(tier);
            return true;
        }

        /// <summary>把展示台上的一台拆回散件放进库存。</summary>
        public bool DisassembleDisplay(int tier)
        {
            if (!_display.Remove(tier)) return false;
            foreach (PartDef p in PartCatalog.BuildList(tier)) Stock.ForceAdd(p, 1);
            return true;
        }

        public void RestoreDisplay(IEnumerable<int> tiers)
        {
            _display.Clear();
            if (tiers == null) return;
            foreach (int t in tiers)
                if (t >= 0 && t <= 2) _display.Add(t);
        }

        public void Dispose()
        {
            Stock.PartAdded -= ReserveIncomingBuildPart;
            _clock.TimeAdvanced -= OnTimeAdvanced;
            _clock.DayAdvanced -= OnDayAdvanced;
        }

        /// <summary>读档时恢复订单。</summary>
        public void RestoreOrders(IEnumerable<BuildOrder> orders, int nextOrderId)
        {
            _orders.Clear();
            _orders.AddRange(orders);
            if (!BuildOrdersUnlocked)
                for (int i = _orders.Count - 1; i >= 0; i--)
                {
                    var order = _orders[i];
                    if (!string.IsNullOrEmpty(order.ContractId)) continue;
                    _orders.RemoveAt(i);
                    ReturnReservedParts(order);
                }
            foreach (var part in _orders.Select(o => o.Tier).Distinct().ToArray().SelectMany(PartCatalog.BuildList))
                ReserveIncomingBuildPart(part);
            NextOrderId = nextOrderId;
            _nextCustomerBuildOrderDay = _orders.Where(o => o.ContractId == null)
                .Select(o => o.PlacedAt.Date.TotalDays + 1).DefaultIfEmpty(0).Max();
        }

        private void OnDayAdvanced(GameDate previous, GameDate today)
        {
            var boardingRevenue = Money.Zero;
            if (RetailKind == PetShopCatalog.ShopKind && ShopId != null)
            {
                string accountId = _ledger.SalesAccountOfShop?.Invoke(ShopId);
                foreach (var entry in _ledger.Entries)
                    if (entry.Date == previous && entry.Category == FinanceReport.PetBoardingCategory
                        && FinanceReport.IsShopSale(entry, ShopId, accountId))
                        boardingRevenue += entry.Amount;
            }
            _day.Date = previous;
            _day.Customers = TodayCustomers;
            _day.Revenue = TodaySales + boardingRevenue;
            if (RetailKind == "restaurant") IncludeDiningDay?.Invoke(_day);
            if (_day.Customers > 0 || _day.Revenue.IsPositive || _day.Lost > 0)
            {
                DayClosed?.Invoke(_day);
            }
            CloseWeeklyDay(previous);
            _day = new DayReport();
            TodayCustomers = 0;
            TodayLost = 0;
            TodaySales = Money.Zero;
            _completedVisits.Clear();
            Awareness *= DailyReputationRetention;
            if (_reputationOwner == null) _reputation *= DailyReputationRetention;
        }

        private void OnTimeAdvanced(GameTimestamp from, GameTimestamp to)
        {
            for (long m = from.TotalMinutes; m < to.TotalMinutes; m++)
                StepMinute(new GameTimestamp(m));
            ExpireOrders(to);
        }

        private double _arrivalCredit, _arrivalThreshold = 1;

        private void StepMinute(GameTimestamp now)
        {
            ExpireOrders(now);

            bool inHours = InHours(now);
            if (!inHours && _active.Count == 0) return;
            if (!CanServeAt(now, PlayerPresent))
            {
                if (_active.Count > 0) CloseAll();
                return;
            }

            if (inHours) _weeklyOpened = true;
            WorkMinute?.Invoke(now);

            double arrivalRate = inHours ? ArrivalRatePerMinute(now) : 0;
            if (arrivalRate > 0)
            {
                _arrivalCredit += arrivalRate;
                if (_arrivalCredit >= _arrivalThreshold)
                {
                    // Jitter the next arrival, while carrying the fractional demand forward.
                    _arrivalCredit -= 1;
                    _arrivalThreshold = Random.Range(.65, 1.35);
                    Spawn(now);
                }
            }

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                ShopCustomer c = _active[i];
                if (c.State == CustomerState.Browsing)
                {
                    if (CustomerCanBrowse?.Invoke(c) == false)
                    {
                        if (!inHours) Leave(c, LeaveReason.ShopClosed);
                    }
                    else
                    {
                        if (c.BrowseStartedMinute < 0) c.BrowseStartedMinute = now.TotalMinutes;
                        long browseMinutes = Math.Max(1, c.ArrivedAt.MinutesUntil(c.ReadyAt));
                        if (now.TotalMinutes - c.BrowseStartedMinute >= browseMinutes
                            && CustomerFinishedBrowsingView?.Invoke(c) != false)
                            Decide(c, now);
                    }
                }
                else if (c.State == CustomerState.WaitingCheckout &&
                         c.WaitingSince.MinutesUntil(now) >= Settings.PatienceMinutes && CheckoutPatienceElapsed(c))
                    Leave(c, LeaveReason.Impatient);
            }

            // 自助结账平台：每分钟自动给排头的顾客结一单，不用点（仍然需要有人在店里营业）。
            if ((Accepted & PaymentMethods.SelfCheckout) != 0 && _queue.Count > 0)
                CompleteSale(_queue[0], true);
            else if (_queue.Count > 0 && EmployeeOnDuty(now) && !EmployeeBusy())
            {
                int workers = EmployeeCheckoutWorkerCount?.Invoke() ?? 1;
                int queueIndex = 0;
                // 每名在岗员工每分钟处理一位顾客。同一分钟内，新补到队首的顾客不会抢用已经结完一单的员工。
                for (int worker = 0; worker < workers && queueIndex < _queue.Count; worker++)
                {
                    var customer = _queue[queueIndex];
                    if (++customer.EmployeeCheckoutMinutesWorked >= EmployeeCheckoutCycleMinutes) CompleteSale(customer);
                    else queueIndex++;
                }
            }
        }

        internal void Spawn(GameTimestamp now)
        {
            bool build = Random.Chance(BuildChance);
            if (!build && !IsGoodsShop && RetailDemandSharedByMarket?.Invoke(now) == true && Random.Chance(.45)) return;
            PartCategory cat = PartCatalog.Categories[Random.Next(0, PartCatalog.Categories.Length)];
            int tier = PickTier();
            int browse = Random.Next(Settings.MinBrowseMinutes, Settings.MaxBrowseMinutes + 1);
            bool cash = Random.Chance(Settings.CashCarryChance);
            var c = new ShopCustomer(_nextCustomerId++, IsGoodsShop ? CustomerIntent.Goods : build ? CustomerIntent.Build : CustomerIntent.Retail,
                cat, tier, now, now.AddMinutes(browse), cash);
            _active.Add(c);
            TodayCustomers++;
            CustomerArrived?.Invoke(c);
        }

        internal void ArriveReferral(PartDef part, string goodsId, long budgetCents, bool reserved,
            string personId = null, bool storyReferral = false, bool neighborhood = false, long streetQuote = 0, bool streetCompanion = false,
            string referredBy = null, string referrerName = null, bool friendReturn = false, bool repairVisit = false)
        {
            var now = _clock.Now;
            var customer = new ShopCustomer(_nextCustomerId++, goodsId == null ? CustomerIntent.Retail : CustomerIntent.Goods,
                part?.Category ?? PartCatalog.Categories[0], 0, now, now.AddMinutes(3), true)
            {
                PersonId = personId,
                RepairVisit = repairVisit, ReferredBy = referredBy, ReferrerName = referrerName, FriendReturn = friendReturn && !string.IsNullOrEmpty(referredBy),
                StoryReferral = storyReferral, Neighborhood = neighborhood, StreetQuoteCents = streetQuote, StreetCompanion = streetCompanion,
                ReferralProductId = part?.Id ?? goodsId, ReferralReserved = reserved,
                RetailBudgetCents = budgetCents,
            };
            _active.Add(customer);
            TodayCustomers++;
            CustomerArrived?.Invoke(customer);
        }

        internal void ArriveReturningCustomer(string personId)
        {
            var now = _clock.Now;
            var c = new ShopCustomer(_nextCustomerId++, IsGoodsShop ? CustomerIntent.Goods : CustomerIntent.Retail, PartCatalog.Categories[Random.Next(0, PartCatalog.Categories.Length)], 0, now, now.AddMinutes(3), true) { PersonId = personId };
            _active.Add(c); TodayCustomers++; CustomerArrived?.Invoke(c);
        }

        private void DecideReferral(ShopCustomer customer, GameTimestamp now)
        {
            string id = customer.ReferralProductId;
            PartDef part = PartCatalog.Exists(id) ? PartCatalog.Get(id) : null;
            string goodsId = part == null ? id : null;
            bool reserved = customer.ReferralReserved;
            Money price = goodsId == null ? PriceOf(part) : GoodsPriceOf(goodsId);
            bool available = reserved || (goodsId == null
                ? ShelfFillOf(part.Category).Parts.Any(line => line.Part == part && line.Count > 0)
                : OnShelfGoods(goodsId) > 0);
            var source = !available || reserved ? default : goodsId == null
                ? PickShelfSource(ShelfKinds.ForCategory(part.Category), fill => fill.PartCount(part))
                : GoodsPickup(goodsId);
            if (source.FromDisplay) price = DisplaySalePrice(price);
            if (customer.StreetQuoteCents > 0 && price.Cents > customer.StreetQuoteCents)
                price = Money.FromCents(customer.StreetQuoteCents);
            double intent = goodsId == null ? PartPurchaseIntentAtPrice(part, price)
                : GoodsPurchaseIntentAtPrice(goodsId, price);
            bool withinBudget = RetailBudgetCovers(price, customer.RetailBudgetCents);
            // A returning referral has already picked the item. Stock, budget and checkout still apply.
            if (!available || !withinBudget || (!customer.Neighborhood && !customer.FriendReturn
                && !Random.Chance(Math.Min(1, intent + (reserved ? .18 : .08)))))
            {
                Leave(customer, !available ? LeaveReason.NoStock
                    : !withinBudget ? LeaveReason.OverBudget : LeaveReason.TooExpensive, productId: id);
                return;
            }
            if (goodsId != null)
            {
                customer.GoodsExpiryDay = Stock.GoodsExpiry(goodsId);
                customer.GoodsChilled = Stock.GoodsChilled(goodsId);
            }
            if (!reserved)
            {
                bool removed = goodsId == null ? Stock.TryRemove(part, 1) : Stock.TryRemoveGoods(goodsId, 1);
                if (!removed) { Leave(customer, LeaveReason.NoStock, productId: id); return; }
            }
            customer.Item = part;
            customer.ReferralReserved = false;
            customer.GoodsId = goodsId;
            customer.Spend = price;
            customer.FromDisplay = source.FromDisplay;
            customer.PickupShelfIndex = source.ShelfIndex;
            customer.State = CustomerState.WaitingCheckout;
            customer.WaitingSince = now;
            customer.CheckoutStartedSeconds = CheckoutClock?.Invoke() ?? double.NaN;
            _queue.Add(customer);
            CustomerReadyToPay?.Invoke(customer);
        }

        internal void RecordOffsiteSales(Money revenue) => TodaySales += revenue;

        internal void RecordBulkSale(string itemName, int count, Money total, string orderName = "学生团购")
        {
            _ledger.Credit(_clock.Today, SalesCategory, total, $"{orderName} · {itemName} ×{count}",
                LedgerAttribution.ForShop(ShopId, transactionKind: "销售"));
            TodaySales += total;
            TodayCustomers++;
            _day.Paid++;
            _completedVisits.Add(new ShopVisitDetail { CustomerId = _nextCustomerId++,
                ProductName = itemName + " ×" + count, PaidCents = total.Cents,
                ArrivalMinute = _clock.Now.TotalMinutes, State = CustomerState.Paid });
            BulkSalePaid?.Invoke(_nextCustomerId - 1, itemName + " ×" + count, total);
            AdjustShopAwareness(1);
            AdjustShopReputation(.12);
        }
        private bool CheckoutPatienceElapsed(ShopCustomer customer)
        {
            double seconds=CheckoutClock?.Invoke()??double.NaN;
            if(double.IsNaN(seconds))return true;
            if(double.IsNaN(customer.CheckoutStartedSeconds))customer.CheckoutStartedSeconds=seconds;
            return seconds-customer.CheckoutStartedSeconds+1e-8>=MinimumCheckoutWaitSeconds;
        }
        public double? CheckoutElapsedSeconds(ShopCustomer customer)
        {
            double seconds=CheckoutClock?.Invoke()??double.NaN;
            return double.IsNaN(seconds)||double.IsNaN(customer.CheckoutStartedSeconds)?(double?)null:Math.Max(0,seconds-customer.CheckoutStartedSeconds);
        }

        private int PickTier()
        {
            double r = Random.NextDouble();
            return r < 0.55 ? 0 : r < 0.9 ? 1 : 2;
        }

        private void Decide(ShopCustomer c, GameTimestamp now)
        {
            if (!string.IsNullOrEmpty(c.ReferralProductId)) { DecideReferral(c, now); return; }
            if(RetailKind=="secondhand"){DecideResale(c,now);return;}
            bool browseComputer=IsGoodsShop && (_display.Count>0 || PartCatalog.Categories.Any(cat=>ShelfFillOf(cat).Total>0))
                && (!GoodsOnSale || Random.Chance(.2));
            if (IsGoodsShop && !browseComputer)
            {
                if (TryTakeGoods(c, now)) return;
                Leave(c, GoodsOnSale ? LeaveReason.TooExpensive : LeaveReason.NoStock);
                return;
            }
            if(browseComputer && _display.Count>0 && Random.Chance(AssistedPurchaseIntent(ShopSettings.BuyChance(_markup))) && TryTakeDisplay(c,now))return;
            if (c.Intent == CustomerIntent.Build)
            {
                if (!Random.Chance(AssistedPurchaseIntent(ShopSettings.BuyChance(_markup))))
                {
                    Leave(c, LeaveReason.TooExpensive);
                    return;
                }
                if (TryTakeDisplay(c, now)) return;
                if (!IsGoodsShop && now.Date.TotalDays >= Math.Max(Settings.BuildOrdersStartDay, _nextCustomerBuildOrderDay)
                    && CanTakeBuildOrders(1) && CustomerBuildOrders < CustomerBuildOrderLimit)
                {
                    bool companyPackage = Settings.CompanyBuildProduct && c.BuildTier == 1;
                    Money price = BuildPrice(c.BuildTier) + (companyPackage ? Money.FromYuan(55) : Money.Zero);
                    var order = new BuildOrder(NextOrderId++, c.BuildTier, price, now, now.AddMinutes(Settings.BuildOrderDueDays * GameTimestamp.MinutesPerDay))
                        { CompanyBuildPackage = companyPackage };
                    AddBuildOrder(order);
                    _nextCustomerBuildOrderDay = now.Date.TotalDays + Random.Next(1, 3);
                    OrderPlaced?.Invoke(order);
                    Leave(c, LeaveReason.OrderPlaced, countAsLost: false);
                    return;
                }
                // 没到下一次委托或待交付订单已满，顾客继续浏览配件。
            }

            // 逛的时候顺手看一眼杂货架（只有少数人会买）
            if (GoodsOnSale && Random.Chance(Settings.GoodsImpulseChance) && TryTakeGoods(c, now)) return;

            if (!PickItem(c))
            {
                // 想要的配件没货：偶尔有人看看杂货架，买点别的
                if (GoodsOnSale && Random.Chance(Settings.GoodsFallbackChance) && TryTakeGoods(c, now)) return;
                AdjustShopAwareness(-.1);
                Leave(c, LeaveReason.NoStock, productId: c.DesiredPart?.Id);
                return;
            }

            double leave = 1.0 - PartPurchaseIntentAtPrice(c.Item, c.Spend);
            if (Random.Chance(leave))
            {
                string rejectedProduct = c.Item.Id;
                Stock.ForceAdd(c.Item, 1);
                c.Item = null;
                Leave(c, LeaveReason.TooExpensive, productId: rejectedProduct);
                return;
            }

            if (!CanPay(c))
            {
                Stock.ForceAdd(c.Item, 1);
                c.Item = null;
                Leave(c, LeaveReason.NoCash);
                return;
            }

            c.State = CustomerState.WaitingCheckout;
            c.WaitingSince = now;
            c.CheckoutStartedSeconds=CheckoutClock?.Invoke()??double.NaN;
            _queue.Add(c);
            CustomerReadyToPay?.Invoke(c);
        }

        /// <summary>货架上摆着杂货：顾客才有机会买杂货。</summary>
        private bool GoodsOnSale => Stock.GoodsTotal > 0 && GoodsOnShelves().Count > 0;

        /// <summary>
        /// 从杂货架上挑一件（随机一种）。配件顾客对杂货兴趣不大：愿买概率要再打折。
        /// 没看上返回 false（顾客该干嘛干嘛）；看上了但付不了钱，顾客直接走掉并返回 true。
        /// </summary>
        private bool TryTakeGoods(ShopCustomer c, GameTimestamp now)
        {
            List<KeyValuePair<string, int>> lines = GoodsOnShelves();
            if (lines.Count == 0) return false;
            bool MainProduct(string id) => CustomRetailSelection?.Invoke(id) == true || RetailShopTypes.Sells(RetailKind, id);
            var primary=lines.FindAll(l=>MainProduct(l.Key));
            if(primary.Count>0 && primary.Count<lines.Count)
                lines=Random.Chance(.8)?primary:lines.FindAll(l=>!MainProduct(l.Key));
            var groups=lines.GroupBy(l=>RetailShopTypes.GoodsKind(l.Key)).ToArray();
            var group=groups[groups.Length==1?0:Random.Next(0,groups.Length)];
            lines=group.ToList();
            bool clothing=group.Key=="clothing";
            if (group.Key == "models")
            {
                if (!c.RetailPreferenceAssigned)
                {
                    c.RetailPreferenceAssigned = true;
                    c.RetailInterestSeries = RetailInterestOf?.Invoke(c);
                    if (!ModelProducts.SeriesIds.Contains(c.RetailInterestSeries)) c.RetailInterestSeries = ModelProducts.SeriesIds[Random.Next(0, ModelProducts.SeriesIds.Length)];
                    c.RetailBudgetCents = RetailBudgetOf?.Invoke(c) ?? 0;
                    if (c.RetailBudgetCents <= 0) c.RetailBudgetCents = ModelRetailBudgets[Random.Next(0, ModelRetailBudgets.Length)];
                }
                lines = lines.FindAll(l => RetailBudgetCovers(GoodsPriceOf(l.Key), c.RetailBudgetCents, ModelBudgetFactor(l.Key)));
                if (lines.Count == 0) { Leave(c, LeaveReason.OverBudget); return true; }
                var preferred = lines.FindAll(l => Gifts.Get(l.Key)?.ModelSeries == c.RetailInterestSeries);
                if (preferred.Count > 0) lines = preferred;
            }
            if (clothing)
            {
                if (!c.RetailPreferenceAssigned)
                {
                    c.RetailPreferenceAssigned = true;
                    c.RetailBudgetCents = ClothingRetailBudgetFor(c.PersonId ?? ("visit:" + c.Id));
                }
                lines = lines.FindAll(l => RetailBudgetCovers(GoodsPriceOf(l.Key), c.RetailBudgetCents));
                if (lines.Count == 0) { Leave(c, LeaveReason.OverBudget); return true; }
            }
            string id;
            if (clothing)
            {
                // Choose the seasonal pool first so a larger off-season catalog cannot drown out demand.
                var seasonal=lines.FindAll(l=>ClothingProducts.IsInSeason(l.Key,now.TotalMinutes));
                if(Random.Chance(ClothingProducts.SeasonalCustomerShare))lines=seasonal;
                else if(seasonal.Count<lines.Count)lines=lines.FindAll(l=>!ClothingProducts.IsInSeason(l.Key,now.TotalMinutes));
                if(lines.Count==0){Leave(c,LeaveReason.NoStock);return true;}
                if (CompetitionUnfeaturedProduct != null && lines.Any(line => line.Key != CompetitionUnfeaturedProduct))
                    lines.RemoveAll(line => line.Key == CompetitionUnfeaturedProduct);
                double temp = RetailTemperature?.Invoke() ?? 22;
                double total = lines.Sum(l => ClothingProducts.SeasonDemandAt(l.Key, temp));
                double pick = Random.Next(0, 1000000) / 1000000.0 * total;
                id = lines[lines.Count - 1].Key;
                foreach (var l in lines) { pick -= ClothingProducts.SeasonDemandAt(l.Key, temp); if (pick < 0) { id = l.Key; break; } }
            }
            else
            {
                if (CompetitionUnfeaturedProduct != null && lines.Any(line => line.Key != CompetitionUnfeaturedProduct))
                    lines.RemoveAll(line => line.Key == CompetitionUnfeaturedProduct);
                id = lines[Random.Next(0, lines.Count)].Key;
            }
            var source = GoodsPickup(id);
            var price = GoodsPriceOf(id);
            if (source.FromDisplay)
            {
                price = DisplaySalePrice(price);
                if ((clothing || group.Key == "models")
                    && !RetailBudgetCovers(price, c.RetailBudgetCents, clothing ? 1 : ModelBudgetFactor(id)))
                {
                    Leave(c, LeaveReason.OverBudget);
                    return true;
                }
            }
            if (!Random.Chance(GoodsPurchaseIntentAtPrice(id, price))) return false;
            if (!CanPay(c))
            {
                Leave(c, LeaveReason.NoCash);
                return true;
            }
            c.GoodsExpiryDay = Stock.GoodsExpiry(id);
            c.GoodsChilled = Stock.GoodsChilled(id);
            Stock.TryRemoveGoods(id, 1);
            c.GoodsId = id;
            c.Spend = price;
            c.FromDisplay = source.FromDisplay;
            c.PickupShelfIndex = source.ShelfIndex;
            c.State = CustomerState.WaitingCheckout;
            c.WaitingSince = now;
            c.CheckoutStartedSeconds=CheckoutClock?.Invoke()??double.NaN;
            _queue.Add(c);
            CustomerReadyToPay?.Invoke(c);
            return true;
        }

        /// <summary>展示台上有想要的档次（没有就一半人退而求其次买相邻档次）：直接抱走去排队结账。</summary>
        private bool TryTakeDisplay(ShopCustomer c, GameTimestamp now)
        {
            int tier = -1;
            if (_display.Contains(c.BuildTier)) tier = c.BuildTier;
            else
            {
                foreach (int t in _display)
                    if (Math.Abs(t - c.BuildTier) == 1 && Random.Chance(0.5)) { tier = t; break; }
            }
            if (tier < 0 || !CanPay(c)) return false;
            _display.Remove(tier);
            c.DisplayTier = tier;
            c.FromDisplay = true;
            c.Spend = DisplaySalePrice(BuildPrice(tier));
            c.State = CustomerState.WaitingCheckout;
            c.WaitingSince = now;
            c.CheckoutStartedSeconds=CheckoutClock?.Invoke()??double.NaN;
            _queue.Add(c);
            CustomerReadyToPay?.Invoke(c);
            return true;
        }

        /// <summary>从想要的品类里挑一件有货的（优先想要的档次）；没货时有一半人会改买别的品类。</summary>
        private bool PickItem(ShopCustomer c)
        {
            if (TryPickIn(c, c.DesiredCategory)) return true;
            if (!Random.Chance(0.5)) return false;
            foreach (PartCategory cat in PartCatalog.Categories)
            {
                if (cat != c.DesiredCategory && TryPickIn(c, cat)) return true;
            }
            return false;
        }

        private bool TryPickIn(ShopCustomer c, PartCategory cat)
        {
            var candidates = new List<PartDef>();
            foreach (StockLine l in ShelfFillOf(cat).Parts) candidates.Add(l.Part);
            if (candidates.Count == 0) return false;

            PartDef pick = candidates[0];
            int bestDiff = int.MaxValue;
            foreach (var cand in candidates)
            {
                int diff = Math.Abs(cand.Tier - c.BuildTier) * 8 + Random.Next(0, 4);
                if (cand.Id == CompetitionUnfeaturedProduct) diff += 25;
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    pick = cand;
                }
            }
            var source = PickShelfSource(ShelfKinds.ForCategory(cat), fill => fill.PartCount(pick));
            if (!Stock.TryRemove(pick, 1)) return false;
            c.Item = pick;
            c.Spend = PriceOf(pick);
            c.FromDisplay = source.FromDisplay;
            c.PickupShelfIndex = source.ShelfIndex;
            if (c.FromDisplay) c.Spend = DisplaySalePrice(c.Spend);
            return true;
        }

        private bool CanPay(ShopCustomer c)
        {
            if ((Accepted & (PaymentMethods.QrCode | PaymentMethods.SelfCheckout)) != 0) return true;
            return c.CarriesCash && (Accepted & PaymentMethods.Cash) != 0;
        }

        private void CompleteSale(ShopCustomer c, bool selfCheckout = false, bool playerCheckout = false)
        {
            if (c.GoodsId != null && c.GoodsExpiryDay >= 0 && c.GoodsExpiryDay < _clock.Today.TotalDays)
            { Leave(c, LeaveReason.NoStock, countAsLost: false); return; }
            c.Spend = FinalSalePrice?.Invoke(c) ?? c.Spend;
            c.PaidWith = selfCheckout ? PayChannel.SelfCheckout : c.CarriesCash && (Accepted & PaymentMethods.Cash) != 0 ? PayChannel.Cash : PayChannel.QrCode;
            c.PaidByPlayer = playerCheckout;
            _queue.Remove(c);
            _active.Remove(c);
            c.State = CustomerState.Paid;
            if(c.ResaleId>0)
            {
                _ledger.Credit(_clock.Today,SalesCategory,c.Spend,c.ItemName+"（二手转售）",LedgerAttribution.ForShop(ShopId,"used:"+c.ResaleId+":sale","销售"));
                AdjustShopAwareness(SaleAwarenessGain);
            }
            else if (c.DisplayTier >= 0)
            {
                _ledger.Credit(_clock.Today, BuildCategory, c.Spend, $"{c.ItemName}（展示机）", LedgerAttribution.ForShop(ShopId, transactionKind: "销售"));
                AdjustShopAwareness(BuildAwarenessGain);
            }
            else if (c.GoodsId != null)
            {
                var attribution = LedgerAttribution.ForShop(ShopId, transactionKind: "销售");
                var merchandise = FootballMerchandise.Get(c.GoodsId);
                if (merchandise != null) attribution = attribution.Product(c.GoodsId, 1, merchandise.UnitCostCents);
                _ledger.Credit(_clock.Today, SalesCategory, c.Spend, c.ItemName + "（杂货）", attribution);
                AdjustShopAwareness(SaleAwarenessGain * .5);
            }
            else
            {
                _ledger.Credit(_clock.Today, SalesCategory, c.Spend, c.Item.Name, LedgerAttribution.ForShop(ShopId, transactionKind: "销售"));
                AdjustShopAwareness(SaleAwarenessGain);
            }
            RecordWeeklySale(c);
            TodaySales += c.Spend;
            _day.Paid++;
            _completedVisits.Add(VisitDetail(c));
            AdjustShopReputation(.12);
            CustomerPaid?.Invoke(c);
        }

        private void Leave(ShopCustomer c, LeaveReason reason, bool countAsLost = true, string productId = null)
        {
            c.ReferralStockReturned = c.StoryReferral && (c.ReferralReserved
                || c.State == CustomerState.WaitingCheckout && (c.Item != null
                    || c.GoodsId != null && (c.GoodsExpiryDay < 0 || c.GoodsExpiryDay >= _clock.Today.TotalDays)));
            if (c.ReferralReserved)
            {
                if (PartCatalog.Exists(c.ReferralProductId)) Stock.ForceAdd(PartCatalog.Get(c.ReferralProductId), 1);
                else Stock.ForceAddGoods(c.ReferralProductId, 1);
                c.ReferralReserved = false;
            }
            c.ResaleId=0;c.ResaleName=null;
            if (c.State == CustomerState.WaitingCheckout && c.Item != null)
            {
                Stock.ForceAdd(c.Item, 1);
                c.Item = null;
            }
            if (c.State == CustomerState.WaitingCheckout && c.GoodsId != null)
            {
                if (c.GoodsExpiryDay < 0 || c.GoodsExpiryDay >= _clock.Today.TotalDays) Stock.ForceAddGoods(c.GoodsId, 1, c.GoodsExpiryDay, c.GoodsChilled);
                c.GoodsId = null;
            }
            if (c.State == CustomerState.WaitingCheckout && c.DisplayTier >= 0)
            {
                _display.Add(c.DisplayTier);
                c.DisplayTier = -1;
            }
            if (reason == LeaveReason.Impatient)
            {
                AdjustShopAwareness(-.3);
                AdjustShopReputation(-.3);
            }
            _active.Remove(c);
            _queue.Remove(c);
            c.State = CustomerState.Left;
            c.Reason = reason;
            if (countAsLost)
            {
                TodayLost++;
                RecordWeeklyLoss(c, reason, productId);
            }
            _completedVisits.Add(VisitDetail(c, countAsLost));
            switch (reason)
            {
                case LeaveReason.TooExpensive:
                case LeaveReason.OverBudget: _day.LostTooExpensive++; break;
                case LeaveReason.Impatient: _day.LostImpatient++; break;
                case LeaveReason.NoStock: if (countAsLost) _day.LostNoStock++; break;
                case LeaveReason.NoCash: _day.LostNoCash++; break;
                case LeaveReason.ShopClosed: _day.LostClosed++; break;
                case LeaveReason.OrderPlaced: _day.Orders++; break;
            }
            CustomerLeft?.Invoke(c);
        }

        private void ExpireOrders(GameTimestamp now)
        {
            for (int i = _orders.Count - 1; i >= 0; i--)
            {
                BuildOrder o = _orders[i];
                if (now < o.DueAt) continue;
                _orders.RemoveAt(i);
                ReturnReservedParts(o);
                if (o.ContractId == null) AdjustShopReputation(-CustomerBuildOverdueReputationLoss);
                OrderExpired?.Invoke(o);
            }
        }

        /// <summary>请走店里所有顾客（拿在手里的货放回去），退租前用。</summary>
        public void ClearCustomers() => CloseAll();

        private void CloseAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
                Leave(_active[i], LeaveReason.ShopClosed);
        }
    }
}
