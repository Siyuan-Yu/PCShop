using System;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        public bool FootballUnlocked => City.HasPlace(CityLifeCatalog.FiveAsideVenueId) && DistrictAccessTier >= 1;
        public string FootballAccessBlocker => FootballUnlocked ? null : "桥东片区开放后解锁五人制足球";
        public bool FiveAsideInProgress { get; private set; }
        private VenueSponsorship _fiveAsideCommunity;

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
            _fiveAsideCommunity = community;
            FiveAsideInProgress = true;
            return true;
        }

        public void CancelFiveAsideSetup()
        {
            if (!FiveAsideInProgress) return;
            FiveAsideInProgress = false;
            _fiveAsideCommunity = null;
            if (_playingSeason?.Football == true) { _playingSeason = null; _playingRound = null; }
        }

        public void EndFiveAside(int playedMinutes, int goals = 0, int conceded = 0, bool retired = true, int[] scorerGoals = null)
        {
            if (!FiveAsideInProgress) return;
            FiveAsideInProgress = false;
            var community = _fiveAsideCommunity;
            _fiveAsideCommunity = null;
            if (community != null && playedMinutes > 0)
            {
                community.PlayerRegistered = true;
                community.PlayerJoined = true;
                community.PlayerResult = PresentText(NoticeRenderer, $"五人制足球比分 {goals} : {conceded}");
            }
            if (_playingSeason?.Football == true) FinishLeagueRound(goals, conceded, null, retired, scorerGoals);
            if (playedMinutes > 0) AdvanceClock(System.Math.Min(30, playedMinutes));
        }
    }
}
