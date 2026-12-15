using System;
using System.Collections.Generic;
using System.Linq;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        public const int ConfessionMinFamiliarity = 71;
        public const int ConfessionCooldownDays = 7;
        private const string LuZhi = "life_creator";
        private const string HoldHandsChoice = "partner:hold-hands";
        private const string PersonalTalkChoice = "partner:talk";
        private const string FerrisDateMemory = "partner-scene:community-ferris:";
        private const string LinDinnerDateMemory = "partner-scene:lin-dinner:";
        public const string LinDinnerDatePerson = "lin";

        // Each entry is an adult, single character who is open to a relationship.
        private static readonly IReadOnlyDictionary<string, string> PartnerTalk = new Dictionary<string, string>
        {
            // 旧塔
            ["life_ming"] = "听，刚才那响声是开关，不是坏了。修完了。你还站着干吗？那把带靠背的椅子我擦过了。",
            ["life_singer"] = "嘘，别说话。外面那个人刚把我的副歌哼错了。……我有点想学他那个唱法。",
            ["keeper_agent"] = "合同都签完了。走，给你看条小路。地图上没画，走丢了算我的。",
            ["keeper_phone"] = "给我看眼你的袖口。嗯，线头还在。你别揪，过来我给你剪。",
            ["resident_dengyue"] = "你先站着别动。刚好挡住招牌上那个歪字。行了，我画完了，过来看。",
            ["life_coach"] = "水喝了吗？我问的是你那瓶。我的在包里。坐，我掰块吐司给你。",
            ["racer_0"] = "车钥匙给你拿一会儿。我怕自己又说去跑一圈。说好今天你挑地方。",
            ["res_student"] = "我借到一根双人线。包里还有两根。……对，我怕有一根是坏的。",
            // 桥东
            ["momo"] = "有人问我今天怎么没发教程。我说临时有个大项目。对，就是和你去吃面。",
            ["ake"] = "我刚关播，嗓门还收不住。你坐近点，我就不用隔着半间屋子讲话了。",
            ["qiao"] = "我本来想了三个开场白。算了，先问最简单的，今天过得怎么样？",
            ["resident_baiming"] = "我把那栋纸楼塞回了饼干盒。你帮我拿一下，我一晃它就要地震。",
            ["life_curator"] = "刚才从侧门出来的。头一回没顺手把路上站歪的展牌扶正。走吧，谁问也说没看见。",
            ["life_ning"] = "下课铃还没响我就把包收好了。老师看了我一眼。管他呢，你是不是还没吃？",
            ["resident_zengyu"] = "这杯我手重了。你先闻闻，嫌酸就给我。我正好想喝两口。",
            // 林荫里
            [LuZhi] = "发条兔又偏左了，我给它垫了片纸。要是还偏就随它。我今天手挺酸，能挨着你坐会儿吗？",
            ["life_designer"] = "别卷袖子，我刚把这边放宽了半寸。你试着够一下头顶。嗯，这回像件能穿的衣服了。",
            ["resident_ningxi"] = "刚才光特别好。我没拿相机。你愿意的话，我们再从那边走一遍。",
            ["resident_zhaoyu"] = "你听，豆浆摊收四个杯子，每个落下的声儿都不一样。……第四个我没录上，你听见了吗？",
            ["res_coder"] = "群里又响了两下。今晚轮不到我值班。手机放这儿，走，我去拿鱼线。",
            ["lin"] = "我在门口喊你半天。想起来了，你小时候装没听见，也是先偷偷看一眼。",
            // 云庭
            ["life_golfer"] = "芦苇那边叫了两声。你要听就站我这儿。我给你挪地方。",
            ["resident_jiyun"] = "外套挂这边。饭菜我看过了，都还是热的。坐我旁边吧，今天这桌是我自己订的。",
            ["racer_3"] = "今天有人问我老车舍不舍得卖。我跟他讲了十分钟保养。见你就好，我不用把话说成报价。",
            ["resident_luoya"] = "我回来路上一直哼错词。你等等，先别提醒我。我妈以前明明也这么唱。",
        };

        // Existing save relationships retain their dialogue without opening a new confession route.
        private static readonly IReadOnlyDictionary<string, string> LegacyPartnerTalk = new Dictionary<string, string>
        {
            ["resident_sujun"] = "我下班揉了点面。下次你来，我做一碗刚出锅的给你。",
            ["resident_leiming"] = "我练了一小段口琴。只练熟了开头，你愿意听的话，我吹给你听。",
            ["resident_jiangning"] = "我在地图上圈了一条安静的路。不是给客人的路线，是想和你一起走的。",
            ["resident_siyu"] = "今天下班路上看见一只没认出来的鸟。下次想和你一起去碰碰运气。",
            ["resident_taoran"] = "跑团已经散了。跟你走一段，我可以故意慢一点。",
            ["racer_2"] = "赛道这边都整备好了。终于可以不看秒表，和你待一会儿。",
            ["resident_xiaqing"] = "今天的位置总算都排妥了。晚上还留了一小会儿，想和你拼几块。",
        };

        public static bool IsRomanceCandidate(string personId) =>
            personId != null && PartnerTalk.ContainsKey(personId) && CityLifeCatalog.Person(personId)?.Age >= 18;

        private static bool CanRestoreRomancePartner(string personId) => IsRomanceCandidate(personId)
            || personId != null && LegacyPartnerTalk.ContainsKey(personId) && CityLifeCatalog.Person(personId)?.Age >= 18;

        public bool IsPlayerPartner(string personId) => personId != null && RomanceId == personId;

        public string PersonRelationshipText(string personId)
        {
            if (IsPlayerPartner(personId)) return "你的伴侣";
            if (!HasGreeted(personId)) return null;
            if (IsRomanceCandidate(personId)) return "单身";
            switch (personId)
            {
                case "res_tea": return "恋爱中";
                case "res_mom": return "已婚";
                case "res_grandpa": return "丧偶";
                default: return null;
            }
        }

        public static double ConfessionChance(int familiarity)
        {
            if (familiarity < ConfessionMinFamiliarity) return 0;
            if (familiarity <= 80) return .30 + (familiarity - 71) * .20 / 9;
            if (familiarity <= 90) return .50 + (familiarity - 80) * .25 / 10;
            return .75 + (Math.Min(100, familiarity) - 90) * .20 / 10;
        }

        public string ConfessionBlocker(string personId)
        {
            if (!IsRomanceCandidate(personId) || CityPersonState(personId) == null) return "对方目前无法发展恋爱关系";
            if (IsGameOver) return "现在无法表白";
            if (IsPlayerPartner(personId)) return "你们已经是伴侣";
            if (RomanceId != null) return "你已有伴侣";
            if (HasRelationshipStory(personId)) return GetRelationshipStoryStep(personId) == RelationshipStoryStep.Decide
                ? null : "需要先一起赴约，再当面聊聊彼此。";
            if (Relation(personId) < ConfessionMinFamiliarity) return "熟悉度高于 70 后可以表白";
            if (!CitySamePlace(personId)) return "需要当面表白";
            int days = CityPersonState(personId).ConfessionRetryDay - Clock.Today.TotalDays;
            return days > 0 ? "还要等 " + days + " 天" : null;
        }

        public string ConfessToPerson(string personId)
        {
            string blocker = ConfessionBlocker(personId);
            if (blocker != null) return blocker;
            if (HasRelationshipStory(personId)) return ResolveRelationshipStory(personId, romantic: true);
            if (!Random.Chance(ConfessionChance(Relation(personId))))
            {
                CityPersonState(personId).ConfessionRetryDay = Clock.Today.TotalDays + ConfessionCooldownDays;
                RememberSocial(personId, "表达了心意，对方希望先保持现在的相处方式。");
                return NotReadyToDate(personId);
            }
            ConfirmPartner(personId);
            return AcceptedConfessionLine(personId);
        }

        private static string NotReadyToDate(string personId) => personId switch
        {
            "keeper_agent" => "我得想一想。平时答应快了，回去才发现漏了一条。你别站在这儿等我答，等我想好了去找你。",
            "keeper_phone" => "我的天，你真讲啊。……让我缓一下。明天见到我还打招呼，好不好？",
            "life_coach" => "我挺高兴你肯说。现在要我答应，我心里没底。这事先停一下。球照打，你来我给你占半场。",
            "racer_0" => "等会儿，别催。我刚才笑是紧张。这事我现在答不上来，你让我回去想想。",
            "ake" => "我本来有个好笑的回法，想了一下不合适。你讲真的，我也得认真想。现在我还答不了。",
            "qiao" => "我听懂了。给我几天，我现在要是硬答，八成会把自己绕进去。",
            "resident_baiming" => "你等等，纸楼先搁这儿。……我高兴你告诉我，可还没想好怎么答。咱们先照常相处，明天还来帮我搭楼，好吗？",
            "resident_ningxi" => "我想先不开口。让我把这件事想清楚，好吗？等我想说了，我来找你。",
            "res_coder" => "我脑子里已经排了四种答法，一个都说不出口。现在我还没想好。我们先照旧见面，行吗？",
            "life_golfer" => "我听见了。抱歉，我现在还答应不了。你要是愿意，下回还可以一起来听鸟。",
            "racer_3" => "这事我不能先答应再回头改口。我得空出点时间仔细想想。到时候我当面跟你说。",
            "resident_luoya" => "一下子给我唱岔了。让我缓两天，好不好？我现在还不敢答应。",
            _ => "我得再想几天。今天先不答应你，等我想好了再聊。"
        };

        private static string AcceptedConfessionLine(string personId) => personId switch
        {
            "keeper_agent" => "我也喜欢你。哪天见？……你看，又问成约客户了。我是想说，我愿意跟你交往。",
            "keeper_phone" => "终于说了！……别笑，我在脑子里也说了好几回。来，手机放下。我们交往吧。",
            "life_coach" => "好，我愿意。你等我把这瓶水放下，我手上的水全洒了。",
            "racer_0" => "我答应。你别以为我刚才在笑你，我差一点就抢你前面说了。",
            "ake" => "好啊。明天直播我可能会傻乐一整场。原因先不告诉他们。",
            "qiao" => "我想过这事，连你会问什么都猜了三遍。没猜对你的开头。答案倒没变，我愿意。",
            "resident_baiming" => "等一下，我把纸楼放稳。好，现在可以笑了。我也想和你交往。",
            "resident_ningxi" => "好。我也喜欢你。相机就放着，你看我就行。",
            "res_coder" => "我练了好几遍，说出来还是卡。你再听一遍啊，我愿意跟你交往。",
            "life_golfer" => "我愿意。你别走太快，我还想听你把刚才那句再说一遍。",
            "racer_3" => "我愿意和你交往。刚才我都快把手里这把钥匙捏热了。你摸摸。",
            "resident_luoya" => "好，交往。哎，让我先笑完，等会儿我再好好答一遍。",
            _ => "我也喜欢和你在一起。那我们就试着认真交往吧。"
        };

        private void ConfirmPartner(string personId)
        {
            bool returning = _socialMemories.Any(m => m.PersonId == personId
                && (m.Text == "你们确认了恋爱关系。" || m.Text == "你们结束了恋爱关系，之后可以继续正常相处。"));
            if (IsRomanceCandidate(personId) && !returning)
                QueueDateScene(DateScene.Confession, personId, RelationshipStoryCatalog.For(personId)?.PartnerReply ?? AcceptedConfessionLine(personId));
            RomanceId = personId;
            var person = CityPersonState(personId);
            if (person != null) person.ConfessionRetryDay = 0;
            if (personId == LuZhi && CityStory("romance") is CityStoryProgress story && story.Stage >= 3)
                story.Branch = "romance";
            RememberSocial(personId, "你们确认了恋爱关系。");
            AudioCue?.Invoke(SessionAudioCue.Heart);
        }

        public string PartnerConversation(string personId)
        {
            if (!IsPlayerPartner(personId)) return null;
            return PartnerTalk.TryGetValue(personId, out var line) || LegacyPartnerTalk.TryGetValue(personId, out line)
                ? line : null;
        }

        public string ActivityPartnerId(CityActivity activity)
        {
            if (activity?.State != CityActivityPhase.Running || activity.Participants.Length != 1) return null;
            var participant = activity.Participants[0];
            return participant.Phase == CityParticipantPhase.Participating && IsPlayerPartner(participant.PersonId)
                ? participant.PersonId : null;
        }

        public string PartnerActivityLine(CityActivity activity)
        {
            string id = ActivityPartnerId(activity);
            if (id == null) return null;
            string kind = activity.DefinitionId ?? "";
            string line;
            if (PartnerMomentLine(id, kind) is string authored)
                line = authored;
            else if (kind.StartsWith("fishing", StringComparison.Ordinal) || kind.StartsWith("hike", StringComparison.Ordinal))
                line = "我们走慢一点吧。今天难得能在一起待这么久。";
            else if (kind.StartsWith("dinner", StringComparison.Ordinal) || kind.StartsWith("snack", StringComparison.Ordinal))
                line = "吃完也不急着走吧？今天我想和你多坐一会儿。";
            else if (kind.StartsWith("ktv", StringComparison.Ordinal))
                line = "下一首一起唱吧。唱错了也没关系，我跟着你。";
            else if (kind == CityLifeCatalog.FootballPenaltyId || kind.StartsWith("golf", StringComparison.Ordinal))
                line = "歇一会儿吧，我把水放在你手边了。";
            else
                line = "今天想和你慢慢逛。看到喜欢的东西，就叫我一起看。";
            return (CityPerson(id)?.Name ?? "伴侣") + "：" + line;
        }

        public bool CanTalkToActivityPartner(CityActivity activity) =>
            MomentPerson(activity) is string personId && IsPlayerPartner(personId);

        private static string WheelMemory(string venue) => venue == CityLifeCatalog.GardenAmusementVenue ? "partner-scene:garden-ferris:" : FerrisDateMemory;
        public string FerrisDatePartner(CityActivity activity) =>
            (activity?.VenueId is CityLifeCatalog.CommunityFerrisVenue or CityLifeCatalog.GardenAmusementVenue) && RideAt(activity) == AmusementRide.FerrisWheel
                && CanTalkToActivityPartner(activity) ? ActivityPartnerId(activity) : null;

        public bool HasFerrisDateMemory(string personId, string venue) => personId != null && Flags.Contains(WheelMemory(venue) + personId);
        public bool FerrisDateHeldHands(string personId, string venue) => Flags.Contains(WheelMemory(venue) + personId + ":hands");

        public void RememberFerrisDate(CityActivity activity)
        {
            if (FerrisDatePartner(activity) is string personId && Flags.Add(WheelMemory(activity.VenueId) + personId)
                && HasActivityPartnerInteraction(activity, true)) Flags.Add(WheelMemory(activity.VenueId) + personId + ":hands");
        }

        public string CommunityFerrisDatePartner(CityActivity activity) =>
            activity?.VenueId == CityLifeCatalog.CommunityFerrisVenue ? FerrisDatePartner(activity) : null;
        public bool HasCommunityFerrisDateMemory(string personId) => HasFerrisDateMemory(personId, CityLifeCatalog.CommunityFerrisVenue);
        public bool CommunityFerrisDateHeldHands(string personId) => FerrisDateHeldHands(personId, CityLifeCatalog.CommunityFerrisVenue);
        public void RememberCommunityFerrisDate(CityActivity activity)
        {
            if (activity?.VenueId == CityLifeCatalog.CommunityFerrisVenue) RememberFerrisDate(activity);
        }

        public bool IsLinDinnerDate(CityActivity activity) =>
            activity?.VenueId == "life_restaurant" && CityActivityService(activity)?.Id == "dinner"
                && CanTalkToActivityPartner(activity) && ActivityPartnerId(activity) == LinDinnerDatePerson;

        public int? LinDinnerDateMemoryDish(string personId)
        {
            if (personId != LinDinnerDatePerson) return null;
            if (Flags.Contains(LinDinnerDateMemory + "0")) return 0;
            if (Flags.Contains(LinDinnerDateMemory + "1")) return 1;
            return null;
        }

        public void RememberLinDinnerDate(CityActivity activity)
        {
            if (IsLinDinnerDate(activity) && !LinDinnerDateMemoryDish(LinDinnerDatePerson).HasValue)
                Flags.Add(LinDinnerDateMemory + (activity.ServiceChoice == 0 ? "0" : "1"));
        }

        public bool HasActivityPartnerInteraction(CityActivity activity, bool holdHands) =>
            activity?.Choices.Contains(holdHands ? HoldHandsChoice : PersonalTalkChoice) == true;

        public string InteractWithActivityPartner(string activityId, bool holdHands)
        {
            var activity = RunningCityActivity;
            if (activity?.Id != activityId || !CanTalkToActivityPartner(activity)) return null;
            string id = ActivityPartnerId(activity);
            string key = holdHands ? HoldHandsChoice : PersonalTalkChoice;
            if (activity.Choices.Contains(key))
                return holdHands ? PartnerMomentReply(id, true) ?? "好。就这样牵一会儿吧。" : PartnerConversation(id);
            string line = PartnerMomentReply(id, holdHands)
                ?? (holdHands ? "好。就这样牵一会儿吧。" : PartnerConversation(id));
            activity.Choices = activity.Choices.Concat(new[] { key }).ToArray();
            RememberSocial(id, (holdHands ? "牵手 · " : "聊心事 · ") + line);
            return line;
        }
    }
}
