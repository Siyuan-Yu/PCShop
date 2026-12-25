using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using PCShopSell.Core.Session;
using Rule = PCShopSell.Core.Session.GameSession.OutingRule;
using Kind = PCShopSell.Core.Session.GameSession.TablePlay;

namespace PCShopSell.Game.UI
{
    // Coordinates are relative to the illustration, not the screen. Share the existing dishes and shadows.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class TablePlayGraphic : MaskableGraphic, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        internal GameSession.TablePlan Plan;
        internal bool Done;
        internal Vector2 Focus, Destination;
        private Vector2 _cursor, _offset;
        private float _time, _fill, _miss, _flash, _focusTime;
        private bool _held, _second;
        private RectTransform _otherDish, _served;
        private Vector2 _servedDestination;
        private readonly RawImage[] _snapshots = new RawImage[2];
        private float _serveTime;
        private bool _topDown;

        private bool Photos => Plan.Rule is Rule.FoodColours or Rule.FoodCards;
        private float _nextToast;
        private float Level => _second ? .77f : Plan.Fill;
        private bool Duo => Plan.Rule is Rule.TeaForTwo or Rule.DoubleToast or Rule.MenuPhotos or Rule.LunchBox || Photos;
        internal float Reaction => Mathf.Sin(Mathf.PI * Mathf.Clamp01(_flash / .56f));
        private RectTransform _dish;
        private Func<bool> _finish;
        private const float Height = 540;
        private float Width;
        private float _scale = 1;
        private Vector2 Size => new(Width, Height);
        private Kind Game => Plan.Game;

        internal void Begin(GameSession.TablePlan plan, RectTransform dish, bool closeup, bool windowSeat, bool done, Func<bool> finish)
        {
            Width = Height * transform.parent.GetComponent<AspectRatioFitter>().aspectRatio;
            Plan = plan;
            _topDown = closeup;
            _finish = finish;
            _dish = dish;
            if (Photos || plan.Rule is Rule.MenuPhotos or Rule.LunchBox)
            {
                int next = plan.Rule switch
                {
                    Rule.LunchBox => plan.Dish == 0 ? 1 : 0,
                    Rule.FoodCards => plan.Dish == 2 ? 2 : 0,
                    _ => 1
                };
                _otherDish = (RectTransform)dish.parent.GetChild(next);
                if (Photos)
                {
                    PhotoCard(_dish,0);
                    PhotoCard(_otherDish,1);
                }
            }
            Focus = Vector2.Scale(Size, (dish.anchorMin + dish.anchorMax) * .5f);
            _scale = closeup ? 1f : windowSeat ? .57f : .73f;
            Destination = !closeup ? new Vector2(Width * (windowSeat ? .52f : .654f), windowSeat ? 109 : 76) : Game switch
            {
                Kind.PassDish => new Vector2(Width * (plan.Dish == 1 ? .296f : .239f), 330),
                Kind.Pour => new Vector2(Width * .222f, 314),
                _ => new Vector2(Width * .208f, 303)
            };
            if (plan.Rule == Rule.LunchBox)
                Destination = new Vector2(Width*(closeup ? .119f : windowSeat ? .531f : .633f), closeup ? 262 : windowSeat ? 115 : 76);
            if (plan.Rule==Rule.LunchBox && closeup)
            {
                var center=Destination+new Vector2(60,-2);
                _objects=MarketArtLayer.Create(transform.parent,"outing_meal",
                    art=>art.Place(new Rect(43,8,686,331),center,258,125),Width);
                _objects.transform.SetSiblingIndex(dish.parent.GetSiblingIndex());
            }
            else if (Photos || Game is Kind.Toast or Kind.Hotpot or Kind.Pour)
            {
                _objects=MarketArtLayer.Create(transform.parent,"outing_meal",PaintTable,Width);
                _objects.transform.SetSiblingIndex(transform.GetSiblingIndex());
            }
            if (Game == Kind.Snapshot) _cursor = Photos ? new Vector2(Width*.55f,Height*.29f) : new Vector2(Width*.29f,Height*.46f);
            else _cursor = Focus;
            Done = done;
            if (done)
            {
                if (plan.Rule == Rule.LunchBox)
                {
                    NextServing();
                    _dish = _otherDish;
                    _serveTime = 1;
                }
                RevealPhotos(true);
                _second = Duo;
                _fill = Level;
                raycastTarget = false;
            }
        }

