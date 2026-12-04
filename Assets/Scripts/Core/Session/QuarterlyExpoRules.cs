using System;
using System.Linq;

namespace PCShopSell.Core.Session
{
    public enum ExpoApproach { Manual, Steady, Volume, Observe }
    public enum ExpoRating { Quiet, Recognized, Hit, Phenomenon }

    public static class QuarterlyExpoRules
    {
        public const int WalkableFlow = 1, Days = 4, RoundsPerDay = 3, Rounds = Days * RoundsPerDay;
        public const int ReservePerProduct = 100;
        public const int MomentScoreMaximum = 18, MaxScore = Rounds * MomentScoreMaximum;
        public const int Opens = 540, CheckInCloses = 600, Closes = 1020, StageReminder = 15, ResponseMinutes = 45;
        public const int OnsiteScore = 2, FatiguePenalty = 2, OrdinaryMiss = 5, StageMiss = 10;
        public const int TrafficDays = 14, RepeatDays = 30;
        public const double MetresPerSecond = 1.6, IdleMinutesPerSecond = 1, MinutesPerMetre = 1;
        public const double DispatchCarryover = .25, DispatchPresenceBonus = 1;
        public const double EnergyPerMetre = .01, RestEnergyPerMinute = 5.0 / 60;
        public const double OrderRatio = .42, RecognizedOrderRatio = .80, PhenomenonScoreRatio = .90;
        public const int GoodTrust = 50, PhenomenonTrust = 75, VolumeHeatGoal = 65, VolumeSalesBonus = 3;
        public const double HitSellThrough = .50, PhenomenonSellThrough = .80;
        public const double RetailCap = .35, WholesaleCap = .18, RepeatFactor = .5, IntentCap = .10;
        public const int StageTime = 780;
        public const long KolStandardLiveQuote = 2_400, KolDayFeeCap = 10_000;
        public const int KolStandardMultiplier = 3, KolPremiumDivisor = 4;
        private static readonly int[] Times = { 630, StageTime, 930 };
        private static readonly string[] Labels = { "平平", "有口碑", "轰动", "现象级" };
        private static readonly (int Fame, int BrandInfluence, int ShopAwareness, double Traffic)[,] Publicity =
        {
            { (0, 0, 0, 0), (1, 0, 1, .03), (3, 0, 3, .08), (6, 0, 5, .15) },
            { (0, 0, 0, 0), (2, 35, 3, .06), (5, 105, 7, .14), (9, 170, 12, .25) },
            { (0, 0, 0, 0), (3, 75, 5, .10), (8, 230, 14, .24), (14, 390, 24, .40) }
        };
        public static readonly double[] RatingMultiplier = { .5, 1, 1.2, 1.4 };
        public static readonly double[] RetailRise = { 0, .04, .12, .25 };
        public static readonly double[] HardwareRise = { 0, .03, .08, .15 };

        // The presentation platform sits directly behind the player island.
        // Map markers, physical fittings and arrival checks share these hall-local metres.
        public static readonly ExpoZone[] Zones =
        {
            new ExpoZone("gate", "入口", -28, 0, 4, 3),
            new ExpoZone("reception", "接待", -24, 5.5, 5, 2.6),
            new ExpoZone("booth", "我的展位", 0, 13, 8, 6),
            new ExpoZone("talk", "洽谈区", -26, 32, 7, 5),
            new ExpoZone("rival", "对手区", -26, 16.5, 11, 8),
            new ExpoZone("stage", "舞台", 0, 24, 8.5, 4),
            new ExpoZone("rest", "休息区", 33, 11, 7, 6)
        };
        public static ExpoZone Zone(string id) => Array.Find(Zones, zone => zone.Id == id);
        public static string ZoneName(string id) => Zone(id)?.Name ?? "走道";
        public static bool AtZone(string id, double x, double z) => Zone(id) is ExpoZone zone
            && Math.Abs(x - zone.X) <= zone.HalfWidth && Math.Abs(z - zone.Z) <= zone.HalfDepth;
        public static long MomentAt(int firstDay, int round) => (firstDay + round / RoundsPerDay) * 1440L + Times[round % RoundsPerDay];
        public static string RatingName(ExpoRating rating) => Labels[Math.Clamp((int)rating, 0, Labels.Length - 1)];
        public static (int Fame, int BrandInfluence, int ShopAwareness, double Traffic) PublicityReward(int booth, ExpoRating rating) =>
            Publicity[Math.Clamp(booth, 0, Publicity.GetLength(0) - 1), Math.Clamp((int)rating, 0, Publicity.GetLength(1) - 1)];
        public static int OrderLine(int maximum) => (int)Math.Ceiling(maximum * OrderRatio);
        public static int ProductBand(int score) => score >= 75 ? 3 : score >= 55 ? 2 : score >= 30 ? 1 : 0;
        public static string RiseLabel(double amount) => amount >= .16 ? "↑ 明显上涨" : amount >= .07 ? "↑ 小幅上涨"
            : amount > 0 ? "↑ 略有上涨" : "— 平稳";

        public static ExpoRating Rate(int score, int trust, double sellThrough)
        {
            double ratio = score / (double)MaxScore;
            if (ratio >= PhenomenonScoreRatio && trust >= PhenomenonTrust && sellThrough >= PhenomenonSellThrough) return ExpoRating.Phenomenon;
            if (score >= OrderLine(MaxScore) && trust >= GoodTrust && sellThrough >= HitSellThrough) return ExpoRating.Hit;
            if (ratio >= OrderRatio * RecognizedOrderRatio && trust >= GoodTrust) return ExpoRating.Recognized;
            return ExpoRating.Quiet;
        }

        public static double DispatchWeight(string zone) => zone switch
        {
            "booth" => 1.00, "stage" => .90, "talk" => .82, "rival" => .74, _ => 0
        };

        public static int AutoChoice(ExpoMoment moment, ExpoApproach approach, int heat, int trust)
        {
            var choices = Enumerable.Range(0, moment.Options.Length);
            return approach switch
            {
                ExpoApproach.Volume when heat < VolumeHeatGoal && trust >= GoodTrust =>
                    choices.OrderByDescending(i => moment.Heat[i]).ThenBy(i => moment.Scores[i]).First(),
                ExpoApproach.Observe => choices.OrderBy(i => Math.Abs(moment.Scores[i] - 3)).ThenBy(i => moment.Heat[i]).First(),
                _ => choices.OrderByDescending(i => moment.Scores[i]).ThenByDescending(i => moment.Heat[i]).First()
            };
        }
    }

    public sealed class ExpoZone
    {
        public readonly string Id, Name;
        public readonly double X, Z, HalfWidth, HalfDepth;
        public ExpoZone(string id, string name, double x, double z, double halfWidth, double halfDepth)
        {
            Id = id; Name = name; X = x; Z = z; HalfWidth = halfWidth; HalfDepth = halfDepth;
        }
    }

    [Serializable] public sealed class ExpoDispatch
    {
        public string PersonId, Zone, ProductId;
        public int Day;
        public ExpoDispatch Copy() => (ExpoDispatch)MemberwiseClone();
    }

    [Serializable] public sealed class ExpoPriceLift
    {
        public string Key;
        public int Announced, Starts, Duration;
        public double Retail, Wholesale, Intent;
        public double Remaining(int day) => day < Starts ? 0 : Math.Max(0, 1 - (day - Starts) / (double)Math.Max(1, Duration));
        public ExpoPriceLift Copy() => (ExpoPriceLift)MemberwiseClone();
    }
}
