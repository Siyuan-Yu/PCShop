using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private enum StockPage { Charts, Exchange, News }
        private string[] StockIds => S.CityEquities.Select(d => d.Id).Append("hardware").ToArray();
        private static readonly Color[] StockChartColors =
        {
            new Color32(151,96,31,255), new Color32(42,111,101,255), new Color32(114,78,147,255),
            new Color32(165,65,64,255), new Color32(56,97,151,255), new Color32(105,107,42,255),
            new Color32(161,82,46,255), new Color32(48,116,69,255), new Color32(147,71,117,255),
            new Color32(35,113,132,255), new Color32(81,91,165,255), new Color32(82,92,94,255)
        };
        private const int StockSummaryHeight = 64;
        private const int StockRowHeight = 42, StockColumnGap = 4;
        private const int StockTrendWidth = 66, StockPriceWidth = 94, StockChangeWidth = 92;
        private const int StockHoldingWidth = 76, StockRatioWidth = 79, StockCostWidth = 86, StockDraftWidth = 196;
        private static readonly int[] StockLotSteps = { 1, 5, 25, 100, 200, 500 };
        private readonly Dictionary<string, long> _stockSpotDraft = new Dictionary<string, long>();
        private readonly Dictionary<string, long> _stockShortDraft = new Dictionary<string, long>();
        private readonly HashSet<string> _stockHiddenChartSeries = new HashSet<string>();
        private GameSession _stockSession;
        private Window _stockWindow;
        private bool _stockAtBank;
        private StockPage _stockPage = StockPage.Exchange;
        private string _stockExpanded, _stockTradeFeedback;
        private bool _stockShortMode, _stockCandles, _stockWatchOnly, _stockTradeFailed;
        private bool _stockCompanyDetails, _stockCompareCharts;
        private string _stockNewsFilter;
        private StockNews _stockSelectedNews;
        private bool _stockTradeRevealPending;
        private int _stockSort, _stockChartDays = 7, _stockLotStep;
        private Dictionary<string, long> StockDraft(bool shortMode) => shortMode ? _stockShortDraft : _stockSpotDraft;
        private int StockStep => StockLotSteps[_stockLotStep];

        private void ResetStockOrderDrafts()
        {
            _stockSpotDraft.Clear();
            _stockShortDraft.Clear();
            _stockTradeFeedback = null;
            _stockTradeFailed = false;
            _stockTradeRevealPending = false;
            _stockShortMode = false;
        }

        // 证券页可以放进别的容器（居家工作台「投资」页）：构建期间 _stockHost 指向容器，_stockEmbedded 为真。
        private Transform _stockHost;
        private bool _stockEmbedded;
        private Transform StockRoot(Window w) => _stockHost != null ? _stockHost : w.Content;

        private void EnsureStockSessionState()
        {
            if (_stockSession == S) return;
            _stockSession = S;
            _stockPage = StockPage.Exchange;
            _stockExpanded = null;
            _stockShortMode = _stockCandles = _stockWatchOnly = _stockCompanyDetails = _stockCompareCharts = false;
            _stockNewsFilter = null;
            _stockSelectedNews = null;
            _stockSort = _stockLotStep = 0;
            _stockChartDays = 7;
            _stockTradeFeedback = null;
            _stockSpotDraft.Clear();
            _stockShortDraft.Clear();
            _stockHiddenChartSeries.Clear();
        }

        /// <summary>把证券交易所放进 host（居家工作台）。不暂停时间，没有「返回手机」。</summary>
        private void BuildEmbeddedStock(Window w, Transform host)
        {
            string blocker = S.AppBlocker(PhoneApps.Securities);
            if (blocker != null)
            {
                Ui.Notice(host, blocker);
                return;
            }
            EnsureStockSessionState();
            _stockHost = host;
            _stockEmbedded = true;
            try { BuildStockWorkspace(w); }
            finally { _stockHost = null; _stockEmbedded = false; }
        }

        public void OpenCityInvestments()
        {
            string blocker = S.AppBlocker(PhoneApps.Securities);
            if (blocker != null) { Toast(blocker); return; }
            _stockAtBank = false;
            EnsureStockSessionState();
            // 仅在主动进入应用时清空，界面刷新及本次浏览期间切页保留当前操作。
            ResetStockOrderDrafts();
            ClosePhone();
            if (_stockWindow != null && !_stockWindow.Closed)
            {
                _stockWindow.TitleText.text = "证券";
                _stockWindow.Root.SetAsLastSibling();
                _stockWindow.Rebuild();
                return;
            }
            _stockTradeFeedback = null;
            _stockWindow = OpenPhoneAppWindow("证券", BuildStockWorkspace, scrollContent: false);
            _stockWindow.OnClosed = () =>
            {
                ResetStockOrderDrafts();
                _stockAtBank = false;
                if (_workbenchTab == 2) _homeWorkbench?.RequestRebuild();
            };
        }

        private void OpenBankSecurities()
        {
            string blocker = S.BankBlocker();
            if (blocker != null) { Toast(blocker); return; }
            EnsureStockSessionState();
            ResetStockOrderDrafts();
            S.VisitQuestTarget(QuestTarget.BankSecurities);
            if (S.CompleteQuestLesson("bank_securities"))
            {
                // The bank visit advances the main quest. A first stock purchase is optional.
                S.ConfirmQuestCompletion("bank_securities");
                _stockPage = StockPage.Exchange;
                _stockLotStep = 0;
                _bankWindow?.RequestRebuild();
            }
            _stockAtBank = true;
            if (_stockWindow != null && !_stockWindow.Closed)
            {
                _stockWindow.TitleText.text = "银行 · 证券交易";
                _stockWindow.Root.SetAsLastSibling();
                _stockWindow.Rebuild();
                return;
            }
            _stockWindow = OpenPhoneAppWindow("银行 · 证券交易", BuildStockWorkspace, scrollContent: false);
            _stockWindow.OnClosed = () =>
            {
                ResetStockOrderDrafts();
                _stockAtBank = false;
                if (_workbenchTab == 2) _homeWorkbench?.RequestRebuild();
            };
        }

        private string StockTitle(string id) => id == "hardware" ? "硬件景气指数" : S.StockDefinition(id)?.Name ?? id;
        private static Text StockText(Transform parent, string text, int font = 16, Color? color = null) => Para(parent, text, font, color);
        private static void StockSummaryCard(Transform parent, string title, Money value, Color ink, string amountName = null)
        {
            var card = Ui.Size(Ui.FlatPanel(parent, "StockSummaryCard", Ui.FlatWell, Ui.FlatCardEdge), 0, StockSummaryHeight, 1);
            card.raycastTarget = false;
            var layout = Ui.VList(card.rectTransform, 0, 10);
            layout.padding.top = layout.padding.bottom = 7;
            Ui.Size(Ui.Label(card.transform, title, 15, color: Ui.Dim), -1, 20);
            var amount = Ui.Size(Ui.Label(card.transform, value.ToString(), 28, color: ink), -1, 30);
            if (amountName != null) amount.name = amountName;
            amount.fontStyle = FontStyle.Bold;
            amount.resizeTextForBestFit = true;
            amount.resizeTextMinSize = 16;
            amount.resizeTextMaxSize = 28;
            amount.verticalOverflow = VerticalWrapMode.Truncate;
        }
        private static void StockFlex(Component component, float height)
        {
            var size = Ui.Size(component, 0, height, 1).GetComponent<LayoutElement>();
            size.minWidth = 0;
        }
        private static RectTransform StockScroll(Transform parent, string name)
        {
            var content = PhoneFlexibleScroll(parent, name);
            content.parent.parent.GetComponent<Image>().color = Color.clear;
            content.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 0, 0, 0);
            content.GetComponent<VerticalLayoutGroup>().spacing = 3;
            return content;
        }
        private Money StockUnrealized => S.CityEquityValue - S.CityEquityCost + S.FundValue
            - Money.FromCents(S.CityFundCostCents) + S.StockShortUnrealized;

        private string StockQuoteTime => S.StockQuotes("hardware").LastOrDefault() is StockQuote quote
            ? new GameTimestamp(quote.Minute).ToString() : "暂无报价";

        private static Color StockMoveInk(double change) => change > 0 ? Ui.Good : change < 0 ? Ui.Warn : Ui.Dim;
        private static string StockMoveText(double change) =>
            (change > 0 ? "↑ " : change < 0 ? "↓ " : "") + change.ToString("+0.00%;-0.00%;0.00%");

        private void BuildStockWorkspace(Window w)
        {
            var root = StockRoot(w);
            var refreshNavigation = BuildStockPageTabs(w, root);
            var summary = Ui.Row(root, StockSummaryHeight, 8);
            var floating = StockUnrealized;
            var realized = S.StockTotalRealized;
            var balance = S.Ledger.Balance;
            if (!_stockEmbedded) StockSummaryCard(summary, "可用现金", balance, balance.IsNegative ? Ui.Warn : Ui.Accent, "StockAvailableCash");
            StockSummaryCard(summary, "持仓市值", S.CityEquityValue + S.FundValue, Ui.TextColor);
            StockSummaryCard(summary, "总浮动盈亏", floating, floating.IsZero ? Ui.TextColor : StockMoveInk(floating.Cents));
            StockSummaryCard(summary, "已实现盈亏", realized, realized.IsZero ? Ui.TextColor : StockMoveInk(realized.Cents));
            var movers = Ui.FlatPanel(summary, "StockMarketMovers", Ui.FlatBand, Ui.FlatCardEdge);
            Ui.Size(movers, 0, StockSummaryHeight, 1.35f);
            Ui.VList(movers.rectTransform, 2, 9);
            var changes = S.CityEquities.Select(c => (c.Id, Change: S.StockDayChange(c.Id))).OrderBy(x => x.Change).ToArray();
            if (changes.Length > 0)
            {
                var low = changes[0];
                var high = changes[changes.Length - 1];
                string up = high.Change > 0 ? $"{StockTitle(high.Id)}  {StockMoveText(high.Change)}" : "—";
                string down = low.Change < 0 ? $"{StockTitle(low.Id)}  {StockMoveText(low.Change)}" : "—";
                Ui.Size(Ui.Label(movers.transform, "领涨  " + up, 15, color: Ui.Good), -1, 22);
                Ui.Size(Ui.Label(movers.transform, "领跌  " + down, 15, color: Ui.Warn), -1, 22);
            }
            switch (_stockPage)
            {
                case StockPage.Charts: BuildStockCharts(w); break;
                case StockPage.News: BuildStockNews(w, root); break;
                default: BuildStockExchange(w, refreshNavigation); break;
            }
        }

        private Action BuildStockPageTabs(Window w, Transform parent)
        {
            string[] names = { "走势图", "交易所", "新闻" };
            var navigation = Ui.Row(parent, 40, 8);
            Text exchange = null;
            foreach (StockPage page in new[] { StockPage.Charts, StockPage.Exchange, StockPage.News })
            {
                var button = Ui.Button(navigation, names[(int)page], () =>
                {
                    if (_stockPage == page) return;
                    _stockPage = page;
                    w.ResetScrollOnRebuild = true;
                    w.Rebuild();
                }, 17, page == _stockPage ? Ui.PendingSurface : Ui.ButtonBg);
                Ui.StyleTab(button);
                button.name = "StockPage_" + page;
                Ui.Size(button, 132, 36);
                if (page == StockPage.Exchange) exchange = button.GetComponentInChildren<Text>();
            }
            void Refresh()
            {
                int count = _stockSpotDraft.Count + _stockShortDraft.Count;
                exchange.text = count == 0 ? "交易所" : $"交易所 · {count}";
            }
            WbFlex(navigation);
            bool open = S.StockMarketOpen;
            var market = Ui.FlatPanel(navigation, "StockMarketStatus", open ? Ui.SuccessSurface : Ui.FlatBand, Ui.FlatCardEdge);
            Ui.Size(market, 108, 30);
            Ui.Label(market.transform, open ? "● 交易中" : "● 周末休市", 15, TextAnchor.MiddleCenter, open ? Ui.Good : Ui.Dim).rectTransform.Fill();
            Ui.Size(Ui.Label(navigation, $"下次报价 {S.StockNextQuote}", 15, TextAnchor.MiddleRight, Ui.Dim), 205, 32);
            Ui.Size(Ui.StyleTab(Ui.Button(navigation, "?", OpenStockHelp, 18)), 36, 36).Tip("交易规则");
            if (!_stockEmbedded)
            {
                bool atBank = _stockAtBank;
                Ui.Size(Ui.Button(navigation, atBank ? "返回银行" : "返回手机", () =>
                {
                    w.Close();
                    if (atBank) { if (S.AtBank) OpenBank(S.CurrentPlace); }
                    else OpenPhone();
                }, 16, Ui.ButtonSecondary), 114, 36);
            }
            Refresh();
            return Refresh;
        }

        private void OpenStockHelp()
        {
            OpenWindow("交易规则", 710, 370, w =>
            {
                Para(w.Content, $"股票最低买入 1 股。用行内加减设置数量，点「成交！」统一结算。个股单日涨跌上限 ±{GameSession.StockDailyLimitPercent}%，第 {GameSession.StockEarlyMarketDays + 1} 天起波动加大。", 17);
                Para(w.Content, $"做空冻结自有保证金和卖出所得，每日借股费 {GameSession.StockBorrowDailyRate:P2}。担保比例降至 {GameSession.StockMaintenanceRatio:P0} 时自动平仓。", 17);
                Ui.Size(Ui.Button(w.Content, "账户与费用明细", OpenStockFees, 17), -1, 36);
            }, fitContent: true);
        }

        private void BuildStockExchange(Window w, Action refreshNavigation)
        {
            bool shortMode = _stockShortMode;
            var draft = StockDraft(shortMode);
            var root = StockRoot(w);
            string candidate = !shortMode && S.FirstStockPurchaseGuidePending ? S.FirstStockPurchaseCandidate() : null;
            var oneShareCost = candidate == null ? Money.Zero : S.CityInvestmentTradeTotal(candidate, GameSession.StockLotSize, buy: true);
            string guideStock = candidate != null && S.Ledger.CanAfford(oneShareCost) ? candidate : null;
            long guideMaximum = guideStock == null ? 0 : S.StockMaximumBuyQuantity(guideStock);
            string firstPurchasePrompt = null;
            Text guideText = null;
            Button oneShare = null;
            if (guideStock != null)
            {
                firstPurchasePrompt = $"{Ui.Emphasize("首笔买入")}  {StockTitle(guideStock)} · 1 股 {oneShareCost}（含手续费）"
                    + $" · 最多可买 {guideMaximum:N0} 股，用 + 或 … 调整数量";
                var guide = Ui.Size(Ui.FlatPanel(root, "FirstStockPurchaseGuide", Ui.PendingSurface, Ui.SelectionEdge), -1, 48);
                guide.raycastTarget = false;
                var guideRow = Ui.Row(guide.transform, 48, 10).Fill(8);
                guideText = Ui.Label(guideRow, firstPurchasePrompt, 17);
                StockFlex(guideText, 38);
                oneShare = Ui.Size(Ui.Button(guideRow, "待买 1 股", () =>
                {
                    if (w.Closed || draft.Count != 0) return;
                    if (S.StockTradeBlocker(guideStock, GameSession.StockLotSize, "buy") == null)
                    {
                        _stockExpanded = guideStock;
                        _stockLotStep = 0;
                        SetStockDraft(guideStock, shortMode: false, units: GameSession.StockLotSize);
                    }
                    w.Rebuild();
                }, 17, Ui.ButtonHot), 124, 36);
                oneShare.name = "StockGuideDraftOne";
            }

            var refreshRows = new List<Action>();
            Text net = null, fees = null, status = null;
            Button clear = null, execute = null;
            StockBatchQuote shownQuote = default;
            void Refresh()
            {
                foreach (var refreshRow in refreshRows) refreshRow();
                refreshNavigation();
                var quote = shownQuote = S.PreviewStockBatch(draft, shortMode, calculateReserve: false);
                net.text = StockSignedMoney(quote.Net);
                net.color = quote.Net.IsNegative ? Ui.ChromeWarn : quote.Net.IsPositive ? Ui.ChromeGood : Ui.ChromeInk;
                fees.text = (draft.ContainsKey("hardware") ? "佣金 0.2% · 旧指数 0.5%" : "佣金 0.2%")
                    + (draft.Count > 0 ? " · " + quote.Fees : "");
                bool ready = quote.Blocker == null;
                string emptyStatus = candidate != null && guideStock == null
                    ? $"现金不足，最便宜的可交易股票 1 股需 {oneShareCost}（含手续费）"
                    : S.StockOpeningProgressBlocker(shortMode) ?? (S.StockMarketOpen ? "暂无待成交订单" : S.StockTradingStatus);
                status.text = _stockTradeFeedback ?? (draft.Count == 0 ? emptyStatus
                    : ready ? StockOrderSummary(draft, shortMode) + $"\n<size=15>预计成交后可用现金 {quote.CashAfter}</size>" : quote.Blocker);
                status.color = _stockTradeFeedback != null ? (_stockTradeFailed ? Ui.ChromeWarn : Ui.ChromeGood)
                    : !ready && draft.Count > 0 ? Ui.ChromeWarn : Ui.ChromeInk;
                clear.interactable = draft.Count > 0;
                execute.interactable = ready;
                if (guideText != null)
                {
                    bool hasBuy = draft.Any(pair => pair.Value > 0);
                    oneShare.gameObject.SetActive(draft.Count == 0);
                    guideText.text = draft.Count == 0 ? firstPurchasePrompt
                        : !hasBuy ? "点股票行的「+」设置待买股数。"
                        : ready ? "核对股数和费用，点「成交！」完成买入。"
                        : "按下方提示调整待成交订单。";
                    Ui.SetButtonFill(execute, Ui.ButtonHot, amberSelected: ready && hasBuy);
                }
            }

            var ids = StockIds.Where(id => (!_stockWatchOnly || S.StockWatched(id) || draft.ContainsKey(id))
                && (id != "hardware" || !shortMode && (S.FundUnits > 0 || draft.ContainsKey(id))));
            if (_stockSort == 1) ids = ids.OrderByDescending(id => S.CityInvestmentPrice(id).Cents);
            if (_stockSort == 2) ids = ids.OrderByDescending(S.StockDayChange);
            var visibleIds = ids.ToArray();
            if (!visibleIds.Contains(_stockExpanded)) _stockExpanded = visibleIds.FirstOrDefault();

            var workspace = Ui.Row(root, -1, 12);
            Ui.Size(workspace, -1, -1, 1).GetComponent<LayoutElement>().flexibleHeight = 1;
            var table = Ui.FlatPanel(workspace, "StockQuoteTable", Ui.ButtonBg, Ui.FlatCardEdge).rectTransform;
            Ui.VList(table, 0, 8);
            Ui.Size(table, 0, -1, 1.94f);
            BuildStockQuoteHeader(w, table, visibleIds.Length, shortMode, Refresh);
            var list = StockScroll(table, "StockQuoteScroll");
            list.GetComponent<VerticalLayoutGroup>().spacing = 0;
            Ui.Size(Ui.Label(table, $"报价 {StockQuoteTime}", 15, TextAnchor.MiddleRight, Ui.Dim), -1, 23);

            var detail = Ui.FlatPanel(workspace, "StockDetailPane", Ui.ButtonBg, Ui.FlatCardEdge).rectTransform;
            Ui.Size(detail, 0, -1, 1);
            Ui.VList(detail, 0, 8);
            void RenderDetail(bool animate)
            {
                Ui.Clear(detail);
                if (_stockExpanded == null)
                {
                    StockText(detail, "暂无自选股票。", 16, Ui.Dim);
                    return;
                }
                var card = BuildStockDetails(w, detail, _stockExpanded, shortMode, () => RenderDetail(false));
                if (animate)
                {
                    var reveal = NewUiReveal();
                    reveal?.Fade(card, 0, .14f, .55f);
                    PlayUiReveal(reveal);
                }
            }
            void SelectStock(string id)
            {
                if (_stockExpanded == id) return;
                _stockExpanded = id;
                foreach (var refreshRow in refreshRows) refreshRow();
                RenderDetail(true);
            }
            foreach (string id in visibleIds)
                refreshRows.Add(BuildStockRow(w, list, id, shortMode, id == guideStock ? guideMaximum : 0, Refresh, SelectStock));
            RenderDetail(false);
            var footer = Ui.Row(root, StockSummaryHeight, 12);
            var footerImage = footer.gameObject.AddComponent<Image>(); footerImage.color = Ui.Chrome;
            footer.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(16, 16, 4, 4);
            var netCard = Ui.Rect(footer, "StockNetCard"); Ui.Size(netCard, 228, -1); Ui.VList(netCard, 0, 0);
            Ui.Size(Ui.Label(netCard, "现金净变动", 15, color: Ui.ChromeDim), -1, 15);
            net = Ui.Size(Bold(Ui.Label(netCard, "", 28, color: Ui.ChromeInk)), -1, 26); net.name = "StockBatchNet";
            net.resizeTextForBestFit = true;
            net.resizeTextMinSize = 17;
            net.resizeTextMaxSize = 28;
            fees = Ui.Size(Ui.Label(netCard, "", 15, color: Ui.ChromeDim), -1, 15);
            status = Ui.Label(footer, "", 16, TextAnchor.MiddleLeft, Ui.ChromeInk);
            status.name = "StockTradeFeedback"; StockFlex(status, 54);
            clear = Ui.Size(Ui.Button(footer, "清空", () =>
            { draft.Clear(); _stockTradeFeedback = null; if (_stockWatchOnly) w.Rebuild(); else Refresh(); }, 16, Ui.ButtonSecondary), 92, 42);
            clear.name = "StockDraftClear";
            execute = Ui.Size(Ui.Button(footer, "成交！", () => ExecuteStockDraft(w, shortMode, shownQuote), 20, Ui.ButtonHot), 124, 46);
            execute.name = "StockBatchExecute";
            Refresh();
            if (_stockTradeRevealPending)
            {
                _stockTradeRevealPending = false;
                if (_stockTradeFeedback != null && !_stockTradeFailed)
                {
                    var reveal = NewUiReveal();
                    reveal?.Fade(status.transform, 0);
                    reveal?.Emphasize(status.transform, 0);
                    PlayUiReveal(reveal);
                }
            }
        }

        private void BuildStockQuoteHeader(Window w, Transform table, int count, bool shortMode, Action refresh)
        {
            var toolbar = Ui.Row(table, 38, 6);
            StockFlex(Bold(Ui.Label(toolbar, $"行情  <size=15>{count} 项</size>", 19)), 38);
            foreach (bool mode in new[] { false, true })
            {
                bool chosen = mode;
                var button = Ui.Button(toolbar, mode ? "做空" : "普通买卖", () =>
                {
                    if (_stockShortMode == chosen) return;
                    _stockShortMode = chosen;
                    _stockTradeFeedback = null;
                    w.Rebuild();
                }, 16, mode == shortMode ? Ui.PendingSurface : Ui.ButtonBg);
                Ui.Size(button, mode ? 72 : 116, 34).name = "StockMode_" + (mode ? "short" : "spot");
            }
            Ui.Size(Ui.Button(toolbar, _stockWatchOnly ? "只看自选 ✓" : "只看自选", () =>
            { _stockWatchOnly = !_stockWatchOnly; w.Rebuild(); }, 15), 110, 34);
            WbDivider(toolbar);

            var heading = Ui.Row(table, 34, StockColumnGap);
            heading.gameObject.AddComponent<Image>().color = Ui.FlatBand;
            heading.GetComponent<HorizontalLayoutGroup>().padding.right = 14; // 与报价列表的滚动条留白对齐。
            var quotes = Ui.Row(heading, 34, StockColumnGap);
            Ui.Size(quotes, 0, 34, 1);
            var company = Ui.Label(quotes, "        公司", 15, color: Ui.Dim);
            StockFlex(company, 34);
            StockCell(quotes, "近 7 日", StockTrendWidth, Ui.Dim);
            void Sort(int column)
            {
                _stockSort = _stockSort == column ? 0 : column;
                w.Rebuild();
            }
            Ui.Size(Ui.Button(quotes, _stockSort == 1 ? "股价 ▾" : "股价", () => Sort(1), 15, Color.clear), StockPriceWidth, 34);
            Ui.Size(Ui.Button(quotes, _stockSort == 2 ? "涨跌 ▾" : "涨跌", () => Sort(2), 15, Color.clear), StockChangeWidth, 34);
            StockCell(quotes, shortMode ? "做空股数" : "我的持股", StockHoldingWidth, Ui.Dim);
            StockCell(quotes, "持股比例", StockRatioWidth, Ui.Dim);
            StockCell(quotes, shortMode ? "开仓均价" : "成本价", StockCostWidth, Ui.Dim);
            var orders = Ui.Row(heading, 34, 4);
            Ui.Size(orders, StockDraftWidth, 34);
            StockFlex(Ui.Label(orders, "待成交", 15, color: Ui.Dim), 34);
            string StepLabel() => "×" + StockStep + " 股";
            Text stepLabel = null;
            var cycle = Ui.Size(Ui.Button(orders, StepLabel(), () =>
            {
                _stockLotStep = (_stockLotStep + 1) % StockLotSteps.Length;
                stepLabel.text = StepLabel();
                refresh();
            }, 16), 98, 32);
            cycle.name = "StockLotCycle";
            cycle.Tip(() => $"每次加减 {StockStep:N0} 股 · 点击切换");
            stepLabel = cycle.GetComponentInChildren<Text>();
            stepLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        private static Text StockCell(Transform row, string text, int width, Color? color = null) =>
            Ui.Size(Ui.Label(row, text, 16, TextAnchor.MiddleRight, color), width, -1);

        private static Image StockChangeBadge(Transform row, double change)
        {
            var slot = Ui.Size(Ui.Rect(row, "StockChangeSlot"), StockChangeWidth, -1);
            Color fill = change > 0 ? Ui.SuccessSurface : change < 0 ? Ui.WarningSurface : Ui.FlatBand;
            var badge = Ui.Panel(slot, "StockChange", fill);
            badge.rectTransform.Anchor(0, .5f, 1, .5f, 0, -13, 0, -13);
            Bold(Ui.Label(badge.transform, StockMoveText(change), 15, TextAnchor.MiddleCenter, StockMoveInk(change))).rectTransform.Fill();
            return badge;
        }

        private long StockHeld(string id, bool shortMode) =>
            shortMode ? S.StockState(id)?.ShortUnits ?? 0 : S.CityInvestmentUnits(id);

        private bool CanOpenStockPosition(string id, bool shortMode) => id != "hardware" && S.StockOpeningProgressBlocker(shortMode) == null
            && StockHeld(id, !shortMode) == 0;

        private void SetStockDraft(string id, bool shortMode, long units)
        {
            var draft = StockDraft(shortMode);
            if (units == 0) draft.Remove(id);
            else draft[id] = units;
            _stockTradeFeedback = null;
        }

        private void StepStockDraft(string id, bool shortMode, int direction, Action refresh)
        {
            var draft = StockDraft(shortMode);
            long current = draft.TryGetValue(id, out long units) ? units : 0;
            long held = StockHeld(id, shortMode);
            long minimum = -Math.Min(held, GameSession.StockOrderLimit);
            long maximum = CanOpenStockPosition(id, shortMode) ? GameSession.StockOrderLimit : 0;
            long next = Math.Max(minimum, Math.Min(maximum, current + direction * StockStep));
            SetStockDraft(id, shortMode, next);
            refresh();
        }

        private static string StockRatioText(double ratio) => ratio > 0 && ratio < .0001 ? "<0.01%" : ratio == 0 ? "0%" : ratio.ToString("P2");

        private Action BuildStockRow(Window w, Transform list, string id, bool shortMode, long guideBuyLimit, Action refresh, Action<string> select)
        {
            long held = StockHeld(id, shortMode);
            long basis = shortMode ? S.StockState(id)?.ShortBasisCents ?? 0 : S.CityInvestmentCost(id).Cents;
            string cost = held > 0 ? "¥" + (basis / (double)held / 100).ToString("N2") : "—";
            var row = Ui.Row(list, StockRowHeight, StockColumnGap);
            row.name = "StockQuote_" + id;
            var bg = row.gameObject.AddComponent<Image>();
            bg.raycastTarget = false;
            var rail = Ui.Panel(row, "StockSelectionRail", Ui.SelectionEdge);
            rail.raycastTarget = false;
            rail.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rail.rectTransform.Anchor(0, 0, 0, 1, 0, 2, -3, 2);
            WbDivider(row, Ui.FlatCardEdge);

            var pick = Ui.Size(Ui.Button(row, "", () => select(id), 17, Color.clear), 0, StockRowHeight, 1);
            pick.name = "StockExpand_" + id;
            pick.targetGraphic = bg;
            var colors = pick.colors;
            colors.highlightedColor = new Color(.98f, .97f, .94f);
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.94f, .90f, .81f);
            colors.fadeDuration = .07f;
            pick.colors = colors;
            var quotes = Ui.Row(pick.transform, StockRowHeight, StockColumnGap).Fill();
            var company = Ui.Row(quotes, StockRowHeight, 3);
            Ui.Size(company, 0, StockRowHeight, 1);
            Button watch = null;
            watch = Ui.Size(Ui.Button(company, S.StockWatched(id) ? "★" : "☆", () =>
            {
                S.ToggleStockWatch(id);
                if (_stockWatchOnly) w.Rebuild();
                else watch.GetComponentInChildren<Text>().text = S.StockWatched(id) ? "★" : "☆";
            }, 17, Color.clear), 36, 32);
            watch.GetComponentInChildren<Text>().rectTransform.Fill(1);
            watch.Tip(() => S.StockWatched(id) ? "移出自选" : "加入自选");
            string title = StockTitle(id), industry = S.StockDefinition(id)?.Industry ?? "指数";
            var nameText = Ui.Label(company, $"<b>{title}</b>\n<size=15><color=#615951>{industry}</color></size>", 16);
            StockFlex(nameText, StockRowHeight);
            nameText.lineSpacing = .9f;
            nameText.verticalOverflow = VerticalWrapMode.Truncate;
            pick.Tip(title + " · " + industry);
            var trend = Ui.Size(Ui.Rect(quotes, "StockTrend_" + id), StockTrendWidth, 25);
            trend.gameObject.AddComponent<StockPriceGraphic>().InitializeCompact(StockQuotesInRange(id, 7));
            Bold(StockCell(quotes, S.CityInvestmentPrice(id).ToString(), StockPriceWidth));
            double change = S.StockDayChange(id);
            StockChangeBadge(quotes, change).Tip(() => "较上一交易日收盘价 · " + Money.FromCents(S.StockPreviousClose(id)));
            long founder = !shortMode ? S.CompanyFounderHolding(S.ListedCompanyOf(id)) : 0;
            var holding = StockCell(quotes, (held + founder).ToString("N0"), StockHoldingWidth);
            if (founder > 0) holding.Tip($"创始持股 {founder:N0} 股 · 可交易持股 {held:N0} 股。加减与成本价按可交易持仓计算。");
            StockCell(quotes, shortMode || id == "hardware" ? "—" : StockRatioText(S.StockOwnershipRatio(id)), StockRatioWidth, shortMode ? Ui.Dim : Ui.TextColor);
            StockCell(quotes, cost, StockCostWidth, held > 0 ? Ui.TextColor : Ui.Dim);
            var draftRow = Ui.Row(row, StockRowHeight, 2); Ui.Size(draftRow, StockDraftWidth, StockRowHeight);
            draftRow.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            var minus = Ui.Size(Ui.Button(draftRow, "−", () => StepStockDraft(id, shortMode, -1, refresh), 20), 36, 36);
            minus.name = "StockDraftMinus_" + id;
            var box = Ui.Panel(draftRow, "StockDraftBox", Ui.FlatBand); Ui.Size(box, 78, 36);
            box.raycastTarget = false;
            var pending = Ui.Label(box.transform, "—", 15, TextAnchor.MiddleCenter, Ui.Dim); pending.rectTransform.Fill(); pending.name = "StockDraft_" + id;
            var plus = Ui.Size(Ui.Button(draftRow, "+", () => StepStockDraft(id, shortMode, 1, refresh), 20), 36, 36);
            plus.name = "StockDraftPlus_" + id;
            foreach (var button in new[] { plus, minus })
            { var repeat = button.GetComponent<HoldRepeat>(); repeat.Owner = w; repeat.Key = (shortMode ? "short/" : "spot/") + button.name; }
            plus.Tip(() => $"每次增加 {StockStep:N0} 股"); minus.Tip(() => $"每次减少 {StockStep:N0} 股");
            Ui.Size(Ui.Button(draftRow, "…", () => OpenStockOrderTools(w, id, shortMode), 19), 40, 36).name = "StockDraftMore_" + id;
            return () =>
            {
                bool selected = _stockExpanded == id;
                bg.color = selected ? Ui.PendingSurface : Ui.ButtonBg;
                rail.enabled = selected;
                var draft = StockDraft(shortMode);
                long units = draft.TryGetValue(id, out long value) ? value : 0;
                pending.text = units == 0 ? "—" : (units > 0 ? "+" : "−") + Math.Abs(units).ToString("N0");
                pending.color = units == 0 ? Ui.Dim : Ui.Accent; pending.fontStyle = units == 0 ? FontStyle.Normal : FontStyle.Bold;
                box.color = units == 0 ? Ui.FlatBand : Ui.SelectionSurface;
                plus.interactable = units < 0 || CanOpenStockPosition(id, shortMode) && units < GameSession.StockOrderLimit;
                minus.interactable = units > -Math.Min(held, GameSession.StockOrderLimit);
                if (guideBuyLimit > 0)
                    Ui.SetButtonFill(plus, draft.Count == 0 && StockStep <= guideBuyLimit ? Ui.ButtonHot : Ui.ButtonBg);
            };
        }

        private RectTransform BuildStockDetails(Window w, Transform parent, string id, bool shortMode, Action redraw)
        {
            var company = S.StockDefinition(id);
            var stock = S.StockState(id);
            var card = Ui.Rect(parent, "StockDetails_" + id); Ui.VList(card, 6, 0);
            Ui.Size(card, 0, -1, 1).GetComponent<LayoutElement>().flexibleHeight = 1;
            bool profile = company != null && _stockCompanyDetails;
            string blocker = S.CompanyGovernanceGate;
            var allExecutions = S.StockExecutions(id, 0, shortMode);
            void HistoryButton()
            {
                Ui.Size(Ui.Button(card, "成交明细 ›", () => OpenStockTradeHistory(id, allExecutions), 15, Ui.ButtonSecondary,
                    interactable: allExecutions.Length > 0).Tip(allExecutions.Length == 0 ? "暂无成交记录" : null), -1, 36)
                    .name = "StockTradeHistory_" + id;
            }
            if (company != null)
            {
                var tabs = Ui.Row(card, 36, 5);
                foreach (bool showCompany in new[] { false, true })
                {
                    bool chosen = showCompany;
                    var tab = Ui.Button(tabs, chosen ? "公司资料" : "行情与交易", () =>
                    {
                        if (_stockCompanyDetails == chosen) return;
                        _stockCompanyDetails = chosen;
                        redraw();
                    }, 16, chosen == profile ? Ui.PendingSurface : Ui.ButtonBg);
                    Ui.Size(Ui.StyleTab(tab), chosen ? 108 : 124, 32);
                }
                WbFlex(tabs);
                Ui.Size(Ui.Button(tabs, "股权与治理", () => OpenCompanyGovernance(id, w), 16, Ui.ButtonSecondary,
                    interactable: blocker == null).Tip(blocker), 118, 32).name = "StockGovernance_" + id;
                WbDivider(tabs);
            }

            var heading = Ui.Row(card, 42, 6);
            var companyName = Bold(Ui.Label(heading, company?.Name ?? StockTitle(id), 21));
            StockFlex(companyName, 42);
            companyName.resizeTextForBestFit = true;
            companyName.resizeTextMinSize = 16;
            companyName.resizeTextMaxSize = 21;
            StockChangeBadge(heading, S.StockDayChange(id));
            var price = Bold(Ui.Label(heading, S.CityInvestmentPrice(id).ToString(), 23, TextAnchor.MiddleRight));
            price.resizeTextForBestFit = true;
            price.resizeTextMinSize = 16;
            price.resizeTextMaxSize = 23;
            Ui.Size(price, 108, 36);
            if (company != null)
            {
                var intro = Ui.Label(card, $"{company.Industry} · {company.Description}", 15, color: Ui.Dim);
                Ui.Size(intro, -1, 38);
                var fundamentals = Ui.Row(card, 62, 6);
                WbStripCard(fundamentals, "昨日营收", stock?.YesterdayRevenueCents > 0 ? Money.FromCents(stock.YesterdayRevenueCents).ToString() : "—");
                WbStripCard(fundamentals, "最近每股分红", Money.FromCents(stock?.LastDividendCents ?? 0).ToString());
                if (profile)
                {
                    WbStripCard(fundamentals, "我的持股比例", StockRatioText(S.StockOwnershipRatio(id)));
                    BuildStockShareOverview(card, id, blocker);
                    HistoryButton();
                    return card;
                }
            }

            long units = StockHeld(id, shortMode);
            long basis = shortMode ? stock?.ShortBasisCents ?? 0 : S.CityInvestmentCost(id).Cents;
            double? cost = units > 0 ? basis / (double)units : (double?)null;
            var executions = S.StockExecutions(id, StockRangeStart(7), shortMode);
            var chart = Ui.FlatPanel(card, "StockChartCard", Ui.FlatWell, Ui.FlatCardEdge).rectTransform;
            Ui.VList(chart, 0, 4);
            Ui.Size(chart).GetComponent<LayoutElement>().flexibleHeight = 1;
            BuildStockChartModes(chart, "近 7 日", redraw);
            var graph = Ui.Rect(chart, "StockPriceLine");
            var graphLayout = Ui.Size(graph).GetComponent<LayoutElement>();
            graphLayout.minHeight = 160; graphLayout.flexibleHeight = 1;
            graph.gameObject.AddComponent<StockPriceGraphic>().Initialize(StockQuotesInRange(id, 7), cost, _stockCandles, executions, shaded: true);
            long value = S.CityInvestmentPrice(id).Cents * units;
            var profit = Money.FromCents(shortMode ? basis - value : value - basis);
            var figures = Ui.Row(card, 62, 7);
            WbStripCard(figures, shortMode ? "借股金额" : "持仓成本", units > 0 ? Money.FromCents(basis).ToString() : "—");
            WbStripCard(figures, "浮动盈亏", units > 0 ? profit.ToString() : "—", profit.IsNegative ? Ui.Warn : Ui.Good);
            if (shortMode && units > 0)
            {
                Ui.Size(Ui.Label(card, "担保比例 " + S.StockMarginRatio(id).ToString("P0") + " · 冻结 " + Money.FromCents(stock.ShortCollateralCents), 14, color: S.StockMarginRatio(id) < 1.5 ? Ui.Warn : Ui.Dim), -1, 25);
                Ui.Size(Ui.Button(card, "补充保证金", () => OpenStockMargin(w, id), 15), -1, 32);
            }
            HistoryButton();
            return card;
        }

        private void BuildStockShareOverview(Transform parent, string id, string blocker)
        {
            var g = S.GovernanceOf(id);
            if (g == null) return;
            var overview = CompanyCard(parent, "股权概览");
            WbStat(overview, "总股本", $"{g.TotalShares:N0} 股");
            var largest = g.Holders.Where(holder => holder.OwnerId != GameSession.PublicShareholderId)
                .OrderByDescending(holder => holder.Shares).FirstOrDefault();
            if (largest != null && largest.Shares > 0)
                WbStat(overview, "最大具名股东", $"{S.ShareholderName(largest.OwnerId)} · {StockRatioText(S.ShareholderRatio(g, largest.OwnerId))}");
            WbStat(overview, "公众股东", StockRatioText(S.ShareholderRatio(g, GameSession.PublicShareholderId)));
            if (blocker != null) StockText(parent, blocker, 15, Ui.Dim);
        }

        private void BuildStockChartModes(Transform parent, string caption, Action redraw)
        {
            var switches = Ui.Row(parent, 34, 6);
            switches.gameObject.AddComponent<Image>().color = Ui.FlatBand;
            StockFlex(Bold(Ui.Label(switches, caption, 16)), 34);
            foreach (bool candles in new[] { false, true })
            {
                bool chosen = candles;
                Ui.Size(Ui.Button(switches, chosen ? "K 线" : "折线", () =>
                {
                    if (_stockCandles == chosen) return;
                    _stockCandles = chosen;
                    redraw();
                }, 15, chosen == _stockCandles ? Ui.PendingSurface : Color.clear), 70, 30);
            }
        }

        private void OpenStockTradeHistory(string id, StockExecution[] executions)
        {
            OpenWindow("成交明细 · " + StockTitle(id), 680, 520, w =>
            {
                foreach (var trade in executions.Reverse().OrderByDescending(e => e.Minute))
                    Line(w.Content, StockPriceGraphic.ExecutionText(trade), 17,
                        StockPriceGraphic.IsBuy(trade) ? StockPriceGraphic.BuyColor : StockPriceGraphic.SellColor);
            });
        }

        private static void RevealStock(Window w, string id)
        {
            Canvas.ForceUpdateCanvases();
            var scroll = w.Root.GetComponentsInChildren<ScrollRect>().FirstOrDefault(s => s.name == "StockQuoteScroll");
            var row = scroll?.content.Find("StockQuote_" + id) as RectTransform;
            if (row == null) return;
            var rowBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, row);
            var visible = scroll.viewport.rect;
            float offset = rowBounds.max.y > visible.yMax ? visible.yMax - rowBounds.max.y
                : Mathf.Max(0, visible.yMin - rowBounds.min.y);
            float max = Mathf.Max(0, scroll.content.rect.height - scroll.viewport.rect.height);
            var position = scroll.content.anchoredPosition;
            position.y = Mathf.Clamp(position.y - offset, 0, max);
            scroll.StopMovement();
            scroll.content.anchoredPosition = position;
        }

        private long StockRangeStart(int days) => Math.Max(0, S.Clock.Today.TotalDays - days + 1) * 1440L;

        private StockQuote[] StockQuotesInRange(string id, int days)
        {
            long from = StockRangeStart(days);
            return S.StockQuotes(id).Where(q => q.Minute >= from).ToArray();
        }

        private void BuildStockCharts(Window w)
        {
            var root = StockRoot(w);
            var ids = StockIds;
            string id = ids.Contains(_stockExpanded) ? _stockExpanded : ids[0];
            var card = Ui.FlatPanel(root, "StockCharts", Ui.ButtonBg, Ui.FlatCardEdge).rectTransform;
            Ui.Size(card).GetComponent<LayoutElement>().flexibleHeight = 1;
            Ui.VList(card, 6, 9);
            var ranges = Ui.Row(card, 40, 6);
            StockFlex(Bold(Ui.Label(ranges, "股价走势", 22)), 40);
            if (!_stockCompareCharts)
                Ui.Size(Ui.Choice(ranges, ids.Select(StockTitle), Array.IndexOf(ids, id),
                    index => { _stockExpanded = ids[index]; w.Rebuild(); }), 238, 34);
            foreach (int days in new[] { 1, 7, 30 })
                Ui.Size(Ui.Button(ranges, days == 1 ? "今日" : $"近 {days} 日", () => { _stockChartDays = days; w.Rebuild(); },
                    16, days == _stockChartDays ? Ui.PendingSurface : Ui.ButtonBg), 104, 34);
            Ui.Size(Ui.Button(ranges, _stockCompareCharts ? "单股走势" : "比较走势",
                () => { _stockCompareCharts = !_stockCompareCharts; w.Rebuild(); }, 16), 112, 34).name = "StockChartCompare";
            if (_stockCompareCharts) BuildStockChartComparison(w, StockScroll(card, "StockChartsScroll"));
            else
            {
                string range = _stockChartDays == 1 ? "今日" : $"近 {_stockChartDays} 日";
                BuildStockChartModes(card, $"{StockTitle(id)} · {range}", w.Rebuild);
                var quotes = StockQuotesInRange(id, _stockChartDays);
                var executions = S.StockExecutions(id, StockRangeStart(_stockChartDays), _stockShortMode);
                if (quotes.Length == 0 && executions.Length == 0) StockText(card, "该时段暂无报价。", 16, Ui.Dim);
                else
                {
                    var graph = Ui.FlatPanel(card, "StockMarketChart", Ui.FlatWell).rectTransform;
                    Ui.Size(graph).GetComponent<LayoutElement>().flexibleHeight = 1;
                    graph.gameObject.AddComponent<StockPriceGraphic>().Initialize(quotes, null, _stockCandles, executions, shaded: true);
                }
            }

            var footer = Ui.Row(root, 50, 8);
            footer.gameObject.AddComponent<Image>().color = Ui.Chrome;
            footer.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(12, 8, 0, 0);
            StockFlex(Ui.Label(footer, $"{StockTitle(id)}　{S.CityInvestmentPrice(id)}　·　报价 {StockQuoteTime}", 16, color: Ui.ChromeInk), 42);
            Ui.Size(Ui.Button(footer, "回交易所", () =>
            {
                _stockPage = StockPage.Exchange;
                _stockExpanded = id;
                if (!S.StockWatched(id)) _stockWatchOnly = false;
                w.Rebuild();
                RevealStock(w, id);
            }, 17, Ui.ButtonSecondary), 126, 36);
        }

        private void BuildStockChartComparison(Window w, Transform body)
        {
            const int legendRowHeight = 34, legendSpacing = 3;
            int chartHeight = Math.Max(430, StockIds.Length * (legendRowHeight + legendSpacing) - legendSpacing);
            var chartRow = Ui.Row(body, chartHeight, 12);
            var legend = Ui.Rect(chartRow, "StockChartLegend");
            Ui.Size(legend, 264, chartHeight, 0);
            Ui.VList(legend, legendSpacing, 0);
            var indices = Enumerable.Range(0, StockIds.Length).ToArray();
            foreach (int i in indices)
            {
                string id = StockIds[i];
                bool hidden = _stockHiddenChartSeries.Contains(id);
                Color tint = hidden ? Ui.Dim : StockChartColors[i % StockChartColors.Length];
                var item = Ui.Row(legend, legendRowHeight, 5);
                var color = Ui.Panel(item, "SeriesColor", tint);
                color.raycastTarget = false;
                Ui.Size(color, 5, 24);
                var button = Ui.Button(item, $"{StockTitle(id)}   {S.CityInvestmentPrice(id)}", () =>
                {
                    if (!_stockHiddenChartSeries.Add(id)) _stockHiddenChartSeries.Remove(id);
                    w.Rebuild();
                }, 15);
                button.name = "StockChartSeries_" + id;
                button.Tip(hidden ? "显示曲线" : "隐藏曲线");
                StockFlex(button, 33);
                var label = button.GetComponentInChildren<Text>();
                label.color = tint;
                label.alignment = TextAnchor.MiddleLeft;
                if (hidden)
                {
                    var strike = Ui.Panel(button.transform, "SeriesHidden", tint);
                    strike.raycastTarget = false;
                    strike.rectTransform.Anchor(0, .5f, 0, .5f, 6, -1, 6 + label.preferredWidth, 1);
                }
            }
            var graph = Ui.Rect(chartRow, "StockMarketChart");
            StockFlex(graph, chartHeight);
            var visible = indices.Where(i => !_stockHiddenChartSeries.Contains(StockIds[i])).ToArray();
            var series = visible.Select(i => StockQuotesInRange(StockIds[i], _stockChartDays)).ToArray();
            var colors = visible.Select(i => StockChartColors[i % StockChartColors.Length]).ToArray();
            graph.gameObject.AddComponent<StockPriceGraphic>().Initialize(series, colors);
            if (series.All(quotes => quotes.Length == 0))
                StockText(body, series.Length == 0 ? "点左侧公司名称可显示曲线。" : "该时段暂无报价。", 15, Ui.Dim);
        }
        private void BuildStockNews(Window w, Transform root)
        {
            var split = Ui.Row(root, -1, 10);
            Ui.Size(split).GetComponent<LayoutElement>().flexibleHeight = 1;
            var inbox = CompanyCard(split, null, 1);
            var detail = CompanyCard(split, null, 1.15f);
            var news = S.StockNewsItems.Reverse().ToArray();
            var filters = new[] { (string)null }.Concat(news.Select(item => item.StockId).Distinct()).ToArray();
            int filter = Mathf.Max(0, Array.IndexOf(filters, _stockNewsFilter));
            var heading = Ui.Row(inbox, 42, 6);
            StockFlex(Bold(Ui.Label(heading, "市场新闻", 21)), 42);
            if (filters.Length > 1)
                Ui.Size(Ui.Choice(heading, filters.Select(id => id == null ? "全部股票" : StockTitle(id)), filter,
                    index => { _stockNewsFilter = filters[index]; w.Rebuild(); }), 208, 34);
            var list = StockScroll(inbox, "StockNewsScroll");
            var visible = news.Where(item => filter == 0 || item.StockId == filters[filter]).Take(30).ToArray();
            if (visible.Length == 0)
            {
                StockText(list, "暂无已发布消息。", 16, Ui.Dim);
                return;
            }
            _stockSelectedNews = visible.Contains(_stockSelectedNews) ? _stockSelectedNews : visible[0];
            foreach (var item in visible)
            {
                var read = Ui.Size(Ui.Button(list, $"<b>{item.Headline}</b>\n<size=15>{new GameTimestamp(item.Minute)}</size>", () =>
                {
                    if (_stockSelectedNews == item) return;
                    _stockSelectedNews = item;
                    w.Rebuild();
                }, 17, _stockSelectedNews == item ? Ui.PendingSurface : Color.clear), -1, 54);
                read.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
                WbDivider(read.image.rectTransform);
            }
            var article = _stockSelectedNews;
            Line(detail, article.Headline, 22, Ui.Accent);
            StockText(detail, new GameTimestamp(article.Minute).ToString(), 15, Ui.Dim);
            StockText(detail, article.Detail, 17);
            var ticker = Ui.Row(detail, 42, 8);
            ticker.gameObject.AddComponent<Image>().color = Ui.PendingSurface;
            ticker.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(8, 6, 0, 0);
            string id = article.StockId;
            StockFlex(Ui.Label(ticker, $"{StockTitle(id)}　{S.CityInvestmentPrice(id)}　{StockMoveText(S.StockDayChange(id))}", 16), 42);
            Ui.Size(Ui.Button(ticker, "查看该股行情", () =>
            {
                _stockPage = StockPage.Exchange;
                _stockShortMode = _stockWatchOnly = _stockCompanyDetails = false;
                _stockExpanded = id;
                _stockTradeFeedback = null;
                w.Rebuild();
                RevealStock(w, id);
            }, 16), 133, 34);
        }
    }
}
