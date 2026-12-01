using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class KolGiftParticles : MaskableGraphic
    {
        internal const int Fireworks = 7, RedBanner = 8, GoldBanner = 9, Halo = 10, Medallion = 11, DiscStyle = 12;
        private static readonly Color Gold = ArtDirection.Hex("F5CE62");
        private static readonly Color Rose = ArtDirection.Hex("EC78AA");
        private static readonly Color Cyan = ArtDirection.Hex("78D2FF");
        private static readonly Color Cream = ArtDirection.Hex("FFF1CE");
        private static readonly Color Amber = ArtDirection.Hex("F5AA5A");
        private static readonly Color MedallionCenter = ArtDirection.Hex("CF9443"), MedallionEdge = ArtDirection.Hex("AB6B2B");
        private static readonly Color RedBannerCenter = ArtDirection.Hex("C9403C"), RedBannerEdge = ArtDirection.Hex("9C2839");
        private static readonly Color GoldBannerCenter = ArtDirection.Hex("C38C35"), GoldBannerEdge = ArtDirection.Hex("AA6A21");
        private static readonly Vector2[] BurstCenters =
        {
            new Vector2(.12f, .60f), new Vector2(.62f, .87f), new Vector2(.89f, .56f),
            new Vector2(.09f, .25f), new Vector2(.38f, .68f), new Vector2(.80f, .18f)
        };

        internal int Style { get; set; }
        private float _progress;
        internal float Progress
        {
            set
            {
                _progress = value;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = rectTransform.rect;
            if (rect.width <= 0 || rect.height <= 0) return;
            float opacity = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.76f, 1, _progress));
            switch (Style)
            {
                case 2: DrawSteam(mesh, rect, opacity); break;
                case 3: DrawLight(mesh, rect, opacity); break;
                case 4: DrawPetals(mesh, rect, opacity); break;
                case 5: DrawStars(mesh, rect, 46, opacity); break;
                case 6: DrawStars(mesh, rect, 58, opacity); break;
                case Fireworks: DrawFireworks(mesh, rect); break;
                case RedBanner: DrawBanner(mesh, rect, true); break;
                case GoldBanner: DrawBanner(mesh, rect, false); break;
                case Halo: Disc(mesh, rect.center, rect.size * .5f, Alpha(Gold, .6f), Alpha(Gold, 0), 36); break;
                case DiscStyle: Disc(mesh, rect.center, rect.size * .5f, color, color, 36); break;
                case Medallion:
                    Disc(mesh, rect.center, rect.size * .5f, Cream, Cream, 32);
                    Disc(mesh, rect.center, rect.size * .5f - Vector2.one * 2, MedallionCenter, MedallionEdge, 32);
                    break;
            }
        }

        private void DrawSteam(VertexHelper mesh, Rect rect, float opacity)
        {
            for (int i = 0; i < 6; i++)
            {
                float drift = Mathf.Repeat(_progress * 1.85f - i * .15f, 1);
                float fade = Mathf.Sin(Mathf.PI * drift) * opacity * Mathf.InverseLerp(.22f, .42f, _progress);
                Vector2 center = Point(rect, new Vector2(.42f, .67f)) +
                    new Vector2(Mathf.Sin(drift * 5 + i) * 9, drift * 51);
                Disc(mesh, center, Vector2.one * (2 + drift * 4), Alpha(Cream, fade), Alpha(Cream, 0), 10);
            }
        }

        private void DrawLight(VertexHelper mesh, Rect rect, float opacity)
        {
            float pulse = (.34f + .28f * Mathf.Sin(_progress * Mathf.PI * 4 - 1.2f)) * opacity * Mathf.Clamp01(_progress * 8);
            Disc(mesh, Point(rect, new Vector2(.03f, .43f)), new Vector2(rect.width * .43f, rect.height * .81f), Alpha(Amber, pulse), Alpha(Gold, 0), 32);
            Disc(mesh, Point(rect, new Vector2(.98f, .65f)), new Vector2(rect.width * .40f, rect.height * .82f), Alpha(Rose, pulse), Alpha(Rose, 0), 32);
            for (int i = 0; i < 12; i++)
            {
                float f = Mathf.Repeat(_progress * 1.3f + Noise(i, 3), 1);
                Vector2 point = Point(rect, new Vector2(Noise(i, 2), f * .95f));
                Disc(mesh, point, Vector2.one * (3 + 3 * Noise(i, 7)), Alpha(Gold, Mathf.Sin(f * Mathf.PI) * pulse), Alpha(Gold, 0), 10);
            }
        }

        private void DrawPetals(VertexHelper mesh, Rect rect, float opacity)
        {
            for (int i = 0; i < 26; i++)
            {
                float fall = _progress * (1.05f + .30f * Noise(i, 8)) - Noise(i, 12) * .52f;
                if (fall < 0 || fall > 1.05f) continue;
                float x = Noise(i, 1) + .05f * Mathf.Sin(14 * fall + i);
                Vector2 center = Point(rect, new Vector2(x, 1 - fall));
                Color color = Alpha(i % 4 == 0 ? Cream : Color.Lerp(Rose, Cream, Noise(i, 6) * .5f), opacity);
                float width = 3 + Noise(i, 3) * 3;
                Disc(mesh, center, new Vector2(width, width * .57f), color, Alpha(color, opacity * .65f), 10, i + fall * 5);
            }
        }

        private void DrawStars(VertexHelper mesh, Rect rect, int count, float opacity)
        {
            RadialStageGlow(mesh, rect, opacity);
            for (int i = 0; i < count; i++)
            {
                float fall = Mathf.Repeat(_progress * (.6f + Noise(i, 8) * .5f) - Noise(i, 2), 1);
                Vector2 center = Point(rect, new Vector2(Noise(i, 1) + .018f * Mathf.Sin(i + fall * 10), 1 - fall));
                float shimmer = .32f + .68f * Mathf.Abs(Mathf.Sin(i + _progress * (7 + 10 * Noise(i, 3))));
                float size = 2 + 7 * Noise(i, 5);
                Color tint = i % 9 == 0 ? Cyan : i % 7 == 0 && Style == 6 ? Rose : i % 3 == 0 ? Cream : Gold;
                Spark(mesh, center, size, Alpha(tint, opacity * shimmer));
            }
        }

        private void RadialStageGlow(VertexHelper mesh, Rect rect, float opacity)
        {
            Vector2 center = Point(rect, new Vector2(.44f, .59f));
            Color tint = Style == 6 ? Rose : Gold;
            Disc(mesh, center, rect.size * .56f, Alpha(tint, opacity * .26f), Alpha(tint, 0), 36);
        }

        private void DrawFireworks(VertexHelper mesh, Rect screen)
        {
            float scale = Mathf.Min(screen.width / 1920, screen.height / 1080);
            float seconds = _progress * 5;
            for (int burst = 0; burst < BurstCenters.Length; burst++)
            {
                float t = (seconds - .10f - burst * .51f) / 2.25f;
                if (t <= 0 || t >= 1) continue;
                var center = Point(screen, BurstCenters[burst]);
                float radius = (burst == 4 ? 200 : 266) * scale * UiFx.OutCubic(t);
                float opacity = Mathf.Clamp01(t * 10) * (1 - Mathf.SmoothStep(0, 1, t));
                int rays = 32 + burst * 2;
                for (int i = 0; i < rays; i++)
                {
                    float theta = (i + Noise(i, burst) * .62f) / rays * Mathf.PI * 2 + burst;
                    Vector2 direction = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta));
                    float length = radius * (.74f + .34f * Noise(i, burst + 9));
                    Vector2 end = center + direction * length + Vector2.down * (t * t * 28 * scale);
                    Color color = i % 3 != 0 ? Gold : burst % 2 == 0 ? Cyan : Rose;
                    Ray(mesh, center + direction * length * (.06f + .42f * t), end, scale * (1 + 2 * Noise(i, 10)), color, opacity);
                    Disc(mesh, end, Vector2.one * (1.8f * scale), Alpha(Cream, opacity), Alpha(Cream, opacity * .55f), 7);
                }
                Spark(mesh, center, (10 + (1 - t) * 20) * scale, Alpha(Cream, opacity));
            }
        }

        private static void DrawBanner(VertexHelper mesh, Rect rect, bool red)
        {
            Color edge = red ? Alpha(RedBannerEdge, .80f) : Alpha(GoldBannerEdge, .68f);
            Color center = red ? Alpha(RedBannerCenter, .98f) : Alpha(GoldBannerCenter, .94f);
            BannerHalf(rect.xMin, rect.center.x, edge, center);
            BannerHalf(rect.center.x, rect.xMax, center, edge);
            AssetTrendGraphic.Stroke(mesh, new Vector2(rect.xMin, rect.yMin + 1), new Vector2(rect.xMax, rect.yMin + 1), 1.4f, Alpha(Gold, .7f));
            AssetTrendGraphic.Stroke(mesh, new Vector2(rect.xMin, rect.yMax - 1), new Vector2(rect.xMax, rect.yMax - 1), 1.4f, Alpha(Gold, .7f));

            void BannerHalf(float left, float right, Color a, Color b)
            {
                int start = mesh.currentVertCount;
                mesh.AddVert(new Vector2(left, rect.yMin), a, Vector2.zero);
                mesh.AddVert(new Vector2(left, rect.yMax), a, Vector2.zero);
                mesh.AddVert(new Vector2(right, rect.yMax), b, Vector2.zero);
                mesh.AddVert(new Vector2(right, rect.yMin), b, Vector2.zero);
                mesh.AddTriangle(start, start + 1, start + 2);
                mesh.AddTriangle(start, start + 2, start + 3);
            }
        }

        private static void Disc(VertexHelper mesh, Vector2 center, Vector2 radius, Color core, Color edge, int count, float rotation = 0)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(center, core, Vector2.zero);
            for (int i = 0; i <= count; i++)
            {
                float theta = i * Mathf.PI * 2 / count;
                var point = new Vector2(radius.x * Mathf.Cos(theta), radius.y * Mathf.Sin(theta));
                if (rotation != 0)
                    point = new Vector2(Mathf.Cos(rotation) * point.x - Mathf.Sin(rotation) * point.y,
                        Mathf.Sin(rotation) * point.x + Mathf.Cos(rotation) * point.y);
                mesh.AddVert(center + point, edge, Vector2.zero);
                if (i != 0) mesh.AddTriangle(start, start + i, start + i + 1);
            }
        }

        private static void Spark(VertexHelper mesh, Vector2 center, float size, Color tint)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(center, tint, Vector2.zero);
            for (int i = 0; i <= 8; i++)
            {
                float angle = i * Mathf.PI / 4;
                float length = size * (i % 2 == 0 ? 1 : .24f);
                mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * length, tint, Vector2.zero);
                if (i > 0) mesh.AddTriangle(start, start + i, start + i + 1);
            }
        }

        private static void Ray(VertexHelper mesh, Vector2 start, Vector2 end, float width, Color color, float opacity)
        {
            if ((start - end).sqrMagnitude < .001f) return;
            int index = mesh.currentVertCount;
            var normal = Vector2.Perpendicular((end - start).normalized) * (width * .5f);
            var light = Color.Lerp(color, Cream, .38f);
            mesh.AddVert(start + normal * .22f, Alpha(color, opacity * .12f), Vector2.zero);
            mesh.AddVert(start - normal * .22f, Alpha(color, opacity * .12f), Vector2.zero);
            mesh.AddVert(end - normal, Alpha(light, opacity), Vector2.zero);
            mesh.AddVert(end + normal, Alpha(light, opacity), Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index + 2, index + 3, index);
        }

        private static Color Alpha(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);
        private static Vector2 Point(Rect rect, Vector2 normalized) =>
            new Vector2(rect.xMin + rect.width * normalized.x, rect.yMin + rect.height * normalized.y);
        private static float Noise(int index, int channel)
        {
            uint hash = unchecked((uint)index * 374761393u + (uint)channel * 668265263u);
            hash = unchecked((hash ^ (hash >> 13)) * 1274126177u);
            return ((hash ^ (hash >> 16)) & 65535) / 65535f;
        }
    }
}
