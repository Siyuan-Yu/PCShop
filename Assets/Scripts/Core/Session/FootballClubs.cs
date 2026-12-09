using System;
using System.Collections.Generic;
using System.Linq;

namespace PCShopSell.Core.Session
{
    public sealed class FootballClub
    {
        public int Team { get; }
        public string Name { get; }
        public string HomeVenue { get; }
        public int Crest { get; }
        public string KitColor { get; }
        public IReadOnlyList<string> Lineup { get; }

        internal FootballClub(int team, string name, string home, int crest, string kit, params string[] residents)
        {
            Team = team;
            Name = name;
            HomeVenue = home;
            Crest = crest;
            KitColor = kit;
            Lineup = Array.AsReadOnly(residents.Select(id => "resident_" + id).ToArray());
        }
    }

    public static class FootballClubs
    {
        // League team indices belong to saved results and scorer slots. Keep them stable.
        public static readonly IReadOnlyList<FootballClub> All = Array.AsReadOnly(new FootballClub[]
        {
            new(1, "水塔街联", CityLifeCatalog.OldTowerFootballVenue, 1, "BD493D", "baiming", "peiran", "fuzhi", "dongyu", "luqiao"),
            new(2, "桥东工友队", CityLifeCatalog.FiveAsideVenueId, 2, "4C61AE", "luwei", "yeli", "xuwei", "zhouran", "yinhe"),
            new(3, "东街早市队", CityLifeCatalog.FiveAsideVenueId, 3, "824FA4", "yuanan", "hexin", "gaobo", "penglan", "dengyue"),
            new(4, "林荫体育会", CityLifeCatalog.ParkFootballVenue, 4, "47783B", "zhaoyu", "taoran", "mengqiu", "wuyou", "hanzheng"),
            new(5, "湖岸摆渡队", CityLifeCatalog.ParkFootballVenue, 5, "A65D26", "rongke", "xiaqing", "wenbo", "siyu", "jiangning"),
            new(6, "青竹巷队", CityLifeCatalog.ParkFootballVenue, 18, "49774B", "sujun", "qiufeng", "chenxia", "guwen", "linhe"),
            new(7, "钟楼校友队", CityLifeCatalog.GardenFootballVenue, 19, "8B4A3A", "shiyang", "jiyun", "luoya", "caihong", "luchen"),
            new(8, "云庭青年队", CityLifeCatalog.GardenFootballVenue, 20, "394D80", "songan", "xuweilin", "yucheng", "duma", "leiming"),
            new(9, "南巷街坊队", CityLifeCatalog.OldTowerFootballVenue, 21, "D79B41", "fanglu", "ningxi", "pancheng", "zhengke", "lanxin")
        });
        public static FootballClub Find(int team) => team > 0 && team <= All.Count ? All[team - 1] : null;
        private static readonly Dictionary<string, FootballClub> PlayerClubs = All
            .SelectMany(club => club.Lineup.Select(person => (Person: person, Club: club)))
            .ToDictionary(entry => entry.Person, entry => entry.Club, StringComparer.Ordinal);
        public static FootballClub OfPlayer(string person) =>
            person != null && PlayerClubs.TryGetValue(person, out var club) ? club : null;
    }
}
