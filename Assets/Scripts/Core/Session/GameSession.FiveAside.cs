using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        public IEnumerable<Place> FootballVenues => CityLifeCatalog.FiveAsideVenues.Where(City.HasPlace).Select(City.GetPlace);
        public bool FootballUnlocked => FootballVenues.Any(place => DistrictAccessBlocker(place) == null);
        public string FootballAccessBlocker => FootballUnlocked ? null : "当前没有开放的足球场";
        public bool FiveAsideInProgress { get; private set; }
        public const string FiveAsidePlayerId = "player";
        public const int FiveAsidePlayerSlot = 2;
        public string[] FiveAsideLineup { get; private set; } = Array.Empty<string>();
        public FootballClub FiveAsideOpponent { get; private set; }
        private VenueSponsorship _fiveAsideCommunity;

        private static bool IsFootballRegular(CityPersonDefinition person) => person != null &&
            (person.Interest == "football" || FootballClubs.OfPlayer(person.Id) != null || person.Id is "life_coach" or "life_qiao" or
                "resident_taoran" or "resident_peiran" or "resident_quyuan" or "resident_maoning" or "resident_luqiao");

        public string FootballerName(string id) => id == FiveAsidePlayerId ? Identity.Name : CityPerson(id)?.Name;

        public string[] FiveAsideFriendlyLineup(VenueSponsorship community = null, FootballClub rival = null)
        {
            var pitch = CurrentPlace;
            if (!CityLifeCatalog.IsFiveAsideVenue(pitch?.Id) || rival != null && rival.HomeVenue != pitch.Id)
                return Array.Empty<string>();
            var pitchPoint = City.ViewPosition(pitch.NodeId);
            var arrived = community?.Arrived ?? Array.Empty<string>();
            bool Available(CityPersonState person) => person != null && person.Task != CityPersonTask.Working &&
                string.IsNullOrEmpty(person.ActivityId) && string.IsNullOrEmpty(person.VisitId);
            var present = PeopleInPlace(pitch.Id)
                .Select(person => (State: person, Definition: CityPerson(person.PersonId)))
                .Where(person => person.Definition is { Age: >= 18 } && IsFootballRegular(person.Definition) &&
                    (Available(person.State) || person.State.WorkPlaceId == pitch.Id))
                .Select(person => person.State.PersonId);
            var regulars = CityLifeCatalog.People.Where(person => person.Age >= 18 && IsFootballRegular(person) && Workshop.Usable(person.Id))
                .Select(person => (person.Id, State: CityPersonState(person.Id)))
                .Where(person => person.State != null && string.IsNullOrEmpty(person.State.ActivityId) &&
                    string.IsNullOrEmpty(person.State.VisitId))
                .OrderByDescending(person => Available(person.State))
                .ThenBy(person => DistanceCity(new MapPoint(person.State.X, person.State.Y), pitchPoint))
                .ThenBy(person => person.Id, StringComparer.Ordinal)
                .Select(person => person.Id);
            var candidates = arrived.Where(id => CityPerson(id) is { Age: >= 18 } &&
                    CityPersonState(id)?.LocationPlaceId == pitch.Id)
                .Concat(present).Concat(regulars).Distinct();
            if (rival != null)
            {
                var mates = candidates.Where(id => !rival.Lineup.Contains(id)).Take(4).ToArray();
                if (mates.Length != 4) return Array.Empty<string>();
                return new[] { mates[0], mates[1], FiveAsidePlayerId, mates[2], mates[3] }
                    .Concat(rival.Lineup).ToArray();
            }
            var players = candidates.Take(9).ToArray();
            if (players.Length < 9) return Array.Empty<string>();

            // Alternate the first arrivals across the two teams and give the player the kick-off slot.
            return new[] { players[0], players[2], FiveAsidePlayerId, players[4], players[6],
                players[1], players[3], players[5], players[7], players[8] };
        }

        private static bool RemovedCourtActivity(string id) => id is "court" or "social_54" or "social_55" or "social_56"
            || id?.StartsWith("court_", StringComparison.Ordinal) == true;

        private void RestoreFiveAsideVenue()
        {
            foreach (var booking in _cityActivities)
            {
                if (!booking.Active || booking.VenueId != CityLifeCatalog.FiveAsideVenueId
                    || !RemovedCourtActivity(booking.DefinitionId) && !RemovedCourtActivity(booking.ServiceDefinitionId)) continue;
                booking.State = booking.State == CityActivityPhase.Running ? CityActivityPhase.Interrupted : CityActivityPhase.Cancelled;
                booking.ActualEnd = Clock.Now.TotalMinutes;
                booking.EndReason = "桥东运动场改为五人制足球，本次投篮预约已取消。";
                foreach (var guest in booking.Participants)
                {
                    guest.Phase = CityParticipantPhase.Left;
                    var person = CityPersonState(guest.PersonId);
                    if (person?.ActivityId != booking.Id) continue;
                    if (person.Route != null && person.Route.IntentId == guest.IntentId)
                    {
                        var position = person.Route.Position(Clock.Now.TotalMinutes);
                        person.X = position.X;
                        person.Y = position.Y;
                        person.Route = null;
                        person.LocationPlaceId = null;
                    }
                    ReleaseCityActivityPerson(person, Clock.Now.TotalMinutes);
                }
                if (CityIntent?.ActivityId == booking.Id) StopTrip();
                if (booking.EntryPaid && booking.EntryCostCents > 0)
                    Ledger.Credit(Clock.Today, "城市活动退款", Money.FromCents(booking.EntryCostCents), booking.EndReason,
                        new LedgerAttribution(LedgerBusinessKind.Personal, activityId: booking.Id,
                            sourceEventId: booking.Id + ":court-refund", transactionKind: "报名退款"));
            }
            foreach (var community in _venueSponsorships)
            {
                if (community.Completed || community.VenueId != CityLifeCatalog.FiveAsideVenueId
                    || community.Title == FiveAsideCommunity.Title) continue;
                community.Title = FiveAsideCommunity.Title;
                SettleVenueCommunityRegistration(community);
            }
        }

        public string FiveAsideBlocker(VenueSponsorship community = null)
        {
            if (FootballAccessBlocker is string locked) return locked;
            if (!CityLifeCatalog.IsFiveAsideVenue(CurrentPlace?.Id)) return "到足球场报名";
            return FootballAtVenueBlocker(CurrentPlace, community);
        }

        private string FootballAtVenueBlocker(Place venue, VenueSponsorship community = null)
        {
            if (FiveAsideInProgress || IsGameOver || _sleeping || IsWorking || CityActivityExclusive || Racing || PendingEvent != null ||
                IsTimeAdvancing || HospitalAdmissionPending || BrandExpoExclusive)
                return "请先结束当前活动";
            if (venue == null) return "到足球场报名";
            if (PendingVenueActivity(venue) != null || OnsiteActivityAt(venue) != null) return "请先处理场地预约";
            if (DistrictAccessBlocker(venue) is string district) return district;
            if (NpcVenueStaffingBlocker(venue) is string staffing) return staffing;
            if (community != null)
            {
                if (venue.Id != community.VenueId) return "请先到达本轮赛场";
                if (VenueCommunityPlayBlocker(community) is string eventBlocker) return eventBlocker;
                if (Clock.Now.TotalMinutes + 30 > community.Ends) return "本次活动快结束了。";
            }
            return CityVenueFits(venue, Clock.Now.TotalMinutes, 30) ? null : "请在闭场前预留 30 分钟";
        }

        public string FootballClubChallengeBlocker(FootballClub club)
        {
            if (club == null || !City.HasPlace(club.HomeVenue) || CurrentPlace?.Id != club.HomeVenue)
                return "请先到俱乐部主场";
            return FiveAsideBlocker() ?? (FiveAsideFriendlyLineup(rival: club).Length == 10 ? null : "这场球还没凑齐人。");
        }

        public bool BeginFiveAside(VenueSponsorship community = null, FootballClub rival = null)
        {
            if (FiveAsideBlocker(community) is string why) return Fail(why);
            if (rival != null && CurrentPlace.Id != rival.HomeVenue) return Fail("请先到俱乐部主场");
            var lineup = FiveAsideFriendlyLineup(community, rival);
            if (lineup.Length != 10) return Fail("这场球还没凑齐人。");
            return StartFiveAsideLineup(lineup, community, rival);
        }

        private bool StartFiveAsideLineup(string[] lineup, VenueSponsorship community, FootballClub opponent = null)
        {
            LastFootballClubReport = null;
            FiveAsideFormation = FootballFormation.Diamond;
            FiveAsideTeamName = _playingSeason?.Names[0];
            FiveAsideUsesClubKit = false;
            FiveAsideLineup = lineup;
            FiveAsideOpponent = opponent;
            _fiveAsideCommunity = community;
            FiveAsideInProgress = true;
            return true;
        }

        public void CancelFiveAsideSetup()
        {
            if (!FiveAsideInProgress) return;
            FiveAsideInProgress = false;
            FiveAsideLineup = Array.Empty<string>();
            FiveAsideOpponent = null;
            _fiveAsideCommunity = null;
            _playingClubHome = null;
            _delegatedFootball = false;
            if (_playingSeason?.Football == true) { _playingSeason = null; _playingRound = null; }
        }

        public void EndFiveAside(int playedMinutes, int goals = 0, int conceded = 0, bool retired = true, int[] scorerGoals = null)
        {
            if (!FiveAsideInProgress) return;
            FiveAsideInProgress = false;
            var lineup = FiveAsideLineup;
            if (playedMinutes > 0) SettleFootballClubMatch(lineup, goals, conceded, retired, _playingSeason?.Football == true);
            FiveAsideLineup = Array.Empty<string>();
            FiveAsideOpponent = null;
            _playingClubHome = null;
            _delegatedFootball = false;
            var community = _fiveAsideCommunity;
            _fiveAsideCommunity = null;
            if (community != null && playedMinutes > 0)
            {
                community.PlayerRegistered = true;
                community.PlayerJoined = true;
                community.PlayerResult = PresentText(NoticeRenderer, $"五人制足球比分 {goals} : {conceded}");
            }
            if (_playingSeason?.Football == true)
            {
                var season = _playingSeason;
                var round = _playingRound;
                if (_playingRound != null && lineup.Length == 10) _playingRound.HomeLineup = lineup.Take(5).ToArray();
                FinishLeagueRound(goals, conceded, null, retired, scorerGoals);
                if (LastFootballClubReport is { League: true } report && round != null)
                {
                    report.LeaguePoints = season.Points(round, 0);
                    report.LeagueRank = Array.FindIndex(season.Table(), entry => entry.Team == 0) + 1;
                }
            }
            if (playedMinutes > 0) AdvanceClock(System.Math.Min(30, playedMinutes));
        }
    }
}
