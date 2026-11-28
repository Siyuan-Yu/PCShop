using System;
using System.Collections.Generic;
using PCShopSell.Core.World;
using System.Linq;

namespace PCShopSell.Core.Session
{
    /// <summary>Fixed-step arcade driving, independent of Unity and city simulation speed.</summary>
    public sealed class RaceSimulation
    {
        public readonly RaceTrack Track; public readonly MotorModel Model; public readonly bool Practice;
        public readonly RaceMeeting Meeting;
        public const int RivalCount=10;
        private const double FixedStepSeconds = 1d / 60;
        public const double PlayerGridDistance = -7;
        public static double RivalGridDistance(int index) => PlayerGridDistance - 5 * (1 + index / 2);
        public static double RivalLaneOffset(int index, double halfRoad) => (index % 2 == 0 ? -1 : 1) * Math.Min(2.4, halfRoad * .42);
        public double X,Y,Heading,Speed,Elapsed,Penalty,Damage,Countdown=3,BestLap=double.MaxValue;
        public int Lap,Collisions,Recoveries; public bool Finished,Abandoned,Paused;
        public double EventBatteryFailureAt = -1;
        public bool EventBatteryFailed, SponsorSticker, ProtectiveHelmet, ProtectiveSuit;
        public bool WetSurface;
        public readonly double[] RivalProgress;
        public readonly double[] RivalFinishTime;
        public IReadOnlyList<RaceOpponent> Opponents { get; }
        public int CompetitorCount=>RivalProgress.Length+1;
        public int Laps { get; }
        public bool PaidPractice { get; }
        public double Length {get;} public double Progress {get;private set;}
        public int Position
        {
            get
            {
                int position=1;
                for(int i=0;i<RivalProgress.Length;i++)
                    if(Finished&&!Abandoned?RivalFinishTime[i]<Elapsed+Penalty-1e-7:RivalProgress[i]>Progress)position++;
                return position;
            }
        }
        private double _accumulator,_collisionCooldown,_lapStart,_lapStartPenalty;
        private double _driftAngle;
        private readonly (MapPoint Point, double X, double Y)[] _timingGates = new (MapPoint, double, double)[4];
        private int _nextTimingGate;
        private (double X, double Y, double Heading) _previousPose;
        private readonly double[] _previousRivalProgress, _rivalCornerHeadings;
        private readonly double[] _cumulative, _rivalSpeeds;
        private readonly RivalPace[] _rivalPaces;
        private double RenderFraction => Math.Min(1, _accumulator / FixedStepSeconds);
        public (double X, double Y, double Heading) RenderPose
        {
            get
            {
                double fraction = RenderFraction;
                return (_previousPose.X + (X - _previousPose.X) * fraction,
                    _previousPose.Y + (Y - _previousPose.Y) * fraction,
                    _previousPose.Heading + (Heading - _previousPose.Heading) * fraction);
            }
        }

