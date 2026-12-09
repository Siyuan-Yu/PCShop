using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Session
{
    public enum LeagueSport { Football, Racing }

    [Serializable]
    public sealed class LeagueRound
    {
        public int StartDay, Number;
        public string Venue;
        // Goals or classified finishing places by team. Place zero means DNS/DNF.
        public int[] Scores;
        // Five player slots per club, in the same order as the match lineup.
        public int[] ScorerGoals;
        public string[] HomeLineup;
        public bool Missed, Retired;
        public int FieldSize;
        public bool Complete => Scores != null && FieldSize > 0 && Scores.Length == FieldSize;
        public int EndDay => StartDay + 6;
        public int Rival => (Number - 1) % (FieldSize - 1) + 1;
        public int Opponent(int team)
        {
            if (team == 0) return Rival;
            if (team == Rival) return 0;
            int cycle = FieldSize - 1;
            return 1 + (2 * (Rival - 1) - (team - 1) + 2 * cycle) % cycle;
        }
        internal LeagueRound Copy()
        {
            var copy = (LeagueRound)MemberwiseClone();
            copy.Scores = Scores?.ToArray();
            copy.ScorerGoals = ScorerGoals?.ToArray();
            copy.HomeLineup = HomeLineup?.ToArray();
            return copy;
        }
    }

    public sealed class LeagueRow
    {
        public int Team, Points, Played, Won, Drawn, Lost, For, Against;
        public int[] Places;
    }

    [Serializable]
    public sealed class SportSeason
    {
        public const int FootballTeams = 10, RacingDrivers = 20;
        public int Teams => Names.Length;
        public int PlayerCrest = -1;
        public int Crest(int team) => !Football ? -1
            : team == 0 ? (ValidPlayerCrest(PlayerCrest) ? PlayerCrest : 0) : team < 6 ? team : 18 + team - 6;
        public bool ValidPlayerCrest(int crest) => Football && (crest == 0 || crest >= 12 && crest <= 17);
        public static readonly string[] DriverIds = CityLifeCatalog.RacingEnthusiasts.Take(RacingDrivers - 1).ToArray();
        public LeagueSport Sport;
        public int Year;
        public bool Joined, CelebrationSeen;
        public string[] Names, Squad;
        public LeagueRound[] Rounds;
        public string LastCar;
        public bool Football => Sport == LeagueSport.Football;
        public bool Finished => Rounds.All(r => r.Complete);
        public string Title => Football ? "青湾五人制联赛" : "青湾赛车锦标赛";
        private static readonly string[] FootballClubNames = {
            "青湾联队", "水塔街联", "桥东工友队", "东街早市队", "林荫体育会",
            "湖岸摆渡队", "青竹巷队", "钟楼校友队", "云庭青年队", "南巷街坊队"
        };

        private static readonly string[][] FootballRivals = {
            new[] { "baiming", "peiran", "fuzhi", "dongyu", "luqiao" },
            new[] { "luwei", "yeli", "xuwei", "zhouran", "yinhe" },
            new[] { "yuanan", "hexin", "gaobo", "penglan", "dengyue" },
            new[] { "zhaoyu", "taoran", "mengqiu", "wuyou", "hanzheng" },
            new[] { "rongke", "xiaqing", "wenbo", "siyu", "jiangning" },
            new[] { "sujun", "qiufeng", "chenxia", "guwen", "linhe" },
            new[] { "shiyang", "jiyun", "luoya", "caihong", "luchen" },
            new[] { "songan", "xuweilin", "yucheng", "duma", "leiming" },
            new[] { "fanglu", "ningxi", "pancheng", "zhengke", "lanxin" }
        };
        public static string RivalPlayer(int rival, int slot) => "resident_" + FootballRivals[rival - 1][slot];
        public static string[] DefaultFootballSquad() =>
            new[] { "life_coach", "res_coder", "keeper_phone", "res_flower", "life_golfer" };
        private static readonly int[] RaceMonths = { 2, 3, 5, 6, 8, 9, 11, 12 };
        private static readonly int[] RacePoints = { 0, 25, 18, 15, 12, 10, 8, 6, 4, 2, 1 };
        private static int FirstMonday(int year, int month)
        {
            var first = GameDate.FromYmd(year, month, 1);
            return first.TotalDays + (7 - (int)first.Weekday) % 7;
        }
        public static bool RacingWeek(GameDate date) => Array.IndexOf(RaceMonths, date.Month) >= 0
            && date.TotalDays >= FirstMonday(date.Year, date.Month) + 14 && date.TotalDays <= FirstMonday(date.Year, date.Month) + 20;

        public static SportSeason Create(int year, LeagueSport sport, string playerName = null)
        {
            bool football = sport == LeagueSport.Football;
            var season = new SportSeason {
                Year = year, Sport = sport,
                Names = football ? FootballClubNames.ToArray() : DriverNames(playerName),
                Squad = football ? DefaultFootballSquad() : Array.Empty<string>()
            };
            // Race weeks use the third Monday. Football uses first Mondays and selected second Mondays.
            var starts = football ? Enumerable.Range(3, 10).SelectMany(month => month <= 10
                ? new[] { FirstMonday(year, month), FirstMonday(year, month) + 7 }
                : new[] { FirstMonday(year, month) }) : RaceMonths.Select(month => FirstMonday(year, month) + 14);
            season.Rounds = starts.Select((day, index) => new LeagueRound {
                Number = index + 1, FieldSize = season.Teams, StartDay = day,
                Venue = football ? CityLifeCatalog.FiveAsideVenueId : RaceTracks.All[index % RaceTracks.All.Length].Id
            }).ToArray();
            return season;
        }

        private static string[] DriverNames(string playerName) =>
            new[] { playerName ?? new PlayerIdentity().Name }.Concat(DriverIds.Select((id, index) =>
                CityLifeCatalog.Person(id)?.Name ?? $"车手 {index + 2:00}")).ToArray();

        internal void RefreshCompetitorNames(string playerName)
        {
            if (!Football)
            {
                Names = DriverNames(playerName);
                PlayerCrest = -1;
                return;
            }
            for (int i = 1; i < Names.Length && i < FootballClubNames.Length; i++)
                Names[i] = FootballClubNames[i];
        }

        internal SportSeason Copy()
        {
            var copy = (SportSeason)MemberwiseClone();
            copy.Names = Names.ToArray(); copy.Squad = Squad?.ToArray() ?? Array.Empty<string>();
            copy.Rounds = Rounds.Select(r => r.Copy()).ToArray();
            foreach (var round in copy.Rounds) round.FieldSize = copy.Teams;
            return copy;
        }
        public LeagueRound Next(int day) => Rounds.FirstOrDefault(r => !r.Complete && r.EndDay >= day);
        public int Points(LeagueRound r, int team)
        {
            if (!Football) return r.Scores[team] < RacePoints.Length ? RacePoints[r.Scores[team]] : 0;
            int difference = r.Scores[team] - r.Scores[r.Opponent(team)];
            return difference > 0 ? 3 : difference == 0 ? 1 : 0;
        }
        public LeagueRow[] Table()
        {
            var rows = Enumerable.Range(0, Teams).Select(team => new LeagueRow { Team = team, Places = new int[Teams] }).ToArray();
            foreach (var r in Rounds.Where(r => r.Complete))
            foreach (var row in rows)
            {
                int i = row.Team;
                row.Points += Points(r, i);
                if (Football)
                {
                    row.Played++; row.For += r.Scores[i]; row.Against += r.Scores[r.Opponent(i)];
                    switch (Points(r, i)) { case 3: row.Won++; break; case 1: row.Drawn++; break; default: row.Lost++; break; }
                }
                else if (r.Scores[i] > 0) { row.Played++; row.Places[r.Scores[i] - 1]++; }
            }
            var order = rows.OrderByDescending(row => row.Points);
            if (Football) order = order.ThenByDescending(row => row.For - row.Against).ThenByDescending(row => row.For);
            else for (int p = 0; p < Teams; p++) { int place = p; order = order.ThenByDescending(row => row.Places[place]); }
            foreach (var r in Rounds.Reverse().Where(r => r.Complete))
                order = order.ThenByDescending(row => Points(r, row.Team));
            return order.ThenBy(row => (row.Team + Year) % Teams).ToArray();
        }

        public (int Team, string PersonId, int Goals)[] Scorers()
        {
            if (!Football) return Array.Empty<(int, string, int)>();
            int slots = Teams * 5;
            var totals = new Dictionary<(int Team, string PersonId), (int Goals, int Slot)>();
            foreach (var round in Rounds.Where(r => r.Complete && r.ScorerGoals?.Length == slots))
            {
                var home = round.HomeLineup?.Length == 5 ? round.HomeLineup : Squad;
                for (int i = 0; i < slots; i++)
                {
                    int goals = round.ScorerGoals[i];
                    if (goals <= 0) continue;
                    int team = i / 5;
                    string person = team > 0 ? RivalPlayer(team, i % 5) : i < (home?.Length ?? 0) ? home[i] : null;
                    if (string.IsNullOrEmpty(person)) continue;
                    var key = (team, person);
                    totals[key] = totals.TryGetValue(key, out var total)
                        ? (total.Goals + goals, Math.Min(total.Slot, i)) : (goals, i);
                }
            }
            return totals.OrderByDescending(entry => entry.Value.Goals)
                .ThenBy(entry => entry.Value.Slot)
                .ThenBy(entry => entry.Key.PersonId, StringComparer.Ordinal)
                .Select(entry => (entry.Key.Team, entry.Key.PersonId, entry.Value.Goals))
                .ToArray();
        }

        public string Preview(LeagueRound round)
        {
            if (!Football) return RaceTracks.Get(round.Venue).Name;
            string title = Names[0] + " 对 " + Names[round.Rival];
            if (round.Number >= Teams && Rounds[round.Number - Teams].Complete)
            {
                var first = Rounds[round.Number - Teams];
                title += $"　首回合 {first.Scores[0]}∶{first.Scores[first.Rival]}";
            }
            if (round.Number == Rounds.Length && !round.Complete && Rounds.Take(round.Number - 1).All(r => r.Complete))
            {
                var table = Table();
                int points = table.First(x => x.Team == 0).Points;
                if (table.Where(x => x.Team != 0).All(x => points + 1 > x.Points + (x.Team == round.Rival ? 1 : 3)))
                    title += "　打平即可夺冠";
            }
            return title;
        }
        public string Result(LeagueRound r) => ResultCopy(r)?.ToString() ?? "";

        public FormattableString ResultCopy(LeagueRound r)
        {
            if (!r.Complete) return null;
            if (Football)
                return r.Missed || r.Retired ? (FormattableString)$"{r.Scores[0]}∶{r.Scores[r.Rival]} 弃赛" : $"{r.Scores[0]}∶{r.Scores[r.Rival]}";
            return r.Missed ? (FormattableString)$"缺席" : r.Retired ? (FormattableString)$"退赛" : $"第 {r.Scores[0]} 名";
        }
        internal void Settle(LeagueRound r, int home, int away, int[] places, bool missed, bool retired, int[] scorerGoals = null)
        {
            if (r.Complete) return;
            var random = new System.Random(unchecked(Year * 739 + r.Number * 137 + (int)Sport));
            var scores = new int[Teams];
            if (Football)
            {
                for (int i = 1; i < Teams; i++) scores[i] = random.Next(4);
                scores[0] = missed || retired ? 0 : home;
                scores[r.Rival] = missed || retired ? 3 : away;
                r.ScorerGoals = new int[Teams * 5];
                if (!missed && !retired && scorerGoals?.Length == 10)
                {
                    Array.Copy(scorerGoals, 0, r.ScorerGoals, 0, 5);
                    Array.Copy(scorerGoals, 5, r.ScorerGoals, r.Rival * 5, 5);
                }
                // Other fixtures are simulated. Assign their goals using the same round seed.
                // A forfeit's awarded goals have no individual scorers.
                for (int team = 1; team < Teams; team++)
                {
                    if (team == r.Rival) continue;
                    for (int goal = 0; goal < scores[team]; goal++)
                        r.ScorerGoals[team * 5 + (random.Next(5) == 0 ? 1 : random.Next(2, 5))]++;
                }
            }
            else if (places != null) scores = places;
            else
            {
                var grid = Enumerable.Range(1, Teams - 1).OrderBy(i => random.Next()).ToArray();
                for (int i = 0; i < grid.Length; i++) scores[grid[i]] = i + 1;
            }
            r.Missed = missed; r.Retired = retired; r.Scores = scores;
        }
    }
}
