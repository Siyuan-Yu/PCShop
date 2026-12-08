using System;
using System.Collections.Generic;
using System.Linq;

namespace PCShopSell.Core.Session
{
    public sealed class CompetitionMethod
    {
        public readonly string Id, Name, Description;
        public readonly (int Investment, int Grade)[] Levels;
        public readonly bool Paid;

        public CompetitionMethod(string id, string name, string description, bool paid, params (int, int)[] levels)
        {
            Id = id;
            Name = name;
            Description = description;
            Paid = paid;
            Levels = levels;
        }
    }

    public sealed class CompetitionRule
    {
        public readonly string Id, Title, Channel, Eligibility, Impact, Consequence, Request;
        public readonly int MinDays, MaxDays, Direction;
        public readonly bool StrongImpact;
        public readonly double Strength;
        public readonly int[] Odds;
        public readonly CompetitionMethod[] Methods;

        public CompetitionRule(string id, string title, string channel, string eligibility, int minDays, int maxDays,
            double strength, int direction, bool strongImpact, string impact, string consequence, string request,
            int[] odds, params CompetitionMethod[] methods)
        {
            Id = id;
            Title = title;
            Channel = channel;
            Eligibility = eligibility;
            MinDays = minDays;
            MaxDays = maxDays;
            Strength = strength;
            Direction = direction;
            StrongImpact = strongImpact;
            Impact = impact;
            Consequence = consequence;
            Request = request;
            Odds = odds;
            Methods = methods;
        }
    }

    public static class CityCompetitionRules
    {
        public const int EarliestDay = 14, TwoEventChance = 30, MinimumSpacing = 12, TypeCooldown = 60, TargetCooldown = 45;
        public const int FavoriteActivityBonus = 10, TreatBonus = 5, TreatYuanPerPoint = 30, FriendlyRelation = 60;
        public const int OutingFriendshipGain = 2;
        public const double MitigationCap = .85, FriendlyMitigation = .10;
        public static readonly int[] ReferenceScores = { 40, 60, 75 };
        private static readonly string[] Grades = { "略有缓解", "明显缓解", "显著缓解" };
        public static string GradeName(int grade) => Grades[Math.Max(1, Math.Min(3, grade)) - 1];

        private static CompetitionMethod Own(string id, string name, string description, params (int, int)[] levels) =>
            new CompetitionMethod(id, name, description, false, levels);
        private static CompetitionMethod Pay(string id, string name, string description, params (int, int)[] levels) =>
            new CompetitionMethod(id, name, description, true, levels);

        private static readonly CompetitionMethod Advertising =
            Pay("ads", "广告投入", "在受影响的营业时段投放广告。", (1200, 1), (2600, 2));
        private static readonly CompetitionMethod Stock =
            Own("stock", "提前囤货", "在目标门店备足受影响商品，储备越多，缓解越明显。", (5, 1), (12, 2), (24, 3));
        private static readonly CompetitionMethod Alternative =
            Own("alternative", "建立第二货源", "安排另一家可供同款的货源。", (1, 2));

