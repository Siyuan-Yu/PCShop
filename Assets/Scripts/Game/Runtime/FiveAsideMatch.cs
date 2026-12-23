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
        private const float GroundDrag = 3.4f, AirDrag = .6f, BallGravity = 9.8f;
        private const float RunSpeed = 3.9f, SprintSpeed = 6.5f, AiRunSpeed = 3.85f, ChaseSpeed = 4.8f;
        private const float InterceptStep = .10f;
        private const int InterceptSamples = 18;
        internal const float HalfLength = 20 * PitchScale, HalfWidth = 13 * PitchScale, GoalHalfWidth = 2.01f, HalfSeconds = 120;
        internal const float DuelHalfLength = 12, DuelHalfWidth = 7, DuelGoalHalfWidth = 1.62f;
        internal const float SaveAnimationTime = .36f;
        internal const float FirstTouchTime = .18f;
        internal sealed class Player
        {
            internal Vector2 Position, Velocity, Facing, SavePoint;
            internal float SaveHeight, Stretch;
            internal float Recovery, Slide, Kick, Dive, Decision, FirstTouch;
            internal bool SlidingContact;
            internal float Throw;
            internal float Freshness = 1;
            internal FootballPlayerProfile Ability = FootballPlayerProfile.Standard;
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
        internal bool Receiving => !IsDuel && !Stopped && Owner < 0 && Active == Receiver;
        internal Vector2 KickOrigin => Receiving ? _receivePoint : Ball;
        internal Vector2 KickDirection
        {
            get
            {
                var kick = ChargingKick ? _charging : Receiving ? _queuedKick : FootballKick.None;
                if (kick == FootballKick.None) return Vector2.zero;
                return (kick == FootballKick.Shot ? ShotTarget(Active, _kickAim) - KickOrigin :
                    PassPath(Active, _kickAim, kick, PassTarget)).normalized;
            }
        }
        internal FootballRestart RestartKind { get; private set; }
        internal int RestartTeam => _restartTaker < 0 ? -1 : TeamOf(_restartTaker);
        internal int RestartCount { get; private set; }
        internal bool RestartReady => RestartKind != FootballRestart.None && RestartDelay <= 0;
        internal bool KeeperHolding => Owner >= 0 && _keeperHold > 0;
        internal bool CanRushKeeper => !IsDuel && !Stopped && !Paused && !Finished && !Attacking && !KeeperHolding && !_shotFlying;
        internal bool KeeperRushing => _keeperRushHeld && CanRushKeeper;
        internal bool KeeperDistributing => (KeeperHolding && Owner == Active) || (RestartKind == FootballRestart.GoalClearance && RestartTeam == 0 && !IsDuel);
        internal bool Stopped => RestartKind != FootballRestart.None || RestartDelay > 0;
        internal bool CanKick => !Stopped
            ? Attacking && (IsDuel || Owner >= 0 || Active == Receiver ||
                Height <= .7f && (Ball - Players[Active].Position).sqrMagnitude <= 2.1f * 2.1f)
            : RestartReady && RestartTeam == 0;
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
        private readonly FootballFormation _homeFormation;
        internal float TimeLeft => Mathf.Max(0, Half * PeriodLength - Elapsed);
        internal int CityMinutes => IsDuel && Finished ? _cityDuration : Mathf.CeilToInt(_cityDuration * Mathf.Clamp01(Elapsed / (PeriodLength * (IsDuel ? 1 : 2))));
        private readonly int[] _chaser = { -1, -1 };
        private readonly Vector2[] _interceptPoint;
        private readonly float[] _interceptTime;
        private readonly (Vector2 Point, float Height)[] _ballPath = new (Vector2, float)[InterceptSamples];
        private float _verticalSpeed, _releaseLock, _carryTime, _kickBuffer, _keeperHold, _restartWait;
        private FootballKick _incomingPass;
        private Vector2 _receivePoint, _touchIntent;
        private int _runner = -1;
        private float _runTime, _manualSwitchTime;
        private Vector2 _runTarget;
        private bool _shotFlying;
        private bool _keeperRushHeld;
        private float _ballReleasedAt, _screenDelay;
        private FootballKick _charging, _queuedKick;
        private int _kickoffAfterGoal = -1, _restartTaker = -1, _restartLastTouch = -1;
        private readonly float[] _slideReadyAt = new float[2];
        private Vector2 _kickAim, _previousBall, _dribbleSide;
        private readonly bool _coach;
        private float _carryStart, _lastRunSide;

        internal FiveAsideMatch(int duelMinutes = 0, string[] lineup = null, FootballFormation formation = FootballFormation.Diamond,
            string rival = null)
        {
            IsDuel = duelMinutes > 0;
            _coach = IsDuel && rival == "life_coach";
            _homeFormation = formation;
            _cityDuration = IsDuel ? duelMinutes : 30;
            Players = new Player[2 * TeamSize];
            _interceptPoint = new Vector2[Players.Length];
            _interceptTime = new float[Players.Length];
            ScorerGoals = new int[Players.Length];
            Active = IsDuel ? 0 : 2;
            for (int i = 0; i < Players.Length; i++)
                Players[i] = new Player { Ability = !IsDuel && lineup?.Length == Players.Length
                    ? FootballPlayerProfile.For(lineup[i]) : FootballPlayerProfile.Standard };
            Kickoff(0, IsDuel ? "中圈开球" : "上半场开球");
        }

        private void Notice(string text, float seconds = 1.3f) { Event = text; EventTime = seconds; }

        private (float X, float Y) Shape(int player)
        {
            var position = FootballFormations.Position(FormationOf(player), player % TeamSize);
            return (position.X, position.Y * (PitchHalfWidth / 14f));
        }
        private static float AbilityScale(int value, float slope = .004f) => 1 + (value - 60) * slope;
        private static float RunningScale(Player player) => AbilityScale(player.Ability.Pace) * Mathf.Lerp(.84f, 1, player.Freshness);

        private void Kickoff(int team, string text)
        {
            for (int i = 0; i < Players.Length; i++)
            {
                var p = Players[i];
                var formation = Shape(i);
                p.Position = (IsDuel ? new Vector2(-3.5f, 0) : new Vector2(formation.X, formation.Y)) * AttackSign(i);
                p.Facing = Vector2.right * AttackSign(i);
                p.Velocity = Vector2.zero;
                p.Recovery = p.Slide = p.Kick = p.Dive = p.Throw = p.Decision = 0;
            }
            int taker = team * TeamSize + (IsDuel ? 0 : 2);
            SetRestart(FootballRestart.Kickoff, taker, Vector2.zero, text);
        }

        private void Receive(int i, bool withHands = false)
        {
            int previousActive = Active;
            bool ownPass = Receiver == i && !withHands;
            bool lost = Attacking && TeamOf(i) != 0;
            if (TeamOf(LastTouch) != TeamOf(i)) _runner = -1;
            Owner = LastTouch = i;
            Receiver = -1;
            _restartLastTouch = -1;
            _shotFlying = false;
            _carryTime = _verticalSpeed = 0;
            _keeperHold = withHands ? 4 : 0;
            var p = Players[i];
            _dribbleSide = Ball - p.Position;
            Vector2 incoming = BallVelocity;
            if (!withHands) Height = 0;
            BallVelocity = withHands ? Vector2.zero : Vector2.ClampMagnitude(BallVelocity * .25f, 2.4f);
            if (TeamOf(i) == 0) Active = i;
            else if (lost && !IsDuel && _manualSwitchTime <= 0)
            {
                // Keep a nearby defender under the user's control. Do not strand them at the other goal.
                int next = SwitchCandidate;
                float gap = Vector2.Distance(Players[Active].Position, Ball);
                if (next >= 0 && gap > 6 && (IsKeeper(Active) || Vector2.Distance(Players[next].Position, Ball) + 2 < gap))
                    Active = next;
            }
            if (i != previousActive) CancelKick();
            if (ownPass && i == previousActive && TeamOf(i) == 0 && !IsKeeper(i) && _queuedKick == FootballKick.None)
            {
                // Cushion the approach rather than inheriting the full speed of an automatic chase.
                p.FirstTouch = FirstTouchTime;
                float carry = Mathf.Max(0, Vector2.Dot(p.Velocity, _touchIntent));
                p.Velocity = p.Velocity * .32f + _touchIntent * Mathf.Max(1.05f, carry * .68f);
                // A ball from behind should roll past the heel instead of braking behind the runner.
                float roll = Mathf.Clamp(Vector2.Dot(incoming - p.Velocity, _touchIntent), 0, 6);
                BallVelocity = Vector2.Lerp(BallVelocity, p.Velocity, .65f) + _touchIntent * roll;
            }
        }

        private void SetRestart(FootballRestart kind, int taker, Vector2 at, string text)
        {
            CancelInput();
            _runner = -1;
            _manualSwitchTime = 0;
            _chaser[0] = _chaser[1] = -1;
            RestartKind = kind;
            _restartTaker = taker;
            _restartLastTouch = -1;
            RestartCount++;
            _carryStart = _restartWait = 0;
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
                p.Slide = p.Recovery = p.Dive = p.Kick = p.Throw = p.FirstTouch = p.Stretch = 0;
                if (TeamOf(i) == TeamOf(taker))
                {
                    if (hands && i != taker && (p.Position - at).sqrMagnitude < 6.25f)
                        p.Position = KeeperOutlet(i, taker, at);
                    continue;
                }
                if (hands)
                {
                    p.Position = KeeperClearancePosition(taker, p.Position, at);
                    continue;
                }
                Vector2 away = p.Position - at;
                if (away.sqrMagnitude < distance * distance)
                    p.Position = RestartOpponentPosition(taker, at, away, distance);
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
            return spot;
        }

        private Vector2 KeeperClearancePosition(int keeper, Vector2 position, Vector2 ball)
        {
            if (!InPenaltyArea(keeper, position) && (position - ball).sqrMagnitude >= 9) return position;
            int side = AttackSign(keeper);
            float safeDepth = Mathf.Max(position.x * side, -PitchHalfLength * .75f + .6f, ball.x * side + 3);
            return Inside(new Vector2(safeDepth * side, position.y));
        }

        private Vector2 KeeperOutlet(int player, int keeper, Vector2 ball)
        {
            int side = AttackSign(keeper);
            int role = player % TeamSize;
            float depth = Mathf.Max(ball.x * side + 4.5f, -PitchHalfLength + 7 + role * 3.1f);
            return Inside(new Vector2(depth * side, Shape(player).Y * side));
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

        internal int SwitchCandidate
        {
            get
            {
                if (IsDuel || Paused || Finished || Stopped && RestartTeam != 1 || Owner == Active) return -1;
                Vector2 at = Owner < 0 ? Inside(PredictBall(.34f)) : Inside(Ball + Players[Owner].Velocity * .24f);
                int best = -1;
                float bestScore = float.PositiveInfinity;
                int forward = AttackSign(0);
                for (int i = 1; i < TeamSize; i++)
                {
                    var p = Players[i];
                    if (i == Active || p.Slide > 0 || i == _restartLastTouch) continue;
                    Vector2 fromBall = p.Position - at;
                    float beyondBall = Mathf.Clamp(fromBall.x * forward, 0, 6);
                    float score = (fromBall + p.Velocity * .17f).magnitude + p.Recovery * 8 + (Attacking ? 0 : beyondBall * .48f);
                    if (Owner < 0 && !Stopped && _interceptTime[i] > 0 && !float.IsInfinity(_interceptTime[i]))
                        score = _interceptTime[i] * ChaseSpeed;
                    if (score >= bestScore) continue;
                    best = i;
                    bestScore = score;
                }
                return best;
            }
        }

        internal void Switch()
        {
            int next = SwitchCandidate;
            if (next < 0) return;
            Active = next;
            _manualSwitchTime = .8f;
            CancelKick();
        }

        internal void CancelInput()
        {
            _keeperRushHeld = false;
            CancelKick();
        }

        internal void UpdateKeeperRush(bool pressed, bool held)
        {
            // A through ball held across a turnover must not pull the keeper out of goal.
            _keeperRushHeld = held && CanRushKeeper && (pressed || _keeperRushHeld);
        }

        internal void CancelKick()
        {
            _charging = _queuedKick = FootballKick.None;
            Power = _kickBuffer = 0;
            PassTarget = -1;
        }

        internal void Defend(bool slide, Vector2 aim)
        {
            if (Paused || Finished || Stopped || KeeperHolding || Attacking && (IsDuel || Owner >= 0)) return;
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
            if (kick != FootballKick.Shot) _kickAim = SafePassAim(Active, _kickAim);
            UpdatePassTarget();
        }

        internal void ReleaseKick(FootballKick kick, Vector2 aim)
        {
            if (_charging != kick) return;
            UpdateKickAim(aim);
            _queuedKick = kick;
            _charging = FootballKick.None;
            _kickBuffer = IsDuel ? .24f : Receiving ? .56f : .32f;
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
            if (IsDuel && restarting && power < .55f) RollIn(Active,aim);
            else if (kick == FootballKick.Shot) Shoot(Active, aim, power);
            else Pass(Active, aim, kick, power, target);
        }

        private void Strike(int i, Vector2 dir, float speed, float lift, bool byHand = false)
        {
            var p = Players[i];
            Contacts++;
            dir.Normalize();
            if (dir.sqrMagnitude == 0) dir = p.Facing;
            BallVelocity = dir * speed;
            _ballReleasedAt = Elapsed;
            _screenDelay = 0;
            if (!byHand) Height = 0;
            _verticalSpeed = lift;
            Owner = -1; LastTouch = i; _releaseLock = .22f;
            p.Facing = dir;
            if (byHand) { p.Throw = .28f; p.Dive = 0; }
            else p.Kick = .30f;
            p.Recovery = .16f;
            _keeperHold = 0;
            p.FirstTouch = 0;
            _runner = -1;
            System.Array.Clear(_interceptTime, 0, _interceptTime.Length);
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
            Vector2 start = PassOrigin(i), path = end - start;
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

        private float LandingSpace(int passer, Vector2 landing)
        {
            float gap = 4;
            int firstRival = (1 - TeamOf(passer)) * TeamSize;
            for (int j = firstRival; j < firstRival + TeamSize; j++)
                gap = Mathf.Min(gap, Vector2.Distance(Players[j].Position, landing));
            return gap;
        }

        private void UpdateKickAim(Vector2 aim)
        {
            if (aim.sqrMagnitude > .01f)
                _kickAim = _charging == FootballKick.Shot ? aim.normalized : SafePassAim(Active, aim.normalized);
            UpdatePassTarget();
        }

        private void UpdatePassTarget()
        {
            if (_charging == FootballKick.Shot) return;
            PassTarget = SelectReceiver(Active, _kickAim, _charging, true, PassTarget);
        }

        private Vector2 SafePassAim(int passer, Vector2 aim)
        {
            if (!IsKeeper(passer)) return aim;
            int forward = AttackSign(passer);
            return new Vector2(forward * Mathf.Max(.38f, aim.x * forward), aim.y).normalized;
        }

        private Vector2 PassOrigin(int passer) => passer == Receiver ? _receivePoint : Ball;

        private bool SafePassTarget(int passer, Vector2 destination) =>
            !IsKeeper(passer) || (destination.x - PassOrigin(passer).x) * AttackSign(passer) >= .75f;

        private int SelectReceiver(int i, Vector2 aim, FootballKick kick, bool assisted, int current = -1)
        {
            bool kickoff = RestartKind == FootballRestart.Kickoff;
            bool lofted = kick == FootballKick.LongPass;
            float preferredDistance = lofted ? 24 : (kick == FootballKick.ThroughBall ? 8 : 5.5f) * PitchScale;
            float minimumDot = lofted ? -.20f : -.45f;
            int side = AttackSign(i);
            int best = -1;
            float high = float.NegativeInfinity;
            int first = TeamOf(i) * TeamSize;
            for (int j = first; j < first + TeamSize; j++)
            {
                if (j == i || Players[j].Slide > 0) continue;
                bool backPass = IsKeeper(j);
                if (backPass && (!assisted || kickoff || kick != FootballKick.ShortPass || aim.x * side > -.65f)) continue;
                Vector2 offset = Players[j].Position - PassOrigin(i);
                if (offset.sqrMagnitude < .65f * .65f) continue;
                Vector2 dest = PassDestination(i, j, kick);
                if (!SafePassTarget(i, dest)) continue;
                float dot = Vector2.Dot(offset.normalized, aim);
                if (backPass && dot < .80f) continue;
                // Through balls and long passes can play into space if the runners are behind the aim.
                if (assisted && kick != FootballKick.ShortPass && dot < minimumDot &&
                    Vector2.Dot((dest - PassOrigin(i)).normalized, aim) < minimumDot) continue;
                float space = lofted ? LandingSpace(i, dest) : LaneSpace(i, dest);
                float value = assisted || kickoff
                    ? dot * 6 + space * .42f - Mathf.Abs(offset.magnitude - preferredDistance) * .16f
                      + (kick == FootballKick.ThroughBall ? Mathf.Clamp(offset.x * side * .13f, -1.6f, 1.6f) : 0)
                      + (j == current ? .38f : 0) - (backPass ? .9f : 0)
                    : dot * 3 + space * 1.75f - offset.magnitude * .12f + offset.x * side * .13f;
                if (value > high) { best = j; high = value; }
            }
            return best;
        }

        private void Pass(int i, Vector2 aim, FootballKick kick, float power = .5f, int target = -2)
        {
            bool kickoff = RestartKind == FootballRestart.Kickoff;
            bool byHand = KeeperHolding || RestartKind == FootballRestart.GoalClearance;
            bool lofted = kick == FootballKick.LongPass && !kickoff;
            aim = SafePassAim(i, aim);
            if (target == -2 || IsKeeper(i) && (target < 0 || !SafePassTarget(i, PassDestination(i, target, kick))))
                target = SelectReceiver(i, aim, kick, false);
            Vector2 path = PassPath(i, aim, kick, target);
            // A tap already covers the selected pass. Firmness changes its arrival speed.
            float firmness = Mathf.SmoothStep(0, 1, power);
            if (!kickoff && path.sqrMagnitude > 1)
            {
                var perpendicular = new Vector2(-path.y, path.x).normalized;
                float spread = Mathf.Lerp(.85f, .08f, Mathf.InverseLerp(38, 84, Players[i].Ability.Passing));
                path += perpendicular * (Mathf.Sin((Contacts + 1) * 8.71f + i) * spread);
                if (target >= 0) path = Inside(Ball + path) - Ball;
            }
            if (lofted)
            {
                float hangTime = Mathf.Clamp(.5f + path.magnitude * .036f, .82f, 2.15f);
                float flight = Mathf.Lerp(hangTime, Mathf.Max(.70f, hangTime * .72f), firmness);
                Strike(i, path, path.magnitude / flight + AirDrag * .5f * flight,
                    BallGravity * .5f * flight - (byHand ? Height / flight : 0), byHand);
            }
            else
            {
                float arrival = Mathf.Lerp(kick == FootballKick.ThroughBall ? 8.8f : 7.8f, kickoff ? 10f : 12.5f, firmness);
                float speed = Mathf.Sqrt(arrival * arrival + 2 * GroundDrag * path.magnitude);
                Strike(i, path, speed, byHand ? -.65f : 0, byHand);
            }
            Receiver = target;
            _incomingPass = kick;
            // Short passes invite a short check towards the ball. Runs and lobs meet it in stride.
            _receivePoint = Ball + path;
            if (kick == FootballKick.ShortPass && target >= 0)
            {
                float runningAway = Mathf.InverseLerp(.4f, 3, Vector2.Dot(Players[target].Velocity, path.normalized));
                _receivePoint -= path.normalized * (Mathf.Min(1.9f, path.magnitude * .16f) * (1 - runningAway));
            }
            if (target >= 0 && !IsKeeper(i) && !IsKeeper(target) && !kickoff && !HoldsDefensiveLine(i))
                StartSupportRun(i, target);
            if (target >= 0 && TeamOf(target) == 0) Active = target;
            else if (TeamOf(i) == 0 && IsKeeper(i)) Active = Nearest(0, Ball + path);
        }

        private Vector2 PassPath(int passer, Vector2 aim, FootballKick kick, int target)
        {
            if (target >= 0) return PassDestination(passer, target, kick) - PassOrigin(passer);
            float distance = kick == FootballKick.ShortPass ? 8 : kick == FootballKick.ThroughBall ? 14 : 23;
            return SafePassAim(passer, aim) * distance;
        }

        private Vector2 PassDestination(int passer, int target, FootballKick kick)
        {
            var mate = Players[target];
            if (kick == FootballKick.ShortPass)
                return Inside(mate.Position + mate.Velocity * .26f);

            Vector2 offset = mate.Position - PassOrigin(passer);
            float distance = offset.magnitude;
            Vector2 space;
            if (kick == FootballKick.LongPass)
            {
                float leadTime = Mathf.Clamp(.28f + distance * .019f, .35f, .85f);
                Vector2 lead = Vector2.ClampMagnitude(mate.Velocity * leadTime, distance * .38f);
                space = mate.Position + lead - offset.normalized * Mathf.Min(.75f, distance * .10f);
            }
            else
            {
                int forward = AttackSign(passer);
                Vector2 run = new Vector2(forward * Mathf.Max(1.5f, mate.Velocity.x * forward), mate.Velocity.y).normalized;
                float lead = Mathf.Clamp(distance * .30f, .8f, 5.4f) * RunningScale(mate);
                space = mate.Position + run * lead;
            }
            space.x = Mathf.Clamp(space.x, -PitchHalfLength + 1, PitchHalfLength - 1);
            space.y = Mathf.Clamp(space.y, -PitchHalfWidth + 1.2f, PitchHalfWidth - 1.2f);
            return space;
        }

        private Vector2 ShotTarget(int player, Vector2 aim)
        {
            float angle = aim.sqrMagnitude > .01f ? aim.normalized.y : Players[player].Facing.y * .5f;
            float edge = PitchGoalHalfWidth - .26f;
            float targetY = angle * edge;
            return new Vector2(AttackSign(player) * PitchHalfLength, Mathf.Clamp(targetY, -edge, edge));
        }

        private void Shoot(int i, Vector2 aim, float power)
        {
            float speed = IsDuel ? 8 + power * 12 : 15 + power * 16;
            float lift = IsDuel ? .7f + power * 1.8f : 1.45f + power * 3.1f;
            var target = ShotTarget(i, aim);
            if (_coach && i == Active && Mathf.Abs(Ball.y) > 1) _lastRunSide = Mathf.Sign(Ball.y);
            if (!IsDuel)
            {
                int accuracy = Players[i].Ability.Shooting;
                speed *= AbilityScale(accuracy);
                float spread = Mathf.Lerp(.55f, .08f, Mathf.InverseLerp(40, 85, accuracy));
                target.y += Mathf.Sin((Contacts + 1) * 5.37f + i) * spread;
            }
            Strike(i, target - Ball, speed, lift);
            if (!IsDuel) _screenDelay = KeeperScreenDelay(i);
            Shots[TeamOf(i)]++; _shotFlying = true;
        }

        private void Tackle(int i, bool slide, Vector2 aim)
        {
            var p = Players[i];
            if (p.Recovery > 0 || i == Owner || i == _restartLastTouch || KeeperHolding) return;
            Vector2 delta = Ball-p.Position;
            Vector2 dir = aim.sqrMagnitude > .04f ? aim.normalized : delta.normalized;
            p.Facing = dir; p.Kick = slide ? 0 : .26f;
            p.Recovery = (slide ? .95f : .43f) / (IsDuel ? 1 : AbilityScale(p.Ability.Defense, .006f));
            if (slide) { p.Slide = .44f; p.SlidingContact = false; }
            else if (delta.magnitude < 1.04f * (IsDuel ? 1 : AbilityScale(p.Ability.Defense, .006f))
                && Vector2.Dot(dir,delta.normalized) > .48f && Height < .5f)
            {
                // A well-timed standing challenge pokes the ball within the tackler's next step.
                // Stretching for it still produces a loose ball that either side can win.
                if (IsDuel || Owner < 0)
                {
                    Dislodge(i, dir, 4.2f);
                    return;
                }
                Vector2 exposed = Ball - Players[Owner].Position;
                if (Vector2.Dot(exposed, dir) > .30f) return; // The carrier is shielding the ball.
                bool close = delta.sqrMagnitude < 1 && Vector2.Dot(dir, delta.normalized) > .82f;
                Vector2 across = new Vector2(-dir.y, dir.x);
                across *= Mathf.Sign(Vector2.Dot(across, exposed));
                if (close)
                {
                    p.Recovery *= .32f;
                    Players[Owner].Recovery = Mathf.Max(Players[Owner].Recovery, .38f);
                }
                Dislodge(i, (dir * .35f + across).normalized, close ? 1.55f : 4.2f);
            }
        }

        private void Dislodge(int i, Vector2 dir, float speed)
        {
            Contacts++;
            if (Owner >= 0)
            {
                Players[Owner].FirstTouch = 0;
                Players[Owner].Recovery = Mathf.Max(Players[Owner].Recovery, .24f);
            }
            Owner = Receiver = -1; LastTouch = i;
            _runner = -1;
            _restartLastTouch = -1;
            BallVelocity = dir*speed; _verticalSpeed = .55f; _releaseLock = .16f; _shotFlying = false;
            _ballReleasedAt = Elapsed;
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
            if (!CanRushKeeper) _keeperRushHeld = false;
            if (Paused || Finished) return;
            EventTime = Mathf.Max(0,EventTime-dt);
            if (RestartDelay > 0)
            {
                RestartDelay -= dt;
                if (_kickoffAfterGoal >= 0 && RestartDelay <= 0)
                {
                    if (IsDuel && Goals[1-_kickoffAfterGoal] >= CityLifeCatalog.FootballDuelTarget)
                    {
                        _kickoffAfterGoal = -1;
                        Finished = true;
                        return;
                    }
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
                if (IsDuel && RestartTeam == 0 && !ChargingKick)
                {
                    _carryStart = input.sqrMagnitude > .1f ? _carryStart + dt : 0;
                    if (_carryStart >= .16f) RollIn(Active,input);
                }
                else if (RestartTeam == 1 && (_restartWait += dt) >= (IsDuel ? .55f : .85f)) ExecuteAiRestart();
                return;
            }
            Elapsed += dt;
            if (Elapsed >= Half * PeriodLength)
            {
                Elapsed = Half * PeriodLength;
                if (!IsDuel && Half == 1)
                {
                    foreach (var p in Players) p.Freshness = Mathf.Min(1, p.Freshness + .28f);
                    Half = 2;
                    Kickoff(1,"换边后开球");
                }
                else { Finished = true; CancelKick(); }
                return;
            }
            if (_queuedKick != FootballKick.None && (_kickBuffer -= dt) <= 0) CancelKick();
            _previousBall = Ball;
            _releaseLock = Mathf.Max(0,_releaseLock-dt);
            _carryTime += dt;
            _manualSwitchTime = Mathf.Max(0, _manualSwitchTime - dt);
            if (_runner >= 0 && (_runTime -= dt) <= 0) _runner = -1;
            bool deliberateMove = input.sqrMagnitude > .01f;
            // Once the pass is behind the intended touch, the live loose-ball race takes over.
            if (Receiver >= 0 && (BallVelocity.sqrMagnitude < .01f ||
                Vector2.Dot(Ball - _receivePoint, BallVelocity.normalized) > 1.2f))
            {
                if (Active == Receiver) CancelKick();
                Receiver = -1;
            }
            _touchIntent = Receiving && !ChargingKick && _queuedKick == FootballKick.None
                ? Vector2.ClampMagnitude(input, 1) : Vector2.zero;
            bool looseBall = Owner < 0;
            bool callTeammate = support && !Attacking && !IsDuel && !KeeperHolding && !ChargingKick;
            if (looseBall && !IsDuel)
                PlanLooseBall(deliberateMove && !ChargingKick && !Receiving ? input : Vector2.zero, callTeammate);
            else
            {
                _chaser[0] = Nearest(0, Ball, callTeammate ? Active : -1);
                _chaser[1] = Nearest(1, Ball);
            }
            for (int i = 0; i < Players.Length; i++)
            {
                var p = Players[i];
                p.Kick = Mathf.Max(0,p.Kick-dt); p.Dive = Mathf.Max(0,p.Dive-dt);
                if (p.Stretch > 0 && p.Dive == 0) p.Stretch = Mathf.Max(0, p.Stretch - dt * 5);
                p.Throw = Mathf.Max(0,p.Throw-dt);
                p.FirstTouch = Mathf.Max(0, p.FirstTouch - dt);
                p.Decision -= dt; p.Recovery = Mathf.Max(0,p.Recovery-dt);
                bool clearingKeeper = KeeperHolding && TeamOf(i) != TeamOf(Owner);
                if (clearingKeeper) p.Slide = 0;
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
                bool sprinting = manual && sprint;
                bool pursuing = !IsDuel && looseBall && Owner < 0 && _chaser[TeamOf(i)] == i;
                bool receiving = pursuing && i == Receiver;
                bool assist = pursuing && (receiving || !manual || !deliberateMove || ChargingKick);
                Vector2 touchPoint = default;
                bool closeTouch = !receiving && (manual || pursuing || IsDuel) && CanStepToBall(i, out touchPoint) &&
                    (!manual || IsDuel || !deliberateMove ||
                     Vector2.Dot(input, (touchPoint - p.Position).normalized) > .45f);
                bool rushing = i == 0 && KeeperRushing && p.Recovery <= 0;
                bool guarding = IsKeeper(i) && !receiving && i != Owner && (!manual || !deliberateMove || rushing);
                bool quickSave = false;
                Vector2 dir;
                if (clearingKeeper) dir = SteeringTo(p, KeeperClearancePosition(Owner, p.Position, Ball));
                else if (closeTouch) dir = SteeringTo(p, touchPoint);
                else if (receiving) dir = ApproachPass(i, manual ? _touchIntent : Vector2.zero, sprinting);
                else if (assist) dir = SteeringTo(p, _interceptPoint[i]);
                else if (rushing) dir = KeeperRushDirection(p);
                else if (guarding) dir = KeeperDirection(i, out quickSave);
                else if (manual && IsDuel && support && Owner >= 0 && Owner != Active && !sprint)
                {
                    // Hold contain to stay goal-side. Directions bias the approach and can break away.
                    var line = new Vector2(-PitchHalfLength,0) - Ball;
                    var mark = Ball + line.normalized * .65f + Players[Owner].Velocity * .12f;
                    dir = Vector2.ClampMagnitude(SteeringTo(p, mark) + input * .65f,1);
                }
                else if (manual) dir = Vector2.ClampMagnitude(input, 1);
                else dir = AiDirection(i);
                float speed = IsDuel ? (manual ? (sprint ? 7.6f : 5.1f) : (_coach ? 5.35f : 4.95f)) :
                    manual ? (sprinting ? SprintSpeed : RunSpeed) : AiRunSpeed;
                if (assist || callTeammate && i == _chaser[0]) speed = receiving && sprinting ? SprintSpeed : ChaseSpeed;
                if (!manual && i == _runner && !assist) speed = ChaseSpeed;
                if (guarding) speed = rushing ? SprintSpeed : quickSave ? 5.3f : 4.9f;
                if (closeTouch) speed = Mathf.Min(speed, IsDuel ? 4.5f : 5.05f);
                if (i == Owner && sprinting && Vector2.Dot(dir, p.Facing) < .48f) speed = IsDuel ? 4.9f : RunSpeed;
                bool jockey = manual && IsDuel && support && !Attacking && !sprint;
                if (jockey) speed = 5.6f;
                if (!IsDuel)
                {
                    if (!IsKeeper(i))
                    {
                        float effort = dir.sqrMagnitude * (speed > RunSpeed + .4f ? .019f : .010f);
                        p.Freshness = Mathf.Clamp01(p.Freshness + dt * (.008f - effort / AbilityScale(p.Ability.Stamina, .012f)));
                        speed *= RunningScale(p);
                    }
                    else speed *= AbilityScale(p.Ability.Keeping);
                }
                if (p.Recovery > 0) speed *= .28f;
                float acceleration = IsDuel ? (dir.sqrMagnitude > .03f ? 24 : 33)
                    : (Vector2.Dot(dir, p.Velocity) < 0 || dir.sqrMagnitude < .03f ? 23 : sprinting && !assist ? 21 : 16)
                      * AbilityScale(p.Ability.Control);
                if (closeTouch) acceleration = 45;
                else if (quickSave || rushing) acceleration = 30;
                else if (receiving) acceleration = 29;
                else if (manual && !IsDuel)
                {
                    bool braking = Vector2.Dot(dir, p.Velocity) <= 0 || dir.sqrMagnitude < .03f;
                    acceleration = (p.FirstTouch > 0 ? 39 : braking ? 34 : 26)
                        * AbilityScale(p.Ability.Control);
                }
                p.Velocity = Vector2.MoveTowards(p.Velocity, dir * speed, dt * acceleration);
                p.Position = Inside(p.Position + p.Velocity*dt);
                bool faceBall = jockey || IsKeeper(i) && i != Owner || closeTouch ||
                    assist && (Ball - p.Position).sqrMagnitude < 2.4f * 2.4f;
                Vector2 face = faceBall ? (Ball - p.Position).normalized : dir;
                if (guarding && (p.Stretch > 0 || p.Dive > 0)) face = p.Facing;
                if (receiving && manual && (_touchIntent.sqrMagnitude > .01f || ChargingKick || _queuedKick != FootballKick.None)
                    && (Ball - p.Position).sqrMagnitude < 3.2f * 3.2f)
                    face = _touchIntent.sqrMagnitude > .01f ? _touchIntent : _kickAim;
                else if (receiving && _incomingPass == FootballKick.ThroughBall && dir.sqrMagnitude > .1f)
                    face = dir;
                if (face.sqrMagnitude>.015f && p.Kick <= 0)
                {
                    float turn = sprinting ? 410 : IsDuel || quickSave ? 660 : 510;
                    if (manual && !IsDuel) turn = p.FirstTouch > 0 || receiving ? 940 : sprinting ? 600 : 780;
                    p.Facing = TurnTowards(p.Facing, face, dt * turn);
                }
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
                bool sprintTouch = Owner == Active && sprint && p.Velocity.magnitude > (IsDuel ? 5.6f : RunSpeed + .55f);
                // On a sharp cut, take a short touch before pushing the ball ahead again.
                if (sprintTouch && Vector2.Dot(p.Velocity.normalized, input) < .76f) sprintTouch = false;
                Dribble(p, dt, sprintTouch);
                if (IsDuel && Owner >= 0 && support && Owner != Active)
                {
                    // Contain can win a loose touch head on, but never through the dribbler's back.
                    var guard = Players[Active];
                    Vector2 reach = Ball - guard.Position;
                    if (guard.Recovery <= 0 && reach.sqrMagnitude < .83f * .83f
                        && (!sprint || Vector2.Dot(reach.normalized,guard.Facing) > .18f)
                        && Vector2.Dot(Ball - p.Position,reach) < 0)
                        Tackle(Active,false,reach);
                }
                if (!TrySmotherDribble()) Boundaries();
                if (!Stopped) TryQueuedKick();
            }
            else AdvanceBall(dt);
        }

        // Singles has nobody to receive a restart. Both players may roll it into space and follow up.
        private void RollIn(int taker, Vector2 direction)
        {
            var inside = Inside(Ball + direction.normalized * 1.2f);
            Strike(taker,inside-Ball,3.1f,0);
            _restartLastTouch = -1;
        }

        private void ExecuteAiRestart()
        {
            int taker = _restartTaker;
            int side = AttackSign(taker);
            if (IsDuel)
            {
                float lane = Mathf.Abs(Ball.y) > 1 ? -Mathf.Sign(Ball.y) : (RestartCount % 2 == 0 ? 1 : -1);
                float angle = (RestartCount % 3) switch { 1 => .42f, 2 => 1.32f, _ => .91f };
                RollIn(taker, new Vector2(side, lane * angle));
            }
            else if (RestartKind == FootballRestart.FreeKick && (PitchHalfLength - Ball.x * side) < 13)
                Shoot(taker, Players[taker].Facing, .57f);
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
            float releaseAt = TeamOf(keeper) == 0 ? 0 : 2.8f;
            if (remaining <= releaseAt)
                Pass(keeper, Vector2.right * AttackSign(keeper), FootballKick.ShortPass, .38f);
            else _keeperHold = remaining;
        }

        private void Dribble(Player player, float dt, bool sprinting)
        {
            Height = 0;
            float pace = player.Velocity.magnitude;
            bool trapping = player.FirstTouch > 0;
            Vector2 forward = pace > .6f ? player.Velocity / pace : player.Facing;
            Vector2 side = new(-forward.y, forward.x);
            // Steer the offset and the ball separately so a pivot rolls the ball around the feet.
            float preferredSide = Vector2.Dot(_dribbleSide, side) < 0 ? -.21f : .21f;
            Vector2 preferred = forward * (sprinting && !trapping ? .96f : .47f) + side * preferredSide;
            _dribbleSide = Vector2.MoveTowards(_dribbleSide, preferred, dt * (trapping ? 12 : sprinting ? 3.8f : 6.6f));
            Vector2 offset = Ball - player.Position;
            Vector2 wanted = player.Velocity + (_dribbleSide - offset) * (trapping ? 26 : sprinting ? 12 : 16);
            BallVelocity = Vector2.MoveTowards(BallVelocity, Vector2.ClampMagnitude(wanted, trapping ? 13 : sprinting ? 10.6f : 8.8f),
                dt * (trapping ? 108 : sprinting ? 42 : 72) * (IsDuel ? 1 : AbilityScale(player.Ability.Control, .009f)));
            Ball += BallVelocity * dt;
            if ((Ball - player.Position).sqrMagnitude > 1.82f * 1.82f)
            {
                Owner = -1;
                _releaseLock = .12f;
                _ballReleasedAt = Elapsed;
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

        private static Vector2 SteeringTo(Player player, Vector2 at) =>
            Vector2.ClampMagnitude((at - player.Position) * 2.4f, 1);

        private bool CanStepToBall(int player, out Vector2 at)
        {
            at = Ball;
            if (Owner >= 0 || IsKeeper(player) || CannotCollect(player) || Height > .55f) return false;
            var p = Players[player];
            float reach = IsDuel ? 1.25f : 1.35f * AbilityScale(p.Ability.Control);
            if ((Ball - p.Position).sqrMagnitude > reach * reach) return false;
            Vector2 incoming = Inside(PredictBall(.12f));
            // A touch on a playable loose ball takes priority over the next walking step.
            if ((incoming - p.Position).sqrMagnitude > 1.65f * 1.65f) return false;
            at = incoming;
            return true;
        }

        private Vector2 PredictBall(float seconds)
        {
            float speed = BallVelocity.magnitude;
            if (speed < .01f) return Ball;
            float airTime = Mathf.Min(seconds,
                (_verticalSpeed + Mathf.Sqrt(_verticalSpeed * _verticalSpeed + 2 * BallGravity * Height)) / BallGravity);
            float airDistance = Mathf.Max(0, speed * airTime - .5f * AirDrag * airTime * airTime);
            float groundSpeed = Mathf.Max(0, speed - AirDrag * airTime);
            float rollingTime = Mathf.Min(seconds - airTime, groundSpeed / GroundDrag);
            float groundDistance = groundSpeed * rollingTime - .5f * GroundDrag * rollingTime * rollingTime;
            return Ball + BallVelocity / speed * (airDistance + groundDistance);
        }

        private void PlanLooseBall(Vector2 manualInput, bool callTeammate)
        {
            int count = 0;
            for (int sample = 0; sample < InterceptSamples; sample++)
            {
                float time = sample * InterceptStep;
                Vector2 spot = PredictBall(time);
                if (Mathf.Abs(spot.x) >= PitchHalfLength || Mathf.Abs(spot.y) >= PitchHalfWidth) break;
                _ballPath[count++] = (spot, Height + _verticalSpeed * time - .5f * BallGravity * time * time);
            }
            for (int team = 0; team < 2; team++)
            {
                int previous = _chaser[team], best = -1;
                float bestTime = float.PositiveInfinity;
                int first = team * TeamSize;
                for (int i = first; i < first + TeamSize; i++)
                {
                    _interceptTime[i] = float.PositiveInfinity;
                    if (i == _restartLastTouch || Players[i].Slide > 0 || IsKeeper(i) && i != Receiver) continue;
                    _interceptTime[i] = EstimateIntercept(i, count, out _interceptPoint[i]);
                    if (i == Active && (callTeammate || manualInput.sqrMagnitude > .01f &&
                        Vector2.Dot(manualInput, (_interceptPoint[i] - Players[i].Position).normalized) < .45f))
                        continue;
                    // Keep a runner assigned when two players have nearly the same arrival time.
                    float time = _interceptTime[i] - (i == previous ? .11f : 0);
                    if (time >= bestTime) continue;
                    bestTime = time;
                    best = i;
                }
                bool receiving = Receiver >= 0 && TeamOf(Receiver) == team;
                _chaser[team] = receiving ? Receiver : best;
            }
        }

        // Aim the body through a playable point, not at the current ball. The last steps open
        // towards the requested exit; the actual ball still has to reach a foot to be controlled.
        private Vector2 ApproachPass(int i, Vector2 exit, bool sprint)
        {
            var p = Players[i];
            float speed = BallVelocity.magnitude;
            Vector2 line = BallVelocity.normalized;
            float remaining = Vector2.Dot(_receivePoint - Ball, line);
            if (remaining < -.25f) return SteeringTo(p, _interceptPoint[i]);
            float drag = _incomingPass == FootballKick.LongPass ? AirDrag : GroundDrag;
            float arrivalSpeed = Mathf.Sqrt(Mathf.Max(0, speed * speed - 2 * drag * remaining));
            float eta = 2 * remaining / Mathf.Max(.1f, speed + arrivalSpeed);
            Vector2 delta = _receivePoint - p.Position;
            // Slow enough to meet the pass on the move, even when the target is only a few metres away.
            float pace = (sprint ? SprintSpeed : ChaseSpeed) * RunningScale(p);
            float approach = Mathf.Max(.12f, eta - .06f);
            float along = Vector2.Dot(exit, line);
            // Pushing into a grounded pass checks to it early. Sideways input opens the body
            // within a step of the line instead of letting the runner leave the passing lane.
            if (_incomingPass != FootballKick.LongPass && along < 0)
                delta += line * (along * Mathf.Min(2.4f, Mathf.Max(0, remaining) * .45f));
            Vector2 across = exit - line * along;
            Vector2 stride = (delta + across * .13f) / approach;
            float open = 1 - Mathf.InverseLerp(.07f, .28f, eta);
            return Vector2.ClampMagnitude((stride + exit * (open * (sprint ? 3.5f : 2.6f))) / pace, 1);
        }

        private float EstimateIntercept(int player, int count, out Vector2 target)
        {
            var p = Players[player];
            float speed = ChaseSpeed * RunningScale(p);
            float ready = Mathf.Max(p.Recovery, player == LastTouch ? _releaseLock : 0);
            target = Inside(Ball);
            if (count == 0) return ready + .1f + Vector2.Distance(target, p.Position) / speed;
            float bestError = float.PositiveInfinity, earliest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var sample = _ballPath[i];
                float time = i * InterceptStep;
                float distance = Vector2.Distance(p.Position + p.Velocity * Mathf.Min(time, .12f), sample.Point);
                float arrival = ready + .06f + Mathf.Max(0, distance - .61f) / speed;
                if (sample.Height <= .48f && time >= arrival)
                {
                    target = sample.Point;
                    return time;
                }
                float error = Mathf.Max(0, arrival - time) + Mathf.Max(0, sample.Height - .48f) * .65f;
                if (error >= bestError) continue;
                bestError = error;
                earliest = Mathf.Max(time, arrival);
                target = Inside(sample.Point);
            }
            return earliest;
        }

        private FootballFormation FormationOf(int i) => TeamOf(i) == 0 ? _homeFormation : FootballFormation.Diamond;

        private bool HoldsDefensiveLine(int i) =>
            i % TeamSize == 1 || i % TeamSize == 3 && FormationOf(i) != FootballFormation.Diamond;

        private void StartSupportRun(int passer, int receiver)
        {
            int side = AttackSign(passer);
            Vector2 from = Players[passer].Position;
            float lane = from.y - _receivePoint.y;
            if (Mathf.Abs(lane) < 1) lane = Mathf.Abs(from.y) > 3 ? -from.y : Shape(passer).Y * side + .1f;
            // Keep a return lane beside the receiver, including after a backwards wall pass.
            float depth = Mathf.Min(PitchHalfLength - 2.5f,
                Mathf.Clamp(Players[receiver].Position.x * side + 2, from.x * side + 6, from.x * side + 9));
            _runTarget = new Vector2(depth * side,
                Mathf.Clamp(from.y + Mathf.Sign(lane) * (Mathf.Abs(lane) < 4 ? 4 : 1.2f),
                    -PitchHalfWidth + 2, PitchHalfWidth - 2));
            _runner = passer;
            _runTime = 2.05f;
        }

        private Vector2 SupportPosition(int i)
        {
            if (_runner == i) return _runTarget;
            int side = AttackSign(i), role = i % TeamSize;
            var shape = Shape(i);
            Vector2 pivot = Receiver >= 0 ? _receivePoint : Ball;
            bool anchor = HoldsDefensiveLine(i);
            bool striker = role == 2 || role == 4 && FormationOf(i) == FootballFormation.Box;
            // Keep at least one outlet behind the ball. The far winger narrows as play moves upfield.
            float x = pivot.x * side;
            float depth = anchor ? x * .82f - 8 : striker ? x + 8 : x + 3.4f;
            float width = anchor ? .78f : Mathf.Lerp(.85f, .50f, Mathf.InverseLerp(9, 25, x));
            float lane = shape.Y * side * width + pivot.y * .18f;
            if (!anchor)
            {
                float space = Mathf.Max(0, 4.5f - Mathf.Abs(lane - pivot.y));
                // A central forward keeps their side of the ball when it rolls across the centre.
                float sideLane = Mathf.Abs(shape.Y) > 1 ? Mathf.Sign(shape.Y) * side :
                    Mathf.Sign(Players[i].Position.y - pivot.y);
                lane += sideLane * space;
            }
            Vector2 preferred = new Vector2(side * Mathf.Clamp(depth, -PitchHalfLength + 5, PitchHalfLength - 3),
                Mathf.Clamp(lane, -PitchHalfWidth + 2, PitchHalfWidth - 2));
            // Shift out of a marker's shadow without abandoning the formation.
            Vector2 shift = Vector2.zero;
            Vector2 route = preferred - pivot;
            int first = (1 - TeamOf(i)) * TeamSize;
            for (int j = first; j < first + TeamSize; j++)
            {
                Vector2 rival = Players[j].Position - pivot;
                float t = Vector2.Dot(rival, route) / Mathf.Max(.1f, route.sqrMagnitude);
                if (t < .15f || t > 1.15f) continue;
                Vector2 clearance = route * Mathf.Min(t, 1) - rival;
                if (clearance.sqrMagnitude > 2.5f * 2.5f) continue;
                Vector2 normal = new Vector2(-route.y, route.x).normalized;
                float offset = Vector2.Dot(clearance, normal);
                if (Mathf.Abs(offset) < .25f) offset = Vector2.Dot(Players[i].Position - preferred, normal);
                shift += normal * (Mathf.Sign(offset) * (2.5f - clearance.magnitude));
            }
            return Inside(preferred + Vector2.ClampMagnitude(shift, 2.8f));
        }

        private Vector2 AiDirection(int i)
        {
            var p = Players[i]; int side = AttackSign(i), team = TeamOf(i), role = i % TeamSize;
            if (KeeperHolding && TeamOf(Owner) == team && i != Owner)
                return SteeringTo(p, KeeperOutlet(i, Owner, Ball));
            Vector2 goal = new(side * PitchHalfLength, 0);
            if (Owner == i)
            {
                bool inReach = (Ball - p.Position).sqrMagnitude <= .98f * .98f;
                if (IsDuel)
                {
                    var defender = Players[Active];
                    float lane = Mathf.Abs(p.Position.y) > 3.8f ? -Mathf.Sign(p.Position.y)
                        : -Mathf.Sign(defender.Position.y - p.Position.y + .01f);
                    var farPost = goal + Vector2.up * lane * 1.06f;
                    if (inReach && p.Decision <= 0 && _carryTime > .4f && Vector2.Distance(goal, p.Position) < (_coach ? 6.7f : 5.7f) && LaneSpace(i, farPost) > .8f)
                    {
                        p.Decision = .6f;
                        Shoot(i, new Vector2(side, lane * 1.25f), .57f);
                    }
                    bool underPressure = Vector2.Distance(defender.Position, p.Position) < 3.2f &&
                        (defender.Position.x - p.Position.x) * side > -.35f;
                    float cut = (RestartCount % 3) switch { 1 => .72f, 2 => 1.42f, _ => 1f };
                    return underPressure ? new Vector2(side, lane * (_coach ? cut : .85f)).normalized : (goal - p.Position).normalized;
                }
                int marker = _chaser[1 - team];
                bool pressed = marker >= 0 && (p.Position - Players[marker].Position).sqrMagnitude < 3.2f * 3.2f;
                bool shootingRange = role != 0 && (goal - p.Position).sqrMagnitude < 12 * 12;
                float settle = shootingRange ? .33f : pressed ? .40f : .85f;
                if (inReach && p.Decision <= 0 && _carryTime > settle)
                {
                    if (shootingRange)
                        Shoot(i, new Vector2(side, -Mathf.Sign(Players[(1-team)*5].Position.y+.01f)*.7f), .55f);
                    else if (role == 0 || pressed || _carryTime > 3.25f)
                        Pass(i, new Vector2(side, 0), role != 0 && _carryTime > 1 ? FootballKick.ThroughBall : FootballKick.ShortPass);
                    if (Owner != i) p.Decision = .50f;
                }
                return role == 0 ? Vector2.zero : (goal-p.Position).normalized;
            }
            Vector2 target;
            if ((Owner < 0 || TeamOf(Owner) != team) && _chaser[team] == i)
            {
                target = Ball + (Owner<0 ? BallVelocity*.12f : Vector2.zero);
                if (IsDuel && Owner >= 0)
                {
                    // Cut the angle first. Commit only once the dribble enters tackling range.
                    var post = new Vector2(-side * PitchHalfLength,0);
                    var step = Players[Owner].Velocity * (_coach ? .16f : .08f);
                    float gap = Vector2.Distance(p.Position,Ball);
                    float buffer = Mathf.Clamp((gap - 1.25f) * .62f,0,1.8f);
                    target = Ball + step + (post - Ball).normalized * buffer;
                    // A coach remembers the last wide run and shades that wing on the next build-up.
                    // A switch or a cut back into the middle therefore opens space.
                    if (_coach && gap > 1.45f && Mathf.Abs(Ball.x) < 3.5f)
                        target.y += _lastRunSide * Mathf.Clamp01((gap - 1.45f) * .8f);
                }
                else if (IsDuel && _shotFlying && BallVelocity.x * side < -1)
                {
                    float interceptTime = Vector2.Dot(p.Position - Ball,BallVelocity) / BallVelocity.sqrMagnitude;
                    if (interceptTime > 0) target = PredictBall(Mathf.Min(.42f,interceptTime));
                }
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
                var position = Shape(i);
                target = attack && (Owner >= 0 || Receiver >= 0) ? SupportPosition(i) :
                    Inside(new Vector2(Ball.x * .5f + side * (position.X + 4), position.Y * side * .78f + Ball.y * .24f));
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
                if (KeeperHolding && i == Owner) b.Position = Inside(b.Position + push * 2);
                else if (KeeperHolding && j == Owner) a.Position = Inside(a.Position - push * 2);
                else { a.Position = Inside(a.Position - push); b.Position = Inside(b.Position + push); }
            }
        }

        private bool CannotCollect(int i) =>
            Players[i].Recovery > 0 || i == _restartLastTouch || i == LastTouch && _releaseLock > 0;

        // Check the line of sight at the strike. A screened keeper reads the ball later
        // even when the shot takes a clear path around the player in front.
        private float KeeperScreenDelay(int shooter)
        {
            Vector2 sight = Players[(1 - TeamOf(shooter)) * TeamSize].Position - Ball;
            float lengthSq = Mathf.Max(.01f, sight.sqrMagnitude);
            float clearance = .65f;
            for (int j = 0; j < Players.Length; j++)
            {
                if (j == shooter || IsKeeper(j) || Players[j].Slide > 0) continue;
                Vector2 offset = Players[j].Position - Ball;
                float t = Vector2.Dot(offset, sight) / lengthSq;
                if (t <= 0 || t >= 1) continue;
                clearance = Mathf.Min(clearance, (offset - sight * t).magnitude);
            }
            return .10f * (1 - Mathf.InverseLerp(.22f, .65f, clearance));
        }

        private Vector2 KeeperRushDirection(Player keeper)
        {
            // Close the angle against a dribbler or meet a pass in flight. Leave braking
            // room at the edge of the box, where the normal handling rules still apply.
            float distance = Vector2.Distance(keeper.Position, Ball);
            float closingSpeed = SprintSpeed + (Owner < 0 ? BallVelocity.magnitude : Players[Owner].Velocity.magnitude);
            float lead = Mathf.Max(0, distance - .65f) / closingSpeed;
            Vector2 target = Owner < 0 ? PredictBall(Mathf.Min(.4f, lead))
                : Ball + Players[Owner].Velocity * Mathf.Min(.18f, lead);
            Vector2 goal = Vector2.left * (AttackSign(0) * PitchHalfLength);
            float range = PitchHalfLength * .25f - .75f;
            return SteeringTo(keeper, Inside(goal + Vector2.ClampMagnitude(target - goal, range)));
        }

        private Vector2 KeeperDirection(int keeper, out bool quickSave)
        {
            var p = Players[keeper];
            int side = AttackSign(keeper);
            float depth = PitchHalfLength + Ball.x * side;
            quickSave = false;
            if (p.Recovery > 0) return Vector2.zero;

            // Freeze the keeper's depth at the strike. Reading the flight and extending an arm
            // both take time; the ball can still hit the body before the keeper reacts.
            if (Owner < 0 && TeamOf(LastTouch) != TeamOf(keeper) &&
                BallVelocity.x * side < -1 && depth < 22)
            {
                float arrival = (p.Position.x - Ball.x) / BallVelocity.x;
                float goalY = Ball.y - side * depth * BallVelocity.y / BallVelocity.x;
                if (arrival >= -.04f && arrival < .95f && Mathf.Abs(goalY) < PitchGoalHalfWidth + .45f)
                {
                    float reaction = Mathf.Clamp(.165f - (p.Ability.Keeping - 60) * .0013f, .12f, .22f);
                    float ready = Elapsed - _ballReleasedAt - reaction - (_shotFlying ? _screenDelay : 0);
                    if (ready <= 0)
                    {
                        p.Stretch = 0;
                        return Vector2.zero;
                    }
                    quickSave = true;
                    float time = Mathf.Max(0, arrival);
                    float cross = Ball.y + BallVelocity.y * time;
                    float height = Mathf.Max(0, Height + _verticalSpeed * time - .5f * BallGravity * time * time);
                    if (time < .24f && height < 2.05f)
                    {
                        p.Stretch = Mathf.Clamp01(Mathf.Min(ready, .24f - time) / .14f);
                        float reachY = Mathf.Clamp(cross - p.Position.y, -1.20f, 1.20f);
                        p.SavePoint = p.Position + new Vector2(side * .35f, reachY);
                        p.SaveHeight = height;
                    }
                    // Move laterally, keeping the feet set for a drive down the middle.
                    float lateral = cross - p.Position.y;
                    return Vector2.up * Mathf.Clamp(lateral / Mathf.Max(.30f, time * 3.6f), -1, 1);
                }
            }
            if (Owner < 0 && Height < .75f && BallVelocity.sqrMagnitude < 25 && InPenaltyArea(keeper, Ball))
            {
                Vector2 target = Inside(PredictBall(.27f));
                float distance = Vector2.Distance(p.Position, target);
                var rival = Players[Nearest(1 - TeamOf(keeper), target)];
                if (InPenaltyArea(keeper, target) && distance < 4.2f &&
                    distance + .65f < Vector2.Distance(rival.Position, target))
                    return SteeringTo(p, target);
            }

            // Cover the near post without following a winger outside the goal. Step out for a
            // central one-on-one, but stay closer to the line when the attack reaches the byline.
            float stepOut = Mathf.Lerp(2.55f, .78f, Mathf.InverseLerp(2, 18, depth));
            stepOut *= Mathf.Lerp(1, .37f, Mathf.InverseLerp(.45f, 1.5f, Mathf.Abs(Ball.y) / Mathf.Max(1, depth)));
            stepOut = Mathf.Clamp(stepOut, .42f, Mathf.Max(.42f, depth * .62f));
            float y = Ball.y * Mathf.Clamp01((stepOut + .85f) / Mathf.Max(1, depth));
            float post = PitchGoalHalfWidth - .24f + Mathf.Min(.40f, .22f * Mathf.Max(0, Mathf.Abs(Ball.y) - depth * .6f));
            var position = new Vector2(-side * (PitchHalfLength - stepOut), Mathf.Clamp(y, -post, post));
            return SteeringTo(p, position);
        }

        private bool TrySmotherDribble()
        {
            if (IsDuel || Owner < 0 || IsKeeper(Owner)) return false;
            int keeper = (1 - TeamOf(Owner)) * TeamSize;
            var p = Players[keeper];
            if (p.Recovery > 0 || p.Slide > 0 || !InPenaltyArea(keeper, p.Position) || !InPenaltyArea(keeper, Ball))
                return false;
            Vector2 toBall = Ball - p.Position;
            Vector2 toCarrier = Players[Owner].Position - p.Position;
            if (toBall.x * AttackSign(keeper) < 0 || Vector2.Dot(toBall, toCarrier) <= toBall.sqrMagnitude)
                return false;
            bool heavyTouch = (Players[Owner].Position - Ball).sqrMagnitude > .75f * .75f;
            float reach = (heavyTouch ? .80f : .41f) * AbilityScale(p.Ability.Keeping);
            if (toBall.sqrMagnitude > reach * reach) return false;
            TakeWithHands(keeper);
            return true;
        }

        private bool TryKeeperContact(int keeper, Vector2 from, float previousHeight, out Vector2 at, out float height)
        {
            var p = Players[keeper];
            at = Ball;
            height = Height;
            if (TeamOf(keeper) == TeamOf(LastTouch) || !InPenaltyArea(keeper, p.Position)) return false;
            Vector2 path = Ball - from;
            // Look for contact along this physics step so a fast shot cannot cross the gloves between frames.
            float fraction = path.sqrMagnitude > .0001f
                ? Mathf.Clamp01(Vector2.Dot(p.Position - from, path) / path.sqrMagnitude) : 1;
            if (Mathf.Abs(Ball.x) > PitchHalfLength)
                fraction = Mathf.Min(fraction, Mathf.InverseLerp(from.x, Ball.x, Mathf.Sign(Ball.x) * PitchHalfLength));
            at = Vector2.Lerp(from, Ball, fraction);
            height = Mathf.Lerp(previousHeight, Height, fraction);
            if (!InPenaltyArea(keeper, at)) return false;
            Vector2 offset = at - p.Position;
            float front = offset.x * AttackSign(keeper);
            if (front < -.12f) return false;
            // On a rebound the keeper cannot dive twice, but the ball cannot go through their torso.
            if (p.Recovery > 0) return offset.sqrMagnitude <= .33f * .33f && height <= 1.10f;
            // Only a deliberate reach on the correct side expands the body block.
            bool rolling = BallVelocity.sqrMagnitude < 36 && height < .55f;
            float extension = (p.SavePoint.y - p.Position.y) * offset.y >= 0 ? p.Stretch : 0;
            float scale = AbilityScale(p.Ability.Keeping, .003f);
            float reach = rolling ? .82f : .47f + .19f * extension;
            float width = rolling ? .67f : .51f + .62f * extension * scale;
            float top = 1.34f + .39f * extension * scale;
            if (height > top) return false;
            width *= 1 - .27f * Mathf.InverseLerp(1.1f, top, height);
            return front * front / (reach * reach) + offset.y * offset.y / (width * width) <= 1;
        }

        private void TakeWithHands(int keeper)
        {
            var p = Players[keeper];
            p.Dive = SaveAnimationTime;
            p.Stretch = 0;
            p.SavePoint = Ball;
            p.SaveHeight = Height;
            p.Velocity = Vector2.zero;
            float lateral = Mathf.Abs(Ball.y - p.Position.y);
            float catchSpeed = 18.5f + (p.Ability.Keeping - 60) * .06f;
            bool stretching = lateral > .57f || Height > 1.18f;
            if (p.Recovery > 0 || BallVelocity.magnitude > (stretching ? catchSpeed * .61f : catchSpeed))
            {
                Parry(keeper);
                return;
            }
            Notice("门将用手接球");
            Receive(keeper, true);
            TryQueuedKick();
        }

        private void Parry(int keeper)
        {
            int side = AttackSign(keeper);
            var p = Players[keeper];
            float across = Ball.y - p.Position.y;
            if (Mathf.Abs(across) < .35f)
            {
                // With both hands behind a central shot, steer away from a waiting attacker.
                float upper = LandingSpace(keeper, Ball + new Vector2(1.5f * side, 3));
                float lower = LandingSpace(keeper, Ball + new Vector2(1.5f * side, -3));
                if (Mathf.Abs(upper - lower) > .8f) across = upper - lower;
                else if (Mathf.Abs(across) < .1f) across = BallVelocity.y;
            }
            Vector2 direction = new(.43f * side, Mathf.Sign(across + side * .001f));
            BallVelocity = direction.normalized * Mathf.Clamp(BallVelocity.magnitude * .46f, 4.5f, 11);
            _verticalSpeed = Mathf.Max(.7f, _verticalSpeed * .48f + 1);
            _shotFlying = false;
            _ballReleasedAt = Elapsed;
            LastTouch = keeper;
            Receiver = _restartLastTouch = -1;
            _runner = -1;
            CancelKick();
            _releaseLock = .32f;
            p.Recovery = SaveAnimationTime;
            Contacts++;
            Notice("门将挡出");
        }

        private void AdvanceBall(float dt)
        {
            Vector2 from = Ball;
            float previousHeight = Height;
            Ball += BallVelocity*dt;
            BallVelocity = Vector2.MoveTowards(BallVelocity, Vector2.zero, (Height > .02f ? AirDrag : GroundDrag) * dt);
            Height += _verticalSpeed*dt;
            _verticalSpeed -= BallGravity * dt;
            if (Height<=0) { Height=0; _verticalSpeed = _verticalSpeed < -.95f ? -_verticalSpeed*.31f : 0; }
            bool outside = Mathf.Abs(Ball.x) > PitchHalfLength || Mathf.Abs(Ball.y) > PitchHalfWidth;

            int best = -1;
            bool keeperContact = false;
            Vector2 savePoint = Ball;
            float saveHeight = Height;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < Players.Length; i++)
            {
                var p = Players[i];
                bool bodyBlock = IsKeeper(i) && p.Dive > 0 && TeamOf(i) != TeamOf(LastTouch);
                if (CannotCollect(i) && !bodyBlock) continue;
                Vector2 contact = Ball;
                float contactHeight = Height;
                bool canUseHands = IsKeeper(i) && TryKeeperContact(i, from, previousHeight, out contact, out contactHeight);
                // No second chance to trap a missed shot with the outfield foot-control radius.
                if (!canUseHands && IsKeeper(i) && TeamOf(i) != TeamOf(LastTouch) && (bodyBlock || InPenaltyArea(i, p.Position)))
                    continue;
                float reach = i == Receiver ? .92f : i == Active ? .67f : .59f;
                if (IsDuel && _shotFlying && i != LastTouch) reach = .73f;
                float distance = Vector2.Distance(canUseHands ? contact : Ball, p.Position);
                if (!canUseHands && (outside || Height > .48f || distance > reach)) continue;
                float rank = distance - (i == Receiver ? .13f : 0);
                if (rank >= nearest) continue;
                nearest = rank;
                best = i;
                keeperContact = canUseHands;
                savePoint = contact;
                saveHeight = contactHeight;
            }
            if (best < 0)
            {
                if (outside) Boundaries();
                return;
            }
            if (keeperContact)
            {
                Ball = savePoint;
                Height = saveHeight;
                if (_shotFlying && BallVelocity.x * AttackSign(best) < -.01f)
                {
                    float time = (-AttackSign(best) * PitchHalfLength - Ball.x) / BallVelocity.x;
                    float goalY = Ball.y + BallVelocity.y * time;
                    float goalHeight = Height + _verticalSpeed * time - .5f * BallGravity * time * time;
                    if (Mathf.Abs(goalY) < PitchGoalHalfWidth && goalHeight + .16f < 1.95f) Saves[TeamOf(best)]++;
                }
                TakeWithHands(best);
                return;
            }
            Receive(best);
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
                    _ballReleasedAt = Elapsed;
                    _screenDelay = 0;
                    _runner = -1;
                    CancelKick();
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
