using System;
using System.Collections.Generic;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        // 两座公园共享同一段经历。邀约页、实际操作、长椅对话和结算都读同一份安排。
        public readonly struct WalkMoment
        {
            public readonly WalkGame Game;
            public readonly ParkPlay Play;
            public readonly bool Encore;
            public string Title => Game == WalkGame.Personal ? Memory : WalkName(Game);
            public readonly OutingRule Rule;
            public readonly string Prompt, Story, Question, Answer, Memory;
            internal WalkMoment(WalkGame game, string prompt = null, string story = null, string question = null, string answer = null, string memory = null, OutingRule rule = OutingRule.Classic, ParkPlay play = ParkPlay.None, bool encore = false)
            {
                Game = game;
                Play = play;
                Encore = encore;
                Rule = rule;
                Prompt = prompt;
                Story = story;
                Question = question;
                Answer = answer;
                Memory = memory;
            }
        }

        private static readonly Dictionary<string, WalkMoment[]> ParkStories = new()
        {
            ["res_coder"] = new WalkMoment[]
            {
                new(WalkGame.Plane, "我来抛，你控制高度！", "我拿旧工单折过一整抽屉的飞机。飞得最稳的那架，偏偏写着客户的电话。", "后来找回来了？", "卡在隔壁的雨棚上。第二天去借梯子，人家已经给我折好一架新的了。"),
                new(WalkGame.Skim, "看这块小石头，像不像回车键？", "以前我下班前总要敲三下回车，机房里还有人跟着敲。", "在对暗号？", "头一下问吃不吃夜宵，后两下说加个蛋。"),
                new(WalkGame.Bird, "拍下那只鸟，我想换个头像。", "原来的头像是把螺丝刀。每次上线都有人问我会不会装机。", "换了管用吗？", "刚才有人问我这鸟叫什么。这题我愿意答。"),
                new(WalkGame.Pass, "包里没带工具，只带了球。接住！", "今天手机响了三次，我居然一回都没去摸。", "万一有人催呢？", "我把自动回复改成了“在踢球，晚点回”。要再来几脚吗？", "陈志衡把自动回复换成了“在踢球，晚点回”"),
            },
            ["lin"] = new WalkMoment[]
            {
                new(WalkGame.Pass, "老规矩，咱们来回倒几脚。", "那会儿街机厅门口有块空地。我带了球去，输掉的人就出来陪我传两脚。", "那你什么时候进去玩？", "快关门才进去。你总把最后一枚币留给我，忘啦？"),
                new(WalkGame.Plane, "街机厅的旧票，折架飞机试试？", "背面有一行很小的字，写着双人模式怎么调。", "你还记得？", "你按住开始，我连按两下跳。小时候一急就反过来。"),
                new(WalkGame.Skim, "水花当连击，看准再出手！", "最后一次跳起来那声，特别像捡到金币的音效。", "再投一枚？", "我摸了半天口袋，还真有个没用完的游戏币。"),
                new(WalkGame.Bird, "栏杆上那位，像素画里见过吧？", "我想把它画到街机旁边那块小黑板上，底下写咱俩的分数。", "谁排第一？", "这回写双人纪录。省得你趁我不在偷偷改。", "林远航要把我们的双人纪录画上小黑板"),
            },
            ["life_ming"] = new WalkMoment[]
            {
                new(WalkGame.Plane, "机翼我调好了，你来穿环。", "这架飞机的翅膀一高一低，你发现没？以前在铺子里试风扇，我就往风口扔一架。", "飞歪了怎么办？", "先把纸翻过来再飞一次。师傅说，别急着拆人家的机器，兴许是你自己折歪了。"),
                new(WalkGame.Bird, "这只鸟滑翔的时候，翅膀怎么收？", "看它落下前，尾巴忽然张开了。我那架飞机老是栽头。", "给它加个尾翼？", "行。我有张旧保修单，折坏了也没人心疼。"),
                new(WalkGame.Skim, "挑块扁的，试试贴着水面飞。", "石头挨着水就往上跳。飞机要这么弹，得把尾巴往上翘一点。", "现在就改？", "先帮我压住这头。折高了，又得钻进树丛里找。"),
                new(WalkGame.Plane, "尾翼折好了，试试飞过移动的环！", "这回的尾翼比上回稳。你看，机身上还有一栏空着。", "填什么？", "试飞员签名。以后这架回来检修，认字就行。", "许明在新飞机上给我留了试飞员签名栏"),
            },
            ["life_singer"] = new WalkMoment[]
            {
                new(WalkGame.Bird, "听见那两声没有？快拍！", "你拍到它张嘴那一下了！我在歌房门口听过这声，一直以为是谁的手机响了。", "怎么认出来的？", "它每次都叫两声，停好一会儿才补第三声。我老忍不住替它接。"),
                new(WalkGame.Skim, "帮我打个水漂，我想听水花的节拍。", "第一声重，后面两声轻。跟我拿鼓棒敲出来的真不一样。", "录到了吗？", "录到了，结尾还有我自己一声傻笑。先留着。"),
                new(WalkGame.Butterfly, "看那对翅膀，一开一合像在指挥。", "我把水花声带回歌房，唱到最后一句，怎么都换不过气。", "跟着它停一下？", "嗯。它合上翅膀那一下，我也不唱。刚好够换一口气。"),
                new(WalkGame.Plane, "我把歌词折进去了，送它飞一段！", "开头是鸟叫，中间是水花，最后只剩风声。名字还没想好。", "叫《走慢一点》？", "好，我写上了。走慢一点……那今天回去，咱俩也走慢一点？", "和温音给新歌取名《走慢一点》"),
            },
            ["keeper_agent"] = new WalkMoment[]
            {
                new(WalkGame.Bird, "拍一下它落在哪扇窗前。", "有位老先生看房，进门就问窗台能不能放个小水碟。", "给鸟喝水？", "他怕搬走了，窗外的老邻居找不着他。"),
                new(WalkGame.Plane, "这张旧户型图，正好折飞机。", "我折到阳台那儿才发现，图上没画外面的树。", "树很重要？", "下午有树荫，朝西的房间就能放把椅子坐人了。"),
                new(WalkGame.Butterfly, "那边窗台旁有只蝴蝶，拍得到吗？", "看房的人只停留十分钟，有些好处十分钟根本看不到。", "比如这只？", "对。我准备带他们傍晚再来，看看这排窗底下的花。"),
                new(WalkGame.Skim, "试试这儿的回声，往水面打一下。", "那位老先生定下来了。签字前，他让我在窗边坐了五分钟。", "听什么？", "什么也没听。光看见两只鸟在水碟里轮流洗澡。", "陈启明讲起那扇窗外洗澡的两只鸟"),
            },
            ["keeper_phone"] = new WalkMoment[]
            {
                new(WalkGame.Plane, "换下来的屏幕保护纸，能飞吗？", "店里有个小朋友总来要这些垫纸，今天给我送回来一架。", "写东西了？", "机翼下面写着售后电话，是他家座机。"),
                new(WalkGame.Butterfly, "试试近景，别把翅膀拍糊了。", "以前换完屏我只会开张纯白的图，客人看两眼就收起来。", "现在呢？", "给他们看这只蝴蝶，大家会自己放大了找小斑点。"),
                new(WalkGame.Skim, "手机收好，这回只听落水声。", "我小时候把爸爸的手机掉进过水里。捞上来还在唱生日歌。", "后来修好了吗？", "没有。爸爸倒是把那句跑调的歌学会了。"),
                new(WalkGame.Bird, "帮我给那位小飞行员拍个老师。", "小朋友又来了，这回想学鸟收翅膀。", "怎么教？", "把照片放大给他看。他拿走两张垫纸，说下次也给你带一架。", "唐晓芸要拿我们拍的鸟教小朋友折飞机"),
            },
            ["resident_dengyue"] = new WalkMoment[]
            {
                new(WalkGame.Butterfly, "等它张开翅膀，我想记这个黄。", "写招牌剩的黄漆有点闷。翅膀边上那道黑一衬，颜色就亮了。", "描一道边？", "我想试试只描半边，留点透气的地方。"),
                new(WalkGame.Skim, "水花散开像个字，帮我再打一回。", "小时候学写水字，师傅说最后一捺得甩得出去。", "像刚才那样？", "对。他要看见这一下，准把我那张字帖扔了。"),
                new(WalkGame.Plane, "废稿折的，看看背面那笔歪不歪。", "纸一弯，那道歪笔倒像只燕子了。", "留着它？", "我已经想好画在哪儿了。就藏在店名最后一笔里。"),
                new(WalkGame.Bird, "给我拍个侧影，燕尾还差一笔。", "新招牌挂好了，老板娘问我为什么只画一只。", "还少一只？", "我让她等开灯。隔壁玻璃上还有一只，正好成双。", "邓悦的招牌一亮，玻璃上的倒影正好配成一对"),
            },
            ["life_coach"] = new WalkMoment[]
            {
                new(WalkGame.Pass, "盯住落点，我左右换着传！", "刚才有一脚我故意传偏了。你倒好，脚底下早就挪过去了。", "你肩膀先转了。", "哎，被你看出来了。下回我换只脚。"),
                new(WalkGame.Skim, "这回不用脚，看准时机再扔。", "教孩子们传球，我总喊快一点。刚才等你出手，我差点又喊出来。", "怎么忍住的？", "咬了下舌头。你看，多等一下反倒落得准。"),
                new(WalkGame.Plane, "训练表折的飞机，替我送过去。", "背面是孩子们自己写的训练计划。第一条，教练少说两句。", "你批了吗？", "批了。今天我只管捡球，他们自己喊换人。"),
                new(WalkGame.Pass, "这回换边，接住这几脚！", "我站在边上没说话，有个平时最安静的孩子开始喊我名字了。", "他喊什么？", "教练，别挡着边线！我赶紧就挪了。", "郑禾说最安静的小球员终于敢喊教练让路了"),
            },
            ["racer_0"] = new WalkMoment[]
            {
                new(WalkGame.Pass, "过弯前得收一点，接我这脚！", "刚才你脚底下那一下，比我第一次踩刹车稳多了。", "你当时呢？", "把练车场的锥桶顶出去老远，还下车去给它道歉。"),
                new(WalkGame.Bird, "拍它绕树那一下，走的是哪条线？", "我以为它要贴着树干转，结果它提前就往外绕了。", "外线更快？", "也可能是树杈上有只猫。刚才我看见尾巴了。"),
                new(WalkGame.Plane, "纸赛车，加了翅膀，试跑一下？", "小时候买不起遥控车，我在纸上画轮胎，趴地上吹。", "能跑多远？", "从饭桌底下到门口。那段路在我心里有八个弯。"),
                new(WalkGame.Skim, "这趟不计时，看能跳几下。", "我今天连表都没戴，居然还是第一个到。", "等很久了？", "挑石头挑得正起劲呢。最扁的一块给你留着。", "许星澜早早到了，把最扁的石头留给我"),
            },
            ["res_student"] = new WalkMoment[]
            {
                new(WalkGame.Plane, "这关穿过两个环，试试？", "以前玩到最后一关，我舍不得按继续。按完暑假就结束了。", "现在呢？", "现在我会留个存档。打完也能从这儿再来。"),
                new(WalkGame.Pass, "双人模式开了，帮我接球！", "我跟同桌合用一只手柄，他管方向，我管跳。", "配合好吗？", "吵了一个暑假，最后谁也没去买第二只。"),
                new(WalkGame.Butterfly, "那个橙色的小家伙，像隐藏道具。", "以前我觉得地图尽头藏着宝箱，每个角落都拿头撞。", "找到过吗？", "有一面墙能穿过去。背后写着“早点睡”。"),
                new(WalkGame.Skim, "最后一关，瞄准水面那圈金光。", "游戏通关后总让我输三个字母。我想把咱俩的名字都写上。", "位置不够吧？", "一人一个首字母，中间放个加号。", "和陆宇想好了双人署名，中间放个加号"),
            },
            ["momo"] = new WalkMoment[]
            {
                new(WalkGame.Bird, "就是它！别让它落镜头上。", "它刚才落在栏杆上，正好朝你看了一眼。我等这一下等了两个上午。", "之前没拍到？", "头一天没摘镜头盖。第二天倒是摘了，结果对着空栏杆拍了半天。"),
                new(WalkGame.Butterfly, "这次先等它停一下，别追太急。", "平时拍教程，我连拧螺丝都要剪掉一半。拍它倒肯等了。", "观众等得了吗？", "我想试试。开头就留它收着翅膀的那几秒。"),
                new(WalkGame.Skim, "帮我打个水漂，镜头跟着水花走。", "刚才我光顾看水花，忘了按录制。", "还要重来吗？", "不了。这回你也看见了，有人能给我作证。"),
                new(WalkGame.Plane, "片尾缺个转场，让飞机飞过去！", "剪完了。最后那架飞机飞出画面，我没接片尾字幕。", "留的什么？", "我们两个在草丛里找飞机的声音。", "莫文宁把我们找纸飞机的声音留在了片尾"),
            },
            ["ake"] = new WalkMoment[]
            {
                new(WalkGame.Butterfly, "那只蝴蝶像我没夹到的橙色玩偶。", "直播时我对着娃娃机说，最后一次，谁再投币谁是小狗。", "后来呢？", "汪。"),
                new(WalkGame.Pass, "你接稳了，今天没有观众帮我数。", "平时一失手，满屏都说没事。我得先笑一下才能继续。", "今天呢？", "今天我想赖一回皮。刚才那脚算热身。"),
                new(WalkGame.Skim, "水花跳一下，我就报一个数！", "刚才数到第三下，我差点顺嘴说谢谢大家送的礼物。", "职业习惯？", "嗯。其实只想跟你说，刚才真漂亮。"),
                new(WalkGame.Plane, "这张纸上是我写的开场白，放飞吧。", "我想把直播时间往后挪半个小时。", "拿来练习？", "拿来散步。你要有空，就在这张长椅碰头。", "柯承安想把开播前的半小时留给一起散步"),
            },
            ["qiao"] = new WalkMoment[]
            {
                new(WalkGame.Plane, "我给两边机翼称过重，试飞看看？", "称完发现左边那颗订书钉多了零点几克。", "取掉了吗？", "没。我在右边签了个特别大的名。"),
                new(WalkGame.Skim, "这块石头不圆，试试反而好不好用。", "评测表上有一项叫握持感。刚才你换了三回手势，我都看见了。", "能打几分？", "我把那栏划了，想改成一句话，适合什么样的手。"),
                new(WalkGame.Bird, "那只鸟换爪子了，快拍。", "它单脚站着比我两只脚还稳。拍键盘那天我架了三个支架。", "还晃吗？", "不晃了，画面正中间杵着一条支架腿。"),
                new(WalkGame.Pass, "这一脚你来验收，接得舒服吗？", "有个读者看完试用笔记，问我最后自己留了哪个。", "你留了哪个？", "那个按键磨得看不清字的。手一放上去就知道位置。", "乔雨桐留下了那个按键磨花的老伙计"),
            },
            ["resident_baiming"] = new WalkMoment[]
            {
                new(WalkGame.Plane, "图纸的边角料，试试能飞多远？", "我做的小镇里一直没机场。飞机落在哪儿，我就在哪儿画个圈。", "够地方吗？", "挪走一座停车场，刚好够小飞机掉头。"),
                new(WalkGame.Butterfly, "把它拍大点，给纸镇找个怪兽。", "想让它停在最高那栋楼上，翅膀展开就能遮住半条街。", "居民不怕吗？", "底下都是卖冰棍的，巴不得有点阴凉。"),
                new(WalkGame.Skim, "模型里缺座桥，看看桥墩放哪儿。", "每圈水纹交叉的地方，都能放一盏桥灯。", "纸上怎么亮？", "从底下扎个小孔。夜里拿台灯一照，整条桥就亮了。"),
                new(WalkGame.Pass, "一脚传过来，替小镇试试新球场。", "有个小朋友看完模型，说还少了两个人。", "少了谁？", "在公园里量这量那的咱俩。我给你留了张长椅。", "白明在公园模型里给我们留了张长椅"),
            },
            ["life_curator"] = new WalkMoment[]
            {
                new(WalkGame.Bird, "帮我拍它停在栏杆上的样子。", "上次办展，大家在窗前挤成一团。窗外刚好有只鸟在啄果子。", "展品怎么办？", "我把窗边那块介绍牌挪开了。挡着孩子了。"),
                new(WalkGame.Skim, "水面上这件作品，只展出三秒。", "人过来时只剩两圈波纹了。他们反倒开始猜刚才是什么。", "猜得出吗？", "有人说是鱼。还有人说，湖里有人在下面敲门。"),
                new(WalkGame.Plane, "把展览传单折起来，沿路试飞吧。", "有位观众提了个意见，说参观路线拐弯太多。", "现在怎么走？", "顺着纸飞机走，落在哪儿就在哪儿歇一会儿。"),
                new(WalkGame.Butterfly, "今天的小客人来了，拍它张开翅膀。", "我把窗户也编上了号，写了一张很短的展签。", "写了什么？", "每天展品不同，雨天偶尔缺席。", "任帆给窗外的风景写了展签，雨天偶尔缺席"),
            },
            ["life_ning"] = new WalkMoment[]
            {
                new(WalkGame.Bird, "拍一下，我想数它尾巴上几道花纹。", "夜校上课坐最后一排，我总把窗边的小鸟画在账本角上。", "老师看见了？", "他在旁边画了个笼子，说别让它叼走小数点。"),
                new(WalkGame.Plane, "用算错的草稿纸折的，帮我试试。", "我有一本错题集，前几页都写满了，这几天倒空着。", "都算对了？", "哪有，后几页被我折完了。"),
                new(WalkGame.Skim, "这次我记水花，你只管投。", "我写了三笔，最后一笔浅得几乎看不见。", "也算一次？", "算。老师说，小得容易漏掉的那笔才要记清楚。"),
                new(WalkGame.Pass, "看准落点！这道题不用打草稿。", "今天我第一次敢上去讲题了。刚开口，比你接第一脚还紧张。", "最后讲完了吗？", "讲完了。同桌在纸上给我画了一整排星星。", "顾宁第一次上台讲完了题，收获一排星星"),
            },
            ["resident_zengyu"] = new WalkMoment[]
            {
                new(WalkGame.Butterfly, "这对翅膀的颜色，像不像橘子汽水？", "我爸调汽水，从来不看量杯。说看颜色就知道甜不甜。", "你信吗？", "不信。我把两杯的标签换了，他喝完也没发现。"),
                new(WalkGame.Skim, "帮我看看，气泡要散多快才好看。", "第一圈还没散，第二圈就撞上来了。跟冰块落进杯子里一样。", "你喜欢哪一圈？", "最小的那圈。等它没了，才刚好能喝第一口。"),
                new(WalkGame.Bird, "那只鸟肚皮上的白，拍下来看看。", "我想给橘子汽水加层奶盖，薄一点，像它胸口那道白边。", "你爸肯吗？", "他说别糟蹋了。结果今天早上先把奶打好了。"),
                new(WalkGame.Plane, "新杯套打样多了一张，折给你飞。", "杯套上没有配方，只印了一小串泡泡。", "谁画的？", "我爸。他画的泡泡全是方的，我一个都没改。", "曾玉留下了爸爸画在杯套上的方泡泡"),
            },
            ["life_creator"] = new WalkMoment[]
            {
                new(WalkGame.Plane, "发条兔的耳朵装在机翼上，能飞吗？", "今天它终于不往左拐了，直接一头撞上我的鞋。", "你修了什么？", "给右耳塞了张小纸片。现在得把这张飞机图纸收好。"),
                new(WalkGame.Pass, "球往哪边滚，兔子就追哪边。", "本来想装个会发光的眼睛，试完觉得有点吓人。", "换成什么？", "两颗黑纽扣。一跑起来还会眨眼。"),
                new(WalkGame.Butterfly, "这对翅膀怎么折起来的？帮我拍下。", "我想让兔子跑累了，自己把耳朵放下来。", "它也会累？", "电池只够跑十分钟，正好装作在午睡。"),
                new(WalkGame.Skim, "水面上一跳一跳，像它跑起来没？", "新做的兔子会跳了。第一回落地，肚子里的零钱撒了一地。", "它还是存钱罐？", "是啊。以后想买冰棍，得先追上它。", "陆栀的兔子存钱罐一跳，零钱撒了一地"),
            },
            ["life_designer"] = new WalkMoment[]
            {
                new(WalkGame.Butterfly, "拍它翅膀的边，我想看看那圈褶。", "有位客人说想要一件转身才看得到花纹的裙子。", "藏在褶子里？", "对，平时就是素色，一走起来花就开了。"),
                new(WalkGame.Plane, "裁纸样剩下的，风一吹就会翻面。", "我在两面用了不同颜色的线。飞机一歪，你就看见里衬了。", "哪面更好看？", "我也选不出来，干脆让那件外套能两面穿。"),
                new(WalkGame.Skim, "水纹散开那一下，像不像裙摆？", "我在店里转了一整晚，才发现裙摆会抽在小腿上。", "改短一点？", "拆掉一排珠子就好了。现在走路也不响了。"),
                new(WalkGame.Bird, "拍它收翅膀，我还差最后一个扣子。", "那位客人来取衣服，在镜子前面走了四五趟。", "喜欢吗？", "她说回家得绕远一点，这样能多走几步。", "温岚的客人想穿着新衣服绕远路回家"),
            },
            ["resident_ningxi"] = new WalkMoment[]
            {
                new(WalkGame.Bird, "先别拍栏杆，对准飞过来的小家伙。", "我习惯拍完合影多按一次快门。最后一张，大家的肩膀都会松下来。", "你也在里面吗？", "所以我才想找个人，偶尔替我按一下。"),
                new(WalkGame.Plane, "我想试一次跟拍，让飞机过个环。", "以前学跟拍，师傅让我去路口拍送报纸的人。", "拍到了吗？", "拍了一周，人家以为我要订报，天天送上门来。"),
                new(WalkGame.Skim, "水面反光厉害，帮我打碎那片白。", "你看，刚才水纹里那盏灯变成了一串亮点。", "能洗出来吗？", "我想洗两张。一张放正，一张倒过来看，像天上的星星。"),
                new(WalkGame.Butterfly, "这张换你拍，我就站旁边看。", "今天没带相机，肩膀轻得有点不习惯。", "手痒了？", "有一点。不过你按下去的时候，我也跟着笑了。", "宁汐没带相机，我按快门时她也笑了"),
            },
            ["resident_zhaoyu"] = new WalkMoment[]
            {
                new(WalkGame.Bird, "找到了！刚才抢拍子的就是它。", "我录街口那扇卷帘门，每回放到一半，都有一声鸟叫。", "剪掉了吗？", "剪了才发现少了点什么。又挨个把它们找回来。"),
                new(WalkGame.Skim, "录音笔开着呢，给我几声水响。", "第一声像开瓶盖，第二声像扣上了琴盒。", "第三声呢？", "是你鞋底蹭到石头了。这声放在开头正好。"),
                new(WalkGame.Pass, "你传回来，我想收一下旧球的声音。", "新球听着太脆，这只旧球滚过去，能听见地上有几条缝。", "听出几条了？", "四条。最后那条窄，我戴上耳机才听清。"),
                new(WalkGame.Plane, "片尾想要一点风，借飞机送过来。", "我把这一段发给了街坊，没说在哪儿录的。", "有人猜中吗？", "第一个就是修鞋师傅。他说球滚过他补的那块地了。", "修鞋师傅从球声里听出了赵予在哪儿录音"),
            },
            ["life_golfer"] = new WalkMoment[]
            {
                new(WalkGame.Pass, "今天球大一点，先练落点！", "刚教球那阵，我拿足球给学员画线路，怕他们看不清。", "有用吗？", "有。下课后凑了两队人，一起去踢了场球。"),
                new(WalkGame.Skim, "我看距离，你找准出手那一下。", "上课的时候总有人问，挥出去之前我在想什么。", "刚才在想什么？", "午饭要不要加个煎蛋。能这么想，手就松了。"),
                new(WalkGame.Bird, "拍它飞起来的方向，我拿它看风。", "以前我盯着旗子估风向，有回连错了五次。", "旗子坏了？", "没，挂在树枝上了。我光看旗尖，没抬头。"),
                new(WalkGame.Plane, "今天没带杆，拿纸飞机走一遍球道。", "我给新学员的第一堂课改了。先飞一架纸飞机。", "然后呢？", "然后一起捡回来。这样一圈走完，谁也不怕打偏了。", "陶川打算用试飞纸飞机给新学员上第一课"),
            },
            ["resident_jiyun"] = new WalkMoment[]
            {
                new(WalkGame.Butterfly, "桌布上绣的就是这种，给我拍一张。", "我妈以前总把破洞缝成小蝴蝶。哪儿磨坏了，哪儿就多一只。", "还有那块布吗？", "有。现在桌子换大了，只够铺在正中间。"),
                new(WalkGame.Skim, "帮我打个水漂，看看像几只小碗。", "我小时候最爱端汤，每走一步都盯着碗里那圈水纹。", "洒过吗？", "没洒。走到桌边一看，半碗已经让我喝了。"),
                new(WalkGame.Plane, "用旧菜单折的飞机，闻得到葱香吗？", "家里人多，今天吃什么总得争好久。后来我们把菜单折成飞机。", "飞到哪页吃哪页？", "落在谁脚边谁来选。小侄子偷偷在鞋上粘过胶带。"),
                new(WalkGame.Bird, "这只常来啄饭粒，拍下来给我妈看。", "她问新桌布上第一针绣什么。我刚才想好了。", "绣只鸟？", "嗯，给它绣个小碗。这回多摆一副也不占座。", "季云想在桌布上给小鸟也绣一只碗"),
            },
            ["racer_3"] = new WalkMoment[]
            {
                new(WalkGame.Pass, "轮胎刚校过，换只球看看准不准。", "我第一份活儿就是给球打气。店里那块表，指针总卡在一半。", "怎么判断够了？", "拿手捏。到现在我看完胎压，也还是会捏一下。"),
                new(WalkGame.Plane, "用旧路书折的，看看能不能走直线。", "那张纸上圈着三个路口，都是第一次跑长途熄火的地方。", "后来还走那条路吗？", "走。每次经过都慢一点，省得错过路边那家面摊。"),
                new(WalkGame.Skim, "听水花由重变轻，像不像换挡？", "我师傅听车有个习惯，闭着眼，手指头在膝盖上点。", "你也会？", "我刚才就在点。第三下比我想的早了一点。"),
                new(WalkGame.Bird, "快拍，维修册最后一页还空着呢。", "这只鸟每年都在车库门口搭窝。车漆换过三回，它还认得门。", "照片贴哪儿？", "封底。以后翻到最后，就知道这辆车总往哪儿开。", "顾若宁想把车库门口那只鸟的照片放在封底"),
            },
            ["resident_luoya"] = new WalkMoment[]
            {
                new(WalkGame.Butterfly, "蝴蝶停一下，我得学学怎么收拍。", "头回站到合唱团前面，我挥完最后一下，大家还在唱。", "没看见你？", "他们说我那一下像在招手，谁也不敢停。"),
                new(WalkGame.Pass, "我来传球，你一接住我就起拍。", "排练时我把谱子全收了，让大家看见对面的人。", "还唱得齐吗？", "第一遍光顾着笑。第二遍居然连换气都齐了。"),
                new(WalkGame.Skim, "听听这几个音，够不够一小节？", "团里有位大姐总晚半拍。别人催她，她就越唱越小声。", "现在呢？", "让她一个人先起头。我们听着她走，就刚好。"),
                new(WalkGame.Plane, "演出单印多了，拿一张来试飞吧。", "这回演出没排座位。我给你留了一块离我们最近的地方。", "在哪儿？", "我旁边。最后一首你会哼就一起哼。", "罗雅给我留了演出时离她最近的位置"),
            },
            ["res_grandpa"] = new WalkMoment[]
            {
                new(WalkGame.Pass, "我给你推个地滚球，接稳喽！", "你刚才接球那一下，跟我以前的搭档真像。我们值夜班，拿团旧报纸在走廊踢。", "没把人吵醒吧？", "球倒是没声。进了一个好球，俩人一块儿喊，把整层楼都喊醒了。"),
                new(WalkGame.Skim, "我小时候站在这儿，能打过三圈。", "那阵我和老搭档下班就往这儿跑，谁打得近谁去买早饭。", "你常输吗？", "摊主一看见我，就知道要装两份。"),
                new(WalkGame.Bird, "那个小家伙又来偷鱼饵了，拍它！", "第一次钓鱼，捏着鱼竿睡着了。睁眼一看，饵全没了。", "是它吃的？", "这回算有证据了。老搭档硬说是我自己饿了。"),
                new(WalkGame.Plane, "老同事寄的信封，帮我试试风向。", "他问我退休以后还有没有人陪我踢球。", "你怎么回的？", "有人接球，还能一块儿看鸟。让他别惦记我，赶紧练练打水漂。", "周国良要写信告诉老同事，他有球搭子了"),
            },
            ["landlady"] = new WalkMoment[]
            {
                new(WalkGame.Butterfly, "花丛里有只蝴蝶！帮我留张照片？", "你拍的这只，翅膀上有两个小点。我窗台那盆花上也来过一只。", "你怎么记得这么清？", "那天我正要剪掉枯枝。它停在剪刀尖上，我举着手，胳膊都酸了。"),
                new(WalkGame.Bird, "窗台上那只小麻雀也来了，快拍。", "我放了两个水碟，小鸟天天只用左边那只。", "右边漏水？", "右边那只照得见自己，每次都先跟自己吵一架。"),
                new(WalkGame.Skim, "你来打水漂，我找找那只小碟子。", "刚才那块石头薄得跟我家碟子一样。小时候我真拿碟子玩过。", "挨骂了吧？", "我妈笑着叫我去捞。那天我学会了游泳。"),
                new(WalkGame.Plane, "剩下的窗花纸，折给你放飞。", "我在窗户上又贴了几架小飞机，这下小鸟知道那儿有玻璃了。", "那只蝴蝶呢？", "它照旧停在窗台上，剪枝的时候还得等它。", "李秀兰贴上纸飞机提醒小鸟别撞窗"),
            },
        };

        public int WalkCount(string id) => Math.Max(0, FriendOf(id)?.ParkVisits ?? 0);

        public WalkMoment NextWalk(string id)
        {
            if (PlannedScene(id) is { Game: "hike" } scene)
                return new WalkMoment(scene.Walk, scene.Prompt, scene.Reaction, memory: scene.Label);
            if (NewPlan(id)?.Walk is WalkMoment planned) return planned;
            int visit = WalkCount(id);
            // 第二次普通出游就能玩到搭档的拿手项目。插在原有故事之间，不提前讲后面的近况。
            if (visit > 0 && id != null && MonthlyLife.TryGetValue(id, out var habits))
            {
                if (visit % 3 == 1)
                {
                    var last = FriendOf(id)?.LastWalkRule;
                    if (habits[5].Game == "hike" && visit % 6 == 1 && last != OutingRule.Personal)
                        return habits[LifePhase(id) >= 25 && visit % 12 != 1 ? 7 : 5].Walk.Value;
                    for (int i = 0; i < 5; ++i)
                        if (habits[i].Walk is WalkMoment walk && walk.Rule != last)
                            return new WalkMoment(walk.Game, walk.Prompt, walk.Story, memory: WalkName(walk.Game), rule: walk.Rule);
                }
                visit -= (visit + 1) / 3;
            }
            return WalkAt(id, visit);
        }

        private static WalkMoment WalkAt(string id, int visit)
        {
            if (string.IsNullOrEmpty(id)) return default;
            if (ParkStories.TryGetValue(id, out var scenes))
            {
                if (visit < scenes.Length) return scenes[visit];
                // 第五次起重新玩熟悉的项目，换路线和落点，不反复讲已听过的故事。
                int replay = (visit % 4) switch { 0 => 1, 1 => 3, 2 => 2, _ => 0 };
                return new WalkMoment(scenes[replay].Game);
            }
            var first = WalkGameFor(id);
            return (visit % 4) switch
            {
                1 => new WalkMoment(WalkGame.Skim),
                2 => new WalkMoment(first == WalkGame.Plane ? WalkGame.Bird : WalkGame.Plane),
                3 => new WalkMoment(first == WalkGame.Pass ? WalkGame.Butterfly : WalkGame.Pass),
                _ => new WalkMoment(first)
            };
        }

        public static string WalkName(WalkGame game) => game switch
        {
            WalkGame.Personal => "一起玩", WalkGame.Pass => "来回传球", WalkGame.Plane => "试飞纸飞机",
            WalkGame.Bird => "拍小鸟", WalkGame.Butterfly => "拍蝴蝶", WalkGame.Skim => "打水漂", _ => ""
        };

        private static string WalkMemory(WalkGame game, string name, int hits, int visit) => game switch
        {
            WalkGame.Pass when visit > 0 => $"接住了{name}传来的 {hits} 次弧线球",
            WalkGame.Pass => $"在湖边接住了{name}的 {hits} 次传球",
            WalkGame.Plane when visit > 0 => $"和{name}试飞，纸飞机穿过了 {hits} 个移动彩环",
            WalkGame.Plane => $"{name}抛的纸飞机穿过了 {hits} 个彩环",
            WalkGame.Bird => $"和{name}一起拍到了湖边的小鸟",
            WalkGame.Skim => $"和{name}打水漂，石子跳进了金色水圈",
            _ => $"和{name}一起拍到了花丛间的蝴蝶"
        };
    }
}
