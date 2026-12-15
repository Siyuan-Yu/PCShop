using System;
using System.Linq;

namespace PCShopSell.Core.Session
{
    // A short match is local to the open table. Only a finished match changes the world.
    public sealed class CoasterMatch
    {
        public const double Width = 760, Height = 240, Radius = 16, StartX = 54, StartY = 120;
        public sealed class Disc
        {
            public double X, Y;
            internal double Vx, Vy;
            internal bool Moving => Vx != 0 || Vy != 0;
            private readonly (double X, double Y)[] _trail = new (double, double)[6];
            private int _next;
            private double _elapsed;
            public int TrailCount { get; private set; }
            public (double X, double Y) Previous(int index) => _trail[(_next + _trail.Length - 1 - index) % _trail.Length];
            internal void Trace(double dt, double speed)
            {
                if (speed < 100) { TrailCount = 0; return; }
                _elapsed += dt;
                if (_elapsed < .014) return;
                _elapsed -= .014;
                _trail[_next] = (X, Y);
                _next = (_next + 1) % _trail.Length;
                TrailCount = Math.Min(_trail.Length, TrailCount + 1);
            }
            internal void Reset()
            {
                X = StartX; Y = StartY; Vx = Vy = _elapsed = 0;
                _next = TrailCount = 0;
            }
        }
        public readonly Disc Rival = new Disc(), Player = new Disc();
        public readonly string Person, Bar;
        internal readonly int Night;
        internal bool Claimed;
        private const double Drag = 855;
        private readonly int _seed;
        private double _pause, _charge;
        public double TargetX { get; private set; }
        public double TargetY { get; private set; }
        public double Angle { get; private set; }
        public double Power { get; private set; }
        public int Round { get; private set; }
        public int Mine { get; private set; }
        public int Theirs { get; private set; }
        public int Hits { get; private set; }
        public double ImpactX { get; private set; }
        public double ImpactY { get; private set; }
        public double ImpactLife { get; private set; }
        public double ScoreProgress => Scoring ? Math.Clamp(1 - _pause / 1.1, 0, 1) : 0;
        private void Impact(double x, double y)
        {
            Hits++;
            ImpactX = x;
            ImpactY = y;
            ImpactLife = 1;
        }
        public int LastPoint { get; private set; }
        public bool Done { get; private set; }
        public bool Charging { get; private set; }
        public bool Aiming => !Done && !_released && _pause <= 0 && !Rival.Moving;
        private bool _released;
        public double Range => 230 + Power * 555;
        internal CoasterMatch(string person, string bar, int night, int seed)
        {
            Person = person; Bar = bar; Night = night; _seed = seed;
            NewRound();
        }
        private void NewRound()
        {
            Round++;
            int k = _seed / (Round * 7 + 1);
            TargetX = 525 + k % 137;
            TargetY = Round == 1 ? 120 : Round == 2 ? 77 : 163;
            _pause = .48;
            ImpactLife = 0;
            _released = Charging = false;
            Angle = _charge = Power = 0;
            LastPoint = 0;
            Rival.Reset(); Player.Reset();
            double x = TargetX + (k / 23 % 97 - 48) - StartX;
            double y = TargetY + (k / 17 % 61 - 30) - StartY;
            Launch(Rival, Math.Atan2(y, x), Math.Sqrt(x * x + y * y));
        }
        public void Aim(double angle)
        {
            if (Aiming && double.IsFinite(angle)) Angle = Math.Clamp(angle, -.30, .30);
        }
        public void CancelCharge() { _charge = Power = 0; Charging = false; }
        private static void Launch(Disc disc, double angle, double range)
        {
            double speed = Math.Sqrt(2 * Drag * range);
            disc.Vx = speed * Math.Cos(angle); disc.Vy = speed * Math.Sin(angle);
        }
        public void Step(double dt, bool held)
        {
            if (Done || !double.IsFinite(dt) || dt <= 0) return;
            dt = Math.Min(dt, .08);
            ImpactLife = Math.Max(0, ImpactLife - dt / .22);
            if (_pause > 0)
            {
                _pause -= dt;
                if (_pause <= 0 && _released)
                {
                    if (Round == 3) Done = true;
                    else NewRound();
                }
                return;
            }
            if (Aiming)
            {
                if (held)
                {
                    Charging = true;
                    _charge += dt;
                    Power = 1 - Math.Abs(_charge / 1.42 % 2 - 1);
                }
                else if (Charging)
                {
                    _released = true;
                    Charging = false;
                    Launch(Player, Angle, Range);
                }
                return;
            }
            // Short substeps keep the moving coaster from passing through the resting one.
            while (dt > 0)
            {
                double h = Math.Min(dt, 1.0 / 180);
                Move(Rival, h);
                if (_released)
                {
                    Move(Player, h);
                    double x = Rival.X - Player.X, y = Rival.Y - Player.Y, d = Math.Sqrt(x*x + y*y);
                    if (d > .00001 && d < Radius * 2)
                    {
                        x /= d; y /= d;
                        double impulse = .90 * ((Player.Vx - Rival.Vx) * x + (Player.Vy - Rival.Vy) * y);
                        if (impulse > 0)
                        {
                            Impact((Player.X + Rival.X) * .5, (Player.Y + Rival.Y) * .5);
                            Rival.Vx += impulse * x; Rival.Vy += impulse * y;
                            Player.Vx -= impulse * x; Player.Vy -= impulse * y;
                        }
                        double overlap = Radius - d / 2;
                        Rival.X += x * overlap; Rival.Y += y * overlap;
                        Player.X -= x * overlap; Player.Y -= y * overlap;
                    }
                }
                dt -= h;
            }
            if (!_released || Player.Moving || Rival.Moving) return;
            double delta = Distance(Player) - Distance(Rival);
            if (delta < -.5) { Mine++; LastPoint = 1; }
            else if (delta > .5) { Theirs++; LastPoint = -1; }
            _pause = 1.1;
        }
        public double Distance(Disc d) => Math.Sqrt(Math.Pow(d.X - TargetX, 2) + Math.Pow(d.Y - TargetY, 2));
        public bool Scoring => _pause > 0 && _released;
        public bool RivalTurn => !_released && !Aiming;
        private void Move(Disc d, double dt)
        {
            double speed = Math.Sqrt(d.Vx*d.Vx + d.Vy*d.Vy);
            d.Trace(dt, speed);
            if (speed < 1) { d.Vx = d.Vy = 0; return; }
            double stop = Math.Max(0, 1 - dt * Drag / speed);
            d.X += d.Vx * dt * (1 + stop) * .5;
            d.Y += d.Vy * dt * (1 + stop) * .5;
            d.Vx *= stop; d.Vy *= stop;
            if (d.X < Radius || d.X > Width - Radius)
            {
                d.X = Math.Clamp(d.X, Radius, Width - Radius); d.Vx *= -.56; Impact(d.X, d.Y);
            }
            if (d.Y < Radius || d.Y > Height - Radius)
            {
                d.Y = Math.Clamp(d.Y, Radius, Height - Radius); d.Vy *= -.62; Impact(d.X, d.Y);
            }
        }
    }

