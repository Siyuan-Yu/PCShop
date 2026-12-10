using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class FootballAbilityRadar : MaskableGraphic
    {
        private static readonly string[] Labels = { "跑动", "控球", "传球", "射门", "防守", "耐力" };
        private static readonly Vector2[] Axes =
        {
            Vector2.up, new(.866f, .5f), new(.866f, -.5f),
            Vector2.down, new(-.866f, -.5f), new(-.866f, .5f)
        };
        private const float Radius = 76;
        internal static Color ComparisonInk => Ui.Good;
        internal static Color PlayerInk => Ui.Accent;

        private int[] _ratings, _comparison;

        internal static void Add(Transform parent, FootballPlayerProfile player, FootballPlayerProfile? comparison = null)
        {
            var area = Ui.Size(Ui.Rect(parent, "FootballAbilityRadar"), -1, 218);
            var graph = area.gameObject.AddComponent<FootballAbilityRadar>();
            graph.raycastTarget = false;
            graph._ratings = Ratings(player);
            graph._comparison = comparison.HasValue ? Ratings(comparison.Value) : null;
            for (int i = 0; i < Labels.Length; i++)
            {
                Vector2 axis = Axes[i];
                Vector2 at = new(axis.x * 109, i % 3 == 0 ? axis.y * 96 : Mathf.Sign(axis.y) * 58);
                var label = Ui.Label(area, GameText.Translate(Labels[i]) + " " + graph._ratings[i], 16, TextAnchor.MiddleCenter);
                label.rectTransform.Anchor(.5f, .5f, .5f, .5f, at.x - 39, at.y - 12, -at.x - 39, -at.y - 12);
            }
            graph.SetVerticesDirty();
        }

        private static int[] Ratings(FootballPlayerProfile player) =>
            new[] { player.Pace, player.Control, player.Passing, player.Shooting, player.Defense, player.Stamina };

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_ratings == null) return;
            Vector2 center = rectTransform.rect.center;
            Color grid = Ui.FlatWellEdge;
            grid.a = .68f;
            for (int i = 0; i < Axes.Length; i++)
            {
                Vector2 start = Axes[i] * Radius;
                Vector2 end = Axes[(i + 1) % Axes.Length] * Radius;
                AssetTrendGraphic.Stroke(mesh, center, center + start, 1, grid);
                for (int line = 1; line <= 4; line++)
                {
                    float level = line / 4f;
                    AssetTrendGraphic.Stroke(mesh, center + start * level, center + end * level, 1, grid);
                }
            }
            if (_comparison != null) DrawRatings(mesh, center, _comparison, ComparisonInk, .08f, 2f);
            DrawRatings(mesh, center, _ratings, PlayerInk, .30f, 2.5f);
        }

        private static void DrawRatings(VertexHelper mesh, Vector2 center, int[] ratings, Color ink, float opacity, float thickness)
        {
            Color fill = ink;
            fill.a = opacity;
            for (int i = 0; i < Axes.Length; i++)
            {
                int next = (i + 1) % Axes.Length;
                Vector2 a = center + Axes[i] * (Radius * ratings[i] / 100);
                Vector2 b = center + Axes[next] * (Radius * ratings[next] / 100);
                int first = mesh.currentVertCount;
                mesh.AddVert(center, fill, Vector2.zero);
                mesh.AddVert(a, fill, Vector2.zero);
                mesh.AddVert(b, fill, Vector2.zero);
                mesh.AddTriangle(first, first + 1, first + 2);
                AssetTrendGraphic.Stroke(mesh, a, b, thickness, ink);
            }
        }
    }
}
