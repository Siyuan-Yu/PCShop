using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    [RequireComponent(typeof(Text))]
    internal sealed class MenuTitleStroke : Shadow
    {
        private static readonly Color32 StrokeInk = new Color32(61, 46, 36, 255);
        private static readonly Color32 ShadowInk = new Color32(15, 12, 10, 23);
        private readonly List<UIVertex> _vertices = new List<UIVertex>();
        internal float Width { get; set; }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount == 0) return;

            _vertices.Clear();
            mesh.GetUIVertexStream(_vertices);
            float glyphTop = float.NegativeInfinity;
            foreach (var vertex in _vertices)
                glyphTop = Mathf.Max(glyphTop, vertex.position.y);

            // Align visible ink to the top, independent of the font's ascent and line spacing.
            float topOffset = graphic.rectTransform.rect.yMax - glyphTop;
            for (int i = 0; i < _vertices.Count; i++)
            {
                var vertex = _vertices[i];
                vertex.position.y += topOffset;
                _vertices[i] = vertex;
            }

            int start = 0;
            int end = _vertices.Count;
            if (Width > 3) Ring(ShadowInk, new Vector2(4, -7), Width + 1, 28);
            Ring(StrokeInk, Vector2.zero, Width * .5f, 12);
            Ring(StrokeInk, Vector2.zero, Width, Mathf.CeilToInt(6 * Width));
            if (Width > 3) Ring(graphic.color, Vector2.zero, 1.5f, 8);

            mesh.Clear();
            mesh.AddUIVertexTriangleStream(_vertices);

            void Ring(Color32 color, Vector2 center, float radius, int steps)
            {
                for (int i = 0; i < steps; i++)
                {
                    float angle = 2 * Mathf.PI * i / steps;
                    var offset = center + radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    ApplyShadowZeroAlloc(_vertices, color, start, end, offset.x, offset.y);
                    start = end;
                    end = _vertices.Count;
                }
            }
        }
    }
}
