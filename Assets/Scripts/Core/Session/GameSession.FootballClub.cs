using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Session
{
    [Serializable]
    public sealed class ClubHomeMatch
    {
        public int Number, Rival;
        public long Starts;
        public string Venue;
        public int[] StallStock = new int[FootballMerchandise.All.Count];
        internal ClubHomeMatch Copy()
        {
            var copy = (ClubHomeMatch)MemberwiseClone();
            copy.StallStock = StallStock.ToArray();
            return copy;
        }
    }

    [Serializable]
    public sealed class ClubMerchandiseSale
    {
        public string ProductId;
        public int Allocated, Sold;
        public long RevenueCents, CostCents;
        internal ClubMerchandiseSale Copy() => (ClubMerchandiseSale)MemberwiseClone();
    }

    [Serializable]
    public sealed class ClubMatchReport
    {
        public int Number, Rival, Goals, Conceded, Attendance, NewFans, LeagueYear, LeaguePoints, LeagueRank;
        public long Starts, RentCents, AppearanceCents;
        public string Venue;
        public bool Delegated, Retired, League;
        public FootballFormation Formation;
        public string[] Lineup;
        public ClubMerchandiseSale[] Sales = Array.Empty<ClubMerchandiseSale>();

        public long RevenueCents => Sales.Sum(sale => sale.RevenueCents);
        public long CostOfSalesCents => Sales.Sum(sale => sale.CostCents);
        public long CashNetCents => RevenueCents - RentCents - AppearanceCents;
        public long ProfitCents => CashNetCents - CostOfSalesCents;
        internal ClubMatchReport Copy()
        {
            var copy = (ClubMatchReport)MemberwiseClone();
            copy.Lineup = Lineup.ToArray();
            copy.Sales = Sales.Select(sale => sale.Copy()).ToArray();
            return copy;
        }
    }

    [Serializable]
    public sealed class PlayerFootballClub
    {
        public string Name, HomeVenue;
        public int Crest, Kit, Fans = 18, NextNumber = 1;
        public string[] Players = Array.Empty<string>();
        public string[] Starters = new string[5];
        public FootballFormation Formation = FootballFormation.Diamond;
        public int[] StadiumPrices = FootballMerchandise.All.Select(item => (int)item.Product.Price.Yuan).ToArray();
        public ClubHomeMatch Booking;
        public ClubMatchReport[] Reports = Array.Empty<ClubMatchReport>();
        internal PlayerFootballClub Copy()
        {
            var copy = (PlayerFootballClub)MemberwiseClone();
            copy.Players = Players.ToArray();
            copy.Starters = Starters.ToArray();
            copy.StadiumPrices = StadiumPrices.ToArray();
            copy.Booking = Booking?.Copy();
            copy.Reports = Reports.Select(report => report.Copy()).ToArray();
            return copy;
        }
    }

    public sealed partial class SaveData
    {
        public PlayerFootballClub playerFootballClub;
        public int[] footballClubStock;
    }

    public sealed partial class GameSession
    {
        public const int FootballRosterLimit = 10;
        public const int FootballAppearanceYuan = 30;
        public static IReadOnlyList<string> FootballKitColors { get; } =
            Array.AsReadOnly(new[] { "167F88", "954346", "4C659C", "6B753E" });
        private const string ClubActivity = "football-club";
        private static readonly int[] FootballPitchRent = { 160, 260, 420, 650 };
        private static readonly int[] FootballPitchCapacity = { 48, 72, 108, 156 };
        private static readonly string[] ClubRecruitPool =
        {
            "life_coach", "res_coder", "keeper_phone", "res_flower", "life_golfer", "life_qiao", "resident_quyuan",
            "resident_maoning", "keeper_agent", "li", "lin", "zhou", "life_ming", "life_ning"
        };
        private readonly Stock _footballClubStock = new(80);
        public PlayerFootballClub MyFootballClub { get; private set; }
        public ClubMatchReport LastFootballClubReport { get; private set; }
        public IEnumerable<OwnedShop> FootballMerchandiseShops => MyShops.Where(shop => !IsDedicatedVenue(shop.Place)
            && shop.RetailKind is not ("restaurant" or "secondhand") && ShopAuthorityBlocker(shop) == null);
        public int FootballMerchandiseCount(string id) => _footballClubStock.GoodsCount(id);
        public IEnumerable<string> FootballFreeAgents => ClubRecruitPool.Where(id => CityPerson(id) is { Age: >= 18 }
            && Workshop.Usable(id) && FootballClubs.OfPlayer(id) == null && !(MyFootballClub?.Players.Contains(id) ?? false));
        public int FootballVenueRent(string venueId) => City.HasPlace(venueId) ? FootballPitchRent[DistrictTierOf(City.GetPlace(venueId))] : 0;
        public int FootballVenueCapacity(string venueId) => City.HasPlace(venueId) ? FootballPitchCapacity[DistrictTierOf(City.GetPlace(venueId))] : 0;

        public static string FootballTeamNameBlocker(string name)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name)) return "请输入队名";
            if (name.Length > 8) return "队名最多 8 个字";
            if (name.Any(c => char.IsControl(c) || c is '<' or '>')) return "队名不能包含尖括号或控制字符";
            return FootballClubs.All.Any(club => string.Equals(club.Name, name, StringComparison.OrdinalIgnoreCase))
                ? "这个队名已被其他球队使用，请换一个" : null;
        }

        public bool FoundFootballClub(string name, string venue, int crest, int kit)
        {
            if (MyFootballClub != null || IsGameOver) return false;
            if (FootballTeamNameBlocker(name) is string why) return Fail(why);
            name = name.Trim();
            if (!CityLifeCatalog.IsFiveAsideVenue(venue) || !City.HasPlace(venue) || DistrictAccessBlocker(City.GetPlace(venue)) != null)
                return Fail("请选择已开放的主场");
            var current = Season(LeagueSport.Football, Clock.Today.Year);
            MyFootballClub = new PlayerFootballClub
            {
                Name = name, HomeVenue = venue, Crest = current.ValidPlayerCrest(crest) ? crest : 0,
                Kit = Math.Clamp(kit, 0, 3)
            };
            if (current.Joined)
            {
                current.Names[0] = name;
                current.PlayerCrest = MyFootballClub.Crest;
            }
            return true;
        }

        public bool RenameFootballClub(string name)
        {
            if (MyFootballClub == null || IsGameOver) return false;
            if (FootballTeamNameBlocker(name) is string why) return Fail(why);
            MyFootballClub.Name = name.Trim();
            var current = _sportSeasons.Find(season => season.Football && season.Year == Clock.Today.Year && season.Joined && !season.Finished);
            if (current != null) current.Names[0] = MyFootballClub.Name;
            return true;
        }

        public bool SignFootballPlayer(string id)
        {
            var club = MyFootballClub;
            if (club == null || FiveAsideInProgress || club.Players.Length >= FootballRosterLimit || !FootballFreeAgents.Contains(id)) return false;
            club.Players = club.Players.Append(id).ToArray();
            int vacant = Array.FindIndex(club.Starters, string.IsNullOrEmpty);
            if (vacant >= 0) club.Starters[vacant] = id;
            return true;
        }

        public bool ReleaseFootballPlayer(string id)
        {
            var club = MyFootballClub;
            if (club == null || FiveAsideInProgress || !club.Players.Contains(id)) return false;
            club.Players = club.Players.Where(player => player != id).ToArray();
            int slot = Array.IndexOf(club.Starters, id);
            if (slot >= 0) club.Starters[slot] = null;
            return true;
        }

        public static void PlaceFootballStarter(string[] lineup, int slot, string id)
        {
            if (lineup?.Length != 5 || (uint)slot >= 5) return;
            int existing = Array.IndexOf(lineup, id);
            if (!string.IsNullOrEmpty(id) && existing >= 0 && existing != slot) lineup[existing] = lineup[slot];
            lineup[slot] = id;
        }

        public bool SetFootballClubLineup(string[] lineup, FootballFormation formation)
        {
            var club = MyFootballClub;
            if (club == null || lineup?.Length != 5 || !FootballFormations.All.Contains(formation)) return false;
            var signed = lineup.Where(id => !string.IsNullOrEmpty(id)).ToArray();
            if (signed.Length != signed.Distinct().Count() || signed.Any(id => !club.Players.Contains(id))) return false;
            club.Starters = lineup.ToArray();
            club.Formation = formation;
            return true;
        }

        public string FootballBookingBlocker(long start)
        {
            var club = MyFootballClub;
            if (club == null || IsGameOver || FiveAsideInProgress) return "请先成立俱乐部";
            if (club.Booking != null && Clock.Now.TotalMinutes <= club.Booking.Starts + 60) return "已有一场主场预约";
            if (start < Clock.Now.TotalMinutes || start > Clock.Now.TotalMinutes + 7 * 1440) return "请选择未来七天内的开球时间";
            var previous = club.Reports.LastOrDefault(report => !report.League);
            if (previous != null && start / 1440 <= previous.Starts / 1440) return "今天已经办过一场主场赛";
            return City.HasPlace(club.HomeVenue) && CityVenueFits(City.GetPlace(club.HomeVenue), start, 30)
                ? null : "请选择球场开放的时段";
        }

        public bool BookFootballHomeMatch(int rival, long starts)
        {
            if (FootballClubs.Find(rival) == null) return false;
            if (FootballBookingBlocker(starts) is string why) return Fail(why);
            var club = MyFootballClub;
            club.Booking = new ClubHomeMatch { Number = club.NextNumber++, Rival = rival, Starts = starts, Venue = club.HomeVenue };
            Say("已预约主场友谊赛");
            return true;
        }

        public void CancelFootballHomeMatch()
        {
            if (MyFootballClub != null && !FiveAsideInProgress) MyFootballClub.Booking = null;
        }

        public bool SetFootballStallStock(int product, int units)
        {
            if (MyFootballClub?.Booking == null || FiveAsideInProgress || (uint)product >= FootballMerchandise.All.Count) return false;
            if (units < 0 || units > FootballMerchandiseCount(FootballMerchandise.All[product].Product.Id)) return false;
            MyFootballClub.Booking.StallStock[product] = units;
            return true;
        }

        public bool SetFootballStadiumPrice(int product, int price)
        {
            if (MyFootballClub == null || FiveAsideInProgress || (uint)product >= FootballMerchandise.All.Count) return false;
            int reference = (int)FootballMerchandise.All[product].Product.Price.Yuan;
            if (price < reference / 2 || price > reference * 2) return false;
            MyFootballClub.StadiumPrices[product] = price;
            return true;
        }

        public bool ProduceFootballMerchandise(string id, int units)
        {
            var product = FootballMerchandise.Get(id);
            if (MyFootballClub == null || product == null || units is < 1 or > 100 || FiveAsideInProgress || IsGameOver) return false;
            if (!_footballClubStock.CanAddGoods(id, units)) return Fail("俱乐部后仓空间不足");
            if (!Ledger.TryDebit(Clock.Today, "足球周边制作", Money.FromCents(product.UnitCostCents * units), product.Product.Name,
                ClubLedger(null, "制作").Product(id, units, product.UnitCostCents))) return Fail("现金不足。");
            _footballClubStock.ForceAddGoods(id, units);
            return true;
        }

        public bool TransferFootballMerchandise(string shopId, string id, int units, bool toShop)
        {
            if (MyFootballClub == null || FootballMerchandise.Get(id) == null || units <= 0 || FiveAsideInProgress || IsGameOver) return false;
            var shop = FootballMerchandiseShops.FirstOrDefault(item => item.Place.Id == shopId);
            if (shop == null) return false;
            var source = toShop ? _footballClubStock : shop.Sim.Stock;
            var destination = toShop ? shop.Sim.Stock : _footballClubStock;
            if (source.GoodsCount(id) < units) return Fail("库存不足");
            if (!destination.CanAddGoods(id, units)) return Fail("收货方仓储空间不足");
            if (toShop)
            {
                double incoming = 0;
                WithShop(shop, () => incoming = IncomingShopSpace);
                if (Stock.GoodsSpace(id, units) > destination.FreeSpace - incoming + 1e-9) return Fail("收货方仓储空间不足");
                var booked = MyFootballClub.Booking;
                int product = FootballMerchandise.All.ToList().FindIndex(item => item.Product.Id == id);
                if (booked != null && Clock.Now.TotalMinutes <= booked.Starts + 60 &&
                    source.GoodsCount(id) - units < booked.StallStock[product]) return Fail("这批货已留给球场摊位");
            }
            source.TryRemoveGoods(id, units);
            destination.ForceAddGoods(id, units);
            return true;
        }

        public IEnumerable<LedgerEntry> FootballClubLedger() => Ledger.Entries.Where(entry =>
            entry.Attribution?.ActivityId == ClubActivity || FootballMerchandise.Get(entry.Attribution?.ProductId) != null);

        private static LedgerAttribution ClubLedger(string source, string kind) =>
            new(LedgerBusinessKind.Operating, activityId: ClubActivity, sourceEventId: source, transactionKind: kind);

        private void SaveFootballClub(SaveData data)
        {
            data.playerFootballClub = MyFootballClub?.Copy();
            data.footballClubStock = FootballMerchandise.All.Select(item => FootballMerchandiseCount(item.Product.Id)).ToArray();
        }
        private void LoadFootballClub(SaveData data)
        {
            MyFootballClub = data.playerFootballClub?.Copy();
            if (MyFootballClub == null || data.footballClubStock == null) return;
            for (int i = 0; i < FootballMerchandise.All.Count && i < data.footballClubStock.Length; i++)
                _footballClubStock.ForceAddGoods(FootballMerchandise.All[i].Product.Id, Math.Max(0, data.footballClubStock[i]));
        }
    }
}
