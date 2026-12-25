using System;
using System.Collections.Generic;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        // 认识的时间来自实际交往记录。新旧存档都能重建，也不需要每天遍历居民去更新阶段。
        private readonly Dictionary<string, int> _metDays = new();
        private sealed class LifeChange
        {
            public readonly string Game, Topic, News, After;
            public readonly WalkMoment? Walk;
            public readonly WalkMoment Specialty;
            public readonly TablePlan? Table;
            public LifeChange(string game, string topic, string news, string after, WalkMoment? walk = null, TablePlan? table = null, WalkMoment specialty = default)
            {
                Game = game; Topic = topic; News = news; After = after; Walk = walk; Table = table; Specialty = specialty;
            }
        }

        private int LifePhase(string id)
        {
            if (string.IsNullOrEmpty(id) || !_metDays.TryGetValue(id, out var met) || !IsMet(id)) return 0;
            int age = Clock.Today.TotalDays - met - ConversationSeed(id) % GameDate.DaysPerWeek;
            if (age < 14) return 0;
            if (age < GameDate.DaysPerMonth + 7) return 1;
            int third = 2 * GameDate.DaysPerMonth + 12;
            return age < third ? 2 : 3 + (age - third) / GameDate.DaysPerMonth;
        }

        // 约好的地方、正在做的故事和湖边的约定优先。普通邀约不会每天重复同一件事。
        private LifeChange NewPlan(string id)
        {
            int phase = LifePhase(id);
            if (phase == 0 || Relation(id) < MinInviteRelation || !Workshop.Usable(id)) return null;
            var f = FriendOf(id);
            if (f != null && (f.SharedLife >= phase
                || f.ProjectReplyDay > 0 || f.ChapterLaterDay > 0 && !f.ChapterRead
                || f.ProjectChoice > 0 && !f.HelpedProject || ChapterRoute(id) != null)) return null;
            return LocalChange(id, phase);
        }

        private LifeChange LocalChange(string id, int phase)
        {
            if (phase > 3)
            {
                var f = FriendOf(id);
                var entries = MonthlyLife[id];
                if (f?.SharedLife == phase) return entries[f.LastLifeIndex];
                int chapter = LaterChapter(f, phase);
                if (chapter >= 0)
                {
                    var entry = entries[chapter];
                    var place = CityLifeCatalog.Activity(entry.Game)?.VenueId;
                    if (place != null && City.HasPlace(place) && DistrictAccessBlocker(City.GetPlace(place)) == null)
                        return entry;
                    // A locked practice range cannot be selected from the invitation page.
                    // Keep the chapter available for the next visit once that district opens.
                    if (entry.Game == "golf_pass_2h") return entries[2];
                }
                // 每四个月有一次街坊聚会。即使没参加也会照常举行，前几次帮过忙则会被请去搭把手。
                int month = phase - 4;
                int slot = month % 4;
                if (slot == 3) return entries[f != null && f.LastLifeJoined >= phase - 3 && f.LastLifeJoined < phase ? 4 : 3];
                return entries[(slot + month / 4) % 3];
            }
            var change = Changes[id][phase - 1];
            if (!NearbyChanges.TryGetValue((id, phase), out var local)) return change;
            var venue = CityLifeCatalog.Activity(change.Game)?.VenueId;
            return venue != null && City.HasPlace(venue) && DistrictAccessBlocker(City.GetPlace(venue)) == null
                ? change : local;
        }

        // 两次见面之间可能会开放新区，回忆要记住玩家实际去的地方。
        private static LifeChange RememberedLife(TownFriend f)
        {
            if (f.SharedLife > 3) return MonthlyLife[f.Person][f.LastLifeIndex];
            return f.LifeNearby && NearbyChanges.TryGetValue((f.Person, f.SharedLife), out var local)
                ? local : Changes[f.Person][f.SharedLife - 1];
        }

        public string RecentOutingTopic(string id, string game) =>
            NewPlan(id) is { } plan && plan.Game == game ? plan.Topic : null;

        private string SocialDestination(string id) => ChapterRoute(id)?.Game
            ?? (PreferredOuting(id) == null ? NewPlan(id)?.Game : null) ?? NextProject(id)?.Game;

        // 近况会影响真正的去处。可用时段、路程、场馆开放和回去上班的判断仍由城市日程处理。
        private LifeChange RegularStop(string id)
        {
            int phase = LifePhase(id);
            if (phase == 0) return null;
            int date = Clock.Today.TotalDays + ConversationSeed(id) % 1000;
            if (date % 3 == 0) return phase >= 13 ? MonthlyLife[id][GatheringPlaces[id].slot] : null;
            if (phase > 3) return LocalChange(id, date % 3 == 1 ? phase : Math.Max(3, phase - 1));
            int index = date % 3 == 1 ? phase - 1 : date / GameDate.DaysPerWeek % phase;
            return LocalChange(id, index + 1);
        }

        private string HabitPlace(string id) => RegularStop(id) is LifeChange stop ? CityLifeCatalog.Activity(stop.Game)?.VenueId : null;

        public string CurrentLifeTask(string id)
        {
            if (LifePhase(id) < 4 || !CitySamePlace(id) || CityPersonState(id)?.Task != CityPersonTask.Leisure) return null;
            var stop = RegularStop(id);
            if (stop == null || CityLifeCatalog.Activity(stop.Game)?.VenueId != CurrentPlace.Id) return null;
            return LifePhase(id) >= 13 && MonthlyLife[id][GatheringPlaces[id].slot] == stop
                ? GatheringPlaces[id].task : stop.Topic;
        }

        private string LifeHint(string id)
        {
            int phase = LifePhase(id);
            if (phase == 0) return null;
            var f = FriendOf(id);
            if (f is { LifeReplyDay: > 0, SharedLife: >= 1 } && Clock.Today.TotalDays >= f.LifeReplyDay)
                return $"还记得上次{RememberedLife(f).Topic}吗？";
            var plan = NewPlan(id);
            if (CurrentLifeTask(id) is string task && task != plan?.Topic)
                return $"我来这儿{task}。你怎么也来了？";
            if (plan == null) return null;
            var venue = City.GetPlace(CityLifeCatalog.Activity(plan.Game).VenueId);
            return CitySamePlace(id) && CurrentPlace == venue ? $"今天正好来{plan.Topic}，一起吗？"
                : $"最近常去{venue.Name}{plan.Topic}。";
        }

        private string LifeChat(string id)
        {
            int phase = LifePhase(id);
            if (phase == 0) return null;
            var f = FriendOf(id);
            if (f is { LifeReplyDay: > 0, SharedLife: >= 1 } && Clock.Today.TotalDays >= f.LifeReplyDay)
            {
                f.LifeReplyDay = 0;
                return RememberedLife(f).After;
            }
            if ((f?.HeardLife ?? 0) >= phase || Relation(id) < MinInviteRelation
                || f is { ProjectReplyDay: > 0 } && Clock.Today.TotalDays >= f.ProjectReplyDay
                || ChapterRoute(id) != null) return null;
            f ??= Friend(id);
            // 熟识一年后留下一处长期聚点。同一件事再办时，保留玩法，不重播初次的故事。
            if (phase >= 13 && (f.LifeNewsMask & 32) == 0
                && (LaterChapter(f, phase) < 0 || CurrentLifeTask(id) == GatheringPlaces[id].task))
            {
                f.LifeNewsMask |= 32;
                return GatheringPlaces[id].line;
            }
            f.HeardLife = phase;
            var change = LocalChange(id, phase);
            return FirstLifeNews(f, change, phase) ? change.News : null;
        }

        private static bool FirstLifeNews(TownFriend f, LifeChange change, int phase)
        {
            if (phase <= 3) return true;
            int index = Array.IndexOf(MonthlyLife[f.Person], change);
            // Bit 5 was already used for the first visit to the regular gathering place.
            int bit = 1 << (index >= 5 ? index + 1 : index);
            bool first = (f.LifeNewsMask & bit) == 0;
            f.LifeNewsMask |= bit;
            return first;
        }

        private void ShareLifeChange(TownFriend f, string game, CityActivity activity)
        {
            if (activity == null || activity.State != CityActivityPhase.Completed || activity.HasPartialSettlement
                || activity.Participants.Length != 1 || NewPlan(f.Person) is not { } change || !SameActivity(game, change.Game)) return;
            if (change.Specialty.Play != ParkPlay.None && !PerformedSpecialty(activity, change)) return;
            if (change.Walk is WalkMoment walk && activity.WalkHits < (walk.Rule == OutingRule.Classic ? 1 : WalkGoal(walk.Game))
                || change.Table.HasValue && !activity.TablePlayed
                || game == "ktv" && !activity.KaraokeSang) return;
            int phase = LifePhase(f.Person);
            if (f.HeardLife < phase && FirstLifeNews(f, change, phase))
            {
                RememberSocial(f.Person, change.News);
                OutingLine(activity, $"{CityPerson(f.Person).Name}：“{change.News}”");
            }
            if (f.LifeReplyDay > 0) RememberSocial(f.Person, RememberedLife(f).After);
            f.HeardLife = f.SharedLife = phase;
            if (phase > 3)
            {
                f.LastLifeIndex = Array.IndexOf(MonthlyLife[f.Person], change);
                f.LastLifeJoined = phase;
                int bit = 1 << f.LastLifeIndex;
                if ((f.LifePlayedMask & bit) != 0)
                {
                    f.LifeReplyDay = 0;
                    return;
                }
                f.LifePlayedMask |= bit;
            }
            else f.LifeNearby = change != Changes[f.Person][phase - 1];
            f.LifeReplyDay = Clock.Today.TotalDays + 1;
        }

        // 还去不了台球厅、电玩城时，留在熟悉的街区也能参与同一段生活。
        private static readonly Dictionary<(string, int), LifeChange> NearbyChanges = new()
        {
            [("lin", 3)] = new("dinner", "给家长讲球路", "孩子们嫌家长在场边瞎指挥，把我们赶去打台球了。现在吃饭也有人问我怎么瞄准。", "上次咱们拿碗碟摆的那一杆，家长们都学会了。今天孩子们挤过来要当裁判。",
                table: new TablePlan(TablePlay.PassDish, 2, .5f, "借我那碟豆腐当白球，给家长们演示一杆。", "从这儿擦过去就行。他们这回该看明白了。", "拿碗碟摆球路")),
            [("life_coach", 3)] = new("hike", "陪老队友热身", "孩子们自己带热身了。周五我约上了老队友，他们改打台球了，还肯陪我踢两脚。", "上回咱俩传球的地方，老队友全来了。那位以前一拿球就射门的，今天居然传给我了。",
                walk: new WalkMoment(WalkGame.Pass, "传到脚边就行，老队友的膝盖可经不起长跑了。", "就是这样。他们能再踢上好几年。")),
            [("life_ning", 2)] = new("hike", "试水漂的角度", "大姐教我打台球，说角度得亲手试过才记得住。我俩现在连打水漂都在比谁算得准。", "咱们上次打水漂的地方，我量了一下。大姐把角度画在地上，这回换我给她讲题了。",
                walk: new WalkMoment(WalkGame.Skim, "你打个水漂，我在岸边记下它弹起来的角度。", "比我想的平多了。等我画给大姐看！")),
            [("ake", 1)] = new("dinner", "拍片尾", "我开始自己剪片了。想把每回收工的那顿饭拍下来，哪天忘了吃饭，片尾就开天窗。", "上次咱们拍的那道菜，观众一眼就认出是哪家了。现在收工总有人问，今天吃什么？",
                table: new TablePlan(TablePlay.Snapshot, 1, .5f, "帮我拍张主菜当片尾，趁热气还在。", "正好，我把字幕放在盘子底下。", "给短片拍片尾")),
            [("ake", 3)] = new("hike", "跟朋友拍合照", "我每星期空出一个晚上不直播，跟那几个朋友打台球。现在他们想要一张没开滤镜的合照。", "上回咱们拍鸟的那棵树下，终于拍成了。没人看镜头，大家都在笑我来不及跑回来。",
                walk: new WalkMoment(WalkGame.Bird, "拍只鸟试试快门吧，我们几个比它还坐不住。", "这下行了，连翅膀尖都拍清楚了。")),
        };

        private static readonly Dictionary<string, LifeChange[]> Changes = new()
        {
            ["lin"] = new LifeChange[]
            {
                new("hike", "带小孩练传球", "老同学上夜班，我帮他接女儿。她抱着球不肯回家，我只好又买了双球鞋。", "上回咱们踢球那块地，她拿书包摆了两个球门。今天终于肯让我也当回前锋了。",
                    walk: new WalkMoment(WalkGame.Pass, "帮我试个慢球，小朋友刚学会用脚内侧接。", "就这个力道。她不用追到草丛里捡球了。")),
                new("dinner", "给小队点晚饭", "现在放学来踢球的有六个。我挨个问晚饭吃什么，记了满满一张装机单。", "咱们吃饭那桌刚好坐六个。小队长数了数，自己挪了个凳子过来，给我留的。",
                    table: new TablePlan(TablePlay.Snapshot, 1, .5f, "把主菜拍给小队长看，他负责数人头。", "他说要七份。等一下，他把我也算进去了。", "给小队点晚饭")),
                new("leisure_billiards", "教家长打球", "孩子们嫌家长在场边瞎指挥，把我们赶去打台球了。我现在每周教一回新手。", "咱们上次打的那张台子，家长们包了一个钟头。这回轮到孩子隔着玻璃指挥了。"),
            },
            ["life_singer"] = new LifeChange[]
            {
                new("ktv", "陪妈妈练歌", "我妈偷偷来歌房录了一遍，说要在外婆生日那天唱。我答应每周陪她练一次。", "咱俩那天唱完，我妈在门口问，跑调了也能这么高兴吗？现在她敢开原声了。"),
                new("dinner", "陪外婆听老歌", "寿宴上妈妈才唱了两句，外婆就接上了。现在每周三我陪外婆吃饭，听她教我后半段。", "那天咱们邻桌那位阿姨认得外婆。她说这俩人当年逃过一节课，就为了去学这首歌。",
                    table: new TablePlan(TablePlay.Pour, 1, .5f, "给我倒半杯吧。外婆教我的那段得一口气唱完。", "够了，外婆以前就用这么点茶润嗓子。", "陪外婆听老歌")),
                new("hike", "试唱新学的歌", "外婆腿脚好多了，约了老同学去湖边唱歌。我背谱架，她拿着小本子点名。", "咱们走过的那段路，她俩唱了个来回。回家我才发现，外婆把我的名字也添进去了。",
                    walk: new WalkMoment(WalkGame.Bird, "拍下那只鸟吧，我试试从它停下的地方接一句。", "留这么长一口气，后排的阿姨也跟得上了。")),
            },
            ["res_coder"] = new LifeChange[]
            {
                new("oldmarket_visit", "找坏掉的键盘", "我开始收坏键盘了。邻居家的孩子把第一把拆成了两百多个零件，一颗都没丢。", "咱们去过的摊主留了只透明键帽。孩子把自己的名字写在下面，按一下就亮。"),
                new("hike", "带学生试纸飞机", "周末那几个孩子老坐着拆机器，我把课挪到了湖边。这周比谁的纸飞机飞得直。", "咱们上回那片草地够大。最怕上台的小孩跑得最快，回来还给大家讲了一遍折法。",
                    walk: new WalkMoment(WalkGame.Plane, "来试试这张新折法，孩子们说它不会跑偏。", "这下我服了。明天请他们给我上课。")),
                new("dinner", "听徒弟讲课", "我把周末的课交给第一个小徒弟了。下课吃饭的时候，我也得举手才能问问题。", "咱们吃饭那天我还怕他怯场。昨天他把我讲错的地方圈了三处，一处没冤枉我。",
                    table: new TablePlan(TablePlay.PassDish, 2, .5f, "借我一碟豆腐，给你看看徒弟是怎么教我装机的。", "他说别把手放上去，让别人自己试。我学会了。", "听徒弟讲课")),
            },
            ["life_ming"] = new LifeChange[]
            {
                new("bar", "认老磁带里的声音", "有盘磁带上全是杯子响。我拿去吧台问，老板一耳朵听出了老码头那间舞厅。", "咱们坐过的位子底下有个旧箱子。老板今天翻出一本舞厅的点歌簿，说借我看看。"),
                new("ktv", "找当年的领唱", "我照着点歌簿找到了当年的领唱。她不肯上台，倒愿意在小包间教我两句。", "咱们唱过的那间房，她一进门就笑。窗户开在左边，跟老舞厅一模一样。"),
                new("dinner", "请老乐手吃饭", "老乐队的人快找齐了。每月聚一次，轮流带一样当年散场后最爱吃的菜。", "咱们上回点的那道菜，有人一连要了两份。第二份带给还在开末班车的鼓手。",
                    table: new TablePlan(TablePlay.Toast, 1, .5f, "老鼓手喜欢拿杯子起拍。你来起个头？", "听见这声，我就知道下一小节该进来了。", "请老乐手吃饭")),
            },
            ["keeper_agent"] = new LifeChange[]
            {
                new("dinner", "陪爸爸练用筷子", "爸爸出院以后嫌家里人老盯着他吃饭。我下班就接他出来，两个人慢慢吃。", "咱们去的那家筷子轻。昨天爸爸夹起一粒花生，先放进了我碗里。",
                    table: new TablePlan(TablePlay.PassDish, 2, .5f, "把豆腐递过来吧，我试试爸爸用的这双筷子。", "夹起来了。原来坐近点就没那么费劲。", "陪爸爸练用筷子")),
                new("hike", "陪爸爸散步", "爸爸能自己走一段了。湖边的长椅我全编了号，他每周多走一张。", "咱们歇过脚的长椅他走到了，还嫌我算错，说中间新添的那张不能算。",
                    walk: new WalkMoment(WalkGame.Butterfly, "帮我拍只蝴蝶，给爸爸当下一段路的路标。", "有这张照片，他会记得在哪儿转弯。")),
                new("fishing", "跟爸爸学钓鱼", "现在爸爸出门都不等我了。非说我得学会自己上饵，才肯把旧鱼竿给我。", "咱们上次那个位置，爸爸给我留了张小凳。今天头一回，他坐着等我收线。"),
            },
            ["keeper_phone"] = new LifeChange[]
            {
                new("hike", "给早班的人拍花", "上早班总碰见一个扫地的阿姨。她每天留一朵掉下来的花，叫我帮她拍照。", "咱们去过的湖边，今天她挑了片叶子。说花看完了，想看看树长什么样。",
                    walk: new WalkMoment(WalkGame.Butterfly, "拍下花间那只蝴蝶吧，阿姨的相册还缺张封面。", "翅膀刚好张开，下面还能放一行小字。")),
                new("dinner", "帮阿姨选照片", "阿姨的女儿快生了。她想把一年里见过的花做成相册，吃早饭时我帮她挑。", "咱们坐过的窗边光好。她给相册写了第一句话，叫你看，外婆每天都从这儿经过。",
                    table: new TablePlan(TablePlay.Snapshot, 1, .5f, "帮我拍张主菜，试试窗边的光，待会儿翻拍相册。", "这样斜一点拍，照片上的反光果然没了。", "帮阿姨选照片")),
                new("ktv", "录一首摇篮曲", "小宝宝满月了。阿姨学会自己按录音键了，最近在练一首方言摇篮曲。", "咱们去过的歌房里，她录了七遍。最后挑了打喷嚏的那遍，说宝宝听见这个会笑。"),
            },
            ["resident_dengyue"] = new LifeChange[]
            {
                new("oldmarket_visit", "淘旧招牌", "有家老铺关门，老板把招牌送我了。现在我每周去旧物摊找一块，想把那条街拼回来。", "咱们看过的那个摊子底下还压着半个字。接起来才发现，原来是家照相馆。"),
                new("hike", "画消失的老街", "我带了几块招牌的拓印去湖边。老街坊拿树枝在地上给我画了条巷子。", "上次咱们走的路底下原来有座桥。今天有三个人来给我画桥，全画得不一样。",
                    walk: new WalkMoment(WalkGame.Plane, "拿这张画了一半的街景试飞，看看从桥上能飞多远。", "就落在老码头的位置。巷口应该更靠左。")),
                new("dinner", "请街坊认铺子", "我把老街画成餐垫了。吃过饭，谁想起来一家店，就把名字补在上面。", "咱们那桌的餐垫写满了。翻到背面，还有人画了条小时候逃课的近路。",
                    table: new TablePlan(TablePlay.PassDish, 2, .5f, "把小碟子递过来，它代表老街尽头的水塔。", "照这么摆，理发店应该在筷子旁边。", "请街坊认铺子")),
            },
            ["life_coach"] = new LifeChange[]
            {
                new("hike", "陪替补练传球", "最近我把主力的加练停了，腾出傍晚，陪几个总坐板凳的孩子练传球。", "咱们练过的地方，那个最安静的孩子今天第一次喊了声传给我。",
                    walk: new WalkMoment(WalkGame.Pass, "接一脚试试，我想让替补也敢要球。", "对，球到了脚边再做决定也来得及。")),
                new("dinner", "陪队长排首发", "新队长是从替补里选的。每次训练完他都拖着我吃饭，拿筷子摆阵型。", "咱们吃饭那桌可遭罪了。小队长用十二只碟子摆了半天，才发现把裁判也算上了。",
                    table: new TablePlan(TablePlay.PassDish, 0, .5f, "借我一碗饭当门将，你看这个阵型怎么样？", "门将往前一挪，整条线都活了。", "陪队长排首发")),
                new("leisure_billiards", "和老队友打球", "孩子们自己带热身了。我终于能在周五去见老队友，他们改打台球了。", "咱们那张台子成了固定场地。以前最爱抢射门的那个，现在肯停下来教我瞄准了。"),
            },
            ["racer_0"] = new LifeChange[]
            {
                new("fishing", "练耐心", "我把周日的闹钟关了，借了根竿子。第一次钓鱼坐了八分钟就想看表。", "咱们那天收竿以后，我又坐了一会儿。直到天黑，才想起手表落在车里了。"),
                new("dinner", "教弟弟做饭", "弟弟搬来跟我住了。他说比赛看不懂，问我能不能教他做一道慢慢炖的菜。", "咱们上次吃的那道菜，他自己琢磨出来了。我等了两个钟头，没催过一回。",
                    table: new TablePlan(TablePlay.Snapshot, 1, .5f, "拍下这份主菜，我弟问他盛得像不像。", "他回得真快。说盘子买大了，得再添一勺。", "教弟弟做饭")),
                new("hike", "陪弟弟练跑步", "弟弟报了长跑。我开惯了车，跟着他跑半圈就喘，只好约在湖边天天练。", "咱们散步那一圈，我终于能跑完了。弟弟一直在前面慢慢倒着跑，怕我掉队。",
                    walk: new WalkMoment(WalkGame.Pass, "来回传几脚吧。我弟说我跑起来只会往前冲。", "终于学会停下来了。球没丢，人也没喘。")),
            },
            ["res_student"] = new LifeChange[]
            {
                new("oldmarket_visit", "淘旧手柄", "我的第一笔兼职工资到账了。想淘两只旧手柄，给宿舍留一对公用的。", "咱们看过的那只，换个胶垫就好了。舍友拿到手第一件事就是把第二只递给我。"),
                new("ktv", "排毕业节目", "宿舍要散了。大家说毕业节目要唱一首谁都不会的歌，从头一起学。", "咱们唱过的那间房还空着。四个人练到最后，只有关门那句谢谢光临最齐。"),
                new("dinner", "和新同事吃午饭", "我上班了。第一天不敢问谁一起吃饭，现在轮到我去叫刚来的那个新人了。", "咱们上次那桌今天挤了五个人。新人还带来一个饭搭子，是我以前的舍友。",
                    table: new TablePlan(TablePlay.PassDish, 2, .5f, "把小碟子往这边挪一下，我试试多留一个位子。", "这儿正合适。明天就叫那个新来的坐我旁边。", "和新同事吃午饭")),
            },
            ["momo"] = new LifeChange[]
            {
                new("hike", "给鸟巢做记录", "我认得窗边那只鸟了。最近它来回叼草，我搬了把凳子去湖边，隔远点记它哪天搬家。", "咱们那天绕开的树下多了两片蛋壳。我拿相机等了一下午，只拍到一张张着的嘴。",
                    walk: new WalkMoment(WalkGame.Bird, "站这儿拍就行，别惊动它。看看嘴里叼的什么？", "这回是虫子！看来小家伙已经孵出来了。")),
                new("fishing", "跟钓友数水鸟", "钓场的叔叔说我数错了鸭子。我去跟他坐了一早上，发现他连哪只是外来的都知道。", "咱们那天见到的小鸭今天排成了两队。叔叔总算承认，他上回也漏数了一只。"),
                new("dinner", "画观鸟小报", "现在每个月我都画一张观鸟小报。餐厅肯让我贴在窗边，孩子们吃饭时拿它找鸟。", "咱们上次那张桌边贴满了小纸条。有个歪歪扭扭的字写着，麻雀也算呀。",
                    table: new TablePlan(TablePlay.Snapshot, 2, .5f, "拍下小碟子。我想照着这个大小排小报的插图。", "这个尺寸够了，旁边还能留一格让人补画。", "画观鸟小报")),
            },
            ["ake"] = new LifeChange[]
            {
                new("leisure_claw", "挑直播间的吉祥物", "我开始自己剪片了。想夹个小家伙放在屏幕边上，每剪完一段就给它换个姿势。", "咱们去的那台机器换了新货。老板捡到我落下的剪辑笔记，在最后一页画了只小熊。"),
                new("bar", "见第一批老观众", "有三个从开播就来看我的人住在附近。我们约了去吧台见面，先不报网名。", "咱们坐过的那排凳子刚好够。还没开始猜，我一笑他们就全认出来了。"),
                new("leisure_billiards", "跟朋友练双打", "我每星期空出一个晚上不直播，跟那几个朋友打台球。头一回输了也不用看弹幕。", "上回咱们那桌旁边挂了张手写赛程。我排在最后，名字是他们给我起的小名。"),
            },
            ["qiao"] = new LifeChange[]
            {
                new("oldmarket_visit", "找旧打字机", "我在摊上试了台打字机，按到回车的时候，想起我妈以前下夜班还得帮人打材料。", "咱们逛过那家还有一卷色带。装上以后我打的第一行是妈妈的名字。"),
                new("dinner", "给妈妈念稿子", "我妈终于愿意讲夜班的事了。每次吃饭她讲一段，我回去写，下一顿再念给她听。", "咱们上次那张桌子靠窗。妈妈今天坐在那里读完第三页，拿笔把自己的年龄往小了改。",
                    table: new TablePlan(TablePlay.Pour, 1, .5f, "帮我添半杯茶。念到第三页我总会紧张。", "谢谢。有个人肯等我把这一段念完就好了。", "给妈妈念稿子")),
                new("hike", "给街坊读小报", "妈妈把稿子拿去给街坊看了。现在周末湖边总有人拿着一叠纸等我念。", "咱们歇过脚的椅子旁，多了个装稿子的布袋。我妈往里投了第一篇，署了真名。",
                    walk: new WalkMoment(WalkGame.Plane, "小报的样张多印了几份，咱们试飞一张。", "落得真近。明天在这里放个收稿箱吧。")),
            },
            ["resident_baiming"] = new LifeChange[]
            {
                new("hike", "给老街量步数", "我不用尺了，每天下班沿湖数步子。想把回家的路折成一张能装进口袋的小地图。", "咱们那天走过的拐角，我来回量了三遍。最后发现我一边聊天，步子就会变小。",
                    walk: new WalkMoment(WalkGame.Skim, "打个水漂吧，我想把落点画在地图上。", "这一跳，刚好够画成从桥头到码头的虚线。")),
                new("dinner", "教孩子叠纸屋", "附近几个孩子看我叠地图，非要把自家也添上。现在吃完饭就挤过来借餐巾纸。", "咱俩坐过的桌上立了四栋小房子。最小的孩子给每一栋都开了扇能推开的门。",
                    table: new TablePlan(TablePlay.PassDish, 0, .5f, "把饭碗递给我，我得试试纸屋叠多大。", "比碗口小一点，孩子们就能捧在手心了。", "教孩子叠纸屋")),
                new("oldmarket_visit", "找装纸街的木箱", "纸房子多得家里摆不下了。我想找只浅木箱，连街带巷一起搬去展览。", "咱们逛完那天，摊主留了一个旧抽屉给我。拉手朝外，正好当码头。"),
            },
            ["life_curator"] = new LifeChange[]
            {
                new("oldmarket_visit", "收有故事的旧杯子", "最近我收杯子只问一件事，以前谁用它喝水？答案我都写在杯底了。", "咱们去过的那个摊主送来一对搪瓷缸。一个写着爸，一个写着厂长，原来是同一个人。"),
                new("dinner", "给旧杯子认主人", "有个阿姨来认杯子，说底下的字是她写的。我约她吃饭，想听听那家厂的事。", "咱们吃饭那桌今天来了四位老工友。他们用盘子把车间的位置全摆出来了。",
                    table: new TablePlan(TablePlay.Toast, 1, .5f, "碰个杯吧。我在想，旧杯子的声音也值得留下来。", "这一声脆。等展览开了，就拿它当开场。", "给旧杯子认主人")),
                new("hike", "带街坊看露天展", "我把旧杯子的照片挂在散步道边。连着三天，有人过来给空白的几张补名字。", "咱们走过的那排树下，最后一个名字也补上了。写字的人站了好久才走。",
                    walk: new WalkMoment(WalkGame.Butterfly, "拍一只停在花边的蝴蝶，拿来试试展签的颜色。", "白底显得翅膀更透，就用这张吧。")),
            },
            ["life_ning"] = new LifeChange[]
            {
                new("dinner", "陪夜校同学吃饭", "我报名读夜校了。第一天不敢坐前排，倒是在下课吃饭时认识了隔壁班的大姐。", "咱们上次那桌成了复习角。我算不明白的那道题，大姐拿一张结账单就讲通了。",
                    table: new TablePlan(TablePlay.PassDish, 2, .5f, "把豆腐递过来，我给你演一遍大姐怎么教分数。", "你看，同样一碟豆腐，分给两个人和分给三个人是不一样的。", "陪夜校同学吃饭")),
                new("leisure_billiards", "跟同学练角度", "大姐拉我去打台球，说课本上的角度得亲手撞一次才记得住。还真有点用。", "咱们打完那晚我回去做了套卷子。最后一题，我在草稿上老老实实画了张球台。"),
                new("hike", "陪新学员背书", "证考下来了。我现在每周陪新学员沿湖背一段，走到哪棵树该背什么都记得。", "咱们上回停下的地方，有人用粉笔画了道题。今天路过时已经有两种解法了。",
                    walk: new WalkMoment(WalkGame.Bird, "帮我拍下树梢那只鸟，我想用它教新同学记位置。", "背到这里该翻页了。下次看见这棵树准忘不了。")),
            },
            ["resident_zengyu"] = new LifeChange[]
            {
                new("dinner", "陪爸爸试口味", "我爸最近每周约我尝一道菜。说不许我先报价格，只问下次愿不愿意再吃。", "咱们上次点的菜他给了满分。理由写得很小，女儿肯多坐一会儿。",
                    table: new TablePlan(TablePlay.Snapshot, 1, .5f, "给这份菜拍张照，我先不把价钱告诉爸爸。", "他只问了一句，明天还来吗？", "陪爸爸试口味")),
                new("fishing", "陪爸爸学钓鱼", "爸爸把店里的事交给徒弟了。闲不住，第一天就拉我去买鱼竿，连说明书都没拆。", "咱们收竿以后，他把说明书认真读了两遍。今天终于没再把浮漂装反。"),
                new("ktv", "排爸爸的退休节目", "徒弟们要给爸爸补办退休宴。他嘴上说麻烦，背地里已经练了半个月的歌。", "咱们去过的包间里，他对着空沙发说了三次谢谢大家。轮到真上台，只唱了一句就笑了。"),
            },
            ["life_creator"] = new LifeChange[]
            {
                new("oldmarket_visit", "找发条零件", "我拆了家里那只不走的闹钟。现在每次去旧物摊，都带着它缺的那颗齿轮的拓印。", "咱们上次路过的摊主给我留了个玩具车。齿轮正好合适，还能多做一只兔子。"),
                new("hike", "试跑发条玩具", "新做的兔子一跑就拐弯。我带它去湖边试，放学的小孩追着它跑了半条路。", "咱们上回走过的那道弯，它今天自己转过去了。我没舍得再把它调直。",
                    walk: new WalkMoment(WalkGame.Plane, "试试这个纸机翼，我想装在发条兔子身上。", "落地没翻跟头！兔子有耳朵了。")),
                new("dinner", "办玩具修理午餐", "现在每月有个周末，我吃完午饭就给小朋友修玩具。修不好的，大家一起改。", "咱俩吃饭那桌今天坐了三个小师傅。一辆没轮子的车被他们改成了船。",
                    table: new TablePlan(TablePlay.PassDish, 2, .5f, "借个小碟子比一下，桌上得给零件留个地方。", "够了。这里放螺丝，孩子们就找得到了。", "办玩具修理午餐")),
            },
            ["life_designer"] = new LifeChange[]
            {
                new("hike", "试穿新改的外套", "我开始接改衣的活了。先给自己改一件，每天出去走一圈，看哪里勒得慌。", "咱们散步那天我一路都能把手放兜里。这回口袋终于没缝浅。",
                    walk: new WalkMoment(WalkGame.Pass, "传几个球吧，我想试试新外套转身会不会绷。", "胳膊伸得开，口袋里的钥匙也没掉。")),
                new("oldmarket_visit", "淘旧扣子", "最近来改衣服的人都想留下原来的扣子。我随身带着一张色卡，到旧摊上找同款。", "咱们去的摊子翻出一颗小铜扣。客人拿着看了半天，说这下外套又像妈妈穿过的那件了。"),
                new("dinner", "教街坊缝口袋", "我租了个小工作间。中午关门一小时，带隔壁店的几个阿姨吃饭，顺手教她们补衣服。", "咱们午饭那张桌的桌布裂了个口。三个阿姨抢着补，最后绣了一排小花。",
                    table: new TablePlan(TablePlay.Snapshot, 2, .5f, "帮我把小碟子拍下来，想照着边缘裁个圆口袋。", "这个弧度正好，手伸进去不会卡。", "教街坊缝口袋")),
            },
            ["resident_ningxi"] = new LifeChange[]
            {
                new("hike", "等湖边的光", "我开始拍同一个位置了。每天傍晚去湖边站十分钟，看最后一点光落在哪里。", "咱们上次路过的那艘船，今天终于挪开了。原来后面还有一座小桥。",
                    walk: new WalkMoment(WalkGame.Bird, "趁光还在，拍一张树上的鸟。", "翅膀那圈光正好。明天我还来这里等。")),
                new("dinner", "拍晚归人的第一餐", "我把镜头从湖边挪到餐桌了。想拍一组下了夜班的人，坐下来吃第一口热饭的样子。", "咱们吃饭那个位置刚好背光。我只拍到了两只手，照片的主人一眼就认出了自己。",
                    table: new TablePlan(TablePlay.Snapshot, 1, .5f, "拍下这碗热饭，试试我新找的角度。", "这张好。光落在碗里，谁都不用看镜头。", "拍晚归人的第一餐")),
                new("oldmarket_visit", "找一台旧放映机", "我借到了面白墙，打算每月放一次街坊的照片。就缺一台能用的老放映机。", "咱们上次碰见的老板把机器送来了。第一张放上墙的照片，就是他店里那排旧相框。"),
            },
            ["resident_zhaoyu"] = new LifeChange[]
            {
                new("bar", "录打烊前的声音", "我在录镇上最后关门的声音。酒吧老板说他每天收杯子的顺序都一样，我还不信。", "咱们走后我把录音倒回去听了三遍。老板漏了一只杯子，他给自己留的。"),
                new("hike", "录清晨的鸟叫", "夜里的声音收齐了。现在我倒过来，去找每天第一个醒来的家伙。", "咱们走过的那片树丛里，最先叫的居然是学鸟叫的晨练大爷。",
                    walk: new WalkMoment(WalkGame.Bird, "帮我拍到那只鸟，我得分清是哪一种叫声。", "原来是它！我一直把背景里那声当车铃。")),
                new("ktv", "给小镇的录音配旁白", "我把一天的声音剪成了三分钟。现在借歌房的麦克风，请街坊自己把名字念进去。", "咱们上次那支麦克风有点杂音。大家坚持要留下，说那也是镇上的声音。"),
            },
            ["life_golfer"] = new LifeChange[]
            {
                new("fishing", "带邻居学钓鱼", "邻居退休送了我一盒鱼钩。现在每周去钓场，他教我认鱼，我教他抛竿。", "上次咱们坐的位置，今天被他提前占了。旁边还支着一把专给我挡太阳的伞。"),
                new("hike", "跟邻居找丢的球", "隔壁老先生想学打球了。我先带他沿湖捡球，他个个擦干净，像捡到宝似的。", "咱们路过那座桥的时候漏了一个。老先生今天找到了，上面写着我十年前的名字。",
                    walk: new WalkMoment(WalkGame.Skim, "打个水漂给我看看。老先生说球是这样弹走的。", "难怪找不着，第二跳就过了桥洞。")),
                new("dinner", "跟老先生商量比赛", "我们约了场两个人的比赛。老先生坚持先把赛后吃什么定下来，怕我输了赖账。", "咱们吃过的那家他订好位了。我俩打平，最后还是他请客，说收了我这么久的学费。",
                    table: new TablePlan(TablePlay.Toast, 1, .5f, "先碰个杯，比赛之前咱们说好，谁输谁请客。", "好，老先生那边也得照这个规矩办。", "跟老先生商量比赛")),
            },
            ["resident_jiyun"] = new LifeChange[]
            {
                new("dinner", "试一个人吃的小份菜", "楼下新搬来个夜班护士，总吃剩半份饭。我和老板商量好了，先拿我试小份菜。", "咱们坐过的那桌多了张小菜单。她昨天吃得干干净净，还把汤也喝完了。",
                    table: new TablePlan(TablePlay.PassDish, 2, .5f, "帮我把豆腐递过来，我看看一人份够不够。", "两样小菜搭在一起，吃完不用带剩菜了。", "试一个人吃的小份菜")),
                new("oldmarket_visit", "给邻居挑餐具", "护士说家里只有一只碗。现在旧摊上有好看的小碟子，我就拍给她看。", "咱们逛过的那家摊子，她自己去了。挑了两双筷子，说下班请我吃面。"),
                new("ktv", "跟邻居学唱家乡戏", "楼下那位调到白班了。每逢休息她就拉我去歌房，教我她家乡的戏。", "咱们唱过的那间房里，她拨通了家里的电话。她妈妈在那头纠正了我四个字。"),
            },
            ["racer_3"] = new LifeChange[]
            {
                new("oldmarket_visit", "找旧车上的收音机", "师傅把他第一辆车交给我翻修。我找了好几天，就差一台原样的收音机。", "咱们看过的那台通电了。师傅拧到一个早就停播的台，听了好久的沙沙声。"),
                new("dinner", "给师傅挑便当", "车能开了，师傅却要退休了。我想临走前给他送几天饭，补上那些被我耽误的午休。", "咱们上次点的那份，他吃完把盒子刷得锃亮。里面放了一把车库的备用钥匙。",
                    table: new TablePlan(TablePlay.Snapshot, 1, .5f, "拍一下主菜吧，师傅看一眼就知道想不想吃。", "他回了个空饭盒的照片。我懂了。", "给师傅挑便当")),
                new("hike", "带新徒弟认路", "车库来了个新徒弟，老是找错送件的门。我带他沿湖走一趟，教他记招牌。", "咱们走过的岔路口，他今天自己认出来了。还抄了条近路，比我早到五分钟。",
                    walk: new WalkMoment(WalkGame.Plane, "来，试飞这张旧送件单。顺着风走就是近路。", "落在岔路口了。徒弟总在那儿拐早了。")),
            },
            ["resident_luoya"] = new LifeChange[]
            {
                new("ktv", "给合唱队找低声部", "我们楼里几个人凑了支合唱队。高音挤成一排，低音只有我家楼下卖早点的大哥。", "咱们唱完那天，隔壁包间有个人过来借谱子。今天他带了两个男低音来。"),
                new("dinner", "给合唱队排座位", "队里的人下班时间都不一样。现在我订个大桌，来几个就先吃几个，吃完再排练。", "咱们那桌最晚到的姑娘，昨天第一个来。她说想试试替别人留座是什么感觉。",
                    table: new TablePlan(TablePlay.PassDish, 0, .5f, "把米饭往这边挪一点，给晚下班的人留个位置。", "这样她一进门就看得见咱们。", "给合唱队排座位")),
                new("hike", "带合唱队试露天场地", "我们接到第一场演出了，就在湖边。我现在每天去试一遍，唱到哪儿会被风吹散。", "上次咱们站的地方正合适。演出结束时，散步的人把最后一句又齐齐唱了一遍。",
                    walk: new WalkMoment(WalkGame.Skim, "打个水漂吧，我想听听这边的回声。", "这头回声短，合唱队就站这里。")),
            },
        };
    }
}
