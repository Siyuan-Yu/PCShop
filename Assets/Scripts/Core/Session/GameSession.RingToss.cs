using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PCShopSell.Core.Home;

namespace PCShopSell.Core.Session
{
    public enum RingThrowKind { Miss, OffCentre, NearMiss, Hit }

    public readonly struct RingTossPrize
    {
        public readonly string Id;
        public readonly double X, Z, Radius;
        public readonly bool Grand;

        internal RingTossPrize(string id, double x, double z, double radius, bool grand = false)
        { Id = id; X = x; Z = z; Radius = radius; Grand = grand; }
    }

    public readonly struct RingThrowResult
    {
        public readonly RingThrowKind Kind;
        public readonly int ItemIndex;
        public readonly double X, Z;
        public string PrizeId => Kind == RingThrowKind.Hit ? GameSession.RingTossLayout[ItemIndex].Id : null;

        internal RingThrowResult(RingThrowKind kind, int itemIndex, double x, double z)
        { Kind = kind; ItemIndex = itemIndex; X = x; Z = z; }
    }

    public sealed partial class GameSession
    {
        public const int RingsPerTurn = 3, MaxRingHands = 4, RingHandPrice = 50;
        public const double RingInnerRadius = .20, RingMinDistance = 2.6, RingMaxDistance = 7.4;
        public const string RingGrandPrize = "model:starlight:rover";

        public static string RingPrizeTitle(string id) => id switch
        {
            Gifts.Soda => "汽水", Gifts.Snack => "零食盒", "model:garden:sprout" => "嫩芽盆栽",
            "model:harbor:skiff" => "小帆船", "model:starlight:lamp" => "星光灯",
            "model:garden:mushroom" => "蘑菇模型", RingGrandPrize => "星光漫游车模型",
            _ => Gifts.Get(id)?.Name ?? id
        };

        public static readonly IReadOnlyList<RingTossPrize> RingTossLayout = Array.AsReadOnly(new RingTossPrize[]
        {
            new(Gifts.Soda, -2.44, 3.6, .06), new(Gifts.Soda, -1.47, 3.6, .06), new(Gifts.Snack, -.51, 3.6, .09),
            new(Gifts.Snack, .51, 3.6, .09), new(Gifts.Soda, 1.47, 3.6, .06), new(Gifts.Soda, 2.44, 3.6, .06),
            new(Gifts.Snack, -2.04, 4.6, .09), new("model:garden:sprout", -1.04, 4.6, .10), new(Gifts.Soda, 0, 4.6, .06),
            new("model:garden:sprout", 1.04, 4.6, .10), new(Gifts.Snack, 2.04, 4.6, .09),
            new("model:harbor:skiff", -1.66, 5.6, .14), new("model:starlight:lamp", 0, 5.6, .12), new("model:harbor:skiff", 1.66, 5.6, .14),
            new("model:garden:mushroom", -1.18, 6.4, .11), new("model:starlight:lamp", 1.18, 6.4, .12),
            new(RingGrandPrize, 0, 6.8, .10, true)
        });

        public static int RingsPerPerson(CityActivity activity) => (Math.Clamp(activity.ServiceChoice, 0, MaxRingHands - 1) + 1) * RingsPerTurn;
        private static int RingPeople(CityActivity activity) => activity.Participants.Length + 1;

