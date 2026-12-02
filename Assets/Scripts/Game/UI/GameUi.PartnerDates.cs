using System;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void OpenPartnerDate(CityActivity activity, string person, int chapter, PartnerDateChapter scene,
            string recall, int replayChoice = -1, Action onClosed = null)
        {
            var session = S;
            bool replay = activity == null;
            string visualVariant = replay ? session.PartnerDateReplayVariant(person, chapter) : session.PartnerDateVisualVariant(person);
            int choice = replay ? replayChoice : -1;
            bool openingHasStageDirection = scene.Opening.StartsWith("（", StringComparison.Ordinal);
            float recallTime = string.IsNullOrEmpty(recall) ? 0 : Mathf.Clamp(2 + GameText.Dialogue(recall).Length * .11f, 4.5f, 9f);
            float decision = recallTime + Mathf.Clamp(2 + GameText.Dialogue(scene.Opening).Length * .13f, 5f, 10f);
            float duration = decision + Mathf.Clamp(2 + Mathf.Max(GameText.Dialogue(scene.First.Line).Length,
                GameText.Dialogue(scene.Second.Line).Length) * .14f, 7f, 12f);
            string Select(int answer)
            {
                var available = session.PartnerDate(activity);
                if (available.PersonId != person || available.Chapter != chapter) return null;
                choice = answer;
                return scene.Reply(answer).Line;
            }
            OpenDateScene(scene.Title, person, duration, (recall, scene.Opening),
                stage => BuildPartnerDateShots(stage, person, chapter, () => choice, decision, duration, visualVariant),
                live: replay ? null : () => session.PartnerDate(activity).PersonId == person,
                close: onClosed,
                complete: replay ? null : () =>
                {
                    if (choice >= 0) session.FinishPartnerDateScene(activity, person, chapter, choice, recall);
                },
                holdHands: replay ? null : () => Select(0),
                responseLabel: scene.First.Label,
                continueLabel: scene.Second.Label,
                continueReply: replay ? null : () => Select(1),
                narration: t => t < recallTime ? recall : t <= decision || choice < 0 ? scene.Opening : scene.Reply(choice).Line,
                decisionAt: decision,
                narrationIsAction: t => openingHasStageDirection && t >= recallTime && (t <= decision || choice < 0),
                continuousAnimation: true, separateResponses: true);
        }

        // Editor preview uses this same renderer; it does not recreate a separate imitation of the scene.
        public static Action<float> BuildPartnerDateShots(RectTransform stage, string person, int chapter, Func<int> selected,
            float decision, float duration, string variant = null)
        {
            var frame = BuildActivityCgFrame(stage, "PartnerDateChapter", null);
            var personalRig = PartnerDateRig.Create(frame, person, chapter, variant);
            if (personalRig != null) return personalRig.Draw;
            if (person == "life_singer")
            {
                var rig = SingerDateRig.Create(frame, chapter);
                if (rig != null) return rig.Draw;
            }
            var wide = DatePlate(frame, "Relationships/" + person);
            // The illustration is the shared establishing shot. Close-up and reaction form separate cuts.
            var detail = DatePlate(frame, "Relationships/" + person);
            var background = Ui.Rect(frame, "ReactionLight").Fill().gameObject.AddComponent<RawImage>();
            background.raycastTarget = false;
            var holder = Ui.Rect(frame, "PartnerAnswer").Anchor(.20f, -.34f, .80f, 1.02f);
            var face = Ui.Rect(holder, "Reaction").Fill().gameObject.AddComponent<DatePortraitImage>();
            face.raycastTarget = false;
            Texture2D first = Resources.Load<Texture2D>("RelationshipPortraits/Reaction/" + person) ?? PortraitOf(person);
            Texture2D alternate = Resources.Load<Texture2D>("RelationshipPortraits/Alternate/" + person) ?? first;
            face.texture = first;
            FitImageToParent(face);
            face.LightBackground(background, wide?.texture as Texture2D ?? first);
            return t =>
            {
                float approach = DateEase(t, 0, 4.5f);
                DateCamera(wide, 1.015f + .025f * approach, 0, 0, Color.white);
                float cut = DateEase(t, 4.25f, 4.9f) * (1 - DateEase(t, decision - .9f, decision - .1f));
                // Alternate the framing between visits while keeping the original composition readable.
                float pan = chapter == 0 ? -.025f : .025f;
                DateCamera(detail, 1.09f + .035f * DateEase(t, 4.5f, decision - .7f), pan, -.015f, Opacity(cut));
                float reaction = selected() >= 0 ? DateEase(t, decision, decision + .8f) : 0;
                face.texture = selected() == 1 ? alternate : first;
                face.color = Opacity(reaction);
                background.color = new Color(.80f, .75f, .70f, reaction * .94f);
                holder.localScale = Vector3.one * (1 + .035f * DateEase(t, decision + .5f, duration - .5f));
            };
        }
    }
}
