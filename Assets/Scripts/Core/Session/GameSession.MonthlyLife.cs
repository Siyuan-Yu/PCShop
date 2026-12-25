using System.Collections.Generic;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        public enum OutingRule { Classic, Flock, Butterflies, Flight, ReturnPass, MenuPhotos, DoubleToast, TeaForTwo, Personal, LunchBox, FoodColours, FoodCards }

        private static LifeChange Practice(OutingRule rule, string topic, string news, string after)
        {
            LifeChange Walk(WalkGame game, string ask, string reply) =>
                new("hike", topic, news, after, walk: new WalkMoment(game, ask, reply, memory: topic, rule: rule));
            LifeChange Meal(TablePlay game, string ask, string reply) =>
                new("dinner", topic, news, after, table: new TablePlan(game, 1, .4f, ask, reply, topic, rule));
            return rule switch
            {
                OutingRule.Flock => Walk(WalkGame.Bird, "等两只靠近，一起拍进去！", "两只都在！这张留给我吧。"),
                OutingRule.Butterflies => Walk(WalkGame.Butterfly, "帮我找金色那只，别跟蓝的跑了。", "是它！连翅膀上的点都拍到了。"),
                OutingRule.Flight => Walk(WalkGame.Plane, "先穿近的，再转向远的。", "漂亮，第二个弯转得真稳！"),
                OutingRule.ReturnPass => Walk(WalkGame.Pass, "先接球，我给你指回传的小门。", "好球！最后那脚正好到位。"),
                OutingRule.MenuPhotos => Meal(TablePlay.Snapshot, "先拍大碗，再给旁边的小菜拍一张。", "一大一小，刚好排在一起。"),
                OutingRule.DoubleToast => Meal(TablePlay.Toast, "听我的，跟着杯子碰两下。", "刚刚好！这两下合得真齐。"),
                OutingRule.TeaForTwo => Meal(TablePlay.Pour, "两杯分开倒，照杯上的金线就行。", "一杯浅、一杯满，都刚好。"),
                _ => throw new System.ArgumentOutOfRangeException(nameof(rule))
            };
        }

        private static readonly Dictionary<string, (int slot, string task, string line)> GatheringPlaces = new()
        {
            ["lin"] = (0, "带小队训练", "小队在公园有了固定训练日。现在轮到我去接孩子，他们已经先把场地分好了。"),
            ["life_singer"] = (2, "录家庭歌本", "家里的歌本装满两册了。外婆把歌房里的小包间叫作我们的录音棚。"),
            ["res_coder"] = (2, "带徒弟修机器", "旧物摊给我们留了个维修角。以前要我教的那几个，现在能轮班带新人了。"),
            ["life_ming"] = (3, "帮乐队点歌", "老板给老乐队留了张常桌。谁第一个到，谁就把旧磁带摆上去。"),
            ["keeper_agent"] = (2, "陪爸爸钓鱼", "爸爸成了钓场的熟面孔。现在我得去那儿找他，送他回家太早他还不乐意。"),
            ["keeper_phone"] = (2, "录方言", "宝宝学会喊外婆了。阿姨在歌房办了个方言小组，我负责帮她们存录音。"),
            ["resident_dengyue"] = (2, "补画老街图", "老街图已经挂在旧物市场了。每个摊主都能给你指出自己小时候住哪儿。"),
            ["life_coach"] = (0, "带新人训练", "退下来的队员每周轮一个人带队。以前的替补现在能独自带整堂训练了。"),
            ["racer_0"] = (0, "陪跑", "弟弟当上了领跑员。我负责在队尾陪慢慢跑的人，不怕落单了。"),
            ["res_student"] = (0, "请新人吃饭", "我现在带实习生了。入职第一顿，大家照例去我刚来那年坐过的那张桌。"),
            ["momo"] = (0, "带小编辑观鸟", "观鸟小报有小编辑了。周末我只带望远镜去，今天拍什么归他们定。"),
            ["ake"] = (2, "和剪辑师聚聚", "我固定留了个晚上不带相机。剪辑师和吧台老板倒成了最能聊的两个人。"),
            ["qiao"] = (2, "录有声报", "街坊们自己排好了录音的班次。我现在去歌房只管把读报的人介绍给下一位。"),
            ["resident_baiming"] = (2, "照看纸城", "纸城在旧物市场有了固定橱窗。开哪家店，由来看展的小朋友投票。"),
            ["life_curator"] = (3, "招待看展的人", "巡展终于有张自己的茶桌了。轮到谁值班，谁就讲一只老杯子的来历。"),
            ["life_ning"] = (0, "陪学员早读", "几个考过的学员又回来当老师了。早读那张桌坐不下，我们跟老板多借了一张。"),
            ["resident_zengyu"] = (2, "陪爸爸练歌", "爸爸退休反而更忙。每周都要去歌房带徒弟们排歌，请假还得找他签字。"),
            ["life_creator"] = (2, "修玩具", "玩具诊所搬进了旧物市场，有人把修好的玩具留给了下一个小朋友。"),
            ["life_designer"] = (2, "挑旧纽扣", "旧物摊给工作间留了只抽屉。街坊把落单的扣子放进去，谁缺谁来找。"),
            ["resident_ningxi"] = (2, "试放映机", "旧物市场给我们装了张能卷起来的银幕。以后不用临时借白墙了。"),
            ["resident_zhaoyu"] = (2, "录街坊的声音", "声音地图有固定的录音日了。街坊们一进歌房就问，今天还缺哪条街？"),
            ["life_golfer"] = (2, "陪老先生钓鱼", "老先生和我有了个规矩，球赛完第二天去钓鱼。不记分，谁也不用让谁。"),
            ["resident_jiyun"] = (2, "教大家开嗓", "邻居把戏本交给我了。以后每周在歌房带大家开嗓的人是我。"),
            ["racer_3"] = (2, "陪学徒找零件", "学徒有了自己的工位。每周去旧物摊找零件时，他还能顺路教两个新来的。"),
            ["resident_luoya"] = (0, "带合唱队排练", "合唱队成了公园的常客。有人从站着听到跟着唱，后来干脆带了自己的谱架。"),
        };

        // 每人三件日常和一次聚会。第四项是没碰过面时的安排，第五项给最近一起动过手的朋友。
        private static readonly Dictionary<string, LifeChange[]> MonthlyLife = AddLaterYears(new()
        {
            ["lin"] = new LifeChange[]
            {
                Practice(OutingRule.ReturnPass, "练二过一", "小队长说我总把球传给跑得快的。今天他当教练，我得看他指哪边。", "他把我的名字写上了战术板，旁边画了两只左脚。"),
                Practice(OutingRule.TeaForTwo, "给替补留茶", "有俩孩子老在场边等。今天我把保温壶交给他们，谁上谁下由他们定。", "俩人分得可细了，小杯给刚下场的，大杯给忘带水的。"),
                new("fishing", "陪家长歇半天", "看台上有个爸爸每场都喊哑嗓子。我说钓鱼敢喊一声试试。", "他真忍住了。回去的路上嗓子好好的，跟女儿聊了一路。"),
                Practice(OutingRule.MenuPhotos, "做赛后菜单", "小队要办联赛，家长们最先吵起来的是赛后吃什么。", "照片往群里一发，他们终于开始聊比赛了。"),
                Practice(OutingRule.ReturnPass, "排亲友赛", "孩子们让你来搭档，说咱俩都知道什么时候该把球让出去。", "你那脚回传他们学了一下午。最小的那个也进球了。"),
            },
            ["life_singer"] = new LifeChange[]
            {
                Practice(OutingRule.Flock, "拍合唱队封面", "外婆给合唱队起名叫两只麻雀，还说一只都不能少。", "外婆拿照片做了谱夹，翻开左边是她，右边是老同学。"),
                Practice(OutingRule.DoubleToast, "给新领唱起拍", "领唱换了个怕生的阿姨。她说听到茶杯响两下，就敢开口了。", "她唱了整段。外婆这回乖乖坐在下面和声。"),
                new("ktv", "录家庭歌本", "亲戚们一人录一段，我负责把谁唱了哪句标出来。", "我妈一听就认出了外婆，还把她清嗓子的那一下留下了。"),
                Practice(OutingRule.Butterflies, "做歌本花边", "外婆坚持歌本得有花边，专门请我去找金色的蝴蝶。", "她把翅膀描了一遍，印在每页的页角上。"),
                Practice(OutingRule.TeaForTwo, "照顾两位领唱", "两位老人都认得你了，托咱俩看着她们的杯子。一位只润嗓子，一位要喝够。", "她们把茶杯往中间一挪，空出个位置说下回给你留着。"),
            },
            ["res_coder"] = new LifeChange[]
            {
                Practice(OutingRule.Flight, "试飞纸机翼", "徒弟拿废键盘的包装纸开了堂飞行课，我被分到试飞组。", "他把穿环的路线描进讲义，还特意圈出了拐弯那段。"),
                Practice(OutingRule.MenuPhotos, "教徒弟做菜单", "小徒弟接了餐厅的活儿。老板说字再大也不如拍两张实物。", "菜单上那两张图能点了。他居然还加了个少放葱。"),
                new("oldmarket_visit", "拼一台公用机", "街坊给教室腾出一张桌。我们打算用旧零件拼台谁都能碰的电脑。", "那台机子有人用了。桌面上全是孩子们自己画的头像。"),
                new("bar", "听学徒讲糗事", "结课聚会约在吧台。我准备先讲讲当年怎么把回车键装反的。", "他们笑完就把坏键盘全抱来了。下周只教拆键帽。"),
                Practice(OutingRule.DoubleToast, "给学徒庆功", "小徒弟特意喊你来。今天他拿到了自己挣的第一笔维修费。", "他抢着结了账，走出门才偷偷问我，发票怎么开？"),
            },
            ["life_ming"] = new LifeChange[]
            {
                Practice(OutingRule.DoubleToast, "试乐队的暗号", "鼓手嫌大家只顾聊天，约好杯子响两声就一起停。", "大家全停了，只有贝斯手还在嚼花生。"),
                Practice(OutingRule.Flock, "画唱片封套", "老乐手翻出一盒没贴封面的排练带。想印两只并排的鸟，像当年的双主唱。", "主唱俩人为了谁是左边那只，抢了半天。"),
                new("ktv", "补录老和声", "以前没人肯唱低声部。现在大家抢着唱，省嗓子。", "低声部录了五个人，主旋律差点没人唱。"),
                new("bar", "听老乐手点歌", "吧台肯给老乐队留一小块地方，谁坐那儿谁点第一首。", "老板把第一张点歌单夹进了当年的账本里。"),
                Practice(OutingRule.Flight, "试投点歌签", "他们记得你来过，非让你试飞。点歌签折成纸飞机，穿过两个圈才算。", "最远那张飞到了鼓手脚下。他捡起来一看，是自己写的。"),
            },
            ["keeper_agent"] = new LifeChange[]
            {
                Practice(OutingRule.TeaForTwo, "陪爸爸请客", "爸爸说康复班里有位老先生帮过他。今天他请客，要自己给两人分茶。", "爸爸端稳了两杯，手一点没抖。我把视频藏起来看了好几遍。"),
                Practice(OutingRule.Butterflies, "给新病友认路", "爸爸带新人走湖边那条路。想找只金蝴蝶，给半路那张长椅做个标记。", "长椅多了张手绘的小牌子，上面写着累了就歇。"),
                new("fishing", "陪爸爸教钓鱼", "爸爸把旧鱼竿借给了隔壁床的老先生，现在天天出门当师傅。", "他头一回空手回家还这么得意。徒弟的桶倒是满了。"),
                Practice(OutingRule.MenuPhotos, "记下软菜做法", "爸爸把吃着不费劲的菜挑出来，要送一本小菜谱给康复班。", "菜谱被借走了，扉页上添了一行字，慢慢吃。"),
                Practice(OutingRule.ReturnPass, "试康复班的传球", "爸爸说你也来过，想让咱们先试试这条练腿的短传路线。", "他们分成两队，没跑几步，笑得一个比一个响。"),
            },
            ["keeper_phone"] = new LifeChange[]
            {
                Practice(OutingRule.Butterflies, "拍宝宝认色卡", "阿姨让我挑个颜色鲜亮的东西。宝宝现在一看到金黄色就伸手。", "那张卡让小家伙攥皱了，阿姨还舍不得扔。"),
                Practice(OutingRule.MenuPhotos, "教阿姨拍近景", "阿姨想自己拍宝宝的小饭碗。店里试镜头，我拿两道菜给她练。", "她拍的第一张没糊的照片，是女儿端饭的手。"),
                new("ktv", "录外婆的方言", "宝宝会跟着哼了。阿姨要把每句方言分开录，好教给女儿。", "女儿听完给她发来一段，是小家伙在抢着接最后一个字。"),
                Practice(OutingRule.TeaForTwo, "陪母女俩歇脚", "阿姨的女儿终于能出来坐一会儿了，一杯浓一点，一杯只要半盏。", "俩人坐了快两个钟头，手机一直扣在桌上。"),
                Practice(OutingRule.Flock, "拍亲子照底图", "阿姨说你知道她喜欢什么。这次她想要一大一小两只鸟，贴在相册背面。", "相册背面添了一句，等你会走了，咱们也去这儿。"),
            },
            ["resident_dengyue"] = new LifeChange[]
            {
                Practice(OutingRule.Flight, "试纸街的航线", "有人说小时候能从桥头看见戏院。我折了张纸地图，试试这条线通不通。", "戏院往右挪了半条巷子，这下老街坊都点头了。"),
                Practice(OutingRule.MenuPhotos, "收集老字号菜单", "老街图背面还有空。我打算画上以前那几家小馆子的招牌菜。", "一位老师傅看完照片，补了个已经没人做的菜名。"),
                new("oldmarket_visit", "找消失的门牌", "图上有两家都说自己是十七号。我得去翻翻旧门牌。", "两家说的都对。桥拆掉那年，门牌重编过一次。"),
                Practice(OutingRule.Flock, "拍屋檐下的邻居", "街坊们说图上少了老住户。问了半天，他们说的是燕子。", "窗檐下终于挤满了，连电线都给画弯了。"),
                Practice(OutingRule.TeaForTwo, "招待老街口述人", "上次你也出了力，两位老街坊想拉你一起核对。先给他们分杯茶吧。", "他们争了一壶茶的工夫，最后在同一条巷口签了名。"),
            },
            ["life_coach"] = new LifeChange[]
            {
                Practice(OutingRule.ReturnPass, "练接应跑位", "队长在草地上摆了两道小门。谁接球，谁就得找空当传出去。", "平常最爱自己带的那个，今天一口气送了三次助攻。"),
                Practice(OutingRule.TeaForTwo, "给两队分水", "训练改到一早一晚。我带两种杯子，免得小队员一口气灌太多。", "两个队长交换了水壶，终于肯一起练了。"),
                new("bar", "看老队友复盘", "老队友把吧台当解说席。输了的人只许夸对面踢得好。", "今天没人吵起来。有人认真问，能不能请对面来带一堂课。"),
                Practice(OutingRule.DoubleToast, "排颁奖顺序", "这次颁奖不念名字。茶杯碰两下，队员自己站出来。", "最先站起来的是一直帮大家捡球的孩子。"),
                Practice(OutingRule.Flight, "试看台小游戏", "队员们认得你，想让你帮看台试个新玩法。中场休息用旧海报折飞机。", "纸飞机比比分还受欢迎。散场时孩子们把纸都收走了。"),
            },
            ["racer_0"] = new LifeChange[]
            {
                Practice(OutingRule.ReturnPass, "陪弟弟练折返", "弟弟说绕湖太腻，带了个球。接住再往另一边送，正好练换脚。", "回去路上他没催我跑快点，开始跟我商量怎么配合了。"),
                Practice(OutingRule.MenuPhotos, "配跑后早餐", "弟弟带朋友来练，大家最关心跑完吃什么。先留两张照片给他们挑。", "早餐群里还真有人约起了明天的晨跑。"),
                new("fishing", "跟弟弟过休息日", "教练叫他休息。他问钓鱼算不算，我说只要别追着鱼跑就行。", "他坐满了一下午，回去路上还慢悠悠地走了两站。"),
                Practice(OutingRule.Flight, "试终点的纸旗", "弟弟想把完赛纸旗折成飞机，从终点一路飞回起点。", "纸旗没飞回起点，倒飞进了补给站的纸箱里。"),
                Practice(OutingRule.DoubleToast, "给陪跑的人庆功", "弟弟说上次有你在，他才坚持下来。今天给陪跑的人也敬两杯。", "他给你留了张号码布，上面写的是领跑。"),
            },
            ["res_student"] = new LifeChange[]
            {
                Practice(OutingRule.TeaForTwo, "带新人吃饭", "组里又来了个新人，跟当初的我一样，端着杯子不知道坐哪儿。", "今天他把另一把椅子也拉开了，说还有个实习生在楼下。"),
                Practice(OutingRule.Flight, "试午休飞行赛", "办公室要办个不用买器材的比赛。旧报表折一折，居然飞得挺稳。", "隔壁组带了打孔机来，说是要减重。"),
                new("oldmarket_visit", "淘午休手柄", "宿舍那套手柄寄回来了。想再配两个，让同事也能一起玩。", "午休室贴上了轮班表，主管也偷偷写了名字。"),
                Practice(OutingRule.MenuPhotos, "给新人做饭堂地图", "新人群天天有人问去哪吃。我想把两道最常点的拍进地图。", "饭堂地图多了颗星，是新人替我标的便宜套餐。"),
                Practice(OutingRule.ReturnPass, "组下班小队", "新人问起陪我出来玩的那个朋友，说人够了，咱们也能组队了。", "他们把群名从加班互助改成了下班传球。"),
            },
            ["momo"] = new LifeChange[]
            {
                Practice(OutingRule.Flock, "拍双鸟封面", "观鸟小报开了个找朋友的专栏。我蹲了三天，两只麻雀总有一只飞出画面。", "小报贴出去后，有个孩子拿铅笔在旁边写了它们的名字。"),
                Practice(OutingRule.MenuPhotos, "做窗边观察卡", "等鸟的小朋友坐不住。我想用两张菜照，教他们先找形状再看颜色。", "他们还没等到鸟，已经在盘子里认出了三种翅膀。"),
                new("oldmarket_visit", "淘旧望远镜", "公用望远镜总有人排队。我想给孩子们再淘一架，矮一点的。", "找到一架能架在窗台上的。这回小个子也不用搬凳子了。"),
                Practice(OutingRule.Butterflies, "做昆虫增刊", "总有小读者问金色的蝴蝶叫什么。干脆给它单留一页。", "交稿的时候，孩子们把花丛的位置也画上去了。"),
                Practice(OutingRule.Flight, "试投小报", "小读者记得你，想请你试飞他们折的小报。得连过两道窗才算投递成功。", "大家轮流当投递员。最后一份是专门留给你的。"),
            },
            ["ake"] = new LifeChange[]
            {
                Practice(OutingRule.MenuPhotos, "拍散场小吃", "我想做一期不露脸的收工记录。把两道菜拍好就关机，谁也别催我开播。", "观众最喜欢最后那几秒，只听得见我们在笑。"),
                Practice(OutingRule.Butterflies, "试微距镜头", "今天把提词器拆了，拿新镜头去草里找金色的小家伙。", "观众认出了那片花丛，说小时候也蹲在这儿等过。"),
                new("bar", "见幕后的剪辑师", "剪辑师终于放假了。我们约好谁先聊工作谁请客。", "我输了。她还没坐稳我就问了句，今天几点收工？"),
                Practice(OutingRule.Flock, "拍不剪辑的片头", "想留一段不用剪的开头。两只鸟要自己飞进同一个框里才行。", "发出去才发现，等它们靠近的那段大家也想看。"),
                Practice(OutingRule.DoubleToast, "给搭档打板", "这回你来打板。碰两下杯，我就把镜头转过去，让幕后的人也露个脸。", "片尾名单里给你加了个职位，现场打板。"),
            },
            ["qiao"] = new LifeChange[]
            {
                Practice(OutingRule.Butterflies, "给小报找配色", "妈妈把小报寄给了外地的朋友。对方问镇上的春天是什么颜色，我想拍只金蝴蝶。", "她回寄了一张色纸，和照片里的翅膀一模一样。"),
                Practice(OutingRule.TeaForTwo, "陪两位读者校稿", "一位读者管错字，一位专挑我写得太长的句子。得先把茶分好。", "两人一共划掉了半页，剩下的正好能一口气念完。"),
                new("ktv", "录一份有声报", "有位叔叔看小字费劲。我借了间歌房，把街坊的来信念给他听。", "他听完也寄了条语音，我得把它写成字登出来。"),
                Practice(OutingRule.MenuPhotos, "拍街坊的午饭", "小报开了午饭专栏。先从我妈每次都点的那两道菜拍起。", "妈妈拿到小报，先给隔壁桌推荐了半天。"),
                Practice(OutingRule.Flight, "送读者来信", "妈妈说你也算半个编辑了。今天试试把读者的信折成飞机，送进两道纸门。", "来信落在读报的长椅旁。大家说这期从它开始念。"),
            },
            ["resident_baiming"] = new LifeChange[]
            {
                Practice(OutingRule.Flight, "试纸城航线", "纸街有了座小机场。孩子们拿拱门当航标，试飞员的活儿就交给咱们了。", "飞机穿过去了，他们又吵着要在尽头修座车站。"),
                Practice(OutingRule.MenuPhotos, "给纸城配饭馆", "纸城里全是空铺子。我想照着实物做两盘指甲盖大的菜。", "芝麻当米饭刚合适，老板看完要我再捏个收银台。"),
                new("oldmarket_visit", "找橱窗灯", "天一黑纸城就看不清。我在旧物摊找能塞进屋顶的小灯。", "第一盏灯亮在纸城的面馆。隔壁摊主把店名也认出来了。"),
                Practice(OutingRule.Flock, "画纸城屋顶", "纸城看上去太整齐了。给屋顶添两只吵架的小鸟怎么样？", "两只纸鸟粘好了，小朋友还在屋檐下添了个窝。"),
                Practice(OutingRule.DoubleToast, "给纸城开街", "展览要开了。上次你帮过忙，开街的两下钟声就由你敲。", "钟声一响，孩子们排着队把纸车开进了街。"),
            },
            ["life_curator"] = new LifeChange[]
            {
                Practice(OutingRule.MenuPhotos, "拍餐具展签", "那批老杯子要配上主人平常吃的菜，光看杯底的年份太难猜了。", "有位阿姨一眼就认出了父亲点菜的习惯。"),
                Practice(OutingRule.Flock, "补一幅双鸟图", "老杯子上只剩半边花纹。原主人说另一边还有只鸟，我想找对活的比比。", "他拿着照片比了好久，把另一只鸟的尾巴补出来了。"),
                new("oldmarket_visit", "找缺口茶托", "巡展有人送来一只没把的杯。摊主说原配茶托上也有同样的缺口。", "两道缺口合上了，当年那张桌子也有人认领了。"),
                Practice(OutingRule.TeaForTwo, "试开茶席", "这回展览可以坐下喝茶。大小两只杯子，先试试怎么倒才不烫手。", "有个孩子把展签翻过来，写下了自己喝的第一口。"),
                Practice(OutingRule.Butterflies, "找展览印章", "街坊选你来帮忙挑章样。花丛里那只金色的，翅膀上刚好有两个点。", "印章盖到第十本，两个小点居然有点像眼睛。"),
            },
            ["life_ning"] = new LifeChange[]
            {
                Practice(OutingRule.TeaForTwo, "办早读茶桌", "新学员一紧张就不停喝水。我准备了两个刻度，读完一页才换杯。", "今天两杯茶都凉了，他们还在抢着读下一段。"),
                Practice(OutingRule.Flight, "试飞单词卡", "背错的词折成飞机，飞过两个圈就换人解释。这招比罚抄管用。", "错得最多的那张卡，今天谁都能背出来了。"),
                new("ktv", "练口试", "我把歌房的伴奏关了，大家对着话筒轮流答题，谁也躲不了。", "最怕开口的学员自己要了第二轮。"),
                Practice(OutingRule.MenuPhotos, "做看图题", "学员嫌课本里的图片太远。我想把楼下的饭菜拍成一道题。", "这题大家答得特别长，下课一起去了餐厅。"),
                Practice(OutingRule.Flock, "出结业题", "他们说想让你出最后一题。拍两只同框的鸟，让大家一人讲一只。", "最后两个学员合起来编了个故事，连我都没猜到结局。"),
            },
            ["resident_zengyu"] = new LifeChange[]
            {
                Practice(OutingRule.DoubleToast, "试退休宴的暗号", "爸爸最怕被人当面夸。我跟徒弟约好，碰两下杯再把礼物拿出来。", "他听到第二声就开始找眼镜了，生怕看不清谁来了。"),
                Practice(OutingRule.ReturnPass, "陪爸爸活动筋骨", "爸爸退休后在家坐不住，跑到旧同事那儿组了个慢球队。", "他把回传那招教给了徒弟，练得比上班还准时。"),
                new("ktv", "排师徒合唱", "爸爸把以前带过的徒弟按进门年份排了个顺序，一人接一句。", "最后一句没接上。最早那位徒弟隔着电话唱完了。"),
                Practice(OutingRule.TeaForTwo, "听师徒说旧事", "师徒两个一坐下就抢着说。茶倒得有高有低，先喝完的先讲。", "爸爸把自己当学徒时的糗事也讲出来了。"),
                Practice(OutingRule.Flight, "试飞祝福卡", "徒弟们记得你帮过忙，想请你把写满祝福的纸飞机送过两道拱门。", "爸爸把卡片一张张摊开，又照着原样折了回去。"),
            },
            ["life_creator"] = new LifeChange[]
            {
                Practice(OutingRule.Flight, "试飞修好的玩具", "玩具诊所收到一架歪着飞的小飞机。我拿纸做了个样机，先试两个弯。", "原主人给机翼画了道闪电，飞起来果然精神多了。"),
                Practice(OutingRule.MenuPhotos, "做迷你食堂", "小朋友把修好的玩具排成一桌。我要照着真的菜给它们做顿午饭。", "玩具熊分到最大的一碗，孩子们说它刚出院。"),
                new("oldmarket_visit", "找旧发条", "有只铁皮鸭子只能走半步。我要去旧摊上给它找个合适的发条。", "鸭子能走完整张桌了，最后一头扎进装螺丝的盒里。"),
                Practice(OutingRule.Butterflies, "找翅膀花纹", "小朋友想让修好的蝴蝶和真的一样。先拍下花丛里金色的那只。", "翅膀画好了。小朋友说还得让它学会停在花上。"),
                Practice(OutingRule.TeaForTwo, "招待小修理师", "小修理师们给你留了位置，今天他们值班，咱们只负责给他们添茶。", "我头一回坐在旁边喝完一整杯，他们自己修好了两件。"),
            },
            ["life_designer"] = new LifeChange[]
            {
                Practice(OutingRule.Butterflies, "选口袋绣样", "工作间那排围裙还缺个标记。想把金蝴蝶绣在口袋边，手伸进去它就飞。", "阿姨们把翅膀做成了能翻开的小盖子。"),
                Practice(OutingRule.TeaForTwo, "试防烫杯套", "工作间的碎布做了两只杯套。茶倒到线，试试手指握在哪儿最舒服。", "矮杯套露出一小截杯沿，阿姨们说刚好不碰嘴。"),
                new("oldmarket_visit", "找老纽扣", "有个客人带来件妈妈的外套。她只想把那颗不见的木纽扣找回来。", "同样的花纹找到了。客人说这回不用把领子翻下来遮了。"),
                Practice(OutingRule.MenuPhotos, "给围裙拍样片", "围裙上印什么争了半天，最后厨师说，就印他拿手的两道菜。", "厨师穿着样衣出来，客人对着他的围裙点了餐。"),
                Practice(OutingRule.Flock, "画搭档胸针", "工作间的人给你也留了枚胸针。想照着一对小鸟，做成能拼起来的两半。", "两枚胸针合起来的时候，鸟嘴刚好挨在一起。"),
            },
            ["resident_ningxi"] = new LifeChange[]
            {
                Practice(OutingRule.Flock, "拍露天放映片头", "白墙上的幻灯片想用两只鸟开场。先得等它们靠近，谁也别出框。", "放映那晚有只真鸟从墙上飞过去，孩子们说多了一只。"),
                Practice(OutingRule.MenuPhotos, "拍街坊的晚饭", "大家送来的照片全是过节。我想补两张平时下班吃饭的样子。", "散场有人说看到那碗饭，才想起来该回家了。"),
                new("oldmarket_visit", "修放映机", "老机器放到一半就热。摊主让我翻翻那箱旧风扇，也许能拼上。", "昨晚一直放到了片尾，墙边的人还不肯走。"),
                new("bar", "听观众讲片子", "散场后有人不想回家，我们就坐在吧台，挨张猜照片里的人。", "猜错的那张，主人就在隔壁桌。他自己过来认了。"),
                Practice(OutingRule.Flight, "放飞散场票", "这回请你试个新片尾。观众把票折成飞机，一起飞过两道纸门。", "最后那架停在放映机上，票背写着下次想看全家福。"),
            },
            ["resident_zhaoyu"] = new LifeChange[]
            {
                Practice(OutingRule.DoubleToast, "录开场的脆响", "声音地图还缺餐馆开门的那一刻。碰两下杯，一声近，一声远。", "老板一听就说录得太干净，特意补了句里面坐。"),
                Practice(OutingRule.Flock, "找两只鸟的和声", "湖边有两种叫声总在一起。我想把唱歌的两位都拍进地图里。", "两只鸟的照片旁边，录音师认真写上了合唱。"),
                new("ktv", "录街坊的报站声", "我想请每个人亲口念出自己住的那条街，录成一趟小镇巴士。", "听到自家那一站，有人下意识站起来要下车。"),
                Practice(OutingRule.TeaForTwo, "录水声高低", "同一壶茶倒进两个杯子，水面高低不一样，声音差得可远了。", "我把两段水声接到了一起，像店里有人在问好。"),
                Practice(OutingRule.Butterflies, "找安静的一格", "声音地图也该有个安静的角落。你来挑一只金色的蝴蝶，我把那几秒留白。", "有人把那一格听了三遍，才听见窗外自己的风扇声。"),
            },
            ["life_golfer"] = new LifeChange[]
            {
                Practice(OutingRule.ReturnPass, "练短传准头", "老先生说我老看远处，脚边的球反倒没准头。今天他借了两道小门给我。", "他量完距离，居然承认我最后一下比他准。"),
                Practice(OutingRule.MenuPhotos, "定赛后奖品", "比赛不发奖牌了。我们拍两道菜，赢的人先挑，输的人洗碗。", "老先生挑完又分了一半给我，说吃不下。"),
                new("fishing", "跟对手交换爱好", "老先生说球杆歇一天，换根鱼竿。我俩都得从头学。", "他今天只跟鱼比耐心，还郑重其事记了个平手。"),
                Practice(OutingRule.DoubleToast, "给平局颁奖", "新添了个平局奖，碰两次杯，谁也不欠谁一顿饭。", "老先生把奖名改成了改日再战。"),
                Practice(OutingRule.Flight, "试趣味赛赛道", "老先生说让你来验收。纸飞机飞过两道门，球场的小朋友也能比赛。", "他把最矮的那道门又降了点，说小个子也得有机会。"),
            },
            ["resident_jiyun"] = new LifeChange[]
            {
                Practice(OutingRule.TeaForTwo, "给邻居留润喉茶", "邻居教唱之前先泡两杯茶。她一口喝完，我得慢慢抿。", "今天她没抢着纠正我，直到茶凉了才说，这句像了。"),
                Practice(OutingRule.Butterflies, "找戏衣上的花样", "邻居带来一件旧戏衣，袖口的金蝴蝶只剩半边。想借真的看一眼。", "另一边补齐了。她把袖子一甩，两只翅膀就张开了。"),
                new("ktv", "跟邻居对戏", "唱到两个人拌嘴那段，邻居叫我别背词，就当晚饭买错了菜。", "今天我抢了一句词，她笑得差点没接上。"),
                new("bar", "听老乡讲戏", "有个同乡在吧台等我们，带了一本写满方言注音的旧戏本。", "戏本里夹着张票根。邻居说那晚她就坐在第三排。"),
                Practice(OutingRule.DoubleToast, "给小戏开场", "邻居让你替她敲两下开场锣。杯子轻一点，她就不会紧张。", "她走到一半忽然朝我们眨眼。台下都以为是戏里安排的。"),
            },
            ["racer_3"] = new LifeChange[]
            {
                Practice(OutingRule.Flight, "给学徒排路线", "学徒把两处送错过的路口做成拱门。飞过去，就算把顺序记牢了。", "今天他没走错。回来还给我画了条更近的路。"),
                Practice(OutingRule.MenuPhotos, "记夜班饭盒", "夜班师傅总分不清谁订了哪份饭。我想把两道菜拍好贴在柜门上。", "学徒在照片下面添了行字，最后走的记得给门卫留一份。"),
                new("oldmarket_visit", "淘一盏工作灯", "学徒有了自己的维修位，就差一盏能照清小螺丝的灯。", "灯装好那晚，他把掉在地缝里好久的垫片找回来了。"),
                Practice(OutingRule.ReturnPass, "带学徒练配合", "我报方向，他往空门传球。修车时递扳手也得先看清人在哪儿。", "今天我还没伸手，他就把工具摆在了右边。"),
                Practice(OutingRule.TeaForTwo, "请出师饭", "学徒要自己带夜班了。上回你也帮过忙，他点名请你来喝杯茶。", "他给师傅们挨个添完了茶，最后把车库钥匙放进自己兜里。"),
            },
            ["resident_luoya"] = new LifeChange[]
            {
                Practice(OutingRule.Flock, "给合唱队找标志", "合唱队想要个一眼就能认出的标志。我喜欢湖边那两只总爱抢拍的鸟。", "队服上印了两只鸟，一个张嘴，一个在等。"),
                Practice(OutingRule.DoubleToast, "排进场拍子", "上回一阵风把指挥的声音吹跑了。今天拿杯子试试两下短促的提示。", "最后一排听清了。连看孩子的大爷都跟着站了起来。"),
                new("ktv", "排换班合唱", "早班和晚班的人碰不到一起，我想把两边的歌声录进同一段里。", "早班的人听完，特意晚走了十分钟等搭档下班。"),
                Practice(OutingRule.MenuPhotos, "订散场宵夜", "散场太晚，餐馆答应先备着。拍两样给队里选，就不用站门口等了。", "老板数完照片下面的回复，给指挥也留了一碗。"),
                Practice(OutingRule.Butterflies, "给队员做胸花", "大家说你也该戴一朵。先找只金色的蝴蝶，领唱要照着它剪。", "胸花戴反的全排到了一边，唱第二段的时候一起翻回来。"),
            },
        });
    }
}
