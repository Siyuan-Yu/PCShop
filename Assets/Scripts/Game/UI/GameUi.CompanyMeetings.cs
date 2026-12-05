using System;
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
        private Window _annualMeetingWindow;
        private bool AnnualMeetingBlocksEscape => _annualMeetingWindow != null && !_annualMeetingWindow.Closed
            && S.MandatoryCompanyMeeting != null;

        private void TryShowAnnualCompanyMeeting()
        {
            if (_annualMeetingWindow != null && !_annualMeetingWindow.Closed || AnyModalOpen || MainMenuOpen
                || _ctrl.Placing || _ctrl.PetFocusActive || OpeningMealRestricted || !S.TryRaiseAnnualMeeting()) return;
            OpenAnnualCompanyMeeting(S.MandatoryCompanyMeeting);
        }

        private void BuildCompanyMeetingPage(Transform parent, Window window, CompanyGovernance g)
        {
            var current = CompanyCard(parent, "年度大会");
            if (S.CompanyCanMeet(g))
            {
                string date = GameText.Format("{0} · 09:00", S.NextCompanyAnnualMeeting(g));
                Line(current, date, 23, Ui.Accent);
                bool controller = S.CompanyRoleOf(g) == CompanyRole.Controller;
                Line(current, GameText.Translate(controller ? "会议开放后自动召开" : "持股达到 1% 可自行参会"), 16, Ui.Dim);
                string blocker = S.CompanyAnnualMeetingBlocker(g);
                CompanyButton(current, g.MeetingState != null ? "继续大会" : "参加大会", () =>
                {
                    if (S.BeginCompanyAnnualMeeting(g)) OpenAnnualCompanyMeeting(g);
                }, blocker, primary: true);
            }
            else Line(current, GameText.Translate("公司上市后才会召开股东大会。"), 17, Ui.Dim);
            var pending = g.Resolutions.Where(r => !r.Closed).ToArray();
            foreach (var proposal in pending)
            {
                var card = CompanyCard(parent, GameSession.CompanyResolutionName(proposal.Kind));
                Line(card, GameText.Format("投票截止 {0}", CityTime(proposal.DueAt)), 16, Ui.Dim);
                var row = Ui.Row(card, 34, 6);
                foreach (CompanyVote vote in new[] { CompanyVote.Support, CompanyVote.Oppose, CompanyVote.Abstain })
                {
                    Ui.Size(Ui.Button(row, GameText.Translate(vote == CompanyVote.Support ? "支持" : vote == CompanyVote.Oppose ? "反对" : "弃权"),
                        () => { if (S.VoteCompanyResolution(g.Ticker, proposal.Id, vote)) window.Rebuild(); }, 16,
                        Ui.SelectedButton(proposal.PlayerVote == vote), S.CompanyMeetingBlocker(g) == null), 0, 34, 1);
                }
            }
            var history = CompanyCard(parent, "历史大会");
            Ui.Size(history).GetComponent<LayoutElement>().flexibleHeight = 1;
            var list = PhoneFlexibleScroll(history, "CompanyMeetingHistory");
            if (g.Meetings.Length == 0) Line(list, GameText.Translate("暂无大会记录"), 16, Ui.Dim);
            foreach (var record in g.Meetings.Reverse())
            {
                var paper = CompanyCard(list, GameText.Format("第 {0} 年 · {1}", record.Year, GameText.Translate(record.Missed ? "缺席" : GameSession.CompanyReviewName(record.Review))));
                string reply = record.Missed ? "未召开" : record.Dissent ? "少数股东提出异议" : "股东无额外异议";
                Line(paper, GameText.Format("{0} · {1} · 股价 {2:+0.0%;-0.0%;0%}",
                    GameText.Translate(record.Speech == CompanyMeetingSpeech.Skip ? "未发言" : record.SpeechSucceeded ? "发言成功" : "发言未获认可"),
                    GameText.Translate(reply), record.StockChange), 16);
                if (record.RaisedObjection) Line(paper, GameText.Translate("已记录你对评议的异议"), 15, Ui.Dim);
            }
            foreach (var proposal in g.Resolutions.Where(r => r.Closed).Reverse())
                Line(list, GameText.Format("{0} · {1}", GameText.Translate(GameSession.CompanyResolutionName(proposal.Kind)), GameText.Dialogue(proposal.Result)), 16, Ui.Dim);
        }

        private void OpenAnnualCompanyMeeting(CompanyGovernance g)
        {
            if (g?.MeetingState == null) return;
            if (_annualMeetingWindow != null && !_annualMeetingWindow.Closed) return;
            bool required = g.MeetingState.Required;
            bool firstOpen = true;
            int animatedStage = -1;
            if (required) _ctrl.SaveCompanyMeetingCheckpoint();
            _annualMeetingWindow = OpenWindow(GameText.Format("年度大会 · {0}", LocalizedGovernanceName(g.Ticker)), 1190, 710, w =>
            {
                var state = g.MeetingState;
                if (state == null) return;
                FinishCompanyMotion();
                var reveal = state.Step != animatedStage ? NewUiReveal() : null;
                animatedStage = state.Step;
                if (firstOpen)
                {
                    var overlay = w.Root.GetComponent<Image>();
                    if (overlay != null && reveal != null)
                    {
                        var color = overlay.color;
                        overlay.color = new Color(color.r, color.g, color.b, 0);
                        reveal.Lerp(overlay, new Color(color.r, color.g, color.b, .55f));
                        reveal.Pop(w.Content.parent, 0, .92f);
                    }
                    if (CanAnimateUi && required) SoundFx.Play(Sfx.PopupAlert);
                }
                firstOpen = false;
                BuildMeetingSteps(w.Content, state.Step, reveal);
                var host = Ui.Size(Ui.Rect(w.Content, "AnnualMeetingPage"), -1, -1, 1);
                host.GetComponent<LayoutElement>().flexibleHeight = 1;
                var view = Ui.Rect(host, "MeetingContent").Fill();
                Ui.VList(view, 8, 0);
                reveal?.Fade(view, 0, .20f, .34f);
                reveal?.Slide(view, 0, new Vector2(24, 0), .25f);
                bool leaving = false;
                void NextPage()
                {
                    leaving = true;
                    var exit = NewUiReveal();
                    if (exit == null) { w.Rebuild(); return; }
                    var position = view.anchoredPosition;
                    var group = view.GetComponent<CanvasGroup>() ?? view.gameObject.AddComponent<CanvasGroup>();
                    exit.Add(view, 0, .15f, p =>
                    {
                        view.anchoredPosition = position - new Vector2(24 * p, 0);
                        group.alpha = 1 - p;
                        if (p >= 1) w.RequestRebuild();
                    });
                    PlayCompanyMotion(exit);
                }
                void Step()
                {
                    if (leaving || !S.AdvanceCompanyMeeting(g)) return;
                    if (required) _ctrl.SaveCompanyMeetingCheckpoint();
                    NextPage();
                }
                if (state.Step == 0)
                {
                    BuildAnnualReport(view, state, reveal);
                    MeetingAction(w.Content, "继续", Step);
                }
                else if (state.Step == 1)
                {
                    BuildBoardReview(view, state, reveal, true);
                    if (S.CompanyRoleOf(g) == CompanyRole.Director)
                        CompanyButton(view, state.RaisedObjection ? "撤回异议" : "对评议提出异议", () =>
                        {
                            if (S.ToggleCompanyMeetingObjection(g)) w.Rebuild();
                        });
                    MeetingAction(w.Content, "继续", Step);
                }
                else if (state.Step == 2)
                {
                    BuildMeetingSpeech(view, w.Content, g, state, w, state.SelectedSpeech, speech =>
                        {
                            state.SelectedSpeech = speech;
                            if (required) _ctrl.SaveCompanyMeetingCheckpoint();
                        },
                        state.Proposal, choice => state.Proposal = choice, speech =>
                        {
                            if (leaving || !S.ChooseCompanyMeetingSpeech(g, speech, state.Proposal)) return;
                            if (required) _ctrl.SaveCompanyMeetingCheckpoint();
                            NextPage();
                        });
                }
                else
                {
                    float anticipation = state.Speech == CompanyMeetingSpeech.Skip ? 0 : .8f;
                    BuildMeetingResult(view, state, reveal, anticipation);
                    var done = MeetingAction(w.Content, "完成", () =>
                    {
                        if (!S.CompleteCompanyAnnualMeeting(g)) return;
                        if (required) _ctrl.SaveCompanyMeetingCheckpoint();
                        w.Close();
                        _governanceWindow?.RequestRebuild();
                    });
                    if (reveal != null)
                    {
                        done.interactable = false;
                        // Keep the outcome visible even if the user clicks other parts of the page.
                        float enableAt = Time.unscaledTime + anticipation + .6f;
                        var gate = w.Root.gameObject.AddComponent<CompanyResultButtonGate>();
                        gate.Begin(done, enableAt);
                    }
                }
                PlayCompanyMotion(reveal);
                if (state.Step != 3) ArmCompanyMotionSkip(w.Content);
            }, closable: !required, scrollContent: false, animateOpen: false,
                onClosed: () => { _annualMeetingWindow = null; FinishCompanyMotion(); });
        }

        private Button MeetingAction(Transform parent, string title, Action action) =>
            Ui.Size(Ui.Button(parent, GameText.Translate(title), action, 18, Ui.ButtonHot), -1, 44);

        private void BuildMeetingSteps(Transform parent, int active, UiReveal reveal)
        {
            var row = Ui.Row(parent, 59, 6);
            string[] stages = { "年度报告", "董事会评议", "发言", "结果" };
            for (int i = 0; i < stages.Length; i++)
            {
                var part = Ui.Size(Ui.Rect(row, "MeetingStep_" + i), 0, 59, 1);
                Ui.VList(part, 4, 0);
                var track = Ui.Size(Ui.Panel(part, "ProgressTrack", Ui.PanelBg2), -1, 5);
                var fill = Ui.Panel(track.transform, "ProgressFill", Ui.Accent);
                fill.rectTransform.Anchor(0, 0, i <= active ? 1 : 0, 1);
                if (i == active) reveal?.FillBar(fill, 0, 0, 1, .25f);
                Ui.Size(Ui.Label(part, (i == active ? "●  " : i < active ? "✓  " : "○  ") + GameText.Translate(stages[i]),
                    17, TextAnchor.MiddleCenter, i <= active ? Ui.Accent : Ui.Dim), -1, 35);
            }
        }

        private void BuildAnnualReport(Transform parent, CompanyMeetingState m, UiReveal reveal)
        {
            var paper = CompanyCard(parent, GameText.Format("第 {0} 年 · 年度报告", m.Year));
            var stats = new[] {
                ("全年营收", m.Revenue, true), ("全年利润", m.Profit, true),
                ("分红合计", m.Dividends, true), ("公司信任变化", (long)m.TrustSinceLastYear, false),
                ("股价", m.SharePrice, true), ("同行排名", (long)m.IndustryRank, false)
            };
            for (int i = 0; i < stats.Length; i++)
            {
                var item = stats[i];
                var row = Ui.Row(paper, 45, 10);
                Ui.Size(Ui.Label(row, GameText.Translate(item.Item1), 19), 0, 41, 1);
                string Display(double n) => item.Item3 ? Money.FromCents((long)n).ToString()
                    : item.Item1 == "同行排名" ? GameText.Format("第 {0:0} 名", n) : n.ToString("+0;-0;0");
                var label = Ui.Size(Ui.Label(row, Display(item.Item2), 19, TextAnchor.MiddleRight, Ui.Accent), 240, 41);
                reveal?.CountNumber(label, 0, item.Item2, Display, .10f * i);
            }
        }

        private void BuildBoardReview(Transform parent, CompanyMeetingState m, UiReveal reveal, bool roomy)
        {
            var card = CompanyCard(parent, "董事会评议");
            var entries = new[] { ("利润达标", m.ProfitPassed), ("员工满意度", m.StaffPassed), (m.ReviewsPay ? "薪酬合理" : "分红水平", m.PayoutPassed) };
            for (int i = 0; i < entries.Length; i++)
            {
                var item = entries[i];
                int height = roomy ? 52 : 34;
                var row = Ui.Row(card, height, 7);
                Ui.Size(Ui.Label(row, GameText.Translate(item.Item1), 17), 0, height, 1);
                var mark = Ui.Size(Ui.Label(row, item.Item2 ? "✓" : "✗", 23,
                    TextAnchor.MiddleCenter, item.Item2 ? Ui.Good : Ui.Warn), 45, height);
                if (reveal != null)
                {
                    float delay = i * .35f;
                    reveal.Stamp(mark.transform, delay);
                    bool played = false;
                    reveal.Add(mark.transform, delay, .15f, p =>
                    {
                        if (played || p <= 0 || p >= 1) return;
                        played = true;
                        SoundFx.Play(item.Item2 ? Sfx.Success : Sfx.Error);
                    });
                }
            }
            var review = Line(card, GameText.Translate(GameSession.CompanyReviewName(m.Review)), 22, m.Review < 0 ? Ui.Warn : Ui.Good);
            reveal?.Pop(review.transform, .88f);
        }

        private void BuildMeetingSpeech(Transform parent, Transform footer, CompanyGovernance g, CompanyMeetingState m, Window w,
            CompanyMeetingSpeech selected, Action<CompanyMeetingSpeech> select, CompanyMeetingProposal proposal,
            Action<CompanyMeetingProposal> chooseProposal, Action<CompanyMeetingSpeech> submit)
        {
            var cols = Ui.Row(parent, -1, 10);
            Ui.Size(cols, -1, -1, 1);
            var left = CompanyCard(cols, "发言", 1.15f);
            var cards = Ui.Row(left, 105, 6);
            (CompanyMeetingSpeech Speech, string Title, string Hint)[] choices = {
                (CompanyMeetingSpeech.Stability, "稳健承诺", "见识"),
                (CompanyMeetingSpeech.Growth, "增长愿景", "魅力"),
                (CompanyMeetingSpeech.ReturnToShareholders, "回馈股东", "近一年分红")
            };
            foreach (var choice in choices)
                Ui.Size(Ui.Button(cards, GameText.Translate(choice.Title) + "\n" + GameText.Translate(choice.Hint), () =>
                {
                    select(choice.Speech);
                    w.Rebuild();
                }, 17, Ui.SelectedButton(selected == choice.Speech), S.CompanyCanSpeak), 0, 105, 1);
            Line(left, GameText.Translate(S.CompanyCanSpeak ? "体能 −15 · 压力 +5" : "体能不足，只能跳过"), 16, S.CompanyCanSpeak ? Ui.Dim : Ui.Warn);
            var forecast = CompanyCard(left, "预计股价反应");
            var meter = Ui.Size(Ui.Panel(forecast, "ForecastTrack", Ui.PanelBg), -1, 22).rectTransform;
            for (int i = 0; i < 3; i++)
            {
                float start = i / 3f;
                Color choice = i == 0 ? Ui.Good : i == 1 ? Ui.Accent : Ui.Warn;
                Ui.Panel(meter, "ForecastSection", new Color(choice.r, choice.g, choice.b, .58f)).rectTransform.Anchor(start, 0, start + 1f / 3f, 1);
            }
            float expected = m.Review > 0 ? .17f : m.Review < 0 ? .83f : .5f;
            if (selected == CompanyMeetingSpeech.Growth) expected = Mathf.Clamp(expected - .09f, .04f, .96f);
            Ui.Panel(meter, "ForecastPointer", Ui.Chrome).rectTransform.Anchor(expected, 0, expected, 1, -2, -3, -2, -3);
            var moods = Ui.Row(forecast, 35, 5);
            foreach (int rating in new[] { 1, 0, -1 })
                Ui.Size(Ui.Label(moods, GameText.Translate(GameSession.CompanyReviewName(rating)), 17, TextAnchor.MiddleCenter,
                    rating == m.Review ? (rating < 0 ? Ui.Warn : Ui.Good) : Ui.Dim), 0, 35, 1);
            Line(forecast, GameText.Translate(selected == CompanyMeetingSpeech.Growth ? "增长发言的涨跌幅度较大" :
                m.Review < 0 ? "股价面临下行压力" : m.Review > 0 ? "股价有望小幅走强" : "股价反应取决于发言和评议"), 16);
            if (S.CompanyRoleOf(g) == CompanyRole.Director)
            {
                var director = CompanyCard(left, "股东提案");
                var options = Ui.Row(director, 35, 4);
                foreach (var item in new[] { (CompanyMeetingProposal.None, "听取评议"), (CompanyMeetingProposal.MoreDividends, "要求多分红"),
                    (CompanyMeetingProposal.ReplaceManager, "更换总经理") })
                    Ui.Tab(options, GameText.Translate(item.Item2), () => { chooseProposal(item.Item1); w.Rebuild(); }, proposal == item.Item1, 148);
            }
            var right = Ui.Rect(cols, "ShareholderConcerns");
            Ui.Size(right, 0, -1, 1);
            Ui.VList(right, 8, 0);
            BuildBoardReview(right, m, null, false);
            var concerns = CompanyCard(right, "股东诉求");
            foreach (var holder in g.Holders.Where(h => h.Shares > 0 && h.OwnerId != GameSession.PlayerShareholderId
                && h.OwnerId != GameSession.PublicShareholderId).OrderByDescending(h => h.Shares).Take(5))
            {
                var row = Ui.Row(concerns, 35, 6);
                PortraitThumb(row, S.ShareholderPortrait(holder.OwnerId), 31, null);
                Ui.Size(Ui.Label(row, LocalizedShareholder(holder.OwnerId), 15), 0, 35, 1);
                Ui.Size(Ui.Label(row, (holder.Shares / (double)g.TotalShares).ToString("P1"), 15), 55, 35);
                Ui.Size(Ui.Label(row, GameText.Translate(S.CompanyShareholderWantsPayout(g, holder.OwnerId) ? "希望多分红" : "希望留现金"),
                    15, TextAnchor.MiddleRight, Ui.Dim), 100, 35);
            }
            var buttons = Ui.Row(footer, 44, 8);
            Ui.Size(Ui.Rect(buttons, "MeetingActionSpace"), 0, 44, 1);
            Ui.Size(Ui.Button(buttons, GameText.Translate("发言"), () => submit(selected), 18, Ui.ButtonHot, S.CompanyCanSpeak), 168, 44);
            Ui.Size(Ui.Button(buttons, GameText.Translate("跳过"), () => submit(CompanyMeetingSpeech.Skip), 18, Ui.ButtonSecondary), 140, 44);
        }

        private void BuildMeetingResult(Transform parent, CompanyMeetingState m, UiReveal reveal, float anticipation)
        {
            var result = CompanyCard(parent, "大会结果");
            Line(result, GameText.Translate(GameSession.CompanyReviewName(m.Review)), 23, m.Review < 0 ? Ui.Warn : Ui.Good);
            if (m.Speech != CompanyMeetingSpeech.Skip)
            {
                var verdict = Ui.Size(Ui.Rect(result, "SpeechVerdict"), -1, 38);
                var speech = Ui.Label(verdict, GameText.Translate(m.SpeechSucceeded ? "✓ 发言获得认可" : "✗ 发言未获认可"), 24,
                    TextAnchor.MiddleLeft, m.SpeechSucceeded ? Ui.Good : Ui.Warn);
                speech.rectTransform.Fill();
                reveal?.Stamp(speech.transform, anticipation);
                if (!m.SpeechSucceeded) reveal?.Shake(result, anticipation);
                if (reveal != null)
                {
                    var waiting = Ui.Label(verdict, "", 23, TextAnchor.MiddleCenter, Ui.Dim);
                    waiting.rectTransform.Fill();
                    reveal.Add(waiting.transform, 0, anticipation, p =>
                    {
                        waiting.text = p >= 1 ? "" : p >= .88f ? "● ● ●" : p >= .55f ? "● ●" : "●";
                    });
                    bool played = false;
                    reveal.Add(speech.transform, anticipation, .18f, p =>
                    {
                        if (played || p <= 0 || p >= 1) return;
                        played = true;
                        SoundFx.Play(m.SpeechSucceeded ? Sfx.Success : Sfx.Error);
                    });
                }
            }
            if (m.Dissent) Line(result, GameText.Translate("小股东对分红安排提出异议"), 17, Ui.Warn);
            if (m.Proposal != CompanyMeetingProposal.None)
                Line(result, GameText.Format("{0} · {1}", GameText.Translate(m.Proposal == CompanyMeetingProposal.MoreDividends ? "要求多分红" : "更换总经理"),
                    GameText.Translate(m.ProposalPassed ? "投票通过" : "未通过")), 17, m.ProposalPassed ? Ui.Good : Ui.Warn);
            var trust = Line(result, GameText.Format("公司信任 {0:+0;-0;0}", m.TrustChange), 21, m.TrustChange >= 0 ? Ui.Good : Ui.Warn);
            reveal?.Pop(trust.transform, anticipation + .10f);
            var price = Line(result, GameText.Format("股价预期 {0:+0.0%;-0.0%;0%}", m.StockChange), 21, m.StockChange >= 0 ? Ui.Good : Ui.Warn);
            reveal?.CountNumber(price, 0, m.StockChange, v => GameText.Format("股价预期 {0:+0.0%;-0.0%;0%}", v), anticipation + .16f);
            var track = Ui.Size(Ui.Panel(result, "MeetingPriceTrack", Ui.PanelBg), -1, 13);
            var bar = Ui.Panel(track.transform, "PriceReaction", m.StockChange >= 0 ? Ui.Good : Ui.Warn);
            float progress = Mathf.Clamp01(.5f + (float)m.StockChange * 18);
            bar.rectTransform.Anchor(0, 0, progress, 1);
            reveal?.FillBar(bar, anticipation, .5f, progress, .6f);
        }
    }

    internal sealed class CompanyResultButtonGate : MonoBehaviour
    {
        private Button _button;
        private float _enableAt;
        internal void Begin(Button button, float at) { _button = button; _enableAt = at; }
        private void LateUpdate()
        {
            if (_button == null) { Destroy(this); return; }
            _button.interactable = Time.unscaledTime >= _enableAt;
            if (_button.interactable) Destroy(this);
        }
    }
}
