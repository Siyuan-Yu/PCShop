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

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private readonly List<SupplierDebt> _supplierDebts = new List<SupplierDebt>();
        private readonly List<DirectShipment> _directShipments = new List<DirectShipment>();
        private readonly List<EnterpriseContract> _contracts = new List<EnterpriseContract>();
        private int _nextDebtId = 1, _lastOfferWeek = -1;
        public bool DirectAgreement { get; private set; }
        public IReadOnlyList<SupplierDebt> SupplierDebts => _supplierDebts;
        public IReadOnlyList<DirectShipment> DirectShipments => _directShipments;
        public IReadOnlyList<EnterpriseContract> EnterpriseContracts => _contracts;
        public Money SupplierDebtTotal => Money.FromCents(_supplierDebts.Sum(d => d.Principal + d.Fees));
        public Money CreditLimit => Money.FromYuan(Relation(Npcs.Zhou) >= 70 ? 50000 : 20000);
        public bool HasOverdueDebt => _supplierDebts.Any(d => Clock.Today.TotalDays >= d.DueDay);
        public Money UpcomingBusinessPayments(int days)
        {
            int horizon = Math.Max(0, Math.Min(3650, days));
            int today = Clock.Today.TotalDays;
            Money total = Money.FromCents(_supplierDebts.Where(x => CompanyOfShop(ShopAt(x.ShopId))==null&&x.DueDay <= today + horizon).Sum(x => x.Principal + x.Fees));
            total += Money.FromCents(_appLoans.Where(l => !l.Repaid && l.DueDay <= today + horizon).Sum(l => l.TotalDue.Cents));
            foreach (var p in _properties)
                total += PropertyMaintenancePayments(p.PriceCents, today, horizon);
            total += PropertyMaintenancePayments(HomePriceCents, today, horizon);
            return total;
        }
        private static Money PropertyMaintenancePayments(long price, int today, int horizon)
        {
            Money total = Money.Zero;
            int next = 30 - today % 30;
            for (int offset = next; offset <= horizon; offset += 30)
            {
                total += Money.FromCents(price).Scale(.001);
            }
            return total;
        }
        public IEnumerable<OwnedShop> DirectSupplyShops =>
            _shops.Where(shop => shop.Rented && shop.RetailKind == "computer" && shop.Sim != null && PlayerManagesShop(shop));

        public string DirectAgreementBlocker
        {
            get
            {
                var shops = DirectSupplyShops.ToArray();
                if (shops.Length == 0) return "需要一家可管理的电脑店";
                if (!HasSmartphone) return "需要智能手机";
                if (!shops.Any(shop => shop.Sim.Reputation >= 10)) return "电脑店名望达到 10";
                return Relation(Npcs.Zhou) < 40 ? "与周维成交情达到 40" : null;
            }
        }

        private void UpdateDirectSupplyIntroduction(int day)
        {
            if (day < 4 || !DirectSupplyShops.Any(shop => !shop.Sim.NotFitted)) return;
            if (Online.Discover("s_zhou"))
            {
                Meet(Npcs.Jie, 20);
                Flags.Add("heard:" + Npcs.Zhou);
            }
            const string recommended = "direct_supply_recommended";
            if (DirectAgreement || Flags.Contains(recommended) || DirectAgreementBlocker != null) return;
            Flags.Add(recommended);
            Popup?.Invoke("电脑配件直供", "周维成可以为你的电脑店牵线。打开「经营 → 店 → 直供协议与账款」签约，再点「直供下单」。同型号每批 3–30 件，次日 10:00 送到所选电脑店。");
        }

        public bool SignDirectAgreement()
        {
            if (IsGameOver || DirectAgreement) return false;
            if (DirectAgreementBlocker != null) return Fail(DirectAgreementBlocker);
            DirectAgreement = true;
            Say("周维成牵线签下直供：每个型号至少 3 件，市场价 84%，次日 10:00 送店。可付 30% 首款，其余 14 天内结清。");
            return true;
        }
        public Money DirectPrice(PartDef p) => Market.WholesaleReferencePriceOf(p).Scale(.84);
        public double IncomingShopSpace => Online.Pending.Where(o => OnlineOrderDestination(o) == _focus).Sum(o => o.Lines.Sum(l => Stock.SpaceOf(PartCatalog.Get(l.PartId), l.Count)))
            + _directShipments.Where(x => DirectShipmentDestination(x) == _focus).Sum(x => Stock.SpaceOf(PartCatalog.Get(x.PartId), x.Count))
            + _employeeTrips.Where(t => !t.Delivered && EmployeePurchaseDestination(t) == _focus).Sum(t => t.Items.Sum(PurchaseStockSpace))
            + Couriers.Where(HeadsToThisShop).Sum(x => x.Items.Sum(i => i.Kind == CourierItemKind.Part && PartCatalog.Exists(i.Id)
                ? Stock.SpaceOf(PartCatalog.Get(i.Id), i.Count) : i.Kind == CourierItemKind.Goods ? Stock.GoodsSpace(i.Id, i.Count) : 0))
            + ClaimedProcurementSpace(_focus.Place.Id);
        public string DirectOrderBlocker(string partId, int count, bool credit)
        {
            if(ShopAuthorityBlocker(_focus) is string authority)return authority;
            if (!DirectAgreement) return "请先签订直供协议";
            if (!HasShop || _focus.RetailKind != "computer") return "请选择电脑店收货";
            if (!HasSmartphone) return "需要智能手机下单";
            if (!PartCatalog.Exists(partId) || count < 3 || count > 30) return "每个型号每批 3–30 件";
            if (HasOverdueDebt) return "有到期未付货款，先还清再进货";
            var p = PartCatalog.Get(partId);
            if (PlayerShop.Stock.FreeSpace - IncomingShopSpace + 1e-9 < Stock.SpaceOf(p, count)) return "可用仓位不足";
            Money total = DirectPrice(p) * count;
            Money now = credit ? total.Scale(.3) : total;
            if (credit && SupplierDebtTotal + total - now > CreditLimit) return "超出直供信用额度";
            if (ShopAvailableCash(_focus) < now) return "经营资金不足以支付本次货款";
            return null;
        }
        public bool OrderDirect(string partId, int count, bool credit)
        {
            if (IsGameOver) return false;
            string why = DirectOrderBlocker(partId, count, credit);
            if (why != null) return Fail(why);
            Money total = DirectPrice(PartCatalog.Get(partId)) * count;
            Money paid = credit ? total.Scale(.3) : total;
            string orderId = "direct-order:" + _cityProcurementSequence++;
            Ledger.ForceDebit(Clock.Today, "进货", paid, "直供首付/现款 " + partId,
                LedgerAttribution.ForShop(PlayerShopPlace.Id, orderId + ":goods", "采购").Product(partId, count, DirectPrice(PartCatalog.Get(partId)).Cents));
            if (credit) _supplierDebts.Add(new SupplierDebt { Id = _nextDebtId++, ShopId = PlayerShopPlace.Id, OrderId = orderId, Principal = (total - paid).Cents, DueDay = Clock.Today.TotalDays + 14, LastFeeDay = Clock.Today.TotalDays + 14 });
            long arrival = GameTimestamp.From(Clock.Today.AddDays(1), 600).TotalMinutes;
            _directShipments.Add(new DirectShipment { OrderId = orderId, PartId = partId, Count = count, Arrival = arrival, ShopId = PlayerShopPlace.Id });
            RegisterProcurementOrder(orderId, "直供", PlayerShopPlace.Id, "direct:zhou", paid.Cents, arrival,
                new[] { new PurchaseLine { Kind = PurchaseGoodsKind.Part, PartId = partId, Count = count, SourceId = "direct:zhou" } });
            CompleteQuest(Quests.Get("direct"));
            Say($"直供下单 {count} 件，总额 {total}，现付 {paid}。次日 10:00 到货。" + (credit ? "尾款已列入负债。" : ""));
            return true;
        }
        public bool RepaySupplier(int id)
        {
            var d = _supplierDebts.Find(x => x.Id == id);
            if (d == null || IsGameOver) return false;
            if (!Ledger.TryDebit(Clock.Today, "偿还货款", d.Amount, "直供账单 #" + id, SupplierDebtAttribution(d))) return Fail("现金不足以结清这笔货款。");
            _supplierDebts.Remove(d);
            Say("直供账单已结清。");
            return true;
        }
        private OwnedShop DirectShipmentDestination(DirectShipment shipment) => shipment.DeliverHome ? null
            : DeliveryShop(string.IsNullOrEmpty(shipment.ShopId) ? null : shipment.ShopId);

        private void DeliverDirect(GameTimestamp now)
        {
            foreach (var x in _directShipments.Where(x => x.Arrival <= now.TotalMinutes).ToArray())
            {
                OwnedShop dest = DirectShipmentDestination(x);
                string delivery;
                if (!x.DeliverHome)
                {
                    var part = PartCatalog.Get(x.PartId);
                    dest.Sim.Stock.ForceAdd(part, x.Count);
                    dest.Sim.RecordWeeklyReceipt(part.Id, x.Count);
                    delivery = $"{part.Name} ×{x.Count}，已入{(MyShopCount > 1 ? ShopTitle(dest) : "店里")}后仓";
                }
                else delivery = Unpack(new CourierItem { Kind = CourierItemKind.Part, Id = x.PartId, Count = x.Count }, toShop: false);
                var record = _cityProcurementOrders.FirstOrDefault(order => order.Id == x.OrderId);
                RecordShopPurchaseReceipt(dest, now.TotalMinutes, record?.Channel ?? "直供");
                if (record != null) record.State = "已交付";
                _directShipments.Remove(x);
                Say($"直供到货：{delivery}。");
            }
        }
        private static LedgerAttribution SupplierDebtAttribution(SupplierDebt debt) =>
            LedgerAttribution.ForShop(debt.ShopId, "supplier-debt:" + debt.Id + ":settled", "货款结清");

        private void SettleSupplierDebts(int day)
        {
            foreach (var d in _supplierDebts.ToArray())
            {
                if (day < d.DueDay) continue;
                if (Ledger.Balance >= d.Amount) { RepaySupplier(d.Id); continue; }
                // 每笔每天最多一次，逾期费用最多为本金的 10%；读档不重复结算。
                if (day > d.LastFeeDay)
                {
                    d.Fees = Math.Min(d.Principal / 10, d.Fees + Math.Max(1, d.Principal / 1000) * (day - d.LastFeeDay));
                    d.LastFeeDay = day;
                }
                if (day == d.DueDay || (day - d.DueDay) % 7 == 0) Say($"直供账单 #{d.Id} 到期未付 {d.Amount}；供货暂停，逾期每日本金 0.1%，累计封顶 10%。");
                if (day >= d.DueDay + 30)
                {
                    Ledger.ForceDebit(Clock.Today, "偿还货款", d.Amount, "直供逾期 30 天强制结算", SupplierDebtAttribution(d));
                    _supplierDebts.Remove(d);
                    DirectAgreement = false;
                    Say("直供账款逾期 30 天已强制扣款，合作解除。负现金按破产规则处理。");
                }
            }
        }
        public void RefreshEnterpriseOffer()
        {
            int week = Clock.Today.TotalDays / 7;
            if (IsGameOver || !HasShop || PlayerShop.Reputation < 8 || _lastOfferWeek == week) return;
            _lastOfferWeek = week;
            _contracts.RemoveAll(x => !x.Accepted);
            int tier = week % 3, count = PlayerShop.Reputation >= 25 ? 5 : 3;
            Money price = PlayerShop.QuoteBuild(tier).Scale(1.04);
            _contracts.Add(new EnterpriseContract { Id = "enterprise:" + week, Client = new[] { "社区培训中心", "北街设计工作室", "青禾电商公司" }[tier], Tier = tier, Count = count, UnitCents = price.Cents, OfferUntilDay = week * 7 + 7 });
            while (_contracts.Count(x => x.Settled) > 12) _contracts.Remove(_contracts.First(x => x.Settled));
        }
        public double EnterpriseReputationReward(EnterpriseContract contract) =>
            contract != null && !contract.PersonalReferral
                && !_cityReferrals.Any(offer => offer.ContractId == contract.Id && offer.CommunityOrder) ? .4 : 0;

        public string EnterpriseBlocker(EnterpriseContract c)
        {
            if (c == null || c.Accepted || Clock.Today.TotalDays >= c.OfferUntilDay) return "本期招标已结束";
            if (!HasShop || !HasSmartphone) return "需要主店和智能手机";
            if (RetailKind != "computer") return "请切换到电脑店接装机合同。";
            if (_contracts.Any(x => x.Accepted && !x.Settled && !x.PersonalReferral)) return "先完成手上的企业合同";
            if (PlayerShop.Reputation < 8) return "名望达到 8";
            if (!PlayerShop.CanTakeBuildOrders(c.Count)) return $"本店待交付装机上限为 {ShopSimulation.BuildOrderLimit} 台，请先交付部分订单。";
            if (Ledger.Balance < c.Total.Scale(.05)) return "需预留合同额 5% 的履约保证金";
            return null;
        }
        // Regular invitations only. Community and personal orders have their own negotiated totals.
        public bool CanDiscussBatch(EnterpriseContract offer) =>
            offer != null && !offer.Accepted && offer.Id?.StartsWith("enterprise:", StringComparison.Ordinal) == true &&
            offer.Count >= 3 && offer.QuoteTotalCents == 0 && Clock.Today.TotalDays < offer.OfferUntilDay;

        public EnterpriseContract EnterpriseTerms(EnterpriseContract offer, bool trial)
        {
            if (!CanDiscussBatch(offer)) return offer;
            var quote = offer.Copy();
            // A trial needs less stock but gives up the rest of this week's volume.
            if (trial) quote.Count = 2;
            var unit = Money.FromCents(offer.UnitCents);
            if (StreetAgentOnDuty(CurrentShop, EmployeeRole.Salesperson)) unit = unit.Scale(1.02);
            quote.UnitCents = trial ? unit.Scale(1.05).Cents : unit.Cents;
            return quote;
        }

        public bool AcceptEnterprise(string id) => SignEnterprise(id, false, null);
        public bool AcceptEnterpriseQuote(EnterpriseContract terms, bool trial) =>
            terms != null && SignEnterprise(terms.Id, trial, terms);

        private bool SignEnterprise(string id, bool trial, EnterpriseContract shown)
        {
            if (IsGameOver) return false;
            var c = _contracts.Find(x => x.Id == id);
            if (trial && !CanDiscussBatch(c)) return Fail("试单邀请已结束。");
            var quote = EnterpriseTerms(c, trial);
            string why = EnterpriseBlocker(quote);
            if (why != null) return Fail(why);
            if (shown != null && (shown.UnitCents != quote.UnitCents || shown.Count != quote.Count))
                return Fail("报价有变化，请核对后再签。");
            c.Count = quote.Count;
            c.UnitCents = quote.UnitCents;
            c.DepositCents = c.Total.Scale(.05).Cents;
            Ledger.ForceDebit(Clock.Today, "履约保证金", Money.FromCents(c.DepositCents), c.Client);
            c.Accepted = true;
            c.ShopId = CurrentShop.Place.Id;
            int days = c.Count + ShopSettings.DefaultBuildOrderDueDays;
            c.DueMinute = Clock.Now.AddMinutes(days * GameTimestamp.MinutesPerDay).TotalMinutes;
            for (int i=0; i<c.Count; i++) PlayerShop.AddContractOrder(c.Id, c.Tier, Money.FromCents(c.UnitCents), new GameTimestamp(c.DueMinute));
            Say($"签下{c.Client} {c.Count} 台订单：{days} 天交期，逐台收款。全数履约另奖 3%；未交付部分扣对应保证金。");
            return true;
        }
        public bool CancelEnterprise(string id)
        {
            var c = _contracts.Find(x => x.Id == id && x.Accepted && !x.Settled);
            if (c == null || IsGameOver) return false;
            var shop = c.ShopId == null ? CurrentShop : ShopAt(c.ShopId);
            if (shop == null) return false;
            foreach (var o in shop.Sim.Orders.Where(x => x.ContractId == id).ToArray()) shop.Sim.CancelBuild(o.Id);
            return true;
        }
        private void ContractOrderResult(OwnedShop shop, BuildOrder order, bool completed)
        {
            if (order.ContractId == null) return;
            var c = _contracts.Find(x => x.Id == order.ContractId && !x.Settled);
            if (c == null) return;
            if (completed) c.Completed++; else c.Failed++;
            if (c.Completed + c.Failed < c.Count) return;
            c.Settled = true;
            Money refund = Money.FromCents(c.DepositCents).Scale((double)c.Completed / c.Count);
            if (refund.IsPositive) Ledger.Credit(Clock.Today, "履约保证金", refund, c.Client + "履约返还");
            var referral = _cityReferrals.FirstOrDefault(x => x.Id == c.ReferralOfferId);
            if (referral != null)
            {
                referral.Settled = true;
                referral.Fulfilled = c.Failed == 0;
                FriendOrderUpdate(referral, referral.Fulfilled ? $"已交付，实收{referral.Total}" : $"已交付 {c.Completed}/{c.Count} 台");
            }
            double reputation = EnterpriseReputationReward(c);
            bool enterprise = reputation > 0;
            if (c.Failed == 0)
            {
                if (enterprise)
                {
                    shop.Sim.AdjustPersonalReputation(reputation);
                    Ledger.Credit(Clock.Today, "企业奖励", c.Total.Scale(.03), c.Client);
                    CompleteQuest(Quests.Get("enterprise"));
                }
                if (enterprise || referral?.Discount == true) AddRelation(referral?.Introducer ?? Npcs.Zhang, 2);
            }
            Say($"{c.Client}结案：交付 {c.Completed}/{c.Count} 台。"
                + (enterprise ? $"保证金返还 {refund}。" + (c.Failed == 0 ? $"全额履约奖金已到账，名望 +{reputation:0.#}。" : "未履约部分保证金已扣除。") : ""));
        }
    }
}
