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
        public string InvitationGame, InvitationText, RaceTrack, PartnerIdea;
        public int RaceDay, LotDayPlusOne, NextRaceOfferDay, LastRaceDayPlusOne;
        public string LastWalkIdea, NextOuting;
        public string InvitationGuest, LastTablemate, ProposedGuest, HeardSceneAt;
        public int ProposedUntil, BenchPurchaseDayPlusOne;
        public int ParkVisits, WalkIntroAfter;
        public GameSession.OutingRule LastWalkRule;
        public bool LastSpecialty;
        public int TableVisits, PotVisits, LastTablePlay, CoasterGames, DuetVisits, DockVisits, ClawVisits, Repairs;
        public string LastWalkIntroduction;
        public int LastCircleDay, FavoriteVisits, FootballWins, FootballLosses, FootballDraws;
        public int LastSongPlusOne, BestChorus, FishingWins, FishingLosses, FishingDraws;
        public int LastShopSuggestionDay;
        public bool AskedForAdvice;
        public long NextOutingUntil;
        public long LastPlayed, MessageAt, Until;
        public int SuccessfulVisits, Outings, LastCoasterNightPlusOne, CoasterMatchesTonight, LastReferralDayPlusOne, LastIntroductionDayPlusOne;
        public bool Unread;
        public int ChapterChoice, ChapterLaterDay, ChapterDeferredDay;
        public bool HelpedProject;
        public int ProjectChoice, ProjectAskedDay, ProjectReplyDay;
        public int HeardLife, SharedLife, LifeReplyDay;
        public bool LifeNearby;
        public int LastLifeIndex, LastLifeJoined, LifeNewsMask, LifePlayedMask;
        public string ProjectStartedDuring;
        public int PoolWins, PoolLosses, PoolDraws;
        public string BestFish, PetName, PetStore;
        public bool PetDog;
        public int PetCoat, PetReturnDay;
        public string RegularStore;
        public int RegularRecipe, RegularAfter;
        public bool ChapterRead, ChapterEchoRead, ChapterReferralDue, ChapterNearby;
        public string ChapterStartedDuring;
        public TownFriend Copy() => (TownFriend)MemberwiseClone();
    }

    public sealed partial class SaveData
    {
        public TownFriend[] townFriends;
        public string[] recentNotices, recentNoticeAuthors;
        public long nextFriendMessage, nextFriendVisit, nextHoldingMessage;
        public int shopSuggestionAfterDay;
    }

    public sealed partial class GameSession
    {
        private readonly Dictionary<string, TownFriend> _friends = new Dictionary<string, TownFriend>();
        private const int FriendReturnRelation = 30;
        private long _nextFriendMessage, _nextFriendVisit, _nextHoldingMessage;
        public int ShopSuggestionAfterDay { get; private set; }
        public void SetShopSuggestionAside() => ShopSuggestionAfterDay = Clock.Today.TotalDays + 1;

        // 通知仅供回看。读档时不重发、不把历史记录算作新来信。
        public readonly List<(string Text, string Author)> RecentNotices = new();
        private void SaveTownFriends(SaveData d)
        {
            d.recentNotices = RecentNotices.Select(x => x.Text).ToArray();
            d.recentNoticeAuthors = RecentNotices.Select(x => x.Author ?? "").ToArray();
            d.townFriends = _friends.Values.Select(f => f.Copy()).ToArray();
            d.nextFriendMessage = _nextFriendMessage;
            d.nextHoldingMessage = _nextHoldingMessage;
            d.nextFriendVisit = _nextFriendVisit;
            d.shopSuggestionAfterDay = ShopSuggestionAfterDay;
        }

        private void RestoreTownFriends(SaveData d)
        {
            RecentNotices.Clear();
            if (d.recentNotices != null)
                for (int i = Math.Max(0, d.recentNotices.Length - 50); i < d.recentNotices.Length; i++)
                    if (!string.IsNullOrWhiteSpace(d.recentNotices[i]))
                        RecentNotices.Add((d.recentNotices[i], d.recentNoticeAuthors?.ElementAtOrDefault(i)));
            _friends.Clear();
            foreach (var f in d.townFriends ?? Array.Empty<TownFriend>())
                if (!string.IsNullOrEmpty(f?.Person))
                {
                    var loaded = f.Copy();
                    // JsonUtility can round-trip missing optional references as empty strings.
                    if (string.IsNullOrEmpty(loaded.InvitationGuest)) loaded.InvitationGuest = null;
                    if (string.IsNullOrEmpty(loaded.ProposedGuest)) loaded.ProposedGuest = null;
                    if (string.IsNullOrEmpty(loaded.IntroducedBy)) loaded.IntroducedBy = null;
                    // 早期存档只留了最近一次出游，能辨认出公园时从第二次接上。
                    if (loaded.ParkVisits == 0 && loaded.Game is "park_walk" or "hike") loaded.ParkVisits = 1;
                    _friends[f.Person] = loaded;
                }
            _nextFriendMessage = d.nextFriendMessage;
            _nextHoldingMessage = d.nextHoldingMessage;
            _nextFriendVisit = d.nextFriendVisit;
            ShopSuggestionAfterDay = d.shopSuggestionAfterDay;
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

        public static string FriendInvitationNotice(string name, string text) => $"{name}：“{text}”  [K] 通讯录";

        public string FriendInvitation(string id)
        {
            var f = FriendOf(id);
            return IncomingInvitations != InvitationMode.DoNotDisturb && f?.Until > Clock.Now.TotalMinutes && Workshop.Usable(id)
                ? (string.IsNullOrEmpty(f.InvitationText) ? f.FollowUp : f.InvitationText) : null;
        }

        public string InvitedGame(string id) => FriendInvitation(id) == null ? null : FriendOf(id).InvitationGame;
        public RaceInvitation FriendRace(string id)
        {
            var f = FriendOf(id);
            return f?.InvitationGame == "race" && FriendInvitation(id) != null && f.RaceDay >= Clock.Today.TotalDays
                && City.HasPlace(f.RaceTrack) ? new RaceInvitation { PersonId = id, TrackId = f.RaceTrack, Day = f.RaceDay } : null;
        }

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
            f.InvitationGame = f.InvitationText = f.InvitationGuest = null;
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
            if ((ChapterRoute(id) != null || ChapterToDiscuss(id) != null || f?.ChapterLaterDay > 0)
                && FriendChapterHint(id) is string hint) return hint;
            if (LifeHint(id) is string lately) return lately;
            if (f == null) return PersonalInvitation(id);
            if (PreferredOuting(id) is string plan) return WalkFollowUp(plan);
            if (f.LastPlayed > f.MessageAt && Clock.Now.TotalMinutes - f.LastPlayed <= 5 * 1440 && !string.IsNullOrWhiteSpace(f.Memory))
                return f.Game switch
                {
                    "coaster" or "leisure_billiards" => f.FollowUp,
                    "ktv" or "football" or "dinner" => f.FollowUp,
                    "fishing" or "race" => f.FollowUp,
                    "park_walk" or "hike" => f.FollowUp,
                    _ => null
                };
            return PersonalInvitation(id);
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

        // 打开长椅话题时才记一次提议。朋友刚好就在身边，仍可当面认识。
        public PersonCircleLink WalkIntroductionCandidate(string id)
        {
            var link = FriendToIntroduce(id);
            if (link == null || CitySamePlace(link.PersonId)) return link;
            var f = Friend(id);
            if (f.LastWalkIntroduction == link.PersonId && f.ParkVisits < f.WalkIntroAfter
                || f.ProposedGuest == link.PersonId && Clock.Today.TotalDays <= f.ProposedUntil
                || f.InvitationGuest == link.PersonId && f.Until > Clock.Now.TotalMinutes) return null;
            f.LastWalkIntroduction = link.PersonId;
            f.WalkIntroAfter = f.ParkVisits + 4;
            return link;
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
            string game = IsInteractiveFishingActivity(a) ? "fishing" : def.LogicalId ?? def.Id;
            bool shortVisit = a.State == CityActivityPhase.Interrupted || a.HasPartialSettlement && a.PartialSettlementProgress < .5;
            bool landed = game == "fishing" && _fishing?.ActivityId == a.Id && _fishing.Catches > 0;
            if (shortVisit && !landed) return;
            if (!a.Participants.Any(p => p.PersonId == id && p.Phase == CityParticipantPhase.Participating) || !CitySamePlace(id)) return;
            if (game is not ("dinner" or "hotpot" or "snack" or "bar" or "fishing" or "hike" or "park_walk"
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
            if (game == "bar" && PlayedCoasters(id) && FriendOf(id) is { Game: "coaster" } player)
            {
                // 杯垫已经结算过好感和介绍，散场只记下这次赴约的近况。
                ShareLifeChange(player, game, a);
                return;
            }
            if (landed && FishingCatalog.Get(_fishing.BiggestFishId) is FishDefinition fish)
            {
                var fisher = Friend(id);
                var best = string.IsNullOrEmpty(fisher.BestFish) ? null : FishingCatalog.Get(fisher.BestFish);
                bool record = best == null || fish.Kg > best.Kg;
                if (record) fisher.BestFish = fish.Id;
                memory = IsCircleVisit(a) ? $"青湾钓鱼 · 我钓到{fish.Name} {fish.Kg:0.##} 千克"
                    : $"一起钓到了{fish.Name} · {fish.Kg:0.##} 千克" + (record ? " · 两人新纪录" : $" · 纪录 {best.Kg:0.##} 千克");
                if (_fishing.Catches == 1 && _fishing.GiftedPeople?.Contains(id) == true)
                    memory += " · 送给了" + CityPerson(id).Name;
                follow = $"上次那条{fish.Kg:0.##}千克的{fish.Name}还记得吗？再去试试运气？";
                if (record && !IsCircleVisit(a)) a.EventSettlementNote += "\n和" + CityPerson(id).Name + "的新纪录 · " + fish.Name + $" {fish.Kg:0.##} 千克";
                // A first-cast catch is memorable, but doesn't count as a full outing for referrals or stories.
                if (shortVisit)
                {
                    fisher.Game = game;
                    fisher.Memory = memory;
                    fisher.FollowUp = follow;
                    fisher.LastPlayed = Clock.Now.TotalMinutes;
                    RememberSocial(id, memory);
                    return;
                }
            }
            if (game == "leisure_billiards" && _leisurePlay?.ActivityId == a.Id && _leisurePlay.Billiards is BilliardsPlay pool)
            {
                memory = $"台球 · 你 {pool.PlayerScore} 比 {pool.OpponentScore} {CityPerson(id).Name}";
                follow = Rematch("台球", pool.PlayerScore, pool.OpponentScore);
                if (pool.Finished && pool.Shots > 0 && pool.OpponentName == CityPerson(id).Name)
                {
                    var rival = Friend(id);
                    if (pool.PlayerScore > pool.OpponentScore) rival.PoolWins++;
                    else if (pool.PlayerScore < pool.OpponentScore) rival.PoolLosses++;
                    else rival.PoolDraws++;
                    string series = $"交手 {rival.PoolWins} 胜 {rival.PoolLosses} 负 {rival.PoolDraws} 平";
                    memory += " · " + series;
                    follow = series + "。" + follow;
                    a.EventSettlementNote += "\n" + series;
                }
            }
            PersonalResult(a, id, game, ref memory, ref follow);
            if (!a.HasPartialSettlement && a.State == CityActivityPhase.Completed)
            {
                if (TablePartner(a) == id) RememberMeal(a, id, game, ref memory, ref follow);
                if (game == "fishing" && _fishing?.ActivityId == a.Id && _fishing.Casts > 0) Friend(id).DockVisits++;
                if (game == "leisure_claw" && _leisurePlay?.ActivityId == a.Id && _leisurePlay.Claw is { Attempts: > 0 } machine
                    && machine.Buddy == id)
                {
                    Friend(id).ClawVisits++;
                    if (machine.WishWon)
                    {
                        memory = $"和{CityPerson(id).Name}一起抓到了看中的{Gifts.Get(machine.Wish)?.Name}";
                        OutingLine(a, memory + "。");
                    }
                    else memory = $"和{CityPerson(id).Name}一起抓娃娃 · 抓到 {machine.PrizesWon} 件";
                }
                if (IsKaraokeActivity(a) && a.KaraokeSang && a.ServiceChoice == 0) Friend(id).DuetVisits++;
            }
            if (WalkPartner(a) == id && a.State == CityActivityPhase.Completed && !a.HasPartialSettlement)
            {
                int visit = WalkCount(id);
                var played = NextWalk(id);
                if (PlannedScene(id)?.Game != "hike") Friend(id).ParkVisits = visit + 1;
                if (a.WalkHits > 0)
                {
                    Friend(id).LastWalkRule = played.Rule;
                    if (PlannedScene(id) is { Game: "hike" } plan)
                    {
                        memory = plan.Label;
                        follow = plan.Reaction;
                    }
                    else
                    {
                        bool together = played.Rule != OutingRule.Classic && a.WalkHits >= WalkGoal(played.Game);
                        memory = together ? $"和{CityPerson(id).Name}一起{played.Memory}" :
                            a.WalkStoryAnswered && played.Memory != null ? played.Memory : WalkMemory(played.Game, CityPerson(id).Name, a.WalkHits, visit);
                        follow = together ? "下回有空，再一起出来走走吧。" : $"下回去公园{NextWalk(id).Title}，来吗？";
                        OutingLine(a, memory + "。");
                    }
                }
            }
            if (a.StallPlay != ParkPlay.None && !a.HasPartialSettlement && a.State == CityActivityPhase.Completed)
            {
                var item = StallItem(a);
                memory = $"和{CityPerson(id).Name}在旧物市场{item.Title}";
                follow = item.Story;
                OutingLine(a, memory + "。");
            }
            if (a.CleanedVents == AllVents)
            {
                memory = Friend(id).Repairs++ % 2 == 0 ? "一起把旧电脑的两只风扇清干净了" : "配合着把转动的扇叶刷干净了";
                follow = "摊主说那台老机器安静多了。";
                if (UpcomingFriend(person:id)?.SourceActivityId != a.Id)
                    OutingLine(a, memory + "。");
            }
            string previousVisit = FriendOf(id)?.LastVisit;
            ShareOuting(id, game, memory, follow, a);
            if (FriendOf(id)?.LastVisit is string introduction && previousVisit != introduction
                && UpcomingFriend(person: id)?.SourceActivityId != a.Id)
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
            if (first && !IsGuest(activity, id)) Meet(id, 0);
            var f = Friend(id);
            if (ReplayGame(game) == PreferredOuting(id))
            {
                memory = (game == "leisure_claw" ? "上回聊起的奖品 · " : "湖边说好的那次 · ") + memory;
                f.NextOuting = null;
                f.NextOutingUntil = 0;
            }
            else if (game is "hike" or "park_walk" && PreferredOuting(id) is string plan)
                memory += " · " + WalkPlanLabel(plan);
            _cityTopicDay[OutingDayKey(game)] = Clock.Today.TotalDays;
            f.LastSpecialty = activity != null && (activity.StallPlay != ParkPlay.None
                || game == "dinner" && activity.TablePlayed && VenueSpecialty(id, game).Play != ParkPlay.None);
            f.Game = game;
            f.Memory = memory;
            f.LastPlayed = Clock.Now.TotalMinutes;
            f.Outings++;
            RememberPartnerIdea(f);
            f.FollowUp = follow;
            PassOnFriendInvitation(id);
            _lifeContact[id] = f.LastPlayed;
            RememberSocial(id, memory);
            if (IsGuest(activity, id)) return;
            if (first) Say($"和{CityPerson(id).Name}互留了联系方式。按 K 可以再约。");
            if (LeftStoryForLater(f, activity))
            {
                string plan = ChapterRoute(id).Answer;
                f.FollowUp = $"上次没来得及，哪天再一起{plan}？";
                OutingLine(activity, $"{CityPerson(id).Name}：“{f.FollowUp}”");
                return;
            }
            // 单独约来修机时，没动手不会凭空得到摊主的订单。
            if (activity != null && game == "oldmarket_visit" && activity.Participants.Length == 1
                && !IsCommunityMarketOuting(activity) && activity.CleanedVents != AllVents
                && ChapterRoute(id)?.Game != game && CanBringTools(id) && activity.StallPlay == ParkPlay.None
                && VenueSpecialty(id, game).Play == ParkPlay.None)
            {
                f.FollowUp = "摊主把机器留下了，改天一起接着清灰？";
                OutingLine(activity, f.FollowUp);
                return;
            }
            if (MarketTalkTopic(id) == "硬件批发" && StreetShop != null && f.LotDayPlusOne <= Clock.Today.TotalDays)
            {
                var day = Clock.Today.AddDays(1);
                while (day.IsWeekend) day = day.AddDays(1);
                f.LotDayPlusOne = day.TotalDays + 1;
                string tip = $"{day}我给你留货，电子市场那箱尾货打九折，还能多验一盒。";
                f.LastVisit = tip;
                RememberSocial(id, tip);
                Say($"{CityPerson(id).Name}：“{tip}”");
            }
            else if (f.Outings == 1 && MarketTalkTopic(id) == "硬件批发")
            {
                RememberSocial(id, "认识档口的人，能帮你在电子市场多验一盒尾货。");
                Say($"{CityPerson(id).Name}说：“下次去电子市场看尾货，报我的名字，多拆一盒试试。”");
            }

            ShareLifeChange(f, game, activity);
            if (HelpWithProject(f, game, activity)) return;
            bool completed = FinishFriendChapter(f, activity);
            // 两只都清好时已在摊位安排了来访。只刷一部分仍按普通闲逛处理。
            if (activity?.CleanedVents == AllVents || activity?.StallPlay is > ParkPlay.None) return;
            if (!completed || f.ChapterChoice == 2) PlanFriendVisit(f, announce: activity == null,
                sourceActivityId: activity?.Id ?? (game == "coaster" ? RunningCityActivity?.Id : null));
        }

        // These are suggestions, never appointments. A busy player can safely ignore them.
        private void TickTownFriends(GameTimestamp now)
        {
            if (_skippingToOpeningNight) return;
            if (!IsGameOver && HasShop && now.MinuteOfDay == 9 * 60 && now.TotalMinutes >= _nextFriendVisit)
                foreach (var friend in _friends.Values.Where(f => f.ChapterReferralDue && Workshop.Usable(f.Person))
                    .OrderBy(f => f.ChapterLaterDay))
                {
                    PlanFriendVisit(friend);
                    if (!friend.ChapterReferralDue) break;
                }
            if (IsGameOver || !EventsEnabled || now.MinuteOfDay % 30 != 0 || now.MinuteOfDay < 10 * 60 || now.MinuteOfDay > 21 * 60
                || IncomingInvitations == InvitationMode.DoNotDisturb
                || _sleeping || IsWorking || CityActivityExclusive || Racing || !HasShop
                || CityIntent != null || Trip != null || PendingEvent != null) return;
            if (now.MinuteOfDay >= 11 * 60 && now.MinuteOfDay < 14 * 60 && RegularDinner(now.Date.TotalDays,now.TotalMinutes)) return;
            if (now.TotalMinutes >= _nextHoldingMessage && CheckHoldingIntroductions(now))
            {
                _nextHoldingMessage = now.TotalMinutes + 1440;
                _nextFriendMessage = Math.Max(_nextFriendMessage, now.TotalMinutes + 720);
                return;
            }
            if (now.TotalMinutes < _nextFriendMessage || LatestFriendMessage != null) return;
            bool afterHandover = !Flags.Contains("friends:handover") && QuestCompleted("hire") && MyShops.Any(shop =>
                PlayerManagesShop(shop) && !IsDedicatedVenue(shop.Place)
                && (IsSpecialBusiness(shop) ? SpecialOpen(shop, now, false) : shop.Sim.IsOpenAt(now, false)));
            if (!afterHandover && (TryArrangeIntroduction(now) || TrySendPersonalQuestion(now))) return;
            var recent = _friends.Values.Where(x => x.Outings > 0 && x.LastPlayed > x.MessageAt
                && now.TotalMinutes - x.LastPlayed >= 720 && now.TotalMinutes - x.LastPlayed <= 4 * 1440
                    && (!x.HelpedProject || PreferredOuting(x.Person) != null || now.TotalMinutes - x.MessageAt >= 3 * 1440))
                .OrderByDescending(x => ChapterRoute(x.Person) != null)
                .ThenByDescending(x => PreferredOuting(x.Person) != null)
                .ThenByDescending(x => x.IntroducedBy != null)
                .ThenByDescending(x => x.LastPlayed).Select(x => x.Person);
            // A quiet week need not end the friendship. Re-contact friends in turn, never book on their behalf.
            var returning = _friends.Values.Where(x => x.Outings > 0 && Relation(x.Person) >= 10
                && now.TotalMinutes - Math.Max(x.MessageAt, x.LastPlayed) >= 5 * 1440
                && !x.ChapterReferralDue && x.Until <= now.TotalMinutes)
                .OrderBy(x => x.MessageAt).Select(x => x.Person);
            // Ignoring the first invitation should not permanently cut off the social loop.
            if (!afterHandover && Flags.Contains("friends:handover") && !_friends.Values.Any(x =>
                x.Outings > 0 || x.MessageAt > 0 && now.TotalMinutes - x.MessageAt < 3 * 1440))
                returning = returning.Concat(StartingContacts.Select(c => c.Id).OrderBy(p => FriendOf(p)?.MessageAt ?? 0));
            // A newly met local can reach out without the player having to find them in the address book first.
            var local = Pastimes.Keys.Where(id => IsMet(id) && Relation(id) >= MinInviteRelation
                    && (FriendOf(id) == null || FriendOf(id) is { Outings: 0, MessageAt: 0 }))
                .OrderByDescending(LastFriendContact).ThenBy(id => id, StringComparer.Ordinal);
            var candidates = afterHandover
                ? (CanBringTools(ClassmateId) ? new[]{ ClassmateId } : Array.Empty<string>()).Concat(recent).Concat(new[] { "res_grandpa" }).Concat(StartingContacts.Select(c => c.Id).Where(p => FriendOf(p)?.Outings is null or 0))
                : recent.Concat(local).Concat(returning);
            if (!afterHandover && RacingAccessBlocker == null)
                candidates = candidates.Concat(ClubRaceInvitees.Where(p => IsMet(p) && Relation(p) >= 15
                    && (FriendOf(p)?.NextRaceOfferDay ?? 0) <= now.Date.TotalDays && (FriendOf(p)?.Until ?? 0) <= now.TotalMinutes
                    && (FriendOf(p) == null || now.TotalMinutes - FriendOf(p).MessageAt >= 5 * 1440)));
            // Only try a couple of people per half hour. Never book or charge on an unsolicited suggestion.
            var available = candidates.Distinct().Where(p => IsMet(p) && !CitySamePlace(p)
                && CityPerson(p) != null && QuickOutingBlocker(p) == null
                && (afterHandover || FriendOf(p) is not TownFriend known || known.MessageAt == 0
                    || now.TotalMinutes - known.MessageAt >= 2 * 1440 || ChapterRoute(p) != null || PreferredOuting(p) != null)).ToArray();
            if (available.Length == 0) return;
            TownFriend f = null;
            for (int i = 0; i < Math.Min(2, available.Length); i++)
            {
                int start = afterHandover || FriendOf(available[0])?.LastPlayed > (FriendOf(available[0])?.MessageAt ?? 0)
                    || PreferredOuting(available[0]) != null || ChapterRoute(available[0]) != null
                    ? 0 : (int)(now.TotalMinutes / 30 % available.Length);
                string id = available[(start + i) % available.Length];
                if (!afterHandover && LikesRacing(id) && Relation(id) >= 15 && RacingAccessBlocker == null
                    && (FriendOf(id)?.NextRaceOfferDay ?? 0) <= now.Date.TotalDays
                    && FindEventRace(id, weekendOnly: true) is RaceInvitation race
                    && RaceInviteBlocker(id, race.TrackId, new GameDate(race.Day)) == null)
                {
                    f = Friend(id);
                    f.InvitationGuest = null;
                    f.NextRaceOfferDay = race.Day + 7;
                    f.InvitationGame = "race";
                    f.RaceDay = race.Day;
                    f.RaceTrack = race.TrackId;
                    f.InvitationText = (f.Game == "race" && !string.IsNullOrEmpty(f.Memory) ? $"上次{f.Memory}。" : "") + $"{new GameDate(race.Day)}一起跑一场？{City.GetPlace(race.TrackId).Name}见，到场再报名。";
                    break;
                }
                var suggestion = SuggestQuickGame(id, afterHandover);
                if (suggestion == null) continue;
                f = Friend(id);
                f.InvitationGame = suggestion.Game.Id;
                f.InvitationGuest = NewPlan(id)?.Game == f.InvitationGame ? null
                    : FindTablemate(f, f.InvitationGame, now.TotalMinutes);
                f.InvitationText = f.InvitationGuest != null ? TableInvitation(f) : OutingInvitationText(f, afterHandover);
                break;
            }
            if (f == null) return;
            if (afterHandover) Flags.Add("friends:handover");
            SendOutingMessage(f, now);
        }

        private void AddFriendBusinessSchedule(List<ScheduleEntry> entries)
        {
            AddTownOpportunities(entries);
            foreach (var offer in _cityReferrals)
            {
                if (!offer.IsFriendOrder || offer.Settled || ReferralShopFor(offer) is not OwnedShop shop) continue;
                bool pending = offer.ContractId == null;
                long at = pending ? offer.ReplyBy : offer.DueMinute;
                if (at <= Clock.Now.TotalMinutes) continue;
                string action = pending ? "回复报价" : "交付截止";
                entries.Add(new ScheduleEntry
                {
                    Minute = at, Day = DescribeDay((int)(at / 1440)), TimeText = ClockText((int)(at % 1440)),
                    DestinationId = shop.Place.Id, Kind = pending ? "friend_quote" : "friend_delivery",
                    Text = $"{action} · {offer.Client} · {offer.ProductName} ×{offer.Count} · {ShopTitle(shop)}"
                });
            }
            if (!_friends.Values.Any(f => f.LotDayPlusOne > Clock.Today.TotalDays)
                || StreetShop == null || ShopSupplyMarketId("computer") is not string market) return;
            var source = PurchaseDestination(City.GetPlace(market));
            if (source == null) return;
            // Reading the calendar must not generate or reroll a box.
            foreach (var group in _friends.Values.Where(f => f.LotDayPlusOne > Clock.Today.TotalDays
                && Workshop.Usable(f.Person) && IsMet(f.Person)).GroupBy(f => f.LotDayPlusOne - 1))
            {
                int day = group.Key;
                if (day == Clock.Today.TotalDays && (Clock.MinuteOfDay >= WholesalerCloseMinute || _batch?.Day == day && _batch.Sold)) continue;
                string who = CityPerson(group.First().Person)?.Name ?? "朋友";
                entries.Add(new ScheduleEntry
                {
                    Minute = day * 1440L + WholesalerOpenMinute, Day = DescribeDay(day),
                    TimeText = ClockText(WholesalerOpenMinute) + "–" + ClockText(WholesalerCloseMinute),
                    HasTime = false, Kind = "friend_lot", DestinationId = source.Id,
                    Text = $"{who}留货 · {ClockText(WholesalerOpenMinute)}–{ClockText(WholesalerCloseMinute)} 电子市场尾货九折，可多验一盒"
                });
            }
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

        private string FriendShopPreference(TownFriend f)
        {
            if (f.Game == "oldmarket_visit") return "secondhand";
            if (f.Game is "leisure_claw" or "expo_comic") return "models";
            return MarketTalkTopic(f.Person) switch
            {
                "硬件批发" or "软件服务" => "computer", "服装批发" => "clothing",
                "模型与潮玩" => "models", "宠物用品" => PetShopCatalog.ShopKind,
                "餐饮食材" => "restaurant", _ => f.Game is "dinner" or "bar" ? "restaurant" : null
            };
        }

        // The repair is optional. Only a real shop with a displayed or scheduled part can arrange a visit.
        private OwnedShop BenchShop => MyShops.Where(CanTradeOnStreet)
            .FirstOrDefault(shop => FriendVisitProducts(shop).Any(item => item.Part != null));
        public bool CanBringTools(string id) =>
            (id is ClassmateId or "res_grandpa" or "life_ming" or "life_maker" or "res_student" or "life_creator" || MarketTalkTopic(id) == "硬件批发")
            && BenchShop != null;

        public int PastRepairs(string id) => FriendOf(id)?.Repairs ?? 0;
        public const int AllVents = (1 << 12) - 1;
        public string RepairPartner(CityActivity a)
        {
            if (a == null || a != RunningCityActivity || !IsOldMarketVisit(a) || IsCommunityMarketOuting(a)
                || a.Participants.Length != 1 || a.Participants[0].Phase != CityParticipantPhase.Participating) return null;
            string id = a.Participants[0].PersonId;
            if (MarketStoryCompanion(a) != null && FriendOf(id)?.HeardSceneAt != a.Id) return null;
            return a.CleanedVents != 0 || CanBringTools(id) ? id : null;
        }

        public bool BrushVent(CityActivity a, int vent)
        {
            if (vent < 0 || vent >= 12 || a == null || StallItem(a).Play != ParkPlay.None || (a.CleanedVents & (1 << vent)) != 0
                || IsGameOver || RepairPartner(a) is not string id) return false;
            a.CleanedVents |= 1 << vent;
            if (a.CleanedVents == AllVents) PlanFriendVisit(Friend(id), false, sourceActivityId: a.Id, repair: true);
            return true;
        }

        // 清灰后隔壁摊可匀一个同型号的库存件。实付、实背，不占预订单，也不锁定成交。
        public (PartDef Part, Money Cost, Money Price, string Blocker) BenchOffer(CityActivity a)
        {
            if (a == null || a.CleanedVents != AllVents && a.StallPlay == ParkPlay.None || RepairPartner(a) is not string id
                || IsGameOver || CurrentPlace?.Id != a.VenueId || _friends.Values.Any(f => f.BenchPurchaseDayPlusOne == Clock.Today.TotalDays + 1))
                return default;
            var visit = UpcomingFriend(person: id);
            var store = visit?.SourceActivityId == a.Id ? visit.Store : BenchShop;
            if (store == null) return default;
            var item = visit?.SourceActivityId == a.Id ? visit.Product :
                FriendVisitProducts(store).FirstOrDefault(x => x.Part != null);
            if (item?.Part is not PartDef part) return default;
            var cost = Market.WholesaleReferencePriceOf(part).Scale(.82);
            return (part, cost, EventPrice(store, item),
                !Ledger.CanAfford(cost) ? "现金不足" : !Cargo.CanAdd(part, 1) ? "背不动" : null);
        }

        public bool BuyBenchPart(CityActivity a, string expectedId, Money expectedCost)
        {
            var offer = BenchOffer(a);
            if (offer.Part == null || offer.Part.Id != expectedId || offer.Cost != expectedCost ||
                offer.Blocker != null || RepairPartner(a) is not string id) return false;
            if (!Ledger.TryDebit(Clock.Today, "进货", offer.Cost, $"旧物市场 · {offer.Part.Name} ×1",
                CarriedPartBill(offer.Part, 1, offer.Cost))) return false;
            Cargo.TryAdd(offer.Part, 1);
            Friend(id).BenchPurchaseDayPlusOne = Clock.Today.TotalDays + 1;
            _stallPrices[offer.Part.Id] = new StreetPurchasePrice
                { PartId = offer.Part.Id, UnitCents = offer.Cost.Cents, AtMinute = Clock.Now.TotalMinutes };
            OutingLine(a, $"和{CityPerson(id).Name}淘到{offer.Part.Name}，已放进背包。");
            Say($"{offer.Part.Name} ×1 已装好，回店点「商品入库」。");
            return true;
        }

        private void PlanFriendVisit(TownFriend f, bool announce = true, string stockName = null, string sourceActivityId = null, bool repair = false, OwnedShop fromStore = null)
        {
            long now = Clock.Now.TotalMinutes;
            int today = Clock.Today.TotalDays;
            if (!HasShop || now < _nextFriendVisit || f.LastReferralDayPlusOne > 0 && today + 1 - f.LastReferralDayPlusOne < 4
                || _cityReferrals.Any(o => !o.Settled && o.Introducer == f.Person)
                || _eventReferrals.Any(v => v.FriendId == f.Person)
                || MyShops.Any(s => s.Sim.ActiveCustomers.Any(c => c.ReferredBy == f.Person))) return;
            // A first introduction shows how word of mouth works. Future ones stay occasional.
            if (!repair && stockName == null && !f.ChapterReferralDue && _nextFriendVisit != 0 && !Random.Chance(f.SuccessfulVisits > 0 ? .65 : .35)) return;
            string name = CityPerson(f.Person).Name;
            bool business = f.Person is "life_enterprise" or "life_teacher" or "res_coder" or "life_chef" or "life_maker"
                || City.HasPlace(CityPersonState(f.Person)?.WorkPlaceId) &&
                    City.GetPlace(CityPersonState(f.Person).WorkPlaceId).Kind == PlaceKind.Wholesaler;
            // Repeat outings give an existing request a plausible origin and destination.
            // Keep the ordinary quote, price, delivery rules and global referral cooldown.
            var circle = (f.Outings >= 2 && !f.ChapterReferralDue && stockName == null ? f.Game : null) switch
            {
                "football" => ("restaurant", "的球队聚餐"),
                "ktv" => ("restaurant", "的排练伙伴"),
                "fishing" => ("restaurant", "的钓友"),
                "race" => ("computer", "的模拟赛车队"),
                "oldmarket_visit" => ("secondhand", "的旧货摊友"),
                _ => ((string)null, (string)null)
            };
            string preferred = circle.Item1 ?? FriendShopPreference(f) ?? (business ? "computer" : null);
            if (fromStore != null)
                preferred = fromStore.RetailKind == "restaurant" ? "computer" :
                    MyShops.Any(other => other.RetailKind == "restaurant" && PlayerManagesShop(other)) ? "restaurant" : "computer";
            bool bulk = fromStore == null && (stockName != null || business && Relation(f.Person) >= 15 || f.SuccessfulVisits > 0 && Relation(f.Person) >= 30);
            int count = bulk ? 3 : 1;
            var shop = MyShops.Where(s => (fromStore == null || s != fromStore && s.RetailKind != fromStore.RetailKind && CompanyOfShop(s) == null)
                    && (!repair || CanTradeOnStreet(s)) && PlayerManagesShop(s) && IsCompetingRetailShop(s, false)
                    && !_eventReferrals.Any(v => v.ShopId == s.Place.Id))
                .OrderByDescending(s => s.RetailKind == preferred)
                .ThenByDescending(s => s.Lease?.SignedDay ?? -1)
                .ThenBy(s => s.Place.Id, StringComparer.Ordinal)
                .Select(s => (Store: s, Goods: FriendVisitProducts(s)))
                .FirstOrDefault(pair => pair.Goods.Length > 0);
            // Non-shelf businesses use their existing quote, escrow and delivery rules.
            var target = !repair && (count == 3 || shop.Store == null || preferred == "restaurant")
                ? FindReferralShop(count, preferred, friendOrder: true) : null;
            if (fromStore != null && target != null && (target == fromStore || target.RetailKind == fromStore.RetailKind || CompanyOfShop(target) != null)) target = null;
            if (target != null)
            {
                var quote = QuoteIndustryReferral(target, count);
                SpecializeFriendQuote(quote,target);
                quote.Id = $"friend:{f.Person}:{now}";
                quote.Introducer = f.Person;
                quote.ReplyBy = now + 3 * 1440;
                quote.Client = circle.Item1 == target.RetailKind && circle.Item2 != null ? name + circle.Item2
                    : stockName != null ? stockName + "股东介绍的采购组" : name + (count == 1 ? "介绍的朋友" : target.RetailKind switch
                {
                    "restaurant" => "介绍的聚餐客人", "models" => "介绍的同好会", "clothing" => "介绍的演出队",
                    "secondhand" => "介绍的旧物摊主", PetShopCatalog.ShopKind => "介绍的养宠群",
                    "computer" when f.Person == "lin" || f.Game == "leisure_billiards" => "介绍的网吧采购组",
                    _ => f.SuccessfulVisits > 0 ? "介绍的回头客" : "介绍的采购小组"
                });
                if (fromStore != null) quote.Client = name + "从" + ShopTitle(fromStore) + "介绍的客人";
                _cityReferrals.Add(quote);
                f.LastVisit = $"{quote.Client}想订{quote.ProductName} ×{count}。三天内回个话，去{ShopTitle(target)}的订单页看看。";
            }
            else
            {
                if (shop.Store == null) return;
                var item = shop.Goods[ConversationSeed(f.Person + today) % Math.Min(3, shop.Goods.Length)];
                Money reference = item.Part?.BasePrice ?? Gifts.Get(item.Id).Price;
                Money budget = reference.Scale(Random.Range(1.04, 1.32));
                ScheduleFriendVisit(shop.Store, f.Person, item, budget.Cents, returning: false, sourceActivityId: sourceActivityId, repair: repair);
                f.LastVisit = repair ? $"旧物摊主明天 9 点后去{ShopTitle(shop.Store)}看{item.Name}，预算{budget}。"
                    : (stockName == null ? "" : stockName + "的股东圈里有位") + $"朋友想买{item.Name}，预算{budget}。我让他明天 9 点后去{ShopTitle(shop.Store)}看看。";
            }
            if (fromStore != null && target == null)
                f.LastVisit = $"刚在{ShopTitle(fromStore)}结账的客人，想去{ShopTitle(shop.Store)}看看。我把地址给他了。";
            f.ChapterReferralDue = false;
            f.LastReferralDayPlusOne = today + 1;
            _nextFriendVisit = now + 1440;
            RememberSocial(f.Person, f.LastVisit);
            if (announce)
            {
                var visit = UpcomingFriend(person: f.Person);
                SayFromFriend(f.Person, visit != null && fromStore != null
                    ? $"{name}从{ShopTitle(fromStore)}介绍了一位客人\n{visit.When} · {visit.Product.Name}　预算 {visit.Budget}"
                    : visit == null ? $"{name} · {f.LastVisit}"
                    : $"{name}介绍 · {visit.When}\n{visit.Product.Name}　预算 {visit.Budget}");
            }
        }

        private void ScheduleFriendVisit(OwnedShop shop, string person, EventStock item, long budget, bool returning, string sourceActivityId = null, bool repair = false)
        {
            long earliest = (Clock.Today.TotalDays + 1L) * 1440 + 9 * 60;
            _eventReferrals.Add(new EventReferral
            {
                ShopId = shop.Place.Id, RetailKind = shop.RetailKind, FriendId = person,
                RepairVisit = repair, SourceActivityId = sourceActivityId, FriendReturn = returning, Product = item, Remaining = 1, BudgetCents = budget,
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
                && (kind != PurchaseGoodsKind.Part || day % 7 < 5)
                && (plan.InventoryThreshold
                    ? AppliesToEmployeePurchase(ProcurementPolicyFor(shop.Place.Id, kind, visit.Product.Id), b.Id)
                    : plan.Items.Any(line => line.Kind == kind && line.PartId == visit.Product.Id)));
        }

        public string LeadBuyer(FriendLead lead)
        {
            var kind = lead.Product.Part == null ? PurchaseGoodsKind.Gift : PurchaseGoodsKind.Part;
            return ShopStaff(lead.Store, EmployeeRole.Buyer).FirstOrDefault(b => b.PurchasePlan is { Daily: true } plan
                && (plan.InventoryThreshold
                    ? AppliesToEmployeePurchase(ProcurementPolicyFor(lead.Store.Place.Id, kind, lead.Product.Id), b.Id)
                    : plan.Items.Any(line => line.Kind == kind && line.PartId == lead.Product.Id)))?.Id;
        }

        public string LeadSupplyHint(FriendLead lead)
        {
            if (lead.Product.Part == null || lead.Pending) return null;
            bool weekend = new GameDate((int)(lead.Earliest / 1440)).IsWeekend;
            if (lead.OnShelf > 0) return weekend ? $"在架 {lead.OnShelf} · 周末休市" : null;
            if (Cargo.Count(lead.Product.Part) > 0) return "背包有货";
            if (weekend || Clock.Today.IsWeekend) return "缺货 · 周末休市";
            if (LeadBuyer(lead) is string id)
            {
                var plan = FindEmployee(id).Person.PurchasePlan;
                int day = plan.NextOnOrAfter(Clock.Today.TotalDays);
                if (day <= lead.Earliest / 1440) return day == Clock.Today.TotalDays ? "今天计划补货" : "明早计划补货";
            }
            return null;
        }

        // A live view of the existing visit. No second queue or duplicate save state.
        public sealed class FriendLead
        {
            public OwnedShop Store;
            public string Person, Name, When, SourceActivityId;
            public EventStock Product;
            public int OnShelf;
            public long Earliest;
            public Money Price, Budget;
            public bool Returning, Pending, RepairVisit;
            public bool OverBudget => Price > Budget;
            public bool Ready => OnShelf > 0 && !OverBudget;
        }

        public FriendLead UpcomingFriend(string shopId = null, string person = null)
        {
            foreach (var v in _eventReferrals)
            {
                if (string.IsNullOrEmpty(v.FriendId) || v.Product == null || v.Remaining <= v.Reserved
                    || v.Expires <= Clock.Now.TotalMinutes || shopId != null && v.ShopId != shopId
                    || person != null && v.FriendId != person) continue;
                var shop = ShopAt(v.ShopId);
                if (shop == null || shop.RetailKind != v.RetailKind || !PlayerManagesShop(shop)) continue;
                int count = DisplayedForFriend(shop, v);
                var kind = v.Product.Part == null ? PurchaseGoodsKind.Gift : PurchaseGoodsKind.Part;
                return new FriendLead
                {
                    Store = shop, Person = v.FriendId, Name = CityPerson(v.FriendId)?.Name ?? "街坊",
                    Product = v.Product.Copy(), Price = EventPrice(shop, v.Product), OnShelf = count,
                    SourceActivityId = v.SourceActivityId, Earliest = v.Earliest, Budget = Money.FromCents(v.BudgetCents), Returning = v.FriendReturn, RepairVisit = v.RepairVisit,
                    Pending = count == 0 && PendingProcurementCount(shop, kind, v.Product.Id) > 0,
                    When = v.Earliest / 1440 > Clock.Today.TotalDays ? "明天 9 点后"
                        : v.Earliest > Clock.Now.TotalMinutes ? "今天 9 点后"
                        : WaitingForFriendDelivery(shop, v, Clock.Now.TotalMinutes) ? "等货到店" : "营业时到店"
                };
            }
            return null;
        }

        // Arrival removes the appointment. The actual sale price is still editable until DecideReferral.
        public FriendLead ShoppingFriend(OwnedShop shop, string person = null)
        {
            if (shop == null || !PlayerManagesShop(shop)) return null;
            foreach (var guest in shop.Sim.ActiveCustomers)
            {
                if (guest.State != CustomerState.Browsing || string.IsNullOrEmpty(guest.ReferredBy)
                    || string.IsNullOrEmpty(guest.ReferralProductId) || person != null && guest.ReferredBy != person) continue;
                var item = new EventStock { Id = guest.ReferralProductId, Count = 1, ExpiryDay = -1 };
                return new FriendLead
                {
                    Store = shop, Person = guest.ReferredBy, Name = guest.ReferrerName, RepairVisit = guest.RepairVisit, When = "正在选购",
                    Product = item, Price = EventPrice(shop, item), Budget = Money.FromCents(guest.RetailBudgetCents),
                    OnShelf = item.Part == null ? shop.Sim.OnShelfGoods(item.Id) : shop.Sim.OnShelf(item.Part),
                    Earliest = guest.ArrivedAt.TotalMinutes, Returning = guest.FriendReturn
                };
            }
            return null;
        }

        public FriendLead ActionableFriend(OwnedShop shop, string person = null) =>
            ShoppingFriend(shop, person) ?? UpcomingFriend(shop?.Place.Id, person);

        public Money? FriendBudgetFor(OwnedShop shop, string productId)
        {
            if (shop == null || string.IsNullOrEmpty(productId)) return null;
            var visit = ActionableFriend(shop);
            return visit?.Product.Id == productId && visit.Budget.IsPositive ? visit.Budget : (Money?)null;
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
            if (offer.Fulfilled) { f.SuccessfulVisits++; RememberPartnerIdea(f); }
            if (offer.Fulfilled && offer.Recipe >= 0 && offer.RetailKind == "restaurant")
            {
                f.RegularStore = offer.ShopId;
                f.RegularRecipe = offer.Recipe;
                f.RegularAfter = Clock.Today.TotalDays + 7;
            }
            f.LastVisit = $"{offer.Client} · {offer.ProductName} ×{offer.Count} · {result}";
            RememberSocial(f.Person, f.LastVisit);
        }

        public string NoticeFriendId { get; private set; }
        private void SayFromFriend(string id, string text)
        {
            string previous = NoticeFriendId;
            NoticeFriendId = id;
            try { Say(text); }
            finally { NoticeFriendId = previous; }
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
                ScheduleFriendVisit(shop, f.Person, item, customer.RetailBudgetCents, returning: true, repair: customer.RepairVisit);
                f.LastVisit = $"{ShopTitle(shop)} · 朋友{result}。我约他明天 9 点后再来一次，预算 {Money.FromCents(customer.RetailBudgetCents)}。";
            }
            else
                f.LastVisit = $"{ShopTitle(shop)} · {(customer.RepairVisit ? "旧物摊主" : customer.FriendReturn ? "朋友回访，" : "介绍的朋友")}{result}";
            RememberSocial(f.Person, f.LastVisit);
            if (paid) { f.SuccessfulVisits++; RememberPartnerIdea(f); }
            // The trading slip already identifies the friend and records the payment.
            if (!paid) SayFromFriend(f.Person, $"{customer.ReferrerName} · {f.LastVisit}");
        }

    }
}
