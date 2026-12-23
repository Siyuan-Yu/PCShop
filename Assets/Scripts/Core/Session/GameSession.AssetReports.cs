using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Session
{
    [Serializable]
    public sealed class VentureFinanceDay
    {
        public int Day;
        public long SalesCents, VariableCents, WageCents, RentCents, PartnerCents;
        public VentureFinanceDay Copy() => (VentureFinanceDay)MemberwiseClone();
    }

    public sealed class AssetStoreReport
    {
        public string Id, Name, StreetId, Kind, State;
        public bool Managed;
        public bool IncompleteHistory;
        public int FirstDay;
        public long[] IncomeDays, ExpenseDays;
        public readonly Dictionary<string, long> IncomeSources = new Dictionary<string, long>();
        public readonly Dictionary<string, long> ExpenseSources = new Dictionary<string, long>();
        public long IncomeCents => IncomeDays.Sum();
        public long ExpenseCents => ExpenseDays.Sum();
        public long ProcurementCents => ExpenseFor("商品进货付款") + ExpenseFor("商品与食材成本");
        public long WageCents => ExpenseFor("员工工资");
        public long RentCents => ExpenseFor("店铺租金");
        private long ExpenseFor(string source) => ExpenseSources.TryGetValue(source, out var cents) ? cents : 0;
        public void Add(int day, string source, long cents)
        {
            int index = day - FirstDay;
            if (index < 0 || index >= IncomeDays.Length || cents == 0) return;
            var sources = cents > 0 ? IncomeSources : ExpenseSources;
            sources.TryGetValue(source, out long previous);
            sources[source] = previous + Math.Abs(cents);
            if (cents > 0) IncomeDays[index] += cents; else ExpenseDays[index] -= cents;
        }
    }

    public sealed partial class GameSession
    {
        private readonly List<ManagedVenture> _closedVentureReports = new List<ManagedVenture>();

        private void RecordVentureFinance(ManagedVenture venture, int day, long sales, long variable, long wages, long rent, long partner = 0)
        {
            var row = new VentureFinanceDay { Day = day, SalesCents = sales, VariableCents = variable, WageCents = wages, RentCents = rent, PartnerCents = partner };
            var days = venture.FinanceDays ?? Array.Empty<VentureFinanceDay>();
            int index = Array.FindIndex(days, d => d.Day == day);
            if (index >= 0) days[index] = row;
            else
            {
                Array.Resize(ref days, days.Length + 1);
                days[days.Length - 1] = row;
            }
            venture.FinanceDays = days;
        }

        public AssetStoreReport[] AssetStoreReports(int days = 7)
        {
            days = Math.Max(1, Math.Min(30, days));
            return AssetStoreReports(new GameDate(Math.Max(0, Clock.Today.TotalDays - days + 1)), Clock.Today, false);
        }

        public AssetStoreReport[] AssetStoreReports(GameDate from, GameDate to, bool includeFormerStores = true)
        {
            int first = from.TotalDays, count = to.TotalDays - first + 1;
            var reports = new Dictionary<string, AssetStoreReport>();
            AssetStoreReport Create(string id, string name, string street, string kind, string state, bool managed) =>
                new AssetStoreReport { Id = id, Name = name, StreetId = street, Kind = kind, State = state, Managed = managed,
                    FirstDay = first, IncomeDays = new long[count], ExpenseDays = new long[count] };
            foreach (var shop in MyShops.Where(s => s.Rented))
                reports[shop.Place.Id] = Create(shop.Place.Id, ShopTitle(shop), shop.Place.StreetId,
                    RetailShopTypes.Name(shop.RetailKind), (shop.Sim.IsOpen ? "营业中" : "休息 / 暂停") + (shop.OwnsProperty ? " · 自有" : " · 租赁"), false);
            void AddVenture(ManagedVenture v, bool active)
            {
                int expectedFrom = Math.Max(first, v.OpenDay + 1);
                int expectedTo = Math.Min(to.TotalDays, v.LastSettledDay);
                if (active && includeFormerStores && v.OpenDay > to.TotalDays) return;
                if (!active && (v.OpenDay > to.TotalDays || v.LastSettledDay < first)) return;
                if (!reports.TryGetValue(v.PlaceId, out var report))
                {
                    string kind = Ventures.Get(v.Kind).Name;
                    report = Create(v.PlaceId, kind + " · " + VentureLocationName(v), VentureLocation(v).StreetId, kind,
                        active ? (v.Paused ? "暂停营业" : "营业中") + " · 店长托管" : "已停止经营 · 店长托管", true);
                    reports[v.PlaceId] = report;
                }
                var financeDays = (v.FinanceDays ?? Array.Empty<VentureFinanceDay>())
                    .Where(d => d.Day >= first && d.Day <= to.TotalDays).ToArray();
                if (expectedTo >= expectedFrom && financeDays.Count(d => d.Day >= expectedFrom && d.Day <= expectedTo) < expectedTo - expectedFrom + 1)
                    report.IncompleteHistory = true;
                foreach (var day in financeDays)
                {
                    report.Add(day.Day, "门店营业收入", day.SalesCents);
                    report.Add(day.Day, "商品与食材成本", -day.VariableCents);
                    report.Add(day.Day, "员工工资", -day.WageCents);
                    report.Add(day.Day, "店铺租金", -day.RentCents);
                    if (day.PartnerCents > 0) report.Add(day.Day, "合伙分成", -day.PartnerCents);
                }
            }
            foreach (var v in _ventures) AddVenture(v, true);
            if (includeFormerStores)
                for (int i = _closedVentureReports.Count - 1; i >= 0; i--) AddVenture(_closedVentureReports[i], false);

            foreach (var entry in Ledger.Entries)
            {
                if (entry.Date < from || entry.Date > to) continue;
                string id = entry.ShopId;
                if (id == null && entry.Category == "物业维护" && entry.Attribution?.PropertyId is string propertyId
                    && reports.ContainsKey(propertyId)) id = propertyId;
                if (id == null) continue;
                bool ownedMaintenance = entry.Category == "物业维护" && id == entry.Attribution?.PropertyId;
                if (entry.BusinessKind != LedgerBusinessKind.Operating && !ownedMaintenance) continue;
                if (!reports.TryGetValue(id, out var report))
                {
                    if (!includeFormerStores || !City.HasPlace(id)) continue;
                    var place = City.GetPlace(id);
                    var former = _shops.FirstOrDefault(s => s.Place.Id == id);
                    reports[id] = report = Create(id, former == null ? place.Name : ShopTitle(former), place.StreetId,
                        former == null ? "" : RetailShopTypes.Name(former.RetailKind), "已停止经营", false);
                }
                // A headquarters top-up is already included in the managed store's full daily costs.
                if (report.Managed && (entry.Category == "企业固定费" || entry.Category == "车行固定费")) continue;
                report.Add(entry.Date.TotalDays, AssetIncomeSource(entry.Category), entry.Amount.Cents);
            }
            return reports.Values.OrderBy(r => City.StreetName(r.StreetId), StringComparer.Ordinal).ThenBy(r => r.Kind, StringComparer.Ordinal)
                .ThenBy(r => r.Name, StringComparer.Ordinal).ToArray();
        }

        private static string AssetIncomeSource(string category)
        {
            switch (category)
            {
                case "零售": return "商品销售";
                case "装机": return "装机交付款";
                case "进货": case "偿还货款": return "商品进货付款";
                case "工资": return "员工工资";
                case "房租": return "店铺租金";
                case "运费": return "采购与配送运费";
                default: return category;
            }
        }
    }
}