        public static readonly IReadOnlyList<CompetitionRule> All = new[]
        {
            new CompetitionRule("promotion", "同行促销", "同行", "rival", 7, 14, .12, -1, false, "客流小幅减少",
                "对方把这款商品打九折，附近客流会被分走。", "请他减轻促销力度", new[] { 55, 33, 12 },
                Own("service", "提前加强服务", "现有员工每人日薪永久增加 ¥20，同店只安排一次。", (20, 2)),
                Advertising, Own("feature", "撤下受影响商品的主推", "促销期间将主推转向同店其他商品。", (0, 1)),
                Own("match", "跟价", "促销期间仅对受影响商品限时九折。", (0, 2))),
            new CompetitionRule("opening", "同行开业酬宾", "同行", "rival", 14, 14, .17, -1, false, "客流小幅减少",
                "新店准备开业酬宾，会暂时分走同类门店的顾客。", "请他缩减开业酬宾", new[] { 51, 34, 15 },
                Pay("loyalty", "老客回馈", "给回头客发放门店优惠券。", (550, 1), (1250, 2)),
                Own("launch", "提前上新", "在店里准备其他在售款式，承接开业期间的客流。", (2, 1), (4, 2)), Advertising),
            new CompetitionRule("poach", "同行挖角", "同行", "staff", 7, 7, .30, -1, false, "员工可能流失",
                "对方将在事件当天接触一名员工，之后有七天观察期。", "请他收手", new[] { 57, 29, 14 },
                Own("wage", "主动涨薪", "给受影响的员工提高日薪。", (10, 1), (25, 2), (40, 3)),
                Own("talk", "谈心留人", "在店里听员工说说最近的工作安排。", (0, 1)),
                Pay("bonus", "留任奖金", "给受影响的员工一笔留任奖金。", (250, 1), (650, 2), (1400, 3))),
            new CompetitionRule("quota", "同行扫货", "同行", "rival-supply", 7, 10, 4, -1, false, "每日可购数量减少",
                "对方会提前扫货，受影响的商品每日配额降至 4 件。", "请他留出部分份额", new[] { 48, 36, 16 },
                Stock, Alternative, Pay("premium", "加价抢货", "提前保留配额，事件期间购买该商品需加价。", (360, 1), (900, 2), (1650, 3))),
            new CompetitionRule("reviews", "同行散播差评", "同行", "rival", 7, 7, .65, -1, false, "店铺口碑下降",
                "差评传播会让门店口碑持续下滑。", "请他停止散播差评", new[] { 53, 30, 17 },
                Own("reply", "主动回应", "在店里整理顾客反馈并回应差评。", (0, 1)),
                Own("service", "提前加强服务", "现有员工每人日薪永久增加 ¥20，同店只安排一次。", (20, 2)),
                Pay("pr", "公关与探店", "请人实地体验并发布可信的反馈。", (600, 1), (1400, 2), (2800, 3))),
            new CompetitionRule("terms", "供应商调整起订量", "供应商", "supply", 14, 14, 3, -1, false, "起订量提高",
                "这家供应商会暂时把该商品的常规起订量提高到三倍。", "请他放宽起订量", new[] { 45, 39, 16 },
                Stock, Alternative, Pay("small", "小批量进货", "适用订单可从较低数量起订，批发价另外上浮。", (300, 1), (650, 2), (1200, 3))),
            new CompetitionRule("price", "供应商涨价", "供应商", "supply", 7, 14, .08, 1, false, "进货价小幅推高",
                "这家供应商将调高该商品的进货报价。", "请他压低涨幅", new[] { 40, 40, 20 }, Stock, Alternative),
            new CompetitionRule("shortage", "供应商断供或延期", "供应商", "supply", 3, 7, 1, -1, true, "货源大幅减少",
                "供应商交货延迟，原货源在这几天无法正常供货。", "请他优先留货", new[] { 60, 28, 12 },
                Stock, Alternative, Pay("rush", "加急调货", "从现有供货渠道调货，事件期间适用加急价。", (360, 1), (950, 2), (1750, 3))),
            new CompetitionRule("road", "商圈施工", "商圈", "shop", 7, 14, .28, -1, true, "客流大幅减少",
                "街道施工会影响到店路线，路过顾客会明显减少。", null, null,
                Own("hours", "缩减营业时段", "施工期间缩短每天营业时间，减少低客流时段的排班。", (1, 1), (2, 2)),
                Own("flyers", "发传单", "从周边街道引导顾客绕行到店。", (200, 1)), Advertising),
            new CompetitionRule("rent", "房东涨租", "房东", "lease", 1, 7, .12, 1, false, "周租小幅上调",
                "房东准备从下一次周租起提高这间商铺的租金。", "请她压低租金涨幅", new[] { 46, 32, 22 },
                Own("renew", "提前续约长租", "预付四周租金，前几周沿用原租金。", (4, 3)))
        };

        public static CompetitionRule Get(string id) => All.FirstOrDefault(rule => rule.Id == id);
        public static double MitigationFor(int grade) => grade * .25;
    }
}