        public double DisplayKph=>Math.Abs(Speed)*7.2;
        public int StartLights => Countdown > 0 ? Math.Max(1, (int)Math.Ceiling(Countdown - 1e-8)) : 0;
        public bool ShowGo => StartLights == 0 && Elapsed < .8 && !Finished;
        public double ThrottleInput { get; private set; }
        public double BrakeInput { get; private set; }
        public bool Reversing => Speed < 0;
        public bool HandbrakeHeld { get; private set; }
        public bool Drifting => Math.Abs(_driftAngle) > .10 && Speed > 1.5;
        public RaceSimulation(RaceTrack track,MotorModel model,bool practice,RaceMeeting meeting=RaceMeeting.Small,
            IReadOnlyList<RaceOpponent> opponents = null, bool paidPractice = false)
        {
            Track=track;Model=model;Practice=practice;Meeting=practice?RaceMeeting.None:meeting;_cumulative=new double[track.Points.Length+1];
            Laps = track.Laps;
            PaidPractice = practice && paidPractice;
            Opponents = practice || opponents == null ? Array.Empty<RaceOpponent>() : opponents.ToArray();
            RivalProgress=new double[practice ? 0 : opponents?.Count ?? RivalCount];
            _previousRivalProgress = new double[RivalProgress.Length];
            _rivalCornerHeadings = new double[track.Points.Length];
            RivalFinishTime=Enumerable.Repeat(double.PositiveInfinity,RivalProgress.Length).ToArray();
            _rivalSpeeds = new double[RivalProgress.Length];
            _rivalPaces = new RivalPace[RivalProgress.Length];
            int pointCount = track.Points.Length;
            for (int i = 0; i < pointCount; i++)
            {
                var previous = track.Points[(i + pointCount - 1) % pointCount];
                var next = track.Points[(i + 1) % pointCount];
                _cumulative[i + 1] = _cumulative[i] + Distance(track.Points[i], next);
                _rivalCornerHeadings[i] = Math.Atan2(next.X - previous.X, next.Y - previous.Y);
            }
            Length = _cumulative[pointCount];
            for (int i = 0; i < RivalProgress.Length; i++)
            {
                RivalProgress[i] = RivalGridDistance(i);
                double pace = i < Opponents.Count ? Opponents[i].Pace : .89 + i * .01;
                _rivalPaces[i] = BuildRivalPace(RivalMotor(i), RivalProgress[i], pace);
            }
            for (int i = 0; i < _timingGates.Length; i++)
            {
                // Three sectors followed by the same position and direction as the painted finish line.
                bool finish = i == _timingGates.Length - 1;
                var point = PointAtDistance(GateDistance(i), out double heading, smoothCorner: !finish);
                _timingGates[i] = (point, Math.Sin(heading), Math.Cos(heading));
            }
            var start = AtDistance(PlayerGridDistance, out Heading);
            X = start.X;
            Y = start.Y;
            Progress = PlayerGridDistance;
            SaveRenderPose();
        }
        public static double Distance(MapPoint a,MapPoint b)=>Math.Sqrt((a.X-b.X)*(a.X-b.X)+(a.Y-b.Y)*(a.Y-b.Y));
        public void Step(double seconds,double throttle,double steer,bool handbrake=false)
        {
            if(Finished||Paused||double.IsNaN(seconds)||seconds<=0)return;
            throttle = Math.Max(-1, Math.Min(1, throttle));
            steer = Math.Max(-1, Math.Min(1, steer));
            ThrottleInput = Math.Max(0, throttle);
            BrakeInput = Math.Max(0, -throttle);
            HandbrakeHeld = handbrake;
            _accumulator += Math.Min(.2, seconds);
            while (_accumulator >= FixedStepSeconds && !Finished)
            {
                _accumulator -= FixedStepSeconds;
                SaveRenderPose();
                Tick(FixedStepSeconds, throttle, steer, handbrake);
            }
        }

        private void SaveRenderPose()
        {
            _previousPose = (X, Y, Heading);
            Array.Copy(RivalProgress, _previousRivalProgress, RivalProgress.Length);
        }

        private void Tick(double dt,double throttle,double steer,bool handbrake)
        {
            if (Countdown > 0)
            {
                Countdown = Countdown > dt + 1e-8 ? Countdown - dt : 0;
                return;
            }
            Elapsed+=dt;_collisionCooldown=Math.Max(0,_collisionCooldown-dt);
            if (EventBatteryFailureAt >= 0 && Elapsed >= EventBatteryFailureAt)
            { EventBatteryFailed = true; Abandoned = true; Finished = true; Speed = 0; return; }
            var beforeDrive = new MapPoint(X, Y);
            Drive(dt, throttle, steer, handbrake);
            var driven = new MapPoint(X, Y);
            double courseDistance = ProjectToTrack(X, Y, out double nx, out double ny, out double distance);
            if(distance>Track.HalfRoad)Speed*=Math.Max(.8,1-.9*dt);
            if(distance>Track.HalfRoad+3)
            {
                double before=Math.Abs(Speed);double scale=(Track.HalfRoad+2.8)/Math.Max(.001,distance);X=nx+(X-nx)*scale;Y=ny+(Y-ny)*scale;
                if(_collisionCooldown<=0&&before>2){Collisions++;Damage+=Math.Max(0,before-3)*.75;_collisionCooldown=1.2;}
                Speed*=.45;
                _driftAngle*=.4;
            }
            double tickStart = Elapsed - dt;
            UpdateLap(beforeDrive, driven, courseDistance, tickStart, dt);
            if(!Practice)UpdateRivals();
            if(!Practice&&!Finished&&Elapsed>1&&_collisionCooldown<=0)
            {
                for(int i=0;i<RivalProgress.Length;i++)
                {
                    if (!double.IsPositiveInfinity(RivalFinishTime[i])) continue;
                    double h;var p=RivalPosition(i,out h);
                    double closing=Math.Abs(Speed-RivalSpeed(i));
                    if(Distance(new MapPoint(X,Y),p)<(MotorCatalog.ClassOf(Model.Kind)==2?1.65:1.1)&&closing>1.6)
                    {Speed*=.72;Damage+=closing*.15;Collisions++;_collisionCooldown=1;break;}
                }
            }
            if (!PaidPractice && Elapsed >= 600 && !Finished) { Abandoned = true; Finished = true; }
        }

