using System;
using System.Collections.Generic;
using System.Linq;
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
    [Serializable] public sealed class ShopEventTask
    {
        public string Id, Kind, ShopId, RetailKind, PartId, Status, Before, Message;
        public int SignedDay, Remaining, OrderId, DecorationCount;
        public long At, Paid, LastMinute;
        public bool Started, Done;
        public bool HasComplaintDetails, ComplaintInvestigated, ComplaintVerified;
        public int ComplaintCase;
        public long ComplaintCompensation;
        public string ComplaintReceiptKey, ComplaintProduct;
        public bool AuditDelegated, AuditHasStart, AuditReportReady;
        public bool AuditDeferred, AuditWillFail, AuditSettlementRecorded;
        public int AuditInsightBefore, AuditInsightGain;
        public ShopAuditSnapshot AuditStart, AuditEnd;
        public bool ComplaintVerificationPending => Kind == "complaint" && Status == "核实中" && !Done;
        public ShopEventTask Copy() => (ShopEventTask)MemberwiseClone();
    }
    [Serializable] public struct ShopAuditSnapshot
    {
        public int Parts, Goods, UsedGoods, WaitingCustomers, Sales;
        public double RiceKg;
        public long SalesCents;
    }
    public enum ShopCatResponse { Legacy, Waiting, Water, GuideAway, Observe }
    [Serializable] public sealed class ShopCatVisit
    {
        public string ShopId;
        public long Until, RespondedAt;
        public bool Water;
        public ShopCatResponse Response;
        public ShopCatVisit Copy() => (ShopCatVisit)MemberwiseClone();
    }
    public sealed partial class GameSession
    {
        public const string SignHelpActivityId = "social_85";
        public const string ComplaintResultTitle = "售后处理结果";
        internal const string ShopCatEventId = "shop_cat_visitor";
        private const int CatEncounterMinutes = 4 * 60, CatWaterMinutes = 60, CatGuideMinutes = 20, CatRestMinutes = 40;
        private const int CatWaterErrandMinutes = 5, CatWaterMood = 3;
        private const int ComplaintVerificationMinutes = 3 * 60;
        private const int SelfAuditMinutes = 60;
        private const double DeferredAuditSuccessChance = .5;

        private readonly List<ShopEventTask> _shopEventTasks = new List<ShopEventTask>();
        private readonly HashSet<int> _eventDelayedOrders = new HashSet<int>();
        private ShopCatVisit _shopCat;
        private int _shopEventSequence;
        private bool ActiveShopCat => _shopCat != null && _shopCat.Until > Clock.Now.TotalMinutes && ShopAt(_shopCat.ShopId) != null;
        public ShopCatVisit EventCat => ActiveShopCat ? _shopCat.Copy() : null;
        public bool ShopCatAwaitingChoice => ActiveShopCat && _shopCat.Response == ShopCatResponse.Waiting;
        public ShopEventTask[] ShopEventTasks => _shopEventTasks.Where(t => !t.Done).Select(t => t.Copy()).ToArray();
        public (bool Audit, bool Disinfect) ActiveShopMaintenance
        {
            get
            {
                if (!InPlayerShop || CurrentPlace == null || IsWorking || _sleeping || CityActivityExclusive || IsGameOver)
                    return default;
                string placeId = CurrentPlace.Id;
                bool audit = false, disinfect = false;
                foreach (var task in _shopEventTasks)
                    if (task.ShopId == placeId && task.Kind == "audit" && task.Started && !task.Done &&
                        !task.AuditDelegated && task.Remaining > 0 && TaskShop(task) != null)
                    {
                        audit = true;
                        break;
                    }
                foreach (var task in _lifeTasks)
                    if (task.Place == placeId && task.Kind == "disinfect" && task.Started && !task.Done && task.Remaining > 0)
                    {
                        disinfect = LifeOpen(placeId);
                        break;
                    }
                return (audit, disinfect);
            }
        }

        public ShopEventTask[] CompletedShopEventTasks => _shopEventTasks.Where(t => t.Done && (t.Kind switch
        {
            "sample" => t.Status is "已买下" or "已归还",
            "self-display" => t.Status == "已完成",
            "bank" => t.Started && t.Remaining <= 0,
            "complaint" => t.Status == "已处理",
            "design" => t.Started && t.Remaining == 0 && t.Message != null,
            "audit" => t.AuditReportReady || t.Status == "未查清" || t.Started && t.Remaining == 0 && t.Message != null,
            _ => false
        })).Select(t => t.Copy()).ToArray();
        private OwnedShop ShopBatchShop() => MyShops.Where(s => !IsDedicatedVenue(s.Place) && !s.Sim.NotFitted)
            .OrderBy(s => s.Place == (CurrentPlace ?? NearbyPlace) ? 0 : 1).FirstOrDefault();
        private OwnedShop TaskShop(ShopEventTask t)
        {
            var shop = ShopAt(t.ShopId);
            return shop?.RetailKind == t.RetailKind && (shop.Lease?.SignedDay ?? -1) == t.SignedDay ? shop : null;
        }
        private ShopEventTask AddShopTask(string kind, OwnedShop shop, int minutes = 0)
        {
            var t = new ShopEventTask { Id = "shop-event:" + (++_shopEventSequence), Kind = kind, ShopId = shop.Place.Id,
                RetailKind = shop.RetailKind, SignedDay = shop.Lease?.SignedDay ?? -1, Remaining = minutes, Status = "待处理", LastMinute = Clock.Now.TotalMinutes };
            _shopEventTasks.Add(t); return t;
        }
        private bool HasShopTask(string kind, OwnedShop shop) => _shopEventTasks.Any(t => !t.Done && t.Kind == kind && t.ShopId == shop.Place.Id);
        internal bool CanOfferShopBatch(int number) => number switch {
            81 => Online.Pending.Any(o => !o.ToHome && !_eventDelayedOrders.Contains(o.Id) && o.TotalCents > 0),
            82 => EventPromotion() != null,
            83 => !ActiveShopCat && ShopBatchShop() is OwnedShop catShop && (CurrentPlace ?? NearbyPlace) == catShop.Place,
            84 => IsMet("zhou") && MyShops.Any(s => s.RetailKind == "computer" && !s.Sim.NotFitted && !HasShopTask("sample", s)),
            85 => IsMet(Npcs.Jie) && CityPersonState(Npcs.Jie)?.WorkPlaceId is string phoneStore
                && City.HasPlace(phoneStore) && City.GetPlace(phoneStore).Business == PhoneBusiness
                && !_cityActivities.Any(a => a.Active && a.DefinitionId == SignHelpActivityId),
            86 => ComplaintReceipt() != null,
            87 => FindReferralShop(1) != null,
            88 => ShopBatchShop() is OwnedShop display && !HasShopTask("design", display) && !HasShopTask("self-display", display) && display.Layout.Any(p => IsDisplayDecoration(p.Id)),
            89 => ShopBatchShop() is OwnedShop audit && !HasShopTask("audit", audit),
            90 => CityAirTemperature >= 30 && ShopBatchShop() != null,
            _ => false };
        private static bool IsDisplayDecoration(string id) => id is "shop_plant" or "plant" or "shop_poster" or "poster";

        private bool SpawnShopCatVisit()
        {
            if (!CanOfferShopBatch(83)) return false;
            var shop = ShopBatchShop();
            _shopCat = new ShopCatVisit
            {
                ShopId = shop.Place.Id,
                Until = Clock.Now.TotalMinutes + CatEncounterMinutes,
                Response = ShopCatResponse.Waiting
            };
            SayFormatted($"{ShopTitle(shop, NoticeRenderer)}门外来了只小猫。走近后按 F 查看。");
            return true;
        }

        public bool OpenShopCatVisit()
        {
            if (!ShopCatAwaitingChoice || CurrentPlace != null || Trip != null || CityActivityExclusive
                || PendingEvent != null || IsGameOver) return false;
            var shop = ShopAt(_shopCat.ShopId);
            if (Dist(PlayerPosition, DoorOf(shop.Place)) > EnterRadius) return false;

            EventChoice Respond(string label, FormattableString preview, ShopCatResponse response)
            {
                var choice = Choose(label, _ => ResolveShopCatVisit(response));
                choice.OutcomePreview = preview;
                return choice;
            }

            var template = EventCatalog.All.First(e => e.Id == ShopCatEventId);
            double moodGain = Math.Clamp(100 - Player.Mood, 0, CatWaterMood);
            var scene = FormattedShopEventScene(template, shop, $"一只小猫在{ShopTitle(shop, NoticeRenderer)}门外的墙边歇脚。",
                Respond("放碗水", $"耗时 {CatWaterErrandMinutes} 分钟 · 心情 +{moodGain:0.#} · 小猫会再停留 {CatWaterMinutes} 分钟", ShopCatResponse.Water),
                Respond("轻轻引开", $"小猫会沿人行道走开，约 {CatGuideMinutes} 分钟后离开", ShopCatResponse.GuideAway),
                Respond("先不打扰", $"让小猫在原地歇 {CatRestMinutes} 分钟，不耗时间", ShopCatResponse.Observe));
            PendingEvent = scene;
            EventRaised?.Invoke(scene);
            return true;
        }

        private string ResolveShopCatVisit(ShopCatResponse response)
        {
            if (!ShopCatAwaitingChoice) return "小猫已经离开了。";
            var visit = _shopCat;
            long now = Clock.Now.TotalMinutes;
            visit.Response = response;
            visit.RespondedAt = now;
            switch (response)
            {
                case ShopCatResponse.Water:
                    visit.Water = true;
                    visit.Until = now + CatWaterErrandMinutes + CatWaterMinutes;
                    Player.Mood = Math.Min(100, Player.Mood + CatWaterMood);
                    AdvanceClock(CatWaterErrandMinutes);
                    return "你把水放在门外。小猫低头喝了几口，留在水碗旁歇脚。";
                case ShopCatResponse.GuideAway:
                    visit.Until = now + CatGuideMinutes;
                    return "你让出一条路，小猫从墙边起身，沿人行道慢慢走开。";
                default:
                    visit.Until = now + CatRestMinutes;
                    return "你从旁边走过，小猫留在墙边歇脚。";
            }
        }

        private EventDef BindShopBatch(EventDef template, int number, int? district = null)
        {
            if (!CanOfferShopBatch(number)) return null;
            if (number == 81) return BindDeliveryException(template);
            if (number == 82) return BindPriceWar(template, district);
            if (number == 84) return BindSupplierSample(template);
            if (number == 85) return BindSignHelp(template);
            if (number == 86) return BindReceiptComplaint(template);
            if (number == 87) return BindStudentOrderQuote(template);
            var shop = ShopBatchShop();
            if (number == 88)
                return FormattedShopEventScene(template, shop, $"{ShopTitle(shop)}的陈列可以换个摆法。调整摆设沿用当天歇业装修规则。",
                    Choose("自己调整", _ => { var t = AddShopTask("self-display", shop); t.Before = LayoutStamp(shop); return "已记下当前陈列。到店从经营待办打开装修，实际调整后才算完成。"; }),
                    Choose("请设计师 · ¥1,500 / 30分钟", _ => { AddShopTask("design", shop, 30); return "已预约，到店从经营待办开始，届时歇业装修并支付¥1,500。"; }),
                    Choose("暂不改", _ => "保持当前陈列。"));
            if (number == 89) return BindInventoryAudit(template, shop);
            var choices = new List<EventChoice>();
            if (HasSeasonalAircon(shop.Place.Id)) choices.Add(Choose("已有空调，照常营业", _ => "空调正在调节室温，店里照常接待。"));
            else
            {
                var onlinePrice = OnlinePrice(ParcelKind.Furniture, FurnitureCatalog.AirConditioner);
                FormattableString specs = $"空调网购价 {onlinePrice}。装在店里后客流 +{FurnitureCatalog.AirConditionerTrafficBonus * 100:0}%，多台不叠加。";
                var aircon = ViewEventDetails("查看空调规格", specs.ToString());
                aircon.DetailsTemplate = specs;
                choices.Add(aircon);
                choices.Add(Choose("记下空调采购", _ =>
                {
                    Flags.Add("shop-event:aircon:" + shop.Place.Id);
                    return "已记下空调采购，可从经营待办打开家具采购。";
                }));
            }
            bool eveningHours = Enumerable.Range(1080, 300).Any(m => shop.Sim.InHours(new GameTimestamp(Clock.Today.TotalDays * 1440L + m)));
            choices.Add(Choose("晚间宣传 · ¥1,000", s => {
                if (!eveningHours) return "本店没有晚间营业时段，未投放或扣款。";
                if (!s.Ledger.TryDebit(s.Clock.Today, "晚间宣传", Money.FromYuan(1000), ShopTitle(shop), LedgerAttribution.ForShop(shop.Place.Id))) return "现金不足，未投放。";
                var t = AddShopTask("evening", shop); t.Started = true; t.At = Clock.Today.TotalDays * 1440L + 18 * 60;
                if (t.At <= Clock.Now.TotalMinutes) t.At = Clock.Now.TotalMinutes + 1;
                return "已安排晚间宣传，18点后营业时带来潜在顾客，成交仍取决于实际商品。";
            }, s => eveningHours && s.Ledger.CanAfford(Money.FromYuan(1000)), "需要晚间营业时段和¥1,000预算"));
            choices.Add(Choose("照常营业", _ => "保持当前营业安排，不额外扣费。"));
            return FormattedShopEventScene(template, shop, $"{ShopTitle(shop)}外面已经{CityAirTemperature:0}℃。装了空调的店里会凉快些。", choices.ToArray());
        }
        private EventDef BindDeliveryException(EventDef template)
        {
            var order = Online.Pending.First(o => !o.ToHome && !_eventDelayedOrders.Contains(o.Id) && o.TotalCents > 0);
            string Process(string mode)
            {
                if (!Online.Pending.Contains(order) || !_eventDelayedOrders.Add(order.Id)) return "订单已到货或已处理。";
                long at = (mode == "claim" ? Clock.Now.TotalMinutes : Math.Max(order.DeliverAtMinute, Clock.Now.TotalMinutes)) + (mode == "search" ? 180 : 2880);
                var record = _cityProcurementOrders.FirstOrDefault(r => r.OnlineOrderId == order.Id);
                if (mode == "claim")
                {
                    Online.CancelPending(order.Id);
                    foreach (var claim in _cityProcurementClaims.Where(c => c.OrderId == "online-order:" + order.Id))
                    { claim.State = ProcurementClaimState.Released; claim.Count = 0; claim.Reason = "已取消投递申请赔付"; }
                    var t = new ShopEventTask { Id = "delivery-claim:" + order.Id, Kind = "claim", OrderId = order.Id, At = at,
                        Paid = order.TotalCents, ShopId = order.ShopId, Started = true, Status = "赔付处理中" }; _shopEventTasks.Add(t);
                    if (record != null) { record.State = "赔付处理中"; record.DeliveryAt = at; }
                    return PresentText(NoticeRenderer, (FormattableString)$"已取消这笔货的投递，两天后按实付{Money.FromCents(order.TotalCents)}赔付，不再收到货物。");
                }
                order.DeliverAtMinute = at;
                if (record != null) { record.DeliveryAt = at; record.State = "查件中"; }
                return mode == "search" ? "已申请查件，原预计到货时间延后三小时，仍按原订单收货。" : "已等待物流处理，原预计到货时间延后两天。";
            }
            return FormattedShopEventScene(template, ShopAt(order.ShopId), $"网购订单#{order.Id}的包裹在中转站没扫到。你当时付了{Money.FromCents(order.TotalCents)}。可以先查件，也可以取消投递申请赔付。",
                Choose("等物流处理 · 延后两天", _ => Process("wait")), Choose("申请查件 · 延后三小时", _ => Process("search")), Choose("取消投递并索赔", _ => Process("claim")));
        }
        private EventDef BindSupplierSample(EventDef template)
        {
            var shop = MyShops.First(s => s.RetailKind == "computer" && !s.Sim.NotFitted && !HasShopTask("sample", s));
            var part = PartCatalog.Get("gpu1"); var price = Market.PriceOf(part);
            FormattableString copy = $"周维成愿借一件{part.Name}给{ShopTitle(shop)}试用。次日10点送店，试完可归还或按{price}买下。";
            var scene = EventScene(template, copy.ToString(),
                Choose("收一件试用样品", _ => { var t = AddShopTask("sample", shop); t.PartId = part.Id; t.Paid = price.Cents; t.At = GameTimestamp.From(Clock.Today.AddDays(1), 600).TotalMinutes; t.Status = "在途"; return "样品已安排送店，借用品单独记录，不能当库存卖掉。"; }),
                Choose("这次不需要", _ => "你婉拒了，不扣交情。"));
            scene.BodyTemplate = copy;
            return scene;
        }
        private EventDef BindSignHelp(EventDef template)
        {
            string venue = CityPersonState(Npcs.Jie).WorkPlaceId;
            string person = CityPerson(Npcs.Jie)?.Name ?? Npcs.Get(Npcs.Jie).Name;
            string store = City.GetPlace(venue).Name;
            long now = SuggestCityActivityStartAt(SignHelpActivityId, Npcs.Jie, 0, venue);
            long next = SuggestCityActivityStartAt(SignHelpActivityId, Npcs.Jie, Clock.Today.AddDays(1).TotalDays * 1440L + 540, venue);
            EventChoice Offer(string text, long start) => ChooseFormatted($"{text} · {new GameTimestamp(start)}", s => {
                var a = s.ScheduleCityActivityAt(SignHelpActivityId, new[] { Npcs.Jie }, start, false, "sign-help:" + s._nextCityActivity, venue);
                if (a == null) return "日程有变，未预约。";
                a.HostId = Npcs.Jie;
                return PresentText(s.NoticeRenderer, (FormattableString)$"已加入日程。到{store}后点「开始帮忙」，一起换招牌，耗时 {a.Duration} 分钟。");
            }, s => start > s.Clock.Now.TotalMinutes && s.CityActivityBlockerAt(SignHelpActivityId, new[] { Npcs.Jie }, start, false, venue) == null, "暂无合适时段");
            FormattableString copy = $"{person}想换{store}门口的招牌，请你过去搭把手。";
            var scene = EventScene(template, copy.ToString(),
                Offer("约最近时段", now), Offer("约明天帮忙", next), Choose("这次不方便", _ => "你婉拒了，不扣交情。"));
            scene.BodyTemplate = copy;
            return scene;
        }

        public CityActivity SignHelpAt(Place place) => place == null ? null :
            _cityActivities.FirstOrDefault(a => a.Active && a.DefinitionId == SignHelpActivityId && a.VenueId == place.Id);

        public string SignHelpStartBlocker()
        {
            var activity = SignHelpAt(CurrentPlace);
            if (activity == null) return "请在约定时间到手机店帮忙";
            if (activity.State == CityActivityPhase.Running) return "正在一起换招牌";
            long offset = Clock.Now.TotalMinutes - activity.ScheduledStart;
            if (offset < -CityArrivalWindowMinutes) return "还没到约定时段";
            if (offset > CityArrivalWindowMinutes) return "已超过约定的到场时间";
            if (!activity.RendezvousReady) return "等唐俊杰到场后开始";
            return VenueServiceBlocker(SignHelpActivityId, 0, activity.Id);
        }

        public bool StartSignHelp()
        {
            var activity = SignHelpAt(CurrentPlace);
            if (activity == null) return Fail("请在约定时间到手机店帮忙");
            PrepareVenueCompanions(CurrentPlace, activity.Id);
            if (SignHelpStartBlocker() is string reason) return Fail(reason);
            activity.ServiceChoice = 0;
            activity.ServiceConfirmed = true;
            TickCityActivities(Clock.Now.TotalMinutes);
            return activity.State == CityActivityPhase.Running;
        }

        private CityActivity ActiveSignHelp(string id)
        {
            var activity = RunningCityActivity;
            return activity != null && activity.Id == id && activity.DefinitionId == SignHelpActivityId
                && CurrentPlace?.Id == activity.VenueId && CitySamePlace(Npcs.Jie)
                && !_sleeping && !IsWorking && !IsGameOver ? activity : null;
        }

        public bool RemoveSignHelpFastener(string id, bool left)
        {
            var activity = ActiveSignHelp(id);
            int fastener = left ? 1 : 2;
            if (activity == null || (activity.SignHelpRemovedFasteners & fastener) != 0) return false;
            activity.SignHelpRemovedFasteners |= fastener;
            if (activity.SignHelpRemovedFasteners == 3) activity.SignHelpTilt = 2;
            return true;
        }

        public bool AdjustSignHelpTilt(string id, bool raiseLeft)
        {
            var activity = ActiveSignHelp(id);
            if (activity == null || activity.SignHelpRemovedFasteners != 3 || activity.SignHelpSecured) return false;
            int tilt = Math.Max(-3, Math.Min(3, activity.SignHelpTilt + (raiseLeft ? -1 : 1)));
            if (activity.SignHelpTilt == tilt) return false;
            activity.SignHelpTilt = tilt;
            return true;
        }

        public bool SecureSignHelp(string id)
        {
            var activity = ActiveSignHelp(id);
            if (activity == null || activity.SignHelpRemovedFasteners != 3 || activity.SignHelpTilt != 0 || activity.SignHelpSecured)
                return false;
            activity.SignHelpSecured = true;
            return true;
        }

        public bool FinishSignHelp(string id)
        {
            var activity = ActiveSignHelp(id);
            return activity?.SignHelpSecured == true && SettleManualActivity(activity, activity.Duration,
                CityActivityPhase.Completed, CityActivityService(activity).EndText);
        }

        private EventPaidReceipt ComplaintReceipt() => _eventPaidReceipts.FirstOrDefault(r =>
            !r.BadReview && r.PaidCents > 0 && r.Day >= Clock.Today.TotalDays - 7 && ReceiptShop(r) != null);

        private Money ComplaintPaidTotal(EventPaidReceipt receipt)
        {
            var paid = Money.FromCents(receipt.PaidCents);
            if (receipt.RetailKind != "restaurant") return paid;

            // Meal receipts record the dish. The add-on is a separate ledger entry for the same table order.
            string receiptPrefix = $"{receipt.ShopId}:{receipt.SignedDay}:{receipt.RetailKind}:{receipt.Day}:meal:";
            if (receipt.Key?.StartsWith(receiptPrefix, StringComparison.Ordinal) != true) return paid;
            string orderId = receipt.Key.Substring(receiptPrefix.Length);
            string drinkPrefix = "meal:" + receipt.ShopId + ":";
            string drinkSuffix = ":" + orderId + ":drink";
            string legacyDrinkId = "meal" + drinkSuffix;
            var drink = Ledger.Entries.LastOrDefault(entry =>
                entry.ShopId == receipt.ShopId && entry.Date.TotalDays == receipt.Day && entry.Amount.IsPositive
                && entry.SourceEventId is string source && (source == legacyDrinkId
                    || (source.StartsWith(drinkPrefix, StringComparison.Ordinal) && source.EndsWith(drinkSuffix, StringComparison.Ordinal))));
            return paid + drink.Amount;
        }

        private EventDef BindReceiptComplaint(EventDef template)
        {
            var receipt = ComplaintReceipt(); var shop = ReceiptShop(receipt);
            Money paid = ComplaintPaidTotal(receipt);
            Money compensation = paid * 2;
            int complaintCase = DrawComplaintCase();
            var message = ComplaintMessage(complaintCase, receipt.Product ?? "本店商品", shop.RetailKind);
            var review = ViewEventDetails("查看顾客留言", message.ToString());
            review.DetailsTemplate = message;
            string Reply(string mode)
            {
                if (receipt.BadReview || ReceiptShop(receipt) != shop) return "这条评价已处理或门店已变化。";
                if (mode == "pay" && !Ledger.TryDebit(Clock.Today, "顾客补偿", compensation, receipt.Product, LedgerAttribution.ForShop(shop.Place.Id))) return "现金不足，尚未补偿。";
                if (mode == "pay") ReverseCompensatedMemberPoints(receipt);
                receipt.BadReview = true;
                var t = AddShopTask("complaint", shop); t.At = Clock.Now.TotalMinutes + 1440; t.Started = true;
                InitializeComplaint(t, receipt, complaintCase);
                t.Paid = mode == "pay" ? compensation.Cents : 0;
                t.Status = "等待顾客回复";
                return mode == "pay" ? PresentText(NoticeRenderer, (FormattableString)$"已支付{compensation}并提交处理说明，明天查看反馈。")
                    : "已联系顾客，明天查看反馈。";
            }
            FormattableString body = $"一位购买过{receipt.Product}的顾客评价体验一般，本单实付{paid}。";
            var scene = ShopIllustratedEvent(template, shop, body.ToString(),
                new EventCgFrame("event_online_review", personId: receipt.PersonId),
                Choose("联系顾客跟进", _ => Reply("ask")), ChooseFormatted($"按实付双倍赔偿 · {compensation}", _ => Reply("pay"), s => s.Ledger.CanAfford(compensation), "现金不足"),
                review, Choose("公开回复", _ => Reply("reply")));
            scene.BodyTemplate = body;
            return scene;
        }

        private int DrawComplaintCase()
        {
            int roll = Random.Next(0, 100);
            return roll < 35 ? 0 : roll < 65 ? 1 : roll < 80 ? 2 : roll < 90 ? 3 : 4;
        }

        private void InitializeComplaint(ShopEventTask task, EventPaidReceipt receipt, int? complaintCase = null)
        {
            task.HasComplaintDetails = true;
            task.ComplaintCase = complaintCase ?? DrawComplaintCase();
            task.ComplaintProduct = receipt?.Product ?? "本店商品";
            task.ComplaintReceiptKey = receipt?.Key;
            task.ComplaintCompensation = receipt != null ? (ComplaintPaidTotal(receipt) * 2).Cents : 20000;
            task.Message = ComplaintMessage(task.ComplaintCase, task.ComplaintProduct, task.RetailKind).ToString();
        }

        private static FormattableString ComplaintMessage(int complaintCase, string product, string retailKind)
        {
            string issue = retailKind switch
            {
                "restaurant" => "收到的餐食有焦糊味，分量也比描述少",
                "models" => "模型配件有破损，开盒时就发现了",
                "clothing" => "衣服有一处开线，试穿时才看见",
                "secondhand" => "旧物的实际成色和介绍不符，有一处瑕疵没有告知",
                "computer" => "买回去的配件反复出故障，无法正常使用",
                _ => "买的用品有破损，拿回去就用不了"
            };
            return complaintCase switch
            {
                0 => $"关于「{product}」，顾客留言「{issue}，请给一个处理办法。」并附上了照片。",
                1 => $"关于「{product}」，顾客留言「和我想的不一样，是不是你们介绍有问题？」暂未说明具体哪里不符。",
                2 => $"关于「{product}」，顾客留言「你们卖的东西都有问题！」附图中的包装和这笔订单有些差异。",
                3 => $"关于「{product}」，顾客私信「给我转钱就删掉差评，否则还会继续发。」并发来了收款要求。",
                _ => $"关于「{product}」，顾客补充「刚才没弄明白，后来按说明试了，东西挺好。你们回复也很及时。」"
            };
        }

        public ShopEventTask PendingComplaint(string id) => _shopEventTasks.FirstOrDefault(t =>
            t.Id == id && t.Kind == "complaint" && !t.Done && t.Status == "待回应" && TaskShop(t) != null)?.Copy();

        public bool IsComplaintVerificationPending(string id) =>
            _shopEventTasks.Any(t => t.Id == id && t.ComplaintVerificationPending);

        public string ComplaintFeedbackCopy(ShopEventTask task, Func<string, FormattableString, string> render)
        {
            if (!task.HasComplaintDetails) return PresentText(render,task.Message);
            var copy = ComplaintMessage(task.ComplaintCase,task.ComplaintProduct,task.RetailKind);
            return task.ComplaintInvestigated
                ? PresentText(render, (FormattableString)$"{copy}\n\n核实结果：{ComplaintFinding(task)}")
                : PresentText(render,copy);
        }

        public EventCgFrame ComplaintFeedbackFrame(ShopEventTask task) => task.ComplaintInvestigated
            ? new EventCgFrame("event_complaint_verification", caption: ShopTitle(TaskShop(task)))
            : ShopIllustration(TaskShop(task), new EventCgFrame("event_phone_message"));

        private double ComplaintReplyChance(OwnedShop shop)
        {
            return Math.Min(.95, .35 + Math.Max(0, EffectiveCharm - 20) * .007
                + Math.Max(0, shop.Sim.ShopReputation - 50) * .008 + Math.Min(.15, shop.Sim.Reputation * .003));
        }

        public EventChoice[] ComplaintChoices(string id)
        {
            var task = _shopEventTasks.FirstOrDefault(t => t.Id == id && t.Kind == "complaint" && !t.Done
                && t.Status == "待回应" && TaskShop(t) != null);
            if (task == null) return Array.Empty<EventChoice>();
            var shop = TaskShop(task);
            if (task.ComplaintCase == 4)
                return new[] {
                    Choose("感谢反馈", s => s.ResolveComplaint(id, "thanks")),
                    Choose("征得同意后转发推荐", s => s.ResolveComplaint(id, "share"))
                };
            var choices = new List<EventChoice>();
            FormattableString evidenceHint = $"核实结果受智力 {Player.Intelligence:0.#}、门店口碑 {shop.Sim.ShopReputation:0.#}、名望 {shop.Sim.Reputation:0.#} 影响";
            FormattableString replyHint = $"沟通成功率受魅力 {EffectiveCharm:0.#}、门店口碑 {shop.Sim.ShopReputation:0.#}、名望 {shop.Sim.Reputation:0.#} 影响";
            if (!task.ComplaintInvestigated)
                choices.Add(ChooseFormatted($"核对订单、照片和沟通记录\n<size=15>{evidenceHint}</size>", s => s.ResolveComplaint(id, "investigate")));
            else if (!task.ComplaintVerified)
                choices.Add(ChooseFormatted($"重新核对记录\n<size=15>{evidenceHint}</size>",
                    s => s.ResolveComplaint(id, "investigate"),
                    s => s.Player.Intelligence >= 50 || shop.Sim.ShopReputation >= 70 || shop.Sim.Reputation >= PersonStanding.Known,
                    "目前还不能进一步核实"));
            choices.Add(ChooseFormatted($"补偿并协商改评 · {Money.FromCents(task.ComplaintCompensation)}",
                s => s.ResolveComplaint(id, "pay"), s => s.Ledger.CanAfford(Money.FromCents(task.ComplaintCompensation)), "现金不足"));
            choices.Add(ChooseFormatted($"沟通澄清，争取改评或删评\n<size=15>{replyHint}</size>", s => s.ResolveComplaint(id, "reply")));
            bool evidence = task.ComplaintInvestigated && task.ComplaintVerified;
            choices.Add(Choose(evidence ? "提交核实记录，公开说明或申诉" : "公开说明或申诉 · 先核实证据",
                s => s.ResolveComplaint(id, "evidence"), _ => evidence, "请先核对记录，确认事实"));
            choices.Add(Choose("保留评价，结束处理", s => s.ResolveComplaint(id, "ignore")));
            return choices.ToArray();
        }

        public string ResolveComplaint(string id, string action)
        {
            var task = _shopEventTasks.FirstOrDefault(t => t.Id == id && t.Kind == "complaint" && !t.Done && t.Status == "待回应");
            var shop = task == null ? null : TaskShop(task);
            if (shop == null) return "这条反馈已处理或原门店已变化。";
            if (action == "investigate")
            {
                if (task.ComplaintInvestigated && task.ComplaintVerified) return ComplaintFeedbackCopy(task,NoticeRenderer);
                task.Status = "核实中";
                task.At = Clock.Now.TotalMinutes + ComplaintVerificationMinutes;
                return "已开始核对订单和照片，3 个游戏小时后会收到核实结果。";
            }

            double reputation = 0, fame = 0;
            int visitors = 0;
            string outcome;
            if (action == "pay")
            {
                var compensation = Money.FromCents(task.ComplaintCompensation);
                if (!Ledger.TryDebit(Clock.Today, "顾客补偿", compensation, task.ComplaintProduct, LedgerAttribution.ForShop(shop.Place.Id, task.Id, "售后补偿")))
                    return "现金不足，补偿尚未支付，可以选择其他处理方式。";
                task.Paid += compensation.Cents;
                var receipt = _eventPaidReceipts.FirstOrDefault(r => r.Key == task.ComplaintReceiptKey);
                if (receipt != null) ReverseCompensatedMemberPoints(receipt);
                outcome = PaidComplaintOutcome(task, out reputation);
            }
            else if (action == "evidence")
            {
                if (!task.ComplaintInvestigated || !task.ComplaintVerified) return "请先核对记录，确认事实后再提交。";
                if (task.ComplaintCase == 0)
                {
                    reputation = -1;
                    outcome = "你公开了核实记录，并承认售前说明有遗漏。顾客保留了差评，提醒其他人留意同样的问题。";
                }
                else
                {
                    reputation = 2; fame = .5; visitors = 2;
                    outcome = task.ComplaintCase == 1 ? "你把规格和使用说明讲清楚，对方承认误会，更新了评价，还称赞你解释耐心。"
                        : "你提交了完整订单和沟通证据，平台撤下了不实评价。围观顾客认可你的说明，有人决定到店看看。";
                }
            }
            else if (action == "reply")
            {
                if (Random.Chance(ComplaintReplyChance(shop)))
                {
                    reputation = 1;
                    if (task.ComplaintCase == 0) outcome = "你承认了说明不周，并耐心回应问题。顾客接受道歉，把评价改为「售后有回应，但商品问题需要改进」。";
                    else { fame = .2; visitors = 1; outcome = "你把订单和处理经过解释清楚，对方同意撤下争议评价，并认可你的回应态度。"; }
                }
                else { reputation = -.5; outcome = "这次沟通没能谈拢，对方保留原评价。围观顾客仍有疑虑。"; }
            }
            else if ((action is "thanks" or "share") && task.ComplaintCase == 4)
            {
                reputation = action == "share" ? 1.5 : 1;
                visitors = action == "share" ? 2 : 0;
                outcome = action == "share" ? "顾客同意你转发这条推荐，愿意把购物经历分享给朋友。" : "你感谢了这条具体反馈，顾客认可这次沟通，保留了推荐。";
            }
            else if (action == "ignore")
            {
                reputation = task.ComplaintCase == 0 ? -2 : -.5;
                outcome = "你结束了跟进，原评价保留。未解决的争议让部分顾客仍有顾虑。";
            }
            else return "请选择当前可用的处理方式。";

            return CustomerFeedbackCopy(FinishComplaint(task, shop, outcome, reputation, fame, visitors), NoticeRenderer);
        }

        private void FinishComplaintVerification(ShopEventTask task, OwnedShop shop)
        {
            task.ComplaintInvestigated = true;
            task.ComplaintVerified = task.ComplaintCase == 0 || Player.Intelligence >= 50
                || shop.Sim.ShopReputation >= 70 || shop.Sim.Reputation >= PersonStanding.Known;
            task.Message = ComplaintFeedbackCopy(task,null);
        }

        private static string ComplaintFinding(ShopEventTask task) =>
            task.ComplaintVerified ? task.ComplaintCase switch
            {
                0 => "照片与本单商品相符，售前说明遗漏了问题。此次投诉属实。",
                1 => "商品与订单说明一致，对方误解了适用方式或规格。",
                2 => "附图与本单的商品、包装记录不符，这条指控缺乏事实依据。",
                3 => "订单和交付记录一致，私信明确要求付钱删评，已保留索款证据。",
                _ => "对方确认商品正常，对售后回应表示满意。"
            } : "已找到订单，现有照片仍无法确认争议。";

        private string PaidComplaintOutcome(ShopEventTask task, out double reputation)
        {
            if (task.ComplaintCase == 3)
            {
                reputation = -1;
                return "对方收下补偿后仍未删评，又提出了新的索款要求。你结束了本次付款协商，差评仍保留。";
            }
            reputation = task.ComplaintCase == 0 ? .5 : 1;
            return task.ComplaintCase == 0
                ? "顾客确认收到补偿，把差评更新为「商品有问题，店家已赔偿并回应」。原问题仍记在评价中。"
                : "顾客确认收到补偿，撤下争议评价，并表示本次沟通已结束。";
        }

        public string CustomerFeedbackCopy(CustomerEventFeedback feedback, Func<string, FormattableString, string> render)
        {
            var shop = ShopAt(feedback.ShopId);
            if (feedback.RefundCents > 0 && shop != null)
            {
                var refund = Money.FromCents(feedback.RefundCents);
                var name = ShopTitle(shop,render);
                return feedback.Title == "顾客已取回找零"
                    ? PresentText(render,(FormattableString)$"{name}已补还顾客找零 {-refund}，待退款已结清。")
                    : PresentText(render,(FormattableString)$"{name}的顾客因少找零钱提出投诉，门店口碑 −2。仍需退还 {refund}。");
            }
            if (feedback.Outcome == null) return PresentText(render,feedback.Body);
            var text = PresentText(render,(FormattableString)$"{feedback.Outcome}\n本次累计补偿 {-Money.FromCents(feedback.PaidCents)} · 门店口碑 {feedback.Reputation:+0.#;-0.#;0} · 名望 {feedback.Fame:+0.#;-0.#;0}");
            if (feedback.Visitors > 0)
                text += "\n" + PresentText(render,(FormattableString)$"明天起有 {feedback.Visitors} 位潜在顾客在营业时到店。");
            return shop == null ? text : ShopTitle(shop,render) + "\n" + text;
        }

        private CustomerEventFeedback FinishComplaint(ShopEventTask task, OwnedShop shop, string outcome, double reputation, double fame = 0, int visitors = 0)
        {
            task.Done = true;
            task.Status = "已处理";
            shop.Sim.AdjustShopReputation(reputation);
            if (fame != 0) shop.Sim.Reputation += fame;
            if (visitors > 0)
                _flyerCampaigns.Add(new FlyerCampaign { ShopId = shop.Place.Id, RetailKind = shop.RetailKind,
                    StartDay = Clock.Today.TotalDays + 1, Remaining = visitors, NextVisit = (Clock.Today.TotalDays + 1) * 1440L });
            string result = outcome + $"\n本次累计补偿 {-Money.FromCents(task.Paid)} · 门店口碑 {reputation:+0.#;-0.#;0} · 名望 {fame:+0.#;-0.#;0}"
                + (visitors > 0 ? $"\n明天起有 {visitors} 位潜在顾客在营业时到店。" : "");
            task.Message += "\n\n" + result;
            return new CustomerEventFeedback { Title = ComplaintResultTitle, Body = ShopTitle(shop) + "\n" + result,
                ShopId = shop.Place.Id, Outcome = outcome, PaidCents = task.Paid, Reputation = reputation, Fame = fame, Visitors = visitors };
        }
        private EventDef BindStudentOrderQuote(EventDef template)
        {
            var shop = FindReferralShop(1); var choices = new List<EventChoice>(); string key = "student:" + Clock.Now.TotalMinutes + ":" + shop.Place.Id;
            void Offer(string label, int count, int basis)
            {
                var quote = QuoteIndustryReferral(shop, count); if (quote == null) return;
                quote.Id = key + ":" + count; quote.Client = "学生团购"; quote.CommunityOrder = true; quote.PriceBasisPoints = basis;
                choices.Add(ChooseFormatted($"{label} · {quote.ProductName} ×{count} · {quote.Total}", _ => {
                    if (ReferralShopFor(quote) != shop || _cityReferrals.Any(o => o.Id.StartsWith(key, StringComparison.Ordinal))) return "订单已处理或门店已变化。";
                    if (_cityReferrals.Any(o => o.ShopId == shop.Place.Id && o.Count == count && !o.Settled)) return "请先处理同类待交订单。";
                    _cityReferrals.Add(quote); return "已记录报价，请在门店订单确认接单并实际交货，当前没有收入。";
                }));
            }
            Offer("学生价九五折", 1, 9500); Offer("三件起九折", 3, 9000); Offer("按原价", 1, 10000);
            choices.Add(Choose("这次不接", _ => "本次没有订单或钱款变动。"));
            return FormattedShopEventScene(template, shop, $"几位学生向{ShopTitle(shop)}询价。按实际商品和数量报价，交付后才收款。", choices.ToArray());
        }
        private static string LayoutStamp(OwnedShop shop) => string.Join(";", shop.Layout.Where(p => IsDisplayDecoration(p.Id)).OrderBy(p => p.Id).ThenBy(p => p.X).ThenBy(p => p.Z).ThenBy(p => p.Rot)
            .Select(p => p.Id + ":" + p.X.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ":" + p.Z.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ":" + p.Rot));
        private EventDef BindInventoryAudit(EventDef template, OwnedShop shop)
        {
            string shopId = shop.Place.Id, kind = shop.RetailKind;
            string shopName = ShopTitle(shop, NoticeRenderer);
            string street = City.StreetName(shop.Place.StreetId);
            int signedDay = shop.Lease?.SignedDay ?? -1;
            bool CanSchedule() => ShopAt(shopId) == shop && shop.RetailKind == kind
                && (shop.Lease?.SignedDay ?? -1) == signedDay && !HasShopTask("audit", shop);
            FormattableString immediate = CurrentPlace == shop.Place
                ? (FormattableString)$"在{shopName}立刻盘点 · 暂停营业 {SelfAuditMinutes} 分钟"
                : $"安排到{shopName}盘点 · {SelfAuditMinutes} 分钟";
            return FormattedShopEventScene(template, shop,
                $"盘点地点 · {shopName}（{street}）\n需要亲自到店，可从「经营待办」开始。盘点期间暂停接待，查清可获见识 +1。",
                ChooseFormatted(immediate, _ =>
                {
                    var task = AddShopTask("audit", shop, SelfAuditMinutes);
                    if (CurrentPlace != shop.Place || !StartShopEventTask(task.Id))
                        return PresentText(NoticeRenderer, (FormattableString)$"已加入经营待办。请前往{shopName}（{street}）开始盘点。");
                    Time.SetPaused(false);
                    return null;
                }, _ => CanSchedule(), "门店或待办状态已变化。"),
                ChooseFormatted($"稍后到{shopName}盘点 · {DeferredAuditSuccessChance:0%} 能查清", _ =>
                {
                    var task = AddShopTask("audit", shop, SelfAuditMinutes);
                    task.AuditDeferred = true;
                    task.AuditWillFail = !Random.Chance(DeferredAuditSuccessChance);
                    long now = Clock.Now.TotalMinutes;
                    long close = (long)Clock.Today.TotalDays * GameTimestamp.MinutesPerDay + shop.Sim.CloseMinute;
                    task.At = shop.Sim.AllDay || !shop.Sim.InHours(Clock.Now) ? now + SelfAuditMinutes
                        : close > now ? close : close + GameTimestamp.MinutesPerDay;
                    task.Status = "待盘点";
                    return PresentText(NoticeRenderer, (FormattableString)$"已加入经营待办。最早可在 {new GameTimestamp(task.At)} 到{shopName}（{street}）开始盘点。");
                }, _ => CanSchedule(), "门店或待办状态已变化。"));
        }

        private ShopAuditSnapshot CaptureAudit(OwnedShop shop)
        {
            var receipts = _eventPaidReceipts.Where(r => ReceiptShop(r) == shop && r.Day == Clock.Today.TotalDays).ToArray();
            return new ShopAuditSnapshot
            {
                Parts = shop.Sim.Stock.Lines().Sum(l => l.Count), Goods = shop.Sim.Stock.GoodsLines().Sum(l => l.Value),
                UsedGoods = shop.RetailKind == "secondhand" ? SpecialBusiness(shop.Place.Id).Used.Count(i => i.Owned && !i.Sold) : 0,
                RiceKg = shop.RetailKind == "restaurant" ? KitchenRice(shop) : 0,
                WaitingCustomers = shop.Sim.Queue.Count, Sales = receipts.Length, SalesCents = receipts.Sum(r => r.PaidCents)
            };
        }
        public bool StartShopEventTask(string id)
        {
            var t = _shopEventTasks.FirstOrDefault(x => x.Id == id && !x.Done && !x.Started && !x.AuditDelegated); if (t == null) return false;
            var shop = TaskShop(t);
            if (shop == null || CurrentPlace != shop.Place || Clock.Now.TotalMinutes < t.At) return Fail("请按约定时间到对应门店开始。");
            if (t.Kind == "sample")
            {
                if (t.Status != "已到店") return false;
                t.Remaining = 10; t.Started = true; t.LastMinute = Clock.Now.TotalMinutes; t.Status = "试用中"; return true;
            }
            if (t.Kind is not ("design" or "self-display" or "audit")) return false;
            bool ok = false;
            WithShop(shop, () => {
                if (t.Kind == "design" && !Ledger.CanAfford(Money.FromYuan(1500))) return;
                if (t.Kind is "design" or "self-display")
                { if (!BeginRenovation()) return; }
                if (t.Kind == "design" && !Ledger.TryDebit(Clock.Today, "陈列设计", Money.FromYuan(1500), ShopTitle(shop), LedgerAttribution.ForShop(shop.Place.Id))) return;
                t.Paid = t.Kind == "design" ? 150000 : 0;
                if (t.Kind == "audit") { t.AuditStart = CaptureAudit(shop); t.AuditHasStart = true; }
                else t.Before = LayoutStamp(shop);
                t.DecorationCount = shop.Layout.Count(p => IsDisplayDecoration(p.Id));
                if (t.Kind == "audit") { t.Status = shop.Sim.ForcedClosed ? "原已歇业" : "原营业"; shop.Sim.ForcedClosed = true; }
                shop.Sim.ClearCustomers(); t.Started = true; t.LastMinute = Clock.Now.TotalMinutes; ok = true;
            });
            return ok;
        }
        public bool FinishSupplierSample(string id, bool buy)
        {
            var t = _shopEventTasks.FirstOrDefault(t => t.Id == id && t.Kind == "sample" && !t.Done && t.Status is "已到店" or "已试用");
            var shop = t == null ? null : TaskShop(t);
            if (shop == null || CurrentPlace != shop.Place) return false;
            var part = PartCatalog.Get(t.PartId);
            if (buy)
            {
                double incoming = 0; WithShop(shop, () => incoming = IncomingShopSpace);
                if (shop.Sim.Stock.FreeSpace - incoming < Stock.SpaceOf(part, 1)) return Fail("后仓可用空间不足。");
                if (!Ledger.TryDebit(Clock.Today, "样品买断", Money.FromCents(t.Paid), part.Name, LedgerAttribution.ForShop(shop.Place.Id))) return Fail("现金不足。");
                shop.Sim.Stock.ForceAdd(part, 1);
            }
            if (t.Status == "已试用") AddRelation("zhou", 2);
            t.Done = true; t.Status = buy ? "已买下" : "已归还"; Say("样品" + t.Status + "。"); return true;
        }
        private bool RearrangeForDesigner(OwnedShop shop)
        {
            bool moved = false;
            WithShop(shop, () => {
                for (int i = 0; i < shop.Layout.Count && !moved; i++)
                {
                    var p = shop.Layout[i]; if (!IsDisplayDecoration(p.Id)) continue;
                    foreach (var delta in new[] { (x: .5, z: 0.0), (x: -.5, z: 0.0), (x: 0.0, z: .5), (x: 0.0, z: -.5), (x: 1.0, z: 0.0), (x: -1.0, z: 0.0) })
                    {
                        var at = new PlacedFurniture { Id = p.Id, X = p.X + delta.x, Z = p.Z + delta.z, Rot = p.Rot };
                        if (PlacementError(true, FurnitureCatalog.Get(p.Id), at, i) == null && MoveFurniture(true, i, at)) { moved = true; break; }
                    }
                }
            });
            return moved;
        }
        private void TickShopEventBatch(long now)
        {
            TickFinanceBatch(now);
            foreach (var shop in MyShops.Where(s => HasSeasonalAircon(s.Place.Id))) Flags.Remove("shop-event:aircon:" + shop.Place.Id);
            if (_shopCat != null && now >= _shopCat.Until) _shopCat = null;
            foreach (var t in _shopEventTasks.Where(t => !t.Done).ToArray())
            {
                if (t.Kind is "bank" or "subsidy" or "subsidy-donation" or "return-customer") continue;
                if (t.Kind == "claim")
                {
                    if (now < t.At) continue;
                    Ledger.Credit(Clock.Today, "物流赔付", Money.FromCents(t.Paid), "网购订单#" + t.OrderId, LedgerAttribution.ForShop(t.ShopId));
                    var order = _cityProcurementOrders.FirstOrDefault(r => r.OnlineOrderId == t.OrderId); if (order != null) order.State = "已赔付";
                    t.Done = true; Say("物流赔付到账 +" + Money.FromCents(t.Paid) + "，该订单不再投递。"); continue;
                }
                var shop = TaskShop(t);
                if (shop == null)
                {
                    var changed = ShopAt(t.ShopId);
                    if (t.AuditDelegated && t.Paid > 0)
                    {
                        Ledger.Credit(Clock.Today, "盘点服务退款", Money.FromCents(t.Paid), "原门店已停用", LedgerAttribution.ForShop(t.ShopId));
                        Say("原门店已变更，盘点服务费已退回。");
                    }
                    if (t.Kind == "audit" && t.Started && changed != null && (changed.Lease?.SignedDay ?? -1) == t.SignedDay)
                        changed.Sim.ForcedClosed = t.Status == "原已歇业" || changed.RenovationDay == Clock.Today.TotalDays;
                    if (t.Kind == "design" && t.Paid > 0) Ledger.Credit(Clock.Today, "设计退款", Money.FromCents(t.Paid), "原门店已停用");
                    if (t.Kind == "complaint")
                        QueueCustomerFeedback("售后跟进结束", "原门店的经营状态已变化，这次顾客反馈不再跟进。");
                    t.Done = true; continue;
                }
                if (t.Kind == PaidPromotionTaskKind)
                {
                    t.Done = now >= t.At;
                    continue;
                }
                if (t.AuditDelegated)
                {
                    if (now >= t.At) FinishAudit(t, shop);
                    continue;
                }
                if (t.Kind == "sample" && t.Status == "在途" && now >= t.At) { t.Status = "已到店"; Say("试用样品已送到" + ShopTitle(shop) + "，可在经营待办试用、归还或买下。"); }
                if (t.Kind == "complaint" && now >= t.At)
                {
                    if (t.Status == "待回应") continue;
                    if (!t.HasComplaintDetails)
                    {
                        var receipt = _eventPaidReceipts.FirstOrDefault(r => r.BadReview && ReceiptShop(r) == shop);
                        long legacyPaid = t.Message?.StartsWith("补偿已到账", StringComparison.Ordinal) == true && receipt != null
                            ? (ComplaintPaidTotal(receipt) * 2).Cents : 0;
                        InitializeComplaint(t, receipt);
                        t.Paid = legacyPaid;
                    }
                    if (t.Paid > 0)
                    {
                        string outcome = PaidComplaintOutcome(t, out double reputation);
                        _customerEventFeedback.Enqueue(FinishComplaint(t, shop, outcome, reputation));
                    }
                    else
                    {
                        if (t.ComplaintVerificationPending) FinishComplaintVerification(t, shop);
                        t.Status = "待回应";
                        _customerEventFeedback.Enqueue(new CustomerEventFeedback
                        {
                            Title = "顾客反馈", Body = ShopTitle(shop) + "\n" + t.Message, ComplaintTaskId = t.Id
                        });
                    }
                    continue;
                }
                if (t.Kind == "evening" && now >= t.At && Clock.MinuteOfDay >= 1080 && shop.Sim.IsOpen)
                { _flyerCampaigns.Add(new FlyerCampaign { ShopId = shop.Place.Id, RetailKind = shop.RetailKind, StartDay = Clock.Today.TotalDays, Remaining = 4, NextVisit = now + 1 }); t.Done = true; continue; }
                if (!t.Started) continue;
                if (t.Kind == "audit") shop.Sim.ForcedClosed = true;
                long elapsed = Math.Max(0, Math.Min(1, now - t.LastMinute)); t.LastMinute = now;
                if (CurrentPlace != shop.Place || IsWorking || _sleeping) continue;
                if (t.Kind == "self-display")
                { if (LayoutStamp(shop) == t.Before || shop.Layout.Count(p => IsDisplayDecoration(p.Id)) < t.DecorationCount) continue; t.Done = true; t.Status = "已完成"; AddDisplayVisitors(shop); continue; }
                if (t.Remaining <= 0) continue;
                t.Remaining -= (int)elapsed; if (t.Remaining > 0) continue;
                if (t.Kind == "sample") { t.Status = "已试用"; t.Started = false; Say("样品已试用，可归还或买下。"); continue; }
                if (t.Kind == "design")
                {
                    if (RearrangeForDesigner(shop)) { AddDisplayVisitors(shop); t.Message = "设计师已实际调整陈列。"; }
                    else { Ledger.Credit(Clock.Today, "设计退款", Money.FromCents(t.Paid), "没有可安全调整的位置"); t.Message = "没有可安全调整的位置，设计费已退回。"; }
                }
                if (t.Kind == "audit") { FinishAudit(t, shop); continue; }
                t.Done = true; if (t.Message != null) Say(t.Message);
            }
        }
        private void FinishAudit(ShopEventTask task, OwnedShop shop)
        {
            task.AuditInsightBefore = Player.Intelligence;
            if (!task.AuditDelegated)
            {
                shop.Sim.ForcedClosed = task.Status == "原已歇业" || shop.RenovationDay == Clock.Today.TotalDays;
                if (!task.AuditWillFail) Player.Intelligence = Math.Min(100, Player.Intelligence + 1);
            }
            task.AuditInsightGain = Player.Intelligence - task.AuditInsightBefore;
            if (!task.AuditWillFail)
            {
                task.AuditEnd = CaptureAudit(shop);
                task.AuditReportReady = true;
            }
            task.Status = task.AuditWillFail ? "未查清" : "已完成";
            task.AuditSettlementRecorded = true;
            task.Done = true;
            _customerEventFeedback.Enqueue(new CustomerEventFeedback { AuditTaskId = task.Id });
        }
        private void AddDisplayVisitors(OwnedShop shop)
        {
            _flyerCampaigns.Add(new FlyerCampaign { ShopId = shop.Place.Id, RetailKind = shop.RetailKind, StartDay = Clock.Today.TotalDays + 1, Remaining = 6,
                NextVisit = Clock.Today.AddDays(1).TotalDays * 1440L + shop.Sim.OpenMinute }); Say("陈列已调整，未来营业时段会有额外顾客来看看，成交按实际商品处理。");
        }
        private void SaveShopEventBatch(SaveData d)
        { d.shopEventTasks = _shopEventTasks.Select(t => t.Copy()).ToArray(); d.eventDelayedOrders = _eventDelayedOrders.ToArray(); d.shopEventCat = _shopCat?.Copy(); d.shopEventSequence = _shopEventSequence; }
        private void RestoreShopEventBatch(SaveData d)
        {
            _shopEventTasks.Clear();
            foreach (var saved in d.shopEventTasks ?? Array.Empty<ShopEventTask>())
            {
                var task = saved.Copy();
                if (task.Kind == "audit")
                {
                    const string oldCount = @"，在途[0-9]+件";
                    if (task.Before != null) task.Before = System.Text.RegularExpressions.Regex.Replace(task.Before, oldCount, "");
                    if (task.Message != null) task.Message = System.Text.RegularExpressions.Regex.Replace(task.Message, oldCount, "");
                }
                _shopEventTasks.Add(task);
            }

            _eventDelayedOrders.Clear();
            foreach (int id in d.eventDelayedOrders ?? Array.Empty<int>()) _eventDelayedOrders.Add(id);
            _shopCat = d.shopEventCat?.Copy();
            _shopEventSequence = d.shopEventSequence;
        }
    }
    public sealed partial class SaveData
    { public ShopEventTask[] shopEventTasks; public int[] eventDelayedOrders; public ShopCatVisit shopEventCat; public int shopEventSequence; }
}
