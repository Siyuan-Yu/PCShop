using System;
using PCShopSell.Core.Session;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void ShowProjectQuestion(TalkCtx ctx, string id, GameSession.ProjectQuestion question,
            string line, bool remote, Action<string> reply)
        {
            var session = S;
            void Decide(int choice)
            {
                if (S != session) return;
                var scene = session.DecideProject(id, question, choice, remote);
                if (scene == null) { reply("改天再聊吧。"); return; }
                string plan = scene.Game == "hike" ? "好啊，咱们在旧塔小公园碰头。" : "好啊，那就去街坊餐厅，边吃边聊。";
                ShowOutingPlan(ctx, id, scene.Game, plan, reply);
            }
            ctx.Illustration = null;
            ctx.ShowRelationshipReaction = false;
            ctx.Show(line == question.Line ? line : line + "\n" + question.Line,
                new TalkOpt { Id = "ProjectOutside", Label = question.Outside.Label, Act = () => Decide(1) },
                new TalkOpt { Id = "ProjectMeal", Label = question.Meal.Label, Act = () => Decide(2) },
                new TalkOpt { Label = "先聊点别的", Act = () => reply("好，咱们慢慢想。") });
        }

        private void ShowOutingPlan(TalkCtx ctx, string id, string game, string line, Action<string> reply)
        {
            if (S.CityActivityContactBlocker(game, id) != null) { reply(line); return; }
            var plan = S.QuickOutingNow(id, game);
            var later = new TalkOpt { Label = plan == null ? "约个时间" : "约别的时间",
                Act = () => { ctx.W.Close(); OpenCityActivityOffer(game, id, preferLater: true); } };
            var chat = new TalkOpt { Label = "先聊点别的", Act = () => reply(line) };
            if (plan == null) ctx.Show(line, later, chat);
            else ctx.Show(line,
                new TalkOpt { Id = DialogueInviteActivity, Mainline = true,
                    Label = OutingDepartureLabel(plan) + $" · {plan.Game.Minutes} 分钟",
                    Act = () => LeaveForOuting(plan, new[] { id }, ctx.W) }, later, chat);
        }

        private void ShowFriendQuestion(TalkCtx ctx, string id, FriendChapter chapter, bool remote, Action<string> reply)
        {
            var session = S;
            ctx.Illustration = null;
            ctx.ShowRelationshipReaction = false;
            void Answer(int choice)
            {
                if (S != session) return;
                var line = session.AnswerFriendChapter(id, chapter, choice, remote);
                if (line != null && choice > 0 && session.ChapterRoute(id) is { } route)
                    ShowOutingPlan(ctx, id, route.Game, line, reply);
                else reply(line ?? "改天再聊吧。");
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

        // 通讯录与来信卡使用同一份提议。自己发起邀约时仍能自由选活动。
        private bool TryOpenSuggestedActivity(string id, string game)
        {
            if (string.IsNullOrEmpty(game) || game == "race" || S.InvitedGame(id) != game
                || CityLifeCatalog.Activity(game) is not { } plan || !S.City.HasPlace(plan.VenueId)
                || S.CityActivityContactBlocker(game, id) != null) return false;
            S.ReadFriendMessage(id);
            OpenCityActivityOffer(game, id);
            return true;
        }

        private string InvitePanelBlocker(string id) =>
            S.QuickOutingBlocker(id) == null ? null : S.CityActivityContactBlocker(S.ChapterRoute(id)?.Game ?? S.InvitedGame(id), id);

        private string OutingDepartureLabel(GameSession.QuickOuting q) =>
            (q.Place == S.CurrentPlace ? "就在这儿玩" : q.Fare.IsPositive ? $"打车出发 {q.Fare}" : "一起出发")
            + (q.Price.IsPositive ? $" · 到场付 {q.Price}" : " · " + (LeisurePrice(q.Game.Id) ?? "活动免费"));

        private void LeaveForOuting(GameSession.QuickOuting plan, string[] people, Window window)
        {
            if (_ctrl.Placing) { Toast("请先结束摆放家具"); return; }
            bool here = S.CurrentPlace == plan.Place;
            if (!S.ConfirmQuickOuting(plan, people)) { window.RequestRebuild(); return; }
            CloseAllWindows();
            if (here && S.RunningCityActivity != null) OpenCityVenue(plan.Place, S.RunningCityActivity.Id);
        }

        // 只在交谈中顺势提到一个人。答应以前不揭开名片，不改变双方关系。
        private void OfferIntroduction(TalkCtx ctx, string by, PersonCircleLink link, System.Action<string> reply)
        {
            string name = link.Name;
            string reason = (by, link.PersonId) switch
            {
                ("res_grandpa", "res_pharm") => "我常去药房找何正康拿药。有回看见他柜台底下搁了根鱼竿，一聊才知道，他也爱上青湾钓鱼。我帮你问问他，留个电话？",
                ("res_grandpa", "resident_penglan") => "公园那条长椅，是彭兰跟我一块儿挪到树荫底下的。你要去坐坐，我介绍你俩认识？",
                _ when link.Relationship.Contains("饭友") => $"我吃饭老碰见{name}，后来索性就拼桌了。要我问问他，给你俩留个电话吗？",
                _ when link.Relationship.Contains("同事") => $"我跟{name}一块儿上班，收工了常聊两句。要不要我牵个线？",
                _ when S.CitySamePlace(link.PersonId) => $"真巧，{name}也在这儿。要不要我给你们介绍一下？",
                _ when S.MarketTalkTopic(link.PersonId) is string field => $"要打听{field}的事，可以问问{name}。我帮你问问，方便留个电话吗？",
                _ => $"我有个朋友叫{name}，做{S.CityPersonRole(link.PersonId)}的。要不要我问问，方便留个电话吗？"
            };
            ctx.Show(reason, new TalkOpt { Label = "好啊，帮我问问", Act = () =>
                reply(S.MakeFriendIntroduction(by, link.PersonId) ? $"{name}说好啊，号码发给你了。" : "回头有机会再说吧。") },
                new TalkOpt { Label = "下次吧", Act = () => reply("行，那就下次。") });
        }
    }
}
