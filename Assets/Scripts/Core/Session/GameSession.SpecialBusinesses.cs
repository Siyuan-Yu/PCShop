using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Session
{
    public enum UsedCondition { Good, Flawed, Replica, Broken }
    public enum DiningStage { Waiting, Cooking, Ready, Eating, Completed, Left, Burnt, Checkout }
    [Serializable] public sealed class UsedItem
    {
        public int Id, Product, Personality, Statement, SellerId;
        public UsedCondition Condition, Claim;
        public long Asking, Minimum, Cost, Price, ExpiresAt;
        public long SalePrice,SoldAt;
        public int SalePriceRemainderCents;
        public Money SaleProceeds => Money.FromYuan(SalePrice) + Money.FromCents(SalePriceRemainderCents);
        public string MarketSpotId, MarketModelName;
        public string TradeFrom, TradePart;
        public int MarketTier, MarketGrade;
        public long MarketReferencePrice;
        public bool Owned, Inspected, Listed, Sold;
        public bool ArtifactAssessmentMade, ArtifactIdentified;
        public bool RepairAttempted, RepairSucceeded;
        public long RepairCost;
        public long ListedAt;
        public double RepairWorkRemaining, RepairWorkTotal, RepairQualityWork;
        public bool WaitingForPurchase => !Owned && !Listed && !Sold;
        public UsedItem Copy() => (UsedItem)MemberwiseClone();
    }
    [Serializable] public sealed class DiningOrder
    {
        public int Id, Recipe, Table;
        public int Stove=-1;
        public DiningStage Stage;
        public bool TableCleared;
        public bool HasWaiterService;
        public int ServiceCharm;
        public string FishId;
        public long DueAt;
        public FishDefinition Fish => FishingCatalog.Get(FishId);
        public bool IsFishOrder => !string.IsNullOrEmpty(FishId);
        // 等位客先点餐，尚未占用实体桌位。老存档的堂食单从 0 号桌开始。
        public bool Takeaway;
        public bool WaitingForSeat => !IsFishOrder && !Takeaway && Table < 0;
        public double ReputationReward => Fish?.DinnerReputation ?? 0;
        public string DishName => GameSession.RecipeNames[Recipe] + (Fish is FishDefinition fish ? " + " + fish.Name : "");
        public bool NeedsClearing => !TableCleared && (Stage == DiningStage.Checkout || Stage == DiningStage.Completed
            || Stage == DiningStage.Left || Stage == DiningStage.Burnt);
        public long Arrived, Started, ReadyAt, BurnAt, EatUntil, CheckoutAt, Price;
        public DiningOrder Copy() => (DiningOrder)MemberwiseClone();
    }
    [Serializable] public sealed partial class SpecialBusinessState
    {
        public string ShopId;
        public int NextId=1, BudgetDay=-1;
        public int TradeDay;
        public string TradeFrom, TradePart;
        public long NextVisit, Revenue, SpentToday;
        public int RevenueRemainderCents;
        public Money RevenueAmount => Money.FromYuan(Revenue) + Money.FromCents(RevenueRemainderCents);
        public long NextFishOrder, NextTakeaway;
        public int LastFishOrderDayPlusOne;
        public int Paid, Lost;
        public int RestaurantArrivalDay = -1, RestaurantArrivalsToday;
        public int RestaurantVisitDay = -1;
        public List<ShopVisitDetail> RestaurantCompletedVisits = new List<ShopVisitDetail>();
        public int RecipeMask=7;
        public bool AutoPurchasePaused;
        public long DailyBudget=10000, MaxOffer=3000;
        public double Risk=.5, MenuMarkup=1;
        public List<UsedItem> Used=new List<UsedItem>();
        public List<DiningOrder> Orders=new List<DiningOrder>();
        internal void AddRevenue(Money amount)
        {
            Money total = RevenueAmount + amount;
            Revenue = total.Yuan;
            RevenueRemainderCents = (int)(total.Cents % 100);
        }
        public SpecialBusinessState Copy()
        {
            var copy=(SpecialBusinessState)MemberwiseClone();
            copy.RestaurantCompletedVisits = RestaurantCompletedVisits?.ToList() ?? new List<ShopVisitDetail>();
            copy.Used=Used.Select(i=>i.Copy()).ToList();copy.Orders=Orders.Select(o=>o.Copy()).ToList();copy.Workers=(Workers??new List<RestaurantWorker>()).Select(w=>w.Copy()).ToList();return copy;
        }
    }
    [Serializable] public sealed class SavedFixedSalePrice {public string ShopId,Key;public long Price;}
    public sealed partial class SaveData
    {
        public SpecialBusinessState[] specialBusinesses;
        public SavedFixedSalePrice[] fixedSalePrices;
        public int restaurantFishOrderPriceVersion;
        public int usedPurchaseDefaultsVersion;
        public int retailGoodsBalanceVersion;
    }
    public sealed partial class GameSession
    {
        private readonly Dictionary<string,SpecialBusinessState> _specialBusinesses=new Dictionary<string,SpecialBusinessState>();
        public const int UsedSellerQueueLimit = 5;
        public const int UsedSellerWaitMinutes = 8 * 60;
        public const int ArtifactProduct = 4;
        private const int TradeInProduct = 8;
        public const double ArtifactSaleReputation = 1;
        public const int GenuineArtifactValue = 10000;
        private const int ReplicaArtifactValue = 150;
        // Append new products so existing saves keep their product identities (especially artifact #4).
        public static readonly string[] UsedNames={"旧台灯","旧音箱","旧腕表","旧装饰摆件","疑似古文物","二手数码相机","二手游戏机","二手高保真音响","拆机配件"};
        private static readonly long[] UsedValues={120,260,450,180,GenuineArtifactValue,1500,1800,2400};
        private static readonly double[] UsedWeights={1.2,3,.2,1,1.5,.8,2.8,6,.5};
        public static readonly string[] SellerNames={"王先生","陈先生","张女士","李女士","赵先生","周女士","刘先生","孙女士","许先生","林女士","吴先生","黄女士"};
        public static readonly string[] SellerPersonalities={"说话直来直去","很会推销","态度谨慎"};
        private static readonly string[] SellerStatements={"一直是自己用的，情况我跟你说清楚。","朋友送的，我也不太懂这些。","搬家急着出，你看着给个价。","闲置好一阵了，平时保管得挺好。"};
        public static readonly string[] RecipeNames={"青菜炒饭","鸡蛋炒饭","肉末炒饭"};
        public static readonly string[] RecipeIngredients={"veg","egg","pork"};
        public static readonly long[] RecipePrices={36,44,56};
        public const int RestaurantFishOrderLimit = 2;
        public const int RestaurantFishOrderDays = 7;
        private const int RestaurantFishOrderPriceMultiplier = 2;
        private const int RestaurantFishOrderPriceVersion = 1;
        private const int RestaurantFishSecondOfferGap = 4 * 60;
        private const int LegacyFishOfferInterval = 2 * GameTimestamp.MinutesPerDay;
        public static string ConditionName(UsedCondition c)=>c==UsedCondition.Good?"好货":c==UsedCondition.Flawed?"瑕疵品":c==UsedCondition.Replica?"仿造品":"完全损坏";
        public static string UsedItemName(UsedItem item) => !string.IsNullOrEmpty(item.TradePart)
            ? "拆机 " + PartCatalog.Get(item.TradePart).Name : string.IsNullOrEmpty(item.MarketModelName)
            ? UsedNames[item.Product] : item.MarketModelName;
        public static string UsedItemPortrait(UsedItem item) =>
            !string.IsNullOrEmpty(item.TradePart) ? item.TradePart : OldMarketHuntCatalog.Spot(item.MarketSpotId)?.Portrait ?? "used:" + item.Product;
        public static long UsedListingPriceLimit(UsedItem item) =>
            item.MarketReferencePrice > 0 && OldMarketHuntCatalog.ValidTier(item.MarketTier)
                ? OldMarketHuntCatalog.PriceLimit(item.MarketTier) : 1000000;
        public static string UsedConditionName(UsedItem item)
        {
            if (item.MarketReferencePrice > 0)
                return item.RepairSucceeded ? "已修复" : OldMarketHuntCatalog.GradeNames[item.MarketGrade];
            return item.Product == ArtifactProduct
                ? (item.Condition == UsedCondition.Good ? "真品文物" : "仿制文物") : ConditionName(item.Condition);
        }
        public static long UsedValue(UsedItem item)
        {
            if (item.MarketReferencePrice > 0)
            {
                long value = item.MarketReferencePrice;
                if (item.MarketGrade == 1 && item.Condition == UsedCondition.Good) value = (value * 5 + 2) / 4;
                return Math.Min(value, UsedListingPriceLimit(item));
            }
            if (item.Product == ArtifactProduct)
                return item.Condition == UsedCondition.Good ? GenuineArtifactValue : ReplicaArtifactValue;
            double basis = !string.IsNullOrEmpty(item.TradePart) ? PartCatalog.Get(item.TradePart).BasePrice.Yuan * .56
                : UsedValues[Math.Clamp(item.Product, 0, UsedValues.Length - 1)];
            return (long)Math.Round(basis
                * (item.Condition == UsedCondition.Good ? 1 : item.Condition == UsedCondition.Flawed ? .55
                    : item.Condition == UsedCondition.Replica ? .22 : .03));
        }
        public static double UsedSaleReputation(UsedItem item) =>
            item.Inspected && item.Product == ArtifactProduct && item.Condition == UsedCondition.Good ? ArtifactSaleReputation : 0;
        public static string SellerSpeech(UsedItem item, Func<string, FormattableString, string> render = null)
        {
            if (!string.IsNullOrEmpty(item.TradePart))
                return $"刚在你那家电脑店换下来的。{(item.Claim == UsedCondition.Good ? "之前一直用着呢。" : item.Claim == UsedCondition.Flawed ? "偶尔会出点毛病。" : "已经点不亮了。")}";
            string statement = SellerStatements[Math.Max(0, Math.Min(3, item.Statement))];
            FormattableString detail = item.Product == ArtifactProduct
                ? null : (FormattableString)$" 我说的状态是：{ConditionName(item.Claim)}。";
            string source = detail == null ? " 我觉得这件是老物件，你仔细看看。" : detail.ToString();
            return render == null ? statement + source : render(statement, null) + render(source, detail);
        }
        public bool IsSpecialBusiness(OwnedShop shop)=>shop!=null&&(shop.RetailKind=="restaurant"||shop.RetailKind=="secondhand");
        public SpecialBusinessState SpecialBusiness(string shopId)
        {
            if(!_specialBusinesses.TryGetValue(shopId,out var state))_specialBusinesses[shopId]=state=new SpecialBusinessState{ShopId=shopId,NextVisit=Clock.Now.TotalMinutes+12};
            return state;
        }
        public bool SpecialBusinessBusy(OwnedShop shop)
        {
            if(!_specialBusinesses.TryGetValue(shop.Place.Id,out var s))return false;
            return s.Used.Any(i=>!i.Sold)||s.Orders.Any(o=>o.Stage!=DiningStage.Completed&&o.Stage!=DiningStage.Left);
        }
        private static int Furnished(OwnedShop shop,string id)=>shop.Layout.Count(p=>p.Id==id);
        public string SpecialFitGap(OwnedShop shop)
        {
            if(shop.RetailKind=="restaurant")
            {
                List<string> missing = null;
                foreach (string id in RestaurantServiceFurniture)
                    if (!OpeningFurniturePlaced(shop, id))
                        (missing ??= new List<string>()).Add(OpeningFurnitureName(id));
                return missing == null ? null : string.Join("、", missing);
            }
            if(shop.RetailKind=="secondhand")
            {
                var missing=new List<string>();
                foreach(string id in new[]{"used_buydesk","used_display",FurnitureCatalog.ShopCounter})
                    if(Furnished(shop,id)<1)missing.Add(FurnitureCatalog.Get(id).Name);
                if(!shop.Layout.Any(p=>FurnitureCatalog.Get(p.Id)?.Fixture==FixtureKind.Shelf))missing.Add("货架（设置为二手转售品）");
                return missing.Count==0?null:string.Join("、",missing);
            }
            return null;
        }
        private bool SpecialPlayer(OwnedShop shop)=>shop!=null&&InPlayerShop&&CurrentShop==shop&&!_sleeping&&!IsWorking&&!CityActivityExclusive&&!IsRenovating&&!IsGameOver;
        private Employee[] SpecialWorkers(OwnedShop shop,EmployeeRole role,GameTimestamp now)=>ShopStaff(shop,role).Where(e=>e.OnDuty(now)&&CityEmployeeAvailable(e,shop)).ToArray();
        public bool SpecialOpen(OwnedShop shop, GameTimestamp now) => SpecialOpen(shop, now, SpecialPlayer(shop));
        private bool SpecialOpen(OwnedShop shop, GameTimestamp now, bool playerPresent) =>
            shop.Sim.InHours(now) && CanServeSpecialShop(shop, now, playerPresent);
        private bool CanServeSpecialShop(OwnedShop shop, GameTimestamp now, bool playerPresent) =>
            shop.Rented && !IsGameOver && !shop.Sim.ForcedClosed && ShopPowerTraffic(shop, now) > 0
            && SpecialFitGap(shop) == null
            && (playerPresent || SpecialWorkers(shop, EmployeeRole.Chef, now).Length > 0
                || SpecialWorkers(shop, EmployeeRole.Waiter, now).Length > 0
                || shop.RetailKind == "secondhand" && (SpecialWorkers(shop, EmployeeRole.Appraiser, now).Length > 0
                    || SpecialWorkers(shop, EmployeeRole.Cashier, now).Length > 0
                    || SpecialWorkers(shop, EmployeeRole.Repairer, now).Length > 0));
        public bool ShopFinishingService(OwnedShop shop)
        {
            if (shop == null || shop.Sim.InHours(Clock.Now)) return false;
            if (shop.RetailKind == "restaurant")
                return _specialBusinesses.TryGetValue(shop.Place.Id, out var state)
                    && state.Orders.Any(order => !order.IsFishOrder && GuestStillHere(order)) && CanServeSpecialShop(shop, Clock.Now, SpecialPlayer(shop));
            if (shop.RetailKind == "secondhand" && _specialBusinesses.TryGetValue(shop.Place.Id, out var usedState)
                && usedState.Used.Any(item => item.WaitingForPurchase) && CanServeSpecialShop(shop, Clock.Now, SpecialPlayer(shop)))
                return true;
            return shop.Sim.ActiveCustomers.Count > 0 && shop.Sim.CanServeAt(Clock.Now, shop.Sim.PlayerPresent);
        }

        private static bool GuestStillHere(DiningOrder order) => order.Stage != DiningStage.Left && order.Stage != DiningStage.Completed;

        private void TickSpecialBusinesses(GameTimestamp from,GameTimestamp to)
        {
            foreach(var shop in MyShops.Where(IsSpecialBusiness))
            {
                shop.Sim.TradingEnabled=shop.RetailKind=="secondhand";
                var state=SpecialBusiness(shop.Place.Id);
                // Minute stepping preserves cooking, waiting and settlement order during sleep/fast-forward.
                for(long minute=from.TotalMinutes+1;minute<=to.TotalMinutes;minute++)
                {
                    var now=GameTimestamp.From(new GameDate((int)(minute/1440)),(int)(minute%1440));
                    if (shop.RetailKind == "restaurant")
                    {
                        bool inHours = shop.Sim.InHours(now);
                        if (!inHours && state.Orders.Count == 0) continue;
                        bool canServe = CanServeSpecialShop(shop, now, SpecialPlayer(shop));
                        bool open = inHours && canServe;
                        if (open) shop.Sim.RecordWeeklyRestaurant(now.Date, opened: true);
                        TickRestaurant(shop, state, now, open, canServe);
                    }
                    else TickUsedShop(shop, state, now);
                }
            }
        }
        // 换下来的配件占用原有的卖家名额，不凭空进库。每店每天只接一位，最迟次日送到。
        private void ReferTradeIn(OwnedShop source, PartDef part)
        {
            if (source.RetailKind != "computer" || part == null
                || !PlayerManagesShop(source) || CompanyOfShop(source) != null) return;
            int day = Clock.Today.TotalDays + 1;
            foreach (var store in MyShops)
            {
                if (store.RetailKind != "secondhand" || !store.Rented || !PlayerManagesShop(store)
                    || CompanyOfShop(store) != null) continue;
                var state = SpecialBusiness(store.Place.Id);
                if (state.TradeDay == day || !string.IsNullOrEmpty(state.TradePart) && day <= state.TradeDay + 1) continue;
                var old = PartCatalog.Find(part.Category, Math.Max(0, part.Tier - 1));
                if (old == null) return;
                state.TradePart = old.Id;
                state.TradeFrom = ShopTitle(source);
                state.TradeDay = day;
                return;
            }
        }

        private UsedItem NextUsedSeller(OwnedShop shop, SpecialBusinessState state, long minute)
        {
            if (string.IsNullOrEmpty(state.TradePart)) return CreateSeller(state, minute);
            string id = state.TradePart;
            state.TradePart = null;
            var part = PartCatalog.All.FirstOrDefault(p => p.Id == id);
            if (part == null || minute / 1440 > state.TradeDay || CompanyOfShop(shop) != null)
                return CreateSeller(state, minute);

            // 仍按卖家自述定要价，成交后才能知道实际成色。
            var item = new UsedItem { Id = state.NextId++, ExpiresAt = minute + UsedSellerWaitMinutes,
                Product = TradeInProduct, TradePart = id, TradeFrom = state.TradeFrom,
                SellerId = Random.Next(0, SellerNames.Length) };
            item.Personality = item.SellerId % SellerPersonalities.Length;
            int roll = Random.Next(0, 100);
            item.Condition = roll < 51 ? UsedCondition.Good : roll < 86 ? UsedCondition.Flawed : UsedCondition.Broken;
            item.Claim = Random.Chance(item.Personality == 1 ? .4 : .75) ? item.Condition : UsedCondition.Good;
            var estimate = item.Copy();
            estimate.Condition = item.Claim;
            item.Asking = Math.Max(1, (long)(UsedValue(estimate) * Random.Range(.55, .85)));
            item.Minimum = Math.Max(1, (long)(item.Asking * Random.Range(.65, .95)));
            Say($"电脑店转来一位卖家 · {part.Name}\n{ShopTitle(shop)}收购台，开价 ¥{item.Asking}。");
            return item;
        }

        // 一笔真实消费后，由正在当班、曾与玩家出游的熟人把客人带给另一家店。
        // 和普通介绍共用次数、冷却和成交判定，不从介绍来的顾客再转介绍。
        private void RecommendOtherShop(OwnedShop source, GameTimestamp now)
        {
            if (MyShopCount < 2 || !EventsEnabled || now.TotalMinutes < _nextFriendVisit
                || !PlayerManagesShop(source) || CompanyOfShop(source) != null) return;
            var worker = Employees.FirstOrDefault(row => row.Shop == source
                && row.Role is EmployeeRole.Cashier or EmployeeRole.Appraiser or EmployeeRole.Waiter or EmployeeRole.Salesperson
                && FriendOf(row.Person.PersonId) is { Outings: > 0 } && row.Person.OnDuty(now)
                && CityEmployeeAvailable(row.Person, source));
            if (worker == null || CityPerson(worker.Person.PersonId) == null) return;
            var friend = FriendOf(worker.Person.PersonId);
            if (friend.ChapterReferralDue || friend.LastShopSuggestionDay == now.Date.TotalDays + 1) return;
            friend.LastShopSuggestionDay = now.Date.TotalDays + 1;
            PlanFriendVisit(friend, fromStore: source);
        }

        private UsedItem CreateSeller(SpecialBusinessState state,long now)
        {
            var item = new UsedItem { Id = state.NextId++, Statement = Random.Next(0, 4), ExpiresAt = now + UsedSellerWaitMinutes };
            item.SellerId = Random.Next(0, SellerNames.Length);
            item.Personality = item.SellerId % SellerPersonalities.Length;
            if (Random.Chance(.02))
            {
                item.Product = ArtifactProduct;
                item.Condition = Random.Chance(.10) ? UsedCondition.Good : UsedCondition.Replica;
                item.Claim = UsedCondition.Good;
                item.Minimum = Random.Next(2100, 2801);
                item.Asking = item.Minimum + Random.Next(200, 801);
                return item;
            }
            // Ordinary higher-value electronics are regular stock, not rare artifact rewards.
            item.Product = Random.Chance(.15) ? Random.Next(5, UsedValues.Length) : Random.Next(0, 4);
            int roll=Random.Next(0,100);item.Condition=roll<45?UsedCondition.Good:roll<73?UsedCondition.Flawed:roll<90?UsedCondition.Replica:UsedCondition.Broken;
            bool truthful=Random.Chance(item.Personality==0?.8:item.Personality==1?.35:.65);
            item.Claim=truthful?item.Condition:(UsedCondition)(((int)item.Condition+Random.Next(1,4))%4);
            double factor=item.Claim==UsedCondition.Good?1:item.Claim==UsedCondition.Flawed?.6:item.Claim==UsedCondition.Replica?.3:.08;
            item.Asking=Math.Max(1,(long)(UsedValues[item.Product]*factor*Random.Range(.55,.85)));
            item.Minimum=Math.Max(1,(long)(item.Asking*Random.Range(.65,.95)));return item;
        }
        private bool BuyUsed(OwnedShop shop, SpecialBusinessState state, UsedItem item, long bid, out string blocker, long at = -1)
        {
            blocker = null;
            long minute=at<0?Clock.Now.TotalMinutes:at;
            if(item==null||!item.WaitingForPurchase||item.ExpiresAt<=minute||bid<1||bid>1000000)return false;
            if(state.BudgetDay!=(int)(minute/1440)){state.BudgetDay=(int)(minute/1440);state.SpentToday=0;}
            if (bid < item.Minimum)
            {
                blocker = "卖家觉得报价太低。可加价再试，或拒收。";
                return false;
            }
            int stock = UsedStockCount(state);
            int limit = UsedStockLimit(shop);
            if (stock >= limit)
            {
                blocker = $"旧物库存已满（{stock}/{limit} 件）。请先卖出旧物，或增加二手转售品货架。";
                return false;
            }
            var payment = Money.FromYuan(bid);
            if (!Ledger.TryDebit(Clock.Today, "进货", payment, "二手收购 " + UsedItemName(item),
                LedgerAttribution.ForShop(shop.Place.Id, "used:" + item.Id + ":buy", "采购")))
            {
                blocker = "现金不足。";
                return false;
            }
            item.Owned=true;item.Cost=bid;state.SpentToday+=bid;Say("已收购"+UsedItemName(item)+"，支付 ¥"+bid+"。请鉴定后确认售价上架。");return true;
        }
        public bool OfferUsedPrice(int id, long bid) =>
            OfferUsedPrice(id, bid, out var blocker) || blocker != null && Fail(blocker);

        public bool OfferUsedPrice(int id, long bid, out string blocker)
        {
            var shop = CurrentShop;
            if (!SpecialPlayer(shop) || shop.RetailKind != "secondhand" || !CanServeSpecialShop(shop, Clock.Now, true))
            {
                blocker = "请到可以接待卖家的二手旧物店办理收购。";
                return false;
            }
            var state = SpecialBusiness(shop.Place.Id);
            return BuyUsed(shop, state, state.Used.FirstOrDefault(item => item.Id == id), bid, out blocker);
        }
        public bool DeclineUsedSeller(int id)
        {
            if(!SpecialPlayer(CurrentShop))return false;var s=SpecialBusiness(CurrentShop.Place.Id);
            bool removed=s.Used.RemoveAll(i=>i.Id==id&&i.WaitingForPurchase)>0;
            if(removed)Say("已拒收，卖家带走物品，没有扣款。");return removed;
        }
        public bool InspectUsed(int id)
        {
            if(!SpecialPlayer(CurrentShop)||CurrentShop.RetailKind!="secondhand")return false;
            var item=SpecialBusiness(CurrentShop.Place.Id).Used.FirstOrDefault(i=>i.Id==id&&i.Owned&&!i.Sold);
            if(item==null||item.Inspected)return false;item.Inspected=true;item.Price=UsedValue(item);
            Say("鉴定结果："+UsedItemName(item)+" · "+UsedConditionName(item)+"，参考价 ¥"+item.Price+"。");return true;
        }
        public bool ListUsedItem(int id, long price) =>
            ListUsedItem(id, price, out var blocker) || Fail(blocker);

        public bool ListUsedItem(int id, long price, out string blocker)
        {
            var shop = CurrentShop;
            if (!SpecialPlayer(shop) || shop.RetailKind != "secondhand")
            {
                blocker = InPlayerShop && shop.RetailKind == "secondhand" && IsRenovating
                    ? "本店今日歇业装修。请等明天恢复营业后再上架。"
                    : "请在自己的二手旧物店内上架。";
                return false;
            }
            var item = SpecialBusiness(shop.Place.Id).Used.FirstOrDefault(i => i.Id == id);
            blocker = SetUsedListing(shop, item, price);
            if (blocker != null) return false;
            Say(UsedItemName(item) + "已按 ¥" + price + " 上架到二手转售品货架，等待顾客挑选、结账。");
            return true;
        }
        public bool DiscardUsed(int id)
        {
            if(!SpecialPlayer(CurrentShop))return false;
            if(UsedReserved(CurrentShop,id))return Fail("顾客正在结账，不能丢弃这件商品。");
            if(SpecialBusiness(CurrentShop.Place.Id).Used.Any(i=>i.Id==id&&i.RepairWorkRemaining>0))return Fail("修复中的物品不能丢弃。");
            return SpecialBusiness(CurrentShop.Place.Id).Used.RemoveAll(i=>i.Id==id&&i.Owned&&!i.Sold)>0;
        }
        public static double AppraiserAccuracy(int intelligence)=>.3+.006*Math.Max(0,Math.Min(100,intelligence));
        public static double UsedTargetGrossMargin(double risk) => .45 - .20 * Math.Max(0, Math.Min(1, risk));
        private static long AutomaticUsedOffer(UsedItem seller, UsedItem estimate, SpecialBusinessState state, long cash)
        {
            long estimatedValue = UsedValue(estimate);
            long quote = seller.Product == ArtifactProduct
                ? (long)(estimatedValue * (.35 + .35 * state.Risk))
                : Math.Min((long)Math.Floor(estimatedValue * (1 - UsedTargetGrossMargin(state.Risk))),
                    Math.Max(1, (long)Math.Floor(seller.Asking * .9)));
            // Negotiate from the public asking price and appraisal, never the seller's hidden minimum.
            return Math.Max(0, Math.Min(quote, Math.Min(state.MaxOffer,
                Math.Min(Math.Max(0, state.DailyBudget - state.SpentToday), Math.Max(0, cash)))));
        }
        public event Action<OwnedShop, Employee, EmployeeRole> ShopStationWorked;

        private void TickUsedShop(OwnedShop shop,SpecialBusinessState state,GameTimestamp now)
        {
            long minute=now.TotalMinutes;
            TickUsedRepairs(shop, state, now);
            if(state.BudgetDay!=now.Date.TotalDays){state.BudgetDay=now.Date.TotalDays;state.SpentToday=0;}
            state.Used.RemoveAll(i=>i.WaitingForPurchase&&i.ExpiresAt<=minute);
            bool inHours=shop.Sim.InHours(now);
            if(!inHours&&!state.Used.Any(i=>i.WaitingForPurchase))return;
            if(!CanServeSpecialShop(shop,now,SpecialPlayer(shop)))return;
            if(inHours&&minute>=state.NextVisit)
            {
                state.NextVisit=minute+(long)Math.Ceiling(SpecialVisitInterval(shop,45)/(ShopPowerTraffic(shop,now) * shop.Sim.CityRetailDemandMultiplier));
                if (state.Used.Count(i => i.WaitingForPurchase) < UsedSellerQueueLimit && UsedStockCount(state) < UsedStockLimit(shop))
                    state.Used.Add(NextUsedSeller(shop, state, minute));
            }
            var worker=SpecialWorkers(shop,EmployeeRole.Appraiser,now).OrderByDescending(e=>e.Intelligence).FirstOrDefault();
            if(worker==null)return;
            var seller=state.Used.FirstOrDefault(i=>i.WaitingForPurchase);
            if (seller?.Product == ArtifactProduct && !seller.ArtifactAssessmentMade)
            {
                seller.ArtifactAssessmentMade = true;
                seller.ArtifactIdentified = Random.Chance(AppraiserAccuracy(worker.Intelligence));
                ShopStationWorked?.Invoke(shop, worker, EmployeeRole.Appraiser);
            }
            if(state.AutoPurchasePaused)return;
            if(seller!=null)
            {
                ShopStationWorked?.Invoke(shop, worker, EmployeeRole.Appraiser);
                bool artifact = seller.Product == ArtifactProduct;
                bool identified = artifact ? seller.ArtifactIdentified : Random.Chance(AppraiserAccuracy(worker.Intelligence));
                var estimate = seller.Copy();
                estimate.Condition = identified ? seller.Condition : seller.Claim;
                long bid = AutomaticUsedOffer(seller, estimate, state, Ledger.Balance.Yuan);
                // A worker only commits the high acquisition price after identifying an artifact.
                string blocker = null;
                if ((artifact && !identified) || bid < seller.Minimum || !BuyUsed(shop, state, seller, bid, out blocker, minute))
                {
                    if (blocker != null) Fail(blocker);
                    state.Used.Remove(seller);
                }
            }
            foreach(var item in state.Used.Where(i=>i.Owned&&!i.Sold).ToArray())
            {
                item.Inspected=true;
                if (item.RepairWorkRemaining > 0 || UsedCanRepair(item) && Furnished(shop, "used_repairbench") > 0
                    && SpecialWorkers(shop, EmployeeRole.Repairer, now).Length > 0
                    && Ledger.Balance >= Money.FromYuan(UsedRepairMaterialCost(item))) continue;
                if(!item.Listed&&shop.Sim.ShelfFillOf(PCShopSell.Core.Inventory.ShelfKinds.Get("secondhand")).UsedKg+UsedWeight(item)<=shop.Sim.ShelfCapacityOf(PCShopSell.Core.Inventory.ShelfKinds.Get("secondhand"))
                    && SetUsedListing(shop, item, Math.Max(1, UsedValue(item))) is string blocker)
                    Fail(blocker);
            }
            if(state.Used.Count>80)state.Used.RemoveAll(i=>i.Sold);
        }
        private static bool RestaurantIngredientsOnly(OwnedShop shop) => shop?.RetailKind == "restaurant";
        private static bool IsColdIngredientProduct(string id) => Gifts.Get(id)?.IngredientId != null;
        private static bool IsRawIngredientProduct(string id) => id == "produce:rice" || IsColdIngredientProduct(id);
        private static bool IsRiceDelivery(CourierItem item) => item.Kind == CourierItemKind.Rice
            || (item.Kind is CourierItemKind.Goods or CourierItemKind.Gift && item.Id == "produce:rice");
        private static bool IsColdIngredientDelivery(CourierItem item) => item.Kind == CourierItemKind.Ingredient
            || (item.Kind is CourierItemKind.Goods or CourierItemKind.Gift && IsColdIngredientProduct(item.Id));
        private static bool IsRawIngredientDelivery(CourierItem item) =>
            IsRiceDelivery(item) || IsColdIngredientDelivery(item);

        private static double RestaurantFridgeRoom(OwnedShop shop) =>
            Math.Max(0, FridgeCapacityOf(shop.Layout) - shop.Fridge.WeightKg);

        private string UnpackRestaurantIngredient(OwnedShop shop, CourierItem item)
        {
            double room = RestaurantFridgeRoom(shop);
            string Destination(double cold, double stored) => stored <= 1e-9 ? "已放入冰箱"
                : cold <= 1e-9 ? "已放入门店后仓" : "冰箱放不下的部分已放入门店后仓";
            if (IsRiceDelivery(item))
            {
                double kg = CourierItemKg(item);
                double cold = Math.Min(room, kg);
                shop.Fridge.Food.RiceKg += cold;
                shop.Locker.Food.RiceKg += kg - cold;
                return $"大米 {kg:0.##} 千克（{Destination(cold, kg - cold)}）";
            }
            var product = Gifts.Get(item.Id);
            int count = item.Count;
            int fits = count <= 0 ? 0 : FridgeUnitsThatFit(room, CourierItemKg(item) / count, count);
            string name = item.Kind == CourierItemKind.Ingredient ? Ingredients.Get(item.Id)?.Name ?? item.Id : product.Name;
            void Add(Backpack bag, int units, bool chilled)
            {
                if (units <= 0) return;
                if (item.Kind == CourierItemKind.Ingredient)
                    bag.Food.Ingredient.Add(new FoodBatch { Id = item.Id, Name = name, Count = units,
                        ExpireDay = FoodBatch.NoExpiry, Chilled = chilled, MarketFish = item.MarketFish });
                else AddRetailToBag(bag, product, units, FoodBatch.NoExpiry, chilled);
            }
            Add(shop.Fridge, fits, true);
            Add(shop.Locker, count - fits, false);
            return $"{name}×{count}（{Destination(fits, count - fits)}）";
        }

        private void NormalizeRestaurantIngredientStorage(OwnedShop shop)
        {
            if (!RestaurantIngredientsOnly(shop)) return;
            const string packagedRice = "produce:rice";
            var rice = Gifts.Get(packagedRice);
            foreach (var bag in new[] { shop.Locker, shop.Temp, shop.Fridge })
            {
                int count = bag.GiftCount(packagedRice);
                if (count > 0 && bag.TakeGift(packagedRice, count))
                    AddRetailToBag(bag, rice, count, FoodBatch.NoExpiry);
            }
            foreach (var line in shop.Sim.Stock.GoodsLines().Where(line => IsRawIngredientProduct(line.Key)).ToArray())
            {
                if (shop.Sim.Stock.TryRemoveGoods(line.Key, line.Value))
                    AddRetailToBag(shop.Locker, Gifts.Get(line.Key), line.Value, FoodBatch.NoExpiry);
            }
        }
        public int KitchenIngredientCount(OwnedShop shop,string id) => FridgeCapacityOf(shop.Layout) > 0 ? shop.Fridge.Food.IngredientCount(id) : 0;
        public double KitchenRice(OwnedShop shop) => FridgeCapacityOf(shop.Layout) > 0 ? shop.Fridge.Food.RiceKg : 0;

        public IEnumerable<FishDefinition> FishNeededForOrders()
        {
            var packed = new Dictionary<string, int>();
            foreach (var shop in MyShops.Where(x => x.Rented && x.RetailKind == "restaurant"))
            {
                if (!_specialBusinesses.TryGetValue(shop.Place.Id, out var state)) continue;
                foreach (var group in state.Orders.Where(o => o.IsFishOrder && o.Fish != null && o.DueAt > Clock.Now.TotalMinutes
                    && o.Stage == DiningStage.Waiting).GroupBy(o => o.FishId))
                {
                    string id = group.Key;
                    if (!packed.TryGetValue(id, out int have)) have = Backpack.Food.IngredientCount(id);
                    int needed = Math.Max(0, group.Count() - KitchenIngredientCount(shop, id) - shop.Locker.Food.IngredientCount(id));
                    packed[id] = Math.Max(0, have - needed);
                    if (needed > have) yield return group.First().Fish;
                }
            }
        }

        public IReadOnlyList<(string Name, bool InWarehouse)> RestaurantMissingIngredients(OwnedShop shop, SpecialBusinessState state, bool diningOnly = false)
        {
            var missing = new List<(string Name, bool InWarehouse)>();
            long now = Clock.Now.TotalMinutes;
            var waiting = state.Orders.Where(order => order.Stage == DiningStage.Waiting && !order.TableCleared
                && (!order.IsFishOrder || !diningOnly && now < order.DueAt));
            // 出餐时只报眼前能处理的缺料。常备菜单包含自动停售的菜，预订留在预订行。
            int recipes = state.RecipeMask;
            foreach (var order in waiting) recipes |= 1 << order.Recipe;

            if (recipes != 0 && KitchenRice(shop) < .25 - 1e-9)
                missing.Add(("大米", shop.Locker.Food.RiceKg > 1e-9));
            for (int recipe = 0; recipe < RecipeIngredients.Length; recipe++)
            {
                string id = RecipeIngredients[recipe];
                if ((recipes & (1 << recipe)) != 0 && KitchenIngredientCount(shop, id) < 1)
                    missing.Add((Ingredients.Get(id).Name, shop.Locker.Food.IngredientCount(id) > 0));
            }
            foreach (var order in waiting.Where(order => order.IsFishOrder).GroupBy(order => order.FishId).Select(group => group.First()))
            {
                if (order.Fish != null && KitchenIngredientCount(shop, order.FishId) < 1)
                    missing.Add((order.Fish.Name, shop.Locker.Food.IngredientCount(order.FishId) > 0));
            }
            return missing;
        }

        private int[] RestaurantMealChoices()
        {
            var shop=CurrentShop;
            if(!SpecialPlayer(shop)||shop.RetailKind!="restaurant"
                ||Furnished(shop,"restaurant_stove")==0||KitchenRice(shop)<.25-1e-9)return Array.Empty<int>();
            return Enumerable.Range(0,RecipeNames.Length).Where(i=>KitchenIngredientCount(shop,RecipeIngredients[i])>0).ToArray();
        }
        private bool EatRestaurantMeal(string meal)
        {
            var choices=RestaurantMealChoices();
            if(choices.Length==0)return false;
            int recipe=choices[Random.Next(0,choices.Length)];
            if(!ConsumeRecipe(CurrentShop,recipe))return false;
            double gain=Math.Min(MealGain,100-Player.Hunger);
            Player.Hunger+=gain;
            ApplyDiet(MealNutrition(RecipeIngredients[recipe]),MealMood(RecipeIngredients[recipe]));
            _lastAutomaticMealMinute=Clock.Now.TotalMinutes;
            ApplyShelfCapacity();
            Say($"{meal}在自己的餐厅吃了{RecipeNames[recipe]}，消耗本店大米 0.25 千克和{Ingredients.Get(RecipeIngredients[recipe]).Name} 1 份，饱腹 +{gain:0.#}。");
            return true;
        }
        public string RestaurantIngredientBlocker(OwnedShop shop, DiningOrder order) =>
            RestaurantOrderIngredients(shop, order).Blocker;

        public (string Blocker, bool MissingFish) RestaurantOrderIngredients(OwnedShop shop, DiningOrder order,
            Func<string, FormattableString, string> render = null)
        {
            _specialBusinesses.TryGetValue(shop.Place.Id, out var state);
            return RestaurantOrderIngredients(shop, state, order, Clock.Now.TotalMinutes, render);
        }

        private (string Blocker, bool MissingFish) RestaurantOrderIngredients(OwnedShop shop, SpecialBusinessState state, DiningOrder order, long minute,
            Func<string, FormattableString, string> render = null)
        {
            double riceStock = KitchenRice(shop);
            double rice = riceStock;
            Dictionary<string, int> reserved = null;
            int Available(string id) => KitchenIngredientCount(shop, id)
                - (reserved != null && reserved.TryGetValue(id, out int count) ? count : 0);
            void Reserve(string id)
            {
                reserved ??= new Dictionary<string, int>();
                reserved[id] = reserved.TryGetValue(id, out int count) ? count + 1 : 1;
            }

            // Keep ingredients in the fridge until a cook actually starts. Reserve only whole,
            // currently cookable preorders so a missing fish cannot block the rest of the kitchen.
            if (state != null)
            {
                var pending = state.Orders.Where(o => o.IsFishOrder && o.Stage == DiningStage.Waiting && minute < o.DueAt)
                    .OrderBy(o => o.DueAt).ThenBy(o => o.Id);
                foreach (var preorder in pending)
                {
                    if (preorder.Id == order.Id || rice < .25 - 1e-9) break;
                    string preorderIngredient = RecipeIngredients[preorder.Recipe];
                    if (preorder.Fish == null || Available(preorderIngredient) < 1 || Available(preorder.FishId) < 1) continue;
                    rice -= .25;
                    Reserve(preorderIngredient);
                    Reserve(preorder.FishId);
                }
            }

            string recipeIngredient = RecipeIngredients[order.Recipe];
            int ingredient = Available(recipeIngredient);
            var fish = order.Fish;
            int fishCount = fish == null ? 0 : Available(fish.Id);
            bool missingFish = fish != null && fishCount < 1;
            string blocker = RestaurantShortage(order.Recipe, 1, fish, rice, ingredient, fishCount, render);
            if (reserved != null && ((rice < .25 - 1e-9 && rice < riceStock)
                || (ingredient < 1 && reserved.ContainsKey(recipeIngredient))
                || (missingFish && reserved.ContainsKey(fish.Id))))
                blocker += render?.Invoke("部分库存已留给优先预订。", null) ?? "部分库存已留给优先预订。";
            return (blocker, missingFish);
        }

        private string RestaurantIngredientBlocker(OwnedShop shop, int recipe, FishDefinition fish, int servings = 1) =>
            RestaurantShortage(recipe, servings, fish, KitchenRice(shop), KitchenIngredientCount(shop, RecipeIngredients[recipe]),
                fish == null ? 0 : KitchenIngredientCount(shop, fish.Id));

        private static string RestaurantShortage(int recipe, int servings, FishDefinition fish, double rice, int ingredient, int fishCount,
            Func<string, FormattableString, string> render = null)
        {
            double riceShort = .25 * servings - rice;
            int ingredientShort = servings - ingredient;
            int fishShort = fish == null ? 0 : servings - fishCount;
            if (riceShort <= 1e-9 && ingredientShort <= 0 && fishShort <= 0) return null;

            string Copy(FormattableString template) => render?.Invoke(template.ToString(), template) ?? template.ToString();
            string pantry = riceShort > 1e-9 ? Copy($"冰箱缺大米 {riceShort:0.###} 千克。") : "";
            string fridge = ingredientShort > 0 ? Copy($"{Ingredients.Get(RecipeIngredients[recipe]).Name} {ingredientShort} 份") : "";
            if (fishShort > 0)
                fridge += (fridge.Length == 0 ? "" : render?.Invoke("、", null) ?? "、") + Copy($"{fish.Name} {fishShort} 条");
            return pantry + (fridge.Length == 0 ? "" : Copy($"冰箱缺{fridge}。"));
        }

        private bool ConsumeRecipe(OwnedShop shop,int recipe, FishDefinition fish = null)
        {
            string id=RecipeIngredients[recipe];
            if (RestaurantIngredientBlocker(shop, recipe, fish) != null) return false;
            shop.Fridge.Food.RiceKg = Math.Max(0, shop.Fridge.Food.RiceKg - .25);
            Pantry.TakeBowl(shop.Fridge.Food.Ingredient, id);
            if (fish != null) Pantry.TakeBowl(shop.Fridge.Food.Ingredient, fish.Id);
            return true;
        }
        private bool StartRestaurantOrder(OwnedShop shop,SpecialBusinessState state,DiningOrder order,long minute,bool automatic=false,int stove=-1)
        {
            if(order==null||order.Stage!=DiningStage.Waiting||SpecialFitGap(shop)!=null)return false;
            if (order.IsFishOrder && minute >= order.DueAt) return false;
            if(state.Orders.Count(o=>o.Stage==DiningStage.Cooking||o.Stage==DiningStage.Burnt)>=Furnished(shop,"restaurant_stove"))return automatic?false:Fail("锅位正在使用。");
            var used=state.Orders.Where(o=>o.Stage==DiningStage.Cooking||o.Stage==DiningStage.Burnt).Select(o=>o.Stove).ToArray();
            if(stove<0)stove=Enumerable.Range(0,Furnished(shop,"restaurant_stove")).First(i=>!used.Contains(i));
            if(used.Contains(stove))return false;
            if (RestaurantOrderIngredients(shop, state, order, minute).Blocker is string missing)
                return automatic ? false : Fail(missing);
            if (!ConsumeRecipe(shop, order.Recipe, order.Fish)) return false;
            order.Stove=stove;order.Stage=DiningStage.Cooking;order.Started=minute;order.ReadyAt=minute+8;order.BurnAt=minute+38;return true;
        }
        public bool StartRestaurantCooking(int id)
        {
            if (!SpecialPlayer(CurrentShop) || CurrentShop.RetailKind != "restaurant"
                || !CanServeSpecialShop(CurrentShop, Clock.Now, true)) return false;
            var s=SpecialBusiness(CurrentShop.Place.Id);return StartRestaurantOrder(CurrentShop,s,s.Orders.FirstOrDefault(o=>o.Id==id),Clock.Now.TotalMinutes);
        }
        public bool PlateRestaurantOrder(int id)
        {
            if(!SpecialPlayer(CurrentShop)||CurrentShop.RetailKind!="restaurant")return false;
            var o=SpecialBusiness(CurrentShop.Place.Id).Orders.FirstOrDefault(x=>x.Id==id);
            if(!CanTakeOffHeat(o,Clock.Now.TotalMinutes))return Fail("还没熟或已经焦糊。");
            o.Stage=DiningStage.Ready;return true;
        }
        public bool ServeRestaurantOrder(int id)
        {
            if(!SpecialPlayer(CurrentShop)||CurrentShop.RetailKind!="restaurant")return false;
            var o=SpecialBusiness(CurrentShop.Place.Id).Orders.FirstOrDefault(x=>x.Id==id);
            if(!JobMatches(RestaurantJob.Serve,o,Clock.Now.TotalMinutes))return false;
            o.Stage=DiningStage.Eating;o.EatUntil=Clock.Now.TotalMinutes+15;return true;
        }
        public bool HandInRestaurantFishOrder(int id)
        {
            var shop = CurrentShop;
            if (!SpecialPlayer(shop) || shop.RetailKind != "restaurant") return false;
            var state = SpecialBusiness(shop.Place.Id);
            var order = state.Orders.FirstOrDefault(o => o.Id == id);
            if (order?.IsFishOrder != true || order.Stage != DiningStage.Ready || Clock.Now.TotalMinutes >= order.DueAt)
                return Fail("请先做好鱼餐，并在交期前交付。");
            if (Furnished(shop, FurnitureCatalog.ShopCounter) == 0) return Fail("请先摆放收银台。");
            SettleRestaurantTable(shop, state, order, Clock.Now);
            state.Orders.Remove(order);
            return true;
        }

        public bool DeclineRestaurantFishOrder(int id)
        {
            var shop = CurrentShop;
            if (!SpecialPlayer(shop) || shop.RetailKind != "restaurant") return false;
            var state = SpecialBusiness(shop.Place.Id);
            var order = state.Orders.FirstOrDefault(o => o.Id == id && o.IsFishOrder && o.Stage == DiningStage.Waiting);
            if (order == null || state.Workers.Any(w => w.Busy && w.OrderId == id)) return false;
            return state.Orders.Remove(order);
        }

        public bool ClearRestaurantOrder(int id)
        {
            var shop = CurrentShop;
            if (!SpecialPlayer(shop) || shop.RetailKind != "restaurant") return false;
            var state = SpecialBusiness(shop.Place.Id);
            if (state.Workers.Any(worker => worker.Busy && worker.OrderId == id)) return false;
            return ClearRestaurantOrder(shop, state, state.Orders.FirstOrDefault(order => order.Id == id), Clock.Now);
        }
        private bool ClearRestaurantOrder(OwnedShop shop,SpecialBusinessState state,DiningOrder order,GameTimestamp now)
        {
            if(order?.NeedsClearing!=true)return false;
            if (order.Stage == DiningStage.Burnt
                && (order.IsFishOrder ? now.TotalMinutes < order.DueAt : now.TotalMinutes - order.Arrived < RestaurantMealPatienceMinutes))
            { order.Stage = DiningStage.Waiting; order.Stove = -1; return true; }
            if (order.Stage == DiningStage.Checkout)
            {
                if (Furnished(shop, FurnitureCatalog.ShopCounter) == 0) return false;
                SettleRestaurantTable(shop, state, order, now);
            }
            bool removed = state.Orders.Remove(order);
            if (removed && !order.IsFishOrder && order.Table >= 0) SeatWaitingGuest(shop, state);
            return removed;
        }

        private const int TableWaitMinutes = 24;
        private const int RestaurantMealPatienceMinutes = 4 * 60;
        private const int RestaurantCheckoutPatienceMinutes = 60;

        public int RestaurantTablesAwaitingPayment(OwnedShop shop) => shop?.RetailKind=="restaurant"
            && _specialBusinesses.TryGetValue(shop.Place.Id,out var state)
                ? state.Orders.Count(o=>o.Stage==DiningStage.Checkout) : 0;

        public int RestaurantArrivalsToday(OwnedShop shop) =>
            _specialBusinesses.TryGetValue(shop.Place.Id, out var state) && state.RestaurantArrivalDay == Clock.Today.TotalDays
                ? state.RestaurantArrivalsToday : 0;

        public int RestaurantLossesToday(OwnedShop shop) =>
            _specialBusinesses.TryGetValue(shop.Place.Id, out var state) && state.RestaurantVisitDay == Clock.Today.TotalDays
                ? state.RestaurantCompletedVisits.Count(visit => visit.CountedAsLost) : 0;

        public IEnumerable<ShopVisitDetail> RestaurantVisitsToday(OwnedShop shop, bool lossesOnly)
        {
            if (!_specialBusinesses.TryGetValue(shop.Place.Id, out var state)) yield break;
            int day = Clock.Today.TotalDays;
            long dayStart = (long)day * GameTimestamp.MinutesPerDay;
            if (state.RestaurantVisitDay == day)
                foreach (var visit in state.RestaurantCompletedVisits)
                    if (lossesOnly ? visit.CountedAsLost : visit.ArrivalMinute >= dayStart)
                        yield return visit;
            if (lossesOnly) yield break;
            foreach (var order in state.Orders)
            {
                if (order.IsFishOrder || order.Arrived < dayStart || order.Stage == DiningStage.Left || order.Stage == DiningStage.Completed) continue;
                yield return new ShopVisitDetail
                {
                    CustomerId = order.Id,
                    ArrivalMinute = order.Arrived,
                    StatusText = (order.Takeaway ? "打包 · " : order.WaitingForSeat ? "等位 · " : "") + (order.Stage switch
                    {
                        DiningStage.Waiting => "已点餐",
                        DiningStage.Cooking => "烹饪中",
                        DiningStage.Ready => "等待上菜",
                        DiningStage.Eating => "用餐中",
                        DiningStage.Checkout => "等待收桌收款",
                        DiningStage.Burnt => "等待重做",
                        _ => "在店"
                    }) + " · " + RecipeNames[order.Recipe]
                };
            }
        }

        private static void RecordRestaurantVisit(SpecialBusinessState state, GameTimestamp now, ShopVisitDetail visit)
        {
            if (state.RestaurantVisitDay != now.Date.TotalDays)
            {
                state.RestaurantCompletedVisits.Clear();
                state.RestaurantVisitDay = now.Date.TotalDays;
            }
            state.RestaurantCompletedVisits.Add(visit);
            if (visit.CountedAsLost) state.Lost++;
        }

        private void RecordRestaurantLoss(OwnedShop shop, SpecialBusinessState state, GameTimestamp now, int id, long arrived, LeaveReason reason)
        {
            shop.Sim.RecordWeeklyRestaurant(now.Date, reason: reason);
            RecordRestaurantVisit(state, now, new ShopVisitDetail
            {
                CustomerId = id, ArrivalMinute = arrived, State = CustomerState.Left,
                CountedAsLost = true, Reason = reason,
                StatusText = reason == LeaveReason.NoStock
                    ? (KitchenRice(shop) < .25 - 1e-9 ? "已离店 · 大米不足" : "已离店 · 缺少可用食材") : null
            });
            ShopGuestChanged?.Invoke(shop.Place, ShopGuestEvent.LeftWithoutPaying);
        }

        private static string RestaurantSaleId(OwnedShop shop, DiningOrder order) =>
            $"meal:{shop.Place.Id}:{order.Arrived}:{order.Id}";

        private void SettleRestaurantTable(OwnedShop shop,SpecialBusinessState state,DiningOrder order,GameTimestamp now)
        {
            string name = order.DishName;
            Ledger.Credit(now.Date,"餐饮",Money.FromYuan(order.Price),name+(order.IsFishOrder?"预订":order.Takeaway?"打包":"堂食"),LedgerAttribution.ForShop(shop.Place.Id, RestaurantSaleId(shop, order) + ":paid", "销售"));
            // 紧接菜品入账识别首单，饮料和小费有各自的流水。
            NoteSaleHighlight(shop, name, Money.FromYuan(order.Price));
            RecordAggregateReceipt(shop, "meal:" + order.Id, name, Money.FromYuan(order.Price), now.Date.TotalDays);
            state.Revenue+=order.Price;state.Paid++;order.Stage=DiningStage.Completed;
            RecommendOtherShop(shop, now);
            SuggestNextStop(shop);
            shop.Sim.RecordWeeklyRestaurant(now.Date, paid: true);
            shop.Sim.AdjustShopAwareness(ShopSimulation.SaleAwarenessGain);
            shop.Sim.AdjustShopReputation(.12);
            ShopGuestChanged?.Invoke(shop.Place, ShopGuestEvent.Paid);
            if (order.IsFishOrder)
            {
                shop.Sim.AdjustPersonalReputation(order.ReputationReward);
                Say($"已交付鱼餐「{name}」，收款 ¥{order.Price:N0}，名望 +{order.ReputationReward:0.##}。");
                return;
            }
            if (order.Takeaway)
            {
                RecordRestaurantVisit(state, now, new ShopVisitDetail
                {
                    CustomerId = order.Id, ArrivalMinute = order.Arrived, State = CustomerState.Paid,
                    ProductName = name + "（打包）", PaidCents = Money.FromYuan(order.Price).Cents
                });
                return;
            }
            var drink = SellRestaurantDrink(shop, state, order, now);
            var tip = RestaurantServiceTip(shop, state, order, now);
            RecordRestaurantVisit(state, now, new ShopVisitDetail
            {
                CustomerId = order.Id, ArrivalMinute = order.Arrived, State = CustomerState.Paid,
                ProductName = drink.Name == null ? name : name + "、" + drink.Name,
                PaidCents = Money.FromYuan(order.Price).Cents + drink.Price.Cents + tip.Cents
            });
        }
        private static int FreeDiningTable(SpecialBusinessState state, int tables)
        {
            for (int i = 0; i < tables; i++)
                if (!state.Orders.Any(o => !o.IsFishOrder && !o.TableCleared && o.Table == i)) return i;
            return -1;
        }

        private void SeatWaitingGuest(OwnedShop shop, SpecialBusinessState state)
        {
            var waiting = state.Orders.FirstOrDefault(o => o.WaitingForSeat);
            if (waiting == null) return;
            int tables = Math.Min(RestaurantTableLimit(shop.Sim.Size), RestaurantTablesPlaced(shop));
            waiting.Table = FreeDiningTable(state, tables);
        }

        // 等位和打包共用一个门口位置。快翻桌时优先等位，只有饭点、人手齐、厨房有余力才接打包。
        private bool CanPreorderAtDoor(OwnedShop shop, SpecialBusinessState state, GameTimestamp now, out bool takeaway)
        {
            takeaway = false;
            long minute = now.TotalMinutes;
            if (state.Orders.Any(o => o.WaitingForSeat || o.Takeaway)
                || !shop.Sim.InHours(new GameTimestamp(minute + TableWaitMinutes))
                || SpecialWorkers(shop, EmployeeRole.Chef, now).Length == 0
                || SpecialWorkers(shop, EmployeeRole.Waiter, now).Length == 0) return false;
            if (state.Orders.Any(o => !o.IsFishOrder && !o.TableCleared &&
                (o.Stage == DiningStage.Eating && o.EatUntil <= minute + 10 || o.Stage == DiningStage.Checkout))) return true;
            int hour = now.MinuteOfDay / 60;
            if (hour is not (11 or 12 or 13 or 17 or 18 or 19) || minute < state.NextTakeaway
                || !shop.Sim.InHours(new GameTimestamp(minute + TakeawayWaitMinutes))
                || !state.Orders.Any(o => !o.IsFishOrder && o.Stage is DiningStage.Eating or DiningStage.Ready)
                || state.Orders.Any(o => !o.IsFishOrder && o.Stage == DiningStage.Waiting)
                || state.Orders.Count(o => o.Stage is DiningStage.Cooking or DiningStage.Burnt) >= Furnished(shop, "restaurant_stove")) return false;
            takeaway = true;
            return true;
        }

        private const int TakeawayWaitMinutes = 36;

        private void TickRestaurant(OwnedShop shop,SpecialBusinessState state,GameTimestamp now,bool open,bool canServe)
        {
            long minute=now.TotalMinutes;
            SeatWaitingGuest(shop, state);
            foreach(var o in state.Orders.ToArray())
            {
                if (o.IsFishOrder)
                {
                    if (minute >= o.DueAt)
                    {
                        state.Orders.Remove(o);
                        Say($"鱼餐预订「{o.DishName}」已超过交期。");
                    }
                    else if (o.Stage == DiningStage.Cooking && minute >= o.BurnAt) o.Stage = DiningStage.Burnt;
                    continue;
                }
                if (o.Takeaway && (!open || minute >= o.DueAt))
                {
                    state.Orders.Remove(o);
                    RecordRestaurantLoss(shop, state, now, o.Id, o.Arrived,
                        open ? LeaveReason.MealWaitTimeout : LeaveReason.ShopClosed);
                    continue;
                }
                if (o.WaitingForSeat && (!open || minute - o.Arrived >= TableWaitMinutes))
                {
                    // 还没坐下，无需收桌。已经下锅的食材照常消耗。
                    state.Orders.Remove(o);
                    RecordRestaurantLoss(shop, state, now, o.Id, o.Arrived,
                        open ? LeaveReason.NoTable : LeaveReason.ShopClosed);
                    continue;
                }
                if (!shop.Sim.InHours(now) && !canServe && GuestStillHere(o))
                {
                    o.Stage = DiningStage.Left;
                    RecordRestaurantLoss(shop, state, now, o.Id, o.Arrived, LeaveReason.ShopClosed);
                    if (o.TableCleared) state.Orders.Remove(o);
                    continue;
                }
                if (o.Stage == DiningStage.Waiting && minute - o.Arrived >= 5
                    && RestaurantOrderIngredients(shop, state, o, minute).Blocker != null)
                    ResolveDiningShortage(shop, state, o, now);
                if(o.Stage==DiningStage.Cooking&&minute>=o.BurnAt)o.Stage=DiningStage.Burnt;
                if ((o.Stage is DiningStage.Waiting or DiningStage.Cooking or DiningStage.Ready or DiningStage.Burnt)
                    && minute - o.Arrived >= RestaurantMealPatienceMinutes)
                {
                    o.Stage=DiningStage.Left;
                    RecordRestaurantLoss(shop, state, now, o.Id, o.Arrived, LeaveReason.MealWaitTimeout);
                    shop.Sim.AdjustShopReputation(-.3);
                }
                if(o.Stage==DiningStage.Eating&&minute>=o.EatUntil)
                {
                    o.Stage=DiningStage.Checkout;
                    o.CheckoutAt=minute;
                }
                if(o.Stage==DiningStage.Checkout&&minute>=o.CheckoutAt+RestaurantCheckoutPatienceMinutes)
                {
                    o.Stage=DiningStage.Left;
                    RecordRestaurantLoss(shop, state, now, o.Id, o.Arrived, LeaveReason.Impatient);
                    shop.Sim.AdjustShopReputation(-.3);
                    if(o.TableCleared)state.Orders.Remove(o);
                }
            }
            TickRestaurantWorkers(shop,state,now,canServe);
            if(!open||minute<state.NextVisit)return;
            state.NextVisit=minute + DiningArrivalInterval(SpecialVisitInterval(shop, RestaurantVisitMinutes),
                ShopPowerTraffic(shop, now) * shop.Sim.CityRetailDemandMultiplier);
            TrySeatRestaurantGuest(shop, state, now);
            OfferRestaurantFishOrder(state, minute);
        }

        private void OfferRestaurantFishOrder(SpecialBusinessState state, long minute)
        {
            if (minute < state.NextFishOrder || state.Orders.Count(o => o.IsFishOrder) >= RestaurantFishOrderLimit) return;
            var recipes = Enumerable.Range(0, RecipeNames.Length).Where(recipe => (state.RecipeMask & (1 << recipe)) != 0).ToArray();
            if (recipes.Length == 0) return;
            var fishOptions = state.NextFishOrder == 0 ? FarmFishThisWeek : FishingCatalog.Fish;
            int ticket = Random.Next(0, fishOptions.Sum(f => f.Weight));
            var fish = fishOptions[0];
            foreach (var option in fishOptions)
            {
                ticket -= option.Weight;
                if (ticket < 0) { fish = option; break; }
            }
            int recipe = recipes[Random.Next(0, recipes.Length)];
            state.Orders.Add(new DiningOrder
            {
                Id = state.NextId++, Recipe = recipe, Table = -1, Stage = DiningStage.Waiting, Arrived = minute,
                FishId = fish.Id, DueAt = minute + RestaurantFishOrderDays * GameTimestamp.MinutesPerDay,
                Price = ((long)Math.Round(RecipePrices[recipe] * state.MenuMarkup) + fish.DinnerSurcharge) * RestaurantFishOrderPriceMultiplier
            });
            int dayPlusOne = (int)(minute / GameTimestamp.MinutesPerDay) + 1;
            long nextDay = (long)dayPlusOne * GameTimestamp.MinutesPerDay;
            long secondOffer = minute + RestaurantFishSecondOfferGap;
            bool firstToday = state.LastFishOrderDayPlusOne != dayPlusOne;
            state.NextFishOrder = firstToday && secondOffer < nextDay && Random.Chance(.5) ? secondOffer : nextDay;
            state.LastFishOrderDayPlusOne = dayPlusOne;
        }

        public bool HasDiningDish(OwnedShop shop)
        {
            if (KitchenRice(shop) < .25 - 1e-9) return false;
            int menu = SpecialBusiness(shop.Place.Id).RecipeMask;
            for (int i = 0; i < RecipeIngredients.Length; ++i)
                if ((menu & (1 << i)) != 0 && KitchenIngredientCount(shop, RecipeIngredients[i]) > 0) return true;
            return false;
        }

        // 堂食只报能做的菜。已能开锅的鱼餐优先，先到的桌次再依次占用一份。
        // 这里只计算余量，实际扣料仍只在开锅时发生。
        private int AvailableDiningMenu(OwnedShop shop, SpecialBusinessState state, long minute, DiningOrder before = null)
        {
            double rice = KitchenRice(shop);
            if (rice < .25 - 1e-9 || state.RecipeMask == 0) return 0;
            var left = RecipeIngredients.Select(id => KitchenIngredientCount(shop, id)).ToArray();
            foreach (var order in state.Orders)
            {
                if (order.TableCleared || order.Stage != DiningStage.Waiting) continue;
                if (order.IsFishOrder)
                {
                    if (minute >= order.DueAt || RestaurantOrderIngredients(shop, state, order, minute).Blocker != null) continue;
                }
                else if (before != null && order.Id >= before.Id) continue;
                if (left[order.Recipe] <= 0) continue;
                left[order.Recipe]--;
                rice -= .25;
                if (rice < .25 - 1e-9) return 0;
            }
            int mask = state.RecipeMask;
            for (int i = 0; i < left.Length; ++i)
                if (left[i] == 0) mask &= ~(1 << i);
            return mask;
        }

        // 存档中的旧单，或点餐后被其他用途用掉的食材。保留原来的到店时间。
        private void ResolveDiningShortage(OwnedShop shop, SpecialBusinessState state, DiningOrder order, GameTimestamp now)
        {
            int available = AvailableDiningMenu(shop, state, now.TotalMinutes, order);
            for (int i = 0; i < RecipeNames.Length; i++)
            {
                if ((available & (1 << i)) == 0 || i == order.Recipe) continue;
                double originalMarkup = (double)order.Price / RecipePrices[order.Recipe];
                order.Recipe = i;
                order.Price = (long)Math.Round(RecipePrices[i] * originalMarkup);
                return;
            }
            if (now.TotalMinutes - order.Arrived < 20) return;
            order.Stage = DiningStage.Left;
            state.Orders.Remove(order); // 还没上过菜，无需收桌。
            RecordRestaurantLoss(shop, state, now, order.Id, order.Arrived, LeaveReason.NoStock);
            shop.Sim.AdjustShopReputation(-.3);
        }

        private bool TrySeatRestaurantGuest(OwnedShop shop, SpecialBusinessState state, GameTimestamp now)
        {
            long minute = now.TotalMinutes;
            int tables=Math.Min(RestaurantTableLimit(shop.Sim.Size), RestaurantTablesPlaced(shop));
            int table = FreeDiningTable(state, tables);
            if (tables <= 0) return false;
            if (state.RestaurantArrivalDay != now.Date.TotalDays)
            {
                state.RestaurantArrivalDay = now.Date.TotalDays;
                state.RestaurantArrivalsToday = 0;
            }
            state.RestaurantArrivalsToday++;
            shop.Sim.RecordWeeklyRestaurant(now.Date, arrived: true);
            ShopGuestChanged?.Invoke(shop.Place, ShopGuestEvent.Entered);
            bool takeaway = false;
            if (table < 0 && !CanPreorderAtDoor(shop, state, now, out takeaway))
            {
                RecordRestaurantLoss(shop, state, now, state.NextId++, minute, LeaveReason.NoTable);
                return false;
            }
            if (!Random.Chance(shop.Sim.MarkupPurchaseIntent(state.MenuMarkup)))
            {
                RecordRestaurantLoss(shop, state, now, state.NextId++, minute, LeaveReason.TooExpensive);
                return true;
            }
            int menu = AvailableDiningMenu(shop, state, minute);
            var recipes=Enumerable.Range(0,RecipeNames.Length).Where(i=>(menu&(1<<i))!=0).ToArray();
            if (recipes.Length == 0)
            {
                RecordRestaurantLoss(shop, state, now, state.NextId++, minute, state.RecipeMask == 0 ? LeaveReason.MenuUnavailable : LeaveReason.NoStock);
                return true;
            }
            int recipe=recipes[Random.Next(0,recipes.Length)];
            if (takeaway) state.NextTakeaway = minute + 45;
            state.Orders.Add(new DiningOrder
            {
                Id = state.NextId++, Recipe = recipe, Table = table, Stage = DiningStage.Waiting, Arrived = minute,
                Price = (long)Math.Round(RecipePrices[recipe]*state.MenuMarkup), Takeaway = takeaway,
                DueAt = takeaway ? minute + TakeawayWaitMinutes : 0
            });
            return true;
        }
        private void MoveSpecialBusinessState(string from,string to)
        {
            if(from==to||!_specialBusinesses.TryGetValue(from,out var state))return;
            _specialBusinesses.Remove(from);state.ShopId=to;_specialBusinesses[to]=state;
        }
        private const int RetailGoodsBalanceVersion = 3;

        private void SaveSpecialBusinesses(SaveData d)
        {
            d.restaurantFishOrderPriceVersion = RestaurantFishOrderPriceVersion;
            d.usedPurchaseDefaultsVersion = 2;
            d.retailGoodsBalanceVersion = RetailGoodsBalanceVersion;
            d.specialBusinesses=_specialBusinesses.Values.Select(s=>s.Copy()).ToArray();
            d.fixedSalePrices=MyShops.SelectMany(shop=>shop.Sim.FixedSalePrices.Select(p=>new SavedFixedSalePrice{ShopId=shop.Place.Id,Key=p.Key,Price=p.Value})).ToArray();
        }
        private void LoadSpecialBusinesses(SaveData d)
        {
            _specialBusinesses.Clear();
            foreach (var price in d.fixedSalePrices ?? Array.Empty<SavedFixedSalePrice>())
            {
                if (price == null) continue;
                long value = price.Price;
                if (d.retailGoodsBalanceVersion < RetailGoodsBalanceVersion && price.Key != null
                    && price.Key.StartsWith("g:", StringComparison.Ordinal))
                {
                    string id = price.Key.Substring(2);
                    if (d.retailGoodsBalanceVersion < 2)
                    {
                        double legacyFactor = ClothingProducts.IsClothing(id)
                            ? (d.retailGoodsBalanceVersion < 1 ? .95 : .95 / .9)
                            : PetShopCatalog.IsProduct(id) && d.retailGoodsBalanceVersion < 1 ? 1.5 : 1;
                        value = Math.Max(1, (long)Math.Round(value * legacyFactor, MidpointRounding.AwayFromZero));
                    }
                    if (RetailShopTypes.Sells("clothing", id))
                        value = Math.Max(1, (long)Math.Round(value * ClothingProducts.StoreSalePriceFactor, MidpointRounding.AwayFromZero));
                }
                ShopAt(price.ShopId)?.Sim.RestoreFixedSalePrice(price.Key, value);
            }
            foreach(var saved in d.specialBusinesses??Array.Empty<SpecialBusinessState>())
                if(saved!=null&&ShopAt(saved.ShopId)!=null)
                {
                    saved.Used=saved.Used??new List<UsedItem>();saved.Orders=saved.Orders??new List<DiningOrder>();saved.Workers=saved.Workers??new List<RestaurantWorker>();
                    var state=saved.Copy();var used=new HashSet<int>();
                    // Only migrate the default pair for that save version; preserve custom policies.
                    if ((d.usedPurchaseDefaultsVersion < 1 && state.DailyBudget == 500 && state.MaxOffer == 200)
                        || (d.usedPurchaseDefaultsVersion == 1 && state.DailyBudget == 5000 && state.MaxOffer == 2000))
                    {
                        state.DailyBudget = 10000;
                        state.MaxOffer = 3000;
                    }
                    if (state.LastFishOrderDayPlusOne == 0 && state.NextFishOrder >= LegacyFishOfferInterval && state.NextFishOrder != long.MaxValue)
                    {
                        // 旧存档保存的是上一单发出时间加两天。
                        state.LastFishOrderDayPlusOne = (int)((state.NextFishOrder - LegacyFishOfferInterval) / GameTimestamp.MinutesPerDay) + 1;
                        state.NextFishOrder = (long)state.LastFishOrderDayPlusOne * GameTimestamp.MinutesPerDay;
                    }
                    state.Orders.RemoveAll(order => order.TableCleared);
                    if (d.restaurantFishOrderPriceVersion < RestaurantFishOrderPriceVersion)
                        foreach (var order in state.Orders.Where(o => o.IsFishOrder &&
                            o.Stage is DiningStage.Waiting or DiningStage.Cooking or DiningStage.Ready or DiningStage.Burnt))
                            order.Price *= RestaurantFishOrderPriceMultiplier;
                    foreach (var order in state.Orders.Where(o => o.Stage == DiningStage.Checkout))
                        order.CheckoutAt = Math.Min(order.CheckoutAt, Clock.Now.TotalMinutes);
                    foreach(var order in state.Orders.Where(o=>o.Stage==DiningStage.Cooking||o.Stage==DiningStage.Burnt))
                    {if(order.Stove<0||used.Contains(order.Stove))order.Stove=Enumerable.Range(0,state.Orders.Count+1).First(i=>!used.Contains(i));used.Add(order.Stove);}
                    _specialBusinesses[saved.ShopId]=state;
                }
            foreach(var shop in MyShops.Where(IsSpecialBusiness))shop.Sim.TradingEnabled=shop.RetailKind=="secondhand";
        }
    }
}
