using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Time;
using PCShopSell.Core.Trade;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    [Serializable] public sealed class OutdoorBatchState
    {
        public string ActivityId, Pending, Message, PartId = "gpu1";
        public int Number, Visited, Mode, Answers, Correct, OrderCount, PurchaseSource;
        public long ReadyAt;
        public bool Tested, CreditGranted, Negotiated, Delivered;
        public string[] QuoteSources = Array.Empty<string>();
        public string[] QuoteNames = Array.Empty<string>();
        public long[] QuoteCents = Array.Empty<long>();
        public OutdoorBatchState Copy() { var c = (OutdoorBatchState)MemberwiseClone(); c.QuoteSources = (QuoteSources ?? Array.Empty<string>()).ToArray(); c.QuoteNames = (QuoteNames ?? Array.Empty<string>()).ToArray(); c.QuoteCents = (QuoteCents ?? Array.Empty<long>()).ToArray(); return c; }
    }
    public sealed partial class GameSession
    {
        private static readonly string[] OutdoorIds = { "act_fishing_grandpa", "act_hike_luqiao", "act_hike_gardener", "act_hike_shiyang",
            "act_snack_moxin", "act_snack_maoning", "act_snack_rider", "act_market_zhou", "act_market_li", "act_market_wang" };
        private static readonly string[] OutdoorPeople = { "res_grandpa", "resident_luqiao", "life_gardener", "resident_shiyang",
            "resident_moxin", "resident_maoning", "res_rider", "zhou", "li", "wang" };
        private readonly List<OutdoorBatchState> _outdoorBatch = new List<OutdoorBatchState>();
        private static int OutdoorNumber(string id) => id != null && id.StartsWith("social_", StringComparison.Ordinal)
            && int.TryParse(id.Substring(7), out int n) && n >= 61 && n <= 77 && n!=76 ? n : 0;
        public static bool IsOutdoorBatchActivity(CityActivity a) => OutdoorNumber(a?.DefinitionId) != 0;
        public static bool IsOutdoorMarketVisit(CityActivity activity) => OutdoorNumber(activity?.DefinitionId) is >= 68 and <= 70;
        private OutdoorBatchState OutdoorState(CityActivity a) => _outdoorBatch.FirstOrDefault(s => s.ActivityId == a?.Id);
        public OutdoorBatchState OutdoorActivityState(string id) => _outdoorBatch.FirstOrDefault(s => s.ActivityId == id)?.Copy();
        public bool HasOpenedComputerShop => MyShops.Any(shop => shop.RetailKind == "computer" && shop.Sim != null && !shop.Sim.NotFitted);
        internal bool CanOfferOutdoorBatchEvent(int n) => n >= 61 && n <= 70 && (n != 70 || HasOpenedComputerShop)
            && CityPersonState(OutdoorPeople[n - 61]) != null && City.HasPlace(OutdoorVenue(n))
            && DistrictAccessBlocker(City.GetPlace(OutdoorVenue(n))) == null
            && !_cityActivities.Any(a => a.Active && a.DefinitionId == "social_" + n);
        private string OutdoorVenue(int n) => n == 61 ? FishingVenueId : n == 62 ? "life_hike" : n <= 64 ? CityPersonState(OutdoorPeople[n - 61])?.WorkPlaceId
            : n <= 67 ? "life_restaurant" : n == 70 ? "stall_gpu" : CityPersonState(OutdoorPeople[n - 61])?.WorkPlaceId;
        private EventDef BindOutdoorBatchEvent(EventDef template, int n, int? district = null)
        {
            if (!CanOfferOutdoorBatchEvent(n)) return null;
            string person = OutdoorPeople[n - 61], venue = OutdoorVenue(n);
            string deliveryPlace = n == 66 ? CityPersonState(person).WorkPlaceId : null;
            bool localDelivery = !district.HasValue || LocalEventPlace(deliveryPlace, district.Value);
            string body = n switch {
                61 => "周国良约你到青湾垂钓场，租杆、选饵、真实甩竿遛鱼。双人基础服务各付 ¥300，也可由你请客付 ¥600。鱼获可当面送给老人。",
                62 => "卢桥带队沿步道郊游。生态向导 ¥900/人、120 分钟；私享野餐 ¥2,200/人、180 分钟。到场后逐站行走，可休息或选择观景支线。",
                63 => "方林邀请你沿公园步道看花。可以赏花、帮扶倒伏植物或巡查损坏设施；需要实际到现场完成，不收活动费。",
                64 => "石扬带你在公园认三株植物。走到样株旁观察叶片，再选择香樟、桂花或银杏；答错可以继续，奖励按实际辨认结果结算。",
                65 => "莫欣约你下班后吃夜宵。",
                66 => localDelivery ? "茅宁要值夜班。可约班前快餐（¥160/人），或买好实际餐食送到他的工作地点；送餐不收额外活动费，交付会消耗背包里的实物。也可改约下班后。"
                    : "茅宁要值夜班。可以约他上班前或下班后吃顿快餐，每人 ¥160。",
                67 => "吴磊想跑完单后一起吃夜宵，聊聊跑单和配送。",
                68 => "周维成带你实际走访市场档口。看新品、核对供货条件后可自行选择型号和数量，现款采购按真实报价扣钱并运输，不会自动赠送配件。",
                69 => "李承业陪你实地看货，比较本市场与真实网购报价；已签直供协议时再加入直供报价。走完三个核对节点，再判断哪家合算或暂缓采购。谈价仍可在属性不足时尝试，但会失败。",
                _ => "王振海请你到显卡档口看货。你已开办电脑店，可以先看样、花时间上机核对参数，再选型号与数量现款采购或谈 30% 首款、14 天尾款的账期。商品、付款、债务与运输都实际发生。" };
            var choices = new List<EventChoice>();
            var starts = new Dictionary<(string Definition, string Venue, bool AfterWork, long Earliest), long>();
            (EventChoice Choice, long Start) Offer(string label, string definition, bool treat = false, bool hostPays = false, string at = null, bool after = false, bool nextShiftEnd = false)
            {
                string place = at ?? venue; long earliest = 0;
                if (nextShiftEnd)
                {
                    earliest = Clock.Today.TotalDays * 1440L + CityPerson(person).WorkEnd;
                    while (earliest <= Clock.Now.TotalMinutes) earliest += 1440;
                }
                var key = (definition, place, after, earliest);
                if (!starts.TryGetValue(key, out long start))
                    starts[key] = start = FindOutdoorStart(definition, place, person, after, earliest);
                var choice = Choose(label + (start >= 0 ? " · " + new GameTimestamp(start) : " · 暂无合适时段"), s =>
                {
                    if (n == 70 && !s.HasOpenedComputerShop) return "电脑店已不可用，本次未预约。";
                    if (hostPays)
                    {
                        double chance = EventScript.ProgressiveChance(.5, (s.Relation(person), 35, .015), (s.EffectiveCharm, 45, .01));
                        if (!s.Random.Chance(chance)) return "对方这次没有答应。本次未预约，也没有扣钱或交情。";
                    }
                    var a = s.ScheduleCityActivityAt(definition, new[] { person }, start, false, "outdoor:" + n + ":" + s._nextCityActivity, place);
                    if (a == null) return "日程或条件变化，未预约、未扣款。";
                    a.HostId = person; a.HostPays = hostPays; a.PlayerTreat = treat; a.ServiceConfirmed = true; a.ServiceChoice = 0;
                    return "已加入日程。到场开始时付款。";
                }, _ => start >= 0, "暂无双方可赴约的时段");
                WithAppointmentCaption(choice, label, start, "暂无合适时段");
                choices.Add(choice);
                return (choice, start);
            }
            if (n == 61) { Offer("AA · 我付 ¥300", "social_61"); Offer("我请 · ¥600", "social_61", true); }
            else if (n == 62) { Offer("生态向导 · ¥900", "social_62"); Offer("向导我请 · ¥1,800", "social_62", true); Offer("私享野餐 · ¥2,200", "social_62_picnic"); Offer("野餐我请 · ¥4,400", "social_62_picnic", true); }
            else if (n is 65 or 67)
            {
                string standard = "social_" + n;
                string premium = standard + "_private";
                void Meal(string definition, string package, string payment, bool treat = false, bool hostPays = false)
                {
                    var activity = CityLifeCatalog.Activity(definition);
                    var quote = new CityActivity
                    {
                        Participants = new[] { new CityActivityParticipant { PersonId = person } },
                        PlayerTreat = treat,
                        HostPays = hostPays
                    };
                    Money price = CityActivityEntryPrice(activity, 0, quote);
                    string note = hostPays
                        ? EventScript.AttributeHint(("魅力", EffectiveCharm), ("交情", Relation(person))) + "。对方同意后才会预约。"
                        : null;
                    string paymentQuote = hostPays ? "对方同意后免费" : price.ToString();
                    var (choice, start) = Offer($"{package} · {payment} · {paymentQuote}", definition, treat, hostPays, after: true);
                    WithAppointmentCaption(choice, (FormattableString)$"{package} · {payment} · {paymentQuote}", start, "暂无合适时段");
                    choice.Selection = (definition, package);
                    choice.Appointment = (payment, start, activity.Minutes, price, hostPays, note);
                }
                Meal(standard, "海味砂锅", "AA");
                Meal(standard, "海味砂锅", "我请", treat: true);
                Meal(premium, "私厨套餐", "AA");
                Meal(premium, "私厨套餐", "我请", treat: true);
                Meal(standard, "海味砂锅", "商量让对方请", hostPays: true);
            }
            else if (n == 66)
            {
                Offer("班前快餐 · AA ¥160", "social_66_before");
                if (localDelivery) Offer("送餐到岗 · 自备实际餐食", "social_66_delivery", at: deliveryPlace);
                Offer("约下班快餐 · AA ¥160", "social_66", nextShiftEnd: true);
            }
            else Offer("确认赴约 · 活动免费，购物另付", "social_" + n);
            if (n == 62 && !starts.Values.Any(start => start >= 0)) return null;
            choices.Add(Choose("改天再约", _ => "本次未预约，不扣钱或交情。")); choices.Add(Choose("这次不参加", _ => "你婉拒了，交情不变。"));
            string location = City.GetPlace(venue).Name;
            string host = CityPerson(person).Name;
            var scene = EventScene(template, body + (n is 65 or 67 ? "\n地点：" + location : "\n同行：" + host + " · " + location), choices.ToArray());
            scene.BodyTemplate = n is 65 or 67 ? (FormattableString)$"{body}\n地点：{location}" : (FormattableString)$"{body}\n同行：{host} · {location}";
            return scene;
        }
        private long FindOutdoorStart(string def, string venue, string person, bool afterWork, long earliest)
        {
            long first = FindCityActivityStartAt(def, person, earliest, venue, out _);
            if (first < 0 || !afterWork) return first;

            var p = CityPerson(person);
            // Overnight workers finish in the morning, before their next evening shift.
            int from = p.WorkEnd < p.WorkStart ? p.WorkEnd : 19 * 60;
            int until = p.WorkEnd < p.WorkStart ? p.WorkEnd + 180 : 23 * 60;
            return FindCityActivityStartAt(def, person, first, venue, out _, t => t % 1440 >= from && t % 1440 <= until);
        }
        private string OutdoorScheduleBlocker(CityActivityDefinition def, long start)
        {
            if (ExhibitionScheduleBlocker(def, start) is string exhibitionBlocker) return exhibitionBlocker;
            if ((def.LogicalId ?? def.Id) == "social_70" && !HasOpenedComputerShop) return "需要先开办一家已经装修好的电脑店";
            if (def.Id == "social_66_before")
            {
                long shift = start / 1440 * 1440 + CityPerson("resident_maoning").WorkStart;
                if (shift < start) shift += 1440;
                if (shift - start > 180 || start + def.Minutes > shift - 10) return "请约在上班前三小时内，吃完后预留返岗时间";
            }
            if ((def.LogicalId ?? def.Id) == "social_62" && !new GameDate((int)(start / 1440)).IsWeekend) return "郊游约在周末";
            return null;
        }
        private void StartOutdoorBatch(CityActivity a)
        {
            int n = OutdoorNumber(a.DefinitionId); if (n == 0) return;
            var state = new OutdoorBatchState { ActivityId = a.Id, Number = n, Message = "到场后选择实际互动。" };
            if (n >= 73) state.PartId = "model:garden:greenhouse";
            _outdoorBatch.Add(state);
            if (n is 62 or 64 || n >= 68) QueueOutdoorWalk(a, state, 0);
        }
        private void QueueOutdoorWalk(CityActivity a, OutdoorBatchState state, int node)
        {
            var venue = City.GetPlace(a.VenueId); var door = DoorOf(venue);
            long now = (long)ManualOperationTime(a);
            double yaw = venue.Heading * Math.PI / 180, lx = new[] { -.18, .20, .05 }[node % 3] * venue.Width;
            double lz = new[] { .18, .38, .57 }[node % 3] * venue.Depth;
            MapPoint Anchor(int seat) => new MapPoint(door.X + (lx + seat * .6) * Math.Cos(yaw) + lz * Math.Sin(yaw), door.Y - (lx + seat * .6) * Math.Sin(yaw) + lz * Math.Cos(yaw));
            CityRoute Route(MapPoint from, int seat) => new CityRoute { IntentId = a.Id + ":stop:" + node + ":" + seat, TargetPlaceId = venue.Id,
                DepartMinute = now, ArriveMinute = now + (state.Number <= 64 ? 6 : 4), Transport = VehicleKind.Walk, Nodes = Array.Empty<string>(),
                X = new[] { from.X, Anchor(seat).X }, Y = new[] { from.Y, Anchor(seat).Y }, Meters = new[] { DistanceCity(from, Anchor(seat)) } };
            a.PlayerVenueRoute = Route(PlayerPosition, 0);
            for (int i = 0; i < a.Participants.Length; i++)
            {
                var p = CityPersonState(a.Participants[i].PersonId); p.Route = Route(new MapPoint(p.X, p.Y), i + 1);
                a.Participants[i].IntentId = p.Route.IntentId; p.TaskLabel = state.Number <= 64 ? "步道同行" : "走访档口";
            }
            state.Pending = "walk"; state.ReadyAt = a.PlayerVenueRoute.ArriveMinute;
            state.Message = "正前往第 " + (node + 1) + " 处现场。";
        }
        public string OutdoorActivityStatus(string id)
        {
            var state = _outdoorBatch.FirstOrDefault(s => s.ActivityId == id); if (state == null) return null;
            if (state.Pending == null) return state.Message;
            return state.Message + "\n现场步骤正在进行，游戏时间暂停。";
        }
        private void TickOutdoorBatch(long now)
        {
            foreach (var state in _outdoorBatch.Where(s => s.Pending != null && now >= s.ReadyAt).ToArray())
            {
                var a = _cityActivities.FirstOrDefault(x => x.Id == state.ActivityId && x.State == CityActivityPhase.Running);
                if (a == null) { state.Pending = null; continue; }
                string task = state.Pending; state.Pending = null;
                if (task == "walk")
                {
                    foreach (var participant in a.Participants)
                    {
                        var person = CityPersonState(participant.PersonId);
                        if (person?.Route == null || person.Route.IntentId != participant.IntentId) continue;
                        var destination = person.Route.Position(now);
                        person.X = destination.X;
                        person.Y = destination.Y;
                        person.LocationPlaceId = a.VenueId;
                        person.Route = null;
                    }
                    state.Visited++;
                    if (state.Number == 64) state.Message = new[] {
                        "样株一：叶片有三条明显主脉，揉叶有清香。请选择树种；也可以先观察。",
                        "样株二：叶片革质、边缘细锯齿，枝间有小簇香花。请选择树种。",
                        "样株三：叶片像小扇子，叶脉放射展开。请选择树种。" }[Math.Min(2, state.Visited - 1)];
                    else if (state.Number == 63 && state.Mode > 1)
                    { state.Pending = "work"; state.ReadyAt = now + 8; state.Message = "已到达任务现场，正在做维护。"; }
                    else if (state.Number is 71 or 72) state.Message = "已到青湾旧物市场第 " + state.Visited + " 个摊位。可现场学习，也可到柜台买次数淘旧物。";
                    else if (state.Number >= 73) ExhibitionNodeArrived(a, state);
                    else if (state.Number >= 68) CaptureOutdoorQuote(a, state);
                    else state.Message = "已走到第 " + state.Visited + " 处现场，可继续、休息或选择本次任务。";
                }
                else if (task == "expo_fix")
                {
                    bool right = state.Mode == state.Visited;
                    if (right) { state.Answers = state.Visited; state.Correct++; state.Message = "该展台问题已解决，可以走到下一展台。"; }
                    else { Player.SpendEnergy(2); state.Message = "操作后问题仍在，精力 −2；请重新观察并选择处理方法。"; }
                }
                else if (task == "oldmarket_talk") { state.Tested = true; state.Message = "已完成本场现场观察和学习，可以继续走访、挑选实物。"; }
                else if (task == "expo_talk") { state.Tested = true; state.Message = "这段现场体验与交流已完成，可以继续看展。"; }
                else if (task == "test") { state.Tested = true; var part = PartCatalog.Get(state.PartId); state.Message = $"核对完成：{part.Name}，档次 {PartCatalog.TierName(part.Tier)}，标称功率 {part.Watts}W。"; }
                else if (task == "work") { a.Choices = a.Choices.Union(new[] { "outdoor-work" }).ToArray(); state.Message = state.Mode == 2 ? "已在现场扶正并固定倒伏植物。" : "已检查损坏设施并提交位置记录。"; }
                else state.Message = "这次休息／交流已实际完成，可以继续活动。";
                Say(state.Message);
            }
        }
        private void CaptureOutdoorQuote(CityActivity a, OutdoorBatchState state)
        {
            var part = PartCatalog.Get(state.PartId);
            if (state.Number == 69 && state.Visited > 1)
            {
                if (state.Visited == 2)
                {
                    state.QuoteSources = state.QuoteSources.Concat(new[] { Online1788.Shopping.Id }).ToArray();
                    state.QuoteNames = state.QuoteNames.Concat(new[] { "网购 · 单价，另计统一运费" }).ToArray();
                    state.QuoteCents = state.QuoteCents.Concat(new[] { OnlinePrice(Online1788.Shopping, part).Cents }).ToArray();
                    state.Message = "李承业在平台核对同款报价：" + OnlinePrice(Online1788.Shopping, part) + "，运费另计，次日到货。";
                }
                else if (DirectAgreement)
                {
                    state.QuoteSources = state.QuoteSources.Concat(new[] { "direct:zhou" }).ToArray();
                    state.QuoteNames = state.QuoteNames.Concat(new[] { "已签协议直供 · 至少3件" }).ToArray();
                    state.QuoteCents = state.QuoteCents.Concat(new[] { DirectPrice(part).Cents }).ToArray();
                    state.Message = "已核对直供协议单价 " + DirectPrice(part) + "，至少3件，按真实协议条件下单。";
                }
                else state.Message = "三个核对节点已完成。已拿到市场和网购两份报价。签了直供协议后才能问第三家。";
                return;
            }
            var places = WholesaleStallsAt(City.GetPlace(a.VenueId)).Where(p => StallSells(p, part)).ToArray();
            if (places.Length == 0) { state.Message = "本市场没有这个型号，请更换型号。"; return; }
            var place = places[(state.Visited - 1) % places.Length];
            state.QuoteSources = state.QuoteSources.Concat(new[] { place.Id }).ToArray();
            state.QuoteNames = state.QuoteNames.Concat(new[] { place.Name }).ToArray();
            state.QuoteCents = state.QuoteCents.Concat(new[] { StallPrice(place, part).Cents }).ToArray();
            state.Message = "现场报价 " + state.QuoteCents.Length + "：" + place.Name + " · " + part.Name + " · " + StallPrice(place, part)
                + "。本市场统一报价。";
        }
        public bool OutdoorRepeatChoice(CityActivity a, int choice) => IsOutdoorBatchActivity(a) &&
            (choice == 1 && (OutdoorNumber(a.DefinitionId) == 62 || OutdoorNumber(a.DefinitionId) >= 68) || a.DefinitionId == "social_64" && choice > 0
                || a.ServiceDefinitionId == "social_74_work" && choice > 1);
        private bool TryOutdoorChoice(CityActivity a, int choice, out string reply)
        {
            reply = null; var state = OutdoorState(a); if (state == null) return true;
            int n = state.Number;
            if (choice == 0) { reply = "本次项目已确认，请按现场选项继续。"; return true; }
            if (n >= 73) return TryExhibitionChoice(a, state, choice, out reply);
            if (n is 71 or 72) return TryOldMarketActivityChoice(a, state, choice, out reply);
            if (state.Pending != null) return Fail("请先走到现场或完成当前操作，再选择下一项。");
            if (n == 61) { reply = choice == 1 ? "请打开池塘实际甩竿；钓到鱼后可选择当面赠送。" : "周国良讲起年轻时的河边生活，完整相处后记入人物经历。"; return true; }
            if (n == 62)
            {
                if (choice == 1) { if (state.Visited >= 3) return Fail("路线已走完，可以结束并结算。"); QueueOutdoorWalk(a, state, state.Visited); }
                if (choice == 2) { state.Pending = "rest"; state.ReadyAt = (long)ManualOperationTime(a) + 5; }
                if (choice == 3) { if (state.Visited >= 3) return Fail("路线已走完。"); state.Mode = 3; QueueOutdoorWalk(a, state, state.Visited); }
                reply = "按所选路线实际行走或休息。"; return true;
            }
            if (n == 63)
            {
                if (state.Mode != 0 && state.Mode != choice) return Fail("本场已选择主要任务，不能切换领取所有奖励。");
                state.Mode = choice;
                if (state.Visited == 0) QueueOutdoorWalk(a, state, choice - 1);
                else if (choice > 1 && !a.Choices.Contains("outdoor-work")) { state.Pending = "work"; state.ReadyAt = (long)ManualOperationTime(a) + 8; }
                reply = state.Visited == 0 ? "先走到任务现场，到达后再次选择该任务开始操作。" : "正在现场操作，需要八分钟。"; return true;
            }
            if (n == 64)
            {
                if (state.Visited == 0) return Fail("先走到样株旁。");
                if (choice >= 1 && choice <= 3)
                {
                    if (state.Answers >= state.Visited) return Fail("这一株已经作答，请去看下一株。");
                    bool right = choice == state.Visited; state.Answers++; if (right) state.Correct++;
                    reply = right ? "辨认正确，已记下这株植物。" : "辨认有误，石扬解释了区别；这题没有见识奖励，可以继续下一株。";
                }
                else if (choice == 4) reply = state.Message;
                else { if (state.Answers < state.Visited || state.Visited >= 3) return Fail("请先完成当前辨认，或本次三株已看完。"); QueueOutdoorWalk(a, state, state.Visited); reply = "正在走向下一株。"; }
                return true;
            }
            if (n == 66)
            {
                if (state.Delivered) return Fail("这场已交付餐食，不能重复赠送。");
                var food = Backpack.Food.Packed.FirstOrDefault(b => b.Count > 0 && FastFoodCatalog.Packed(b.Id)?.Drink != true && (b.ExpireDay < 0 || Clock.Today.TotalDays <= b.ExpireDay));
                if (food == null) return Fail("请先实际购买或做好一份未过期餐食，饮料不能代替夜宵。");
                food.Count--; if (food.Count == 0) Backpack.Food.Packed.Remove(food); state.Delivered = true; ApplyCargoLimit();
                reply = PresentText(NoticeRenderer, (FormattableString)$"已在岗亭当面交付 {food.Name}，餐食从背包扣除，茅宁仍在工作地点。"); return true;
            }
            if (choice == 1)
            {
                if (state.Visited >= 3) return Fail("三个档口已经走访完。");
                QueueOutdoorWalk(a, state, state.Visited); reply = "正在走向下一档口采集真实报价。"; return true;
            }
            if (n == 69 && choice is 2 or 3 or 4)
            {
                if (state.Visited < 3 || state.QuoteCents.Length < 2) return Fail("先走完三个核对节点再判断。");
                if (choice - 2 >= state.QuoteCents.Length) return Fail("当前没有第三来源的有效报价。");
                if (state.Answers > 0) return Fail("本次已作出判断，不能反复试答案。");
                state.Answers = 1; state.Correct = state.QuoteCents[choice - 2] == state.QuoteCents.Min() ? 1 : 0;
                reply = state.Correct == 1 ? "按真实商品单价判断正确；下单时还需考虑运费、起订量和到货时间。" : "这家并非当前最低单价；可以结合运费和到货时间再决定是否采购。"; return true;
            }
            if (n == 70 && choice == 2)
            {
                state.Pending = "test"; state.ReadyAt = (long)ManualOperationTime(a) + 5;
                reply = "已开始上机核对所选型号。"; return true;
            }
            if ((n == 70 && choice == 3) || (n == 69 && choice == 5))
            {
                if (state.Negotiated) return Fail("本场已经尝试谈价或账期，不能反复刷概率。");
                if (n == 70 && !state.Tested) return Fail("先完成所选显卡实测。");
                state.Negotiated = true;
                double chance = EventScript.ProgressiveChance(.5, (Player.Intelligence, 50, .01), (Relation(OutdoorPeople[n - 61]), 35, .015));
                bool ok = Random.Chance(chance);
                if (ok && n == 70) state.CreditGranted = true;
                if (ok && n == 69) { var market = PurchaseDestination(CurrentPlace); _bargains[market.Id] = (Clock.Today.TotalDays, .04); }
                reply = ok ? (n == 70 ? "已同意30%首款、14天尾款；还需你确认实际订单。" : "本市场今日采购折扣已更新，可核对真实报价后下单。")
                    : "商谈失败，没有产生订单、费用或债务。";
                return true;
            }
            reply = "可以在下方选择型号、数量和付款方式；不采购也可以结束走访。"; return true;
        }
        private bool OutdoorCompletionReady(CityActivity a)
        {
            if (IsAutomaticMeal(a)) return true;
            var s = OutdoorState(a); if (s == null) return true;
            if (s.Number >= 73) return ExhibitionCompletionReady(a, s);
            return s.Pending == null && (s.Number switch { 62 => s.Visited >= 3, 63 => s.Mode == 1 && s.Visited > 0 || a.Choices.Contains("outdoor-work"),
                64 => s.Answers >= 3, 66 when a.ServiceDefinitionId == "social_66_delivery" => s.Delivered, 71 or 72 => s.Visited >= 3 && s.Tested, >= 68 => s.Visited >= 3, _ => true });
        }
        private void CompleteOutdoorBatch(CityActivity a)
        {
            var s = OutdoorState(a); if (s == null) return;
            if (s.Number >= 73) { CompleteExhibition(a, s); return; }
            if (s.Number is 71 or 72 && s.Tested) Player.Intelligence = Math.Min(100, Player.Intelligence + 1);
            if (s.Number == 64) Player.Intelligence = Math.Min(100, Player.Intelligence + Math.Min(2, s.Correct));
            if (s.Number == 69 && s.Correct == 1) Player.Intelligence = Math.Min(100, Player.Intelligence + 1);
            if (s.Number == 68 || s.Number == 70 && s.Tested) Player.Intelligence = Math.Min(100, Player.Intelligence + 1);
            if (s.Number == 63 && s.Mode > 1) { Player.Intelligence = Math.Min(100, Player.Intelligence + 1); AwardCityActivityRelation(a, OutdoorPeople[2], 2); }
            if (s.Number is 65 or 67 && s.Mode == 1) AwardCityActivityRelation(a, OutdoorPeople[s.Number - 61], 2);
            if (s.Number <= 67 && a.PlayerTreat) AwardCityActivityRelation(a, OutdoorPeople[s.Number - 61], 2);
            if (IsAutomaticMeal(a)) return;
            if (s.Number == 61 && a.Choices.Contains("2")) Flags.Add("outdoor:grandpa-story");
            a.EventSettlementNote = (a.EventSettlementNote ?? "") + $"\n现场节点 {s.Visited}；辨认 {s.Correct}/{s.Answers}；实际采购 {s.OrderCount} 件。";
        }
        private void SaveOutdoorBatch(SaveData d) => d.outdoorBatch = _outdoorBatch.Select(s => s.Copy()).ToArray();
        private void RestoreOutdoorBatch(SaveData d)
        {
            _outdoorBatch.Clear();
            foreach (var source in d.outdoorBatch ?? Array.Empty<OutdoorBatchState>())
            {
                var s = source.Copy();
                if (string.IsNullOrEmpty(s.Pending)) s.Pending = null;
                if (s.QuoteNames.Length != s.QuoteSources.Length) s.QuoteNames = s.QuoteSources.Select(id => City.GetPlace(id)?.Name ?? id).ToArray();
                s.PurchaseSource = Math.Max(0, Math.Min(Math.Max(0, s.QuoteSources.Length - 1), s.PurchaseSource));
                _outdoorBatch.Add(s);
            }
            if (RunningCityActivity is CityActivity running && IsOutdoorBatchActivity(running) && OutdoorState(running) == null)
                StartOutdoorBatch(running);
        }
    }
    public sealed partial class SaveData { public OutdoorBatchState[] outdoorBatch; }
}
