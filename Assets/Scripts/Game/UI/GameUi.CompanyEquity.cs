using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using PCShopSell.Core.Time;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void BuildHolderLadder(Transform parent, Window window, CompanyGovernance g, UiReveal reveal)
        {
            long held = S.ShareholderShares(g, GameSession.PlayerShareholderId);
            double ratio = S.ShareholderRatio(g, GameSession.PlayerShareholderId);
            var market = S.CityInvestmentPrice(g.Ticker);
            var metrics = Ui.Row(parent, 78, 8);
            foreach (var fact in new[] {
                ("持股市值", (market * held).ToString()),
                ("累计分红", Money.FromCents(g.PlayerDividendTotal).ToString()),
                ("公司近况", GameText.Translate(g.Trust >= 60 ? "● 良好" : g.Trust >= 45 ? "● 承压" : "● 低迷"))
            })
            {
                var box = CompanyCard(metrics, fact.Item1, 1);
                Line(box, fact.Item2, 21, Ui.Accent);
            }

            var ladder = CompanyCard(parent, "持股阶梯");
            float progress = ratio <= .01 ? Mathf.Lerp(0, .1667f, (float)(ratio / .01))
                : ratio <= .05 ? Mathf.Lerp(.1667f, .5f, (float)((ratio - .01) / .04))
                : Mathf.Lerp(.5f, .8333f, (float)((ratio - .05) / .45));
            var bubbleTrack = Ui.Size(Ui.Rect(ladder, "StakeBubbleTrack"), -1, 28);
            var bubble = Ui.Label(bubbleTrack, ratio.ToString("P2"), 17, TextAnchor.MiddleCenter, Ui.Accent);
            float bubbleX = Mathf.Clamp(progress, .053f, .947f);
            bubble.rectTransform.anchorMin = new Vector2(bubbleX, 0);
            bubble.rectTransform.anchorMax = new Vector2(bubbleX, 1);
            bubble.rectTransform.sizeDelta = new Vector2(100, 0);
            reveal?.Pop(bubble.transform, .09f);
            var track = Ui.Size(Ui.Panel(ladder, "HoldingLadderTrack", Ui.PanelBg), -1, 9).rectTransform;
            var filled = Ui.Panel(track, "HoldingLadderFill", Ui.Accent);
            filled.rectTransform.Anchor(0, 0, progress, 1);
            reveal?.FillBar(filled, .05f, 0, progress, .6f);
            for (int i = 0; i < 3; i++)
            {
                float anchor = (2 * i + 1) / 6f;
                var node = Ui.Panel(track, "HoldingThreshold", progress >= anchor ? Ui.Accent : Ui.Edge);
                Ui.Round(node);
                node.rectTransform.anchorMin = node.rectTransform.anchorMax = new Vector2(anchor, .5f);
                node.rectTransform.sizeDelta = new Vector2(15, 15);
            }
            if (S.DistrictCapitalActive && S.IsCapitalStakeCompany(g.Ticker))
            {
                double threshold = DistrictNarrativeCatalog.CapitalStakeThreshold;
                float x = Mathf.Lerp(.5f, .8333f, (float)((threshold - .05) / .45));
                var marker = Ui.Panel(track, "CapitalStakeFlag", Ui.Good);
                marker.rectTransform.anchorMin = marker.rectTransform.anchorMax = new Vector2(x, .5f);
                marker.rectTransform.sizeDelta = new Vector2(3, 16);
                var labels = Ui.Size(Ui.Rect(ladder, "CapitalStakeFlagLabels"), -1, 23);
                var label = Ui.Label(labels, GameText.Format("{0:P0} · 主线：大股东", threshold), 15, TextAnchor.MiddleCenter, Ui.Good);
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(x, .5f);
                label.rectTransform.sizeDelta = new Vector2(165, 23);
            }
            var steps = Ui.Row(ladder, 142, 7);
            int[] thresholds = { 1, 5, 50 };
            string[] titles = { "参加大会", "董事席位", "控股" };
            string[] descriptions = { "听取报告、向股东发言", "申请席位，信任须达 60", "接管公司，决定预算与分红" };
            for (int i = 0; i < thresholds.Length; i++)
            {
                int threshold = thresholds[i];
                long needed = S.CompanySharesToThreshold(g, threshold);
                var stage = CompanyCard(steps, GameText.Format(threshold == 50 ? "超过 {0}% · {1}" : "{0}% · {1}", threshold,
                    GameText.Translate(titles[i])), 1);
                Line(stage, GameText.Translate(descriptions[i]), 15, Ui.Dim);
                var status = Line(stage, needed == 0 ? GameText.Translate("✓ 已达成")
                    : GameText.Format("还差 {0:P2} · {1:N0} 股 · 约 {2}", needed / (double)g.TotalShares, needed, market * needed),
                    16, needed == 0 ? Ui.Good : Ui.Accent);
                if (needed == 0) reveal?.Pop(status.transform, .14f + .08f * i);
                if (threshold == 5 && needed == 0 && S.CompanyNominationBlocker(g) == null)
                    CompanyButton(stage, "申请董事席位", () => SubmitDirectorNomination(window, g));
                if (threshold == 50 && needed == 0 && S.CompanyTakeoverBlocker(g) == null)
                    CompanyButton(stage, "发起接管", () => OpenCompanyTakeover(window, g), primary: true);
            }

            var summary = Ui.Row(parent, 147, 8);
            var dividend = CompanyCard(summary, "最近分红", 1);
            Line(dividend, g.LastDividendDay < 0 ? GameText.Translate("暂无分红记录") :
                GameText.Format("{0} · 每股 {1}", new GameDate(g.LastDividendDay), Money.FromCents(g.LastDividendPerShare)), 17);
            if (g.PlayerLastDividend > 0)
                Line(dividend, GameText.Format("你收到 {0}", Money.FromCents(g.PlayerLastDividend)), 16, Ui.Good);
            var meeting = CompanyCard(summary, "下次大会", 1);
            Line(meeting, S.CompanyCanMeet(g) ? GameText.Format("{0} · 09:00", S.NextCompanyAnnualMeeting(g))
                : GameText.Translate("公司上市后才会召开股东大会"), 17);
            if (ratio >= .01) CompanyButton(meeting, "查看大会", () => SelectCompanyPage(window, 2),
                primary: S.CompanyAnnualMeetingBlocker(g) == null);
            else Line(meeting, GameText.Translate("持股达到 1% 可参会"), 15, Ui.Dim);

            var actions = Ui.Row(parent, 40, 8);
            Ui.Size(Ui.Button(actions, GameText.Translate("买入 / 卖出"), () => OpenCompanyStock(g, window), 17, Ui.ButtonHot), 0, 39, 1);
            Ui.Size(Ui.Button(actions, GameText.Translate("大宗交易"), () => OpenCompanyLargeTrade(g, window), 17), 0, 39, 1);
            Ui.Size(Ui.Button(actions, GameText.Translate("看财报"), () => OpenCompanyMonthlyReport(g, window), 17), 0, 39, 1);
            if (g.HandoverAt >= 0 && (g.RetentionOfferShopId != null || g.PendingControllerId == GameSession.PlayerShareholderId))
                CompanyButton(parent, "查看交接安排", () => OpenCompanyControlDetails(g, window), primary: true);
            if (g.Resolutions.Any(r => !r.Closed && r.Kind == CompanyResolutionKind.Director))
                CompanyButton(parent, "董事提名正在投票", () => SelectCompanyPage(window, 2));
        }

        private void SubmitDirectorNomination(Window window, CompanyGovernance g) =>
            ConfirmAction("申请董事席位", GameText.Translate("按实际持股计票，支持票超过总股本的一半时通过。"), "提交提名",
                () => { if (S.ProposeCompanyResolution(g.Ticker, CompanyResolutionKind.Director, 0)) window.Rebuild(); });

        private void OpenCompanyStock(CompanyGovernance g, Window window)
        {
            var origin = _governanceStockOrigin;
            window.Close();
            if (origin == null || origin.Closed) OpenCityInvestments(g.Ticker);
            else
            {
                _stockExpanded = g.Ticker;
                if (!S.StockWatched(g.Ticker)) _stockWatchOnly = false;
                origin.Rebuild();
                RevealStock(origin, g.Ticker);
            }
        }

        private void OpenCompanyLargeTrade(CompanyGovernance g, Window parent) =>
            OpenWindow("大宗交易", 1000, 646, w => BuildGovernanceShares(w.Content, w, g),
                onClosed: () => parent.RequestRebuild(), scrollContent: false);

        private void OpenCompanyControlDetails(CompanyGovernance g, Window parent) =>
            OpenWindow("股权 · 控制权", 1070, 750, w => BuildGovernanceControl(w.Content, w, g),
                onClosed: () => parent.RequestRebuild(), scrollContent: false);

        private void OpenCompanyMonthlyReport(CompanyGovernance g, Window parent = null)
        {
            if (g == null) return;
            OpenWindow("公司月报", 860, 670, window =>
            {
                Line(window.Content, LocalizedGovernanceName(g.Ticker), 23, Ui.Accent);
                var current = S.CompanyCurrentMonth(g);
                Line(window.Content, GameText.Format("本月营收 {0} · 利润 {1}", Money.FromCents(current.Revenue), Money.FromCents(current.Profit)), 19);
                var report = g.MonthlyReport;
                if (report != null)
                {
                    var paper = CompanyCard(window.Content, GameText.Format("{0}月收支", report.Month % 12 + 1));
                    Line(paper, GameText.Format("营收 {0} · 利润 {1}", Money.FromCents(report.Revenue), Money.FromCents(report.Profit)), 18);
                    if (S.CompanyRoleOf(g) is CompanyRole.Controller or CompanyRole.Director)
                    {
                        Line(paper, GameText.Format("营销 {0} · 品牌力 +{1:0.#}", Money.FromCents(report.Marketing), report.BrandGain), 17);
                        Line(paper, GameText.Format("研发 {0} · 研发力 +{1:0.#}", Money.FromCents(report.Research), report.ResearchGain), 17);
                        Line(paper, GameText.Format("储备 {0} · 分红预算 {1}", Money.FromCents(report.Reserve), Money.FromCents(report.Dividend)), 17);
                        Line(paper, GameText.Format("公司报酬 {0} · 月结现金 {1}", Money.FromCents(report.Draw), Money.FromCents(report.Cash)), 17);
                    }
                }
                else Line(window.Content, GameText.Translate("上月暂无月报"), 16, Ui.Dim);
                if (S.CompanyRoleOf(g) == CompanyRole.Controller)
                    CompanyButton(window.Content, "调整预算分配", () =>
                    {
                        window.Close();
                        if (parent == CompanyWorkspaceWindow && parent != null && !parent.Closed) SelectCompanyPage(parent, 0);
                        else OpenCompanyGovernance(g.Ticker);
                    }, primary: true);
                if (S.CompanyRecordFor(g.Ticker) is CompanyRecord company && S.CompanyRoleOf(g) == CompanyRole.Controller)
                    CompanyButton(window.Content, "查看经营流水", () => OpenWindow("公司经营流水", 880, 680,
                        details => BuildCompanyStatistics(details.Content, company)));
            }, fitContent: true);
        }

        private void BuildCompanyEquityPage(Transform parent, Window window, CompanyGovernance g)
        {
            if (!S.CompanyHasPublicShares(g))
            {
                var privateCard = CompanyCard(parent, "独资经营");
                Line(privateCard, GameText.Translate("公司上市后可办理股份交易与融资。"), 17);
                CompanyButton(privateCard, "查看公司门店", () => OpenCompanyControlDetails(g, window));
                if (S.CompanyRecordFor(g.Ticker) is CompanyRecord company)
                    CompanyCenterLink(privateCard, primary: true, listingFor: company);
                return;
            }
            if (g.HandoverAt >= 0 || g.RetainedShopIds.Length > 0)
                CompanyButton(parent, GameText.Format("控制权交接 · {0}", g.HandoverAt >= 0 ? CityTime(g.HandoverAt) : GameText.Translate("查看留任安排")),
                    () => OpenCompanyControlDetails(g, window), primary: true);
            BuildShareDistribution(parent, g);
            var row = Ui.Row(parent, -1, 10);
            row.GetComponent<LayoutElement>().flexibleHeight = 1;
            var owners = CompanyCard(row, "股东名册", 1.25f);
            var roster = PhoneFlexibleScroll(owners, "EquityShareholders");
            foreach (var holder in g.Holders.Where(h => h.Shares > 0).OrderByDescending(h => h.Shares))
            {
                var entry = Ui.Row(roster, 46, 7);
                PortraitThumb(entry, S.ShareholderPortrait(holder.OwnerId), 39, null);
                var button = Ui.Size(Ui.Button(entry, GameText.Format("{0} · {1:P2}", LocalizedShareholder(holder.OwnerId),
                    holder.Shares / (double)g.TotalShares), () => OpenCompanyShareholder(g, holder), 17), 0, 41, 1);
                button.Tip(GameText.Format("{0:N0} 股", holder.Shares));
            }
            var equity = CompanyCard(row, "股权操作", 1);
            Line(equity, GameText.Format("总股本 {0:N0} 股", g.TotalShares), 16);
            CompanyButton(equity, "买入 / 卖出", () => OpenCompanyStock(g, window));
            CompanyButton(equity, "大宗交易", () => OpenCompanyLargeTrade(g, window), primary: true);
            if (S.CompanyRoleOf(g) == CompanyRole.Controller)
            {
                CompanyButton(equity, "特别分红", () => OpenDirectCompanyDecision(g, window, CompanyResolutionKind.Dividend),
                    S.GovernanceAvailableDistribution(g) < g.TotalShares ? "当前可分配资金不足" : null);
                CompanyButton(equity, "增发融资", () => OpenDirectCompanyDecision(g, window, CompanyResolutionKind.Issue));
            }
            if (S.CompanyTakeoverBlocker(g) == null) CompanyButton(equity, "发起接管", () => OpenCompanyTakeover(window, g), primary: true);
            if (S.CompanyRoleOf(g) == CompanyRole.Controller) CompanyButton(equity, "查看公司门店", () => OpenCompanyControlDetails(g, window));
        }

        private void OpenCompanyShareholder(CompanyGovernance g, CompanyShareholder holder)
        {
            OpenWindow(LocalizedShareholder(holder.OwnerId), 565, 320, w =>
            {
                Line(w.Content, GameText.Format("{0:N0} 股 · {1:P2}", holder.Shares, holder.Shares / (double)g.TotalShares), 21);
                Line(w.Content, GameText.Format("本年分红 {0}", Money.FromCents(holder.ThisYearDividends)), 18);
                if (holder.OwnerId != GameSession.PlayerShareholderId)
                    Line(w.Content, GameText.Translate(S.CompanyShareholderWantsPayout(g, holder.OwnerId) ? "倾向多分红" : "倾向留现金"), 17, Ui.Accent);
            }, fitContent: true);
        }

        private void OpenDirectCompanyDecision(CompanyGovernance g, Window parent, CompanyResolutionKind kind)
        {
            bool issue = kind == CompanyResolutionKind.Issue;
            string title = issue ? "增发融资" : "特别分红";
            string candidate = GameSession.PlayerShareholderId;
            string draft = issue ? Math.Max(1, g.TotalShares / 10).ToString() : (S.GovernanceAvailableDistribution(g) / 100).ToString();
            OpenWindow(title, 790, 520, window =>
            {
                if (issue)
                {
                    var options = Ui.Row(window.Content, 38, 6);
                    foreach (string investor in new[] { GameSession.PlayerShareholderId }.Concat(S.CompanyInvestors
                        .Where(x => x.Id.StartsWith("capital_", StringComparison.Ordinal)).Select(x => x.Id)))
                        Ui.Tab(options, LocalizedShareholder(investor), () => { candidate = investor; window.Rebuild(); }, candidate == investor, 171);
                }
                var box = Ui.TextInput(window.Content, draft, GameText.Translate(issue ? "增发股数" : "分红总额（元）"), s => draft = s);
                box.contentType = InputField.ContentType.IntegerNumber;
                Ui.Size(box, -1, 38);
                var preview = Ui.Size(Ui.Label(window.Content, "", 17), -1, 62);
                var blocker = Ui.Size(Ui.Label(window.Content, "", 16, color: Ui.Warn), -1, 32);
                long Value() => long.TryParse(draft, out long value) && value is > 0 and <= 1000000000 ? value * (issue ? 1 : 100) : 0;
                var execute = Ui.Size(Ui.Button(window.Content, GameText.Translate("确认") + GameText.Translate(title), () =>
                {
                    ConfirmAction(title, preview.text, "确认", () =>
                    {
                        if (!S.ExecuteCompanyDecision(g.Ticker, kind, Value(), candidate)) return;
                        window.Close();
                        parent.Rebuild();
                    }, danger: issue);
                }, 18, Ui.ButtonHot), -1, 42);
                void Refresh()
                {
                    long value = Value();
                    string cause = S.DirectCompanyDecisionBlocker(g.Ticker, kind, value, candidate);
                    long player = S.ShareholderShares(g, GameSession.PlayerShareholderId);
                    preview.text = issue ? GameText.Format("公司收到 {0}，股本增至 {1:N0} 股。你的持股将变为 {2:P2}。",
                        S.CityInvestmentPrice(g.Ticker) * value, g.TotalShares + value,
                        (player + (candidate == GameSession.PlayerShareholderId ? value : 0)) / (double)(g.TotalShares + value))
                        : GameText.Format("每股分红 {0}，你将收到 {1}。公司预留 7 天周转金。",
                            Money.FromCents(value / g.TotalShares), Money.FromCents(value / g.TotalShares * player));
                    blocker.text = cause == null ? "" : GameText.Translate(cause);
                    execute.interactable = cause == null;
                }
                box.onValueChanged.AddListener(_ => Refresh());
                Refresh();
            }, fitContent: true);
        }
    }
}
