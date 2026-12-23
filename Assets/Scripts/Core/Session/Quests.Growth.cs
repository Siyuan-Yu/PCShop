using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Session
{
    public enum QuestTarget
    {
        Agency, Renovate, Stock, Market, Counter, Staff, PhoneShop, Upgrades, Mall,
        Pricing, Orders, Restock, Finance, Enterprise, Direct, Ventures, Park, Creators, Property, Cooker, Bed, ScooterDealer, CommunityGoal, RacingEnrollment, BankSecurities, VenueSponsorship, BarStockInvite
    }

    public static partial class Quests
    {
        public static readonly string[] Chapters = { "起步开店", "整机生意", "学会放手", "扩大经营", "电脑乐园", "自选路线" };

        private static QuestDef Step(string id, int chapter, QuestTarget target, string title, string brief,
            string hint, Func<GameSession, bool> done, Func<GameSession, string> progress,
            bool lesson = false, Func<GameSession, bool> ready = null) => new QuestDef
        {
            Id = id, Chapter = chapter, Target = target, Title = title, Short = brief, Hint = hint,
            Done = done, Progress = progress, Lesson = lesson, LessonReady = ready
        };

        private static IEnumerable<QuestDef> GrowthSteps()
        {
            yield return Step("pricing", 1, QuestTarget.Pricing, "试着调一次价", "在「定价」里改一个价格，再点确认",
                $"任选一种：拖动滑杆后点{K("「确认统一加价」")}，或调整一件商品后点{K("「确定」")}。",
                s => s.Flags.Contains("tutorial:pricing-confirmed") || s.QuestLessonRead("pricing"), null);
            yield return Step("workbench", 1, QuestTarget.Renovate, "准备整机工作区", $"摆好{K("装机台")}和{K("展示桌")}",
                $"有了它们才能{K("接整机单")}。",
                s => s.PlacedFixtures(FixtureKind.Bench) > 0 && s.PlacedFixtures(FixtureKind.Display) > 0,
                s => $"装机台 {Math.Min(1, s.PlacedFixtures(FixtureKind.Bench))}/1 · 展示桌 {Math.Min(1, s.PlacedFixtures(FixtureKind.Display))}/1");
            yield return Step("build", 1, QuestTarget.Orders, "交付第一台订单电脑", "装好一台顾客订的电脑",
                $"注意{K("截止时间")}，超时作废。",
                null, BuildProgress);
            yield return Step("restock", 2, QuestTarget.Restock, "让补货有预算", $"设置 网购 {K("自动补货")}",
                $"设好{K("每日预算")}，{K("保留至少 7 天")}运营资金。",
                s => s.HasShop && s.AppBlocker(PhoneApps.Shop) == null && s.RestockTargets.Any() && s.RestockDailyBudgetYuan > 0 && s.RestockReserveDays >= 7,
                null);
            yield return Step("automation", 2, QuestTarget.Staff, "把装机交给店员", $"安排一名{K("装机员")}",
                $"在「员工」安排{K("装机员")}，开启{K("「自动装机」")}。",
                s => s.Assembler != null && s.AutoBuildEnabled,
                null);
            yield return Step("cashflow", 2, QuestTarget.Finance, "留住能周转的现金", "看懂资产与负债",
                $"净资产{K("不等于能花的现金")}。",
                s => s.QuestLessonRead("cashflow"), null, true);
            yield return Step("enterprise", 3, QuestTarget.Enterprise, "完成第一份企业合同", "按时交齐一份企业合同",
                $"先交 {K("5% 保证金")}，{K("按时交齐")}才退还并有奖励。",
                s => s.EnterpriseContracts.Any(c => !c.PersonalReferral && c.Settled && c.Completed == c.Count && c.Failed == 0)
                    || s.CityReferrals.Any(o => o.Count > 1 && o.Fulfilled), EnterpriseProgress);
            yield return Step("direct", 3, QuestTarget.Direct, "建立稳定直供", $"和{K("周维成")}签直供，进一次货",
                $"直供进价为市场价的 {K("84%")}。",
                null,
                s => s.DirectAgreement ? null : $"名望 {s.PlayerShop.Reputation:0}/10 · 周维成交情 {s.Relation(Npcs.Zhou)}/40");
            yield return Step("branch", 3, QuestTarget.Ventures, "开设第一家托管门店", $"开一家{K("托管门店")}",
                $"{K("留足主店的周转资金")}再开。",
                s => s.ManagedVentures.Any(v => !s.IsParkVenture(v)),
                s => $"名望 {s.PlayerShop.Reputation:0}/12");
            yield return Step("branch_review", 3, QuestTarget.Ventures, "检查分店第一天结算", "看分店第一天的结算",
                $"看{K("收入能否覆盖成本")}。",
                s => s.QuestLessonRead("branch_review"), null,
                true, s => s.ManagedVentures.Any(v => !s.IsParkVenture(v) && v.LastSettledDay > v.OpenDay));
            yield return Step("park_plan", 4, QuestTarget.Park, "核对园区预算", "了解园区的总花费",
                $"要{K("名望 35")}，买地加改造至少 {K("¥350,000")}。",
                s => s.QuestLessonRead("park_plan"), null, true);
            yield return Step("park", 4, QuestTarget.Park, "迎来园区第一家店", "让园区第一家店入驻",
                $"先开一家，{K("按现金流再扩")}。",
                s => s.HasPark && s.ManagedVentures.Any(s.IsParkVenture), ParkProgress);
            yield return Step("creator", 5, QuestTarget.Creators, "签下一位品牌代言人", $"和主播谈一次{K("代言合约")}",
                $"{K("到桥东 MCN 拿名片后联系主播")}。",
                s => s.KolStreaming.Contracts.Length > 0 || s.CreatorPartners.Any(c => c.CampaignUntilDay > 0), null);
            yield return Step("property_lesson", 5, QuestTarget.Property, "看懂住房与物业选择", "比较租住、全款买房和收租",
                $"{K("别把周转资金都压进物业")}。",
                s => s.QuestLessonRead("property_lesson"), null, true);
        }

        private static string BuildProgress(GameSession s)
        {
            var order = s.PlayerShop.Orders.OrderBy(o => o.DueAt.TotalMinutes).FirstOrDefault();
            return order == null ? null : $"订单 #{order.Id} · {s.Clock.OrderDeadlineText(order.DueAt.TotalMinutes)}";
        }
        private static string EnterpriseProgress(GameSession s)
        {
            var active = s.EnterpriseContracts.FirstOrDefault(c => !c.PersonalReferral && c.Accepted && !c.Settled);
            return active == null ? null : $"已交 {active.Completed}/{active.Count} · {s.Clock.OrderDeadlineText(active.DueMinute)}";
        }
        private static string ParkProgress(GameSession s) =>
            s.HasPark && s.Clock.Today.TotalDays < s.ParkReadyDay ? $"改造中，还需 {s.ParkReadyDay - s.Clock.Today.TotalDays} 天" : null;
    }

    public sealed partial class GameSession
    {
        private const string QuestCompletionNoticePrefix = "tutorial:completion-pending:";
        private int _phoneQuestEarliestDay, _scooterQuestEarliestDay, _bankQuestEarliestDay;

        private static class QuestCompletionNotices
        {
            // Issuing the second-shop task ends the guided opening.
            internal static readonly (QuestDef Quest, string Flag)[] OpeningEntries = Quests.All
                .TakeWhile(q => q.Id != "second_shop")
                .Where(q => q.Id != BarStockInviteKind)
                .Select(q => (q, QuestCompletionNoticePrefix + q.Id)).ToArray();

            internal static readonly HashSet<string> OpeningIds = OpeningEntries.Select(entry => entry.Quest.Id).ToHashSet();
        }

        public bool QuestCompleted(string id) => Flags.Contains("tutorial:" + id);
        public bool QuestSkipped(string id) => Flags.Contains("tutorial:skipped:" + id);
        public bool QuestRewardReceived(string id) => Ledger.HasSource(Quests.CashRewardSource(id));
        public Money? PaidQuestReward(string id) => Ledger.AmountForSource(Quests.CashRewardSource(id));
        public bool QuestLessonRead(string id) => Flags.Contains("tutorial:read:" + id);

        public IEnumerable<QuestDef> OtherIssuedQuests(string currentId, Func<string, object[], string> format)
        {
            foreach (var quest in Quests.All)
            {
                if (quest.Id == currentId || QuestCompleted(quest.Id) || quest.Chapter > 0 && RetailKind != "computer"
                    || !Flags.Contains("tutorial:issued:" + quest.Id) || !QuestStageReady(quest)) continue;
                yield return Quests.ForShop(quest, this, format);
            }
        }

        public QuestDef PendingQuestCompletion()
        {
            foreach (var (quest, flag) in QuestCompletionNotices.OpeningEntries)
            {
                // Keep the first-sale handoff for older saves still in the opening guide.
                if (quest.Id == "sale")
                {
                    if (OpeningSaleCompletionPending && (!OpeningGuidesFinished || Flags.Contains(OpeningSaleCompletionFlag)))
                        return quest;
                }
                else if (Flags.Contains(flag) && Ledger.HasSource(Quests.CashRewardSource(quest.Id)))
                    return quest;
            }
            return null;
        }

        public void ConfirmQuestCompletion(string id)
        {
            if (id == "sale") ConfirmOpeningSaleCompletion();
            else Flags.Remove(QuestCompletionNoticePrefix + id);
        }

        private bool CompleteQuest(QuestDef quest)
        {
            if (!Flags.Add("tutorial:" + quest.Id)) return false;
            bool newReward = !Ledger.HasSource(Quests.CashRewardSource(quest.Id));
            CreditQuestReward(quest.Id, quest.Title);
            quest.Grant?.Invoke(this);
            // Start the wait after both the first sale and the staffing lesson are complete, in either order.
            if ((quest.Id == "sale" || quest.Id == "hire") && QuestCompleted("sale") && QuestCompleted("hire"))
                _phoneQuestEarliestDay = Clock.Today.TotalDays + 1;
            if (quest.Id == "phone") _scooterQuestEarliestDay = Clock.Today.TotalDays + 1;
            if (quest.Id == "qr") _bankQuestEarliestDay = Clock.Today.TotalDays + 1;
            if (newReward && !OpeningGuidesFinished && QuestCompletionNotices.OpeningIds.Contains(quest.Id))
            {
                if (quest.Id == "sale") Flags.Add(OpeningSaleCompletionFlag);
                else Flags.Add(QuestCompletionNoticePrefix + quest.Id);
            }
            if (newReward && StreetOpening && !OpeningGuidesFinished && QuestCompletionNotices.OpeningIds.Contains(quest.Id))
            {
                // The sale receipt lists revenue and subsidy separately.
                if (quest.Id == "first_meal" && Backpack.Food.Packed.Count > 0)
                    SayFormatted($"背包里有 {Backpack.Food.Packed.Count} 个饭盒  ·  开店补助 +{Quests.CashFor(quest.Id)}");
                else if (quest.Id != "sale")
                {
                    string extra = quest.RewardFor?.Invoke(this) ?? quest.Reward;
                    string note = string.IsNullOrEmpty(extra) ? "" : "  ·  " + extra;
                    SayFormatted($"开店补助到账  +{Quests.CashFor(quest.Id)}{note}");
                }
            }
            else if (newReward)
            {
                string reward = quest.RewardText(this, formatCash: cash => PresentText(NoticeRenderer, (FormattableString)$"现金 {cash}"));
                SayFormatted($"任务完成「{quest.Title}」，奖励 {reward}。");
            }
            return true;
        }

        private void CreditQuestReward(string id, string title)
        {
            const string category = "任务奖励";
            if (QuestRewardReceived(id)) return; // Older saves can carry a different payout.
            Ledger.Credit(Clock.Today, category, Quests.CashFor(id), title,
                new LedgerAttribution(LedgerBusinessKind.Personal, sourceEventId: Quests.CashRewardSource(id),
                    transactionKind: category));
        }

        private void RecordConfirmedShopPricing()
        {
            if (InPlayerShop && !QuestCompleted("pricing") && Flags.Add("tutorial:pricing-confirmed"))
                RefreshQuestProgress();
        }
        public void RefreshQuestProgress()
        {
            if(PendingShopKindPlaceId!=null)return;
            if (!OpeningGuidesFinished && _shops.Count >= 2 && OperatingStorefrontCount >= 2)
                Flags.Add(OpeningGuidesFinishedFlag);
            MigrateOpeningRewards();
            MigrateOpeningStockProgress();
            MigrateSecondhandShelfProgress();
            MigrateRestaurantShelfProgress();
            MigrateOpeningShelfSetup();
            // Ignore the old directory's arbitrary selection/skip state, preserving real achievements.
            Flags.RemoveWhere(f => f.StartsWith("tutorial:track:", StringComparison.Ordinal) || f.StartsWith("tutorial:defer:", StringComparison.Ordinal));
            // Observe every milestone, including out-of-order achievements; all flags use the existing save format.
            foreach (var q in Quests.All)
            {
                if (QuestCompleted(q.Id)) continue;
                // Social invitations are opportunities. Opening a shop is an independent achievement.
                if (q.Done?.Invoke(this) == true) CompleteQuest(q);
                else if (q.Skip?.Invoke(this) == true)
                {
                    Flags.Add("tutorial:skipped:" + q.Id);
                    Flags.Add("tutorial:" + q.Id);
                }
            }
            RefreshVenueSponsorGuide();
            RefreshVenueSponsorSideQuest();
        }
        public void VisitQuestTarget(QuestTarget target)
        {
            var q = CurrentQuest();
            if (q != null && q.Target == target) Flags.Add("tutorial:visited:" + q.Id);
        }
        public bool CanCompleteQuestLesson(string id)
        {
            var q = Quests.Get(id);
            return !IsGameOver && q != null && q.Lesson && CurrentQuest()?.Id == id
                && Flags.Contains("tutorial:visited:" + id) && (q.LessonReady == null || q.LessonReady(this));
        }
        public bool CompleteQuestLesson(string id)
        {
            if (!CanCompleteQuestLesson(id)) return false;
            Flags.Add("tutorial:read:" + id);
            if (id == BankLessonId)
            {
                ScheduleOpeningStockReport();
                PrepareBarStockQuest();
            }
            RefreshQuestProgress();
            return true;
        }
        private bool OpeningQuestTimeReached(int earliestDay) =>
            earliestDay <= 0 || Clock.Now >= GameTimestamp.From(new GameDate(earliestDay), 8 * 60);

        private bool QuestStageReady(QuestDef q)
        {
            if (IsGameOver) return false;
            if (FirstChapterTrial && (q.Target == QuestTarget.Park || q.Target == QuestTarget.Creators)) return false;
            if (q.Chapter == 0)
            {
                // Basic instructions follow actual opening progress, never an old manually pinned task.
                if (!HasShop && q.Id != "rent" && q.Target is not (QuestTarget.Cooker or QuestTarget.CommunityGoal or QuestTarget.BarStockInvite))
                    return false;
                if (!Quests.All.TakeWhile(x => x.Id != q.Id).All(x => x.Id is "scooter" or BarStockInviteKind or VenueSponsorGuideId || QuestCompleted(x.Id))) return false;
                if (q.Id == VenueSponsorGuideId)
                    return VenueSponsorGuideSupported && DistrictAccessBlocker(VenueSponsorGuidePlace) == null;
                if (Flags.Contains("tutorial:issued:" + q.Id)) return true;
                return q.Id switch
                {
                    "phone" => OpeningQuestTimeReached(_phoneQuestEarliestDay) && Ledger.CanAfford(2 * PhonePrice),
                    "scooter" => OpeningQuestTimeReached(Math.Max(_phoneQuestEarliestDay, _scooterQuestEarliestDay))
                        && Ledger.CanAfford(2 * Money.FromYuan(MotorCatalog.Legacy(VehicleKind.EBike).Price)),
                    "bank_securities" => OpeningQuestTimeReached(_bankQuestEarliestDay),
                    BarStockInviteKind => OpeningQuestTimeReached(_barStockQuestEarliestDay),
                    "second_shop" => SecondStorefrontQuestReady(),
                    _ => true
                };
            }
            if (FirstChapterTrial || !HasShop || Quests.All.Any(x => x.Chapter == 0 && x.Id is not ("scooter" or BarStockInviteKind or VenueSponsorGuideId) && !QuestCompleted(x.Id))) return false;
            // Once a real milestone has issued a task, a temporary cash/reputation dip won't erase it.
            if (Flags.Contains("tutorial:issued:" + q.Id)) return true;
            switch (q.Id)
            {
                case "pricing": return true;
                case "workbench": return QuestCompleted("pricing");
                case "build": return QuestCompleted("workbench");
                case "restock": return QuestCompleted("build") && HasSmartphone;
                case "automation": return QuestCompleted("restock") && (Employee != null || Assembler != null);
                case "cashflow": return QuestCompleted("automation") || TotalDebt.IsPositive || ManagedVentures.Count > 0;
            }
            if (!QuestCompleted("cashflow")) return false;
            switch (q.Id)
            {
                case "enterprise": return HasSmartphone && PlayerShop.Reputation >= 8;
                case "direct": return HasSmartphone && (DirectAgreement || DirectAgreementBlocker == null);
                case "branch": return Listings.Any(l => Ventures.All.Any(v => VentureBlocker(l.PlaceId, v.Id) == null));
                case "branch_review": return ManagedVentures.Any(v => !IsParkVenture(v) && v.LastSettledDay > v.OpenDay);
                case "park_plan": return HasPark || (QuestCompleted("branch_review") && Listings.Any(l => ParkPurchaseBlocker(l) == null));
                case "park": return QuestCompleted("park_plan") && (HasPark || Listings.Any(l => ParkPurchaseBlocker(l) == null));
                case "creator": return KolAmbassadorAccessBlocker == null;
                case "property_lesson": return HomeTier > 0 || OwnedProperties.Count > 0 || Ledger.Balance >= HomePurchasePrice.Scale(.3);
                default: return false;
            }
        }
    }
}
