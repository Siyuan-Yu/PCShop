using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Time;
using PCShopSell.Core.Trade;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public enum BargainResult
    {
        NotAllowed,
        AlreadyTried,
        Success,
        Failed,
    }

    public sealed partial class GameSession
    {
        public const double StallBaseFactor = 0.86;

        /// <summary>档口 → (砍价的日期, 当天的折扣调整)。</summary>
        private readonly Dictionary<string, (int day, double bonus)> _bargains = new Dictionary<string, (int, double)>();
        private int? _stallCheckoutMinutes;
        private readonly Dictionary<string, Place[]> _wholesalePlacesByNode = new Dictionary<string, Place[]>();

        // ---------- 档口 ----------

        public IEnumerable<Place> WholesaleStallsAt(Place market)
        {
            if (market?.Kind != PlaceKind.Wholesaler) return Array.Empty<Place>();
            if (!_wholesalePlacesByNode.TryGetValue(market.NodeId, out var stalls))
                _wholesalePlacesByNode[market.NodeId] = stalls = City.OfKind(PlaceKind.Wholesaler)
                    .Where(stall => SharesWholesaleMarket(market, stall)).ToArray();
            return stalls;
        }

        private static bool SharesWholesaleMarket(Place a, Place b) =>
            a?.Kind == PlaceKind.Wholesaler && b?.Kind == PlaceKind.Wholesaler && a.NodeId == b.NodeId;

        public bool StallSells(Place stall, PartDef part) =>
            WholesaleStallsAt(stall).Any(source => StallCarries(source, part.Category));

        private static bool StallCarries(Place stall, PartCategory category)
        {
            if (stall.Sells.Contains(category)) return true;
            return stall.Id switch
            {
                Stalls.Cpu => category == PartCategory.Gpu || category == PartCategory.PowerCase,
                Stalls.Gpu => category == PartCategory.Cpu || category == PartCategory.Storage,
                Stalls.Memory => category == PartCategory.Motherboard || category == PartCategory.Cpu,
                Stalls.PowerCase => category == PartCategory.Gpu || category == PartCategory.Memory,
                _ => false
            };
        }

        /// <summary>同一批发市场的统一报价。</summary>
        public Money StallPrice(Place stall, PartDef part)
        {
            stall = PurchaseDestination(stall);
            double f = StallBaseFactor + StallVariation(stall.Id) - BargainBonus(stall.Id) - NpcPerks.StallDiscount(Relation(Npcs.Jie)) - StallOwnerDiscount(stall);
            return Money.FromYuan((long)Math.Round(Market.WholesaleReferencePriceOf(part).Yuan * f * CompetitionSupplyPrice(stall.Id, part.Id)));
        }

        public bool HasBargainedToday(Place stall) =>
            _bargains.TryGetValue(PurchaseDestination(stall).Id, out var b) && b.day == Clock.Today.TotalDays;

        /// <summary>批发市场每天可议价一次，结果适用于市场的所有型号。</summary>
        public BargainResult Bargain(Place stall)
        {
            if (!SharesWholesaleMarket(CurrentPlace, stall)) return BargainResult.NotAllowed;
            stall = PurchaseDestination(stall);
            if (HasBargainedToday(stall)) return BargainResult.AlreadyTried;
            double chance = 0.35 + EffectiveCharm * 0.01 + (Player.Tired ? -0.15 : 0);
            AdvancePurchaseClock(5);
            bool ok = Random.Chance(Math.Max(0.05, Math.Min(0.9, chance)));
            double bonus = ok ? Random.Range(0.03, 0.07) : -0.01;
            _bargains[stall.Id] = (Clock.Today.TotalDays, bonus);
            if (ok) Player.Charm = Math.Min(100, Player.Charm + 1);
            return ok ? BargainResult.Success : BargainResult.Failed;
        }

        /// <summary>在档口进货，货放到随身载具上。</summary>
        public bool BuyAtStall(Place stall, PartDef part, int count)
        {
            if (!SharesWholesaleMarket(CurrentPlace, stall) || !StallSells(stall, part)) return Fail("这个市场没有这种配件。");
            stall = PurchaseDestination(stall);
            if (!IsWholesalerOpen) return Fail($"批发市场工作日 {Hm(WholesalerOpenMinute)}–{Hm(WholesalerCloseMinute)} 营业。");
            if (count <= 0) return false;
            if (count < CompetitionSupplyMinimum(stall.Id, part.Id)) return Fail("本次采购低于供应商的起订量。");
            int remaining = StallRemaining(stall, part);
            if (count > remaining)
                return Fail(remaining <= 0 ? $"老板说{part.Name}今天不能再多给你了，明天再来。" : $"老板说{part.Name}今天最多再给你 {remaining} 个。这个型号的当日实货已不足。");
            Money total = StallPrice(stall, part) * count;
            if (SendByCourier)
            {
                if (!PayAndSend("进货", total, $"{stall.Name} {part.Name}×{count}", true, new CourierItem { Kind = CourierItemKind.Part, Id = part.Id, Count = count }))
                    return false;
            }
            else
            {
                if (!Cargo.CanAdd(part, count))
                    return Fail($"拿不动了：{CurrentVehicle.Name}最多 {CarryLimitKg:0.##} 千克，现在已经 {CarriedKg:0.##} 千克（还能装 {Cargo.FreeSpace * Backpack.KgPerSpace:0.##} 千克的货）。可以改成“叫车送到店里”。");
                if (!Ledger.TryDebit(Clock.Today, "进货", total, $"{stall.Name} {part.Name}×{count}",
                    CarriedPartBill(part, count, total)))
                    return Fail($"要 {total}，钱不够。");
                Cargo.TryAdd(part, count);
            }
            _stallPrices[part.Id] = new StreetPurchasePrice
                { PartId = part.Id, UnitCents = total.Cents / count, AtMinute = Clock.Now.TotalMinutes };
            RecordStallPurchase(stall, part, count);
            CompetitionPurchaseFamiliarity(stall);
            var purchaseOwner = Npcs.OwnerOf(stall.Id);
            if (purchaseOwner != null) RememberSocial(purchaseOwner.Id, $"在{stall.Name}购入{part.Name} ×{count}。");
            if (_stallCheckoutMinutes.HasValue) _stallCheckoutMinutes += 2;
            else AdvancePurchaseClock(2);
            return true;
        }

        private void AdvancePurchaseClock(int minutes)
        {
            // Shopping from a paused panel does not advance pending deliveries or the world clock.
            if (Time.IsRunning && !OpeningClockFrozen && !RequiredTutorialPaused)
                AdvanceClock(minutes);
        }

        /// <summary>把随身的货卸进店里，放不下的留在身上。</summary>
        // 自提订单只在结账时记一次。优先采用当前收货店，绝不从公司的账户扣背包货款。
        private LedgerAttribution CarriedPartBill(PartDef part, int count, Money total)
        {
            bool Eligible(OwnedShop store) => store?.Rented == true && store.RetailKind == "computer"
                && CompanyOfShop(store) == null && PlayerManagesShop(store);
            var selected = CourierShop(true);
            var owner = Eligible(selected) ? selected : Eligible(CurrentShop) ? CurrentShop : MyShops.FirstOrDefault(Eligible);
            return LedgerAttribution.ForShop(owner?.Place.Id, transactionKind: "采购")
                .Product(part.Id, count, total.Cents / count);
        }

        public void UnloadCargo()
        {
            int moved = MoveCargoToShop(out bool leftover);
            if (moved > 0) Say($"卸货 {moved} 件进店。");
            if (leftover) Say("店里放不下了，剩下的货还在身上。拆掉包装能省地方。");
        }

        private int MoveCargoToShop(out bool leftover)
        {
            int moved = 0;
            leftover = false;
            foreach (StockLine l in Cargo.Lines())
            {
                int n = Math.Min(l.Count, PlayerShop.Stock.MaxAddable(l.Part));
                if (n > 0)
                {
                    Cargo.TryRemove(l.Part, n);
                    if (PlayerShop.Stock.TryAdd(l.Part, n)) PlayerShop.RecordWeeklyReceipt(l.Part.Id, n);
                    moved += n;
                }
                if (n < l.Count) leftover = true;
            }
            return moved;
        }

        private double BargainBonus(string stallId) =>
            _bargains.TryGetValue(stallId, out var b) && b.day == Clock.Today.TotalDays ? b.bonus : 0;

        /// <summary>批发市场固定的报价系数调整（-2%~+2%），由市场 ID 决定。</summary>
        private static double StallVariation(string id)
        {
            uint h = 2166136261;
            foreach (char c in id) h = (h ^ c) * 16777619;
            return ((h % 1000) / 1000.0 - 0.5) * 0.04;
        }

        // ---------- 网购 ----------

        public Money OnlinePrice(OnlineStore store, PartDef part) =>
            Online1788.PriceOf(store, Market.WholesaleReferencePriceOf(part)).Scale(1.0 - NpcPerks.OnlineDiscount(Relation(Npcs.Zhou)));

        public const int OnlinePartOrderLimit = 1000;

        private string OnlineSpaceBlocker(OwnedShop destination, double space)
        {
            double free = double.PositiveInfinity;
            if (destination != null) WithShop(destination, () => free = destination.Sim.Stock.FreeSpace - IncomingShopSpace);
            return space > free + 1e-9 ? $"店里放不下（需要 {space:0.#} 格，只剩 {Math.Max(0, free):0.#} 格）。" : null;
        }

        public (Money UnitPrice, Money Discount, Money Total, string Blocker) QuoteOnlinePartOrder(PartDef part, int count,
            OwnedShop destination, int maxQuantity = OnlinePartOrderLimit)
        {
            Money unit = OnlinePrice(Online1788.Shopping, part);
            int limit = Math.Min(maxQuantity, OnlinePartOrderLimit);
            if (count < 1 || count > limit) return (unit, Money.Zero, Money.Zero, $"请选择 1–{limit} 件。");
            Money goods = unit * count;
            Money discount = EventProcurementCouponQuote(goods, false);
            Money total = goods + Online1788.ShippingFee - discount;
            string blocker = destination == null || !destination.Rented || ShopAt(destination.Place.Id) != destination ? "收货门店已不可用。"
                : AppBlocker(PhoneApps.Shop) ?? OnlineSpaceBlocker(destination, Stock.SpaceOf(part, count));
            if (blocker == null && !Ledger.CanAfford(total)) blocker = "现金不足。";
            return (unit, discount, total, blocker);
        }

        private bool PlaceOnlinePartOrder(PartDef part, int count, OwnedShop destination, int maxQuantity)
        {
            var quote = QuoteOnlinePartOrder(part, count, destination, maxQuantity);
            if (quote.Blocker != null) return Fail(quote.Blocker);
            return PlaceOnlineOrder(Online1788.Shopping.Id, new[] { (part, count) }, destination);
        }

        /// <summary>用手机上的 网购 app 下单（人在哪都行），次日 10:00 送到店里或家里（toHome）。</summary>
        public bool PlaceOnlineOrder(string storeId, IReadOnlyList<(PartDef part, int count)> lines, bool toHome = false) =>
            PlaceOnlineOrderCore(storeId, lines, true, toHome);

        public bool PlaceOnlineOrder(string storeId, IReadOnlyList<(PartDef part, int count)> lines, OwnedShop destination)
        {
            if (destination != null && ShopAt(destination.Place.Id) != destination) return Fail("所选收货门店已不可用。");
            return PlaceOnlineOrderCore(storeId, lines, true, destination == null, destination);
        }

        /// <summary>manual = 玩家亲自在手机上挑货下单（花 5 分钟）；自动补货是 app 定时下单。</summary>
        private bool PlaceOnlineOrderCore(string storeId, IReadOnlyList<(PartDef part, int count)> lines, bool manual,
            bool toHome = false, OwnedShop destination = null)
        {
            string appBlock = AppBlocker(PhoneApps.Shop);
            if (appBlock != null) return Fail(appBlock);
            destination = toHome ? null : destination ?? _focus;
            if(!toHome&&ShopAuthorityBlocker(destination) is string authority)return Fail(authority);
            if (!toHome && destination?.Rented != true) return Fail("请选择可用的收货门店，或选“送到家里”。");
            // Old callers also use the single shopping channel for new orders.
            OnlineStore store = Online1788.Shopping;
            storeId = store.Id;

            Money total = Online1788.ShippingFee;
            double space = 0;
            var order = new OnlineOrder { Id = Online.NextOrderId, StoreId = storeId, ToHome = toHome, ShopId = destination?.Place.Id };
            foreach (var group in lines.Where(l => l.part != null && l.count > 0).GroupBy(l => l.part.Id))
            {
                var part = group.First().part; int count = group.Sum(l => l.count);
                if (count > OnlinePartOrderLimit) return Fail($"同一商品每单最多{OnlinePartOrderLimit}件。");
                total += OnlinePrice(store, part) * count;
                space += Stock.SpaceOf(part, count);
                order.Lines.Add(new OnlineOrderLine { PartId = part.Id, Count = count });
            }
            if (order.Lines.Count == 0) return Fail("购物车是空的。");
            if (OnlineSpaceBlocker(destination, space) is string spaceBlocker) return Fail(spaceBlocker);
            Money couponDiscount = ProcurementCouponDiscount(order, total);
            total -= couponDiscount;
            if (!PayUnifiedOnlineOrder(order, total, store, couponDiscount)) return Fail($"要 {total}（含运费），钱不够。");

            if (couponDiscount.IsPositive) _eventCoupon.Used = true;
            GameDate next = Clock.Today.AddDays(1);
            order.DeliverAtMinute = GameTimestamp.From(next, Online1788.DeliveryMinuteOfDay).TotalMinutes;
            order.TotalCents = total.Cents;
            Online.NextOrderId++;
            Online.TotalOrders++;
            Online.AddPending(order);
            RegisterProcurementOrder("online-order:" + order.Id, "网购", order.ShopId, store.Id, total.Cents, order.DeliverAtMinute,
                order.Lines.Select(l => new PurchaseLine { Kind = PurchaseGoodsKind.Part, PartId = l.PartId, Count = l.Count, SourceId = store.Id }), order.Id, null);
            string where = destination == null ? CourierDestName(null) : ShopTitle(destination, NoticeRenderer);
            if (manual) SayFormatted($"下单成功，扣款 {-total}，明天 10:00 送到{where}。");
            else SayFormatted($"自动补货下单：{store.Name}，扣款 {-total}，明天 10:00 送到店里{ShopTag}。");

            if (manual)
            {
                RememberPurchaseDelivery(destination);
                AdvancePurchaseClock(5);
            }
            return true;
        }

        private OwnedShop OnlineOrderDestination(OnlineOrder order) => PurchaseDeliveryShop(!order.ToHome, order.ShopId);

        private void DeliverOnlineOrders(GameTimestamp now)
        {
            if (Online.Pending.Count == 0) return;
            foreach (OnlineOrder o in Online.TakeDue(now))
            {
                OnlineStore store = Online1788.GetStore(o.StoreId);
                StoreRecord rec = Online.RecordOf(o.StoreId);
                OwnedShop dest = OnlineOrderDestination(o);
                int good = 0, bad = 0, toTemp = 0;
                var badNames = new StringBuilder();
                foreach (OnlineOrderLine l in o.Lines)
                {
                    PartDef part = PartCatalog.Get(l.PartId);
                    for (int i = 0; i < l.Count; i++)
                    {
                        if (Random.Chance(store.DefectRate))
                        {
                            bad++;
                            if (badNames.Length > 0) badNames.Append("、");
                            badNames.Append(part.Name);
                        }
                        else
                        {
                            if (dest == null) toTemp += StorePartAtHome(part, 1);
                            else
                            {
                                dest.Sim.Stock.ForceAdd(part, 1);
                                dest.Sim.RecordWeeklyReceipt(part.Id, 1);
                            }
                            good++;
                        }
                    }
                }
                RecordShopPurchaseReceipt(dest, now.TotalMinutes, "网购");
                rec.ItemsReceived += good + bad;
                rec.Defects += bad;
                string delivery = dest != null ? $"已放入{CourierDestName(dest)}后仓"
                    : o.ToHome ? "已放入家中后仓" : "原门店已停用，已转送家中后仓";
                string body = $"{store.Name} 的货到了（{delivery}）：{good} 件完好。";
                if (toTemp > 0) body += $"\n家里纸箱满了，{toTemp} 件放在临时存放，能放 {TempKeepDays} 天，到期前回家打开纸箱清掉。";
                if (bad > 0) body += $"\n{bad} 件是次品，只能扔掉：{badNames}";
                if (bad == 0 && PitchFor(dest)?.Delegate == true && CanTradeOnStreet(dest)) Say(body);
                else Show("网购 到货", body);
            }
        }
    }
}
