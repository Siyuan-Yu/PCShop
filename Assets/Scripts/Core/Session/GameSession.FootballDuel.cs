using System;

namespace PCShopSell.Core.Session
{
    public sealed partial class OnsitePlayState
    {
        // Keep the original activity number so paid sessions in older saves still open.
        internal const int FootballDuelNumber = 1001;
        public bool IsFootballDuel => Number == FootballDuelNumber;
    }

    public sealed partial class GameSession
    {
        public bool CanPlayFootballDuel => IsVenueFootball(RunningCityActivity) && OnsiteHere && Play?.IsFootballDuel == true;

        public bool FinishFootballDuel(string activityId, int playedMinutes, int goals, int conceded, int shots, bool finished)
        {
            var activity = RunningCityActivity;
            if (_settlingManualActivity || activity?.Id != activityId || !CanPlayFootballDuel) return false;

            int minutes = finished ? activity.Duration : Math.Clamp(playedMinutes, 0, activity.Duration);
            if (minutes > 0)
            {
                Player.SpendEnergy((int)Math.Ceiling(5d * minutes / activity.Duration));
                string score = $"比分 {goals} : {conceded} · 射门 {shots} 次";
                activity.EventSettlementNote = string.IsNullOrEmpty(activity.EventSettlementNote)
                    ? score : activity.EventSettlementNote + "\n" + score;
            }
            activity.DuelFinished = finished;
            activity.DuelGoals = goals;
            activity.DuelAgainst = conceded;
            return SettleManualActivity(activity, minutes, finished ? CityActivityPhase.Completed : CityActivityPhase.Interrupted,
                finished ? "一对一足球赛结束" : "已提前结束，按实踢时间结算");
        }
    }
}
