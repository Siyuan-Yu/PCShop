using System;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    internal sealed partial class LeisureBoardGraphic : MaskableGraphic
    {
        public BilliardsPlay Billiards;
        private const float PoolLeft = .076f, PoolBottom = .14f, PoolWidth = .848f, PoolHeight = .72f;
        private static readonly Color[] PoolColors = {
            ArtDirection.Hex("F4EDDA"), ArtDirection.Hex("D6A554"), ArtDirection.Hex("748EAB"),
            ArtDirection.Hex("B15D49"), ArtDirection.Hex("7D6289"), ArtDirection.Hex("607C4C")
        };

        public static (double X, double Y) ToTable(Vector2 normalized) =>
            ((normalized.x - PoolLeft) / PoolWidth * BilliardsPlay.Width, (normalized.y - PoolBottom) / PoolHeight);

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            if (Coasters != null) DrawCoasters(mesh, rect, Coasters);
            else if (Billiards != null) DrawBilliards(mesh, rect, Billiards);
        }

        private static void DrawBilliards(VertexHelper mesh, Rect rect, BilliardsPlay pool)
        {
            Vector2 P(double x,double y) => new Vector2(rect.xMin + rect.width * (PoolLeft + PoolWidth * (float)x / 2),
                rect.yMin + rect.height * (PoolBottom + PoolHeight * (float)y));
            Quad(mesh,P(-.16,-.14),P(2.16,1.12),ArtDirection.Hex("34291F"));
            Quad(mesh,P(-.14,-.11),P(2.14,1.11),ArtDirection.Hex("825D3F"));
            Quad(mesh,P(-.035,-.037),P(2.035,1.037),ArtDirection.Hex("567F62"));
            Quad(mesh,P(0,0),P(2,1),ArtDirection.Hex("164D46"));
            Quad(mesh,P(.009,.01),P(1.991,.984),ArtDirection.Hex("236557"));
            Segment(mesh,P(-.10,1.091),P(2.10,1.091),3,ArtDirection.Hex("CB9357"));
            Segment(mesh,P(-.10,-.09),P(2.10,-.09),3,ArtDirection.Hex("4B3129"));
            Segment(mesh,P(-.018,.02),P(-.018,.98),3,ArtDirection.Hex("78A37D"));
            Segment(mesh,P(.15,.18),P(.15,.82),1,new Color(1,1,1,.12f));
            float scale = rect.height * PoolHeight;
            for(int i=1;i<8;i++)
            {
                Disc(mesh,P(i*.25,-.07),3,ArtDirection.Cream,8);
                Disc(mesh,P(i*.25,1.07),3,ArtDirection.Cream,8);
            }
            foreach(var pocket in BilliardsPlay.Pockets)
            {
                Disc(mesh,P(pocket.X,pocket.Y),scale*.061f,ArtDirection.Hex("BE9557"),24);
                Disc(mesh,P(pocket.X,pocket.Y),scale*.054f,ArtDirection.Hex("101C23"),24);
            }
            var cue = pool.Balls[0];
            if (!cue.Pocketed && !pool.Rolling && !pool.OpponentTurn && !pool.Finished)
            {
                Vector2 origin = P(cue.X, cue.Y);
                Vector2 direction = (P(pool.AimX,pool.AimY)-origin).normalized;
                if (direction.sqrMagnitude > .01f)
                {
                    float radius = scale * (float)BilliardsPlay.Radius;
                    float guide = LimitGuide(rect, pool, P, origin, direction, radius);
                    for (float d = radius + 4; d < guide; d += 18)
                        Segment(mesh,origin + direction * d,origin + direction * Mathf.Min(guide,d+9),2,ArtDirection.Hex("F0D08A"));
                    // Draw the cue ball at the end of the aim guide and keep power in peripheral view.
                    if (guide > radius * 2)
                    {
                        Vector2 target = origin + direction * guide;
                        Disc(mesh, target, radius, new Color(1, .98f, .84f, .22f), 24);
                        for (int i = 0; i < 24; i++)
                        {
                            float angle = i * Mathf.PI / 12;
                            Vector2 Edge(float a) => target + radius * new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                            Segment(mesh, Edge(angle), Edge(angle + Mathf.PI / 12), 1.6f, ArtDirection.Cream);
                        }
                    }
                    float force = Mathf.Clamp01((float)pool.Power);
                    if (force > 0)
                    {
                        Quad(mesh, P(.49,-.174), P(1.51,-.127), ArtDirection.Hex("172028"));
                        Quad(mesh, P(.5,-.164), P(.5+force,-.137), Color.Lerp(ArtDirection.Cream,ArtDirection.Hex("FF974A"),force));
                    }
                    float offset = radius + 8 + force*32;
                    Segment(mesh,origin-direction*(offset+138),origin-direction*offset,7,ArtDirection.Hex("CBA36B"));
                    Segment(mesh,origin-direction*(offset+15),origin-direction*offset,6,ArtDirection.Cream);
                }
            }
            for (int i = 0; i < pool.Balls.Length; i++)
            {
                var ball = pool.Balls[i];
                if (ball.Pocketed) continue;
                Vector2 point = P(ball.X,ball.Y);
                float radius = scale * (float)BilliardsPlay.Radius;
                Disc(mesh,point+new Vector2(2,-3),radius,ArtDirection.Hex("293D32"),20);
                var tint = PoolColors[i % PoolColors.Length];
                Disc(mesh,point,radius,Color.Lerp(tint,Color.black,.28f),24);
                Disc(mesh,point + new Vector2(-.07f,.12f)*radius,radius*.88f,tint,24);
                Disc(mesh,point+new Vector2(-radius*.25f,radius*.35f),radius*.24f,ArtDirection.Hex("F4E8C7"),10);
            }
        }

        private static float LimitGuide(Rect rect, BilliardsPlay pool, Func<double,double,Vector2> point,
            Vector2 origin, Vector2 axis, float radius)
        {
            float bound = (axis.x > 0 ? point(2,0).x - origin.x : point(0,0).x - origin.x) / (Mathf.Abs(axis.x) < 1e-4f ? .0001f : axis.x);
            float top = (axis.y > 0 ? point(0,1).y - origin.y : point(0,0).y - origin.y) / (Mathf.Abs(axis.y) < 1e-4f ? .0001f : axis.y);
            float distance = Mathf.Min(rect.width*.57f, Mathf.Abs(bound), Mathf.Abs(top));
            if (Mathf.Abs(axis.x) < 1e-4f) distance = Mathf.Min(rect.width*.57f, Mathf.Abs(top));
            if (Mathf.Abs(axis.y) < 1e-4f) distance = Mathf.Min(rect.width*.57f, Mathf.Abs(bound));
            for(int i=1;i<pool.Balls.Length;i++)
            {
                var ball = pool.Balls[i];
                if (ball.Pocketed) continue;
                Vector2 diff = point(ball.X,ball.Y) - origin;
                float along = Vector2.Dot(diff,axis);
                float side = diff.sqrMagnitude - along*along;
                if (along <= 0 || side >= radius*radius*4) continue;
                distance = Mathf.Min(distance,along-Mathf.Sqrt(Mathf.Max(0,radius*radius*4-side)));
            }
            return Mathf.Max(0,distance);
        }

        private static void Quad(VertexHelper mesh, Vector2 lower, Vector2 upper, Color tint)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(lower,tint,Vector2.zero);
            mesh.AddVert(new Vector2(upper.x,lower.y),tint,Vector2.zero);
            mesh.AddVert(upper,tint,Vector2.zero);
            mesh.AddVert(new Vector2(lower.x,upper.y),tint,Vector2.zero);
            mesh.AddTriangle(i,i+2,i+1);
            mesh.AddTriangle(i,i+3,i+2);
        }

        private static void Segment(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color tint)
        {
            Vector2 edge = b - a;
            Vector2 normal = new Vector2(-edge.y,edge.x).normalized * (width*.5f);
            int i=mesh.currentVertCount;
            mesh.AddVert(a-normal,tint,Vector2.zero);
            mesh.AddVert(b-normal,tint,Vector2.zero);
            mesh.AddVert(b+normal,tint,Vector2.zero);
            mesh.AddVert(a+normal,tint,Vector2.zero);
            mesh.AddTriangle(i,i+2,i+1);
            mesh.AddTriangle(i,i+3,i+2);
        }

        private static void Disc(VertexHelper mesh, Vector2 center, float radius, Color tint, int segments)
        {
            int start=mesh.currentVertCount;
            mesh.AddVert(center,tint,Vector2.zero);
            for(int i=0;i<segments;i++)
            {
                float angle=i*Mathf.PI*2/segments;
                mesh.AddVert(center + new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius,tint,Vector2.zero);
            }
            for(int i=0;i<segments;i++) mesh.AddTriangle(start,start+1+(i+1)%segments,start+i+1);
        }
    }
}
