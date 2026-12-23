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
    public enum OpeningStaffLesson { None, StaffTab, Roles, PostRecruitment, Hire, Purchase }
    public enum OpeningRenovationLesson { None, Travel, RenovationTab, StartPlacement }

    public sealed partial class GameSession
    {
        private const string OpeningStockMigrationFlag = "tutorial:opening-stock-purchase-checked";
        private const string SecondhandShelfMigrationFlag = "tutorial:opening-secondhand-shelf-checked";
        private const string RestaurantShelfMigrationFlag = "tutorial:opening-restaurant-shelf-checked";

        // The rent reward marker is set by the prebuilt-shop setup, which already supplies stock.
        internal Place OpeningSupplyMarket => HasShop && OpeningRewardKind("rent") == null
            && ShopSupplyMarketId(RetailKind) is string id ? PurchaseDestination(City.GetPlace(id)) : null;

        private bool OpeningStockRequiresRest(Place market) =>
            !OpeningGuidesFinished && market != null && !QuestCompleted("stock") && OpeningSupplyMarket == market
            && !IsPlaceOpen(market) && QuestStageReady(Quests.Get("stock"));

        // It is OK to leave before the doors open. Never bypass the hours check at the door.
        internal bool CanDepartForOpeningStock(Place market)
        {
            var opens = NextOpeningSupplyMarketTime(market);
            if (opens.Date != Clock.Today || CurrentPlace == market) return false;
            long wait = opens.TotalMinutes - Clock.Now.TotalMinutes;
            if (wait <= 0 || wait > 240) return false;
            int travel = CityTravelMinutes(market);
            return travel < int.MaxValue / 4 && travel >= wait;
        }

        internal GameTimestamp NextOpeningSupplyMarketTime(Place market)
        {
            CityVenueHours(market, out int opens, out _);
            var date = Clock.MinuteOfDay < opens ? Clock.Today : Clock.Today.AddDays(1);
            if (SupplierClosesOnWeekend(market))
                while (date.IsWeekend) date = date.AddDays(1);
            return GameTimestamp.From(date, opens);
        }

        internal bool HasOpeningStockPurchase(Place market)
        {
            int signedDay = CurrentShop.Lease?.SignedDay ?? 0;
            string wholesaleMemo = market.Name + "批发 ";
            string partsMemo = market.Name + " ";
            var shelves = RetailKind == "computer" ? OpeningStockShelves(CurrentShop) : Array.Empty<ShelfKind>();
            if (StreetOpening && RetailKind == "computer" && shelves.Length == 0) return false;
            // Older cash and freight receipts only have the stall, SKU name and quantity.
            var partNames = shelves.Length == 0 ? null : PartCatalog.All
                .Where(part => shelves.Any(s => s.Category == part.Category))
                .Select(part => partsMemo + part.Name + "×").ToArray();
            return Ledger.Entries.Any(entry =>
            {
                if (entry.Date.TotalDays < signedDay || !entry.Amount.IsNegative) return false;
                if (RetailKind == "restaurant" && entry.Category == "买菜") return true;
                if (entry.Category != "进货") return false;
                if (RetailKind == "computer")
                {
                    if (entry.Memo?.StartsWith(partsMemo, StringComparison.Ordinal) != true) return false;
                    return partNames == null || partNames.Any(name => entry.Memo.StartsWith(name, StringComparison.Ordinal));
                }
                if (entry.Memo?.StartsWith(wholesaleMemo, StringComparison.Ordinal) != true) return false;
                string product = entry.Attribution?.ProductId;
                return RetailKind == "restaurant" ? product?.StartsWith("produce:", StringComparison.Ordinal) == true
                    : RetailShopTypes.Sells(RetailKind, product);
            });
        }

        private static ShelfKind[] OpeningStockShelves(OwnedShop shop) => shop.Layout
            .Where(item => FurnitureCatalog.Get(item.Id)?.Fixture == FixtureKind.Shelf)
            .Select(item => ShelfKinds.Get(item.Item)).Where(shelf => shelf != null)
            .Where(shelf => shop.RetailKind == "secondhand" ? shelf.Id == "secondhand"
                : shop.RetailKind == "computer" ? shelf.IsParts : shelf.GiftIds.Any(id => RetailShopTypes.Sells(shop.RetailKind, id)))
            .Distinct().ToArray();

        internal string FirstStockPurchaseCopy(Func<string, object[], string> format)
        {
            string Text(string text, params object[] args) => format(text, args);
            if (RetailKind == "restaurant") return Text("大米、青菜、鸡蛋或五花肉，任选一种采购");
            var shelves = OpeningStockShelves(CurrentShop);
            return shelves.Length == 0 ? Text("采购至少一种本店可售商品")
                : Text("补货 {0}（任选一种）", string.Join(Text("、"), shelves.Select(shelf => Text(shelf.Name))));
        }

        private void MigrateOpeningStockProgress()
        {
            // Older saves completed stock from the free furniture-store reward.
            if (Flags.Contains(OpeningStockMigrationFlag) || QuestCompleted("sale")
                || !(OpeningSupplyMarket is Place market)) return;
            Flags.Add(OpeningStockMigrationFlag);
            if (QuestCompleted("stock") && !HasOpeningStockPurchase(market)) Flags.Remove("tutorial:stock");
        }

        private void MigrateSecondhandShelfProgress()
        {
            if (!HasShop || RetailKind != "secondhand" || QuestCompleted("sale") || !Flags.Add(SecondhandShelfMigrationFlag)) return;
            // Older saves marked this step complete when the shelf was merely placed.
            if (ShelvesOfKind("secondhand") == 0) Flags.Remove("tutorial:shelf");
        }

        private void MigrateRestaurantShelfProgress()
        {
            if (!HasShop || CurrentShop != MainShop || RetailKind != "restaurant" || QuestCompleted("sale")
                || !Flags.Add(RestaurantShelfMigrationFlag)) return;
            if (!OpeningFurniturePlaced(CurrentShop, FurnitureCatalog.Shelf))
            {
                Flags.Remove("tutorial:place");
                if (MissingOpeningFurniture().Contains(FurnitureCatalog.Shelf)) Flags.Remove("tutorial:mall");
            }
            if (!HasRestaurantDrinkShelf(CurrentShop)) Flags.Remove("tutorial:shelf");
        }

        private const string OpeningChoicePrefix="shop:choose-kind:";
        public string PendingShopKindPlaceId=>Flags.Where(f=>f.StartsWith(OpeningChoicePrefix))
            .Select(f=>f.Substring(OpeningChoicePrefix.Length)).FirstOrDefault(id=>ShopAt(id)!=null||PendingLease?.PlaceId==id);
        public bool SignLeaseThenChooseKind(string placeId,bool newShop)
        {
            if(PendingShopKindPlaceId!=null)return Fail("请先确认上一间铺子的经营类型。");
            if(!City.HasPlace(placeId))return false;
            bool choose=(!HasShop||newShop)&&!IsDedicatedVenue(City.GetPlace(placeId));
            if(choose)Flags.Add(OpeningChoicePrefix+placeId);
            if(SignLease(placeId,newShop))return true;
            if(choose)Flags.Remove(OpeningChoicePrefix+placeId);
            return false;
        }
        public bool ConfirmOpeningKind(string placeId,string kind)
        {
            if(PendingShopKindPlaceId!=placeId)return Fail("这间店已完成经营类型确认。");
            string blocker=RetailTypeBlocker(kind);if(blocker!=null)return Fail(blocker);
            Flags.Remove(OpeningChoicePrefix+placeId);Flags.Remove("shop:choose-first:"+placeId);
            if(PendingLease?.PlaceId==placeId)PendingRetailKind=kind;
            else
            {
                var previous=_focus;
                SetFocus(ShopAt(placeId));SetOpeningShopKind(kind);RefreshQuestProgress();
                SetFocus(previous);
            }
            Say("已确认经营"+(Workshop.Shop(kind)?.name ?? RetailShopTypes.Name(kind))+(PendingLease?.PlaceId==placeId?"，交房后发放尚未领取的开店任务奖励。":"。"));
            return true;
        }
        private void SetOpeningShopKind(string kind)
        {
            if(IsDedicatedVenue(_focus.Place))return;
            var workshopShop = Workshop.Shop(kind);
            _focus.WorkshopKind = workshopShop != null ? kind : null;
            _focus.RetailKind=RetailShopTypes.Valid(workshopShop?.baseKind ?? kind);_focus.Sim.RetailKind=_focus.RetailKind;
            if(!Flags.Contains(OpeningChoicePrefix+_focus.Place.Id))Flags.Add("shop:main-category:"+_focus.Place.Id);
            UpdateShopFit();
        }

        private static readonly string[] RestaurantServiceFurniture =
        {
            FurnitureCatalog.ShopCounter, "restaurant_stove",
            "restaurant_table", FurnitureCatalog.Fridge
        };

        public static string[] OpeningFurniture(string kind)=>kind=="restaurant"
            ?RestaurantServiceFurniture.Append(FurnitureCatalog.Shelf).ToArray()
            :kind=="secondhand"?new[]{"used_buydesk","used_display",FurnitureCatalog.Shelf,FurnitureCatalog.ShopCounter}
            :kind==PetShopCatalog.ShopKind?new[]{FurnitureCatalog.Shelf,FurnitureCatalog.ShopCounter,PetShopCatalog.SmallHouse}
            :new[]{FurnitureCatalog.Shelf,FurnitureCatalog.ShopCounter};

        public static bool MatchesOpeningFurniture(string id, FurnitureDef item) => item != null && (item.Id == id
            || id == FurnitureCatalog.Shelf && item.Fixture == FixtureKind.Shelf
            || id == FurnitureCatalog.Fridge && item.Role == FurnitureRole.Fridge
            || id == PetShopCatalog.SmallHouse && PetShopCatalog.HouseCapacity(item.Id) > 0);

        public static bool OpeningFurniturePlaced(OwnedShop shop, string id)
        {
            foreach (var placed in shop.Layout)
                if (MatchesOpeningFurniture(id, FurnitureCatalog.Get(placed.Id))) return true;
            return false;
        }

        public static string OpeningFurnitureName(string id) => id == FurnitureCatalog.Fridge ? "冰箱" : FurnitureCatalog.Get(id).Name;

        internal static bool HasRestaurantDrinkShelf(OwnedShop shop) => shop.Layout.Any(item =>
            item.Item == "drink" && FurnitureCatalog.Get(item.Id)?.Fixture == FixtureKind.Shelf);
        internal const string RestaurantDrinkShelfHint =
            "走到货架旁按 F，或在「库存」选择货架。点「选择摆什么」或「换品类」，从「零售商品」里选「饮料」。堂食顾客可以加购陈列的饮料。";

        private const string OpeningMallTravelSeen = "tutorial:opening-mall-travel";
        private bool _openingTravelTutorialFocused;
        public Place OpeningFurnitureMall => City.Places.FirstOrDefault(place => place.Business == MallBusiness);

        public bool OpeningMallTravelPending => !QuestCompleted("mall") && !QuestCompleted("sale")
            && !Flags.Contains(OpeningMallTravelSeen) && CanPauseForTutorial && !InLayoutHistoryPlace
            && CityIntent == null && !AtMall && LeaveBlocker == null && ExpansionStorefront(1) != null
            && QuestStageReady(Quests.Get("mall")) && OpeningFurnitureMall is Place mall
            && (Vehicle != VehicleKind.Taxi || CityDestinationTravelBlocker(mall, out _, out _) == null);

        public bool CanFocusOpeningTravelTutorial => CanPauseForTutorial && CityIntent == null;
        private bool OpeningTravelTutorialPaused => _openingTravelTutorialFocused && CanFocusOpeningTravelTutorial;

        public void FocusOpeningTravelTutorial(bool focused) => _openingTravelTutorialFocused = focused;

        public void StartOpeningMallTravel()
        {
            if (!OpeningMallTravelPending) return;
            var mall = OpeningFurnitureMall;
            if (BeginCityTravel(mall.Id) && (CityIntent?.TargetPlaceId == mall.Id || AtMall))
                Flags.Add(OpeningMallTravelSeen);
        }

        private const string OpeningRenovationTravelSeen = "tutorial:opening-renovation-travel";
        private const string OpeningRenovationTabSeen = "tutorial:opening-renovation-tab";
        private const string OpeningRenovationStarted = "tutorial:opening-renovation-started";

        private bool OpeningRenovationReady => !StreetOpening && !QuestCompleted("place") && !QuestCompleted("sale")
            && !Flags.Contains(OpeningRenovationStarted) && CanPauseForTutorial && !InLayoutHistoryPlace
            && CityIntent == null && QuestStageReady(Quests.Get("place"));

        public OpeningRenovationLesson OpeningRenovationStep
        {
            get
            {
                if (!OpeningRenovationReady || ExpansionStorefront(1) is not OwnedShop shop)
                    return OpeningRenovationLesson.None;
                if (CurrentPlace != shop.Place)
                    return !Flags.Contains(OpeningRenovationTravelSeen) && LeaveBlocker == null
                        && ClosedReason(shop.Place) == null && MissingOpeningFurniture(shop).Length == 0
                        && (Vehicle != VehicleKind.Taxi || CityDestinationTravelBlocker(shop.Place, out _, out _) == null)
                        ? OpeningRenovationLesson.Travel : OpeningRenovationLesson.None;

                if (!Flags.Contains(OpeningRenovationTabSeen)) return OpeningRenovationLesson.RenovationTab;
                if (LifeQuietBlock(shop.Place.Id)) return OpeningRenovationLesson.None;
                var missing = OpeningFurniture(shop.RetailKind).Where(id => !OpeningFurniturePlaced(shop, id)).ToArray();
                return FurnitureToPlaceList(true).Any(item => item.Value > 0
                    && missing.Any(id => MatchesOpeningFurniture(id, FurnitureCatalog.Get(item.Key))))
                    ? OpeningRenovationLesson.StartPlacement : OpeningRenovationLesson.None;
            }
        }

        public void StartOpeningRenovationTravel()
        {
            if (OpeningRenovationStep == OpeningRenovationLesson.Travel && BeginCityTravel(ExpansionStorefront(1).Place.Id))
                Flags.Add(OpeningRenovationTravelSeen);
        }

        public Place OpeningRenovationTravelDestination => OpeningRenovationStep == OpeningRenovationLesson.Travel
            ? ExpansionStorefront(1)?.Place : null;

        public void VisitOpeningRenovationTab()
        {
            if (OpeningRenovationStep != OpeningRenovationLesson.RenovationTab) return;
            Flags.Add(OpeningRenovationTravelSeen);
            Flags.Add(OpeningRenovationTabSeen);
        }

        private void RecordOpeningRenovationStarted()
        {
            if (InPlayerShop && CurrentShop == ExpansionStorefront(1) && QuestCompleted("mall") && !QuestCompleted("place"))
                Flags.Add(OpeningRenovationStarted);
        }

        private const string OpeningShelfStockSeen = "tutorial:opening-shelf-stock";
        private const string OpeningShelfSetupMigrationFlag = "tutorial:opening-all-shelves-checked";

        public (int Configured, int Total, bool HasShopCategory) OpeningShelfProgress()
        {
            var shop = FirstStaffingShop;
            if (shop == null) return default;
            int configured = 0, total = 0;
            bool hasShopCategory = false;
            foreach (var item in shop.Layout)
            {
                if (FurnitureCatalog.Get(item.Id)?.Fixture != FixtureKind.Shelf) continue;
                total++;
                var kind = ShelfKinds.Get(item.Item);
                if (kind == null) continue;
                configured++;
                hasShopCategory |= OpeningShelfMatchesShop(shop, kind);
            }
            return (configured, total, hasShopCategory);
        }

        public bool OpeningShelfMatchesShop(ShelfKind kind) => FirstStaffingShop is OwnedShop shop
            && OpeningShelfMatchesShop(shop, kind);

        private bool OpeningShelfMatchesShop(OwnedShop shop, ShelfKind kind) => shop.RetailKind switch
        {
            "restaurant" => kind.Id == "drink",
            "secondhand" => kind.Id == "secondhand",
            "computer" => kind.IsParts,
            _ => kind.GiftIds.Any(id => RetailShopTypes.Sells(shop.RetailKind, id)
                || Workshop.Shop(shop.WorkshopKind)?.products.Contains(id) == true)
        };

        private void MigrateOpeningShelfSetup()
        {
            if (OpeningGuidesFinished || QuestCompleted("sale") || !QuestCompleted("place")
                || OpeningRewardKind("rent") != null || Flags.Contains(OpeningShelfSetupMigrationFlag)
                || FirstStaffingShop is not OwnedShop shop || IsDedicatedVenue(shop.Place)
                || !RetailShopTypes.All.Contains(shop.RetailKind)) return;

            var (configured, total, hasShopCategory) = OpeningShelfProgress();
            if (total == 0) return;
            Flags.Add(OpeningShelfSetupMigrationFlag);
            if (configured == total && hasShopCategory) return;
            Flags.Remove("tutorial:shelf");
            Flags.Remove(QuestCompletionNoticePrefix + "shelf");
        }

        public bool OpeningShelfTutorialPaused => !StreetOpening && !QuestCompleted("shelf") && !QuestCompleted("sale")
            && QuestCompleted("place") && CanPauseForTutorial && InPlayerShop && !InLayoutHistoryPlace
            && !IsDedicatedVenue(CurrentPlace) && CurrentShop == FirstStaffingShop
            && RetailShopTypes.All.Contains(RetailKind) && ShelvesPlaced > 0;

        public bool OpeningShelfStockVisited => Flags.Contains(OpeningShelfStockSeen);

        public void VisitOpeningShelfStock()
        {
            if (OpeningShelfTutorialPaused) Flags.Add(OpeningShelfStockSeen);
        }

        public ShelfKind OpeningShelfTutorialKind()
        {
            if (RetailKind == "restaurant") return ShelfKinds.Get("drink");
            if (RetailKind == "secondhand") return ShelfKinds.Get("secondhand");
            if (RetailKind == "computer")
                return ShelfKinds.PartKinds.FirstOrDefault(kind => PartCatalog.InCategory(kind.Category)
                    .Any(part => PlayerShop.Stock.CountAll(part) > 0)) ?? ShelfKinds.Get("cpu");

            var categories = ShelfKinds.GoodsKinds.Where(OpeningShelfMatchesShop);
            return categories.FirstOrDefault(kind => kind.GiftIds.Any(id => PlayerShop.Stock.GoodsCount(id) > 0))
                ?? categories.FirstOrDefault();
        }

        private const string OpeningCounterTabSeen = "tutorial:opening-counter-tab-confirmed";
        private const string OpeningPetIntakeSeen = "tutorial:opening-pet-intake-completed";
        private const string OpeningUsedDeskDone = "tutorial:opening-used-desk-done";
        private const string OpeningUsedPurchasePrefix = "tutorial:opening-used-purchase:";
        private bool _openingCounterTutorialFocused;

        private bool AtTutorialCounter => CanPauseForTutorial
            && InPlayerShop && !IsRenovating && !InLayoutHistoryPlace && CityIntent == null;
        private bool AtOpeningCounter => AtTutorialCounter && CurrentShop == ExpansionStorefront(1);

        public bool OpeningCounterLessonAvailable => !QuestCompleted("sale") && AtOpeningCounter && QuestStageReady(Quests.Get("sale"));
        public bool OpeningPetIntakeLessonAvailable
        {
            get
            {
                if (!AtTutorialCounter || Flags.Contains(OpeningPetIntakeSeen)) return false;
                var shop = CurrentShop;
                var boarding = PetBoarding(shop);
                return boarding?.Offer != null && boarding.Stays.Length == 0 && string.IsNullOrEmpty(boarding.LastPickup)
                    && PetAcceptBlocker(shop) == null;
            }
        }

        private bool OpeningUsedDeskLessonAvailable => RetailKind == "secondhand" && !QuestCompleted("hire")
            && !Flags.Contains(OpeningUsedDeskDone) && AtOpeningCounter && QuestStageReady(Quests.Get("stock"));

        public bool OpeningCounterTutorialPaused => _openingCounterTutorialFocused
            && (OpeningCounterLessonAvailable || OpeningUsedDeskLessonAvailable || OpeningPetIntakeLessonAvailable);
        public bool OpeningCounterTabVisited => Flags.Contains(OpeningCounterTabSeen);

        public void FocusOpeningCounterTutorial(bool focused) => _openingCounterTutorialFocused = focused;

        public void VisitOpeningCounterTab()
        {
            if (OpeningCounterTutorialPaused) Flags.Add(OpeningCounterTabSeen);
        }

        public UsedItem OpeningUsedDeskLessonItem()
        {
            var shop = CurrentShop;
            if (!OpeningUsedDeskLessonAvailable || !SpecialPlayer(shop)
                || !_specialBusinesses.TryGetValue(shop.Place.Id, out var state)) return null;

            string storePrefix = OpeningUsedPurchasePrefix + shop.Place.Id + ":";
            string purchase = Flags.FirstOrDefault(flag => flag.StartsWith(storePrefix, StringComparison.Ordinal));
            if (purchase != null && int.TryParse(purchase.Substring(storePrefix.Length), out int id))
            {
                var bought = state.Used.FirstOrDefault(item => item.Id == id && item.Owned);
                if (bought != null)
                    return !bought.Sold && !bought.Listed && bought.RepairWorkRemaining == 0
                        && (!bought.Inspected || UsedShelfListingBlocker(shop, bought) == null) ? bought : null;
            }
            if (!CanServeSpecialShop(shop, Clock.Now, true) || UsedStockCount(state) >= UsedStockLimit(shop)) return null;
            long now = Clock.Now.TotalMinutes;
            return state.Used.FirstOrDefault(item => item.WaitingForPurchase && item.ExpiresAt > now
                && Ledger.CanAfford(Money.FromYuan(item.Asking)) && UsedShelfListingBlocker(shop, item) == null);
        }

        public void RecordOpeningUsedDeskPurchase(int id)
        {
            string prefix = OpeningUsedPurchasePrefix + CurrentShop.Place.Id + ":";
            Flags.RemoveWhere(flag => flag.StartsWith(prefix, StringComparison.Ordinal));
            Flags.Add(prefix + id);
        }

        public void CompleteOpeningUsedDeskLesson() => Flags.Add(OpeningUsedDeskDone);

        public (DiningOrder order, RestaurantJob job) OpeningRestaurantCounterAction()
        {
            if (RetailKind != "restaurant" || !_specialBusinesses.TryGetValue(CurrentShop.Place.Id, out var state)
                || state.Workers.Any(worker => worker.Busy && worker.ActorId == RestaurantPlayer)) return default;

            var orders = state.Orders.Where(order => !order.IsFishOrder && !order.TableCleared).ToArray();
            var available = orders.Where(order => !state.Workers.Any(worker => worker.Busy && worker.OrderId == order.Id));
            long now = Clock.Now.TotalMinutes;
            var payment = available.FirstOrDefault(order => order.Stage == DiningStage.Checkout);
            if (payment != null && Furnished(CurrentShop, FurnitureCatalog.ShopCounter) > 0)
                return (payment, RestaurantJob.Clear);

            var burnt = available.FirstOrDefault(order => order.Stage == DiningStage.Burnt);
            if (!CanServeSpecialShop(CurrentShop, Clock.Now, true))
                return burnt == null ? default : (burnt, RestaurantJob.Clear);
            var ready = available.FirstOrDefault(order => JobMatches(RestaurantJob.Serve, order, now));
            if (ready != null) return (ready, RestaurantJob.Serve);
            if (burnt != null) return (burnt, RestaurantJob.Clear);
            // Let the first dish finish before asking the player to start the next table.
            if (orders.Any(order => order.Stage is DiningStage.Cooking or DiningStage.Ready or DiningStage.Eating or DiningStage.Checkout)
                || state.Workers.Any(worker => worker.Busy && worker.Job == RestaurantJob.Cook))
                return default;
            int stoves = Furnished(CurrentShop, "restaurant_stove");
            int occupied = state.Orders.Where(order => order.Stage is DiningStage.Cooking or DiningStage.Burnt)
                .Select(order => order.Stove).Where(stove => stove >= 0 && stove < stoves).Distinct().Count();
            if (occupied >= stoves) return default;
            var waiting = available.FirstOrDefault(order => order.Stage == DiningStage.Waiting
                && RestaurantIngredientBlocker(CurrentShop, order) == null);
            return waiting == null ? default : (waiting, RestaurantJob.Cook);
        }

        private string OpeningRewardKind(string id)=>Flags.FirstOrDefault(f=>f.StartsWith("tutorial:reward:"+id+":"))?.Substring(("tutorial:reward:"+id+":").Length);
        public string[] MissingOpeningFurniture() => MissingOpeningFurniture(CurrentShop);

        public string[] MissingOpeningFurnitureForKind(string kind)
        {
            var shop = CurrentShop?.Rented == true && CurrentShop.RetailKind == kind ? CurrentShop
                : MyShops.FirstOrDefault(candidate => candidate.RetailKind == kind);
            return shop != null ? MissingOpeningFurniture(shop) : MissingOpeningFurniture(OpeningFurniture(kind));
        }

        private string[] MissingOpeningFurniture(OwnedShop shop)
        {
            if (shop?.Rented != true) return Array.Empty<string>();
            return MissingOpeningFurniture(OpeningFurniture(shop.RetailKind).Where(id => !OpeningFurniturePlaced(shop, id)));
        }

        internal string[] MissingOpeningFurniture(IEnumerable<string> unplaced) => unplaced
            .Where(id => !FurnitureCatalog.All.Any(item => MatchesOpeningFurniture(id, item) && FurnitureOwnedUnplaced(item.Id) > 0)).ToArray();

        internal (string Short, string Hint) OpeningFurniturePlacementCopy(OwnedShop shop, string[] unplaced,
            Func<string, object[], string> format)
        {
            string Text(string text, params object[] args) => format(text, args);
            var groups = unplaced.GroupBy(id =>
            {
                bool Matches(string itemId) => MatchesOpeningFurniture(id, FurnitureCatalog.Get(itemId));
                if (FurnitureCatalog.All.Any(item => MatchesOpeningFurniture(id, item)
                    && FurnitureInStock(item.Id) + shop.Locker.FurnitureCount(item.Id) + shop.Temp.FurnitureCount(item.Id) + Backpack.FurnitureCount(item.Id) > 0))
                    return "在店里摆放{0}";
                if (Couriers.Any(run => ForShop(run.ToShop, run.ShopId)
                        && run.Items.Any(item => item.Kind == CourierItemKind.Furniture && Matches(item.Id)))
                    || _parcels.Any(parcel => ForShop(parcel.ToShop, parcel.ShopId) && parcel.Kind == ParcelKind.Furniture && Matches(parcel.Id)))
                    return "送货中 {0}";
                return "还需搬到本店 {0}";
            });
            string summary = string.Join("\n", groups.Select(group => Text(group.Key,
                string.Join(Text("、"), group.Select(id => Text(OpeningFurnitureName(id)))))));
            return (summary, summary + "\n" + Text("设施到本店后，在「装修」中摆放。装修当天歇业。"));

            bool ForShop(bool toShop, string shopId) => toShop && (shopId ?? MainShop.Place.Id) == shop.Place.Id;
        }

        private OwnedShop ExpansionStorefront(int number) => _shops
            .Where(shop => shop.Rented && !IsDedicatedVenue(shop.Place)).Skip(number - 1).FirstOrDefault();

        private static readonly IReadOnlyList<EmployeeRole> RetailOpeningRoles = Array.AsReadOnly(new[]
            { EmployeeRole.Cashier, EmployeeRole.Buyer });
        private static readonly IReadOnlyList<EmployeeRole> DiningOpeningRoles = Array.AsReadOnly(new[]
            { EmployeeRole.Waiter, EmployeeRole.Chef, EmployeeRole.Buyer });
        private static readonly IReadOnlyList<EmployeeRole> PetShopOpeningRoles = Array.AsReadOnly(new[]
            { EmployeeRole.Cashier, EmployeeRole.Buyer, EmployeeRole.PetKeeper });
        private static readonly IReadOnlyList<EmployeeRole> ResaleOpeningRoles = Array.AsReadOnly(new[]
            { EmployeeRole.Appraiser, EmployeeRole.Cashier });
        private static readonly IReadOnlyList<EmployeeRole> VenueOpeningRoles = Array.AsReadOnly(new[]
            { EmployeeRole.Cashier });

        internal OwnedShop FirstStaffingShop => ExpansionStorefront(1) ?? (HasShop ? CurrentShop : null);

        private const string OpeningSaleCompletionFlag = "tutorial:opening-sale-completion-pending";
        private const string OpeningSaleCompletionSeen = "tutorial:opening-sale-completion-seen";
        public bool OpeningSaleCompletionPending => !Flags.Contains(OpeningSaleCompletionSeen)
            && (Flags.Contains(OpeningSaleCompletionFlag)
                || (QuestCompleted("sale") && !QuestCompleted("hire") && !Flags.Contains(StaffTabSeen)));

        public void ConfirmOpeningSaleCompletion()
        {
            Flags.Remove(OpeningSaleCompletionFlag);
            Flags.Add(OpeningSaleCompletionSeen);
        }

        private const string StaffTabSeen = "tutorial:opening-staff-tab";
        private const string StaffRolesSeen = "tutorial:opening-staff-roles";
        private const string OpeningStaffRested = "tutorial:opening-staff-rested";
        private const string OpeningStaffHomeShortcutSeen = "tutorial:opening-staff-home-shortcut";
        private long _openingStaffWaitUntil;

        public bool OpeningStaffTravelHomePending => _openingStaffWaitUntil > Clock.Now.TotalMinutes
            && !Flags.Contains(OpeningStaffHomeShortcutSeen) && CanPauseForTutorial && CityIntent == null && !CanSleepAt(CurrentPlace)
            && OpeningStaffWaitTarget(FirstStaffingShop) == QuestTarget.Bed;

        public void ConfirmOpeningStaffHomeShortcut() => Flags.Add(OpeningStaffHomeShortcutSeen);

        private bool FirstRecruitmentNotScheduled => !OpeningGuidesFinished && _openingStaffWaitUntil == 0 && !EverHired
            && !QuestCompleted("hire") && MyShopCount == 1
            && FirstStaffingShop is OwnedShop shop && !IsDedicatedVenue(shop.Place);

        public OpeningStaffLesson OpeningStaffStep
        {
            get
            {
                if (StreetOpening || QuestCompleted("hire") || OpeningSaleCompletionPending
                    || !CanPauseForTutorial || !InPlayerShop || CurrentShop != FirstStaffingShop
                    || IsDedicatedVenue(CurrentPlace) || IsRenovating
                    || !QuestStageReady(Quests.Get("hire"))) return OpeningStaffLesson.None;
                if (!Flags.Contains(StaffTabSeen)) return OpeningStaffLesson.StaffTab;
                if (!Flags.Contains(StaffRolesSeen)) return OpeningStaffLesson.Roles;
                if (FirstRecruitmentNotScheduled && CanGuideOpeningStaffWait(CurrentShop))
                    return CanAffordRecruitmentNotice(CurrentShop) ? OpeningStaffLesson.PostRecruitment : OpeningStaffLesson.None;
                if (OpeningStaffWaitTarget(CurrentShop) != null) return OpeningStaffLesson.None;
                var missing = MissingOpeningStaffRoles(CurrentShop).ToArray();
                if (missing.Length > 0)
                    return Candidates.Any(candidate => missing.Any(role => RecruitAssignmentBlocker(candidate.Id, CurrentShop.Place.Id, role) == null))
                        ? OpeningStaffLesson.Hire : OpeningStaffLesson.None;
                return OpeningStaffRoles(CurrentShop).Contains(EmployeeRole.Buyer) && !OpeningBuyerPlanReady(CurrentShop)
                    ? OpeningStaffLesson.Purchase : OpeningStaffLesson.None;
            }
        }

        public void VisitOpeningStaffTab()
        {
            if (OpeningStaffStep == OpeningStaffLesson.StaffTab) Flags.Add(StaffTabSeen);
        }

        public bool FinishOpeningStaffRoles() => OpeningStaffStep == OpeningStaffLesson.Roles && Flags.Add(StaffRolesSeen);

        private bool CanGuideOpeningStaffWait(OwnedShop shop) => shop != null && shop == FirstStaffingShop
            && !QuestCompleted("hire") && !IsDedicatedVenue(shop.Place) && !Candidates.Any(CandidateAvailable)
            && NextOpeningStaffRole(shop) != null && !EmployeesForShop(shop).Any(row => row.Role == EmployeeRole.Unassigned && row.Shop == null);

        private void RecordOpeningStaffRest()
        {
            if (OpeningStaffWaitTarget(FirstStaffingShop) == QuestTarget.Bed)
                Flags.Add(OpeningStaffRested);
        }

        private QuestTarget? OpeningStaffWaitTarget(OwnedShop shop)
        {
            if (_openingStaffWaitUntil <= Clock.Now.TotalMinutes || !CanGuideOpeningStaffWait(shop)) return null;
            long arrivalDayStart = _openingStaffWaitUntil - CandidateMinute;
            bool overnightShift = shop.Sim.CloseMinute < shop.Sim.OpenMinute && Clock.MinuteOfDay < shop.Sim.CloseMinute;
            bool firstShift = Clock.Now.TotalMinutes < arrivalDayStart || overnightShift;
            if ((firstShift && shop.Sim.InHours(Clock.Now)) || ShopFinishingService(shop)) return QuestTarget.Counter;
            if (Flags.Contains(OpeningStaffRested) || _sleepHistory.Any(span => span[1] >= arrivalDayStart))
                return QuestTarget.Staff;
            return shop.Sim.AllDay ? QuestTarget.Counter : QuestTarget.Bed;
        }

        private string OpeningStaffCounterInstruction(OwnedShop shop)
        {
            if (!shop.Sim.InHours(Clock.Now)) return "招待完店内的顾客，打烊后再回家。";
            if (StreetOpening) return $"应聘者{NextCandidateArrivalText}来。今天可继续接客或先去备货。";
            return shop.Sim.AllDay ? "继续在店里营业。" : $"继续营业到 {Hm(shop.Sim.CloseMinute)} 打烊。";
        }

        public IReadOnlyList<EmployeeRole> OpeningStaffRoles(OwnedShop shop) => IsDedicatedVenue(shop.Place)
            ? VenueOpeningRoles : shop.RetailKind switch
            {
                "restaurant" => DiningOpeningRoles,
                "secondhand" => ResaleOpeningRoles,
                PetShopCatalog.ShopKind => PetShopOpeningRoles,
                _ => RetailOpeningRoles
            };

        public string OpeningStaffRoleName(OwnedShop shop, EmployeeRole role) =>
            role == EmployeeRole.Cashier && IsDedicatedVenue(shop.Place) ? "场馆值守员" : RoleName(role);

        public IEnumerable<(EmployeeRole Role, bool Required)> OpeningStaffOverviewRoles(OwnedShop shop)
        {
            var required = OpeningStaffRoles(shop);
            foreach (var role in required) yield return (role, true);
            foreach (EmployeeRole role in Enum.GetValues(typeof(EmployeeRole)))
            {
                if (role != EmployeeRole.Unassigned && !required.Contains(role) && EmployeeRoleShopBlocker(shop, role) == null)
                    yield return (role, false);
            }
        }

        public string OpeningStaffRoleLabel(OwnedShop shop, EmployeeRole role, bool required) =>
            $"{OpeningStaffRoleName(shop, role)}（{(required ? "必须" : "可选")}）";

        public string OpeningStaffRoleDuty(OwnedShop shop, EmployeeRole role) => role switch
        {
            EmployeeRole.Cashier => IsDedicatedVenue(shop.Place) ? "接待顾客并维持营业" : "为排队顾客结账",
            EmployeeRole.Waiter => "上菜、收桌并收款",
            EmployeeRole.Chef => "按订单备料、下锅和出锅",
            EmployeeRole.Buyer => shop.RetailKind == "restaurant" ? "采购大米和配菜，给厨房补货" : "按清单或库存目标补货",
            EmployeeRole.Salesperson => "接待顾客并导购，帮助提高商品成交率",
            EmployeeRole.Assembler => "有装机台和展示桌时，可开启自动装机处理整机订单",
            EmployeeRole.ModelPainter => "在喷漆台处理模型改色委托",
            EmployeeRole.Appraiser => "向卖家收购、鉴定并上架旧物",
            EmployeeRole.PetKeeper => "给寄养宠物喂食、换水、清理和陪玩",
            EmployeeRole.Repairer => "在修复台处理有瑕疵或损坏的旧物",
            _ => ""
        };

        public bool OpeningBuyerPlanReady(OwnedShop shop) => ShopStaff(shop, EmployeeRole.Buyer).Any(buyer =>
            buyer.PurchasePlan is { Daily: true } plan && (plan.InventoryThreshold
                ? HasEmployeeRestockTarget(shop, buyer.Id) : plan.Items?.Length > 0));

        public IEnumerable<EmployeeRole> MissingOpeningStaffRoles(OwnedShop shop) =>
            OpeningStaffRoles(shop).Where(role => !ShopStaff(shop, role).Any());

        public EmployeeRole? NextOpeningStaffRole(OwnedShop shop) =>
            MissingOpeningStaffRoles(shop).Select(role => (EmployeeRole?)role).FirstOrDefault();

        private static string OpeningStaffSelfFlag(OwnedShop shop) => $"tutorial:staff-self:{shop.Place.Id}:{shop.RetailKind}";

        internal bool OpeningStaffDone(OwnedShop shop) => shop != null && (Flags.Contains(OpeningStaffSelfFlag(shop))
            || (NextOpeningStaffRole(shop) == null
                && (!OpeningStaffRoles(shop).Contains(EmployeeRole.Buyer) || OpeningBuyerPlanReady(shop))));

        public string OpeningStaffNextStep(OwnedShop shop)
        {
            if (OpeningStaffWaitTarget(shop) is QuestTarget waiting)
                return waiting switch
                {
                    QuestTarget.Bed => $"回家休息，{NextCandidateArrivalText}再到店招聘。",
                    QuestTarget.Staff => CurrentPlace == shop.Place ? $"等应聘者 {NextCandidateArrivalText} 到店。"
                        : $"前往店铺，应聘者 {NextCandidateArrivalText} 到店。",
                    _ => OpeningStaffCounterInstruction(shop)
                };
            if (FirstRecruitmentNotScheduled && CanGuideOpeningStaffWait(shop))
            {
                if (!QuestCompleted("sale")) return "完成首单后可贴招聘告示。";
                if (!StreetOpening && !Flags.Contains(StaffRolesSeen)) return "点员工页「开店分工」旁的问号。";
                return CanAffordRecruitmentNotice(shop)
                    ? $"在员工页点「贴招聘告示」，支付 {RecruitmentNoticeFee}，安排应聘者明天到店。"
                    : $"贴招聘告示需 {RecruitmentNoticeFee}。继续营业或打工攒够费用。";
            }
            if (NextOpeningStaffRole(shop) is EmployeeRole role)
            {
                string name = OpeningStaffRoleName(shop, role);
                if (StaffCapacityBlocker(shop) != null)
                    return $"在「管理岗位与排班」里调整员工分工，安排一名{name}。";
                if (Candidates.Any(CandidateAvailable))
                {
                    string choices = string.Join("、", MissingOpeningStaffRoles(shop).Select(missing => OpeningStaffRoleName(shop, missing)));
                    return choices == name ? $"选一位应聘者，聘用为{name}。" : $"选一位应聘者，安排{choices}中的一个岗位。";
                }
                if (EmployeesForShop(shop).Any(row => row.Role == EmployeeRole.Unassigned && row.Shop == null))
                    return $"在「管理岗位与排班」里把待安排员工设为{name}。";
                return RecruitmentNoticePosted ? $"应聘者 {NextCandidateArrivalText} 到店后，聘用{name}。"
                    : $"在员工页贴招聘告示，招聘{name}。";
            }
            return OpeningStaffRoles(shop).Contains(EmployeeRole.Buyer) && !OpeningBuyerPlanReady(shop)
                ? "点进货员旁的「安排进货」，保存采购计划。" : null;
        }

        public string OpeningStaffPurchaseHint(OwnedShop shop)
        {
            return shop.RetailKind == "restaurant"
                ? "点「安排进货」，核对食材和费用，再点「保存采购安排」。"
                : "点「安排进货」，核对补货商品和费用后确认。";
        }

        internal QuestDef OpeningStaffGuide(QuestDef source, OwnedShop shop)
        {
            var guide = source.Copy();
            var waiting = OpeningStaffWaitTarget(shop);
            guide.Target = waiting ?? QuestTarget.Staff;
            guide.GuideDestination = guide.Target == QuestTarget.Bed ? null : shop.Place;
            guide.Short = OpeningStaffNextStep(shop) ?? "查看员工分工";
            if (waiting.HasValue)
            {
                guide.Hint = waiting.Value switch
                {
                    QuestTarget.Counter => $"{guide.Short} 应聘者 {NextCandidateArrivalText} 到店。",
                    QuestTarget.Bed => $"回家休息。应聘者 {NextCandidateArrivalText} 到店，18:00 离开。",
                    _ => $"可以先到店。应聘者 {NextCandidateArrivalText} 到店后，在「员工」页选择要聘用的人。"
                };
                return guide;
            }
            var roles = OpeningStaffRoles(shop);
            var duties = OpeningStaffOverviewRoles(shop)
                .Select(entry => $"{OpeningStaffRoleLabel(shop, entry.Role, entry.Required)}　{OpeningStaffRoleDuty(shop, entry.Role)}");
            guide.Hint = string.Join("\n", duties) + "\n" + RecruitmentHoursText
                + (roles.Contains(EmployeeRole.Buyer) && !NextOpeningStaffRole(shop).HasValue && !OpeningBuyerPlanReady(shop)
                    ? "\n" + OpeningStaffPurchaseHint(shop) : "");
            guide.Progress = _ => $"必需岗位已安排 {roles.Count(role => ShopStaff(shop, role).Any())}/{roles.Count}"
                + (roles.Contains(EmployeeRole.Buyer) ? (OpeningBuyerPlanReady(shop) ? " · 已安排采购" : " · 待安排采购") : "");
            return guide;
        }

        internal const string RestaurantOpeningServiceHint = "大米和配菜放入冰箱。到柜台接单，备料、下锅、出锅上菜。用餐后收桌、收款。可在「员工」招聘服务员和厨师。";

        internal bool ExpansionStorefrontComplete(int number)
        {
            var shop = ExpansionStorefront(number);
            return shop != null && (shop.RetailKind != "restaurant" || HasRestaurantDrinkShelf(shop)) && Ledger.Entries.Any(entry =>
                FinanceReport.IsShopSale(entry, shop.Place.Id, shop.SalesAccountId));
        }

        public bool HasPendingStorefront => PendingIsNewShop && PendingLease != null
            && !IsDedicatedVenue(City.GetPlace(PendingLease.PlaceId));

        private ShopListing CheapestExpansionListing() => Listings.Where(listing =>
        {
            if (LeaseTermsBlocker(listing, newShop: true, agency: null) != null) return false;
            var place = ListingPlace(listing);
            return DistrictAccessBlocker(place) == null && AgencyFor(place) is Place agency && DistrictAccessBlocker(agency) == null;
        }).OrderBy(listing => LeaseCost(listing, newShop: true)).FirstOrDefault();

        // A lead from a real listing, without issuing a quest or encouraging a prepaid lease.
        public ShopListing AvailableSecondShop()
        {
            if (MyShopCount != 1 || PendingLease != null || Flags.Contains("shop:passed-first-listing")
                || !Flags.Contains("shop:first-away-sale")
                || !QuestCompleted("hire") || IsDedicatedVenue(MainShop.Place)) return null;
            return Listings.Where(l => !IsAdvance(l) && !IsDedicatedVenue(ListingPlace(l))
                    && Ledger.CanAfford(2 * LeaseCost(l, newShop: true))
                    && LeaseTermsBlocker(l, newShop: true, agency: null) == null
                    && DistrictAccessBlocker(ListingPlace(l)) == null && AgencyFor(ListingPlace(l)) is Place agency
                    && DistrictAccessBlocker(agency) == null)
                .OrderBy(l => LeaseCost(l, newShop: true)).FirstOrDefault();
        }

        public QuestDef EarlyBranchGuide(Func<string, object[], string> format)
        {
            if (MyShopCount != 2 || PendingShopKindPlaceId != null || !QuestCompleted("hire")
                || QuestCompleted("second_shop") || ExpansionStorefront(2) == null || ExpansionStorefrontComplete(2)) return null;
            return Quests.ForShop(Quests.Get("second_shop"), this, format);
        }

        private bool SecondStorefrontQuestReady() => ExpansionStorefront(2) != null || HasPendingStorefront
            || (CheapestExpansionListing() is ShopListing listing && Ledger.CanAfford(2 * LeaseCost(listing, newShop: true)));

        internal QuestDef ExpansionOpeningGuide(QuestDef source, int number, Func<string, object[], string> format)
        {
            string Text(string text, params object[] args) => format(text, args);
            var shop = ExpansionStorefront(number);
            if (shop == null)
            {
                if (!HasPendingStorefront)
                {
                    if (number != 2 || CheapestExpansionListing() is not ShopListing listing) return source;
                    var search = source.Copy();
                    search.GuideDestination = AgencyFor(ListingPlace(listing));
                    return search;
                }
                var pending = source.Copy();
                pending.Target = QuestTarget.Bed;
                pending.Short = ShopHandoverText(PendingLease.StartDay);
                pending.Hint = $"已签下{City.GetPlace(PendingLease.PlaceId).Name}。{pending.Short}，交房后可以进店装修。";
                return pending;
            }

            var guide = source.Copy();
            string kind = shop.RetailKind;
            string name = ShopTitle(shop);
            guide.Progress = _ => name;
            guide.ProgressCopy = null;
            QuestDef Step(QuestTarget target, string next, string hint, Place destination = null)
            {
                guide.Target = target;
                guide.Short = next;
                guide.Hint = $"{name} · {Text(RetailShopTypes.Name(kind))}\n{hint}";
                guide.GuideDestination = destination;
                return guide;
            }

            if (PreparingBranch(shop) && !AtMall)
                return Step(QuestTarget.Renovate, "到新店确认布局和费用", "可直接施工，也可以自己布置。", shop.Place);

            var required = OpeningFurniture(kind);
            var unplaced = required.Where(id => !OpeningFurniturePlaced(shop, id)).ToArray();
            var missing = MissingOpeningFurniture(unplaced);
            if (missing.Length > 0)
            {
                var (summary, hint) = Quests.FurniturePurchaseCopy(missing, Text);
                return Step(QuestTarget.Mall, summary, hint + "\n" + Text("送货时选「{0}」。", name));
            }

            if (unplaced.Length > 0)
            {
                var (summary, hint) = OpeningFurniturePlacementCopy(shop, unplaced, Text);
                return Step(QuestTarget.Renovate, summary, hint, shop.Place);
            }

            if (kind == "restaurant" && !HasRestaurantDrinkShelf(shop))
                return Step(QuestTarget.Stock, "把货架设为「饮料」", RestaurantDrinkShelfHint, shop.Place);

            if (shop.Sim.Queue.Count > 0 || kind == "restaurant" && _specialBusinesses.TryGetValue(shop.Place.Id, out var service)
                && service.Orders.Any(order => order.Stage is DiningStage.Cooking or DiningStage.Ready or DiningStage.Eating or DiningStage.Checkout))
                return FirstSale();

            var shelves = OpeningStockShelves(shop);
            if (kind != "restaurant" && shelves.Length == 0)
            {
                string category = kind == "secondhand" ? "二手转售品" : kind == "computer" ? "电脑配件" : RetailShopTypes.Name(kind) + "商品";
                return Step(QuestTarget.Stock, "设置新店的货架品类",
                    $"在「库存」选择货架，或走到货架前按 F，再选「换品类」，陈列{category}。", shop.Place);
            }

            if (kind == "restaurant")
            {
                double riceInFridge = KitchenRice(shop);
                bool ingredientInFridge = RecipeIngredients.Any(id => KitchenIngredientCount(shop, id) > 0);
                if (riceInFridge < .25 || !ingredientInFridge)
                {
                    var food = new[] { shop.Fridge.Food, shop.Locker.Food, shop.Temp.Food, Backpack.Food };
                    double riceReady = food.Sum(store => store.RiceKg);
                    bool ingredientReady = RecipeIngredients.Any(id => food.Any(store => store.IngredientCount(id) > 0));
                    string fridgeNeeds = MealNeeds(riceInFridge, ingredientInFridge);
                    if (riceReady >= .25 && ingredientReady)
                        return Step(QuestTarget.Stock, Text("存进冰箱 {0}", fridgeNeeds),
                            Text("到冰箱旁按 F。食材可从背包、后仓取用，临时存放的食材先取回。"), shop.Place);

                    var incoming = IncomingItems().ToArray();
                    bool IsProduce(CourierItem item) => item.Kind is CourierItemKind.Goods or CourierItemKind.Gift;
                    double riceExpected = riceReady + incoming.Sum(item => item.Kind == CourierItemKind.Rice ? item.Kg
                        : IsProduce(item) && item.Id == "produce:rice" ? .5 * item.Count : 0);
                    bool ingredientExpected = ingredientReady || incoming.Any(item => item.Count > 0 &&
                        (item.Kind == CourierItemKind.Ingredient && RecipeIngredients.Contains(item.Id)
                        || IsProduce(item) && Gifts.Get(item.Id)?.IngredientId is string id && RecipeIngredients.Contains(id)));
                    if (riceExpected >= .25 && ingredientExpected)
                        return Step(QuestTarget.Stock, "首批食材配送中", "到货后优先放进新店冰箱。", shop.Place);
                    return Supply(Text("还需购买 {0}", MealNeeds(riceExpected, ingredientExpected)),
                        Text("按市场起订量采购，送到新店后放进冰箱。"));
                }
            }
            else if (kind != "secondhand" && !shelves.Any(shelf => shop.Sim.ShelfFillOf(shelf).Total > 0))
            {
                var stockedShelf = kind == "computer"
                    ? ShelfKinds.All.FirstOrDefault(shelf => shelf.IsParts && PartCatalog.InCategory(shelf.Category).Any(part => shop.Sim.Stock.CountAll(part) > 0))
                    : ShelfKinds.GoodsKinds.FirstOrDefault(shelf => shelf.GiftIds.Any(id => RetailShopTypes.Sells(kind, id)
                        && shop.Sim.Stock.GoodsCount(id) > 0));
                if (stockedShelf != null)
                    return Step(QuestTarget.Stock, $"把货架设为「{stockedShelf.Name}」",
                        "设置对应货架，后仓现货将自动陈列。", shop.Place);
                bool hasGoodsToUnload = kind == "computer"
                    ? Cargo.Lines().Any()
                    : new[] { Backpack, shop.Locker, shop.Temp }.Any(store => store.GiftLines
                        .Any(line => RetailShopTypes.Sells(kind, line.Key)));
                if (hasGoodsToUnload)
                    return Step(QuestTarget.Stock, "把首批货放进新店库存",
                        kind == "computer" ? "到新店打开背包，把配件卸到店里，再设置对应货架。"
                            : "到新店「库存」选择从背包或后仓上架。临时存放的货可先取回，再设置对应货架。", shop.Place);
                if (IncomingItems().Any(item => kind == "computer" ? item.Kind == CourierItemKind.Part
                    : (item.Kind == CourierItemKind.Gift || item.Kind == CourierItemKind.Goods)
                        && RetailShopTypes.Sells(kind, item.Id)))
                    return Step(QuestTarget.Stock, "等待首批货送到新店",
                        "货车正在送货。到货后在新店「库存」检查对应货架。", shop.Place);
                if (shop == CurrentShop && BranchSupplies().Any())
                {
                    guide.GuideBranchTransfer = true;
                    return Step(QuestTarget.Stock, "从老店调一批货", "在库存页查看可调货物和运费，也可自行进货。", shop.Place);
                }
                string goods = string.Join(Text("、"), shelves.Select(shelf => Text(shelf.Name)));
                return Supply(Text("补货 {0}（任选一种）", goods), Text("买至少一件货架对应的商品，带回店里入库或送到「{0}」。", name));
            }

            if (shop.RenovationDay >= Clock.Today.TotalDays)
                return Step(QuestTarget.Bed, "装修完成，明早开张", "装修当天歇业，次日营业时回店接客。");

            if (!OpeningStaffDone(shop)) return OpeningStaffGuide(guide, shop);

            if (kind == "secondhand" && !shelves.Any(shelf => shop.Sim.ShelfFillOf(shelf).Total > 0))
            {
                bool hasOldGoods = _specialBusinesses.TryGetValue(shop.Place.Id, out var resale)
                    && resale.Used.Any(item => item.Owned && !item.Sold);
                return hasOldGoods
                    ? Step(QuestTarget.Counter, "在新店鉴定并上架旧物",
                        "打开「收购鉴定台」，鉴定已收下的旧物，再定价上架。修复中的旧物要等修完。", shop.Place)
                    : Step(QuestTarget.Counter, "在新店收购第一批旧物",
                        "营业时打开「收购鉴定台」，接待卖家。买下旧物后鉴定、定价，再上架。", shop.Place);
            }

            return FirstSale();

            QuestDef FirstSale()
            {
                string hint = "营业时回店结账，或安排收银员值班。";
                if (kind == "restaurant")
                {
                    bool chef = SpecialWorkers(shop, EmployeeRole.Chef, Clock.Now).Length > 0;
                    bool waiter = SpecialWorkers(shop, EmployeeRole.Waiter, Clock.Now).Length > 0;
                    hint = (chef, waiter) switch
                    {
                        (true, true) => "厨师和服务员在岗，首单结账后会收到小票。",
                        (true, false) => "厨师负责做饭。到柜台上菜，餐后收桌收款。",
                        (false, true) => "到柜台做饭，服务员会负责上菜和收款。",
                        _ => RestaurantOpeningServiceHint
                    };
                }
                else if (SpecialWorkers(shop, EmployeeRole.Cashier, Clock.Now).Length > 0)
                    hint = "收银员在岗，首单结账后会收到小票。";
                return Step(QuestTarget.Counter, "在新店完成第一单", hint, shop.Place);
            }

            QuestDef Supply(string next, string hint)
            {
                if (ShopSupplyMarketId(kind) is string marketId)
                    return Step(QuestTarget.Market, next, hint, PurchaseDestination(City.GetPlace(marketId)));
                return Step(QuestTarget.Stock, next, hint, shop.Place);
            }

            IEnumerable<CourierItem> IncomingItems() => Couriers
                .Where(run => run.ToShop && (run.ShopId ?? MainShop.Place.Id) == shop.Place.Id)
                .SelectMany(run => run.Items);

            string MealNeeds(double rice, bool ingredient)
            {
                var needs = new List<string>(2);
                if (rice < .25) needs.Add(Text("大米 {0:0.###} 千克", Math.Max(.001, Math.Ceiling((.25 - rice) * 1000 - 1e-9) / 1000)));
                if (!ingredient) needs.Add(Text("配菜 1 份（青菜、鸡蛋或五花肉）"));
                return string.Join(Text("、"), needs);
            }
        }

        public string OpeningRewardText(string id)
        {
            if(id=="rent")return null;
            string kind=OpeningRewardKind(id)??RetailKind;
            if(!HasShop&&OpeningRewardKind(id)==null)return "按签约时选择的经营类型发放";
            return kind=="restaurant"?"大米 2 千克 + 青菜、鸡蛋、五花肉各 4 份"
                :kind=="clothing"?"当季基础服装两款，各 3 件"
                :kind=="models"?"常规模型两款，各 3 件"
                :kind=="secondhand"?"两件已鉴定的二手好货"
                :kind=="computer"?"入门 CPU + 入门显卡":kind==PetShopCatalog.ShopKind?"猫粮、狗粮、猫砂各 3 袋，逗猫棒、软球各 1 件":"本店品类商品两款，各 3 件";
        }

        internal void GrantOpeningReward(string id,bool legacy=false)
        {
            if(id=="rent"||OpeningRewardKind(id)!=null)return;
            string kind=RetailKind;
            Flags.Add("tutorial:reward:"+id+":"+kind);
            // Old computer saves already received their starter stock.
            if(legacy&&kind=="computer")return;
            if(kind=="restaurant")
            {
                UnpackRestaurantIngredient(CurrentShop, new CourierItem { Kind = CourierItemKind.Rice, Kg = 2 });
                foreach (string ingredient in RecipeIngredients)
                    UnpackRestaurantIngredient(CurrentShop, new CourierItem { Kind = CourierItemKind.Ingredient, Id = ingredient, Count = 4 });
            }
            else if(kind=="secondhand")
            {
                var state=SpecialBusiness(CurrentShop.Place.Id);
                for(int product=0;product<2;product++)
                {
                    var item=new UsedItem{Id=state.NextId++,Product=product,Owned=true,Inspected=true,Condition=UsedCondition.Good,Claim=UsedCondition.Good};
                    item.Price=UsedValue(item);state.Used.Add(item);
                }
            }
            else if(kind=="computer")
            {
                PlayerShop.Stock.ForceAdd(PartCatalog.Get("cpu0"),1);
                PlayerShop.Stock.ForceAdd(PartCatalog.Get("gpu0"),1);
            }
            else if(kind==PetShopCatalog.ShopKind)
            {
                AddStarterPetStock();
            }
            else
            {
                var goods=kind=="clothing"?ClothingProducts.All.OrderByDescending(g=>ClothingProducts.IsInSeason(g.Id,Clock.Now.TotalMinutes)).ThenBy(g=>g.Price.Yuan)
                    :Gifts.All.Where(g=>RetailShopTypes.Sells(kind,g.Id)&&!g.LimitedEdition).OrderBy(g=>g.Price.Yuan);
                foreach(var good in goods.Take(2))PlayerShop.Stock.ForceAddGoods(good.Id,3);
            }
            if(legacy)Say("已补齐原开店任务的"+RetailShopTypes.Name(kind)+"礼包："+OpeningRewardText(id)+"。仅补发一次。");
        }

        private void AddStarterPetStock()
        {
            PlayerShop.Stock.ForceAddGoods(PetShopCatalog.CatFood, 3);
            PlayerShop.Stock.ForceAddGoods(PetShopCatalog.DogFood, 3);
            PlayerShop.Stock.ForceAddGoods(PetShopCatalog.BasicLitter, 3);
            PlayerShop.Stock.ForceAddGoods(PetShopCatalog.Wand, 1);
            PlayerShop.Stock.ForceAddGoods(PetShopCatalog.Ball, 1);
        }

        private void MigrateOpeningRewards()
        {
            if(!HasShop||IsDedicatedVenue(CurrentShop.Place))return;
            if(QuestCompleted("mall")&&OpeningRewardKind("mall")==null)GrantOpeningReward("mall",true);
        }
    }
}
