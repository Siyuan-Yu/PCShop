using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using UnityEngine;
using UnityEngine.UI;
using static PCShopSell.Game.UI.StockExchangeLayout;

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
        private const int StockRowHeight = 51, StockColumnGap = 4;
        private const int StockDraftWidth = 221;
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
            _stockWindow = OpenWindow("证券", 0, 0, BuildStockWorkspace, scrollContent: false, showTitleBar: false, fullScreen: true);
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
            _stockWindow = OpenWindow("银行 · 证券交易", 0, 0, BuildStockWorkspace, scrollContent: false, showTitleBar: false, fullScreen: true);
            _stockWindow.OnClosed = () =>
            {
                ResetStockOrderDrafts();
                _stockAtBank = false;
                if (_workbenchTab == 2) _homeWorkbench?.RequestRebuild();
            };
        }

        private string StockTitle(string id) => id == "hardware" ? "硬件景气指数" : S.StockDefinition(id)?.Name ?? id;
        private static Text StockText(Transform parent, string text, int font = 16, Color? color = null) => Para(parent, text, font, color);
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
            var label = Ui.Label(parent, text, font, align, ink);
            if (bold) label.fontStyle = FontStyle.Bold;
            StockFit(label, Mathf.Min(font, 15));
            Place(label, x, y - 4, width, height);
            return label;
        }

        private static Button StockButton(Transform parent, string label, Action click, int font, Color fill,
            Plate plate, float x, float y, float width, float height, bool enabled = true)
        {
            var button = Ui.Button(parent, label, click, font, fill, enabled);
            StockExchangeLayout.Button(button, plate);
            Place(button, x, y, width, height);
            return button;
        }

        private static string StockMoney(Money amount) => (amount.Cents / 100m).ToString("¥#,0.00;−¥#,0.00;¥0.00", CultureInfo.InvariantCulture);

        private static void StockAccountValue(Transform strip, string title, Money amount, Color ink,
            int x, int labelWidth, int valueWidth, bool cash = false)
        {
            StockLabel(strip, title, 20, Ui.TextColor, x, 0, labelWidth, 48);
            var value = StockLabel(strip, StockMoney(amount), cash ? 28 : 24, ink, x + labelWidth + 6, 0,
                valueWidth, 48, bold: true);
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
                back.Tip(atBank ? "返回银行" : "返回手机");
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
                var ranks = S.CityEquities.OrderBy(e => S.StockDayChange(e.Id)).ToArray();
                if (ranks.Length == 0) return S.StockTradingStatus;
                string high = ranks.Last().Id, low = ranks.First().Id;
                return S.StockTradingStatus + "\n领涨  " + (S.StockDayChange(high) > 0 ? StockTitle(high) + " " + StockMoveText(S.StockDayChange(high)) : "—")
                    + "\n领跌  " + (S.StockDayChange(low) < 0 ? StockTitle(low) + " " + StockMoveText(S.StockDayChange(low)) : "—");
            });
            string next = S.StockNextQuote;
            int boundary = next.LastIndexOf(' ');
            string nextTime = boundary >= 0 ? next.Substring(boundary + 1) : next;
            var quote = S.StockQuotes("hardware").LastOrDefault();
            string latest = quote == null ? "暂无报价" : GameSession.ClockText((int)(quote.Minute % 1440)) + " 报价";
            var timing = StockLabel(bar, latest + " · 下次 " + nextTime, 16, Ui.ChromeInk, 1378, 5, 183, 53, TextAnchor.MiddleCenter);
            timing.Tip(() => "上次报价 " + StockQuoteTime + "\n下次报价 " + S.StockNextQuote);
            StockButton(bar, "?", OpenStockHelp, 19, Ui.ButtonBg, Plate.Paper, 1571, 16, 35, 33).Tip("交易规则");
            if (!_stockEmbedded)
            {
                w.TitleText = title;
                w.CloseButton = StockButton(bar, "×", w.Close, 25, Ui.ChromeButton, Plate.History, 1622, 12, 41, 41);
            }
            else StockButton(bar, "×", () => ReturnFromWorkbenchInvestment(w), 25, Ui.ChromeButton,
                Plate.History, 1622, 12, 41, 41).Tip("返回居家工作台");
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
                Para(w.Content, $"做空冻结自有保证金和卖出所得，每日借股费 {GameSession.StockBorrowDailyRate:P2}。担保比例降至 {GameSession.StockMaintenanceRatio:P0} 时自动平仓。", 17);
                Ui.Size(Ui.Button(w.Content, "账户与费用明细", OpenStockFees, 17), -1, 36);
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
                var quote = shownQuote = S.PreviewStockBatch(draft, shortMode, calculateReserve: false);
                net.text = StockSignedMoney(quote.Net);
                net.color = quote.Net.IsNegative ? Ui.ChromeWarn : quote.Net.IsPositive ? Ui.ChromeGood : Ui.ChromeInk;
                fees.text = "手续费  " + quote.Fees;
                bool ready = quote.Blocker == null;
                string emptyStatus = candidate != null && guideStock == null
                    ? $"现金不足，最便宜的可交易股票 1 股需 {oneShareCost}（含手续费）"
                    : S.StockOpeningProgressBlocker(shortMode) ?? (S.StockMarketOpen ? "暂无待成交订单" : S.StockTradingStatus);
                status.text = _stockTradeFeedback ?? (draft.Count == 0 ? emptyStatus
                    : ready ? StockOrderSummary(draft, shortMode) : quote.Blocker);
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
            StockLabel(table, count + " 只股票", 18, Ui.ChromeDim, 79, 6, 166, 44);
            foreach (bool mode in new[] { false, true })
            {
                bool chosen = mode;
                bool active = mode == shortMode;
                bool enabled = !mode || S.StockOpeningProgressBlocker(true) == null || shortMode || S.CityEquities.Any(c => StockHeld(c.Id, true) > 0);
                var button = StockButton(table, mode ? "做空" : "普通买卖", () =>
                {
                    if (_stockShortMode == chosen) return;
                    _stockShortMode = chosen;
                    _stockTradeFeedback = null;
                    w.Rebuild();
                }, 17, Ui.SelectedButton(active), active ? Plate.Selected : Plate.Paper,
                    mode ? 760 : 637, 9, mode ? 97 : 114, 40, enabled);
                if (!enabled) button.Tip(() => S.StockOpeningProgressBlocker(true));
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
                var button = Ui.Button(heading, _stockSort == column ? title + " ▾" : title, () => Sort(column), 17, Color.clear);
                Place(button, x, 0, width, 46);
                button.GetComponentInChildren<Text>().rectTransform.Anchor(0, 0, 1, 1, 1, 6, 1, 0);
            }
            SortButton("股价", 1, 326, 94);
            SortButton("今日涨跌", 2, 420, 98);
            StockLabel(heading, shortMode ? "做空股数" : "我的持股", 17, Ui.ChromeInk, 523, 0, 85, 46, TextAnchor.MiddleCenter);
            StockLabel(heading, "持股比例", 17, Ui.ChromeInk, 612, 0, 84, 46, TextAnchor.MiddleCenter);
            StockLabel(heading, shortMode ? "开仓均价" : "成本价", 17, Ui.ChromeInk, 698, 0, 73, 46, TextAnchor.MiddleCenter);
            StockLabel(heading, "待成交", 17, Ui.ChromeInk, 784, 0, 73, 46, TextAnchor.MiddleCenter);
            string StepLabel() => "×" + StockStep + " 股";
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
            StockLabel(quotes, title, 20, Ui.ChromeInk, 52, 4, 174, 29, bold: true);
            StockLabel(quotes, industry, 16, Ui.ChromeDim, 52, 28, 174, 22);
            pick.Tip(title + " · " + industry);
            var spark = Ui.Rect(quotes, "StockTrend_" + id);
            Place(spark, 229, 11, 78, 26);
            spark.gameObject.AddComponent<StockPriceGraphic>().InitializeCompact(StockQuotesInRange(id, 7));
            StockLabel(quotes, StockMoney(S.CityInvestmentPrice(id)), 20, Ui.ChromeInk, 310, 0, 96, StockRowHeight, TextAnchor.MiddleRight, true);
            double change = S.StockDayChange(id);
            StockChangeBadge(quotes, change, 421, 10, 99, 32)
                .Tip(() => "较上一交易日收盘价 · " + StockMoney(Money.FromCents(S.StockPreviousClose(id))));
            long founder = !shortMode ? S.CompanyFounderHolding(S.ListedCompanyOf(id)) : 0;
            var holding = StockLabel(quotes, (held + founder).ToString("N0"), 18, Ui.ChromeInk, 523, 0, 92, StockRowHeight, TextAnchor.MiddleCenter);
            if (founder > 0) holding.Tip($"创始持股 {founder:N0} 股 · 可交易持股 {held:N0} 股。加减与成本价按可交易持仓计算。");
            StockLabel(quotes, shortMode || id == "hardware" ? "—" : StockRatioText(S.StockOwnershipRatio(id)), 18,
                Ui.ChromeInk, 613, 0, 80, StockRowHeight, TextAnchor.MiddleCenter);
            StockLabel(quotes, cost, 18, Ui.ChromeInk, 692, 0, 53, StockRowHeight, TextAnchor.MiddleRight);
            var draftRow = Ui.Row(row, StockRowHeight, 6); Ui.Size(draftRow, StockDraftWidth, StockRowHeight);
            draftRow.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            var minus = Ui.Size(Ui.Button(draftRow, "−", () => StepStockDraft(id, shortMode, -1, refresh), 24), 41, 38);
            minus.name = "StockDraftMinus_" + id;
            var box = Ui.Panel(draftRow, "StockDraftBox", Ui.ChromeButton); Ui.Size(box, 66, 38);
            box.raycastTarget = false;
            var pending = Ui.Label(box.transform, "—", 19, TextAnchor.MiddleCenter, Ui.Dim);
            pending.rectTransform.Anchor(0, 0, 1, 1, 0, 6, 0, 0);
            pending.name = "StockDraft_" + id;
            var plus = Ui.Size(Ui.Button(draftRow, "+", () => StepStockDraft(id, shortMode, 1, refresh), 24), 44, 38);
            StockExchangeLayout.Button(minus, Plate.Key);
            StockExchangeLayout.Button(plus, Plate.Key);
            plus.name = "StockDraftPlus_" + id;
            foreach (var button in new[] { plus, minus })
            { var repeat = button.GetComponent<HoldRepeat>(); repeat.Owner = w; repeat.Key = (shortMode ? "short/" : "spot/") + button.name; }
            plus.Tip(() => $"每次增加 {StockStep:N0} 股"); minus.Tip(() => $"每次减少 {StockStep:N0} 股");
            var more = Ui.Size(Ui.Button(draftRow, "…", () => OpenStockOrderTools(w, id, shortMode), 19), 44, 38);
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
                pending.text = units == 0 ? "—" : (units > 0 ? "+" : "−") + Math.Abs(units).ToString("N0");
                pending.color = units == 0 ? Ui.ChromeDim : Ui.ChromeGold; pending.fontStyle = units == 0 ? FontStyle.Normal : FontStyle.Bold;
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
            bool profile = company != null && _stockCompanyDetails;
            string blocker = S.CompanyGovernanceGate;
            var allExecutions = S.StockExecutions(id, 0, shortMode);
            if (company != null)
            {
                foreach (bool showCompany in new[] { false, true })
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
                var governance = StockButton(card, "股权与治理", () => OpenCompanyGovernance(id, w),
                    18, Ui.ChromeButton, Plate.History, 332, 11, 159, 44, blocker == null);
                governance.Tip(blocker);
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
            StockLabel(card, company?.Industry ?? "指数", 21, Ui.ChromeDim, 22, 122, 315, 36);
            StockChangeBadge(card, S.StockDayChange(id), 359, 100, 116, 35, hero: true);
            StockLabel(card, StockMoney(S.CityInvestmentPrice(id)), 40, Ui.ChromeInk, 482, 85, 147, 61, TextAnchor.MiddleRight, true);
            string revenue = stock?.YesterdayRevenueCents > 0 ? Money.FromCents(stock.YesterdayRevenueCents).ToString() : "—";
            if (profile)
            {
                var info = Ui.Rect(card, "StockCompanyProfile");
                Place(info, 15, 170, 617, 458);
                Ui.VList(info, 9, 5);
                StockText(info, company.Description, 18, Ui.ChromeDim);
                var fundamentals = Ui.Row(info, 68, 7);
                StockMetric(fundamentals, "昨日营收", revenue);
                StockMetric(fundamentals, "最近每股分红", Money.FromCents(stock?.LastDividendCents ?? 0).ToString());
                StockMetric(fundamentals, "我的持股比例", StockRatioText(S.StockOwnershipRatio(id)));
                BuildStockShareOverview(info, id, blocker);
            }
            else
            {
                long units = StockHeld(id, shortMode);
                long basis = shortMode ? stock?.ShortBasisCents ?? 0 : S.CityInvestmentCost(id).Cents;
                double? cost = units > 0 ? basis / (double)units : (double?)null;
                var executions = S.StockExecutions(id, StockRangeStart(7), shortMode);
                int reserve = shortMode && units > 0 ? 45 : 0;
                var chart = StockPanel(card, "StockChartCard", StockPane, StockRule);
                Place(chart, 14, 170, 617, 381 - reserve);
                Surface(chart, Plate.Plot);
                StockLabel(chart, "近 7 日", 21, Ui.ChromeInk, 15, 5, 130, 44, bold: true);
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
                if (reserve != 0)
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
            Ui.VList(card, 0, 9);
            Ui.Size(Ui.Label(card, caption, 18, color: Ui.ChromeDim), -1, 22);
            Ui.Size(StockFit(Bold(Ui.Label(card, value, 24, color: ink ?? Ui.ChromeInk)), 14), -1, 29);
        }

        private void BuildStockShareOverview(Transform parent, string id, string blocker)
        {
            var g = S.GovernanceOf(id);
            if (g == null) return;
            var overview = StockPanel(parent, "StockOwnershipOverview", StockPane, StockRule);
            Ui.VList(overview, 7, 10);
            Line(overview, "股权概览", 19, Ui.ChromeGold);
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

        private void BuildStockCharts(Window w, Transform root)
        {
            var ids = StockIds;
            string id = ids.Contains(_stockExpanded) ? _stockExpanded : ids[0];
            var card = StockPanel(root, "StockCharts", StockPane, Ui.ChromeEdge);
            Ui.Size(card).GetComponent<LayoutElement>().flexibleHeight = 1;
            Ui.VList(card, 6, 9);
            var ranges = Ui.Row(card, 40, 6);
            StockFlex(Bold(Ui.Label(ranges, "股价走势", 22)), 40);
            if (!_stockCompareCharts)
                Ui.Size(Ui.Choice(ranges, ids.Select(StockTitle), Array.IndexOf(ids, id),
                    index => { _stockExpanded = ids[index]; w.Rebuild(); }), 238, 34);
            foreach (int days in new[] { 1, 7, 30 })
                Ui.Size(Ui.Button(ranges, days == 1 ? "今日" : $"近 {days} 日", () => { _stockChartDays = days; w.Rebuild(); },
                    16, Ui.SelectedButton(days == _stockChartDays)), 104, 34);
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
                    var plot = StockPanel(card, "StockChartSurface", StockPane, StockRule);
                    Ui.Size(plot).GetComponent<LayoutElement>().flexibleHeight = 1;
                    var graph = Ui.Rect(plot, "StockMarketChart").Fill();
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
            var colors = visible.Select(i => Color.Lerp(StockChartColors[i % StockChartColors.Length], Ui.ChromeInk, .32f)).ToArray();
            graph.gameObject.AddComponent<StockPriceGraphic>().Initialize(series, colors);
            if (series.All(quotes => quotes.Length == 0))
                StockText(body, series.Length == 0 ? "点左侧公司名称可显示曲线。" : "该时段暂无报价。", 15, Ui.Dim);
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
                }, 17, _stockSelectedNews == item ? StockSelectedRow : StockPane), -1, 54);
                read.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
                WbDivider(read.image.rectTransform, StockRule);
            }
            var article = _stockSelectedNews;
            Line(detail, article.Headline, 22, Ui.Accent);
            StockText(detail, new GameTimestamp(article.Minute).ToString(), 15, Ui.Dim);
            StockText(detail, article.Detail, 17);
            var ticker = Ui.Row(detail, 42, 8);
            ticker.gameObject.AddComponent<Image>().color = Ui.ChromeButton;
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
