using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;

namespace PCShopSell.Core.Session
{
    public sealed class FootballPreparation
    {
        public bool League, ClubHome;
        public VenueSponsorship Community;
        public FootballClub Rival;
        public string Venue, Blocker, DelegateBlocker, TeamName;
        public int Round, Booking;
        public string[] Starters, Opponents, Candidates;
        public FootballFormation Formation;
    }

    public sealed partial class GameSession
    {
        public FootballFormation FiveAsideFormation { get; private set; } = FootballFormation.Diamond;
        public string FiveAsideTeamName { get; private set; }
        public bool FiveAsideUsesClubKit { get; private set; }
        private ClubHomeMatch _playingClubHome;
        private bool _delegatedFootball;

        public FootballPreparation PrepareFootball(bool league = false, VenueSponsorship community = null,
            FootballClub rival = null, bool clubHome = false)
        {
            var club = MyFootballClub;
            var booking = clubHome ? club?.Booking : null;
            var season = league ? Season(LeagueSport.Football, Clock.Today.Year) : null;
            var round = season?.Next(Clock.Today.TotalDays);
            if (league) rival = round == null ? null : FootballClubs.Find(round.Rival);
            if (clubHome) rival = booking == null ? null : FootballClubs.Find(booking.Rival);
            var casual = !league && !clubHome ? FiveAsideFriendlyLineup(community, rival) : Array.Empty<string>();
            var opponents = rival?.Lineup.ToArray() ?? casual.Skip(5).ToArray();
            bool organized = clubHome || league && club != null;
            var candidateIds = organized ? club?.Players ?? Array.Empty<string>() : league
                    ? (season.Squad ?? SportSeason.DefaultFootballSquad()).Concat(ClubRecruitPool)
                    : casual.Take(5).Concat(ClubRecruitPool);
            var available = candidateIds.Where(id => id != FiveAsidePlayerId && !opponents.Contains(id)
                && CityPerson(id) is { Age: >= 18 } && Workshop.Usable(id)).Distinct().ToArray();
            string[] initial;
            if (organized) initial = club?.Starters.ToArray() ?? new string[5];
            else if (league) initial = (season.Squad ?? SportSeason.DefaultFootballSquad()).Take(5).ToArray();
            else initial = casual.Take(5).ToArray();
            Array.Resize(ref initial, 5);
            for (int i = 0; i < initial.Length; i++)
            {
                if (i != 0 && initial[i] == FiveAsidePlayerId) continue;
                if (!string.IsNullOrEmpty(initial[i]) && available.Contains(initial[i]) &&
                    Array.IndexOf(initial, initial[i]) == i) continue;
                initial[i] = available.FirstOrDefault(id => !initial.Contains(id));
            }
            string blocker = clubHome ? ClubHomeMatchBlocker(booking)
                : league ? LeagueFootballBlocker() : FiveAsideBlocker(community);
            if (blocker == null && !clubHome && !league && rival != null && CurrentPlace?.Id != rival.HomeVenue)
                blocker = "请先到俱乐部主场";
            if (blocker == null && opponents.Length != 5) blocker = "这场球还没凑齐人。";
            string delegateBlocker = blocker;
            if (clubHome) delegateBlocker = ClubHomeMatchBlocker(booking, remote: true);
            else if (league && club != null)
                delegateBlocker = LeagueBlocker(season, round, remote: true) ?? FootballAtVenueBlocker(City.GetPlace(round.Venue));
            if (delegateBlocker == null && opponents.Length != 5) delegateBlocker = "这场球还没凑齐人。";
            return new FootballPreparation
            {
                League = league, Community = community, Rival = rival, ClubHome = clubHome,
                Venue = clubHome ? booking?.Venue : league ? round?.Venue : CurrentPlace?.Id,
                Round = round?.Number ?? 0, Booking = booking?.Number ?? 0, Blocker = blocker, DelegateBlocker = delegateBlocker,
                Formation = organized ? club?.Formation ?? FootballFormation.Diamond : FootballFormation.Diamond,
                TeamName = organized ? club?.Name : season?.Names[0] ?? "青队",
                Opponents = opponents, Candidates = available, Starters = initial
            };
        }

        private string ClubHomeMatchBlocker(ClubHomeMatch booking, bool remote = false)
        {
            if (booking == null) return "请先预约一场主场赛";
            long now = Clock.Now.TotalMinutes;
            if (now < booking.Starts) return "还没到开赛时间";
            if (now > booking.Starts + 60) return "本场预约已过期";
            if (!remote && CurrentPlace?.Id != booking.Venue) return "请先到俱乐部主场";
            if (!City.HasPlace(booking.Venue)) return "请先到俱乐部主场";
            return FootballAtVenueBlocker(City.GetPlace(booking.Venue));
        }

