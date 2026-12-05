using PCShopSell.Core.Session;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    internal enum FootballKick { None, Shot, ShortPass, ThroughBall, LongPass }

    // Positions and velocities are in pitch metres. X runs from goal to goal.
    internal sealed class FiveAsideMatch
    {
        internal const float HalfLength = 20, HalfWidth = 11, GoalHalfWidth = 2.01f, HalfSeconds = 120;
        internal const float DuelHalfLength = 12, DuelHalfWidth = 7, DuelGoalHalfWidth = 1.62f;
        internal sealed class Player
        {
            internal Vector2 Position, Velocity, Facing, SavePoint;
            internal float SaveHeight;
            internal float Recovery, Slide, Kick, Dive, Decision;
            internal bool SlidingContact;
        }

        internal readonly Player[] Players;
        internal readonly int[] Goals = new int[2], Shots = new int[2], Saves = new int[2];
        internal readonly int[] ScorerGoals;
        internal Vector2 Ball, BallVelocity;
        internal int Contacts { get; private set; }
        internal float Height, Elapsed, RestartDelay;
        internal float Power { get; private set; }
        internal bool ChargingKick => _charging != FootballKick.None;
        internal int Active, Owner = -1, LastTouch, Receiver = -1, Half = 1;
        internal bool Finished, Paused;
        internal string Event { get; private set; }
        internal float EventTime { get; private set; }
        internal bool IsDuel { get; }
        internal int TeamSize => IsDuel ? 1 : 5;
        internal float PitchHalfLength => IsDuel ? DuelHalfLength : HalfLength;
        internal float PitchHalfWidth => IsDuel ? DuelHalfWidth : HalfWidth;
        internal float PitchGoalHalfWidth => IsDuel ? DuelGoalHalfWidth : GoalHalfWidth;
        internal int TeamOf(int player) => player / TeamSize;
        internal bool Attacking => TeamOf(Owner >= 0 ? Owner : LastTouch) == 0;
        internal int AttackSign(int player) => (TeamOf(player) == 0 ? 1 : -1) * (Half == 1 ? 1 : -1);
        private bool IsKeeper(int player) => !IsDuel && player % TeamSize == 0;
        private float PeriodLength => IsDuel ? CityLifeCatalog.FootballDuelSeconds : HalfSeconds;
        private readonly int _cityDuration;
        internal float TimeLeft => Mathf.Max(0, Half * PeriodLength - Elapsed);
        internal int CityMinutes => Mathf.CeilToInt(_cityDuration * Mathf.Clamp01(Elapsed / (PeriodLength * (IsDuel ? 1 : 2))));
        private readonly int[] _chaser = new int[2];
        private float _verticalSpeed, _releaseLock, _carryTime, _touchTime, _kickBuffer;
        private bool _shotFlying;
        private FootballKick _charging, _queuedKick;
        private int _kickoffAfterGoal = -1;
        private readonly float[] _slideReadyAt = new float[2];
        private Vector2 _receivedAt, _kickAim, _previousBall;
        private static readonly Vector2[] Formation = {
            new(-18.7f,0), new(-9,1), new(-2,-4), new(-4,7), new(-.9f,2.6f)
        };

        internal FiveAsideMatch(int duelMinutes = 0)
        {
            IsDuel = duelMinutes > 0;
            _cityDuration = IsDuel ? duelMinutes : 30;
            Players = new Player[2 * TeamSize];
            ScorerGoals = new int[Players.Length];
            Active = IsDuel ? 0 : 2;
            for (int i = 0; i < Players.Length; i++) Players[i] = new Player();
            Kickoff(0, IsDuel ? "你先开球" : "上半场开球");
        }

        private void Notice(string text, float seconds = 1.3f) { Event = text; EventTime = seconds; }

        private void Kickoff(int team, string text)
        {
            for (int i = 0; i < Players.Length; i++)
            {
                var p = Players[i];
                p.Position = (IsDuel ? new Vector2(-3.5f, 0) : Formation[i % TeamSize]) * AttackSign(i);
                p.Facing = Vector2.right * AttackSign(i);
                p.Velocity = Vector2.zero;
                p.Recovery = p.Slide = p.Kick = p.Dive = 0;
            }
            Restart(team * TeamSize + (IsDuel ? 0 : 2), Vector2.zero, text, IsDuel ? .85f : 1.6f);
        }

        private void Receive(int i)
        {
            bool saved = IsKeeper(i) && Players[i].Dive > 0;
            Owner = LastTouch = i;
            Receiver = -1;
            _shotFlying = false;
            _carryTime = _touchTime = _verticalSpeed = Height = 0;
            BallVelocity = saved ? Vector2.zero : Vector2.ClampMagnitude(BallVelocity * .25f, 2.4f);
            if (TeamOf(i) == 0 && !IsKeeper(i)) Active = i;
            else CancelKick();
        }

        private void Restart(int taker, Vector2 at, string text, float delay = 1)
        {
            Receive(taker);
            CancelKick();
            BallVelocity = Vector2.zero;
            Players[taker].Position = at;
            Players[taker].Velocity = Vector2.zero;
            Players[taker].Recovery = Players[taker].Slide = 0;
            Players[taker].Facing = (new Vector2(AttackSign(taker) * PitchHalfLength, 0) - at).normalized;
            for (int i = 0; i < Players.Length; i++)
            {
                if (TeamOf(i) == TeamOf(taker)) continue;
                var away = Players[i].Position - at;
                if (away.magnitude < 2.6f)
                    Players[i].Position = Inside(at + (away.sqrMagnitude < .001f ? Vector2.right * AttackSign(taker) : away.normalized) * 2.7f);
            }
            Ball = at;
            RestartDelay = delay;
            Notice(text, delay + .55f);
        }

        private Vector2 Inside(Vector2 p) => new(
            Mathf.Clamp(p.x, -PitchHalfLength + .2f, PitchHalfLength - .2f),
            Mathf.Clamp(p.y, -PitchHalfWidth + .2f, PitchHalfWidth - .2f));

        private int Nearest(int team, Vector2 spot, int skip = -1)
        {
            int first = team * TeamSize + (IsDuel ? 0 : 1);
            int best = first;
            float shortest = float.PositiveInfinity;
            for (int i = first; i < (team + 1) * TeamSize; i++)
            {
                if (i == skip) continue;
                float distance = (Players[i].Position - spot).magnitude + Players[i].Recovery * 3;
                if (distance < shortest) { best = i; shortest = distance; }
            }
            return best;
        }

        internal void Switch()
        {
            if (IsDuel || Paused || Finished || Owner == Active) return;
            Active = Nearest(0, Ball + BallVelocity * .24f, Active);
            CancelKick();
        }

        internal void CancelKick()
        {
            _charging = _queuedKick = FootballKick.None;
            Power = _kickBuffer = 0;
        }

        internal void Defend(bool slide, Vector2 aim)
        {
            if (Paused || Finished || RestartDelay > 0 || Attacking) return;
            Tackle(Active, slide, aim);
        }

        internal void StartKick(FootballKick kick, Vector2 aim)
        {
            if (Paused || Finished || RestartDelay > 0 || ChargingKick || !Attacking ||
                (Owner >= 0 && Owner != Active) || (IsDuel && kick != FootballKick.Shot)) return;
            CancelKick();
            _charging = kick;
            _kickAim = aim.sqrMagnitude > .01f ? aim : IsDuel ? Players[Active].Facing : Vector2.zero;
        }

        internal void ReleaseKick(FootballKick kick, Vector2 aim)
        {
            if (_charging != kick) return;
            if (aim.sqrMagnitude > .01f) _kickAim = aim;
            _queuedKick = kick;
            _charging = FootballKick.None;
            _kickBuffer = .24f;
            TryQueuedKick();
        }

        private void TryQueuedKick()
        {
            if (_queuedKick == FootballKick.None || Owner != Active || Players[Active].Recovery > 0 ||
                (Ball - Players[Active].Position).sqrMagnitude > .98f * .98f) return;
            var kick = _queuedKick;
            var aim = _kickAim;
            float power = Power;
            CancelKick();
            if (kick == FootballKick.Shot) Shoot(Active, aim, power);
            else Pass(Active, aim, kick, power);
        }

        private void Strike(int i, Vector2 dir, float speed, float lift)
        {
            var p = Players[i];
            Contacts++;
            dir.Normalize();
            if (dir.sqrMagnitude == 0) dir = p.Facing;
            BallVelocity = dir * speed;
            Height = 0; _verticalSpeed = lift;
            Owner = -1; LastTouch = i; _releaseLock = .22f;
            p.Facing = dir; p.Kick = .30f; p.Recovery = .16f;
            Receiver = -1; _shotFlying = false;
            CancelKick();
        }

        private float LaneSpace(int i, Vector2 end)
        {
            Vector2 start = Ball, path = end - start;
            float gap = 4;
            int firstRival = (1 - TeamOf(i)) * TeamSize;
            for (int j = firstRival; j < firstRival + TeamSize; j++)
            {
                Vector2 to = Players[j].Position - start;
                float t = Vector2.Dot(to,path)/Mathf.Max(.001f,path.sqrMagnitude);
                if (t > .04f && t < 1.05f) gap = Mathf.Min(gap,(to-path*t).magnitude);
            }
            return gap;
        }

        private void Pass(int i, Vector2 aim, FootballKick kick, float power = .5f)
        {
            var p = Players[i]; int best = -1;
            float high = float.NegativeInfinity;
            bool human = i == Active;
            bool through = kick == FootballKick.ThroughBall;
            bool lofted = kick == FootballKick.LongPass;
            float preferredDistance = lofted ? Mathf.Lerp(9, 24, power) : Mathf.Lerp(3.5f, 11, power);
            if (aim.sqrMagnitude < .01f) aim = p.Facing;
            int first = TeamOf(i) * TeamSize;
            for (int j = first + 1; j < first + TeamSize; j++)
            {
                if (i == j) continue;
                var dest = Players[j].Position; var offset = dest-Ball;
                float value = Vector2.Dot(offset.normalized,aim.normalized)*(human ? 12 : 3)
                    + LaneSpace(i,dest)*(lofted ? .08f : human ? .34f : 1.8f)
                    - (human ? Mathf.Abs(offset.magnitude - preferredDistance) * .24f : offset.magnitude * .10f)
                    + (human ? 0 : offset.x*AttackSign(i)*.16f);
                if (value > high) { best = j; high = value; }
            }
            if (best < 0) return;
            var mate = Players[best];
            float lead = through ? (human ? Mathf.Lerp(1.9f, 4.1f, power) : 3.2f) : 0;
            _receivedAt = Inside(mate.Position + mate.Velocity * (lofted ? .42f : .2f)
                + new Vector2(AttackSign(i) * lead, 0));
            var path = _receivedAt - Ball;
            if (lofted)
            {
                float flight = Mathf.Clamp(path.magnitude / Mathf.Lerp(9, 21, power), .8f, 1.5f);
                Strike(i, path, path.magnitude / flight + .3f * flight, 4.9f * flight);
            }
            else
            {
                float speed = Mathf.Clamp(7.5f + path.magnitude * .48f + (through ? 1 : 0), 8, 19);
                Strike(i, path, human ? speed * Mathf.Lerp(.75f, 1.29f, power) : speed, .25f);
            }
            Receiver = best;
            if (TeamOf(best) == 0) Active = best;
        }

        private void Shoot(int i, Vector2 aim, float power)
        {
            var p = Players[i]; int side = AttackSign(i);
            float angle = aim.sqrMagnitude > .01f ? aim.normalized.y : p.Facing.y * .50f;
            if (IsDuel)
            {
                var target = new Vector2(side * PitchHalfLength, angle * (PitchGoalHalfWidth - .25f));
                Strike(i, target - Ball, 8 + power * 12, .7f + power * 1.8f);
                Shots[TeamOf(i)]++;
                _shotFlying = true;
                return;
            }
            float targetY = Mathf.Clamp(angle * 1.9f + (i >= 5 ? -Mathf.Sign(Players[0].Position.y+.02f)*.86f : 0),-1.85f,1.85f);
            Vector2 dest = new(side*HalfLength,targetY);
            Strike(i,dest-Ball, 13+power*12, 1.4f+power*3.4f);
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
            CancelKick();
            Notice(TeamOf(i) == 0 ? (IsDuel ? "你抢断了球" : "青队断球") : (IsDuel ? "对手抢断" : "橙队断球"), .7f);
        }

        private void SlideContact(int i)
        {
            var p = Players[i];
            if (p.SlidingContact) return;
            var toe = p.Position + p.Facing*.64f;
            if (Height < .5f && Vector2.Distance(toe,Ball) < .59f)
            { Dislodge(i,p.Facing,6); p.SlidingContact = true; return; }
            if (Owner < 0 || TeamOf(Owner) == TeamOf(i) || Vector2.Distance(toe,Players[Owner].Position) > .48f) return;
            p.SlidingContact = true; p.Slide = 0;
            Restart(Owner,Inside(Players[Owner].Position),"铲球犯规 · 任意球");
        }

        internal void Tick(float dt, Vector2 input, bool sprint, bool support)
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
                    Kickoff(team, team == 0 ? (IsDuel ? "你中圈开球" : "青队中圈开球") : (IsDuel ? "对手中圈开球" : "橙队中圈开球"));
                }
                return;
            }
            Elapsed += dt;
            if (Elapsed >= Half * PeriodLength)
            {
                Elapsed = Half * PeriodLength;
                if (!IsDuel && Half == 1) { Half = 2; Kickoff(1,"交换场地 · 橙队开球"); }
                else { Finished = true; CancelKick(); }
                return;
            }
            if (ChargingKick)
            {
                Power = Mathf.Clamp01(Power + dt / .65f);
                if (input.sqrMagnitude > .01f) _kickAim = input;
            }
            if (_queuedKick != FootballKick.None && (_kickBuffer -= dt) <= 0) CancelKick();
            _previousBall = Ball;
            _releaseLock = Mathf.Max(0,_releaseLock-dt);
            _carryTime += dt; _touchTime -= dt;
            Vector2 intercept = Ball + BallVelocity * .16f;
            bool callTeammate = support && !Attacking && !IsDuel;
            _chaser[0] = Nearest(0, intercept, callTeammate ? Active : -1);
            _chaser[1] = Nearest(1, intercept);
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
                float speed = manual ? (sprint ? 7.6f : 5.1f) : IsDuel ? 4.75f : IsKeeper(i) ? 4.9f : 5.25f;
                if (callTeammate && i == _chaser[0] && !Attacking) speed = 6.3f;
                bool jockey = manual && IsDuel && support && !Attacking && !sprint;
                if (jockey) speed = 3.5f;
                if (p.Recovery > 0) speed *= .28f;
                p.Velocity = Vector2.MoveTowards(p.Velocity,dir*speed,dt*(dir.sqrMagnitude>.03f ? 24 : 33));
                p.Position = Inside(p.Position + p.Velocity*dt);
                Vector2 face = jockey || IsKeeper(i) && i != Owner ? (Ball-p.Position).normalized : dir;
                if (face.sqrMagnitude>.015f && p.Kick <= 0)
                    p.Facing = TurnTowards(p.Facing,face,dt*(sprint && manual ? 410 : 660));
            }
            Separate();
            if (Owner >= 0)
            {
                var p = Players[Owner];
                if (IsKeeper(Owner) && p.Dive > 0)
                {
                    float gathered = 1 - p.Dive/.43f;
                    Ball = Vector2.Lerp(p.SavePoint,p.Position+p.Facing*.33f,gathered);
                    Height = Mathf.Lerp(p.SaveHeight,.15f,gathered);
                    return;
                }
                Dribble(p, dt);
                TryQueuedKick();
            }
            else AdvanceBall(dt);
            if (RestartDelay <= 0) Boundaries();
        }

        private void Dribble(Player player, float dt)
        {
            Height = 0;
            float pace = player.Velocity.magnitude;
            bool sprinting = pace > 5.6f;
            var offset = Ball - player.Position;
            float reach = sprinting ? 1.04f : .82f;
            BallVelocity = Vector2.MoveTowards(BallVelocity, Vector2.zero, (pace < .3f ? 9f : 4.4f) * dt);
            if (_touchTime <= 0 && pace >= .3f && offset.sqrMagnitude <= reach * reach)
            {
                Vector2 running = player.Velocity / pace;
                float ahead = Vector2.Dot(running, offset);
                // A turn cannot pull the ball across the body. The player must catch up for the next touch.
                if (ahead > -.42f || offset.sqrMagnitude < .48f * .48f)
                {
                    float lead = sprinting ? .92f : .46f;
                    float push = Mathf.Clamp((lead - ahead) * 4.2f, -.8f, sprinting ? 3.2f : 2.8f);
                    BallVelocity = Vector2.MoveTowards(BallVelocity, running * (pace + push), sprinting ? 10.8f : 7.6f);
                    _touchTime = sprinting ? .22f : .12f;
                }
            }
            Ball += BallVelocity * dt;
            if ((Ball - player.Position).sqrMagnitude > 1.48f * 1.48f)
            {
                Owner = -1;
                _releaseLock = .08f;
            }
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
            var p = Players[i]; int side = AttackSign(i), team = TeamOf(i), role = i % TeamSize;
            Vector2 goal = new(side * PitchHalfLength, 0);
            if (Owner == i)
            {
                bool inReach = (Ball - p.Position).sqrMagnitude <= .98f * .98f;
                if (IsDuel)
                {
                    var defender = Players[Active];
                    float lane = -Mathf.Sign(defender.Position.y - p.Position.y + .01f);
                    if (inReach && p.Decision <= 0 && _carryTime > .4f && Vector2.Distance(goal, p.Position) < 6.8f && LaneSpace(i, goal) > .67f)
                    {
                        p.Decision = .6f;
                        Shoot(i, new Vector2(side, lane * .7f), .51f);
                    }
                    bool underPressure = Vector2.Distance(defender.Position, p.Position) < 3.2f &&
                        (defender.Position.x - p.Position.x) * side > -.35f;
                    return (goal - p.Position + Vector2.up * (underPressure ? lane * 2.5f : 0)).normalized;
                }
                if (inReach && p.Decision <= 0 && _carryTime > (role == 0 ? .48f : .35f))
                {
                    p.Decision = .28f;
                    if (role != 0 && Vector2.Distance(goal,p.Position) < 9)
                        Shoot(i, new Vector2(side, -Mathf.Sign(Players[(1-team)*5].Position.y+.01f)*.7f), .55f);
                    else if (role == 0 || Vector2.Distance(p.Position,Players[_chaser[1-team]].Position)<2.5f || _carryTime>2.1f)
                        Pass(i, new Vector2(side, 0), role != 0 && _carryTime > 1 ? FootballKick.ThroughBall : FootballKick.ShortPass);
                }
                return role == 0 ? Vector2.zero : (goal-p.Position).normalized;
            }
            Vector2 target;
            if (IsKeeper(i))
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
            else if ((Owner < 0 || TeamOf(Owner) != team) && _chaser[team] == i)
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
                bool attack = TeamOf(Owner >= 0 ? Owner : LastTouch) == team;
                float depth = role == 1 ? -7.5f : role == 4 ? 6 : 1.3f;
                float lane = role == 2 ? -7.2f : role == 3 ? 7.2f : role == 4 ? -1.3f : 1.3f;
                target = Inside(new Vector2(Ball.x*(attack?.75f:.5f) + side*(depth+(attack ? 1 : -4)), lane*(attack?1:.77f)+Ball.y*.18f));
            }
            return Vector2.ClampMagnitude((target-p.Position)*2,1);
        }

        private void Separate()
        {
            for (int i = 0; i < Players.Length - 1; i++) for (int j = i + 1; j < Players.Length; j++)
            {
                var a=Players[i]; var b=Players[j]; var delta=b.Position-a.Position;
                float d=delta.magnitude;
                if (d>=.51f || a.Slide>0 || b.Slide>0) continue;
                Vector2 push=(d<.001f ? Vector2.right : delta/d)*((.51f-d)*.5f);
                a.Position=Inside(a.Position-push); b.Position=Inside(b.Position+push);
            }
        }

        private void AdvanceBall(float dt)
        {
            Ball += BallVelocity*dt;
            BallVelocity = Vector2.MoveTowards(BallVelocity,Vector2.zero,(Height>.02f ? .6f : 3.4f)*dt);
            Height += _verticalSpeed*dt;
            _verticalSpeed -= 9.8f*dt;
            if (Height<=0) { Height=0; _verticalSpeed = _verticalSpeed < -.95f ? -_verticalSpeed*.31f : 0; }
            int best=-1; float nearest=float.PositiveInfinity;
            for (int i = 0; i < Players.Length; i++)
            {
                var p=Players[i]; bool keeper=IsKeeper(i);
                if (p.Recovery>0 || i==LastTouch && _releaseLock>0) continue;
                bool save=keeper && _shotFlying && TeamOf(i) != TeamOf(LastTouch) && Mathf.Abs(p.Position.x)>15;
                float reach=save ? .95f : keeper ? .69f : .46f;
                float distance=Vector2.Distance(p.Position,Ball);
                if (Height>(save?1.76f:.55f) || distance>reach || distance>=nearest) continue;
                nearest=distance; best=i;
            }
            if (best<0) return;
            if (IsKeeper(best) && _shotFlying && TeamOf(best) != TeamOf(LastTouch))
            {
                var keeper = Players[best];
                Saves[TeamOf(best)]++;
                keeper.Dive = .43f;
                keeper.SavePoint = Ball;
                keeper.SaveHeight = Height;
                Notice("门将扑救");
            }
            Receive(best);
            TryQueuedKick();
        }

        private void Boundaries()
        {
            if (Mathf.Abs(Ball.x) > PitchHalfLength)
            {
                float side = Mathf.Sign(Ball.x);
                float fraction = Mathf.InverseLerp(_previousBall.x, Ball.x, side * PitchHalfLength);
                float crossing = Mathf.Lerp(_previousBall.y,Ball.y,fraction);
                bool upright = Mathf.Abs(Mathf.Abs(crossing) - PitchGoalHalfWidth) <= .16f && Height < 1.96f;
                bool bar = Mathf.Abs(Height+.16f-1.95f) <= .15f && Mathf.Abs(crossing) <= PitchGoalHalfWidth;
                if (upright || bar)
                {
                    Ball = new Vector2(side * (PitchHalfLength - .18f), crossing);
                    BallVelocity.x = -side*Mathf.Max(2,Mathf.Abs(BallVelocity.x)*.64f);
                    if (bar) _verticalSpeed = -Mathf.Max(1,Mathf.Abs(_verticalSpeed));
                    Owner = Receiver = -1;
                    Notice("击中门框");
                    return;
                }
                int scoring = side == AttackSign(0) ? 0 : 1;
                if (Mathf.Abs(crossing) < PitchGoalHalfWidth && Height+.16f<1.95f)
                {
                    Goals[scoring]++;
                    if ((uint)LastTouch < ScorerGoals.Length && TeamOf(LastTouch) == scoring)
                        ScorerGoals[LastTouch]++;
                    _kickoffAfterGoal = 1-scoring;
                    RestartDelay = 1.25f;
                    Ball = new Vector2(side * (PitchHalfLength + .42f), crossing);
                    BallVelocity = Vector2.zero;
                    Owner = Receiver = -1;
                    CancelKick();
                    Notice(scoring == 0 ? (IsDuel ? "你进球了！" : "青队进球！") : (IsDuel ? "对手进球！" : "橙队进球！"), RestartDelay);
                }
                else if (TeamOf(LastTouch) != scoring)
                {
                    var spot = new Vector2(side * (PitchHalfLength - .45f), Mathf.Sign(Ball.y) * (PitchHalfWidth - .35f));
                    Restart(Nearest(scoring,spot),spot,"角球");
                }
                else
                {
                    int taker = (1 - scoring) * TeamSize;
                    Restart(taker, new Vector2(-AttackSign(taker) * (PitchHalfLength - 3), Mathf.Clamp(Ball.y, -3, 3)), "球门球");
                }
            }
            else if (Mathf.Abs(Ball.y) > PitchHalfWidth)
            {
                var spot = new Vector2(Mathf.Clamp(Ball.x, -PitchHalfLength + 1, PitchHalfLength - 1),
                    Mathf.Sign(Ball.y) * (PitchHalfWidth - .45f));
                Restart(Nearest(1 - TeamOf(LastTouch), spot), spot, IsDuel ? "边线开球" : "边线球");
            }
        }
    }
}