        public static IEnumerable<(int Person, int Item, string Prize, double X, double Z)> RingThrowHistory(CityActivity activity)
        {
            foreach (string choice in activity.Choices)
            {
                if (choice?.StartsWith("ring:", StringComparison.Ordinal) != true) continue;
                var fields = choice.Split(':');
                if (fields.Length == 3 && int.TryParse(fields[1], out int oldTurn) && oldTurn >= 0
                    && fields[2] is "hit" or "miss")
                {
                    yield return (oldTurn % RingPeople(activity), -1, fields[2] == "hit" ? Gifts.Snack : null, double.NaN, double.NaN);
                    continue;
                }
                if (fields.Length < 4 || !int.TryParse(fields[2], out int person) || person < 0 || person >= RingPeople(activity)
                    || !int.TryParse(fields[3], out int item) || item < -1 || item >= RingTossLayout.Count) continue;
                double x = ReadCoordinate(4), z = ReadCoordinate(5);
                yield return (person, item, item >= 0 ? RingTossLayout[item].Id : null, x, z);

                double ReadCoordinate(int index) => index < fields.Length
                    && double.TryParse(fields[index], NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                    && double.IsFinite(value) ? value : double.NaN;
            }
        }

        public static int RingNextPerson(CityActivity activity, IReadOnlyList<int> used)
        {
            int next = -1, earliestHand = int.MaxValue, allowance = RingsPerPerson(activity);
            for (int i = 0; i < used.Count; i++)
            {
                int hand = used[i] / RingsPerTurn;
                if (used[i] >= allowance || hand >= earliestHand) continue;
                next = i;
                earliestHand = hand;
            }
            return next;
        }

        public static bool RingRoundComplete(CityActivity activity) => RingNextPerson(activity, RingUsedByPerson(activity)) < 0;

        private static int[] RingUsedByPerson(CityActivity activity)
        {
            var used = new int[RingPeople(activity)];
            foreach (var record in RingThrowHistory(activity)) used[record.Person]++;
            return used;
        }

        public static RingThrowResult ClassifyRing(double x, double z, ISet<int> taken, bool companion = false)
        {
            int nearest = -1;
            double nearestDistance = double.PositiveInfinity;
            for (int i = 0; i < RingTossLayout.Count; i++)
            {
                var item = RingTossLayout[i];
                if (taken.Contains(i) || companion && item.Grand) continue;
                double dx = x - item.X, dz = z - item.Z;
                double distance = Math.Sqrt(dx * dx + dz * dz);
                double fit = RingInnerRadius - item.Radius;
                if (distance <= fit + 1e-9) return new RingThrowResult(RingThrowKind.Hit, i, x, z);
                if (distance >= nearestDistance) continue;
                nearest = i;
                nearestDistance = distance;
            }
            if (nearest < 0 || nearestDistance > RingInnerRadius + .08) return new RingThrowResult(RingThrowKind.Miss, -1, x, z);
            bool close = nearestDistance - (RingInnerRadius - RingTossLayout[nearest].Radius) <= .08;
            return new RingThrowResult(close ? RingThrowKind.NearMiss : RingThrowKind.OffCentre, nearest, x, z);
        }

        public RingThrowResult? ThrowParkRing(string activityId, double x, double z)
        {
            var round = ActiveRingRound(activityId);
            if (round == null || RingNextPerson(round, RingUsedByPerson(round)) != 0 || !double.IsFinite(x) || !double.IsFinite(z)) return null;
            double distance = Math.Sqrt(x * x + z * z);
            if (z < Math.Abs(x) / Math.Sqrt(3) - 1e-5 || distance < RingMinDistance - 1e-5 || distance > RingMaxDistance + 1e-5) return null;
            return RecordRing(round, 0, ClassifyRing(x, z, TakenRingPrizes(round)));
        }

        public RingThrowResult? ThrowCompanionParkRing(string activityId)
        {
            var round = ActiveRingRound(activityId);
            if (round == null) return null;
            int person = RingNextPerson(round, RingUsedByPerson(round));
            if (person <= 0) return null;
            var taken = TakenRingPrizes(round);
            var targets = RingTossLayout.Where((item, i) => !item.Grand && !taken.Contains(i)).ToArray();
            if (targets.Length == 0) return RecordRing(round, person, new RingThrowResult(RingThrowKind.Miss, -1, 0, 5));
            double skill = Math.Clamp(CityPersonAttributes(round.Participants[person - 1].PersonId).Dexterity, 0, 100);
            bool aimFar = Random.Chance(skill / 200 + .15);
            var preferred = Array.FindAll(targets, p => (p.Id != Gifts.Snack && p.Id != Gifts.Soda) == aimFar);
            var target = Random.Pick(preferred.Length == 0 ? targets : preferred);
            double spread = .30 - skill * .0022;
            return RecordRing(round, person, ClassifyRing(target.X + Random.Range(-spread, spread),
                target.Z + Random.Range(-spread, spread), taken, companion: true));
        }

        private CityActivity ActiveRingRound(string id)
        {
            var round = RunningCityActivity;
            return round != null && round.Id == id && CurrentPlace?.Id == round.VenueId && RideAt(round) == AmusementRide.RingToss ? round : null;
        }

        private static HashSet<int> TakenRingPrizes(CityActivity round) => RingThrowHistory(round)
            .Where(record => record.Item >= 0).Select(record => record.Item).ToHashSet();

        private static RingThrowResult RecordRing(CityActivity round, int person, RingThrowResult result)
        {
            int item = result.Kind == RingThrowKind.Hit ? result.ItemIndex : -1;
            string record = FormattableString.Invariant($"ring:{RingThrowHistory(round).Count()}:{person}:{item}:{result.X:R}:{result.Z:R}");
            round.Choices = round.Choices.Append(record).ToArray();
            return result;
        }

        private void SettleAmusementPrize(CityActivity activity)
        {
            if (RideAt(activity) != AmusementRide.RingToss) return;
            var player = RingThrowHistory(activity).Where(record => record.Person == 0).ToArray();
            var prizes = player.Where(record => record.Prize != null).Select(record => Gifts.Get(record.Prize)).Where(p => p != null).ToArray();
            activity.EventSettlementNote = PresentText(NoticeRenderer, $"投圈 {prizes.Length}/{player.Length} 圈套中。");
            if (prizes.Length == 0) return;
            var sentHome = new List<GiftDef>();
            foreach (var prize in prizes)
            {
                if (CanCarry(prize.WeightKg)) Backpack.AddGift(prize.Id, 1);
                else { HomeBox.AddGift(prize.Id, 1); sentHome.Add(prize); }
            }
            ApplyCargoLimit();
            activity.EventSettlementNote += "\n" + PresentText(NoticeRenderer, $"带走：{Summary(prizes)}。");
            if (sentHome.Count > 0) activity.EventSettlementNote += "\n" + PresentText(NoticeRenderer, $"已送家中后仓：{Summary(sentHome)}。");

            string Summary(IEnumerable<GiftDef> items) => string.Join("、", items.GroupBy(p => p.Id)
                .Select(group => $"{PresentText(NoticeRenderer, RingPrizeTitle(group.Key))} ×{group.Count()}"));
        }
    }
}