        public string FootballSelectionBlocker(FootballPreparation setup, string[] lineup, bool delegated)
        {
            if (setup == null) return "当前没有正式比赛";
            string blocked = delegated ? setup.DelegateBlocker : setup.Blocker;
            if (blocked != null) return blocked;
            if (lineup?.Length != 5 || lineup.Any(string.IsNullOrEmpty) || lineup.Distinct().Count() != 5)
                return "请排出五位不同的首发球员";
            if (delegated && lineup.Contains(FiveAsidePlayerId)) return "委托比赛需要五位 NPC 首发";
            if (lineup.Any(id => id != FiveAsidePlayerId && !setup.Candidates.Contains(id)))
                return "首发中有球员无法参加本场比赛";
            if (setup.ClubHome && !Ledger.CanAfford(Money.FromYuan(FootballVenueRent(setup.Venue)
                + FootballAppearanceYuan * lineup.Count(id => id != FiveAsidePlayerId)))) return "现金不足。";
            return null;
        }

        public bool BeginPreparedFootball(FootballPreparation request, string[] lineup, FootballFormation formation, bool delegated)
        {
            if (request == null || !FootballFormations.All.Contains(formation)) return false;
            var setup = PrepareFootball(request.League, request.Community, request.Rival, request.ClubHome);
            if (request.Venue != setup.Venue || request.Round != setup.Round || request.Booking != setup.Booking)
                return Fail("赛程已变动，请重新打开赛前面板");
            if (FootballSelectionBlocker(setup, lineup, delegated) is string why) return Fail(why);
            if (setup.League) BeginLeagueRound(LeagueSport.Football);
            StartFiveAsideLineup(lineup.Concat(setup.Opponents).ToArray(), setup.Community, setup.Rival);
            FiveAsideFormation = formation;
            FiveAsideTeamName = setup.TeamName;
            FiveAsideUsesClubKit = setup.ClubHome || setup.League && MyFootballClub != null;
            _playingClubHome = setup.ClubHome ? MyFootballClub.Booking.Copy() : null;
            _delegatedFootball = delegated;
            if (delegated) SimulatePreparedFootball();
            return true;
        }

        private void SimulatePreparedFootball()
        {
            var players = FiveAsideLineup.Select(FootballPlayerProfile.For).ToArray();
            var scorerGoals = new int[players.Length];
            var random = new System.Random(ConversationSeed($"{FiveAsideOpponent?.Team}:{Clock.Today.TotalDays}:"
                + (_playingRound?.Number ?? _playingClubHome?.Number ?? 0)));
            FootballFormation Shape(int team) => team == 0 ? FiveAsideFormation : FootballFormation.Diamond;
            for (int team = 0; team < 2; team++)
            {
                int attack = team * 5, defense = (1 - team) * 5;
                var shape = Shape(team);
                var otherShape = Shape(1 - team);
                double quality = Enumerable.Range(1, 4).Average(slot =>
                    (players[attack + slot].Attack + players[attack + slot].Fit(FootballFormations.Role(shape, slot))) / 2);
                double resistance = Enumerable.Range(1, 4).Average(slot =>
                    players[defense + slot].Defend * (FootballFormations.Role(otherShape, slot) == "后卫" ? 1.06 : .94)) * .54
                    + players[defense].Keeping * .46;
                double scoring = Math.Clamp(.20 + (quality - resistance) * .007 + (shape == FootballFormation.Box ? .018 : 0)
                    + (team == 0 && _playingClubHome != null ? .025 : 0), .06, .42);
                var scorers = shape == FootballFormation.Box ? new[] { 1, 2, 2, 3, 4, 4 } : new[] { 1, 2, 2, 2, 3, 4 };
                for (int chance = 0; chance < 9; chance++)
                {
                    int shooter = attack + scorers[random.Next(scorers.Length)];
                    if (random.NextDouble() < scoring * Math.Clamp(players[shooter].Shooting / 60.0, .65, 1.35))
                        scorerGoals[shooter]++;
                }
            }
            LastDelegatedFootballScore = (scorerGoals.Take(5).Sum(), scorerGoals.Skip(5).Sum());
            EndFiveAside(30, LastDelegatedFootballScore.Home, LastDelegatedFootballScore.Away, false, scorerGoals);
        }

        public (int Home, int Away) LastDelegatedFootballScore { get; private set; }