        private double GateDistance(int gate) => Length * (gate + 1) / _timingGates.Length;

        private void UpdateLap(MapPoint before, MapPoint after, double courseDistance, double tickStart, double dt)
        {
            var gate = _timingGates[_nextTimingGate];
            double from = (before.X - gate.Point.X) * gate.X + (before.Y - gate.Point.Y) * gate.Y;
            double to = (after.X - gate.Point.X) * gate.X + (after.Y - gate.Point.Y) * gate.Y;
            if (from < 0 && to >= 0)
            {
                double crossing = -from / (to - from);
                double x = before.X + (after.X - before.X) * crossing - gate.Point.X;
                double y = before.Y + (after.Y - before.Y) * crossing - gate.Point.Y;
                double lateral = Math.Abs(x * gate.Y - y * gate.X);
                if (lateral <= Track.HalfRoad + 3 && ++_nextTimingGate == _timingGates.Length)
                {
                    _nextTimingGate = 0;
                    double lineTime = tickStart + dt * crossing;
                    BestLap = Math.Min(BestLap, lineTime - _lapStart + Penalty - _lapStartPenalty);
                    _lapStart = lineTime;
                    _lapStartPenalty = Penalty;
                    if (++Lap >= Laps)
                    {
                        Elapsed = lineTime;
                        Finished = true;
                    }
                }
            }
            if (Finished)
            {
                Progress = Length * Laps;
                return;
            }

            double sectorStart = _nextTimingGate == 0 ? 0 : GateDistance(_nextTimingGate - 1);
            double position = sectorStart + Math.IEEERemainder(courseDistance - sectorStart, Length);
            Progress = Lap * Length + Math.Min(position, GateDistance(_nextTimingGate));
        }
        private void Drive(double dt, double throttle, double steer, bool handbrake)
        {
            double cap = Model.Speed / 7.2;
            double acceleration = Model.Acceleration * .65;
            if (throttle < 0 && Speed > 0)
                Speed = Math.Max(0, Speed + throttle * Model.Braking * .16 * dt);
            else
                Speed += throttle * acceleration * (throttle < 0 ? .5 : 1) * dt;

            double drag = handbrake ? 1.25 : throttle == 0 ? .28 : .025;
            Speed = Math.Max(-cap * .18, Math.Min(cap, Speed * (1 - drag * dt)));
            double motionSpeed = Math.Abs(Speed);
            double yaw = steer * (Model.Handling / 80) * 1.65 * Math.Min(1, motionSpeed / 3)
                / (1 + motionSpeed / 25) * (Reversing ? -1 : 1);

            // A brief handbrake pull while turning breaks rear grip. The heading of the
            // body reacts first and the direction of travel catches up after release.
            double grip = Model.Grip * (WetSurface ? .78 : 1);
            double driftSpeed = Math.Max(2.3, Math.Min(5, cap * .35));
            double slide = handbrake && !Reversing
                ? Math.Min(1, Math.Max(0, (Speed - driftSpeed) / 2)) * Math.Abs(steer) : 0;
            Heading += yaw * (1 + .65 * slide) * dt;
            double targetDrift = steer * slide * Math.Max(.26, Math.Min(.62, .57 - (grip - 72) * .004));
            double response = slide > 0 ? 11 : Math.Max(2.4, Model.Stability / 25);
            _driftAngle += (targetDrift - _driftAngle) * (1 - Math.Exp(-response * dt));

            double naturalSlip = Math.Max(0, motionSpeed * Math.Abs(yaw) - grip * .23);
            double understeer = yaw * naturalSlip * .015 * 75 / Math.Max(20, Model.Stability);
            double direction = Heading - _driftAngle - understeer;
            X += Math.Sin(direction) * Speed * dt;
            Y += Math.Cos(direction) * Speed * dt;
        }
        public MapPoint AtDistance(double distance, out double heading) => PointAtDistance(distance, out heading);

