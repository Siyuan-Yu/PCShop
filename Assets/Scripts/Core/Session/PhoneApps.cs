using System.Collections.Generic;
using System.Linq;

namespace PCShopSell.Core.Session
{
    /// <summary>智能手机上的应用目录。</summary>
    public sealed class PhoneAppDef
    {
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }

        public PhoneAppDef(string id, string name, string description)
        {
            Id = id;
            Name = name;
            Description = description;
        }
    }

    public static class PhoneApps
    {
        public const string Store = "store";
        public const string Contacts = "contacts";
        public const string Schedule = "schedule";
        public const string Shop = "shop";
        public const string Wholesale = "w1788";
        public const string Loans = "loans";
        public const string Live = "live";
        public const string Securities = "securities";
        public const string FoodDelivery = "food_delivery";
        public const string Map = "city_map";
        public const string Settings = "settings";

        public static readonly IReadOnlyList<PhoneAppDef> All = new[]
        {
            new PhoneAppDef(Store, "应用商店", "下载各种 app。"),
            new PhoneAppDef(Contacts, "通讯录", "认识的人，打电话约出去。"),
            new PhoneAppDef(Settings, "设置", "选择接收 NPC 主动邀约的频率。"),
            new PhoneAppDef(Map, "地图", "查看湖城地点和前往路线。"),
            new PhoneAppDef(Schedule, "日历", "系统自带。约好的朋友、师傅上门、快递、焖饭一目了然，约会和师傅上门前 30 分钟会提醒。"),
            new PhoneAppDef(FoodDelivery, "外卖", "点餐，或设置缺饭时自动订餐。"),
            new PhoneAppDef(Shop, "网购", "家具、衣服、礼品、大米与电脑配件，直接选购。"),
            new PhoneAppDef(Loans, "周转借款", "月息 20% 单利，最长 12 个月；到期自动扣本金和利息，现金不足可扣为负数。"),
            new PhoneAppDef(Live, "街坊直播", "观看街坊的直播、关注主播、提问和送礼。"),
            new PhoneAppDef(Securities, "证券", "行情、自选、持仓、新闻；买卖股票与借股做空。"),
        };

        /// <summary>刚买手机时自带的。</summary>
        public static readonly IReadOnlyList<string> Preinstalled = new[] { Store, Contacts, Schedule, FoodDelivery, Settings, Securities, Map };

        public static string Normalize(string id) => id == Wholesale ? Shop : id;
        public static PhoneAppDef Get(string id) => All.FirstOrDefault(a => a.Id == Normalize(id));
    }
}
