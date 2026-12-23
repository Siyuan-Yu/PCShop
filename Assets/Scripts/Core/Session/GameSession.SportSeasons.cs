using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed partial class SaveData { public SportSeason[] sportSeasons; }

    public sealed partial class GameSession
    {
        private readonly List<SportSeason> _sportSeasons = new();
        private SportSeason _playingSeason;
        private LeagueRound _playingRound;
        public SportSeason PlayingSeason => _playingSeason;
        public LeagueRound PlayingRound => _playingRound;
        public SportSeason PendingChampionship { get; private set; }
        private void NoteChampionship(SportSeason season)
        {
            if (season.Finished && !season.CelebrationSeen && season.Table()[0].Team == 0)
                PendingChampionship = season;
        }
        public void ViewedChampionship(SportSeason season)
        {
            season.CelebrationSeen = true;
            if (PendingChampionship == season)
                PendingChampionship = _sportSeasons.FirstOrDefault(s => !s.CelebrationSeen && s.Finished && s.Table()[0].Team == 0);
        }
        public string LastLeagueReport => LastLeagueReportCopy?.ToString();
        public FormattableString LastLeagueReportCopy { get; private set; }
        public IEnumerable<SportSeason> SeasonHistory(LeagueSport sport) =>
            _sportSeasons.Where(s => s.Sport == sport && s.Finished).OrderByDescending(s => s.Year);
        public SportSeason Season(LeagueSport sport, int year)
        {
            var season = _sportSeasons.Find(s => s.Year == year && s.Sport == sport) ?? SportSeason.Create(year, sport, Identity.Name);
            ArrangeFootballVenues(season);
            return season;
        }

        private void ArrangeFootballVenues(SportSeason season)
        {
            if (!season.Football) return;
            var fallback = FootballVenues.FirstOrDefault(place => DistrictAccessBlocker(place) == null);
            if (fallback == null) return;
            foreach (var round in season.Rounds)
            {
                if (round.Complete || round == _playingRound) continue;
                var preferred = round.Number < season.Teams ? MyFootballClub?.HomeVenue ?? CityLifeCatalog.OldTowerFootballVenue
                    : FootballClubs.Find(round.Rival)?.HomeVenue;
                round.Venue = preferred != null && City.HasPlace(preferred) && DistrictAccessBlocker(City.GetPlace(preferred)) == null
                    ? preferred : fallback.Id;
            }
        }

        public bool JoinLeague(LeagueSport sport, string teamName = null, int crest = -1)
        {
            var season = Season(sport, Clock.Today.Year);
            if (season.Joined || season.Next(Clock.Today.TotalDays) == null) return Fail("本赛季报名已结束");
            if (season.Football && FootballAccessBlocker is string locked) return Fail(locked);
            if (!season.Football && RacingAccessBlocker is string why) return Fail(why);
            if (season.Football)
            {
                var club = MyFootballClub;
                teamName ??= club?.Name;
                if (FootballTeamNameBlocker(teamName) is string nameBlocker) return Fail(nameBlocker);
                teamName = teamName.Trim();
                if (club != null)
                {
                    club.Name = teamName;
                    crest = club.Crest;
                }
                season.PlayerCrest = season.ValidPlayerCrest(crest) ? crest : season.Crest(0);
                season.Names[0] = teamName;
            }
            season.Joined = true;
            _sportSeasons.Add(season);
            SettlePastRounds(season, Clock.Today.TotalDays);
            return true;
        }
        public bool SetLeagueCrest(LeagueSport sport, int crest)
        {
            var season = Season(sport, Clock.Today.Year);
            if (!season.Joined || season.Finished || !season.ValidPlayerCrest(crest)) return false;
            season.PlayerCrest = crest;
            if (MyFootballClub != null) MyFootballClub.Crest = crest;
            return true;
        }
        private void SettlePastRounds(SportSeason s, int day)
        {
            foreach (var r in s.Rounds.Where(r => !r.Complete && r != _playingRound && r.EndDay < day))
            {
                s.Settle(r, 0, 0, null, true, false);
                NoteChampionship(s);
                if (s.Finished)
                {
                    var table = s.Table();
                    AwardSeasonFurniture(s, table);
                    Say(s.Title + "已收官，年度冠军：" + s.Names[table[0].Team]);
                }
            }
        }
        private void AdvanceSportSeasons(long from, long to)
        {
            if (_sportSeasons.Count == 0 || from / 1440 == to / 1440) return;
            int day = (int)(to / 1440);
            foreach (var s in _sportSeasons.Where(s => !s.Finished))
            {
                ArrangeFootballVenues(s);
                SettlePastRounds(s, day);
                var round = s.Next(day);
                if (round?.EndDay == day) Say(s.Title + "本轮今天截止 · " + LeagueHours(round));
            }
        }
        public string LeagueHours(LeagueRound round) => LeagueHoursCopy(round).ToString();

        public FormattableString LeagueHoursCopy(LeagueRound round)
        {
            LeagueHours(round, out int open, out int last);
            return $"{ClockText(open)} 开放 · 最晚 {ClockText(last)} 开赛";
        }
        private void LeagueHours(LeagueRound round, out int open, out int last)
        {
            if (!CityLifeCatalog.IsFiveAsideVenue(round.Venue))
            {
                open = RacingSchedule.ReceptionOpenMinute;
                last = RacingSchedule.ReceptionCloseMinute - 1;
                return;
            }
            CityVenueHours(City.GetPlace(round.Venue), out open, out int close);
            last = close == open ? 1439 : (close + 1440 - 30) % 1440;
        }
        private string LeagueBlocker(SportSeason s, LeagueRound r, bool remote = false)
        {
            if (!s.Joined) return "请先报名本赛季";
            if (r == null || Clock.Today.TotalDays < r.StartDay) return "当前没有正式比赛";
            if (!remote && CurrentPlace?.Id != r.Venue) return "请先到达本轮赛场";
            if (!City.HasPlace(r.Venue)) return "请先到达本轮赛场";
            LeagueHours(r, out int open, out int last);
            if (Clock.MinuteOfDay < open || Clock.MinuteOfDay > last) return LeagueHours(r);
            return null;
        }

        public string LeagueFootballBlocker()
        {
            var season = Season(LeagueSport.Football, Clock.Today.Year);
            return LeagueBlocker(season, season.Next(Clock.Today.TotalDays)) ?? FiveAsideBlocker();
        }
        public bool BeginLeagueFootball()
        {
            if (LeagueFootballBlocker() is string why) return Fail(why);
            BeginLeagueRound(LeagueSport.Football);
            var home = _playingSeason.Squad?.Length == 5 ? _playingSeason.Squad.ToArray() : SportSeason.DefaultFootballSquad();
            home[FiveAsidePlayerSlot] = FiveAsidePlayerId;
            var opponent = FootballClubs.Find(_playingRound.Rival);
            return StartFiveAsideLineup(home.Concat(opponent.Lineup).ToArray(), null, opponent);
        }
        private void BeginLeagueRound(LeagueSport sport)
        {
            _playingSeason = Season(sport, Clock.Today.Year);
            _playingRound = _playingSeason.Next(Clock.Today.TotalDays);
            LastLeagueReportCopy = null;
        }
        internal void FinishLeagueRound(int home, int away, int[] places, bool retired, int[] scorerGoals = null)
        {
            var season = _playingSeason;
            var round = _playingRound;
            if (season == null) return;
            int before = Array.FindIndex(season.Table(), x => x.Team == 0) + 1;
            season.Settle(round, home, away, places, false, retired, scorerGoals);
            var table = season.Table();
            NoteChampionship(season);
            AwardSeasonFurniture(season, table);
            int after = Array.FindIndex(table, x => x.Team == 0) + 1;
            FormattableString score = season.ResultCopy(round);
            int points = season.Points(round, 0);
            LastLeagueReportCopy = season.Finished
                ? (FormattableString)$"{score}　+{points} 分　年度排名 {before} → {after}　年度冠军：{season.Names[table[0].Team]}"
                : $"{score}　+{points} 分　年度排名 {before} → {after}";
            if (!retired && (season.Football ? points == 3 : round.Scores[0] is >= 1 and <= 3))
                InviteLeagueFans(season.Football);
            _playingSeason = null;
            _playingRound = null;
        }
        public string LeagueRaceBlocker(string vehicle)
        {
            var s = Season(LeagueSport.Racing, Clock.Today.Year);
            var r = s.Next(Clock.Today.TotalDays);
            string reason = LeagueBlocker(s, r);
            if (reason != null) return reason;
            var car = _garage.Find(v => v.Id == vehicle);
            if (car == null || MotorCatalog.Get(car.ModelId)?.Kind != VehicleKind.Car) return "请选择本区车库的四轮赛车";
            return RaceBlocker(r.Venue, vehicle, false, 0, league: true);
        }
        public bool StartLeagueRace(string vehicle)
        {
            if (LeagueRaceBlocker(vehicle) is string why) return Fail(why);
            var track = RaceTracks.Get(CurrentPlace.Id, City);
            var car = _garage.Find(v => v.Id == vehicle);
            string[] models = { "c_921", "c_redr", "c_r6", "c_68", "c_k27" };
            var rivals = SportSeason.DriverIds.Take(Season(LeagueSport.Racing, Clock.Today.Year).Teams - 1).Select((id, i) => new RaceOpponent {
                PersonId = id, Pace = .985 - i * .0035,
                Motor = i == 0 && track.Tier > 0 ? MotorCatalog.ClubLeader(track.Tier) :
                    MotorCatalog.Performance(new GarageVehicle { ModelId = models[i % models.Length], Tyres = track.Tier, Steering = track.Tier })
            }).ToArray();
            var race = new RaceSimulation(track, MotorCatalog.Performance(car), false, RaceMeeting.None, rivals);
            BeginLeagueRound(LeagueSport.Racing);
            StartDriving(race, vehicle);
            ApplyEventBatteryFailure(car);
            return true;
        }
        private RaceStanding[] LeagueRaceStandings(RaceSimulation race)
        {
            var field = RaceStandings(race);
            var rivals = field.Where(e => !e.Player).ToList();
            rivals.Insert(race.Abandoned ? rivals.Count : race.Position - 1, field.First(e => e.Player));
            for (int i = 0; i < rivals.Count; i++) rivals[i].Place = i + 1;
            return rivals.ToArray();
        }
        private void FinishLeagueRace(RaceSimulation race, GarageVehicle car)
        {
            var places = new int[_playingSeason.Teams];
            int place = 1;
            foreach (var entry in LeagueRaceStandings(race))
            {
                if (race.Abandoned && entry.Player) continue;
                int team = entry.Player ? 0 : Array.IndexOf(SportSeason.DriverIds, entry.PersonId) + 1;
                places[team] = place++;
            }
            _playingSeason.LastCar = car.ModelId;
            FinishLeagueRound(0, 0, places, race.Abandoned);
        }
    }
}