    public sealed partial class GameSession
    {
        public bool CanPlayCoasters(string id)
        {
            if (IsGameOver || CurrentPlace?.Business != "venue_bar") return false;
            return AtBarTableWith(id) || BarPatrons(CurrentPlace).Any(p => p.PersonId == id);
        }

        public CoasterMatch StartCoasters(string id)
        {
            if (!CanPlayCoasters(id)) return null;
            int played = PlayedCoasters(id) ? Math.Max(1, FriendOf(id).CoasterMatchesTonight) : 0;
            string table = id + ":table:" + BarNight;
            int seed = ConversationSeed(table);
            if (played > 0) seed = unchecked(seed + played * 1103515245) & int.MaxValue;
            return new CoasterMatch(id, CurrentPlace.Id, BarNight, seed);
        }
        public bool PlayedCoasters(string id) => FriendOf(id)?.LastCoasterNightPlusOne == BarNight + 1;
        public string FinishCoasters(CoasterMatch match)
        {
            if (match == null || match.Claimed || !match.Done || IsGameOver || match.Bar != CurrentPlace?.Id
                || match.Night != BarNight || !CanPlayCoasters(match.Person)) return null;
            match.Claimed = true;
            string id = match.Person;
            string line = Rematch("杯垫", match.Mine, match.Theirs);
            string score = $"在{CurrentPlace.Name}推杯垫 · 你 {match.Mine} 比 {match.Theirs} {CityPerson(id).Name}";
            var f = Friend(id);
            if (PlayedCoasters(id))
            {
                f.CoasterMatchesTonight = Math.Max(1, f.CoasterMatchesTonight) + 1;
                f.Game = "coaster";
                f.Memory = score;
                f.FollowUp = line;
                f.LastPlayed = Clock.Now.TotalMinutes;
                return "“" + line + "”";
            }
            f.LastCoasterNightPlusOne = BarNight + 1;
            f.CoasterMatchesTonight = 1;
            bool first = !IsMet(id);
            int before = Relation(id);
            Meet(id, 3);
            AddSocialRelation(id, 4);
            CheckBarIntroduction(id);
            ShareOuting(id, "coaster", score, line);
            return (first ? "互留了联系方式 · " : "") + $"熟悉度 +{Relation(id) - before}   “{line}”";
        }
    }
}