        private MapPoint PointAtDistance(double distance, out double heading, bool smoothCorner = false)
        {
            distance = (distance % Length + Length) % Length;
            int index = Array.BinarySearch(_cumulative, distance);
            int segment = Math.Max(0, (index < 0 ? ~index : index) - 1);
            int next = (segment + 1) % Track.Points.Length;
            var a = Track.Points[segment];
            var b = Track.Points[next];
            double fraction = (distance - _cumulative[segment]) / Math.Max(.001, _cumulative[segment + 1] - _cumulative[segment]);
            if (smoothCorner)
            {
                double startHeading = _rivalCornerHeadings[segment];
                heading = startHeading + Math.IEEERemainder(_rivalCornerHeadings[next] - startHeading, 2 * Math.PI) * fraction;
            }
            else heading = Math.Atan2(b.X - a.X, b.Y - a.Y);
            return new MapPoint(a.X + (b.X - a.X) * fraction, a.Y + (b.Y - a.Y) * fraction);
        }
        private double ProjectToTrack(double x, double y, out double nx, out double ny, out double distance)
        {
            nx = ny = 0;
            double bestSquared = double.MaxValue;
            double courseDistance = 0;
            for (int i = 0; i < Track.Points.Length; i++)
            {
                var a = Track.Points[i];
                var b = Track.Points[(i + 1) % Track.Points.Length];
                double dx = b.X - a.X, dy = b.Y - a.Y;
                double t = Math.Clamp(((x - a.X) * dx + (y - a.Y) * dy) / Math.Max(.001, dx * dx + dy * dy), 0, 1);
                double px = a.X + t * dx, py = a.Y + t * dy;
                double squared = (x - px) * (x - px) + (y - py) * (y - py);
                if (squared >= bestSquared) continue;
                bestSquared = squared;
                nx = px;
                ny = py;
                courseDistance = _cumulative[i] + t * (_cumulative[i + 1] - _cumulative[i]);
            }
            distance = Math.Sqrt(bestSquared);
            return courseDistance;
        }
        public MapPoint RivalPosition(int i, out double heading) => RivalPositionAt(i, RivalProgress[i], out heading);

        public MapPoint RivalRenderPosition(int i, out double heading)
        {
            double previous = _previousRivalProgress[i];
            return RivalPositionAt(i, previous + (RivalProgress[i] - previous) * RenderFraction, out heading);
        }

        private MapPoint RivalPositionAt(int i, double distance, out double heading)
        {
            var point = PointAtDistance(distance, out heading, smoothCorner: true);
            double lane = RivalLaneOffset(i, Track.HalfRoad);
            return new MapPoint(point.X + Math.Cos(heading) * lane, point.Y - Math.Sin(heading) * lane);
        }
        public int PrizeForPosition(int position)
        {
            int prize=RacingSchedule.ChampionPrize(Meeting);
            return Practice||Abandoned?0:position==1?prize:position==2?prize*6/10:position==3?prize*3/10:0;
        }
        public MotorModel RivalMotor(int i) => i < Opponents.Count ? Opponents[i].Motor : MotorCatalog.Get(Model.Id) ?? Model;
        private double RivalSpeed(int i) => _rivalSpeeds[i];
        public double RivalResultSeconds(int i) => double.IsPositiveInfinity(RivalFinishTime[i])
            ? _rivalPaces[i].FinishSeconds : RivalFinishTime[i];