        private Vector2 Card(int i) => new(Width * (_topDown ? .232f : .104f) + 88*i, _topDown ? 382 : 359);
        private void PhotoCard(RectTransform plate, int i)
        {
            var center = Vector2.Scale(Card(i),new Vector2(1/Width,1/Height));
            var span = new Vector2(35/Width,27/Height);
            var picture = Ui.Rect(transform, "MenuSample").Anchor(center.x-span.x,center.y-span.y,center.x+span.x,center.y+span.y)
                .gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            picture.texture = plate.GetComponentInChildren<RawImage>(true)?.texture;
            _snapshots[i] = picture;
            picture.enabled = picture.texture != null && Plan.Rule == Rule.FoodCards;
        }

        private void RevealPhotos(bool both)
        {
            if (Plan.Rule != Rule.FoodColours) return;
            for (int i=0; i<(both ? 2 : 1); i++)
            {
                var photo = _snapshots[i];
                if (photo == null || photo.texture == null || photo.enabled) continue;
                photo.enabled = true;
                UiFx.Pop(photo.rectTransform,.15f,.25f);
            }
        }

        internal string Controls => Done ? "还可以聊聊天，或继续吃饭" : Game switch
        {
            Kind.Pour => "按住添茶，倒到金线松手",
            Kind.Hotpot => "豆腐浮起时点击锅面",
            Kind.Toast => "两只杯子靠近时点击",
            Kind.Snapshot => "拖动取景框对准菜肴",
            _ => "把菜拖到金圈里"
        };
        internal string Shortcut => Game switch
        {
            Kind.Pour => "按住空格",
            Kind.Snapshot => "WASD / 方向键",
            Kind.PassDish => "点一下菜盘",
            _ => "空格"
        };
        internal string Hint => Done ? Plan.Reply : _miss > 0 && _second && Plan.Rule == Rule.TeaForTwo
            ? "左边那杯够了，右边再试一次。" : _miss > 0 ? Game switch
        {
            Kind.Pour => "慢一点，照着金线再来。",
            Kind.Hotpot => "还没浮起来，再等一等。",
            Kind.Toast => "差一点，再碰一次。",
            Kind.PassDish => "是那边那盘，再试试？",
            _ => Plan.Ask
        } : !_second ? Plan.Ask : Plan.Rule switch
        {
            Rule.TeaForTwo => "换右边这杯，倒到高一点的金线。",
            Rule.DoubleToast => "第二下快一点，跟上我！",
            Rule.FoodColours => "金黄色的那一盘呢？",
            Rule.FoodCards => "对，下一张图里是哪一盘？",
            Rule.LunchBox => Plan.Dish==0 ? "再递一下豆腐，就齐了。" : "还差一份米饭。",
            _ => "再拍右边这碟豆腐，凑成一组。"
        };

