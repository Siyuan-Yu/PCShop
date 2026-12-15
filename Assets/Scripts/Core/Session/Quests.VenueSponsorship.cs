using System.Linq;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public enum SponsorGuideStep { Inactive, Talk, Activities, Sponsor }

    public static partial class Quests
    {
        private static QuestDef CreateVenueSponsorGuide() => new QuestDef
        {
            Id = GameSession.VenueSponsorGuideId,
            Title = "认识街坊活动",
            Target = QuestTarget.VenueSponsorship,
            Short = "去街坊餐厅找杜建川聊一聊。",
            Hint = "到街坊餐厅与杜建川交谈，再查看「近期活动」和赞助方案。无需出资。",
            Skip = s => s.QuestCompleted("third_shop") || s.QuestCompleted("second_shop") && !s.VenueSponsorGuideSupported
        };

        public static readonly QuestDef VenueSponsorSideQuest = new QuestDef
        {
            Id = "three_shop_sponsorships",
            Title = "让三家店参与街坊活动",
            Target = QuestTarget.VenueSponsorship,
            Short = "用任意 3 家店各赞助并完成一场活动。",
            Hint = "由 3 家不同门店各赞助 1 场活动，待活动结束。到场可选。",
            Progress = s => $"已完成赞助 {s.VenueSponsorSideQuestShopCount}/{GameSession.VenueSponsorSideQuestShopGoal} 家",
            ProgressCopy = s => $"已完成赞助 {s.VenueSponsorSideQuestShopCount}/{GameSession.VenueSponsorSideQuestShopGoal} 家",
            Done = s => s.VenueSponsorSideQuestShopCount >= GameSession.VenueSponsorSideQuestShopGoal
        };
    }

    public sealed partial class GameSession
    {
        internal const int VenueSponsorSideQuestShopGoal = 3;
        internal int VenueSponsorSideQuestShopCount => System.Math.Min(VenueSponsorSideQuestShopGoal,
            _venueSponsorships.Where(a => a.FeeCents > 0 && a.Completed && !a.Cancelled && !string.IsNullOrEmpty(a.ShopId))
                .Select(a => string.IsNullOrEmpty(a.ShopAccount)
                    ? ShopAt(a.ShopId)?.SalesAccountId ?? a.ShopId
                    : a.ShopAccount)
                .Distinct().Count());

        public bool VenueSponsorSideQuestAvailable => QuestCompleted("third_shop");

        private void RefreshVenueSponsorSideQuest()
        {
            if (IsGameOver || !VenueSponsorSideQuestAvailable) return;
            var quest = Quests.VenueSponsorSideQuest;
            if (QuestCompleted(quest.Id)) return;
            if (quest.Done(this)) CompleteQuest(quest);
            else if (Flags.Add("tutorial:issued:" + quest.Id))
                Say($"可选支线「{quest.Title}」已加入任务。{quest.Progress(this)}。");
        }

        internal const string VenueSponsorGuideId = "venue_sponsorship";
        private const string SponsorGuideIssued = "tutorial:issued:" + VenueSponsorGuideId;
        private const string SponsorGuideTalked = "tutorial:venue-sponsorship:talked";
        private const string SponsorGuideViewedActivities = "tutorial:venue-sponsorship:activities";
        private const string BankLessonId = "bank_securities";
        public const string VenueSponsorGuidePlaceId = "life_restaurant";
        public const string VenueSponsorGuidePersonId = "life_chef";
        private const int VenueSponsorGuideIntroFamiliarity = 29;
        public SponsorGuideStep VenueSponsorGuideStep => !QuestCompleted("second_shop")
            || !Flags.Contains(SponsorGuideIssued) || QuestCompleted(VenueSponsorGuideId)
            ? SponsorGuideStep.Inactive : Flags.Contains(SponsorGuideViewedActivities) ? SponsorGuideStep.Sponsor
            : Flags.Contains(SponsorGuideTalked) ? SponsorGuideStep.Activities : SponsorGuideStep.Talk;

        private Place VenueSponsorGuidePlace => City.HasPlace(VenueSponsorGuidePlaceId)
            ? City.GetPlace(VenueSponsorGuidePlaceId) : null;
        internal bool VenueSponsorGuideSupported => HasVenueSponsorship(VenueSponsorGuidePlace)
            && CityPerson(VenueSponsorGuidePersonId) != null;
        private bool VenueSponsorGuideContactOnDuty => IsOnDutyVenueNpc(VenueSponsorGuidePlace, CityPersonState(VenueSponsorGuidePersonId));
        // 路过餐厅、赴约或吃饭都不接管界面。只在主动跟随引导的这次到店显示教学。
        private bool _sponsorGuideRequested;
        public bool VenueSponsorGuidePaused => _sponsorGuideRequested && CanFollowVenueSponsorGuide
            && PendingVenueActivity(CurrentPlace) == null && OnsiteActivityAt(CurrentPlace) == null;

        private bool CanFollowVenueSponsorGuide => VenueSponsorGuideStep != SponsorGuideStep.Inactive && CurrentPlace != null
            && CurrentPlace.Id == VenueSponsorGuidePlaceId && CanFollowTutorial && HasVenueSponsorship(CurrentPlace)
            && MyShops.Any() && VenueSponsorGuideContactOnDuty && !AutomaticMealAt(CurrentPlace);

        private void RefreshVenueSponsorGuide()
        {
            if (QuestCompleted(VenueSponsorGuideId) || Flags.Contains(SponsorGuideIssued)
                || !QuestStageReady(Quests.Get(VenueSponsorGuideId)))
                return;
            Flags.Add(SponsorGuideIssued);
            Meet(VenueSponsorGuidePersonId, VenueSponsorGuideIntroFamiliarity);
        }

        public QuestDef VenueSponsorGuideQuest()
        {
            var step = VenueSponsorGuideStep;
            var venue = VenueSponsorGuidePlace;
            if (step == SponsorGuideStep.Inactive || IsGameOver || !HasVenueSponsorship(venue) || !MyShops.Any()) return null;
            var quest = Quests.Get(VenueSponsorGuideId).Copy();
            quest.GuideDestination = venue;
            quest.Short = step switch
            {
                SponsorGuideStep.Activities => "打开「近期活动」。",
                SponsorGuideStep.Sponsor => "打开「赞助活动」，查看赞助方案。",
                _ when VenueSponsorGuideContactOnDuty => quest.Short,
                _ => "杜建川还没到岗，等他值班时再去聊。"
            };
            quest.Progress = _ => step == SponsorGuideStep.Talk
                ? "杜建川通常 09:00–18:00 值班"
                : step == SponsorGuideStep.Activities ? "已交谈 · 待查看近期活动" : "已查看近期活动 · 待打开赞助方案";
            if (step == SponsorGuideStep.Talk) quest.ProgressCopy = _ => $"杜建川通常 09:00–18:00 值班";
            return quest;
        }

        private string TryFinishVenueSponsorGuideChat(string personId, bool remote)
        {
            if (remote || personId != VenueSponsorGuidePersonId || VenueSponsorGuideStep != SponsorGuideStep.Talk
                || !CanFollowVenueSponsorGuide) return null;
            double missing = VenueSponsorGuideIntroFamiliarity + 1 - RelationPoints(personId);
            if (missing > 0) AddSocialRelation(personId, missing);
            Flags.Add(SponsorGuideTalked);
            return "我们最近在筹备街坊试菜小桌。你可以先看看店里的「近期活动」，感兴趣的话也能让自己的店来赞助。";
        }

        public void ViewVenueSponsorGuideActivities(Place place)
        {
            if (place == CurrentPlace && VenueSponsorGuideStep == SponsorGuideStep.Activities && CanFollowVenueSponsorGuide)
                Flags.Add(SponsorGuideViewedActivities);
        }

        public void FinishVenueSponsorGuide(Place place)
        {
            if (place == CurrentPlace && VenueSponsorGuideStep == SponsorGuideStep.Sponsor && CanFollowVenueSponsorGuide
                && VenueSponsorGuideQuest() is QuestDef quest && CompleteQuest(quest))
                RefreshQuestProgress();
        }
    }
}
