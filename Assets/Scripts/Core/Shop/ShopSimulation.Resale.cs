using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Shop
{
    public sealed partial class ShopSimulation
    {
        public Func<IEnumerable<ResaleOffer>> ResaleOffers;

        public double ResalePurchaseIntentAtPrice(long referencePrice, long price) =>
            ResalePurchaseIntentAtPrice(referencePrice, Money.FromYuan(price));

        private double ResalePurchaseIntentAtPrice(long referencePrice, Money price)
        {
            double ratio = price.Cents / 100.0 / Math.Max(1, referencePrice);
            return AssistedPurchaseIntent(Math.Clamp(1.15 - ratio * .65, .01, .90));
        }

        private void FillResaleShelves(IReadOnlyList<ShelfFill> shelves)
        {
            var remaining = (ResaleOffers?.Invoke()??Enumerable.Empty<ResaleOffer>()).OrderBy(o=>o.Id).ToList();
            foreach (var fill in shelves)
            {
                for (int i=0; i<remaining.Count && fill.Resale.Count<fill.CapacityItems; i++)
                {
                    var offer = remaining[i];
                    if (fill.UsedKg+offer.Kg>fill.CapacityKg+1e-9) continue;
                    fill.Resale.Add(offer);
                    fill.UsedKg += offer.Kg;
                    remaining.RemoveAt(i--);
                }
                fill.WeightBlocked = fill.Resale.Count>0 && remaining.Any(o=>fill.UsedKg+o.Kg>fill.CapacityKg+1e-9);
            }
        }
        private void DecideResale(ShopCustomer c,GameTimestamp now)
        {
            var kind = ShelfKinds.Get("secondhand");
            var offers = ShelfFillOf(kind).Resale;
            if(offers.Count==0){Leave(c,LeaveReason.NoStock);return;}
            // Sales staff introduce higher-ticket and longer-listed stock first.
            // Existing intent bonuses still share their original 25-point cap.
            double Weight(ResaleOffer candidate) => 1 + SalesPurchaseIntentBonus *
                ((candidate.Price >= 1000 ? 4 : 0) + 2 * Math.Min(2, Math.Max(0, now.TotalMinutes - candidate.ListedAt) / 1440.0));
            var offer=offers[Random.Next(0,offers.Count)];
            if (SalesPurchaseIntentBonus > 0)
            {
                double pick = Random.Next(0, 1000000) / 1000000.0 * offers.Sum(Weight);
                foreach (var candidate in offers) { pick -= Weight(candidate); if (pick < 0) { offer = candidate; break; } }
            }
            var source = PickShelfSource(kind, fill => fill.Resale.Any(item => item.Id == offer.Id) ? 1 : 0);
            Money price = Money.FromYuan(offer.Price);
            if (source.FromDisplay) price = DisplaySalePrice(price);
            if(!Random.Chance(ResalePurchaseIntentAtPrice(offer.ReferencePrice, price)))
            {Leave(c,LeaveReason.TooExpensive);return;}
            if(!CanPay(c)){Leave(c,LeaveReason.NoCash);return;}
            c.ResaleId=offer.Id;c.ResaleName=offer.Name;c.Spend=price;
            c.FromDisplay = source.FromDisplay;
            c.PickupShelfIndex = source.ShelfIndex;
            c.State=CustomerState.WaitingCheckout;c.WaitingSince=now;
            c.CheckoutStartedSeconds=CheckoutClock?.Invoke()??double.NaN;
            _queue.Add(c);CustomerReadyToPay?.Invoke(c);
        }
    }
}
