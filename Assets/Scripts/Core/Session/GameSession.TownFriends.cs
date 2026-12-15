using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    // One bounded snapshot per resident. The full conversation is kept in SocialMemory.
    [Serializable]
    public sealed class TownFriend
    {
        public string Person, Game, Memory, FollowUp, IntroducedBy, LastVisit;
        public string InvitationGame, InvitationText;
        public string LastWalkIdea, NextOuting;
        public long NextOutingUntil;
        public long LastPlayed, MessageAt, Until;
        public int Outings, LastCoasterNightPlusOne, CoasterMatchesTonight, LastReferralDayPlusOne, LastIntroductionDayPlusOne;
        public bool Unread;
        public int ChapterChoice, ChapterLaterDay, ChapterDeferredDay;
        public bool ChapterRead, ChapterEchoRead, ChapterReferralDue, ChapterNearby;
        public string ChapterStartedDuring;
        public TownFriend Copy() => (TownFriend)MemberwiseClone();
    }

    public sealed partial class SaveData
    {
        public TownFriend[] townFriends;
        public long nextFriendMessage, nextFriendVisit;
    }

    public sealed partial class GameSession
    {
        private readonly Dictionary<string, TownFriend> _friends = new Dictionary<string, TownFriend>();
        private const int FriendReturnRelation = 30;
        private long _nextFriendMessage, _nextFriendVisit;

        private void SaveTownFriends(SaveData d)
        {
            d.townFriends = _friends.Values.Select(f => f.Copy()).ToArray();
            d.nextFriendMessage = _nextFriendMessage;
            d.nextFriendVisit = _nextFriendVisit;
        }

        private void RestoreTownFriends(SaveData d)
        {
            _friends.Clear();
            foreach (var f in d.townFriends ?? Array.Empty<TownFriend>())
                if (!string.IsNullOrEmpty(f?.Person)) _friends[f.Person] = f.Copy();
            _nextFriendMessage = d.nextFriendMessage;
            _nextFriendVisit = d.nextFriendVisit;
        }

        private TownFriend Friend(string id)
        {
            if (!_friends.TryGetValue(id, out var f)) _friends.Add(id, f = new TownFriend { Person = id });
            return f;
        }
        private TownFriend FriendOf(string id) => id != null && _friends.TryGetValue(id, out var f) ? f : null;
        public string SharedMemory(string id) => FriendOf(id)?.Memory;
        public string FriendVisit(string id) => FriendOf(id)?.LastVisit;
        private string PreferredOuting(string id)
        {
            var friend = FriendOf(id);
            return friend?.NextOutingUntil > Clock.Now.TotalMinutes ? friend.NextOuting : null;
        }
        public string IntroducedBy(string id) => FriendOf(id)?.IntroducedBy;
        public long LastFriendContact(string id)
        {
            _lifeContact.TryGetValue(id, out var last);
            var f = FriendOf(id);
            return Math.Max(last, Math.Max(f?.LastPlayed ?? 0, f?.MessageAt ?? 0));
        }

        public string FriendInvitation(string id)
        {
            var f = FriendOf(id);
            return IncomingInvitations != InvitationMode.DoNotDisturb && f?.Until > Clock.Now.TotalMinutes && Workshop.Usable(id)
                ? (string.IsNullOrEmpty(f.InvitationText) ? f.FollowUp : f.InvitationText) : null;
        }

        public string InvitedGame(string id) => FriendInvitation(id) == null ? null : FriendOf(id).InvitationGame;
        public bool NewFriendMessage(string id) => FriendOf(id)?.Unread == true && FriendInvitation(id) != null;
        public string LatestFriendMessage
        {
            get
            {
                TownFriend newest = null;
                foreach (var f in _friends.Values)
                    if (f.Unread && (newest == null || f.MessageAt > newest.MessageAt) && FriendInvitation(f.Person) != null)
                        newest = f;
                return newest?.Person;
            }
        }
        public void ReadFriendMessage(string id)
        {
            if (FriendOf(id) is TownFriend f) f.Unread = false;
        }

        public void PassOnFriendInvitation(string id)
        {
            if (FriendOf(id) is not TownFriend f) return;
            f.Unread = false;
            f.Until = 0;
            f.InvitationGame = f.InvitationText = null;
        }

        public string FriendWhere(string id)
        {
            var p = CityPersonState(id);
            if (p == null) return null;
            if (p.Route != null) return City.HasPlace(p.Route.TargetPlaceId) ? "在去" + City.GetPlace(p.Route.TargetPlaceId).Name + "的路上" : "在路上";
            string place = City.HasPlace(p.LocationPlaceId) ? City.GetPlace(p.LocationPlaceId).Name : null;
            return p.Task switch
            {
                CityPersonTask.Working => (place ?? "店里") + " · 工作中",
                CityPersonTask.Home => "在家",
                CityPersonTask.Shopping => (place ?? "店里") + " · 买东西",
                CityPersonTask.Participating or CityPersonTask.Waiting => (place ?? "外出") + " · 有约",
                _ => place ?? "在附近"
            };
        }

        public string FriendBusy(string id)
        {
            var p = CityPersonState(id);
            if (p == null || !Workshop.Usable(id)) return "暂时联系不上";
            if (!IsMet(id) && !CitySamePlace(id)) return "先见面认识一下";
            if (!string.IsNullOrEmpty(p.VisitId)) return "对方正在购物";
            if (!string.IsNullOrEmpty(p.ActivityId)) return "对方已有安排";
            if (p.Task == CityPersonTask.Working) return "对方还在上班";
            if (p.Route != null && !CitySamePlace(id))
            {
                // An inviter on a casual trip can turn around from their actual position.
                // Never interrupt a commute, shopping visit or assigned journey.
                bool casual = p.Task == CityPersonTask.Travelling && !string.IsNullOrEmpty(p.LeisureTargetId)
                    && p.Route.TargetPlaceId == p.LeisureTargetId && p.LeisureTargetId != p.WorkPlaceId
                    && p.Route.IntentId?.StartsWith("npc:" + id + ":", StringComparison.Ordinal) == true
                    && FriendInvitation(id) != null && !Employees.Any(e => PersonIdOf(e.Person) == id);
                if (!casual)
                {
                    long remaining = p.Route.ArriveMinute - Clock.Now.TotalMinutes;
                    return remaining > 0 ? $"对方还在路上，约 {remaining} 分钟后到" : "对方还在路上";
                }
            }
            return null;
        }

        public string FriendOpener(string id)
        {
            var f = FriendOf(id);
            if (FriendInvitation(id) is string invite) return invite;
            if (FriendChapterHint(id) is string hint) return hint;
            if (f == null) return null;
            if (PreferredOuting(id) is string plan) return WalkFollowUp(plan);
            if (f.LastPlayed > f.MessageAt && Clock.Now.TotalMinutes - f.LastPlayed <= 5 * 1440 && !string.IsNullOrWhiteSpace(f.Memory))
                return f.Game switch
                {
                    "coaster" or "leisure_billiards" => f.FollowUp,
                    "ktv" => "上次那首歌，我回去又哼了一路。下回换你挑？",
                    "fishing" or "race" => f.FollowUp,
                    "park_walk" or "hike" => "上次沿湖走了好一段，今天换个地方？",
                    _ => null
                };
            return null;
        }

        // Introductions use an actual relationship, never a randomly assigned stranger.
        public PersonCircleLink FriendToIntroduce(string id)
        {
            if (!IsMet(id) || Relation(id) < 10 && (FriendOf(id)?.Outings ?? 0) == 0
                || FriendOf(id)?.LastIntroductionDayPlusOne == Clock.Today.TotalDays + 1) return null;
            return PersonCircle(id).Where(link => !IsMet(link.PersonId) && link.PersonId != id
                && Workshop.Usable(link.PersonId) && CityPersonState(link.PersonId) != null)
                .OrderByDescending(link => link.PersonId == ChapterNeighbor(id))
                .ThenByDescending(link => CitySamePlace(link.PersonId)).FirstOrDefault();
        }

        public bool MakeFriendIntroduction(string id, string target)
        {
            var contact = FriendToIntroduce(id);
            if (contact == null || contact.PersonId != target || IsGameOver) return false;
            var name = CityPerson(id).Name;
            Friend(id).LastIntroductionDayPlusOne = Clock.Today.TotalDays + 1;
            IntroduceCityPerson(id, target);
            Meet(target, 3);
            Friend(target).IntroducedBy = id;
            RememberSocial(id, $"把{contact.Name}介绍给了你。");
            _lifeContact[target] = Clock.Now.TotalMinutes;
            Say($"{name}介绍你认识了{contact.Name}，已互留联系方式。");
            return true;
        }

        private void RememberOuting(CityActivity a, string id)
        {
            var def = CityActivityService(a);
            string game = def.LogicalId ?? def.Id;
            // Exclude appointments for business, treatment, paid jobs and truncated outings.
            if (a.HasPartialSettlement && a.PartialSettlementProgress < .5) return;
            if (!a.Participants.Any(p => p.PersonId == id && p.Phase == CityParticipantPhase.Participating) || !CitySamePlace(id)) return;
            if (game is not ("dinner" or "hotpot" or "bar" or "fishing" or "hike" or "park_walk"
                or "ktv" or "golf" or "court" or "oldmarket_visit" or "leisure_billiards" or "social_52"
                or "social_48" or "social_50" or "race_watch" or "race_night" or "football" or "leisure_claw" or "expo_comic")
                && !game.StartsWith("leisure_cinema_", StringComparison.Ordinal) && RideFor(game) == AmusementRide.None) return;
            string memory = "一起去了" + City.GetPlace(a.VenueId).Name + " · "
                + (game == "hike" ? "沿步道散步" : def.Name);
            string follow = game switch
            {
                "fishing" => "今天要不要再带上鱼竿？",
                "hike" or "park_walk" => "想出去透口气，一起走走？",
                "ktv" or "social_48" or "social_50" => "上次合唱还没过瘾，今天一起去唱两首？",
                "dinner" or "hotpot" => "哪天再一起吃顿饭吧，这次你挑地方。",
                "bar" or "social_52" => "上次聊得挺开心，今晚还来坐坐吗？",
                _ => "上次一起出去挺开心的。最近有空再出来玩？"
            };
            if (game == "bar" && PlayedCoasters(id) && FriendOf(id)?.Game == "coaster") return;
            if (game == "fishing" && _fishing?.ActivityId == a.Id && FishingCatalog.Get(_fishing.BiggestFishId) is FishDefinition fish)
            {
                memory = $"一起钓到了{fish.Name} · {fish.Kg:0.##} 千克";
                follow = $"上次那条{fish.Kg:0.##}千克的{fish.Name}还记得吗？再去试试运气？";
            }
            if (game == "leisure_billiards" && _leisurePlay?.ActivityId == a.Id && _leisurePlay.Billiards is BilliardsPlay pool)
            {
                memory = $"台球 · 你 {pool.PlayerScore} 比 {pool.OpponentScore} {CityPerson(id).Name}";
                follow = Rematch("台球", pool.PlayerScore, pool.OpponentScore);
            }
            string previousVisit = FriendOf(id)?.LastVisit;
            ShareOuting(id, game, memory, follow, a);
            if (FriendOf(id)?.LastVisit is string introduction && previousVisit != introduction)
            {
                string name = CityPerson(id).Name;
                string note = introduction.StartsWith(name, StringComparison.Ordinal) ? introduction : $"{name}：“{introduction}”";
                a.EventSettlementNote = string.IsNullOrEmpty(a.EventSettlementNote) ? note : a.EventSettlementNote + "\n" + note;
            }
        }

        private static string Rematch(string game, int mine, int theirs) => mine > theirs
            ? $"上回{game}你赢了我 {mine - theirs} 分，给我个翻盘的机会？"
            : mine < theirs ? $"上回{game}我赢了 {theirs - mine} 分，再来一局？" : $"上回{game}打平了，什么时候分个胜负？";

        private void ShareOuting(string id, string game, string memory, string follow, CityActivity activity = null)
        {
            bool first = !IsMet(id);
            if (first) Meet(id, 0);
            var f = Friend(id);
            if (ReplayGame(game) == PreferredOuting(id))
            {
                memory = "湖边说好的那次 · " + memory;
                f.NextOuting = null;
                f.NextOutingUntil = 0;
            }
            else if (game is "hike" or "park_walk" && PreferredOuting(id) is string plan)
                memory += " · " + WalkPlanLabel(plan);
            f.Game = game;
            f.Memory = memory;
            f.LastPlayed = Clock.Now.TotalMinutes;
            f.Outings++;
            f.FollowUp = follow;
            PassOnFriendInvitation(id);
            _lifeContact[id] = f.LastPlayed;
            RememberSocial(id, memory);
            if (first) Say($"和{CityPerson(id).Name}互留了联系方式。按 K 可以再约。");
            if (f.Outings == 1 && MarketTalkTopic(id) == "硬件批发")
            {
                RememberSocial(id, "认识档口的人，能帮你在电子市场多验一盒尾货。");
                Say($"{CityPerson(id).Name}说：“下次去电子市场看尾货，报我的名字，多拆一盒试试。”");
            }
            bool completed = FinishFriendChapter(f, activity);
            if (!completed || f.ChapterChoice == 2) PlanFriendVisit(f, announce: activity == null);
        }

        // These are suggestions, never appointments. A busy player can safely ignore them.
        private void TickTownFriends(GameTimestamp now)
        {
            if (!IsGameOver && HasShop && now.MinuteOfDay == 9 * 60 && now.TotalMinutes >= _nextFriendVisit)
                foreach (var friend in _friends.Values.Where(f => f.ChapterReferralDue && Workshop.Usable(f.Person))
                    .OrderBy(f => f.ChapterLaterDay))
                {
                    PlanFriendVisit(friend);
                    if (!friend.ChapterReferralDue) break;
                }
            if (IsGameOver || !EventsEnabled || now.MinuteOfDay % 30 != 0 || now.MinuteOfDay < 10 * 60 || now.MinuteOfDay > 21 * 60
                || IncomingInvitations == InvitationMode.DoNotDisturb || now.TotalMinutes < _nextFriendMessage
                || _sleeping || IsWorking || CityActivityExclusive || Racing || !HasShop || LatestFriendMessage != null
                || CityIntent != null || Trip != null || PendingEvent != null) return;
            bool afterHandover = !Flags.Contains("friends:handover") && MyShops.Any(shop => shop.Sim.IsOpen
                && ShopStaff(shop, EmployeeRole.Cashier).Any(e => CityEmployeeAvailable(e, shop)));
            var recent = _friends.Values.Where(x => x.Outings > 0 && x.LastPlayed > x.MessageAt
                && now.TotalMinutes - x.LastPlayed >= 720 && now.TotalMinutes - x.LastPlayed <= 4 * 1440)
                .OrderByDescending(x => ChapterRoute(x.Person) != null)
                .ThenByDescending(x => PreferredOuting(x.Person) != null)
                .ThenByDescending(x => x.LastPlayed).Select(x => x.Person);
            var candidates = afterHandover
                ? recent.Concat(StartingContacts.Select(c => c.Id).Where(p => FriendOf(p)?.Outings is null or 0))
                : recent;
            // Only try a couple of people per half hour. Never book or charge on an unsolicited suggestion.
            var available = candidates.Distinct().Where(p => IsMet(p) && !CitySamePlace(p)
                && CityPerson(p) != null && QuickOutingBlocker(p) == null).ToArray();
            if (available.Length == 0) return;
            TownFriend f = null;
            for (int i = 0; i < Math.Min(2, available.Length); i++)
            {
                int start = PreferredOuting(available[0]) != null || ChapterRoute(available[0]) != null
                    ? 0 : (int)(now.TotalMinutes / 30 % available.Length);
                string id = available[(start + i) % available.Length];
                var suggestion = SuggestQuickGame(id, afterHandover);
                if (suggestion == null) continue;
                f = Friend(id);
                f.InvitationGame = suggestion.Game.Id;
                f.InvitationText = OutingInvitationText(f, afterHandover);
                break;
            }
            if (f == null) return;
            if (afterHandover) Flags.Add("friends:handover");
            f.MessageAt = now.TotalMinutes;
            f.Until = now.TotalMinutes + 1440;
            f.Unread = true;
            _nextFriendMessage = now.TotalMinutes + (IncomingInvitations == InvitationMode.More ? 720 : 1440);
            RememberSocial(f.Person, f.InvitationText);
            Say($"{CityPerson(f.Person).Name}：“{f.InvitationText}”  [K] 通讯录");
        }
        private EventStock[] FriendVisitProducts(OwnedShop store)
        {
            var displayed = EventShelfProducts(store).Where(x => x.Count > 0).OrderByDescending(x => x.Count).ToArray();
            if (displayed.Length != 0) return displayed;
            // A recently sold-out item still belongs to this shop if it has a shelf and
            // a buyer scheduled to replenish it tomorrow. Never refer an arbitrary SKU.
            var shelves = OpeningStockShelves(store);
            foreach (var buyer in ShopStaff(store, EmployeeRole.Buyer))
            {
                var plan = buyer.PurchasePlan;
                if (plan is not { Daily: true, InventoryThreshold: true } || !plan.ScheduledOn(Clock.Today.TotalDays + 1)) continue;
                foreach (var p in _cityProcurementPolicies.Values.Where(p => p.ShopId == store.Place.Id && AppliesToEmployeePurchase(p, buyer.Id))
                    .OrderBy(p => p.ProductId, StringComparer.Ordinal))
                {
                    var item = new EventStock { Id = p.ProductId, Count = 1, ExpiryDay = -1 };
                    if (item.Part is PartDef part ? shelves.Any(k => k.Category == part.Category)
                        : shelves.Any(k => k.GiftIds.Contains(item.Id))) return new[] { item };
                }
            }
            return displayed;
        }

        private void PlanFriendVisit(TownFriend f, bool announce = true)
        {
            long now = Clock.Now.TotalMinutes;
            int today = Clock.Today.TotalDays;
            if (!HasShop || now < _nextFriendVisit || f.LastReferralDayPlusOne > 0 && today + 1 - f.LastReferralDayPlusOne < 4
                || _eventReferrals.Any(v => v.FriendId == f.Person)
                || MyShops.Any(s => s.Sim.ActiveCustomers.Any(c => c.ReferredBy == f.Person))) return;
            // A first introduction shows how word of mouth works. Future ones stay occasional.
            if (!f.ChapterReferralDue && _nextFriendVisit != 0 && !Random.Chance(.35)) return;
            string name = CityPerson(f.Person).Name;
            bool business = f.Person is "life_enterprise" or "life_teacher" or "res_coder" or "life_chef" or "life_maker"
                || City.HasPlace(CityPersonState(f.Person)?.WorkPlaceId) &&
                    City.GetPlace(CityPersonState(f.Person).WorkPlaceId).Kind == PlaceKind.Wholesaler;
            int count = business && Relation(f.Person) >= 15 ? 3 : 1;
            var shop = MyShops.Where(s => IsCompetingRetailShop(s, false)
                    && !_eventReferrals.Any(v => v.ShopId == s.Place.Id))
                .OrderByDescending(s => (f.Game == "oldmarket_visit" || business) && s.RetailKind == "computer")
                .ThenBy(s => s.Place.Id, StringComparer.Ordinal)
                .Select(s => (Store: s, Goods: FriendVisitProducts(s)))
                .FirstOrDefault(pair => pair.Goods.Length > 0);
            // Non-shelf businesses use their existing quote, escrow and delivery rules.
            var target = count == 3 || shop.Store == null ? FindReferralShop(count) : null;
            if (target?.RetailKind == "computer" && !target.Sim.BuildOrdersUnlocked) target = null;
            if (target != null)
            {
                var quote = QuoteIndustryReferral(target, count);
                quote.Id = $"friend:{f.Person}:{now}";
                quote.Introducer = f.Person;
                quote.Client = name + (count == 1 ? "介绍的朋友" : "介绍的采购小组");
                _cityReferrals.Add(quote);
                f.LastVisit = $"{quote.Client}想订{quote.ProductName} ×{count}。去{ShopTitle(target)}的订单页看看。";
            }
            else
            {
                if (shop.Store == null) return;
                var item = shop.Goods[ConversationSeed(f.Person + today) % Math.Min(3, shop.Goods.Length)];
                Money reference = item.Part?.BasePrice ?? Gifts.Get(item.Id).Price;
                Money budget = reference.Scale(Random.Range(1.04, 1.32));
                ScheduleFriendVisit(shop.Store, f.Person, item, budget.Cents, returning: false);
                f.LastVisit = $"朋友想买{item.Name}，预算{budget}。我让他明天 9 点后去{ShopTitle(shop.Store)}看看。";
            }
            f.ChapterReferralDue = false;
            f.LastReferralDayPlusOne = today + 1;
            _nextFriendVisit = now + 1440;
            RememberSocial(f.Person, f.LastVisit);
            if (announce) Say($"{name} · {f.LastVisit}");
        }

        private void ScheduleFriendVisit(OwnedShop shop, string person, EventStock item, long budget, bool returning)
        {
            long earliest = (Clock.Today.TotalDays + 1L) * 1440 + 9 * 60;
            _eventReferrals.Add(new EventReferral
            {
                ShopId = shop.Place.Id, RetailKind = shop.RetailKind, FriendId = person,
                FriendReturn = returning, Product = item, Remaining = 1, BudgetCents = budget,
                Earliest = earliest, Expires = earliest + 3 * 1440
            });
        }

        private static int DisplayedForFriend(OwnedShop shop, EventReferral visit) =>
            visit.Product.Part is PartDef part ? shop.Sim.OnShelf(part) : shop.Sim.OnShelfGoods(visit.Product.Id);

        // A local introduction can wait for a morning delivery, but never reserves stock
        // or guarantees a sale. Price, shelf and queue checks still happen on arrival.
        private bool WaitingForFriendDelivery(OwnedShop shop, EventReferral visit, long now)
        {
            if (string.IsNullOrEmpty(visit.FriendId) || visit.Product == null || now < visit.Earliest
                || now >= visit.Earliest + 180 || DisplayedForFriend(shop, visit) > 0) return false;
            var kind = visit.Product.Part == null ? PurchaseGoodsKind.Gift : PurchaseGoodsKind.Part;
            if (PendingProcurementCount(shop, kind, visit.Product.Id) > 0) return true;
            // Allow the opening shift to dispatch a scheduled purchase before the visitor sets out.
            return now < visit.Earliest + 15 && FriendPurchasePlanned(shop, visit, kind, Clock.Today.TotalDays);
        }

        private bool FriendPurchasePlanned(OwnedShop shop, EventReferral visit, PurchaseGoodsKind kind, int day)
        {
            return ShopStaff(shop, EmployeeRole.Buyer).Any(b =>
                b.PurchasePlan is { Daily: true } plan && plan.ScheduledOn(day)
                && (plan.InventoryThreshold
                    ? AppliesToEmployeePurchase(ProcurementPolicyFor(shop.Place.Id, kind, visit.Product.Id), b.Id)
                    : plan.Items.Any(line => line.Kind == kind && line.PartId == visit.Product.Id)));
        }

        public Money? FriendBudgetFor(OwnedShop shop, string productId)
        {
            if (shop == null || string.IsNullOrEmpty(productId)) return null;
            var visit = _eventReferrals.FirstOrDefault(r => !string.IsNullOrEmpty(r.FriendId)
                && r.ShopId == shop.Place.Id && r.Product?.Id == productId && r.BudgetCents > 0);
            return visit == null ? (Money?)null : Money.FromCents(visit.BudgetCents);
        }

        public string FriendShopLead(OwnedShop shop)
        {
            var v = _eventReferrals.FirstOrDefault(r => !string.IsNullOrEmpty(r.FriendId) && r.ShopId == shop.Place.Id);
            if (v?.Product == null) return null;
            string when = v.Earliest / 1440 > Clock.Today.TotalDays ? "明天 9 点后"
                : v.Earliest > Clock.Now.TotalMinutes ? "今天 9 点后"
                : WaitingForFriendDelivery(shop, v, Clock.Now.TotalMinutes) ? "等货到再" : shop.Sim.IsOpen ? "准备" : "下次开门时";
            string visit = v.FriendReturn ? "再来" : "来店";
            return $"{CityPerson(v.FriendId)?.Name ?? "街坊"}的朋友{when}{visit} · {v.Product.Name} · 预算 {Money.FromCents(v.BudgetCents)}";
        }

        public string FriendShelfStatus(OwnedShop shop, out bool ready)
        {
            ready = false;
            var v = _eventReferrals.FirstOrDefault(r => !string.IsNullOrEmpty(r.FriendId) && r.ShopId == shop.Place.Id);
            if (v?.Product == null) return null;
            int count = DisplayedForFriend(shop, v);
            if (WaitingForFriendDelivery(shop, v, Clock.Now.TotalMinutes))
                return "在等这批货，最晚等到中午。";
            var price = EventPrice(shop, v.Product);
            if (count < 1)
            {
                var kind = v.Product.Part == null ? PurchaseGoodsKind.Gift : PurchaseGoodsKind.Part;
                var status = PendingProcurementCount(shop, kind, v.Product.Id) > 0 ? "补货在途"
                    : v.Earliest / 1440 == Clock.Today.TotalDays + 1 && FriendPurchasePlanned(shop, v, kind, Clock.Today.TotalDays + 1)
                        ? "已售罄，明天有补货计划" : "架上缺货，记得补货";
                return status + (price.Cents > v.BudgetCents ? $" · 现价超预算 {Money.FromCents(price.Cents - v.BudgetCents)}" : "。");
            }
            if (price.Cents > v.BudgetCents) return $"在架 {count} 件 · 标价 {price}，超出预算 {Money.FromCents(price.Cents - v.BudgetCents)}";
            ready = true;
            return $"在架 {count} 件 · 标价 {price}，在预算内" + (v.FriendReturn ? "" : "，还会比价");
        }

        private void CancelFriendVisit(EventReferral visit)
        {
            if (string.IsNullOrEmpty(visit.FriendId)) return;
            var f = Friend(visit.FriendId);
            f.LastVisit = $"朋友没赶上营业时间，这次没买到{visit.Product.Name}。";
            Say($"{CityPerson(f.Person)?.Name ?? "街坊"} · {f.LastVisit}");
            RememberSocial(f.Person, f.LastVisit);
        }

        private void FriendOrderUpdate(CityReferralOffer offer, string result)
        {
            if (offer?.Id?.StartsWith("friend:", StringComparison.Ordinal) != true || string.IsNullOrEmpty(offer.Introducer)) return;
            var f = Friend(offer.Introducer);
            f.LastVisit = $"{offer.Client} · {offer.ProductName} ×{offer.Count} · {result}";
            RememberSocial(f.Person, f.LastVisit);
        }

        private void FinishFriendVisit(OwnedShop shop, ShopCustomer customer, bool paid)
        {
            if (string.IsNullOrEmpty(customer.ReferredBy)) return;
            var f = Friend(customer.ReferredBy);
            var item = new EventStock { Id = customer.ReferralProductId, Count = 1, ExpiryDay = -1 };
            string result = paid ? $"买了{item.Name} · 实收 {customer.Spend}" : customer.Reason switch
            {
                LeaveReason.NoStock => $"没找到{item.Name}",
                LeaveReason.OverBudget => $"觉得{item.Name}超出了预算",
                LeaveReason.Impatient => "排队太久，先走了",
                LeaveReason.ShopClosed => "赶上打烊了",
                LeaveReason.TooExpensive => $"看了{item.Name}，没超预算，但想再比比价",
                _ => $"这次没买{item.Name}"
            };
            bool retry = !paid && !customer.FriendReturn && (customer.Reason is LeaveReason.NoStock or LeaveReason.OverBudget)
                && Relation(f.Person) >= FriendReturnRelation && customer.RetailBudgetCents > 0
                && !_eventReferrals.Any(v => v.ShopId == shop.Place.Id || v.FriendId == f.Person);
            if (retry)
            {
                ScheduleFriendVisit(shop, f.Person, item, customer.RetailBudgetCents, returning: true);
                f.LastVisit = $"{ShopTitle(shop)} · 朋友{result}。我约他明天 9 点后再来一次，预算 {Money.FromCents(customer.RetailBudgetCents)}。";
            }
            else
                f.LastVisit = $"{ShopTitle(shop)} · {(customer.FriendReturn ? "朋友回访，" : "介绍的朋友")}{result}";
            RememberSocial(f.Person, f.LastVisit);
            if (!paid) Say($"{customer.ReferrerName} · {f.LastVisit}");
        }

    }
}
