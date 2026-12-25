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
        private bool AnnualMeetingBlocksEscape => _annualMeetingWindow is { Closed: false };

        private void TryShowAnnualCompanyMeeting()
        {
            if (AnnualMeetingBlocksEscape || AnyModalOpen || MainMenuOpen
                || _ctrl.Placing || _ctrl.PetFocusActive || OpeningMealRestricted) return;
            bool fresh = S.MandatoryCompanyMeeting == null;
            if (S.TryRaiseAnnualMeeting()) OpenAnnualCompanyMeeting(S.MandatoryCompanyMeeting, fresh);
        }

        private void BuildCompanyMeetingPage(Transform parent, Window window, CompanyGovernance g)
        {
            var current = CompanyCard(parent, "年度大会");
            if (S.CompanyCanMeet(g))
            {
                string date = GameText.Format("{0} · 09:00", S.NextCompanyAnnualMeeting(g));
                var status = Ui.Row(current,77,8);
                Reading(status,UiIcon.Calendar,"年度大会",date,Ui.Accent);
                Reading(status,UiIcon.Stocks,"我的持股",StockRatioText(S.ShareholderRatio(g,GameSession.PlayerShareholderId)),Ui.Accent);
                Reading(status,UiIcon.Relations,"公司信任",GameText.Format("{0} / 100",g.Trust),g.Trust>=60 ? Ui.Good : Ui.Warn);
                bool controller = S.CompanyRoleOf(g) == CompanyRole.Controller;
                if (g.MeetingState==null)
                    Line(current, GameText.Translate(controller ? "会议开放后自动召开" : "持股达到 1% 可自行参会"), 16, Ui.Dim);
                string blocker = S.CompanyAnnualMeetingBlocker(g);
                WithArt(CompanyButton(current, g.MeetingState != null ? "继续大会" : "参加大会", () =>
                {
                    bool fresh = g.MeetingState == null;
                    if (S.BeginCompanyAnnualMeeting(g)) OpenAnnualCompanyMeeting(g, fresh);
                }, blocker, primary: true),UiIcon.Employees,27);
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

        private void OpenAnnualCompanyMeeting(CompanyGovernance g, bool fresh = false)
        {
            if (g?.MeetingState == null || _annualMeetingWindow is { Closed: false }) return;
            bool required = g.MeetingState.Required;
            int previousStep = fresh ? -1 : g.MeetingState.Step;
            UiReveal motion = null;
            Window speechWindow = null;
            bool showObjection = false;
            bool previewSpeech = false, previewChanged = false;
            if (required) _ctrl.SaveCompanyMeetingCheckpoint();
            var size = AnnualMeetingWindowSize();
            var window = OpenWindow(GameText.Format("年度大会 · {0}", LocalizedGovernanceName(g.Ticker)), size.x, size.y, w =>
            {
                var state = g.MeetingState;
                if (state == null) return;
                motion?.FinishAll();
                speechWindow?.Close();
                speechWindow = null;
                motion = state.Step != previousStep ? NewUiReveal() : null;
                previousStep = state.Step;
                var reveal = motion;
                UiReveal speechMotion = null;
                void SkipMotion()
                {
                    (speechMotion ?? reveal)?.FinishAll();
                }

                BuildMeetingSteps(w.Content, state.Step, reveal);
                var stage = BuildMeetingStage(w.Content, g, state, SkipMotion);
                var host = Ui.Size(Ui.Rect(w.Content, "AnnualMeetingPage"), -1, -1, 1);
                host.GetComponent<LayoutElement>().flexibleHeight = 1;
                var view = Ui.Rect(host, "MeetingContent").Fill();
                Ui.VList(view, 8, 0);
                var footer = Ui.Size(Ui.Rect(w.Content, "MeetingFooter"), -1, 44);
                Ui.VList(footer, 0, 0);

                void Advance()
                {
                    if (reveal?.Pending == true)
                    {
                        reveal.FinishAll();
                        return;
                    }
                    if (!S.AdvanceCompanyMeeting(g)) return;
                    if (required) _ctrl.SaveCompanyMeetingCheckpoint();
                    w.Rebuild();
                }

                switch (state.Step)
                {
                    case 0:
                        BuildAnnualReport(view, state, reveal);
                        PlayMeetingReport(stage, state, reveal);
                        MeetingAction(footer, "继续", Advance);
                        break;
                    case 1:
                        BuildBoardReview(view, state, reveal, true);
                        PlayMeetingReview(stage, state, reveal);
                        if (showObjection)
                        {
                            showObjection = false;
                            ShowMeetingObjection(stage);
                        }
                        if (S.CompanyRoleOf(g) == CompanyRole.Director)
                            CompanyButton(view, state.RaisedObjection ? "撤回异议" : "对评议提出异议", () =>
                            {
                                if (!S.ToggleCompanyMeetingObjection(g)) return;
                                showObjection = state.RaisedObjection;
                                w.Rebuild();
                            });
                        MeetingAction(footer, "继续", Advance);
                        break;
                    case 2:
                        var preview = previewChanged ? NewUiReveal() : null;
                        previewChanged = false;
                        PreviewMeetingSpeech(stage, state, previewSpeech, preview);
                        PlayUiReveal(preview);
                        var viewResult = Ui.Size(Ui.Button(footer, GameText.Translate("查看结果"), w.Rebuild, 18, Ui.ButtonHot), -1, 44);
                        viewResult.gameObject.SetActive(false);
                        viewResult.name = "MeetingViewResult";
                        BuildMeetingSpeech(view, footer, g, state, w, state.SelectedSpeech, selected =>
                        {
                            state.SelectedSpeech = selected;
                            previewSpeech = previewChanged = true;
                            if (required) _ctrl.SaveCompanyMeetingCheckpoint();
                        }, state.Proposal, proposal => state.Proposal = proposal, selected =>
                        {
                            if (!S.ChooseCompanyMeetingSpeech(g, selected, state.Proposal)) return;
                            if (required) _ctrl.SaveCompanyMeetingCheckpoint();
                            var performance = selected == CompanyMeetingSpeech.Skip ? null : NewUiReveal();
                            if (performance == null) { w.Rebuild(); return; }
                            reveal?.FinishAll();
                            motion = speechMotion = performance;
                            foreach (var button in view.GetComponentsInChildren<Button>()) button.interactable = false;
                            foreach (Transform item in footer)
                                if (item != viewResult.transform) item.gameObject.SetActive(false);
                            speechWindow = PlayMeetingSpeech(stage, state, performance, SkipMotion, () =>
                            {
                                speechWindow = null;
                                viewResult.gameObject.SetActive(true);
                            });
                            PlayUiReveal(performance);
                        });
                        break;
                    default:
                        BuildMeetingResult(view, state, reveal);
                        BuildMeetingAttitudes(view, stage, state);
                        PlayMeetingResult(stage, g, state, reveal);
                        var done = MeetingAction(footer, "完成", () =>
                        {
                            if (!S.CompleteCompanyAnnualMeeting(g)) return;
                            SoundFx.Play(Sfx.Confirm);
                            if (required) _ctrl.SaveCompanyMeetingCheckpoint();
                            w.Close();
                            CompanyWorkspaceWindow?.RequestRebuild();
                        });
                        if (reveal != null)
                        {
                            done.interactable = false;
                            var gate = done.gameObject.AddComponent<CompanyResultButtonGate>();
                            gate.Begin(done, Time.unscaledTime + MeetingResultEnd);
                            reveal.At(done.transform, MeetingResultEnd, gate.Finish);
                        }
                        break;
                }
                PlayUiReveal(reveal);
            }, closable: false, scrollContent: false, animateOpen: false, onClosed: () =>
            {
                motion?.FinishAll();
                speechWindow?.Close();
                _annualMeetingWindow = null;
            });
            _annualMeetingWindow = window;
            window.Fitter.Responsive(AnnualMeetingWindowSize, WeeklyWindowScale, null);
        }

        private static Vector2 AnnualMeetingWindowSize() => new Vector2(WeeklyWindowSize().x, 890);

        private Button MeetingAction(Transform parent, string title, Action action) =>
            Ui.Size(Ui.Button(parent, GameText.Translate(title), action, 18, Ui.ButtonHot), -1, 44);

        private void BuildMeetingSteps(Transform parent, int active, UiReveal reveal)
        {
            var row = Ui.Row(parent, 48, 6);
            string[] stages = { "年度报告", "董事会评议", "发言", "结果" };
            for (int i = 0; i < stages.Length; i++)
            {
                var part = Ui.Size(Ui.Rect(row, "MeetingStep_" + i), 0, 48, 1);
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
            var stats = MeetingReportStats(m);
            for (int i = 0; i < stats.Length; i++)
            {
                var item = stats[i];
                var row = Ui.Row(paper, 34, 10);
                var high = row.gameObject.AddComponent<Image>();
                high.color = Color.clear;
                high.raycastTarget = false;
                Ui.Size(Ui.Label(row, GameText.Translate(item.Label), 19), 0, 34, 1);
                string Display(double n) => MeetingMetric(item.Label, n, item.Money);
                var label = Ui.Size(Ui.Label(row, Display(item.Value), 19, TextAnchor.MiddleRight, Ui.Accent), 240, 34);
                reveal?.CountNumber(label, 0, item.Value, Display, MeetingReportAt(i), .9f);
                reveal?.Add(row, MeetingReportAt(i), 1.13f,
                    p => high.color = Color.Lerp(Color.clear, Ui.FlatRow, Mathf.Sin(p * Mathf.PI)));
            }
        }

        private void BuildBoardReview(Transform parent, CompanyMeetingState m, UiReveal reveal, bool roomy)
        {
            var card = roomy ? CompanyCard(parent, "董事会评议") : CompactMeetingCard(parent, "董事会评议");
            var entries = MeetingReviewChecks(m);
            for (int i = 0; i < entries.Length; i++)
            {
                var item = entries[i];
                int height = roomy ? 52 : 24;
                var row = Ui.Row(card, height, 7);
                Ui.Size(Ui.Label(row, GameText.Translate(item.Item1), 17), 0, height, 1);
                var mark = Ui.Size(Ui.Label(row, item.Item2 ? "✓" : "✗", 23,
                    TextAnchor.MiddleCenter, item.Item2 ? Ui.Good : Ui.Warn), 45, height);
                if (reveal != null)
                {
                    reveal.Stamp(mark.transform, MeetingReviewAt(i) + .75f);
                }
            }
            var review = Ui.Size(Ui.Label(card, GameText.Translate(GameSession.CompanyReviewName(m.Review)), roomy ? 22 : 18,
                color: m.Review < 0 ? Ui.Warn : Ui.Good), -1, roomy ? 32 : 24);
            reveal?.Pop(review.transform, MeetingReviewVerdictAt);
        }

        private void BuildMeetingSpeech(Transform parent, Transform footer, CompanyGovernance g, CompanyMeetingState m, Window w,
            CompanyMeetingSpeech selected, Action<CompanyMeetingSpeech> select, CompanyMeetingProposal proposal,
            Action<CompanyMeetingProposal> chooseProposal, Action<CompanyMeetingSpeech> submit)
        {
            var cols = Ui.Row(parent, -1, 10);
            Ui.Size(cols, -1, -1, 1);
            var left = Ui.Size(Ui.Rect(cols, "SpeechChoices"), 0, -1, 1.15f);
            Ui.VList(left, 5, 0);
            var speech = CompactMeetingCard(left, "发言");
            var cards = Ui.Row(speech, 76, 6);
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
                }, 17, Ui.SelectedButton(selected == choice.Speech), S.CompanyCanSpeak), 0, 76, 1);
            Ui.Size(Ui.Label(speech, GameText.Translate(S.CompanyCanSpeak ? "体能 −15 · 压力 +5" : "体能不足，只能跳过"),
                16, color: S.CompanyCanSpeak ? Ui.Dim : Ui.Warn), -1, 23);
            var forecast = CompactMeetingCard(left, "预计股价反应");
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
            var moods = Ui.Row(forecast, 24, 5);
            foreach (int rating in new[] { 1, 0, -1 })
                Ui.Size(Ui.Label(moods, GameText.Translate(GameSession.CompanyReviewName(rating)), 17, TextAnchor.MiddleCenter,
                    rating == m.Review ? (rating < 0 ? Ui.Warn : Ui.Good) : Ui.Dim), 0, 24, 1);
            Ui.Size(Ui.Label(forecast, GameText.Translate(selected == CompanyMeetingSpeech.Growth ? "增长发言的涨跌幅度较大" :
                m.Review < 0 ? "股价面临下行压力" : m.Review > 0 ? "股价有望小幅走强" : "股价反应取决于发言和评议"), 16), -1, 23);
            if (S.CompanyRoleOf(g) == CompanyRole.Director)
            {
                var director = CompactMeetingCard(left, "股东提案");
                var options = Ui.Row(director, 35, 4);
                foreach (var item in new[] { (CompanyMeetingProposal.None, "听取评议"), (CompanyMeetingProposal.MoreDividends, "要求多分红"),
                    (CompanyMeetingProposal.ReplaceManager, "更换总经理") })
                    Ui.Tab(options, GameText.Translate(item.Item2), () => { chooseProposal(item.Item1); w.Rebuild(); }, proposal == item.Item1, 148);
            }
            var right = Ui.Rect(cols, "ShareholderConcerns");
            Ui.Size(right, 0, -1, 1);
            Ui.VList(right, 6, 0);
            BuildBoardReview(right, m, null, false);
            var concerns = CompactMeetingCard(right, "股东诉求");
            foreach (var holder in g.Holders.Where(h => h.Shares > 0 && h.OwnerId != GameSession.PlayerShareholderId
                && h.OwnerId != GameSession.PublicShareholderId).OrderByDescending(h => h.Shares).Take(5))
            {
                var row = Ui.Row(concerns, 25, 6);
                PortraitThumb(row, S.ShareholderPortrait(holder.OwnerId), 23, null);
                Ui.Size(Ui.Label(row, LocalizedShareholder(holder.OwnerId), 15), 0, 25, 1);
                Ui.Size(Ui.Label(row, (holder.Shares / (double)g.TotalShares).ToString("P1"), 15), 55, 25);
                Ui.Size(Ui.Label(row, GameText.Translate(S.CompanyShareholderWantsPayout(g, holder.OwnerId) ? "希望多分红" : "希望留现金"),
                    15, TextAnchor.MiddleRight, Ui.Dim), 132, 25);
            }
            var buttons = Ui.Row(footer, 44, 8);
            Ui.Size(Ui.Rect(buttons, "MeetingActionSpace"), 0, 44, 1);
            Ui.Size(Ui.Button(buttons, GameText.Translate("发言"), () => submit(selected), 18, Ui.ButtonHot, S.CompanyCanSpeak), 168, 44);
            Ui.Size(Ui.Button(buttons, GameText.Translate("跳过"), () => submit(CompanyMeetingSpeech.Skip), 18, Ui.ButtonSecondary), 140, 44);
        }

        private void BuildMeetingResult(Transform parent, CompanyMeetingState m, UiReveal reveal)
        {
            var result = CompactMeetingCard(parent, "大会结果");
            Ui.Size(Ui.Label(result, GameText.Translate(GameSession.CompanyReviewName(m.Review)), 22,
                color: m.Review < 0 ? Ui.Warn : Ui.Good), -1, 28);
            if (m.Speech != CompanyMeetingSpeech.Skip)
            {
                var verdict = Ui.Size(Ui.Rect(result, "SpeechVerdict"), -1, 30);
                var speech = Ui.Label(verdict, GameText.Translate(m.SpeechSucceeded ? "✓ 发言获得认可" : "✗ 发言未获认可"), 24,
                    TextAnchor.MiddleLeft, m.SpeechSucceeded ? Ui.Good : Ui.Warn);
                speech.rectTransform.Fill();
                reveal?.Pop(speech.transform, .5f);
            }
            if (m.Dissent) Line(result, GameText.Translate("小股东对分红安排提出异议"), 17, Ui.Warn);
            if (m.Proposal != CompanyMeetingProposal.None)
                Line(result, GameText.Format("{0} · {1}", GameText.Translate(m.Proposal == CompanyMeetingProposal.MoreDividends ? "要求多分红" : "更换总经理"),
                    GameText.Translate(m.ProposalPassed ? "投票通过" : "未通过")), 17, m.ProposalPassed ? Ui.Good : Ui.Warn);
            var trust = Ui.Size(Ui.Label(result, GameText.Format("公司信任 {0:+0;-0;0}", m.TrustChange), 21,
                color: m.TrustChange >= 0 ? Ui.Good : Ui.Warn), -1, 27);
            reveal?.Pop(trust.transform, 1f);
            var price = Ui.Size(Ui.Label(result, GameText.Format("股价预期 {0:+0.0%;-0.0%;0%}", m.StockChange), 21,
                color: m.StockChange >= 0 ? Ui.Good : Ui.Warn), -1, 27);
            reveal?.CountNumber(price, 0, m.StockChange, v => GameText.Format("股价预期 {0:+0.0%;-0.0%;0%}", v),
                MeetingPriceAt, MeetingPriceDuration);
            var track = Ui.Size(Ui.Panel(result, "MeetingPriceTrack", Ui.PanelBg), -1, 13);
            var bar = Ui.Panel(track.transform, "PriceReaction", m.StockChange >= 0 ? Ui.Good : Ui.Warn);
            float progress = Mathf.Clamp01(.5f + (float)m.StockChange * 18);
            bar.rectTransform.Anchor(0, 0, progress, 1);
            reveal?.FillBar(bar, MeetingPriceAt, .5f, progress, MeetingPriceDuration);
        }
    }

    internal sealed class CompanyResultButtonGate : MonoBehaviour
    {
        private Button _button;
        private float _enableAt;
        internal void Begin(Button button, float at) { _button = button; _enableAt = at; }
        internal void Finish()
        {
            if (_button != null) _button.interactable = true;
            Destroy(this);
        }
        private void LateUpdate()
        {
            if (_button == null) { Destroy(this); return; }
            if (Time.unscaledTime >= _enableAt) Finish();
        }
    }
}
