namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        public bool FootballUnlocked => City.HasPlace(CityLifeCatalog.FiveAsideVenueId) && DistrictAccessTier >= 1;
        public string FootballAccessBlocker => FootballUnlocked ? null : "桥东片区开放后解锁五人制足球";
        public bool FiveAsideInProgress { get; private set; }
        public string FiveAsideBlocker()
        {
            if (FootballAccessBlocker is string locked) return locked;
            if (CurrentPlace?.Id != CityLifeCatalog.FiveAsideVenueId) return "到桥东运动场报名";
            if (FiveAsideInProgress || IsGameOver || _sleeping || IsWorking || CityActivityExclusive || Racing || PendingEvent != null || IsTimeAdvancing)
                return "请先结束当前活动";
            if (PendingVenueActivity(CurrentPlace) != null || OnsiteActivityAt(CurrentPlace) != null) return "请先处理场地预约";
            if (DistrictAccessBlocker(CurrentPlace) is string district) return district;
            if (NpcVenueStaffingBlocker(CurrentPlace) is string staffing) return staffing;
            return CityVenueFits(CurrentPlace,Clock.Now.TotalMinutes,30) ? null : "请在闭场前预留 30 分钟";
        }

        public bool BeginFiveAside()
        {
            if (FiveAsideBlocker() is string why) return Fail(why);
            FiveAsideInProgress = true;
            return true;
        }

        public void CancelFiveAsideSetup()
        {
            if (!FiveAsideInProgress) return;
            FiveAsideInProgress = false;
            if (_playingSeason?.Football == true) { _playingSeason = null; _playingRound = null; }
        }

        public void EndFiveAside(int playedMinutes, int goals = 0, int conceded = 0, bool retired = true, int[] scorerGoals = null)
        {
            if (!FiveAsideInProgress) return;
            FiveAsideInProgress = false;
            if (_playingSeason?.Football == true) FinishLeagueRound(goals, conceded, null, retired, scorerGoals);
            if (playedMinutes > 0) AdvanceClock(System.Math.Min(30, playedMinutes));
        }
    }
}
