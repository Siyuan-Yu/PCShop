using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        public bool FootballUnlocked => City.HasPlace(CityLifeCatalog.FiveAsideVenueId) && DistrictAccessTier >= 1;
        public string FootballAccessBlocker => FootballUnlocked ? null : "桥东片区开放后解锁五人制足球";
        public bool FiveAsideInProgress { get; private set; }
        public const string FiveAsidePlayerId = "player";
        public const int FiveAsidePlayerSlot = 2;
        public string[] FiveAsideLineup { get; private set; } = Array.Empty<string>();
        private VenueSponsorship _fiveAsideCommunity;

        private static bool IsFootballRegular(CityPersonDefinition person) => person != null &&
            (person.Interest == "football" || person.Id is "life_coach" or "resident_dongyu" or "life_qiao" or
                "resident_taoran" or "resident_peiran" or "resident_quyuan" or "resident_maoning" or "resident_luqiao");

        public string FootballerName(string id) => id == FiveAsidePlayerId ? Identity.Name : CityPerson(id)?.Name;

        public string[] FiveAsideFriendlyLineup(VenueSponsorship community = null)
        {
            if (!City.HasPlace(CityLifeCatalog.FiveAsideVenueId)) return Array.Empty<string>();
            var pitch = City.GetPlace(CityLifeCatalog.FiveAsideVenueId);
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
            var players = arrived.Where(id => CityPerson(id) is { Age: >= 18 } &&
                    CityPersonState(id)?.LocationPlaceId == pitch.Id)
                .Concat(present).Concat(regulars).Distinct().Take(9).ToArray();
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
            if (CurrentPlace?.Id != CityLifeCatalog.FiveAsideVenueId) return "到桥东运动场报名";
            if (FiveAsideInProgress || IsGameOver || _sleeping || IsWorking || CityActivityExclusive || Racing || PendingEvent != null || IsTimeAdvancing)
                return "请先结束当前活动";
            if (PendingVenueActivity(CurrentPlace) != null || OnsiteActivityAt(CurrentPlace) != null) return "请先处理场地预约";
            if (DistrictAccessBlocker(CurrentPlace) is string district) return district;
            if (NpcVenueStaffingBlocker(CurrentPlace) is string staffing) return staffing;
            if (community != null)
            {
                if (VenueCommunityPlayBlocker(community) is string eventBlocker) return eventBlocker;
                if (Clock.Now.TotalMinutes + 30 > community.Ends) return "本次活动快结束了。";
            }
            return CityVenueFits(CurrentPlace,Clock.Now.TotalMinutes,30) ? null : "请在闭场前预留 30 分钟";
        }

        public bool BeginFiveAside(VenueSponsorship community = null)
        {
            if (FiveAsideBlocker(community) is string why) return Fail(why);
            var lineup = FiveAsideFriendlyLineup(community);
            if (lineup.Length != 10) return Fail("这场球还没凑齐人。");
            return StartFiveAsideLineup(lineup, community);
        }

        private bool StartFiveAsideLineup(string[] lineup, VenueSponsorship community)
        {
            FiveAsideLineup = lineup;
            _fiveAsideCommunity = community;
            FiveAsideInProgress = true;
            return true;
        }

        public void CancelFiveAsideSetup()
        {
            if (!FiveAsideInProgress) return;
            FiveAsideInProgress = false;
            FiveAsideLineup = Array.Empty<string>();
            _fiveAsideCommunity = null;
            if (_playingSeason?.Football == true) { _playingSeason = null; _playingRound = null; }
        }

        public void EndFiveAside(int playedMinutes, int goals = 0, int conceded = 0, bool retired = true, int[] scorerGoals = null)
        {
            if (!FiveAsideInProgress) return;
            FiveAsideInProgress = false;
            var lineup = FiveAsideLineup;
            FiveAsideLineup = Array.Empty<string>();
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
                if (_playingRound != null && lineup.Length == 10) _playingRound.HomeLineup = lineup.Take(5).ToArray();
                FinishLeagueRound(goals, conceded, null, retired, scorerGoals);
            }
            if (playedMinutes > 0) AdvanceClock(System.Math.Min(30, playedMinutes));
        }
    }
}
