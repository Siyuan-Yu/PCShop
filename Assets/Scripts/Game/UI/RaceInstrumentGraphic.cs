using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RaceInstrumentGraphic : MaskableGraphic
    {
        public enum Kind { Course, Drivers, Speed }
        private Kind _kind;
        private RaceSimulation _race;
        private Vector2 _min, _max;
        private static readonly Color Gold = new Color32(253,195,66,255);
        private static readonly Color Silver = new Color32(205,216,214,255);
        private static readonly Color Slate = new Color32(77,91,96,255);

        public void Bind(RaceSimulation race, Kind kind)
        {
            raycastTarget = false;
            _race = race;
            _kind = kind;
            _min = new Vector2(float.MaxValue, float.MaxValue);
            _max = -_min;
            foreach (var p in race.Track.Points)
            {
                var v = new Vector2((float)p.X,(float)p.Y);
                _min = Vector2.Min(_min,v);
                _max = Vector2.Max(_max,v);
            }
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_race == null) return;
            Rect rect = rectTransform.rect;
            if (_kind == Kind.Speed)
            {
                const int ticks = 60;
                float radius = Mathf.Min(rect.width,rect.height)*.46f;
                // Stay on one scale for the whole race, including tuned supercars.
                double range = System.Math.Ceiling(_race.Model.Speed / 60) * 60;
                Vector2 pivot = rect.center;
                int hub = vh.currentVertCount;
                Color backing = new Color32(20,31,39,230);
                vh.AddVert(pivot,backing,Vector2.zero);
                for (int j=0;j<=80;j++)
                {
                    float a=j*Mathf.PI/40;
                    vh.AddVert(pivot+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(radius+7),backing,Vector2.zero);
                    if(j>0) vh.AddTriangle(hub,hub+j,hub+j+1);
                }
                for (int i=0; i<ticks; i++)
                {
                    float angle = (220 - i * (260f/(ticks-1))) * Mathf.Deg2Rad;
                    var normal = new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                    Line(pivot+normal*(radius-(i%5==0 ? 13 : 7)),pivot+normal*radius,3.4f,
                        i < _race.DisplayKph/range*ticks ? Gold : Slate);
                }
                return;
            }
            var size = _max-_min;
            float scale = Mathf.Min((rect.width-20)/Mathf.Max(1,size.x),(rect.height-20)/Mathf.Max(1,size.y));
            Vector2 Map(MapPoint p) => rect.center + (new Vector2((float)p.X,(float)p.Y)-(_max+_min)*.5f)*scale;
            if (_kind == Kind.Course)
            {
                var points = _race.Track.Points;
                for (int i=0;i<points.Length;i++) Line(Map(points[i]),Map(points[(i+1)%points.Length]),3,Silver);
                var origin = Map(points[0]);
                var normal = Vector2.Perpendicular((Map(points[1])-origin).normalized);
                Line(origin+normal*5,origin-normal*5,3,Color.white);
            }
            else
            {
                for (int i=0;i<_race.RivalProgress.Length;i++)
                    Dot(Map(_race.RivalPosition(i,out _)),3.4f,Silver);
                var driver = Map(new MapPoint(_race.X,_race.Y));
                Dot(driver,7,Color.black);
                Dot(driver,5.3f,Gold);
            }

            void Line(Vector2 a,Vector2 b,float width,Color tint)
            {
                var n=Vector2.Perpendicular((b-a).normalized)*width*.5f;
                int start=vh.currentVertCount;
                vh.AddVert(a+n,tint,Vector2.zero); vh.AddVert(b+n,tint,Vector2.zero);
                vh.AddVert(b-n,tint,Vector2.zero); vh.AddVert(a-n,tint,Vector2.zero);
                vh.AddTriangle(start,start+1,start+2); vh.AddTriangle(start,start+2,start+3);
            }
            void Dot(Vector2 c,float radius,Color tint)
            {
                int start=vh.currentVertCount;
                vh.AddVert(c,tint,Vector2.zero);
                for(int j=0;j<=12;j++)
                {
                    float a=j*Mathf.PI/6;
                    vh.AddVert(c+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius,tint,Vector2.zero);
                    if(j>0) vh.AddTriangle(start,start+j,start+j+1);
                }
            }
        }
    }
}
