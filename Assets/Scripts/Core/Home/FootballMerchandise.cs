using System;
using System.Collections.Generic;
using System.Linq;

namespace PCShopSell.Core.Home
{
    public sealed class FootballMerchandise
    {
        public GiftDef Product { get; }
        public long UnitCostCents { get; }
        internal FootballMerchandise(string id, string name, string description, int price, int cost, double weight)
        {
            Product = new GiftDef(id, name, description, price, weight, null);
            UnitCostCents = cost * 100L;
        }

        public static IReadOnlyList<FootballMerchandise> All { get; } = Array.AsReadOnly(new[]
        {
            new FootballMerchandise("football:badge", "俱乐部徽章", "印有本队队徽的纪念别针。", 29, 11, .20),
            new FootballMerchandise("football:scarf", "俱乐部围巾", "用球队配色织成的助威围巾。", 79, 35, .28),
            new FootballMerchandise("football:shirt", "俱乐部队服", "印有本队队徽的球迷款短袖。", 149, 66, .38)
        });
        public static FootballMerchandise Get(string id) => id != null && id.StartsWith("football:", StringComparison.Ordinal)
            ? All.FirstOrDefault(item => item.Product.Id == id) : null;
    }
}
