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
            var sequel = S.PartnerDate(activity);
            if (sequel.Scene != null)
            {
                Ui.Size(Ui.Button(parent, GameText.Translate(sequel.Scene.Title),
                    () => OpenPartnerDate(activity, sequel.PersonId, sequel.Chapter, sequel.Scene, sequel.Recall, onClosed: refresh),
                    17, Ui.ButtonHot), -1, 40);
                return;
            }
            bool story = storyLine != null;
            string personId = story ? storyPerson : moment.PersonId;
            if (personId == null) return;
            var person = S.CityPerson(personId);
            string label = story ? "聊聊今天" : moment.Title;
            Ui.Size(Ui.Button(parent, GameText.Translate(label), () => OpenDialogue(personId, person.Name, S.CityPersonRole(personId), "", null,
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
            RectTransform row = null;
            int count = 0;
            void Add(string label, Action open, bool enabled = true)
            {
                if (count++ % 3 == 0) row = Ui.Row(parent, 38, 8);
                Ui.Size(Ui.Button(row, GameText.Format("回看 · {0}", GameText.Translate(label)), open, 16, Ui.ButtonSecondary, enabled), 0, 38, 1);
            }

            foreach (string venue in new[] { CityLifeCatalog.CommunityFerrisVenue, CityLifeCatalog.GardenAmusementVenue })
                if (S.HasFerrisDateMemory(personId, venue))
                    Add(WheelTitle(venue), () => ReplayFerrisDate(personId, venue),
                        !AmusementInputActive && _ctrl.Cam != null && _ctrl.World?.Places.ContainsKey(venue) == true);
            if (S.LinDinnerDateMemoryDish(personId) is int dish)
                Add(LinDinnerDateTitle, () => OpenLinDinnerDate(dish));
            foreach (var memory in S.PartnerDateMemories(personId))
                Add(memory.Scene.Title, () => OpenPartnerDate(null, personId, memory.Chapter, memory.Scene, memory.OpeningRecall, memory.Choice));
            foreach (DateScene scene in Enum.GetValues(typeof(DateScene)))
            {
                var details = S.DateMemories(scene, personId).ToArray();
                if (details.Length == 0) continue;
                Add(DateTitle(scene), () =>
                {
                    if (details.Length == 1) PlayActivityDate(scene, personId, details[0]);
                    else OpenWindow(GameText.Translate(DateTitle(scene)), 610, 460, w =>
                    {
                        foreach (string detail in details)
                            Ui.Size(Ui.Button(w.Content, ScreeningLabel(detail),
                                () => PlayActivityDate(scene, personId, detail), 17), -1, 37);
                    }, fitContent: true);
                });
            }
        }

        private static string WheelTitle(string venue) => venue == CityLifeCatalog.GardenAmusementVenue ? "两座桥之间" : FerrisDateTitle;

        private void ReplayFerrisDate(string personId, string venueId)
        {
            if (AmusementInputActive || _ctrl.Cam == null || _ctrl.World == null
                || !_ctrl.World.Places.TryGetValue(venueId, out var venue)) return;
            var view = new AmusementRideCamera(venue, _ctrl.Cam, AmusementRide.FerrisWheel, 0);
            if (!TryOpenFerrisDate(view, personId, replayVenue: venueId)) view.Dispose();
        }

        private bool TryOpenFerrisDate(AmusementRideCamera view, string personId, CityActivity activity = null, string replayVenue = null)
        {
            var session = S;
            if (!view.BeginDateShot(session, personId)) return false;
            bool replay = activity == null;
            string venue = activity?.VenueId ?? replayVenue;
            bool heldHands = session.FerrisDateHeldHands(personId, venue) || session.HasActivityPartnerInteraction(activity, true);
            string HoldHands()
            {
                string reply = session.InteractWithActivityPartner(activity.Id, true);
                heldHands = reply != null;
                return reply;
            }

            OpenDateScene(WheelTitle(venue), personId, 7.8f,
                (venue == CityLifeCatalog.GardenAmusementVenue ? "从这里看，两座桥一前一后，刚好把赛道岛圈在湖心。" : "那条贴着湖拐过去的路，就是我们刚才走过来的地方。", replay && heldHands
                    ? "再牵一会儿吧。还没到下去的时候。" : "再陪我看一会儿吧。"),
                stage =>
                {
                    var screen = BuildActivityCgFrame(stage, "FerrisDateShot", null);
                    var image = Ui.Rect(screen, "CabinView").Fill().gameObject.AddComponent<RawImage>();
                    image.texture = view.Texture;
                    image.raycastTarget = false;
                    return elapsed => view.RenderDateShot(elapsed, heldHands);
                },
                live: replay ? null : () => session.FerrisDatePartner(activity) == personId,
                complete: replay ? null : () => session.RememberFerrisDate(activity),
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

        // Art review and actual dates share the same subtitle/response geometry.
        public static (RectTransform Stage, Text Subtitle, RectTransform Options, Button Skip) BuildDateSceneShell(
            Transform parent, string title, bool hasChoices, bool separateResponses)
        {
            bool responseRow = separateResponses && hasChoices;
            var header = Ui.Panel(parent, "DateSceneHeader", Ui.Chrome).rectTransform.Anchor(0, .92f, 1, 1);
            Ui.Label(header, GameText.Translate(title), 25, TextAnchor.MiddleCenter, Ui.ChromeGold).rectTransform.Fill();
            var stage = Ui.Rect(parent, "DateSceneImage").Anchor(.035f, responseRow ? .23f : .13f, .965f, .905f);
            var footer = Ui.Panel(parent, "DateSceneFooter", Ui.Chrome).rectTransform.Anchor(.035f, .026f, .965f, responseRow ? .212f : .112f);
            var subtitle = Ui.Label(footer, "", 19, color: Ui.ChromeInk);
            subtitle.resizeTextForBestFit = true;
            subtitle.resizeTextMinSize = 14;
            subtitle.resizeTextMaxSize = 19;
            subtitle.rectTransform.Anchor(.025f, responseRow ? .48f : 0, responseRow ? .975f : hasChoices ? .65f : .875f, 1);
            var skip = Ui.Button(footer, GameText.Translate("跳过"), null, 17, Ui.ButtonSecondary);
            ((RectTransform)skip.transform).Anchor(.90f, responseRow ? .07f : .14f, .983f, responseRow ? .43f : .86f);
            var options = Ui.Row(footer, -1, 8).Anchor(responseRow ? .025f : .655f, responseRow ? .07f : .14f, .89f, responseRow ? .43f : .86f);
            return (stage, subtitle, options, skip);
        }

        private void OpenDateScene(string title, string personId, float duration, (string Start, string End) lines,
            Func<RectTransform, Action<float>> buildScene, Func<bool> live = null, Action complete = null,
            Action close = null, Func<string> holdHands = null, string continueLabel = "继续看风景", Action<bool> focus = null,
            string responseLabel = "牵手", Func<string> continueReply = null, string recalledReply = null,
            Func<float, string> narration = null, float decisionAt = 4.2f, Func<float, bool> narrationIsAction = null,
            bool continuousAnimation = false, bool separateResponses = false)
        {
            float decisionTime = Mathf.Clamp(decisionAt, 0, duration);
            var session = S;
            string name = GameText.Translate(session.CityPerson(personId)?.Name) ?? "";
            float elapsed = 0;
            // Narrative time waits for an answer; the optional performance clock keeps idle motion alive.
            float animationElapsed = 0;
            bool decided = holdHands == null;
            string reply = null;
            _dateWindow = OpenWindow(GameText.Translate(title), 0, 0, w =>
            {
                bool responseRow = separateResponses && holdHands != null;
                var shell = BuildDateSceneShell(w.Content, title, holdHands != null, separateResponses);
                var animate = buildScene(shell.Stage);
                var subtitle = shell.Subtitle;
                var options = shell.Options;

                bool Available() => S == session && !session.IsGameOver && (live?.Invoke() ?? true);
                void Finish()
                {
                    if (w.Closed) return;
                    bool valid = Available();
                    w.Close();
                    if (valid) complete?.Invoke();
                }

                shell.Skip.onClick.AddListener(Finish);
                if (holdHands != null)
                {
                    Ui.Size(Ui.Button(options, GameText.Translate(responseLabel), () =>
                    {
                        if (decided || !Available()) return;
                        reply = holdHands();
                        decided = true;
                    }, 17, Ui.ButtonHot), 0, -1, 1);
                    Ui.Size(Ui.Button(options, GameText.Translate(continueLabel), () =>
                    {
                        if (decided || !Available()) return;
                        reply = continueReply?.Invoke();
                        decided = true;
                    }, 17, Ui.ButtonSecondary), 0, -1, responseRow ? 1 : 1.3f);
                }

                float lastDraw = -1;
                string lastLine = null;
                bool lastAction = false;
                void Draw()
                {
                    options.gameObject.SetActive(!decided && elapsed >= decisionTime);
                    bool action = reply == null && narrationIsAction?.Invoke(elapsed) == true;
                    string line = reply ?? narration?.Invoke(elapsed) ?? (elapsed > decisionTime ? recalledReply : null)
                        ?? (elapsed < duration * .4f ? lines.Start : lines.End);
                    if (line != lastLine || action != lastAction)
                    {
                        string copy = GameText.Dialogue(line);
                        subtitle.text = action || string.IsNullOrEmpty(copy) ? copy : GameText.Format("{0}：{1}", name, copy);
                        lastLine = line;
                        lastAction = action;
                    }
                    float drawTime = continuousAnimation ? animationElapsed : elapsed;
                    if (drawTime != lastDraw)
                    {
                        animate(drawTime);
                        lastDraw = drawTime;
                    }
                }

                Draw();
                w.RefreshContent = () =>
                {
                    if (!Available()) { w.Close(); return; }
                    bool active = _windows.LastOrDefault() == w && Application.isFocused;
                    focus?.Invoke(active);
                    if (!active) return;
                    if (Input.GetKeyDown(KeyCode.Escape)) { Finish(); return; }
                    float delta = Mathf.Min(Time.unscaledDeltaTime, .1f);
                    animationElapsed += delta;
                    elapsed = Mathf.Min(decided ? duration : decisionTime, elapsed + delta);
                    if (elapsed >= duration) { Finish(); return; }
                    Draw();
                };
            }, closable: false, onClosed: () => { _dateWindow = null; close?.Invoke(); }, scrollContent: false, showTitleBar: false, fullScreen: true,
                allowDuringOpeningMeal: true);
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
                            var (text, start) = S.PrepareRelationshipStoryInvitation(personId, remote, GameText.Render);
                            if (start < 0) { reply(text); break; }
                            ctx.Show(text,
                                new TalkOpt { Label = "约好时间", Hot = true,
                                    Act = () => reply(S.AcceptRelationshipStoryInvitation(personId, start, remote, GameText.Render)) },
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
