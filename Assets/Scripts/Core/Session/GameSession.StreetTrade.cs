using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.Trade;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    [Serializable]
    public sealed class StreetPitch
    {
        public string Account, PartId;
        public bool Delegate, AutoIssued;
        public LeaveReason LastLoss;
        public int Day = -1, Invited, Sent, Paid, Missed;
        public long PriceCents, RevenueCents, NextMinute;
        public long ExpiresAt, UnitCostCents, CostCents, CrossRevenueCents;
        public int Visitors, Companions, CrossSales, OutOfStock, Impatient, PriceLost, Interval;
        public bool Finished(long now) => (Sent >= Invited || (ExpiresAt > 0 && now >= ExpiresAt)) &&
            Paid + Missed >= Sent + Companions;
        public StreetPitch Copy() => (StreetPitch)MemberwiseClone();
    }

    [Serializable]
    public sealed class ClearanceBatch
    {
        public string PartId;
        public int Day, Sample = -1, BadMask, FriendSamplePlusOne;
        public string InspectionFriend, ReservedBy;
        public long CostCents;
        public bool Sold;
        public int Good => Enumerable.Range(0, 4).Count(i => Working(i));
        public bool Working(int box) => (BadMask & (1 << box)) == 0;
        public Money Cost => Money.FromCents(CostCents);
        public ClearanceBatch Copy() => (ClearanceBatch)MemberwiseClone();
    }

    [Serializable]
    public sealed class StreetPurchasePrice
    {
        public string PartId;
        public long UnitCents, AtMinute;
    }

    public sealed partial class SaveData
    {
        public StreetPitch[] streetPitches;
        public ClearanceBatch streetBatch;
        public StreetPurchasePrice[] streetStallPrices;
    }

    public sealed partial class GameSession
    {
        private readonly List<StreetPitch> _pitches = new List<StreetPitch>();
        private ClearanceBatch _batch;
        // The player's own last counter price is a comparison for that model, not a cost lot.
        // A price record is replaced, never mutated, so snapshots retain their original quote.
        private readonly Dictionary<string, StreetPurchasePrice> _stallPrices = new Dictionary<string, StreetPurchasePrice>();
        private void SaveStreetTrade(SaveData d)
        {
            d.streetPitches = _pitches.Where(p => _shops.Any(s => s.Rented && s.SalesAccountId == p.Account))
                .Select(p => p.Copy()).ToArray();
            d.streetBatch = _batch?.Copy();
            d.streetStallPrices = _stallPrices.Values.ToArray();
        }

        private void RestoreStreetTrade(SaveData d)
        {
            _pitches.Clear();
            _stallPrices.Clear();
            foreach (var buy in d.streetStallPrices ?? Array.Empty<StreetPurchasePrice>())
                if (buy != null && PartCatalog.Exists(buy.PartId) && buy.UnitCents > 0) _stallPrices[buy.PartId] = buy;
            if (d.streetPitches != null)
                _pitches.AddRange(d.streetPitches.Where(p => p != null && !string.IsNullOrEmpty(p.Account) &&
                    (p.Invited == 0 || PartCatalog.Exists(p.PartId))).Select(p => p.Copy()));
            // Unity can deserialize a missing nested serializable object as an empty instance.
            _batch = d.streetBatch is { CostCents: > 0 } lot && PartCatalog.Exists(lot.PartId) ? lot.Copy() : null;
        }

        public bool CanTradeOnStreet(OwnedShop shop) => !IsGameOver && shop?.Rented == true &&
            shop.RetailKind == "computer" && ShopAt(shop.Place.Id) == shop && PlayerManagesShop(shop) &&
            QuestCompleted("sale");
        public OwnedShop StreetShop => CanTradeOnStreet(CurrentShop) ? CurrentShop : MyShops.FirstOrDefault(CanTradeOnStreet);
        public StreetPitch PitchFor(OwnedShop shop) =>
            shop == null ? null : _pitches.Find(p => p.Account == shop.SalesAccountId);
        private StreetPitch EnsurePitch(OwnedShop shop)
        {
            var p = PitchFor(shop);
            if (p != null) return p;
            p = new StreetPitch { Account = shop.SalesAccountId };
            _pitches.Add(p);
            return p;
        }

        public void DelegateStreetTrade(OwnedShop shop, bool enable)
        {
            if (CanTradeOnStreet(shop)) EnsurePitch(shop).Delegate = enable;
        }

        private bool StreetAgentOnDuty(OwnedShop shop, EmployeeRole role) =>
            PitchFor(shop)?.Delegate == true && CanTradeOnStreet(shop) &&
            ShopStaff(shop, role).Any(e => CityEmployeeAvailable(e, shop));

        public bool StreetPitchOpen(Place place) => place != null &&
            (place.Business == PhoneBusiness || place.Id == ListedComputerPlaceId) && IsPlaceOpen(place);

        // Displayed merchandise only. A visitor still has to find the item and pay in the shop.
        public IEnumerable<PartDef> StreetSamples(OwnedShop shop) =>
            PartCatalog.Categories.SelectMany(cat => shop.Sim.ShelfFillOf(cat).Parts)
                .Where(line => line.Count > 0).Select(line => line.Part).Distinct();
        public Money StreetReference(PartDef part) =>
            StreetHasRival(part) ? ListedComputerPrice(part) : Market.PriceOf(part).Scale(1.2);
        public bool StreetHasRival(PartDef part) =>
            OutletAt(ListedComputerPlaceId) is { Closed: false } && ListedComputerStock(part) > 0;

        // A shopper may pay extra for a local shop or insist on beating the other price.
        public long[] StreetLimits(PartDef part)
        {
            var reference = StreetReference(part);
            int offset = (Clock.Today.TotalDays * 7 + (int)part.Category * 3 + part.Tier) % 9 - 4;
            return new[] { 108, 97, 89 }.Select(pct => reference.Scale((pct + offset) / 100.0).Cents).ToArray();
        }

        // Price moves use the hardware market's real close history, not a daily dice roll.
        public double StreetMove(PartDef part)
        {
            var h = Market.History(part.Category);
            double old = h.Count > 1 ? h[Math.Max(0, h.Count - 4)] : 1;
            return old > 0 ? 100 * (Market.Index(part.Category) / old - 1) : 0;
        }

        private static bool ShelfFits(OwnedShop shop, PartDef part) =>
            shop.Sim.ShelfCapacityOf(ShelfKinds.ForCategory(part.Category)) > 0;

        public IEnumerable<PartDef> PromotionProducts(OwnedShop shop)
        {
            // Lead with something the player can actually sell, including a just-delivered bargain.
            var picks = StreetSamples(shop).ToList();
            var previous = PitchFor(shop)?.PartId;
            var shelf = PartCatalog.All.Where(x => ShelfFits(shop, x) &&
                (x.Tier == 0 || x.Id == previous || shop.Sim.Stock.CountAll(x) > 0 ||
                 PendingProcurementCount(shop, PurchaseGoodsKind.Part, x.Id) > 0));
            return picks.Concat(shelf).Distinct().OrderByDescending(p => shop.Sim.OnShelf(p) > 0)
                .ThenByDescending(p => StreetMove(p)).ThenByDescending(p => shop.Sim.OnShelf(p));
        }

        // Only single-product, delivered purchases can be apportioned reliably. This is a
        // reference margin, not inventory accounting. Freeze the basis on launch.
        public (long Cents, string Source) StreetCost(OwnedShop shop, PartDef part)
        {
            _stallPrices.TryGetValue(part.Id, out var stall);
            for (int i = _cityProcurementOrders.Count - 1; i >= 0; i--)
            {
                var o = _cityProcurementOrders[i];
                if (o.ShopId != shop.Place.Id || o.PaidCents <= 0 || (o.State != "已交付" && o.State != "已送达，员工返程中") ||
                    o.Lines?.Length != 1 || o.Lines[0].Kind != PurchaseGoodsKind.Part ||
                    o.Lines[0].PartId != part.Id || o.Lines[0].Count <= 0) continue;
                if (stall != null && stall.AtMinute > o.DeliveryAt) break;
                return ((long)Math.Round((double)o.PaidCents / o.Lines[0].Count), "上次" + o.Channel + "均价");
            }
            if (stall != null) return (stall.UnitCents, "上次档口价");
            return (OnlinePrice(Online1788.Shopping, part).Cents, "网购参考");
        }

        public int PromotionIncoming(OwnedShop shop, PartDef part) =>
            PendingProcurementCount(shop, PurchaseGoodsKind.Part, part.Id) +
            ClaimedProcurementCount(shop.Place.Id, PurchaseGoodsKind.Part, part.Id);

        public int PromotionShortfall(OwnedShop shop, PartDef part) =>
            Math.Max(0, 4 - shop.Sim.Stock.CountAll(part) - PromotionIncoming(shop, part));

        public bool RestockPromotion(OwnedShop shop, PartDef part, int quantity, Money shown)
        {
            if (!CanTradeOnStreet(shop) || part == null || !ShelfFits(shop, part) || quantity <= 0 ||
                quantity != PromotionShortfall(shop, part)) return false;
            var quote = QuoteOnlinePartOrder(part, quantity, shop);
            if (quote.Blocker != null || quote.Total != shown || ShopAvailableCash(shop) < shown) return false;
            return PlaceOnlinePartOrder(part, quantity, shop, 4);
        }

        public string PitchBlocker(OwnedShop shop)
        {
            if (!CanTradeOnStreet(shop)) return "需要一家已开张的自营电脑店。";
            var p = PitchFor(shop);
            if (p == null) return null;
            if (p.Day == Clock.Today.TotalDays) return "本店今天已做过促销。";
            if (shop.Sim.ActiveCustomers.Any(c => c.StreetQuoteCents > 0 || c.StreetCompanion) ||
                (p.ExpiresAt == 0 && p.Day + 2 >= Clock.Today.TotalDays && p.Paid + p.Missed < p.Invited))
                return "还有活动顾客没接待完。";
            return null;
        }

        public (long Price, int Count) PromotionQuote(OwnedShop shop, PartDef part, bool rush)
        {
            long price = shop.Sim.PriceOf(part).Scale(rush ? .88 : .95).Cents;
            long reference = StreetReference(part).Cents;
            double ratio = (double)price / Math.Max(1, reference);
            double move = StreetMove(part);
            int heat = move >= 2 ? 2 : move >= .5 ? 1 : move <= -2 ? -2 : move <= -.5 ? -1 : 0;
            int reach = (rush ? 5 : 2) + heat + (ratio <= .9 ? 1 : ratio > 1 ? -1 : 0);
            if (ratio > 1.1) reach = 0;
            else reach = Math.Clamp(reach, 1, 7);
            // Do not advertise more than the remaining opening hours can accommodate.
            var now = Clock.Now;
            int count = 0;
            int capacity = Math.Min(shop.Sim.OnShelf(part), reach);
            for (var t = now.AddMinutes(5); count < capacity && t.Date == now.Date && shop.Sim.InHours(t);
                t = t.AddMinutes(rush ? 6 : 15)) count++;
            return (price, count);
        }

        public bool LaunchPromotion(OwnedShop shop, PartDef part, bool rush, long quotedPrice, int quantity)
        {
            if (part == null || PitchBlocker(shop) != null || !shop.Sim.IsOpen) return false;
            var q = PromotionQuote(shop, part, rush);
            if (quantity != q.Count || quotedPrice != q.Price) return false;
            return StartPitch(shop, part, q.Price, q.Count, false, rush);
        }

        // Keep old street callers and in-flight invitations compatible with saves.
        public bool HandOutPrices(OwnedShop shop, PartDef part, long priceCents)
        {
            if (!StreetPitchOpen(CurrentPlace) || PitchBlocker(shop) != null || part == null) return false;
            int count = Math.Min(shop.Sim.OnShelf(part), StreetLimits(part).Count(limit => limit >= priceCents));
            return StartPitch(shop, part, priceCents, count, false);
        }

        private bool StartPitch(OwnedShop shop, PartDef part, long priceCents, int count, bool automatic, bool rush = false)
        {
            var price = shop.Sim.PriceOf(part);
            if (count <= 0 || priceCents <= 0 || priceCents > price.Cents || priceCents < price.Scale(.75).Cents) return false;
            var p = EnsurePitch(shop);
            p.Day = Clock.Today.TotalDays;
            p.AutoIssued = automatic;
            p.Invited = count;
            p.PriceCents = priceCents;
            p.UnitCostCents = StreetCost(shop, part).Cents;
            p.PartId = part.Id;
            p.Interval = rush ? 6 : 15;
            p.NextMinute = Clock.Now.TotalMinutes + 5;
            p.ExpiresAt = Math.Min(Clock.Now.TotalMinutes + 100, (p.Day + 1L) * GameTimestamp.MinutesPerDay);
            p.Sent = p.Paid = p.Missed = p.Companions = p.CrossSales = p.Visitors = 0;
            p.OutOfStock = p.Impatient = p.PriceLost = 0;
            p.RevenueCents = p.CostCents = p.CrossRevenueCents = 0;
            p.LastLoss = LeaveReason.None;
            return true;
        }

        private void TickStreetTrade(OwnedShop shop, GameTimestamp now)
        {
            if (_pitches.Count == 0 || !shop.Sim.InHours(now)) return;
            var p = PitchFor(shop);
            if (p == null || (p.Sent >= p.Invited && (!p.Delegate || now.MinuteOfDay < 720 || now.MinuteOfDay % 60 != 0))) return;
            if (!CanTradeOnStreet(shop)) return;
            bool legacy = p.ExpiresAt == 0;
            if (p.Sent < p.Invited && now.TotalMinutes >= p.NextMinute &&
                (legacy ? now.Date.TotalDays <= p.Day + 2 : now.TotalMinutes < p.ExpiresAt))
            {
                var part = PartCatalog.Get(p.PartId);
                if (!legacy && shop.Sim.OnShelf(part) == 0) { p.ExpiresAt = now.TotalMinutes; return; }
                p.Sent++;
                p.NextMinute = now.TotalMinutes + (legacy ? 20 : Math.Max(6, p.Interval));
                shop.Sim.ArriveReferral(part, null, p.PriceCents, reserved: false, streetQuote: p.PriceCents);
                // A companion browses another item at the normal price. They still queue and pay.
                if (!legacy && p.Sent % 2 == 0)
                {
                    var other = StreetSamples(shop).Where(x => x != part)
                        .OrderByDescending(x => shop.Sim.OnShelf(x)).FirstOrDefault();
                    if (other != null)
                    {
                        p.Companions++;
                        shop.Sim.ArriveReferral(other, null, shop.Sim.PriceOf(other).Cents, false, streetCompanion: true);
                    }
                }
                return;
            }
            if (!p.Delegate || now.MinuteOfDay < 720 || now.MinuteOfDay % 60 != 0 || PitchBlocker(shop) != null ||
                !StreetAgentOnDuty(shop, EmployeeRole.Salesperson)) return;
            // One conservative promotion per store, after the player has had the morning.
            var best = StreetSamples(shop).Select(part =>
            {
                var q = PromotionQuote(shop, part, false);
                long floor = Math.Max(StreetCost(shop, part).Cents, Market.WholesaleReferencePriceOf(part).Cents);
                return (part, q, margin: (q.Price - floor) * q.Count);
            }).Where(o => o.margin > 0).OrderByDescending(o => o.margin).FirstOrDefault();
            if (best.part != null) StartPitch(shop, best.part, best.q.Price, best.q.Count, true);
        }

        private void StreetOutcome(OwnedShop shop, ShopCustomer c, bool paid)
        {
            if (c.StreetQuoteCents <= 0 && !c.StreetCompanion) return;
            var p = PitchFor(shop);
            if (p == null || (!c.StreetCompanion && (p.PartId != c.ReferralProductId || p.PriceCents != c.StreetQuoteCents))) return;
            if (paid)
            {
                p.Paid++;
                p.RevenueCents += c.Spend.Cents;
                if (c.StreetCompanion) { p.CrossSales++; p.CrossRevenueCents += c.Spend.Cents; }
                p.CostCents += c.StreetCompanion ? StreetCost(shop, c.Item).Cents : p.UnitCostCents;
            }
            else
            {
                p.Missed++;
                p.LastLoss = c.Reason;
                if (c.Reason == LeaveReason.NoStock) p.OutOfStock++;
                else if (c.Reason == LeaveReason.Impatient) p.Impatient++;
                else if (c.Reason == LeaveReason.TooExpensive || c.Reason == LeaveReason.OverBudget) p.PriceLost++;
            }
            if (!p.AutoIssued && p.Paid + p.Missed == p.Invited + p.Companions)
                Say(StreetPromotionResult(shop, p));
        }

        public string StreetPromotionResult(OwnedShop shop, StreetPitch p) =>
            $"{ShopTitle(shop)} · 限量促销   到店 {p.Visitors} 人，成交 {p.Paid} 单，实收 {Money.FromCents(p.RevenueCents)}。";

        // One shared box lot per trading day. Sampling and changing destinations never reroll it.
        public ClearanceBatch MarketBatch()
        {
            int day = Clock.Today.TotalDays;
            if (_batch != null && _batch.Day == day) return _batch;
            // Anchor the shared lot to the first managed shop, never the currently selected destination.
            var owner = MyShops.FirstOrDefault(CanTradeOnStreet);
            var choices = PartCatalog.All.Where(x => x.Tier == 0 && owner != null && ShelfFits(owner, x))
                .OrderByDescending(x => StreetMove(x)).ThenBy(x => ((int)x.Category + day) % PartCatalog.Categories.Length)
                .ToArray();
            var part = choices.FirstOrDefault() ?? PartCatalog.Get(new[] { "ram0", "cpu0", "gpu0" }[day % 3]);
            // Use the market quote as a per-run salt without advancing the town simulation RNG.
            var rng = new System.Random(unchecked(7717 + day * 3167 + (int)Market.PriceOf(part).Cents));
            int bad = rng.Next(3), first = rng.Next(4);
            int mask = bad == 0 ? 0 : 1 << first;
            if (bad == 2) mask |= 1 << ((first + 1 + rng.Next(3)) % 4);
            _batch = new ClearanceBatch { PartId = part.Id, Day = day, BadMask = mask,
                CostCents = Market.WholesaleReferencePriceOf(part).Scale(2.20 + .05 * rng.Next(6)).Cents };
            if (ReservedLotFriend is string friend)
            {
                _batch.CostCents = _batch.Cost.Scale(.90).Cents;
                _batch.ReservedBy = friend;
            }
            return _batch;
        }

        private bool AtClearanceMarket(PartDef part) => CurrentPlace?.Kind == PlaceKind.Wholesaler &&
            StallSells(CurrentPlace, part) && IsPlaceOpen(CurrentPlace);
        public bool InspectBox(int index)
        {
            var batch = MarketBatch();
            if (index < 0 || index > 3 || batch.Sample >= 0 || batch.Sold ||
                StreetShop == null || !AtClearanceMarket(PartCatalog.Get(batch.PartId))) return false;
            batch.Sample = index;
            return true;
        }

        public string ReservedLotFriend => _friends.Values.FirstOrDefault(f => f.LotDayPlusOne == Clock.Today.TotalDays + 1
            && IsMet(f.Person) && Workshop.Usable(f.Person))?.Person;

        public string InspectionFriend => _friends.Values.Where(f => f.Outings > 0 && IsMet(f.Person)
                && Workshop.Usable(f.Person) && CityPersonState(f.Person) != null && MarketTalkTopic(f.Person) == "硬件批发")
            .OrderByDescending(f => f.LastPlayed).FirstOrDefault()?.Person;

        public bool InspectWithFriend(int index)
        {
            var b = MarketBatch();
            if (b.Sold || b.Sample < 0 || index == b.Sample || index < 0 || index >= 4 || b.FriendSamplePlusOne != 0
                || StreetShop == null || !AtClearanceMarket(PartCatalog.Get(b.PartId)) || InspectionFriend is not string friend) return false;
            b.FriendSamplePlusOne = index + 1;
            b.InspectionFriend = friend;
            RememberSocial(friend, $"托档口多开了第 {index + 1} 盒{PartCatalog.Get(b.PartId).Name}，试机" +
                (b.Working(index) ? "正常。" : "发现坏件。"));
            return true;
        }

        public string ClearanceBlocker(OwnedShop shop)
        {
            var batch = MarketBatch();
            if (!CanTradeOnStreet(shop) || !AtClearanceMarket(PartCatalog.Get(batch.PartId))) return "请到营业中的电子市场看货。";
            if (batch.Sold) return "这批货已经卖完了。";
            if (batch.Sample < 0) return "任选一盒，免费试机。";
            if (ShopAvailableCash(shop) < batch.Cost) return "门店可用资金不足。";
            // Capacity checks must not reveal the hidden yield.
            double free = 0;
            WithShop(shop, () => free = shop.Sim.Stock.FreeSpace - IncomingShopSpace);
            return free + 1e-9 < Stock.SpaceOf(PartCatalog.Get(batch.PartId), 4) ? "请预留四件的仓位。" : null;
        }

        public bool BuyClearance(OwnedShop shop) =>
            ClearanceBlocker(shop) == null && OrderBatch(shop, MarketBatch());

        // Replace units of an already budgeted purchase, never add to the requested quantity.
        private Money CheckedLotSaving(OwnedShop shop, PurchaseLine line, Money unitPrice)
        {
            if (line.Kind != PurchaseGoodsKind.Part || !StreetAgentOnDuty(shop, EmployeeRole.Buyer)) return Money.Zero;
            var batch = MarketBatch();
            if (batch.Sold || batch.Sample >= 0 || batch.Good < 3 || batch.PartId != line.PartId || line.Count < batch.Good)
                return Money.Zero;
            Money saving = unitPrice * batch.Good - batch.Cost;
            if (!saving.IsPositive) return Money.Zero;
            batch.Sold = true;
            return saving;
        }

        private void SourceCheckedLot(OnlineStore store, List<(PartDef part, int count)> lines)
        {
            if (!StreetAgentOnDuty(_focus, EmployeeRole.Buyer)) return;
            var batch = MarketBatch();
            if (batch.Sold || batch.Sample >= 0 || batch.Good < 3) return;
            int index = lines.FindIndex(pair => pair.part.Id == batch.PartId && pair.count >= batch.Good);
            if (index < 0) return;
            var line = lines[index];
            if (batch.Cost >= OnlinePrice(store, line.part) * batch.Good ||
                !OrderBatch(_focus, batch)) return;
            if (line.count == batch.Good) lines.RemoveAt(index);
            else lines[index] = (line.part, line.count - batch.Good);
        }

        private bool OrderBatch(OwnedShop shop, ClearanceBatch batch)
        {
            var id = "street-lot:" + batch.Day;
            var part = PartCatalog.Get(batch.PartId);
            int count = batch.Good;
            if (batch.Sold || !Ledger.TryDebit(Clock.Today, "进货", batch.Cost, "市场尾货 · " + part.Name,
                LedgerAttribution.ForShop(shop.Place.Id, id, "采购").Product(part.Id, count, batch.CostCents / count))) return false;
            batch.Sold = true;
            var arrival = GameTimestamp.From(Clock.Today.AddDays(1), 600);
            _directShipments.Add(new DirectShipment { OrderId = id, PartId = part.Id, Count = count,
                ShopId = shop.Place.Id, Arrival = arrival.TotalMinutes });
            RegisterProcurementOrder(id, "尾货", shop.Place.Id, "direct:zhou", batch.CostCents, arrival.TotalMinutes,
                new[] { new PurchaseLine { Kind = PurchaseGoodsKind.Part, PartId = part.Id, Count = count, SourceId = "direct:zhou" } });
            Say($"市场尾货 · {part.Name} 合格 {count} 件，明早 10 点送到{ShopTitle(shop)}。");
            return true;
        }
    }
}
