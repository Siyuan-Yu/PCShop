using System;
using System.Linq;
using PCShopSell.Core.Time;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ReportPriceTrendGraphic : MaskableGraphic
    {
        private int[] _days = Array.Empty<int>();
        private double[] _values = Array.Empty<double>();
        private double _min, _max;
        private double? _reference;
        private int? _today;
        private bool _compact;

        protected override void OnEnable()
        {
            base.OnEnable();
            UiFx.WipeIfFresh(rectTransform);
        }

        public void Initialize(int[] days, double[] values, int? today = null, double? reference = null, bool compact = false)
        {
            _days = days; _values = values; raycastTarget = false;
            _today = today;
            _reference = reference;
            _compact = compact;
            if (values.Length == 0)
            {
                var empty = Ui.Label(transform, "暂无同口径历史报价", 15, TextAnchor.MiddleCenter, Ui.Dim);
                empty.rectTransform.Anchor(0, 0, 1, 1);
                return;
            }
            double low = Math.Min(values.Min(), reference ?? values.Min());
            double high = Math.Max(values.Max(), reference ?? values.Max());
            double pad = Math.Max(.01, (high - low) * .18);
            _min = Math.Max(0, low - pad);
            _max = high + pad;
            SetVerticesDirty();
            if (_compact) return;
            for (int i = 0; i <= 2; i++)
            {
                float y = i / 2f;
                var label = Ui.Label(transform, "¥" + (_min + (_max - _min) * y).ToString("#,0.##"), 12, TextAnchor.MiddleRight, Ui.Dim);
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0, y);
                label.rectTransform.pivot = new Vector2(0, .5f);
                label.rectTransform.anchoredPosition = new Vector2(0, Mathf.Lerp(24, -10, y));
                label.rectTransform.sizeDelta = new Vector2(72, 18);
            }
            foreach (int i in new[] { 0, days.Length / 2, days.Length - 1 }.Distinct())
            {
                float x = days.Length < 2 ? .5f : (days[i] - days[0]) / (float)Math.Max(1, days.Last() - days[0]);
                var date = new GameDate(days[i]);
                var label = Ui.Label(transform, days[i] == _today ? "今天" : date.Month + "/" + date.Day, 12, TextAnchor.MiddleCenter, Ui.Dim);
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(x, 0);
                label.rectTransform.pivot = new Vector2(.5f, 0);
                label.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(82, -12, x), 0);
                label.rectTransform.sizeDelta = new Vector2(48, 20);
            }
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_values.Length == 0) return;
            var r = rectTransform.rect;
            float left = r.xMin + (_compact ? 1 : 82), right = r.xMax - (_compact ? 1 : 12);
            float bottom = r.yMin + (_compact ? 2 : 24), top = r.yMax - (_compact ? 2 : 10);
            float Baseline(double value) => Mathf.Lerp(bottom, top, (float)((value - _min) / (_max - _min)));
            if (_reference.HasValue)
            {
                float middle = Baseline(_reference.Value);
                Color warm = new Color32(220, 231, 212, 255), cool = new Color32(241, 221, 213, 255);
                Shade(left, middle, right, top, warm);
                Shade(left, bottom, right, middle, cool);
            }
            void Shade(float x0, float y0, float x1, float y1, Color fill)
            {
                if (y1 <= y0) return;
                int i = mesh.currentVertCount;
                mesh.AddVert(new Vector3(x0, y0), fill, Vector2.zero);
                mesh.AddVert(new Vector3(x0, y1), fill, Vector2.zero);
                mesh.AddVert(new Vector3(x1, y1), fill, Vector2.zero);
                mesh.AddVert(new Vector3(x1, y0), fill, Vector2.zero);
                mesh.AddTriangle(i, i + 1, i + 2);
                mesh.AddTriangle(i, i + 2, i + 3);
            }
            for (int i = 0; !_compact && i <= 2; i++)
                AssetTrendGraphic.Stroke(mesh, new Vector2(left, Mathf.Lerp(bottom, top, i / 2f)),
                    new Vector2(right, Mathf.Lerp(bottom, top, i / 2f)), 1, Ui.Edge);
            Vector2 previous = default;
            for (int i = 0; i < _values.Length; i++)
            {
                float t = _values.Length == 1 ? .5f : (_days[i] - _days[0]) / (float)Math.Max(1, _days.Last() - _days[0]);
                var point = new Vector2(Mathf.Lerp(left, right, t), Mathf.Lerp(bottom, top, (float)((_values[i] - _min) / (_max - _min))));
                var tint = i == 0 ? Ui.Dim : Ui.ChangeColor(_values[i] - _values[i - 1]);
                if (i > 0) AssetTrendGraphic.Stroke(mesh, previous, point, 2.5f, tint);
                AssetTrendGraphic.Stroke(mesh, point - Vector2.right * 2, point + Vector2.right * 2, 4, tint);
                if (_days[i] == _today)
                {
                    AssetTrendGraphic.Stroke(mesh, new Vector2(point.x, bottom), new Vector2(point.x, top), 1, Ui.Dim);
                    for (int segment = 0; segment < 12; segment++)
                    {
                        float a = segment * Mathf.PI / 6, b = (segment + 1) * Mathf.PI / 6;
                        int start = mesh.currentVertCount;
                        mesh.AddVert(point, Ui.ButtonHot, Vector2.zero);
                        mesh.AddVert(point + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 4, Ui.ButtonHot, Vector2.zero);
                        mesh.AddVert(point + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * 4, Ui.ButtonHot, Vector2.zero);
                        mesh.AddTriangle(start, start + 1, start + 2);
                    }
                }
                previous = point;
            }
        }
    }
}
