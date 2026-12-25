using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        // First shared pastime, the small thing noticed there, and a reason to return.
        // Kept independent of romance decisions and of the two routes in FriendChapter.
        private sealed class Pastime
        {
            internal readonly string Game, Hello, Ask, Scene, Again;
            internal Pastime(string game, string hello, string ask, string scene, string again)
            {
                Game = game; Hello = hello; Ask = ask; Scene = scene; Again = again;
            }
        }

        private static readonly Dictionary<string, Pastime> Pastimes = new()
        {
            ["res_coder"] = new("fishing", "我上回说去钓鱼，群里居然真有人问，能不能顺路修一下鱼竿。", "群里又在催我修电脑。陪我去钓鱼，手机给你保管。", "刚才兜里震了一下。摸了半天，原来手机都没带。", "今天我把群静音了。老钓位见？"),
            ["lin"] = new(CityLifeCatalog.FootballPenaltyId, "我小时候踢球，眼镜腿上得拴根松紧带。现在还带着一根，给忘带的人用。", "球场边那块记分板还在。咱俩的名字要不要写回去？", "我把粉笔掰了一半。往后谁进的球谁自己记。", "上回那半截粉笔还在你那儿吗？"),
            ["life_ming"] = new("ktv", "我拆的第一台收音机是邻居家的，装回去多出两颗螺丝。人家还夸我，杂音真没了。", "我修好了台随身听，磁带里有半首老歌。来帮我认个调？", "磁带里还有个人跟着唱。刚才唱到这儿，我才听出来是我爸。", "我爸把后半首也哼出来了。去歌房试试？"),
            ["life_singer"] = new("ktv", "我会偷偷记下别人哼走调的地方。有一回，副歌就这么有了。", "新写了段开头。包间里就咱们俩，能陪我唱一遍吗？", "我刚才没把原唱打开。你接上来的时候，我就敢往下唱了。", "上回你接的那一句，我给它写了个和声。来试试？"),
            ["keeper_agent"] = new("hike", "有位老先生看房，哪儿都满意，走时在门口转了三圈。我才知道他在找能推轮椅上来的路。", "我想试条去看房的近路，帮我看看轮椅过得去吗？", "石阶旁边藏着条坡道。明天我就把看房路线改过来。", "那条坡道边装了扶手，陪我再去走一趟？"),
            ["keeper_phone"] = new("oldmarket_visit", "店里有个抽屉，装的全是顾客忘拿的东西。最久的是一把小钥匙。", "旧货摊来了一箱手机挂件。陪我找只缺耳朵的兔子？", "我认得这条红绳。那阵子买手机，我会坐柜台后面一条条编。", "我又编了两条红绳。陪我去找个坠子吧。"),
            ["resident_dengyue"] = new("dinner", "我写招牌喜欢先跑到马路对面，看看哪两个字最先撞进眼睛里。", "帮我挑个靠窗的位置？我在画饭馆的玻璃字。", "光从背后透过来，那个『饭』字少了一撇。幸好坐你这边看了眼。", "窗上那一撇补好了，来看看我画的小彩蛋？"),
            ["life_coach"] = new(CityLifeCatalog.FootballPenaltyId, "我们队最早到的那个孩子，每次都替大伙儿把号码布叠好。偏偏轮到他选，他总挑最旧的那件。", "今天你来当队长。我把哨子留在家里，咱俩踢一场。", "我一紧张就去摸脖子，没摸着哨子，反倒看清你往哪儿跑了。", "上回我老盯着球。这回试试盯人，敢再来一场吗？"),
            ["racer_0"] = new("hike", "我的车里有个小人，头会晃。只要它一磕头，我就知道刚才刹车踩重了。", "沿湖那条弯道，我开了几十遍。陪我用脚走一回？", "原来弯心有片小花。我每次开到这儿，眼睛都在找出弯点。", "上次那片花开满了。今天我们反着走？"),
            ["res_student"] = new("oldmarket_visit", "我借卡带最怕看见别人的存档。上次为了不盖掉它，一口气玩到天亮。", "想淘只二手手柄，帮我试试方向键还漂不漂？", "我一按开始，摊主把凳子也搬出来了。他还记得我小时候垫脚玩。", "摊主留了两只手柄。去试试双人那关吧。"),
            ["momo"] = new("hike", "有只鸟老在我窗边叫。我相机刚端起来，它就往镜头上落。", "来公园走一圈？我想听听桥下是哪只鸟在叫。", "等我们都停下脚，那声音又响了。是一辆自行车的刹车。", "这回录到真的鸟叫了。还去那座桥吗？"),
            ["ake"] = new("leisure_claw", "我直播夹娃娃，观众替我着急得不行。一关播，我还想自己再夹一个。", "今晚不开播，咱们夹个小礼物？我从侧面看着。", "隔壁小孩把脸贴在玻璃上，和我一起喊往左。原来我还是有观众。", "小孩给我画了张爪子落点图，去试试准不准？"),
            ["qiao"] = new("oldmarket_visit", "有人送回一把用了十年的键盘，键帽都磨平了，偏偏回车键还舍不得换。", "我想给旧键盘配一颗回车键。陪我去旧市场翻翻？", "摊主问我想配什么颜色。我挑了颗红的，写完一段就能按个章。", "摊主攒了一袋彩色键帽，去给空格键找个伴？"),
            ["resident_baiming"] = new("hike", "我在纸做的小镇里藏了只怪兽。大人都没看见，路过的小孩一眼就找到了。", "帮我数数湖对岸有几扇窗？我折纸楼老是多一格。", "数到第三层有人推窗晾被子了。我想给纸楼也晾一床。", "纸被子总让风吹跑。陪我去看看人家怎么夹的？"),
            ["life_curator"] = new("oldmarket_visit", "我办的展里，最受欢迎的是窗边那张空椅子。后来我干脆多摆了一张。", "想替小展柜找件有使用痕迹的东西。陪我逛逛？", "摊主说茶杯的豁口要朝里摆。我想把它转过来，连着那道补痕一起。", "茶杯原来还有只碟子。陪我去凑一对？"),
            ["life_ning"] = new("dinner", "我课本边上总画小星星。上个月同桌问我，是不是碰上了一整章重点。", "下课后总是只剩冷饭。一起去试试哪家还肯现炒？", "老板给我留了个靠灯的座。我摊开课本才发现，桌子一点也不晃。", "我考完啦。那张靠灯的桌子，这回只摆菜。"),
            ["resident_zengyu"] = new("bar", "我调新饮料会先拿两个一模一样的杯子。只要杯子好看，朋友们就不好意思说难喝。", "我带了两张配方，陪我尝尝哪杯收口清爽？", "我把两张纸掉了个个儿，自己都认错了。下次先闻再尝。", "这回我把杯底做了记号。来试试能不能猜中？"),
            ["life_creator"] = new("fishing", "新做的发条兔子总往左拐。小朋友看了说，是它自己认得家。", "陪我去看鱼漂吧。我想让发条兔子的耳朵也这么动。", "原来浮起来之前会先沉一下。我一直漏了这一步。", "兔子耳朵会动了，想带它去岸边和鱼漂比一比。"),
            ["life_designer"] = new("hike", "上次试衣服，我往口袋里塞了颗橘子。走了两步，橘子先到门口了。", "我穿了件新样衣。陪我走走，试试口袋会不会掉东西？", "走到这儿才发现，两边口袋装的都是路上捡的叶子。", "我把叶子绣到口袋上了。去找找原来那棵树？"),
            ["resident_ningxi"] = new("oldmarket_visit", "我拍合照总会多按一下。大家以为拍完了，笑得最自然的那张就在后头。", "旧市场那台相机的计数器卡住了。陪我去看看？", "摊主以为我要压价。其实我喜欢它一直停在第一张。", "第一张洗出来了，陪我给摊主送回去吧。"),
            ["resident_zhaoyu"] = new("ktv", "听见刚才那声响没？我出门总带个录音笔，专收别人觉得吵的声音。", "我在录小镇的声音。去歌房帮我听听开头那一声？", "你听到了！是楼下收摊时拉卷帘门的声音。我把它剪成了前奏。", "前奏里又多了个声音。去听听你认不认得？"),
            ["life_golfer"] = new("fishing", "我打球前得先站一会儿。别人说我在看风，其实我在听旁边草丛里有什么动静。", "打球总想着下一杆。想去钓鱼，试试能坐多久。", "刚才手都抬起来了，想想又放下了。这一下等得真舒服。", "今天没排练球。再去水边坐一会儿？"),
            ["resident_jiyun"] = new("dinner", "我家吃饭总多摆一副碗筷。偶尔真有人敲门，我就特别得意。", "我想试试一个人也吃得完的菜单。咱俩各点各的？", "两人各点一份，最后还是忍不住互相夹了一筷子。", "小份菜上菜单了。这回还要分我一口吗？"),
            ["racer_3"] = new("dinner", "我修过一辆车，每次保养都在手册上夹张车票。翻到最后，刚好绕了小镇一圈。", "我在给车库挑夜宵，陪我试试哪样凉了还好吃？", "我故意留了最后一口。放凉了反倒更香，师傅们有口福了。", "车库的人又托我来点菜，给你也留个座？"),
            ["resident_luoya"] = new("ktv", "第一次排练，大家都穿得特别正式。唱到一半，最先把高跟鞋脱掉的是指挥。", "合唱团今天少个领唱。咱们先在歌房排一遍？", "你一开口，我就把手里的谱子放下了。跟着你唱比数拍子容易。", "我把你那一段留白了。今晚还来领唱吗？")
        };

        public enum WalkGame { None, Pass, Plane, Bird, Butterfly, Skim, Personal }

        public static WalkGame WalkGameFor(string person)
        {
            if (string.IsNullOrEmpty(person)) return WalkGame.None;
            if (ParkStories.TryGetValue(person, out var stories)) return stories[0].Game;
            return person == "life_maker" ? WalkGame.Plane : WalkGame.Butterfly;
        }

        public static int WalkGoal(WalkGame game) => game switch
        {
            WalkGame.Pass => 3, WalkGame.Plane => 2, WalkGame.None => 0, _ => 1
        };

        public static string WalkPartner(CityActivity activity) => IsParkWalkActivity(activity)
            ? activity.Participants.FirstOrDefault(p => p.Phase == CityParticipantPhase.Participating)?.PersonId : null;

        public bool RecordWalkHit(CityActivity activity, string partner)
        {
            if (activity == null || activity != RunningCityActivity || CurrentPlace?.Id != activity.VenueId
                || IsGameOver || partner == null || WalkPartner(activity) != partner
                || activity.WalkHits >= WalkGoal(NextWalk(partner).Game)) return false;
            activity.WalkHits++;
            return true;
        }

        private string FirstOutingHello(string id, Func<string, FormattableString, string> render)
        {
            if (!IsGuest(RunningCityActivity, id) || IsMet(id) || !Pastimes.TryGetValue(id, out var story)) return null;
            return CityTalk(id, "life", false, true, render, story.Hello);
        }

        private string NextPastime(string id)
        {
            var favorite = FamiliarGame(id);
            // 刚玩过最喜欢的项目，换一次轻松的散步。仍可直接选原项目再来一局。
            if (favorite == null || favorite is "park_walk" or "hike" || !ParkStories.ContainsKey(id)
                || ReplayGame(FriendOf(id)?.Game) != favorite) return favorite;
            var hike = CityLifeCatalog.Activity("hike");
            return City.HasPlace(hike.VenueId) && DistrictAccessBlocker(City.GetPlace(hike.VenueId)) == null ? hike.Id : favorite;
        }

        private string FamiliarGame(string id)
        {
            if (string.IsNullOrEmpty(id) || !Pastimes.TryGetValue(id, out var pastime)) return null;
            var place = CityLifeCatalog.Activity(pastime.Game)?.VenueId;
            return place != null && City.HasPlace(place) && DistrictAccessBlocker(City.GetPlace(place)) == null ? pastime.Game : null;
        }

        // An invitation is only a suggestion. Reserve a second seat only on an explicit booking.
        private const string CircleSource = "with-neighbor:";
        private static bool IsCircleVisit(CityActivity a) => a?.SourceId?.Contains(CircleSource, StringComparison.Ordinal) == true
            && a.Participants?.Length == 2;

        public string OutingGuest(string host, string game) =>
            host != null && game != null && InvitedGame(host) == game ? FriendOf(host)?.InvitationGuest : null;

        private bool GuestCanJoin(string id) => id != null && CityPersonState(id) is { } person
            && Workshop.Usable(id) && CityPerson(id)?.Age >= 18 && !IsPlayerPartner(id)
            && string.IsNullOrEmpty(person.ActivityId) && string.IsNullOrEmpty(person.VisitId)
            && !Employees.Any(e => PersonIdOf(e.Person) == id);

        public bool ProposeIntroduction(string host, string other)
        {
            if (FriendToIntroduce(host)?.PersonId != other || IsGameOver || IsPlayerPartner(host)) return false;
            var f = Friend(host);
            f.ProposedGuest = other;
            f.ProposedUntil = Clock.Today.TotalDays + 7;
            RememberSocial(host, $"下次一起叫上{CityPerson(other).Name}。");
            return true;
        }

        private bool TryArrangeIntroduction(GameTimestamp now)
        {
            foreach (var f in _friends.Values.Where(x => x.ProposedGuest != null && x.ProposedUntil >= now.Date.TotalDays
                         && !IsMet(x.ProposedGuest) && IsMet(x.Person) && x.Until <= now.TotalMinutes
                         && !CitySamePlace(x.Person) && x.LastPlayed < now.TotalMinutes - 720
                         && !IsPlayerPartner(x.Person) && ChapterRoute(x.Person) == null && NextProject(x.Person) == null
                         && GuestCanJoin(x.ProposedGuest)
                         && RemoteConversationBlocker(x.Person) == null && QuickOutingBlocker(x.Person) == null)
                     .OrderBy(x => x.ProposedUntil))
            {
                var plan = PreferredOuting(f.Person);
                foreach (var game in plan == null ? new[] { "hike", "dinner" } : new[] { plan })
                {
                    var def = CityLifeCatalog.Activity(game);
                    if (plan == null && RecentSuggestion(game)) continue;
                    if (def == null || def.WalkInCapacity(0) < 3 || !Ledger.CanAfford(VenueServicePayment(def, 0, 3, false))) continue;
                    long start = FindCityActivityStartAt(game, f.Person, now.TotalMinutes, null, out _,
                        DaytimeMeeting, guest: f.ProposedGuest, latest: now.TotalMinutes + 32 * 60);
                    if (start < 0 || CompetitionInvitationCooldown(f.Person, start) != null) continue;
                    f.InvitationGuest = f.ProposedGuest;
                    f.InvitationGame = game;
                    f.InvitationText = TableInvitation(f);
                    f.ProposedGuest = null;
                    SendOutingMessage(f, now);
                    return true;
                }
            }
            return false;
        }

        private static bool DaytimeMeeting(long minute) => minute % 1440 is >= 540 and <= 1260;

        private string FindTablemate(TownFriend f, string game, long now)
        {
            if (game is not ("hike" or "park_walk" or "dinner" or "fishing" or "ktv" or "bar")
                || _friends.Values.Any(other => other.LastIntroductionDayPlusOne > 0
                    && Clock.Today.TotalDays + 1 - other.LastIntroductionDayPlusOne < 3)
                || Pastimes.ContainsKey(f.Person) && f.FavoriteVisits == 0 && FamiliarGame(f.Person) == game
                || IsPlayerPartner(f.Person) || ChapterRoute(f.Person) != null || NextProject(f.Person) != null
                || PreferredOuting(f.Person) != null || f.LastCircleDay > 0 && Clock.Today.TotalDays + 1 - f.LastCircleDay < 4
                || IsCommunityLeadInvitation(game, f.Person) || f.LastIntroductionDayPlusOne == Clock.Today.TotalDays + 1
                || CityLifeCatalog.Activity(game)?.WalkInCapacity(0) < 3 || CityInviteBlocker(f.Person) != null) return null;

            // Only introduce a person linked to the host. Don't move an employee off a shift or break up a date.
            var choices = PersonCircle(f.Person).Select(link => link.PersonId)
                .Where(id => GuestCanJoin(id) && (!IsMet(id) || id == f.LastTablemate))
                .OrderByDescending(id => id == ChapterNeighbor(f.Person))
                .ThenByDescending(id => !IsMet(id))
                .ThenByDescending(id => f.Person == "res_grandpa" && id == (game == "hike" ? "life_coach" : "life_ming"))
                .ThenByDescending(id => Pastimes.ContainsKey(id))
                .ThenBy(id => id, StringComparer.Ordinal);
            foreach (string id in choices.Take(6))
            {
                // Leave time to read the invitation, finish a sale and travel. Avoid a tiny gap before a shift.
                long start = FindCityActivityStartAt(game, f.Person, now + 75, null, out _, DaytimeMeeting,
                    guest: id, latest: now + 150);
                if (start >= 0 && CompetitionInvitationCooldown(f.Person, start) == null) return id;
            }
            return null;
        }

        private string TableInvitation(TownFriend f)
        {
            string who = CityPerson(f.InvitationGuest).Name;
            string plan = f.InvitationGame switch
            {
                "fishing" => "去青湾钓鱼？咱们比比谁钓得重。",
                "ktv" => "来歌房吗？正好缺个人接唱。",
                "dinner" => "一起吃顿饭？咱们拼个桌。",
                "bar" => "来吧台坐坐？上次的杯垫还在。",
                _ => "一起走走？我们在公园等你。"
            };
            if (!IsMet(f.InvitationGuest) && f.InvitationGuest == ChapterNeighbor(f.Person))
                return f.Person == "life_ming" ? $"帮我修录音的{who}也想见见你。{plan}"
                    : $"我跟{who}提起过咱们上次的事。{plan}";
            return (IsMet(f.InvitationGuest) ? $"{who}也来，还是咱们仨。" : $"我带上{who}，介绍你们认识。") + plan;
        }

        private void SettleTableIntroduction(CityActivity a, bool greeting = false)
        {
            if (!IsCircleVisit(a) || a.State != (greeting ? CityActivityPhase.Running : CityActivityPhase.Completed)
                || a.HasPartialSettlement && a.PartialSettlementProgress < .5
                || !a.Participants.All(p => p.Phase == CityParticipantPhase.Participating && CitySamePlace(p.PersonId))) return;
            string by = a.Participants[0].PersonId, guest = a.Participants[1].PersonId;
            var inviter = Friend(by);
            bool first = !IsMet(guest);
            string name = CityPerson(by).Name;
            string other = CityPerson(guest).Name;
            inviter.LastTablemate = guest;
            inviter.LastCircleDay = Clock.Today.TotalDays + 1;
            var friend = Friend(guest);
            friend.LastCircleDay = inviter.LastCircleDay;
            friend.LastTablemate = by;
            if (!first) return;
            if (inviter.ProposedGuest == guest) inviter.ProposedGuest = null;
            inviter.LastIntroductionDayPlusOne = inviter.LastCircleDay;
            friend.IntroducedBy = by;
            Flags.Add("heard:" + guest);
            var person = CityPersonState(by);
            person.KnownRelations = (person.KnownRelations ?? Array.Empty<string>()).Union(new[] { guest }).ToArray();
            var otherPerson = CityPersonState(guest);
            otherPerson.KnownRelations = (otherPerson.KnownRelations ?? Array.Empty<string>()).Union(new[] { by }).ToArray();
            string place = City.GetPlace(a.VenueId).Name;
            Meet(guest, 0, $"{name}在{place}介绍我们认识，互留了电话。");
            RememberSocial(by, $"在{place}介绍你认识了{other}。");
            a.EventSettlementNote = (a.EventSettlementNote + $"\n{name}介绍你认识了{other}，已互留电话。").TrimStart();
        }

        private static bool IsGuest(CityActivity activity, string person) =>
            IsCircleVisit(activity) && activity.Participants[1].PersonId == person;

        public FriendChapter IncomingQuestion(string id) =>
            InvitedGame(id) == "chapter" ? ChapterToDiscuss(id) : null;

        private bool TrySendPersonalQuestion(GameTimestamp now)
        {
            var f = _friends.Values.Where(x => x.Outings > 0 && !x.AskedForAdvice && x.LastPlayed < now.TotalMinutes - 720
                    && now.TotalMinutes / 1440 > x.LastPlayed / 1440 && x.Until <= now.TotalMinutes
                    && PreferredOuting(x.Person) == null && !CitySamePlace(x.Person) && RemoteConversationBlocker(x.Person) == null
                    && ChapterToDiscuss(x.Person) != null && !IsPlayerPartner(x.Person)
                    && !_cityActivities.Any(a => a.Active && a.Participants.Any(p => p.PersonId == x.Person)))
                .OrderByDescending(x => x.LastPlayed).ThenByDescending(x => x.IntroducedBy != null)
                .ThenBy(x => x.Person, StringComparer.Ordinal).FirstOrDefault();
            if (f == null) return false;
            f.AskedForAdvice = true;
            f.InvitationGuest = null;
            f.InvitationGame = "chapter";
            string opener = ChapterToDiscuss(f.Person).Opener;
            string hello = f.IntroducedBy != null && f.Outings == 1 ? f.Game switch
            {
                "fishing" => "钓完鱼回来，想起件事。",
                "park_walk" or "hike" => "上回散步时，忘了跟你说。",
                "ktv" => "上次唱完歌，想起件事。",
                _ => ""
            } : "";
            f.InvitationText = hello + opener;
            SendOutingMessage(f, now);
            return true;
        }

        private void SendOutingMessage(TownFriend f, GameTimestamp now)
        {
            if (f.InvitationGame != "chapter")
                _cityTopicDay[OutingDayKey(f.InvitationGame, suggested: true)] = now.Date.TotalDays;
            f.MessageAt = now.TotalMinutes;
            f.Until = f.InvitationGame == "race" ? Math.Min(now.TotalMinutes + 1440, RaceDayEnd(f.RaceDay)) : now.TotalMinutes + 1440;
            f.Unread = true;
            _nextFriendMessage = now.TotalMinutes + (IncomingInvitations == InvitationMode.More ? 720 : 1440);
            RememberSocial(f.Person, f.InvitationText);
            Say(FriendInvitationNotice(CityPerson(f.Person).Name, f.InvitationText));
        }

        private string PersonalInvitation(string id) => id != null && Pastimes.TryGetValue(id, out var outing)
            ? FriendOf(id)?.FavoriteVisits > 0 ? outing.Again : outing.Ask : null;

        public int RequestedSong(string id)
        {
            var f = FriendOf(id);
            if (f?.LastSongPlusOne > 0 && f.LastSongPlusOne <= KaraokeSongs.Length)
                return f.BestChorus < 75 ? f.LastSongPlusOne - 1 : f.LastSongPlusOne % KaraokeSongs.Length;
            return id switch
            {
                "life_singer" or "resident_zengyu" or "life_creator" => 0,
                "resident_luoya" or "racer_0" or "life_coach" => 1,
                "resident_zhaoyu" or "life_ming" or "res_grandpa" => 2,
                _ => ConversationSeed(id) % KaraokeSongs.Length
            };
        }

        // Give each companion one independent attempt per cast. The activity and cast number
        // determine the result, so repainting the HUD and saving never roll another fish.
        public FishDefinition FriendCatch(string id, int casts)
        {
            if (_fishing == null || string.IsNullOrEmpty(id)) return null;
            FishDefinition best = null;
            for (int i = 0; i < Math.Min(casts, _fishing.Casts); i++)
            {
                var fish = FriendCatchAt(id, i);
                if (fish == null) continue;
                if (best == null || fish.Kg > best.Kg) best = fish;
            }
            return best;
        }

        public FishDefinition FriendCatchAt(string id, int cast)
        {
            if (_fishing == null || cast < 0 || cast >= _fishing.Casts || string.IsNullOrEmpty(id)) return null;
            string seed = _fishing.ActivityId + ":" + id + ":" + cast;
            bool challenge = FishingRole(id) == "rival";
            if (ConversationSeed(seed + ":bite") % 100 >= (challenge ? 78 : 62)) return null;
            int spot = ConversationSeed(id + ":dock") % 3;
            return FishingCatalog.Pick((challenge ? 15 : 6) + ConversationSeed(seed + ":cast") % (challenge ? 15 : 22), spot,
                cast % 3 == 0 ? spot : 0, ConversationSeed(seed + ":fish") % 10000);
        }

        private static void OutingLine(CityActivity a, string text)
        {
            if (a != null) a.EventSettlementNote = (a.EventSettlementNote + "\n" + text).TrimStart();
        }

        private void PersonalResult(CityActivity a, string id, string game, ref string memory, ref string follow)
        {
            if (a.HasPartialSettlement || a.State != CityActivityPhase.Completed) return;
            var f = Friend(id);
            var name = CityPerson(id).Name;
            string replay = ReplayGame(game);
            bool host = a.Participants[0].PersonId == id;
            bool chapter = ChapterRoute(id)?.Game == replay || NextProject(id)?.Game == replay;
            if (Pastimes.TryGetValue(id, out var pastime) && pastime.Game == replay && !chapter && host
                && (replay != "ktv" || a.KaraokeSang) && (replay != "fishing" || _fishing?.Catches > 0))
            {
                if (++f.FavoriteVisits == 1 && f.ChapterLaterDay == 0)
                {
                    RememberSocial(id, pastime.Scene);
                    if (!IsCircleVisit(a)) OutingLine(a, $"{name}：“{pastime.Scene}”");
                }
                follow = pastime.Again;
            }

            // A completed project can share the resident's preferred game. Do not replay their first scene.
            if (chapter && pastime?.Game == replay) f.FavoriteVisits = Math.Max(1, f.FavoriteVisits);
            if (game == "fishing" && _fishing?.ActivityId == a.Id)
            {
                var rival = FriendCatch(id, _fishing.Casts);
                double theirs = rival?.Kg ?? 0;
                double mine = FishingCatalog.Get(_fishing.BiggestFishId)?.Kg ?? 0;
                if (mine > theirs) f.FishingWins++;
                else if (mine < theirs) f.FishingLosses++;
                else f.FishingDraws++;
                string line = $"{name} " + (rival == null ? "空竿" : $"{rival.Name} {theirs:0.##} 千克");
                if (mine == 0) memory = "青湾钓鱼 · 我空竿";
                memory += " · " + line;
                if (f.FishingWins + f.FishingLosses + f.FishingDraws > 1)
                    memory += $" · 你 {f.FishingWins} 胜 {f.FishingLosses} 负 {f.FishingDraws} 平";
                if (host)
                {
                    var scores = a.Participants.Where(p => p.Phase == CityParticipantPhase.Participating && CitySamePlace(p.PersonId))
                        .Select(p => (id: p.PersonId, fish: FriendCatch(p.PersonId, _fishing.Casts))).ToArray();
                    double high = Math.Max(mine, scores.Max(s => s.fish?.Kg ?? 0));
                    string result = high == 0 ? "都空竿了" : mine == high && scores.All(s => (s.fish?.Kg ?? 0) < mine)
                        ? "你赢了" : "最重 " + string.Join("、", (mine == high ? new[] { "你" } : Array.Empty<string>())
                            .Concat(scores.Where(s => s.fish?.Kg == high).Select(s => CityPerson(s.id).Name)));
                    OutingLine(a, $"比鱼重 · {result}　你 {mine:0.##}  " + string.Join("  ", scores.Select(s =>
                        $"{CityPerson(s.id).Name} {s.fish?.Kg ?? 0:0.##}")) + " 千克");
                }
                follow = mine > theirs ? $"你那条 {mine:0.##} 千克的鱼我还惦记着。再比一回？"
                    : theirs > mine ? $"上回我钓到的{rival.Name}有 {theirs:0.##} 千克。这次能超过我吗？"
                    : "上回没分出高下。这回换个钓位试试？";
            }
            else if (game == "football" && a.DuelFinished)
            {
                if (a.DuelGoals > a.DuelAgainst) f.FootballWins++;
                else if (a.DuelGoals < a.DuelAgainst) f.FootballLosses++;
                else f.FootballDraws++;
                memory = $"和{name}踢球 · 你 {a.DuelGoals} 比 {a.DuelAgainst} · {f.FootballWins} 胜 {f.FootballLosses} 负 {f.FootballDraws} 平";
                follow = $"上回咱俩踢成 {a.DuelGoals} 比 {a.DuelAgainst}。"
                    + (a.DuelGoals > a.DuelAgainst ? "我想再守一回，给我个机会？" : "今晚还去老地方吗？");
                if (host) OutingLine(a, $"{name} · 交手 {f.FootballWins} 胜 {f.FootballLosses} 负 {f.FootballDraws} 平");
            }
            else if (IsKaraokeActivity(a) && a.KaraokeSang)
            {
                int song = Math.Clamp(a.KaraokeSongIndex, 0, KaraokeSongs.Length - 1);
                string title = KaraokeSongs[song].Title;
                bool requested = RequestedSong(id) == song;
                int score = (int)Math.Round(100 * a.KaraokeAccuracy);
                bool improved = f.LastSongPlusOne == song + 1 && score > f.BestChorus;
                f.BestChorus = f.LastSongPlusOne == song + 1 ? Math.Max(score, f.BestChorus) : score;
                f.LastSongPlusOne = song + 1;
                memory = $"一起唱过《{title}》 · 命中 {score}%";
                follow = f.BestChorus >= 75 && KaraokeSongs.Length > 1
                    ? $"《{title}》配合得挺好，下次换《{KaraokeSongs[RequestedSong(id)].Title}》怎么样？"
                    : id == "life_singer" ? $"《{title}》那句和声，我练好了。还来接唱吗？"
                    : $"上回的《{title}》还记得吗？咱俩再合一遍？";
                if (host && (improved || requested))
                    OutingLine(a, improved ? $"《{title}》合唱新纪录 · {score}%" : $"{name}点的《{title}》，一起唱完了。");
            }
            else if (game is "dinner" or "hotpot" && CityActivityService(a).Choices is { } dishes
                && a.ServiceChoice >= 0 && a.ServiceChoice < dishes.Length)
            {
                string dish = dishes[a.ServiceChoice];
                memory = $"和{name}一起吃了{dish}";
                follow = $"上回的{dish}还记得吗？这次换我来挑，去吃饭吧。";
            }
        }
    }
}
