using System;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;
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
                ?? new PurchaseLine { Kind = WeeklyPurchaseKind(id), PartId = id }) != null);

        public bool SaveWeeklyFridayTarget(OwnedShop shop, string id, int target, bool startEarly)
        {
            if (ShopAuthorityBlocker(shop) is string authority) return Fail(authority);
            if (target < 20 || target > 120 || target % 5 != 0) return false;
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

        private void ApplyWeeklyFridayTargets(EmployeeAssignment worker, EmployeePurchasePlan source,
            EmployeePurchasePlan effective, bool planningOnly)
        {
            if (planningOnly || !source.Daily || Clock.Today.Weekday != GameWeekday.Friday) return;
            var lines = effective.Items.ToList();
            foreach (var setting in worker.Shop.Sim.WeeklySettings.Where(setting => setting.fridayTarget > 0 && setting.buyerId == worker.Person.Id))
            {
                var kind = WeeklyPurchaseKind(setting.productId);
                var coverage = ProcurementCoverageFor(worker.Shop.Place.Id, kind, setting.productId, worker.Person.Id);
                int need = Math.Max(0, setting.fridayTarget - coverage.Effective);
                var existing = lines.Where(item => item.PartId == setting.productId).ToArray();
                if (existing.Sum(item => item.Count) >= need) continue;
                var offer = EmployeePurchaseOffer(source.Items.FirstOrDefault(item => item.PartId == setting.productId)
                    ?? new PurchaseLine { Kind = kind, PartId = setting.productId });
                if (offer == null) continue;
                int count = Math.Min(need, Math.Min(100, EmployeeSupplyAvailable(worker.Person.Id, offer, Clock.Today.TotalDays)));
                if (count <= existing.Sum(item => item.Count)) continue;
                foreach (var line in existing) lines.Remove(line);
                lines.Add(offer.Line(count));
            }
            effective.Items = lines.ToArray();
        }
    }
}
