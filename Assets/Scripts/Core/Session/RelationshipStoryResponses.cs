using System;
using System.Collections.Generic;

namespace PCShopSell.Core.Session
{
    internal readonly struct RelationshipStoryResponse
    {
        internal readonly string Label, Reply, Recall;

        internal RelationshipStoryResponse(string label, string reply, string recall)
        {
            Label = label;
            Reply = reply;
            Recall = recall;
        }
    }

    internal static partial class RelationshipStoryCatalog
    {
        private static readonly Dictionary<string, RelationshipStoryResponse[]> OutingResponses = new(StringComparer.Ordinal)
        {
            ["res_student"] = new RelationshipStoryResponse[]
            {
                new("我们从第二格重新开始", "名字你来按。第一格别动啊，那是我小时候的。算了，你想看看也行。", "摊主昨晚看见第二格，打算替我删了。我连线都没收好就跑过去，说那个有人玩。"),
                new("先试试你当年没过的那关", "先推左边那扇门。再往里我也不会。你要是一次过了，我就当没看见。", "左门我后来倒是进去了，里面还有一道。你来了再动它，我怕自己试过去没话跟你说。"),
            },
            ["life_ming"] = new RelationshipStoryResponse[]
            {
                new("我想多听一会儿", "手拿开，让它自己响。等这首完了再关，电池我还有。", "那电台夜里还有信号。我拿它修着别人的台灯，修好也没关，听到播报员说到了几点才抬头。"),
                new("收完工具一起吃饭", "等我数一下。一、二……齐了。走，你别再说随便了，我知道哪家热汤多。", "我后来去那家问了，打烊前还肯单独烧一碗汤。下回你等我，我收快点。"),
            },
            ["lin"] = new RelationshipStoryResponse[]
            {
                new("你现在还想说什么？", "想说我挺想你的。好了，终于说了。你先吃，别盯着我笑。", "我回去把那句在嘴里又过了一遍。自己说倒挺顺的，就你坐对面的时候，我得先吃两口。"),
                new("要不要再添一碗饭？", "行啊，两碗。手机还扣着呢。你坐你的，我自己去给咱俩添。", "我昨天再去那家，老板走过来问怎么摆一副碗筷。我说另一副下回再摆。"),
            },
            ["life_singer"] = new RelationshipStoryResponse[]
            {
                new("结尾留一拍空白吧", "一拍？行。我本来想补个音。你等等，我先按你说的唱一遍。", "空的那一拍，有人说像伴奏卡了。我给他从头又放了一次，还是没补音。"),
                new("下一遍我跟你接唱", "听我吸气。你要是接早了我跟你，别急着停。", "昨晚我哼到那一句，没人接。我居然停了一拍才接下去。今天要不要再来？"),
            },
            ["life_ning"] = new RelationshipStoryResponse[]
            {
                new("下回提前留个晚上", "哪天？我还真带着课表。你别笑，我就这回想把饭先写上去。", "我把要补的那班换出去了。同事问我那晚有什么事，我就照实说，约了顿饭。"),
                new("先把今晚过完", "行，练习册收包里。你再替我拿一下笔，我放手边就会去翻。", "那晚回去我还真没翻练习册。第二天翻包找笔才想起来，原来少看那么一会儿也没耽误。"),
            },
            ["momo"] = new RelationshipStoryResponse[]
            {
                new("我想看看它吃完没有", "蹲低点。哎，第二只入镜了——行行行，我没拍。", "我后来在评论区看见有人拍同一只鸟。视频里它挺乖的。我只能说那人饼干没拿出来。"),
                new("再走一段？", "走。你要是看我伸手找手机，就把剩下那半块饼干塞给我。", "回家我看运动路线，弯里绕了好大一圈。就最后那段，手机一张照片都没有。"),
            },
            ["life_curator"] = new RelationshipStoryResponse[]
            {
                new("就在这儿等街口亮灯", "坐这儿就能看见。平时这时候我该催人撤展了。今天谁也不用催。", "那盏灯我隔两天再去看，发现白天一点也不起眼。现在散场走那儿，我会先看灯再看路。"),
                new("去看看街口那家店", "行。先不查店名，走到那儿咱俩再一起念。", "招牌后来摘了，人还营业。我经过时进去问了，说要捡两块旧字挂回去。下回路过咱去看看。"),
            },
            ["life_creator"] = new RelationshipStoryResponse[]
            {
                new("浮漂没动，先坐着吧", "行。我刚才已经在数盒盖上有几道划痕了。你坐着，我也坐稳。", "我回去从工具箱里翻出个折凳。以前嫌占手，昨天偏把它擦干净了。"),
                new("起风了，把盒盖扣上", "我扣。你把手缩回去，手指都吹凉了。等会儿我也得翻翻包里有没有衣服。", "昨天我试着扣了一下那只旧盒，才发现它扣起来真有一声响。我顺带把挡风的外套也找出来了。"),
            },
            ["life_designer"] = new RelationshipStoryResponse[]
            {
                new("这一针可以一直留着", "嗯。只要我还做这款，那一针就缝在那儿。下次你来摸。", "新样衣我已经缝了同样那一针。别人会以为在里面藏个线头，我上手就摸得出来。"),
                new("我想听听你准备怎么谈", "先问他们为什么要拆。要是怕字露在外头，那就谈字的位置。我的名字留着。", "对方后来同意把字挪里面。我给他们看了上回那截袖口，没拿效果图出来。"),
            },
            ["resident_zhaoyu"] = new RelationshipStoryResponse[]
            {
                new("再放最后那几秒", "椅子往我这边挪一点。行，别说话，从门响那儿再放。", "最后那声脚步我单独拎出来听了半天。我还是把它放回原处，不然听不出门是给谁抬起来的。"),
                new("下次一起去买面包", "行。咱们早点去，别也跟录音里那个人似的，隔着门喊。", "我去问了关门时间。老板说只要还有一袋，就会给跑最后那几步的人再开一次门。"),
            },
            ["resident_dengyue"] = new RelationshipStoryResponse[]
            {
                new("留住店里那盏灯", "那块桌角也得画上，不然光落不到地方。你等一下，我现在就描两笔。", "我回去试了三种黄。涂得最薄那块最像，你要是来得晚，还能拿着画跟窗边比一比。"),
                new("画我们这桌的倒影", "你也看见了？那你再坐正一眼，我怕把咱俩画成挨着的两件外套。", "那张画贴墙上，有人说窗里像坐着两件外套。你来走近一点，我当面指给你看哪件是你。"),
            },
            ["resident_zengyu"] = new RelationshipStoryResponse[]
            {
                new("我也试试你那杯", "先抿！……说晚了。酸吧？杯子先别放下，我给你递水。", "有人问我家那瓶怎么还剩那么多。我说等一个第一口嫌酸、喝完还伸手的人。"),
                new("我想兑淡一点", "水给你。一点一点兑，我好奇你喝到第几口才肯停手。", "我给自己兑了一杯那么淡的，没记比例。第二天再想调一样的，光靠舌头居然找不回去。"),
            },
            ["resident_jiyun"] = new RelationshipStoryResponse[]
            {
                new("把这张糊的也留着", "好，我不删了。那天我头一个想给人看，想来想去又没发出去。", "换手机时我第一张搬的就是那张糊的。柜员问我有没有拍清楚的，我说有，等会儿再搬。"),
                new("下次能看看开花的样子吗？", "好。等第二朵张开我叫你。你来前我先把窗台擦出来，别让你弯着腰看。", "窗台我腾好了。花还得等几天，你想来的话，先来喝杯茶也一样。"),
            },
        };

        internal static RelationshipStoryResponse[] ResponsesFor(string personId) =>
            personId != null && OutingResponses.TryGetValue(personId, out var responses)
                ? responses : Array.Empty<RelationshipStoryResponse>();
    }
}
