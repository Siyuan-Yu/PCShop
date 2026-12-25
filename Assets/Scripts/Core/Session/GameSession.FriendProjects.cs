using System.Collections.Generic;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        // 沿用已有的邀约、餐桌和步道。玩家不选时仍保留原来的合伙路线。
        public sealed class ProjectScene
        {
            public readonly string Label, Prompt, Reaction, Later;
            public readonly WalkGame Walk;
            public readonly TablePlay Table;
            public readonly int Dish;
            public string Game => Walk == WalkGame.None ? "dinner" : "hike";
            internal ProjectScene(WalkGame walk, string label, string prompt, string reaction, string later)
            {
                Walk = walk; Label = label; Prompt = prompt; Reaction = reaction; Later = later;
            }
            internal ProjectScene(TablePlay table, int dish, string label, string prompt, string reaction, string later)
                : this(WalkGame.None, label, prompt, reaction, later) { Table = table; Dish = dish; }
        }

        public sealed class ProjectQuestion
        {
            public readonly string Line;
            public readonly ProjectScene Outside, Meal;
            internal ProjectQuestion(string line, ProjectScene outside, ProjectScene meal)
            { Line = line; Outside = outside; Meal = meal; }
        }

        private static readonly Dictionary<string, ProjectQuestion> ProjectQuestions = new()
        {
            ["res_coder"] = new("以后周末我只借工具。怎么让人敢自己动手？",
                new(WalkGame.Plane, "把废工单折成飞机", "替我试飞一下，工单背面印了拆机图。", "第一张工单飞过了树梢，第二张才轮到我。", "昨天一个大叔把拆机图折好带走了。下午他带着修好的电脑回来，说想借个订书机，把图装订起来。"),
                new(TablePlay.PassDish, 1, "饭桌上试试只递不帮", "把菜递给我，放手，让我自己夹。就这么教人修电脑。", "有点难，我差点伸手替你摆碗。", "我今天在边上忍了十分钟。他把内存条按进去了，回头冲我竖了两个大拇指。")),
            ["lin"] = new("我想把旧榜挂到网吧。咱们先试试双人赛，还是约老玩家聚一聚？",
                new(WalkGame.Pass, "去公园试双人连传", "接住啊！这回只记咱俩一共传了几脚。", "头一回，我盼着你别输。", "我在榜上画了两个挨着的空格。老同学过来，一个填自己的名字，一个填了他闺女的。"),
                new(TablePlay.Snapshot, 1, "拍张饭桌照让老玩家猜地点", "把这桌菜拍下来，让老玩家猜猜咱们在哪儿。", "碗边那圈蓝拍到了。老刘肯定认得。", "老刘一眼就认出了那只蓝边碗。他说以前钱都拿去打街机了，只点白饭，老板总偷偷在饭底埋块肉。")),
            ["life_ming"] = new("第一批磁带该怎么收？有几盒根本没写名字。",
                new(WalkGame.Skim, "去湖边录段水声", "打个水漂吧，我拿它跟磁带里的响动比比。", "对，就是这种声儿。以前铺子后头有条河。", "有个师傅一听水声就说是他录的。第二面还有人在喊他回去吃饭。"),
                new(TablePlay.Toast, 1, "碰杯，留个声音记号", "杯子碰一下，我给第一盒带子留个开头。", "听到了。再往后就是你的笑声。", "我给每卷磁带都留了几秒，让人说自己的名字。有位阿姨说了两个，她把老伴的也念了。")),
            ["life_singer"] = new("我想让客人在甜品上桌以后，也舍得坐完一首歌。",
                new(WalkGame.Bird, "到湖边听鸟换气", "帮我拍到唱歌的那只鸟，我想听它哪儿停。", "它停了这么久，我还以为唱完了。", "我在曲尾多留了点空。昨天有个小朋友等了等，替我把最后一句唱了。"),
                new(TablePlay.Pour, 1, "吃饭时试试续茶", "先倒半杯吧。能不能刚好喝到一首歌结束？", "就这么多。最后四拍刚好够喝完。", "试吃那天我把壶放在桌边。唱到最后四拍，妈妈伸手给我续了半杯。")),
            ["keeper_agent"] = new("我想把小院租下来做客栈。坐着也该能看见风景吧？",
                new(WalkGame.Bird, "从湖边长椅试试视线", "从这儿拍只鸟试试。坐着能看清吗？", "这高度正好，窗台可不能再高了。", "我把样板间的窗台往下降了一截。第一位来看房的阿姨在窗边坐到太阳落山。"),
                new(TablePlay.PassDish, 1, "去餐厅试试桌子的宽度", "把菜往我这边挪一点，我试试坐着够不够得着。", "嗯，胳膊肘能留在扶手里。", "我把院里的长桌换成了两张小方桌。邻居推着轮椅进来，头一回自己给大家分了菜。")),
            ["keeper_phone"] = new("早班车七点过五分到。我想在站旁卖花。",
                new(WalkGame.Butterfly, "去公园认一认早开的花", "跟着蝴蝶走，看看它先停在哪丛花上。", "这丛背阴，花倒开得最早。", "今天有人买了第一束花，裹着早班车票送给了刚下夜班的人。"),
                new(TablePlay.Snapshot, 1, "拍张赶车也看得清的价目照", "把主菜拍进框里。我想试试一张图只放一样东西。", "够清楚，远远指一下就知道要哪一份。", "有人隔着站台冲我比了个三。第三束花递到她手里，车门刚打开。")),
            ["resident_dengyue"] = new("我给花铺画了两版门牌，又都想挂。",
                new(WalkGame.Plane, "把两张草稿拿去试风", "折一架飞出去吧，看看哪条边迎风。", "拐弯那一下真好看。留半寸给风吧。", "新门牌能转了。有人特意绕回来，想看看背面那枝花开没开。"),
                new(TablePlay.Snapshot, 2, "吃饭试拍斜着的招牌", "帮我拍张桌面，我想把字沿着盘子排。", "歪着也能读，像伸过窗台的枝条。", "花铺老板拿粉笔沿着盘子描了一圈。现在每天写一种花，客人站在门口猜花名。")),
            ["life_coach"] = new("那孩子惦记着训练后没赶上晚饭的队友。咱俩帮他想个办法？",
                new(WalkGame.Pass, "去公园让最后一个接球的人点菜", "把球传回来。最后接球的人说今天吃什么。", "等一下，我先把替补的那份也记上。", "他今天故意把球传给最小的那个。全队第一次吃上了番茄炒蛋。"),
                new(TablePlay.PassDish, 1, "试一桌人怎么给迟到的留菜", "劳驾把菜挪过来，我给他留一小碟。", "咱们坐这头，就能看见谁还没来。", "训练结束他没急着走，把饭盒一个个写上名字。最后那盒写的是教练。")),
            ["racer_0"] = new("我想开个车友歇脚的地方。能让人忘了看表吗？",
                new(WalkGame.Plane, "去湖边玩一次不计时的试飞", "把飞机送过圈，咱们只看它往哪儿落。", "落在树底下，给小车手当个车棚吧。", "我在小馆窗边留了块空地。孩子们把纸飞机立起来，给车队搭了个机场。"),
                new(TablePlay.Pour, 1, "吃饭试试一壶茶能聊多久", "帮我倒半杯。今天我连秒表都没带。", "我刚才居然在等下一杯，没等下一圈。", "车友走的时候把手机忘在了桌上。过了两小时才想起来，打电话问茶还有没有。")),
            ["res_student"] = new("借玩架剩一只好手柄。两个人来怎么办？",
                new(WalkGame.Pass, "去公园试试轮流接力", "传回来！现在换你守住最后一道门。", "每次只管一脚，好像还挺紧张。", "今天一个人握方向，一个人按跳。他俩掉进坑里十来回，谁都不肯先走。"),
                new(TablePlay.Toast, 1, "吃饭时给换人定个信号", "碰一下杯子，听见这声就轮到你。", "这下再也没人能装作没听见了。", "借玩架上多了个小铃铛。有个孩子每次快通关就按铃，让妹妹来开最后一扇门。")),
            ["momo"] = new("真开间观鸟小屋的话，怎么把第一只鸟指给人看？",
                new(WalkGame.Bird, "去湖边拍一张认鸟卡", "拍下树梢那只，留点树枝当路标。", "这回有参照了。认不出鸟也能认出树。", "大爷带着卡片来了，在背面画了一把长椅。他说有人跟他一样，走到这儿需要歇一会儿。"),
                new(TablePlay.Toast, 1, "试试用轻响提醒同桌", "碰一下就好，别把旁边的人都惊动了。", "我听见了。比我拍人肩膀自然多了。", "我给窗台装了个小木片。有人轻轻一敲，整桌人同时抬头，没人出声。")),
            ["ake"] = new("双排还缺一个人。怎么让独自来的也愿意坐下？",
                new(WalkGame.Pass, "去公园试试先把球传过去", "帮我接一脚。原来不用先问段位。", "你一传回来，我就知道这局有人陪了。", "我把空位改叫等回传。昨晚最后一局，半条街的夜班工都来接了。"),
                new(TablePlay.PassDish, 1, "吃饭时把菜递给空位旁边的人", "把菜递过来，让我试着开第一句话。", "谢谢。哎，下一把还缺人吗？", "我搭档带了两盒炸鸡来。话没说几句，键盘旁边已经腾出一个位子了。")),
            ["qiao"] = new("我想开家能坐下来试键盘的店。试多久才算数？",
                new(WalkGame.Skim, "去湖边听连续敲击的节奏", "扔块石子吧，我想听后两下有多轻。", "第一声最响，后面那几下才听得出差别。", "我让读者把同一句话打了三遍。爷爷挑了最轻的那把，说夜里写信不会吵醒人。"),
                new(TablePlay.Snapshot, 1, "吃饭拍一张双手能放下的桌面", "把盘子拍进去，看看两边还剩多少地方。", "这边能搁手腕，那边能放半本摊开的书。", "有人带了本厚字典来试键盘。写到第二页才问价格。我想要的就是这么一家店。")),
            ["resident_baiming"] = new("旅舍缺一张回家的地图。我折了条街，可它太长了。",
                new(WalkGame.Plane, "拿纸街试飞，看看怎么折", "替我把纸飞机送过去，别压坏屋顶。", "展开以后那道折痕，正好是回家的小巷。", "小姑娘把地图叠成楼，送到外婆床头。外婆每天睡前都要给纸窗户关灯。"),
                new(TablePlay.Snapshot, 0, "在饭桌上拍张俯视图", "把碗沿也拍进去，它就是街角那个转盘。", "那楼在转盘后面，倒数第三栋。这回看得清了。", "有个住客拿着饭桌地图找回来了，还在汤勺的位置画了个公交站。")),
            ["life_curator"] = new("花廊要留一格给街坊。第一件摆什么？",
                new(WalkGame.Butterfly, "去公园找一位会飞的参展者", "跟住那只蝴蝶，看看它挑哪朵。", "展签就写它停了几秒。", "今天展台上摆着一朵野花。有人搬了把凳子来等蝴蝶，最后等到了两只。"),
                new(TablePlay.Pour, 1, "拿一只用过的茶杯试试", "先倒半杯水。看得见杯壁那道印子吗？", "正好让枝条靠在这儿。", "有人认出了那道茶渍，说这是他外婆常坐的那桌。第二天他把茶壶也带来了。")),
            ["life_ning"] = new("夜校同学想凑个小饭桌。每晚都有人迟到，账怎么算？",
                new(WalkGame.Pass, "用传球试试轮流记账", "接稳！传到谁，下一次就由谁记。", "还挺省心，没人能把自己漏掉。", "今天轮到最怕算数的人记账。他带来一袋糖，差一毛的地方都拿糖补了。"),
                new(TablePlay.PassDish, 0, "先给晚下课的留一份", "把米饭递我一碗。我先扣起来，免得凉。", "饭留着，等人到了再记账。", "夜校老师最后一个来。第一次有人等她吃饭，她说下回早点散课。")),
            ["resident_zengyu"] = new("我要把糖放在客人手边。第一杯怎么端？",
                new(WalkGame.Skim, "去湖边试试摇匀再喝", "打个水漂。我想照着它跳的次数摇水壶。", "底下那层糖总算散开了。", "我爸学会了摇壶。昨天他给我做了一杯，自己先喝掉半杯，说是在试味道。"),
                new(TablePlay.Pour, 1, "吃饭时从半杯原味试起", "先给我半杯，另一半留给他自己调。", "这么一看，我爸每回都偷偷多加了两勺。", "今天我爸自己加了糖，尝了一口说太甜。这回他终于没看我，低头看了看自己的勺子。")),
            ["life_creator"] = new("柜台只剩一小块地方。兔子拐弯时会碰到显示器吗？",
                new(WalkGame.Plane, "去湖边试一条弯路线", "让飞机穿过彩环，我想照着它转弯的样子摆柜台。", "第七步拐弯，正好绕开电源线。", "我把那条弯路贴在桌上。今天第一个来装机的人蹲了半天，替兔子画了个斑马线。"),
                new(TablePlay.PassDish, 1, "拿盘子在桌上试摆", "把菜往这边移一点，给兔子留个拐弯的空。", "有空位了！连耳朵都不会磕着。", "我把鼠标垫铺在转角。兔子走到那儿慢了下来，跟鞠躬似的。")),
            ["life_designer"] = new("我想往那只口袋里插一枝花。人一抬手会掉吗？",
                new(WalkGame.Pass, "别好花，去公园接几个球", "往这边传！让我试试抬胳膊。", "花没掉，粉笔倒跑出来了。得再缝一格。", "那位老师穿着改好的外套去上课。孩子们抢着往她口袋里塞小雏菊。"),
                new(TablePlay.Snapshot, 2, "拍下桌上的小碟比一比", "帮我拍一下盘子，看看别在胸前的花该留多长。", "花梗再短一指就好了。", "有人把花连同外套一起订了，说是送给天天坐着给人改衣服的妈妈。")),
            ["resident_ningxi"] = new("我想给客房留一张能找到日落的照片。要把人拍进去吗？",
                new(WalkGame.Bird, "去湖边等鸟飞过", "帮我抓住那只鸟，别管玻璃上的指印。", "你看，它正好从那枚指纹底下飞过去。", "住客照着那张照片找到了窗口。他说黄昏时玻璃上的指印会亮，连窗户都找对了。"),
                new(TablePlay.Snapshot, 1, "给日落地图拍张晚饭", "拍下这桌吧。得让晚归的人知道这儿有热饭。", "我想把这张贴在看日落的地方。", "有人把日落地图翻了过来，画了碗面。他说回来晚了，想让下一位知道哪儿还开着。")),
            ["resident_zhaoyu"] = new("夜宵店最后一桌散的时候，能留个什么声音？",
                new(WalkGame.Skim, "去湖边收几声水响", "打个水漂吧，我把录音笔放低一点。", "最后一声差点听不见。留着。", "收完摊我放了那段录音。有人又坐了回来，问河边那条小路怎么走。"),
                new(TablePlay.Toast, 1, "试着用碰杯声收尾", "碰一下。我把这声接在卷帘门前面。", "像有人隔着桌子说，明天见。", "昨晚我忘了放录音。最后一桌人走到门口，又回来轻轻碰了下杯子。")),
            ["life_golfer"] = new("客栈的行程单还剩半天。我想空着，怕客人嫌亏。",
                new(WalkGame.Butterfly, "去公园跟蝴蝶走一段", "这回不用数杆，跟上那只蝴蝶就行。", "绕了一大圈，还是停回原地了。", "客人把行程单折成了蝴蝶，放在床头。我决定把那半天一直空着。"),
                new(TablePlay.Pour, 1, "吃饭试试慢慢续杯", "倒半杯吧，剩下的等我开口再添。", "刚才那段安静，值一个下午。", "第一位住客一直坐到茶凉，临走问我那把椅子明天能不能还给他留着。")),
            ["resident_jiyun"] = new("一个人来小灶吃饭，桌对面放点什么好？",
                new(WalkGame.Butterfly, "去公园找枝花", "跟着蝴蝶挑一枝，看看哪种花低过碗沿。", "这一枝好，坐对面也看得见。", "一位常客把花瓶往里挪了挪，给自己的书腾地方。我头一回见他读到打烊。"),
                new(TablePlay.PassDish, 2, "用小碟拼一份单人餐", "帮我挪一下豆腐，三样菜得一伸手就能夹到。", "一副碗筷也能摆满一桌。", "那位独自来的客人点了三样菜。走前他问明天能不能还坐这张桌子。")),
            ["racer_3"] = new("我想给修车铺送便当。怎么认出哪盒是谁的？",
                new(WalkGame.Plane, "把维修单折成饭盒签", "试飞一下，这张纸要经得住车库的穿堂风。", "把角折进去就稳了，铅笔字也没蹭掉。", "第一张签写着接小宁放学。师傅看了半天，问我那支铅笔还在不在。"),
                new(TablePlay.Snapshot, 1, "拍张便当让师傅自己认", "拍下主菜吧。腾不出手的时候，看图就能点。", "连沾了油的手套也不用摘了。", "我爸给那张照片画了个圈，底下写了两份。第二份是留给我的。")),
            ["resident_luoya"] = new("合唱团想在小馆里排练。下班晚的人怎么跟上？",
                new(WalkGame.Pass, "去公园试试接力领唱", "把球传过来，接球的人接着唱。", "刚才慢了半拍，大家还等着我呢。", "今天最后一个进门的人穿着工作服。他刚坐下，全桌都停在副歌前面等他起头。"),
                new(TablePlay.Toast, 1, "拿碰杯声当入场的拍子", "跟我碰一下，听到这声就唱下一句。", "这一下比看指挥还清楚。", "洗碗的阿姨在后厨敲了一下杯子。我们唱完才发现，第二声是她跟着唱的。"))
        };

        private static ProjectScene PickedScene(TownFriend f) =>
            f != null && f.ProjectChoice > 0 && ProjectQuestions.TryGetValue(f.Person, out var q)
                ? f.ProjectChoice == 1 ? q.Outside : q.Meal : null;

        private ProjectScene PlannedScene(string id) =>
            !string.IsNullOrEmpty(id) && FriendOf(id) is { HelpedProject: false } f
            && !Flags.Contains("venture:partner:" + id) ? PickedScene(f) : null;

        private ProjectQuestion PendingQuestion(TownFriend f) =>
            f is { ChapterRead: true, ProjectChoice: 0 } && NextProject(f.Person) != null
            && ProjectQuestions.TryGetValue(f.Person, out var q) ? q : null;

        // 只把选择附在自己的后续上，不能抢别人的见闻、恋爱对话或正常寒暄。
        public ProjectQuestion ProjectReply(string id, string line)
        {
            var f = FriendOf(id);
            if (PendingQuestion(f) is not { } q || f.ProjectAskedDay != Clock.Today.TotalDays + 1) return null;
            return line == ChosenRoute(f)?.Later || line == q.Line ? q : null;
        }

        public ProjectScene DecideProject(string id, ProjectQuestion question, int choice, bool remote)
        {
            var f = FriendOf(id);
            if (IsGameOver || choice is < 1 or > 2 || question == null || PendingQuestion(f) != question
                || f.ProjectAskedDay != Clock.Today.TotalDays + 1 || !IsMet(id) || !Workshop.Usable(id)
                || (remote ? RemoteConversationBlocker(id) != null : !CitySamePlace(id))) return null;
            f.ProjectChoice = choice;
            f.ProjectStartedDuring = RunningCityActivity?.Id;
            var scene = PickedScene(f);
            if (InvitedGame(id) is string old && Projects[id].Game == old) PassOnFriendInvitation(id);
            RememberSocial(id, Projects[id].Title + " · " + scene.Label);
            return scene;
        }

        private string ProjectChat(TownFriend f)
        {
            if (f == null) return null;
            int day = Clock.Today.TotalDays;
            if (f.ProjectReplyDay > 0 && day >= f.ProjectReplyDay && PickedScene(f) is { } scene)
            {
                f.ProjectReplyDay = 0;
                return scene.Later;
            }
            if (PendingQuestion(f) is { } q && (f.ProjectAskedDay == 0 || day + 1 > f.ProjectAskedDay + 2))
            {
                f.ProjectAskedDay = day + 1;
                return q.Line;
            }
            return null;
        }

        private static bool PlayedScene(CityActivity a, string id, ProjectScene scene) =>
            scene.Game == "dinner" ? a.TablePlayed && a.Participants[0].PersonId == id
                : a.WalkHits > 0 && WalkPartner(a) == id;
    }
}
