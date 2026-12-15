using System;
using PCShopSell.Core.Session;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void ShowFriendQuestion(TalkCtx ctx, string id, FriendChapter chapter, bool remote, Action<string> reply)
        {
            var session = S;
            ctx.Illustration = null;
            ctx.ShowRelationshipReaction = false;
            void Answer(int choice)
            {
                if (S != session) return;
                var line = session.AnswerFriendChapter(id, chapter, choice, remote);
                reply(line ?? "改天再聊吧。");
            }
            ctx.Show(chapter.Question,
                new TalkOpt { Id = "FriendPersonal", Label = session.FriendRouteOption(id, 1).Answer, Act = () => Answer(1) },
                new TalkOpt { Id = "FriendWork", Label = session.FriendRouteOption(id, 2).Answer, Act = () => Answer(2) },
                new TalkOpt { Id = "FriendLater", Label = "我再想想", Act = () => Answer(0) });
        }

        // Contacts, bar tables and messages all enter the same invitation picker.
        private void OpenQuickOuting(params string[] people)
        {
            if (people.Length == 1) OpenInvitePanel(people[0]);
            else OpenCityActivityChooser(people[0], people);
        }

        private string InvitePanelBlocker(string id) =>
            S.QuickOutingBlocker(id) == null ? null : S.CityInviteBlocker(id);

        private string OutingDepartureLabel(GameSession.QuickOuting q) =>
            (q.Place == S.CurrentPlace ? "就在这儿玩" : q.Fare.IsPositive ? $"打车出发 {q.Fare}" : "一起出发")
            + (q.Price.IsPositive ? $" · 到场付 {q.Price}" : " · 活动免费");

        private void LeaveForOuting(GameSession.QuickOuting plan, string[] people, Window window)
        {
            if (_ctrl.Placing) { Toast("请先结束摆放家具"); return; }
            bool here = S.CurrentPlace == plan.Place;
            if (!S.ConfirmQuickOuting(plan, people)) { window.RequestRebuild(); return; }
            CloseAllWindows();
            if (here && S.RunningCityActivity != null) OpenCityVenue(plan.Place, S.RunningCityActivity.Id);
        }

        private void OpenIntroducedFriend(string by, PersonCircleLink link, Window source)
        {
            if (!S.MakeFriendIntroduction(by, link.PersonId)) { source.RequestRebuild(); return; }
            _contactSel = link.PersonId;
            _contactSearch = "";
            _contactGroup = _contactSort = 0;
            CloseAllWindows();
            OpenPeopleWorkspace("contacts", w => BuildContactsContent(w));
        }
    }
}
