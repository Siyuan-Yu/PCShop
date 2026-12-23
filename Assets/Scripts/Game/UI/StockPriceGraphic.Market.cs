using System;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class StockPriceGraphic : IPointerMoveHandler, IPointerExitHandler
    {
        internal sealed class MarketSeries
        {
            internal readonly string Name;
            internal readonly StockQuote[] Quotes;
            internal readonly Color Tint;

            internal MarketSeries(string name, StockQuote[] quotes, Color tint)
            {
                Name = name;
                Quotes = quotes;
                Tint = tint;
            }

            internal double Change(long cents) => (cents / (double)Quotes[0].PriceCents - 1) * 100;
        }

        private MarketSeries[] _marketSeries;
        private long[] _marketMinutes, _marketDays;
        private Text[] _marketYLabels, _marketXLabels;
        private Text _marketTime;
        private (Text mark, Text name, Text price, Text move)[] _marketReadout;
        private RectTransform[] _marketTags;
        private RectTransform _marketTooltip, _marketCursor;
        private RectTransform[] _marketDots;
        private StockChartCrosshair _marketCrosshair;
        private Vector2[] _marketEnds;
        private bool _marketPercent;
        private int _marketHover = -1;
        private float _marketTagWidth;
        private const float TagGap = 24, TooltipWidth = 350;
        private const int ReadoutHeight = 23;
        private static readonly Color MarketGrid = ArtDirection.Hex("4F4A40"), MarketAxis = ArtDirection.Hex("9F9787");
        internal static readonly Color MarketReadoutFill = ArtDirection.Hex("433D34"), MarketReadoutEdge = ArtDirection.Hex("7A6D59");
        private static readonly Color MarketHistory = ArtDirection.Hex("D4CAB8");
        private long[] _meetingTrend;
        private long _meetingTarget;
        private double _meetingMin, _meetingMax;
        private float _meetingProgress = 1;
        private Color _meetingColor;

        internal void InitializeMeetingTrend(long[] history, long target, double direction)
        {
            _meetingTrend = history.Length == 0 ? new[] { target } : history;
            _meetingTarget = target;
            _meetingColor = direction < 0 ? Ui.ChromeWarn : direction > 0 ? Ui.ChromeGood : Ui.ChromeDim;
            double low = Math.Min(target, _meetingTrend.Min()), high = Math.Max(target, _meetingTrend.Max());
            double margin = Math.Max(2, (high - low) * .12);
            _meetingMin = Math.Max(0, low - margin);
            _meetingMax = high + margin;
            raycastTarget = false;
            for (int i = 0; i < 3; i++)
            {
                float y = i / 2f;
                long value = (long)Math.Round(_meetingMin + (_meetingMax - _meetingMin) * y);
                var label = Ui.Label(transform, MarketPrice(value), 15, TextAnchor.MiddleRight, MarketAxis);
                label.rectTransform.Anchor(0, y, 0, y, 0, -8, -88, -8);
            }
            SetVerticesDirty();
        }

        internal void SetMeetingTrendProgress(float progress)
        {
            _meetingProgress = Mathf.Clamp01(progress);
            SetVerticesDirty();
        }

        private void DrawMeetingTrend(VertexHelper mesh)
        {
            var rect = rectTransform.rect;
            var plot = Rect.MinMaxRect(rect.xMin + 96, rect.yMin, rect.xMax - 8, rect.yMax);
            if (plot.width <= 0 || plot.height <= 0) return;
            for (int i = 0; i < 3; i++)
            {
                float y = Mathf.Lerp(plot.yMin, plot.yMax, i / 2f);
                AssetTrendGraphic.Stroke(mesh, new Vector2(plot.xMin, y), new Vector2(plot.xMax, y), 1, MarketGrid);
            }
            Vector2 Point(long cents, int time) => new Vector2(
                Mathf.Lerp(plot.xMin, plot.xMax, time / (float)_meetingTrend.Length),
                Mathf.Lerp(plot.yMin, plot.yMax, (float)((cents - _meetingMin) / (_meetingMax - _meetingMin))));
            var previous = Point(_meetingTrend[0], 0);
            for (int i = 1; i < _meetingTrend.Length; i++)
            {
                var point = Point(_meetingTrend[i], i);
                AssetTrendGraphic.Stroke(mesh, previous, point, 2, MarketHistory);
                previous = point;
            }
            if (_meetingProgress <= 0) return;
            var end = Vector2.Lerp(previous, Point(_meetingTarget, _meetingTrend.Length), _meetingProgress);
            AssetTrendGraphic.Stroke(mesh, previous, end, 2.5f, _meetingColor);
            int center = mesh.currentVertCount;
            mesh.AddVert(end, _meetingColor, Vector2.zero);
            for (int i = 0; i <= 12; i++)
            {
                float angle = i * Mathf.PI / 6f;
                mesh.AddVert(end + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 3.5f, _meetingColor, Vector2.zero);
                if (i > 0) mesh.AddTriangle(center, center + i, center + i + 1);
            }
        }

        internal void InitializeMarket(MarketSeries[] series, bool percent, bool wipe)
        {
            _marketSeries = series.Where(item => item.Quotes.Length > 0).ToArray();
            if (_marketSeries.Length == 0) return;
            _marketPercent = percent;
            _marketMinutes = _marketSeries.SelectMany(item => item.Quotes).Select(quote => quote.Minute).Distinct().OrderBy(minute => minute).ToArray();
            long[] days = _marketMinutes.GroupBy(minute => minute / 1440).Select(day => day.Last()).ToArray();
            _marketDays = days.Length <= 8 ? days : Enumerable.Range(0, 8).Select(index => days[index * (days.Length - 1) / 7]).ToArray();
            _firstMinute = _marketMinutes[0];
            _lastMinute = _marketMinutes[_marketMinutes.Length - 1];
            if (_candles.Length > 0)
            {
                _firstMinute = Math.Min(_firstMinute, _candles[0].minute);
                _lastMinute = Math.Max(_lastMinute, _candles[_candles.Length - 1].minute);
            }
            var values = _marketSeries.SelectMany(item => item.Quotes.Select(quote => MarketValue(item, quote.PriceCents))).ToArray();
            double low = values.Min(), high = values.Max();
            if (_candles.Length > 0)
            {
                low = Math.Min(low, MarketValue(_marketSeries[0], _candles.Min(candle => candle.low)));
                high = Math.Max(high, MarketValue(_marketSeries[0], _candles.Max(candle => candle.high)));
            }
            double pad = Math.Max(percent ? .1 : 10, (high - low) / 12);
            _low = percent ? Math.Min(0, low) - pad : Math.Max(0, low - pad);
            _high = (percent ? Math.Max(0, high) : high) + pad;

            _marketYLabels = Enumerable.Range(0, 5).Select(index =>
            {
                double value = _low + (_high - _low) * index / 4;
                return Ui.Label(transform, percent ? value.ToString("+0.##\\%;-0.##\\%;0\\%") :
                    "¥" + (value / 100).ToString("N2"), 16, TextAnchor.MiddleRight, Ui.ChromeDim);
            }).ToArray();
            _marketXLabels = _marketDays.Select(minute =>
            {
                var date = new GameDate((int)(minute / 1440));
                return Ui.Label(transform, $"{date.Month}/{date.Day}", 16, TextAnchor.MiddleCenter, Ui.ChromeDim);
            }).ToArray();
            _marketTagWidth = 86;
            _marketTags = _marketSeries.Select(item =>
            {
                long cents = _candles.Length > 0 ? _candles[_candles.Length - 1].close : item.Quotes[item.Quotes.Length - 1].PriceCents;
                var tag = Ui.FlatPanel(transform, "EndPrice", item.Tint, item.Tint);
                tag.raycastTarget = false;
                var label = Ui.Label(tag.transform, percent ? MarketPercent(item.Change(cents)) : MarketPrice(cents),
                    16, TextAnchor.MiddleCenter, Ui.TextColor);
                label.fontStyle = FontStyle.Bold;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.rectTransform.Fill();
                _marketTagWidth = Mathf.Max(_marketTagWidth, label.preferredWidth + 14);
                return tag.rectTransform;
            }).ToArray();
            _marketEnds = new Vector2[_marketTags.Length];

            _marketCursor = Ui.Rect(transform, "StockChartCrosshair").Fill();
            _marketCrosshair = _marketCursor.gameObject.AddComponent<StockChartCrosshair>();
            _marketCrosshair.raycastTarget = false;
            _marketDots = _marketSeries.Select(item =>
            {
                var ring = Ui.FlatPanel(_marketCursor, "QuoteDot", Color.white, Color.white);
                ring.raycastTarget = false;
                var dot = Ui.FlatPanel(ring.transform, "Color", item.Tint, item.Tint);
                dot.raycastTarget = false;
                dot.rectTransform.Fill(1.5f);
                return ring.rectTransform;
            }).ToArray();

            var tooltip = Ui.FlatPanel(transform, "StockChartReadout", MarketReadoutFill, MarketReadoutEdge);
            tooltip.raycastTarget = false;
            _marketTooltip = tooltip.rectTransform;
            _marketTime = Ui.Label(_marketTooltip, "", 17, color: Ui.ChromeInk);
            _marketTime.fontStyle = FontStyle.Bold;
            _marketTime.rectTransform.Anchor(0, 1, 1, 1, 11, -31, 11, 8);
            _marketReadout = Enumerable.Range(0, _marketSeries.Length).Select(index =>
            {
                int top = 8 + ReadoutHeight * (index + 1);
                return (ReadoutLabel(9, 320), ReadoutLabel(30, 162), ReadoutLabel(188, 74, TextAnchor.MiddleRight),
                    ReadoutLabel(276, 10, TextAnchor.MiddleRight));

                Text ReadoutLabel(int left, int right, TextAnchor alignment = TextAnchor.MiddleLeft)
                {
                    var label = Ui.Label(_marketTooltip, "", 16, alignment, Ui.ChromeInk);
                    label.rectTransform.Anchor(0, 1, 1, 1, left, -top - ReadoutHeight, right, top);
                    label.horizontalOverflow = HorizontalWrapMode.Overflow;
                    return label;
                }
            }).ToArray();
            HideMarketCursor();
            raycastTarget = true;
            LayoutMarket();
            if (wipe) UiFx.WipeIfFresh(rectTransform);
            SetVerticesDirty();
        }

        private Rect MarketPlot()
        {
            var frame = rectTransform.rect;
            return Rect.MinMaxRect(frame.xMin + 94, frame.yMin + 39, frame.xMax - _marketTagWidth - 30, frame.yMax - 24);
        }

        private double MarketValue(MarketSeries series, long cents) => _marketPercent ? series.Change(cents) : cents;
        private static string MarketPercent(double change) => change.ToString("+0.0;-0.0;0.0") + "%";
        private static string MarketPrice(long cents) => $"¥{cents / 100m:N2}";

        private Vector2 MarketPoint(Rect plot, MarketSeries series, long minute, long cents) =>
            new Vector2(TimeX(plot, minute), PriceY(plot, MarketValue(series, cents)));

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (_marketEnds == null) return;
            HideMarketCursor();
            LayoutMarket();
        }

        private void LayoutMarket()
        {
            Rect plot = MarketPlot();
            if (plot.width <= 0 || plot.height <= 0) return;
            for (int i = 0; i < _marketYLabels.Length; i++)
                PlaceMarketOverlay(_marketYLabels[i].rectTransform, new Vector2(plot.xMin - 49, Mathf.Lerp(plot.yMin, plot.yMax, i / 4f)), 80, 23);
            for (int i = 0; i < _marketXLabels.Length; i++)
                PlaceMarketOverlay(_marketXLabels[i].rectTransform, new Vector2(TimeX(plot, _marketDays[i]), plot.yMin - 18), 75, 24);

            for (int i = 0; i < _marketSeries.Length; i++)
            {
                var stock = _marketSeries[i];
                var last = stock.Quotes[stock.Quotes.Length - 1];
                _marketEnds[i] = MarketPoint(plot, stock, _lastMinute, last.PriceCents);
                if (_candles.Length > 0)
                {
                    var candle = _candles[_candles.Length - 1];
                    _marketEnds[i] = new Vector2(CandleX(plot, candle.minute), PriceY(plot, MarketValue(stock, candle.close)));
                }
            }
            int[] ordered = Enumerable.Range(0, _marketEnds.Length).OrderBy(i => _marketEnds[i].y).ToArray();
            float gap = ordered.Length > 1 ? Mathf.Min(TagGap, Mathf.Max(0, (plot.height - TagGap) / (ordered.Length - 1))) : TagGap;
            float previous = plot.yMin + TagGap / 2 - gap;
            for (int rank = 0; rank < ordered.Length; rank++)
            {
                int i = ordered[rank];
                float ceiling = plot.yMax - TagGap / 2 - (ordered.Length - rank - 1) * gap;
                float y = Mathf.Clamp(_marketEnds[i].y, previous + gap, ceiling);
                PlaceMarketOverlay(_marketTags[i], new Vector2(plot.xMax + 10 + _marketTagWidth / 2, y), _marketTagWidth, 23);
                previous = y;
            }
        }

        private void PlaceMarketOverlay(RectTransform target, Vector2 center, float width, float height)
        {
            target.anchorMin = target.anchorMax = rectTransform.pivot;
            target.pivot = new Vector2(.5f, .5f);
            target.anchoredPosition = center;
            target.sizeDelta = new Vector2(width, height);
        }

        private void DrawMarket(VertexHelper mesh)
        {
            Rect plot = MarketPlot();
            if (plot.width <= 0 || plot.height <= 0) return;
            for (int i = 0; i < 5; i++)
            {
                float y = Mathf.Lerp(plot.yMin, plot.yMax, i / 4f);
                AssetTrendGraphic.Stroke(mesh, new Vector2(plot.xMin, y), new Vector2(plot.xMax, y), 1, MarketGrid);
            }
            foreach (long day in _marketDays)
            {
                float x = TimeX(plot, day);
                AssetTrendGraphic.Stroke(mesh, new Vector2(x, plot.yMin), new Vector2(x, plot.yMax), 1, MarketGrid);
            }
            if (_marketPercent)
            {
                float y = PriceY(plot, 0);
                AssetTrendGraphic.Stroke(mesh, new Vector2(plot.xMin, y), new Vector2(plot.xMax, y), 1.7f, MarketAxis);
            }

            if (_candles.Length > 0)
            {
                float Y(long cents) => PriceY(plot, MarketValue(_marketSeries[0], cents));
                float width = CandleWidth(plot);
                foreach (var candle in _candles)
                {
                    float x = CandleX(plot, candle.minute);
                    Color ink = candle.close == candle.open ? Ui.ChromeDim : candle.close > candle.open ? RisingInk : FallingInk;
                    AssetTrendGraphic.Stroke(mesh, new Vector2(x, Y(candle.low)), new Vector2(x, Y(candle.high)), 1.5f, ink);
                    float open = Y(candle.open), close = Y(candle.close);
                    if (Mathf.Abs(open - close) < 1) close = open + 1;
                    AssetTrendGraphic.Stroke(mesh, new Vector2(x, open), new Vector2(x, close), width, ink);
                }
                foreach (var mark in _tradeMarks)
                {
                    Vector2 point = new Vector2(CandleX(plot, mark.Minute), Y(mark.Price));
                    float offset = mark.HasBuy && mark.HasSell ? 6 : 0;
                    if (mark.HasBuy) TradeArrow(mesh, point - Vector2.right * offset, 1, RisingInk);
                    if (mark.HasSell) TradeArrow(mesh, point + Vector2.right * offset, -1, FallingInk);
                }
            }
            else foreach (var series in _marketSeries)
            {
                int nextQuote = 0;
                Vector2 previous = Vector2.zero;
                foreach (long minute in _marketMinutes)
                {
                    bool havePrevious = nextQuote > 0;
                    while (nextQuote < series.Quotes.Length && series.Quotes[nextQuote].Minute <= minute) nextQuote++;
                    if (nextQuote == 0) continue;
                    Vector2 next = MarketPoint(plot, series, minute, series.Quotes[nextQuote - 1].PriceCents);
                    if (havePrevious) SmoothStroke(mesh, previous, next, 2.8f, series.Tint);
                    previous = next;
                }
            }

            for (int i = 0; i < _marketEnds.Length; i++)
            {
                Vector2 end = _marketEnds[i];
                var tint = _marketSeries[i].Tint;
                Vector2 tag = _marketTags[i].anchoredPosition - Vector2.right * (_marketTagWidth / 2);
                Color connector = new Color(tint.r, tint.g, tint.b, .55f);
                AssetTrendGraphic.Stroke(mesh, end, tag, 1, connector);
                int start = mesh.currentVertCount;
                mesh.AddVert(end, tint, Vector2.zero);
                for (int segment = 0; segment <= 12; segment++)
                {
                    float angle = segment * Mathf.PI / 6;
                    mesh.AddVert(end + 4.3f * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), tint, Vector2.zero);
                    if (segment > 0) mesh.AddTriangle(start, start + segment, start + segment + 1);
                }
            }
        }

        public void OnPointerMove(PointerEventData eventData)
        {
            if (_marketMinutes == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rectTransform, eventData.position, eventData.enterEventCamera, out var local)) return;
            Rect plot = MarketPlot();
            if (!plot.Contains(local)) { HideMarketCursor(); return; }
            long target = _firstMinute + (long)Math.Round((local.x - plot.xMin) / plot.width * (_lastMinute - _firstMinute));
            int index = Array.BinarySearch(_marketMinutes, target);
            if (index < 0)
            {
                index = ~index;
                if (index == _marketMinutes.Length || (index > 0 && target - _marketMinutes[index - 1] <= _marketMinutes[index] - target))
                    index--;
            }
            long time = _marketMinutes[index];
            float cursorX = TimeX(plot, time);
            if (index != _marketHover)
            {
                _marketHover = index;
                RefreshMarketReadout(plot, time, cursorX);
            }
            Rect frame = rectTransform.rect;
            float halfWidth = TooltipWidth / 2;
            float halfHeight = _marketTooltip.sizeDelta.y / 2;
            float right = Mathf.Max(cursorX, local.x) + 14;
            float left = Mathf.Min(cursorX, local.x) - 14;
            float x = right + TooltipWidth <= frame.xMax - 6 || frame.xMax - right > left - frame.xMin
                ? right + halfWidth : left - halfWidth;
            float y = local.y - 14 - halfHeight;
            if (y - halfHeight < frame.yMin + 6) y = local.y + 14 + halfHeight;
            _marketTooltip.anchoredPosition = new Vector2(Mathf.Clamp(x, frame.xMin + halfWidth + 6, frame.xMax - halfWidth - 6),
                Mathf.Clamp(y, frame.yMin + halfHeight + 6, frame.yMax - halfHeight - 6));
        }

        private void RefreshMarketReadout(Rect plot, long time, float x)
        {
            _marketCursor.gameObject.SetActive(true);
            _marketTooltip.gameObject.SetActive(true);
            _marketCrosshair.Move(x, plot.yMin, plot.yMax);
            var rows = _marketSeries.Select((series, index) => (series, dot: _marketDots[index], quote: QuoteAtOrBefore(series.Quotes, time))).ToArray();
            foreach (var item in rows)
            {
                item.dot.gameObject.SetActive(item.quote != null);
                if (item.quote != null)
                    PlaceMarketOverlay(item.dot, new Vector2(x, PriceY(plot, MarketValue(item.series, item.quote.PriceCents))), 10, 10);
            }
            var date = new GameDate((int)(time / 1440));
            _marketTime.text = $"第 {date.Year} 年 {date.Month} 月 {date.Day} 日 {GameSession.ClockText((int)(time % 1440))}";
            int used = 0;
            foreach (var item in rows.Where(item => item.quote != null).OrderByDescending(item => MarketValue(item.series, item.quote.PriceCents)))
            {
                var series = item.series;
                long cents = item.quote.PriceCents;
                double move = series.Change(cents);
                var row = _marketReadout[used++];
                row.mark.text = "●";
                row.mark.color = series.Tint;
                row.name.text = series.Name;
                row.price.text = MarketPrice(cents);
                row.move.text = MarketPercent(move);
                row.move.color = move > 0 ? Ui.ChromeGood : move < 0 ? Ui.ChromeWarn : Ui.ChromeDim;
            }
            for (int i = used; i < _marketReadout.Length; i++)
            {
                var row = _marketReadout[i];
                row.mark.text = row.name.text = row.price.text = row.move.text = "";
            }
            PlaceMarketOverlay(_marketTooltip, Vector2.zero, TooltipWidth, 16 + (used + 1) * ReadoutHeight);
        }

        private static StockQuote QuoteAtOrBefore(StockQuote[] quotes, long time)
        {
            int low = 0, high = quotes.Length;
            while (low < high)
            {
                int middle = low + (high - low) / 2;
                if (quotes[middle].Minute <= time) low = middle + 1;
                else high = middle;
            }
            return low > 0 ? quotes[low - 1] : null;
        }

        public void OnPointerExit(PointerEventData eventData) => HideMarketCursor();

        private void HideMarketCursor()
        {
            _marketHover = -1;
            if (_marketCursor != null) _marketCursor.gameObject.SetActive(false);
            if (_marketTooltip != null) _marketTooltip.gameObject.SetActive(false);
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class StockChartCrosshair : MaskableGraphic
    {
        private float _x, _bottom, _top;
        private static readonly Color Ink = ArtDirection.Hex("D4CAB8");

        internal void Move(float x, float bottom, float top)
        {
            _x = x;
            _bottom = bottom;
            _top = top;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            for (float y = _bottom; y < _top; y += 7)
                AssetTrendGraphic.Stroke(mesh, new Vector2(_x, y), new Vector2(_x, Mathf.Min(_top, y + 4)), 1, Ink);
        }
    }
}
