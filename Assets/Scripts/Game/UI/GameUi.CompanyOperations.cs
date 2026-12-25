using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private static readonly Color[] BudgetColors = {
            new Color32(100, 132, 87, 255), new Color32(83, 129, 157, 255),
            new Color32(194, 139, 57, 255), new Color32(159, 89, 65, 255)
        };
        private bool _companyWatchingExpanded, _companyPageMotion, _companyRosterOpen;
        private UiReveal _companyReveal;
        private RectTransform _companyWindowContent;

        private void FinishCompanyMotion()
        {
            _companyReveal?.FinishAll();
            _companyReveal = null;
        }

        private void PlayCompanyMotion(UiReveal motion)
        {
            FinishCompanyMotion();
            _companyReveal = motion;
            PlayUiReveal(motion);
        }

        private void BuildCompanyOperationsWorkspace(Window window, Transform parent, bool firstOpen)
        {
            FinishCompanyMotion();
            var layout = Ui.Rect(parent, "CompanyWorkspace");
            Ui.Size(layout).GetComponent<LayoutElement>().flexibleHeight = 1;
            _companyWindowContent = layout;
            var companies = S.GovernanceCompanies.Where(g =>
                (S.CompanyRecordFor(g.Ticker) != null && !S.StockRetired(g.Ticker) && S.CompanyRoleOf(g) == CompanyRole.Controller)
                || S.CompanyGovernanceUnlocked && S.CompanyHasPublicShares(g)).ToArray();
            var owned = companies.Where(g => S.CompanyRoleOf(g) == CompanyRole.Controller)
                .OrderByDescending(g => S.CompanyOperationsTodos(g).Length).ThenBy(g => LocalizedGovernanceName(g.Ticker)).ToArray();
            var held = companies.Except(owned).Where(g => S.CompanyRoleOf(g) != CompanyRole.None)
                .OrderByDescending(g => S.CompanyOperationsTodos(g).Length).ThenByDescending(g => S.ShareholderRatio(g, GameSession.PlayerShareholderId)).ToArray();
            var watched = companies.Except(owned).Except(held).OrderByDescending(g => S.StockWatched(g.Ticker))
                .ThenBy(g => LocalizedGovernanceName(g.Ticker)).ToArray();
            var current = companies.FirstOrDefault(g => g.Ticker == _governanceTicker)
                ?? owned.FirstOrDefault() ?? held.FirstOrDefault() ?? watched.FirstOrDefault();
            _governanceTicker = current?.Ticker;
            if (firstOpen && watched.Contains(current)) _companyWatchingExpanded = true;

            var listCard = CompanyCard(layout, null);
            listCard.Anchor(0, 0, 0, 1, 0, 0, -238, 0);
            var list = PhoneFlexibleScroll(listCard, "CompanyIdentityGroups");
            var right = Ui.Rect(layout, "CompanyRight");
            right.Anchor(0, 0, 1, 1, 250, 0, 0, 0);
            Ui.VList(right, 10, 0);
            void Select(CompanyGovernance entry)
            {
                if (entry == current) return;
                CloseDepartmentPopover();
                _governanceTicker = entry.Ticker;
                _governanceInvestor = null;
                _companyPerson = _companyUnit = null;
                SelectCompanyPage(window, 0);
            }
            void Entries(CompanyGovernance[] group, CompanyRole role)
            {
                foreach (var entry in group)
                {
                    var todos = S.CompanyOperationsTodos(entry);
                    var button = Ui.Size(Ui.Button(list, "", () => Select(entry), 16, Ui.SelectedButton(entry == current)), -1, 46);
                    var strip = Ui.Row(button.transform, 40, 5).Fill(6);
                    var title = Ui.Size(Ui.Label(strip, LocalizedGovernanceName(entry.Ticker), 17), 0, 36, 1);
                    title.resizeTextForBestFit = true;
                    title.resizeTextMinSize = 13;
                    title.resizeTextMaxSize = 17;
                    string suffix = role == CompanyRole.Controller ? "●" : role == CompanyRole.None
                        ? S.CityInvestmentPrice(entry.Ticker).ToString() : StockRatioText(S.ShareholderRatio(entry, GameSession.PlayerShareholderId));
                    Ui.Size(Ui.Label(strip, suffix, 14, TextAnchor.MiddleRight, entry.Trust >= 60 ? Ui.Good : Ui.Warn), 56, 36);
                    if (todos.Length == 0) continue;
                    var badge = Ui.Size(Ui.Label(strip, todos.Length.ToString(), 15, TextAnchor.MiddleCenter, Ui.Warn), 19, 34);
                    badge.fontStyle = FontStyle.Bold;
                    button.Tip(string.Join(" / ", todos.Select(t => GameText.Translate(t.Label))));
                }
            }
            Line(list, GameText.Translate("我经营的"), 17, Ui.Accent);
            Entries(owned, CompanyRole.Controller);
            if (owned.Length == 0) Line(list, GameText.Translate("暂无"), 14, Ui.Dim);
            Line(list, GameText.Translate("我持股的"), 17, Ui.Accent);
            Entries(held, CompanyRole.Shareholder);
            if (held.Length == 0) Line(list, GameText.Translate("暂无"), 14, Ui.Dim);
            CompanyButton(list, _companyWatchingExpanded ? "关注中 ▾" : "关注中 ▸", () =>
            {
                _companyWatchingExpanded = !_companyWatchingExpanded;
                window.Rebuild();
            });
            if (_companyWatchingExpanded) Entries(watched, CompanyRole.None);
            if (current == null)
            {
                var empty = CompanyCard(right, "公司登记");
                var guide = Ui.Row(empty,94,16);
                Ui.Size(Ui.Artwork(guide,UiIcon.Brand),70,70);
                var intro = Ui.Size(Ui.Rect(guide,"Register"),0,94,1);
                Ui.VList(intro,3,0);
                Line(intro, GameText.Translate("从已有门店成立公司"),21,Ui.Accent);
                Line(intro, GameText.Translate("到青湾企业服务中心登记，选择同业自营门店。"),17,Ui.Dim);
                CompanyCenterLink(empty, primary: true);
                if (S.CompanyGovernanceGate != null)
                {
                    var gate = CompanyCard(right, "上市公司");
                    var holdings = S.GovernanceCompanies.Where(x => S.CompanyHasPublicShares(x)
                        && S.ShareholderShares(x, GameSession.PlayerShareholderId)>0).ToArray();
                    var stats = Ui.Row(gate,77,9);
                    Reading(stats, UiIcon.Stocks, "持股公司", holdings.Length.ToString(), Ui.Accent);
                    Reading(stats, UiIcon.Relations, "公司详情", S.CompanyGovernanceGate, Ui.Dim);
                    Transform positions = holdings.Length > 8 ? Ui.Scroll(gate,350) : gate;
                    foreach (var stake in holdings)
                    {
                        var item = Ui.Row(positions,39,10);
                        Ui.Size(Ui.Label(item,LocalizedGovernanceName(stake.Ticker),18),190,39);
                        string next = S.NextHoldingStep(stake.Ticker) ?? GameText.Format("{0:N0} 股",S.ShareholderShares(stake,GameSession.PlayerShareholderId));
                        var info = Ui.Size(Ui.Label(item,next,17,color:Ui.Dim),0,39,1);
                        FitText(info,14,17);
                    }
                }
                return;
            }

            var identity = S.CompanyRoleOf(current);
            var reveal = firstOpen || _companyPageMotion ? NewUiReveal() : null;
            _companyPageMotion = false;
            if (firstOpen) reveal?.Fade(layout, 0, .20f, .34f);
            var header = Ui.Row(right, 38, 10);
            Line(header, LocalizedGovernanceName(current.Ticker), 27, Ui.Accent);
            string identityLabel = identity == CompanyRole.Controller ? S.CompanyHasPublicShares(current)
                ? GameText.Format("控股 {0:P0}", S.ShareholderRatio(current, GameSession.PlayerShareholderId))
                : GameText.Translate("独资经营")
                : GameText.Translate(identity == CompanyRole.Director ? "董事" : identity == CompanyRole.Shareholder ? "股东" : "未持股");
            DialoguePill(header, identityLabel, 16, Ui.SelectionSurface, Ui.Accent);
            if (identity is CompanyRole.Controller or CompanyRole.Director)
            {
                if (identity == CompanyRole.Director && _governancePage == 1) _governancePage = 0;
                if (_governancePage != 1) BuildCompanyKpis(right, window, current, firstOpen ? reveal : null);
                var tabs = Ui.Row(right, 39, 6);
                foreach (int tab in identity == CompanyRole.Controller ? new[] { 0, 1, 2, 3 } : new[] { 0, 2, 3 })
                {
                    string label = tab == 0 && identity == CompanyRole.Director ? "概览" : new[] { "经营", "人事", "大会", "股权" }[tab];
                    var tabButton = Ui.Tab(tabs, GameText.Translate(label), () => SelectCompanyPage(window, tab), _governancePage == tab, 130);
                    tabButton.name = "GovernanceTab_" + tab;
                    WithArt(tabButton, tab switch { 0 => UiIcon.Ledger, 1 => UiIcon.Employees, 2 => UiIcon.Calendar, _ => UiIcon.Stocks }, 26);
                }
            }
            var shell = Ui.Size(Ui.Rect(right, "CompanyPageShell"), -1, -1, 1);
            shell.GetComponent<LayoutElement>().flexibleHeight = 1;
            var page = Ui.Rect(shell, "CompanyPage").Fill();
            Ui.VList(page, 8, 0);
            reveal?.Fade(page, 0, firstOpen ? .20f : .12f);
            if (firstOpen) reveal?.Slide(page, 0, new Vector2(0, -8));
            if (identity is CompanyRole.None or CompanyRole.Shareholder)
            {
                if (_governancePage == 2 && S.ShareholderRatio(current, GameSession.PlayerShareholderId) >= .01)
                {
                    CompanyButton(page, "返回持股页", () => SelectCompanyPage(window, 0));
                    BuildCompanyMeetingPage(page, window, current);
                }
                else BuildHolderLadder(page, window, current, reveal);
            }
            else if (_governancePage == 1) BuildCompanyBuilding(page, window, current, reveal);
            else if (_governancePage == 2) BuildCompanyMeetingPage(page, window, current);
            else if (_governancePage == 3) BuildCompanyEquityPage(page, window, current);
            else if (identity == CompanyRole.Director) BuildHolderLadder(page, window, current, reveal);
            else BuildControllerDashboard(page, window, current);
            PlayCompanyMotion(reveal);
            ArmCompanyMotionSkip(layout);
        }

        private void SelectCompanyPage(Window window, int page)
        {
            CloseDepartmentPopover();
            _governancePage = page;
            _companyPageMotion = true;
            _companyRosterOpen = false;
            window.Rebuild();
        }

        private void ArmCompanyMotionSkip(Transform root)
        {
            foreach (var button in root.GetComponentsInChildren<Button>())
            {
                var handler = button.GetComponent<CompanyMotionClick>() ?? button.gameObject.AddComponent<CompanyMotionClick>();
                handler.Skip = FinishCompanyMotion;
            }
        }

        private void BuildCompanyKpis(Transform parent, Window window, CompanyGovernance g, UiReveal reveal)
        {
            var row = Ui.Row(parent, 96, 7);
            var current = S.CompanyCurrentMonth(g);
            (string Label, long Value, Func<CompanyMonthReport, long> Select)[] stats = {
                ("本月营收", current.Revenue, x => x.Revenue), ("本月利润", current.Profit, x => x.Profit),
                ("公司现金", S.GovernanceCash(g).Cents, x => x.Cash), ("公司信任", g.Trust, x => x.Trust),
                ("估值", S.CompanyMarketValue(g), x => x.Valuation)
            };
            for (int i = 0; i < stats.Length; i++)
            {
                var kpi = stats[i];
                bool trust = i == 3;
                string Display(double value) => trust ? value.ToString("0") : Money.FromCents((long)value).ToString();
                var button = Ui.Size(Ui.Button(row, "", () => OpenCompanyMonthlyReport(g, window), 17, Ui.ButtonBg), 0, 96, 1);
                button.Tip(GameText.Translate(trust ? "公司信任影响股东倾向和股价预期" : "查看月报与流水"));
                var inside = Ui.Rect(button.transform, "CompanyKpi").Fill(8);
                Ui.VList(inside, 0, 0);
                var heading = Ui.Row(inside,25,6);
                Ui.Size(Ui.Artwork(heading,i switch
                {
                    0 => UiIcon.Cash, 1 => UiIcon.Report, 2 => UiIcon.Ledger, 3 => UiIcon.Prestige, _ => UiIcon.Stocks
                }),25,25);
                Ui.Size(Ui.Label(heading, GameText.Translate(kpi.Label), 16), 0,25,1);
                var number = Ui.Size(Ui.Label(inside, Display(kpi.Value), 19, color: kpi.Value < 0 ? Ui.Warn : i==1 ? Ui.Good : Ui.Accent), -1, 25);
                number.fontStyle = FontStyle.Bold;
                number.resizeTextForBestFit = true;
                number.resizeTextMinSize = 13;
                number.resizeTextMaxSize = 19;
                reveal?.CountNumber(number, 0, kpi.Value, Display, i * .04f);
                var points = g.MonthlyHistory.Select(x => new StockQuote { Minute = x.Month, PriceCents = kpi.Select(x) })
                    .Append(new StockQuote { Minute = S.Clock.Today.TotalDays / 30, PriceCents = kpi.Value }).ToArray();
                var chart = Ui.Size(Ui.Rect(inside, "CompanyHistory"), -1, 28);
                var graph = chart.gameObject.AddComponent<StockPriceGraphic>();
                graph.raycastTarget = false;
                graph.InitializeCompact(points);
            }
        }

        private void BuildControllerDashboard(Transform parent, Window window, CompanyGovernance g)
        {
            var split = Ui.Row(parent, -1, 12);
            split.GetComponent<LayoutElement>().flexibleHeight = 1;
            var main = Ui.Rect(split, "BudgetAndDraw");
            Ui.Size(main, 0, -1, 1.28f);
            Ui.VList(main, 10, 0);
            Button budgetTodo = null;
            BuildCompanyBudgetCard(main, g, () =>
            {
                if (budgetTodo != null) budgetTodo.gameObject.SetActive(false);
            });
            BuildCompanyDrawCard(main, g);
            var todos = CompanyCard(split, "待办", 1);
            var items = S.CompanyOperationsTodos(g);
            foreach (var todo in items)
            {
                string copy = todo.Label == "年度大会提醒" ? GameText.Format("年度大会 · {0}", S.NextCompanyAnnualMeeting(g)) : todo.Label;
                var action = CompanyButton(todos, copy, () => SelectCompanyPage(window, todo.Page));
                if (todo.Label == "预算分配待确认") budgetTodo = action;
            }
            if (items.Length == 0) Line(todos, GameText.Translate("暂无待处理事项"), 16, Ui.Dim);
            if (g.MonthlyReport != null)
            {
                var last = g.MonthlyReport;
                var settled = Ui.Row(todos,77,6);
                Reading(settled, UiIcon.Calendar, GameText.Format("{0}月利润",last.Month%12+1), Money.FromCents(last.Profit).ToString(), last.Profit<0?Ui.Warn:Ui.Good);
                Reading(settled, UiIcon.Cash, "公司报酬", Money.FromCents(last.Draw).ToString(), Ui.Accent);
                WithArt(CompanyButton(todos, "查看上月月报", () => OpenCompanyMonthlyReport(g, window)),UiIcon.Report,25);
            }
            CompanyButton(todos, "投入周转金", () => OpenCompanyNumber("投入周转金", "金额（元）", "从个人现金转入公司。",
                10000, value => S.FundCompanyOperations(g, value), window), S.CompanyOperationBlocker(g));
            if (S.CompanyRecordFor(g.Ticker) is CompanyRecord record)
            {
                if (record.ListedDay < 0) CompanyCenterLink(todos, listingFor: record);
                if (CompanyOffices().FirstOrDefault() is { } office)
                    BuildOfficeGoButton(todos, office, record.BrandId);
            }
        }

        private void BuildCompanyBudgetCard(Transform parent, CompanyGovernance g, Action confirmed)
        {
            var card = CompanyCard(parent, "预算分配");
            int[] draft = g.Budget;
            int[] dragStart = null;
            var sliders = new Slider[4];
            var labels = new Text[4];
            var body = Ui.Row(card,164,14);
            var wheel = Ui.Size(Ui.Rect(body,"BudgetChart"),164,164);
            var segments = AccountRing(wheel,"预算\n100%",BudgetColors,Ui.PanelBg2);
            var controls = Ui.Size(Ui.Rect(body,"AllocationSliders"),0,164,1);
            Ui.VList(controls,8,0);
            Text liveNote = null;
            Button confirm = null;
            var names = new[] { "营销", "研发", "储备", S.CompanyHasPublicShares(g) ? "分红" : "留给自己" };
            var hints = new[] { "增加品牌力", "增加研发力", "留作公司周转金", S.CompanyHasPublicShares(g) ? "季度末派给股东" : "月结后转入个人现金" };
            for (int i = 0; i < sliders.Length; i++)
            {
                int index = i;
                var row = Ui.Row(controls, 34, 7);
                KeyDot(row,BudgetColors[i]);
                Ui.Size(Ui.Label(row, GameText.Translate(names[i]), 17), 76, 32).Tip(GameText.Translate(hints[i]));
                var slider = Ui.Size(Ui.Slider<CompanyBudgetSlider>(row, 0, 100, draft[i], v =>
                {
                    FinishCompanyMotion();
                    draft = GameSession.RedistributeCompanyBudget(dragStart ?? draft, index, Mathf.RoundToInt(v));
                    if (!ConfirmBudget()) return;
                    UpdateBudget(index);
                }, wholeNumbers: true), 0, 31, 1);
                sliders[i] = slider;
                slider.interactable = S.CompanyOperationBlocker(g) == null;
                slider.BeginChange = () => dragStart = draft;
                slider.EndChange = () =>
                {
                    dragStart = null;
                    FinishCompanyMotion();
                    var release = NewUiReveal();
                    if (release == null) return;
                    release.Emphasize(segments[0].transform.parent, 0);
                    PlayCompanyMotion(release);
                };
                labels[i] = Ui.Size(Ui.Label(row, draft[i] + "%", 17, TextAnchor.MiddleRight), 49, 31);
            }
            var summary = Ui.Row(card, 29, 8);
            Ui.Size(Ui.Artwork(summary,UiIcon.Save),26,26);
            liveNote = Ui.Size(Ui.Label(summary, GameText.Translate(g.BudgetConfirmed ? "下个月结算起生效" : "调整后自动保存"), 15,
                TextAnchor.MiddleRight, Ui.Dim), 0, 29, 1);
            if (!g.BudgetConfirmed)
                confirm = Ui.Size(Ui.Button(summary, GameText.Translate("确认分配"), () => ConfirmBudget(), 15,
                    Ui.ButtonSecondary, S.CompanyOperationBlocker(g) == null), 100, 29);
            Line(card, GameText.Format("品牌力 {0:0.#} · 研发力 {1:0.#}", g.BrandPower, g.ResearchPower), 15, Ui.Dim);
            UpdateBudget(-1);

            bool ConfirmBudget()
            {
                if (!S.SetCompanyBudget(g.Ticker, draft[0], draft[1], draft[2], draft[3])) return false;
                liveNote.text = GameText.Translate("下个月结算起生效");
                if (confirm != null) confirm.gameObject.SetActive(false);
                confirmed();
                return true;
            }

            void UpdateBudget(int active)
            {
                SetRing(segments, draft[0], draft[1], draft[2], draft[3]);
                var motion = active >= 0 ? NewUiReveal() : null;
                for (int i = 0; i < 4; i++)
                {
                    var slider = sliders[i];
                    float from = slider.value;
                    int value = draft[i];
                    if (motion != null && i != active)
                        motion.Add(slider.transform, 0, .15f, p => slider.SetValueWithoutNotify(Mathf.Lerp(from, value, p)));
                    else slider.SetValueWithoutNotify(value);
                    labels[i].text = value + "%";
                    labels[i].color = Color.Lerp(BudgetColors[i],Ui.TextColor,.4f);
                    labels[i].fontStyle = FontStyle.Bold;
                }
                if (motion != null) PlayCompanyMotion(motion);
            }
        }

        private void BuildCompanyDrawCard(Transform parent, CompanyGovernance g)
        {
            var card = CompanyCard(parent, "月度抽成");
            var rates = Ui.Row(card, 36, 6);
            var values = GameSession.CompanyDrawRates;
            var choices = new Button[values.Length];
            var markerTrack = Ui.Size(Ui.Panel(card, "DrawTrack", Ui.PanelBg), -1, 6).rectTransform;
            var marker = Ui.Panel(markerTrack, "DrawMarker", Ui.Accent);
            var amount = Ui.Size(Ui.Label(card, "", 18), -1, 28);
            var limit = Ui.Size(Ui.Label(card, "", 15, color: Ui.Dim), -1, 26);
            Line(card, GameText.Format("按营收计提，上限为可分配利润的 {0}% · 保留 7 天周转金",
                GameSession.CompanyDrawProfitLimitPercent), 15, Ui.Dim);
            long revenue = g.MonthlyReport?.Revenue ?? 0;
            long profitBeforeDraw = g.MonthlyReport is CompanyMonthReport report ? report.Profit + report.Draw : 0;
            long estimate = S.PreviewCompanyDraw(g, revenue, profitBeforeDraw, g.DrawPercent);
            for (int i = 0; i < values.Length; i++)
            {
                int index = i;
                choices[i] = Ui.Size(Ui.Button(rates, values[i] + "%", () =>
                {
                    if (S.SetCompanyDraw(g.Ticker, values[index])) UpdateDraw(true);
                }, 17, Ui.ButtonBg, S.CompanyOperationBlocker(g) == null), 0, 36, 1);
            }
            UpdateDraw(false);

            void UpdateDraw(bool animate)
            {
                int selected = Array.IndexOf(values, g.DrawPercent);
                for (int i = 0; i < choices.Length; i++)
                {
                    choices[i].GetComponent<Image>().color = i == selected ? Ui.SelectionSurface : Ui.ButtonBg;
                    Ui.UseCaptionInk(choices[i], i == selected ? Ui.Accent : Ui.TextColor);
                }
                float start = marker.rectTransform.anchorMin.x, position = (selected + .5f) / values.Length;
                void Move(float p)
                {
                    float x = Mathf.Lerp(start, position, p);
                    marker.rectTransform.anchorMin = new Vector2(x, 0);
                    marker.rectTransform.anchorMax = new Vector2(x, 1);
                    marker.rectTransform.sizeDelta = new Vector2(16, 0);
                    marker.rectTransform.anchoredPosition = Vector2.zero;
                }
                string Display(double cents) => GameText.Format("按上月营收预计到手 {0}", Money.FromCents((long)cents));
                long after = S.PreviewCompanyDraw(g, revenue, profitBeforeDraw, g.DrawPercent);
                var motion = animate ? NewUiReveal() : null;
                int penalty = GameSession.CompanyDrawTrustPenalty(g.DrawPercent);
                if (motion != null)
                {
                    motion.Add(marker.transform, 0, .15f, Move);
                    motion.CountNumber(amount, estimate, after, Display, 0, .30f);
                    motion.Lerp(marker, penalty >= 8 ? Ui.Warn : penalty >= 3 ? new Color32(221, 170, 62, 255) : Ui.Accent);
                    PlayCompanyMotion(motion);
                }
                else { Move(1); amount.text = Display(after); }
                limit.text = penalty > 0 ? GameText.Format("公司信任目标 −{0} · 每月 1 日到账", penalty)
                    : GameText.Translate("每月 1 日到账");
                limit.color = penalty >= 3 ? Ui.Warn : Ui.Dim;
                estimate = after;
            }
        }
    }

    internal sealed class CompanyBudgetSlider : Slider
    {
        internal Action BeginChange, EndChange;

        public override void OnPointerDown(PointerEventData eventData)
        {
            if (IsInteractable() && eventData.button == PointerEventData.InputButton.Left) BeginChange?.Invoke();
            base.OnPointerDown(eventData);
        }

        public override void OnPointerUp(PointerEventData eventData)
        {
            base.OnPointerUp(eventData);
            if (IsInteractable() && eventData.button == PointerEventData.InputButton.Left) EndChange?.Invoke();
        }
    }

    internal sealed class CompanyMotionClick : MonoBehaviour, IPointerDownHandler
    {
        internal Action Skip;
        public void OnPointerDown(PointerEventData eventData) => Skip?.Invoke();
    }
}
