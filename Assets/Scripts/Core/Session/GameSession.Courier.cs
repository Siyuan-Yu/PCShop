using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public enum CourierItemKind
    {
        Rice,
        Ingredient,
        Gift,
        Part,
        Furniture,
        /// <summary>店里货架上卖的杂货（礼品 id）。</summary>
        Goods,
        PackedFood,
    }

    public sealed class CourierItem
    {
        public CourierItemKind Kind;
        public string Id;
        public int Count;
        public double Kg;
        public int ExpireDay;
        public bool Chilled;
        public bool MarketFish;
    }

    /// <summary>叫来的一辆面包车：在同一家店里接着买的东西往里装，装满了要再叫一辆。</summary>
    public sealed class CourierRun
    {
        public string FromId;
        public string FromName;
        public bool ToShop;

        /// <summary>送到哪家店（铺面 id）；null = 主店。</summary>
        public string ShopId;
        public string ResidenceId;
        public long DueMinute;
        public long DispatchMinute, EstimatedArrivalMinute;
        public readonly List<CourierItem> Items = new List<CourierItem>();

        public double LoadKg => Items.Sum(GameSession.CourierItemKg);
        public double FreeKg => Math.Max(0, GameSession.CourierCapacityKg - LoadKg);
    }

    /// <summary>
    /// 买东西的两种拿法：装进背包自己带（算负重），或者叫车送到家里 / 任意一家自己的店。
    /// 送到家时货物进家中后仓。送到店时配件上货架，其余货物进店里后仓。
    /// 叫的是面包车，每辆最多装 <see cref="CourierCapacityKg"/> 千克，运费按路程算（同打车计价再加跑腿费）。
    /// 在同一个地方接着装的东西先往当前这辆里装，装不下就再叫一辆（再付一次运费）；离开这里后再装就是新车。
    /// </summary>
    public sealed partial class GameSession
    {
        public static readonly Money CourierHandling = Money.FromYuan(20);
        public const int CourierBaseMinutes = 20;
        public const double CourierMetersPerMinute = 400;
        public const double CourierCapacityKg = 200;

        /// <summary><see cref="CourierDest"/> 的两个特殊值：送家里、送当前这家店。其余值是店的铺面 id。</summary>
        public const string CourierHome = "home", CourierCurrentShop = "shop";

        public static double CourierItemKg(CourierItem it)
        {
            switch (it.Kind)
            {
                case CourierItemKind.Rice: return it.Kg * 1.0;
                case CourierItemKind.Ingredient: return it.Count * Backpack.IngredientKg(it.Id);
                case CourierItemKind.Gift:
                case CourierItemKind.Goods: return it.Count * (Gifts.Get(it.Id)?.WeightKg ?? 0);
                case CourierItemKind.PackedFood: return it.Count*(FastFoodCatalog.Packed(it.Id)?.WeightKg??0);
                case CourierItemKind.Furniture: return it.Count * (FurnitureCatalog.Get(it.Id)?.WeightKg ?? 0);
                default:
                    PartDef p = PartCatalog.Exists(it.Id) ? PartCatalog.Get(it.Id) : null;
                    return p == null ? 0 : PCShopSell.Core.Inventory.Stock.SpaceOf(p, it.Count) * Backpack.KgPerSpace;
            }
        }

        private readonly List<CourierRun> _couriers = new List<CourierRun>();

        /// <summary>这次离开这个地方前，正在装货的车（按目的地分：家里是 <see cref="CourierHome"/>，店是铺面 id）。</summary>
        private readonly Dictionary<string, CourierRun> _openRuns = new Dictionary<string, CourierRun>();

        /// <summary>结账时已经一起付过运费、还没用上的车（买东西时先用这些，不再单独收运费）。</summary>
        private int _prepaidCars;

        /// <summary>买东西时叫车送回去（而不是装进背包）。</summary>
        public bool SendByCourier { get; set; }

        private string _lastPurchaseDeliveryDest;
        public OwnedShop LastPurchaseDeliveryShop => _lastPurchaseDeliveryDest == CourierHome ? null : ShopAt(_lastPurchaseDeliveryDest);

        /// <summary>本次到访手动选择的送货地址；每次进入地点时重置。</summary>
        public string CourierDest { get; set; }

        /// <summary>购物配送优先使用本次选择，再按家具用途或批发货源匹配门店。</summary>
        public OwnedShop CourierShop(bool defaultToShop)
        {
            if (CartRequiresHomeDelivery) return null;
            if (CourierDest != null) return ResolveCourierShop(CourierDest, defaultToShop);

            var source = PurchaseDestination(CurrentPlace);
            if (source?.Business == MallBusiness)
            {
                var furniture = _cart.Where(line => line.ByTruck > 1e-9 && line.Furniture != null
                    && (line.DeliveryShopKind != null || line.Furniture.ForShop
                        && FurnitureShops.AllKinds.Any(kind => FurnitureShops.ShopOrder(kind, line.Furniture) >= 0))).ToArray();
                if (furniture.Length > 0)
                {
                    var selected = furniture.Select(line => line.DeliveryShopKind).Where(kind => kind != null).Distinct().ToArray();
                    bool Fits(string kind) => furniture.All(line => FurnitureShops.ShopOrder(kind, line.Furniture) >= 0);
                    if (selected.Length == 1 && Fits(selected[0]))
                    {
                        var preferred = MatchPurchaseDeliveryShop(kind => kind == selected[0]);
                        if (preferred != null) return preferred;
                    }
                    var compatible = MatchPurchaseDeliveryShop(Fits);
                    if (compatible != null) return compatible;
                }
            }
            else if (source != null)
            {
                string kind = source.Kind == PlaceKind.Wholesaler ? "computer"
                    : source.Business == FarmBusiness ? "restaurant"
                    : source.Business == ModelProducts.Business ? "models"
                    : RetailShopTypes.All.FirstOrDefault(type => ShopSupplyMarketId(type) == source.Id);
                if (kind == null)
                {
                    var cartKinds = _cart.Where(line => line.ByTruck > 1e-9 && line.DeliveryShopKind != null)
                        .Select(line => line.DeliveryShopKind).Distinct().ToArray();
                    if (cartKinds.Length == 1) kind = cartKinds[0];
                }
                if (kind != null)
                {
                    var matched = MatchPurchaseDeliveryShop(type => type == kind);
                    if (matched != null) return matched;
                }
            }

            return ResolveCourierShop(_lastPurchaseDeliveryDest, defaultToShop);
        }

        private OwnedShop MatchPurchaseDeliveryShop(Func<string, bool> matchesKind)
        {
            bool Matches(OwnedShop shop) => shop?.Rented == true && !IsDedicatedVenue(shop.Place) && matchesKind(shop.RetailKind);
            // 明确选择的地址已在 CourierShop 入口处理。筹备中的同类分店优先于上次送货地址。
            if (Matches(_focus) && _focus != MainShop &&
                (PreparingBranch(_focus) || _focus.RenovationDay == Clock.Today.TotalDays ||
                 MyShopCount == 2 && !ExpansionStorefrontComplete(2))) return _focus;
            var last = LastPurchaseDeliveryShop;
            if (Matches(last)) return last;
            if (Matches(_focus)) return _focus;
            return _shops.Find(Matches);
        }

        private OwnedShop ResolveCourierShop(string destination, bool defaultToShop)
        {
            if (!HasShop || destination == CourierHome) return null;
            if (destination == CourierCurrentShop) return _focus;
            return ShopAt(destination) ?? (CurrentPlace?.Business == MallBusiness
                ? MyShops.FirstOrDefault()
                : defaultToShop ? _focus : null);
        }

        public bool CourierToShop(bool defaultToShop) => CourierShop(defaultToShop) != null;

        /// <summary>选“送到哪”：null = 家里。</summary>
        public void SetCourierDest(OwnedShop dest) => CourierDest = dest == null ? CourierHome : dest.Place.Id;

        /// <summary>“送到”里的名字：家里 / 我的店里（铺子名）；开了几家店时带上是哪家。</summary>
        public string CourierDestName(OwnedShop dest) =>
            dest == null ? "家里" : ShopTitle(dest);

        /// <summary>这辆车送去哪（给界面列在路上的车用）。</summary>
        public string CourierRunDestName(CourierRun r) => r.ToShop ? CourierDestName(DeliveryShop(r.ShopId))
            : r.ResidenceId != null ? PlaceTitle(CourierResidence(r)) : "家里";

        /// <summary>这辆车是不是送进当前这家店（算在途库存、仓位用）。</summary>
        private bool HeadsToThisShop(CourierRun r) => r.ToShop && DeliveryShop(r.ShopId) == _focus;

        private string RunKey(OwnedShop dest, Place residence = null) => dest?.Place.Id ?? "residence:" + (residence ?? Home).Id;
        private void RememberPurchaseDelivery(OwnedShop dest) => _lastPurchaseDeliveryDest = dest?.Place.Id ?? CourierHome;

        private Place CourierResidence(CourierRun run)
        {
            if (City.HasPlace(run.ResidenceId))
            {
                var residence = City.GetPlace(run.ResidenceId);
                if (CanSleepAt(residence)) return residence;
            }
            return Home;
        }

        private OwnedShop PurchaseDeliveryShop(bool toShop, string shopId) =>
            toShop ? ShopAt(string.IsNullOrEmpty(shopId) ? MainShop.Place.Id : shopId) : null;

        private OwnedShop AsDest(bool toShop) => toShop && HasShop ? _focus : null;

        public IReadOnlyList<CourierRun> Couriers => _couriers;

        private (Money fee, int minutes) CourierQuoteTo(Place place)
        {
            string from = CurrentPlace?.NodeId ?? PlayerNodeId;
            PathResult path = Pathfinder.FindPath(City.Map, from, place.NodeId);
            return CourierQuoteForDistance(path.Found ? path.Distance : 0);
        }

        /// <summary>从这里叫一车送到某家店（null = 家里）：每辆运费和大概多久到。</summary>
        public (Money fee, int minutes) CourierQuote(OwnedShop dest) => CourierQuoteTo(dest?.Place ?? Home);

        private static (Money fee, int minutes) CourierQuoteForDistance(double distance) =>
            (Vehicles.TaxiFare(distance) + CourierHandling, CourierBaseMinutes + (int)Math.Ceiling(distance / CourierMetersPerMinute));

        public (Money fee, int minutes) CourierQuote(bool toShop) => CourierQuote(AsDest(toShop));

        /// <summary>这一车已经叫了（再装的东西先往里装，装得下就不用再付运费）。</summary>
        public bool CourierRunOpen(OwnedShop dest) => _openRuns.ContainsKey(RunKey(dest));

        public bool CourierRunOpen(bool toShop) => CourierRunOpen(AsDest(toShop));

        /// <summary>在这里叫的、还在装货的那辆车；没叫则为 null。</summary>
        public CourierRun OpenCourierRun(OwnedShop dest) => _openRuns.TryGetValue(RunKey(dest), out CourierRun r) ? r : null;

        public CourierRun OpenCourierRun(bool toShop) => OpenCourierRun(AsDest(toShop));

        /// <summary>在这里一共叫了几辆车（到这个目的地的）。</summary>
        public int CourierRunsHere(OwnedShop dest) =>
            _couriers.Count(r => (dest == null ? !r.ToShop && CourierResidence(r) == Home : r.ToShop && DeliveryShop(r.ShopId) == dest)
                && r.FromId == CurrentPlace?.Id && r.DueMinute > Clock.Now.TotalMinutes);

        public int CourierRunsHere(bool toShop) => CourierRunsHere(AsDest(toShop));

        private static CourierItem Portion(CourierItem it, double amount) => new CourierItem
        {
            Kind = it.Kind,
            Id = it.Id,
            Count = it.Kind == CourierItemKind.Rice ? 0 : (int)Math.Round(amount),
            Kg = it.Kind == CourierItemKind.Rice ? amount : 0,

            ExpireDay = it.ExpireDay, Chilled = it.Chilled, MarketFish = it.MarketFish,
        };

        /// <summary>一辆车剩 freeKg 还能装多少（米按 0.25 千克，其余按件，不拆单件）。</summary>
        private static double FitAmount(bool rice, double unitKg, double freeKg, double left)
        {
            if (unitKg <= 0) return left;
            double n = freeKg / unitKg;
            n = rice ? Math.Floor(n * 4 + 1e-9) / 4 : Math.Floor(n + 1e-9);
            return Math.Min(left, n);
        }

        /// <summary>
        /// 把这批东西装车：先装当前这辆，装不下的按每辆 <see cref="CourierCapacityKg"/> 千克再叫车（单件不拆）。
        /// 返回每辆车装多少（null 表示是新车），单件就超载时返回 null。
        /// </summary>
        private List<(CourierRun run, double amount)> PlanLoad(CourierItem item, OwnedShop dest, Place residence = null)
        {
            bool rice = item.Kind == CourierItemKind.Rice;
            double total = rice ? item.Kg : item.Count;
            double unitKg = total <= 0 ? 0 : CourierItemKg(item) / total;
            if (!rice && unitKg > CourierCapacityKg + 1e-9) return null;
            var plan = new List<(CourierRun, double)>();
            double left = total;
            _openRuns.TryGetValue(RunKey(dest, residence), out CourierRun open);
            if (open != null)
            {
                double n = FitAmount(rice, unitKg, open.FreeKg, left);
                if (n > 0) { plan.Add((open, n)); left -= n; }
            }
            while (left > 1e-9)
            {
                double n = FitAmount(rice, unitKg, CourierCapacityKg, left);
                if (n <= 0) return null;
                plan.Add((null, n));
                left -= n;
            }
            return plan;
        }

        /// <summary>这一批（按顺序装）一共要再叫几辆新车；有单件超过一辆车的返回 -1。</summary>
        private int CarsFor(IEnumerable<(bool rice, double unitKg, double amount)> lines, OwnedShop dest, Place residence) =>
            CarsFor(lines, _openRuns.TryGetValue(RunKey(dest, residence), out var run) ? run.FreeKg : 0);

        private static int CarsFor(IEnumerable<(bool rice, double unitKg, double amount)> lines, double free)
        {
            int cars = 0;
            foreach (var (rice, unitKg, amount) in lines)
            {
                if (!rice && unitKg > CourierCapacityKg + 1e-9) return -1;
                double left = amount;
                double n = FitAmount(rice, unitKg, free, left);
                left -= n;
                free -= n * unitKg;
                while (left > 1e-9)
                {
                    n = FitAmount(rice, unitKg, CourierCapacityKg, left);
                    if (n <= 0) return -1;
                    cars++;
                    left -= n;
                    free = CourierCapacityKg - n * unitKg;
                }
            }
            return cars;
        }

        /// <summary>这批东西叫车送要再叫几辆新车（0 = 当前这辆装得下）。</summary>
        public int NewCarsNeeded(CourierItem item, OwnedShop dest) => PlanLoad(item, dest)?.Count(p => p.run == null) ?? -1;

        public int NewCarsNeeded(CourierItem item, bool toShop) => NewCarsNeeded(item, AsDest(toShop));

        /// <summary>付货款和新车的运费，把东西装上车。</summary>
        private bool PayAndSend(string category, Money goods, string what, bool defaultToShop, CourierItem item) =>
            Ship(CourierShop(defaultToShop), category, goods, what, item, "买了");

        /// <summary>
        /// 把一批东西装上去 dest（null = 家里）的车：付货款（可以是 0）和新车的运费；结账时已经付过的车先用掉。
        /// </summary>
        private bool Ship(OwnedShop dest, string category, Money goods, string what, CourierItem item, string verb, Place residence = null)
        {
            var plan = PlanLoad(item, dest, residence);
            if (plan == null) return Fail($"单件就超过一辆面包车能装的 {CourierCapacityKg:0} 千克。");
            int newCars = plan.Count(p => p.run == null);
            int prepaid = Math.Min(newCars, _prepaidCars);
            (Money fee, int minutes) = CourierQuoteTo(residence ?? dest?.Place ?? Home);
            Money freight = fee * (newCars - prepaid);
            bool inventory = item.Kind is CourierItemKind.Part or CourierItemKind.Goods;
            if (category == "进货" && inventory) goods = goods.Scale(CompanyProcurementFactor(dest));
            var company = CompanyOfShop(dest);
            Money personalDue = company == null ? goods + freight : item.Kind == CourierItemKind.Furniture ? goods : Money.Zero;
            Money companyDue = company == null ? Money.Zero : freight + (item.Kind == CourierItemKind.Furniture ? Money.Zero : goods);
            if (companyDue > Money.Zero && company.ReserveCents < companyDue.Cents) return Fail("公司周转金不足");
            if (personalDue > Money.Zero && Ledger.Balance < personalDue) return Fail($"要 {personalDue}，钱不够。");
            if (goods.IsPositive)
            {
                LedgerAttribution allocation = dest == null
                    ? new LedgerAttribution(LedgerBusinessKind.Personal, transactionKind: category)
                    : item.Kind == CourierItemKind.Furniture
                        ? new LedgerAttribution(LedgerBusinessKind.AssetInvestment, shopId: dest.Place.Id, transactionKind: "店铺设施")
                        : LedgerAttribution.ForShop(dest.Place.Id, transactionKind: category);
                if (item.Kind == CourierItemKind.Part || item.Kind == CourierItemKind.Goods)
                    allocation = allocation.Product(item.Id, item.Count, goods.Cents / Math.Max(1, item.Count));
                if (!Ledger.TryDebit(Clock.Today, category, goods, what, allocation)) return Fail("货款支付失败");
            }
            _prepaidCars -= prepaid;
            string destName = residence != null ? PlaceTitle(residence) : CourierDestName(dest);
            if (freight.IsPositive)
                Ledger.TryDebit(Clock.Today, "运费", freight, $"叫 {newCars - prepaid} 辆车从{CurrentPlace?.Name ?? "街上"}送到{destName}",
                    dest != null ? LedgerAttribution.ForShop(dest.Place.Id, transactionKind: "物流") : new LedgerAttribution(LedgerBusinessKind.Personal, transactionKind: "物流"));
            CourierRun last = null;
            foreach (var (run, amount) in plan)
            {
                last = run;
                if (last == null)
                {
                    long dispatchMinute = Clock.Now.TotalMinutes;
                    last = new CourierRun
                    {
                        FromId = CurrentPlace?.Id,
                        FromName = CurrentPlace?.Name ?? "街上",
                        ToShop = dest != null,
                        ShopId = dest?.Place.Id,
                        ResidenceId = residence?.Id,
                        DispatchMinute = dispatchMinute,
                        EstimatedArrivalMinute = dispatchMinute + minutes,
                        DueMinute = dispatchMinute + minutes,
                    };
                    _couriers.Add(last);
                }
                else if (residence != null) last.ResidenceId = residence.Id;
                last.Items.Add(Portion(item, amount));
            }
            _openRuns[RunKey(dest, residence)] = last;
            if (goods.IsPositive) RememberPurchaseDelivery(dest);
            if (newCars == 0)
                Say($"{verb}{what}，装上刚叫的车（{last.LoadKg:0.##}/{CourierCapacityKg:0} 千克），一起送到{destName}。");
            else if (plan[0].run != null || newCars > 1)
                Say($"{verb}{what}，车装不下了，又叫了 {newCars} 辆（运费 {fee * newCars}），大约 {minutes} 分钟后送到{destName}。现在这辆装了 {last.LoadKg:0.##}/{CourierCapacityKg:0} 千克。");
            else
                Say($"{verb}{what}，叫了一辆面包车（运费 {fee}，最多装 {CourierCapacityKg:0} 千克），大约 {minutes} 分钟后送到{destName}。在这里接着装的先往这辆里装。");
            return true;
        }

        /// <summary>离开这里：这里的车装好出发了，之后再装要重新叫车。</summary>
        private void CloseCourierRuns() => _openRuns.Clear();

        private void DeliverCouriers(GameTimestamp now)
        {
            DeliverFurnitureBuybacks(now);
            var arrived = new List<(OwnedShop Shop, Place Residence, string From, string RequestedResidenceId, List<CourierItem> Items)>();
            for (int i = 0; i < _couriers.Count; i++)
            {
                CourierRun run = _couriers[i];
                if (run.DueMinute > now.TotalMinutes) continue;
                var dest = run.ToShop ? DeliveryShop(run.ShopId) : null;
                if (dest?.Rented != true) dest = null;
                var residence = dest == null ? CourierResidence(run) : null;
                string noisePlace = dest?.Place.Id ?? residence.Id;
                if (noisePlace != null && LifeQuietBlock(noisePlace)) { run.DueMinute = now.TotalMinutes + (420 - Clock.MinuteOfDay + 1440) % 1440; continue; }
                if (noisePlace != null) RecordLifeNoise(noisePlace);
                foreach (var kv in _openRuns.Where(kv => kv.Value == run).ToList()) _openRuns.Remove(kv.Key);
                _couriers.RemoveAt(i--);
                arrived.Add((dest, residence, run.FromName, run.ResidenceId, run.Items));
            }
            // 同一趟到的几辆车（比如一次买的东西装了两三辆）合并成一个弹窗，按送到哪分组，同种货先合成一条
            foreach (var group in arrived.GroupBy(a => (a.Shop, a.Residence)))
            {
                var (shop, residence) = group.Key;
                bool toShop = shop != null;
                string where = toShop ? (MyShopCount > 1 ? ShopTitle(shop) : "店里")
                    : group.Any(delivery => delivery.RequestedResidenceId != null) ? PlaceTitle(residence) : "家里";
                var local = residence != null && residence != Home ? FreightStorageAt(residence.Id) : null;
                var what = new List<string>();
                var items = group.SelectMany(a => a.Items).ToList();
                WithShop(shop, () => { foreach (CourierItem it in MergeItems(items)) what.Add(Unpack(it, toShop, local)); });
                if (toShop && items.Any(item => item.Kind is CourierItemKind.Part or CourierItemKind.Goods
                        or CourierItemKind.Ingredient or CourierItemKind.Rice))
                    RecordShopPurchaseReceipt(shop, now.TotalMinutes, "货车送达");
                var sources = group.Select(a => a.From).Distinct().ToList();
                string head = sources.Count == 1
                    ? $"从{sources[0]}叫的车把东西送到{where}了："
                    : $"叫的车把东西送到{where}了：";
                bool redirected = residence != null && group.Any(delivery => delivery.RequestedResidenceId != null && delivery.RequestedResidenceId != residence.Id);
                if (redirected)
                    head = "部分货物的原收货地址已不可用，司机已改送到" + where + "。\n" + head;
                string tail = what.Any(x => x.Contains("临时存放")) ? $"\n\n临时存放的东西能放 {TempKeepDays} 天，到期前打开纸箱清掉（放进纸箱、摆出来、叫货车搬走或扔掉）。" : "";
                if (Trip != null && !redirected && tail.Length == 0)
                {
                    Say($"货已送到{where} · " + string.Join("、", what));
                    continue;
                }
                ShowEventCg("货送到了", VisualResult(head + "\n" + string.Join("\n", what) + "。" + tail,
                    "event_courier_arrival"));
            }
        }

        /// <summary>同一辆车里同种东西合成一条（买 3 个货架不要报 3 行）。</summary>
        private static List<CourierItem> MergeItems(List<CourierItem> items)
        {
            var merged = new List<CourierItem>();
            foreach (CourierItem it in items)
            {
                CourierItem same = merged.FirstOrDefault(m => m.Kind == it.Kind && m.Id == it.Id
                    && m.ExpireDay == it.ExpireDay && m.Chilled == it.Chilled && m.MarketFish == it.MarketFish);
                if (same == null)
                    merged.Add(new CourierItem { Kind = it.Kind, Id = it.Id, Count = it.Count, Kg = it.Kg,
                        ExpireDay = it.ExpireDay, Chilled = it.Chilled, MarketFish = it.MarketFish });
                else
                {
                    same.Count += it.Count;
                    same.Kg += it.Kg;
                }
            }
            return merged;
        }

        /// <summary>
        /// 送到家中的米菜、礼品和配件进入家中后仓。送店里时配件上货架，米菜和礼品进店里纸箱。
        /// 家具也进纸箱。纸箱放不下的进临时存放（下次打开纸箱要清空）。
        /// </summary>
        private string Unpack(CourierItem it, bool toShop, ResidenceFreightStorage local = null)
        {
            if (toShop && RestaurantIngredientsOnly(_focus) && IsRawIngredientDelivery(it))
                return UnpackRestaurantIngredient(_focus, it);
            Backpack box = local?.Box ?? (toShop ? ShopLocker : HomeBox);
            Backpack temp = toShop ? ShopTemp : HomeTemp;
            string boxPlace = toShop ? "放进店里纸箱" : "放进家中后仓";
            string Where(int overflow, int total) =>
                overflow <= 0 ? boxPlace : overflow >= total ? "纸箱满了，放在临时存放" : $"纸箱放不下的 {overflow} 件放在临时存放";
            switch (it.Kind)
            {
                case CourierItemKind.Rice:
                    if (local != null) { box.Food.RiceKg += it.Kg; return $"大米 {it.Kg:0.##} 千克（{boxPlace}）"; }
                    double riceOver = StoreRiceOrTemp(toShop, it.Kg);
                    return $"大米 {it.Kg:0.##} 千克（{(riceOver <= 1e-9 ? boxPlace : $"纸箱放不下的 {riceOver:0.##} 千克放在临时存放")}）";
                case CourierItemKind.Ingredient:
                    IngredientDef d = Ingredients.Get(it.Id);
                    FoodBatch Batch(int n) => new FoodBatch { Id = it.Id, Name = d?.Name ?? it.Id, Count = n,
                        ExpireDay = FoodBatch.NoExpiry, MarketFish = it.MarketFish };
                    int ingOver = StoreOrTemp(toShop, Backpack.IngredientKg(it.Id), it.Count, n => box.Food.Ingredient.Add(Batch(n)), n => temp.Food.Ingredient.Add(Batch(n)));
                    return $"{d?.Name ?? it.Id}×{it.Count}（{Where(ingOver, it.Count)}）";
                case CourierItemKind.PackedFood:
                    var food=FastFoodCatalog.Packed(it.Id);
                    if(food==null)return "餐品记录无效";
                    if(it.ExpireDay<Clock.Today.TotalDays)return food.Name+"（运输途中已过期，已清理）";
                    FoodBatch PackedBatch(int n)=>new FoodBatch {Id=it.Id,Name=food.Name,Hunger=food.Hunger,Count=n,ExpireDay=it.ExpireDay};
                    int foodOver=StoreOrTemp(toShop,food.WeightKg,it.Count,
                        n=>box.Food.Packed.Add(PackedBatch(n)),n=>temp.Food.Packed.Add(PackedBatch(n)));
                    return food.Name+"×"+it.Count+"（"+Where(foodOver,it.Count)+"）";
                case CourierItemKind.Gift:
                    int giftOver = StoreOrTemp(toShop, Gifts.Get(it.Id)?.WeightKg ?? 0, it.Count, n => box.AddGift(it.Id, n), n => temp.AddGift(it.Id, n));
                    return $"{Gifts.Get(it.Id)?.Name ?? it.Id}×{it.Count}（{Where(giftOver, it.Count)}）";
                case CourierItemKind.Goods:
                    if (Gifts.Get(it.Id)?.ShelfDays > 0 && it.ExpireDay < Clock.Today.TotalDays) return Gifts.Get(it.Id).Name + "×" + it.Count + "（运输途中已过期，已清理）";
                    if (toShop)
                    {
                        PlayerShop.Stock.ForceAddGoods(it.Id, it.Count, it.ExpireDay, it.Chilled);
                        PlayerShop.RecordWeeklyReceipt(it.Id, it.Count);
                        return $"{Gifts.Get(it.Id)?.Name ?? it.Id}×{it.Count}（进了店里后仓）";
                    }
                    int goodsOver = StoreOrTemp(false, Gifts.Get(it.Id)?.WeightKg ?? 0, it.Count,
                        n => AddRetailToBag(box, Gifts.Get(it.Id), n, it.ExpireDay, it.Chilled),
                        n => AddRetailToBag(HomeTemp, Gifts.Get(it.Id), n, it.ExpireDay, it.Chilled));
                    return $"{Gifts.Get(it.Id)?.Name ?? it.Id}×{it.Count}（{Where(goodsOver, it.Count)}）";
                case CourierItemKind.Furniture:
                    if (local != null) { box.AddFurniture(it.Id, it.Count); return $"{FurnitureCatalog.Get(it.Id)?.Name ?? it.Id}×{it.Count}（{boxPlace}）"; }
                    int furnOver = StoreFurnitureHere(toShop, it.Id, it.Count);
                    return $"{FurnitureCatalog.Get(it.Id)?.Name ?? it.Id}×{it.Count}（{Where(furnOver, it.Count)}）";
                default:
                    PartDef p = PartCatalog.Get(it.Id);
                    if (local != null) { local.Parts.ForceAdd(p, it.Count); return $"{p.Name}×{it.Count}（{boxPlace}）"; }
                    if (!toShop)
                    {
                        int partOver = StorePartAtHome(p, it.Count);
                        return $"{p.Name}×{it.Count}（{Where(partOver, it.Count)}）";
                    }
                    int before = PlayerShop.OnShelf(p);
                    PlayerShop.Stock.ForceAdd(p, it.Count);
                    PlayerShop.RecordWeeklyReceipt(p.Id, it.Count);
                    int displayed = Math.Clamp(PlayerShop.OnShelf(p) - before, 0, it.Count);
                    string location = displayed == 0 ? "进后仓" : displayed == it.Count ? "上了货架"
                        : $"上架 {displayed}，后仓 {it.Count - displayed}";
                    return $"{p.Name}×{it.Count}（{location}）";
            }
        }

        /// <summary>配件送到家：能放进纸箱的放纸箱，剩下的进临时存放。返回进临时存放的件数。</summary>
        private int StorePartAtHome(PartDef p, int count) =>
            StoreOrTemp(false, Stock.SpaceOf(p, 1) * Backpack.KgPerSpace, count, n => HomeBoxParts.ForceAdd(p, n), n => HomeTempParts.ForceAdd(p, n));

        private SaveCourier[] SaveCouriers() => _couriers.Select(r => new SaveCourier
        {
            fromId = r.FromId,
            fromName = r.FromName,
            toShop = r.ToShop,
            shopId = r.ShopId,
            residenceId = r.ResidenceId,
            dueMinute = r.DueMinute,
            dispatchMinute = r.DispatchMinute,
            estimatedArrivalMinute = r.EstimatedArrivalMinute,
            kinds = r.Items.Select(i => (int)i.Kind).ToArray(),
            ids = r.Items.Select(i => i.Id).ToArray(),
            counts = r.Items.Select(i => i.Count).ToArray(),
            kilos = r.Items.Select(i => i.Kg).ToArray(),

            expireDays = r.Items.Select(i => i.ExpireDay).ToArray(),
            chilled = r.Items.Select(i => i.Chilled).ToArray(),
            marketFish = r.Items.Select(i => i.MarketFish).ToArray(),
        }).ToArray();

        private void RestoreCouriers(SaveCourier[] saved)
        {
            _couriers.Clear();
            _openRuns.Clear();
            foreach (SaveCourier s in saved ?? Array.Empty<SaveCourier>())
            {
                var run = new CourierRun { FromId = s.fromId, FromName = s.fromName, ToShop = s.toShop, ShopId = string.IsNullOrEmpty(s.shopId) ? null : s.shopId,
                    ResidenceId = string.IsNullOrEmpty(s.residenceId) ? null : City.CanonicalPlaceId(s.residenceId), DueMinute = s.dueMinute,
                    DispatchMinute = s.dispatchMinute, EstimatedArrivalMinute = s.estimatedArrivalMinute };
                int n = s.kinds?.Length ?? 0;
                for (int i = 0; i < n; i++)
                {
                    var kind = (CourierItemKind)s.kinds[i];
                    string id = s.ids != null && i < s.ids.Length ? s.ids[i] : null;
                    if (!Enum.IsDefined(typeof(CourierItemKind), kind)) continue;
                    if (kind == CourierItemKind.Part && (id == null || !PartCatalog.Exists(id))) continue;
                    if ((kind == CourierItemKind.Gift || kind == CourierItemKind.Goods) && Gifts.Get(id) == null) continue;
                    if (kind == CourierItemKind.PackedFood && FastFoodCatalog.Packed(id)==null)continue;
                    if (kind == CourierItemKind.Furniture && FurnitureCatalog.Get(id) == null) continue;
                    bool rawIngredient = kind == CourierItemKind.Ingredient || (kind == CourierItemKind.Goods && Gifts.Get(id)?.IngredientId != null);
                    int expiry = s.expireDays != null && i < s.expireDays.Length ? s.expireDays[i] : 0;
                    run.Items.Add(new CourierItem
                    {
                        Kind = kind,
                        Id = kind == CourierItemKind.Furniture ? FurnitureCatalog.Canonical(id) : id,
                        Count = s.counts != null && i < s.counts.Length ? s.counts[i] : 0,
                        Kg = s.kilos != null && i < s.kilos.Length ? s.kilos[i] : 0,

                        ExpireDay = rawIngredient ? FoodBatch.NoExpiry : expiry,
                        Chilled = s.chilled != null && i < s.chilled.Length && s.chilled[i],
                        MarketFish = s.marketFish != null && i < s.marketFish.Length && s.marketFish[i],
                    });
                }
                if (run.Items.Count > 0) _couriers.Add(run);
            }
        }
    }
}
