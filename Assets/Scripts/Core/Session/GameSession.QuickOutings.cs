using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private static readonly string[] QuickGames =
            { "leisure_billiards", "ktv", "park_walk", "hike", "fishing", "dinner", "bar" };

        private static string InterestGame(string id) => RelationshipMoments.For(id)?.Activity;

        // Keep agreed destinations available alongside the companion’s own interests.
        private IEnumerable<string> QuickGamesFor(string[] people)
        {
            if (people.Length != 1) return QuickGames;
            string id = people[0];
            string activity = SocialDestination(id);
            if (activity == null && FriendOf(id)?.Game == "football") activity = CityLifeCatalog.FootballPenaltyId;
            if (activity == null || QuickGames.Contains(activity)) activity = PreferredOuting(id) == "leisure_claw" ? "leisure_claw" : InterestGame(id);
            var games = QuickGames.AsEnumerable();
            if (FamiliarGame(id) is string favorite && !QuickGames.Contains(favorite)) games = games.Append(favorite);
            if (activity != null && !games.Contains(activity)) games = games.Append(activity);
            if (MonthlyLife.TryGetValue(id, out var residents) && !games.Contains(residents[5].Game))
                games = games.Append(residents[5].Game);
            if (!games.Contains("oldmarket_visit") && CanBringTools(id)) games = games.Append("oldmarket_visit");
            return games;
        }

        public sealed class QuickOuting
        {
            public CityActivityDefinition Game;
            public Place Place;
            public long Start;
            public Money Price, Fare;
            public bool OfferTaxi;
            public string Blocker;
            internal string Guest;
        }

        public string QuickOutingBlocker(string id)
        {
            if (IsGameOver || _sleeping || IsWorking || Racing) return "忙完这件事再出发吧";
            if (IsBarWalkIn(RunningCityActivity)) return "先在酒单点「喝完结算」，再一起出发";
            if (CityActivityExclusive) return "先结束当前活动";
            if (Trip != null || CityIntent != null) return "到地方再一起出发吧";
            return FriendBusy(id);
        }

        private QuickOuting QuickPlan(string game, string[] people)
        {
            var def = CityLifeCatalog.Activity(game);
            if (def == null || !QuickGamesFor(people).Contains(game) || !City.HasPlace(def.VenueId)
                || def.WalkInCapacity(0) <= people.Length) return null;
            var place = City.GetPlace(def.VenueId);
            if (CityActivityVenueAccessBlocker(place) != null) return null;
            long now = Clock.Now.TotalMinutes;
            var q = new QuickOuting { Game = def, Place = place, Price = VenueServicePayment(def, 0, people.Length + 1, false) };
            if (!Ledger.CanAfford(q.Price)) q.Blocker = "现金不足";
            else if (CurrentPlace == place && people.All(CitySamePlace))
            {
                q.Start = now;
                q.Blocker = PendingVenueActivity(place) != null ? "已有预约"
                    : VenueServiceBlocker(game, 0, walkInCompanions: people);
            }
            else if (CurrentPlace == place) q.Blocker = "对方还没到场";
            else
            {
                if (LeaveBlocker is string why) { q.Blocker = why; return q; }
                int playerMinutes = CityTravelMinutes(place);
                // Quote a cab without changing the player's travel mode or booking an outing.
                bool cab = Vehicle == VehicleKind.Taxi;
                if (cab || Vehicle == VehicleKind.Walk && playerMinutes > CityArrivalWindowMinutes - 3)
                {
                    var taxi = CommuteVehicle(VehicleKind.Taxi);
                    var route = PlanTrip(place.NodeId, StandOf(place), out double meters, taxi);
                    if (route == null || BlockedDistrictOnTrip(route) > 0 || !CanUse(VehicleKind.Taxi)
                        || CarriedKg > taxi.CargoCapacity * PCShopSell.Core.Home.Backpack.KgPerSpace + 1e-9)
                    { q.Blocker = "暂时不能打车"; return q; }
                    playerMinutes = Math.Max(1, route.EstimateRemainingMinutes(Time.SecondsPerMinuteAt1x));
                    q.Fare = Vehicles.TaxiFare(meters);
                    q.OfferTaxi = !cab;
                    if (!Ledger.CanAfford(q.Price + q.Fare)) { q.Blocker = "加上路费钱不够"; return q; }
                }
                int minutes = playerMinutes;
                foreach (string id in people)
                {
                    var route = PlanCityRoute(CityPersonState(id), place.Id, now);
                    if (route == null) { q.Blocker = "对方来不及赶到"; return q; }
                    minutes = Math.Max(minutes, (int)(route.ArriveMinute - now));
                }
                // An agreed destination may need a longer trip. Both parties still travel,
                // and the normal opening hours, schedule checks and arrival grace apply.
                int horizon = people.Length == 2 && OutingGuest(people[0], game) == people[1]
                    || people.Length == 1 && (PreferredOuting(people[0]) == game
                    || SocialDestination(people[0]) == game || NextProject(people[0])?.Game == game || InterestGame(people[0]) == game
                    || game == "oldmarket_visit" || FamiliarGame(people[0]) == game || game == "fishing" && people[0] == "res_grandpa") ? 120 : CityArrivalWindowMinutes;
                if (minutes > horizon - 3) return null;
                q.Start = now + minutes + 3;
                q.Blocker = !CityVenueFits(place, q.Start, def.Minutes) ? "这个时段不营业"
                    : CityActivityBlockerForVenue(def, people, q.Start, false, place, playerTravel: playerMinutes);
            }
            return q;
        }

        private static string ReplayGame(string game) => game switch
        {
            "coaster" or "social_52" => "bar",
            "social_48" or "social_50" => "ktv",
            "hotpot" => "dinner",
            "football" => CityLifeCatalog.FootballPenaltyId,
            _ => game
        };

        private static bool AnotherWalk(string game, string last) =>
            (game is "park_walk" or "hike") && (last is "park_walk" or "hike");

        private static string WalkPlanLabel(string game) => game switch
        {
            "fishing" => "下次一起钓鱼",
            "ktv" => "下次一起唱歌",
            "bar" => "下次比一局杯垫",
            "leisure_billiards" => "下次打台球",
            "leisure_claw" => "一起去抓娃娃",
            _ => "下次一起吃饭"
        };

        private static string WalkFollowUp(string game) => game switch
        {
            "fishing" => "还记得湖边那圈水花吗？去青湾钓两竿？",
            "ktv" => "湖边没唱完的那首，去歌房接着唱？",
            "bar" => "上次说好比一局杯垫。今晚去酒吧？",
            "leisure_billiards" => "上次说的台球，今天去打一局？",
            "leisure_claw" => "上次你送我的那款，我也想亲手抓一次。一起去吗？",
            _ => "散步时说好一起吃顿饭，今天有空吗？"
        };

        private bool OnWalkWith(CityActivity walk, string id) => walk != null && RunningCityActivity == walk
            && IsParkWalkActivity(walk) && walk.Participants.Length == 1
            && walk.Participants[0].PersonId == id && walk.Participants[0].Phase == CityParticipantPhase.Participating
            && CitySamePlace(id) && !IsGameOver;

        // Only one suggestion per conversation. Avoid repeating the last suggestion
        // or pointing to a venue the player cannot reach in the current district.
        public (string Game, string Line, string Label) TalkOnWalk(CityActivity walk, string id)
        {
            if (!OnWalkWith(walk, id) || PreferredOuting(id) != null || walk.Choices.Contains("lake-talk")) return default;
            (string game, string text) = id switch
            {
                "res_grandpa" => ("fishing", "看见那圈水花了没？以前下夜班，我总拎着小凳子去青湾。鱼竿还在，就是少了个一块儿坐的人。"),
                ClassmateId => ("fishing", "那圈水花一散，我才发现自己好久没从屏幕前抬头了。上回钓鱼，手机掉进桶里，鱼倒是一条没钓着。"),
                Npcs.Lin => ("leisure_billiards", "小时候咱俩趴在长椅上打弹珠，你总说我手伸过线了。换张台球桌，还敢跟我比吗？"),
                Npcs.Jie => ("ktv", "听，对岸在唱我店里以前循环放的那首歌！我一开口，店员就把音量拧大。你说气不气？"),
                Npcs.Landlady => ("dinner", "以前带人看完房，我就在这儿啃馒头。街口那家小馆子开了这么久，我还没进去坐过。"),
                "res_cook" => ("dinner", "隔着湖都闻到葱油味儿了。每天给别人炒一百盘菜，轮到我吃饭，站在灶边就扒完了。"),
                "life_chef" => ("dinner", "对岸那家店，一到饭点窗上全是雾。我一直想去尝尝他们的家常菜，坐下来当一回客人。"),
                CityLifeCatalog.CousinId => ("bar", "昨晚修完一台风扇，我拿垫片在桌上推着玩。要是换成酒吧的杯垫，准能贴着桌边停下。"),
                _ => (InterestGame(id) ?? CityPerson(id)?.Interest, null)
            };
            var last = FriendOf(id)?.LastWalkIdea;
            foreach (var candidate in new[] { game, "ktv", "bar", "dinner", "fishing" }.Distinct())
            {
                if (candidate == last || candidate is not ("fishing" or "ktv" or "bar" or "dinner" or "leisure_billiards")) continue;
                var def = CityLifeCatalog.Activity(candidate);
                if (def == null || !City.HasPlace(def.VenueId) || def.WalkInCapacity(0) < 2
                    || CityActivityVenueAccessBlocker(City.GetPlace(def.VenueId)) != null) continue;
                string prompt = (candidate == game ? text : null) ?? (candidate switch
                {
                    "fishing" => "那圈水花看见了吗？要是带了鱼竿，今天说不定能加个菜。",
                    "ktv" => "听见对岸在唱什么了吗？我跟着哼了半天，一到副歌就忘词。",
                    "bar" => "看那块打水漂的石头，刚好停在荷叶边上。上次我在酒吧推杯垫，可没这准头。",
                    "leisure_billiards" => "沿着栏杆瞧过去，像不像台球桌的边？我倒有点手痒了。",
                    _ => "走到这里，风里都带着饭香。你平时一个人吃饭吗？"
                });
                walk.Choices = walk.Choices.Append("lake-talk").ToArray();
                Friend(id).LastWalkIdea = candidate;
                return (candidate, CityTalk(id, "life", false, true, lifeLine: prompt), WalkPlanLabel(candidate));
            }
            return default;
        }

        public bool SuggestNextOuting(CityActivity walk, string id, string game)
        {
            if (!OnWalkWith(walk, id) || string.IsNullOrEmpty(game) || !walk.Choices.Contains("lake-talk")
                || FriendOf(id)?.LastWalkIdea != game || PreferredOuting(id) != null) return false;
            var f = Friend(id);
            f.NextOuting = game;
            f.NextOutingUntil = Clock.Now.TotalMinutes + 5 * 1440;
            RememberSocial(id, "在湖边说好，" + WalkPlanLabel(game) + "。");
            return true;
        }

        // 自己约的活动不设冷却。拒绝过的邀请和刚玩过的项目，换个人也别接着推。
        private static string OutingDayKey(string game, bool suggested = false) =>
            (suggested ? "outing:ask:" : "outing:play:") + (game == "hike" ? "park_walk" : ReplayGame(game));

        private bool RecentSuggestion(string game)
        {
            int today = Clock.Today.TotalDays;
            if (_cityTopicDay.TryGetValue(OutingDayKey(game), out int played) && today - played < 3
                || _cityTopicDay.TryGetValue(OutingDayKey(game, true), out int asked) && today - asked < 2) return true;
            // 旧档仍可用每人的最后一次同行记录。
            return _friends.Values.Any(f => f.Outings > 0 && today - f.LastPlayed / 1440 < 3
                && (ReplayGame(f.Game) == game || AnotherWalk(game, f.Game)));
        }

        private QuickOuting SuggestQuickGame(string id, bool firstBreak)
        {
            var replay = ReplayGame(FriendOf(id)?.Game);
            var interest = InterestGame(id) ?? CityPerson(id)?.Interest;
            var people = new[] { id };
            var story = SocialDestination(id);
            // Start with a short, playable break. A rematch should fit both schedules too.
            bool repair = firstBreak && CanBringTools(id);
            var games = firstBreak && story == null && !repair
                ? new[] { "leisure_billiards", "park_walk", "bar", "fishing", "hike", "ktv", "dinner" }
                : QuickGamesFor(people);
            var wanted = PreferredOuting(id);
            string personal = repair ? "oldmarket_visit" : firstBreak ? (MyShops.Any(s => s.RetailKind == "restaurant") ? "fishing" : "hike") : NextPastime(id);
            foreach (var game in games.OrderByDescending(g => g == story).ThenByDescending(g => g == wanted)
                .ThenByDescending(g => g == personal && (firstBreak || FriendOf(id)?.FavoriteVisits is null or 0 || replay != g))
                .ThenBy(g => AnotherWalk(g, replay))
                .ThenByDescending(g => g == replay && (g is "leisure_billiards" or "fishing" or "bar" or "ktv" || g == CityLifeCatalog.FootballPenaltyId))
                .ThenBy(g => g == replay)
                .ThenByDescending(g => !firstBreak && g == interest))
            {
                if (!firstBreak && game != story && game != wanted && RecentSuggestion(game)) continue;
                var plan = QuickPlan(game, people);
                if (plan == null || plan.Blocker != null) continue;
                // Don't suggest spending the player's remaining cash on their first break.
                if (firstBreak && (plan.Price + plan.Fare).Cents > Ledger.Balance.Cents / 10) continue;
                return plan;
            }
            return null;
        }

        private string OutingInvitationText(TownFriend f, bool firstBreak)
        {
            if (firstBreak && f.InvitationGame == "oldmarket_visit" && CanBringTools(f.Person))
                return "旧物摊的电脑响得像拖拉机。一起去清清风扇？隔壁还留了件你店里能卖的配件。";
            if (ChapterRoute(f.Person) is { } route && route.Game == f.InvitationGame) return route.Plan;
            if (NewPlan(f.Person) is { } change && change.Game == f.InvitationGame)
                return $"我去{City.GetPlace(CityLifeCatalog.Activity(change.Game).VenueId).Name}{change.Topic}，一起吗？";
            if (NextProject(f.Person) is { } project && project.Game == f.InvitationGame) return project.Ask;
            if (f.InvitationGame == PreferredOuting(f.Person)) return WalkFollowUp(f.InvitationGame);
            if (f.InvitationGame == ReplayGame(f.Game) && !string.IsNullOrWhiteSpace(f.FollowUp)
                && f.Game is "leisure_billiards" or "coaster" or "fishing" or "ktv" or "football" or "dinner")
                return f.Game == "coaster" ? "来酒吧坐坐？" + f.FollowUp : f.FollowUp;
            if (f.ParkVisits > 0 && f.InvitationGame is "hike" or "park_walk")
                return $"下回去公园{NextWalk(f.Person).Title}，一起吗？";
            if (FamiliarGame(f.Person) == f.InvitationGame && PersonalInvitation(f.Person) is string personal) return personal;
            string ask = f.InvitationGame switch
            {
                "leisure_billiards" => "打局台球吗？就一局，四十分钟。",
                "park_walk" => "一起去公园走走？不用花钱。",
                "bar" => "来酒吧推两局杯垫？",
                "fishing" => "去钓鱼吧？今天说不定能钓条大的。",
                "ktv" => "一起去唱首歌？我想试试合唱。",
                "hike" => "去公园走一圈？路上聊聊。",
                "oldmarket_visit" => "去旧物市场转转？我想看看今天摆了什么。",
                "leisure_claw" => "去试试那台抓娃娃机？",
                "expo_comic" => "潮玩展开了，一起去看看？",
                CityLifeCatalog.FootballPenaltyId => "去球场踢两脚？",
                _ => "一起去吃顿家常饭？"
            };
            return firstBreak ? "店里有人帮忙了？" + ask : ask;
        }

        // Route searches run when suggesting, opening or confirming a plan, never on a HUD tick.
        public IEnumerable<QuickOuting> QuickOutings(params string[] people)
        {
            if (people == null || people.Length is < 1 or > 2 || people.Any(id => QuickOutingBlocker(id) != null))
                return Array.Empty<QuickOuting>();
            string invited = people.Length == 1 ? InvitedGame(people[0]) : null;
            var last = ReplayGame(FriendOf(people[0])?.Game);
            var wanted = people.Length == 1 ? PreferredOuting(people[0]) : null;
            string interest = InterestGame(people[0]) ?? CityPerson(people[0])?.Interest;
            string story = people.Length == 1 ? SocialDestination(people[0]) : null;
            return QuickGamesFor(people).Select(game => QuickPlan(game, people)).Where(q => q != null)
                .OrderBy(q => q.Blocker != null).ThenByDescending(q => q.Game.Id == invited)
                .ThenByDescending(q => q.Game.Id == story)
                .ThenByDescending(q => q.Game.Id == wanted).ThenByDescending(q => q.Place == CurrentPlace)
                .ThenByDescending(q => q.Game.Id == interest)
                .ThenBy(q => AnotherWalk(q.Game.Id, last))
                .ThenByDescending(q => q.Game.Id == last).ToArray();
        }

        public QuickOuting QuickOutingNow(string id, string game)
        {
            if (QuickOutingBlocker(id) != null) return null;
            string guest = OutingGuest(id, game);
            if (guest != null && !GuestCanJoin(guest)) return null;
            var people = guest == null ? new[] { id } : new[] { id, guest };
            if (QuickPlan(game, people) is not { Blocker: null } plan) return null;
            if (guest != null && (CurrentPlace == plan.Place || CompetitionInvitationCooldown(guest, plan.Start) != null
                || CompetitionInvitationCooldown(id, plan.Start) != null)) return null;
            plan.Guest = guest;
            return plan;
        }

        public bool StartQuickOuting(string game, params string[] people) => StartOuting(game, people, null);

        public bool ConfirmQuickOuting(QuickOuting plan, params string[] people) =>
            plan?.Game != null && plan.Blocker == null && StartOuting(plan.Game.Id, people, plan);

        private bool StartOuting(string game, string[] people, QuickOuting accepted)
        {
            if (people == null || people.Length is < 1 or > 2 || people.Distinct().Count() != people.Length) return false;
            foreach (var id in people)
                if (QuickOutingBlocker(id) is string why) return Fail(why);
            string guest = accepted?.Guest;
            if (guest != null)
            {
                if (people.Length != 1 || OutingGuest(people[0], game) != guest || !GuestCanJoin(guest))
                    return Fail("同行安排有变化，请重新确认。");
                people = new[] { people[0], guest };
            }
            var q = QuickPlan(game, people);
            if (q == null || q.Blocker != null) return Fail(q?.Blocker ?? "这个地方暂时去不了");
            if (accepted == null ? q.OfferTaxi : accepted.OfferTaxi != q.OfferTaxi
                || accepted.Fare != q.Fare || accepted.Price != q.Price || accepted.Place != q.Place)
                return Fail("出行方式或费用有变化，请重新确认。");
            if (guest != null && (CurrentPlace == q.Place || CompetitionInvitationCooldown(guest, q.Start) != null
                || CompetitionInvitationCooldown(people[0], q.Start) != null)) return Fail("同行安排有变化，请重新确认。");
            if (CurrentPlace == q.Place)
            {
                if (!SelectVenueService(game, 0, walkInCompanions: people)) return false;
                if (people.Length == 1) ConfirmFriendPlan(people[0], game);
                foreach (string id in people) { ReadFriendMessage(id); CheckBarIntroduction(id); }
                return true;
            }
            if (q.OfferTaxi && !SetVehicle(VehicleKind.Taxi)) return false;
            string source = (q.OfferTaxi ? OutingCabPrefix : "friends:") + (guest == null ? "" : CircleSource) + _nextCityActivity;
            var outing = ScheduleCityActivity(game, people, q.Start, sourceId: source);
            if (outing == null)
            {
                if (q.OfferTaxi) SetVehicle(VehicleKind.Walk);
                return false;
            }
            outing.Reminder = true;
            if (!GoToCityActivity(outing.Id))
            {
                EndCityActivity(outing, CityActivityPhase.Cancelled, "没能出发，改天再约", Clock.Now.TotalMinutes);
                RestoreOutingWalk(outing);
                return false;
            }
            if (people.Length == 1 || guest != null) ConfirmFriendPlan(people[0], game);
            foreach (var id in people) { ReadFriendMessage(id); CheckBarIntroduction(id); }
            return true;
        }

        private const string OutingCabPrefix = "friends:cab:";
        private void RestoreOutingWalk(CityActivity outing)
        {
            if (Trip == null && Vehicle == VehicleKind.Taxi && outing?.SourceId?.StartsWith(OutingCabPrefix, StringComparison.Ordinal) == true)
                SetVehicle(VehicleKind.Walk);
        }

        public static bool IsQuickOuting(CityActivity a) =>
            a?.SourceId?.StartsWith("friends:", StringComparison.Ordinal) == true;

        // Use the same counter/payment path as a walk-in. No charge on navigation or cancellation.
        public bool TryBeginQuickOuting(string activityId)
        {
            if (activityId == null || CurrentPlace == null) return false;
            var a = FindPendingVenueActivity(CurrentPlace, activityId);
            if (!IsQuickOuting(a) || a.ServiceConfirmed || !PrepareVenueCompanions(CurrentPlace, a.Id)) return false;
            return SelectVenueService(a.DefinitionId, 0, a.Id);
        }
    }
}
