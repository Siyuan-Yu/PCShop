using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.Trade;

namespace PCShopSell.Core.Session
{
    [Serializable] public sealed class EventMember
    {
        public string ShopId, PersonId; public int SignedDay, Points; public long NetPaid;
        public int LastMemberVisitDay = -1;
        public EventMember Copy() => (EventMember)MemberwiseClone();
    }
    [Serializable] public sealed class EventFlashSale
    {
        public string ShopId, RetailKind, ProductId; public int SignedDay, Remaining; public long Until;
        public bool UnlimitedSales;
        public EventFlashSale Copy() => (EventFlashSale)MemberwiseClone();
    }
    [Serializable] public sealed class EventPurchaseCoupon
    {
        public string SupplierId; public long Until; public bool Used;
        public EventPurchaseCoupon Copy() => (EventPurchaseCoupon)MemberwiseClone();
    }
    [Serializable] public sealed class EventFlashReservation
    {
        public string ShopId, ProductId; public int CustomerId; public long Until;
        public EventFlashReservation Copy() => (EventFlashReservation)MemberwiseClone();
    }
    public sealed partial class GameSession
    {
        private readonly List<EventMember> _eventMembers = new List<EventMember>();
        private readonly List<EventFlashSale> _eventFlashSales = new List<EventFlashSale>();
        private readonly List<EventFlashReservation> _eventFlashReservations = new List<EventFlashReservation>();
        private EventPurchaseCoupon _eventCoupon;
        private const int HotItemRumorPurchaseLimit = 20;
        private const double FlashSaleFactor = .9;
        public const string PaidPromotionTaskKind = "paid-shop-promotion";
        private static readonly Money PaidPromotionFee = Money.FromYuan(1000);
        private static readonly Money MemberSetupFee = Money.FromYuan(600);
        public static readonly Money MemberPointSpend = Money.FromYuan(100);
        public static readonly Money MemberReward = Money.FromYuan(20);
        public static readonly Money MemberMinimumOrder = Money.FromYuan(100);
        public const int MemberRewardPoints = 10;
        public EventMember[] EventMembers => _eventMembers.Select(m => m.Copy()).ToArray();
        public EventFlashSale[] EventFlashSales => _eventFlashSales.Where(f => FlashScheduled(f)).Select(f => f.Copy()).ToArray();
        public EventPurchaseCoupon EventCoupon => _eventCoupon?.Copy();
        private string MemberFlag(OwnedShop s) => "event-members:" + s.Place.Id + ":" + (s.Lease?.SignedDay ?? -1);
        public bool HasEventMembership(OwnedShop shop) => IsCompetingRetailShop(shop, requireOpen: false) && Flags.Contains(MemberFlag(shop));
        public EventMember[] EventMembersFor(OwnedShop shop) => !HasEventMembership(shop) ? Array.Empty<EventMember>()
            : _eventMembers.Where(member => MemberBelongsToShop(member, shop)).Select(member => member.Copy()).ToArray();
        public EventPaidReceipt[] RecentMemberRedemptions(OwnedShop shop) => !HasEventMembership(shop) ? Array.Empty<EventPaidReceipt>()
            : _eventPaidReceipts.Where(receipt => receipt.MemberDiscountCents > 0 && receipt.Day >= Clock.Today.TotalDays - 6
                && ReceiptShop(receipt) == shop).Reverse().Select(receipt => receipt.Copy()).ToArray();
        private static bool MemberBelongsToShop(EventMember member, OwnedShop shop) =>
            member.ShopId == shop.Place.Id && member.SignedDay == (shop.Lease?.SignedDay ?? -1);
        private string SubsidyFlag(OwnedShop s) => "event-subsidy:" + s.Place.Id + ":" + (s.Lease?.SignedDay ?? -1) + ":" + Clock.Today.TotalDays / GameDate.DaysPerYear;
        private bool SubsidyEligible(OwnedShop s) => s != null && Clock.Today.TotalDays - (s.Lease?.SignedDay ?? Clock.Today.TotalDays) >= 30
            && !Flags.Contains(SubsidyFlag(s)) && _eventPaidReceipts.Any(r => ReceiptShop(r) == s);
        private EventPaidReceipt ReturnReceipt() => _eventPaidReceipts.LastOrDefault(r => !r.ReturnInvited && !string.IsNullOrEmpty(r.PersonId)
            && ReceiptShop(r)?.Sim.IsOpen == true && EventShelfProducts(ReceiptShop(r)).Any() && AvailableReturnPerson(r.PersonId));
        private bool AvailableReturnPerson(string id)
        {
            var p = CityPersonState(id);
            return p != null && p.Route == null && p.ActivityId == null && p.VisitId == null && p.Task != CityPersonTask.Working && p.Task != CityPersonTask.Waiting
                && !Employees.Any(e => e.Person.PersonId == id) && !_candidates.Any(e => e.PersonId == id)
                && !_cityActivities.Any(a => a.Active && a.Participants.Any(who => who.PersonId == id));
        }
        internal bool CanOfferFinanceBatch(int n) => n switch {
            91 => ReturnReceipt() != null,
            92 => HasSmartphone && EventRetailShops().Any(CanOfferShopPromotion),
            93 => IsMet("res_rider") && ShopBatchShop() != null && !_cityActivities.Any(a => a.Active && a.DefinitionId == "social_93"),
            94 => _inspectionFollowups.Keys.Any(id => ShopAt(id) != null),
            95 => ShopBatchShop()?.RetailKind == "computer" && HasSmartphone,
            96 => EventRetailShops().Any(s => !HasEventMembership(s)),
            97 => HasSmartphone && (_eventCoupon == null || _eventCoupon.Used || Clock.Now.TotalMinutes >= _eventCoupon.Until),
            98 => MyShops.Any(SubsidyEligible),
            99 => HasSmartphone,
            100 => BankPlace != null && BankDeposit >= Money.FromYuan(1000) && !_shopEventTasks.Any(t => t.Kind == "bank" && !t.Done),
            _ => false };
        private EventDef BindFinanceBatch(EventDef template, int n, int? district = null)
        {
            if (!CanOfferFinanceBatch(n)) return null;
            if (n == 91)
            {
                var r = ReturnReceipt(); var shop = ReceiptShop(r); var product = EventShelfProducts(shop).First();
                string Invite(bool recommend)
                {
                    if (r.ReturnInvited || ReceiptShop(r) != shop || !AvailableReturnPerson(r.PersonId)) return "顾客或门店状态已变化，未安排到访。";
                    r.ReturnInvited = true;
                    var t = AddShopTask("return-customer", shop); t.PartId = recommend ? product.Id : null; t.Message = r.PersonId; t.Paid = Math.Max(r.PaidCents, EventPrice(shop, product).Cents); t.At = Clock.Now.TotalMinutes + 15; t.Started = true;
                    CityPersonState(r.PersonId).VisitId = t.Id;
                    return "已邀请这位老顾客回店，按实际到店、挑选和结账处理。";
                }
                FormattableString body = $"{CityPerson(r.PersonId)?.Name ?? r.PersonId}曾买过{r.Product}，想再来看看。";
                var scene = ShopIllustratedEvent(template, shop, body.ToString(),
                    new EventCgFrame("regulars_visit", personId: r.PersonId),
                    ChooseFormatted($"推荐现货 · {product.Name}", _ => Invite(true)), Choose("请他到店慢慢选", _ => Invite(false)), Choose("下次再来", _ => { r.ReturnInvited = true; return "这次没有安排到店。"; }));
                scene.BodyTemplate = body;
                return scene;
            }
            if (n == 92) return BindFlashSale(template);
            if (n == 93)
            {
                var shop = ShopBatchShop();
                string Invite(bool water)
                {
                    long at = SuggestCityActivityStartAt("social_93", "res_rider", 0, shop.Place.Id);
                    var a = ScheduleCityActivityAt("social_93", new[] { "res_rider" }, at, false, "rider-rest:" + Clock.Now.TotalMinutes, shop.Place.Id);
                    if (a == null) return "骑手当前无法前来，未安排。";
                    a.ServiceConfirmed = true; a.ServiceChoice = 0; return water ? "已约骑手来店门边歇脚喝水，实际相处20分钟后增加交情。" : "已约骑手来歇脚20分钟；没有充电或额外收入。";
                }
                return FormattedShopEventScene(template, shop, $"{ShopTitle(shop)}门口停下一辆车。骑手摘下头盔问：「我坐二十分钟行吗？下一单还没派下来。」",
                    Choose("让他歇会儿", _ => Invite(false)), Choose("招呼他喝水休息", _ => Invite(true)), Choose("这次不方便", _ => "你婉拒了，不扣交情。"));
            }
            if (n == 94)
            {
                var check = _inspectionFollowups.First(x => ShopAt(x.Key) != null); var shop = ShopAt(check.Key);
                bool fitted = IsSpecialBusiness(shop) ? SpecialFitGap(shop) == null : !shop.Sim.NotFitted;
                string equipment = fitted ? "已配齐" : "尚未配齐";
                string paperwork = shop.Sim.Stock.IsEmpty || HasPurchaseReceipt(shop) ? "无需补充" : "待补充";
                FormattableString details = $"设施：{equipment}；进货单据：{paperwork}。原复查时间不变。";
                var review = ViewEventDetails("查看待整改项", details.ToString());
                review.DetailsTemplate = details;
                return FormattedShopEventScene(template, shop, $"{ShopTitle(shop)}此前有整改记录，将于{new GameDate(check.Value)}复查。到时会看店里的设施和进货单。",
                    review,
                    Choose("按原定日期复查", _ => "沿用原复查记录，不重复结算。"));
            }
            if (n == 95)
            {
                var shop = ShopBatchShop(); var part = PartCatalog.Get("gpu1"); var price = OnlinePrice(Online1788.Shopping, part);
                string Buy(int count) => PlaceOnlinePartOrder(part, count, shop, HotItemRumorPurchaseLimit)
                    ? "已按实时采购价下单，次日到货。涨价传闻不保证收益。"
                    : "未下单，请检查现金、容量和采购条件。";
                return FormattedShopEventScene(template, shop,
                    $"听说{part.Name}可能涨价。当前网购单价{price}，另计运费。本次限购 {HotItemRumorPurchaseLimit} 件，传闻没有保本承诺。",
                    Choose("少量试单 · 1件", _ => Buy(1)), Choose("备货 · 3件", _ => Buy(3)),
                    new EventChoice { Text = "自选采购数量", OnlinePurchase = (part, shop, HotItemRumorPurchaseLimit) },
                    Choose("先不囤货", _ => "未采购，也没有额外收益。"));
            }
            if (n == 96) return BindMemberOffer(template);
            if (n == 97)
                return EventScene(template, Online1788.Shopping.Name + "发来采购券：商品满¥5,000减¥500，14天内限用一次，不含运费。",
                    Choose("领取采购券", _ => { _eventCoupon = new EventPurchaseCoupon { SupplierId = Online1788.Shopping.Id, Until = Clock.Now.TotalMinutes + 14 * 1440L }; return "已领取，符合条件的下一笔网购采购自动使用；取消订单按实付退款，券不退。"; }),
                    Choose("不领取", _ => "未领取，没有现金收入。"));
            if (n == 98)
            {
                var shop = MyShops.First(SubsidyEligible); string flag = SubsidyFlag(shop);
                return FormattedShopEventScene(template, shop, $"{ShopTitle(shop)}已满足经营补贴的申请条件。补贴 ¥3,000，交表后三天出结果。",
                    Choose("申请经营补贴", _ => { if (!SubsidyEligible(shop)) return "本年度已申请或条件已变化。"; Flags.Add(flag); var t = AddShopTask("subsidy", shop); t.Started = true; t.At = Clock.Now.TotalMinutes + 3 * 1440L; t.Status = "审核中"; return "已申请，三天后按门店状态审核到账。"; }),
                    Choose("暂不申请", _ => "未提交申请。"));
            }
            if (n == 99)
            {
                var choices = new List<EventChoice> { Choose("挂断电话", _ => "你挂断了，没有财产损失。") };
                if (BankPlace != null && (!district.HasValue || LocalEventPlace(BankPlace, district.Value)))
                    choices.Add(Choose("去银行核实", _ =>
                    {
                        _shopEventTasks.Add(new ShopEventTask { Id = "bank-check:" + (++_shopEventSequence), Kind = "bank",
                            ShopId = BankPlaceId, Status = "到柜台核实", Remaining = 5 });
                        return "已记入经营待办，请到银行柜台核实。";
                    }));
                choices.Add(Choose("仍转账 · 损失¥5,000", _ => Ledger.TryDebit(Clock.Today, "诈骗损失", Money.FromYuan(5000), "向虚假安全账户转账")
                    ? "已实际损失¥5,000，不保证追回。" : "现金不足，未转账。"));
                return EventScene(template, "电话里的人自称银行工作人员，让你转¥5,000到所谓安全账户。这是诈骗。", choices.ToArray());
            }
            var nextLoan = AppLoans.Where(l => !l.Repaid).OrderBy(l => l.DueDay).FirstOrDefault();
            object nextDue = nextLoan == null ? "无待还借款" : (object)new GameDate(nextLoan.DueDay);
            FormattableString bank = $"银行客户经理邀请你了解柜台业务。存款{BankDeposit}，借款待还{AppLoanDebt}，最近到期：{nextDue}。存款月息0.3%。";
            var consultation = EventScene(template, bank.ToString(),
                Choose("预约柜台咨询 · 30分钟", _ => { _shopEventTasks.Add(new ShopEventTask { Id = "bank-advice:" + (++_shopEventSequence), Kind = "bank", ShopId = BankPlaceId, Remaining = 30, Status = "待到柜台咨询" }); return "已加入经营待办，到银行营业时开始，不自动存款或借款。"; }),
                ViewEventDetails("查看业务说明", "银行柜台可办理存款、取款、借款和还款，存款按月结息。预约咨询后，可在营业时到柜台办理。"),
                Choose("暂不需要", _ => "没有资金或属性变化。"));
            consultation.BodyTemplate = bank;
            return consultation;
        }
        private EventDef BindFlashSale(EventDef template)
        {
            var shop = EventRetailShops().First(CanOfferShopPromotion);
            string kind = shop.RetailKind;
            int signedDay = shop.Lease?.SignedDay ?? -1;
            var choices = new List<EventChoice>();
            bool SameShop() => shop.RetailKind == kind && (shop.Lease?.SignedDay ?? -1) == signedDay
                && ShopAt(shop.Place.Id) == shop && IsCompetingRetailShop(shop, requireOpen: false);
            if (!HasActiveFlashSale(shop))
            {
                foreach (var product in EventShelfProducts(shop).GroupBy(item => item.Id).Select(group => group.First()))
                {
                    var choice = ChooseCg("降价促销 · 免费 / 九折 24 小时", _ =>
                    {
                        if (!SameShop() || HasActiveFlashSale(shop) || !EventShelfProducts(shop).Any(p => p.Id == product.Id))
                            return new EventCgResult("商品已售罄或促销已开始。", null);
                        long until = Clock.Now.TotalMinutes + GameTimestamp.MinutesPerDay;
                        _eventFlashSales.Add(new EventFlashSale { ShopId = shop.Place.Id, RetailKind = kind, ProductId = product.Id,
                            SignedDay = signedDay, Until = until, UnlimitedSales = true });
                        _flyerCampaigns.Add(new FlyerCampaign { ShopId = shop.Place.Id, RetailKind = kind,
                            StartDay = Clock.Today.TotalDays, Remaining = 2, NextVisit = Clock.Now.TotalMinutes + 1 });
                        FormattableString result = $"{product.Name}已打九折，持续到 {new GameTimestamp(until)}。";
                        return new EventCgResult(result.ToString(), null, result);
                    });
                    choice.Selection = (product.Id, product.Name);
                    choices.Add(choice);
                }
            }
            choices.Add(ChooseFormattedCg($"付费推广 · {PaidPromotionFee} / 24 小时", _ =>
            {
                if (!SameShop() || PaidPromotionUntil(shop) > 0)
                    return new EventCgResult("门店已变更或已有付费推广。", null);
                if (!Ledger.TryDebit(Clock.Today, "限时推广", PaidPromotionFee, ShopTitle(shop), LedgerAttribution.ForShop(shop.Place.Id)))
                    return new EventCgResult("现金不足，未投放。", null);
                var task = AddShopTask(PaidPromotionTaskKind, shop);
                task.At = Clock.Now.TotalMinutes + GameTimestamp.MinutesPerDay;
                _streetTrafficAt = -1;
                FormattableString result = $"{ShopTitle(shop)}的知名度和口碑各 +{ShopSimulation.PaidPromotionBonus:0%}，持续到 {new GameTimestamp(task.At)}。";
                return new EventCgResult(result.ToString(), null, result);
            }, _ => SameShop() && PaidPromotionUntil(shop) == 0 && Ledger.CanAfford(PaidPromotionFee),
                PaidPromotionUntil(shop) > 0 ? "该店已有生效中的付费推广。" : "现金不足"));
            choices.Add(Choose("忽视这次推广", _ => null));
            var scene = FormattedShopEventScene(template, shop,
                $"{ShopTitle(shop)}可以给单品打九折，或提高门店知名度和口碑，各 +{ShopSimulation.PaidPromotionBonus:0%}。两种推广均持续 24 小时。", choices.ToArray());
            scene.SelectionPrompt = "促销商品";
            return scene;
        }

