using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private const float DialogueWidth = 1420, DialogueHeight = 298, DialogueBottom = 60;
        private const int DialogueRegularRelation = 40;
        private static Sprite _dialogueShade;

        private static void DockDialogue(Window w, RectTransform panel, bool bottom)
        {
            if (bottom == (w.Fitter.BottomWidth > 0)) return;
            w.Fitter.BottomWidth = bottom ? DialogueWidth : 0;
            w.Fitter.BottomResized = bottom ? w.RequestRebuild : null;
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, bottom ? 0 : .5f);
            panel.anchoredPosition = new Vector2(0, bottom ? DialogueBottom : 0);
            if (bottom) panel.localScale = Vector3.one;
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                bottom ? Mathf.Min(DialogueWidth, Mathf.Max(1, w.Root.rect.width - 80)) : 1170);
            var paper = Ui.FlatWindow;
            paper.a = bottom ? .98f : 1;
            panel.GetComponent<Image>().color = paper;
            w.Root.GetComponent<Image>().color = bottom ? new Color(0, 0, 0, .25f) : Ui.WorldShade;
            if (bottom && w.DialogueGradient == null)
            {
                if (_dialogueShade == null)
                {
                    var texture = new Texture2D(1, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                    texture.SetPixels(new[] { new Color(0, 0, 0, .467f), Color.clear });
                    texture.Apply();
                    _dialogueShade = Sprite.Create(texture, new Rect(0, 0, 1, 2), Vector2.zero);
                }
                w.DialogueGradient = Ui.Panel(w.Root, "DialogueShade", Color.white);
                w.DialogueGradient.sprite = _dialogueShade;
                w.DialogueGradient.raycastTarget = false;
                w.DialogueGradient.rectTransform.Anchor(0, 0, 1, .45f, 0, 0, 0, 0);
                w.DialogueGradient.transform.SetAsFirstSibling();
            }
            if (w.DialogueGradient != null) w.DialogueGradient.gameObject.SetActive(bottom);
            w.Fitter.Fit();
        }

        private void BuildBottomDialogue(Window w, TalkCtx ctx, string person, string speaker, string name,
            string role, string greeting, bool remote, Func<TalkCtx, List<TalkOpt>> makeOptions)
        {
            var panel = (RectTransform)w.Content.parent;
            int points = S.Relation(person);
            int change = points - ctx.LastRelation;
            if (ctx.LastRelation < NpcTalk.InsiderRelation && points >= NpcTalk.InsiderRelation)
                ctx.Badge = "愿意细聊行情了";
            else if (change > 0 || ctx.FeedbackPending)
                ctx.Badge = change > 0 ? GameText.Format("熟悉度 +{0} ↑", change) : null;
            ctx.LastRelation = points;
            ctx.FeedbackPending = false;
            float bustWidth = Mathf.Min(290, panel.rect.width * .28f);
            float inset = panel.rect.width >= 1020 ? 36 : 16;
            float width = Mathf.Max(160, panel.rect.width - bustWidth - 2 * inset);
            w.Content.GetComponent<VerticalLayoutGroup>().enabled = false;
            ctx.AwaitingDecision = false;
            var options = ctx.Replies == null && ctx.ExitLabel == null ? makeOptions?.Invoke(ctx) : null;
            var mainline = options?.Where(o => o.Mainline).ToArray() ?? Array.Empty<TalkOpt>();
            bool choosing = ctx.Replies != null || ctx.AwaitingDecision;
            var choices = ctx.Replies ?? options?.Where(o => !o.Mainline).ToArray() ?? Array.Empty<TalkOpt>();
            if (!choosing)
                choices = choices.OrderBy(o => o.Label == "聊一聊" ? 0 : o.Label == "交流物价" ? 1 :
                    o.Label == "谈论别人" ? 2 : o.Label == "送礼" ? 3 : o.Invitation ? 4 : 5).ToArray();
            w.DialogueKeys = Array.Empty<Button>();

            var (body, raw, identity) = BuildBottomDialogueFrame(w, bustWidth, inset);
            var portrait = raw.rectTransform;
            raw.texture = ctx.ShowRelationshipReaction
                ? (ctx.AlternateRelationshipReaction ? Resources.Load<Texture2D>("RelationshipPortraits/Alternate/" + speaker) : null)
                    ?? Resources.Load<Texture2D>("RelationshipPortraits/Reaction/" + speaker)
                : null;
            bool isReaction = raw.texture != null;
            raw.texture ??= Resources.Load<Texture2D>("PortraitsAnimeCut/" + speaker) ?? PortraitForPerson(speaker);
            portrait.gameObject.AddComponent<Button>().onClick.AddListener(() => OpenCityPersonProfile(speaker, fromConversation: true));
            portrait.GetComponent<Button>().Tip(GameText.Translate("查看人物资料"));
            BottomDialogueName(identity, PersonNameWithKolBadge(speaker, GameText.Translate(name)));
            bool greeted = S.HasGreeted(speaker);
            double relation = S.Relation(speaker);
            bool regular = greeted && relation >= DialogueRegularRelation;
            DialoguePill(identity, GameText.Translate(regular ? "常客" : greeted ? "熟人" : "新面孔"), 17,
                regular ? new Color32(232, 196, 106, 255) : greeted ? new Color32(207, 224, 207, 255) : new Color32(212, 222, 232, 255),
                regular ? Ui.Accent : greeted ? Ui.Good : new Color32(58, 80, 104, 255));
            if (!string.IsNullOrEmpty(ctx.Badge)) DialoguePill(identity, ctx.Badge, 18, new Color32(220, 232, 214, 255), Ui.Good);
            if (!remote && S.PersonBarBuzzed(speaker))
                DialoguePill(identity, GameText.Translate("微醺"), 16, new Color32(241, 217, 181, 255), Ui.Accent);
            string jobText = ProfileRoleText(role);
            if (S.IsPlayerPartner(speaker)) jobText += " · " + GameText.Translate("你的伴侣");
            var job = Ui.Label(identity, jobText, 18, color: Ui.Dim);
            job.verticalOverflow = VerticalWrapMode.Truncate;
            job.resizeTextForBestFit = true;
            job.resizeTextMinSize = 16;
            job.resizeTextMaxSize = 18;
            Ui.Size(job, 0, 25, 1);
            var personState = S.CityPersonState(speaker);
            if (!remote && width > 625 && S.CitySamePlace(speaker) && personState?.Task == CityPersonTask.Leisure
                && personState.LeisureNextMove > S.Clock.Now.TotalMinutes)
                DialoguePill(identity, GameText.Format("约 {0} 离开", BarClock(personState.LeisureNextMove)), 16,
                    new Color32(241, 217, 181, 255), Ui.Accent);
            var rapport = Ui.Label(identity, GameText.Translate("熟悉度"), 17, color: Ui.Dim);
            Ui.Size(rapport, Mathf.Max(54, rapport.preferredWidth + 4), 28);
            var meter = Ui.Panel(identity, "DialogueRelationMeter", new Color32(213, 206, 191, 255));
            Ui.Size(meter, width >= 720 ? 150 : 56, 12, 0);
            Ui.Panel(meter.transform, "Fill", Ui.Good).rectTransform.Anchor(0, 0, Mathf.Clamp01((float)relation / Npcs.MaxRelation), 1, 0, 0, 0, 0);
            var relationValue = Ui.Size(Ui.Label(identity, relation.ToString("0.#"), 22, color: Ui.Good), 40, 28);
            relationValue.fontStyle = FontStyle.Bold;

            bool nearby = remote || S.CityPersonState(person) == null || S.CitySamePlace(person);
            string district = options != null && ctx.Reply == null ? DistrictDialogueContext(person, remote) : null;
            string text = ctx.Reply ?? (nearby ? district ?? S.PartnerConversation(person) ?? greeting
                : "对方已经离开了，等下次见面再聊吧。");
            var speech = Ui.Rect(body, "DialogueSpeech").Anchor(0, 1, 1, 1, 0, -174, 0, 55);
            var line = DialogueSpeechLabel(speech, 28);
            line.rectTransform.Fill();
            text = Ui.EmphasizeReading(GameText.Dialogue(text)) ?? "";
            var footer = Ui.Rect(body, "DialogueFooter");
            var actions = Ui.Rect(footer, "DialogueOptions").Fill();
            float height = 54;

            void Act(TalkOpt option)
            {
                ctx.FeedbackPending = true;
                option.Act?.Invoke();
                if (w.Closed) return;
                if (ctx.FeedbackPending && (ctx.Badge != null || S.Relation(person) != ctx.LastRelation))
                    w.RequestRebuild();
            }

            var exit = GameText.Translate(ctx.ExitLabel ?? "结束对话");
            if (choosing)
            {
                height = 36 + choices.Length * 60;
                var list = Ui.Rect(actions, "DialogueReplyChoices").Anchor(0, 0, 1, 1, 0, 34, 0, 0);
                var keys = new Button[choices.Length];
                for (int i = 0; i < choices.Length; i++)
                {
                    var option = choices[i];
                    keys[i] = BottomTalkButton(list, option, option.Label, width, 50, () => Act(option), number: i + 1, emphasis: i == 0);
                    ((RectTransform)keys[i].transform).Anchor(0, 1, 1, 1, 0, -50 - i * 60, 0, i * 60);
                }
                w.DialogueKeys = keys;
                if (keys.Length > 0) DialogueKeyHint(actions,
                    GameText.Format("{0} 选择", keys.Length == 1 ? "1" : $"1–{Math.Min(9, keys.Length)}"), 0);
            }
            else
            {
                var end = Ui.Button(actions, exit, w.Close, 21, new Color32(122, 114, 104, 255));
                end.name = "DialogueEnd";
                var endCaption = end.GetComponentInChildren<Text>();
                endCaption.color = Color.white;
                float endWidth = Mathf.Max(170, endCaption.preferredWidth + 18);
                ((RectTransform)end.transform).Anchor(1, 0, 1, 0, -endWidth, 0, 0, -54);
                float x = 0, y = 0;
                for (int i = 0; i < choices.Length; i++)
                {
                    var option = choices[i];
                    var button = BottomTalkButton(option.Invitation ? footer : actions, option, option.Label, width, 54, () => Act(option),
                        emphasis: option.Label == "聊一聊" || option.Hot);
                    float captionWidth = button.GetComponentInChildren<Text>().preferredWidth + 44;
                    if (option.Detail != null && button.transform.Find("DialogueOptionNote") is Transform note)
                        captionWidth = Mathf.Max(captionWidth, note.GetComponent<Text>().preferredWidth + 14);
                    float size = Mathf.Min(width, Mathf.Max(120, captionWidth));
                    if (x > 0 && x + size > width) { x = 0; y += 66; }
                    if (i == choices.Length - 1 && x + size + 12 + endWidth > width)
                        height = y + 120;
                    TopDialogueRect((RectTransform)button.transform, x, y, size, 54);
                    x += size + 12;
                    height = Mathf.Max(height, y + 54);
                }
            }

            float mainHeight = mainline.Length == 0 ? 0 : 10 + Mathf.Ceil(mainline.Length / 2f) * 52;
            float available = Mathf.Max(190, w.Root.rect.height - DialogueBottom - 16);
            float readingWidth = width;
            float preferredSpeech = DialogueTextHeight(line, text, readingWidth);
            // Reserve the same header and footer spacing that is actually subtracted below.
            // Short replies should not jump to a second page while their choices are hidden.
            float speechLimit = Mathf.Clamp(preferredSpeech + 2, 119, 216);
            float total = Mathf.Min(available, Mathf.Max(DialogueHeight, 97 + height + mainHeight + speechLimit));
            float visible = Mathf.Min(height + mainHeight, Mathf.Max(80, total - 135));
            float speechHeight = Mathf.Clamp(total - visible - 97, 42, speechLimit);
            bool paginated = preferredSpeech > speechHeight;
            if (paginated)
            {
                total = Mathf.Min(available, total + DialoguePageBarHeight);
                visible = Mathf.Min(height + mainHeight, Mathf.Max(80, total - 135 - DialoguePageBarHeight));
                speechHeight = Mathf.Clamp(total - visible - 97 - DialoguePageBarHeight, 42, speechLimit);
            }
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, total);
            RectTransform controls = footer;
            if (height + mainHeight > visible)
            {
                var scrollContent = Ui.Scroll(body, autoSize: false);
                controls = (RectTransform)scrollContent.GetComponentInParent<ScrollRect>().transform;
                controls.Anchor(0, 0, 1, 0, 0, 0, 0, -visible);
                scrollContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height + mainHeight);
                var layout = scrollContent.GetComponent<VerticalLayoutGroup>();
                if (layout != null) layout.enabled = false;
                footer.SetParent(scrollContent, false);
                width -= 16;
            }
            footer.Anchor(0, 0, 1, 0, 0, 0, 0, -height);
            RectTransform strip = null;
            if (mainline.Length > 0)
            {
                strip = Ui.Rect(footer.parent, "DialogueMainline").Anchor(0, 0, 1, 0, 0, height, 0, -height - mainHeight);
                var mainlineLabel = Ui.Label(strip, GameText.Translate("主线"), 16, color: Ui.Accent);
                float labelWidth = Mathf.Max(45, mainlineLabel.preferredWidth + 4);
                mainlineLabel.rectTransform.Anchor(0, 0, 0, 1, 0, 0, -labelWidth, 0);
                float column = (width - labelWidth - 17) / 2;
                for (int i = 0; i < mainline.Length; i++)
                {
                    var option = mainline[i];
                    var button = BottomTalkButton(strip, option, option.Label, column, 46, () => Act(option), emphasis: true);
                    TopDialogueRect((RectTransform)button.transform, labelWidth + 5 + (i % 2) * (column + 12), i / 2 * 52, column, 46);
                }
            }
            speech.Anchor(0, 1, 1, 1, 0, -55 - speechHeight, 0, 55);
            if (!ShowDialoguePage(w, ctx, speaker, line, text, readingWidth, speechHeight, body, visible + 2))
            {
                controls.gameObject.SetActive(false);
                if (strip != null) strip.gameObject.SetActive(false);
                w.DialogueKeys = Array.Empty<Button>();
            }
            float frameAspect = (bustWidth - 6) / Mathf.Max(1, total - 14);
            if (raw.texture != null && !TryFrameBust(raw, frameAspect, isReaction))
            {
                float aspect = (float)raw.texture.width / raw.texture.height;
                float cropWidth = Mathf.Min(.81f, frameAspect / aspect);
                float cropHeight = Mathf.Min(1, cropWidth * aspect * (total - 14) / (bustWidth - 6));
                raw.uvRect = new Rect((1 - cropWidth) * .5f, 1 - cropHeight, cropWidth, cropHeight);
            }
        }

        private static (RectTransform Body, RawImage Portrait, RectTransform Identity) BuildBottomDialogueFrame(
            Window w, float bustWidth, float inset)
        {
            var frame = Ui.Rect(w.Content, "DialogueReadingPanel").Fill();
            var bust = Ui.FlatPanel(frame, "DialogueBust", Ui.PanelBg2).rectTransform;
            bust.Anchor(0, 0, 0, 1, 4, 4, -bustWidth + 4, 4);
            var portrait = Ui.Rect(bust, "DialoguePortrait").Fill(3).gameObject.AddComponent<RawImage>();
            Ui.Panel(frame, "BustDivider", Ui.Edge).rectTransform.Anchor(0, 0, 0, 1, bustWidth, 14, -bustWidth - 2, 14);
            var body = Ui.Rect(frame, "DialogueBody").Anchor(0, 0, 1, 1, bustWidth + inset, 14, inset, 20);
            var identity = Ui.Row(body, 42, 10);
            identity.name = "DialogueIdentity";
            identity.Anchor(0, 1, 1, 1, 0, -42, 0, 0);
            identity.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            Ui.Panel(body, "DialogueDivider", Ui.Edge).rectTransform.Anchor(0, 1, 1, 1, 0, -46, 0, 44.5f);
            return (body, portrait, identity);
        }

        private static Text BottomDialogueName(Transform identity, string name, float maxWidth = 250)
        {
            var label = Ui.Label(identity, name, 32);
            label.fontStyle = FontStyle.Bold;
            return Ui.Size(label, Mathf.Min(maxWidth, label.preferredWidth + 4), 42, 0);
        }

        private const float DialoguePageBarHeight = 38;
        private static readonly Regex DialogueMarkup = new Regex(@"<(/?)(b|i|size|color)(?:=[^<>]+)?>");

        private static Text DialogueSpeechLabel(Transform parent, int size)
        {
            var label = Ui.Label(parent, "", size, TextAnchor.UpperLeft, Ui.TextColor);
            label.name = "DialogueReplyText";
            label.lineSpacing = 1.2f;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        private static bool ShowDialoguePage(Window w, TalkCtx ctx, string speaker, Text line, string text,
            float width, float height, Transform parent, float pagerBottom, float inset = 0)
        {
            if (ctx.ReadingText != text || ctx.ReadingSpeaker != speaker)
            {
                ctx.ReadingText = text;
                ctx.ReadingSpeaker = speaker;
                ctx.ReadingOffset = 0;
            }
            var pages = PaginateDialogue(line, text, width, height);
            int current = pages.FindLastIndex(page => page.start <= ctx.ReadingOffset);
            current = Mathf.Max(0, current);
            line.text = pages[current].text;
            if (pages.Count == 1) return true;

            var pager = Ui.Row(parent, 34, 8);
            pager.name = "DialoguePager";
            pager.Anchor(0, 0, 1, 0, inset, pagerBottom, inset, -pagerBottom - 34);
            var previous = PageButton("上一页", "DialoguePreviousPage", current - 1);
            Ui.Size(Ui.Label(pager, GameText.Format("{0} / {1}", current + 1, pages.Count), 17, TextAnchor.MiddleCenter, Ui.Dim),
                0, 34, 1);
            var next = PageButton("下一页", "DialogueNextPage", current + 1);
            w.DialoguePreviousPage = previous;
            w.DialogueNextPage = next;
            return current == pages.Count - 1;

            Button PageButton(string caption, string name, int destination)
            {
                var button = Ui.FitButtonWidth(Ui.Button(pager, GameText.Translate(caption), () =>
                {
                    ctx.ReadingOffset = pages[destination].start;
                    w.Rebuild();
                }, 16, destination > current ? Ui.ButtonHot : Ui.ButtonBg, destination >= 0 && destination < pages.Count), 34);
                button.name = name;
                return button;
            }
        }

        private static float DialogueTextHeight(Text line, string text, float width)
        {
            var settings = line.GetGenerationSettings(new Vector2(Mathf.Max(1, width), 0));
            return settings.font == null ? 0
                : Mathf.Ceil(line.cachedTextGeneratorForLayout.GetPreferredHeight(text, settings) / line.pixelsPerUnit) + 4;
        }

        private static List<(int start, string text)> PaginateDialogue(Text line, string text, float width, float height)
        {
            var pages = new List<(int start, string text)>();
            if (DialogueTextHeight(line, text, width) <= height)
            {
                pages.Add((0, text));
                return pages;
            }

            var tags = DialogueMarkup.Matches(text).Cast<Match>().ToArray();
            var boundaries = StringInfo.ParseCombiningCharacters(text)
                .Where(offset => !tags.Any(tag => tag.Index < offset && offset < tag.Index + tag.Length))
                .Append(text.Length).ToArray();
            for (int start = 0; start < text.Length;)
            {
                int low = Array.BinarySearch(boundaries, start);
                low = low >= 0 ? low + 1 : ~low;
                int high = boundaries.Length - 1, fitted = low;
                while (low <= high)
                {
                    int middle = low + (high - low) / 2;
                    string candidate = DialoguePageText(text, tags, start, boundaries[middle]);
                    if (DialogueTextHeight(line, candidate, width) <= height)
                    {
                        fitted = middle;
                        low = middle + 1;
                    }
                    else high = middle - 1;
                }
                int end = boundaries[fitted];
                if (end != text.Length)
                {
                    int paragraph = text.LastIndexOf('\n', end - 1, end - start);
                    if (paragraph > start && DialogueTextHeight(line, DialoguePageText(text, tags, paragraph + 1, text.Length), width) <= height)
                        end = paragraph + 1;
                    else
                        end = DialogueNaturalBreak(text, boundaries, start, fitted);
                }
                pages.Add((start, DialoguePageText(text, tags, start, end)));
                start = end;
            }
            return pages;
        }

        private static int DialogueNaturalBreak(string text, int[] boundaries, int start, int fitted)
        {
            int end = boundaries[fitted], earliest = end - (end - start) / 3;
            int word = end;
            for (int i = fitted; i >= 0 && boundaries[i] > start && boundaries[i] >= earliest; i--)
            {
                int offset = boundaries[i];
                char previous = text[offset - 1];
                if (previous is '\n' or '。' or '！' or '？' or '!' or '?'
                    || previous == '.' && char.IsWhiteSpace(text[offset]))
                    return offset;
                if (word == end && char.IsWhiteSpace(previous)) word = offset;
            }
            return word;
        }

        private static string DialoguePageText(string text, Match[] tags, int start, int end)
        {
            var open = new List<Match>();
            var page = new StringBuilder();
            int index = 0;
            while (index < tags.Length && tags[index].Index < start) ApplyTag(tags[index++]);
            foreach (var tag in open) page.Append(tag.Value);
            page.Append(text.Substring(start, end - start).Trim());
            while (index < tags.Length && tags[index].Index < end) ApplyTag(tags[index++]);
            for (int i = open.Count - 1; i >= 0; i--) page.Append("</").Append(open[i].Groups[2].Value).Append('>');
            return page.ToString();

            void ApplyTag(Match tag)
            {
                if (tag.Groups[1].Length == 0) open.Add(tag);
                else
                {
                    int matching = open.FindLastIndex(active => active.Groups[2].Value == tag.Groups[2].Value);
                    if (matching >= 0) open.RemoveAt(matching);
                }
            }
        }

        private static void HideDialogueControls(RectTransform root)
        {
            if (root == null) return;
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        private static void TopDialogueRect(RectTransform rect, float x, float y, float width, float height) =>
            rect.Anchor(0, 1, 0, 1, x, -y - height, -x - width, y);

        private static void DialoguePill(Transform parent, string text, int size, Color fill, Color ink)
        {
            var pill = Ui.FlatPanel(parent, "Badge", fill, fill);
            Ui.Round(pill);
            var caption = Ui.Label(pill.transform, text, size, TextAnchor.MiddleCenter, ink);
            caption.rectTransform.Fill(3);
            Ui.Size(pill, caption.preferredWidth + 18, 29, 0);
        }

        private static void DialogueKeyHint(Transform parent, string text, float right)
        {
            var cap = Ui.FlatPanel(parent, "DialogueKeyHint", new Color32(231, 225, 211, 255));
            var caption = Ui.Label(cap.transform, text, 15, TextAnchor.MiddleCenter, Ui.Dim);
            float width = Mathf.Max(105, caption.preferredWidth + 8);
            cap.rectTransform.Anchor(1, 0, 1, 0, -right - width, right == 0 ? 0 : 14, right, right == 0 ? -27 : -41);
            caption.rectTransform.Fill();
        }

        private static Button BottomTalkButton(Transform parent, TalkOpt option, string label, float width, float height,
            Action act, int number = 0, bool emphasis = false)
        {
            Color fill = emphasis ? (number == 0 ? Ui.ButtonHot : new Color32(246, 230, 188, 255)) : Ui.ButtonBg;
            label = GameText.Translate(label);
            if (option.Invitation) label = "＋ " + label;
            var button = Ui.Button(parent, label, act, emphasis && number == 0 || number > 0 ? 22 : 21,
                option.Blocker == null ? fill : Ui.PanelBg2, option.Blocker == null);
            button.name = option.Id ?? "DialogueOptionRow";
            Ui.Size(button, width, height);
            var caption = button.GetComponentInChildren<Text>();
            caption.fontStyle = emphasis ? FontStyle.Bold : FontStyle.Normal;
            if (number > 0)
            {
                caption.alignment = TextAnchor.MiddleLeft;
                var badge = Ui.FlatPanel(button.transform, "Number", new Color32(231, 225, 211, 255));
                Ui.Round(badge);
                badge.rectTransform.Anchor(0, .5f, 0, .5f, 12, -16, -44, -16);
                Ui.Label(badge.transform, number.ToString(), 17, TextAnchor.MiddleCenter, Ui.TextColor).rectTransform.Fill();
            }
            string note = TalkOptionNote(option);
            caption.rectTransform.Anchor(0, 0, 1, 1, number > 0 ? 54 : 6, note == null ? 2 : 17, 6, 2);
            if (note != null)
            {
                var reason = Ui.Label(button.transform, note, 12, caption.alignment, Ui.Dim);
                reason.name = "DialogueOptionNote";
                reason.rectTransform.Anchor(0, 0, 1, 0, number > 0 ? 54 : 6, 3, 6, -17);
                button.Tip(note);
            }
            return button;
        }

        private static string BarClock(long minute) => $"{minute / 60 % 24:00}:{minute % 60:00}";

        internal bool HandleBottomDialogueInput()
        {
            var w = _windows.LastOrDefault();
            if (w == null || w.Closed || (w.DialogueKeys == null && w.DialogueNextPage == null)) return false;
            if (Input.GetKeyDown(KeyCode.Escape)) { CloseTopWindow(); return true; }
            Button target = Input.GetKeyDown(KeyCode.LeftArrow) ? w.DialoguePreviousPage
                : Input.GetKeyDown(KeyCode.RightArrow) ? w.DialogueNextPage : null;
            for (int i = 0; i < Math.Min(9, w.DialogueKeys?.Length ?? 0); i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                    target = w.DialogueKeys[i];
            if (target != null && target.interactable)
            {
                if (EventSystem.current is { alreadySelecting: false } events) events.SetSelectedGameObject(null);
                target.onClick.Invoke();
            }
            return true;
        }
    }
}
