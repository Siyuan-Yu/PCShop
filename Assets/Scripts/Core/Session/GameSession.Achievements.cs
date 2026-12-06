using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Shop;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed partial class SaveData
    {
        public string[] earnedAchievements;
    }

    public sealed partial class GameSession
    {
        private const string AchievementDebugFlag = "achievements:debug-session";

        private readonly HashSet<string> _earnedAchievements = new(StringComparer.Ordinal);
        private readonly Dictionary<string, (int IncomeCount, int SpendCount, long IncomeCents)> _achievementLedger =
            new(StringComparer.Ordinal);
        private readonly Dictionary<int, long> _achievementDailySales = new();
        private int _achievementLedgerEntries, _achievementSales, _achievementBuildDeliveries, _achievementMeals;
        private int _achievementUsedSales, _achievementModelJobs, _achievementPetCheckins, _achievementPetSettlements;
        private long _achievementSalesCents, _achievementBestSalesDay;

        public event Action<AchievementDefinition> AchievementUnlocked;
        public IReadOnlyCollection<string> EarnedAchievements => _earnedAchievements;
        public bool AchievementsEnabled => !IsCityLifeTest && !FirstChapterTrial
            && !Flags.Contains(AchievementDebugFlag) && IncomeCount("作弊") == 0;

        public bool HasAchievement(string id) => _earnedAchievements.Contains(id);

        public void RefreshAchievements(bool notify = true)
        {
            if (IsCityLifeTest || FirstChapterTrial || Flags.Contains(AchievementDebugFlag)
                || _earnedAchievements.Count == AchievementDefinitions.Length) return;
            CollectAchievementLedger();
            if (!AchievementsEnabled) return;
            foreach (var rule in AchievementDefinitions)
                if (rule.Earned != null && !_earnedAchievements.Contains(rule.Id) && rule.Earned(this))
                    UnlockAchievement(rule, notify);
        }

        private void RecordAchievement(string id)
        {
            if (HasAchievement(id) || IsCityLifeTest || FirstChapterTrial || Flags.Contains(AchievementDebugFlag)) return;
            CollectAchievementLedger();
            if (!AchievementsEnabled) return;
            var rule = Array.Find(AchievementDefinitions, definition => definition.Id == id);
            if (rule != null) UnlockAchievement(rule, true);
        }

        private void UnlockAchievement(AchievementDefinition rule, bool notify)
        {
            if (_earnedAchievements.Add(rule.Id) && notify) AchievementUnlocked?.Invoke(rule);
        }

        private string[] SaveAchievements()
        {
            RefreshAchievements();
            return AchievementDefinitions.Where(rule => HasAchievement(rule.Id)).Select(rule => rule.Id).ToArray();
        }

        private void LoadAchievements(SaveData data)
        {
            foreach (string id in (data.earnedAchievements ?? Array.Empty<string>()).Select(CurrentAchievementId))
                if (AchievementIds.Contains(id)) _earnedAchievements.Add(id);
            CollectAchievementLedger();
            if (!HasAchievement(FourCapitalStakesAchievement) && AchievementsEnabled
                && CapitalStakeCount >= DistrictNarrativeCatalog.CapitalCompanyCount)
                _earnedAchievements.Add(FourCapitalStakesAchievement);
        }

        private void CollectAchievementLedger()
        {
            var entries = Ledger.Entries;
            for (; _achievementLedgerEntries < entries.Count; _achievementLedgerEntries++)
            {
                var entry = entries[_achievementLedgerEntries];
                var sums = _achievementLedger.GetValueOrDefault(entry.Category);
                if (entry.Amount.IsNegative)
                {
                    sums.SpendCount++;
                    _achievementLedger[entry.Category] = sums;
                    continue;
                }
                if (!entry.Amount.IsPositive) continue;

                sums.IncomeCount++;
                sums.IncomeCents += entry.Amount.Cents;
                _achievementLedger[entry.Category] = sums;
                if (entry.ShopId == null) continue;

                if (entry.Category == FinanceReport.PetBoardingCategory && entry.SourceEventId?.StartsWith("pet:", StringComparison.Ordinal) == true)
                {
                    if (entry.SourceEventId.EndsWith(":advance", StringComparison.Ordinal)) _achievementPetCheckins++;
                    else _achievementPetSettlements++;
                }

                bool paidMeal = entry.Category == "餐饮" && entry.Attribution.TransactionKind == "销售";
                if (paidMeal) _achievementMeals++;
                if (!paidMeal && entry.Category != ShopSimulation.SalesCategory && entry.Category != ShopSimulation.BuildCategory
                    && entry.Category != "品牌订单") continue;

                if (entry.Category == ShopSimulation.BuildCategory && entry.SourceEventId?.StartsWith("build:", StringComparison.Ordinal) == true)
                    _achievementBuildDeliveries++;
                if (entry.Memo?.StartsWith("模型委托 · ", StringComparison.Ordinal) == true) _achievementModelJobs++;
                if (entry.SourceEventId?.StartsWith("used:", StringComparison.Ordinal) == true
                    && entry.SourceEventId.EndsWith(":sale", StringComparison.Ordinal)) _achievementUsedSales++;
                _achievementSales++;
                _achievementSalesCents += entry.Amount.Cents;
                int day = entry.Date.TotalDays;
                long dayCents = _achievementDailySales.GetValueOrDefault(day) + entry.Amount.Cents;
                _achievementDailySales[day] = dayCents;
                _achievementBestSalesDay = Math.Max(_achievementBestSalesDay, dayCents);
            }
        }

        private int IncomeCount(string category) => _achievementLedger.GetValueOrDefault(category).IncomeCount;
        private int SpendCount(string category) => _achievementLedger.GetValueOrDefault(category).SpendCount;
        private long IncomeCents(string category) => _achievementLedger.GetValueOrDefault(category).IncomeCents;

        private int AchievementHomes() => _properties.Count(property =>
            City.HasPlace(property.PlaceId) && City.GetPlace(property.PlaceId).Kind == PlaceKind.Home);
        private bool AchievementSharedOutings(int count) => _cityActivities.Count(activity => activity.State == CityActivityPhase.Completed
            && activity.Participants.Any(person => person.ResultCaptured && person.PersonId != CityLifeCatalog.InvitationTestPersonId)) >= count;
        private bool AchievementLeagueChampion(LeagueSport sport) => _sportSeasons.Any(season =>
            season.Joined && season.Sport == sport && season.Finished && season.Table()[0].Team == 0);
        private bool AchievementFootballWin() => _sportSeasons.Any(season => season.Joined && season.Football
            && season.Rounds.Any(round => round.Complete && !round.Missed && !round.Retired
                && round.Scores[0] > round.Scores[round.Rival]));
    }
}