        private bool CanOfferShopPromotion(OwnedShop shop) =>
            !HasActiveFlashSale(shop) && EventShelfProducts(shop).Any()
            || PaidPromotionUntil(shop) == 0 && Ledger.CanAfford(PaidPromotionFee);

        private bool HasActiveFlashSale(OwnedShop shop) => _eventFlashSales.Any(f => f.ShopId == shop.Place.Id && FlashScheduled(f));

        private long PaidPromotionUntil(OwnedShop shop)
        {
            if (!shop.Rented) return 0;
            long now = Clock.Now.TotalMinutes;
            int signedDay = shop.Lease?.SignedDay ?? -1;
            foreach (var task in _shopEventTasks)
                if (task.Kind == PaidPromotionTaskKind && !task.Done && task.At > now && task.ShopId == shop.Place.Id
                    && task.RetailKind == shop.RetailKind && task.SignedDay == signedDay)
                    return task.At;
            return 0;
        }
        private EventDef BindMemberOffer(EventDef template)
        {
            var shop = EventRetailShops().First(s => !HasEventMembership(s));
            int today = Clock.Today.TotalDays;
            var receipts = _eventPaidReceipts.Where(receipt => receipt.Day >= today - 6 && receipt.Day <= today
                && receipt.PaidCents > 0 && ReceiptShop(receipt) == shop).ToArray();
            var buyers = receipts.Where(receipt => !string.IsNullOrEmpty(receipt.PersonId))
                .GroupBy(receipt => receipt.PersonId).ToArray();
            int returning = buyers.Count(group => group.Count() >= 2);
            string flag = MemberFlag(shop);
            string kind = shop.RetailKind;
            var title = ShopTitle(shop);

            FormattableString recent = returning > 0
                ? (FormattableString)$"{title}近 7 天有 {returning} 位顾客买过至少两笔。"
                : $"{title}近 7 天还没有可识别的回购顾客。";
            FormattableString rules = $"实付累计满 {MemberPointSpend} 积 1 分。满 {MemberRewardPoints} 分，之后单笔满 {MemberMinimumOrder} 自动抵 {MemberReward}。";
            FormattableString summary = $"{recent}\n{rules}";

            FormattableString sales = $"近 7 天成交 {receipts.Length} 笔，其中能识别 {buyers.Length} 位顾客，{returning} 位买过至少两笔。";
            var examplePrice = Money.FromYuan(180);
            FormattableString example = $"例如，会员累计实付 {MemberPointSpend * MemberRewardPoints} 后可兑换一次。下次买 {examplePrice}，抵掉 {MemberReward}，实付 {examplePrice - MemberReward}。";
            const string limits = "只从开通后的实付开始积分，每单最多抵扣一次。匿名顾客不参加，积分不能充值或提现。";
            FormattableString details = $"{sales}\n\n{example}\n{limits}";
            var review = ViewEventDetails("查看回购记录与兑换示例", details.ToString());
            review.DetailsTemplate = details;

            var enable = ChooseFormatted($"开通积分 · {MemberSetupFee}", s =>
            {
                if (!s.EventRetailShops().Contains(shop) || shop.RetailKind != kind || s.MemberFlag(shop) != flag
                    || s.HasEventMembership(shop)) return "门店状态已变化或已开通。";
                if (!s.Ledger.TryDebit(s.Clock.Today, "会员开通", MemberSetupFee, title, LedgerAttribution.ForShop(shop.Place.Id)))
                    return "现金不足，未开通。";
                s.Flags.Add(flag);
                return "积分已开通。结账时自动积分或抵扣，可从柜台底部的「会员积分」查看记录。";
            }, s => s.Ledger.CanAfford(MemberSetupFee), "现金不足。");
            return FormattedShopEventScene(template, shop, summary, enable, review, Choose("暂不开通", _ => null));
        }

