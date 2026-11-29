using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void BuildRelationshipOutingButton(Transform parent, CityActivity activity, Action refresh, string returnLabel = "继续活动")
        {
            string storyPerson = activity.Participants.FirstOrDefault()?.PersonId;
            string storyLine = S.RelationshipStoryOutingDialogue(activity, storyPerson);
            var moment = S.PersonalMoment(activity);
            bool story = storyLine != null;
            string personId = story ? storyPerson : moment.PersonId;
            if (personId == null) return;
            var person = S.CityPerson(personId);
            string label = story ? "聊聊今天" : moment.Title;
            Ui.Size(Ui.Button(parent, label, () => OpenDialogue(personId, person.Name, S.CityPersonRole(personId), "", null,
                onClosed: refresh, start: ctx =>
                {
                    if (story) ShowRelationshipOutingDialogue(ctx, activity, personId, storyLine, returnLabel);
                    else ShowPersonalMoment(ctx, activity, personId, moment.Line, moment.Illustrated, returnLabel);
                }), 17, Ui.ButtonHot), -1, 40);
        }

        private void ShowRelationshipOutingDialogue(TalkCtx ctx, CityActivity activity, string personId, string line, string returnLabel)
        {
            var session = S;
            ShowRelationshipScene(ctx, personId, line, returnLabel, true, session.RelationshipStoryOutingOptions(personId),
                index => session.ReplyInRelationshipOuting(activity, personId, index));
        }

        private void ShowPersonalMoment(TalkCtx ctx, CityActivity activity, string personId, string line, bool illustrated, string returnLabel)
        {
            var session = S;
            ShowRelationshipScene(ctx, personId, line, returnLabel, illustrated, session.PersonalMomentOptions(personId, illustrated),
                index => session.ReplyInPersonalMoment(activity, personId, index));
        }

        private static EventCgFrame RelationshipIllustration(string personId) => new EventCgFrame("Relationships/" + personId);

        private static void ShowRelationshipScene(TalkCtx ctx, string personId, string line, string returnLabel, bool illustrated,
            string[] options, Func<int, string> respond)
        {
            ctx.Illustration = illustrated ? RelationshipIllustration(personId) : null;
            ctx.ShowRelationshipReaction = false;
            var replies = options.Select((label, index) => new TalkOpt
            {
                Label = label,
                Act = () =>
                {
                    string answer = respond(index);
                    ctx.Illustration = null;
                    ctx.ShowRelationshipReaction = illustrated && answer != null;
                    ctx.AlternateRelationshipReaction = index == 1;
                    ctx.Finish(answer ?? "下次有机会再聊这件事。", returnLabel);
                }
            }).ToArray();
            ctx.Show(line, replies);
        }

        private void OpenRelationshipMemory(string personId, string title)
        {
            var picture = RelationshipIllustration(personId);
            OpenWindow(title, 968, 611, w =>
            {
                BuildEventCg(w.Content, picture, 510);
            }, true);
        }

        private const string FerrisDateTitle = "湖岸最高处";
        private const string LinDinnerDateTitle = "再添一碗";

        private void BuildDateSceneMemories(Transform parent, string personId)
        {
            if (S.HasCommunityFerrisDateMemory(personId))
                Ui.Size(Ui.Button(parent, "回看 · " + FerrisDateTitle,
                    () => ReplayFerrisDate(personId), 17, Ui.ButtonSecondary,
                    !AmusementInputActive && _ctrl.Cam != null && _ctrl.World?.Places.ContainsKey(CityLifeCatalog.CommunityFerrisVenue) == true), -1, 38);
            if (S.LinDinnerDateMemoryDish(personId) is int dish)
                Ui.Size(Ui.Button(parent, "回看 · " + LinDinnerDateTitle,
                    () => OpenLinDinnerDate(dish), 17, Ui.ButtonSecondary), -1, 38);
        }

        private void ReplayFerrisDate(string personId)
        {
            if (AmusementInputActive || _ctrl.Cam == null || _ctrl.World == null
                || !_ctrl.World.Places.TryGetValue(CityLifeCatalog.CommunityFerrisVenue, out var venue)) return;
            var view = new AmusementRideCamera(venue, _ctrl.Cam, AmusementRide.FerrisWheel, 0);
            if (!TryOpenFerrisDate(view, personId)) view.Dispose();
        }

        private bool TryOpenFerrisDate(AmusementRideCamera view, string personId, CityActivity activity = null)
        {
            var session = S;
            if (!view.BeginDateShot(session, personId)) return false;
            bool replay = activity == null;
            bool heldHands = replay && session.CommunityFerrisDateHeldHands(personId);
            string HoldHands()
            {
                string reply = session.InteractWithActivityPartner(activity.Id, true);
                heldHands = reply != null;
                return reply;
            }

            OpenDateScene(FerrisDateTitle, personId, 7.8f,
                ("那条贴着湖拐过去的路，就是我们刚才走过来的地方。", replay && heldHands
                    ? "再牵一会儿吧。还没到下去的时候。" : "再陪我看一会儿吧。"),
                stage =>
                {
                    var screen = BuildActivityCgFrame(stage, "FerrisDateShot", null);
                    var image = Ui.Rect(screen, "CabinView").Fill().gameObject.AddComponent<RawImage>();
                    image.texture = view.Texture;
                    image.raycastTarget = false;
                    return elapsed => view.RenderDateShot(elapsed, heldHands);
                },
                live: replay ? null : () => session.CommunityFerrisDatePartner(activity) == personId,
                complete: replay ? null : () => session.RememberCommunityFerrisDate(activity),
                close: replay ? view.Dispose : view.EndDateShot,
                holdHands: replay || session.HasActivityPartnerInteraction(activity, true) ? null : HoldHands);
            return true;
        }

        private void OpenLinDinnerDate(int dish, CityActivity activity = null)
        {
            var session = S;
            OpenDateScene(LinDinnerDateTitle, GameSession.LinDinnerDatePerson, 6f,
                ("手机先放这儿。今天慢慢吃。", "第二碗给你。下回你想来，直接叫我。"),
                stage => BuildRestaurantMealCg(stage, new[] { GameSession.LinDinnerDatePerson },
                    DinnerDishArt(dish), dateScene: true),
                live: activity == null ? null : () => session.IsLinDinnerDate(activity),
                complete: activity == null ? null : () => session.RememberLinDinnerDate(activity));
        }

        private void OpenDateScene(string title, string personId, float duration, (string Start, string End) lines,
            Func<RectTransform, Action<float>> buildScene, Func<bool> live = null, Action complete = null,
            Action close = null, Func<string> holdHands = null)
        {
            const float decisionTime = 4.2f;
            var session = S;
            string name = session.CityPerson(personId)?.Name ?? "";
            float elapsed = 0;
            bool decided = holdHands == null;
            string reply = null;
            OpenWindow(title, 0, 0, w =>
            {
                var header = Ui.Panel(w.Content, "DateSceneHeader", Ui.Chrome).rectTransform.Anchor(0, .92f, 1, 1);
                Ui.Label(header, title, 25, TextAnchor.MiddleCenter, Ui.ChromeGold).rectTransform.Fill();
                var stage = Ui.Rect(w.Content, "DateSceneImage").Anchor(.035f, .13f, .965f, .905f);
                var animate = buildScene(stage);
                var footer = Ui.Panel(w.Content, "DateSceneFooter", Ui.Chrome).rectTransform.Anchor(.035f, .026f, .965f, .112f);
                var subtitle = Ui.Label(footer, "", 19, color: Ui.ChromeInk);
                subtitle.rectTransform.Anchor(.025f, 0, .65f, 1);

                bool Available() => S == session && !session.IsGameOver && (live?.Invoke() ?? true);
                void Finish()
                {
                    if (Available()) complete?.Invoke();
                    w.Close();
                }

                var skip = Ui.Button(footer, "跳过", Finish, 17, Ui.ButtonSecondary);
                ((RectTransform)skip.transform).Anchor(.90f, .14f, .983f, .86f);
                var options = Ui.Row(footer, -1, 8).Anchor(.655f, .14f, .89f, .86f);
                if (holdHands != null)
                {
                    Ui.Size(Ui.Button(options, "牵手", () =>
                    {
                        if (decided || !Available()) return;
                        reply = holdHands();
                        decided = true;
                    }, 17, Ui.ButtonHot), 0, -1, 1);
                    Ui.Size(Ui.Button(options, "继续看风景", () => decided = true, 17, Ui.ButtonSecondary), 0, -1, 1.3f);
                }

                void Draw()
                {
                    options.gameObject.SetActive(!decided && elapsed >= decisionTime);
                    subtitle.text = name + "：" + (reply ?? (elapsed < duration * .4f ? lines.Start : lines.End));
                    animate(elapsed);
                }

                Draw();
                w.RefreshContent = () =>
                {
                    if (!Available()) { w.Close(); return; }
                    if (_windows.LastOrDefault() != w || !Application.isFocused) return;
                    if (Input.GetKeyDown(KeyCode.Escape)) { Finish(); return; }
                    elapsed = Mathf.Min(decided ? duration : decisionTime, elapsed + Mathf.Min(Time.unscaledDeltaTime, .1f));
                    if (elapsed >= duration) { Finish(); return; }
                    Draw();
                };
            }, closable: false, onClosed: close, scrollContent: false, showTitleBar: false, fullScreen: true);
        }

        private void AddRelationshipStoryOption(List<TalkOpt> options, TalkCtx ctx, string personId, bool remote,
            Action<string> reply, Action<string> replyReaction)
        {
            var step = S.GetRelationshipStoryStep(personId, remote);
            if (step == RelationshipStoryStep.None || (!remote && step == RelationshipStoryStep.Appointment)) return;
            string label = step switch
            {
                RelationshipStoryStep.Invite => "聊聊见面的事",
                RelationshipStoryStep.Appointment => "查看见面日程",
                _ => "聊聊上次见面",
            };
            options.Add(new TalkOpt
            {
                Id = "RelationshipStory_" + step,
                Label = label,
                Hot = true,
                Invitation = step == RelationshipStoryStep.Invite,
                Act = () =>
                {
                    switch (step)
                    {
                        case RelationshipStoryStep.Invite:
                            var (text, start) = S.PrepareRelationshipStoryInvitation(personId, remote);
                            if (start < 0) { reply(text); break; }
                            ctx.Show(text,
                                new TalkOpt { Label = "约好时间", Hot = true, Act = () => reply(S.AcceptRelationshipStoryInvitation(personId, start, remote)) },
                                new TalkOpt { Label = "改天再约", Act = () => { S.DeferRelationshipStoryInvitation(personId); reply("好，等你有空再说。"); } });
                            break;
                        case RelationshipStoryStep.Appointment:
                            if (S.RelationshipStoryAppointmentId(personId) is string id) OpenCityActivityDetail(id);
                            break;
                        case RelationshipStoryStep.Decide:
                            var line = S.RelationshipStoryDecisionLine(personId);
                            if (line == null) break;
                            bool alreadyTogether = S.IsPlayerPartner(personId);
                            if (!S.RelationshipStoryOutingHasAnswer(personId)) ctx.Illustration = RelationshipIllustration(personId);
                            ctx.Show(line,
                                new TalkOpt { Label = alreadyTogether ? "我也想和你一起" : "我想和你交往", Hot = true,
                                    Blocker = S.RomanceId != null && !alreadyTogether ? "已有伴侣" : null,
                                    Act = () =>
                                    {
                                        string answer = S.ResolveRelationshipStory(personId, romantic: true);
                                        if (S.IsPlayerPartner(personId)) replyReaction(answer);
                                        else reply(answer);
                                    } },
                                new TalkOpt { Label = "继续做朋友", Blocker = alreadyTogether ? "你们正在交往" : null,
                                    Act = () => reply(S.ResolveRelationshipStory(personId, romantic: false)) },
                                new TalkOpt { Label = "让我再想想", Act = () => reply("好，等你想聊的时候再说。") });
                            break;
                    }
                }
            });
        }
    }
}
