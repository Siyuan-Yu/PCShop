using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Shop
{
    [Serializable]
    public sealed class WeeklyProductDay
    {
        public string productId;
        public int remaining, received, sold, stockouts, priceLosses, displayMisses;
        internal WeeklyProductDay Copy() => (WeeklyProductDay)MemberwiseClone();
    }

    [Serializable]
    public sealed class WeeklyShopDay
    {
        public int day, visits, sales, orders, stockouts, expensive, impatient, closed, closedInHours, noCash, other;
        public int noTable, reservations;
        public long revenue;
        public bool opened;
        public WeeklyProductDay[] products;
    }

    [Serializable]
    public sealed class WeeklyShopSetting
    {
        public string productId, buyerId;
        public int alert, fridayTarget;
        public bool belowAlert;
        internal WeeklyShopSetting Copy() => (WeeklyShopSetting)MemberwiseClone();
    }

    [Serializable]
    public sealed class WeeklyShopAction
    {
        public string id, selectedProductId;
        public int kind, firstDay, lastDay, value;
    }

    public sealed partial class ShopSimulation
    {
        private const int WeeklyHistoryDays = 90;
        private readonly List<WeeklyShopDay> _weeklyDays = new List<WeeklyShopDay>();
        private readonly Dictionary<string, WeeklyProductDay> _weeklyProducts = new Dictionary<string, WeeklyProductDay>();
        private readonly Dictionary<string, WeeklyShopSetting> _weeklySettings = new Dictionary<string, WeeklyShopSetting>();
        private readonly List<WeeklyShopAction> _weeklyActions = new List<WeeklyShopAction>();
        private bool _weeklyOpened, _weeklyReliable = true;
        private int _weeklyClosedInHours;
        private readonly Dictionary<int, WeeklyShopDay> _weeklyRestaurant = new Dictionary<int, WeeklyShopDay>();

        internal Func<bool> WeeklyTrackingEnabled;
        public IReadOnlyList<WeeklyShopDay> WeeklyDays => _weeklyDays;
        internal IEnumerable<string> RecentSellers() => _weeklyProducts.Values
            .Concat(_weeklyDays.Where(day => day.day >= _clock.Today.TotalDays - 6)
                .SelectMany(day => day.products ?? Array.Empty<WeeklyProductDay>()))
            .Where(row => row != null && row.sold > 0 && !string.IsNullOrEmpty(row.productId))
            .GroupBy(row => row.productId)
            .OrderByDescending(group => group.Sum(row => row.sold)).ThenBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => group.Key);
        public IReadOnlyCollection<WeeklyShopSetting> WeeklySettings => _weeklySettings.Values;
        public WeeklyShopSetting WeeklySetting(string productId) =>
            productId != null && _weeklySettings.TryGetValue(productId, out var setting) ? setting : null;

        private WeeklyShopSetting EnsureWeeklySetting(string id)
        {
            if (!_weeklySettings.TryGetValue(id, out var setting))
                _weeklySettings[id] = setting = new WeeklyShopSetting { productId = id };
            return setting;
        }

        public void SetWeeklyStockAlert(string id, int quantity)
        {
            var setting = EnsureWeeklySetting(id);
            setting.alert = Math.Clamp(quantity, 1, 30);
            setting.belowAlert = false;
            CheckWeeklyStockAlerts(id);
        }

        internal void SetWeeklyFridayTarget(string id, string buyerId, int target)
        {
            var setting = EnsureWeeklySetting(id);
            setting.fridayTarget = target;
            setting.buyerId = buyerId;
        }

        public void SaveWeeklyAction(WeeklyShopAction action)
        {
            _weeklyActions.RemoveAll(row => row.firstDay == action.firstDay && row.id == action.id && row.kind == action.kind);
            _weeklyActions.Add(action);
        }

        public WeeklyShopAction WeeklyAction(int firstDay, int kind, string id) =>
            _weeklyActions.Find(row => row.firstDay == firstDay && row.kind == kind && row.id == id);

        private WeeklyProductDay WeeklyProduct(string id)
        {
            if (!_weeklyProducts.TryGetValue(id, out var row))
                _weeklyProducts[id] = row = new WeeklyProductDay { productId = id };
            return row;
        }

        internal void RecordWeeklyReceipt(string id, int count)
        {
            if (id == null || count <= 0) return;
            WeeklyProduct(id).received += count;
            CheckWeeklyStockAlerts(id);
        }

        private void RecordWeeklySale(ShopCustomer customer)
        {
            RecordWeeklyProductSale(customer.GoodsId ?? customer.Item?.Id);
        }

        internal void RecordWeeklyProductSale(string id)
        {
            if (id == null) return;
            WeeklyProduct(id).sold++;
            CheckWeeklyStockAlerts(id);
        }

        private void RecordWeeklyLoss(ShopCustomer customer, LeaveReason reason, string productId)
        {
            if (reason == LeaveReason.ShopClosed && InHours(_clock.Now)) _weeklyClosedInHours++;
            string id = productId ?? customer.ReferralProductId;
            if (reason == LeaveReason.NoStock)
            {
                if (id == null) return;
                // 有货但未陈列，或根本没有这类货架，增加采购量都无济于事。
                if (PartCatalog.Exists(id) && (ShelfCapacityOf(ShelfKinds.ForCategory(PartCatalog.Get(id).Category)) <= 0
                    || WeeklyStockCount(id) > 0))
                    WeeklyProduct(id).displayMisses++;
                else WeeklyProduct(id).stockouts++;
            }
            else if ((reason == LeaveReason.TooExpensive || reason == LeaveReason.OverBudget) && id != null)
            {
                WeeklyProduct(id).priceLosses++;
            }
        }

        public int WeeklyStockCount(string id) => PartCatalog.Exists(id) ? Stock.CountAll(PartCatalog.Get(id)) : Stock.GoodsCount(id);

        public event Action<string, int, int> WeeklyStockLow;

        private void CheckWeeklyStockAlerts(string only = null)
        {
            foreach (var setting in _weeklySettings.Values)
            {
                if (setting.alert <= 0 || only != null && setting.productId != only) continue;
                int count = WeeklyStockCount(setting.productId);
                bool below = count < setting.alert;
                if (below && !setting.belowAlert) WeeklyStockLow?.Invoke(setting.productId, count, setting.alert);
                setting.belowAlert = below;
            }
        }

        private WeeklyProductDay[] WeeklyInventory()
        {
            var ids = _weeklyProducts.Keys.Concat(Stock.GoodsLines().Select(line => line.Key))
                .Concat(Stock.Lines().Select(line => line.Part.Id)).Distinct();
            return ids.Select(id =>
            {
                var row = _weeklyProducts.TryGetValue(id, out var activity) ? activity.Copy() : new WeeklyProductDay { productId = id };
                row.remaining = WeeklyStockCount(id);
                return row;
            }).ToArray();
        }

        internal void RecordWeeklyRestaurant(GameDate date, bool opened = false, bool arrived = false, bool paid = false,
            LeaveReason reason = LeaveReason.None)
        {
            if (!_weeklyRestaurant.TryGetValue(date.TotalDays, out var day))
                _weeklyRestaurant[date.TotalDays] = day = new WeeklyShopDay { day = date.TotalDays };
            day.opened |= opened;
            if (arrived) day.visits++;
            if (paid) day.sales++;
            switch (reason)
            {
                case LeaveReason.None: break;
                case LeaveReason.TooExpensive: day.expensive++; break;
                case LeaveReason.Impatient: day.impatient++; break;
                case LeaveReason.ShopClosed: day.closed++; break;
                default: day.other++; break;
            }
        }

        private void CloseWeeklyDay(GameDate previous)
        {
            _weeklyRestaurant.TryGetValue(previous.TotalDays, out var dining);
            // 餐馆的日结已经合并堂食和预订，不能再叠加一遍临时流水。
            bool combined = RetailKind == "restaurant" && IncludeDiningDay != null;
            if (_weeklyReliable && WeeklyTrackingEnabled?.Invoke() != false)
            {
                _weeklyDays.Add(new WeeklyShopDay
                {
                    day = previous.TotalDays, orders = _day.Orders, revenue = _day.Revenue.Cents,
                    opened = _weeklyOpened || TodaySales.IsPositive || _day.Paid > 0 || dining?.opened == true,
                    visits = combined ? _day.Customers : TodayCustomers + (dining?.visits ?? 0),
                    sales = _day.Paid + (combined ? 0 : dining?.sales ?? 0), stockouts = _day.LostNoStock,
                    expensive = _day.LostTooExpensive + (combined ? 0 : dining?.expensive ?? 0),
                    impatient = _day.LostImpatient + (combined ? 0 : dining?.impatient ?? 0),
                    closed = _day.LostClosed + (combined ? 0 : dining?.closed ?? 0), closedInHours = _weeklyClosedInHours, noCash = _day.LostNoCash,
                    noTable = combined ? _day.LostNoTable : 0, reservations = _day.Reservations,
                    other = combined ? 0 : Math.Max(0, TodayLost - _day.Lost) + (dining?.other ?? 0), products = WeeklyInventory()
                });
            }
            _weeklyDays.RemoveAll(row => row.day <= previous.TotalDays - WeeklyHistoryDays);
            _weeklyActions.RemoveAll(row => row.lastDay <= previous.TotalDays - WeeklyHistoryDays);
            CheckWeeklyStockAlerts();
            _weeklyProducts.Clear();
            _weeklyRestaurant.Remove(previous.TotalDays);
            _weeklyOpened = false;
            _weeklyClosedInHours = 0;
            _weeklyReliable = true;
        }

        private void RestoreWeeklyReport(CitySavedShopVisits saved)
        {
            _weeklyDays.Clear();
            _weeklyDays.AddRange((saved.weeklyDays ?? Array.Empty<WeeklyShopDay>()).Where(row => row != null
                && row.day < _clock.Today.TotalDays && row.day >= _clock.Today.TotalDays - WeeklyHistoryDays).OrderBy(row => row.day));
            _weeklyProducts.Clear();
            foreach (var row in saved.weeklyProducts ?? Array.Empty<WeeklyProductDay>())
                if (!string.IsNullOrEmpty(row?.productId)) _weeklyProducts[row.productId] = row.Copy();
            _weeklySettings.Clear();
            foreach (var row in saved.weeklySettings ?? Array.Empty<WeeklyShopSetting>())
                if (!string.IsNullOrEmpty(row?.productId)) _weeklySettings[row.productId] = row.Copy();
            _weeklyActions.Clear();
            _weeklyActions.AddRange((saved.weeklyActions ?? Array.Empty<WeeklyShopAction>()).Where(row => row != null));
            _weeklyRestaurant.Clear();
            foreach (var day in saved.weeklyRestaurant ?? Array.Empty<WeeklyShopDay>())
                if (day?.day == _clock.Today.TotalDays) _weeklyRestaurant[day.day] = day;
            _weeklyClosedInHours = saved.weeklyClosedInHours;
            _weeklyOpened = saved.weeklyOpened;
            _weeklyReliable = saved.weeklyVersion > 0 && saved.weeklyReliable;
        }
    }
}