        private bool FlashScheduled(EventFlashSale f) => Clock.Now.TotalMinutes < f.Until && ShopAt(f.ShopId) is OwnedShop s && s.RetailKind == f.RetailKind && (s.Lease?.SignedDay ?? -1) == f.SignedDay;
        private bool ValidFlash(EventFlashSale f) => (f.UnlimitedSales || f.Remaining > 0) && FlashScheduled(f);
        private double FinanceFlashFactor(OwnedShop shop, string productId) => _eventFlashSales.Any(f => ValidFlash(f) && f.ShopId == shop.Place.Id && f.ProductId == productId) ? FlashSaleFactor : 1;
        private EventMember FindEventMember(OwnedShop shop, string personId) =>
            !HasEventMembership(shop) || string.IsNullOrEmpty(personId) ? null
                : _eventMembers.FirstOrDefault(member => member.PersonId == personId && MemberBelongsToShop(member, shop));

        public int MemberPointsToReward(OwnedShop shop, string personId)
        {
            var member = FindEventMember(shop, personId);
            return member == null ? -1 : Math.Max(0, MemberRewardPoints - member.Points);
        }

        public Money MembershipCheckoutDiscount(OwnedShop shop, ShopCustomer customer) =>
            customer.Spend >= MemberMinimumOrder && MemberPointsToReward(shop, customer.PersonId) == 0 ? MemberReward : Money.Zero;

