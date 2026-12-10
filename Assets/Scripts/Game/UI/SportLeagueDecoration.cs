using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    /// <summary>Non-interactive, locally sized artwork shared by the four league tabs.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class SportLeagueDecoration : MaskableGraphic
    {
        internal enum Part { Title, Column, InnerColumn, Pitch, RaceLane, RaceStation, TableRow, TacticsPitch }
        internal const float RaceIdentityWidth = .59f;

        private static readonly Color32 Chalk = new Color32(239, 236, 210, 255);
        private static readonly Color32 FlagLight = new Color32(233, 228, 219, 255);
        private static readonly Color32 CurbRed = new Color32(164, 74, 64, 255);
        private static readonly Color32 CurbLight = new Color32(230, 221, 206, 255);
        private static readonly Color32 Grass = new Color32(182, 185, 137, 255);
        private static readonly Color32 CutGrass = new Color32(166, 173, 123, 255);
        private static readonly Color32 Asphalt = new Color32(96, 91, 86, 255);
        // Checker edges measured at the center of each row in the supplied design.
        private static readonly int[] TitleChecksTop =
        {
            283, 301, 319, 337, 354, 372, 390, 408, 425, 443, 460, 476, 491, 507,
            522, 537, 552, 568, 582, 597, 612, 627, 641, 656, 670, 684, 698, 713,
            728, 744, 760, 775, 791, 806, 822, 838, 854, 869, 885, 899
        };

        private static readonly int[] TitleChecksBottom =
        {
            278, 289, 296, 314, 332, 350, 368, 386, 403, 421, 438, 455, 471, 487,
            502, 518, 533, 548, 563, 578, 593, 608, 622, 637, 651, 666, 680, 694,
            709, 724, 740, 755, 771, 786, 802, 817, 833, 849, 865, 878
        };

        private static readonly int[] BoardChecksTop =
        {
            847, 857, 863, 870, 882, 893, 905, 917, 929, 941, 953, 965,
            977, 989, 1000, 1012, 1024, 1036, 1048, 1059, 1071, 1081
        };

        private static readonly int[] BoardChecksBottom =
        {
            840, 851, 864, 876, 887, 899, 911, 923, 935, 947, 959, 971,
            983, 995, 1006, 1018, 1030, 1041, 1053, 1064, 1076, 1085
        };

        private static readonly float[] MownStrips =
        {
            0, .072f, .164f, .217f, .317f, .407f, .594f, .677f, .878f, .955f
        };

        private static Texture2D _grain;

        private Part _part;
        private bool _football, _emphasized;

        internal static Color TitleColor(bool football) => football
            ? new Color32(73, 86, 57, 255) : new Color32(55, 51, 45, 255);

        private static Color32 PanelPaper(bool football) => football
            ? new Color32(246, 239, 223, 255) : new Color32(249, 245, 238, 255);

        internal static RectTransform Add(Transform parent, Part part, bool football, bool emphasized = false)
        {
            var rect = Ui.Rect(parent, "LeagueDecoration" + part);
            rect.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rect.SetAsFirstSibling();
            var graphic = rect.gameObject.AddComponent<SportLeagueDecoration>();
            graphic.raycastTarget = false;
            graphic._part = part;
            graphic._football = football;
            graphic._emphasized = emphasized;
            return rect.Fill();
        }

        public override Texture mainTexture => _grain != null ? _grain : _grain = BuildGrain();

        private static Texture2D BuildGrain()
        {
            const int size = 64;
            var pixels = new Color32[size * size];
            var rng = new System.Random(131);
            for (int i = 0; i < pixels.Length; i++)
            {
                byte value = (byte)rng.Next(249, 256);
                pixels[i] = new Color32(value, value, value, 255);
            }
            pixels[0] = Color.white;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "League matte grain",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect area = GetPixelAdjustedRect();
            if (area.width < 2 || area.height < 2) return;
            switch (_part)
            {
                case Part.Title:
                    DrawTitle(mesh, area);
                    break;
                case Part.Column:
                case Part.InnerColumn:
                    DrawColumn(mesh, area);
                    break;
                case Part.Pitch:
                    DrawPitch(mesh, area);
                    break;
                case Part.TacticsPitch:
                    DrawPitch(mesh, new Rect(-area.height / 2, -area.width / 2, area.height, area.width));
                    for (int i = 0; i < mesh.currentVertCount; i++)
                    {
                        var vertex = new UIVertex();
                        mesh.PopulateUIVertex(ref vertex, i);
                        var position = vertex.position;
                        vertex.position = new Vector3(area.center.x - position.y, area.center.y + position.x, position.z);
                        mesh.SetUIVertex(vertex, i);
                    }
                    break;
                case Part.RaceLane:
                    DrawRaceLane(mesh, area);
                    break;
                case Part.RaceStation:
                    DrawStation(mesh, area);
                    break;
                case Part.TableRow:
                    DrawTableRow(mesh, area);
                    break;
            }
        }

        private void DrawTitle(VertexHelper mesh, Rect area)
        {
            if (_football)
            {
                Rect markings = new Rect(area.x + area.width * .125f, area.y + area.height * .052f,
                    area.width * .743f, area.height * .667f);
                Rect turf = Inset(area, 8, 2);
                Fill(mesh, turf, (Color32)TitleColor(true), true);
                Stroke(mesh, markings.min, new Vector2(markings.xMin, markings.yMax), 2f, Chalk);
                Stroke(mesh, new Vector2(markings.xMin, markings.yMax), markings.max, 2f, Chalk);
                Stroke(mesh, markings.max, new Vector2(markings.xMax, markings.yMin), 2f, Chalk);
                Vector2 center = new Vector2(Mathf.Lerp(markings.xMin, markings.xMax, .507f), markings.yMin);
                Stroke(mesh, center, new Vector2(center.x, markings.yMax), 2f, Chalk);
                Arc(mesh, center, markings.height * .76f, 0, 180, 2f, Chalk);
                Arc(mesh, new Vector2(markings.xMin, markings.yMax), markings.height * .56f, -90, 0, 2f, Chalk);
                Arc(mesh, markings.max, markings.height * .56f, 180, 270, 2f, Chalk);
                foreach (float side in new[] { .115f, .886f })
                {
                    float x = Mathf.Lerp(markings.xMin, markings.xMax, side);
                    Stroke(mesh, new Vector2(x, markings.yMin), new Vector2(x, markings.yMax), 1.55f, Chalk);
                }
                return;
            }

            TraceChecks(mesh, area, TitleChecksTop, 87, 1105, .456f, .758f, 5.2f, 299, 868, 32);
            TraceChecks(mesh, area, TitleChecksBottom, 87, 1105, .168f, .456f, 5.2f, 299, 868, 32);
            Fill(mesh, new Rect(area.x + area.width * .156f, area.y + area.height * .773f,
                area.width * .61f, area.height * .062f), CurbRed, true);
        }

        private void DrawColumn(VertexHelper mesh, Rect area)
        {
            Rect body = Inset(area, 2, 2);
            Color32 paper = PanelPaper(_football);
            bool innerTab = _part == Part.InnerColumn;
            Fill(mesh, body, innerTab ? Color32.Lerp(paper, _football ? Grass : Asphalt, .13f) : paper, true);
            float headerHeight = Mathf.Min(43, body.height);
            var header = new Rect(body.x, body.yMax - headerHeight, body.width, headerHeight);
            var headingColor = _football ? new Color32(204, 204, 170, 255) : new Color32(55, 52, 45, 255);
            if (_football)
            {
                if (innerTab)
                    DrawMownStrips(mesh, body, Color32.Lerp(paper, CutGrass, .20f));
                Fill(mesh, header, headingColor, true);
                Outline(mesh, body, 1.45f, Chalk);
                Fill(mesh, new Rect(body.x, header.yMin, body.width, 1.2f), Chalk);
                return;
            }

            Fill(mesh, header, headingColor, true);

            if (body.height > headerHeight + 16)
                Curbs(mesh, new Rect(body.x, body.y, body.width, body.height - headerHeight), 7.5f, true);
            if (_emphasized && header.width > 176)
            {
                TraceChecks(mesh, header, BoardChecksTop, 717, 463, .402f, .753f, 5.5f, 874, 1054, 26);
                TraceChecks(mesh, header, BoardChecksBottom, 717, 463, .120f, .402f, 5.5f, 874, 1054, 26);
            }
        }

        private static void DrawPitch(VertexHelper mesh, Rect area)
        {
            Fill(mesh, area, Grass, true);
            DrawMownStrips(mesh, area, CutGrass);

            Rect markings = Inset(area, 12, 10);
            if (markings.width < 30 || markings.height < 22) return;
            var chalk = new Color32(241, 240, 210, 217);
            const float widthLine = 2.6f;
            Outline(mesh, markings, widthLine, chalk);
            Stroke(mesh, new Vector2(markings.center.x, markings.yMin),
                new Vector2(markings.center.x, markings.yMax), widthLine, chalk);
            float radius = Mathf.Min(markings.height * .24f, markings.width * .11f);
            Arc(mesh, markings.center, radius, 0, 360, widthLine, chalk);
            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? 1 : -1;
                float x = side == 0 ? markings.xMin : markings.xMax;
                float inner = Mathf.Min(markings.width * .101f, 70);
                float boxHeight = markings.height * .58f;
                float goalHeight = markings.height * .318f;
                float goalWidth = inner * .36f;
                Outline(mesh, new Rect(Mathf.Min(x, x + sign * inner), markings.center.y - boxHeight / 2,
                    inner, boxHeight), widthLine, chalk);
                Outline(mesh, new Rect(Mathf.Min(x, x + sign * goalWidth), markings.center.y - goalHeight / 2,
                    goalWidth, goalHeight), widthLine, chalk);
                Arc(mesh, new Vector2(x + sign * inner * .72f, markings.center.y), boxHeight * .25f,
                    side == 0 ? -59 : 121, side == 0 ? 59 : 239, widthLine, chalk);
                Arc(mesh, new Vector2(x + sign * inner * .66f, markings.center.y), 3, 0, 360, 3.5f, chalk);
                Arc(mesh, new Vector2(x, markings.yMin), 10, side == 0 ? 0 : 90, side == 0 ? 90 : 180, widthLine, chalk);
                Arc(mesh, new Vector2(x, markings.yMax), 10, side == 0 ? -90 : 180, side == 0 ? 0 : 270, widthLine, chalk);
            }
        }

        private static void DrawMownStrips(VertexHelper mesh, Rect area, Color32 color)
        {
            for (int stripe = 0; stripe < MownStrips.Length; stripe += 2)
            {
                float left = MownStrips[stripe];
                float right = MownStrips[stripe + 1];
                Fill(mesh, new Rect(area.x + left * area.width, area.y,
                    (right - left) * area.width, area.height), color, true);
            }
        }

        private static void DrawRaceLane(VertexHelper mesh, Rect area)
        {
            Fill(mesh, area, Asphalt, true);
            // Keep the existing driver label over a light card. The open lane stays on its right.
            float cardWidth = area.width * RaceIdentityWidth;
            Rect identity = new Rect(area.x, area.y, cardWidth, area.height);
            Fill(mesh, identity, new Color32(242, 231, 210, 255), true);
            Curbs(mesh, identity, 3.5f);
            float x = Mathf.Lerp(area.x, area.xMax, .74f);
            for (float y = area.y + 5; y < area.yMax - 5; y += 21)
                Fill(mesh, new Rect(x - 1.8f, y, 3.6f, Mathf.Min(11, area.yMax - 5 - y)), CurbLight);
        }

        private static void DrawStation(VertexHelper mesh, Rect area)
        {
            Fill(mesh, area, new Color32(71, 63, 53, 255), true);
            var strip = new Rect(area.x, area.y, area.width, 5);
            for (float x = strip.x; x < strip.xMax; x += 20)
            {
                var left = new Vector2(x, strip.y);
                var right = new Vector2(Mathf.Min(x + 10, strip.xMax), strip.y);
                var shift = new Vector2(4, strip.height);
                Quad(mesh, left, Vector2.Min(left + shift, strip.max), Vector2.Min(right + shift, strip.max),
                    right, FlagLight, false);
            }
        }

        private void DrawTableRow(VertexHelper mesh, Rect area)
        {
            if (_emphasized)
            {
                var selected = _football ? new Color32(239, 219, 176, 255) : new Color32(242, 221, 178, 255);
                Fill(mesh, Inset(area, 0, 1), selected);
                Fill(mesh, new Rect(area.x, area.y + 1, 3, area.height - 2), new Color32(179, 128, 57, 255));
            }
            else
            {
                Color32 line = _football ? new Color32(238, 233, 209, 255) : new Color32(220, 213, 199, 255);
                Fill(mesh, new Rect(area.x, area.y, area.width, 1), line);
            }
        }

        private static void TraceChecks(VertexHelper mesh, Rect area, int[] edges, float left, float width,
            float bottom, float top, float slant, float fadeStart, float fadeEnd, float fadeLength)
        {
            float xScale = area.width / width;
            float yMin = Mathf.Lerp(area.yMin, area.yMax, bottom);
            float yMax = Mathf.Lerp(area.yMin, area.yMax, top);
            for (int i = 0; i < edges.Length; i += 2)
            {
                float x0 = area.x + (edges[i] - left) * xScale;
                float x1 = area.x + (edges[i + 1] - left) * xScale;
                float center = (edges[i] + edges[i + 1]) * .5f;
                var tint = FlagLight;
                tint.a = (byte)(Mathf.Clamp01(1 + Mathf.Min((center - fadeStart) / fadeLength,
                    (fadeEnd - center) / fadeLength)) * 255);
                float shear = slant * xScale * .5f;
                Quad(mesh, new Vector2(x0 - shear, yMin), new Vector2(x0 + shear, yMax),
                    new Vector2(x1 + shear, yMax), new Vector2(x1 - shear, yMin), tint, true);
            }
        }

        private static void Curbs(VertexHelper mesh, Rect area, float width, bool panel = false)
        {
            float horizontalTile = panel ? 73 : 28;
            if (panel)
            {
                CurbEdge(mesh, new Rect(area.x, area.yMin, area.width, width), horizontalTile);
                CurbEdge(mesh, new Rect(area.x, area.yMax - width, area.width, width), horizontalTile);
            }
            else
            {
                for (float x = area.x; x < area.xMax; x += horizontalTile)
                {
                    float length = Mathf.Min(horizontalTile, area.xMax - x);
                    var tint = (Mathf.RoundToInt((x - area.x) / horizontalTile) & 1) == 0 ? CurbRed : CurbLight;
                    Fill(mesh, new Rect(x, area.yMin, length, width), tint, true);
                    Fill(mesh, new Rect(x, area.yMax - width, length, width), tint, true);
                }
            }

            const float tile = 28;
            for (float y = area.y + width; y < area.yMax - width; y += tile)
            {
                float length = Mathf.Min(tile, area.yMax - width - y);
                var tint = (Mathf.RoundToInt((y - area.y - width) / tile) & 1) == 0 ? CurbLight : CurbRed;
                Fill(mesh, new Rect(area.xMin, y, width, length), tint, true);
                Fill(mesh, new Rect(area.xMax - width, y, width, length), tint, true);
            }
        }

        private static void CurbEdge(VertexHelper mesh, Rect edge, float tile)
        {
            Fill(mesh, edge, CurbRed, true);
            for (float x = edge.x + tile * .27f; x < edge.xMax; x += tile)
            {
                float end = Mathf.Min(x + tile * .33f, edge.xMax);
                float shear = edge.height * .58f;
                Quad(mesh, new Vector2(x, edge.yMin), new Vector2(Mathf.Min(x + shear, edge.xMax), edge.yMax),
                    new Vector2(Mathf.Min(end + shear, edge.xMax), edge.yMax), new Vector2(end, edge.yMin), CurbLight, true);
            }
        }

        private static Rect Inset(Rect area, float x, float y) =>
            new Rect(area.x + x, area.y + y, area.width - 2 * x, area.height - 2 * y);

        private static void Outline(VertexHelper mesh, Rect area, float width, Color32 color)
        {
            var lowerRight = new Vector2(area.xMax, area.yMin);
            var upperLeft = new Vector2(area.xMin, area.yMax);
            Stroke(mesh, area.min, lowerRight, width, color);
            Stroke(mesh, lowerRight, area.max, width, color);
            Stroke(mesh, area.max, upperLeft, width, color);
            Stroke(mesh, upperLeft, area.min, width, color);
        }

        private static void Arc(VertexHelper mesh, Vector2 center, float radius, float start, float end,
            float width, Color32 color)
        {
            int sides = Mathf.Max(6, Mathf.CeilToInt((end - start) / 9));
            Vector2 Point(float angle) => center + new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad),
                Mathf.Sin(angle * Mathf.Deg2Rad)) * radius;
            Vector2 previous = Point(start);
            for (int i = 1; i <= sides; i++)
            {
                Vector2 current = Point(Mathf.Lerp(start, end, (float)i / sides));
                Stroke(mesh, previous, current, width, color);
                previous = current;
            }
        }

        private static void Stroke(VertexHelper mesh, Vector2 from, Vector2 to, float width, Color32 color)
        {
            var normal = Vector2.Perpendicular(to - from).normalized * (width / 2);
            Quad(mesh, from - normal, from + normal, to + normal, to - normal, color, false);
        }

        private static void Fill(VertexHelper mesh, Rect area, Color32 color, bool texture = false)
        {
            if (area.width <= 0 || area.height <= 0) return;
            Quad(mesh, area.min, new Vector2(area.xMin, area.yMax), area.max,
                new Vector2(area.xMax, area.yMin), color, texture);
        }

        private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
            Color32 color, bool texture)
        {
            int index = mesh.currentVertCount;
            Vector2 Uv(Vector2 position) => texture ? position / 51 : Vector2.one / 128;
            mesh.AddVert(a, color, Uv(a));
            mesh.AddVert(b, color, Uv(b));
            mesh.AddVert(c, color, Uv(c));
            mesh.AddVert(d, color, Uv(d));
            mesh.AddTriangle(index, index + 1, index + 2);
            mesh.AddTriangle(index + 2, index + 3, index);
        }
    }
}
