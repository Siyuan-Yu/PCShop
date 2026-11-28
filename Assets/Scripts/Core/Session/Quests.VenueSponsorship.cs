using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public enum SponsorGuideStep { Inactive, Talk, Activities, Sponsor }

    public static partial class Quests
    {
        public static readonly QuestDef VenueSponsorSideQuest = new QuestDef
        {
            Id = "three_shop_sponsorships",
            Title = "让三家店参与街坊活动",
            Short = "用任意 3 家店各赞助并完成一场活动。",
            Hint = "用任意 3 家店各赞助并完成一场活动。场所负责举办，你可以选择是否到场。",
            Progress = s => $"已完成赞助 {s.VenueSponsorSideQuestShopCount}/{GameSession.VenueSponsorSideQuestShopGoal} 家",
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

        private const string VenueSponsorGuideId = "venue_sponsorship";
        private const string SponsorGuideIssued = "tutorial:issued:" + VenueSponsorGuideId;
        private const string SponsorGuideTalked = "tutorial:venue-sponsorship:talked";
        private const string SponsorGuideViewedActivities = "tutorial:venue-sponsorship:activities";
        private const string BankLessonId = "bank_securities";
        public const string VenueSponsorGuidePlaceId = "life_restaurant";
        public const string VenueSponsorGuidePersonId = "life_chef";
        private int _venueSponsorGuideEarliestDay;

        public SponsorGuideStep VenueSponsorGuideStep => !Flags.Contains(SponsorGuideIssued) || QuestCompleted(VenueSponsorGuideId)
            ? SponsorGuideStep.Inactive : Flags.Contains(SponsorGuideViewedActivities) ? SponsorGuideStep.Sponsor
            : Flags.Contains(SponsorGuideTalked) ? SponsorGuideStep.Activities : SponsorGuideStep.Talk;

        private Place VenueSponsorGuidePlace => City.HasPlace(VenueSponsorGuidePlaceId)
            ? City.GetPlace(VenueSponsorGuidePlaceId) : null;
        private bool VenueSponsorGuideContactOnDuty => IsOnDutyVenueNpc(VenueSponsorGuidePlace, CityPersonState(VenueSponsorGuidePersonId));
        public bool VenueSponsorGuidePaused => !OpeningGuidesFinished && CanFollowVenueSponsorGuide;

        private bool CanFollowVenueSponsorGuide => VenueSponsorGuideStep != SponsorGuideStep.Inactive && CurrentPlace != null
            && CurrentPlace.Id == VenueSponsorGuidePlaceId && CanFollowTutorial && HasVenueSponsorship(CurrentPlace)
            && MyShops.Any() && VenueSponsorGuideContactOnDuty && !AutomaticMealAt(CurrentPlace);

        private void RefreshVenueSponsorGuide()
        {
            if (IsGameOver || _venueSponsorGuideEarliestDay <= 0 || Clock.Today.TotalDays < _venueSponsorGuideEarliestDay
                || Flags.Contains(SponsorGuideIssued)) return;
            var venue = VenueSponsorGuidePlace;
            var profile = VenueCommunityAt(venue);
            if (profile == null || !Ledger.CanAfford(Money.FromYuan(2L * profile.MinimumFee)) || !MyShops.Any()
                || !HasVenueSponsorship(venue) || DistrictAccessBlocker(venue) != null || CityPerson(VenueSponsorGuidePersonId) == null)
                return;
            Flags.Add(SponsorGuideIssued);
            Meet(VenueSponsorGuidePersonId, VenueSponsorFamiliarity - 1);
            if (!OpeningGuidesFinished)
                Say("新任务「认识街坊活动」：去街坊餐厅找杜建川聊聊。");
        }

        public QuestDef VenueSponsorGuideQuest()
        {
            var step = VenueSponsorGuideStep;
            var venue = VenueSponsorGuidePlace;
            if (step == SponsorGuideStep.Inactive || IsGameOver || !HasVenueSponsorship(venue) || !MyShops.Any()) return null;
            return new QuestDef
            {
                Id = VenueSponsorGuideId,
                Title = "认识街坊活动",
                Target = QuestTarget.VenueSponsorship,
                GuideDestination = venue,
                Short = step switch
                {
                    SponsorGuideStep.Activities => "打开「近期活动」，看看接下来有什么活动。",
                    SponsorGuideStep.Sponsor => "打开「赞助活动」，查看赞助方案。",
                    _ when VenueSponsorGuideContactOnDuty => "去街坊餐厅找杜建川聊一聊。",
                    _ => "杜建川还没到岗，等他值班时再去聊。"
                },
                Hint = "到街坊餐厅找杜建川聊天，再查看近期活动和赞助方案。是否赞助由你决定。",
                Progress = session => step == SponsorGuideStep.Talk
                    ? $"熟悉度 {session.Relation(VenueSponsorGuidePersonId)} / {VenueSponsorFamiliarity} · 通常 09:00–18:00 值班"
                    : step == SponsorGuideStep.Activities ? "已交谈 · 待查看近期活动" : "已查看近期活动 · 待打开赞助方案",
                Done = session => session.QuestCompleted(VenueSponsorGuideId),
            };
        }

        private string TryFinishVenueSponsorGuideChat(string personId, bool remote)
        {
            if (remote || personId != VenueSponsorGuidePersonId || VenueSponsorGuideStep != SponsorGuideStep.Talk
                || !CanFollowVenueSponsorGuide) return null;
            double missing = VenueSponsorFamiliarity - RelationPoints(personId);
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
                && VenueSponsorGuideQuest() is QuestDef quest)
                CompleteQuest(quest);
        }
    }
}
