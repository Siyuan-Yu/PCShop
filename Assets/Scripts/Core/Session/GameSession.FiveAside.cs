namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        public bool FiveAsideInProgress { get; private set; }
        public string FiveAsideBlocker()
        {
            if (CurrentPlace?.Id != LifeFitnessPlace) return "到公园健身场报名";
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

        public void EndFiveAside(int playedMinutes)
        {
            if (!FiveAsideInProgress) return;
            FiveAsideInProgress = false;
            if (playedMinutes > 0) AdvanceClock(System.Math.Min(30, playedMinutes));
        }
    }
}
