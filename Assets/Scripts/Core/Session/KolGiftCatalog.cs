using System;
using System.Collections.Generic;

namespace PCShopSell.Core.Session
{
    public sealed class KolGift
    {
        public int Tier { get; }
        public string Name { get; }
        public int Yuan { get; }
        public int Heat { get; }
        public int Followers { get; }
        public int Audience { get; }
        public string IconKey { get; }
        public string Effect { get; }

        internal KolGift(int tier, string name, int yuan, int heat, int followers, int audience, string iconKey, string effect)
        {
            Tier = tier;
            Name = name;
            Yuan = yuan;
            Heat = heat;
            Followers = followers;
            Audience = audience;
            IconKey = iconKey;
            Effect = effect;
        }
    }

    public static class KolGiftCatalog
    {
        private static readonly KolGift[] Gifts =
        {
            new KolGift(1, "加油牌", 10, 1, 5, 25, "kol_gift_1_cheer", "弹幕致谢，小礼物飘过画面"),
            new KolGift(2, "热奶茶", 50, 2, 10, 40, "kol_gift_2_tea", "主播举杯致谢，奶茶飞入画面"),
            new KolGift(3, "应援灯", 100, 3, 20, 60, "kol_gift_3_light", "直播间亮起应援灯光，弹幕应和"),
            new KolGift(4, "鲜花束", 500, 5, 50, 90, "kol_gift_4_bouquet", "花瓣飘落，主播收下花束并致谢"),
            new KolGift(5, "星光礼盒", 1000, 8, 80, 120, "kol_gift_5_box", "星光洒满画面，顶部横幅，主播惊呼"),
            new KolGift(6, "夜空烟花", 5000, 15, 250, 200, "kol_gift_6_firework", "全屏烟花，置顶横幅，主播起立致谢，登上礼物榜一"),
        };

        public static IReadOnlyList<KolGift> All { get; } = Array.AsReadOnly(Gifts);
        public static KolGift Find(int yuan) => Array.Find(Gifts, gift => gift.Yuan == yuan);
    }
}
