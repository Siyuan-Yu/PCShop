using System;
using System.Linq;
using System.Collections.Generic;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Shop
{
    [Serializable]
    public sealed class CitySavedCustomer
    {
        public int id, intent, category, tier, state, reason, paidWith, goodsExpiry = -1, displayTier = -1;
        public string personId, visitId, itemId, goodsId, interest;
        public long arrived, ready, waiting, spendCents, budgetCents;
        public bool cash, chilled, preferenceAssigned, fromDisplay;
        public int pickupShelfSlot; // 布局下标加一，旧存档缺失此字段时为零。
        public bool countedBrandVisit;
        public int employeeCheckoutMinutesWorked;
        public bool hasBrowseStart;
        public long browseStartedMinute;
        public long streetQuoteCents;
        public bool streetCompanion;
        public string referralProductId, referredBy, referrerName;
        public bool referralReserved, storyReferral, neighborhood, friendReturn, repairVisit;
        public int resaleId;
        public string resaleName;
        public CitySavedCustomer Copy() => (CitySavedCustomer)MemberwiseClone();
    }
    [Serializable]
    public struct ShopVisitDetail
    {
        public int CustomerId;
        public string PersonId, ProductName, StatusText;
        public long ArrivalMinute, PaidCents;
        public CustomerState State;
        public LeaveReason Reason;
        public bool CountedAsLost;
    }
    [Serializable]
    public sealed class CitySavedShopVisits
    {
        public string shopId;
        public int nextCustomerId, todayCustomers, todayLost;
        public int nextCustomerBuildOrderDay;
        public long todaySalesCents;
        public double arrivalCredit, arrivalThreshold = 1;

        public CitySavedCustomer[] customers;
        public ShopVisitDetail[] completedVisits;
        public int[] queue;
        public DayReportData day;
        public int weeklyVersion, weeklyClosedInHours;
        public bool weeklyOpened, weeklyReliable;
        public WeeklyShopDay[] weeklyDays, weeklyRestaurant;
        public WeeklyProductDay[] weeklyProducts;
        public WeeklyShopSetting[] weeklySettings;
        public WeeklyShopAction[] weeklyActions;

        internal CitySavedShopVisits WithShopId(string id)
        {
            var copy = (CitySavedShopVisits)MemberwiseClone();
            copy.shopId = id;
            return copy;
        }
    }
    [Serializable]
    public sealed class DayReportData
    {
        public int day, customers, paid, orders, expensive, impatient, stock, cash, closed;
        public long revenue;
    }
    public sealed partial class ShopSimulation
    {
        public CitySavedShopVisits SaveCityCustomers() => new CitySavedShopVisits {
            shopId = ShopId, nextCustomerId = _nextCustomerId,
            nextCustomerBuildOrderDay = _nextCustomerBuildOrderDay,
            todayCustomers = TodayCustomers, todayLost = TodayLost, todaySalesCents = TodaySales.Cents,
            arrivalCredit = _arrivalCredit, arrivalThreshold = _arrivalThreshold,
            queue = _queue.Select(c => c.Id).ToArray(),
            completedVisits = _completedVisits.ToArray(),
            weeklyVersion = 1, weeklyOpened = _weeklyOpened, weeklyReliable = _weeklyReliable,
            weeklyClosedInHours = _weeklyClosedInHours, weeklyRestaurant = _weeklyRestaurant.Values.ToArray(),
            weeklyDays = _weeklyDays.ToArray(), weeklyProducts = _weeklyProducts.Values.Select(row => row.Copy()).ToArray(),
            weeklySettings = _weeklySettings.Values.Select(row => row.Copy()).ToArray(), weeklyActions = _weeklyActions.ToArray(),
            day = new DayReportData { day = _day.Date.TotalDays, customers = _day.Customers, paid = _day.Paid, orders = _day.Orders,
                expensive = _day.LostTooExpensive, impatient = _day.LostImpatient, stock = _day.LostNoStock, cash = _day.LostNoCash, closed = _day.LostClosed, revenue = _day.Revenue.Cents },
            customers = _active.Where(c => c.State == CustomerState.Browsing || c.State == CustomerState.WaitingCheckout).Select(c => new CitySavedCustomer {
                id = c.Id, intent = (int)c.Intent, category = (int)c.DesiredCategory, tier = c.BuildTier, countedBrandVisit = c.CountedBrandVisit,
                employeeCheckoutMinutesWorked = c.EmployeeCheckoutMinutesWorked,
                state = (int)c.State, reason = (int)c.Reason, paidWith = (int)c.PaidWith,
                hasBrowseStart = c.BrowseStartedMinute >= 0, browseStartedMinute = c.BrowseStartedMinute,
                personId = c.PersonId, visitId = c.VisitId, itemId = c.Item?.Id, goodsId = c.GoodsId, interest = c.RetailInterestSeries,
                arrived = c.ArrivedAt.TotalMinutes, ready = c.ReadyAt.TotalMinutes, waiting = c.WaitingSince.TotalMinutes,
                spendCents = c.Spend.Cents, budgetCents = c.RetailBudgetCents, cash = c.CarriesCash,
                chilled = c.GoodsChilled, goodsExpiry = c.GoodsExpiryDay, displayTier = c.DisplayTier,
                fromDisplay = c.FromDisplay, pickupShelfSlot = (c.PickupShelfIndex ?? -1) + 1,
                resaleId=c.ResaleId,resaleName=c.ResaleName,preferenceAssigned = c.RetailPreferenceAssigned,
                streetQuoteCents = c.StreetQuoteCents, streetCompanion = c.StreetCompanion, referralProductId = c.ReferralProductId, referralReserved = c.ReferralReserved,
                referredBy = c.ReferredBy, referrerName = c.ReferrerName, friendReturn = c.FriendReturn, repairVisit = c.RepairVisit, storyReferral = c.StoryReferral, neighborhood = c.Neighborhood }).ToArray()
        };

        /// <summary>Inventory already excludes goods held by these visitors. Restore references only: no arrival events, purchases or stock removal.</summary>
        public void RestoreCityCustomers(CitySavedShopVisits data)
        {
            if (data == null || data.shopId != ShopId) return;
            _active.Clear(); _queue.Clear();
            _completedVisits.Clear();
            _completedVisits.AddRange(data.completedVisits ?? Array.Empty<ShopVisitDetail>());
            var byId = new Dictionary<int, ShopCustomer>();
            foreach (var x in data.customers ?? Array.Empty<CitySavedCustomer>())
            {
                if (x == null) continue;
                if (x.id <= 0 || byId.ContainsKey(x.id) || x.arrived < 0 || x.ready < 0 || x.waiting < 0
                    || x.spendCents < 0 || !Enum.IsDefined(typeof(CustomerIntent), x.intent) || !Enum.IsDefined(typeof(PartCategory), x.category)
                    || (x.state != (int)CustomerState.Browsing && x.state != (int)CustomerState.WaitingCheckout))
                    throw new InvalidOperationException("顾客存档状态无效，保留原存档并检查版本：" + x.id);
                string itemId = string.IsNullOrEmpty(x.itemId) ? null : x.itemId, goodsId = string.IsNullOrEmpty(x.goodsId) ? null : x.goodsId;
                var replacement = Gifts.RetailSaveReplacement(goodsId);
                bool changedGoods = replacement.id != goodsId;
                goodsId = replacement.id;
                if (itemId != null && !PartCatalog.Exists(itemId) || goodsId != null && Gifts.Get(goodsId) == null)
                    throw new InvalidOperationException("存档顾客持有未知商品，保留原存档并检查目录：" + (x.itemId ?? x.goodsId));
                if (changedGoods && x.state == (int)CustomerState.WaitingCheckout && replacement.units > 1)
                    Stock.ForceAddGoods(goodsId, replacement.units - 1);
                var c = new ShopCustomer(x.id, (CustomerIntent)x.intent, (PartCategory)x.category,
                    Math.Max(0, Math.Min(PartCatalog.TierCount - 1, x.tier)), new GameTimestamp(x.arrived), new GameTimestamp(x.ready), x.cash) {
                    State = (CustomerState)x.state, CountedBrandVisit = x.countedBrandVisit, Reason = Enum.IsDefined(typeof(LeaveReason), x.reason) ? (LeaveReason)x.reason : LeaveReason.None,
                    BrowseStartedMinute = x.hasBrowseStart ? Math.Max(x.arrived, x.browseStartedMinute) : -1,
                    EmployeeCheckoutMinutesWorked = Math.Clamp(x.employeeCheckoutMinutesWorked, 0, EmployeeCheckoutCycleMinutes - 1),
                    PaidWith = Enum.IsDefined(typeof(PayChannel), x.paidWith) ? (PayChannel)x.paidWith : PayChannel.Cash,
                    PersonId = string.IsNullOrEmpty(x.personId) ? null : x.personId, VisitId = string.IsNullOrEmpty(x.visitId) ? null : x.visitId, WaitingSince = new GameTimestamp(x.waiting),
                    Item = itemId == null ? null : PartCatalog.Get(itemId), GoodsId = goodsId,ResaleId=x.resaleId,ResaleName=x.resaleName,
                    GoodsChilled = x.chilled, GoodsExpiryDay = x.goodsExpiry,
                    DisplayTier = x.displayTier >= 0 && x.displayTier < PartCatalog.TierCount ? x.displayTier : -1,
                    FromDisplay = x.fromDisplay, PickupShelfIndex = x.pickupShelfSlot > 0 ? x.pickupShelfSlot - 1 : (int?)null,
                    Spend = changedGoods ? GoodsPriceOf(goodsId) : Money.FromCents(x.spendCents), RetailInterestSeries = x.interest,
                    RetailBudgetCents = Math.Max(0, x.budgetCents), RetailPreferenceAssigned = x.preferenceAssigned,
                    StreetQuoteCents = x.streetQuoteCents, StreetCompanion = x.streetCompanion, ReferralProductId = x.referralProductId, ReferralReserved = x.referralReserved,
                    RepairVisit = x.repairVisit, FriendReturn = x.friendReturn && !string.IsNullOrEmpty(x.referredBy),
                    ReferredBy = x.referredBy, ReferrerName = x.referrerName, StoryReferral = x.storyReferral, Neighborhood = x.neighborhood };
                _active.Add(c); byId[c.Id] = c;
            }
            foreach (int id in data.queue ?? Array.Empty<int>())
                if (byId.TryGetValue(id, out var c) && c.State == CustomerState.WaitingCheckout && !_queue.Contains(c)) _queue.Add(c);
            foreach (var c in _active.Where(c => c.State == CustomerState.WaitingCheckout && !_queue.Contains(c))) _queue.Add(c);
            _nextCustomerId = Math.Max(Math.Max(1, data.nextCustomerId), byId.Count == 0 ? 1 : byId.Keys.Max() + 1);
            if (data.nextCustomerBuildOrderDay > 0) _nextCustomerBuildOrderDay = data.nextCustomerBuildOrderDay;
            TodayCustomers = Math.Max(0, data.todayCustomers); TodayLost = Math.Max(0, data.todayLost); TodaySales = Money.FromCents(Math.Max(0, data.todaySalesCents));
            _arrivalCredit = data.arrivalCredit >= -.35 && data.arrivalCredit <= 1.35 ? data.arrivalCredit : 0;
            _arrivalThreshold = data.arrivalThreshold >= .65 && data.arrivalThreshold <= 1.35 ? data.arrivalThreshold : 1;
            RestoreWeeklyReport(data);
            var d = data.day;
            _day = d == null ? new DayReport() : new DayReport { Date = new GameDate(Math.Max(0, d.day)), Customers = d.customers,
                Paid = d.paid, Orders = d.orders, LostTooExpensive = d.expensive, LostImpatient = d.impatient, LostNoStock = d.stock,
                LostNoCash = d.cash, LostClosed = d.closed, Revenue = Money.FromCents(d.revenue) };
        }
    }
}
