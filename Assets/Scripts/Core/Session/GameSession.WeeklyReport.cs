using System;
using System.Linq;
using System.Collections.Generic;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Common;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        public static string WeeklyProductName(string id) => PartCatalog.Exists(id) ? PartCatalog.Get(id).Name : Gifts.Get(id)?.Name ?? id;

        private static PurchaseGoodsKind WeeklyPurchaseKind(string id) => PartCatalog.Exists(id) ? PurchaseGoodsKind.Part : PurchaseGoodsKind.Gift;

        public Employee WeeklyFridayBuyer(OwnedShop shop, string id) => ShopStaff(shop, EmployeeRole.Buyer)
            .Where(buyer => buyer.PurchasePlan?.Daily == true && buyer.PurchasePlan.MatchesWeekday((int)GameWeekday.Friday))
            .OrderByDescending(buyer => buyer.Id == shop.Sim.WeeklySetting(id)?.buyerId)
            .ThenByDescending(buyer => buyer.PurchasePlan.Items.Any(item => item.PartId == id))
            .FirstOrDefault(buyer => EmployeePurchaseOffer(buyer.PurchasePlan.Items.FirstOrDefault(item => item.PartId == id)
                ?? new PurchaseLine { Kind = WeeklyPurchaseKind(id), PartId = id }, buyer.PurchasePlan.SourceId) != null);

        public bool SaveWeeklyFridayTarget(OwnedShop shop, string id, int target, bool startEarly)
        {
            if (ShopAuthorityBlocker(shop) is string authority) return Fail(authority);
            if (string.IsNullOrEmpty(id) || target < 0 || target > 100) return false;
            if (target == 0)
            {
                shop.Sim.SetWeeklyFridayTarget(id, null, 0);
                return true;
            }
            var buyer = WeeklyFridayBuyer(shop, id);
            if (buyer == null) return false;
            if (startEarly)
            {
                bool pending = buyer.Schedule?.PendingAt >= 0;
                int start = pending ? buyer.Schedule.PendingStart : buyer.ShiftStart;
                int end = pending ? buyer.Schedule.PendingEnd : buyer.ShiftEnd;
                int early = (start + 1440 - 60) % 1440;
                if (early == end || !SetEmployeeShift(buyer.Id, early, end)) return false;
            }
            shop.Sim.SetWeeklyFridayTarget(id, buyer.Id, target);
            return true;
        }

        // 按已有实际销量估算周五至周日用量。临时增加本次采购量，不改玩家的常规库存线。
        private int WeekendStockTarget(OwnedShop shop, string id, int target, double sellingDays = 3)
        {
            var days = shop.Sim.WeeklyDays.Where(d => d.opened && d.day >= Clock.Today.TotalDays - 5 && d.day < Clock.Today.TotalDays).ToArray();
            if (days.Length == 0) return target;
            int sold = days.Sum(d => d.products?.FirstOrDefault(p => p.productId == id)?.sold ?? 0);
            return Math.Min(target * 3, Math.Max(target, (int)Math.Ceiling(sold * sellingDays / days.Length)));
        }

        public string FridayBudgetHint(OwnedShop shop, string id, int target)
        {
            var buyer = WeeklyFridayBuyer(shop, id);
            var kind = WeeklyPurchaseKind(id);
            int covered = ProcurementCoverageFor(shop.Place.Id, kind, id, buyer?.Id).Effective;
            int gap = Math.Max(0, target - covered);
            var offer = EmployeePurchaseOffer(buyer?.PurchasePlan.Items.FirstOrDefault(i => i.PartId == id)
                ?? new PurchaseLine { PartId = id, Kind = kind }, buyer?.PurchasePlan.SourceId);
            if (gap == 0) return $"现有及在途 {covered} 件，已够用。";
            if (offer == null || !offer.Price.IsPositive) return $"现有及在途 {covered} 件，暂无进价。";
            var company = CompanyOfShop(shop);
            var spare = ShopAvailableCash(shop) - (company == null ? GetCityCashReserve(3).Total : Money.Zero);
            long affordable = Math.Max(0, Math.Min(gap, spare.Cents / offer.Price.Cents));
            string budget = company == null ? "留三天账单后" : "公司余额";
            return $"现有及在途 {covered} 件，补齐约需 {offer.Price * gap}。{budget}可补 {affordable} 件，未计运费。";
        }

        public string WeekendStockHint(OwnedShop shop)
        {
            if (shop == null || Clock.Today.Weekday != GameWeekday.Friday && Clock.Today.Weekday != GameWeekday.Thursday) return null;
            foreach (var policy in _cityProcurementPolicies.Values.Where(p => p.ShopId == shop.Place.Id && p.Target > 0 && p.Primary == ProcurementMethod.Employee))
            {
                if (shop.Sim.WeeklySetting(policy.ProductId)?.fridayTarget > 0 || policy.Kind == PurchaseGoodsKind.Gift && Gifts.Get(policy.ProductId)?.ShelfDays > 0) continue;
                int target = WeekendStockTarget(shop, policy.ProductId, policy.Target);
                if (target <= policy.Target) continue;
                var offer = EmployeePurchaseOffer(new PurchaseLine { Kind = policy.Kind, PartId = policy.ProductId });
                if (offer == null || !SupplierClosesOnWeekend(offer.Source)) continue;
                var available = ProcurementCoverageFor(shop.Place.Id, policy.Kind, policy.ProductId, policy.EmployeeId).Effective;
                if (available >= target) continue;
                bool delegated = CompanyOfShop(shop) == null
                    && ShopStaff(shop, EmployeeRole.Buyer).Any(b => (policy.EmployeeId == null || policy.EmployeeId == b.Id)
                        && b.PurchasePlan is { Daily: true, InventoryThreshold: true } plan && plan.MatchesWeekday((int)GameWeekday.Friday));
                string status = $"{offer.Name} 周末休市，现有及在途 {available} 件，备到周一预计需 {target} 件。";
                if (!delegated || !offer.Price.IsPositive) return status + "可在员工页调整进货安排。";
                long budget = Ledger.Balance.Cents - GetCityCashReserve(3).Total.Cents;
                long affordable = Math.Max(0, Math.Min(target - available, budget / offer.Price.Cents));
                return status + (affordable < target - available
                    ? $"预留三天账单后，按现价还能买 {affordable} 件。"
                    : "进货员会按余钱备货。");
            }
            return null;
        }

        public Money ExpansionSpare(ShopListing offer)
        {
            var reserve = GetCityCashReserve();
            // 签约款只覆盖首周，第七天的续租尚未进入现有门店的账单预测。
            return Ledger.Balance - LeaseCost(offer, true) - reserve.Total - offer.Rent;
        }

        public string ExpansionReserveHint(ShopListing offer)
        {
            var spare = ExpansionSpare(offer);
            return spare.IsNegative ? $"签约并预留七天账单、续租和备用金，还差 {spare.Abs()}"
                : $"签约并预留七天账单、续租和备用金，余 {spare}";
        }

        // 上午现金不足或提前售罄时，用下午回笼的货款再补一次。只在跨过 15:00 的那一刻尝试。
        private void CheckFridayAfternoonStock()
        {
            if (Clock.Today.Weekday != GameWeekday.Friday || IsGameOver) return;
            foreach (var row in Employees.Where(e => e.Role == EmployeeRole.Buyer).ToArray())
            {
                var source = row.Person.PurchasePlan;
                if (CompanyOfShop(row.Shop) != null || source == null || !source.InventoryThreshold || !source.Daily || source.LastDay != Clock.Today.TotalDays
                    || !source.ScheduledOn(Clock.Today.TotalDays) || !row.Person.OnDuty(Clock.Now)
                    || !CityEmployeeAvailable(row.Person, row.Shop) || _employeeTrips.Any(t => t.EmployeeId == row.Person.Id)
                    || !SupplierPlanHasDay(source, Clock.Today.TotalDays, row)) continue;
                var topUp = source.Copy();
                topUp.Items = Array.Empty<PurchaseLine>();
                topUp.InventoryThreshold = false;
                // 周五还剩半天营业，随后才是两个休市日。
                AddWeekendStock(row, topUp, remainingDays: 2.5);
                if (topUp.Items.Length > 0)
                {
                    var quote = QuoteEmployeePurchaseExact(row.Person.Id, topUp, resolved: true);
                    if (quote.Error == null && Ledger.Balance - quote.Total >= GetCityCashReserve(3).Total
                        && DispatchEmployeePurchase(row, quote)) continue;
                }
                if (WeekendStockHint(row.Shop) is string hint)
                    Say(ShopTitle(row.Shop) + " · 午后未加单。" + hint);
            }
        }

        // 周五加购独立于街头揽客。先保留原采购单，再按手动目标、销量估算的顺序分配余钱。
        private void AddWeekendStock(EmployeeAssignment row, EmployeePurchasePlan plan, double remainingDays = 3,
            bool automatic = true, IReadOnlyList<PurchaseOffer> catalog = null)
        {
            if (!plan.Daily || Clock.Today.Weekday != GameWeekday.Friday) return;
            var shop = row.Shop;
            var company = CompanyOfShop(shop);
            var limit = ShopAvailableCash(shop) - (company == null ? GetCityCashReserve(3).Total : Money.Zero);
            if (!limit.IsPositive) return;
            var lines = plan.Copy().Items.ToList();
            var additions = new List<(PurchaseLine line, int original, int minimum)>();
            long spare = limit.Cents;
            foreach (var line in lines)
            {
                var price = EmployeePurchaseOffer(line, plan.SourceId, catalog);
                if (price == null) return;
                spare -= price.Price.Cents * line.Count;
            }
            if (spare <= 0) return;

            void Add(string id, PurchaseGoodsKind kind, int target, bool manual)
            {
                int covered = ProcurementCoverageFor(shop.Place.Id, kind, id, row.Person.Id).Effective;
                var matches = lines.Where(l => l.PartId == id && l.Kind == kind).ToArray();
                int ordered = matches.Sum(l => l.Count);
                if (target <= covered + ordered || matches.Length > 1) return;
                var current = matches.FirstOrDefault();
                var preference = row.Person.PurchasePlan?.Items?.FirstOrDefault(l => l.PartId == id && l.Kind == kind);
                var offer = EmployeePurchaseOffer(current ?? preference ?? new PurchaseLine { Kind = kind, PartId = id }, plan.SourceId, catalog);
                if (offer == null || !offer.Price.IsPositive || !manual && !SupplierClosesOnWeekend(offer.Source)) return;
                int available = Math.Min(100, EmployeeSupplyAvailable(row.Person.Id, offer, Clock.Today.TotalDays));
                int extra = (int)Math.Min(Math.Min(target - covered, available) - ordered, spare / offer.Price.Cents);
                if (extra <= 0 || ordered + extra < PurchaseMinimum(offer)) return;
                if (current == null) lines.Add(current = offer.Line(extra));
                else current.Count += extra;
                additions.Add((current, ordered, Math.Max(1, PurchaseMinimum(offer))));
                spare -= extra * offer.Price.Cents;
            }

            foreach (var setting in shop.Sim.WeeklySettings.Where(x => x.fridayTarget > 0))
                if (WeeklyFridayBuyer(shop, setting.productId)?.Id == row.Person.Id)
                    Add(setting.productId, WeeklyPurchaseKind(setting.productId), setting.fridayTarget, true);

            if (automatic && company == null)
                foreach (var policy in _cityProcurementPolicies.Values.Where(p => p.ShopId == shop.Place.Id && AppliesToEmployeePurchase(p, row.Person.Id)))
                {
                    if (shop.Sim.WeeklySetting(policy.ProductId)?.fridayTarget > 0) continue;
                    if (policy.Kind == PurchaseGoodsKind.Gift && Gifts.Get(policy.ProductId)?.ShelfDays > 0) continue;
                    int target = WeekendStockTarget(shop, policy.ProductId, policy.Target, remainingDays);
                    if (target > policy.Target) Add(policy.ProductId, policy.Kind, target, false);
                }
            if (additions.Count == 0) return;
            // 实价含运费、载重、仓储和返程。装不下整批就从优先级最低的加购项开始减量。
            var candidate = plan.Copy();
            bool Fits()
            {
                candidate.Items = lines.ToArray();
                var quote = QuoteEmployeePurchaseExact(row.Person.Id, candidate, catalog: catalog, resolved: true);
                return quote.Error == null && quote.Total <= limit;
            }
            if (Fits()) { plan.Items = candidate.Items; return; }
            for (int i = additions.Count - 1; i >= 0; i--)
            {
                var (line, original, minimum) = additions[i];
                int lo = Math.Max(original + 1, minimum), hi = line.Count - 1, best = original;
                while (lo <= hi)
                {
                    line.Count = (lo + hi) / 2;
                    if (Fits()) { best = line.Count; lo = best + 1; }
                    else hi = line.Count - 1;
                }
                line.Count = best;
                if (best == 0) lines.Remove(line);
                if (best > original || i > 0 && Fits()) { plan.Items = lines.ToArray(); return; }
            }
        }
    }
}
