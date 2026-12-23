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
        public bool Mirror;
        private Vector2 _brush = new Vector2(-64, 0);
        private readonly float[] _lift = new float[12];
        private bool _shown;
        private float _spin;
        private static readonly Color32 Brass = new Color32(245,188,94,255), Dark = new Color32(38,43,46,255);
        private static Vector2 Fan(int i) => new Vector2(i < 6 ? -70 : 70,0);
        private static Vector2 Dir(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        private static Vector2 Spot(int i) => Fan(i) + Dir(i * Mathf.PI / 3 + .12f * Mathf.Sin(i * 7.9f)) * (35 + 5 * Mathf.Sin(i * 4.3f));
        public void OnPointerDown(PointerEventData e) => Point(e, false);
        public void OnDrag(PointerEventData e) => Point(e, true);
        private void Point(PointerEventData e, bool drag)
        {
            if (e.button == PointerEventData.InputButton.Left &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,e.pressEventCamera,out var p))
                Sweep(p - rectTransform.rect.center,drag);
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
            if (redraw) { _spin = (_spin + dt * 4) % (Mathf.PI * 2); SetVerticesDirty(); }
        }

        private void Patch(VertexHelper v, Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 ink)
        {
            int n=v.currentVertCount;
            Vector2 o=rectTransform.rect.center;
            v.AddVert(o+a,ink,Vector2.zero); v.AddVert(o+b,ink,Vector2.zero);
            v.AddVert(o+c,ink,Vector2.zero); v.AddVert(o+d,ink,Vector2.zero);
            v.AddTriangle(n,n+1,n+2); v.AddTriangle(n,n+2,n+3);
        }

        private void Dot(VertexHelper v, Vector2 p, float r, Color32 c)
        {
            int n=v.currentVertCount, sides=r>22 ? 48 : 16;
            p+=rectTransform.rect.center;
            v.AddVert(p,c,Vector2.zero);
            for(int k=0;k<=sides;k++)
            {
                v.AddVert(p+Dir(k*(Mathf.PI*2/sides))*r,c,Vector2.zero);
                if(k>0) v.AddTriangle(n,n+k,n+k+1);
            }
        }

        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            for(int f=0;f<2;f++)
            {
                var p=Fan(f*6);
                bool clear=((Clean>>(6*f))&63)==63;
                Dot(v,p,65,new Color32(23,30,33,255));
                Dot(v,p,62,clear ? new Color32(119,213,173,255) : new Color32(132,148,149,255));
                Dot(v,p,59,Dark);
                for(int k=0;k<8;k++)
                {
                    float a=k*Mathf.PI/4+(clear ? _spin : 0);
                    Patch(v,p+Dir(a)*14,p+Dir(a+.43f)*54,p+Dir(a+1)*55,p+Dir(a+.65f)*14,new Color32(86,117,122,255));
                    Patch(v,p+Dir(a)*14,p+Dir(a+.43f)*54,p+Dir(a+.53f)*54,p+Dir(a+.15f)*14,new Color32(140,173,167,255));
                }
                Dot(v,p,19,Dark); Dot(v,p,15,Brass); Dot(v,p,7,new Color32(191,116,56,255));
                for(int k=0;k<4;k++) Dot(v,p+Dir(Mathf.PI*(.25f+.5f*k))*82,3,new Color32(183,185,179,255));
            }
            for(int i=0;i<12;i++)
            {
                float t=(Clean&(1<<i))==0 ? 1 : _lift[i];
                if(t<=0) continue;
                for(int k=0;k<12;k++)
                {
                    var pos=Spot(i)+Dir(i+k*2.4f)*(4+k*.85f+18*(1-t))+Vector2.up*(1-t)*21;
                    float size = (k<5 ? 9 : 5) + 2.7f*Mathf.Sin(i*1.3f + k*3.6f);
                    Dot(v,pos+Vector2.down*2,(size+1)*t,new Color32(117,91,72,190));
                    Dot(v,pos,size*t,k%3==0 ? new Color32(177,144,109,255) : new Color32(207,182,145,255));
                    Dot(v,pos+new Vector2(-2,3),1.6f*t,new Color32(255,220,159,255));
                }
            }
            if(Clean==Core.Session.GameSession.AllVents) return;
            var tip=_shown ? _brush : new Vector2(-116,18);
            Patch(v,tip+new Vector2(-17,3),tip+new Vector2(-7,21),tip+new Vector2(14,15),tip+new Vector2(12,-6),new Color32(255,241,196,255));
            Patch(v,tip+new Vector2(-7,21),tip+new Vector2(13,45),tip+new Vector2(20,42),tip+new Vector2(14,15),new Color32(213,91,55,255));
        }
    }
}