        private float Pulse => .5f - .5f * Mathf.Cos(Plan.Rule == Rule.DoubleToast && _second
            ? Mathf.PI + (_time - _nextToast - .16f) * 4.65f : _time * 2.95f);
        internal bool Ready => Game == Kind.Hotpot ? Pulse > .73f : _time >= _nextToast && Pulse > .86f;
        private bool Local(PointerEventData e, out Vector2 p)
        {
            bool ok = RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, e.position, e.pressEventCamera, out p);
            p = (p - rectTransform.rect.min) * (Height / Mathf.Max(1,rectTransform.rect.height));
            return ok && e.button == PointerEventData.InputButton.Left;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (Local(e, out var p)) Press(p);
        }
        public void OnDrag(PointerEventData e)
        {
            if (Local(e, out var p)) DragTo(p);
        }
        public void OnPointerUp(PointerEventData e)
        {
            if (Local(e, out var p)) Release(p);
        }
        internal void Press(Vector2 p)
        {
            if (Done || _held) return;
            _miss = 0;
            if (Game == Kind.PassDish || Game == Kind.Hotpot)
            {
                var half = Vector2.Max(Vector2.Scale(_dish.anchorMax - _dish.anchorMin, Size) * .5f, new Vector2(50,44));
                var d = p - Focus;
                if (Mathf.Abs(d.x) > half.x || Mathf.Abs(d.y) > half.y) { _miss = .7f; return; }
                _offset = d;
            }
            if (Game == Kind.Toast || Game == Kind.Hotpot)
            {
                if (Ready) Win(); else if (_time >= _nextToast) _miss = .65f;
                return;
            }
            _held = true;
            if (Game == Kind.Pour) _fill = 0;
            if (Game == Kind.Snapshot) _cursor = p;
            if (Game == Kind.PassDish) _dish.SetAsLastSibling();
        }
        internal void DragTo(Vector2 p)
        {
            if (!_held || Done || Game == Kind.Pour) return;
            _cursor = Vector2.Max(Vector2.one * 46, Vector2.Min(Size - Vector2.one * 46, p - _offset));
        }
        internal void Release(Vector2 p)
        {
            if (!_held || Done) return;
            _held = false;
            if (Game == Kind.PassDish)
            {
                if ((p - _offset - Focus).magnitude < 15 || (p - Destination).magnitude < 115
                    || (_cursor - Destination).magnitude < 103) Win();
                else _cursor = Focus;
            }
            if (Game == Kind.Pour)
            {
                if (Mathf.Abs(_fill - Level) <= .105f) Win();
                else _miss = .85f;
            }
        }
        private void NextServing()
        {
            _served = _dish;
            _servedDestination = Destination;
            Destination += Vector2.right * (120 * _scale);
        }

        // Anchor relative to the artwork so a resize doesn't shift a dish off its tray.
        private void SlideDish(RectTransform plate, Vector2 target, float weight)
        {
            var span = (plate.anchorMax-plate.anchorMin)*.5f;
            var anchor = Vector2.Lerp(plate.anchorMin+span, new Vector2(target.x/Width,target.y/Height),weight);
            plate.anchorMin = anchor-span;
            plate.anchorMax = anchor+span;
        }

        private void Win()
        {
            if (Done) return;
            if (Duo && !_second)
            {
                _second = true;
                _held = false;
                _flash = .56f;
                if (Game == Kind.Pour) _fill = 0;
                if (Game == Kind.Toast) _nextToast = _time + 2 * Mathf.PI / 4.65f - .16f;
                if (Plan.Rule == Rule.LunchBox) NextServing();
                RevealPhotos(false);
                if (_otherDish != null)
                {
                    _dish = _otherDish;
                    Focus = Vector2.Scale(Size, (_dish.anchorMin + _dish.anchorMax) * .5f);
                    if (Game == Kind.PassDish) _cursor = Focus;
                    _focusTime = 0;
                }
                return;
            }
            if (!_finish()) return;
            RevealPhotos(true);
            _flash = .56f;
            Done = true;
            _held = false;
            raycastTarget = false;
        }

        internal void Tick(float dt, Vector2 move)
        {
            if (Done && _flash <= 0) return;
            _time += dt;
            if (_objects!=null && Game is Kind.Toast or Kind.Pour or Kind.Hotpot) _objects.SetVerticesDirty();
            _flash = Mathf.Max(0, _flash-dt);
            _miss = Mathf.Max(0, _miss-dt);
            if (!Done && Game is Kind.Pour or Kind.Toast or Kind.Hotpot)
            {
                if (Input.GetKeyDown(KeyCode.Space)) Press(Focus);
                if (Input.GetKeyUp(KeyCode.Space)) Release(Focus);
            }
            if (Game == Kind.Pour && _held) _fill = Mathf.Min(1, _fill + dt*.54f);
            if (Game == Kind.PassDish)
            {
                if (_served != null)
                {
                    _serveTime = Mathf.Min(1,_serveTime+dt*3.2f);
                    float t = Mathf.SmoothStep(0,1,_serveTime);
                    SlideDish(_served, _servedDestination + Vector2.up*(5*Mathf.Sin(t*Mathf.PI)), t);
                    _served.localScale = Vector3.one * Mathf.Lerp(.88f,.53f,t);
                }
                var end = Done ? Destination : _cursor;
                SlideDish(_dish, end, _held || Done && _flash <= 0 ? 1 : Mathf.Min(1,dt*13));
                float size = _held ? .86f : Done ? (Plan.Rule == Rule.LunchBox ? .53f : .72f) + .055f * Reaction : 1;
                _dish.localScale = Vector3.Lerp(_dish.localScale, Vector3.one * size, _flash <= 0 && Done ? 1 : 1 - Mathf.Exp(-dt * 19));
            }
            if (Game == Kind.Snapshot && !Done)
            {
                if (move.sqrMagnitude > .001f)
                    _cursor = Vector2.Max(Vector2.one*40, Vector2.Min(Size-Vector2.one*40, _cursor+move*dt*365));
                _focusTime = (_cursor - Focus).magnitude < 55 ? _focusTime + dt : 0;
                if (_focusTime >= .52f) Win();
            }
            SetVerticesDirty();
        }

        private static readonly Color32 Gold = new(255,197,85,255), Cream = new(255,243,208,255),
            Ink = new(76,50,36,235), Jade = new(54,112,93,255), Shade = new(75,40,26,80);
        private VertexHelper _mesh;
        private void V(Vector2 pos,Color c) => _mesh.AddVert(rectTransform.rect.min+pos*(rectTransform.rect.height/Height),c,Vector2.zero);
        private void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color col)
        {
            int i = _mesh.currentVertCount;
            V(a,col); V(b,col); V(c,col); V(d,col);
            _mesh.AddTriangle(i,i+1,i+2); _mesh.AddTriangle(i,i+2,i+3);
        }
        private void Stroke(Vector2 a,Vector2 b,float w,Color col)
        {
            var n=Vector2.Perpendicular(b-a).normalized*(w*.5f);
            Quad(a+n,b+n,b-n,a-n,col);
        }
        private void Oval(Vector2 p,float x,float y,Color col,bool ring=false,float arc=1)
        {
            var prev=p+Vector2.up*y;
            int steps=Mathf.CeilToInt(56*arc);
            for (int i=1;i<=steps;i++)
            {
                float t=i*Mathf.PI/28;
                var next=p+new Vector2(Mathf.Sin(t)*x,Mathf.Cos(t)*y);
                if (ring) Stroke(prev,next,3,col);
                else
                {
                    int n=_mesh.currentVertCount; V(p,col); V(prev,col); V(next,col);
                    _mesh.AddTriangle(n,n+1,n+2);
                }
                prev=next;
            }
        }
        private MarketArtLayer _objects;
        private void OnTable(bool visible)
        {
            if (_objects != null) _objects.enabled=visible;
        }
        protected override void OnEnable() { base.OnEnable(); OnTable(true); }
        protected override void OnDisable() { OnTable(false); base.OnDisable(); }

        private Vector2 TeaBase => Destination - Vector2.up * (_topDown ? 76 : 58 * _scale);
        private Vector2 ToastBase => Destination + Vector2.up * (11*_scale*Reaction - (_topDown ? 63 : 49*_scale));
        private float ToastGap => _scale * (Done
            ? 30 + 24 * Mathf.SmoothStep(0,1,1-_flash/.56f) + 9 * Mathf.Sin(2*Mathf.PI*(1-_flash/.56f))
            : 30+55*(1-Pulse));
        private Vector2 Tofu => Focus + new Vector2(Mathf.Sin(_time*2.95f)*19,10+Pulse*24)
            + (Done ? new Vector2(88,98-70*(1-_flash/.56f))*(1-_flash/.56f) : Vector2.zero);
        private static readonly Rect Porcelain=new(484,385,264,240);
        private Vector2 TeaTip(Vector2 rim,float s) => rim + new Vector2(32,46+Mathf.Sin(_time*5)*2)*s;

        private void PaintTable(MarketArtLayer art)
        {
            if (Photos)
            {
                art.Place(new Rect(767,6,733,347),(Card(0)+Card(1))*.5f-Vector2.up*6,195,94,-2,.75f);
            }
            else if (Game==Kind.Pour)
            {
                float s=.88f*_scale;
                var cup=TeaBase;
                if (Plan.Rule==Rule.TeaForTwo)
                {
                    var delta=new Vector2(61*s,0);
                    art.Place(Porcelain,cup+Vector2.up*(51*s)+(_second?-delta:delta),106*s,102*s);
                    cup+=_second?delta:-delta;
                }
                art.Place(Porcelain,cup+Vector2.up*(51*s),106*s,102*s);
                if (_held)
                {
                    var tip=TeaTip(cup+Vector2.up*(80*s),s);
                    float tilt=32+Mathf.Sin(_time*4)*2;
                    var offset=Quaternion.Euler(0,0,tilt)*new Vector3(66,-19,0);
                    art.Print(new Rect(39,358,414,273),tip+(Vector2)offset*s,149*s,99*s,tilt,Color.white);
                }
            }
            else if (Game==Kind.Toast)
            {
                for(int sign=-1;sign<=1;sign+=2)
                {
                    float tilt=sign*(Ready?5:2);
                    art.Place(Porcelain,ToastBase+new Vector2(ToastGap*sign,31*_scale),73*_scale,65*_scale,tilt);
                }
            }
            else if (Game==Kind.Hotpot && (!Done || _flash>0))
                art.Place(new Rect(784,357,286,280),Tofu+Vector2.up*(10+10*Pulse),55,51,6*Mathf.Sin(4*_time));
        }

        private void Tea(Vector2 rim,float s,float fill, bool measure)
        {
            if (fill>.008f)
            {
                var p=rim+Vector2.down*((1-fill)*7*s);
                float w=(30+fill*10)*s;
                Oval(p,w,w*.30f,new Color32(164,92,35,217));
                Oval(p+Vector2.up*s,w*.90f,w*.23f,new Color32(227,160,70,203));
                Oval(p+new Vector2(-w*.57f,w*.04f),6*s,1.6f*s,Cream);
                for(int k=0;k<2;k++)
                {
                    float f=Mathf.Repeat(_time*.58f+k*.5f,1);
                    var prev=p;
                    for(int j=1;j<=8;j++)
                    {
                        float y=j/8f;
                        var v=p+new Vector2((k*12-6)+4*Mathf.Sin(f*7+y*5),8+44*f*y)*s;
                        if (j>1) Stroke(prev,v,2*s,new Color(1,.97f,.85f,.52f*(1-f)*fill));
                        prev=v;
                    }
                }
            }
            if (!measure) return;
            // Keep the tea readable without making the painted porcelain see-through.
            var origin=rim+new Vector2(-53,-68)*s;
            var h=Vector2.up*71*s;
            Stroke(origin,origin+h,11*s,Ink);
            Stroke(origin,origin+h,7*s,Cream);
            Stroke(origin,origin+h*fill,7*s,fill>Level+.1f?new Color32(189,79,39,255):Jade);
            var at=origin+h*Level;
            Stroke(at-Vector2.right*12*s,at+Vector2.right*12*s,7*s,Ink);
            Stroke(at-Vector2.right*12*s,at+Vector2.right*12*s,4*s,Gold);
            Oval(origin+fill*h,4*s,4*s,Jade);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_finish == null) return;
            _mesh=mesh;
            if (Photos)
            {
                for(int i=0;i<2;i++)
                {
                    bool taken = Done || i==0 && _second;
                    bool current = !taken && (_second ? 1 : 0)==i;
                    var p = Card(i);
                    void Bar(int y,int width,int height,Color color) =>
                        Stroke(p+new Vector2(-width*.5f,y),p+new Vector2(width*.5f,y),height,color);
                    if (current)
                    {
                        Bar(-33,57,5,Ink);
                        Bar(-32,55,3,Gold);
                    }
                    if (Plan.Rule==Rule.FoodColours && !taken)
                    {
                        var paint = i==1 ? new Color32(230,152,50,255) : Plan.Dish==0 ? new Color32(173,91,41,255) : new Color32(106,145,57,255);
                        for (int k=-3;k<=3;k++)
                        {
                            var a = p + new Vector2(-26+3*Mathf.Sin(k*8),k*7-6);
                            var b = p + new Vector2(25+4*Mathf.Cos(k*9),k*7+6);
                            Stroke(a,b,9,paint);
                            Oval(a,4,4,paint); Oval(b,4,4,paint);
                            if(k%2==0) Stroke(a,b,2,new Color32(255,240,191,54));
                        }
                    }
                    if (taken)
                    {
                        var tick = p+new Vector2(0,-37);
                        Oval(tick,14,14,Jade);
                        Stroke(tick+new Vector2(-7,0),tick+new Vector2(-2,-5),4,Cream);
                        Stroke(tick+new Vector2(-3,-5),tick+new Vector2(7,6),4,Cream);
                    }
                    else if (current)
                    {
                        var pt=p+Vector2.down*(58+6*Pulse);
                        Stroke(pt,pt+new Vector2(-11,-11),6,Ink);
                        Stroke(pt,pt+new Vector2(11,-11),6,Ink);
                    }
                }
            }
            if (Game == Kind.PassDish && !Done)
            {
                float width = (Plan.Rule == Rule.LunchBox ? 42 + Pulse*4 : 80) * _scale;
                Oval(Destination,width+5,37*_scale,Shade);
                Oval(Destination,width+4,36*_scale,Ink,true);
                Oval(Destination,width,33*_scale,Gold,true);
                if (!_held)
                {
                    var size = Vector2.Scale(_dish.anchorMax-_dish.anchorMin, Size);
                    var tip = Focus+Vector2.up*(size.y*.49f+6+Pulse*6);
                    Stroke(tip+new Vector2(-11,10),tip,7,Ink);
                    Stroke(tip+new Vector2(11,10),tip,7,Ink);
                    Stroke(tip+new Vector2(-11,10),tip,4,Gold);
                    Stroke(tip+new Vector2(11,10),tip,4,Gold);
                }
            }
            if (Game == Kind.Snapshot && (!Done || _flash > 0))
            {
                var target = Vector2.Scale(_dish.anchorMax-_dish.anchorMin, Size);
                if (Photos)
                {
                    float zoom = Mathf.Clamp01(1-Vector2.Distance(_cursor,Focus)/160);
                    target = Vector2.Lerp(new Vector2(135,106),target,zoom);
                    target.x = Mathf.Min(target.x,1.95f*Mathf.Min(_cursor.x,Width-_cursor.x));
                    target.y = Mathf.Min(target.y,1.9f*Mathf.Min(_cursor.y,Height-_cursor.y));
                }
                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                    {
                        var c = _cursor + new Vector2(x*target.x*.48f,y*target.y*.51f);
                        var a = c - Vector2.right*x*27;
                        var b = c - Vector2.up*y*27;
                        Stroke(c,a,7,Ink); Stroke(c,b,7,Ink);
                        Stroke(c,a,4,Cream); Stroke(c,b,4,Cream);
                    }
                Oval(_cursor,19,19,Shade);
                Oval(_cursor,18,18,Cream,true);
                Oval(_cursor,18,18,Gold,true,Mathf.Min(1,_focusTime/.52f));
                if (!Done && Plan.Rule == Rule.MenuPhotos)
                {
                    var mark = Focus + Vector2.up * (target.y*.43f);
                    for(int j=0;j<2;j++)
                    {
                        float stroke = j == 0 ? 8 : 4;
                        var shade = j == 0 ? Ink : Gold;
                        Stroke(mark + new Vector2(-11,10),mark,stroke,shade);
                        Stroke(mark + new Vector2(11,10),mark,stroke,shade);
                    }
                }
                if (_flash>.32f) Quad(Vector2.zero, Vector2.up*Height, Size,Vector2.right*Width,new Color(1,1,1,(_flash-.32f)*2.7f));
            }
            if (Game == Kind.Pour)
            {
                float s = .88f * _scale;
                var cup = TeaBase;
                if (Plan.Rule == Rule.TeaForTwo)
                {
                    var delta = new Vector2(61*s,0);
                    if (_second) Tea(cup-delta+Vector2.up*(80*s),s,Plan.Fill,false);
                    cup += _second ? delta : -delta;
                }
                var rim = cup + Vector2.up * (80 * s);
                Tea(rim,s,_fill,!Done);
                if (_held)
                {
                    // 壶嘴、茶流与杯沿在同一坐标系内。落点微动，松手即停。
                    var tip = TeaTip(rim, s);
                    var prev = tip;
                    for (int i=1; i<=18; i++)
                    {
                        float t=i/18f;
                        var next = new Vector2(Mathf.Lerp(tip.x, rim.x + Mathf.Sin(_time*8)*s*2, t), Mathf.Lerp(tip.y, rim.y, t*t));
                        Stroke(prev, next, (8-4*t)*s, new Color32(192,111,36,248));
                        Stroke(prev, next, 2*s, Gold);
                        prev=next;
                    }
                    float wave = Mathf.Repeat(_time*3,1);
                    Oval(rim, (8+19*wave)*s,(2+3*wave)*s,Cream,true);
                }
                else if (Done && _flash > 0)
                    Oval(rim, 26*s*Reaction, 4*s*Reaction, Gold,true);
            }
            if (Game == Kind.Toast)
            {
                var center=ToastBase;
                for(int sign=-1;sign<=1;sign+=2)
                    Tea(center+new Vector2(sign*(ToastGap-2*_scale),51*_scale),.60f*_scale,.83f,false);
                if (Plan.Rule == Rule.DoubleToast)
                {
                    for (int i=0; i<2; ++i)
                    {
                        var dot = center + new Vector2((i*25-12)*_scale,96*_scale);
                        Oval(dot,10,10,Ink);
                        Oval(dot,7,7,Done || i==0 && _second ? Jade : Ready ? Gold : Cream);
                    }
                }
                else if (Ready || Done) Oval(center+Vector2.up*(76*_scale),6,6,Gold);
            }
            if (Game == Kind.Hotpot && (!Done || _flash > 0))
            {
                var p=Tofu;
                if (Done)
                {

                    for (int i = 0; i < 2; i++)
                    {
                        var a0 = p + new Vector2(30, 9 + 12*i);
                        Stroke(a0, a0 + new Vector2(167,55 + i*6), 7, Ink);
                        Stroke(a0, a0 + new Vector2(167,55 + i*6), 3, Gold);
                    }
                }
                if (Ready && !Done) Oval(p-Vector2.up*5,39,15,Gold,true);
                for (int i=0;i<4;i++) Oval(p+new Vector2(i*19-29,i%2==0?-5:3),3+i%2,2,Gold);
            }
            if (_flash>0)
            {
                var origin = Game is Kind.Snapshot or Kind.Hotpot ? Focus : Destination;
                for (int j=0; j<12;j++)
                {
                    var dir=new Vector2(Mathf.Cos(j*.524f),Mathf.Sin(j*.524f));
                    var point=origin+dir*(115-_flash*76);
                    Stroke(point,point+dir*24*_flash,3,Cream);
                }
            }
        }
    }
}