        private RivalPace BuildRivalPace(MotorModel motor, double gridDistance, double pace)
        {
            int count = Track.Points.Length;
            double skill = Math.Clamp(pace + .01 * Track.Tier + (Meeting == RaceMeeting.Major ? .025 : 0), .55, 1);
            double straightSpeed = motor.Speed / 7.2 * skill;
            double yawRate = motor.Handling / 80 * 1.65 * skill;
            var cornerSpeeds = new double[count];
            for (int i = 0; i < count; i++)
            {
                var a = Track.Points[(i + count - 1) % count];
                var b = Track.Points[i];
                var c = Track.Points[(i + 1) % count];
                double turn = Math.Abs(Math.IEEERemainder(
                    Math.Atan2(c.X - b.X, c.Y - b.Y) - Math.Atan2(b.X - a.X, b.Y - a.Y), 2 * Math.PI));
                double curvature = turn / Math.Max(.001, (Distance(a, b) + Distance(b, c)) * .5);
                // Solve the player's steering curve v * (1 + v / 25) * curvature = yawRate.
                double cornerSpeed = 12.5 * (Math.Sqrt(1 + 4 * yawRate / (25 * Math.Max(.0001, curvature))) - 1);
                cornerSpeeds[i] = Math.Min(straightSpeed, cornerSpeed);
            }
            var route = new double[count * Laps + 2];
            var speeds = new double[route.Length];
            route[0] = gridDistance;
            double acceleration = motor.Acceleration * .65 * (.86 + .14 * skill);
            double braking = motor.Braking * .16 * skill;
            for (int i = 1; i < route.Length; i++)
            {
                int point = (i - 1) % count;
                route[i] = (i - 1) / count * Length + _cumulative[point];
                speeds[i] = Math.Min(cornerSpeeds[point],
                    Math.Sqrt(speeds[i - 1] * speeds[i - 1] + 2 * acceleration * (route[i] - route[i - 1])));
            }
            for (int i = speeds.Length - 2; i > 0; i--)
                speeds[i] = Math.Min(speeds[i],
                    Math.Sqrt(speeds[i + 1] * speeds[i + 1] + 2 * braking * (route[i + 1] - route[i])));
            return new RivalPace(route, speeds);
        }

        private void UpdateRivals()
        {
            double time = Elapsed + Penalty;
            for (int i = 0; i < RivalProgress.Length; i++)
            {
                if (!double.IsPositiveInfinity(RivalFinishTime[i])) continue;
                var pace = _rivalPaces[i];
                RivalProgress[i] = pace.DistanceAt(time, out _rivalSpeeds[i]);
                if (time >= pace.FinishSeconds) RivalFinishTime[i] = pace.FinishSeconds;
            }
        }

        private sealed class RivalPace
        {
            private readonly double[] _distances, _speeds, _times;
            public double FinishSeconds => _times[_times.Length - 1];

            public RivalPace(double[] distances, double[] speeds)
            {
                _distances = distances;
                _speeds = speeds;
                _times = new double[distances.Length];
                for (int i = 1; i < distances.Length; i++)
                    _times[i] = _times[i - 1] + 2 * (distances[i] - distances[i - 1]) / (speeds[i] + speeds[i - 1]);
            }

            public double DistanceAt(double time, out double speed)
            {
                int index = Array.BinarySearch(_times, Math.Min(time, FinishSeconds));
                if (index >= 0)
                {
                    speed = _speeds[index];
                    return _distances[index];
                }
                int next = ~index, previous = next - 1;
                double elapsed = time - _times[previous];
                speed = _speeds[previous] + (_speeds[next] - _speeds[previous]) * elapsed / (_times[next] - _times[previous]);
                return _distances[previous] + (_speeds[previous] + speed) * .5 * elapsed;
            }
        }

        public void Recover()
        {
            if (Finished || Countdown > 0) return;
            double sectorStart = _nextTimingGate > 0 ? GateDistance(_nextTimingGate - 1) : Lap == 0 ? PlayerGridDistance : 0;
            double distance = Math.Clamp(Progress - Lap * Length, sectorStart, Math.Max(sectorStart, GateDistance(_nextTimingGate) - 1));
            var point = AtDistance(distance, out Heading);
            X = point.X;
            Y = point.Y;
            Speed = 0;
            _driftAngle = 0;
            Penalty += 5;
            if (!Practice) UpdateRivals();
            Recoveries++;
            SaveRenderPose();
        }
        public void Abandon(){Abandoned=true;Finished=true;}
    }
}
