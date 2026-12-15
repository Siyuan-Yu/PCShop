using System;
using PCShopSell.Core.Session;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    internal sealed partial class LeisureBoardGraphic
    {
        public CoasterMatch Coasters;
        private static void DrawCoasters(VertexHelper mesh, Rect rect, CoasterMatch game)
        {
            float unit = rect.width / (float)CoasterMatch.Width;
            Vector2 P(double x, double y) => rect.min + new Vector2((float)x * unit, (float)y * rect.height / 240f);
            void Stroke(Vector2 a, Vector2 b, float size, Color tint) => Segment(mesh, a, b, size * unit, tint);
            void Dot(Vector2 p, float radius, Color tint) => Disc(mesh, p, radius * unit, tint, radius > 20 ? 52 : 24);
            Color brass = new Color32(239, 198, 122, 255), milk = new Color32(255, 240, 197, 255);
            Color dark = new Color32(17, 41, 38, 255), shadow = new Color32(11, 20, 18, 135);
            var ivory = new Color32(250, 245, 228, 255);
            Quad(mesh, rect.min, rect.max, new Color32(24, 73, 69, 255));
            for (int i = 1; i < 240; i += 2)
                Stroke(P(0, i), P(760, i), 1, new Color(1, 1, 1, .012f + (i % 7) * .003f));
            for (int y = 3; y <= 237; y += 234)
            {
                Stroke(P(0, y), P(760, y), 6, dark);
                Stroke(P(0, y), P(760, y), 1, brass);
                int dy = y == 3 ? 1 : -1;
                for (int x = 20; x <= 740; x += 20)
                    Stroke(P(x, y+4*dy), P(x, y + dy * (x%100 == 0 ? 15 : 8)), 1.25f, brass);
            }
            for (int i = 0; i < 24; i++)
                Stroke(P(94, 4 + i*10), P(94, 9 + i*10), 1.3f, new Color(1, .97f, .86f, .32f));
            var center = P(game.TargetX, game.TargetY);
            Dot(center, 70, brass); Dot(center, 68, dark);
            Dot(center, 53, milk); Dot(center, 51, new Color32(49, 100, 88, 255));
            Dot(center, 34, milk); Dot(center, 32, dark);
            Dot(center, 15, brass); Dot(center, 10, new Color32(202, 77, 51, 255));
            Dot(center, 3.5f, ivory);
            if (game.Aiming)
            {
                double dx = Math.Cos(game.Angle), dy = Math.Sin(game.Angle);
                Vector2 Point(double r) => P(CoasterMatch.StartX + dx * r, CoasterMatch.StartY + dy * r);
                double side = Math.Min((CoasterMatch.Width - CoasterMatch.Radius - CoasterMatch.StartX) / dx,
                    (CoasterMatch.StartY - CoasterMatch.Radius) / Math.Max(.00001, Math.Abs(dy)));
                double reach = Math.Min(side, game.Charging ? game.Range : 605);
                for (int j = 25; j < reach; j += 14)
                {
                    var p = Point(j);
                    if (!rect.Contains(p)) break;
                    Dot(p, game.Charging ? 2.4f : 1.7f, game.Charging ? milk : new Color(1, 1, .9f, .42f));
                }
                var end = Point(reach);
                if (game.Charging && rect.Contains(end))
                {
                    Dot(end, 9, ivory);
                    Dot(end, 6, game.Range > side ? new Color32(204, 84, 48, 255) : brass);
                }
            }
            void Ring(Vector2 pos, float radius, Color tint)
            {
                var prev = pos + Vector2.right * (radius * unit);
                for (int i = 1; i <= 32; i++)
                {
                    float a = Mathf.PI * 2 * i / 32;
                    var next = pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius * unit);
                    if (rect.Contains(next) && rect.Contains(prev)) Stroke(prev, next, 2, tint);
                    prev = next;
                }
            }
            if (game.Scoring || game.Done)
            {
                void Measure(CoasterMatch.Disc disc, bool ahead)
                {
                    var pos = P(disc.X, disc.Y);
                    var tint = ahead ? brass : milk;
                    tint.a = ahead ? .96f : .48f;
                    Stroke(pos, center, ahead ? 2.4f : 1.5f, tint);
                    if (!ahead) return;
                    float eased = 1 - Mathf.Pow(1 - (float)game.ScoreProgress, 3);
                    Ring(pos, 20, tint);
                    tint.a *= 1 - eased;
                    if (!game.Done) Ring(pos, 20 + 26 * eased, tint);
                }
                Measure(game.Player, game.LastPoint >= 0);
                Measure(game.Rival, game.LastPoint <= 0);
            }
            void Piece(CoasterMatch.Disc disc, Color edge, Color fill, bool yours)
            {
                Vector2 pos = P(disc.X, disc.Y);
                var last = pos;
                for (int i = 0; i < disc.TrailCount; i++)
                {
                    var point = disc.Previous(i);
                    var next = P(point.X, point.Y);
                    float fade = 1 - i / (float)disc.TrailCount;
                    Color tint = yours ? brass : fill;
                    tint.a = fade * .37f;
                    Stroke(last, next, fade * 20, tint);
                    last = next;
                }
                Dot(pos + new Vector2(1,-4)*unit, 17, shadow);
                Dot(pos + Vector2.down*2*unit, 16, dark);
                Dot(pos, 16, edge); Dot(pos, 13.8f, fill);
                Dot(pos, 11.5f, edge); Dot(pos, 10, fill);
                if (yours)
                {
                    Stroke(pos + new Vector2(-4,5)*unit, pos + new Vector2(4,0)*unit, 2.5f, edge);
                    Stroke(pos + new Vector2(-4,-5)*unit, pos + new Vector2(4,0)*unit, 2.5f, edge);
                }
                else Dot(pos, 4, edge);
            }
            Piece(game.Rival, ivory, new Color32(189, 75, 55, 255), false);
            if (!game.RivalTurn || game.Rival.X > 98) Piece(game.Player, brass, dark, true);
            if (game.ImpactLife > 0)
            {
                float life = (float)game.ImpactLife;
                var at = P(game.ImpactX, game.ImpactY);
                Color spark = milk;
                spark.a = life;
                Ring(at, 9 + 30 * (1 - life), spark);
                for (int i = 0; i < 8; ++i)
                {
                    var ray = new Vector2(Mathf.Cos(i * Mathf.PI / 4), Mathf.Sin(i * Mathf.PI / 4)) * unit;
                    var start = at + ray * (15 + 32 * (1 - life));
                    var end = start + ray * (life * 11);
                    if (rect.Contains(start) && rect.Contains(end)) Stroke(start, end, 2.2f, spark);
                }
            }
        }
    }
}
