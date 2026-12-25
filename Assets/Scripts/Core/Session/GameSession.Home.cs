using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public enum ParcelKind
    {
        Furniture,
        Outfit,
        Rice,
        Gift,
    }

    /// <summary>按下单时选择的地址投递的快递。</summary>
    public sealed class Parcel
    {
        public ParcelKind Kind;
        public string Id;
        public int Count;
        public int DueDay;

        /// <summary>送往门店时记录铺面 ID。旧寄存家具的空 ID 表示主店。</summary>
        public bool ToShop;
        public string ShopId;
    }

    /// <summary>
    /// 家与店里的家具、网购快递、做饭吃饭。
    /// 买东西两条路：去家具城（当天拿，原价）或者网购（85 折，2 天后送到）。
    /// 家里的家具随时摆；店里摆家具要先歇业装修（当天剩下的时间不营业）。
    /// </summary>
    public sealed partial class GameSession
    {
        public const double OnlineDiscount = 0.85;
        public const int DeliveryDays = 2;
        public const string MallBusiness = "家具";
        public const string FarmBusiness = "农贸";
        public const int FarmOpenMinute = 2 * 60;
        public const int FarmCloseMinute = 18 * 60;
        public const double RiceBagKg = 5;
        public static readonly Money RiceBagPrice = Money.FromYuan(25);
        public const double NoBedSleepQuality = 0.6;
        public const double DecorTrafficPerPoint = 0.01;
        public const double DecorMaxPoints = 20;

        private readonly Dictionary<string, int> _furnStock = new Dictionary<string, int>();
        private readonly List<PlacedFurniture> _homeLayout = FurnitureCatalog.StartHomeLayout();
        private List<PlacedFurniture> _shopLayout => _focus.Layout;
        private readonly List<Parcel> _parcels = new List<Parcel>();
        private int _renovationDay
        {
            get => _focus.RenovationDay;
            set => _focus.RenovationDay = value;
        }

        public Pantry Pantry { get; } = new Pantry { RiceKg = 0 };
        public IReadOnlyList<PlacedFurniture> HomeLayout => _homeLayout;
        public IReadOnlyList<PlacedFurniture> ShopLayout => _shopLayout;
        public IReadOnlyList<Parcel> Parcels => _parcels;

        public IEnumerable<KeyValuePair<string, int>> FurnitureStock => _furnStock.Where(kv => kv.Value > 0);

        public int FurnitureInStock(string id) => _furnStock.TryGetValue(FurnitureCatalog.Canonical(id), out int n) ? n : 0;

        private Backpack BoxOf(bool shop) => shop ? ShopLocker : HomeBox;
        private Backpack TempOf(bool shop) => shop ? ShopTemp : HomeTemp;
        private Backpack PlacementBox(bool shop) => !shop && HasSecondaryResidenceWarehouse ? WarehouseBagHere : BoxOf(shop);
        private Backpack PlacementTemp(bool shop) => !shop && HasSecondaryResidenceWarehouse ? null : TempOf(shop);
        private double PlacementFridgeWeight(bool shop) => shop ? FridgeOf(true).WeightKg : ResidenceFridgeHere.WeightKg;

        /// <summary>店内可直接摆放随身携带的家具。</summary>
        public int FurnitureToPlace(bool shop, string id) =>
            (PlacementTemp(shop)?.FurnitureCount(id) ?? 0) + PlacementBox(shop).FurnitureCount(id) + FurnitureInStock(id)
            + (shop && InPlayerShop ? Backpack.FurnitureCount(id) : 0);

        // 局部库存优先。手动摆放和分店整套施工必须与报价使用相同的来源。
        private void ConsumePlacementFurniture(bool shop, string id)
        {
            if (PlacementTemp(shop)?.TakeFurniture(id, 1) == true || PlacementBox(shop).TakeFurniture(id, 1)) return;
            if (FurnitureInStock(id) > 0) _furnStock[id] = FurnitureInStock(id) - 1;
            else if (shop && InPlayerShop && Backpack.TakeFurniture(id, 1)) ApplyCargoLimit();
        }

        /// <summary>在这间屋摆放时能拿来摆的全部家具（临时存放、后仓里的和以前收着的合在一起）。</summary>
        public IEnumerable<KeyValuePair<string, int>> FurnitureToPlaceList(bool shop) =>
            (PlacementTemp(shop)?.FurnitureLines ?? Enumerable.Empty<KeyValuePair<string, int>>())
                .Concat(PlacementBox(shop).FurnitureLines).Concat(FurnitureStock)
                .Concat(shop && InPlayerShop ? Backpack.FurnitureLines : Enumerable.Empty<KeyValuePair<string, int>>())
                .GroupBy(kv => kv.Key).Select(g => new KeyValuePair<string, int>(g.Key, g.Sum(kv => kv.Value)));

        /// <summary>家具放进这间屋的后仓，放不下的进临时存放。返回进临时存放的件数。</summary>
        private int StoreFurnitureHere(bool shop, string id, int count) =>
            StoreOrTemp(shop, FurnitureCatalog.Get(id)?.WeightKg ?? 0, count, n => BoxOf(shop).AddFurniture(id, n), n => TempOf(shop).AddFurniture(id, n));

        public RoomSpec ShopRoom => RoomSpec.ForShop(PlayerShop.Size);
        public RoomSpec ResidenceRoom => RoomSpec.ForResidence(HomeTier, Home?.HousingForm ?? ResidenceForm.Standard);

        // ---------- 家里的效果 ----------

        private IEnumerable<FurnitureDef> PlacedDefs(IEnumerable<PlacedFurniture> layout) =>
            layout.Select(p => FurnitureCatalog.GetPlaced(p.Id)).Where(d => d != null);

        /// <summary>睡眠质量倍数：摆出来的最好的床 + 空调/风扇/窗帘 + 装饰分（上限 +0.08）。没有床只能睡地上。</summary>
        public double HomeSleepQuality => HasSecondaryResidenceWarehouse
            ? ResidenceSleepQuality(SecondaryLayoutHere(), CurrentPlace.Id, ResidentialTier(CurrentPlace))
            : PrimaryHomeSleepQuality;

        private static double BedSleepQuality(IEnumerable<FurnitureDef> defs) =>
            defs.Where(d => d.Role == FurnitureRole.Bed).Select(d => d.BedQuality).DefaultIfEmpty(NoBedSleepQuality).Max();

        public double PrimaryHomeSleepQuality => ResidenceSleepQuality(_homeLayout, Home.Id, HomeTier);

        private double ResidenceSleepQuality(IEnumerable<PlacedFurniture> layout, string placeId, int tier)
        {
            var defs = PlacedDefs(layout).ToList();
            double bed = BedSleepQuality(defs);
            double bonus = defs.Where(d => !CityWeather.IsDevice(d.Id)).Sum(d => d.SleepBonus);
            double appeal = defs.Sum(d => d.Appeal);
            return bed + bonus + SeasonalSleepFacilityBonus(placeId) + Math.Min(0.08, 0.01 * appeal) + tier * .08;
        }

        /// <summary>每月水电（摆出来的电器）。</summary>
        public Money HomeUtilities
        {
            get => HomeUtilitiesAtDay(Clock.Today.TotalDays);
        }
        private Money HomeUtilitiesAtDay(int day)
        {
            Money total=Money.Zero;
            foreach(var d in PlacedDefs(_homeLayout))if(!CityWeather.IsDevice(d.Id)||day>=_fixedFacilityFeesFromDay)total+=d.Utilities;
            return total;
        }

        public bool HomeHas(FurnitureRole role) => PlacedDefs(_homeLayout).Any(d => d.Role == role);
        private bool ResidenceHasHere(FurnitureRole role) =>
            CanDecorateCurrentResidence && PlacedDefs(CurrentResidenceLayout).Any(d => d.Role == role);

        public double ShopDecorAppeal => Math.Min(DecorMaxPoints, PlacedDefs(_shopLayout).Sum(d => d.Appeal));

        public double ShopDecorTrafficMultiplier => 1.0 + DecorTrafficPerPoint * ShopDecorAppeal;

        // ---------- 买 ----------

        // 家具城的买法（购物车、结算、货车）见 GameSession.Mall.cs。

        public Money OnlinePrice(ParcelKind kind, string id)
        {
            switch (kind)
            {
                case ParcelKind.Furniture:
                    FurnitureDef f = FurnitureCatalog.Get(id);
                    return f == null ? Money.Zero : f.Price.Scale(OnlineDiscount);
                case ParcelKind.Outfit:
                    OutfitDef o = Outfits.Get(id);
                    return o == null ? Money.Zero : o.Price.Scale(OnlineDiscount);
                case ParcelKind.Gift:
                    GiftDef g = Gifts.Get(id);
                    return g == null ? Money.Zero : g.Price.Scale(OnlineDiscount);
                default:
                    return RiceBagPrice;
            }
        }

        /// <summary>网购，2 天后送到选择的门店或家里。</summary>
        public bool OrderOnline(ParcelKind kind, string id, int count = 1, OwnedShop destination = null)
        {
            if (IsGameOver || count <= 0) return false;
            string appBlock = AppBlocker(PhoneApps.Shop);
            if (appBlock != null) return Fail(appBlock);
            if (destination != null && ShopAt(destination.Place.Id) != destination) return Fail("所选收货门店已不可用。");
            string name;
            switch (kind)
            {
                case ParcelKind.Furniture:
                    FurnitureDef f = FurnitureCatalog.Get(id);
                    if (f == null || f.Starter || f.Honor) return false;
                    if (f.Id == HomeWorkbenchId) return Fail("居家办公台在新桥数码出售。");
                    id = f.Id;
                    name = f.Name;
                    break;
                case ParcelKind.Outfit:
                    OutfitDef o = Outfits.Get(id);
                    if (o == null || o.StarterOnly) return false;
                    if (_ownedOutfits.Contains(id) || _parcels.Any(p => p.Kind == ParcelKind.Outfit && p.Id == id)) return Fail("这件已经有了（或者在路上）。");
                    name = o.Name;
                    count = 1;
                    break;
                case ParcelKind.Gift:
                    GiftDef gd = Gifts.Get(id);
                    if (gd == null) return false;
                    if (ClothingProducts.IsClothing(id)) return Fail("个人衣服请在网购衣服分类下单；经营服装请从线下服装货源进货。");
                    if (gd.LimitedEdition) return Fail("限定模型需在漫展现场采购，普通网购不出售。 ");
                    if (FishingCatalog.HasCatchBonus(gd.IngredientId)) return Fail("请到农贸市场查看本周到货，也可以自己钓。");
                    name = gd.Name;
                    break;
                default:
                    name = "大米 5 千克";
                    id = "rice";
                    break;
            }
            Money total = OnlinePrice(kind, id) * count;
            var attribution = destination == null || kind == ParcelKind.Outfit ? null
                : kind == ParcelKind.Furniture
                    ? new LedgerAttribution(LedgerBusinessKind.AssetInvestment, shopId: destination.Place.Id, transactionKind: "店铺设施")
                    : LedgerAttribution.ForShop(destination.Place.Id, transactionKind: "采购");
            if (!Ledger.TryDebit(Clock.Today, "网购", total, name + (count > 1 ? "×" + count : ""), attribution)) return Fail("钱不够。");
            _parcels.Add(new Parcel { Kind = kind, Id = id, Count = count, DueDay = Clock.Today.TotalDays + DeliveryDays,
                ToShop = destination != null, ShopId = destination?.Place.Id });
            RememberPurchaseDelivery(destination);
            Say($"下单了「{name}」，{DeliveryDays} 天后送到{CourierDestName(destination)}。");
            return true;
        }

        internal void AddFurniture(string id, int count)
        {
            id = FurnitureCatalog.Canonical(id);
            _furnStock[id] = FurnitureInStock(id) + count;
        }

        private OwnedShop ParcelDestination(Parcel p) => PurchaseDeliveryShop(p.ToShop, p.ShopId);
        public string ParcelDestinationName(Parcel p) => CourierDestName(ParcelDestination(p));

        private void DeliverParcels(GameDate today)
        {
            for (int i = _parcels.Count - 1; i >= 0; i--)
            {
                Parcel p = _parcels[i];
                if (p.DueDay > today.TotalDays) continue;
                _parcels.RemoveAt(i);
                var destination = ParcelDestination(p);
                bool toShop = destination != null;
                string destinationName = CourierDestName(destination);
                if (p.ToShop && !toShop) destinationName += "（原门店已停用）";
                string what;
                switch (p.Kind)
                {
                    case ParcelKind.Furniture:
                        int over = 0;
                        WithShop(destination, () => over = StoreFurnitureHere(toShop, p.Id, p.Count));
                        string box = toShop ? "店里后仓" : "后仓";
                        what = FurnitureCatalog.Get(p.Id).Name + (p.Count > 1 ? "×" + p.Count : "")
                            + (over <= 0 ? $"（放进了{box}）" : over >= p.Count ? $"（{box}满了，放在临时存放）" : $"（{box}放不下的 {over} 件放在临时存放）");
                        break;
                    case ParcelKind.Outfit:
                        _ownedOutfits.Add(p.Id);
                        what = Outfits.Get(p.Id).Name + "（在衣柜里换上）";
                        break;
                    case ParcelKind.Gift:
                        var gift = Gifts.Get(p.Id);
                        if (RestaurantIngredientsOnly(destination) && IsRawIngredientProduct(p.Id))
                        {
                            what = UnpackRestaurantIngredient(destination, new CourierItem { Kind = CourierItemKind.Gift, Id = p.Id, Count = p.Count });
                            break;
                        }
                        what = gift.Name + (p.Count > 1 ? "×" + p.Count : "");
                        if (toShop)
                        {
                            WithShop(destination, () => StoreOrTemp(true, gift.WeightKg, p.Count,
                                n => ShopLocker.AddGift(p.Id, n), n => ShopTemp.AddGift(p.Id, n)));
                            what += "（已放进门店后仓）";
                        }
                        else
                        {
                            Backpack.AddGift(p.Id, p.Count);
                            ApplyCargoLimit();
                            what += "（已放进背包）";
                        }
                        break;
                    default:
                        double kg = RiceBagKg * p.Count;
                        if (RestaurantIngredientsOnly(destination))
                        {
                            what = UnpackRestaurantIngredient(destination, new CourierItem { Kind = CourierItemKind.Rice, Kg = kg });
                            break;
                        }
                        if (toShop) WithShop(destination, () => StoreRiceOrTemp(true, kg));
                        else HomeBox.Food.RiceKg += kg;
                        what = $"大米 {kg:0} 千克" + (toShop ? "（已放进门店后仓）" : "（已放进家中后仓）");
                        break;
                }
                if (p.Kind is ParcelKind.Gift or ParcelKind.Rice)
                    RecordShopPurchaseReceipt(destination, Clock.Now.TotalMinutes, "网购");
                AudioCue?.Invoke(CurrentPlace == (destination?.Place ?? Home)
                    ? SessionAudioCue.Doorbell : SessionAudioCue.ParcelDrop);
                Popup?.Invoke("快递到了", $"送达{destinationName}：{what}");
            }
        }

        // ---------- 摆放 ----------

        public bool IsRenovating => _renovationDay == Clock.Today.TotalDays;

        /// <summary>店里摆家具要装修：当天剩下的时间歇业。已经在装修就直接可以。</summary>
        public bool BeginRenovation()
        {
            if (!InPlayerShop) return Fail("要在自己的店里装修。");
            if (IsRenovating) return true;
            _renovationDay = Clock.Today.TotalDays;
            CancelPlayerRestaurantWork();
            PlayerShop.ForcedClosed = true;
            Say("今天歇业装修，明天恢复营业。");
            return true;
        }

        private List<PlacedFurniture> LayoutOf(bool shop) => shop ? _shopLayout : _homeLayout;
        private List<PlacedFurniture> PlacementLayout(bool shop) => !shop && HasSecondaryResidenceWarehouse
            ? SecondaryLayoutHere() : LayoutOf(shop);

        private bool CanEdit(bool shop) => FurnitureEditBlocker(shop) is not string reason || Fail(reason);

        public string FurnitureEditBlocker(bool shop)
        {
            if (!shop && !CanDecorateCurrentResidence) return "要在自己的住处才能摆。";
            if (LifeQuietBlock(shop ? PlayerShopPlace.Id : CurrentPlace.Id)) return "已和邻居约定白天处理，请在07:00–22:00调整摆设。";
            if (shop && IsDedicatedVenue(PlayerShopPlace)) return "专用场馆保留原用途，不能按普通商铺装修。";
            if (shop)
            {
                if (!InPlayerShop) return "要在自己的店里才能摆。";
                if (!CanEditShop) return "请先歇业装修，才能调整店内摆设。";
            }
            return null;
        }

        public string PlacementError(bool shop, FurnitureDef def, PlacedFurniture cand, int ignore, IReadOnlyList<RectD> extra = null)
        {
            if (shop && def.Honor) return "荣誉家具只能摆在住宅。";
            if (def.Id == HomeWorkbenchId && (shop || !CanDecorateCurrentResidence))
                return "请在可入住的自家住宅安装居家办公台。";
            int capacity = PetShopCatalog.HouseCapacity(def.Id);
            if (capacity > 0 || PetShopCatalog.IsToyFixture(def.Id))
            {
                if (!shop || !IsPetShop(_focus)) return "代养设施只能摆在宠物用品店。";
                if (PetShopCatalog.IsToyFixture(def.Id))
                {
                    var house = PetHouse(_focus);
                    if (house == null) return "先摆好宠物屋。";
                    var area = RoomPlanner.Footprint(ShopRoom,FurnitureCatalog.Get(house.Id),house);
                    if (!PetToyInReach(cand,area)) return "把玩具摆在围栏内或紧挨着宠物屋。";
                }
                if (capacity > 0)
                {
                    if (capacity > PetShopCatalog.MaximumCapacity(_focus.Place.Size)) return "这间铺子放不下该规格的宠物屋。";
                    if (capacity < PetGuests(_focus).Count) return "新的宠物屋名额少于当前在店宠物。";
                    if (ignore < 0 && capacity > PetCapacity(_focus) + 4) return "请先摆好前一规格的宠物屋。";
                    if (ignore < 0) ignore = _shopLayout.IndexOf(PetHouse(_focus));
                }
            }
            string limit=ShopFixturePlacementBlocker(shop,def,ignore);if(limit!=null)return limit;
            RoomSpec room = shop ? ShopRoom : CurrentResidenceRoom;
            return RoomPlanner.Check(room, PlacementLayout(shop), def, cand, ignore, extra);
        }

        /// <summary>把手边的家具摆出来：先用临时存放里的，再用后仓里的，最后是以前收着的。</summary>
        public bool PlaceFromStock(bool shop, string id, PlacedFurniture at, IReadOnlyList<RectD> extra = null)
        {
            id = FurnitureCatalog.Canonical(id);
            FurnitureDef def = FurnitureCatalog.Get(id);
            if (def == null || FurnitureToPlace(shop, id) <= 0) return Fail("这件家具已不在可摆放的库存里。");
            if (!CanEdit(shop)) return false;
            string err = PlacementError(shop, def, at, -1, extra);
            if (err != null) return Fail(err);
            RememberLayout(shop);
            ConsumePlacementFurniture(shop, id);
            var oldHouse = shop && PetShopCatalog.HouseCapacity(id) > 0 ? PetHouse(_focus) : null;
            if (oldHouse != null)
            {
                _shopLayout.Remove(oldHouse);
                StoreFurnitureHere(true, oldHouse.Id, 1);
            }
            TrackTempClocks();
            RecordLifeNoise(shop ? PlayerShopPlace.Id : CurrentPlace.Id);
            PlacementLayout(shop).Add(new PlacedFurniture { Id = id, X = at.X, Z = at.Z, Rot = at.Rot });
            if (shop) ApplyUpgrades();
            return true;
        }

        public bool MoveFurniture(bool shop, int index, PlacedFurniture at, IReadOnlyList<RectD> extra = null)
        {
            List<PlacedFurniture> l = PlacementLayout(shop);
            if (index < 0 || index >= l.Count || !CanEdit(shop)) return false;
            FurnitureDef def = FurnitureCatalog.GetPlaced(l[index].Id);
            string err = PlacementError(shop, def, at, index, extra);
            if (err != null) return Fail(err);
            bool changed = l[index].X != at.X || l[index].Z != at.Z || l[index].Rot != at.Rot;
            RememberLayout(shop);
            l[index].X = at.X;
            l[index].Z = at.Z;
            l[index].Rot = at.Rot;
            if (changed) RecordLifeNoise(shop ? PlayerShopPlace.Id : CurrentPlace.Id);
            return true;
        }

        /// <summary>把摆出来的家具收起来：放进这间屋的后仓，放不下的进临时存放。</summary>
        public bool StoreFurniture(bool shop, int index)
        {
            List<PlacedFurniture> l = PlacementLayout(shop);
            if (index < 0 || index >= l.Count || !CanEdit(shop)) return false;
            if (shop && PetShopCatalog.HouseCapacity(l[index].Id) > 0 && PetsStaying(_focus))
                return Fail("宠物屋里还有客人。可以摆放更大的宠物屋直接替换。");
            if (FurnitureCatalog.Get(l[index].Id)?.Role == FurnitureRole.Fridge
                && PlacementFridgeWeight(shop) > FridgeCapacityOf(l.Where((_, i) => i != index)) + 1e-9)
                return Fail("冰箱里还有食物，先取出一些再收起冰箱。不能丢失冷藏食物。");
            RememberLayout(shop);
            string id = l[index].Id;
            l.RemoveAt(index);
            if (!shop && HasSecondaryResidenceWarehouse) PlacementBox(false).AddFurniture(id, 1);
            else StoreFurnitureHere(shop, id, 1);
            TrackTempClocks();
            if (shop) ApplyUpgrades();
            return true;
        }

        // ---------- 农贸市场 ----------

        public bool IsFarmMarketOpen => Clock.MinuteOfDay >= FarmOpenMinute && Clock.MinuteOfDay < FarmCloseMinute;

        private bool AtFarmMarket => CurrentPlace != null && CurrentPlace.Business == FarmBusiness;

        private static int FarmRiceBags(double kg)
        {
            double bags = kg / Gifts.Get("produce:rice").WeightKg;
            return bags > 0 && bags <= 100 && Math.Abs(bags - Math.Round(bags)) < 1e-8
                ? (int)Math.Round(bags) : 0;
        }

        private bool BuyFarmWholesale(string id, int count)
        {
            if (!AtFarmMarket) return Fail("请到农贸市场批发采购。");
            return BuyRetailWholesale(CurrentPlace.Id, id, count, !SendByCourier, CourierShop(false)?.Place.Id);
        }

        public bool BuyRice(double kg)
        {
            int bags = FarmRiceBags(kg);
            return bags > 0 ? BuyFarmWholesale("produce:rice", bags) : Fail("大米按每袋 0.5 千克采购。");
        }

        public bool BuyIngredient(string id, int count) => BuyFarmWholesale("produce:" + id, count);

        // ---------- 做饭、吃饭 ----------

        private IEnumerable<Pantry> HomeCookingSupplies()
        {
            yield return Backpack.Food;
            yield return HomeBox.Food;
        }

        public double HomeCookingRiceKg => HomeCookingSupplies().Sum(source => source.RiceKg);

        public int HomeCookingIngredientCount(string id) =>
            HomeCookingSupplies().Sum(source => source.IngredientCount(id));

        public string HomeCookingFishWorkEffect(string fishId, Func<string, string> translate = null) =>
            HomeCookingSupplies().Select(source => source.NextIngredient(fishId))
                .FirstOrDefault(batch => batch != null) is { MarketFish: false } ? FishMealWorkEffect(fishId, translate) : null;

        /// <summary>用电饭锅开始焖一锅饭（要有小桌上的电饭锅）。点了就开始，40 分钟后才好，期间锅里不能动；人可以去干别的。</summary>
        public bool CookRice(double kg, string ingredientId, string fishId = null)
        {
            if (CurrentPlace != Home) return Fail("要在家里做饭。");
            if (!HomeHas(FurnitureRole.Cooker)) return Fail("屋里没摆电饭锅。");
            if (!Pantry.StartCook(kg, ingredientId, Clock.Now.TotalMinutes, HomeCookingSupplies(), out string err, fishId)) return Fail(err);
            ApplyCargoLimit();
            if (!OpeningMealTutorialPending) Say($"开始焖饭了，大约 {Pantry.CookMinutes} 分钟后好。");
            return true;
        }

        /// <summary>焖饭到点了：饭放进“做好的饭”，等人来取。</summary>
        public void RefreshCooking() => UpdateCooking(Clock.Now);

        private void UpdateCooking(GameTimestamp now)
        {
            FoodBatch b = Pantry.FinishCook(now.TotalMinutes);
            if (b == null) return;
            RecordAchievement("ACH_FIRST_MEAL");
            if (!OpeningMealTutorialPending) Say($"饭好了 · {b.Name} ×{b.Count} 碗");
        }

        /// <summary>在家立即吃一碗熟饭。</summary>
        public bool EatBowlAtHome()
        {
            if (CurrentPlace != Home) return Fail("要在家里吃。");
            if (OpeningMealTutorialPending && OpeningMealEaten) return Fail("已经吃过一碗了，先把剩饭全部装进背包。");
            if (Player.Hunger >= 99) return Fail("不饿。");
            FoodBatch b = Pantry.TakeBowl(Pantry.Cooked);
            if (b == null) return Fail("没有做好的饭。");
            ApplyDiet(MealNutrition(b.Id), MealMood(b.Id));
            ApplyFishPotReward(b);
            Player.Hunger = Math.Min(100, Player.Hunger + b.Hunger);
            Player.Health = Math.Min(100, Player.Health + b.Health);
            if (OpeningMealTutorialPending)
            {
                Flags.Add("tutorial:opening-meal-eaten");
                if (Pantry.CookedBowls == 0) CompleteOpeningMealTutorial();
            }
            return true;
        }

        /// <summary>把锅里做好的饭装进饭盒放进背包（每盒 0.5 千克，算负重），饭点从背包里拿出来吃。</summary>
        public bool PackLunch(int bowls)
        {
            if (CurrentPlace != Home) return Fail("要在家里装饭盒。");
            if (OpeningMealTutorialPending && !OpeningMealEaten) return Fail("先吃一碗，再把剩饭全部装进背包。");
            if (Pantry.CookedBowls == 0) return Fail("没有做好的饭。");
            int fit = (int)Math.Floor(FreeKg / Backpack.LunchboxKg + 1e-9);
            if (fit <= 0) return CanCarry(Backpack.LunchboxKg);
            int moved = 0;
            while (moved < Math.Min(bowls, fit))
            {
                FoodBatch b = Pantry.TakeBowl(Pantry.Cooked);
                if (b == null) break;
                Backpack.Food.Packed.Add(b);
                moved++;
            }
            ApplyCargoLimit();
            if (moved > 0 && OpeningMealEaten && Pantry.CookedBowls == 0 && OpeningMealTutorialPending)
            {
                bool combined = StreetOpening && !OpeningGuidesFinished && !QuestCompleted("first_meal")
                    && !Ledger.HasSource(Quests.CashRewardSource("first_meal"));
                CompleteOpeningMealTutorial();
                if (combined) return true;
            }
            Say($"装了 {moved} 个饭盒放进背包。" + (moved < bowls && Pantry.CookedBowls > 0 ? "背包装不下了，剩下的还在锅里。" : ""));
            return true;
        }

        /// <summary>一顿最多吃到饱多少。</summary>
        public const double MealGain = 60;

        private bool _eating;
        private long _lastAutomaticMealMinute=-1;

        private double EatFrom(System.Collections.Generic.List<FoodBatch> list)
        {
            double gain = 0, nutrition = 0, mealMood = 0, fastNutrition = 0, mood = 0;
            int bowls = 0;
            while (gain < MealGain && Player.Hunger + gain < 100)
            {
                FoodBatch b = Pantry.TakeBowl(list);
                if (b == null) break;
                gain += b.Hunger;
                ApplyFishPotReward(b);
                var fast = FastFoodCatalog.Packed(b.Id);
                if (fast == null) { nutrition += MealNutrition(b.Id); mealMood += MealMood(b.Id); bowls++; }
                else { fastNutrition += fast.Nutrition; mood += fast.Mood; }
                if (fast?.Drink == true) break;
                Player.Health = Math.Min(100, Player.Health + b.Health);
            }
            ApplyDiet((bowls > 0 ? nutrition / bowls : 0) + fastNutrition,
                (bowls > 0 ? mealMood / bowls : 0) + mood); // One meal, regardless of bowl count.
            return gain;
        }

        /// <summary>
        /// 到饭点或饿了自动吃饭，依次使用家里的熟饭、当前地点冰箱和背包。
        /// </summary>
        public sealed class DeliveryMeal
        {
            public readonly string Name;
            public readonly int Price, Hunger, Health, Mood, Energy;
            public DeliveryMeal(string name, int price, int health, int mood, int energy)
            { Name = name; Price = price; Hunger = 65; Health = health; Mood = mood; Energy = energy; }
            public string Effects => $"饱腹 +{Hunger}"
                + (Health < 0 ? $" · 健康及上限 {SignedDiet(Health)}" : Health > 0 ? $" · 健康 {SignedDiet(Health)}" : "")
                + (Mood != 0 ? $" · 心情 {SignedDiet(Mood)}" : "")
                + (Energy != 0 ? $" · 精力 {SignedDiet(Energy)}" : "");
        }
        public static readonly IReadOnlyList<DeliveryMeal> DeliveryMeals = Array.AsReadOnly(new[]
        {
            new DeliveryMeal("便宜外卖", 25, -5, 0, 0),
            new DeliveryMeal("中档外卖", 100, 0, 0, 0),
            new DeliveryMeal("精致外卖", 300, 0, 10, 0),
            new DeliveryMeal("豪华外卖", 800, 0, 20, 20),
        });
        public bool MealDeliveryEnabled => Flags.Contains("life:meal-delivery");
        public int MealDeliveryTier
        {
            get
            {
                for (int i = DeliveryMeals.Count - 1; i > 0; i--)
                    if (Flags.Contains("life:meal-delivery-tier:" + i)) return i;
                return 0;
            }
        }
        public DeliveryMeal SelectedDeliveryMeal => DeliveryMeals[MealDeliveryTier];
        public void SelectMealDeliveryTier(int tier)
        {
            if (tier < 0 || tier >= DeliveryMeals.Count) return;
            for (int i = 0; i < DeliveryMeals.Count; i++) Flags.Remove("life:meal-delivery-tier:" + i);
            Flags.Add("life:meal-delivery-tier:" + tier);
        }
        public void AcknowledgeMealDeliveryGuide() => Flags.Remove(MealDeliveryGuidePending);
        public void ToggleMealDelivery()
        {
            if (Flags.Remove("life:meal-delivery")) return;
            Flags.Add("life:meal-delivery");
            Flags.Remove(MealDeliveryGuidePending);
        }

        public string OrderDeliveryMealBlocker(int tier)
        {
            string appBlocker = AppBlocker(PhoneApps.FoodDelivery);
            if (appBlocker != null) return appBlocker;
            if (tier < 0 || tier >= DeliveryMeals.Count) return "请选择一份外卖。";
            if (IsGameOver || IsContractWorking || _sleeping || _eating || Racing || CityActivityExclusive)
                return "请在当前工作或活动结束后点餐。";
            if (Player.Hunger >= 95) return "现在还很饱，饿了再点餐。";
            var price = Money.FromYuan(DeliveryMeals[tier].Price);
            return Ledger.CanAfford(price) ? null : $"现金不足，这份外卖需要 {price}。";
        }

        public bool OrderDeliveryMeal(int tier)
        {
            if (OrderDeliveryMealBlocker(tier) is string blocker) return Fail(blocker);
            var delivery = DeliveryMeals[tier];
            if (!TryDeliverMeal(delivery, "手机点餐")) return Fail("现金不足，未下单。");
            Say($"{delivery.Name}已送达并用餐，花费 ¥{delivery.Price}：{delivery.Effects}。");
            if (delivery.Health < 0 && Player.Health < HospitalHealthThreshold)
            {
                _pendingHospital = true;
                ProcessPending();
            }
            return true;
        }

        private bool TryDeliverMeal(DeliveryMeal delivery, string orderSource)
        {
            if (!Ledger.TryDebit(Clock.Today, "餐饮", Money.FromYuan(delivery.Price), orderSource + " · " + delivery.Name))
                return false;
            _lastAutomaticMealMinute = Clock.Now.TotalMinutes;
            Player.Hunger = Math.Min(100, Player.Hunger + delivery.Hunger);
            double previousLoss = Player.DietHealthLoss;
            Player.ApplyDeliveryHealth(delivery.Health);
            if (previousLoss < 10 && Player.DietHealthLoss >= 10 && MealDeliveryEnabled && SelectedDeliveryMeal.Health < 0)
                Say("便宜外卖已让健康上限下降 10 点。可在手机的外卖页改选中档，或关闭自动订餐。");
            ApplyDiet(0, delivery.Mood);
            if (delivery.Energy > 0) Player.Energy = Math.Min(Player.MaxEnergy, Player.Energy + delivery.Energy);
            return true;
        }

        private bool HasAutomaticHomeMeal => CurrentPlace == Home && !OpeningMealTutorialPending && Pantry.CookedBowls > 0;

        private void EatMeal(string meal)
        {
            if (IsContractWorking || _eating) return; // Staff meals are provided at the midpoint of the assigned shift.
            if (Player.Hunger >= 90) return;
            long mealMinute=Clock.Now.TotalMinutes;
            if(_lastAutomaticMealMinute>=0&&mealMinute>=_lastAutomaticMealMinute&&mealMinute-_lastAutomaticMealMinute<30)return;
            if(EatWorkbenchMeal(meal))return;
            if(EatRestaurantMeal(meal))return;
            if (HasAutomaticHomeMeal)
            {
                Player.Hunger = Math.Min(100, Player.Hunger + EatFrom(Pantry.Cooked));
                _lastAutomaticMealMinute=mealMinute;
                SayFormatted($"{meal}在家吃了自己做的饭。");
                return;
            }
            if (CanOpenFridge && CurrentFridge.Food.Packed.Any(b => b.Count > 0)
                && (HasFridgeMeal || !HasMeal(Backpack.Food.Packed)))
            {
                Player.Hunger = Math.Min(100, Player.Hunger + EatFrom(CurrentFridge.Food.Packed));
                _lastAutomaticMealMinute=mealMinute;
                SayFormatted($"{meal}吃了{(InPlayerShop ? "当前店铺" : "住处")}冰箱里的食物。");
                return;
            }
            if (Backpack.Lunchboxes > 0)
            {
                Player.Hunger = Math.Min(100, Player.Hunger + EatFrom(Backpack.Food.Packed));
                _lastAutomaticMealMinute=mealMinute;
                ApplyCargoLimit();
                SayFormatted($"{meal}吃了背包里的食物，还剩 {Backpack.Lunchboxes} 份。");
                return;
            }
            if (MealDeliveryEnabled && HasSmartphone)
            {
                var delivery = SelectedDeliveryMeal;
                if (TryDeliverMeal(delivery, meal))
                {
                    SayFormatted($"{meal}{delivery.Name}到了，花费 ¥{delivery.Price}：{delivery.Effects}。");
                    return;
                }
                SayFormatted($"{meal}没有即食食物，{delivery.Name}需 ¥{delivery.Price}，当前现金不足，未下单。");
                return;
            }
            if (_sleeping || _skippingToOpeningNight) return;
            if (CurrentPlace == Home && OpeningMealTutorialPending && Pantry.CookedBowls > 0)
                Say("第一锅饭已经煮好。打开电饭锅，先吃一碗，再把剩饭全部装进背包。");
            else
                SayFormatted($"该吃{meal}了，可背包里没有即食食物。可以回家做饭打包，或到快餐店买外带食物。");
        }

        /// <summary>饿了随时从背包里拿一个饭盒吃（10 分钟）。</summary>
        public bool EatLunchboxNow(string foodId = null)
        {
            if (Player.Hunger >= 95 && FastFoodCatalog.Packed(foodId)?.Drink != true) return Fail("不饿。");
            FoodBatch b = Pantry.TakeBowl(Backpack.Food.Packed, foodId);
            if (b == null) return Fail("背包里没有这种即食食物。");
            ApplyDiet(MealNutrition(b.Id), MealMood(b.Id));
            ApplyFishPotReward(b);
            Player.Hunger = Math.Min(100, Player.Hunger + b.Hunger);
            Player.Health = Math.Min(100, Player.Health + b.Health);
            ApplyCargoLimit();
            if(FastFoodCatalog.Packed(b.Id)?.Drink!=true)_lastAutomaticMealMinute=Clock.Now.TotalMinutes;
            _eating = true;
            try { AdvanceClock(FastFoodCatalog.Packed(b.Id)?.Minutes ?? Pantry.EatMinutes); }
            finally { _eating = false; }
            Say($"吃喝了{b.Name}，背包还剩 {Backpack.Lunchboxes} 份即食食品。");
            return true;
        }

        private void OnHomeDayAdvanced(GameDate today)
        {
            ApplyHonorGrowth();
            PreserveFridges();
            DeliverParcels(today);
            List<string> lost = Pantry.Spoil(today.TotalDays);
            if (lost.Count > 0) Say("放坏扔掉了：" + string.Join("、", lost) + "。");
            foreach (OwnedShop s in _shops)
                if (s.RenovationDay != today.TotalDays) s.Sim.ForcedClosed = false;
            SpoilBackpackFood(today.TotalDays);
            List<string> boxLost = HomeBox.Food.Spoil(today.TotalDays);
            if (boxLost.Count > 0) Say("后仓里放坏扔掉了：" + string.Join("、", boxLost) + "。");
            foreach (var entry in _residenceFreight)
            {
                var residenceLost = entry.Value.Box.Food.Spoil(today.TotalDays);
                if (residenceLost.Count > 0 && City.HasPlace(entry.Key))
                    Say(PlaceTitle(City.GetPlace(entry.Key)) + "后仓里放坏扔掉了：" + string.Join("、", residenceLost) + "。");
            }
            List<string> tempLost = HomeTemp.Food.Spoil(today.TotalDays);
            if (tempLost.Count > 0) Say("家里临时存放的放坏扔掉了：" + string.Join("、", tempLost) + "。");
            foreach (OwnedShop s in _shops)
            {
                List<string> lockerLost = s.Locker.Food.Spoil(today.TotalDays).Concat(s.Temp.Food.Spoil(today.TotalDays)).ToList();
                if (lockerLost.Count > 0) Say($"{(MyShopCount > 1 ? ShopTitle(s) : "店里")}后仓里放坏扔掉了：" + string.Join("、", lockerLost) + "。");
            }
        }

        private static SaveStorage ToSaveStorage(Backpack b, Stock parts = null) => new SaveStorage
        {
            parts = parts == null ? null : Lines(parts),
            giftIds = b.GiftLines.Select(kv => kv.Key).ToArray(),
            giftCounts = b.GiftLines.Select(kv => kv.Value).ToArray(),
            rice = b.Food.RiceKg,
            ingredients = ToSave(b.Food.Ingredient),
            lunch = ToSave(b.Food.Packed),
            furnIds = b.FurnitureLines.Select(kv => kv.Key).ToArray(),
            furnCounts = b.FurnitureLines.Select(kv => kv.Value).ToArray(),
        };

        private static void FromSaveStorage(SaveStorage s, Backpack b, Stock parts = null)
        {
            b.Food.RiceKg = 0;
            b.Food.Ingredient.Clear();
            b.Food.Packed.Clear();
            b.ClearGifts();
            b.ClearFurniture();
            parts?.Clear();
            if (s == null) return;
            if (parts != null) Fill(parts, s.parts);
            string[] g = s.giftIds ?? Array.Empty<string>();
            for (int i = 0; i < g.Length; i++)
                if (Gifts.Get(g[i]) != null && s.giftCounts != null && i < s.giftCounts.Length) b.AddGift(g[i], s.giftCounts[i]);
            b.Food.RiceKg = s.rice;
            FromSave(s.ingredients, b.Food.Ingredient, rawIngredients: true);
            FromSave(s.lunch, b.Food.Packed);
            string[] f = s.furnIds ?? Array.Empty<string>();
            for (int i = 0; i < f.Length; i++)
                if (FurnitureCatalog.Get(f[i]) != null && s.furnCounts != null && i < s.furnCounts.Length) b.AddFurniture(f[i], s.furnCounts[i]);
        }

        // ---------- 存档 ----------

        private static SavePlaced[] ToSave(IEnumerable<PlacedFurniture> l) =>
            l.Select(p => new SavePlaced { id = p.Id, climateId = p.ClimateId, x = p.X, z = p.Z, rot = p.Rot, item = p.Item, displayLimit=p.DisplayLimit }).ToArray();

        /// <summary>读布局：老存档里按类别分的货架（shelf_gpu……）变成设好类别的通用货架，老杂货架变成没设置的货架。</summary>
        private static List<PlacedFurniture> FromSave(SavePlaced[] a) =>
            (a ?? Array.Empty<SavePlaced>()).Select(p => (Saved: p, Definition: FurnitureCatalog.GetPlaced(p.id)))
                .Where(entry => entry.Definition != null)
                .Select(entry =>
                {
                    var p = entry.Saved;
                    string item = p.item == "liquor" ? "snack" : p.item;
                    return new PlacedFurniture
                    {
                        Id = entry.Definition.Id, ClimateId = p.climateId, X = p.x, Z = p.z, Rot = p.rot,
                        Item = item == "computer" || ShelfKinds.Get(item) != null ? item : FurnitureCatalog.LegacyShelfKind(p.id),
                        DisplayLimit = p.displayLimit <= 0 ? 2 : Math.Max(1, Math.Min(6, p.displayLimit)),
                    };
                }).ToList();

        private static SaveBatch[] ToSave(IEnumerable<FoodBatch> l) =>
            l.Select(b => new SaveBatch { id = b.Id, name = b.Name, hunger = b.Hunger, health = b.Health, count = b.Count,
                expireDay = b.ExpireDay, chilled = b.Chilled, chilledDays = b.ChilledDays, fishPotRewardId = b.FishPotRewardId,
                marketFish = b.MarketFish }).ToArray();

        private static FoodBatch FromSaveBatch(SaveBatch b)
        {
            // Preserve historical deadlines as saved; loading must never extend shelf life.
            return new FoodBatch { Id = b.id, Name = b.name, Hunger = b.hunger, Health = b.health,
                Count = b.count, ExpireDay = b.expireDay, Chilled = b.chilled, ChilledDays = b.chilledDays, FishPotRewardId = b.fishPotRewardId,
                MarketFish = b.marketFish };
        }

        private static void FromSave(SaveBatch[] a, List<FoodBatch> into, bool rawIngredients = false, bool append = false)
        {
            if (!append) into.Clear();
            foreach (SaveBatch b in a ?? Array.Empty<SaveBatch>())
            {
                var batch = FromSaveBatch(b);
                if (rawIngredients) batch.ExpireDay = FoodBatch.NoExpiry;
                into.Add(batch);
            }
        }

        private void SaveHomeData(SaveData d)
        {
            d.home = new SaveHome
            {
                saved = true,
                fixturesV = 1,
                stockIds = _furnStock.Where(kv => kv.Value > 0).Select(kv => kv.Key).ToArray(),
                stockCounts = _furnStock.Where(kv => kv.Value > 0).Select(kv => kv.Value).ToArray(),
                homeLayout = ToSave(_homeLayout),
                shopLayout = ToSave(_shopLayout),
                parcels = _parcels.Select(p => new SaveParcel { kind = (int)p.Kind, id = p.Id, count = p.Count, dueDay = p.DueDay, toShop = p.ToShop, shopId = p.ShopId }).ToArray(),
                homeFridge = ToSaveStorage(HomeFridge), mainShopFridge = ToSaveStorage(MainShop.Fridge),
                cooked = ToSave(Pantry.Cooked),
                cooking = Pantry.Cooking == null ? null : ToSave(new[] { Pantry.Cooking.Batch }),
                cookReadyMinute = Pantry.Cooking == null ? 0 : Pantry.Cooking.ReadyMinute,
                packLunch = ToSave(Backpack.Food.Packed),
                couriers = SaveCouriers(),
                residentialFreight = _residenceFreight.Where(entry => !entry.Value.IsEmpty || entry.Value.Layout != null).Select(entry => new SaveResidentialFreight
                {
                    residenceId = entry.Key,
                    storage = ToSaveStorage(entry.Value.Box, entry.Value.Parts),
                    fridge = entry.Value.Fridge.IsEmpty ? null : ToSaveStorage(entry.Value.Fridge),
                    hasLayout = entry.Value.Layout != null,
                    layout = entry.Value.Layout == null ? null : ToSave(entry.Value.Layout),
                }).ToArray(),
                furnitureBuybacks = _furnitureBuybacks.Select(order => order.Copy()).ToArray(),
                nextFurnitureBuybackId = _nextFurnitureBuybackId,
                sendByCourier = SendByCourier,
                renovationDay = _renovationDay,
                visitTargets = _visits.Select(v => v.TargetId).ToArray(),
                visitStarts = _visits.Select(v => v.StartMinute).ToArray(),
                visitPrices = _visits.Select(v => v.Price.Cents).ToArray(),
                visitWorkStarts = _visits.Select(v => v.WorkStart).ToArray(),
                packRice = Backpack.Food.RiceKg,
                packIngredients = ToSave(Backpack.Food.Ingredient),
                packFurnIds = Backpack.FurnitureLines.Select(kv => kv.Key).ToArray(),
                packFurnCounts = Backpack.FurnitureLines.Select(kv => kv.Value).ToArray(),
                giftIds = Backpack.GiftLines.Select(kv => kv.Key).ToArray(),
                giftCounts = Backpack.GiftLines.Select(kv => kv.Value).ToArray(),
                boxGiftIds = HomeBoxLines.Select(kv => kv.Key).ToArray(),
                boxGiftCounts = HomeBoxLines.Select(kv => kv.Value).ToArray(),
                boxRice = HomeBox.Food.RiceKg,
                boxIngredients = ToSave(HomeBox.Food.Ingredient),
                boxLunch = ToSave(HomeBox.Food.Packed),
                boxFurnIds = HomeBox.FurnitureLines.Select(kv => kv.Key).ToArray(),
                boxFurnCounts = HomeBox.FurnitureLines.Select(kv => kv.Value).ToArray(),
                boxPartIds = HomeBoxParts.Lines().Select(l => l.Part.Id).ToArray(),

                boxPartCounts = HomeBoxParts.Lines().Select(l => l.Count).ToArray(),
                mallStashIds = _mallStash.Select(l => l.Id).ToArray(),
                mallStashCounts = _mallStash.Select(l => l.Count).ToArray(),
                shopLocker = ToSaveStorage(MainShop.Locker),
                homeTemp = ToSaveStorage(HomeTemp, HomeTempParts),
                shopTemp = ToSaveStorage(MainShop.Temp),
                shopBoxesGiven = MainShop.BoxesGiven,
                homeTempSince = _homeTempSince,
                shopTempSince = MainShop.TempSince,
                courierDest = CourierDest == null ? 0 : CourierDest == CourierHome ? 1 : 2,
                courierDestShop = CourierDest == null || CourierDest == CourierHome || CourierDest == CourierCurrentShop ? null : CourierDest,
                lastPurchaseDeliveryDest = _lastPurchaseDeliveryDest,
            };
            d.noPhone = !HasSmartphone;
            d.apps = _apps.ToArray();
        }

        private void RestoreHomeData(SaveData d)
        {
            SetSmartphone(!d.noPhone);
            if (HasSmartphone && d.apps != null)
            {
                _apps.Clear();
                foreach (string id in d.apps)
                    if (PhoneApps.Get(id) != null) _apps.Add(PhoneApps.Normalize(id));
                _apps.UnionWith(PhoneApps.Preinstalled);
            }
            Backpack.Food.RiceKg = 0;
            Backpack.Food.Ingredient.Clear();
            Backpack.Food.Packed.Clear();
            Backpack.ClearGifts();
            Backpack.ClearFurniture();
            HomeBox.Food.RiceKg = 0;
            HomeBox.Food.Ingredient.Clear();
            HomeBox.Food.Packed.Clear();
            HomeBox.ClearGifts();
            HomeBox.ClearFurniture();
            HomeBoxParts.Clear();
            _furnStock.Clear();
            _homeLayout.Clear();
            _shopLayout.Clear();
            _parcels.Clear();
            _mallStash.Clear();
            SaveHome h = d.home;
            RestoreCouriers(h?.couriers);
            _truckDestinationId = null;
            _residenceFreight.Clear();
            foreach (var entry in h?.residentialFreight ?? Array.Empty<SaveResidentialFreight>())
            {
                if (string.IsNullOrEmpty(entry?.residenceId)) continue;
                var storage = FreightStorageAt(City.CanonicalPlaceId(entry.residenceId));
                FromSaveStorage(entry.storage, storage.Box, storage.Parts);
                FromSaveStorage(entry.fridge, storage.Fridge);
                if (entry.hasLayout) storage.Layout = FromSave(entry.layout);
            }
            RestoreFurnitureBuybacks(h);
            SendByCourier = h != null && h.sendByCourier;
            FromSaveStorage(h?.homeFridge, HomeFridge);
            FromSaveStorage(h?.mainShopFridge, MainShop.Fridge);
            FromSaveStorage(h?.shopLocker, MainShop.Locker);
            FromSaveStorage(h?.homeTemp, HomeTemp, HomeTempParts);
            FromSaveStorage(h?.shopTemp, MainShop.Temp);
            MainShop.BoxesGiven = h != null && h.shopBoxesGiven;
            _homeTempSince = h?.homeTempSince ?? 0;
            MainShop.TempSince = h?.shopTempSince ?? 0;
            CourierDest = h == null || h.courierDest == 0 ? null
                : h.courierDest == 1 ? CourierHome
                : string.IsNullOrEmpty(h.courierDestShop) ? CourierCurrentShop : h.courierDestShop;
            _lastPurchaseDeliveryDest = h?.lastPurchaseDeliveryDest;
            if (h == null || !h.saved)
            {
                // 老存档：按原来的住处档位把买过的东西放进背包
                _homeLayout.AddRange(FurnitureCatalog.StartHomeLayout());
                HomeBox.Food.RiceKg = Pantry.StartRiceKg;
                Pantry.Cooked.Clear();
                Pantry.Cooking = null;
                _visits.Clear();
                Pantry.Packed.Clear();
                _renovationDay = -1;
                if (d.homeComfort >= 1) AddFurniture("bed_spring", 1);
                if (d.homeComfort >= 2) AddFurniture(FurnitureCatalog.AirConditioner, 1);
                if (d.homeComfort >= 3) AddFurniture(FurnitureCatalog.Curtain, 1);
                ApplyCargoLimit();
                return;
            }
            string[] ids = h.stockIds ?? Array.Empty<string>();
            for (int i = 0; i < ids.Length; i++)
                if (FurnitureCatalog.Get(ids[i]) != null && h.stockCounts != null && i < h.stockCounts.Length) AddFurniture(ids[i], h.stockCounts[i]);
            _homeLayout.AddRange(FromSave(h.homeLayout));
            _shopLayout.AddRange(FromSave(h.shopLayout));
            foreach (SaveParcel p in h.parcels ?? Array.Empty<SaveParcel>())
                _parcels.Add(new Parcel { Kind = (ParcelKind)p.kind,
                    Id = (ParcelKind)p.kind == ParcelKind.Furniture ? FurnitureCatalog.Canonical(p.id) : p.id,
                    Count = p.count, DueDay = p.dueDay, ToShop = p.toShop, ShopId = p.shopId });
            FromSave(h.cooked, Pantry.Cooked);
            Pantry.Cooking = null;
            if (h.cooking != null && h.cooking.Length > 0)
            {
                var job = new List<FoodBatch>();
                FromSave(h.cooking, job);
                if (job.Count > 0) Pantry.Cooking = new CookJob { Batch = job[0], ReadyMinute = h.cookReadyMinute };
            }
            Pantry.Packed.Clear();
            FromSave(h.packLunch, Backpack.Food.Packed);
            if (h.packed != null)
                foreach (SaveBatch b in h.packed)
                    Backpack.Food.Packed.Add(FromSaveBatch(b));
            _renovationDay = h.renovationDay;
            _visits.Clear();
            int vn = Math.Min(h.visitTargets?.Length ?? 0, Math.Min(h.visitStarts?.Length ?? 0, h.visitPrices?.Length ?? 0));
            for (int i = 0; i < vn; i++)
                _visits.Add(new HomeVisit { TargetId = h.visitTargets[i], StartMinute = h.visitStarts[i], Price = Money.FromCents(h.visitPrices[i]), WorkStart = h.visitWorkStarts != null && i < h.visitWorkStarts.Length ? h.visitWorkStarts[i] : -1 });
            PlayerShop.ForcedClosed = _renovationDay == Clock.Today.TotalDays;
            Backpack.Food.RiceKg = h.packRice;
            FromSave(h.packIngredients, Backpack.Food.Ingredient, rawIngredients: true);
            string[] gids = h.giftIds ?? Array.Empty<string>();
            for (int i = 0; i < gids.Length; i++)
                if (h.giftCounts != null && i < h.giftCounts.Length) Backpack.AddGift(gids[i], h.giftCounts[i]);
            string[] bids = h.boxGiftIds ?? Array.Empty<string>();
            for (int i = 0; i < bids.Length; i++)
                if (h.boxGiftCounts != null && i < h.boxGiftCounts.Length) HomeBox.AddGift(bids[i], h.boxGiftCounts[i]);
            HomeBox.Food.RiceKg = h.boxRice + h.riceKg;
            FromSave(h.boxIngredients, HomeBox.Food.Ingredient, rawIngredients: true);
            FromSave(h.ingredients, HomeBox.Food.Ingredient, rawIngredients: true, append: true);
            FromSave(h.boxLunch, HomeBox.Food.Packed);
            string[] bf = h.boxFurnIds ?? Array.Empty<string>();
            for (int i = 0; i < bf.Length; i++)
                if (h.boxFurnCounts != null && i < h.boxFurnCounts.Length) HomeBox.AddFurniture(bf[i], h.boxFurnCounts[i]);
            string[] bp = h.boxPartIds ?? Array.Empty<string>();
            for (int i = 0; i < bp.Length; i++)
                if (PartCatalog.Exists(bp[i]) && h.boxPartCounts != null && i < h.boxPartCounts.Length)
                    HomeBoxParts.ForceAdd(PartCatalog.Get(bp[i]), h.boxPartCounts[i]);
            string[] fids = h.packFurnIds ?? Array.Empty<string>();
            for (int i = 0; i < fids.Length; i++)
                if (h.packFurnCounts != null && i < h.packFurnCounts.Length) Backpack.AddFurniture(fids[i], h.packFurnCounts[i]);
            string[] sids = h.mallStashIds ?? Array.Empty<string>();
            for (int i = 0; i < sids.Length; i++)
                if (h.mallStashCounts != null && i < h.mallStashCounts.Length && h.mallStashCounts[i] > 0 && FurnitureCatalog.Get(sids[i]) != null) AddStash(FurnitureCatalog.Canonical(sids[i]), h.mallStashCounts[i]);
            ApplyCargoLimit();
        }
    }
}
