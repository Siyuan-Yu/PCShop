using System;
using System.Collections.Generic;
using PCShopSell.Core.Common;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public enum OfficerState
    {
        OffDuty,
        Patrol,
        Chase,
        Cooldown,
    }

    /// <summary>
    /// 交警沿路线巡逻。发现骑小电驴或三轮车的玩家后进入追逐，追上会罚款并可能扣车。
    /// 移动与追逐计时都随世界倍速推进。
    /// </summary>
    public sealed class Officer
    {
        public const double PatrolSpeed = 2 * Vehicles.WalkingSpeedMultiplier;
        public const double ChaseSpeed = 8.25 * Vehicles.StreetSpeedMultiplier * Vehicles.WalkingSpeedMultiplier;
        public const double SightRange = 13;
        public const double SightHalfAngleDeg = 40;
        public const double CatchDistance = 1.3;
        public const double GiveUpDistance = 30;
        public const double MinChaseSecondsAtNormalSpeed = 4;
        public const double MaxChaseSecondsAtNormalSpeed = 7;
        public const double CooldownSeconds = 20;
        private const double NormalSpeedScale = TimeController.DefaultSpeed * TimeController.WorldRate;

        private readonly List<MapPoint> _route = new List<MapPoint>();
        private int _leg;
        private bool _forward = true;
        private double _legProgress;
        private double _timer;

        public string RouteId { get; }
        public OfficerState State { get; internal set; } = OfficerState.OffDuty;
        public MapPoint Position { get; private set; }
        public double DirX { get; private set; } = 1;
        public double DirY { get; private set; }

        /// <summary>今天是否出勤（每天随机）。</summary>
        public bool OnDutyToday { get; set; }

        internal Officer(CityLayout city, PatrolRoute route)
        {
            RouteId = route.Id;
            _route.Add(city.ViewPosition(route.NodeIds[0]));
            for (int i = 1; i < route.NodeIds.Count; i++)
            {
                var leg = Pathfinder.FindPath(city.Map, route.NodeIds[i - 1], route.NodeIds[i]);
                if (!leg.Found) break;
                for (int j = 1; j < leg.NodeIds.Count; j++)
                    _route.Add(city.ViewPosition(leg.NodeIds[j]));
            }
            Position = _route[0];
        }

        /// <summary>推进巡逻或追逐。返回 true 表示这一步追上了玩家。</summary>
        internal bool Step(double scaledSeconds, bool activeHours, MapPoint player, bool playerVisible)
        {
            if (!OnDutyToday || !activeHours)
            {
                State = OfficerState.OffDuty;
                return false;
            }
            if (State == OfficerState.OffDuty) State = OfficerState.Patrol;

            switch (State)
            {
                case OfficerState.Patrol:
                    Patrol(scaledSeconds);
                    if (playerVisible && CanSee(player))
                    {
                        State = OfficerState.Chase;
                        _timer = 0;
                    }
                    return false;

                case OfficerState.Chase:
                    if (!playerVisible)
                    {
                        StartCooldown();
                        return false;
                    }
                    _timer += scaledSeconds / NormalSpeedScale;
                    double dx = player.X - Position.X, dy = player.Y - Position.Y;
                    double d = Math.Sqrt(dx * dx + dy * dy);
                    if (d > GiveUpDistance || _timer > MaxChaseSecondsAtNormalSpeed)
                    {
                        StartCooldown();
                        return false;
                    }
                    // Stop closing the distance at the edge of catch range.
                    double toCatch = Math.Max(0, d - CatchDistance);
                    double stepLen = Math.Min(toCatch, ChaseSpeed * scaledSeconds);
                    if (d > 1e-6)
                    {
                        DirX = dx / d;
                        DirY = dy / d;
                        Position = new MapPoint(Position.X + DirX * stepLen, Position.Y + DirY * stepLen);
                    }
                    if (_timer < MinChaseSecondsAtNormalSpeed || stepLen < toCatch) return false;
                    StartCooldown();
                    return true;

                case OfficerState.Cooldown:
                    _timer -= scaledSeconds;
                    ReturnToRoute(scaledSeconds);
                    if (_timer <= 0) State = OfficerState.Patrol;
                    return false;
            }
            return false;
        }

        /// <summary>玩家是否在视野扇形内。</summary>
        public bool CanSee(MapPoint p)
        {
            double dx = p.X - Position.X, dy = p.Y - Position.Y;
            double d = Math.Sqrt(dx * dx + dy * dy);
            if (d > SightRange) return false;
            if (d < 1e-6) return true;
            double cos = (dx * DirX + dy * DirY) / d;
            return cos >= Math.Cos(SightHalfAngleDeg * Math.PI / 180.0);
        }

        internal void ResetToStart()
        {
            _leg = 0;
            _forward = true;
            _legProgress = 0;
            Position = _route[0];
            State = OfficerState.OffDuty;
        }

        private void StartCooldown()
        {
            State = OfficerState.Cooldown;
            _timer = CooldownSeconds;
        }

        private void Patrol(double dt)
        {
            if (_route.Count < 2) return;
            double remaining = PatrolSpeed * dt;
            int guard = 0;
            while (remaining > 0 && guard++ < 16)
            {
                int from = _forward ? _leg : _leg + 1;
                int to = _forward ? _leg + 1 : _leg;
                MapPoint a = _route[from], b = _route[to];
                double len = Trip.Dist(a, b);
                double left = len - _legProgress;
                if (remaining < left)
                {
                    _legProgress += remaining;
                    remaining = 0;
                }
                else
                {
                    remaining -= left;
                    _legProgress = 0;
                    if (_forward)
                    {
                        if (_leg + 1 >= _route.Count - 1) _forward = false;
                        else _leg++;
                    }
                    else
                    {
                        if (_leg == 0) _forward = true;
                        else _leg--;
                    }
                }
                from = _forward ? _leg : _leg + 1;
                to = _forward ? _leg + 1 : _leg;
                a = _route[from];
                b = _route[to];
                len = Trip.Dist(a, b);
                double t = len < 1e-6 ? 0 : _legProgress / len;
                Position = new MapPoint(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
                if (len > 1e-6)
                {
                    DirX = (b.X - a.X) / len;
                    DirY = (b.Y - a.Y) / len;
                }
            }
        }

        private void ReturnToRoute(double dt)
        {
            if (_route.Count < 2) return;
            int from = _forward ? _leg : _leg + 1;
            int to = _forward ? _leg + 1 : _leg;
            MapPoint a = _route[from], b = _route[to];
            double len = Trip.Dist(a, b);
            double t = len < 1e-6 ? 0 : _legProgress / len;
            var target = new MapPoint(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
            double dx = target.X - Position.X, dy = target.Y - Position.Y;
            double d = Math.Sqrt(dx * dx + dy * dy);
            if (d < 0.05) return;
            double s = Math.Min(d, PatrolSpeed * 1.5 * dt);
            DirX = dx / d;
            DirY = dy / d;
            Position = new MapPoint(Position.X + DirX * s, Position.Y + DirY * s);
        }
    }

    public sealed class PoliceSystem
    {
        public const int ActiveFromMinute = 8 * 60;
        public const int ActiveToMinute = 20 * 60;
        public const double DutyChance = 0.6;
        public static readonly Money Fine = Money.FromYuan(200);
        public static readonly Money RedeemFee = Money.FromYuan(500);
        public const double ImpoundChance = 0.3;

        private readonly List<Officer> _officers = new List<Officer>();

        public IReadOnlyList<Officer> Officers => _officers;

        internal PoliceSystem(CityLayout city)
        {
            foreach (PatrolRoute r in city.Patrols) _officers.Add(new Officer(city, r));
        }

        internal void RollDuty(GameRandom rng)
        {
            int remaining = _officers.Count;
            int slots = Math.Min(2, remaining);
            if (remaining > slots && rng.Chance(DutyChance)) slots++;
            foreach (Officer officer in _officers)
            {
                officer.OnDutyToday = rng.Next(0, remaining) < slots;
                if (officer.OnDutyToday) slots--;
                remaining--;
                officer.ResetToStart();
            }
        }

        public bool AnyChasing
        {
            get
            {
                foreach (Officer o in _officers)
                {
                    if (o.State == OfficerState.Chase) return true;
                }
                return false;
            }
        }

        /// <summary>返回是否有人追上了玩家。</summary>
        internal bool Step(double scaledSeconds, int minuteOfDay, MapPoint player, bool playerVisible)
        {
            bool active = minuteOfDay >= ActiveFromMinute && minuteOfDay < ActiveToMinute;
            bool caught = false;
            foreach (Officer o in _officers)
            {
                if (o.Step(scaledSeconds, active, player, playerVisible)) caught = true;
            }
            return caught;
        }
    }
}
