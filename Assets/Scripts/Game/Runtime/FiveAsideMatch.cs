using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    // Positions and velocities are in pitch metres. X runs from goal to goal.
    internal sealed class FiveAsideMatch
    {
        internal const float HalfLength = 20, HalfWidth = 11, GoalHalfWidth = 2.01f, HalfSeconds = 120;
        internal sealed class Player
        {
            internal Vector2 Position, Velocity, Facing, SavePoint;
            internal float SaveHeight;
            internal float Recovery, Slide, Kick, Dive, Decision;
            internal bool SlidingContact;
        }

        internal readonly Player[] Players = new Player[10];
        internal readonly int[] Goals = new int[2], Shots = new int[2], Saves = new int[2];
        internal readonly int[] ScorerGoals = new int[10];
        internal Vector2 Ball, BallVelocity;
        internal int Contacts { get; private set; }
        internal float Height, Elapsed, RestartDelay, Power;
        internal int Active = 2, Owner = -1, LastTouch, Receiver = -1, Half = 1;
        internal bool Finished, Paused;
        internal string Event { get; private set; }
        internal float EventTime { get; private set; }
        internal bool Attacking => Owner >= 0 ? Owner < 5 : LastTouch < 5;
        internal int AttackSign(int player) => (player < 5 ? 1 : -1) * (Half == 1 ? 1 : -1);
        internal float TimeLeft => Mathf.Max(0, Half * HalfSeconds - Elapsed);
        internal int CityMinutes => Mathf.CeilToInt(30 * Elapsed / (2 * HalfSeconds));
        private readonly int[] _chaser = new int[2];
        private float _verticalSpeed, _releaseLock, _carryTime, _touchTime, _shotBuffer;
        private bool _shotFlying, _charging;
        private int _kickoffAfterGoal = -1;
        private readonly float[] _slideReadyAt = new float[2];
        private Vector2 _receivedAt, _queuedDirection, _previousBall;
        private float _passBuffer;
        private bool _queuedThrough;
        private static readonly Vector2[] Formation = {
            new(-18.7f,0), new(-9,1), new(-2,-4), new(-4,7), new(-.9f,2.6f)
        };

        internal FiveAsideMatch()
        {
            for (int i = 0; i < Players.Length; i++) Players[i] = new Player();
            Kickoff(0, "上半场开球");
        }

        private void Notice(string text, float seconds = 1.3f) { Event = text; EventTime = seconds; }

        private void Kickoff(int team, string text)
        {
            for (int i = 0; i < Players.Length; i++)
            {
                var p = Players[i];
                p.Position = Formation[i % 5] * AttackSign(i);
                p.Facing = Vector2.right * AttackSign(i);
                p.Velocity = Vector2.zero;
                p.Recovery = p.Slide = p.Kick = p.Dive = 0;
            }
            Restart(team * 5 + 2, Vector2.zero, text, 1.6f);
        }

        private void Receive(int i)
        {
            Owner = LastTouch = i;
            Receiver = -1;
            _shotFlying = false;
            _carryTime = _touchTime = Height = _verticalSpeed = 0;
            BallVelocity = Vector2.zero;
            if (i < 5 && i != 0) Active = i;
            if (i >= 5 || i == 0) CancelShot();
        }

        private void Restart(int taker, Vector2 at, string text, float delay = 1)
        {
            Receive(taker);
            CancelShot();
            _passBuffer = 0;
            Players[taker].Position = at;
            Players[taker].Velocity = Vector2.zero;
            Players[taker].Recovery = Players[taker].Slide = 0;
            Players[taker].Facing = (new Vector2(AttackSign(taker)*20, 0) - at).normalized;
            for (int i = 0; i < 10; i++)
            {
                if (i == taker || i / 5 == taker / 5) continue;
                var away = Players[i].Position - at;
                if (away.magnitude < 2.6f)
                    Players[i].Position = Inside(at + (away.sqrMagnitude < .001f ? Vector2.right * AttackSign(taker) : away.normalized) * 2.7f);
            }
            Ball = at;
            RestartDelay = delay;
            Notice(text, delay + .55f);
        }

        private static Vector2 Inside(Vector2 p) =>
            new(Mathf.Clamp(p.x,-19.8f,19.8f), Mathf.Clamp(p.y,-10.8f,10.8f));

        private int Nearest(int team, Vector2 spot, int skip = -1)
        {
            int best = team * 5 + 1;
            float shortest = float.PositiveInfinity;
            for (int i = team * 5 + 1; i < team * 5 + 5; i++)
            {
                if (i == skip) continue;
                float distance = (Players[i].Position - spot).magnitude + Players[i].Recovery * 3;
                if (distance < shortest) { best = i; shortest = distance; }
            }
            return best;
        }

        internal void Switch()
        {
            if (Paused || Finished || Owner == Active) return;
            Active = Nearest(0, Ball + BallVelocity * .24f, Active);
            CancelShot();
        }

        internal void CancelShot() { _charging = false; Power = _shotBuffer = 0; }

        internal void Action(bool second, Vector2 aim)
        {
            if (Paused || Finished || RestartDelay > 0 || Players[Active].Recovery > 0) return;
            if (Owner == Active) Pass(Active, aim, second);
            else if (!Attacking) Tackle(Active, second, aim);
            else if (Owner < 0)
            {
                _passBuffer = .14f;
                _queuedThrough = second;
                _queuedDirection = aim;
            }
        }

        internal void StartShot()
        {
            if (!Paused && !Finished && RestartDelay <= 0 && (Owner == Active || (Owner < 0 && Attacking)))
            { _charging = true; Power = 0; }
        }

        internal void ReleaseShot(Vector2 aim)
        {
            if (!_charging) return;
            _charging = false;
            if (Owner == Active) Shoot(Active, aim, Power);
            else if (Owner < 0 && Attacking) _shotBuffer = .14f;
            else Power = 0;
        }

        private void Strike(int i, Vector2 dir, float speed, float lift)
        {
            var p = Players[i];
            Contacts++;
            dir.Normalize();
            if (dir.sqrMagnitude == 0) dir = p.Facing;
            Ball = p.Position + dir * .5f;
            BallVelocity = dir * speed;
            Height = 0; _verticalSpeed = lift;
            Owner = -1; LastTouch = i; _releaseLock = .22f;
            p.Facing = dir; p.Kick = .30f; p.Recovery = .16f;
            Receiver = -1; _shotFlying = false;
            CancelShot();
        }

        private float LaneSpace(int i, Vector2 end)
        {
            Vector2 start = Players[i].Position, path = end - start;
            float gap = 4;
            for (int j = (1-i/5)*5; j < (1-i/5)*5+5; j++)
            {
                Vector2 to = Players[j].Position - start;
                float t = Vector2.Dot(to,path)/Mathf.Max(.001f,path.sqrMagnitude);
                if (t > .04f && t < 1.05f) gap = Mathf.Min(gap,(to-path*t).magnitude);
            }
            return gap;
        }

        private void Pass(int i, Vector2 aim, bool through)
        {
            var p = Players[i]; int best = -1;
            float high = float.NegativeInfinity;
            bool human = i == Active;
            if (aim.sqrMagnitude < .01f) aim = p.Facing;
            for (int j = i/5*5+1; j < i/5*5+5; j++)
            {
                if (i == j) continue;
                var dest = Players[j].Position; var offset = dest-p.Position;
                float value = Vector2.Dot(offset.normalized,aim.normalized)*(human ? 12 : 3)
                    + LaneSpace(i,dest)*(human ? .34f : 1.8f) - offset.magnitude*.10f
                    + (human ? 0 : offset.x*AttackSign(i)*.16f);
                if (value > high) { best = j; high = value; }
            }
            if (best < 0) return;
            var mate = Players[best];
            _receivedAt = Inside(mate.Position + mate.Velocity*.20f +
                (through ? new Vector2(AttackSign(i)*3.2f, 0) : Vector2.zero));
            var path = _receivedAt-p.Position;
            Strike(i,path,Mathf.Clamp(7.5f+path.magnitude*.48f+(through?1:0),8,19),.25f);
            Receiver = best;
            if (best < 5) Active = best;
        }

        private void Shoot(int i, Vector2 aim, float power)
        {
            var p = Players[i]; int side = AttackSign(i);
            float angle = aim.sqrMagnitude > .01f ? aim.normalized.y : p.Facing.y * .50f;
            float targetY = Mathf.Clamp(angle * 1.9f + (i >= 5 ? -Mathf.Sign(Players[0].Position.y+.02f)*.86f : 0),-1.85f,1.85f);
            Vector2 dest = new(side*HalfLength,targetY);
            Strike(i,dest-p.Position, 13+power*12, 1.4f+power*3.4f);
            Shots[i/5]++; _shotFlying = true;
        }

        private void Tackle(int i, bool slide, Vector2 aim)
        {
            var p = Players[i];
            if (p.Recovery > 0 || i == Owner) return;
            Vector2 delta = Ball-p.Position;
            Vector2 dir = aim.sqrMagnitude > .04f ? aim.normalized : delta.normalized;
            p.Facing = dir; p.Kick = slide ? 0 : .26f;
            p.Recovery = slide ? .95f : .43f;
            if (slide) { p.Slide = .44f; p.SlidingContact = false; }
            else if (delta.magnitude < 1.04f && Vector2.Dot(dir,delta.normalized) > .48f && Height < .5f)
                Dislodge(i,dir,4.2f);
        }

        private void Dislodge(int i, Vector2 dir, float speed)
        {
            Contacts++;
            if (Owner >= 0) Players[Owner].Recovery = Mathf.Max(Players[Owner].Recovery,.24f);
            Owner = Receiver = -1; LastTouch = i;
            BallVelocity = dir*speed; _verticalSpeed = .55f; _releaseLock = .16f; _shotFlying = false;
            CancelShot(); Notice(i < 5 ? "青队断球" : "橙队断球",.7f);
        }

        private void SlideContact(int i)
        {
            var p = Players[i];
            if (p.SlidingContact) return;
            var toe = p.Position + p.Facing*.64f;
            if (Height < .5f && Vector2.Distance(toe,Ball) < .59f)
            { Dislodge(i,p.Facing,6); p.SlidingContact = true; return; }
            if (Owner < 0 || Owner/5 == i/5 || Vector2.Distance(toe,Players[Owner].Position) > .48f) return;
            p.SlidingContact = true; p.Slide = 0;
            Restart(Owner,Inside(Players[Owner].Position),"铲球犯规 · 任意球");
        }

        internal void Tick(float dt, Vector2 input, bool sprint, bool contain)
        {
            if (Paused || Finished) return;
            EventTime = Mathf.Max(0,EventTime-dt);
            if (RestartDelay > 0)
            {
                RestartDelay -= dt;
                if (_kickoffAfterGoal >= 0 && RestartDelay <= 0)
                {
                    int team = _kickoffAfterGoal;
                    _kickoffAfterGoal = -1;
                    Kickoff(team,team == 0 ? "青队中圈开球" : "橙队中圈开球");
                }
                return;
            }
            Elapsed += dt;
            if (Elapsed >= Half*HalfSeconds)
            {
                Elapsed = Half*HalfSeconds;
                if (Half == 1) { Half = 2; Kickoff(1,"交换场地 · 橙队开球"); }
                else { Finished = true; CancelShot(); }
                return;
            }
            if (_charging) Power = Mathf.Clamp01(Power+dt/.65f);
            _shotBuffer = Mathf.Max(0,_shotBuffer-dt);
            _passBuffer = Mathf.Max(0,_passBuffer-dt);
            _previousBall = Ball;
            _releaseLock = Mathf.Max(0,_releaseLock-dt);
            _carryTime += dt; _touchTime -= dt;
            _chaser[0] = Nearest(0,Ball+BallVelocity*.16f);
            _chaser[1] = Nearest(1,Ball+BallVelocity*.16f);
            for (int i = 0; i < Players.Length; i++)
            {
                var p = Players[i];
                p.Kick = Mathf.Max(0,p.Kick-dt); p.Dive = Mathf.Max(0,p.Dive-dt);
                p.Decision -= dt; p.Recovery = Mathf.Max(0,p.Recovery-dt);
                if (p.Slide > 0)
                {
                    p.Velocity = p.Facing*Mathf.Lerp(2,8,p.Slide/.44f);
                    p.Position = Inside(p.Position + p.Velocity*dt); p.Slide -= dt;
                    SlideContact(i);
                    if (RestartDelay > 0) return;
                    continue;
                }
                bool manual = i == Active;
                Vector2 dir = manual && (Receiver != i || input.sqrMagnitude > .01f) ? Vector2.ClampMagnitude(input,1) : AiDirection(i);
                if (RestartDelay > 0) return;
                float speed = manual ? (sprint ? 7.6f : 5.1f) : i%5 == 0 ? 4.9f : 5.25f;
                bool jockey = manual && contain && !Attacking;
                if (jockey) speed = 3.5f;
                if (p.Recovery > 0) speed *= .28f;
                p.Velocity = Vector2.MoveTowards(p.Velocity,dir*speed,dt*(dir.sqrMagnitude>.03f ? 24 : 33));
                p.Position = Inside(p.Position + p.Velocity*dt);
                Vector2 face = jockey || i%5==0 && i!=Owner ? (Ball-p.Position).normalized : dir;
                if (face.sqrMagnitude>.015f && p.Kick <= 0)
                    p.Facing = TurnTowards(p.Facing,face,dt*(sprint && manual ? 410 : 660));
            }
            Separate();
            if (Owner >= 0)
            {
                var p = Players[Owner];
                if (Owner % 5 == 0 && p.Dive > 0)
                {
                    float gathered = 1 - p.Dive/.43f;
                    Ball = Vector2.Lerp(p.SavePoint,p.Position+p.Facing*.33f,gathered);
                    Height = Mathf.Lerp(p.SaveHeight,.15f,gathered);
                    return;
                }
                Height = 0;
                // Touches are spaced farther apart when sprinting. Ball remains exposed between touches.
                if (_touchTime <= 0)
                {
                    bool fast = p.Velocity.magnitude > 5.6f;
                    _touchTime = fast ? .25f : .10f;
                    BallVelocity = p.Velocity + (p.Position+p.Facing*(fast?1.14f:.47f)-Ball)/_touchTime;
                }
                Ball += BallVelocity*dt;
            }
            else AdvanceBall(dt,input);
            if (RestartDelay <= 0) Boundaries();
        }

        private static Vector2 TurnTowards(Vector2 from,Vector2 to,float degrees)
        {
            float a = Mathf.Atan2(from.y,from.x)*Mathf.Rad2Deg;
            float b = Mathf.Atan2(to.y,to.x)*Mathf.Rad2Deg;
            float next = Mathf.MoveTowardsAngle(a,b,degrees)*Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(next),Mathf.Sin(next));
        }

        private Vector2 AiDirection(int i)
        {
            var p = Players[i]; int side = AttackSign(i), team = i/5, role = i%5;
            Vector2 goal = new(side*20,0);
            if (Owner == i)
            {
                if (p.Decision <= 0 && _carryTime > (role == 0 ? .48f : .35f))
                {
                    p.Decision = .28f;
                    if (role != 0 && Vector2.Distance(goal,p.Position) < 9)
                        Shoot(i, new Vector2(side, -Mathf.Sign(Players[(1-team)*5].Position.y+.01f)*.7f), .55f);
                    else if (role == 0 || Vector2.Distance(p.Position,Players[_chaser[1-team]].Position)<2.5f || _carryTime>2.1f)
                        Pass(i,new Vector2(side,0),role != 0 && _carryTime > 1);
                }
                return role == 0 ? Vector2.zero : (goal-p.Position).normalized;
            }
            Vector2 target;
            if (role == 0)
            {
                float z = Ball.y*Mathf.Clamp01(2.4f/Mathf.Max(2,Mathf.Abs(Ball.x+side*20)));
                if (_shotFlying && BallVelocity.x*side < -1 && _releaseLock < .12f)
                {
                    float travel = (-side*18.9f-Ball.x)/BallVelocity.x;
                    if (travel > 0 && travel < .65f) z = Ball.y+BallVelocity.y*travel;
                }
                target = new(-side*(18.8f-Mathf.Clamp((12-Mathf.Abs(Ball.x+side*20))*.12f,0,1.35f)),Mathf.Clamp(z,-1.85f,1.85f));
            }
            else if (Receiver == i)
            {
                Vector2 remaining = _receivedAt - Ball;
                bool arriving = remaining.sqrMagnitude < 2 || Vector2.Dot(remaining,BallVelocity) <= 0;
                target = arriving ? Ball + BallVelocity*.07f : _receivedAt;
            }
            else if ((Owner<0 || Owner/5!=team) && _chaser[team]==i)
            {
                target = Ball + (Owner<0 ? BallVelocity*.12f : Vector2.zero);
                if (Owner>=0 && p.Decision<=0 && p.Recovery<=0)
                {
                    float distance = Vector2.Distance(p.Position,Ball);
                    bool exposed = Vector2.Distance(Players[Owner].Position,Ball)>.75f;
                    Vector2 intercept = Ball + Players[Owner].Velocity*.10f - p.Position;
                    bool crossing = Vector2.Dot(intercept.normalized, Players[Owner].Facing) < .42f;
                    if (distance<.92f) { p.Decision=.58f; Tackle(i,false,Ball-p.Position); }
                    else if (exposed && crossing && distance<1.85f && Elapsed>=_slideReadyAt[team])
                    {
                        _slideReadyAt[team]=Elapsed+6;
                        Tackle(i,true,intercept);
                    }
                }
            }
            else
            {
                bool attack = Owner >= 0 ? Owner/5 == team : LastTouch/5 == team;
                float depth = role == 1 ? -7.5f : role == 4 ? 6 : 1.3f;
                float lane = role == 2 ? -7.2f : role == 3 ? 7.2f : role == 4 ? -1.3f : 1.3f;
                target = Inside(new Vector2(Ball.x*(attack?.75f:.5f) + side*(depth+(attack ? 1 : -4)), lane*(attack?1:.77f)+Ball.y*.18f));
            }
            return Vector2.ClampMagnitude((target-p.Position)*2,1);
        }

        private void Separate()
        {
            for (int i=0;i<9;i++) for (int j=i+1;j<10;j++)
            {
                var a=Players[i]; var b=Players[j]; var delta=b.Position-a.Position;
                float d=delta.magnitude;
                if (d>=.51f || a.Slide>0 || b.Slide>0) continue;
                Vector2 push=(d<.001f ? Vector2.right : delta/d)*((.51f-d)*.5f);
                a.Position=Inside(a.Position-push); b.Position=Inside(b.Position+push);
            }
        }

        private void AdvanceBall(float dt, Vector2 input)
        {
            Ball += BallVelocity*dt;
            BallVelocity = Vector2.MoveTowards(BallVelocity,Vector2.zero,(Height>.02f ? .6f : 3.4f)*dt);
            Height += _verticalSpeed*dt;
            _verticalSpeed -= 9.8f*dt;
            if (Height<=0) { Height=0; _verticalSpeed = _verticalSpeed < -.95f ? -_verticalSpeed*.31f : 0; }
            int best=-1; float nearest=float.PositiveInfinity;
            for (int i=0;i<10;i++)
            {
                var p=Players[i]; bool keeper=i%5==0;
                if (p.Recovery>0 || i==LastTouch && _releaseLock>0) continue;
                bool save=keeper && _shotFlying && i/5!=LastTouch/5 && Mathf.Abs(p.Position.x)>15;
                float reach=save ? .95f : keeper ? .69f : .46f;
                float distance=Vector2.Distance(p.Position,Ball);
                if (Height>(save?1.76f:.55f) || distance>reach || distance>=nearest) continue;
                nearest=distance; best=i;
            }
            if (best<0) return;
            if (best%5==0 && _shotFlying && best/5!=LastTouch/5)
            {
                var keeper = Players[best];
                Saves[best/5]++;
                keeper.Dive = .43f;
                keeper.SavePoint = Ball;
                keeper.SaveHeight = Height;
                Notice("门将扑救");
            }
            bool firstTime = _shotBuffer>0 && best<5 && best!=0; float charge=Power;
            Receive(best);
            if (firstTime) Shoot(best,input,charge);
            else if (_passBuffer > 0 && best == Active) Pass(best,_queuedDirection,_queuedThrough);
            _passBuffer = 0;
        }

        private void Boundaries()
        {
            if (Mathf.Abs(Ball.x)>HalfLength)
            {
                float side = Mathf.Sign(Ball.x);
                float fraction = Mathf.InverseLerp(_previousBall.x,Ball.x,side*HalfLength);
                float crossing = Mathf.Lerp(_previousBall.y,Ball.y,fraction);
                bool upright = Mathf.Abs(Mathf.Abs(crossing)-GoalHalfWidth) <= .16f && Height < 1.96f;
                bool bar = Mathf.Abs(Height+.16f-1.95f) <= .15f && Mathf.Abs(crossing) <= GoalHalfWidth;
                if (upright || bar)
                {
                    Ball = new Vector2(side*(HalfLength-.18f),crossing);
                    BallVelocity.x = -side*Mathf.Max(2,Mathf.Abs(BallVelocity.x)*.64f);
                    if (bar) _verticalSpeed = -Mathf.Max(1,Mathf.Abs(_verticalSpeed));
                    Owner = Receiver = -1;
                    Notice("击中门框");
                    return;
                }
                int scoring = side==AttackSign(1) ? 0 : 1;
                if (Mathf.Abs(crossing) < GoalHalfWidth && Height+.16f<1.95f)
                {
                    Goals[scoring]++;
                    if ((uint)LastTouch < ScorerGoals.Length && LastTouch / 5 == scoring)
                        ScorerGoals[LastTouch]++;
                    _kickoffAfterGoal = 1-scoring;
                    RestartDelay = 1.25f;
                    Ball = new Vector2(side*(HalfLength+.42f),crossing);
                    BallVelocity = Vector2.zero;
                    Owner = Receiver = -1;
                    CancelShot();
                    Notice(scoring==0 ? "青队进球！" : "橙队进球！",RestartDelay);
                }
                else if (LastTouch/5 != scoring)
                {
                    var spot=new Vector2(Mathf.Sign(Ball.x)*19.55f,Mathf.Sign(Ball.y)*10.65f);
                    Restart(Nearest(scoring,spot),spot,"角球");
                }
                else
                {
                    int keeper=(1-scoring)*5;
                    Restart(keeper,new Vector2(-AttackSign(keeper)*17,Mathf.Clamp(Ball.y,-3,3)),"球门球");
                }
            }
            else if (Mathf.Abs(Ball.y)>HalfWidth)
            {
                var spot=new Vector2(Mathf.Clamp(Ball.x,-19,19),Mathf.Sign(Ball.y)*10.55f);
                Restart(Nearest(1-LastTouch/5,spot),spot,"边线球");
            }
        }
    }
}
