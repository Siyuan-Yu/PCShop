using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;
using static PCShopSell.Game.UI.StockExchangeLayout;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private enum StockPage { Charts, Exchange, News }
        private readonly Queue<(string Title, string Body, EventCgFrame Illustration)> _stockMarketPopups = new();

        internal void QueueStockMarketPopup(string title, string body, EventCgFrame illustration) =>
            _stockMarketPopups.Enqueue((title, body, illustration));

        private void ShowPendingStockMarketPopup()
        {
            if (_stockMarketPopups.Count == 0 || AnyModalOpen || S.PendingEvent != null
                || S.IsWorking || S.IsSleeping || S.IsGameOver || S.Racing || S.CityActivityExclusive
                || S.BrandExpoExclusive || OpeningMealRestricted || _ctrl.PetFocusActive) return;
            var notice = _stockMarketPopups.Dequeue();
            RecordNotice(GameText.Translate(notice.Title) + " · " + notice.Body, notice.Title, true);
            OpenPopup(notice.Title, notice.Body, notice.Illustration, requireConfirmation: true);
        }

        private string[] StockIds => S.CityEquities.Where(stock => !stock.PendingListing).Select(d => d.Id).Append("hardware").ToArray();
        private const int StockRowHeight = 51, StockColumnGap = 4;
        private const int StockDraftWidth = 221, StockDraftQuantityWidth = 89;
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
        private bool _stockCompanyDetails, _stockChartPercent, _stockChartCandles, _stockChartWipe;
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
            _stockShortMode = _stockCandles = _stockWatchOnly = _stockCompanyDetails = false;
            _stockNewsFilter = null;
            _stockSelectedNews = null;
            _stockSort = _stockLotStep = 0;
            _stockChartDays = 7;
            _stockTradeFeedback = null;
            _stockSpotDraft.Clear();
            _stockShortDraft.Clear();
            ResetStockChartSelection();
        }

        /// <summary>把证券交易所放进 host（居家工作台）。不暂停时间，没有「返回手机」。</summary>
        private void BuildEmbeddedStock(Window w, Transform host)
        {
            string blocker = S.AppBlocker(PhoneApps.Securities);
            if (blocker != null)
            {
                Ui.Notice(host, GameText.Translate(blocker));
                return;
            }
            EnsureStockSessionState();
            _stockHost = host;
            _stockEmbedded = true;
            try { BuildStockWorkspace(w); }
            finally { _stockHost = null; _stockEmbedded = false; }
        }

        public void OpenCityInvestments() => OpenCityInvestments(null);

        private void OpenCityInvestments(string focusStock, bool companyProfile = false)
        {
            string blocker = S.AppBlocker(PhoneApps.Securities);
            if (blocker != null) { Toast(blocker); return; }
            _stockAtBank = false;
            EnsureStockSessionState();
            // 仅在主动进入应用时清空，界面刷新及本次浏览期间切页保留当前操作。
            ResetStockOrderDrafts();
            if (focusStock != null)
            {
                SelectStockForStory(focusStock);
                _stockCompanyDetails = companyProfile;
            }
            ClosePhone();
            if (_stockWindow != null && !_stockWindow.Closed)
            {
                _stockWindow.TitleText.text = GameText.Translate("证券");
                _stockWindow.Root.SetAsLastSibling();
                _stockWindow.Rebuild();
                return;
            }
            _stockTradeFeedback = null;
            ResetStockChartSelection();
            _stockChartWipe = _stockPage == StockPage.Charts;
            if (_stockChartWipe) UiFx.MarkTrigger();
            _stockWindow = OpenWindow("证券", 0, 0, BuildStockWorkspace, scrollContent: false, showTitleBar: false, fullScreen: true);
            _stockWindow.OnClosed = () =>
            {
                ResetStockOrderDrafts();
                _stockAtBank = false;
                if (_workbenchTab == 2) _homeWorkbench?.RequestRebuild();
            };
        }

        private void OpenBankSecurities() => OpenBankSecurities(null);

        private void OpenBankSecurities(string focusStock)
        {
            string blocker = S.BankBlocker();
            if (blocker != null) { Toast(blocker); return; }
            EnsureStockSessionState();
            ResetStockOrderDrafts();
            S.VisitQuestTarget(QuestTarget.BankSecurities);
            if (S.CompleteQuestLesson("bank_securities"))
            {
                _stockPage = StockPage.Exchange;
                _stockLotStep = 0;
                _bankWindow?.RequestRebuild();
            }
            if (focusStock != null) SelectStockForStory(focusStock);
            _stockAtBank = true;
            if (_stockWindow != null && !_stockWindow.Closed)
            {
                _stockWindow.TitleText.text = GameText.Translate("银行 · 证券交易");
                _stockWindow.Root.SetAsLastSibling();
                _stockWindow.Rebuild();
                return;
            }
            ResetStockChartSelection();
            _stockChartWipe = _stockPage == StockPage.Charts;
            if (_stockChartWipe) UiFx.MarkTrigger();
            _stockWindow = OpenWindow("银行 · 证券交易", 0, 0, BuildStockWorkspace, scrollContent: false, showTitleBar: false, fullScreen: true);
            _stockWindow.OnClosed = () =>
            {
                ResetStockOrderDrafts();
                _stockAtBank = false;
                if (_workbenchTab == 2) _homeWorkbench?.RequestRebuild();
            };
        }

        private void SelectStockForStory(string stockId)
        {
            _stockPage = StockPage.Exchange;
            _stockShortMode = _stockWatchOnly = _stockCompanyDetails = false;
            _stockExpanded = stockId;
            _stockTradeFeedback = null;
        }

        private void BuildOpeningStockReportLink(Transform parent, Window notice)
        {
            var card = BrandCard(parent, "");
            Line(card, "旧同事转来的公告", 19, Ui.Accent);
            Para(card, S.OpeningStockReportTitle, 17);
            Ui.Size(Ui.Button(card, "看看市场反应", () =>
            {
                notice.Close();
                OpenOpeningStockReport();
            }, 17, Ui.ButtonHot), -1, 40);
        }

        private void OpenOpeningStockReport()
        {
            OpenWindow("旧同事转来的公告", 660, 320, w =>
            {
                S.ReadOpeningStockReport();
                Line(w.Content, S.OpeningStockReportTitle, 22, Ui.Accent);
                Para(w.Content, S.OpeningStockReportDetail, 18);
                Line(w.Content, S.OpeningStockReportReaction, 19);
                if (S.AppBlocker(PhoneApps.Securities) == null || S.AtBank && S.BankBlocker() == null)
                    Ui.Size(Ui.Button(w.Content, "看云帆行情", () => { w.Close(); OpenOpeningStoryStock(); }, 18, Ui.ButtonHot), -1, 44);
                else if (S.BankPlace is { } bank && !S.AtBank)
                    Ui.Size(Ui.Button(w.Content, "到旧塔支行看行情", () => { CloseAllWindows(); _ctrl.GoToPlace(bank); }, 18, Ui.ButtonHot), -1, 44);
            });
        }

        private void OpenOpeningStoryStock()
        {
            if (S.AtBank && S.BankBlocker() == null)
                OpenBankSecurities(GameSession.OpeningStoryStockId);
            else OpenCityInvestments(GameSession.OpeningStoryStockId);
        }

        private string StockTitle(string id) => GameText.Translate(id == "hardware" ? "硬件景气指数" : S.StockDefinition(id)?.Name ?? id);
        private static Text StockText(Transform parent, string text, int font = 16, Color? color = null) => Para(parent, GameText.Translate(text), font, color);
        private static readonly Color StockPane = new Color32(52, 48, 43, 255);
        private static readonly Color StockSelectedRow = new Color32(81, 70, 48, 255);
        private static readonly Color StockRule = new Color32(94, 88, 76, 255);
        private static readonly Color StockPaper = new Color32(224, 216, 201, 255);

        private static RectTransform StockPanel(Transform parent, string name, Color fill, Color edge)
        {
            var panel = Ui.Panel(parent, name, fill);
            Ui.Round(panel);
            Ui.FlatBorder(panel, edge);
            return panel.rectTransform;
        }

        private static Text StockFit(Text text, int minimum)
        {
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = minimum;
            text.resizeTextMaxSize = text.fontSize;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static Text StockLabel(Transform parent, string text, int font, Color ink, float x, float y,
            float width, float height, TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            var label = Ui.Label(parent, GameText.Translate(text), font, align, ink);
            if (bold) label.fontStyle = FontStyle.Bold;
            StockFit(label, Mathf.Min(label.fontSize, Ui.SecondaryTextSize));
            Place(label, x, y - 4, width, height);
            return label;
        }

        private static Button StockButton(Transform parent, string label, Action click, int font, Color fill,
            Plate plate, float x, float y, float width, float height, bool enabled = true)
        {
            var button = Ui.Button(parent, GameText.Translate(label), click, font, fill, enabled);
            StockExchangeLayout.Button(button, plate);
            StockFit(button.GetComponentInChildren<Text>(), Ui.SecondaryTextSize);
            Place(button, x, y, width, height);
            return button;
        }

        private static string StockMoney(Money amount) => (amount.Cents / 100m).ToString("¥#,0.00;−¥#,0.00;¥0.00", CultureInfo.InvariantCulture);

        private static void StockAccountValue(Transform strip, string title, Money amount, Color ink,
            int x, int labelWidth, int valueWidth, bool cash = false)
        {
            StockLabel(strip, title, 20, Ui.TextColor, x, 0, labelWidth, 48);
            var value = StockLabel(strip, GameText.CompactAmount(amount, fixedCents: true), cash ? 28 : 24, ink,
                x + labelWidth + 6, 0, valueWidth, 48, bold: true).FullAmountTip(amount);
            if (cash) value.name = "StockAvailableCash";
            else
            {
                var divider = Ui.Panel(strip, "AccountDivider", Ui.FlatWellEdge);
                Place(divider, x - 24, 9, 1, 31);
                divider.raycastTarget = false;
            }
        }

        private void BuildStockMasthead(Window w, Transform design)
        {
            var bar = StockPanel(design, "StockMasthead", Ui.ChromeWell, Ui.ChromeEdge);
            Place(bar, 0, 0, 1672, 65);
            Surface(bar, Plate.Header);
            bool atBank = !_stockEmbedded && _stockAtBank;
            Transform iconHost = bar;
            if (!_stockEmbedded)
            {
                var back = Ui.Button(bar, "‹", () =>
                {
                    w.Close();
                    if (atBank) { if (S.AtBank) OpenBank(S.CurrentPlace); }
                    else OpenPhone();
                }, 22, Color.clear);
                Place(back, 24, 12, 43, 42);
                back.Tip(GameText.Translate(atBank ? "返回银行" : "返回手机"));
                iconHost = back.transform;
            }
            var icon = Ui.Artwork(iconHost, UiIcon.Stocks);
            if (icon != null)
            {
                if (_stockEmbedded) Place(icon, 24, 12, 43, 42);
                else { iconHost.GetComponentInChildren<Text>().enabled = false; icon.rectTransform.Fill(); }
            }
            var title = StockLabel(bar, atBank ? "银行 · 证券" : "证券", 35, Ui.ChromeInk, 80, 4, 160, 54, bold: true);
            var strip = StockPanel(bar, "StockAccountStrip", StockPaper, Ui.ChromeEdge);
            Place(strip, 243, 7, 1019, 49);
            Surface(strip, Plate.Accounts);
            var cashIcon = Ui.Artwork(strip, UiIcon.Cash);
            if (cashIcon != null) Place(cashIcon, 16, 8, 36, 33);
            var floating = StockUnrealized;
            var realized = S.StockTotalRealized;
            StockAccountValue(strip, "可用现金", S.Ledger.Balance, S.Ledger.Balance.IsNegative ? Ui.Warn : Ui.TextColor, 62, 80, 160, true);
            StockAccountValue(strip, "持仓市值", S.CityEquityValue + S.FundValue, Ui.TextColor, 345, 78, 136);
            StockAccountValue(strip, "总浮动盈亏", floating, floating.IsZero ? Ui.TextColor : StockMoveInk(floating.Cents), 573, 96, 111);
            StockAccountValue(strip, "已实现盈亏", realized, realized.IsZero ? Ui.TextColor : StockMoveInk(realized.Cents), 820, 96, 100);
            var market = Ui.Panel(bar, "StockMarketStatus", S.StockMarketOpen ? Ui.SuccessSurface : Ui.FlatBand);
            Place(market, 1284, 17, 85, 30);
            StockLabel(market.transform, S.StockMarketOpen ? "● 交易中" : "● 休市", 17,
                S.StockMarketOpen ? Ui.Good : Ui.Dim, 0, 0, 85, 30, TextAnchor.MiddleCenter, true);
            market.Tip(() =>
            {
                var ranks = S.CityEquities.Where(e => !e.Delisted && !e.PendingListing).OrderBy(e => S.StockDayChange(e.Id)).ToArray();
                if (ranks.Length == 0) return GameText.Translate(S.StockTradingStatus);
                string high = ranks.Last().Id, low = ranks.First().Id;
                return GameText.Translate(S.StockTradingStatus) + "\n"
                    + GameText.Format("领涨  {0}", S.StockDayChange(high) > 0 ? StockTitle(high) + " " + StockMoveText(S.StockDayChange(high)) : "—")
                    + "\n" + GameText.Format("领跌  {0}", S.StockDayChange(low) < 0 ? StockTitle(low) + " " + StockMoveText(S.StockDayChange(low)) : "—");
            });
            var next = S.NextStockQuoteTime;
            string nextTime = next is GameTimestamp nextQuote ? GameSession.ClockText(nextQuote.MinuteOfDay)
                : GameText.Translate("下一交易日");
            var quote = S.StockQuotes("hardware").LastOrDefault();
            string latest = quote == null ? GameText.Translate("暂无报价")
                : GameText.Format("{0} 报价", GameSession.ClockText((int)(quote.Minute % 1440)));
            var timing = StockLabel(bar, GameText.Format("{0} · 下次 {1}", latest, nextTime), 16, Ui.ChromeInk, 1378, 5, 183, 53, TextAnchor.MiddleCenter);
            timing.Tip(() => GameText.Format("上次报价 {0}\n下次报价 {1}", StockQuoteTime,
                next is GameTimestamp timestamp ? LocalizedStockTimestamp(timestamp) : nextTime));
            StockButton(bar, "?", OpenStockHelp, 19, Ui.ButtonBg, Plate.Paper, 1571, 16, 35, 33).Tip("交易规则");
            if (!_stockEmbedded)
            {
                w.TitleText = title;
                w.CloseButton = StockButton(bar, "×", w.Close, 25, Ui.ChromeButton, Plate.History, 1622, 12, 41, 41);
            }
            else StockButton(bar, "×", () => ReturnFromWorkbenchInvestment(w), 25, Ui.ChromeButton,
                Plate.History, 1622, 12, 41, 41).Tip("返回居家工作台").name = "StockBackToWorkbench";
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
            ? LocalizedStockTimestamp(new GameTimestamp(quote.Minute)) : GameText.Translate("暂无报价");

        private static string LocalizedStockTimestamp(GameTimestamp time) =>
            GameText.Format("第{0}年{1}月{2}日 {3}", time.Date.Year, time.Date.Month, time.Date.Day, Ui.Hm(time.MinuteOfDay));

        private static Color StockMoveInk(double change) => change > 0 ? Ui.Good : change < 0 ? Ui.Warn : Ui.Dim;
        private static string StockMoveText(double change) =>
            (change > 0 ? "↑ " : change < 0 ? "↓ " : "") + change.ToString("+0.00%;-0.00%;0.00%");

        private void BuildStockWorkspace(Window w)
        {
            var host = (RectTransform)StockRoot(w);
            var backdrop = host.GetComponent<Image>() ?? host.gameObject.AddComponent<Image>();
            backdrop.color = new Color32(46, 43, 38, 255);
            backdrop.raycastTarget = false;
            var viewport = Ui.Rect(host, "StockViewport").Fill();
            viewport.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var design = StockExchangeLayout.Create(viewport);
            BuildStockMasthead(w, design);
            BuildStockPageTabs(w, design);
            if (_stockPage == StockPage.Exchange)
            {
                BuildStockExchange(w, design);
                return;
            }
            var page = Ui.Rect(design, "StockPageContent");
            Place(page, 14, 129, 1649, 800);
            Ui.VList(page, 8, 0);
            if (_stockPage == StockPage.Charts) BuildStockCharts(w, page);
            else BuildStockNews(w, page);
        }

        private void BuildStockPageTabs(Window w, Transform design)
        {
            string[] names = { "走势图", "交易所", "新闻" };
            foreach (StockPage page in new[] { StockPage.Charts, StockPage.Exchange, StockPage.News })
            {
                bool active = page == _stockPage;
                var button = StockButton(design, names[(int)page], () =>
                {
                    if (_stockPage == page) return;
                    _stockPage = page;
                    _stockChartWipe = page == StockPage.Charts;
                    if (_stockChartWipe) UiFx.MarkTrigger();
                    w.ResetScrollOnRebuild = true;
                    w.Rebuild();
                }, 22, Ui.SelectedButton(active), active ? Plate.TabActive : Plate.Tab,
                    16 + (int)page * 151, 71, 144, 45);
                button.name = "StockPage_" + page;
            }
        }

        private void OpenStockHelp()
        {
            OpenWindow("交易规则", 710, 370, w =>
            {
                Para(w.Content, $"股票最低买入 1 股。用行内加减设置数量，点「成交！」统一结算。个股单日涨跌上限 ±{GameSession.StockDailyLimitPercent}%，第 {GameSession.StockEarlyMarketDays + 1} 天起波动加大。", 17);
                Para(w.Content, $"做空冻结自有保证金和卖出款。每日借股费 {GameSession.StockBorrowDailyRate:P2}，担保比例降至 {GameSession.StockMaintenanceRatio:P0} 时自动平仓。", 17);
                Ui.Size(Ui.Button(w.Content, GameText.Translate("账户与费用明细"), OpenStockFees, 17), -1, 36);
            }, fitContent: true);
        }

        private void BuildStockExchange(Window w, Transform root)
        {
            bool shortMode = _stockShortMode;
            var draft = StockDraft(shortMode);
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
                Place(guide, 480, 71, 1175, 45);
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
                var quote = shownQuote = S.PreviewStockBatch(draft, shortMode, calculateReserve: draft.Count > 0);
                net.text = StockSignedMoney(quote.Net);
                net.color = quote.Net.IsNegative ? Ui.ChromeWarn : quote.Net.IsPositive ? Ui.ChromeGood : Ui.ChromeInk;
                fees.text = GameText.Format("手续费  {0}", quote.Fees);
                bool ready = quote.Blocker == null;
                string emptyStatus = candidate != null && guideStock == null
                    ? $"现金不足，最便宜的可交易股票 1 股需 {oneShareCost}（含手续费）"
                    : (shortMode ? S.StockShortOpeningBlocker(GameText.Render) : null)
                        ?? GameText.Translate(S.StockMarketOpen ? "暂无待成交订单" : S.StockTradingStatus);
                status.text = _stockTradeFeedback ?? (draft.Count == 0 ? emptyStatus
                    : ready ? StockOrderSummary(draft, shortMode) : GameText.Translate(quote.Blocker));
                if (_stockTradeFeedback == null && ready && draft.Count > 0)
                {
                    string balance = $"余 {quote.CashAfter}";
                    status.text = StockOrderSummary(draft, shortMode) + "  ·  " + balance
                        + (quote.UsesReserve ? $"  ·  预留缺口 {quote.Reserve - quote.CashAfter}" : "");
                }
                status.color = _stockTradeFeedback != null ? (_stockTradeFailed ? Ui.ChromeWarn : Ui.ChromeGood)
                    : (!ready || quote.UsesReserve) && draft.Count > 0 ? Ui.ChromeWarn : Ui.ChromeInk;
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

            var ids = StockIds.Where(id => !S.StockRetired(id) && (!_stockWatchOnly || S.StockWatched(id) || draft.ContainsKey(id))
                && (id != "hardware" || !shortMode && (S.FundUnits > 0 || draft.ContainsKey(id))));
            if (_stockSort == 1) ids = ids.OrderByDescending(id => S.CityInvestmentPrice(id).Cents);
            if (_stockSort == 2) ids = ids.OrderByDescending(S.StockDayChange);
            var visibleIds = ids.ToArray();
            if (!visibleIds.Contains(_stockExpanded) && !S.StockRetired(_stockExpanded))
                _stockExpanded = visibleIds.FirstOrDefault();

            var detail = StockPanel(root, "StockDetailPane", StockPane, Ui.ChromeEdge);
            Place(detail, 14, 129, 645, 706);
            Surface(detail, Plate.Pane);
            var detailContent = Ui.Rect(detail, "StockDetailContent").Fill();
            var table = StockPanel(root, "StockQuoteTable", StockPane, Ui.ChromeEdge);
            Place(table, 672, 129, 991, 706);
            Surface(table, Plate.Pane);
            BuildStockQuoteHeader(w, table, visibleIds.Length, shortMode, Refresh);
            var list = StockScroll(table, "StockQuoteScroll");
            Place(list.parent.parent, 6, 106, 982, 581);
            var viewport = (RectTransform)list.parent;
            viewport.offsetMax = new Vector2(visibleIds.Length * StockRowHeight > 581 ? -14 : -6, viewport.offsetMax.y);
            list.GetComponent<VerticalLayoutGroup>().spacing = 0;

            void RenderDetail(bool animate)
            {
                Ui.Clear(detailContent);
                if (_stockExpanded == null)
                {
                    StockLabel(detailContent, "暂无自选股票。", 20, Ui.ChromeDim, 20, 22, 360, 45);
                    return;
                }
                var card = BuildStockDetails(w, detailContent, _stockExpanded, shortMode, () => RenderDetail(false));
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
            var footer = StockPanel(root, "StockSettlement", StockPane, Ui.ChromeEdge);
            Place(footer, 14, 849, 1649, 81);
            Surface(footer, Plate.Pane);
            StockLabel(footer, "现金净变动", 18, Ui.ChromeDim, 22, 8, 177, 30);
            net = StockLabel(footer, "", 32, Ui.ChromeInk, 22, 34, 185, 38, bold: true);
            net.name = "StockBatchNet";
            fees = StockLabel(footer, "", 18, Ui.ChromeDim, 218, 35, 154, 34);
            fees.Tip(() => draft.ContainsKey("hardware") ? "股票佣金 0.2% · 旧指数 0.5%" : "股票佣金 0.2%");
            var rule = Ui.Panel(footer, "SettlementDivider", Ui.ChromeEdge);
            Place(rule, 378, 14, 1, 52);
            rule.raycastTarget = false;
            status = StockLabel(footer, "", 23, Ui.ChromeInk, 409, 8, 930, 64, bold: true);
            status.Tip(() => draft.Count > 0 && shownQuote.Blocker == null ? "预计成交后可用现金 " + shownQuote.CashAfter : null);
            status.name = "StockTradeFeedback";
            clear = StockButton(footer, "清空", () =>
            { draft.Clear(); _stockTradeFeedback = null; if (_stockWatchOnly) w.Rebuild(); else Refresh(); },
                21, Ui.ButtonSecondary, Plate.Secondary, 1360, 13, 98, 54);
            clear.name = "StockDraftClear";
            execute = StockButton(footer, "成交！", () => ExecuteStockDraft(w, shortMode, shownQuote),
                25, Ui.ButtonHot, Plate.Execute, 1474, 13, 162, 54);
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
            StockLabel(table, "行情", 25, Ui.ChromeInk, 16, 4, 59, 48, bold: true);
            StockLabel(table, GameText.Format("{0} 只股票", count), 18, Ui.ChromeDim, 79, 6, 166, 44);
            if (S.CityEquities.Any(stock => stock.Delisted && !stock.PendingListing))
                StockButton(table, "退市记录", () => OpenDelistingArchive(w), 17, Ui.ChromeButton, Plate.History, 496, 9, 125, 40);
            foreach (bool mode in new[] { false, true })
            {
                bool chosen = mode;
                bool active = mode == shortMode;
                bool enabled = !mode || S.StockShortOpeningBlocker() == null || shortMode || S.CityEquities.Any(c => StockHeld(c.Id, true) > 0);
                var button = StockButton(table, mode ? "做空" : "普通买卖", () =>
                {
                    if (_stockShortMode == chosen) return;
                    _stockShortMode = chosen;
                    _stockTradeFeedback = null;
                    w.Rebuild();
                }, 17, Ui.SelectedButton(active), active ? Plate.Selected : Plate.Paper,
                    mode ? 760 : 637, 9, mode ? 97 : 114, 40, enabled);
                if (!enabled) button.Tip(() => S.StockShortOpeningBlocker(GameText.Render));
                button.name = "StockMode_" + (mode ? "short" : "spot");
            }
            StockButton(table, "只看自选", () => { _stockWatchOnly = !_stockWatchOnly; w.Rebuild(); }, 17,
                Ui.SelectedButton(_stockWatchOnly), _stockWatchOnly ? Plate.Selected : Plate.Paper, 863, 9, 115, 40);
            var heading = Ui.Rect(table, "StockQuoteColumns");
            Place(heading, 5, 59, 982, 46);
            heading.gameObject.AddComponent<Image>().color = Ui.ChromeButton;
            Surface(heading, Plate.Columns);
            StockLabel(heading, "公司", 18, Ui.ChromeInk, 55, 0, 145, 46);
            StockLabel(heading, "近 7 日", 17, Ui.ChromeInk, 220, 0, 84, 46, TextAnchor.MiddleCenter);
            void Sort(int column)
            {
                _stockSort = _stockSort == column ? 0 : column;
                w.Rebuild();
            }
            void SortButton(string title, int column, int x, int width)
            {
                string caption = GameText.Translate(title);
                var button = Ui.Button(heading, _stockSort == column ? caption + " ▼" : caption, () => Sort(column), 17, Color.clear);
                Place(button, x, 0, width, 46);
                button.GetComponentInChildren<Text>().rectTransform.Anchor(0, 0, 1, 1, 1, 6, 1, 0);
            }
            SortButton("股价", 1, 326, 94);
            SortButton("今日涨跌", 2, 420, 98);
            StockLabel(heading, shortMode ? "做空股数" : "我的持股", 17, Ui.ChromeInk, 523, 0, 85, 46, TextAnchor.MiddleCenter);
            StockLabel(heading, "持股比例", 17, Ui.ChromeInk, 612, 0, 84, 46, TextAnchor.MiddleCenter);
            StockLabel(heading, shortMode ? "开仓均价" : "成本价", 17, Ui.ChromeInk, 698, 0, 73, 46, TextAnchor.MiddleCenter);
            StockLabel(heading, "待成交", 17, Ui.ChromeInk, 784, 0, StockDraftQuantityWidth, 46, TextAnchor.MiddleCenter);
            string StepLabel() => GameText.Format("×{0} 股", StockStep);
            Text stepLabel = null;
            var cycle = Ui.Button(heading, StepLabel(), () =>
            {
                _stockLotStep = (_stockLotStep + 1) % StockLotSteps.Length;
                stepLabel.text = StepLabel();
                refresh();
            }, 16);
            Place(cycle, 894, 6, 79, 35);
            cycle.name = "StockLotCycle";
            cycle.Tip(() => $"每次加减 {StockStep:N0} 股 · 点击切换");
            StockExchangeLayout.Button(cycle, Plate.Key);
            stepLabel = cycle.GetComponentInChildren<Text>();
            stepLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        private void OpenDelistingArchive(Window origin)
        {
            OpenWindow("退市记录", 700, 530, window =>
            {
                foreach (var stock in S.CityEquities.Where(stock => stock.Delisted && !stock.PendingListing).Reverse())
                {
                    string id = stock.Id;
                    var row = Ui.Row(window.Content, 54, 8);
                    Ui.Size(Ui.Label(row, $"{StockTitle(id)} · {GameSession.ListedSecurityCode(id)}", 18), 0, 52, 1);
                    Ui.Size(Ui.Button(row, S.ListedOutletStatus(id, GameText.Render), () =>
                    {
                        SelectStockForStory(id);
                        _stockCompanyDetails = true;
                        window.Close();
                        origin.Rebuild();
                    }, 16), 245, 44);
                }
            });
        }

        private static Image StockChangeBadge(Transform parent, double change, int x, int y, int width, int height, bool hero = false)
        {
            var badge = Ui.Panel(parent, "StockChange", StockPaper);
            Place(badge, x, y, width, height);
            if (change != 0) SurfaceImage(badge, change < 0 ? Plate.Loss : hero ? Plate.GainLarge : Plate.Gain);
            Color ink = hero ? StockMoveInk(change) : (Color)new Color32(32, 31, 25, 255);
            var caption = Bold(Ui.Label(badge.transform, StockMoveText(change), hero ? 21 : 18, TextAnchor.MiddleCenter, ink));
            caption.rectTransform.Anchor(0, 0, 1, 1, 0, 6, 0, 0);
            return badge;
        }

        private long StockHeld(string id, bool shortMode) =>
            shortMode ? S.StockState(id)?.ShortUnits ?? 0 : S.CityInvestmentUnits(id);

        private bool CanOpenStockPosition(string id, bool shortMode) => id != "hardware" && (!shortMode || S.StockShortOpeningBlocker() == null)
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
            bg.color = StockPane;
            var rail = Ui.Panel(row, "StockSelectionRail", Ui.ButtonHot);
            rail.raycastTarget = false;
            rail.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rail.rectTransform.Anchor(0, 0, 0, 1, 0, 2, -3, 2);
            WbDivider(row, StockRule);

            var pick = Ui.Size(Ui.Button(row, "", () => select(id), 17, Color.clear), 0, StockRowHeight, 1);
            pick.name = "StockExpand_" + id;
            pick.targetGraphic = bg;
            var colors = pick.colors;
            colors.highlightedColor = new Color(.98f, .97f, .94f);
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.94f, .90f, .81f);
            colors.fadeDuration = .07f;
            pick.colors = colors;
            var quotes = Ui.Rect(pick.transform, "StockQuoteCells").Fill();
            Button watch = null;
            watch = Ui.Button(quotes, S.StockWatched(id) ? "★" : "☆", () =>
            {
                S.ToggleStockWatch(id);
                if (_stockWatchOnly) w.Rebuild();
                else refresh();
            }, 23, Color.clear);
            Place(watch, 0, 3, 42, 42);
            watch.GetComponentInChildren<Text>().rectTransform.Anchor(0, 0, 1, 1, 1, 7, 1, 0);
            watch.Tip(() => S.StockWatched(id) ? "移出自选" : "加入自选");
            string title = StockTitle(id), industry = S.StockDefinition(id)?.Industry ?? "指数";
            bool capitalTarget = S.DistrictCapitalActive && S.IsCapitalStakeCompany(id);
            StockLabel(quotes, title, 20, Ui.ChromeInk, 52, 4, 174, 29, bold: true);
            StockLabel(quotes, capitalTarget ? "主线目标" : industry, 16,
                capitalTarget ? Ui.ChromeGold : Ui.ChromeDim, 52, 26, 174, 26);
            pick.Tip(title + " · " + industry);
            var spark = Ui.Rect(quotes, "StockTrend_" + id);
            Place(spark, 229, 11, 78, 26);
            spark.gameObject.AddComponent<StockPriceGraphic>().InitializeCompact(StockQuotesInRange(id, 7));
            StockLabel(quotes, StockMoney(S.CityInvestmentPrice(id)), 20, Ui.ChromeInk, 310, 0, 96, StockRowHeight, TextAnchor.MiddleRight, true);
            double change = S.StockDayChange(id);
            StockChangeBadge(quotes, change, 421, 10, 99, 32)
                .Tip(() => "较上一交易日收盘价 · " + StockMoney(Money.FromCents(S.StockPreviousClose(id))));
            long founder = !shortMode ? S.CompanyFounderHolding(S.ListedCompanyOf(id)) : 0;
            bool owned = held + founder != 0;
            var holding = StockLabel(quotes, owned ? (held + founder).ToString("N0") : "", 18, Ui.ChromeInk, 523, 0, 92, StockRowHeight, TextAnchor.MiddleCenter);
            if (founder > 0) holding.Tip($"创始持股 {founder:N0} 股 · 可交易持股 {held:N0} 股。加减与成本价按可交易持仓计算。");
            StockLabel(quotes, !owned ? "" : shortMode || id == "hardware" ? "—" : StockRatioText(S.StockOwnershipRatio(id)), 18,
                Ui.ChromeInk, 613, 0, 80, StockRowHeight, TextAnchor.MiddleCenter);
            StockLabel(quotes, owned ? cost : "", 18, Ui.ChromeInk, 692, 0, 53, StockRowHeight, TextAnchor.MiddleRight);
            var draftRow = Ui.Row(row, StockRowHeight, 4); Ui.Size(draftRow, StockDraftWidth, StockRowHeight);
            draftRow.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            var minus = Ui.Size(Ui.Button(draftRow, "−", () => StepStockDraft(id, shortMode, -1, refresh), 24), 40, 38);
            minus.name = "StockDraftMinus_" + id;
            var box = Ui.Panel(draftRow, "StockDraftBox", Ui.ChromeButton); Ui.Size(box, StockDraftQuantityWidth, 38);
            box.raycastTarget = false;
            const int quantityFontSize = 19, quantityPadding = 3;
            var pending = Ui.Label(box.transform, "—", quantityFontSize, TextAnchor.MiddleCenter, Ui.Dim);
            pending.horizontalOverflow = HorizontalWrapMode.Overflow;
            pending.rectTransform.Anchor(0, 0, 1, 1, quantityPadding, 6, quantityPadding, 0);
            pending.name = "StockDraft_" + id;
            var plus = Ui.Size(Ui.Button(draftRow, "+", () => StepStockDraft(id, shortMode, 1, refresh), 24), 40, 38);
            StockExchangeLayout.Button(minus, Plate.Key);
            StockExchangeLayout.Button(plus, Plate.Key);
            plus.name = "StockDraftPlus_" + id;
            foreach (var button in new[] { plus, minus })
            { var repeat = button.GetComponent<HoldRepeat>(); repeat.Owner = w; repeat.Key = (shortMode ? "short/" : "spot/") + button.name; }
            plus.Tip(() => $"每次增加 {StockStep:N0} 股"); minus.Tip(() => $"每次减少 {StockStep:N0} 股");
            var more = Ui.Size(Ui.Button(draftRow, "…", () => OpenStockOrderTools(w, id, shortMode), 19), 40, 38);
            more.name = "StockDraftMore_" + id;
            StockExchangeLayout.Button(more, Plate.Key);
            return () =>
            {
                bool selected = _stockExpanded == id;
                bg.color = selected ? StockSelectedRow : StockPane;
                var watched = S.StockWatched(id);
                var star = watch.GetComponentInChildren<Text>();
                star.text = watched ? "★" : "☆";
                star.color = watched ? Ui.ChromeGold : Ui.ChromeDim;
                rail.enabled = selected;
                var draft = StockDraft(shortMode);
                long units = draft.TryGetValue(id, out long value) ? value : 0;
                string quantity = units == 0 ? "—" : (units > 0 ? "+" : "−") + Math.Abs(units).ToString("N0");
                if (pending.text != quantity)
                {
                    pending.text = quantity;
                    pending.fontStyle = units == 0 ? FontStyle.Normal : FontStyle.Bold;
                    pending.fontSize = quantityFontSize;
                    while (pending.fontSize > Ui.MinimumTextSize && pending.preferredWidth > StockDraftQuantityWidth - 2 * quantityPadding)
                        pending.fontSize--;
                }
                pending.color = units == 0 ? Ui.ChromeDim : Ui.ChromeGold;
                SurfaceImage(box, units == 0 ? Plate.Quantity : Plate.QuantityActive);
                plus.interactable = units < 0 || CanOpenStockPosition(id, shortMode) && units < GameSession.StockOrderLimit;
                minus.interactable = units > -Math.Min(held, GameSession.StockOrderLimit);
                if (guideBuyLimit > 0)
                {
                    bool guidePlus = draft.Count == 0 && StockStep <= guideBuyLimit;
                    Ui.SetButtonFill(plus, guidePlus ? Ui.ButtonHot : Ui.ButtonBg);
                    StockExchangeLayout.Button(plus, guidePlus ? Plate.Execute : Plate.Key);
                }
            };
        }

        private RectTransform BuildStockDetails(Window w, Transform parent, string id, bool shortMode, Action redraw)
        {
            var company = S.StockDefinition(id);
            var stock = S.StockState(id);
            var card = Ui.Rect(parent, "StockDetails_" + id).Fill();
            bool retired = stock?.Delisted == true;
            bool profile = company != null && (_stockCompanyDetails || retired);
            string blocker = retired ? "股票已退市" : S.CompanyGovernanceGate;
            var allExecutions = S.StockExecutions(id, 0, shortMode);
            if (company != null)
            {
                foreach (bool showCompany in retired ? new[] { true } : new[] { false, true })
                {
                    bool chosen = showCompany, active = chosen == profile;
                    StockButton(card, chosen ? "公司资料" : "行情与交易", () =>
                    {
                        if (_stockCompanyDetails == chosen) return;
                        _stockCompanyDetails = chosen;
                        redraw();
                    }, 20, Ui.SelectedButton(active), active ? Plate.Selected : Plate.Paper,
                        chosen ? 180 : 15, 11, chosen ? 144 : 156, 44);
                }
                var governance = StockButton(card, "公司详情", () => OpenCompanyGovernance(id, w),
                    18, Ui.ChromeButton, Plate.History, 332, 11, 159, 44, blocker == null);
                governance.Tip(GameText.Translate(blocker));
                governance.name = "StockGovernance_" + id;
                if (blocker != null)
                {
                    var shackle = StockPanel(governance.transform, "LockShackle", Ui.HudDisabledFill, Ui.ChromeDim);
                    Place(shackle, 31, 10, 10, 11);
                    var body = Ui.Panel(governance.transform, "LockBody", Ui.ChromeDim);
                    Ui.Round(body);
                    Place(body, 28, 18, 16, 13);
                    shackle.GetComponent<Image>().raycastTarget = body.raycastTarget = false;
                    governance.GetComponentInChildren<Text>().rectTransform.Anchor(0, 0, 1, 1, 44, 2, 5, 3);
                }
            }
            var line = Ui.Panel(card, "DetailRule", StockRule);
            Place(line, 15, 64, 616, 1);
            line.raycastTarget = false;
            StockLabel(card, company?.Name ?? StockTitle(id), 36, Ui.ChromeInk, 22, 72, 332, 53, bold: true);
            bool capitalTarget = S.DistrictCapitalActive && S.IsCapitalStakeCompany(id);
            StockLabel(card, company?.Industry ?? "指数", 21, Ui.ChromeDim, 22, 122, capitalTarget ? 156 : 315, 36);
            if (capitalTarget)
                StockLabel(card, "主线目标", 19, Ui.ChromeGold, 182, 122, 150, 36, bold: true);
            StockChangeBadge(card, S.StockDayChange(id), 359, 100, 116, 35, hero: true);
            StockLabel(card, StockMoney(S.CityInvestmentPrice(id)), 40, Ui.ChromeInk, 482, 85, 147, 61, TextAnchor.MiddleRight, true);
            string revenue = stock?.YesterdayRevenueCents > 0 ? Money.FromCents(stock.YesterdayRevenueCents).ToString() : "—";
            if (profile)
            {
                var info = Ui.Rect(card, "StockCompanyProfile");
                Place(info, 15, 170, 617, 458);
                Ui.VList(info, 9, 5);
                if (GameSession.ListedSecurityCode(id) is string code)
                    StockText(info, GameText.Format("证券代码 {0}", code), 16, Ui.ChromeDim);
                string description = id == "city_motor" || id.StartsWith("city_motor:", StringComparison.Ordinal)
                    ? "经营湖岸汽车城，收入来自新车、二手车和整备服务。"
                    : id == "rival_pc" || id.StartsWith("rival_pc:", StringComparison.Ordinal)
                        ? "在旧塔销售电脑配件，和附近电脑店争取同一批顾客。"
                        : company.Description;
                StockText(info, description, 18, Ui.ChromeDim);
                var fundamentals = Ui.Row(info, 68, 7);
                StockMetric(fundamentals, "昨日营收", revenue);
                StockMetric(fundamentals, "最近每股分红", Money.FromCents(stock?.LastDividendCents ?? 0).ToString());
                StockMetric(fundamentals, "我的持股比例", StockRatioText(S.StockOwnershipRatio(id)));
                if (S.ListedOutletStatus(id, GameText.Render) is string status)
                    StockText(info, status, 18, Ui.ChromeGold);
                string outletReport = S.ListedOutletReport(id, GameText.Render);
                string outlook = outletReport ?? S.StockRetailInfluenceSummary(id);
                if (outlook == null && !retired && stock?.CompanyOperatingValueCents > 0) outlook = stock.LastReason;
                if (outlook != null) StockText(info, outlook, 17, Ui.ChromeDim);
                var business = S.StockBusinessPlace(id);
                if (business != null)
                    Ui.Size(Ui.Button(info, GameText.Format("前往 {0}", LocalizedPlaceTitle(business.Id)),
                        () => { CloseAllWindows(); _ctrl.GoToPlace(business); }, 17), -1, 40);
                if (!retired) BuildStockShareOverview(info, id, blocker);
            }
            else
            {
                long units = StockHeld(id, shortMode);
                long basis = shortMode ? stock?.ShortBasisCents ?? 0 : S.CityInvestmentCost(id).Cents;
                double? cost = units > 0 ? basis / (double)units : (double?)null;
                var executions = S.StockExecutions(id, StockRangeStart(7), shortMode);
                long targetShares = 0;
                string milestone = shortMode || retired ? null : S.NextHoldingStep(id, out targetShares);
                int reserve = shortMode && units > 0 ? 45 : milestone != null ? (targetShares > 0 ? 59 : 34) : 0;
                var chart = StockPanel(card, "StockChartCard", StockPane, StockRule);
                Place(chart, 14, 170, 617, 381 - reserve);
                Surface(chart, Plate.Plot);
                StockLabel(chart, "近 7 日", 21, Ui.ChromeInk, 15, 5, 106, 44, bold: true);
                if (S.HeardStockPrice(id) is string rumor)
                    FitText(StockLabel(chart, "传闻 · " + rumor, 16, Ui.ChromeDim, 123, 5, 311, 44), 13, 16);
                foreach (bool candles in new[] { false, true })
                {
                    bool chosen = candles, active = _stockCandles == candles;
                    StockButton(chart, chosen ? "K 线" : "折线", () =>
                    {
                        if (_stockCandles == chosen) return;
                        _stockCandles = chosen;
                        redraw();
                    }, 18, active ? Ui.ButtonBg : Ui.ChromeButton, active ? Plate.Paper : Plate.History,
                        chosen ? 528 : 444, 9, chosen ? 85 : 81, 38);
                }
                var topLine = Ui.Panel(chart, "PlotRule", StockRule);
                Place(topLine, 15, 57, 588, 1);
                topLine.raycastTarget = false;
                var graph = Ui.Rect(chart, "StockPriceLine");
                Place(graph, 0, 58, 617, 318 - reserve);
                graph.gameObject.AddComponent<StockPriceGraphic>().Initialize(StockQuotesInRange(id, 7), cost, _stockCandles, executions, shaded: true);
                var profit = Money.FromCents(shortMode ? basis - S.CityInvestmentPrice(id).Cents * units : S.CityInvestmentPrice(id).Cents * units - basis);
                var figures = Ui.Row(card, 66, 10);
                Place(figures, 18, 563 - reserve, 613, 66);
                StockMetric(figures, shortMode ? "借股金额" : "持仓成本", units > 0 ? Money.FromCents(basis).ToString() : "—");
                StockMetric(figures, "浮动盈亏", units > 0 ? profit.ToString() : "—",
                    units == 0 ? Ui.ChromeInk : profit.IsNegative ? Ui.ChromeWarn : Ui.ChromeGood);
                if (company != null) StockMetric(figures, "昨日营收", revenue);
                if (milestone != null)
                {
                    if (targetShares > 0)
                    {
                        var track = Ui.Meter(card,"HoldingProgress",Ui.ChromeGold,out var progress);
                        Place(track,20,582,482,12);
                        progress.rectTransform.Anchor(0,0,Mathf.Clamp01(units/(float)targetShares),1);
                        FitText(StockLabel(card,$"{units:N0} / {targetShares:N0} 股",16,Ui.ChromeInk,505,571,123,30,
                            TextAnchor.MiddleRight),13,16);
                    }
                    bool introduced = !string.IsNullOrEmpty(stock?.ShareholderContact);
                    long gap = (introduced ? GameSession.ReferralShares : GameSession.IntroductionShares) - units;
                    bool fill = gap > 0 && stock != null && !stock.ShareholderReferralMade
                        && (!introduced || S.IncomingInvitations != InvitationMode.DoNotDisturb)
                        && !_stockSpotDraft.ContainsKey(id) && S.StockMaximumBuyQuantity(id) >= gap;
                    FitText(StockLabel(card, GameText.Translate(milestone), 17, Ui.ChromeGold, 20, 599, fill ? 464 : 608, 36), 14, 17);
                    if (fill) StockButton(card, $"试填 {gap} 股", () =>
                    {
                        if (_stockSpotDraft.ContainsKey(id) || S.StockMaximumBuyQuantity(id) < gap) return;
                        SetStockDraft(id, false, gap);
                        w.Rebuild();
                    }, 16, Ui.ButtonBg, Plate.Paper, 489, 597, 140, 38).name = "StockIntroDraft";
                }
                else if (reserve != 0)
                {
                    StockLabel(card, "担保比例 " + S.StockMarginRatio(id).ToString("P0") + " · 冻结 " + Money.FromCents(stock.ShortCollateralCents),
                        17, S.StockMarginRatio(id) < 1.5 ? Ui.ChromeWarn : Ui.ChromeDim, 20, 589, 413, 37);
                    StockButton(card, "补充保证金", () => OpenStockMargin(w, id), 17, Ui.ButtonBg, Plate.Paper, 457, 589, 171, 38);
                }
            }
            var history = StockButton(card, "成交明细 ›", () => OpenStockTradeHistory(id, allExecutions),
                20, Ui.ChromeButton, Plate.History, 16, 643, 616, 49);
            history.name = "StockTradeHistory_" + id;
            return card;
        }

        private static void StockMetric(Transform parent, string caption, string value, Color? ink = null)
        {
            var card = StockPanel(parent, "Strip_" + caption, Ui.ChromeButton, StockRule);
            Surface(card, Plate.Plot);
            Ui.Size(card, 0, 65, 1);
            Ui.VList(card, 0, 6);
            Ui.Size(Ui.Label(card, GameText.Translate(caption), Ui.SecondaryTextSize, color: Ui.ChromeDim), -1, 22);
            Ui.Size(StockFit(Bold(Ui.Label(card, value, 24, color: ink ?? Ui.ChromeInk)), Ui.CompactButtonTextSize), -1, 30);
        }

        private void BuildStockShareOverview(Transform parent, string id, string blocker)
        {
            var g = S.GovernanceOf(id);
            if (g == null) return;
            var overview = StockPanel(parent, "StockOwnershipOverview", StockPane, StockRule);
            Ui.VList(overview, 7, 10);
            Line(overview, "股权概览", 19, Ui.ChromeGold);
            if (S.NextHoldingStep(id) is string step) StockText(overview, step, 16, Ui.ChromeGold);
            WbStat(overview, "总股本", $"{g.TotalShares:N0} 股");
            var largest = g.Holders.Where(holder => holder.OwnerId != GameSession.PublicShareholderId)
                .OrderByDescending(holder => holder.Shares).FirstOrDefault();
            var cap = Ui.Size(Ui.Rect(overview,"StockOwnershipBar"),-1,16);
            float cursor = 0;
            void Stake(string label, double ratio, Color tint, string name = "")
            {
                float end = Mathf.Clamp01(cursor + (float)ratio);
                var slice = Ui.Panel(cap,"Holding",tint);
                slice.raycastTarget = false;
                slice.rectTransform.Anchor(cursor,0,end,1);
                cursor = end;
                var value = WbStat(overview, label, name + StockRatioText(ratio));
                var key = Ui.Size(Ui.Rect(value.transform.parent,"StakeKey"),16,16);
                key.SetAsFirstSibling();
                Ui.Panel(key,"Color",tint).rectTransform.Anchor(0,.5f,1,.5f,0,-8,0,-8);
            }
            if (largest != null && largest.Shares > 0)
                Stake("最大具名股东", S.ShareholderRatio(g,largest.OwnerId), Ui.ChromeGold, S.ShareholderName(largest.OwnerId) + " · ");
            Stake("公众股东", S.ShareholderRatio(g,GameSession.PublicShareholderId), Ui.ChromeGood);
            long others = g.Holders.Where(h => h != largest && h.OwnerId != GameSession.PublicShareholderId).Sum(h => h.Shares);
            if (others > 0 && g.TotalShares > 0) Stake("其他股东", others / (double)g.TotalShares, Ui.ChromeEdge);
            if (blocker != null) StockText(parent, blocker, 15, Ui.Dim);
        }

        private void BuildStockChartModes(Transform parent, string caption, Action redraw)
        {
            var switches = Ui.Row(parent, 46, 4);
            switches.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            switches.gameObject.AddComponent<Image>().color = StockPane;
            WbDivider(switches, StockRule);
            StockFlex(Bold(Ui.Label(switches, caption, 16)), 34);
            foreach (bool candles in new[] { false, true })
            {
                bool chosen = candles;
                Ui.Size(Ui.Button(switches, chosen ? "K 线" : "折线", () =>
                {
                    if (_stockCandles == chosen) return;
                    _stockCandles = chosen;
                    redraw();
                }, 17, chosen == _stockCandles ? Ui.ButtonBg : Ui.ChromeButton), 84, 38);
            }
        }

        private void OpenStockTradeHistory(string id, StockExecution[] executions)
        {
            OpenWindow("成交明细 · " + StockTitle(id), 680, 520, w =>
            {
                if (executions.Length == 0) StockText(w.Content, "暂无成交记录。", 17, Ui.Dim);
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

        private void BuildStockNews(Window w, Transform root)
        {
            var split = Ui.Row(root, -1, 10);
            Ui.Size(split).GetComponent<LayoutElement>().flexibleHeight = 1;
            var inbox = StockPanel(split, "StockNewsList", StockPane, Ui.ChromeEdge);
            var detail = StockPanel(split, "StockNewsArticle", StockPane, Ui.ChromeEdge);
            Ui.Size(inbox, 0, -1, 1);
            Ui.Size(detail, 0, -1, 1.15f);
            Ui.VList(inbox, 7, 10);
            Ui.VList(detail, 7, 10);
            var news = S.StockNewsItems.Reverse().ToArray();
            var filters = new[] { (string)null }.Concat(news.Select(item => item.StockId)
                .Where(id => !string.IsNullOrEmpty(id)).Distinct()).ToArray();
            int filter = Mathf.Max(0, Array.IndexOf(filters, _stockNewsFilter));
            var heading = Ui.Row(inbox, 42, 6);
            StockFlex(Bold(Ui.Label(heading, GameText.Translate("市场新闻"), 21)), 42);
            if (filters.Length > 1)
                Ui.Size(Ui.Choice(heading, filters.Select(id => id == null ? GameText.Translate("全部股票") : StockTitle(id)), filter,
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
                var read = Ui.Size(Ui.Button(list, $"<b>{GameSession.ListedNewsTitle(item, StockTitle(item.StockId), GameText.Render)}</b>\n<size=15>{LocalizedStockTimestamp(new GameTimestamp(item.Minute))}</size>", () =>
                {
                    if (_stockSelectedNews == item) return;
                    _stockSelectedNews = item;
                    w.Rebuild();
                }, 17, _stockSelectedNews == item ? StockSelectedRow : StockPane), -1, 54);
                read.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
                WbDivider(read.image.rectTransform, StockRule);
            }
            var article = _stockSelectedNews;
            Line(detail, GameSession.ListedNewsTitle(article, StockTitle(article.StockId), GameText.Render), 22, Ui.Accent);
            StockText(detail, LocalizedStockTimestamp(new GameTimestamp(article.Minute)), 15, Ui.Dim);
            if (article.ForecastDirection != 0)
                BuildEventCg(detail, new EventCgFrame(article.ForecastDirection > 0 ? "event_stock_surge" : "event_stock_crash"), 200);
            StockText(detail, S.ListedNewsBody(article, GameText.Render, id => LocalizedPlaceTitle(id)), 17);
            if (string.IsNullOrEmpty(article.StockId)) return;
            var ticker = Ui.Row(detail, 42, 8);
            ticker.gameObject.AddComponent<Image>().color = Ui.ChromeButton;
            ticker.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(8, 6, 0, 0);
            string id = article.StockId;
            StockFlex(Ui.Label(ticker, $"{StockTitle(id)}　{S.CityInvestmentPrice(id)}　{StockMoveText(S.StockDayChange(id))}", 16), 42);
            Ui.Size(Ui.Button(ticker, GameText.Translate(S.StockRetired(id) ? "查看退市记录" : "查看该股行情"), () =>
            {
                _stockPage = StockPage.Exchange;
                _stockShortMode = _stockWatchOnly = _stockCompanyDetails = false;
                _stockExpanded = id;
                _stockTradeFeedback = null;
                w.Rebuild();
                RevealStock(w, id);
            }, 16), 133, 34);
        }

        internal void ShowStockCycleEffect(int direction)
        {
            if (!CanAnimateUi) return;
            Color tint = direction > 0 ? new Color32(61, 159, 121, 255) : new Color32(171, 65, 57, 255);
            var effect = Ui.Panel(_tipCanvas.transform, "StockCycleEffect", tint);
            effect.rectTransform.Fill();
            effect.raycastTarget = false;
            var opacity = effect.gameObject.AddComponent<CanvasGroup>();
            opacity.blocksRaycasts = opacity.interactable = false;
            AddEdge(0);
            AddEdge(1);
            UiFx.Run(effect, 1.8f, progress => opacity.alpha = .13f * Mathf.Sin(progress * Mathf.PI),
                done: () => Kill.It(effect.gameObject));

            void AddEdge(float y)
            {
                var edge = Ui.Panel(effect.transform, "StockCycleEdge", tint);
                edge.raycastTarget = false;
                edge.rectTransform.Anchor(0, y, 1, y, 0, y == 0 ? 0 : -6, 0, y == 0 ? -6 : 0);
            }
        }
    }
}
