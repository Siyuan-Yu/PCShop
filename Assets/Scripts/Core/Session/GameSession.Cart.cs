using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    /// <summary>购物车 / 货车装货单里的一行。</summary>
    public sealed class CartLine
    {
        public string Key;
        public string Name;

        /// <summary>件数；按千克的（大米）是千克数。</summary>
        public double Amount;

        /// <summary>其中自己装进背包的部分；剩下的叫车送。</summary>
        public double InBag;
        public bool ByWeight;
        public bool Registered;
        public bool HomeDeliveryOnly;
        public double UnitKg;

        public double ByTruck => Math.Max(0, Amount - InBag);
        public double BagKg => UnitKg * InBag;
        public double TruckKg => UnitKg * ByTruck;

        /// <summary>单价（随时按当前价算）；搬东西是 null。</summary>
        public Func<Money> UnitPrice;

        /// <summary>结账时真正去做：买下 / 从原处拿出来装车。</summary>
        internal Func<double, bool> Run;
        internal Func<string> Blocker;
        internal FurnitureDef Furniture;
        internal string DeliveryShopKind;

        public double Kg => UnitKg * Amount;
        public Money Price => UnitPrice == null ? Money.Zero : UnitPrice().Scale(Amount);
        public string AmountText => ByWeight ? $"{Amount:0.##} 千克" : $"×{Amount:0}";
    }

    /// <summary>这里能交给货车司机搬走的一样东西。</summary>
    public sealed class MovableItem
    {
        public string Key;
        public string Name;
        public string Category;
        public string Where;
        public double Have;
        public bool ByWeight;
        public double UnitKg;
    }

    /// <summary>
    /// 店里买东西先放购物车，点“结账”一起付：货款 + 按总重算的车数 × 每辆运费（叫车时），或者一起装进背包。
    /// 打电话叫货车搬东西用同一套：先把要搬的装进装货单，选好送到哪，点“出发”一起付运费。
    /// </summary>
    public sealed partial class GameSession
    {
        /// <summary>通讯录里随时能叫的货车司机。</summary>
        public const string TruckDriverName = "货车司机老蔡";
        public const int MallFurniturePurchaseLimit = 50;
        private static readonly string MallFurnitureLimitMessage = $"家具城每款家具单次限购 {MallFurniturePurchaseLimit} 件";

        private readonly List<CartLine> _cart = new List<CartLine>();
        private readonly List<CartLine> _truck = new List<CartLine>();
        private Place _cartResidence;

        public IReadOnlyList<CartLine> Cart => _cart;
        public IReadOnlyList<CartLine> TruckLoad => _truck;

        private void ClearCarts()
        {
            ClearCart();
            _truck.Clear();
        }

        public void ClearCart()
        {
            _cart.Clear();
            _cartResidence = null;
        }
        public void ClearTruckLoad() => _truck.Clear();

        public double CartAmount(string key) => _cart.Find(l => l.Key == key)?.Amount ?? 0;
        public double TruckAmount(string key) => _truck.Find(l => l.Key == key)?.Amount ?? 0;

        public bool RemoveFromCart(string key, double amount) => TakeLine(_cart, key, amount);
        public bool RemoveFromTruck(string key, double amount) => TakeLine(_truck, key, amount);

        public double CartKg => _cart.Sum(l => l.Kg);
        public double CartBagKg => _cart.Sum(l => l.BagKg);
        public double CartTruckKg => _cart.Sum(l => l.TruckKg);
        public bool CartRequiresHomeDelivery => _cart.Any(line => line.HomeDeliveryOnly);
        private Place CartDeliveryResidence => CartRequiresHomeDelivery ? _cartResidence ?? Home : null;
        public double TruckKg => _truck.Sum(l => l.Kg);
        public Money CartGoods => _cart.Aggregate(Money.Zero, (sum, l) => sum + l.Price);

        /// <summary>背包还能再放多少千克（已经拖进背包栏的算上）。</summary>
        public double CartBagFreeKg => Math.Max(0, FreeKg - CartBagKg);

        /// <summary>把购物车里这一样拿 amount 放进背包栏（其余仍叫车）。</summary>
        public bool CartToBag(string key, double amount)
        {
            CartLine l = _cart.Find(x => x.Key == key);
            if (l == null || amount <= 0 || l.HomeDeliveryOnly) return false;
            l.InBag = Math.Min(l.Amount, l.InBag + amount);
            return true;
        }

        /// <summary>从背包栏拿回 amount 改成叫车。</summary>
        public bool CartToTruck(string key, double amount)
        {
            CartLine l = _cart.Find(x => x.Key == key);
            if (l == null || amount <= 0 || l.Registered) return false;
            l.InBag = Math.Max(0, l.InBag - amount);
            return true;
        }

        /// <summary>背得动的都放进背包栏（按购物车顺序，单件不拆），剩下的叫车。</summary>
        public void CartFillBag()
        {
            foreach (CartLine l in _cart)
            {
                if (l.HomeDeliveryOnly) continue;
                double n = FitAmount(l.ByWeight, l.UnitKg, CartBagFreeKg, l.ByTruck);
                if (n > 0) l.InBag += n;
            }
        }

        public void CartAllToTruck()
        {
            foreach (CartLine l in _cart) if(!l.Registered)l.InBag = 0;
        }

        private static bool TakeLine(List<CartLine> list, string key, double amount)
        {
            CartLine l = list.Find(x => x.Key == key);
            if (l == null || amount <= 0) return false;
            l.Amount -= amount;
            l.InBag = Math.Min(l.InBag, Math.Max(0, l.Amount));
            if (l.Amount <= 1e-9) list.Remove(l);
            return true;
        }

        private void PutLine(List<CartLine> list, CartLine proto, double amount)
        {
            double toBag = ReferenceEquals(list, _cart) && !proto.HomeDeliveryOnly
                ? FitAmount(proto.ByWeight, proto.UnitKg, CartBagFreeKg, amount) : 0;
            CartLine l = list.Find(x => x.Key == proto.Key);
            if (l != null)
            {
                l.Amount += amount;
                l.InBag += toBag;
                l.DeliveryShopKind ??= proto.DeliveryShopKind;
                return;
            }
            proto.Amount = amount;
            proto.InBag = toBag;
            list.Add(proto);
        }

        private int CarsForCart(OwnedShop dest, Place residence) =>
            CarsFor(_cart.Where(line => line.ByTruck > 1e-9).Select(line => (line.ByWeight, line.UnitKg, line.ByTruck)), dest, residence);

        /// <summary>购物车里叫车的部分要几辆新车（-1 = 有单件超过一辆车）。</summary>
        public int CartCars(bool defaultToShop) => CarsForCart(CourierShop(defaultToShop), CartDeliveryResidence);

        public Money CartFreight(bool defaultToShop)
        {
            var quote = QuoteCart(defaultToShop);
            return quote.cars <= 0 ? Money.Zero : quote.fee * quote.cars;
        }

        // ---------- 往购物车里放 ----------

        public static string StallCartKey(PartDef part) => "part:" + part.Id;

        public bool CartAddStall(Place stall, PartDef part, int count)
        {
            if (stall == null || part == null || count <= 0) return false;
            if (!SharesWholesaleMarket(CurrentPlace, stall) || !StallSells(stall, part)) return Fail("这个市场没有这种配件。");
            stall = PurchaseDestination(stall);
            string key = StallCartKey(part);
            int remaining = StallRemaining(stall, part) - (int)Math.Round(CartAmount(key));
            if (count > remaining)
                return Fail(remaining <= 0 ? $"老板说{part.Name}今天不能再多给你了，明天再来。" : $"老板说{part.Name}今天最多再给你 {remaining} 个。");
            PutLine(_cart, new CartLine
            {
                Key = key,
                Name = part.Name,
                UnitKg = Stock.SpaceOf(part, 1) * Backpack.KgPerSpace,
                UnitPrice = () => StallPrice(stall, part),
                Blocker = () => !SharesWholesaleMarket(CurrentPlace, stall) || !IsWholesalerOpen
                    ? "请在电子批发市场营业时结账"
                    : CartAmount(key) < CompetitionSupplyMinimum(stall.Id, part.Id) ? $"{part.Name}未达到本次起订量"
                    : CartAmount(key) > StallRemaining(stall, part) ? $"{part.Name}超过本日剩余配额" : null,
                Run = n => BuyAtStall(stall, part, (int)Math.Round(n)),
            }, count);
            return true;
        }

        private bool _retailCartBatch;
        public bool CartAddRetailWholesale(Place source,string id,int count=1)
        {
            var product=Gifts.Get(id); string key="wholesale:"+id;
            if(product==null || CurrentPlace!=source || !HasRetailWholesale(source) || !IsPlaceOpen(source)
                || !IsRetailWholesaleProduct(source,product) || count<=0)return false;
            int total=(int)CartAmount(key)+count;
            if(total>100 || total>CitySupplierRemaining(source.Id,id))return Fail(product.Name+" · "+WholesaleRemainingText(source.Id,id)+"。");
            PutLine(_cart,new CartLine {
                Key=key,Name=product.Name,UnitKg=product.WeightKg,UnitPrice=()=>CityRetailWholesalePrice(source,product),
                DeliveryShopKind=RetailShopTypes.GoodsKind(id),
                Blocker=()=>CurrentPlace!=source || !IsPlaceOpen(source)?"货源已经打烊或不在这里":
                    CartAmount(key)<CitySupplierMinimum(source.Id,id)?product.Name+" · "+WholesaleMinimumText(source.Id,id):
                    CartAmount(key)>CitySupplierRemaining(source.Id,id)?product.Name+" · "+WholesaleRemainingText(source.Id,id):null,
                Run=n=>{
                    _retailCartBatch=true;
                    try{return BuyRetailWholesale(source.Id,id,(int)Math.Round(n),!SendByCourier,CourierShop(true)?.Place.Id);}
                    finally{_retailCartBatch=false;}
                }
            },count);
            return true;
        }

        private bool CartAddRegistered(string key,string name,Money price,Func<bool> buy,Func<string> blocker,bool repeat=false)
        {
            string why=blocker?.Invoke();if(why!=null)return Fail(why);
            if(!repeat && CartAmount(key)>0)return Fail("购物车中已有这一项。");
            if(CartAmount(key)>=20)return false;
            var source=CurrentPlace;
            PutLine(_cart,new CartLine {Key=key,Name=name,Registered=true,UnitKg=0,UnitPrice=()=>price,
                Blocker=()=>CurrentPlace!=source || !IsPlaceOpen(source)?"请到营业中的店铺结账":blocker?.Invoke(),
                Run=n=>{for(int i=0;i<(int)n;i++)if(!buy())return false;return true;}
            },1);return true;
        }
        public bool CartAddSmartphone() => CartAddRegistered("phone","智能手机",PhonePrice,BuySmartphone,
            ()=>HasSmartphone?"已经拥有智能手机":CurrentPlace?.Business!=PhoneBusiness?"请到新桥数码购买智能手机":null);
        public bool CartAddOutfit(Place place,string id)
        {
            var outfit=Outfits.Get(id);if(outfit==null || outfit.StarterOnly)return false;
            return CartAddRegistered("outfit:"+id,outfit.Name,outfit.Price,()=>BuyCityClothing(place,id),
                ()=>!IsCityClothingRetail(place)||CurrentPlace!=place?"请到服装店购买":OwnedOutfits.Contains(id)?"已拥有同款":null);
        }
        public bool CartAddVehicle(VehicleKind kind)
        {
            var vehicle=Vehicles.Get(kind);if(!vehicle.Purchasable||!DealerSells(MotorCatalog.Legacy(kind).Id))return false;
            return CartAddRegistered("vehicle:"+kind,vehicle.Name,vehicle.Price,()=>BuyVehicle(kind,false),
                ()=>MotorPurchaseBlocker(MotorCatalog.Legacy(kind).Id),true);
        }
        public bool CartAddUpgrade(string id)
        {
            var upgrade=PCShopSell.Core.Shop.ShopUpgrades.Get(id);if(upgrade?.Offered!=true)return false;
            return CartAddRegistered("upgrade:"+id,upgrade.Name,upgrade.Price,()=>BuyUpgrade(id),
                ()=>CurrentPlace?.Business!=upgrade.SoldAt?"请到对应商店购买":UpgradeBlocker(upgrade));
        }
        public bool CartAddFastFood(string id)
        {
            var item=FastFoodMenu.FirstOrDefault(x=>x.Id==id);var place=CurrentPlace;
            if(item==null || place?.Business!=FastFoodBusiness || !IsPlaceOpen(place))return false;
            string key="fast:"+id;if(CartAmount(key)>=100)return false;
            PutLine(_cart,new CartLine {Key=key,Name=item.Name,UnitKg=item.WeightKg,UnitPrice=()=>item.Price,
                Blocker=()=>CurrentPlace!=place||!IsPlaceOpen(place)?"快餐店已打烊或不在这里":null,
                Run=n=>BuyFastFood(id,(int)n)},1);return true;
        }
        public bool CartAddExpoModel(string id)
        {
            var item=Gifts.Get(id);if(item?.LimitedEdition!=true || !CityComicExpoOpen || CartAmount("expo:"+id)>=CityExpoModelRemaining(id))return false;
            PutLine(_cart,new CartLine {Key="expo:"+id,Name=item.Name,UnitKg=item.WeightKg,UnitPrice=()=>CityRetailWholesalePrice(CurrentPlace, item),
                DeliveryShopKind="models",
                Blocker=()=>!CityComicExpoOpen?"漫展展位尚未营业":CartAmount("expo:"+id)>CityExpoModelRemaining(id)?"超过本届剩余配额":null,
                Run=n=>{_retailCartBatch=true;try{return BuyCityExpoModel(id,(int)n,CourierShop(true)?.Place.Id,!SendByCourier);}finally{_retailCartBatch=false;}}
            },1);return true;
        }

        public bool CartAddFurniture(string id, string shopKind = null)
        {
            FurnitureDef d = FurnitureCatalog.Get(id);
            if (d == null || d.Starter || d.Honor) return false;
            if (d.Id == HomeWorkbenchId)
            {
                if (HomeWorkbenchPurchaseBlocker is string reason) return Fail(reason);
                string key = "furn:" + d.Id;
                if (CartAmount(key) > 0) return Fail("购物车中已有居家办公台。");
                PutLine(_cart, new CartLine
                {
                    Key = key, Name = d.Name, UnitKg = d.WeightKg, UnitPrice = () => d.Price,
                    Furniture = d, HomeDeliveryOnly = true, Blocker = () => HomeWorkbenchPurchaseBlocker,
                    Run = _ => BuyHomeWorkbench(CartDeliveryResidence)
                }, 1);
                return true;
            }
            if (!AtMall) return Fail("要去家具城才能买。");
            string furnitureKey = "furn:" + d.Id;
            if (CartAmount(furnitureKey) >= MallFurniturePurchaseLimit) return Fail(MallFurnitureLimitMessage + "。");
            PutLine(_cart, new CartLine
            {
                Key = furnitureKey,
                Name = d.Name,
                UnitKg = d.WeightKg,
                UnitPrice = () => d.Price,
                Furniture = d,
                DeliveryShopKind = FurnitureShops.ShopOrder(shopKind, d) >= 0 ? shopKind : null,
                Blocker = () => CartAmount(furnitureKey) > MallFurniturePurchaseLimit ? MallFurnitureLimitMessage : null,
                Run = n =>
                {
                    bool all = true;
                    for (int i = 0; i < (int)Math.Round(n); i++) all &= BuyFurniture(d.Id);
                    return all;
                },
            }, 1);
            return true;
        }

        public bool CartAddGift(string id, int count = 1)
        {
            GiftDef g = Gifts.Get(id);
            if (g == null || count <= 0) return false;
            if (g.SoldAt == null) return Fail("这件商品可在手机网购。");
            if (!g.IsSoldAt(CurrentPlace?.Business)) return Fail(g.SoldAt == FarmBusiness ? "请到农贸市场批发采购。" : "要去烟酒茶行买。");
            if (g.SoldAt == FarmBusiness) return CartAddRetailWholesale(CurrentPlace, id, count);
            PutLine(_cart, new CartLine
            {
                Key = "gift:" + id,
                Name = g.Name,
                UnitKg = g.WeightKg,
                UnitPrice = () => CityGoodsRetailPrice(g),
                Run = n => BuyGift(id, (int)Math.Round(n)),
            }, count);
            return true;
        }

        public bool CartAddRice(double kg)
        {
            int bags = FarmRiceBags(kg);
            return bags > 0 ? CartAddRetailWholesale(CurrentPlace, "produce:rice", bags) : Fail("大米按每袋 0.5 千克采购。");
        }

        public bool CartAddIngredient(string id, int count) => CartAddRetailWholesale(CurrentPlace, "produce:" + id, count);

        // ---------- 结账 ----------

        public (OwnedShop destination, int cars, Money goods, Money fee, int minutes, string blocker, Place residence) QuoteCart(bool defaultToShop)
        {
            var dest = CourierShop(defaultToShop);
            var residence = CartDeliveryResidence;
            bool needsTruck = CartTruckKg > 1e-9;
            int cars = needsTruck ? CarsForCart(dest, residence) : 0;
            (Money fee, int minutes) = needsTruck ? CourierQuoteTo(residence ?? dest?.Place ?? Home) : (Money.Zero, 0);
            double research = CompanyProcurementFactor(dest);
            bool BusinessGoods(CartLine line) => line.Key.StartsWith("part:", StringComparison.Ordinal)
                || line.Key.StartsWith("wholesale:", StringComparison.Ordinal) || line.Key.StartsWith("expo:", StringComparison.Ordinal);
            Money companyGoods = CompanyOfShop(dest) == null ? Money.Zero : _cart.Where(BusinessGoods)
                .Aggregate(Money.Zero, (sum, line) => sum + line.UnitPrice().Scale(line.ByTruck).Scale(research));
            Money originalCompanyGoods = CompanyOfShop(dest) == null ? Money.Zero : _cart.Where(BusinessGoods)
                .Aggregate(Money.Zero, (sum, line) => sum + line.UnitPrice().Scale(line.ByTruck));
            Money goods = CartGoods - originalCompanyGoods + companyGoods;
            return (dest, cars, goods, fee, minutes, Blocker(), residence);

            string Blocker()
            {
                if (_cart.Count == 0) return "购物车是空的";
                foreach (var line in _cart)
                    if (line.Blocker?.Invoke() is string reason) return reason;
                if (residence != null && CartResidenceBlocker(residence) is string deliveryBlocker) return deliveryBlocker;
                double bagKg = CartBagKg, free = FreeKg;
                if (bagKg > free + 1e-9)
                    return $"背包放不下：拖进背包的有 {bagKg:0.##} 千克，{CurrentVehicle.Name}还能背 {free:0.##} 千克。拖一些回去叫车";
                if (cars < 0) return $"有一件超过一辆面包车能装的 {CourierCapacityKg:0} 千克";
                if (companyGoods > Money.Zero && ShopAvailableCash(dest) < companyGoods) return "公司周转金不足";
                Money due = goods - companyGoods + fee * cars;
                return Ledger.Balance < due ? $"一共要 {due}，钱不够" : null;
            }
        }

        public string CheckoutBlocker(bool defaultToShop) => QuoteCart(defaultToShop).blocker;

        /// <summary>结账：付货款；背包栏里的装进背包，其余一起叫车（按总重算几辆，运费一次付清），送到选好的地方。</summary>
        public bool Checkout(bool defaultToShop)
        {
            var quote = QuoteCart(defaultToShop);
            if (quote.blocker != null) return Fail(quote.blocker + "。");
            bool truck = CartTruckKg > 1e-9;
            OwnedShop dest = quote.destination;
            string chosenDest = CourierDest;
            if (truck) SetCourierDest(dest);
            bool keep = SendByCourier;
            if (CurrentPlace?.Kind == PlaceKind.Wholesaler) _stallCheckoutMinutes = 0;
            try { return RunLines(_cart, dest, quote.cars, "结账", (quote.fee, quote.minutes), quote.residence); }
            finally
            {
                SendByCourier = keep;
                CourierDest = chosenDest;
                int purchaseMinutes = _stallCheckoutMinutes.GetValueOrDefault();
                _stallCheckoutMinutes = null;
                if (purchaseMinutes > 0) AdvancePurchaseClock(purchaseMinutes);
            }
        }

        /// <summary>一行行去做（背包栏的部分和叫车的部分分开）；先一起付好车钱，没用上的车退钱；最后只报一次总账。</summary>
        private bool RunLines(List<CartLine> lines, OwnedShop dest, int cars, string title, (Money fee, int minutes)? quote = null, Place residence = null)
        {
            (Money fee, int minutes) = quote ?? CourierQuote(dest);
            string destName = residence != null ? PlaceTitle(residence) : CourierDestName(dest);
            if (cars > 0) Ledger.TryDebit(Clock.Today, "运费", fee * cars, $"叫 {cars} 辆车从{CurrentPlace?.Name ?? "街上"}送到{destName}");
            Money before = Ledger.Balance;
            int firstEntry = Ledger.Entries.Count;
            _prepaidCars = cars;
            var done = new List<string>();
            var failed = new List<string>();
            double bagKg = 0, truckKg = 0;
            string Label(CartLine l, double n) => l.Name + (l.ByWeight ? $" {n:0.##} 千克" : n > 1 ? $"×{n:0}" : "");
            _quiet++;
            try
            {
                foreach (CartLine l in lines.ToList())
                {
                    if (l.InBag > 1e-9)
                    {
                        SendByCourier = false;
                        if (l.Run(l.InBag)) { done.Add(Label(l, l.InBag)); bagKg += l.BagKg; }
                        else failed.Add(Label(l, l.InBag));
                    }
                    if (l.ByTruck > 1e-9)
                    {
                        SendByCourier = true;
                        if (l.Run(l.ByTruck)) { done.Add(Label(l, l.ByTruck)); truckKg += l.TruckKg; }
                        else failed.Add(Label(l, l.ByTruck));
                    }
                }
            }
            finally
            {
                _quiet--;
            }
            // 购入家具、手机等会同步结算任务。奖励另列，不能把它抵成商品折扣。
            Money bonus = Money.Zero;
            for (int i = firstEntry; i < Ledger.Entries.Count; i++)
            {
                var entry = Ledger.Entries[i];
                if (entry.Category == "任务奖励" && entry.Amount.IsPositive) bonus += entry.Amount;
            }
            Money spent = before - Ledger.Balance + bonus;
            int unused = _prepaidCars;
            _prepaidCars = 0;
            if (unused > 0)
            {
                Ledger.Credit(Clock.Today, "运费", fee * unused, "没用上的车退运费");
                cars -= unused;
            }
            lines.Clear();
            if (done.Count == 0) return false;
            var tail = new List<string>();
            if (bonus.IsPositive) tail.Add($"任务奖励另入账 {bonus}");
            if (bagKg > 1e-9) tail.Add($"{bagKg:0.##} 千克装进背包");
            if (truckKg > 1e-9)
                tail.Add(cars > 0 ? $"{truckKg:0.##} 千克叫了 {cars} 辆面包车（运费 {fee * cars}），大约 {minutes} 分钟送到{destName}"
                    : $"{truckKg:0.##} 千克装上刚才叫的车，一起送到{destName}");
            Say($"{title}：{string.Join("、", done)}" + (spent.IsPositive ? $"，货款 {spent}" : "") + (tail.Count > 0 ? "；" + string.Join("；", tail) : "") + "。"
                + (failed.Count > 0 ? $"没办成的：{string.Join("、", failed)}。" : ""));
            return true;
        }

        // ---------- 打电话叫货车搬东西 ----------

        private string _truckDestinationId;

        public OwnedShop TruckDest => ShopAt(TruckDestination);

        public Place TruckDestination => City.HasPlace(_truckDestinationId) ? City.GetPlace(_truckDestinationId)
            : ResolveCourierShop(CourierDest, !InPlayerShop)?.Place ?? Home;

        public IEnumerable<Place> TruckDestinations => ResidentialPlaces.Where(CanSleepAt)
            .OrderBy(place => place != Home).ThenBy(DistrictTierOf).ThenBy(place => place.Name)
            .Concat(MyShops.Select(shop => shop.Place));

        public string CartResidenceBlocker(Place place) => place?.Kind != PlaceKind.Home
            ? "请选择可收货的自家住宅" : TruckDestinationBlocker(place);

        public bool SelectCartResidence(Place place)
        {
            if (!CartRequiresHomeDelivery) return false;
            if (CartResidenceBlocker(place) is string blocker) return Fail(blocker + "。");
            _cartResidence = place;
            return true;
        }

        public string TruckDestinationBlocker(Place place)
        {
            if (place == null) return "请选择送货地址";
            if (place == CurrentPlace) return "你就在这里，选个别的地方";
            if (DistrictAccessBlocker(place) is string locked) return locked;
            if (place.Kind == PlaceKind.Home ? !CanSleepAt(place) : ShopAt(place)?.Rented != true)
                return "这里目前不能收货";
            var route = PlanTrip(place.NodeId, StandOf(place), out _);
            if (route == null) return "货车无法到达这里";
            int blocked = BlockedDistrictOnTrip(route);
            return blocked > 0 ? "路线经过尚未开放的" + DistrictName(blocked) + "片区" : null;
        }

        public bool SelectTruckDestination(Place place)
        {
            if (TruckDestinationBlocker(place) is string blocker) return Fail(blocker + "。");
            _truckDestinationId = place.Id;
            return true;
        }

        public (Money fee, int minutes) TruckQuote(Place place) => CourierQuoteTo(place);
        public string TruckDestBlocker => TruckDestinationBlocker(TruckDestination);

        public int TruckCars
        {
            get
            {
                var place = TruckDestination;
                string key = place.Kind == PlaceKind.Home ? RunKey(null, place) : RunKey(ShopAt(place));
                double free = _openRuns.TryGetValue(key, out var run) ? run.FreeKg : 0;
                return CarsFor(_truck.Where(line => line.ByTruck > 1e-9).Select(line => (line.ByWeight, line.UnitKg, line.ByTruck)), free);
            }
        }

        public Money TruckFreight => TruckCars <= 0 ? Money.Zero : TruckQuote(TruckDestination).fee * TruckCars;

        public string TruckBlocker
        {
            get
            {
                if (_truck.Count == 0) return "还没装东西";
                if (TruckDestBlocker != null) return TruckDestBlocker;
                if (TruckCars < 0) return $"有一件超过一辆面包车能装的 {CourierCapacityKg:0} 千克";
                if (Ledger.Balance < TruckFreight) return $"运费 {TruckFreight}，钱不够";
                return null;
            }
        }

        /// <summary>身上的货随时可以交给司机。在家或店内也可以从当地的后仓和临时存放发货。</summary>
        public List<MovableItem> MovableHere()
        {
            var keys = new List<string>();
            foreach (string src in new[] { "bag", "temp", "box", "shop", "locker" })
            {
                if (!SourceHere(src)) continue;
                Pantry food = FoodOf(src);
                if (food != null)
                {
                    if (food.RiceKg > 1e-9) keys.Add(src + "|rice");
                    foreach (string id in food.Ingredient.Where(b => b.Count > 0).Select(b => b.Id).Distinct()) keys.Add(src + "|ing:" + id);
                }
                Backpack bag = BagOf(src);
                if (bag != null)
                {
                    foreach (var kv in bag.GiftLines) keys.Add(src + "|gift:" + kv.Key);
                    foreach (var kv in bag.FurnitureLines) keys.Add(src + "|furn:" + kv.Key);
                }
                Stock parts = PartsOf(src);
                if (parts != null)
                {
                    foreach (StockLine l in parts.Lines()) keys.Add($"{src}|part:{l.Part.Id}");
                    foreach (var kv in parts.GoodsLines()) keys.Add(src + "|goods:" + kv.Key);
                }
            }
            return keys.Select(k => DescribeMove(k, out _)).Where(m => m != null && m.Have > 1e-9).ToList();
        }

        /// <summary>把这里的一样东西装进货车装货单（还没出发，随时可以拿下来）。</summary>
        public bool AddToTruck(string key, double amount)
        {
            MovableItem m = DescribeMove(key, out _);
            if (m == null) return Fail("这里没有这个。");
            if (TruckDestBlocker != null) return Fail(TruckDestBlocker + "。");
            double left = m.Have - TruckAmount(key);
            amount = Math.Min(amount, left);
            if (!m.ByWeight) amount = Math.Floor(amount + 1e-9);
            if (amount <= 1e-9) return Fail("已经全装上了。");
            PutLine(_truck, new CartLine
            {
                Key = key,
                Name = $"{m.Name}（{m.Where}）",
                ByWeight = m.ByWeight,
                UnitKg = m.UnitKg,
                Run = n => ShipFromHere(key, n),
            }, amount);
            return true;
        }

        /// <summary>货车出发：一起付运费，装货单上的东西从原处拿走，送到选好的地方。</summary>
        public bool DispatchTruck()
        {
            string why = TruckBlocker;
            if (why != null) return Fail(why + "。");
            bool keep = SendByCourier;
            var place = TruckDestination;
            try { return RunLines(_truck, ShopAt(place), TruckCars, $"{TruckDriverName}把东西装上车了",
                TruckQuote(place), place.Kind == PlaceKind.Home ? place : null); }
            finally
            {
                SendByCourier = keep;
                TrackTempClocks();
            }
        }

        private bool SourceHere(string src)
        {
            switch (src)
            {
                case "bag": return true;
                case "temp": return AtHome || InPlayerShop;
                case "box": return AtHome || HasSecondaryResidenceWarehouse;
                case "shop":
                case "locker": return InPlayerShop;
                default: return false;
            }
        }

        private static string SourceName(string src)
        {
            switch (src)
            {
                case "bag": return "身上";
                case "temp": return "临时存放";
                case "box": return "家中后仓";
                case "shop": return "店里后仓";
                default: return "店里纸箱";
            }
        }

        private Backpack TempHere => AtHome ? HomeTemp : InPlayerShop ? ShopTemp : null;

        private Pantry FoodOf(string src) =>
            src == "bag" ? Backpack.Food : src == "box" ? WarehouseBagHere.Food : src == "locker" ? ShopLocker.Food : src == "temp" ? TempHere?.Food : null;

        private Backpack BagOf(string src) =>
            src == "bag" ? Backpack : src == "box" ? WarehouseBagHere : src == "locker" ? ShopLocker : src == "temp" ? TempHere : null;

        private Stock PartsOf(string src) =>
            src == "bag" ? Cargo : src == "box" ? WarehousePartsHere : src == "shop" ? PlayerShop.Stock : src == "temp" && AtHome ? HomeTempParts : null;

        private MovableItem DescribeMove(string key, out CourierItem unit)
        {
            unit = null;
            string[] kk = (key ?? "").Split('|');
            if (kk.Length != 2 || !SourceHere(kk[0])) return null;
            string src = kk[0];
            string[] k = kk[1].Split(':');
            string id = k.Length > 1 ? (k[0] == "part" ? k[1] : kk[1].Substring(k[0].Length + 1)) : null;
            var m = new MovableItem { Key = key, Where = SourceName(src) };
            Pantry food = FoodOf(src);
            Backpack bag = BagOf(src);
            Stock parts = PartsOf(src);
            switch (k[0])
            {
                case "part":
                    if (parts == null || !PartCatalog.Exists(id)) return null;
                    PartDef p = PartCatalog.Get(id);
                    m.Have = parts.Count(p);
                    m.Name = p.Name;
                    unit = new CourierItem { Kind = CourierItemKind.Part, Id = id, Count = 1 };
                    break;
                case "goods":
                    if (parts == null || Gifts.Get(id) == null) return null;
                    m.Have = parts.GoodsCount(id);
                    m.Name = Gifts.Get(id).Name;
                    unit = new CourierItem { Kind = CourierItemKind.Goods, Id = id, Count = 1 };
                    break;
                case "rice":
                    if (food == null) return null;
                    m.Have = food.RiceKg;
                    m.Name = "大米";
                    m.ByWeight = true;
                    unit = new CourierItem { Kind = CourierItemKind.Rice, Id = "rice", Kg = 1 };
                    break;
                case "ing":
                    if (food == null) return null;
                    m.Have = food.IngredientCount(id);
                    m.Name = Ingredients.Get(id)?.Name ?? id;
                    unit = new CourierItem { Kind = CourierItemKind.Ingredient, Id = id, Count = 1 };
                    break;
                case "gift":
                    if (bag == null || Gifts.Get(id) == null) return null;
                    m.Have = bag.GiftCount(id);
                    m.Name = Gifts.Get(id).Name;
                    unit = new CourierItem { Kind = CourierItemKind.Gift, Id = id, Count = 1 };
                    break;
                case "furn":
                    if (bag == null || FurnitureCatalog.Get(id) == null) return null;
                    m.Have = bag.FurnitureCount(id);
                    m.Name = FurnitureCatalog.Get(id).Name;
                    unit = new CourierItem { Kind = CourierItemKind.Furniture, Id = id, Count = 1 };
                    break;
                default:
                    return null;
            }
            m.UnitKg = CourierItemKg(unit);
            m.Category = unit.Kind switch
            {
                CourierItemKind.Part => PartCatalog.CategoryName(PartCatalog.Get(unit.Id).Category),
                CourierItemKind.Furniture => "家具",
                CourierItemKind.Rice or CourierItemKind.Ingredient => "米与生鲜",
                _ => ShelfKinds.ForGift(unit.Id)?.Name ?? "其他商品",
            };
            return m;
        }

        /// <summary>从原处拿出 amount 装上去 <see cref="TruckDest"/> 的车（运费已经在出发时付过）。</summary>
        private bool ShipFromHere(string key, double amount)
        {
            MovableItem m = DescribeMove(key, out CourierItem unit);
            if (m == null || amount <= 1e-9) return false;
            if (m.Have + 1e-9 < amount) return Fail($"{m.Where}的{m.Name}没有这么多了。");
            string src = key.Split('|')[0];
            var items = new List<CourierItem>();
            int n = (int)Math.Round(amount);
            Pantry food = FoodOf(src);
            Backpack bag = BagOf(src);
            Stock parts = PartsOf(src);
            switch (unit.Kind)
            {
                case CourierItemKind.Part:
                    PartDef p = PartCatalog.Get(unit.Id);
                    parts.TryRemove(p, n);
                    items.Add(new CourierItem { Kind = unit.Kind, Id = unit.Id, Count = n });
                    break;
                case CourierItemKind.Goods:
                    for (int i = 0; i < n; i++)
                    {
                        int expiry = parts.GoodsExpiry(unit.Id); bool chilled = parts.GoodsChilled(unit.Id);
                        parts.TryRemoveGoods(unit.Id, 1);
                        items.Add(new CourierItem { Kind = unit.Kind, Id = unit.Id, Count = 1, ExpireDay = expiry, Chilled = chilled });
                    }
                    break;
                case CourierItemKind.Rice:
                    food.RiceKg = Math.Max(0, food.RiceKg - amount);
                    items.Add(new CourierItem { Kind = unit.Kind, Id = "rice", Kg = amount });
                    break;
                case CourierItemKind.Ingredient:
                    var taken = new List<FoodBatch>();
                    MoveBatches(food.Ingredient, taken, unit.Id, n);
                    foreach (FoodBatch b in taken)
                        items.Add(new CourierItem { Kind = unit.Kind, Id = b.Id, Count = b.Count, ExpireDay = FoodBatch.NoExpiry, MarketFish = b.MarketFish });
                    break;
                case CourierItemKind.Gift:
                    for (int i = 0; i < n; i++) bag.TakeGift(unit.Id);
                    items.Add(new CourierItem { Kind = unit.Kind, Id = unit.Id, Count = n });
                    break;
                case CourierItemKind.Furniture:
                    bag.TakeFurniture(unit.Id, n);
                    items.Add(new CourierItem { Kind = unit.Kind, Id = unit.Id, Count = n });
                    break;
            }
            ApplyCargoLimit();
            var place = TruckDestination;
            var dest = ShopAt(place);
            bool ok = true;
            foreach (CourierItem it in items)
                if (!Ship(dest, null, Money.Zero, m.Name, it, "装了", place.Kind == PlaceKind.Home ? place : null))
                {
                    PutBack(src, it);
                    ok = false;
                }
            ApplyCargoLimit();
            return ok;
        }

        private void PutBack(string src, CourierItem it)
        {
            switch (it.Kind)
            {
                case CourierItemKind.Part: PartsOf(src).ForceAdd(PartCatalog.Get(it.Id), it.Count); break;
                case CourierItemKind.Goods: PartsOf(src).ForceAddGoods(it.Id, it.Count, it.ExpireDay, it.Chilled); break;
                case CourierItemKind.Rice: FoodOf(src).RiceKg += it.Kg; break;
                case CourierItemKind.Ingredient:
                    FoodOf(src).Ingredient.Add(new FoodBatch { Id = it.Id, Name = Ingredients.Get(it.Id)?.Name ?? it.Id,
                        Count = it.Count, ExpireDay = FoodBatch.NoExpiry, MarketFish = it.MarketFish });
                    break;
                case CourierItemKind.Gift: BagOf(src).AddGift(it.Id, it.Count); break;
                case CourierItemKind.Furniture: BagOf(src).AddFurniture(it.Id, it.Count); break;
            }
        }
    }
}
