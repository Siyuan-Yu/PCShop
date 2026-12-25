using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Rule = PCShopSell.Core.Session.GameSession.OutingRule;
using Kind = PCShopSell.Core.Session.GameSession.WalkGame;

namespace PCShopSell.Game.UI
{
    // Coordinates on the 1152 x 648 park illustration. Keep the path, the rail and the bench
    // in the same space as the props even while the background is panning.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed partial class WalkPlayGraphic : MaskableGraphic, IPointerDownHandler, IDragHandler
    {
        public bool OnBench { get; private set; }
        internal static float BenchScale(Rect rect) => Mathf.Max(.001f, Mathf.Min(rect.width/560, rect.height/328));
        public Kind Game { get; private set; }
        public int Hits { get; private set; }
        private int _goal, _seed, _attempt;
        private float _time, _phase, _focus, _flash, _retry, _startX, _aimX, _spin, _bank;
        private Vector2 _cursor, _target, _gate;
        private bool _playing, _back, _trapped;
        private Rule _rule;
        private Vector2 _other;
        private bool _oneBird;
        private bool _course => _rule == Rule.Flight;
        private float ReturnX => _aimX < 720 ? 899 : 609;
        private Func<bool> _score;
        private string _partner, _prompt;
        private int _visit;
        private float _gateHeight, _sweep, _landing;
        private float Radius => 38 + Mathf.Min(_attempt, 2) * 7;
        public bool Done => Hits >= _goal;
        internal float Reaction => Mathf.Sin(Mathf.PI * Mathf.Clamp01(_flash * 2 - 1));
        private bool Photo => Game is Kind.Bird or Kind.Butterfly;
        public Vector2 Target => _target;
        public Vector2 Gate => _gate;

        public void Begin(Core.Session.GameSession.WalkMoment moment, int visit, string partner, int hits, Func<bool> score)
        {
            _rule = moment.Rule;
            Game = moment.Game;
            _prompt = moment.Prompt;
            _visit = visit;
            var game = Game;
            Hits = hits;
            _goal = Core.Session.GameSession.WalkGoal(game);
            _partner = partner;
            _score = score;
            foreach (char c in partner) _seed = (_seed * 31 + c) % 997;
            _seed = (_seed + visit % 997 * 73) % 997;
            _attempt = hits;
            _cursor = game == Kind.Pass ? new Vector2(735, 104) : new Vector2(653, 188);
            _startX = 444;
            if (game == Kind.Personal)
            {
                BeginPersonal(moment.Play, moment.Encore);
                raycastTarget = !Done;
                return;
            }
            Next();
            if (Photo) MoveSubject();
            if (game == Kind.Skim)
            {
                _gate = new Vector2(694 + _seed % 181, 368);
                _target = new Vector2(534, _gate.y);
            }
            raycastTarget = !Done;
        }

        public string Prompt => _prompt ?? (Game switch
        {
            Kind.Pass => _partner switch
            {
                "life_coach" => "盯住落点！我左右换着传。", "res_grandpa" => "我给你推个地滚球，接稳喽！",
                "lin" => "老规矩，咱们来回倒几脚！", _ => "我传过来，你接住再踢回来！"
            },
            Kind.Plane => _partner switch
            {
                "life_ming" => "机翼我调好了，你来穿环。", "resident_baiming" => "图纸的边角料，试试能飞多远？",
                "res_coder" => "我来抛，你控制高度！", _ => "我折了架纸飞机，试试穿过彩环？"
            },
            Kind.Bird => _partner == "momo" ? "就是它！快拍，别让它落镜头上。" : "听见没？树下那只小鸟，拍得到吗？",
            Kind.Skim => "挑块扁的，看准水圈再扔！",
            _ => "花丛里有只蝴蝶！帮我留张照片？"
        });
        public string Feedback => Game == Kind.Personal ? PersonalHint : _trapped ? ReturnX > 710 ? "右门空了，往右送！" : "左门空了，往左送！"
          : _oneBird && !Done ? "只进来一只，把框挪到两只中间。"
          : _course && !Done && Hits == 1 ? _gate.y > 220 ? "抬高，穿上面那个！" : "压低，穿下面那个！"
          : Done ? Game switch
        {
            Kind.Pass => _visit > 0 ? "这脚拐了个弯也接住了！" : "好球！最后一下接得真稳。",
            Kind.Plane => _visit > 0 ? "过了！环在动也难不倒你。" : "穿过去了！下回还带这架。",
            Kind.Skim => "第三下刚好跳进圈里！",
            Kind.Bird => "拍到了，连翅膀上的白点都看得清！", _ => "正好拍到它张开翅膀！"
        } : Game == Kind.Skim ? _playing ? "一下、两下……" : _retry > 0 ? "就差一点，换块石子再来！" : Prompt
          : _flash > 0 ? Game == Kind.Pass ? "接得好！换个方向。" : "漂亮，再穿一个！"
          : _retry > 0 ? Game == Kind.Pass ? "没事，下一球我慢点传。" : "差一点！看下一个环。"
          : Photo && _focus > 0 ? "稳住，马上就好……"
          : Game == Kind.Pass && _playing ? _aimX < 710 ? "往左边来啦！" : "右边，接着！"
          : Game == Kind.Plane && _playing ? _gate.y > 235 ? "这次飞高点儿，瞄准上面！" : "这次贴着地面飞。"
          : Prompt;
        public string Controls => Done ? "还可以聊聊天，或继续散步" : Game == Kind.Personal ? PersonalControls : _trapped ? "把球拖到金色球门  ·  A / D 或 ← →"
          : _rule == Rule.Flock ? "拖框等两只鸟同时入镜  ·  WASD 或方向键"
          : _rule == Rule.Butterflies ? "跟住金蝴蝶  ·  拖动或用方向键"
          : _course ? "上下拖动穿过两道门  ·  W / S 或 ↑ ↓"
          : Game switch
        {
            Kind.Skim => "白点进金圈时点击画面  ·  或按空格",
            Kind.Pass => "左右拖动接球圈  ·  A / D 或 ← →",
            Kind.Plane => "上下拖动纸飞机  ·  W / S 或 ↑ ↓",
            _ => "拖动取景框跟住它  ·  WASD 或方向键"
        };
        public void OnPointerDown(PointerEventData e)
        {
            if (Game != Kind.Skim) Point(e);
            else if (e.button == PointerEventData.InputButton.Left) ThrowStone();
        }
        public void OnDrag(PointerEventData e) => Point(e);
        private void Point(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, e.position, e.pressEventCamera, out var point)) return;
            var rect = rectTransform.rect;
            var local = OnBench ? Desk + (point - rect.center) / BenchScale(rect) : (point - rect.min) * (1152f / Mathf.Max(1, rect.width));
            if (Game == Kind.Personal)
            {
                if (e.dragging) DragPersonal(local - Desk);
                else PersonalInput(local - Desk, true);
            }
            else Aim(local);
        }

        public void Aim(Vector2 p)
        {
            if (Done || Game == Kind.Skim) return;
            _playing = true;
            if (Game == Kind.Pass) _cursor.x = Mathf.Clamp(p.x, 512, 1000);
            else if (Game == Kind.Plane) _cursor.y = Mathf.Clamp(p.y, 104, 318);
            else _cursor = new Vector2(Mathf.Clamp(p.x, 110, 1038), Mathf.Clamp(p.y, 90, 501));
            SetVerticesDirty();
        }

        private void Next()
        {
            _phase = 0;
            _back = false;
            int n = _seed + _attempt * 137;
            _aimX = (_attempt + _seed) % 2 == 0 ? 552 + n % 119 : 845 + n % 114;
            _gate = new Vector2(944, (_attempt + _seed) % 2 == 0 ? 144 + n % 26 : 263 + n % 29);
            if (_course) _gate = CourseGate(Hits);
            _gateHeight = _gate.y;
            _target = Game == Kind.Pass ? new Vector2(_startX, 346) : new Vector2(354, _cursor.y);
        }

        private Vector2 CourseGate(int index)
        {
            bool low = (_seed + index) % 2 == 0;
            return new Vector2(index == 0 ? 611 : 972, low ? 154 + _seed % 24 : 262 + _seed % 24);
        }

        private void MoveSubject()
        {
            float t = _time + _seed * .17f;
            if (_rule == Rule.Flock)
            {
                float space = 36 + 51 * (1 + Mathf.Cos(t * 1.65f));
                var middle = new Vector2(648 + 98 * Mathf.Sin(t * .57f), 358 + 27 * Mathf.Sin(t));
                _target = middle + new Vector2(-space, 12 * Mathf.Cos(t * 3));
                _other = middle + new Vector2(space, -8 * Mathf.Cos(t * 3));
                return;
            }
            if (_rule == Rule.Butterflies)
                _other = new Vector2(510 - 175 * Mathf.Sin(t * .84f), 186 + 27 * Mathf.Cos(t * 1.6f));
            _target = Game == Kind.Bird
                ? new Vector2(525 + 133 * Mathf.Sin(t * .91f), 356 + 47 * Mathf.Sin(t * 1.82f) + 4 * Mathf.Cos(6 * t))
                : new Vector2(510 + 149 * Mathf.Sin(t * .84f), 123 + 25 * Mathf.Cos(1.72f * t) + 7 * Mathf.Sin(t * 4));
        }

        private void Hit()
        {
            if (Done || !_score()) return;
            Hits++;
            _flash = 1;
            _retry = 0;
            if (Done) raycastTarget = false;
        }

        public void Tick(Vector2 move, float dt)
        {
            if (dt <= 0 || Done && _flash <= 0 && (!OnBench || _settle >= 3.4f)) return;
            if (_trailProps!=null) TickTrail(dt);
            _flash = Mathf.Max(0, _flash - dt);
            _retry = Mathf.Max(0, _retry - dt);
            if (Game == Kind.Personal)
            {
                TickPersonal(move, dt);
                if (OnBench) TickBench(dt);
                SetVerticesDirty();
                return;
            }
            if (Done && _rule == Rule.ReturnPass && _back)
            {
                _phase = Mathf.Min(1, _phase + dt * 1.8f);
                _target = Vector2.Lerp(new Vector2(_aimX,112), new Vector2(_startX,233), _phase);
                _spin -= dt * 8;
            }
            if (!Done)
            {
                _time += dt;
                if (Game == Kind.Skim)
                {
                    if (Input.GetKeyDown(KeyCode.Space)) ThrowStone();
                    MoveStone(dt);
                    SetVerticesDirty();
                    return;
                }
                if (Game == Kind.Plane && _visit > 0 && !_course)
                    _gate.y = _gateHeight + 26 * Mathf.Sin(_time * 2.3f + _attempt);
                if (move != Vector2.zero) Aim(_cursor + move.normalized * (dt * (Game == Kind.Plane ? 205 : 342)));
                if (Photo)
                {
                    MoveSubject();
                    bool inside = Mathf.Abs(_target.x - _cursor.x) <= 58 && Mathf.Abs(_target.y - _cursor.y) <= 40;
                    if (_rule == Rule.Flock)
                    {
                        bool companion = Mathf.Abs(_other.x - _cursor.x) <= 63 && Mathf.Abs(_other.y - _cursor.y) <= 43;
                        inside = Mathf.Abs(_target.x - _cursor.x) <= 63 && Mathf.Abs(_target.y - _cursor.y) <= 43;
                        _oneBird = _playing && inside != companion;
                        inside &= companion;
                    }
                    _focus = Mathf.MoveTowards(_focus, inside && _playing ? 1 : 0, dt * (inside ? 1.85f : 3));
                    if (_focus >= 1) Hit();
                }
                else if (_playing && Game == Kind.Pass)
                {
                    if (_trapped)
                    {
                        _target.x = _cursor.x;
                        if (Mathf.Abs(_cursor.x - ReturnX) < 61)
                        {
                            _trapped = false;
                            _startX = ReturnX;
                            _aimX = _cursor.x;
                            Hit(); _phase = 0; _back = true;
                        }
                        SetVerticesDirty();
                        return;
                    }
                    float speed = _partner == "life_coach" ? .74f : _partner == "res_grandpa" ? .47f : .59f;
                    _phase = Mathf.Min(1, _phase + dt * (_back ? 1.25f : speed / (1 + .12f * Mathf.Min(3, _attempt - Hits))));
                    float p = _back ? 1 - _phase : _phase;
                    _target = Vector2.Lerp(new Vector2(_startX, _back && _rule == Rule.ReturnPass ? 233 : 346), new Vector2(_aimX, 112), p);
                    if (_visit > 0) _target.x += Bend(p);
                    _spin += (_back ? -8 : 8) * dt;
                    if (_phase >= 1)
                    {
                        if (_back) { _attempt++; Next(); }
                        else if (Mathf.Abs(_aimX - _cursor.x) < 68)
                        {
                            if (_rule == Rule.ReturnPass) _trapped = true;
                            else { Hit(); _phase = 0; _back = true; }
                        }
                        else { _retry = 1.2f; _attempt++; Next(); }
                    }
                }
                else if (_playing && Game == Kind.Plane)
                {
                    _phase += dt * (_partner == "res_coder" ? .49f : .405f);
                    float lift = Mathf.Sin(_phase * 6.28f) * (_partner == "life_ming" ? 7 : 15);
                    float y = Mathf.MoveTowards(_target.y, _cursor.y + lift, 220 * dt);
                    _bank = Mathf.Lerp(_bank, Mathf.Clamp((y - _target.y) / dt * .002f, -.39f, .39f), 9 * dt);
                    float x = 354 + 706 * _phase;
                    if (_target.x < _gate.x && x >= _gate.x)
                    {
                        if (Mathf.Abs(_gate.y - y) < 46)
                        {
                            Hit();
                            if (_course && !Done) _gate = CourseGate(Hits);
                        }
                        else _retry = 1.15f;
                    }
                    _target = new Vector2(x, y);
                    if (_phase >= 1 && !Done) { _attempt++; Next(); }
                }
            }
            SetVerticesDirty();
        }

        private static readonly Color32 Ink = new(67, 52, 45, 255), Paper = new(255, 250, 224, 255),
            Amber = new(255, 182, 58, 255), Pine = new(40, 111, 92, 255), Clay = new(192, 77, 44, 255);
        private VertexHelper _mesh;
        private Vector2 _origin;
        private float _scale;
        private void V(Vector2 p, Color32 c) => _mesh.AddVert(_origin + p * _scale, c, Vector2.zero);
        private void Tri(Vector2 a, Vector2 b, Vector2 c, Color32 color)
        {
            int i = _mesh.currentVertCount;
            V(a,color); V(b,color); V(c,color); _mesh.AddTriangle(i,i+1,i+2);
        }
        private void Line(Vector2 a, Vector2 b, float width, Color32 c)
        {
            var normal = Vector2.Perpendicular(b - a).normalized * (width * .5f);
            Tri(a-normal, a+normal, b-normal, c); Tri(a+normal, b+normal, b-normal, c);
        }
        private static Vector2 Offset(float t, float rx, float ry) => new(Mathf.Cos(t)*rx, Mathf.Sin(t)*ry);
        private void Oval(Vector2 p, float rx, float ry, Color32 c, int count = 18)
        {
            for (int i=0;i<count;i++) Tri(p, p+Offset(i*6.2832f/count,rx,ry), p+Offset((i+1)*6.2832f/count,rx,ry), c);
        }
        private void Ring(Vector2 p, float rx, float ry, float w, Color32 c, float end = 1)
        {
            for (int i=0;i<40;i++)
                Line(p+Offset(i*.15708f*end,rx,ry),p+Offset((i+1)*.15708f*end,rx,ry),w,c);
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (Game == Kind.None) return;
            _mesh=mesh;
            _origin=rectTransform.rect.min;
            _scale=rectTransform.rect.width/1152;
            if (OnBench)
            {
                _scale = BenchScale(rectTransform.rect);
                _origin = rectTransform.rect.center - Desk * _scale;
            }
            if (Game == Kind.Personal) DrawPersonal();
            else if (Photo) DrawPhoto();
            else if (Game == Kind.Skim) DrawStone();
            else if (Game == Kind.Plane) DrawPlane();
            else DrawBall();
            if (_flash > 0 && !OnBench)
            {
                for(int i=0;i<8;i++)
                {
                    var v=Offset(i*.7854f,1,1);
                    var a=_target+v*(27+40*(1-_flash));
                    Line(a, a+v*(15*_flash),3*_flash, Paper);
                }
            }
            _mesh=null;
        }

        private float Bend(float progress) => Mathf.Sin(progress * Mathf.PI) * (_attempt % 2 == 0 ? 60 : -60);

        private void ThrowStone()
        {
            if (_playing || Done) return;
            _landing = _target.x;
            _phase = 0;
            _playing = true;
        }

        private void MoveStone(float dt)
        {
            if (!_playing)
            {
                _sweep += dt * (1.9f - .2f * Mathf.Min(2, _attempt));
                _target.x = 782 - 248 * Mathf.Cos(_sweep);
                return;
            }
            _phase = Mathf.Min(1, _phase + dt / 1.08f);
            if (_phase < 1) return;
            _playing = false;
            if (Mathf.Abs(_landing - _gate.x) <= Radius) Hit();
            else
            {
                _attempt++;
                _retry = 1.4f;
            }
        }

        // 三段逐渐变短、变低的抛物线，涟漪固定在每一次触水的位置。
        private Vector2 Water(float distance) =>
            new Vector2(Mathf.Lerp(315, _landing, distance), Mathf.Lerp(252, _gate.y, distance));

        private Vector2 StoneAt(float t)
        {
            float u = t < .44f ? t / .44f : t < .77f ? (t - .44f) / .33f : (t - .77f) / .23f;
            float height = t < .44f ? 54 : t < .77f ? 32 : 16;
            return Water(t) + Vector2.up * (4 * height * u * (1 - u));
        }

        private void Ripple(float distance, float age)
        {
            if (age < 0 || age >= .65f) return;
            Vector2 p = Water(distance);
            float k = age / .65f;
            var foam = new Color32(255, 252, 225, (byte)(255 * (1 - k)));
            Ring(p, 8 + 41 * k, 2 + 10 * k, 3, foam);
            for (int i = -2; i <= 2; ++i)
            {
                float y = (56 - 10 * Mathf.Abs(i)) * k * (1 - 1.8f * k);
                if (y > 0) Oval(p + new Vector2(i * 24 * k, y), 2, 3, foam, 8);
            }
        }

        private void DrawStone()
        {
            bool inside = Mathf.Abs(_target.x - _gate.x) <= Radius;
            Ring(_gate, Radius, 15, 8, Ink);
            Ring(_gate, Radius, 15, 5, Done ? Pine : Amber);
            if (_playing || Done)
            {
                Ripple(.44f, _phase - .44f);
                Ripple(.77f, _phase - .77f);
                if (Done) { Ripple(1, 1 - _flash); return; }
                for (int i = 5; i > 0; --i)
                    Oval(StoneAt(Mathf.Max(0, _phase - .018f * i)), 5 - .6f * i, 2, Paper, 9);
                Vector2 rock = StoneAt(_phase);
                Oval(rock, 10, 6, Ink);
                Oval(rock + Vector2.up, 8, 4, new Color32(175, 149, 115, 255));
                Line(rock + new Vector2(-4, 3), rock + new Vector2(3, 3), 2, Paper);
                return;
            }
            Line(new Vector2(534, _gate.y), new Vector2(1030, _gate.y), 1.6f, new Color32(255, 251, 229, 150));
            Oval(_target, 10, 10, inside ? Pine : Ink);
            Oval(_target, 7, 7, Paper);
            if (inside) Ring(_target, 15, 15, 2, Paper);
        }

        private void DrawBall()
        {
            var spot = new Vector2(_aimX,104);
            bool aligned = Mathf.Abs(_aimX - _cursor.x) < 68;
            if (_trapped || _back && _rule == Rule.ReturnPass)
            {
                float x = _back ? _startX : ReturnX;
                var middle = new Vector2(x, 104);
                var dest = new Vector2(x, 230);
                Oval(dest + Vector2.down*3,80,9,new Color32(42,34,26,80));
                for (int i = -2; i <= 2; ++i)
                {
                    var edge = dest + Vector2.right * (i * 34);
                    Line(edge, edge + Vector2.up * 68, 2, Paper);
                    Line(dest + new Vector2(-68, (i+2)*17), dest + new Vector2(68, (i+2)*17), 2, Paper);
                }
                for (int i = -1; i <= 1; i+=2)
                {
                    var pole = dest + Vector2.right * (i * 68);
                    Line(pole, pole + Vector2.up * 70, 8, Ink);
                    Line(pole, pole + Vector2.up * 70, 5, Amber);
                }
                Line(dest + new Vector2(-71,70),dest + new Vector2(71,70),8,Ink);
                Line(dest + new Vector2(-71,70),dest + new Vector2(71,70),5,Amber);
                if (_trapped)
                {
                    for (int i = 1; i < 10; i++) Oval(Vector2.Lerp(middle, dest, i*.1f), 3, 3, Paper);
                    Ring(middle,62,18,7,Ink); Ring(middle,62,18,4,Amber);
                }
                aligned = true;
            }
            else if (!_back && !Done)
            {
                for (int i = 1; i < 12; i++)
                {
                    float t = i / 12f;
                    var dot = Vector2.Lerp(_target, spot, t);
                    if (_visit > 0) dot.x += Bend(Mathf.Lerp(_phase, 1, t)) - Bend(_phase) * (1 - t);
                    Oval(dot, 2.6f, 1.9f, Paper, 8);
                }
                Ring(spot,37,12,4,Ink);
                Ring(spot,37,12,2.2f,Amber);
            }
            var color = aligned || Done ? Pine : Clay;
            Oval(_cursor,65,19,new Color32(81,55,41,62));
            Ring(_cursor,65,19,8,Paper); Ring(_cursor,65,19,5,color);
            for(int side=-1;side<=1;side+=2)
            {
                var p = _cursor + new Vector2(side*82,0);
                Tri(p + Vector2.right*(side*11),p+Vector2.up*7,p-Vector2.up*7,color);
            }
            float size = Mathf.Lerp(28,13,(_target.y-112)/234);
            var center = _target+Vector2.up*(size*.65f);
            Oval(_target+Vector2.down*5,size*1.1f,size*.32f,new Color32(75,52,36,92));
            if (_trailProps != null) return;
            Oval(center,size+1.6f,size+1.6f,Ink,26);
            Oval(center,size,size,new Color32(211,184,144,255),26);
            Oval(center+new Vector2(-1,2),size*.9f,size*.9f,Paper,24);
            for (int j=0;j<5;j++)
            {
                var arm=Offset(_spin+j*1.257f,size,size);
                Line(center,center+arm*.78f,1.3f,Ink);
                Oval(center+arm*.77f,size*.21f,size*.21f,Ink,5);
            }
            Oval(center,size*.32f,size*.32f,Ink,5);
        }

        private void DrawPlane()
        {
            if (_course && Hits == 0)
            {
                var second = CourseGate(1);
                Ring(second,23,59,8,Paper);
                Ring(second,23,59,5,Amber);
                for (int j=1; j<10; j++) Oval(Vector2.Lerp(_gate,second,j*.1f),2,2,Paper);
            }
            var frame = _gate;
            Color32 hoop = Mathf.Abs(_target.y-frame.y)<46 ? Pine : Clay;
            Ring(frame,23,59,9, Paper);
            Ring(frame,23,59,6, hoop);
            for(int i=0;i<8;i++)
                Oval(frame+Offset(i*.7854f,23,59),3,3,Amber,8);
            if (!Done)
            {
                for(int i=1;i<9;i++)
                {
                    var dot=Vector2.Lerp(_target,frame,i/9f);
                    Oval(dot,2.7f,2.7f,Paper,8);
                }
            }
            var nose = _target + Offset(_bank,39,39);
            var x = Offset(_bank,1,1);
            var y = Vector2.Perpendicular(x);
            var tail = _target - x*29;
            if (_trailProps!=null)
            {
                Line(tail-13*x,tail-38*x,2.2f,Paper);
                Line(tail-19*x+9*y,tail-55*x+9*y,2,Paper);
                return;
            }
            Tri(nose+x*6,tail+y*26-x*8,tail-y*21,Ink);
            Tri(nose, tail+y*23-x*5,tail+y, Paper);
            Tri(nose, tail+2*y, tail-17*y, new Color32(223,191,145,255));
            Tri(nose,tail+2*y,tail-7*y-x*7,Clay);
            Tri(nose,tail-17*y,tail-6*y-x*5,Paper);
            Line(tail-13*x,tail-38*x,2.2f,Paper);
            Line(tail-19*x+9*y,tail-55*x+9*y,2,Paper);
        }

        private void DrawSubject(Vector2 p, bool other)
        {
            if (_trailProps!=null && (Game==Kind.Bird || _act==Core.Session.GameSession.ParkPlay.Perch)) return;
            float flap = Mathf.Sin(10*_time + (other ? 1.4f : 0));
            if (Game == Kind.Bird || _act == Core.Session.GameSession.ParkPlay.Perch)
            {
                float side = Mathf.Cos(_time*.91f+_seed*.17f*.91f)>=0 ? 1 : -1;
                if (_rule == Rule.Flock) side = other ? -1 : 1;
                if (_act == Core.Session.GameSession.ParkPlay.Perch)
                {
                    side = Flip;
                    if (Done || Perched)
                    {
                        flap = -.32f;
                        for(int i=-1;i<=1;i+=2)
                        {
                            var toe = p+new Vector2(i*6,-20);
                            Line(toe,toe+Vector2.up*8,3,Coffee);
                            Line(toe,toe+Vector2.right*6*Flip,3,Coffee);
                            if(i==1) Oval(toe+Vector2.up*5,3,2,Gold,8);
                        }
                    }
                }
                Vector2 R(float x,float y) => p+new Vector2(x*side,y);
                Tri(R(-6,2),R(-37,12),R(-29,-2),Ink);
                Oval(p,22,15,Ink);
                Oval(R(1,0),20,13,other ? Pine : new Color32(160,92,53,255));
                Oval(R(6,-5),14,8,Paper);
                Oval(R(12,8),12,12,Ink);
                Oval(R(14,7),8,7,new Color32(235,167,97,255));
                Tri(R(22,9),R(31,5),R(22,4),Amber);
                Oval(R(16,9),3,3,Ink,10); Oval(R(17,10),1,1,Paper,8);
                var tip = R(-24,8+22*flap);
                Tri(R(8,0),tip,R(-10,-9),Ink);
                Line(R(-6,2),Vector2.Lerp(tip,p,.37f),3.5f,Paper);
            }
            else
            {
                for (int side=-1;side<=1;side+=2)
                {
                    float wing=14+6*flap;
                    var a=p+new Vector2(side*wing*.83f,8);
                    Oval(a,wing,15,Ink); Oval(a,wing*.8f,12,other ? new Color32(89,172,201,255) : Amber);
                    var b=p+new Vector2(side*wing*.64f,-9);
                    Oval(b,wing*.75f,10,Ink); Oval(b,wing*.6f,8,other ? Pine : Clay);
                    Oval(a+Vector2.up*5,3.5f,3.5f,Paper,10);
                    Line(p,p+new Vector2(9*side,21),1.5f,Ink);
                }
                Oval(p,3.5f,14,Ink);
            }
        }

        private void DrawPhoto()
        {
            if (_rule is Rule.Flock or Rule.Butterflies) DrawSubject(_other, true);
            DrawSubject(_target, false);
            Color32 frame = Done || _focus > .02f ? Pine : _oneBird ? Amber : Ink;
            for(int i=0;i<4;i++)
            {
                int dx=(i&1)==0?1:-1, dy=i<2?1:-1;
                var corner=_cursor+new Vector2(dx*76,dy*53);
                for(int j=0;j<2;j++)
                {
                    float w=j==0?7:3;
                    var c=j==0?frame:Paper;
                    Line(corner,corner-new Vector2(dx*22,0),w,c);
                    Line(corner,corner-new Vector2(0,dy*20),w,c);
                }
            }
            if (_rule == Rule.Flock && !Done)
            {
                for (int side=-1;side<=1;side+=2)
                {
                    Vector2 subject = side < 0 ? _target : _other;
                    Vector2 p = _cursor + new Vector2(11*side,65);
                    Oval(p,7,7,Ink);
                    Oval(p,5,5,Mathf.Abs(subject.x-_cursor.x) <= 63 && Mathf.Abs(subject.y-_cursor.y) <= 43 ? Amber : Paper);
                }
            }
            if (_rule == Rule.Flock && Done) return;
            if (_focus>0) Ring(_cursor,41,41,3,Amber,_focus);
            else { Oval(_cursor,4,4,Ink); Oval(_cursor,2.5f,2.5f,Paper); }
        }
    }
}
