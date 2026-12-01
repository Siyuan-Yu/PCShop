using System;
using System.Numerics;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed partial class RaceSimulation
    {
        // Index zero is the player. All bodies use metres in the same local space as RaceTrackView.
        private sealed class ContactBody
        {
            public float HalfLength, HalfWidth, InverseMass;
            public Vector2 Center, Forward, Right, Velocity, InitialCenter, InitialVelocity;

            public void SetPose(Vector2 center, double heading, Vector2 velocity)
            {
                Center = InitialCenter = center;
                Velocity = InitialVelocity = velocity;
                Forward = Direction(heading);
                Right = new Vector2(Forward.Y, -Forward.X);
            }

            public float Support(Vector2 axis) =>
                HalfLength * Math.Abs(Vector2.Dot(Forward, axis)) + HalfWidth * Math.Abs(Vector2.Dot(Right, axis));
        }

        private ContactBody[] _bodies;
        private double[] _paceDelay, _speedOffset, _laneOffset, _previousLaneOffset, _sideSpeed, _contactUntil;
        private double[] _runoutDistance, _previousRunoutDistance;
        private double _wallContactUntil, _feedbackUntil;
        private Vector2 _playerSlip;
        private string _contactLabel;
        public string ContactFeedback => Elapsed < _feedbackUntil ? _contactLabel : null;

        private static Vector2 Direction(double heading) => new((float)Math.Sin(heading), (float)Math.Cos(heading));
        private static Vector2 PositionOf(MapPoint p) => new((float)p.X, (float)p.Y);

        private void InitializeContacts()
        {
            int count = RivalProgress.Length;
            _paceDelay = new double[count];
            _speedOffset = new double[count];
            _laneOffset = new double[count];
            _previousLaneOffset = new double[count];
            _sideSpeed = new double[count];
            _contactUntil = new double[count];
            _runoutDistance = new double[count];
            _previousRunoutDistance = new double[count];
            _bodies = new ContactBody[count + 1];
            for (int i = 0; i < _bodies.Length; i++)
            {
                var model = i == 0 ? Model : RivalMotor(i - 1);
                var body = _bodies[i] = new ContactBody();
                (body.HalfLength, body.HalfWidth, body.InverseMass) = model.Kind switch
                {
                    VehicleKind.EBike => (1f, .32f, 4.5f),
                    VehicleKind.Tricycle => (1.32f, .71f, 2.7f),
                    _ when model.Id == "c_k27" => (2.11f, .94f, 1f),
                    _ when model.Id == "c_gt62" => (2.36f, 1.02f, .81f),
                    _ when model.Id == "c_r6" => (2.39f, .98f, .74f),
                    _ when model.Id == "c_68" => (1.98f, .87f, 1.17f),
                    _ when model.Id == "c_redr" => (2.19f, .94f, 1.04f),
                    _ when model.Id == "c_streetgt" => (1.90f, .87f, 1.12f),
                    _ when model.Id == "c_city" => (1.72f, .84f, 1.1f),
                    _ when model.Id == "c_su7" => (1.98f, .92f, .9f),
                    _ => (1.87f, model.Id == "c_lambo" ? .95f : .92f, 1f)
                };
            }
        }

        private void AdvanceRivals(double dt)
        {
            double time = Elapsed + Penalty;
            for (int i = 0; i < RivalProgress.Length; i++)
            {
                _laneOffset[i] = ClampLane(i, _laneOffset[i] + _sideSpeed[i] * dt) * Math.Exp(-.48 * dt);
                _sideSpeed[i] *= Math.Exp(-4.5 * dt);
                if (!double.IsPositiveInfinity(RivalFinishTime[i]))
                {
                    // The result is final; keep the car rolling and solid beyond the timing line.
                    double rollingSpeed = Math.Min(10, RivalMotor(i).Speed / 14.4);
                    _rivalSpeeds[i] += (rollingSpeed - _rivalSpeeds[i]) * (1 - Math.Exp(-1.2 * dt));
                    _runoutDistance[i] += Math.Max(0, _rivalSpeeds[i] + _speedOffset[i]) * dt;
                    _speedOffset[i] *= Math.Exp(-2.2 * dt);
                    continue;
                }
                var pace = _rivalPaces[i];
                double clock = Math.Max(0, time - _paceDelay[i]);
                double target = pace.DistanceAt(clock, out double speed);
                // Contact changes track position permanently. Only the extra velocity decays.
                if (Math.Abs(_speedOffset[i]) > .001 && dt > 0)
                {
                    double beyondLine = Math.Max(0, clock - pace.FinishSeconds) * speed;
                    double distance = Math.Max(RivalProgress[i], target + beyondLine + _speedOffset[i] * dt);
                    target = Math.Min(distance, Laps * Length);
                    clock = pace.TimeAtDistance(target) + Math.Max(0, distance - target) / Math.Max(1, speed);
                    _paceDelay[i] = time - clock;
                    _speedOffset[i] *= Math.Exp(-2.2 * dt);
                }
                RivalProgress[i] = target;
                _rivalSpeeds[i] = speed;
                if (clock >= pace.FinishSeconds)
                {
                    RivalFinishTime[i] = pace.FinishSeconds + _paceDelay[i];
                    _runoutDistance[i] = Math.Max(0, speed + _speedOffset[i]) * (clock - pace.FinishSeconds);
                }
            }
        }

        private double ClampLane(int i, double offset)
        {
            double limit = Track.HalfRoad - _bodies[i + 1].HalfWidth;
            double lane = RivalLaneOffset(i, Track.HalfRoad);
            return Math.Clamp(lane + offset, -limit, limit) - lane;
        }

        private Vector2 ResolveTraffic(Vector2 velocity, double dt)
        {
            var player = _bodies[0];
            var center = new Vector2((float)X, (float)Y);
            player.SetPose(center, Heading, velocity);
            for (int i = 0; i < RivalProgress.Length; i++)
            {
                var p = PositionOf(RivalPosition(i, out double heading));
                var last = PositionOf(RivalPositionAt(i, _previousRivalProgress[i] + _previousRunoutDistance[i], _previousLaneOffset[i], out _));
                _bodies[i + 1].SetPose(p, heading, (p - last) / (float)dt);
            }

            // A second neighbour can push a car back into the first one in a pack.
            for (int pass = 0; pass < 4; pass++)
            {
                bool any = false;
                for (int a = 0; a < _bodies.Length - 1; a++)
                {
                    for (int b = a + 1; b < _bodies.Length; b++)
                        any |= ResolvePair(a, b);
                }
                if (!any) break;
            }

            X += player.Center.X - player.InitialCenter.X;
            Y += player.Center.Y - player.InitialCenter.Y;
            ApplyPlayerImpulse(player.Velocity - player.InitialVelocity);
            for (int i = 0; i < RivalProgress.Length; i++)
            {
                var body = _bodies[i + 1];
                var shift = body.Center - body.InitialCenter;
                if (shift == Vector2.Zero) continue;
                double longitudinal = Vector2.Dot(shift, body.Forward);
                if (!double.IsPositiveInfinity(RivalFinishTime[i]))
                    _runoutDistance[i] = Math.Max(0, _runoutDistance[i] + longitudinal);
                else if (longitudinal != 0)
                {
                    double progress = Math.Clamp(RivalProgress[i] + longitudinal, RivalGridDistance(i), Laps * Length - .00001);
                    RivalProgress[i] = progress;
                    _paceDelay[i] = Elapsed + Penalty - _rivalPaces[i].TimeAtDistance(progress);
                }
                _laneOffset[i] = ClampLane(i, _laneOffset[i] + Vector2.Dot(shift, body.Right));
                var impulse = body.Velocity - body.InitialVelocity;
                _speedOffset[i] = Math.Max(-_rivalSpeeds[i], _speedOffset[i] + Vector2.Dot(impulse, body.Forward));
                _sideSpeed[i] += Vector2.Dot(impulse, body.Right);
            }
            return player.Velocity;
        }

        // The least penetrating of the four oriented-box axes gives the contact normal, from A to B.
        private static bool Contact(ContactBody a, ContactBody b, out Vector2 normal, out float depth)
        {
            normal = default;
            depth = float.MaxValue;
            Vector2 delta = b.Center - a.Center;
            if (delta.LengthSquared() > 25) return false;
            for (int i = 0; i < 4; i++)
            {
                Vector2 axis = i switch { 0 => a.Right, 1 => b.Right, 2 => a.Forward, _ => b.Forward };
                float distance = Vector2.Dot(delta, axis);
                float overlap = a.Support(axis) + b.Support(axis) - Math.Abs(distance);
                if (overlap <= .0001f) return false;
                if (overlap < depth)
                {
                    depth = overlap;
                    normal = distance < 0 ? -axis : axis;
                }
            }
            return true;
        }

        private bool ResolvePair(int first, int second)
        {
            var a = _bodies[first];
            var b = _bodies[second];
            if (!Contact(a, b, out var normal, out float depth)) return false;
            float share = a.InverseMass / (a.InverseMass + b.InverseMass);
            a.Center -= normal * (depth * share);
            b.Center += normal * (depth * (1 - share));
            float closing = Math.Max(0, Vector2.Dot(a.Velocity - b.Velocity, normal));
            Vector2 impulse = normal * (closing * 1.04f);
            a.Velocity -= impulse * share;
            b.Velocity += impulse * (1 - share);
            if (first == 0)
            {
                float front = Vector2.Dot(normal, a.Forward);
                RecordImpact(closing, ref _contactUntil[second - 1],
                    front > .65f ? "车头碰撞" : front < -.65f ? "车尾受撞" : "侧面接触");
            }
            return true;
        }

        private void RecordImpact(float closing, ref double contactUntil, string label)
        {
            if (Elapsed < contactUntil)
            {
                contactUntil = Elapsed + .25;
                return;
            }
            if (closing < 1.8f) return;
            contactUntil = Elapsed + .25;
            Collisions++;
            Damage += Math.Min(18, Math.Pow(Math.Max(0, closing - 2.2), 1.35) * .14);
            _contactLabel = label;
            _feedbackUntil = Elapsed + .75;
        }

        private void ApplyPlayerImpulse(Vector2 impulse)
        {
            if (impulse == Vector2.Zero) return;
            Vector2 forward = Direction(Heading);
            float along = Vector2.Dot(impulse, forward);
            Speed += along;
            _playerSlip += impulse - forward * along;
        }

        private double ResolvePlayerBarrier(Vector2 velocity, double dt)
        {
            double course = ProjectToTrack(X, Y, out double nx, out double ny, out double distance);
            if (distance > Track.HalfRoad) Speed *= Math.Exp(-.9 * dt);
            if (distance < Track.HalfRoad) return course;
            Vector2 outward = new((float)((X - nx) / distance), (float)((Y - ny) / distance));
            var player = _bodies[0];
            var forward = Direction(Heading);
            var across = new Vector2(forward.Y, -forward.X);
            double extent = player.HalfLength * Math.Abs(Vector2.Dot(outward, forward))
                + player.HalfWidth * Math.Abs(Vector2.Dot(outward, across));
            double overlap = distance + extent - (Track.HalfRoad + 3.5);
            if (overlap <= 0) return course;
            float closing = Math.Max(0, Vector2.Dot(velocity, outward));
            X -= outward.X * overlap;
            Y -= outward.Y * overlap;
            ApplyPlayerImpulse(-outward * (1.04f * closing));
            RecordImpact(closing, ref _wallContactUntil, "碰到护栏");
            return course;
        }

        private void PlaceRecoveredVehicle()
        {
            var origin = new Vector2((float)X, (float)Y);
            var player = _bodies[0];
            var right = Direction(Heading + Math.PI / 2);
            // Try the centre first, then one vehicle-width at a time on either side.
            double spacing = player.HalfWidth * 2 + .3;
            for (int index = 0; index * .5 * spacing < Track.HalfRoad; index++)
            {
                double lane = ((index + 1) / 2) * spacing * (index % 2 == 0 ? -1 : 1);
                if (Math.Abs(lane) + player.HalfWidth > Track.HalfRoad) continue;
                var p = origin + right * (float)lane;
                player.SetPose(p, Heading, default);
                bool clear = true;
                for (int i = 0; i < RivalProgress.Length; i++)
                {
                    var other = _bodies[i + 1];
                    var at = RivalPosition(i, out double heading);
                    other.SetPose(PositionOf(at), heading, default);
                    if (Contact(player, other, out _, out _)) { clear = false; break; }
                }
                if (clear) { X = p.X; Y = p.Y; return; }
            }
        }
    }
}
