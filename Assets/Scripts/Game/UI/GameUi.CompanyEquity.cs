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
            Reading(metrics,UiIcon.Stocks,"持有股数",GameText.Format("{0:N0} 股",held),Ui.Accent);
            Reading(metrics,UiIcon.Ledger,"持股市值",(market*held).ToString(),Ui.Accent);
            Reading(metrics,UiIcon.Cash,"累计分红",Money.FromCents(g.PlayerDividendTotal).ToString(),Ui.Good);
            Reading(metrics,UiIcon.Prestige,"公司近况",GameText.Translate(g.Trust>=60 ? "良好" : g.Trust>=45 ? "承压" : "低迷"),
                g.Trust>=60?Ui.Good:Ui.Warn);

            var ladder = CompanyCard(parent, "持股阶梯");
            float progress = ratio <= .01 ? Mathf.Lerp(0, .1667f, (float)(ratio / .01))
                : ratio <= .05 ? Mathf.Lerp(.1667f, .5f, (float)((ratio - .01) / .04))
                : Mathf.Lerp(.5f, .8333f, (float)((ratio - .05) / .45));
            var bubbleTrack = Ui.Size(Ui.Rect(ladder, "StakeBubbleTrack"), -1, 28);
            var bubble = Ui.Label(bubbleTrack, StockRatioText(ratio), 17, TextAnchor.MiddleCenter, Ui.Accent);
            float bubbleX = Mathf.Clamp(progress, .053f, .947f);
            bubble.rectTransform.anchorMin = new Vector2(bubbleX, 0);
            bubble.rectTransform.anchorMax = new Vector2(bubbleX, 1);
            bubble.rectTransform.sizeDelta = new Vector2(100, 0);
            reveal?.Pop(bubble.transform, .09f);
            var track = Ui.Size(Ui.Panel(ladder, "HoldingLadderTrack", Ui.PanelBg), -1, 9).rectTransform;
            var filled = Ui.Panel(track, "HoldingLadderFill", Ui.Accent);
            filled.rectTransform.Anchor(0, 0, progress, 1);
            reveal?.FillBar(filled, .05f, 0, progress, .6f);
            int[] targets = { 1, 5, 50 };
            for (int i = 0; i < targets.Length; i++)
            {
                float anchor = (2 * i + 1) / 6f;
                var node = Ui.Panel(track, "HoldingThreshold", S.CompanySharesToThreshold(g,targets[i]) == 0 ? Ui.Accent : Ui.Edge);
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
            string[] titles = { "参加大会", "董事席位", "控股" };
            string[] descriptions = { "听取报告、向股东发言", "申请席位，信任须达 60", "接管公司，决定预算与分红" };
            for (int i = 0; i < targets.Length; i++)
            {
                int threshold = targets[i];
                long needed = S.CompanySharesToThreshold(g, threshold);
                var stage = CompanyCard(steps, null, 1);
                var head = Ui.Row(stage,29,7);
                Ui.Size(Ui.Artwork(head, i == 0 ? UiIcon.Calendar : i == 1 ? UiIcon.Employees : UiIcon.Brand),29,29);
                Ui.Size(Ui.Label(head, GameText.Format(threshold == 50 ? "超过 {0}% · {1}" : "{0}% · {1}",threshold,
                    GameText.Translate(titles[i])),18,color:Ui.Accent),0,29,1);
                Line(stage, GameText.Translate(descriptions[i]), 15, Ui.Dim);
                var status = Line(stage, needed == 0 ? GameText.Translate("持股已达标")
                    : GameText.Format("还差 {0:N0} 股 · 约 {1}", needed, market * needed),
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
            OpenWindow("公司月报", 1020, 780, window =>
            {
                var current = S.CompanyCurrentMonth(g);
                var report = g.MonthlyReport;
                Line(window.Content, LocalizedGovernanceName(g.Ticker), 23, Ui.Accent);
                var now = Ui.Row(window.Content,77,9);
                Reading(now,UiIcon.Cash,"本月营收",Money.FromCents(current.Revenue).ToString(),Ui.Accent);
                Reading(now,UiIcon.Report,"本月利润",Money.FromCents(current.Profit).ToString(),current.Profit<0?Ui.Warn:Ui.Good);
                Reading(now,UiIcon.Pricing,"本月利润率",current.Revenue>0 ? (current.Profit/(double)current.Revenue).ToString("P1") : "—",
                    current.Profit<0?Ui.Warn:Ui.Accent);
                if (report != null)
                {
                    var paper = CompanyCard(window.Content,GameText.Format("{0}月结算", report.Month%12+1));
                    double peak = Math.Max(1d,Math.Max((double)report.Revenue,Math.Abs((double)report.Profit)));
                    ReadBar(paper, "营收", Money.FromCents(report.Revenue).ToString(),report.Revenue/peak,Ui.Accent);
                    ReadBar(paper, report.Profit<0 ? "亏损" : "利润", Money.FromCents(report.Profit).ToString(),
                        Math.Abs((double)report.Profit)/peak,report.Profit<0 ? Ui.Warn : Ui.Good);
                    if (S.CompanyRoleOf(g) is CompanyRole.Controller or CompanyRole.Director)
                    {
                        var money = Ui.Row(paper,77,8);
                        Reading(money,UiIcon.Ledger,"月结现金",Money.FromCents(report.Cash).ToString(),Ui.Accent);
                        Reading(money,UiIcon.Profile,"公司报酬",Money.FromCents(report.Draw).ToString(),Ui.Accent);
                        var use = Ui.Row(paper,180,20);
                        var chart = Ui.Size(Ui.Rect(use,"Settlement"),180,180);
                        var sectors = AccountRing(chart, "实际分配", BudgetColors,Ui.PanelBg2);
                        var values = new[] { report.Marketing, report.Research, report.Reserve, report.Dividend };
                        SetRing(sectors,values);
                        var breakdown = Ui.Size(Ui.Rect(use,"Uses"),0,180,1);
                        Ui.VList(breakdown,4,0);
                        var labels = new[]{ "营销","研发","储备", S.CompanyHasPublicShares(g) ? "分红预算" : "留给自己" };
                        long sum = values.Sum();
                        for (int i=0;i<values.Length;i++)
                        {
                            var line = Ui.Row(breakdown,42,10);
                            KeyDot(line,BudgetColors[i]);
                            Ui.Size(Ui.Label(line, GameText.Translate(labels[i]),18),110,42);
                            string gain = i==0 ? GameText.Format("品牌力 +{0:0.#}",report.BrandGain)
                                : i==1 ? GameText.Format("研发力 +{0:0.#}",report.ResearchGain) : "";
                            Ui.Size(Ui.Label(line,gain,16,color:Ui.Dim),0,42,1);
                            Ui.Size(Ui.Label(line,sum==0 ? "—" : (values[i]/(double)sum).ToString("P1"),17,TextAnchor.MiddleRight),98,42);
                            Ui.Size(Ui.Label(line,Money.FromCents(values[i]).ToString(),18,TextAnchor.MiddleRight),197,42);
                        }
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
            var row = Ui.Row(parent, -1, 10);
            row.GetComponent<LayoutElement>().flexibleHeight = 1;
            var owners = CompanyCard(row, "股东名册", 1.25f);
            var roster = PhoneFlexibleScroll(owners, "EquityShareholders");
            var sorted = g.Holders.Where(h=>h.Shares>0).OrderByDescending(h=>h.Shares).ToArray();
            var colors = sorted.Select((h,i)=>ShareColors[i%ShareColors.Length]).ToArray();
            int index = 0;
            foreach (var holder in sorted)
            {
                var entry = Ui.Row(roster,58,9);
                KeyDot(entry,colors[index++]);
                string person = S.ShareholderPortrait(holder.OwnerId);
                if (!string.IsNullOrEmpty(person)) PortraitThumb(entry,person,44,null);
                else Ui.Size(Ui.Artwork(entry,holder.OwnerId==GameSession.PlayerShareholderId?UiIcon.Profile:UiIcon.Employees),44,44);
                var button = Ui.Size(Ui.Button(entry, LocalizedShareholder(holder.OwnerId),
                    () => OpenCompanyShareholder(g,holder),17),0,52,1);
                var caption = button.GetComponentInChildren<Text>();
                caption.alignment = TextAnchor.MiddleLeft;
                caption.rectTransform.Anchor(0,0,1,1,10,0,110,0);
                FitText(caption,14,17);
                var percent = Ui.Label(button.transform, StockRatioText(S.ShareholderRatio(g,holder.OwnerId)),17,TextAnchor.MiddleRight,Ui.Accent);
                percent.rectTransform.Anchor(1,0,1,1,-110,0,10,0);
                percent.raycastTarget = false;
                Ui.Size(Ui.Label(entry, GameText.Format("{0:N0} 股",holder.Shares),16,TextAnchor.MiddleRight),124,58);
            }
            var equity = CompanyCard(row, "股权操作", 1);
            var breakdown = Ui.Size(Ui.Rect(equity,"Distribution"),-1,169);
            var chart = Ui.Rect(breakdown,"Ownership").Anchor(0,0,0,1,0,0,-169,0);
            var slices = AccountRing(chart, "我持有\n"+StockRatioText(S.ShareholderRatio(g,GameSession.PlayerShareholderId)), colors,Ui.PanelBg2);
            SetRing(slices, sorted.Select(h=>h.Shares).ToArray());
            Ui.Label(breakdown, GameText.Format("总股本\n<b>{0:N0} 股</b>", g.TotalShares),19,TextAnchor.MiddleLeft)
                .rectTransform.Anchor(0,0,1,1,190,0,4,0);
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
