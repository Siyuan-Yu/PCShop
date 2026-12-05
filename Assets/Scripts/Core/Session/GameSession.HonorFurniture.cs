using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Home;

namespace PCShopSell.Core.Session
{
    [Serializable]
    public sealed class HonorFurnitureAward
    {
        public string FurnitureId, ScorerId;
        public int SeasonYear, Rank, ScorerGoals, ExpoDay = -1;
        public ExpoRating ExpoTier;
        public bool InTemporaryStorage, Seen;

        internal HonorFurnitureAward Copy() => (HonorFurnitureAward)MemberwiseClone();
    }

    public sealed partial class SaveData
    {
        public int[] honorGrowthTenths;
        public HonorFurnitureAward[] honorFurnitureAwards;
    }

    public sealed partial class GameSession
    {
        public const int HonorDailyCapTenths = 30;
        public const int HonorGoldenBootMinimumGoals = 5;
        private static readonly HonorAttribute[] HonorAttributes = (HonorAttribute[])Enum.GetValues(typeof(HonorAttribute));
        private readonly int[] _honorGrowthTenths = new int[HonorAttributes.Length];
        private readonly List<HonorFurnitureAward> _honorFurnitureAwards = new();
        public bool HasPendingHonorFurniture => _honorFurnitureAwards.Exists(award => !award.Seen);
        public IEnumerable<HonorFurnitureAward> PendingHonorFurniture => _honorFurnitureAwards.Where(award => !award.Seen);
        public HonorFurnitureAward HonorAwardFor(string id) => _honorFurnitureAwards.Find(award => award.FurnitureId == id);

        public static string HonorAttributeName(HonorAttribute attribute) => attribute switch
        {
            HonorAttribute.Intelligence => "智力",
            HonorAttribute.Charm => "魅力",
            HonorAttribute.Skill => "动手",
            _ => "体能"
        };

        public void AcknowledgeHonorFurniture(HonorFurnitureAward award)
        {
            if (_honorFurnitureAwards.Contains(award)) award.Seen = true;
        }

        private void AwardSeasonFurniture(SportSeason season, LeagueRow[] table)
        {
            if (!season.Joined || !season.Finished || !Flags.Add($"honor:settled:{season.Sport}:{season.Year}")) return;
            int rank = Array.FindIndex(table, row => row.Team == 0) + 1;
            if (rank is >= 1 and <= 3)
            {
                string id = season.Football
                    ? rank == 1 ? FurnitureCatalog.HonorFootballCabinet : FurnitureCatalog.HonorFootballBall
                    : rank == 1 ? FurnitureCatalog.HonorRaceCup : FurnitureCatalog.HonorRacePlate;
                GrantHonorFurniture(new HonorFurnitureAward { FurnitureId = id, SeasonYear = season.Year, Rank = rank });
            }
            if (!season.Football) return;
            var scorer = season.Scorers().FirstOrDefault(row => row.Team == 0);
            if (scorer.Goals >= HonorGoldenBootMinimumGoals)
                GrantHonorFurniture(new HonorFurnitureAward {
                    FurnitureId = FurnitureCatalog.HonorGoldenBoot, SeasonYear = season.Year,
                    ScorerId = scorer.PersonId, ScorerGoals = scorer.Goals
                });
        }

        private void AwardExpoFurniture(BrandExhibit exhibit)
        {
            var id = exhibit.Tier switch
            {
                ExpoRating.Recognized => FurnitureCatalog.HonorExpoFrame,
                ExpoRating.Hit => FurnitureCatalog.HonorExpoModel,
                ExpoRating.Phenomenon => FurnitureCatalog.HonorExpoCabinet,
                _ => null
            };
            if (id != null)
                GrantHonorFurniture(new HonorFurnitureAward { FurnitureId = id, ExpoDay = exhibit.Day, ExpoTier = exhibit.Tier });
        }

        private void GrantHonorFurniture(HonorFurnitureAward award)
        {
            if (!Flags.Add("honor:" + award.FurnitureId)) return;
            award.InTemporaryStorage = StoreFurnitureHere(false, award.FurnitureId, 1) > 0;
            if (award.InTemporaryStorage) TrackTempClocks();
            _honorFurnitureAwards.Add(award);
        }

        private ref int HonorAttributeValue(HonorAttribute attribute)
        {
            switch (attribute)
            {
                case HonorAttribute.Intelligence: return ref Player.Intelligence;
                case HonorAttribute.Charm: return ref Player.Charm;
                case HonorAttribute.Skill: return ref Player.Skill;
                default: return ref Player.Stamina;
            }
        }

        public (int Tenths, int Cap) HonorGrowthPerDay(HonorAttribute attribute) =>
            HonorGrowthPerDay(attribute, PlacedDefs(_homeLayout).Where(def => def.Honor).ToArray());

        private (int Tenths, int Cap) HonorGrowthPerDay(HonorAttribute attribute, FurnitureDef[] placed)
        {
            int current = HonorAttributeValue(attribute);
            int previous = _honorGrowthTenths[(int)attribute];
            int total = 0, cap = 0;
            foreach (var tier in placed.Where(def => def.HonorGrowthTenths(attribute) > 0)
                .GroupBy(def => def.HonorGrowthCap).OrderBy(group => group.Key))
            {
                cap = tier.Key;
                // Consume lower-cap growth first. It can fill the gap to its own cap, even when a higher-tier piece is also placed.
                int headroom = Math.Max(0, (cap - current) * 10 - previous - total);
                int contribution = Math.Min(headroom, tier.Sum(def => def.HonorGrowthTenths(attribute)));
                total = Math.Min(HonorDailyCapTenths, total + contribution);
            }
            return (total, cap);
        }

        private void ApplyHonorGrowth()
        {
            var placed = PlacedDefs(_homeLayout).Where(def => def.Honor).ToArray();
            if (placed.Length == 0) return;
            var changes = new List<FormattableString>();
            foreach (var attribute in HonorAttributes)
            {
                var (tenths, cap) = HonorGrowthPerDay(attribute, placed);
                if (cap == 0) continue;
                ref int value = ref HonorAttributeValue(attribute);
                ref int accumulated = ref _honorGrowthTenths[(int)attribute];
                accumulated += tenths;
                int gain = Math.Min(Math.Max(0, cap - value), accumulated / 10);
                value += gain;
                accumulated = value >= cap ? 0 : accumulated - gain * 10;
                if (gain > 0) changes.Add($"{HonorAttributeName(attribute)} +{gain}");
            }
            if (changes.Count > 0) SayFormatted($"荣誉家具成长\n{changes.ToArray()}");
        }

        private void SaveHonorFurniture(SaveData data)
        {
            data.honorGrowthTenths = (int[])_honorGrowthTenths.Clone();
            data.honorFurnitureAwards = _honorFurnitureAwards.Select(award => award.Copy()).ToArray();
        }

        private void RestoreHonorFurniture(SaveData data)
        {
            for (int i = 0; i < _honorGrowthTenths.Length; i++)
                _honorGrowthTenths[i] = i < (data.honorGrowthTenths?.Length ?? 0) ? Math.Clamp(data.honorGrowthTenths[i], 0, 9) : 0;
            _honorFurnitureAwards.Clear();
            foreach (var award in data.honorFurnitureAwards ?? Array.Empty<HonorFurnitureAward>())
                if (award != null && FurnitureCatalog.Get(award.FurnitureId)?.Honor == true && HonorAwardFor(award.FurnitureId) == null)
                {
                    _honorFurnitureAwards.Add(award.Copy());
                    Flags.Add("honor:" + award.FurnitureId);
                }
        }
    }
}
