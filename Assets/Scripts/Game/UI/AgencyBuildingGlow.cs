using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    /// <summary>Screen-space building glow, independent of preview-camera lighting and transparent culling.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class AgencyBuildingGlow : MaskableGraphic
    {
        private Vector2[] _outline;
        private Vector2 _projectionSize;
        private bool _emphasized;
        private bool _crispOutline;
        private bool _dashed;
        protected override void OnEnable()
        {
            // Also repair objects created before the renderer requirement was introduced.
            if (GetComponent<CanvasRenderer>() == null) gameObject.AddComponent<CanvasRenderer>();
            base.OnEnable();
        }
        public void Initialize(Vector2[] projectedCorners, Color tint, bool emphasized = false, bool crispOutline = false,
            Vector2 projectionSize = default, bool dashed = false)
        {
            raycastTarget = false; color = tint; _emphasized=emphasized; _crispOutline = crispOutline;
            _projectionSize = projectionSize;
            _dashed = dashed;
            var points = projectedCorners.Select(p => new Vector2(p.x, -p.y)).Distinct().OrderBy(p => p.x).ThenBy(p => p.y).ToArray();
            var hull = new List<Vector2>();
            foreach (var point in points)
            {
                while (hull.Count >= 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], point) <= 0) hull.RemoveAt(hull.Count - 1);
                hull.Add(point);
            }
            int lower = hull.Count;
            for (int i = points.Length - 2; i >= 0; i--)
            {
                while (hull.Count > lower && Cross(hull[hull.Count - 2], hull[hull.Count - 1], points[i]) <= 0) hull.RemoveAt(hull.Count - 1);
                hull.Add(points[i]);
            }
            if (hull.Count > 1) hull.RemoveAt(hull.Count - 1);
            _outline = hull.ToArray(); SetVerticesDirty();
        }
        private static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

        private void Update()
        {
            if (!_emphasized || !_crispOutline || !UiFx.Enabled) return;
            float pulse = .5f + .5f * Mathf.Cos(Time.unscaledTime * (2 * Mathf.PI / 1.2f));
            canvasRenderer.SetAlpha(Mathf.Lerp(.7f, 1f, pulse));
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear(); if (_outline == null || _outline.Length < 3) return;
            Vector2 scale = _projectionSize.x > 0 && _projectionSize.y > 0
                ? new Vector2(rectTransform.rect.width / _projectionSize.x, rectTransform.rect.height / _projectionSize.y)
                : Vector2.one;
            var fill = _crispOutline && _emphasized ? new Color(Ui.ChromeGold.r, Ui.ChromeGold.g, Ui.ChromeGold.b, .30f)
                : new Color(color.r, color.g, color.b, _crispOutline ? .22f : .28f);
            Vector2 center = Vector2.zero; foreach (var point in _outline) center += point; center /= _outline.Length;
            mesh.AddVert(Vector2.Scale(center, scale), fill, Vector2.zero);
            foreach (var point in _outline) mesh.AddVert(Vector2.Scale(point, scale), fill, Vector2.zero);
            for (int i = 0; i < _outline.Length; i++) mesh.AddTriangle(0, i + 1, (i + 1) % _outline.Length + 1);
            if (_crispOutline)
            {
                if (_emphasized)
                {
                    AddStroke(mesh, Color.white, 12, scale);
                    AddStroke(mesh, Ui.Chrome, 7, scale);
                    AddStroke(mesh, Ui.ChromeGold, 3, scale);
                    return;
                }
                // A light outer stroke keeps the status color readable on grass, roofs and roads.
                AddStroke(mesh, new Color32(255, 252, 243, 255), 4.5f, scale, _dashed);
                AddStroke(mesh, color, 2.5f, scale, _dashed);
                return;
            }
            for (int layer = 0; layer < 3; layer++)
            {
                float width = (_emphasized ? 1.8f : 1f) * (layer == 0 ? 14 : layer == 1 ? 7 : 2.5f);
                var tint = new Color(color.r, color.g, color.b, layer == 0 ? .12f : layer == 1 ? .32f : 1);
                AddStroke(mesh, tint, width, scale);
            }
        }

        private void AddStroke(VertexHelper mesh, Color tint, float width, Vector2 scale, bool dashed = false)
        {
            const float dashLength = 7, dashGap = 4;
            float phase = 0;
            for (int i = 0; i < _outline.Length; i++)
            {
                var a = Vector2.Scale(_outline[i], scale);
                var b = Vector2.Scale(_outline[(i + 1) % _outline.Length], scale);
                var delta = b - a;
                var normal = new Vector2(-delta.y, delta.x).normalized * width * .5f;
                if (!dashed) AddStrokeSegment(mesh, a, b, normal, tint);
                else
                {
                    float length = delta.magnitude;
                    for (float start = -phase; start < length; start += dashLength + dashGap)
                    {
                        float end = Mathf.Min(length, start + dashLength);
                        if (end <= 0) continue;
                        AddStrokeSegment(mesh, a + delta * (Mathf.Max(start, 0) / length),
                            a + delta * (end / length), normal, tint);
                    }
                    phase = (phase + length) % (dashLength + dashGap);
                }
            }
        }

        private static void AddStrokeSegment(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 normal, Color tint)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(a + normal, tint, Vector2.zero);
            mesh.AddVert(b + normal, tint, Vector2.zero);
            mesh.AddVert(b - normal, tint, Vector2.zero);
            mesh.AddVert(a - normal, tint, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