        private void SettleFootballClubMatch(string[] lineup, int goals, int conceded, bool retired, bool league)
        {
            var club = MyFootballClub;
            var booking = _playingClubHome;
            if (club == null || booking == null && !(league && FiveAsideUsesClubKit)) return;
            var report = new ClubMatchReport
            {
                Number = booking?.Number ?? _playingRound.Number, Rival = FiveAsideOpponent?.Team ?? 0,
                Starts = Clock.Now.TotalMinutes, Venue = booking?.Venue ?? _playingRound.Venue,
                Goals = goals, Conceded = conceded, Delegated = _delegatedFootball, Retired = retired, League = league,
                LeagueYear = league ? _playingSeason.Year : 0, Formation = FiveAsideFormation,
                Lineup = lineup.Take(5).ToArray()
            };
            if (booking != null)
            {
                int tier = DistrictTierOf(City.GetPlace(booking.Venue));
                int previousMeetings = club.Reports.Count(past => !past.League && past.Rival == booking.Rival &&
                    report.Starts - past.Starts < 14 * 1440);
                var opponent = FootballClubs.Find(booking.Rival);
                bool derby = opponent.HomeVenue == booking.Venue;
                var random = new System.Random(ConversationSeed(club.Name + booking.Number + ":" + booking.Starts));
                report.Attendance = Math.Clamp(10 + club.Fans / 3 + tier * 7 + (derby ? 8 : 0)
                    - previousMeetings * 4 + random.Next(0, 8), 3, FootballVenueCapacity(booking.Venue));
                report.NewFans = retired ? 0 : Math.Max(1, report.Attendance / 12 + (goals > conceded ? 3 : 1));
                club.Fans = Math.Min(9999, club.Fans + report.NewFans);
                report.RentCents = FootballVenueRent(booking.Venue) * 100L;
                report.AppearanceCents = lineup.Take(5).Count(id => id != FiveAsidePlayerId) * FootballAppearanceYuan * 100L;
                string source = "football-home:" + booking.Number;
                Ledger.ForceDebit(Clock.Today, "足球场租", Money.FromCents(report.RentCents), club.Name, ClubLedger(source + ":rent", "场租"));
                if (report.AppearanceCents > 0)
                    Ledger.ForceDebit(Clock.Today, "足球出场补贴", Money.FromCents(report.AppearanceCents), club.Name,
                        ClubLedger(source + ":appearance", "出场补贴"));
                report.Sales = SettleFootballStall(club, booking, report.Attendance, source, random);
                club.Booking = null;
            }
            else if (!retired)
            {
                report.NewFans = goals > conceded ? 5 : goals == conceded ? 3 : 1;
                club.Fans = Math.Min(9999, club.Fans + report.NewFans);
            }
            club.Reports = club.Reports.Append(report).ToArray();
            LastFootballClubReport = report;
        }

        private ClubMerchandiseSale[] SettleFootballStall(PlayerFootballClub club, ClubHomeMatch booking, int attendance, string source, System.Random random)
        {
            var sales = FootballMerchandise.All.Select((item, i) => new ClubMerchandiseSale
            {
                ProductId = item.Product.Id, Allocated = Math.Min(booking.StallStock[i], FootballMerchandiseCount(item.Product.Id))
            }).ToArray();
            for (int visitor = 0; visitor < attendance; visitor++)
            {
                if (random.NextDouble() >= Math.Min(.67, .38 + club.Fans / 420.0)) continue;
                int choice = random.Next(10);
                int index = choice < 5 ? 0 : choice < 8 ? 1 : 2;
                var sale = sales[index];
                if (sale.Sold >= sale.Allocated) continue;
                double value = FootballMerchandise.All[index].Product.Price.Yuan / club.StadiumPrices[index];
                if (random.NextDouble() > Math.Min(1, value * value)) continue;
                sale.Sold++;
            }
            for (int i = 0; i < sales.Length; i++)
            {
                var sale = sales[i];
                if (sale.Sold <= 0) continue;
                _footballClubStock.TryRemoveGoods(sale.ProductId, sale.Sold);
                var product = FootballMerchandise.All[i];
                sale.RevenueCents = club.StadiumPrices[i] * 100L * sale.Sold;
                sale.CostCents = product.UnitCostCents * sale.Sold;
                Ledger.Credit(Clock.Today, "球场周边销售", Money.FromCents(sale.RevenueCents), product.Product.Name,
                    ClubLedger(source + ":" + sale.ProductId, "销售").Product(sale.ProductId, sale.Sold, product.UnitCostCents));
            }
            return sales;
        }
    }
}
