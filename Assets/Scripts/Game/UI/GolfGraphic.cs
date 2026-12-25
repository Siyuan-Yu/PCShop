using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace PCShopSell.Game.UI
{
    // The same ink, cream and ochre as the town HUD. Geometry lets the pointer,
    // the coach's arc and the wind sock follow the simulation at any scale.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class GolfGraphic : MaskableGraphic, IPointerEnterHandler, IPointerExitHandler
    {
        internal enum Part { Club, Wind, Flag, Shots, Compass, Swing, Pointer }

        private Part _part;
        private int _index, _count;
        private float _value, _low, _high, _time;
        private bool _holding, _hover;
        private VertexHelper _mesh;
        private Vector2 _center;
        private float _scale;
        private static readonly Color32 Ink = new(64,50,39,255), Leaf = new(73,112,83,255),
            Clay = new(174,67,43,255), Honey = new(228,171,70,255),
            White = new(255,253,242,255), Pale = new(218,207,185,255),
            Shadow = new(39,28,20,65);

        internal static GolfGraphic Add(Transform parent, Part part, int index = 0)
        {
            var graphic = Ui.Rect(parent, part.ToString()).Fill().gameObject.AddComponent<GolfGraphic>();
            graphic._part = part;
            graphic._index = index;
            graphic.raycastTarget = part == Part.Swing;
            return graphic;
        }

        public override bool Raycast(Vector2 screenPoint, Camera eventCamera)
        {
            if (!base.Raycast(screenPoint, eventCamera) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out var p))
                return false;
            var rect = rectTransform.rect;
            return (p - rect.center).magnitude <= .49f * Mathf.Min(rect.width, rect.height);
        }

        public void OnPointerEnter(PointerEventData data) { _hover = true; SetVerticesDirty(); }
        public void OnPointerExit(PointerEventData data) { _hover = false; SetVerticesDirty(); }

        protected override void OnDisable()
        {
            _hover = false;
            base.OnDisable();
        }

        internal void SetShots(int completed, int count)
        {
            if (_index == completed && _count == count) return;
            _index = completed;
            _count = count;
            SetVerticesDirty();
        }

        internal void SetValue(float value, float low = 0, float high = 0, bool holding = false)
        {
            if (value == _value && low == _low && high == _high && holding == _holding) return;
            _value = value;
            _low = low;
            _high = high;
            _holding = holding;
            SetVerticesDirty();
        }

        private void Update()
        {
            if (_part != Part.Wind) return;
            _time = Time.unscaledTime;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            _center = rect.center;
            _scale = Mathf.Min(rect.width,rect.height)/100;
            if (_scale <= 0) return;
            _mesh = vh;
            switch (_part)
            {
                case Part.Club: Club(); break;
                case Part.Wind: Windsock(); break;
                case Part.Flag: Flag(); break;
                case Part.Swing: Swing(); break;
                case Part.Compass: _scale = rect.width/310; Compass(); break;
                case Part.Shots: _scale = rect.width/122; Shots(); break;
                case Part.Pointer:
                    Tri(new Vector2(-45,23),new Vector2(45,23),new Vector2(0,-28),Ui.Chrome);
                    break;
            }
            _mesh = null;
        }

        private void V(Vector2 p,Color c) => _mesh.AddVert(_center+p*_scale,c,Vector2.zero);
        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color inner, Color outer)
        {
            int i=_mesh.currentVertCount;
            V(a,inner); V(b,outer); V(c,outer); V(d,inner);
            _mesh.AddTriangle(i,i+1,i+2);
            _mesh.AddTriangle(i,i+2,i+3);
        }
        private void Tri(Vector2 a,Vector2 b,Vector2 c,Color ink)
        {
            int i=_mesh.currentVertCount;
            V(a,ink); V(b,ink); V(c,ink);
            _mesh.AddTriangle(i,i+1,i+2);
        }
        private void Line(Vector2 a,Vector2 b,float width,Color color)
        {
            var v = Vector2.Perpendicular(b-a).normalized;
            var w = width*.5f*v;
            Quad(a-w,a+w,b+w,b-w,color,color);
            var clear = color;
            clear.a = 0;
            var edge = .86f/_scale * v;
            Quad(a+w,a+w+edge,b+w+edge,b+w,color,clear);
            Quad(b-w,b-w-edge,a-w-edge,a-w,color,clear);
        }
        private static Vector2 Unit(float degrees)
        {
            float a=degrees*Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(a),Mathf.Cos(a));
        }

        private void Oval(float x,float y,float w,float h,Color color)
        {
            var center = new Vector2(x,y);
            int count = Mathf.Clamp((int)(w*_scale*1.45f),12,100);
            var clear = color;
            clear.a = 0;
            var v = Vector2.up;
            var a = center + v*h;
            for (int i=1; i<=count; i++)
            {
                var next = Unit(i*360f/count);
                var b = center + Vector2.Scale(next,new Vector2(w,h));
                Tri(center,a,b,color);
                Quad(a,a+v*(.85f/_scale),b+next*(.85f/_scale),b,color,clear);
                a=b; v=next;
            }
        }

        private void Band(float inside,float outside,float start,float end,Color color)
        {
            int steps=Mathf.CeilToInt((end-start)*120);
            var prev=Unit(start*264-132);
            for (int i=1;i<=steps;i++)
            {
                var next=Unit(Mathf.Lerp(start,end,(float)i/steps)*264-132);
                Quad(prev*inside,prev*outside,next*outside,next*inside,color,color);
                prev=next;
            }
        }

        private void Swing()
        {
            Oval(0,-1.6f,49,49,Shadow);
            Oval(0,0,48.5f,48.5f,Ink);
            Oval(0,0,47.2f,47.2f,Ui.PaperStock);
            Oval(0,0,45.5f,45.5f,Ui.Chrome);
            Band(35,43,0,1,Ui.ChromeEdge);
            if (_holding) Band(35,43,0,_value,Honey);
            for(int i=0;i<=20;i++)
            {
                var d=Unit(i*13.2f-132);
                Line(d*(i%5==0?35:40),d*43,i%5==0?1.1f:.48f,White);
            }
            if (_high>_low)
            {
                Band(34,44,_low,_high,Leaf);
                Band(35,43,_low,_high,new Color32(147,203,137,255));
            }
            Oval(0,0,32,32,Ink);
            Oval(0,0,30.7f,30.7f,Ui.FlatHotEdge);
            bool inZone = _holding && _low < _high && _value >= _low && _value <= _high;
            Color fill = inZone ? new Color32(179,221,158,255) : _holding ? Ui.SelectionSurface :
                _hover ? Ui.ChromeGold : Honey;
            Oval(0,1.2f,30,29.6f,fill);
            if (!_holding)
            {
                // A lacquered tee and a dimpled ball, kept out of the caption.
                Oval(0,-5,10,1.6f,new Color32(132,74,27,150));
                Tri(new Vector2(-6,3),new Vector2(6,3),new Vector2(0,-7),Ink);
                Tri(new Vector2(-4,3),new Vector2(4,3),new Vector2(0,-4),Clay);
                Oval(0,12,12.8f,12.8f,Ink);
                Oval(0,12,11.7f,11.7f,new Color32(213,203,183,255));
                Oval(-1.45f,13.55f,10,9.5f,White);
                for(int j=0;j<3;j++)
                    for(int i=-2;i<=2;i++)
                    {
                        float x=i*3.42f+j%2*1.6f;
                        float y=j*3.25f+4.85f+x*x*.034f;
                        if (x*x+(y-12)*(y-12)<98 && (j<2 || i>0))
                            Oval(x,y,.81f,.7f,new Color32(154,142,126,165));
                    }
            }
            var needle=Unit((_holding?_value:0)*264-132);
            var side=Vector2.Perpendicular(needle);
            if (!_holding) return;
            Tri(needle*31,needle*48+side*4.8f,needle*48-side*4.8f,Ink);
            Tri(needle*32,needle*47+side*4,needle*47-side*4,White);
            Tri(needle*34,needle*46+side*3,needle*46-side*3,Clay);
        }

        private void Flag()
        {
            Oval(0,-26,45,16,Ink);
            Oval(0,-24,43,13,Leaf);
            Oval(-3,-20,38,11,new Color32(155,179,109,255));
            Oval(-8,-22,12,4,Ink);
            var pole=new Vector2(-8,-21);
            Line(pole,new Vector2(-8,43),6,Ink);
            Line(pole,new Vector2(-8,43),2,White);
            Tri(new Vector2(-7,43),new Vector2(42,28),new Vector2(-7,9),Ink);
            Tri(new Vector2(-5,39),new Vector2(33,28),new Vector2(-5,14),Clay);
            Tri(new Vector2(-4,38),new Vector2(28,28),new Vector2(-4,32),new Color32(236,130,77,255));
        }

        private void Windsock()
        {
            float dir = Mathf.Sign(_value);
            var basePoint = new Vector2(-26*dir,-38);
            var peak = new Vector2(basePoint.x,37);
            Line(basePoint,peak,6,Ink);
            Line(basePoint,peak,2,Ui.WoodBoard);
            Line(basePoint+Vector2.left*12,basePoint+Vector2.right*12,5,Ink);
            Oval(peak.x,peak.y,4,4,Ink);
            var mouth = peak+new Vector2(10*dir,-12);
            float phase = _time*(3+Mathf.Abs(_value));
            Vector2 Point(float t,float edge)
            {
                float drop = Mathf.Clamp(30-6*Mathf.Abs(_value),6,27);
                return mouth+new Vector2(dir*60*t, (15-7*t)*edge - t*t*drop + Mathf.Sin(phase-t*4)*t*6);
            }
            Line(peak,Point(0,1),3,Ink);
            Line(peak-Vector2.up*30,Point(0,-1),3,Ink);
            for(int i=0; i<5;i++)
            {
                var a=Point(i*.2f,-1); var b=Point(i*.2f,1);
                var c=Point((i+1)*.2f,1); var d=Point((i+1)*.2f,-1);
                var fabric = i%2==0 ? Clay : White;
                Quad(a,b,c,d,Color.Lerp(fabric,Ink,.26f),fabric);
                Line(b,c,3,Ink); Line(a,d,3,Ink);
            }
            Line(Point(1,1),Point(1,-1),3,Ink);
            Oval(mouth.x,mouth.y,5,16,Ink);
            Oval(mouth.x,mouth.y,2.5f,12,new Color32(125,49,37,255));
        }

        private void Club()
        {
            bool wood = _index==1, wedge = _index==2;
            float left = wood ? -16 : -23;
            var neck = new Vector2(left,-12);
            var top = new Vector2(wedge ? -40 : -34,44);
            Line(neck,top,10,Ink);
            Line(neck,top,5,Pale);
            Line(Vector2.Lerp(neck,top,.73f),top,11,Ink);
            Line(Vector2.Lerp(neck,top,.76f),top,6,wood?Clay:Leaf);
            Oval(1,-36,40,6,Shadow);
            if (wood)
            {
                Oval(7,-10,38,28,Ink);
                Oval(7,-10,35,25,new Color32(128,66,36,255));
                Oval(5,-4,33,20,new Color32(175,94,50,255));
                Oval(0,0,20,11,new Color32(210,139,71,255));
                Line(new Vector2(-10,4),new Vector2(6,6),3,Ui.SelectionSurface);
                Oval(30,-15,14,19,Ink);
                Oval(30,-15,11,16,new Color32(146,129,103,255));
                for(int i=-1;i<=1;i++)Line(new Vector2(24,i*7-15),new Vector2(37,i*7-14),2,Ink);
                return;
            }
            var toe=new Vector2(25,wedge ? 1 : -10);
            var a = new Vector2(-23,-7); var b = toe + Vector2.up*19;
            var c = new Vector2(27,-35); var d = new Vector2(-20,-35);
            Color steel = wedge ? new Color32(165,128,68,255) : new Color32(95,111,113,255);
            Color face = wedge ? new Color32(237,198,123,255) : new Color32(199,209,201,255);
            Oval(toe.x,toe.y-6,22,wedge?31:22,Ink);
            Oval(-21,-21,15,16,Ink);
            Quad(a,b,c,d,Ink,Ink);
            Oval(toe.x,toe.y-6,19,wedge?27:19,steel);
            Oval(-21,-21,12,12,steel);
            Quad(a,b-Vector2.up*3,c+Vector2.up*2,d+Vector2.up*2,steel,steel);
            Line(a,b,3,Ink);
            var p = new Vector2(-17,-12);var q = b+new Vector2(-1,-6);
            var r = new Vector2(22,-26);var s = new Vector2(-17,-26);
            Quad(p,q,r,s,face,face);
            Oval(24,wedge?-6:-12,14,wedge?20:14,face);
            Line(p,q,2,White);
            for(int i=1;i<=3;i++)
            {
                var start=Vector2.Lerp(p,s,i*.25f);
                var end=Vector2.Lerp(q,r,i*.25f)+Vector2.right*6;
                Line(start,end,1.7f,steel);
            }
        }

        private void Shots()
        {
            int n=Mathf.Clamp(_count,1,8);
            float gap = Mathf.Min(29,120f/n), r = gap*.34f;
            for (int i=0;i<n;i++)
            {
                float x = -61 + (i+.5f)*gap;
                Oval(x,0,r,r,i==_index?Ui.FlatHotEdge:Ui.FlatButtonEdge);
                Oval(x,0,r-2,r-2,i<_index ? Leaf : i==_index ? Honey : Ui.PaperStock);
                if (i<_index)
                {
                    Line(new Vector2(x-r*.5f,0),new Vector2(x-r*.11f,-r*.34f),1.8f,White);
                    Line(new Vector2(x-r*.11f,-r*.34f),new Vector2(x+r*.43f,r*.35f),1.8f,White);
                }
                else Oval(x-r*.28f,r*.29f,r*.26f,r*.22f,White);
            }
        }

        private void Compass()
        {
            for(int i=-10; i<=10; i++)
            {
                float x=i*14.1f;
                float y=4-x*x*.00062f;
                Line(new Vector2(x,y),new Vector2(x,y+(i%5==0?18:9)),i%5==0?3:2,
                    i==0 ? Ui.ChromeGold : Ui.ChromeDim);
            }
            float dx = Mathf.Clamp(_value/50,-1,1)*141;
            float dy = 4-dx*dx*.00062f;
            Tri(new Vector2(dx-12,dy-14),new Vector2(dx+12,dy-14),new Vector2(dx,dy+5),Ui.ChromeInk);
            Tri(new Vector2(dx-8,dy-12),new Vector2(dx+8,dy-12),new Vector2(dx,dy+1),Clay);
        }
    }
}
