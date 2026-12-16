using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    // All coordinates are derived from one score scale. Layout can change a bearing, never a score radius.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class FriendshipOrbitView : MaskableGraphic, IBeginDragHandler, IDragHandler, IScrollHandler
    {
        internal static readonly int[] Thresholds = {80,60,40,20,0};
        internal static readonly Color32[] Inks = {
            new(83,114,102,255), new(110,128,112,255), new(158,119,63,255), new(123,144,153,255), new(155,139,125,255)
        };
        private static readonly Color32[] Paper = {
            new(227,237,225,255),new(237,240,229,255),new(248,239,217,255),new(237,240,237,255),new(246,242,233,255)
        };
        private const int Segments = 144;
        private readonly List<Node> _nodes = new();
        private readonly List<Text> _ticks = new();
        private Sprite _disc;
        private AvatarPreview _avatar;
        private Action<ContactInfo> _selectionChanged;
        private Action<float> _zoomChanged;
        private Vector2 _pan;
        private float _zoom=1;
        private Node _selected, _me;
        private bool _ready;
        private static float Radius(int score) => .13f + .87f * (1 - Mathf.Clamp01(score / 100f));
        private Vector2 Axes => new(Mathf.Max(1,rectTransform.rect.width*.47f), Mathf.Max(1,rectTransform.rect.height*.445f));
        private static int Tier(int value) => Array.FindIndex(Thresholds, t=>value>=t);
        private sealed class Node
        {
            public ContactInfo Person;
            public RectTransform Root;
            public Image Rim, Plate;
            public Text Caption;
            public Vector2 Position;
            public int Hidden;
        }

        internal void Initialize(IEnumerable<ContactInfo> people, string selected, Func<string,Texture2D> portrait,
            Sprite disc, string outfit, Action<ContactInfo> select, Action<float> zoomChanged)
        {
            _disc=disc; _selectionChanged=select; _zoomChanged=zoomChanged;
            Texture avatar=null;
            if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                _avatar=new AvatarPreview(portrait:true);
                _avatar.Render(outfit); avatar=_avatar.Texture;
            }
            _me=MakeNode(null,avatar);
            foreach(var person in people.OrderByDescending(c=>c.Level).ThenBy(c=>c.Id,StringComparer.Ordinal))
            {
                var node=MakeNode(person,portrait(person.Id));
                _nodes.Add(node);
                if(person.Id==selected) _selected=node;
            }
            _selected ??= _nodes.FirstOrDefault();
            foreach(int value in Thresholds)
            {
                var label=Ui.Label(transform,value.ToString(),15,TextAnchor.MiddleCenter,Ui.Dim);
                label.rectTransform.sizeDelta=new Vector2(40,22);_ticks.Add(label);
            }
            _ready=true;
            Arrange(); Refresh(); _selectionChanged(_selected?.Person);
        }

        private Node MakeNode(ContactInfo person, Texture texture)
        {
            var rt=Ui.Rect(transform,person==null?"Player":"Node_"+person.Id);
            var rim=rt.gameObject.AddComponent<Image>();rim.sprite=_disc;
            var face=Ui.Rect(rt,"Portrait").Fill(2);
            var mask=face.gameObject.AddComponent<Image>();mask.sprite=_disc;mask.raycastTarget=false;
            face.gameObject.AddComponent<Mask>().showMaskGraphic=true;
            var raw=Ui.Rect(face,"Image").Fill().gameObject.AddComponent<RawImage>();
            raw.texture=texture;raw.raycastTarget=false;
            if (person == null) raw.uvRect = new Rect(.17f, .3f, .67f, .63f);
            else if (!GameUi.TryFrameBust(raw, 1f)) raw.uvRect = new Rect(.20f, .55f, .60f, .45f);
            var plate=Ui.FlatPanel(rt,"Name",Ui.ButtonBg);
            var caption=Ui.Label(plate.transform,"",16,TextAnchor.MiddleCenter);
            caption.rectTransform.Fill();caption.horizontalOverflow=HorizontalWrapMode.Overflow;
            var node=new Node{Person=person,Root=rt,Rim=rim,Plate=plate,Caption=caption};
            if(person!=null)
            {
                var b=rt.gameObject.AddComponent<Button>();b.targetGraphic=rim;
                b.onClick.AddListener(()=>Choose(node));
            }
            return node;
        }

        private void Choose(Node node)
        {
            if(node.Hidden>0 && _zoom<MaxZoom) ScaleBy(1.75f, Point(node));
            _selected=node;Refresh();_selectionChanged(node.Person);
        }

        private float MaxZoom => Mathf.Max(4,_nodes.Count*.7f);
        private Vector2 Point(Node node) => Vector2.Scale(node.Position,Axes)*_zoom + _pan;
        // Maximise separation on the person's ellipse. A spatial index bounds the work for large rosters.
        private void Arrange()
        {
            var grid=new Dictionary<Vector2Int,List<Vector2>>();
            Vector2Int Cell(Vector2 p)=>new(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.y));
            void Add(Vector2 p)
            {
                var cell=Cell(p);
                if(!grid.TryGetValue(cell,out var bucket))grid[cell]=bucket=new List<Vector2>();
                bucket.Add(p);
            }
            Add(Vector2.zero);
            var aspect=Axes; aspect.x/=98;aspect.y/=78;
            for(int i=0;i<_nodes.Count;i++)
            {
                var n=_nodes[i];float radius=Radius(n.Person.Level),best=-1;
                for(int j=0;j<60;j++)
                {
                    float angle=i*2.39996f+j*(2*Mathf.PI/60);
                    var unit=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius;
                    var p=Vector2.Scale(unit,aspect);float space=4f;
                    var cell=Cell(p);
                    for(int x=-2;x<=2;x++)for(int y=-2;y<=2;y++)
                        if(grid.TryGetValue(cell+new Vector2Int(x,y),out var bucket))
                            foreach(var other in bucket)space=Mathf.Min(space,(p-other).sqrMagnitude);
                    if(p.x>0 && Mathf.Abs(p.y)<.36f) space*=.12f;
                    if(space<=best)continue;
                    best=space;n.Position=unit;
                }
                Add(Vector2.Scale(n.Position,aspect));
            }
        }

        private void Refresh()
        {
            if(!_ready)return;
            SetVerticesDirty();
            // Nearby badges share one visible target until zoom separates their centres.
            var occupied=new Dictionary<Vector2Int,List<Node>>();
            var visible=new List<Node>();
            var bounds=rectTransform.rect;
            var cellSize=new Vector2(_zoom>1.3f?109:78,_zoom>1.3f?78:66);
            void Show(Node node)
            {
                Vector2 p=Point(node);node.Hidden=0;
                if(Mathf.Abs(p.x)>bounds.width/2+70 || Mathf.Abs(p.y)>bounds.height/2+70)
                {node.Root.gameObject.SetActive(false);return;}
                var cell=new Vector2Int(Mathf.FloorToInt(p.x/cellSize.x),Mathf.FloorToInt(p.y/cellSize.y));
                for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)
                {
                    if(!occupied.TryGetValue(cell+new Vector2Int(x,y),out var bucket))continue;
                    foreach(var other in bucket)
                    {
                        var delta=p-Point(other);
                        if(Mathf.Abs(delta.x)>=cellSize.x || Mathf.Abs(delta.y)>=cellSize.y)continue;
                        other.Hidden++;node.Root.gameObject.SetActive(false);return;
                    }
                }
                if(!occupied.TryGetValue(cell,out var group))occupied[cell]=group=new List<Node>();
                group.Add(node);visible.Add(node);
            }
            if(_selected!=null)Show(_selected);
            foreach(var n in _nodes)if(n!=_selected)Show(n);
            foreach(var n in visible)Style(n);
            Style(_me);
            for(int i=0;i<_ticks.Count;i++)_ticks[i].rectTransform.anchoredPosition=
                _pan+new Vector2(Radius(Thresholds[i])*Axes.x*_zoom,-14);
            _zoomChanged?.Invoke(_zoom);
        }

        private void Style(Node node)
        {
            bool me=node.Person==null, active=node==_selected;
            float size=me?70:active?56:_zoom>1.3f?58:43;
            node.Root.gameObject.SetActive(true);
            node.Root.anchoredPosition=Point(node);node.Root.sizeDelta=new Vector2(size,size);
            node.Rim.color=active||me?Ui.SelectionEdge:Inks[Tier(node.Person.Level)];
            node.Plate.color=active||me?Ui.SelectionSurface:Ui.ButtonBg;
            string title=GameText.Translate(me ? "我" : node.Person.Name);
            if(!me && (_zoom>1.3f||active)) title+=" "+node.Person.Level;
            if(node.Hidden>0) title+=" +"+node.Hidden;
            node.Caption.text=title;
            float width=Mathf.Max(me?48:70,node.Caption.preferredWidth+12);
            node.Plate.rectTransform.Anchor(.5f,0,.5f,0,-width/2,-22,-width/2,-1);
        }

        internal void ScaleBy(float factor,Vector2 anchor)
        {
            float zoom=Mathf.Clamp(_zoom*factor,1,MaxZoom);
            _pan=anchor-((anchor-_pan)*(zoom/_zoom));_zoom=zoom;ClampPan();Refresh();
        }
        internal void ResetView(){_zoom=1;_pan=Vector2.zero;Refresh();}
        public void OnScroll(PointerEventData e)
        {
            var camera = e.enterEventCamera ?? canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,e.position,camera,out var at);
            ScaleBy(Mathf.Pow(1.2f,e.scrollDelta.y),at);
        }
        public void OnBeginDrag(PointerEventData e){e.eligibleForClick=false;}
        public void OnDrag(PointerEventData e)
        {
            var camera = e.pressEventCamera ?? canvas.worldCamera;
            Vector2 delta = e.delta / Mathf.Max(.01f, canvas.scaleFactor);
            if (camera != null &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, e.position, camera, out var now) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, e.position - e.delta, camera, out var previous))
                delta = now - previous;
            _pan += delta;
            ClampPan();
            Refresh();
        }
        private void ClampPan()
        {
            var extent=Axes*_zoom;
            _pan=new Vector2(Mathf.Clamp(_pan.x,-extent.x,extent.x),Mathf.Clamp(_pan.y,-extent.y,extent.y));
        }
        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if(_ready){Arrange();ClampPan();Refresh();}
        }
        protected override void OnDestroy(){_avatar?.Destroy();base.OnDestroy();}

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect=rectTransform.rect;
            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color32 tint)
            {
                int start=vh.currentVertCount;
                vh.AddVert(a,tint,Vector2.zero);vh.AddVert(b,tint,Vector2.zero);
                vh.AddVert(c,tint,Vector2.zero);vh.AddVert(d,tint,Vector2.zero);
                vh.AddTriangle(start,start+1,start+2);vh.AddTriangle(start,start+2,start+3);
            }
            Quad(rect.min,new Vector2(rect.xMin,rect.yMax),rect.max,new Vector2(rect.xMax,rect.yMin),Ui.PaperStock);
            var axes=Axes*_zoom;
            for(int tier=4;tier>=0;tier--)
            {
                float radius=Radius(Thresholds[tier]);
                var prev=_pan+Vector2.right*axes.x*radius;
                for(int j=1;j<=Segments;j++)
                {
                    float a=j*(2*Mathf.PI/Segments);
                    var dir=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                    var next=_pan+Vector2.Scale(dir,axes)*radius;
                    int idx=vh.currentVertCount;
                    vh.AddVert(_pan,Paper[tier],Vector2.zero);vh.AddVert(next,Paper[tier],Vector2.zero);
                    vh.AddVert(prev,Paper[tier],Vector2.zero);vh.AddTriangle(idx,idx+1,idx+2);
                    var outward=new Vector2((next-prev).y,-(next-prev).x).normalized*.85f;
                    Quad(prev,next,next+outward,prev+outward,Color.Lerp(Paper[tier],Inks[tier],.64f));
                    prev=next;
                }
            }
            var end=_pan+Vector2.right*axes.x;
            Quad(_pan,end,end+Vector2.up,_pan+Vector2.up,Ui.FlatCardEdge);
            for(int value=0;value<100;value+=5)
            {
                var p=_pan+Vector2.right*axes.x*Radius(value);
                float h=value%20==0?4:2;
                Quad(p+Vector2.down*h,p+Vector2.up*h,p+new Vector2(1,h),p+new Vector2(1,-h),Ui.PaperBorder);
            }
        }
    }
}
