using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Shop;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    [Serializable] public sealed class EventPaidReceipt
    {
        public string Key, ShopId, RetailKind, Product, PersonId;
        public int SignedDay, Day, CustomerId, ChangeDay;
        public long PaidCents, ChangeCents, RefundAt, MemberDiscountCents;
        public bool ReturnInvited;
        public bool Cash, Reviewed, ChangeRecorded, Refunded, ComplaintApplied, BadReview;
        public EventPaidReceipt Copy() => (EventPaidReceipt)MemberwiseClone();
    }
    public sealed partial class GameSession
    {
        private readonly List<EventPaidReceipt> _eventPaidReceipts = new List<EventPaidReceipt>();
        private readonly Queue<CustomerEventFeedback> _customerEventFeedback = new Queue<CustomerEventFeedback>();

        private void QueueCustomerFeedback(string title, string body) =>
            _customerEventFeedback.Enqueue(new CustomerEventFeedback { Title = title, Body = body });

        public CustomerEventFeedback TakeCustomerFeedback() =>
            _customerEventFeedback.Count > 0 ? _customerEventFeedback.Dequeue() : null;

        public IReadOnlyList<EventPaidReceipt> PendingChangeRefunds => _eventPaidReceipts.Where(r => r.ChangeRecorded && !r.Refunded).Select(r => r.Copy()).ToArray();
        public Money ChangeRefundDebt => Money.FromCents(_eventPaidReceipts.Where(r => r.ChangeRecorded && !r.Refunded).Sum(r => r.ChangeCents));
        private void RecordAggregateReceipt(OwnedShop shop, string saleId, string product, Money paid, int day)
        {
            string key = shop.Place.Id + ":" + (shop.Lease?.SignedDay ?? -1) + ":" + shop.RetailKind + ":" + day + ":" + saleId;
            if (_eventPaidReceipts.Any(r => r.Key == key)) return;
            _eventPaidReceipts.Add(new EventPaidReceipt { Key = key, ShopId = shop.Place.Id, RetailKind = shop.RetailKind,
                SignedDay = shop.Lease?.SignedDay ?? -1, Day = day, Product = product, PaidCents = paid.Cents });
        }
        private void RecordEventPaidReceipt(OwnedShop shop, ShopCustomer customer)
        {
            string key = shop.Place.Id + ":" + (shop.Lease?.SignedDay ?? -1) + ":" + shop.RetailKind + ":" + Clock.Today.TotalDays + ":" + customer.Id;
            if (customer.Spend.Cents <= 0 || _eventPaidReceipts.Any(r => r.Key == key)) return;
            _eventPaidReceipts.RemoveAll(r => r.Day < Clock.Today.TotalDays - 8 && (!r.ChangeRecorded || r.Refunded));
            _eventPaidReceipts.Add(new EventPaidReceipt { Key = key, ShopId = shop.Place.Id, RetailKind = shop.RetailKind,
                SignedDay = shop.Lease?.SignedDay ?? -1, Day = Clock.Today.TotalDays, CustomerId = customer.Id, PersonId = customer.PersonId, PaidCents = customer.Spend.Cents,
                Product = customer.ItemName, Cash = customer.PaidWith == PayChannel.Cash, MemberDiscountCents = customer.MemberDiscount.Cents });
        }
        private OwnedShop ReceiptShop(EventPaidReceipt receipt)
        {
            var shop = receipt == null ? null : ShopAt(receipt.ShopId);
            return shop != null && shop.RetailKind == receipt.RetailKind && (shop.Lease?.SignedDay ?? -1) == receipt.SignedDay ? shop : null;
        }
        internal bool CanOfferCustomerReview => _eventPaidReceipts.Any(r => !r.Reviewed && r.Day >= Clock.Today.TotalDays - 7 && ReceiptShop(r) != null);
        internal bool CanOfferChangeDiscrepancy => _eventPaidReceipts.Any(r => r.Cash && !r.Refunded && ReceiptShop(r) != null
            && (r.ChangeRecorded || r.Day >= Clock.Today.TotalDays - 1));
        private EventDef BindCustomerReview(EventDef template)
        {
            var r = _eventPaidReceipts.LastOrDefault(r => !r.Reviewed && r.Day >= Clock.Today.TotalDays - 7 && ReceiptShop(r) != null);
            if (r == null) return null; var shop = ReceiptShop(r);
            string Reply(int mode)
            {
                if (r.Reviewed || ReceiptShop(r) != shop) return "这条顾客记录已经处理或门店已变化。";
                r.Reviewed = true;
                if (mode == 2)
                {
                    shop.Sim.AdjustShopReputation(.5);
                    _flyerCampaigns.Add(new FlyerCampaign { ShopId = shop.Place.Id, RetailKind = shop.RetailKind,
                        StartDay = Clock.Today.TotalDays + 1, Remaining = 2, NextVisit = (Clock.Today.TotalDays + 1) * 1440L });
                    return "已征得这位顾客同意转发，明天起有两位潜在顾客在营业时到店；是否成交仍看真实库存和服务。";
                }

                bool askForFeedback = mode == 1;
                double score = askForFeedback ? (2 * Player.Intelligence + EffectiveCharm) / 3d : EffectiveCharm;
                (string message, double reputation) = askForFeedback
                    ? score switch
                    {
                        < 35 => ("顾客只回了句「用着还行」，没再说下去。", 0d),
                        < 70 => (PresentText(NoticeRenderer, (FormattableString)$"顾客回道「{r.Product}拿到手和我预期差不多。要是下单前能看到更多细节，我会更放心。」"), .5d),
                        _ => (PresentText(NoticeRenderer, (FormattableString)$"顾客回道「我买{r.Product}前还和别家比过。建议你把实物细节和退换条件放在一起，像我这样犹豫的顾客一下就能看明白。」"), 1d)
                    }
                    : score switch
                    {
                        < 35 => ("你回了消息。顾客点了个赞。", 0d),
                        < 70 => ("顾客回道「谢谢你专门回复，下次有需要还会来。」", .5d),
                        _ => ("顾客回道「你还记得我买了什么，真用心。」随后在原评论里补了一句，夸你回复得周到。", 1d)
                    };
                double previous = shop.Sim.ShopReputation;
                shop.Sim.AdjustShopReputation(reputation);
                double gained = shop.Sim.ShopReputation - previous;
                return gained > 0 ? PresentText(NoticeRenderer, (FormattableString)$"{message}\n门店口碑 +{gained:0.##}") : message;
            }
            FormattableString body = $"一位在{ShopTitle(shop)}买过{r.Product}、实付 ¥{r.PaidCents / 100.0:0.00} 的顾客发布了店铺推荐。";
            var scene = ShopIllustratedEvent(template, shop, body.ToString(),
                new EventCgFrame("event_phone_message", personId: r.PersonId),
                ChooseFormatted($"回复顾客评论 · 看魅力（当前魅力 {EffectiveCharm:0.#}）", _ => Reply(0)),
                ChooseFormatted($"询问具体使用意见 · 看智力、魅力（当前智力 {Player.Intelligence:0.#}、魅力 {EffectiveCharm:0.#}）", _ => Reply(1)),
                Choose("征求同意后转发", _ => Reply(2)), Choose("暂不回复", _ => { r.Reviewed = true; return "这条评价暂时没回复。"; }));
            scene.BodyTemplate = body;
            return scene;
        }
        private EventPaidReceipt ChangeDiscrepancyReceipt(Place place, bool requireCurrentShop)
        {
            bool Matches(EventPaidReceipt receipt) => receipt.Cash && !receipt.Refunded && ReceiptShop(receipt) is OwnedShop shop
                && (!requireCurrentShop || shop.Place == place);
            return _eventPaidReceipts.FirstOrDefault(receipt => receipt.ChangeRecorded && Matches(receipt))
                ?? _eventPaidReceipts.LastOrDefault(receipt => receipt.Day >= Clock.Today.TotalDays - 1 && Matches(receipt));
        }

        private EventDef BindWrongChange(EventDef template, bool requireCurrentShop)
        {
            var r = ChangeDiscrepancyReceipt(CurrentPlace, requireCurrentShop);
            if (r == null) return null; var shop = ReceiptShop(r);
            if (!r.ChangeRecorded)
            {
                r.ChangeRecorded = true; r.ChangeDay = Clock.Today.TotalDays; r.ChangeCents = Math.Min(5000, Math.Max(100, r.PaidCents / 10));
                Ledger.Credit(Clock.Today, "收银待退差额", Money.FromCents(r.ChangeCents), "盘点确认现金少找 · " + r.Product,
                    LedgerAttribution.ForShop(shop.Place.Id, r.Key + ":change", "待退款"));
            }
            FormattableString body = $"复核{ShopTitle(shop)}的一笔真实现金交易：{r.Product}，商品价款 ¥{r.PaidCents / 100.0:0.00}。你确认少找了 ¥{r.ChangeCents / 100.0:0.00}，盘点差额已单独记为待退款；这不是商品利润。";
            var scene = ShopIllustratedEvent(template, shop, body.ToString(),
                new EventCgFrame("regulars", EventCgProp.Banknotes, r.PersonId),
                Choose("立即联系并补还", s => s.RefundEventChange(r.Key) ? "差额已补还，待退款已结清。" : "暂未补还，待退款仍保留，请到对应店铺处理。"),
                Choose("联系顾客，约一小时后来取", _ => { r.RefundAt = Clock.Now.TotalMinutes + 60; return "已约顾客回来取款；请在这家门店等候并留足现金，到时结清差额。"; }),
                Choose("暂不处理", _ => "待退款继续保留，未成为商品收入；拖延两天会影响该店口碑。"));
            scene.BodyTemplate = body;
            return scene;
        }
        public bool RefundEventChange(string key)
        {
            var r = _eventPaidReceipts.FirstOrDefault(x => x.Key == key && x.ChangeRecorded && !x.Refunded); var shop = ReceiptShop(r);
            if (r == null) return false;
            if (shop != null && CurrentPlace?.Id != shop.Place.Id) return Fail("请到待退款对应的门店处理。");
            if (!Ledger.TryDebit(Clock.Today, "退还找零差额", Money.FromCents(r.ChangeCents), r.Product,
                LedgerAttribution.ForShop(r.ShopId, r.Key + ":refund", "退款"))) return Fail("现金不足，待退款仍保留。");
            r.Refunded = true; if (shop != null) shop.Sim.AdjustShopReputation(1); Player.Charm = Math.Min(100, Player.Charm + 1); return true;
        }
        private void TickCustomerBatch(long now)
        {
            foreach (var r in _eventPaidReceipts.Where(r => r.ChangeRecorded && !r.Refunded).ToArray())
            {
                var shop = ReceiptShop(r);
                if (r.RefundAt > 0 && now >= r.RefundAt && shop != null && CurrentPlace?.Id == shop.Place.Id && shop.Sim.IsOpen && Ledger.CanAfford(Money.FromCents(r.ChangeCents)))
                {
                    if (RefundEventChange(r.Key))
                        _customerEventFeedback.Enqueue(new CustomerEventFeedback {
                            Title = "顾客已取回找零", Body = $"{ShopTitle(shop)}已补还顾客找零 {-Money.FromCents(r.ChangeCents)}，待退款已结清。",
                            ShopId = shop.Place.Id, RefundCents = r.ChangeCents
                        });
                }
                if (!r.Refunded && !r.ComplaintApplied && Clock.Today.TotalDays >= r.ChangeDay + 2 && shop != null)
                {
                    r.ComplaintApplied = true;
                    shop.Sim.AdjustShopReputation(-2);
                    _customerEventFeedback.Enqueue(new CustomerEventFeedback {
                        Title = "顾客投诉", Body = $"{ShopTitle(shop)}的顾客因少找零钱提出投诉，门店口碑 −2。仍需退还 {Money.FromCents(r.ChangeCents)}。",
                        ShopId = shop.Place.Id, RefundCents = r.ChangeCents
                    });
                }
            }
        }
        private EventDef BindCommunityBulkOrder(EventDef template)
        {
            var shop = FindReferralShop(10); if (shop == null) return null;
            var quote = QuoteIndustryReferral(shop, 10); if (quote == null) return null;
            quote.Id = "community-bulk:" + shop.Place.Id + ":" + Clock.Now.TotalMinutes;
            quote.Client = "社区团购团长"; quote.Introducer = null; quote.CommunityOrder = true;
            string Record(int bps)
            {
                if (ShopAt(shop.Place.Id) != shop || shop.RetailKind != quote.RetailKind || _cityReferrals.Any(o => o.Id == quote.Id)) return "门店已变化或订单已处理。";
                quote.PriceBasisPoints = bps;
                if (bps == 10000)
                {
                    double chance = EventScript.ProgressiveChance(.5, (EffectiveCharm, 45, .01), (Player.Intelligence, 50, .01));
                    if (!Random.Chance(chance)) return "对方没接受原价，本次没有成交。";
                }
                _cityReferrals.Add(quote);
                return PresentText(NoticeRenderer, (FormattableString)$"团长同意按这个价订十件，合计 {quote.Total}。去门店订单确认接单。交齐货后入账。");
            }
            return FormattedShopEventScene(template, shop, $"社区团长向{ShopTitle(shop)}询价：{quote.ProductName} ×10，原价合计 {quote.Total}。这笔单要交齐十件才入账。",
                ChooseFormatted($"报九五折 · {Money.FromCents(quote.FullPriceCents).Scale(.95)}", _ => Record(9500)),
                ChooseFormatted($"报九折 · {Money.FromCents(quote.FullPriceCents).Scale(.9)}", _ => Record(9000)),
                ChooseFormatted($"坚持原价 · 看魅力、智力（当前魅力 {EffectiveCharm:0.#}、智力 {Player.Intelligence:0.#}）", _ => Record(10000)),
                Choose("这单不接", _ => "本次拒单，没有钱款和库存变化。"));
        }
        private void SaveCustomerBatch(SaveData d)
        {
            d.eventPaidReceipts = _eventPaidReceipts.Select(r => r.Copy()).ToArray();
            d.customerEventFeedback = _customerEventFeedback.ToArray();
        }

        private void RestoreCustomerBatch(SaveData d)
        {
            _eventPaidReceipts.Clear();
            _eventPaidReceipts.AddRange((d.eventPaidReceipts ?? Array.Empty<EventPaidReceipt>()).Select(r => r.Copy()));
            _customerEventFeedback.Clear();
            foreach (var feedback in d.customerEventFeedback ?? Array.Empty<CustomerEventFeedback>())
                if (feedback != null) _customerEventFeedback.Enqueue(feedback);
        }
    }

    [Serializable]
    public sealed class CustomerEventFeedback
    {
        public string Title, Body;
        public string ComplaintTaskId, AuditTaskId;
        public string ShopId, Outcome;
        public long PaidCents, RefundCents;
        public double Reputation, Fame;
        public int Visitors;
    }

    public sealed partial class SaveData
    {
        public EventPaidReceipt[] eventPaidReceipts;
        public CustomerEventFeedback[] customerEventFeedback;
    }
}
