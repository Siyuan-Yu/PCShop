using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private const float MeetingReviewVerdictAt = 3.50f, MeetingResultEnd = 2.6f;
        private const float MeetingPriceAt = 1.2f, MeetingPriceDuration = .9f;
        private static float MeetingReportAt(int page) => 1.3f + page * 1.33f;
        private static float MeetingReviewAt(int check) => .55f + check * .92f;
        private enum MeetingMood { Cheer, Nod, Frown }

        private sealed class MeetingSeat
        {
            public string Name, Role, Portrait;
            public Texture2D StagePortrait;
            public double Shares;
            public bool Public, WantsDividend;
            public RectTransform View, Nameplate, Bubble;
            public Image Light;
            public CanvasGroup Opacity;
            public Text BubbleText, Vote;
        }

        private sealed class MeetingStage
        {
            public RectTransform Root, Projection, Lectern, Audience, Stamp, Atmosphere;
            public Image Screen, PodiumLight, FocusShade, MoodFill;
            public Text Banner, StampText, MoodLabel;
            public Button Skip;
            public MeetingSeat[] Seats;
            public RectTransform[] Spectators;
        }

        private static (string Label, long Value, bool Money)[] MeetingReportStats(CompanyMeetingState m) => new[]
        {
            ("全年营收", m.Revenue, true), ("全年利润", m.Profit, true), ("分红合计", m.Dividends, true),
            ("公司信任变化", (long)m.TrustSinceLastYear, false), ("股价", m.SharePrice, true),
            ("同行排名", (long)m.IndustryRank, false)
        };

        private static string MeetingMetric(string label, double value, bool money) => money
            ? GameText.Amount(Money.FromCents((long)Math.Round(value)))
            : label == "同行排名" ? GameText.Format("第 {0:0} 名", value) : value.ToString("+0;-0;0");

        private static (string, bool)[] MeetingReviewChecks(CompanyMeetingState m) => new[]
        {
            ("利润达标", m.ProfitPassed), ("员工满意度", m.StaffPassed),
            (m.ReviewsPay ? "薪酬合理" : "分红水平", m.PayoutPassed)
        };

        private RectTransform CompactMeetingCard(Transform parent, string title)
        {
            var card = CompanyCard(parent, null);
            var layout = card.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 4, 4);
            layout.spacing = 2;
            Ui.Size(Ui.Label(card, GameText.Translate(title), 18, color: Ui.Accent), -1, 24);
            return card;
        }

        private MeetingStage BuildMeetingStage(Transform parent, CompanyGovernance company, CompanyMeetingState state, Action skip)
        {
            var stage = new MeetingStage();
            var slot = Ui.Size(Ui.Rect(parent, "MeetingStageSlot"), -1, 370);
            // Keep layout positioning on the slot. Only its child moves during the stage shake.
            stage.Root = Ui.FlatPanel(slot, "MeetingStage", Color.Lerp(Ui.Chrome, Ui.FlatHotEdge, .12f), Ui.ChromeEdge)
                .rectTransform.Fill();
            for (int i = 1; i < 12; i++)
            {
                float x = i / 12f;
                Ui.Panel(stage.Root, "WallPanel", Ui.Chrome).rectTransform.Anchor(x, 0, x, 1, -1, 0, -1, 0);
            }
            Ui.Panel(stage.Root, "BoardTable", Ui.FlatHotEdge).rectTransform.Anchor(.04f, 0, .96f, 0, 0, 55, 0, -88);
            Ui.Panel(stage.Root, "TableLip", Ui.ChromeGold).rectTransform.Anchor(.04f, 0, .96f, 0, 0, 87, 0, -90);
            stage.FocusShade = Ui.Panel(stage.Root, "StageDim", Color.clear);
            stage.FocusShade.rectTransform.Fill();
            stage.FocusShade.raycastTarget = false;

            stage.Screen = Ui.FlatPanel(stage.Root, "MeetingProjectionScreen", Ui.FlatWindow, Ui.ChromeEdge);
            stage.Screen.rectTransform.Anchor(.5f, 1, .5f, 1, -260, -176, -260, 39);
            Ui.FlatBorder(stage.Screen, Ui.ChromeEdge, 4);
            stage.Projection = Ui.Rect(stage.Screen.transform, "Projection").Fill(8);
            var banner = Ui.FlatPanel(stage.Root, "MeetingBanner", Ui.Chrome, Ui.ChromeGold);
            banner.rectTransform.Anchor(.5f, 1, .5f, 1, -185, -33, -185, 0);
            stage.Banner = Ui.Label(banner.transform, GameText.Format("第 {0} 届年度股东大会", state.Year),
                19, TextAnchor.MiddleCenter, Ui.ChromeGold);
            stage.Banner.fontStyle = FontStyle.Bold;
            stage.Banner.rectTransform.Fill(2);

            var holders = company.Holders.Where(h => h.Shares > 0 && h.OwnerId != GameSession.PlayerShareholderId
                && h.OwnerId != GameSession.PublicShareholderId).OrderByDescending(h => h.Shares).Take(5).ToArray();
            int[] positions = { 3, 1, 0, 2, 4 };
            stage.Seats = new MeetingSeat[positions.Length];
            for (int i = 0; i < stage.Seats.Length; i++)
            {
                int rank = positions[i];
                var holder = rank < holders.Length ? holders[rank] : null;
                double shares = holder == null ? 0 : holder.Shares / (double)Math.Max(1, company.TotalShares);
                stage.Seats[i] = BuildMeetingSeat(stage.Root, i, new MeetingSeat
                {
                    Name = holder == null ? GameText.Translate("公众股东") : LocalizedShareholder(holder.OwnerId),
                    Portrait = holder == null ? null : S.ShareholderPortrait(holder.OwnerId),
                    Role = GameText.Translate(holder == null ? "公众席" : rank == 0 ? "董事长" : rank < 3 && shares >= .05 ? "董事" : "股东"),
                    Public = holder == null,
                    Shares = shares,
                    WantsDividend = holder != null && S.CompanyShareholderWantsPayout(company, holder.OwnerId)
                });
            }

            stage.Audience = Ui.Rect(stage.Root, "PublicAudience").Anchor(.085f, 0, .98f, 0, 0, 0, 0, -40);
            stage.Spectators = new RectTransform[14];
            for (int i = 0; i < stage.Spectators.Length; i++)
            {
                float x = (i + .5f) / stage.Spectators.Length;
                stage.Spectators[i] = Ui.Rect(stage.Audience, "PublicSilhouette").Anchor(x, 0, x, 1, -18, -4, -18, i % 3 * 2);
                DrawMeetingSilhouette(stage.Spectators[i], Ui.Chrome);
            }
            stage.Lectern = Ui.FlatPanel(stage.Root, "MeetingLectern", Ui.Chrome, Ui.ChromeEdge).rectTransform;
            stage.Lectern.Anchor(0, 0, 0, 0, 20, 12, -121, -70);
            stage.PodiumLight = Ui.FlatPanel(stage.Lectern, "PodiumLight", Color.Lerp(Ui.Chrome, Ui.ChromeGold, .26f), Ui.ChromeGold);
            stage.PodiumLight.rectTransform.Fill();
            stage.PodiumLight.enabled = false;
            Ui.Label(stage.Lectern, GameText.Translate("你"), 19, TextAnchor.MiddleCenter, Ui.ChromeInk).rectTransform.Fill();
            Ui.Panel(stage.Lectern, "MicrophoneStand", Ui.ChromeEdge).rectTransform.Anchor(.5f, 1, .5f, 1, -2, 0, -2, -24);
            var mic = Ui.FlatPanel(stage.Lectern, "Microphone", Ui.ChromeWell, Ui.ChromeEdge);
            mic.rectTransform.Anchor(.5f, 1, .5f, 1, -7, 18, -7, -31);

            stage.Atmosphere = Ui.FlatPanel(stage.Root, "MeetingAtmosphere", Ui.Chrome, Ui.ChromeEdge).rectTransform;
            stage.Atmosphere.Anchor(1, 1, 1, 1, -187, -98, 12, 49);
            stage.MoodLabel = Ui.Label(stage.Atmosphere, GameText.Translate("会场气氛"), 15, color: Ui.ChromeInk);
            stage.MoodLabel.rectTransform.Anchor(0, 0, 1, 1, 8, 12, 8, 0);
            var moodTrack = Ui.Panel(stage.Atmosphere, "MoodTrack", Ui.ChromeWell);
            moodTrack.rectTransform.Anchor(0, 0, 1, 0, 8, 7, 8, -13);
            stage.MoodFill = Ui.Panel(moodTrack.transform, "MoodFill", Ui.ChromeGold);
            stage.MoodFill.rectTransform.Anchor(0, 0, .5f, 1);
            stage.Atmosphere.gameObject.SetActive(state.Step == 2);

            stage.Stamp = Ui.FlatPanel(stage.Root, "MeetingStamp", Ui.FlatWindow, Ui.FlatCardEdge).rectTransform;
            stage.Stamp.Anchor(.5f, .53f, .5f, .53f, -192, -30, -192, -30);
            stage.StampText = Ui.Label(stage.Stamp, "", 34, TextAnchor.MiddleCenter);
            stage.StampText.fontStyle = FontStyle.Bold;
            stage.StampText.rectTransform.Fill(5);
            stage.Stamp.gameObject.SetActive(false);
            stage.Skip = Ui.Button(stage.Root, GameText.Translate("点一下跳过演出"), skip, 15);
            stage.Skip.name = "SkipMeetingPerformance";
            ((RectTransform)stage.Skip.transform).Anchor(1, 1, 1, 1, -186, -39, 12, 6);
            stage.Skip.gameObject.SetActive(false);
            return stage;
        }

        private MeetingSeat BuildMeetingSeat(RectTransform parent, int index, MeetingSeat seat)
        {
            float x = .22f + index * .14f;
            seat.View = Ui.Rect(parent, "MeetingSeat_" + index).Anchor(x, 0, x, 0, -89, 27, -89, -183);
            seat.Opacity = seat.View.gameObject.AddComponent<CanvasGroup>();
            int portraitWidth = index is 0 or 4 ? 111 : 128;
            int portraitHeight = Mathf.RoundToInt(portraitWidth * 316f / 360f);
            seat.Light = Ui.Panel(seat.View, "SeatSpotlight", Color.clear);
            Ui.Round(seat.Light);
            seat.Light.rectTransform.Anchor(.5f, 0, .5f, 0, -portraitWidth / 2 - 3, 39, -portraitWidth / 2 - 3, -45 - portraitHeight);
            seat.Light.raycastTarget = false;
            var frame = Ui.FlatPanel(seat.View, "MeetingPortraitFrame", Ui.PanelBg2, Ui.ChromeEdge);
            frame.rectTransform.Anchor(.5f, 0, .5f, 0, -portraitWidth / 2, 42, -portraitWidth / 2, -42 - portraitHeight);
            var image = Ui.Rect(frame.transform, "MeetingPortrait").Fill(3).gameObject.AddComponent<RawImage>();
            image.texture = seat.Public || string.IsNullOrEmpty(seat.Portrait) ? null : PortraitForPerson(seat.Portrait);
            if (image.texture == PortraitOf(null)) image.texture = null;
            seat.StagePortrait = image.texture as Texture2D;
            image.raycastTarget = false;
            if (image.texture == null)
            {
                image.enabled = false;
                DrawMeetingSilhouette(frame.rectTransform, Ui.ChromeEdge);
            }
            else CropPortrait(image, 360f / 316f);

            seat.Nameplate = Ui.FlatPanel(seat.View, "MeetingNameplate", Ui.FlatWell, Ui.FlatCardEdge).rectTransform;
            seat.Nameplate.Anchor(0, 0, 1, 0, 0, 0, 0, -42);
            var identity = Ui.Row(seat.Nameplate, 19, 4).Anchor(0, 1, 1, 1, 4, -21, 4, 1);
            Ui.Size(Ui.Label(identity, seat.Name, 15, TextAnchor.MiddleCenter), 0, 19, 1);
            if (!seat.Public)
            {
                var tag = Ui.Label(identity, GameText.Translate(seat.WantsDividend ? "要分红" : "要现金"),
                    15, TextAnchor.MiddleRight, seat.WantsDividend ? Ui.Accent : Ui.Dim);
                Ui.Size(tag, Mathf.Min(92, tag.preferredWidth + 4), 19);
            }
            Ui.Label(seat.Nameplate, seat.Public ? seat.Role : GameText.Format("{0} · {1:P1}", seat.Role, seat.Shares),
                15, TextAnchor.MiddleCenter, Ui.Dim).rectTransform.Anchor(0, 0, 1, 0, 0, 1, 0, -19);

            seat.Vote = Ui.Label(Ui.FlatPanel(seat.View, "MeetingVoteCard", Ui.FlatWindow, Ui.FlatCardEdge).transform,
                "", 30, TextAnchor.MiddleCenter);
            var vote = (RectTransform)seat.Vote.transform.parent;
            vote.Anchor(.5f, 1, .5f, 1, -22, -32, -22, -4);
            seat.Vote.rectTransform.Fill();
            vote.gameObject.SetActive(false);
            seat.Bubble = Ui.FlatPanel(seat.View, "MeetingReaction", Ui.FlatWindow, Ui.FlatCardEdge).rectTransform;
            seat.Bubble.Anchor(.5f, 1, .5f, 1, -80, -1, -80, -33);
            seat.BubbleText = Ui.Label(seat.Bubble, "", 15, TextAnchor.MiddleCenter);
            seat.BubbleText.rectTransform.Fill(2);
            seat.Bubble.gameObject.SetActive(false);
            return seat;
        }

        private static void DrawMeetingSilhouette(RectTransform parent, Color color)
        {
            var head = Ui.Panel(parent, "SilhouetteHead", color);
            Ui.Capsule(head);
            head.rectTransform.Anchor(.31f, .48f, .69f, .85f);
            var body = Ui.Panel(parent, "SilhouetteShoulders", color);
            Ui.Round(body);
            body.rectTransform.Anchor(.14f, .02f, .86f, .47f);
        }

        private static Text MeetingScreenTitle(MeetingStage stage, string source, Color? color = null)
        {
            var label = Ui.Label(stage.Projection, GameText.Translate(source), 16, color: color ?? Ui.Dim);
            label.rectTransform.Anchor(0, 1, 1, 1, 6, -23, 6, 0);
            return label;
        }

        private static void SetSeatLight(MeetingSeat seat, Color color, float strength)
        {
            seat.Light.color = new Color(color.r, color.g, color.b, strength);
        }

        private static void MeetingBubble(MeetingSeat seat, string text, Color ink, UiReveal reveal, float at, float length = 1.2f)
        {
            reveal.At(seat.View, at, () =>
            {
                seat.BubbleText.text = GameText.Translate(text);
                seat.BubbleText.color = ink;
                seat.Bubble.gameObject.SetActive(true);
            }, onSkip: false);
            reveal.At(seat.View, at + length, () => seat.Bubble.gameObject.SetActive(false));
        }

        private static void MeetingStamp(MeetingStage stage, UiReveal reveal, float at, string caption, Color ink, Sfx sound)
        {
            reveal.At(stage.Root, at, () =>
            {
                stage.StampText.text = GameText.Translate(caption);
                stage.StampText.color = ink;
                Ui.FlatBorder(stage.Stamp.GetComponent<Image>(), ink, 2);
                stage.Stamp.gameObject.SetActive(true);
            }, onSkip: false);
            reveal.Stamp(stage.Stamp, at);
            reveal.At(stage.Root, at + 1.25f, () => stage.Stamp.gameObject.SetActive(false));
            reveal.At(stage.Root, at, () => SoundFx.Play(sound), onSkip: false);
        }

        private static void PlayMeetingReport(MeetingStage stage, CompanyMeetingState state, UiReveal reveal)
        {
            var stats = MeetingReportStats(state);
            var label = MeetingScreenTitle(stage, "年度报告");
            var value = Ui.Label(stage.Projection, "", 43, TextAnchor.MiddleCenter, Ui.Accent);
            value.fontStyle = FontStyle.Bold;
            value.rectTransform.Anchor(0, 0, 1, .82f, 8, 6, 8, 0);
            if (reveal == null)
            {
                label.text = GameText.Translate(stats[^1].Label);
                value.text = MeetingMetric(stats[^1].Label, stats[^1].Value, stats[^1].Money);
                return;
            }
            stage.Skip.gameObject.SetActive(true);
            reveal.Slide((RectTransform)stage.Banner.transform.parent, .2f, Vector2.up * 32, .29f);
            reveal.Shake(stage.Root, .2f, 5, .38f);
            reveal.At(stage.Root, .2f, () => SoundFx.Play(Sfx.StockThud), onSkip: false);
            for (int i = 0; i < stage.Seats.Length; i++)
            {
                reveal.Slide(stage.Seats[i].Nameplate, .5f + .2f * i, Vector2.up * 16, .23f);
                reveal.Fade(stage.Seats[i].Nameplate, .5f + .2f * i, .23f, 0);
            }
            for (int i = 0; i < stats.Length; i++)
            {
                var stat = stats[i];
                float at = MeetingReportAt(i);
                reveal.At(label.transform, at, () => label.text = GameText.Translate(stat.Label));
                reveal.At(label.transform, at, () => SoundFx.Play(Sfx.SliderTick), onSkip: false);
                reveal.Add(value.transform, at, .9f, p =>
                {
                    if (p > 0) value.text = MeetingMetric(stat.Label, stat.Value * p, stat.Money);
                });
            }
            foreach (var seat in stage.Seats.Skip(1).Take(3).Where(seat => !seat.Public))
            {
                reveal.Bounce(seat.View, MeetingReportAt(0), 2, Vector2.up * 4, .6f);
                reveal.Bounce(seat.View, MeetingReportAt(1), 2, Vector2.up * 4, .6f);
            }
            if (state.ProfitPassed && !stage.Seats[2].Public)
                MeetingBubble(stage.Seats[2], "利润不错！", Ui.Good, reveal, MeetingReportAt(1));
            if (!state.PayoutPassed && !state.ReviewsPay)
            {
                var first = stage.Seats.FirstOrDefault(seat => seat.WantsDividend);
                if (first != null)
                {
                    reveal.Bounce(first.View, MeetingReportAt(2), 3, Vector2.right * 4, .64f);
                    MeetingBubble(first, "分红偏少…", Ui.Warn, reveal, MeetingReportAt(2));
                }
            }
            reveal.At(stage.Root, 9.8f, () => stage.Skip.gameObject.SetActive(false));
        }

        private static void PlayMeetingReview(MeetingStage stage, CompanyMeetingState state, UiReveal reveal)
        {
            MeetingScreenTitle(stage, "董事会评议");
            var checks = MeetingReviewChecks(state);
            var rows = Ui.Rect(stage.Projection, "ProjectionChecks").Anchor(0, 0, 1, 1, 8, 16, 8, 24);
            Ui.VList(rows, 1, 0);
            for (int i = 0; i < checks.Length; i++)
            {
                var (name, passed) = checks[i];
                var seat = stage.Seats[i + 1];
                var row = Ui.Row(rows, 20, 6);
                Ui.Size(Ui.Label(row, GameText.Translate(name), 17), 0, 20, 1);
                var result = Ui.Size(Ui.Label(row, "…", 18, TextAnchor.MiddleRight), 65, 20);
                Color ink = passed ? Ui.Good : Ui.Warn;
                string mark = passed ? "✓" : "✗";
                var card = (RectTransform)seat.Vote.transform.parent;
                seat.Vote.text = mark;
                seat.Vote.color = ink;
                if (reveal == null)
                {
                    card.gameObject.SetActive(true);
                    result.text = mark;
                    result.color = ink;
                    continue;
                }
                float at = MeetingReviewAt(i);
                reveal.At(stage.Root, at, () =>
                {
                    stage.FocusShade.color = Ui.WorldShade;
                    foreach (var other in stage.Seats) other.Opacity.alpha = other == seat ? 1 : .55f;
                    SetSeatLight(seat, Ui.ChromeGold, 1);
                    card.gameObject.SetActive(true);
                });
                reveal.Add(card, at, .35f, p => card.localScale = new Vector3(Mathf.Max(.04f, p), 1, 1));
                reveal.At(card, at, () => SoundFx.Play(Sfx.CardDeal), onSkip: false);
                reveal.At(card, at + .75f, () =>
                {
                    result.text = mark;
                    result.color = ink;
                    SetSeatLight(seat, passed ? Ui.ChromeGood : Ui.ChromeWarn, 1);
                });
                reveal.At(card, at + .75f, () => SoundFx.Play(passed ? Sfx.Success : Sfx.Error), onSkip: false);
                reveal.Bounce(seat.View, at + .75f, passed ? 2 : 3, passed ? Vector2.up * 4 : Vector2.right * 5, .45f);
                if (!passed) MeetingBubble(seat, "不行。", Ui.Warn, reveal, at + .76f, .74f);
                reveal.At(card, at + 1.2f, () => SetSeatLight(seat, Ui.ChromeGold, 0));
            }
            var verdict = Ui.Label(stage.Projection, GameText.Translate(GameSession.CompanyReviewName(state.Review)),
                16, TextAnchor.MiddleCenter, state.Review < 0 ? Ui.Warn : Ui.Good);
            verdict.rectTransform.Anchor(0, 0, 1, 0, 6, 0, 6, -18);
            if (reveal == null) return;
            stage.Skip.gameObject.SetActive(true);
            reveal.Fade(verdict.transform, MeetingReviewVerdictAt, .25f, 0);
            reveal.At(stage.Root, MeetingReviewVerdictAt, () =>
            {
                stage.FocusShade.color = Color.clear;
                foreach (var seat in stage.Seats) seat.Opacity.alpha = 1;
            });
            reveal.Shake(stage.Root, MeetingReviewVerdictAt, 5, .38f);
            MeetingStamp(stage, reveal, MeetingReviewVerdictAt, GameSession.CompanyReviewName(state.Review),
                state.Review < 0 ? Ui.Warn : Ui.Good, Sfx.StockThud);
            reveal.At(stage.Root, 4.95f, () => stage.Skip.gameObject.SetActive(false));
        }

        private static void ShowMeetingObjection(MeetingStage stage)
        {
            var seat = stage.Seats[2];
            seat.BubbleText.text = GameText.Translate("已提出异议");
            seat.BubbleText.color = Ui.Accent;
            seat.Bubble.gameObject.SetActive(true);
            UiFx.Run(seat.Bubble, 1.8f, _ => { }, done: () => seat.Bubble.gameObject.SetActive(false));
        }

        private static string MeetingSpeechTitle(CompanyMeetingSpeech speech) => speech switch
        {
            CompanyMeetingSpeech.Growth => "增长愿景",
            CompanyMeetingSpeech.ReturnToShareholders => "回馈股东",
            _ => "稳健承诺"
        };

        private static string MeetingSpeechLine(CompanyMeetingSpeech speech) => GameText.Translate(speech switch
        {
            CompanyMeetingSpeech.Growth => "新产品线已经立项。明年营收，我们要翻一番。",
            CompanyMeetingSpeech.ReturnToShareholders => "今年的分红只是开始，我会把更多利润留给各位。",
            _ => "今年守住了利润底线。明年稳扎稳打，先留足周转金。"
        });

        private static Text MeetingSpeechProjection(MeetingStage stage, string title, string message)
        {
            MeetingScreenTitle(stage, title);
            var text = Ui.Label(stage.Projection, message, 23, TextAnchor.MiddleCenter);
            text.rectTransform.Anchor(0, 0, 1, 1, 9, 6, 9, 25);
            return text;
        }

        private void PreviewMeetingSpeech(MeetingStage stage, CompanyMeetingState state, bool preview, UiReveal reveal)
        {
            int dividends = stage.Seats.Count(seat => !seat.Public && seat.WantsDividend);
            int reserves = stage.Seats.Count(seat => !seat.Public && !seat.WantsDividend);
            MeetingSpeechProjection(stage, preview ? MeetingSpeechTitle(state.SelectedSpeech) : "股东诉求", preview ? MeetingSpeechLine(state.SelectedSpeech)
                : GameText.Format("要分红 ×{0} / 要现金 ×{1}", dividends, reserves));
            if (preview && reveal != null)
                foreach (var seat in stage.Seats.Where(seat => !seat.Public))
                    reveal.Bounce(seat.View, 0, 2, Vector2.up * 2, .34f);
        }

        private static MeetingMood MeetingSeatMood(MeetingSeat seat, CompanyMeetingState state)
        {
            if (seat.Public || state.Speech == CompanyMeetingSpeech.Skip) return MeetingMood.Nod;
            if (state.SpeechSucceeded)
                return (state.Speech == CompanyMeetingSpeech.Stability ? !seat.WantsDividend : seat.WantsDividend)
                    ? MeetingMood.Cheer : MeetingMood.Nod;
            return state.Speech switch
            {
                CompanyMeetingSpeech.Stability => seat.WantsDividend ? MeetingMood.Frown : MeetingMood.Nod,
                CompanyMeetingSpeech.ReturnToShareholders => seat.WantsDividend ? MeetingMood.Nod : MeetingMood.Frown,
                _ => MeetingMood.Frown
            };
        }

        private static string MeetingMoodName(MeetingMood mood) => mood switch
        {
            MeetingMood.Cheer => "欢呼",
            MeetingMood.Frown => "皱眉",
            _ => "点头"
        };

        private static Color MeetingMoodInk(MeetingMood mood, bool dark = false) => mood switch
        {
            MeetingMood.Cheer => dark ? Ui.ChromeGood : Ui.Good,
            MeetingMood.Frown => dark ? Ui.ChromeWarn : Ui.Warn,
            _ => dark ? Ui.ChromeGold : Ui.Accent
        };

        private static readonly string[][] MeetingReactionLines =
        {
            new[] { "这才像话！", "分红有诚意。", "这笔账我认。", "股东也能分到红利。", "这样的安排我支持。" },
            new[] { "嗯，再看看。", "我先听完。", "等下次报表吧。", "有进展再说。", "我会留意分红。" },
            new[] { "分红呢？", "得看实际到账。", "这和我预期有差距。", "股东还得等多久？", "承诺先记下了。" },
            new[] { "稳一点好。", "留足现金，我放心。", "这样周转才有余地。", "先把底子守住。", "这个安排我赞成。" },
            new[] { "还行。", "再观察。", "下季度见分晓。", "我先记下来。", "看看现钱能留多少。" },
            new[] { "太激进了…", "心里没底。", "周转金怎么办？", "先算算风险吧。", "这步走得太急了。" }
        };

        private static string MeetingReactionLine(MeetingSeat seat, MeetingMood mood, int index, int year)
        {
            var lines = MeetingReactionLines[(seat.WantsDividend ? 0 : 3) + (int)mood];
            return lines[(Math.Max(0, year) + index) % lines.Length];
        }

        private void BuildMeetingAttitudes(Transform parent, MeetingStage stage, CompanyMeetingState state)
        {
            var card = CompactMeetingCard(parent, "股东态度");
            var row = Ui.Row(card, 44, 8);
            foreach (var seat in stage.Seats)
            {
                var mood = MeetingSeatMood(seat, state);
                var item = Ui.Size(Ui.Rect(row, "MeetingAttitude"), 0, 44, 1);
                var strip = Ui.Row(item, 44, 6).Fill();
                if (seat.StagePortrait != null) PortraitThumb(strip, seat.Portrait, 33, null);
                else DrawMeetingSilhouette(Ui.Size(Ui.Rect(strip, "MeetingAttitudePortrait"), 33, 33), Ui.Dim);
                var details = Ui.Size(Ui.Rect(strip, "MeetingAttitudeText"), 0, 42, 1);
                Ui.VList(details, 0, 0);
                Ui.Size(Ui.Label(details, seat.Name, 15), -1, 20);
                Ui.Size(Ui.Label(details, GameText.Translate(MeetingMoodName(mood)), 15, color: MeetingMoodInk(mood)), -1, 20);
            }
        }

        private Window PlayMeetingSpeech(MeetingStage stage, CompanyMeetingState m, UiReveal reveal, Action skip, Action completed)
        {
            Ui.Clear(stage.Projection);
            var projection = MeetingSpeechProjection(stage, MeetingSpeechTitle(m.Speech), "");
            stage.Atmosphere.gameObject.SetActive(true);
            stage.Skip.gameObject.SetActive(true);
            var mood = stage.Seats.Select(seat => MeetingSeatMood(seat, m)).ToArray();
            string speech = MeetingSpeechLine(m.Speech);
            Text line = null;
            RawImage portrait = null;
            RectTransform identity = null, placeholder = null, dialoguePanel = null;
            const float speechHeight = 245, speakerWidth = 220;
            var dialogue = OpenWindow("", DialogueWidth, speechHeight, w =>
            {
                dialoguePanel = (RectTransform)w.Content.parent;
                DockDialogue(w, dialoguePanel, true);
                w.Fitter.BottomResized = null;
                w.Content.GetComponent<VerticalLayoutGroup>().enabled = false;
                var frame = BuildBottomDialogueFrame(w, speakerWidth, 28);
                identity = frame.Identity;
                portrait = frame.Portrait;
                portrait.raycastTarget = false;
                placeholder = Ui.Rect(portrait.transform, "DefaultPortrait").Anchor(.12f, .03f, .88f, .96f);
                DrawMeetingSilhouette(placeholder, Ui.FlatCardEdge);
                line = DialogueSpeechLabel(frame.Body, 28);
                line.rectTransform.Anchor(0, 0, 1, 1, 0, 46, 0, 55);
                var button = Ui.Button(frame.Body, GameText.Translate("跳过"), skip, 18, Ui.ButtonSecondary);
                ((RectTransform)button.transform).Anchor(1, 0, 1, 0, -128, 0, 0, -42);
            }, holds: false, closable: false, scrollContent: false, showTitleBar: false, animateOpen: false);

            void Speaker(MeetingSeat seat, MeetingMood tone)
            {
                Ui.Clear(identity);
                var name = BottomDialogueName(identity, seat == null ? GameText.Translate("你") : seat.Name, 328);
                name.verticalOverflow = VerticalWrapMode.Truncate;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 22;
                name.resizeTextMaxSize = 32;
                string role = seat == null ? GameText.Translate("发言") : seat.Role;
                DialoguePill(identity, role, 16, Ui.FlatBand, Ui.TextColor);
                string attitude = seat == null ? MeetingSpeechTitle(m.Speech) : tone == MeetingMood.Cheer ? "满意"
                    : tone == MeetingMood.Frown ? "不满" : "再看看";
                DialoguePill(identity, GameText.Translate(attitude), 16, Ui.FlatBand, MeetingMoodInk(tone));
                if (seat != null)
                    Ui.Size(Ui.Label(identity, GameText.Format("{0} · 持股 {1:P1}",
                        GameText.Translate(seat.WantsDividend ? "希望多分红" : "希望留现金"), seat.Shares), 16, color: Ui.Dim), 0, 26, 1);
                portrait.texture = seat?.Portrait == null ? null : Resources.Load<Texture2D>("PortraitsAnimeCut/" + seat.Portrait)
                    ?? seat.StagePortrait;
                // 发言席与座位使用同一近景，切换发言人时还原其他类型立绘的取景。
                if (!TryFrameBust(portrait, (speakerWidth - 6) / (speechHeight - 14)))
                    portrait.uvRect = new Rect(0, 0, 1, 1);
                portrait.color = portrait.texture == null ? Color.clear : Color.white;
                placeholder.gameObject.SetActive(portrait.texture == null);
            }

            Speaker(null, MeetingMood.Nod);
            stage.FocusShade.color = Ui.WorldShade;
            stage.PodiumLight.enabled = true;
            reveal.Pop(dialoguePanel, 0, .96f);
            reveal.Slide(dialoguePanel, 0, new Vector2(0, -24), .22f);
            reveal.At(stage.Root, .03f, () => SoundFx.Play(Sfx.PopupAlert), onSkip: false);
            float speechDuration = Mathf.Clamp(speech.Length * .055f, .8f, 3.4f);
            reveal.TypeLine(line, speech, .24f, speechDuration);
            reveal.TypeLine(projection, speech, .24f, speechDuration);
            float waiting = .24f + speechDuration, reactions = waiting + .9f;
            reveal.Add(line.transform, waiting, .9f, p =>
            {
                if (p > 0) line.text = p >= 1 ? speech : speech + "\n" + (p < .37f ? "●" : p < .73f ? "● ●" : "● ● ●");
            }, linear: true);
            int moodBalance = mood.Count(tone => tone == MeetingMood.Cheer) - mood.Count(tone => tone == MeetingMood.Frown);
            reveal.At(stage.Root, reactions, () =>
            {
                stage.FocusShade.color = Color.clear;
                stage.PodiumLight.enabled = false;
                line.text = speech;
                string energy = moodBalance > 0 ? "热烈" : moodBalance < 0 ? "冷场" : "平淡";
                stage.MoodLabel.text = GameText.Format("会场气氛 · {0}", GameText.Translate(energy));
                stage.MoodFill.color = moodBalance > 0 ? Ui.ChromeGood : moodBalance < 0 ? Ui.ChromeWarn : Ui.ChromeGold;
            });
            reveal.FillBar(stage.MoodFill, reactions, .5f, Mathf.Clamp01(.5f + moodBalance * .12f));
            reveal.At(stage.Audience, reactions, () => SoundFx.Play(m.SpeechSucceeded ? Sfx.GoalCheer : Sfx.CrowdGroan), onSkip: false);
            for (int i = 0; i < stage.Spectators.Length; i++)
                reveal.Bounce(stage.Spectators[i], reactions + i % 4 * .037f, m.SpeechSucceeded ? 4 : 3,
                    m.SpeechSucceeded ? Vector2.up * 9 : Vector2.right * 5, .72f);
            for (int i = 0; i < stage.Seats.Length; i++)
            {
                var seat = stage.Seats[i];
                var tone = mood[i];
                float at = reactions + i * .26f;
                AnimateMeetingSeat(seat, tone, reveal, at);
                if (!seat.Public && tone != MeetingMood.Nod)
                    MeetingBubble(seat, MeetingReactionLine(seat, tone, i, m.Year), MeetingMoodInk(tone), reveal, at, .85f);
            }
            int[] responders = new[] { 2, 1, 3, 0, 4 }.Where(i => !stage.Seats[i].Public).ToArray();
            responders = responders.Take(stage.Seats[0].Public ? 2 : 3).ToArray();
            if (responders.Length == 3 && !stage.Seats[0].Public) responders[2] = 0;
            float response = reactions + 1.22f;
            foreach (int index in responders)
            {
                var seat = stage.Seats[index];
                var tone = mood[index];
                string reply = GameText.Translate(MeetingReactionLine(seat, tone, index, m.Year));
                reveal.At(stage.Root, response, () =>
                {
                    Speaker(seat, tone);
                    line.text = reply;
                    SetSeatLight(seat, Ui.ChromeGold, 1);
                }, onSkip: false);
                reveal.At(stage.Root, response + 1.64f, () => SetSeatLight(seat, Ui.ChromeGold, 0));
                response += 1.7f;
            }
            reveal.At(stage.Root, response, () =>
            {
                dialogue.Close();
                stage.FocusShade.color = Color.clear;
                stage.PodiumLight.enabled = false;
                projection.text = speech;
            });
            MeetingStamp(stage, reveal, response, m.SpeechSucceeded ? "✓ 发言获得认可" : "✗ 发言未获认可",
                m.SpeechSucceeded ? Ui.Good : Ui.Warn, m.SpeechSucceeded ? Sfx.Success : Sfx.Error);
            if (!m.SpeechSucceeded) reveal.Shake(stage.Root, response, 5, .38f);
            reveal.At(stage.Root, response + .4f, () =>
            {
                stage.Skip.gameObject.SetActive(false);
                completed();
            });
            return dialogue;
        }

        private static void AnimateMeetingSeat(MeetingSeat seat, MeetingMood tone, UiReveal reveal, float at)
        {
            if (seat.Public) return;
            if (tone != MeetingMood.Nod)
                reveal.Add(seat.View, at, .66f, p =>
                {
                    if (p > 0) SetSeatLight(seat, MeetingMoodInk(tone, true), Mathf.Sin(p * Mathf.PI));
                });
            int beats = tone == MeetingMood.Cheer ? 4 : tone == MeetingMood.Frown ? 3 : 2;
            Vector2 motion = tone == MeetingMood.Frown ? Vector2.right * 5 : Vector2.up * (tone == MeetingMood.Cheer ? 9 : 3);
            reveal.Bounce(seat.View, at, beats, motion, .69f);
        }

        private void PlayMeetingResult(MeetingStage stage, CompanyGovernance company, CompanyMeetingState m, UiReveal reveal)
        {
            long previous = Math.Max(100, S.CityInvestmentPrice(company.Ticker).Cents);
            long next = Math.Max(100, (long)Math.Round(previous * (1 + m.StockChange)));
            var history = S.StockQuotes(company.Ticker).GroupBy(quote => quote.Minute / 1440)
                .Select(day => day.Last().PriceCents).TakeLast(8).ToList();
            if (history.LastOrDefault() != previous) history.Add(previous);
            var chart = Ui.Rect(stage.Projection, "MeetingStockTrend").Anchor(0, 0, 1, 1, 1, 8, 114, 8)
                .gameObject.AddComponent<StockPriceGraphic>();
            chart.InitializeMeetingTrend(history.ToArray(), next, m.StockChange);
            var readout = Ui.FlatPanel(stage.Projection, "MeetingStockReadout", StockPriceGraphic.MarketReadoutFill, StockPriceGraphic.MarketReadoutEdge);
            readout.rectTransform.Anchor(1, 0, 1, 1, -107, 12, 5, 21);
            Ui.Label(readout.transform, GameText.Translate("股价预期"), 15, TextAnchor.UpperCenter, Ui.ChromeInk)
                .rectTransform.Anchor(0, 1, 1, 1, 2, -25, 2, 5);
            Color ink = m.StockChange >= 0 ? Ui.ChromeGood : Ui.ChromeWarn;
            var price = Ui.Label(readout.transform, GameText.Amount(Money.FromCents(next)), 20, TextAnchor.MiddleCenter, ink);
            price.rectTransform.Anchor(0, 0, 1, 1, 3, 18, 3, 25);
            var delta = Ui.Label(readout.transform, m.StockChange.ToString("+0.0%;-0.0%;0%"), 16, TextAnchor.LowerCenter, ink);
            delta.rectTransform.Anchor(0, 0, 1, 0, 2, 4, 2, -23);
            if (reveal == null)
            {
                stage.Screen.color = Ui.ChromeWell;
                stage.Banner.text = GameText.Translate("本届大会结束");
                return;
            }
            chart.SetMeetingTrendProgress(0);
            var pending = Ui.Label(stage.Screen.transform, GameText.Translate("大会结果"), 24, TextAnchor.MiddleCenter);
            pending.rectTransform.Fill(8);
            var resultContent = stage.Projection.gameObject.AddComponent<CanvasGroup>();
            resultContent.alpha = 0;
            stage.Skip.gameObject.SetActive(true);
            reveal.At(stage.Root, MeetingPriceAt, () =>
            {
                stage.Screen.color = Ui.ChromeWell;
                pending.gameObject.SetActive(false);
                resultContent.alpha = 1;
            });
            reveal.Add(chart.transform, MeetingPriceAt, MeetingPriceDuration, chart.SetMeetingTrendProgress);
            reveal.CountNumber(price, previous, next, v => GameText.Amount(Money.FromCents((long)Math.Round(v))), MeetingPriceAt, MeetingPriceDuration);
            reveal.CountNumber(delta, 0, m.StockChange, v => v.ToString("+0.0%;-0.0%;0%"), MeetingPriceAt, MeetingPriceDuration);
            reveal.At(chart.transform, MeetingPriceAt, () =>
            {
                if (m.StockChange != 0) SoundFx.Play(m.StockChange > 0 ? Sfx.LevelUp : Sfx.Error);
            }, onSkip: false);
            reveal.Shake(stage.Root, MeetingPriceAt, 5, .38f);
            if (m.Speech != CompanyMeetingSpeech.Skip)
                foreach (var seat in stage.Seats)
                    AnimateMeetingSeat(seat, m.StockChange < 0 ? MeetingMood.Frown
                        : m.StockChange > 0 && seat.WantsDividend ? MeetingMood.Cheer : MeetingMood.Nod, reveal, 1.5f);
            reveal.At(stage.Root, MeetingResultEnd, () =>
            {
                stage.Banner.text = GameText.Translate("本届大会结束");
                stage.Skip.gameObject.SetActive(false);
            });
            reveal.At(stage.Root, MeetingResultEnd, () => SoundFx.Play(Sfx.StockThud), onSkip: false);
        }
    }
}