        private Money MemberSalePrice(OwnedShop shop, ShopCustomer c)
        {
            c.MemberDiscount = MembershipCheckoutDiscount(shop, c);
            if (c.MemberDiscount.IsPositive) FindEventMember(shop, c.PersonId).Points -= MemberRewardPoints;
            return c.Spend - c.MemberDiscount;
        }
        private void RecordFinanceSale(OwnedShop shop, ShopCustomer c)
        {
            if (HasEventMembership(shop) && !string.IsNullOrEmpty(c.PersonId))
            {
                var member = FindEventMember(shop, c.PersonId);
                if (member == null)
                {
                    member = new EventMember { ShopId = shop.Place.Id, SignedDay = shop.Lease?.SignedDay ?? -1, PersonId = c.PersonId };
                    _eventMembers.Add(member);
                }
                long before = member.NetPaid / MemberPointSpend.Cents;
                member.NetPaid += c.Spend.Cents;
                member.Points += (int)(member.NetPaid / MemberPointSpend.Cents - before);
                member.LastMemberVisitDay = Clock.Today.TotalDays;
            }
            _eventFlashReservations.RemoveAll(r => r.ShopId == shop.Place.Id && r.CustomerId == c.Id);
        }
        private void ReserveFlashPrice(OwnedShop shop, ShopCustomer c)
        {
            string id = c.GoodsId ?? c.Item?.Id;
            var flash = _eventFlashSales.FirstOrDefault(f => !f.UnlimitedSales && f.ShopId == shop.Place.Id && f.ProductId == id && ValidFlash(f));
            if (flash == null || _eventFlashReservations.Any(r => r.ShopId == shop.Place.Id && r.CustomerId == c.Id)) return;
            flash.Remaining--;
            _eventFlashReservations.Add(new EventFlashReservation { ShopId = shop.Place.Id, ProductId = id, CustomerId = c.Id, Until = flash.Until });
        }
        private void ReleaseFlashPrice(OwnedShop shop, ShopCustomer c)
        {
            var r = _eventFlashReservations.FirstOrDefault(x => x.ShopId == shop.Place.Id && x.CustomerId == c.Id);
            if (r == null) return;
            var flash = _eventFlashSales.FirstOrDefault(f => !f.UnlimitedSales && f.ShopId == r.ShopId && f.ProductId == r.ProductId && f.Until == r.Until);
            if (flash != null && Clock.Now.TotalMinutes < flash.Until) flash.Remaining++;
            _eventFlashReservations.Remove(r);
        }
        private void ReverseCompensatedMemberPoints(EventPaidReceipt receipt)
        {
            var member = _eventMembers.FirstOrDefault(m => m.ShopId == receipt.ShopId && m.SignedDay == receipt.SignedDay && m.PersonId == receipt.PersonId);
            if (member == null) return;
            // Reverse the purchase's points. The additional compensation does not offset other purchases.
            long before = member.NetPaid / MemberPointSpend.Cents;
            member.NetPaid = Math.Max(0, member.NetPaid - receipt.PaidCents);
            member.Points -= (int)(before - member.NetPaid / MemberPointSpend.Cents);
        }
        private Money ProcurementCouponDiscount(OnlineOrder order, Money total)
        {
            var c = _eventCoupon;
            return c != null && !c.Used && c.SupplierId == order.StoreId && Clock.Now.TotalMinutes < c.Until && !order.ToHome && total - Online1788.ShippingFee >= Money.FromYuan(5000) ? Money.FromYuan(500) : Money.Zero;
        }
        public Money EventProcurementCouponQuote(Money goods, bool toHome) => ProcurementCouponDiscount(new OnlineOrder { StoreId = Online1788.Shopping.Id, ToHome = toHome }, goods + Online1788.ShippingFee);
        public bool StartBankEventTask(string id)
        {
            var t = _shopEventTasks.FirstOrDefault(x => x.Id == id && x.Kind == "bank" && !x.Done && !x.Started);
            if (t == null || BankBlocker() != null) return false;
            t.Started = true; t.LastMinute = Clock.Now.TotalMinutes; t.Status = "柜台咨询中"; return true;
        }
        public bool DonateEventSubsidy(string id)
        {
            var t = _shopEventTasks.FirstOrDefault(x => x.Id == id && x.Kind == "subsidy-donation" && !x.Done);
            if (t == null || !Ledger.TryDebit(Clock.Today, "公益捐赠", Money.FromYuan(1500), "经营补贴自愿捐出一半")) return false;
            t.Done = true; return true;
        }
        private void TickFinanceBatch(long now)
        {
            TickMoneyBatch(now);
            _eventFlashSales.RemoveAll(f => Clock.Now.TotalMinutes >= f.Until || ShopAt(f.ShopId) is not OwnedShop s || s.RetailKind != f.RetailKind || (s.Lease?.SignedDay ?? -1) != f.SignedDay);
            foreach (var t in _shopEventTasks.Where(t => !t.Done && t.Kind is "bank" or "subsidy" or "return-customer").ToArray())
            {
                if (t.Kind == "bank")
                {
                    long delta = Math.Max(0, Math.Min(1, now - t.LastMinute)); t.LastMinute = now;
                    if (!t.Started || BankBlocker() != null || _sleeping) continue;
                    t.Remaining -= (int)delta;
                    if (t.Remaining <= 0) { t.Done = true; if (t.Id.StartsWith("bank-advice:") && Flags.Add("event-bank-advice-complete")) Player.Intelligence = Math.Min(100, Player.Intelligence + 1); Say("柜台核实完成。存款" + BankDeposit + "；存取款与借还款请自行选择。没有自动转账。"); }
                    continue;
                }
                var shop = TaskShop(t); if (shop == null) { ReleaseReturnInvitation(t); t.Done = true; continue; }
                if (now < t.At) continue;
                if (t.Kind == "subsidy")
                {
                    Ledger.Credit(Clock.Today, "经营补贴", Money.FromYuan(3000), ShopTitle(shop), LedgerAttribution.ForShop(shop.Place.Id)); t.Done = true;
                    var donation = AddShopTask("subsidy-donation", shop); donation.Status = "补贴已到账，可自愿捐出¥1,500";
                    Say("经营补贴到账 +¥3,000，捐赠可在经营待办自愿选择。"); continue;
                }
                if (now > t.At + 1440) { ReleaseReturnInvitation(t); t.Done = true; continue; }
                if (!shop.Sim.IsOpen) continue;
                var reservedPerson = CityPersonState(t.Message);
                if (reservedPerson?.VisitId != t.Id) { t.Done = true; continue; }
                var person = CityPersonState(t.Message); if (PlanCityRoute(person, shop.Place.Id, now) == null) continue;
                if (t.PartId == null) shop.Sim.ArriveReturningCustomer(t.Message);
                else { var item = EventShelfProducts(shop).FirstOrDefault(p => p.Id == t.PartId); if (item == null) { ReleaseReturnInvitation(t); t.Done = true; continue; } shop.Sim.ArriveReferral(item.Part, item.Part == null ? item.Id : null, t.Paid, false, t.Message); }
                t.Done = true;
            }
        }
        private void ReleaseReturnInvitation(ShopEventTask t)
        {
            if (t.Kind != "return-customer") return;
            var p = CityPersonState(t.Message);
            if (p?.VisitId == t.Id) { p.VisitId = null; p.Task = CityPersonTask.Returning; }
        }
        private void SaveFinanceBatch(SaveData d)
        { d.eventMembers = EventMembers; d.eventFlashSales = _eventFlashSales.Select(f => f.Copy()).ToArray(); d.eventFlashReservations = _eventFlashReservations.Select(r => r.Copy()).ToArray(); d.eventCoupon = _eventCoupon?.Copy(); }
        private void RestoreFinanceBatch(SaveData d)
        {
            _eventMembers.Clear(); _eventMembers.AddRange((d.eventMembers ?? Array.Empty<EventMember>()).Select(m => m.Copy()));
            var recentSales = _eventPaidReceipts.Where(receipt => !string.IsNullOrEmpty(receipt.PersonId))
                .GroupBy(receipt => (receipt.ShopId, receipt.SignedDay, receipt.PersonId))
                .ToDictionary(group => group.Key, group => group.Max(receipt => receipt.Day));
            foreach (var member in _eventMembers)
                if (recentSales.TryGetValue((member.ShopId, member.SignedDay, member.PersonId), out int lastSale))
                    member.LastMemberVisitDay = Math.Max(member.LastMemberVisitDay, lastSale);
            _eventFlashSales.Clear(); _eventFlashSales.AddRange((d.eventFlashSales ?? Array.Empty<EventFlashSale>()).Select(f => f.Copy()));
            _eventFlashReservations.Clear(); _eventFlashReservations.AddRange((d.eventFlashReservations ?? Array.Empty<EventFlashReservation>()).Select(r => r.Copy()));
            _eventCoupon = d.eventCoupon?.Copy();
            // City visit restoration clears claims without an active browsing customer.
            // Reinstate pending invitations only after normal customers have been restored.
            foreach (var t in _shopEventTasks.Where(t => t.Kind == "return-customer" && !t.Done))
            {
                var p = CityPersonState(t.Message);
                if (p != null && p.VisitId == null && TaskShop(t) != null && Clock.Now.TotalMinutes <= t.At + 1440)
                { p.VisitId = t.Id; p.Task = CityPersonTask.Shopping; }
                else t.Done = true;
            }
        }
    }
    public sealed partial class SaveData { public EventMember[] eventMembers; public EventFlashSale[] eventFlashSales; public EventFlashReservation[] eventFlashReservations; public EventPurchaseCoupon eventCoupon; }
}
