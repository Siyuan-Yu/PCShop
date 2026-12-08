using PCShopSell.Core.Session;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    internal enum FootballKick { None, Shot, ShortPass, ThroughBall, LongPass }
    internal enum FootballRestart { None, Kickoff, FreeKick, GoalClearance, Corner, KickIn }

    // Positions and velocities are in pitch metres. X runs from goal to goal.
    internal sealed class FiveAsideMatch
    {
        private const float PitchScale = 1.5f;
        private const float GroundDrag = 3.4f;
        internal const float HalfLength = 20 * PitchScale, HalfWidth = 11 * PitchScale, GoalHalfWidth = 2.01f, HalfSeconds = 120;
        internal const float DuelHalfLength = 12, DuelHalfWidth = 7, DuelGoalHalfWidth = 1.62f;
        internal const float SaveAnimationTime = .36f;
        internal sealed class Player
        {
            internal Vector2 Position, Velocity, Facing, SavePoint;
            internal float SaveHeight;
            internal float Recovery, Slide, Kick, Dive, Decision;
            internal bool SlidingContact;
            internal float Throw;
        }

        internal readonly Player[] Players;
        internal readonly int[] Goals = new int[2], Shots = new int[2], Saves = new int[2];
        internal readonly int[] ScorerGoals;
        internal Vector2 Ball, BallVelocity;
        internal int Contacts { get; private set; }
        internal float Height, Elapsed, RestartDelay;
        internal float Power { get; private set; }
        internal bool ChargingKick => _charging != FootballKick.None;
        internal int PassTarget { get; private set; } = -1;
        internal Vector2 KickDirection => !ChargingKick ? Vector2.zero :
            (_charging == FootballKick.Shot ? ShotTarget(Active, _kickAim) - Ball :
                PassTarget >= 0 ? PassDestination(Active, PassTarget, _charging, Power) - Ball : _kickAim).normalized;
        internal FootballRestart RestartKind { get; private set; }
        internal int RestartTeam => _restartTaker < 0 ? -1 : TeamOf(_restartTaker);
        internal int RestartCount { get; private set; }
        internal bool RestartReady => RestartKind != FootballRestart.None && RestartDelay <= 0;
        internal bool KeeperHolding => Owner >= 0 && _keeperHold > 0;
        internal bool KeeperDistributing => (KeeperHolding && Owner == Active) || (RestartKind == FootballRestart.GoalClearance && RestartTeam == 0 && !IsDuel);
        internal bool Stopped => RestartKind != FootballRestart.None || RestartDelay > 0;
        internal bool CanKick => !Stopped ? Attacking : RestartReady && RestartTeam == 0;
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
        private float _verticalSpeed, _releaseLock, _carryTime, _kickBuffer, _keeperHold, _restartWait;
        private bool _shotFlying;
        private FootballKick _charging, _queuedKick;
        private int _kickoffAfterGoal = -1, _restartTaker = -1, _restartLastTouch = -1;
        private readonly float[] _slideReadyAt = new float[2];
        private Vector2 _receivedAt, _kickAim, _previousBall, _dribbleSide;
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
            Kickoff(0, IsDuel ? "中圈开球" : "上半场开球");
        }

        private void Notice(string text, float seconds = 1.3f) { Event = text; EventTime = seconds; }

        private void Kickoff(int team, string text)
        {
            for (int i = 0; i < Players.Length; i++)
            {
                var p = Players[i];
                p.Position = (IsDuel ? new Vector2(-3.5f, 0) : Formation[i % TeamSize] * PitchScale) * AttackSign(i);
                p.Facing = Vector2.right * AttackSign(i);
                p.Velocity = Vector2.zero;
                p.Recovery = p.Slide = p.Kick = p.Dive = p.Throw = p.Decision = 0;
            }
            int taker = team * TeamSize + (IsDuel ? 0 : 2);
            if (!IsDuel) Players[team * TeamSize + 4].Position = new Vector2(-.8f, 4.9f) * AttackSign(taker);
            SetRestart(FootballRestart.Kickoff, taker, Vector2.zero, text);
        }

        private void Receive(int i, bool withHands = false)
        {
            int previousActive = Active;
            Owner = LastTouch = i;
            Receiver = -1;
            _restartLastTouch = -1;
            _shotFlying = false;
            _carryTime = _verticalSpeed = 0;
            _keeperHold = withHands ? 4 : 0;
            var p = Players[i];
            _dribbleSide = Ball - p.Position;
            if (!withHands) Height = 0;
            BallVelocity = withHands ? Vector2.zero : Vector2.ClampMagnitude(BallVelocity * .25f, 2.4f);
            if (TeamOf(i) == 0) Active = i;
            if (i != previousActive) CancelKick();
        }

        private void SetRestart(FootballRestart kind, int taker, Vector2 at, string text)
        {
            CancelKick();
            RestartKind = kind;
            _restartTaker = taker;
            _restartLastTouch = -1;
            RestartCount++;
            _restartWait = 0;
            Owner = Receiver = -1;
            LastTouch = taker;
            _shotFlying = false;
            _keeperHold = _verticalSpeed = Height = 0;
            BallVelocity = Vector2.zero;
            var player = Players[taker];
            Vector2 forward = (new Vector2(AttackSign(taker) * PitchHalfLength, 0) - at).normalized;
            bool hands = kind == FootballRestart.GoalClearance && !IsDuel;
            player.Position = Inside(at - forward * (hands ? .4f : .56f));
            player.Facing = forward;
            float distance = IsDuel ? 2.7f : kind == FootballRestart.Kickoff ? PitchHalfWidth * (3.2f / 11) : 5;
            for (int i = 0; i < Players.Length; i++)
            {
                var p = Players[i];
                p.Velocity = Vector2.zero;
                p.Slide = p.Recovery = p.Dive = p.Kick = p.Throw = 0;
                if (TeamOf(i) == TeamOf(taker)) continue;
                Vector2 away = p.Position - at;
                if (away.sqrMagnitude < distance * distance)
                    p.Position = RestartOpponentPosition(taker, at, away, distance);
                else if (hands && InPenaltyArea(taker, p.Position))
                    p.Position.x = -AttackSign(taker) * (PitchHalfLength * .75f - .35f);
            }
            Ball = at;
            if (hands) Height = 1;
            if (RestartTeam == 0) Active = taker;
            else if (!IsDuel) Active = Nearest(0, at);
            RestartDelay = .6f;
            Notice(text);
        }

        private Vector2 RestartOpponentPosition(int taker, Vector2 at, Vector2 away, float distance)
        {
            Vector2 inward = -at.normalized;
            if (inward.sqrMagnitude < .01f) inward = Vector2.right * AttackSign(taker);
            Vector2 spot = Inside(at + away.normalized * (distance + .12f));
            if ((spot - at).sqrMagnitude < distance * distance)
                spot = Inside(at + inward * (distance + .12f));
            if (RestartKind == FootballRestart.GoalClearance && !IsDuel && InPenaltyArea(taker, spot))
                spot.x = -AttackSign(taker) * (PitchHalfLength * .75f - .35f);
            return spot;
        }

        private bool InPenaltyArea(int keeper, Vector2 spot) =>
            spot.x * -AttackSign(keeper) >= PitchHalfLength * .75f && Mathf.Abs(spot.y) <= PitchHalfWidth * (5f / 11);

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
            if (IsDuel || Paused || Finished || Stopped || Owner == Active ||
                Active == Receiver && TeamOf(LastTouch) == 0) return;
            Active = Nearest(0, Ball + BallVelocity * .24f, Active);
            CancelKick();
        }

        internal void CancelKick()
        {
            _charging = _queuedKick = FootballKick.None;
            Power = _kickBuffer = 0;
            PassTarget = -1;
        }

        internal void Defend(bool slide, Vector2 aim)
        {
            if (Paused || Finished || Stopped || Attacking || KeeperHolding) return;
            Tackle(Active, slide, aim);
        }

        internal void StartKick(FootballKick kick, Vector2 aim)
        {
            if (Paused || Finished || ChargingKick || !CanKick ||
                (Owner >= 0 && Owner != Active) || (IsDuel && kick != FootballKick.Shot) ||
                (!IsDuel && RestartKind == FootballRestart.Kickoff && kick != FootballKick.ShortPass) ||
                (!IsDuel && kick == FootballKick.Shot && (KeeperDistributing || RestartKind == FootballRestart.KickIn))) return;
            CancelKick();
            _charging = kick;
            Vector2 defaultAim = Players[Active].Facing;
            if (KeeperDistributing) defaultAim = Vector2.right * AttackSign(Active);
            if (RestartKind == FootballRestart.Kickoff && !IsDuel) defaultAim = Vector2.up * AttackSign(Active);
            _kickAim = aim.sqrMagnitude > .01f ? aim.normalized : defaultAim;
            UpdatePassTarget();
        }

        internal void ReleaseKick(FootballKick kick, Vector2 aim)
        {
            if (_charging != kick) return;
            UpdateKickAim(aim);
            _queuedKick = kick;
            _charging = FootballKick.None;
            _kickBuffer = .24f;
            TryQueuedKick();
        }

        private void TryQueuedKick()
        {
            if (_queuedKick == FootballKick.None) return;
            bool restarting = RestartReady && _restartTaker == Active;
            if (!restarting && (Owner != Active || Players[Active].Recovery > 0 ||
                (Ball - Players[Active].Position).sqrMagnitude > 1.28f * 1.28f)) return;
            var kick = _queuedKick;
            var aim = _kickAim;
            float power = Power;
            int target = PassTarget;
            CancelKick();
            if (kick == FootballKick.Shot) Shoot(Active, aim, power);
            else Pass(Active, aim, kick, power, target);
        }

        private void Strike(int i, Vector2 dir, float speed, float lift, bool byHand = false)
        {
            var p = Players[i];
            Contacts++;
            dir.Normalize();
            if (dir.sqrMagnitude == 0) dir = p.Facing;
            BallVelocity = dir * speed;
            if (!byHand) Height = 0;
            _verticalSpeed = lift;
            Owner = -1; LastTouch = i; _releaseLock = .22f;
            p.Facing = dir;
            if (byHand) { p.Throw = .28f; p.Dive = 0; }
            else p.Kick = .30f;
            p.Recovery = .16f;
            _keeperHold = 0;
            if (RestartKind != FootballRestart.None)
            {
                _restartLastTouch = i;
                _restartTaker = -1;
                RestartKind = FootballRestart.None;
                EventTime = 0;
            }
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

        private void UpdateKickAim(Vector2 aim)
        {
            if (aim.sqrMagnitude < .01f || Vector2.Dot(_kickAim, aim.normalized) > .999f) return;
            _kickAim = aim.normalized;
            UpdatePassTarget();
        }

        private void UpdatePassTarget()
        {
            if (_charging == FootballKick.Shot) return;
            PassTarget = SelectReceiver(Active, _kickAim, _charging, true, PassTarget);
        }

        private int SelectReceiver(int i, Vector2 aim, FootballKick kick, bool assisted, int current = -1)
        {
            bool kickoff = RestartKind == FootballRestart.Kickoff;
            float minimumDot = kick == FootballKick.LongPass ? .58f : kick == FootballKick.ThroughBall ? .65f : .72f;
            float preferredDistance = (kick == FootballKick.LongPass ? 14 : kick == FootballKick.ThroughBall ? 8 : 5.5f) * PitchScale;
            int best = -1;
            float high = float.NegativeInfinity;
            int first = TeamOf(i) * TeamSize;
            for (int j = first + 1; j < first + TeamSize; j++)
            {
                if (i == j) continue;
                Vector2 dest = Players[j].Position;
                Vector2 offset = dest - Ball;
                if (offset.sqrMagnitude < .65f * .65f) continue;
                float dot = Vector2.Dot(offset.normalized, aim);
                if (assisted && !kickoff && dot < minimumDot - (j == current ? .08f : 0)) continue;
                float value = assisted || kickoff
                    ? dot * 9 - Mathf.Abs(offset.magnitude - preferredDistance) * .11f + (j == current ? .30f : 0)
                    : dot * 3 + LaneSpace(i, dest) * 1.75f - offset.magnitude * .12f + offset.x * AttackSign(i) * .13f;
                if (value > high) { best = j; high = value; }
            }
            return best;
        }

        private void Pass(int i, Vector2 aim, FootballKick kick, float power = .5f, int target = -2)
        {
            bool kickoff = RestartKind == FootballRestart.Kickoff;
            bool byHand = KeeperHolding || RestartKind == FootballRestart.GoalClearance;
            bool lofted = kick == FootballKick.LongPass && !kickoff;
            if (target == -2) target = SelectReceiver(i, aim, kick, false);
            if (kickoff && target < 0) target = i / TeamSize * TeamSize + 4;
            Vector2 path = aim * Mathf.Lerp(5, lofted ? 31 : 22, power);
            if (target >= 0)
            {
                _receivedAt = PassDestination(i, target, kick, power);
                path = _receivedAt - Ball;
            }
            if (lofted)
            {
                float flight = Mathf.Clamp(path.magnitude / Mathf.Lerp(13, 23, power), .65f, 1.58f);
                Strike(i, path, path.magnitude / flight + .3f * flight, 4.9f * flight - (byHand ? Height / flight : 0), byHand);
            }
            else
            {
                float arrival = Mathf.Lerp(kickoff ? 2.7f : 3.6f, kickoff ? 5.8f : 9.4f, power);
                float speed = Mathf.Sqrt(arrival * arrival + 2 * GroundDrag * path.magnitude);
                Strike(i, path, speed, byHand ? -.65f : 0, byHand);
            }
            Receiver = target;
            if (target >= 0 && TeamOf(target) == 0) Active = target;
            else if (TeamOf(i) == 0 && IsKeeper(i)) Active = Nearest(0, Ball + path);
        }

        private Vector2 PassDestination(int passer, int target, FootballKick kick, float power)
        {
            var mate = Players[target];
            bool kickoff = RestartKind == FootballRestart.Kickoff;
            float lead = kick == FootballKick.ThroughBall && !kickoff ? Mathf.Lerp(1.8f, 4.8f, power) : 0;
            float runTime = kick == FootballKick.LongPass && !kickoff ? .32f : .16f;
            Vector2 run = mate.Velocity.sqrMagnitude > 2 ? mate.Velocity.normalized : Vector2.right * AttackSign(passer);
            return Inside(mate.Position + mate.Velocity * runTime + run * lead);
        }

        private Vector2 ShotTarget(int player, Vector2 aim)
        {
            float angle = aim.sqrMagnitude > .01f ? aim.normalized.y : Players[player].Facing.y * .5f;
            float edge = PitchGoalHalfWidth - .26f;
            float targetY = angle * edge;
            if (!IsDuel && TeamOf(player) == 1) targetY -= Mathf.Sign(Players[0].Position.y + .02f) * .62f;
            return new Vector2(AttackSign(player) * PitchHalfLength, Mathf.Clamp(targetY, -edge, edge));
        }

        private void Shoot(int i, Vector2 aim, float power)
        {
            float speed = IsDuel ? 8 + power * 12 : 15 + power * 16;
            float lift = IsDuel ? .7f + power * 1.8f : 1.45f + power * 3.1f;
            Strike(i, ShotTarget(i, aim) - Ball, speed, lift);
            Shots[TeamOf(i)]++; _shotFlying = true;
        }

        private void Tackle(int i, bool slide, Vector2 aim)
        {
            var p = Players[i];
            if (p.Recovery > 0 || i == Owner || i == _restartLastTouch || KeeperHolding) return;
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
            _restartLastTouch = -1;
            BallVelocity = dir*speed; _verticalSpeed = .55f; _releaseLock = .16f; _shotFlying = false;
            CancelKick();
            Notice(TeamOf(i) == 0 ? (IsDuel ? "你抢断了球" : "青队断球") : (IsDuel ? "对手抢断" : "橙队断球"), .7f);
        }

        private void SlideContact(int i)
        {
            var p = Players[i];
            if (p.SlidingContact || KeeperHolding) return;
            var toe = p.Position + p.Facing*.64f;
            if (Height < .5f && Vector2.Distance(toe,Ball) < .59f)
            { Dislodge(i,p.Facing,6); p.SlidingContact = true; return; }
            if (Owner < 0 || TeamOf(Owner) == TeamOf(i) || Vector2.Distance(toe,Players[Owner].Position) > .48f) return;
            p.SlidingContact = true; p.Slide = 0;
            SetRestart(FootballRestart.FreeKick, Owner, Inside(Players[Owner].Position), "铲球犯规 · 任意球");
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
                    Kickoff(team, "中圈开球");
                }
                return;
            }
            if (ChargingKick)
            {
                Power = Mathf.Clamp01(Power + dt / .65f);
                UpdateKickAim(input);
            }
            if (RestartReady)
            {
                if (RestartTeam == 1 && (_restartWait += dt) >= .55f) ExecuteAiRestart();
                return;
            }
            Elapsed += dt;
            if (Elapsed >= Half * PeriodLength)
            {
                Elapsed = Half * PeriodLength;
                if (!IsDuel && Half == 1) { Half = 2; Kickoff(1,"换边后开球"); }
                else { Finished = true; CancelKick(); }
                return;
            }
            if (_queuedKick != FootballKick.None && (_kickBuffer -= dt) <= 0) CancelKick();
            _previousBall = Ball;
            _releaseLock = Mathf.Max(0,_releaseLock-dt);
            _carryTime += dt;
            Vector2 intercept = Ball + BallVelocity * .16f;
            bool callTeammate = support && !Attacking && !IsDuel && !KeeperHolding;
            _chaser[0] = Nearest(0, intercept, callTeammate ? Active : -1);
            _chaser[1] = Nearest(1, intercept);
            if (Receiver >= 0) _chaser[TeamOf(Receiver)] = Receiver;
            for (int i = 0; i < Players.Length; i++)
            {
                var p = Players[i];
                p.Kick = Mathf.Max(0,p.Kick-dt); p.Dive = Mathf.Max(0,p.Dive-dt);
                p.Throw = Mathf.Max(0,p.Throw-dt);
                p.Decision -= dt; p.Recovery = Mathf.Max(0,p.Recovery-dt);
                if (p.Slide > 0)
                {
                    p.Velocity = p.Facing*Mathf.Lerp(2,8,p.Slide/.44f);
                    p.Position = Inside(p.Position + p.Velocity*dt); p.Slide -= dt;
                    SlideContact(i);
                    if (Stopped) return;
                    continue;
                }
                if (i == Owner && KeeperHolding) continue;
                bool manual = i == Active;
                Vector2 dir = manual && (Receiver != i || input.sqrMagnitude > .01f) ? Vector2.ClampMagnitude(input,1) : AiDirection(i);
                float speed = manual ? (sprint ? 7.6f : 5.1f) : IsDuel ? 4.75f : IsKeeper(i) ? 5.5f : 5.45f;
                if (i == Owner && sprint && manual && Vector2.Dot(dir, p.Facing) < .48f) speed = 4.9f;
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
                if (KeeperHolding)
                {
                    UpdateKeeperHold(Owner, dt);
                    return;
                }
                Dribble(p, dt, Owner == Active && sprint && p.Velocity.magnitude > 5.6f);
                Boundaries();
                if (!Stopped) TryQueuedKick();
            }
            else AdvanceBall(dt);
        }

        private void ExecuteAiRestart()
        {
            int taker = _restartTaker;
            int side = AttackSign(taker);
            if (IsDuel || RestartKind == FootballRestart.FreeKick && (PitchHalfLength - Ball.x * side) < 13)
                Shoot(taker, Players[taker].Facing, IsDuel ? .3f : .57f);
            else
                Pass(taker, RestartKind == FootballRestart.Kickoff ? Vector2.up * side : Players[taker].Facing, FootballKick.ShortPass, .33f);
        }

        private void UpdateKeeperHold(int keeper, float dt)
        {
            var p = Players[keeper];
            float gathered = 1 - p.Dive / SaveAnimationTime;
            Ball = Vector2.Lerp(p.SavePoint, p.Position + p.Facing * .4f, gathered);
            Height = Mathf.Lerp(p.SaveHeight, 1, gathered);
            TryQueuedKick();
            if (!KeeperHolding) return;
            float remaining = _keeperHold - dt;
            float releaseAt = TeamOf(keeper) == 0 ? 0 : 3.2f;
            if (remaining <= releaseAt)
                Pass(keeper, Vector2.right * AttackSign(keeper), FootballKick.ShortPass, .38f);
            else _keeperHold = remaining;
        }

        private void Dribble(Player player, float dt, bool sprinting)
        {
            Height = 0;
            float pace = player.Velocity.magnitude;
            Vector2 forward = pace > .6f ? player.Velocity / pace : player.Facing;
            Vector2 side = new(-forward.y, forward.x);
            // Steer the offset and the ball separately so a pivot rolls the ball around the feet.
            float preferredSide = Vector2.Dot(_dribbleSide, side) < 0 ? -.21f : .21f;
            Vector2 preferred = forward * (sprinting ? .96f : .47f) + side * preferredSide;
            _dribbleSide = Vector2.MoveTowards(_dribbleSide, preferred, dt * (sprinting ? 3.8f : 6.6f));
            Vector2 offset = Ball - player.Position;
            Vector2 wanted = player.Velocity + (_dribbleSide - offset) * (sprinting ? 12 : 16);
            BallVelocity = Vector2.MoveTowards(BallVelocity, Vector2.ClampMagnitude(wanted, sprinting ? 10.6f : 8.8f),
                dt * (sprinting ? 42 : 72));
            Ball += BallVelocity * dt;
            if ((Ball - player.Position).sqrMagnitude > 1.82f * 1.82f)
            {
                Owner = -1;
                _releaseLock = .12f;
                CancelKick();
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
                    if (role != 0 && Vector2.Distance(goal,p.Position) < 12)
                        Shoot(i, new Vector2(side, -Mathf.Sign(Players[(1-team)*5].Position.y+.01f)*.7f), .55f);
                    else if (role == 0 || Vector2.Distance(p.Position,Players[_chaser[1-team]].Position)<2.5f || _carryTime>2.1f)
                        Pass(i, new Vector2(side, 0), role != 0 && _carryTime > 1 ? FootballKick.ThroughBall : FootballKick.ShortPass);
                }
                return role == 0 ? Vector2.zero : (goal-p.Position).normalized;
            }
            Vector2 target;
            if (IsKeeper(i))
            {
                float depth = PitchHalfLength + Ball.x * side;
                float stepOut = Mathf.Lerp(2.65f, .72f, Mathf.Clamp01(depth / 18));
                float z = Ball.y * Mathf.Clamp01(4.5f / Mathf.Max(2, depth));
                float x = -side * (PitchHalfLength - stepOut);
                if (Owner < 0 && BallVelocity.x * side < -1 && TeamOf(LastTouch) != team)
                {
                    float travel = (x - Ball.x) / BallVelocity.x;
                    if (travel > 0 && travel < .9f) z = Ball.y + BallVelocity.y * travel;
                }
                target = new(x, Mathf.Clamp(z, -PitchGoalHalfWidth - .3f, PitchGoalHalfWidth + .3f));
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
                if (Owner>=0 && !KeeperHolding && p.Decision<=0 && p.Recovery<=0)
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
                target = Inside(new Vector2(Ball.x*(attack?.75f:.5f) + side*(depth+(attack ? 1 : -4))*PitchScale,
                    lane*(attack?1:.77f)*PitchScale+Ball.y*.18f));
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
            BallVelocity = Vector2.MoveTowards(BallVelocity,Vector2.zero,(Height>.02f ? .6f : GroundDrag)*dt);
            Height += _verticalSpeed*dt;
            _verticalSpeed -= 9.8f*dt;
            if (Height<=0) { Height=0; _verticalSpeed = _verticalSpeed < -.95f ? -_verticalSpeed*.31f : 0; }
            if (Mathf.Abs(Ball.x) > PitchHalfLength || Mathf.Abs(Ball.y) > PitchHalfWidth)
            {
                Boundaries();
                return;
            }

            int best = -1;
            bool catchWithHands = false;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < Players.Length; i++)
            {
                var p = Players[i];
                if (p.Recovery > 0 || i == _restartLastTouch || i == LastTouch && _releaseLock > 0) continue;
                bool catchBall = IsKeeper(i) && TeamOf(i) != TeamOf(LastTouch) &&
                    InPenaltyArea(i, p.Position) && InPenaltyArea(i, Ball);
                float reach = catchBall ? (_shotFlying ? 1.15f : .9f) : i == Receiver ? .84f : .56f;
                float distance = Vector2.Distance(p.Position, Ball);
                float rank = distance - (i == Receiver ? .13f : 0);
                if (Height > (catchBall ? 1.76f : .48f) || distance > reach || rank >= nearest) continue;
                nearest = rank;
                best = i;
                catchWithHands = catchBall;
            }
            if (best < 0) return;
            if (catchWithHands)
            {
                var keeper = Players[best];
                if (_shotFlying) Saves[TeamOf(best)]++;
                keeper.Dive = SaveAnimationTime;
                keeper.SavePoint = Ball;
                keeper.SaveHeight = Height;
                keeper.Facing = (Ball - keeper.Position).sqrMagnitude > .01f
                    ? (Ball - keeper.Position).normalized : Vector2.right * AttackSign(best);
                keeper.Velocity = Vector2.zero;
                Notice("门将用手接球");
            }
            Receive(best, catchWithHands);
            TryQueuedKick();
        }

        private void Boundaries()
        {
            bool beyondGoalLine = Mathf.Abs(Ball.x) > PitchHalfLength;
            bool beyondTouchLine = Mathf.Abs(Ball.y) > PitchHalfWidth;
            float goalSide = Mathf.Sign(Ball.x), touchSide = Mathf.Sign(Ball.y);
            float goalCrossing = beyondGoalLine ? Mathf.InverseLerp(_previousBall.x, Ball.x, goalSide * PitchHalfLength) : float.PositiveInfinity;
            float touchCrossing = beyondTouchLine ? Mathf.InverseLerp(_previousBall.y, Ball.y, touchSide * PitchHalfWidth) : float.PositiveInfinity;
            if (beyondGoalLine && goalCrossing <= touchCrossing)
            {
                float side = goalSide;
                float crossing = Mathf.Lerp(_previousBall.y, Ball.y, goalCrossing);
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
                    _keeperHold = _verticalSpeed = 0;
                    Owner = Receiver = -1;
                    CancelKick();
                    Notice(scoring == 0 ? (IsDuel ? "你进球了！" : "青队进球！") : (IsDuel ? "对手进球！" : "橙队进球！"), RestartDelay);
                }
                else if (TeamOf(LastTouch) != scoring)
                {
                    var spot = new Vector2(side * (PitchHalfLength - .24f), Mathf.Sign(crossing) * (PitchHalfWidth - .24f));
                    SetRestart(FootballRestart.Corner, Nearest(scoring, spot), spot, "角球");
                }
                else
                {
                    int taker = (1 - scoring) * TeamSize;
                    SetRestart(FootballRestart.GoalClearance, taker, new Vector2(side * (PitchHalfLength - 3), Mathf.Clamp(crossing, -3, 3)), "球门球");
                }
            }
            else if (beyondTouchLine)
            {
                var spot = new Vector2(Mathf.Clamp(Mathf.Lerp(_previousBall.x, Ball.x, touchCrossing), -PitchHalfLength + .25f, PitchHalfLength - .25f),
                    touchSide * (PitchHalfWidth - .03f));
                SetRestart(FootballRestart.KickIn, Nearest(1 - TeamOf(LastTouch), spot), spot, "边线开球");
            }
        }
    }
}
