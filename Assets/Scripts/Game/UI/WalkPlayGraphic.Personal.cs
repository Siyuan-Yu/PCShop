using UnityEngine;
using PCShopSell.Core.Session;
using Act = PCShopSell.Core.Session.GameSession.ParkPlay;
using Kind = PCShopSell.Core.Session.GameSession.WalkGame;

namespace PCShopSell.Game.UI
{
    public sealed partial class WalkPlayGraphic
    {
        // Use the same local coordinates for input and drawing, whether inside a stall or over the park.
        private Vector2 Desk => new(575, _act == Act.Perch ? 305 : 229);
        private Act _act;
        private bool _encore, _keys;
        private int _step, _steps, _bits, _shown = -1, _wrong = -1;
        private float _start, _shine;
        private Vector2 _pointer;
        private Vector2[] _path;
        private int[] _cards;
        private float Elapsed => _time - _start;
        private int Count => Mathf.Min(_step, _steps - 1);
        private int Flip => _encore ? -1 : 1;
        private bool Route => _path != null;
        private bool Tap => _act is Act.Float or Act.Slate or Act.Drums or Act.Putt;
        private bool Track => _act is Act.Fader or Act.Breath or Act.Perch or Act.Relay
            or Act.Keeper or Act.Lens or Act.Tuner;
        private bool Selection => _act is Act.Echo or Act.Colours or Act.Pairs or Act.Windows or Act.Lamp;
        internal string ProgressLabel => Game != Kind.Personal ? $"{Hits} / {_goal}"
            : _act is Act.Windup or Act.Rubbing or Act.Fan or Act.Relay or Act.Breath or Act.Fader
                ? Done ? "完成" : "" : $"{_step} / {_steps}";
        private const int DustWidth = 30, DustHeight = 16;
        private bool[] _rubbed;
        internal static Vector2 GrainAt(int x,int y) => new((x-(DustWidth-1)*.5f)*13,(y-(DustHeight-1)*.5f)*14);
        private static Vector2 Grain(int i) => GrainAt(i%DustWidth,i/DustWidth);
        private void Rub(Vector2 p)
        {
            for(int i=0;i<_rubbed.Length;i++)
                if(!_rubbed[i] && (Grain(i)-p).sqrMagnitude < 53*53)
                {
                    _rubbed[i]=true;
                    if(++_step >= _steps) { CheckPersonal(); return; }
                }
        }
        private void DragPersonal(Vector2 p)
        {
            if (Route || _act==Act.Rubbing)
            {
                var from=_pointer;
                int n=Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(from,p)/15),1,40);
                for(int i=1;i<n && !Done;i++) PersonalInput(Vector2.Lerp(from,p,i/(float)n),false);
            }
            PersonalInput(p,false);
        }
        private string PersonalControls => _act switch
        {
            Act.Float => "浮漂沉入水面时点击  ·  或按空格",
            Act.Slate => "板条落到金线上时点击  ·  或按空格",
            Act.Putt => "白点进入金区时点击  ·  或按空格",
            Act.Drums => "点击发亮的鼓  ·  或按 A / D、← / →",
            Act.Lens or Act.Tuner or Act.Keeper => "左右拖动  ·  A / D 或 ← →",
            Act.Breath or Act.Fader => "上下拖动  ·  W / S 或 ↑ ↓",
            Act.Lamp => "点击转动铜片  ·  WASD / 方向键移动，空格转动",
            Act.Windows => "点击小屋开关灯  ·  WASD / 方向键移动，空格切换",
            Act.Pairs or Act.Echo or Act.Colours => "点击图案  ·  或用 WASD / 方向键移动，空格选择",
            Act.Rubbing => "在纸上来回擦  ·  WASD 或方向键",
            Act.Windup => "顺着金圈绕一圈  ·  拖动或用 WASD / 方向键",
            Act.Lunch => "把饭团拖进对应饭盒  ·  WASD 或方向键",
            Act.Perch => "拖动取景框  ·  WASD 或方向键",
            _ => "跟着金圈拖动  ·  WASD 或方向键"
        };
        private string PersonalHint => _retry > 0 ? _act switch
        {
            Act.Pairs => "不是一对，记住它们的位置。",
            Act.Colours => "看左边的色卡，再找一找。",
            Act.Echo => "再看一遍，等亮完再接。",
            Act.Keeper => "没关系，下一脚我放慢些。",
            Act.Float => "漂还露着头，等它沉下去。",
            Act.Drums => "再来，等鼓面亮起来。",
            Act.Putt => "再试一杆，看下方的金色区。",
            _ => "别急，等下一次。"
        } : _act == Act.Echo ? ShowingEcho ? "看好顺序，等我敲完。" : "轮到你了，照刚才的顺序敲。"
          : _act == Act.Rubbing && _step > 0 ? "还有深色的地方没擦到。"
          : _act == Act.Perch && Perched ? "就是现在，稳住镜头！"
          : _act == Act.Windows ? "让下面窗户的明暗和上面一样。"
          : _act == Act.Lamp ? "点铜片转方向，把两边接起来。"
          : _act == Act.Lunch ? "把下边的饭团拖到同样的图案上。"
          : _act == Act.Slate && _step > 0 ? "再来一次，等板条靠拢。"
          : Prompt;

        private void BeginPersonal(Act play, bool encore)
        {
            _act = play;
            _encore = encore;
            _path = BuildPath();
            _steps = _path?.Length ?? play switch
            {
                Act.Echo => encore ? 3 : 2,
                Act.Lamp => 5, Act.Windows => 6, Act.Rubbing => DustWidth*DustHeight*87/100,
                Act.Drums => encore ? 5 : 4,
                Act.Lunch or Act.Colours or Act.Pairs or Act.Keeper => 3,
                Act.Slate or Act.Float => 2,
                _ => 1
            };
            if (play == Act.Rubbing) _rubbed = new bool[DustWidth*DustHeight];
            if (play == Act.Pairs)
            {
                _cards = new[]{0, 1, 2, 0, 1, 2};
                var rng = new System.Random(_seed);
                for (int i = 5; i > 0; --i)
                {
                    int j = rng.Next(i + 1);
                    (_cards[i], _cards[j]) = (_cards[j], _cards[i]);
                }
            }
            if (play == Act.Lamp) _bits = encore ? 0b00100 : 0b10010;
            if (play == Act.Windows) _bits = encore ? 0b000110 : 0b000001;
            if (play is Act.Lamp or Act.Windows) CountCorrect();
            if (play == Act.Lunch) _pointer = LunchStart;
            if (Done)
            {
                _step = _steps;
                if (play is Act.Lamp or Act.Windows) _bits = GoalBits;
            }
            _target = Desk;
        }

        private Vector2[] BuildPath()
        {
            Vector2 P(float x, float y) => new(x * Flip, y);
            switch (_act)
            {
                case Act.PassBoard: return new[] { P(-184,-74), P(-95,62), P(26,-70), P(101,71), P(205,0) };
                case Act.Map: return new[] { P(-195,43), P(-106,-65), P(-36,-9), P(27,51), P(118,0), P(194,68) };
                case Act.Button: return new[] { P(-43,43), P(43,-43), P(-43,-43), P(43,43) };
                case Act.Wheel: return _encore
                    ? new[]{ P(0,74), P(44,-60), P(-71,23), P(71,23), P(-44,-60) }
                    : new[] { P(-52,52), P(52,-52), P(-52,-52), P(52,52) };
                case Act.Choir: return _encore
                    ? new[]{P(-151,57),P(0,57),P(151,57),P(151,-59),P(0,-59),P(-151,-59)}
                    : new[]{P(-151,-59),P(0,57),P(151,-59),P(151,57)};
                case Act.Fan:
                    var ribs = new Vector2[_encore ? 7 : 9];
                    for (int i=0;i<ribs.Length;i++) ribs[i] = FanTip(i);
                    return ribs;
                case Act.Windup:
                    var crank = new Vector2[13];
                    for (int i=0;i<crank.Length;i++) crank[i] = Offset(Mathf.PI*.5f - Flip * i * Mathf.PI/6, 87,87);
                    return crank;
                default: return null;
            }
        }

        private Vector2 FanTip(int i) => new Vector2(0,-102) + Offset(2.73f - i * .29f, 190,190);
        private Vector2 Cell(int i) => _act switch
        {
            Act.Lamp => new Vector2((i-2)*78,0),
            Act.Windows => new Vector2((i-2.5f)*73,-43),
            Act.Colours => new Vector2(-25+i*101,0),
            Act.Pairs => new Vector2((i%3-1)*127,i<3 ? 62 : -62),
            Act.Echo or Act.Drums => new Vector2(i==0 ? -113 : 113,0),
            _ => Vector2.zero
        };
        private int ColourIndex => (_seed + Count * (_encore ? 1 : 2)) % 3;
        private int EchoIndex(int n) => (_seed + (n == 1 ? 1 : 0)) % 2;
        private bool ShowingEcho => Elapsed < _steps * .72f + .4f;
        private int EchoLight => ShowingEcho && Elapsed < _steps*.72f && Elapsed % .72f < .46f
            ? EchoIndex((int)(Elapsed/.72f)) : -1;
        private int DrumSide => (_seed + Count + (Count>=2 ? 1 : 0))%2;
        private int WindowGoal => _encore ? 0b011010 : 0b101101;
        private int GoalBits => _act == Act.Windows ? WindowGoal : 31;
        private Vector2 LunchStart => new(0,-88);
        private Vector2 LunchBox(int i) => new(((i+(_encore?2:1))%3-1)*151,46);
        private float Beat => .5f - .5f*Mathf.Cos(Elapsed*(_act==Act.Drums ? 4.6f : _act==Act.Slate ? 3.6f : 2.7f));
        private float Power => -193 + Beat*386;
        private float Flag => (Count + _seed)%2 == 0 ? 98 : -75;
        private float Dip => Mathf.Clamp01((Beat-.71f)/.28f);
        private bool OnBeat => _act switch
        {
            Act.Putt => Mathf.Abs(Power-Flag)<43,
            Act.Float => Dip>.78f,
            Act.Drums => Beat>.57f,
            _ => Beat>.82f
        };
        private float Landing => ((_seed + Count) % 2 == 0 ? 1 : -1)*(104+(_seed+Count*29)%57);
        private float Kick => Mathf.Clamp01(Elapsed/(_encore ? 1.55f : 1.9f)/(_attempt>0 ? 1.25f:1));
        private float AlignX => (_seed % 68+76)*Flip;
        private float Error => _pointer.x - AlignX;
        private bool Perched => Mathf.Repeat(Elapsed,4.2f)>2.1f;
        private Vector2 Mark
        {
            get
            {
                float t = Elapsed + _seed*.43f;
                switch (_act)
                {
                    case Act.Fader: return new(0,73*Mathf.Sin(t*1.85f));
                    case Act.Breath: return new(0, 66*Mathf.Sin(t*1.6f)+18*Mathf.Cos(t*2.7f));
                    case Act.Relay: return Offset(t*1.27f,172,79);
                    case Act.Perch:
                        float p = Done ? 1 : Mathf.Min(1,Mathf.Repeat(Elapsed,4.2f)/2.1f);
                        return new Vector2(Mathf.Lerp(-177,118,p)*Flip, -24+103*Mathf.Sin(p*3.14f));
                    case Act.Keeper: return new(Landing,-81);
                    default: return new(AlignX,0);
                }
            }
        }

        private void CountCorrect()
        {
            _step = 0;
            for (int i=0;i<_steps;i++) if (((_bits ^ GoalBits)&1<<i)==0) _step++;
        }

        private void CheckPersonal()
        {
            _shine = .44f;
            _retry = 0;
            if (_step < _steps) return;
            _target = Desk + _pointer;
            Hit();
            if (OnBench && !Done) _step--;
        }
        private void Miss()
        {
            _retry = .72f;
            _attempt++;
        }
        private void Advance()
        {
            _step++;
            _start = _time;
            CheckPersonal();
        }

        private void PersonalInput(Vector2 p, bool press)
        {
            if (Done) return;
            _keys = false;
            _playing = true;
            _pointer = new Vector2(Mathf.Clamp(p.x,-228,228), Mathf.Clamp(p.y,-125,125));
            if (Route)
            {
                if (Vector2.Distance(_path[Count],_pointer) < (_act==Act.Windup ? 34 : 40)) Advance();
            }
            else if (_act == Act.Rubbing) Rub(p);
            else if (_act == Act.Lunch)
            {
                if (press) _heldFood = Vector2.Distance(p,LunchStart) < 70;
                if (_heldFood && Vector2.Distance(LunchBox(Count),p)<56)
                {
                    _heldFood = false;
                    _pointer = LunchStart;
                    Advance();
                }
            }
            else if (Tap && press)
            {
                if (OnBeat && (_act != Act.Drums || Vector2.Distance(Cell(DrumSide),p)<90)) Advance();
                else Miss();
            }
            else if (Selection && press)
            {
                int n = _act switch { Act.Colours => 3, Act.Echo => 2, Act.Lamp => 5, _ => 6 };
                for (int i=0;i<n;i++)
                    if (_act==Act.Windows ? Mathf.Abs(Cell(i).x-p.x)<36 && Mathf.Abs(Cell(i).y-p.y)<45
                        : Vector2.Distance(Cell(i),p)< (_act switch {Act.Echo=>86,Act.Lamp=>36,_=>50}))
                    {
                        SelectPiece(i);
                        break;
                    }
            }
            SetVerticesDirty();
        }

        private bool _heldFood;
        private void SelectPiece(int i)
        {
            if (_act == Act.Echo)
            {
                if (ShowingEcho) return;
                if (i==EchoIndex(Count)) { _step++; CheckPersonal(); }
                else { _step=0; _start=_time; Miss(); }
            }
            else if (_act == Act.Colours)
            {
                if (i==ColourIndex) Advance(); else Miss();
            }
            else if (_act == Act.Pairs)
            {
                if (_wrong>=0 || (_bits&1<<i)!=0 || _shown==i) return;
                if (_shown<0) _shown=i;
                else if (_cards[_shown] == _cards[i])
                {
                    _bits |= (1<<_shown)|(1<<i);
                    _shown=-1;
                    Advance();
                }
                else { _wrong=i; Miss(); }
            }
            else
            {
                _bits ^= 1<<i;
                CountCorrect();
                CheckPersonal();
            }
        }

        private void TickPersonal(Vector2 move, float dt)
        {
            if (Done) return;
            _time += dt;
            _shine = Mathf.Max(0,_shine-dt);
            if (_wrong>=0 && _retry<=0) _wrong=_shown=-1;
            bool space = Input.GetKeyDown(KeyCode.Space);
            if (_act == Act.Drums)
            {
                if (Mathf.Abs(move.x)>.4f && !_keys) PersonalInput(Cell(move.x>0?1:0), true);
                _keys = Mathf.Abs(move.x)>.4f;
            }
            else if (Tap)
            {
                if (space) PersonalInput(Vector2.zero,true);
            }
            else if (move.sqrMagnitude>.001f || Selection && space)
            {
                var p = _pointer + move.normalized * (dt*320);
                PersonalInput(p,space || _act==Act.Lunch && !_heldFood && Vector2.Distance(p,LunchStart)<64);
                _keys = true;
            }
            if (Done || !Track) return;
            if (_act == Act.Keeper)
            {
                if (!_playing) _start = _time;
                if (Kick >= 1)
                {
                    if (Mathf.Abs(_pointer.x-Landing)<60) Advance();
                    else { Miss(); _start=_time; }
                }
                return;
            }
            bool ok = _playing && (_act switch
            {
                Act.Fader or Act.Breath => Mathf.Abs(_pointer.y-Mark.y)<38,
                Act.Perch => Perched && Vector2.Distance(_pointer,Mark)<53,
                Act.Relay => Vector2.Distance(_pointer,Mark)<60,
                _ => Mathf.Abs(Error)<18
            });
            float duration = _act is Act.Fader or Act.Breath or Act.Relay ? 2.4f : .44f;
            _focus = Mathf.Clamp01(_focus + dt * (ok ? 1 : -.36f)/duration);
            if (_focus>=1) Advance();
        }
    }
}
