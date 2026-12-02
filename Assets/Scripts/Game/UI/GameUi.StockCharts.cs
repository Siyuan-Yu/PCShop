using System.Linq;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private static readonly Color[] StockChartPalette =
        {
            ArtDirection.Hex("6EBDEB"), ArtDirection.Hex("B0DE80"), ArtDirection.Hex("B296E6"),
            ArtDirection.Hex("F5AA5A"), ArtDirection.Hex("EC78AA"), ArtDirection.Hex("7ED3C3"),
            ArtDirection.Hex("EAD076"), ArtDirection.Hex("8F9FEA"), ArtDirection.Hex("EF8C81"),
            ArtDirection.Hex("9DCCAB"), ArtDirection.Hex("DEADE7"), ArtDirection.Hex("B9ACA0")
        };

        private void ResetStockChartSelection()
        {
            _stockChartPercent = _stockChartCandles = false;
            _stockHiddenChartSeries.Clear();
            _stockHiddenChartSeries.Add("hardware");
        }

        private bool HasStockChartPosition(string id) => StockHeld(id, false) > 0 || StockHeld(id, true) > 0;

        private void BuildStockCharts(Window w, Transform root)
        {
            var all = StockIds.Select((id, index) => (id, tint: StockChartPalette[index % StockChartPalette.Length])).ToArray();
            var visible = all.Where(stock => !_stockHiddenChartSeries.Contains(stock.id)).ToArray();
            if (visible.Length != 1) _stockChartCandles = false;
            bool wipe = _stockChartWipe;
            _stockChartWipe = false;
            string range = _stockChartDays == 1 ? GameText.Translate("今日") : GameText.Format("近 {0} 日", _stockChartDays);

            var card = StockPanel(root, "StockCharts", StockPane, Ui.ChromeEdge);
            Ui.Size(card).GetComponent<LayoutElement>().flexibleHeight = 1;
            Ui.VList(card, 8, 10);
            var switches = Ui.Row(card, 42, 6);
            switches.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            StockFlex(Bold(Ui.Label(switches, GameText.Translate("全部股价走势"), 24, color: Ui.ChromeInk)), 40);
            AddSwitch("价格", !_stockChartPercent, 86, () => _stockChartPercent = false);
            AddSwitch("涨跌幅 %", _stockChartPercent, 112, () => _stockChartPercent = true);
            Ui.Size(Ui.Rect(switches, "RangeGap"), 18);
            foreach (int days in new[] { 1, 7, 30 })
                AddSwitch(days == 1 ? GameText.Translate("今日") : GameText.Format("近 {0} 日", days), _stockChartDays == days, 94, () => _stockChartDays = days);
            Ui.Size(Ui.Rect(switches, "StyleGap"), 18);
            AddSwitch("折线", !_stockChartCandles, 86, () => _stockChartCandles = false);
            var candles = AddSwitch("K 线", _stockChartCandles, 86, () => _stockChartCandles = true, visible.Length == 1);
            if (!candles.interactable) candles.Tip("只勾选一只股票时可看 K 线");
            string scale = _stockChartPercent ? "以起点为 0% 对比涨跌幅" : "纵轴为实际报价";
            Ui.Size(Ui.Label(card, GameText.Format("已叠加 {0} 只 · {1} · {2}", visible.Length, range, GameText.Translate(scale)), 18, color: Ui.ChromeDim), -1, 26);

            var split = Ui.Row(card, -1, 12);
            Ui.Size(split).GetComponent<LayoutElement>().flexibleHeight = 1;
            var plot = StockPanel(split, "StockChartSurface", Ui.ChromeWell, StockRule);
            StockFlex(plot, -1);
            var legend = StockPanel(split, "StockChartLegend", Ui.ChromeWell, StockRule);
            Ui.Size(legend, 380, -1, 0).GetComponent<LayoutElement>().minWidth = 380;
            BuildStockChartLegend(legend, all, Redraw);
            var data = visible.Select(stock =>
                new StockPriceGraphic.MarketSeries(StockTitle(stock.id), StockQuotesInRange(stock.id, _stockChartDays), stock.tint)).ToArray();
            if (data.All(series => series.Quotes.Length == 0))
                Ui.Label(plot, GameText.Translate(visible.Length == 0 ? "点右侧公司名称可显示曲线。" : "该时段暂无报价。"),
                    19, TextAnchor.MiddleCenter, Ui.ChromeDim).rectTransform.Fill();
            else
            {
                var graph = Ui.Rect(plot, "StockMarketChart").Fill().gameObject.AddComponent<StockPriceGraphic>();
                if (_stockChartCandles)
                    graph.Initialize(data[0].Quotes, null, true,
                        S.StockExecutions(visible[0].id, StockRangeStart(_stockChartDays), _stockShortMode), shaded: true, decorate: false);
                graph.InitializeMarket(data, _stockChartPercent, wipe);
            }

            var footer = Ui.Row(root, 48, 8);
            var layout = footer.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(12, 8, 0, 0);
            layout.childForceExpandHeight = false;
            footer.gameObject.AddComponent<Image>().color = Ui.Chrome;
            StockFlex(Ui.Label(footer, GameText.Format("悬停图表查看同一时刻各股报价 · 勾选右侧股票决定显示哪几条线 · 报价 {0}", StockQuoteTime),
                17, color: Ui.ChromeInk), 42);
            Ui.Size(Ui.Button(footer, GameText.Translate("回交易所"), () =>
            {
                string id = visible.Length > 0 ? visible[0].id : _stockExpanded ?? all[0].id;
                _stockPage = StockPage.Exchange;
                _stockExpanded = id;
                if (!S.StockWatched(id)) _stockWatchOnly = false;
                w.Rebuild();
                RevealStock(w, id);
            }, 17, Ui.ButtonSecondary), 180, 38);

            void Redraw()
            {
                var scroll = Ui.SaveScroll(root);
                Ui.Clear(root);
                BuildStockCharts(w, root);
                Ui.RestoreScroll((RectTransform)root, root, scroll);
            }

            Button AddSwitch(string title, bool active, float width, System.Action select, bool enabled = true) =>
                Ui.Size(Ui.Button(switches, GameText.Translate(title), () =>
                {
                    if (active) return;
                    select();
                    Redraw();
                }, 17, Ui.SelectedButton(active), enabled), width, 38);
        }

        private void BuildStockChartLegend(RectTransform legend, (string id, Color tint)[] all, System.Action redraw)
        {
            Ui.VList(legend, 3, 8);
            var tools = Ui.Row(legend, 38, 4);
            tools.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            StockFlex(Bold(Ui.Label(tools, GameText.Translate("显示"), 18, color: Ui.ChromeInk)), 36);
            var held = all.Where(stock => HasStockChartPosition(stock.id)).Select(stock => stock.id).ToHashSet();
            AddFilter("全选", 76, () => _stockHiddenChartSeries.Clear());
            AddFilter("清空", 84, () => _stockHiddenChartSeries.UnionWith(all.Select(stock => stock.id)));
            var onlyHeld = AddFilter("仅持仓", 132, () =>
            {
                if (held.Count == 0) return;
                _stockHiddenChartSeries.Clear();
                _stockHiddenChartSeries.UnionWith(all.Select(stock => stock.id).Where(id => !held.Contains(id)));
            }, held.Count > 0);
            if (held.Count == 0) onlyHeld.Tip("当前没有持仓");

            Transform list = all.Length > 12 ? StockScroll(legend, "StockChartLegendScroll") : legend;
            foreach (var stock in all)
            {
                string id = stock.id;
                bool shown = !_stockHiddenChartSeries.Contains(id);
                Color muted = Color.Lerp(Ui.ChromeDim, Ui.Dim, .42f);
                Color ink = shown ? Ui.ChromeInk : muted;
                var line = Ui.Size(Ui.Button(list, "", () =>
                {
                    if (!_stockHiddenChartSeries.Add(id)) _stockHiddenChartSeries.Remove(id);
                    redraw();
                }, 17, held.Contains(id) && shown ? StockSelectedRow : Ui.ChromeWell), -1, 44);
                line.name = "StockChartSeries_" + id;
                line.Tip(shown ? "隐藏曲线" : "显示曲线");
                var box = Ui.FlatPanel(line.transform, "Checkbox", shown ? Ui.ChromeGold : Ui.ChromeWell,
                    shown ? Ui.ChromeGold : muted);
                box.raycastTarget = false;
                box.rectTransform.Anchor(0, .5f, 0, .5f, 6, -8, -29, -15);
                var check = Ui.Label(box.transform, "✓", 18, TextAnchor.MiddleCenter, Ui.TextColor);
                check.rectTransform.Fill();
                check.gameObject.SetActive(shown);
                var stripe = Ui.Panel(line.transform, "SeriesColor", shown ? stock.tint : Ui.Dim);
                stripe.rectTransform.Anchor(0, 0, 1, 0, 6, 2, 6, -5);
                stripe.raycastTarget = false;

                var title = Bold(Ui.Label(line.transform, StockTitle(id), 17, color: ink));
                title.rectTransform.Anchor(0, .5f, 1, 1, 35, 0, 77, 0);
                title.resizeTextForBestFit = true;
                title.resizeTextMinSize = 14;
                title.resizeTextMaxSize = 17;
                string ticker = id == "hardware" ? "INDEX" : id == "rival_fashion" ? "RIVAL-FASH" : id.Replace('_', '-').ToUpperInvariant();
                var code = Ui.Label(line.transform, ticker, 15, color: shown ? Ui.ChromeDim : muted);
                code.verticalOverflow = VerticalWrapMode.Truncate;
                code.rectTransform.Anchor(0, 0, 1, .5f, 35, 4, held.Contains(id) ? 116 : 85, 0);

                var price = Bold(Ui.Label(line.transform, $"¥{S.CityInvestmentPrice(id).Cents / 100m:N2}", 16, TextAnchor.MiddleRight, ink));
                price.rectTransform.Anchor(1, .5f, 1, 1, -85, 0, 6, 0);
                double change = S.StockDayChange(id);
                Color moveInk = !shown || change == 0 ? muted : change > 0 ? Ui.ChromeGood : Ui.ChromeWarn;
                Ui.Label(line.transform, change.ToString("+0.00%;-0.00%;0.00%"), 15, TextAnchor.MiddleRight, moveInk)
                    .rectTransform.Anchor(1, 0, 1, .5f, -75, 5, 6, 1);
                if (!held.Contains(id)) continue;
                var badge = Ui.FlatPanel(line.transform, "Holding", shown ? Ui.ChromeGold : Ui.ChromeButton);
                badge.rectTransform.Anchor(1, 0, 1, .5f, -115, 6, 76, 1);
                badge.raycastTarget = false;
                Ui.Label(badge.transform, GameText.Translate("持仓"), 14, TextAnchor.MiddleCenter, shown ? Ui.TextColor : muted).rectTransform.Fill();
            }

            Button AddFilter(string text, int width, System.Action filter, bool enabled = true) =>
                Ui.Size(Ui.Button(tools, GameText.Translate(text), () =>
                {
                    filter();
                    redraw();
                }, 16, Ui.ButtonBg, enabled), width, 36);
        }
    }
}
