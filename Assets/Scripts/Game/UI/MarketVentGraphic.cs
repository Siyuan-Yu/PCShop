using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    // Pointer and keyboard sweep the same physical path. Dirt lives on the outing, not the window.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MarketVentGraphic : MaskableGraphic, IPointerDownHandler, IDragHandler
    {
        public Func<int,bool> Brush;
        public int Clean;
        public bool Mirror, Turning;
        public int Pattern;
        private Vector2 _brush = new Vector2(-64, 0);
        private readonly float[] _lift = new float[12];
        internal float BoardScale => WalkPlayGraphic.BenchScale(rectTransform.rect)*1.47f;
        private float _pixels;
        private bool _shown;
        private float _spin;
        private static readonly Color32 Brass = new Color32(245,188,94,255), Dark = new Color32(38,43,46,255);
        private static Vector2 Fan(int i) => new Vector2(i < 6 ? -70 : 70,0);
        private static Vector2 Dir(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        private Vector2 Spot(int i) => Fan(i) + Dir(i * Mathf.PI / 3 + .12f * Mathf.Sin(i * 7.9f)
            + (Turning ? _spin : 0) + Pattern*.32f) * (35 + 7 * Mathf.Sin(i * 4.3f + Pattern));
        public void OnPointerDown(PointerEventData e) => Point(e, false);
        public void OnDrag(PointerEventData e) => Point(e, true);
        private void Point(PointerEventData e, bool drag)
        {
            if (e.button == PointerEventData.InputButton.Left &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,e.pressEventCamera,out var p))
                Sweep((p - rectTransform.rect.center)/BoardScale,drag);
        }

        public void Sweep(Vector2 p, bool drag)
        {
            if (Clean == Core.Session.GameSession.AllVents || Brush == null) return;
            p = new Vector2(Mathf.Clamp(p.x,-135,135),Mathf.Clamp(p.y,-63,63));
            var from = drag && _shown ? _brush : p;
            _shown = true;
            _brush = p;
            var delta = p - from;
            for (int i = 0; i < 12; ++i)
            {
                if ((Clean & (1 << i)) != 0) continue;
                float t = Mathf.Clamp01(Vector2.Dot(Spot(i) - from,delta) / Mathf.Max(1,delta.sqrMagnitude));
                if ((Spot(i) - from - t * delta).sqrMagnitude < 31 * 31) Clear(i);
            }
            SetVerticesDirty();
        }

        private void Clear(int i)
        {
            if ((Clean & (1 << i)) == 0 && Brush(i))
            {
                Clean |= 1 << i;
                _lift[i] = 1;
            }
        }

        public void Tick(Vector2 move, float dt)
        {
            if (move != Vector2.zero) Sweep(_brush + move.normalized * (260 * dt),true);
            bool redraw = Clean != 0;
            for (int i=0;i<12;i++)
            {
                if (_lift[i] <= 0) continue;
                _lift[i] = Mathf.Max(0,_lift[i] - dt * 2.5f);
                if (_lift[i] == 0 && Mirror) Clear(i < 6 ? i + 6 : i - 6);
            }
            if (redraw || Turning)
            {
                _spin = (_spin + dt * (Turning && Clean != Core.Session.GameSession.AllVents ? .88f : 4f)) % (Mathf.PI * 2);
                SetVerticesDirty();
            }
        }

        private void Patch(VertexHelper v, Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 ink)
        {
            int n=v.currentVertCount;
            Vector2 o=rectTransform.rect.center;
            v.AddVert(o+a*_pixels,ink,Vector2.zero); v.AddVert(o+b*_pixels,ink,Vector2.zero);
            v.AddVert(o+c*_pixels,ink,Vector2.zero); v.AddVert(o+d*_pixels,ink,Vector2.zero);
            v.AddTriangle(n,n+1,n+2); v.AddTriangle(n,n+2,n+3);
        }

        private void Dot(VertexHelper v, Vector2 p, float r, Color32 c)
        {
            int n=v.currentVertCount, sides=r>22 ? 48 : 16;
            p=p*_pixels+rectTransform.rect.center;
            r*=_pixels;
            v.AddVert(p,c,Vector2.zero);
            for(int k=0;k<=sides;k++)
            {
                v.AddVert(p+Dir(k*(Mathf.PI*2/sides))*r,c,Vector2.zero);
                if(k>0) v.AddTriangle(n,n+k,n+k+1);
            }
        }

        private void Blade(VertexHelper mesh, Vector2 hub, float angle)
        {
            // Sweep the edge back toward the rim, with a rolled highlight on the lip.
            Vector2 At(float t,float u)
            {
                float r=Mathf.Lerp(13,55,t)-3.2f*t*t*Mathf.Pow(2*u-1,2);
                float a=angle+.56f*t*t+u*Mathf.Lerp(.85f,.56f,t);
                return hub+Dir(a)*r;
            }
            for(int i=0;i<7;i++)
            {
                float t=i/7f, n=(i+1)/7f;
                var lit=Color32.Lerp(new Color32(57,73,78,255),new Color32(110,139,134,255),t);
                Patch(mesh,At(t,0),At(n,0),At(n,1),At(t,1),lit);
                Patch(mesh,At(t,0),At(n,0),At(n,.084f),At(t,.084f),new Color32(215,205,166,209));
                Patch(mesh,At(t,.78f),At(n,.78f),At(n,1),At(t,1),new Color32(34,46,45,75));
            }
        }

        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            _pixels=BoardScale;
            for(int f=0;f<2;f++)
            {
                var p=Fan(f*6);
                bool clear=((Clean>>(6*f))&63)==63;
                Dot(v,p+new Vector2(3,-4),69,new Color32(43,28,16,108));
                Dot(v,p,68,new Color32(76,51,35,255));
                Dot(v,p+Vector2.up,66,new Color32(215,182,125,255));
                Dot(v,p,65,new Color32(23,30,33,255));
                Dot(v,p,62,clear ? new Color32(119,213,173,255) : new Color32(132,148,149,255));
                Dot(v,p,59,Dark);
                for(int k=0;k<8;k++)
                {
                    float a=k*Mathf.PI/4+(clear || Turning ? _spin : 0);
                    Blade(v,p,a);
                }
                Dot(v,p,20,Dark);
                Dot(v,p,18,new Color32(135,83,40,255));
                Dot(v,p+Vector2.up,16,Brass);
                Dot(v,p+new Vector2(-1,2),13,new Color32(253,209,136,255));
                Dot(v,p,10,new Color32(177,115,64,255));
                Dot(v,p,8,new Color32(111,76,52,255));
                Dot(v,p+new Vector2(-1,1),6,new Color32(232,181,105,255));
                Dot(v,p+new Vector2(-3,3),2,new Color32(255,240,201,255));
                for(int k=0;k<4;k++)
                {
                    var pin=p+Dir(Mathf.PI*(.25f+.5f*k))*82;
                    Dot(v,pin+Vector2.down,6,Dark);
                    Dot(v,pin,5,Brass);
                    Dot(v,pin+new Vector2(-1,1),3,new Color32(255,218,155,255));
                    var a=Dir(.55f+k)*3.6f;
                    Patch(v,pin-a,pin-a+Vector2.up*1.5f,pin+a+Vector2.up*1.5f,pin+a,Dark);
                }
            }
            for(int i=0;i<12;i++)
            {
                float t=(Clean&(1<<i))==0 ? 1 : _lift[i];
                if(t<=0) continue;
                var center=Spot(i);
                for(int k=0;k<25;k++)
                {
                    var pos=center+Dir(i+k*2.4f)*(2+k*.68f+21*(1-t))+Vector2.up*(1-t)*21;
                    float size=(9-.31f*k+1.16f*Mathf.Sin(i*1.3f+k*3.6f))*t;
                    Dot(v,pos+Vector2.down,1.25f*size,new Color32(94,72,54,73));
                    Dot(v,pos,size,k%3==0 ? new Color32(188,163,128,124) : new Color32(225,207,171,136));
                    Dot(v,pos+new Vector2(-2,3),(k%4*.44f+.56f)*t,new Color32(255,230,188,198));
                }
            }
            if(Clean==Core.Session.GameSession.AllVents) return;
            var tip=_shown ? _brush : new Vector2(-116,18);
            var shaft=Dir(1.1f);
            var across=Vector2.Perpendicular(shaft);
            Vector2 Point(float x,float y) => tip+across*x+shaft*y;
            void Strip(float a,float b,float low,float high,Color32 color)
                => Patch(v,Point(a,low),Point(a,high),Point(b,high),Point(b,low),color);
            Strip(-10,5,15,52,new Color32(56,29,14,102));
            Strip(-6,6,18,52,new Color32(112,48,27,255));
            Strip(-5,5,19,52,new Color32(189,82,42,255));
            Strip(2,4,22,51,new Color32(237,129,73,255));
            Dot(v,Point(0,52),6,new Color32(164,69,36,255));
            Dot(v,Point(0,52),2.4f,Dark);
            for(int i=0;i<11;i++)
            {
                var root=Point((i-5)*1.86f,18);
                var end=Point((i-5)*2.8f,-3+1.6f*Mathf.Sin(i*5));
                var off=across*1.5f;
                Patch(v,end-off,root-off,root+off,end+off,i%2==0 ? new Color32(244,218,160,255) : new Color32(208,166,103,255));
            }
            Strip(-11,11,13,24,new Color32(91,55,36,255));
            Strip(-10,10,14,23,Brass);
            Strip(-10,10,15,16,Dark); Strip(4,7,14,23,new Color32(255,229,171,255));
        }
    }
}
