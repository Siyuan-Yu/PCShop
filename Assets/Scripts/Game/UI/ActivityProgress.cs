using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    internal enum ActivityProgressKind { Meal, Walk, Fishing, Cooking, Sleep, Assembly, Delivery, Search, Metro }

    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class ActivityProgress : MaskableGraphic
    {
        internal const float Width = 184;
        internal const float Height = 32;
        private const float CornerRadius = 8;
        private static readonly Color32 Ink = new Color32(56, 46, 36, 255);

        private static readonly (int X, int Y)[][] Bowl =
        {
            new[] { (-8, 1), (8, 1), (7, -3), (4, -7), (-4, -7), (-7, -3), (-8, 1) },
            new[] { (-5, 4), (-4, 6), (-5, 8) },
            new[] { (0, 4), (1, 6), (0, 9) },
            new[] { (5, 4), (6, 6), (5, 8) },
        };

        private static readonly (int X, int Y)[][] Walker =
        {
            new[] { (-1, 9), (1, 9), (2, 7), (1, 5), (-1, 5), (-2, 7), (-1, 9) },
            new[] { (-6, 1), (-3, 3), (2, 3), (5, 0), (8, 1) },
            new[] { (0, 3), (0, -2), (-4, -8) },
            new[] { (0, -2), (4, -4), (6, -8) },
        };

        private static readonly (int X, int Y)[][] Fish =
        {
            new[] { (-3, 0), (0, 5), (5, 5), (9, 0), (5, -5), (0, -5), (-3, 0), (-9, 5), (-9, -5), (-3, 0) },
            new[] { (4, 1), (5, 1) },
        };

        private static readonly (int X, int Y)[][] Pot =
        {
            new[] { (-7, 2), (-6, -5), (-4, -7), (4, -7), (6, -5), (7, 2) },
            new[] { (-9, 2), (9, 2) },
            new[] { (-7, 3), (-5, 6), (5, 6), (7, 3) },
            new[] { (-2, 6), (-1, 9), (1, 9), (2, 6) },
        };

        private static readonly (int X, int Y)[][] Bed =
        {
            new[] { (-8, -7), (-8, 6), (7, 6), (8, 3), (8, -7) },
            new[] { (-8, -4), (8, -4) },
            new[] { (-8, 0), (8, 0) },
            new[] { (-3, 0), (-3, 3), (3, 3), (3, 0) },
        };

        private static readonly (int X, int Y)[][] Metro =
        {
            new[] { (-7, -5), (-7, 5), (-5, 8), (5, 8), (7, 5), (7, -5), (5, -6), (-5, -6), (-7, -5) },
            new[] { (-7, 0), (7, 0) },
            new[] { (0, 8), (0, 0) },
            new[] { (-4, -3), (-3, -3) }, new[] { (3, -3), (4, -3) },
            new[] { (-4, -6), (-6, -9) }, new[] { (4, -6), (6, -9) },
        };

        private static readonly (int X, int Y)[][] Chip =
        {
            new[] { (-6, -6), (6, -6), (6, 6), (-6, 6), (-6, -6) },
            new[] { (-2, -2), (2, -2), (2, 2), (-2, 2), (-2, -2) },
            new[] { (-3, 6), (-3, 9) }, new[] { (3, 6), (3, 9) },
            new[] { (-3, -6), (-3, -9) }, new[] { (3, -6), (3, -9) },
            new[] { (-6, -3), (-9, -3) }, new[] { (-6, 3), (-9, 3) },
            new[] { (6, -3), (9, -3) }, new[] { (6, 3), (9, 3) },
        };

        private static readonly (int X, int Y)[][] Truck =
        {
            new[] { (-7, -4), (-9, -4), (-9, 6), (2, 6), (2, -4), (-3, -4) },
            new[] { (2, 3), (6, 3), (9, 0), (9, -4), (7, -4) },
            new[] { (2, -4), (3, -4) },
            new[] { (-7, -4), (-6, -6), (-4, -6), (-3, -4), (-4, -2), (-6, -2), (-7, -4) },
            new[] { (3, -4), (4, -6), (6, -6), (7, -4), (6, -2), (4, -2), (3, -4) },
        };

        private static readonly (int X, int Y)[][] Magnifier =
        {
            new[] { (-7, 0), (-7, 4), (-4, 7), (0, 7), (3, 4), (3, 0), (0, -3), (-4, -3), (-7, 0) },
            new[] { (2, -2), (8, -8) },
        };

        private (int X, int Y)[][] _symbol;
        private Color32 _fill, _track;
        private float _progress;

        internal static ActivityProgress Create(Transform parent, ActivityProgressKind kind, bool dark = false)
        {
            var bar = Ui.Rect(parent, kind + "Progress").gameObject.AddComponent<ActivityProgress>();
            (bar._symbol, bar._fill) = kind switch
            {
                ActivityProgressKind.Walk => (Walker, new Color32(143, 172, 122, 255)),
                ActivityProgressKind.Fishing => (Fish, new Color32(146, 181, 196, 255)),
                ActivityProgressKind.Cooking => (Pot, new Color32(212, 165, 110, 255)),
                ActivityProgressKind.Sleep => (Bed, new Color32(170, 167, 205, 255)),
                ActivityProgressKind.Metro => (Metro, new Color32(151, 179, 186, 255)),
                ActivityProgressKind.Assembly => (Chip, new Color32(142, 183, 171, 255)),
                ActivityProgressKind.Delivery => (Truck, new Color32(151, 169, 194, 255)),
                ActivityProgressKind.Search => (Magnifier, new Color32(234, 199, 133, 255)),
                _ => (Bowl, new Color32(234, 199, 133, 255)),
            };
            bar._track = dark ? new Color32(164, 150, 126, 255) : new Color32(216, 205, 186, 255);
            bar.raycastTarget = false;
            return Ui.Size(bar, Width, Height);
        }

        internal void SetProgress(float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(value, _progress)) return;
            _progress = value;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (_symbol == null || rect.width <= 0 || rect.height <= 0) return;
            AddRoundRect(mesh, rect, _track);
            float filledWidth = rect.width * _progress;
            if (filledWidth > 0) AddRoundRect(mesh, new Rect(rect.x, rect.y, filledWidth, rect.height), _fill);

            float scale = Mathf.Min(1, Mathf.Min(rect.height / Height, rect.width / 32));
            float inset = 15 * scale;
            var center = new Vector2(rect.x + Mathf.Clamp(filledWidth - inset, inset, rect.width - inset), rect.center.y);
            foreach (var path in _symbol)
            {
                for (int i = 1; i < path.Length; i++)
                {
                    var a = center + new Vector2(path[i - 1].X, path[i - 1].Y) * scale;
                    var b = center + new Vector2(path[i].X, path[i].Y) * scale;
                    AssetTrendGraphic.Stroke(mesh, a, b, 1.9f * scale, Ink);
                }
            }
        }

        private static void AddRoundRect(VertexHelper mesh, Rect rect, Color32 tint)
        {
            const int segmentsPerCorner = 6;
            float radius = Mathf.Min(CornerRadius, Mathf.Min(rect.width, rect.height) * .5f);
            int center = mesh.currentVertCount;
            mesh.AddVert(rect.center, tint, Vector2.zero);

            for (int corner = 0; corner < 4; corner++)
            {
                float x = corner is 0 or 3 ? rect.xMax - radius : rect.xMin + radius;
                float y = corner < 2 ? rect.yMax - radius : rect.yMin + radius;
                for (int step = 0; step <= segmentsPerCorner; step++)
                {
                    float radians = (corner + step / (float)segmentsPerCorner) * Mathf.PI / 2;
                    var point = new Vector2(x + radius * Mathf.Cos(radians), y + radius * Mathf.Sin(radians));
                    mesh.AddVert(point, tint, Vector2.zero);
                    int vertex = mesh.currentVertCount - 1;
                    if (vertex > center + 1) mesh.AddTriangle(center, vertex, vertex - 1);
                }
            }
            mesh.AddTriangle(center, center + 1, mesh.currentVertCount - 1);
        }
    }
}
