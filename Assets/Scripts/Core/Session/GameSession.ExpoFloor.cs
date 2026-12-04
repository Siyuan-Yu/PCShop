using System;
using System.Linq;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        public bool ExpoWalkable => CurrentPlace?.Id == "life_expo" && CityExpoOpen(false)
            && (ActiveBrandExpo is BrandExhibit active ? active.FlowVersion == QuarterlyExpoRules.WalkableFlow : true);
        public (double X, double Z) ExpoFloorPosition => (_brands.ExpoX, _brands.ExpoZ);
        public ExpoApproach ExpoAutoplay => _brands.ExpoApproach;
        public bool ExpoAtZone(string zone) => QuarterlyExpoRules.AtZone(zone, _brands.ExpoX, _brands.ExpoZ);
        public bool ExpoDayClosed => ActiveBrandExpo is BrandExhibit exhibit && exhibit.FlowVersion > 0
            && BrandDay >= exhibit.Day && Clock.MinuteOfDay >= QuarterlyExpoRules.Closes;
        public static int ExpoRoundCount(BrandExhibit e) => e.FlowVersion > 0 ? QuarterlyExpoRules.Rounds : 24;
        public static int ExpoScoreMaximum(BrandExhibit e) => e.FlowVersion > 0 ? QuarterlyExpoRules.MaxScore : 24 * 18;
        public static int ExpoOrderLine(BrandExhibit e) => e.FlowVersion > 0
            ? QuarterlyExpoRules.OrderLine(QuarterlyExpoRules.MaxScore) : 180;
        public static int ExpoRoundDay(BrandExhibit e) => e.Decision / (e.FlowVersion > 0 ? QuarterlyExpoRules.RoundsPerDay : 6);
        public static string ExpoRoundZone(BrandExhibit e) => e.FlowVersion > 0
            ? ExpoMoments.WalkableZoneAt(e.Day, e.Decision) : ExpoMoments.ZoneAt(e.Day, e.Decision);
        public static string ExpoRoundEffect(BrandExhibit e) => e.FlowVersion > 0
            ? ExpoMoments.WalkableEffectAt(e.Day, e.Decision) : ExpoMoments.EffectAt(e.Day, e.Decision);
        public long ExpoMomentStart(BrandExhibit e) => e != null && e.Decision < ExpoRoundCount(e)
            ? QuarterlyExpoRules.MomentAt(e.Day, e.Decision) : -1;

        public bool ExpoMomentIsOpen(BrandExhibit e)
        {
            long starts = ExpoMomentStart(e);
            long now = Clock.Now.TotalMinutes;
            return starts >= 0 && now >= starts && now < starts + QuarterlyExpoRules.ResponseMinutes;
        }

        public void PrepareExpoFloor()
        {
            if (CurrentPlace?.Id != "life_expo" || BrandExpoExclusive || _brands.ExpoFloorDay == BrandDay) return;
            _brands.ExpoFloorDay = BrandDay;
            _brands.ExpoX = QuarterlyExpoRules.Zone("gate").X;
            _brands.ExpoZ = QuarterlyExpoRules.Zone("gate").Z;
            _brands.ExpoFloorMinutes = 0;
        }

        public void SetExpoApproach(ExpoApproach approach)
        {
            if (BrandExpoExclusive && Enum.IsDefined(typeof(ExpoApproach), approach)) _brands.ExpoApproach = approach;
        }

        public bool StepExpoFloor(double x, double z, double realSeconds)
        {
            if (!ExpoWalkable || IsGameOver || IsTimeAdvancing || ExpoTimeAdvancing || PendingEvent != null
                || !double.IsFinite(x) || !double.IsFinite(z) || !double.IsFinite(realSeconds) || realSeconds <= 0) return false;
            x = Math.Clamp(x, -40, 40);
            z = Math.Clamp(z, 0, 39);
            double dx = x - _brands.ExpoX, dz = z - _brands.ExpoZ;
            realSeconds = Math.Min(realSeconds, .1);
            double distance = Math.Min(Math.Sqrt(dx * dx + dz * dz), QuarterlyExpoRules.MetresPerSecond * realSeconds);
            bool moving = distance > .0001;
            if (moving)
            {
                double ratio = distance / Math.Sqrt(dx * dx + dz * dz);
                _brands.ExpoX += dx * ratio;
                _brands.ExpoZ += dz * ratio;
                Player.Energy = Math.Max(0, Player.Energy - distance * QuarterlyExpoRules.EnergyPerMetre);
            }
            if (!BrandExpoExclusive || ExpoDayClosed) return moving;

            _brands.ExpoFloorMinutes += moving ? distance * QuarterlyExpoRules.MinutesPerMetre : realSeconds * QuarterlyExpoRules.IdleMinutesPerSecond;
            int minutes = (int)_brands.ExpoFloorMinutes;
            if (minutes > 0)
            {
                _brands.ExpoFloorMinutes -= minutes;
                AdvanceExpoFloorClock(minutes, !moving && ExpoAtZone("rest"));
            }
            return moving;
        }

        private void AdvanceExpoFloorClock(int minutes, bool rest)
        {
            if (minutes <= 0) return;
            long before = Clock.Now.TotalMinutes;
            ExpoTimeAdvancing = true;
            try
            {
                AdvanceClock(minutes);
                if (rest && !IsGameOver && !HospitalAdmissionPending)
                    Player.Energy = Math.Min(Player.MaxEnergy, Player.Energy + (Clock.Now.TotalMinutes - before) * QuarterlyExpoRules.RestEnergyPerMinute);
            }
            finally { ExpoTimeAdvancing = false; }
        }

        public void WaitForExpoMoment()
        {
            var e = ActiveBrandExpo;
            if (e?.FlowVersion != QuarterlyExpoRules.WalkableFlow || ExpoDayClosed) return;
            long now = Clock.Now.TotalMinutes;
            long starts = _brands.Exhibits.Where(entry => entry.Day == e.Day && entry.Attending)
                .Select(ExpoMomentStart).Where(start => start >= 0).DefaultIfEmpty(-1).Min();
            long close = (long)BrandDay * 1440 + QuarterlyExpoRules.Closes;
            if (starts >= 0 && starts <= now && _brands.ExpoApproach == ExpoApproach.Manual)
            {
                Fail("还有待处理的现场环节。可切换品牌处理，或在现场继续等候。");
                return;
            }
            long to = starts < 0 ? close
                : Math.Min(starts > now ? starts : starts + QuarterlyExpoRules.ResponseMinutes, close);
            AdvanceExpoFloorClock((int)Math.Max(0, to - now), ExpoAtZone("rest"));
        }

        public bool ContinueExpoTomorrow()
        {
            var e = ActiveBrandExpo;
            if (!ExpoDayClosed || e == null || BrandDay >= e.Day + QuarterlyExpoRules.Days - 1) return false;
            AdvanceExpoTime(1440 - Clock.MinuteOfDay + QuarterlyExpoRules.Opens, true);
            if (IsGameOver || HospitalAdmissionPending) return false;
            _brands.ExpoFloorDay = BrandDay;
            _brands.ExpoFloorMinutes = 0;
            var gate = QuarterlyExpoRules.Zone("gate");
            _brands.ExpoX = gate.X;
            _brands.ExpoZ = gate.Z;
            return true;
        }

        public string ExpoKolZone(BrandExhibit e, string person)
        {
            var assignment = e.Dispatches.FirstOrDefault(item => item.Day == BrandDay && item.PersonId == person);
            if (assignment != null) return assignment.Zone;
            return ExpoMomentIsOpen(e) && ExpoRoundZone(e) == "stage" ? "stage" : "booth";
        }

        public string ExpoDispatchBlocker(string exhibitId, string person, string zone, string product)
        {
            var e = _brands.Exhibits.FirstOrDefault(item => item.Id == exhibitId);
            if (e?.Attending != true || e.FlowVersion == 0 || IsGameOver || !ExpoWalkable || ExpoDayClosed) return "当前无法派遣。";
            if (!e.KolIds.Contains(person) || !ExpoPersonArrived(person)) return "代言人还没有到场。";
            if (QuarterlyExpoRules.DispatchWeight(zone) == 0 || !e.Products.Any(p => p.ProductId == product)) return "请选择区域与展品。";
            if (e.Dispatches.Any(item => item.Day == BrandDay && item.PersonId == person)) return "这位代言人今天已有安排。";
            return null;
        }

        public bool DispatchExpoKol(string exhibitId, string person, string zone, string product)
        {
            if (ExpoDispatchBlocker(exhibitId, person, zone, product) is string blocker) return Fail(blocker);
            var e = _brands.Exhibits.First(item => item.Id == exhibitId);
            e.Dispatches = AppendBrand(e.Dispatches, new ExpoDispatch { PersonId = person, Zone = zone, ProductId = product, Day = BrandDay });
            return true;
        }

        private double ExpoDispatchPower(BrandExhibit e, string zone, string product)
        {
            if (e.FlowVersion == 0) return 0;
            return e.Dispatches.Where(item => item.Day == BrandDay && item.Zone == zone && ExpoPersonArrived(item.PersonId))
                .OrderByDescending(item => KolPopularity(item.PersonId)).Select((item, rank) =>
                    product == null || item.ProductId == product
                        ? Math.Clamp(KolPopularity(item.PersonId), 10, 1000) / 180.0 * QuarterlyExpoRules.DispatchWeight(zone) / (1 + rank)
                        : 0)
                .Sum();
        }

        private double ExpoRoundDispatchPower(BrandExhibit e, string zone, string product)
        {
            double local = ExpoDispatchPower(e, zone, product);
            double background = e.Dispatches.Where(item => item.Day == BrandDay && item.Zone != zone).Select(item => item.Zone).Distinct()
                .Sum(assignedZone => ExpoDispatchPower(e, assignedZone, product));
            double presence = local > 0 ? QuarterlyExpoRules.DispatchPresenceBonus : 0;
            return local + presence + background * QuarterlyExpoRules.DispatchCarryover;
        }

        private void TickWalkableExpo(long now)
        {
            var active = ActiveBrandExpo;
            if (active == null || active.FlowVersion == 0 || IsGameOver) return;
            var group = _brands.Exhibits.Where(e => e.Attending && !e.Finished && !e.Missed && e.Day == active.Day).ToArray();
            int minute = Clock.MinuteOfDay;
            int day = BrandDay - active.Day;
            if (day >= 0 && day < QuarterlyExpoRules.Days && minute >= QuarterlyExpoRules.Opens)
                foreach (var e in group.Where(e => e.AttendanceDays <= day)) PayExpoAttendance(e);
            if (minute is QuarterlyExpoRules.Opens or 720) Player.Hunger = Math.Max(Player.Hunger, 78);
            foreach (var e in group)
            {
                while (e.Decision < QuarterlyExpoRules.Rounds)
                {
                    long starts = ExpoMomentStart(e);
                    if (now < starts) break;
                    if (now < starts + QuarterlyExpoRules.ResponseMinutes) break;
                    if (_brands.ExpoApproach == ExpoApproach.Manual)
                        MissExpoMoment(e);
                    else
                        ResolveExpoMoment(e, QuarterlyExpoRules.AutoChoice(CurrentExpoMoment(e.Id), _brands.ExpoApproach, e.Heat, e.Trust), false);
                }
            }
            long closes = (active.Day + QuarterlyExpoRules.Days - 1) * 1440L + QuarterlyExpoRules.Closes;
            if (now >= closes)
                foreach (var e in group) FinishQuarterlyExpo(e);
        }

        private void MissExpoMoment(BrandExhibit e)
        {
            bool stage = ExpoRoundZone(e) == "stage";
            int cost = stage ? QuarterlyExpoRules.StageMiss : QuarterlyExpoRules.OrdinaryMiss;
            var moment = CurrentExpoMoment(e.Id);
            e.Score = Math.Max(0, e.Score - cost);
            e.LastFeedback = "错过了" + QuarterlyExpoRules.ZoneName(ExpoRoundZone(e)) + "的环节。";
            e.Journal = AppendBrand(e.Journal, $"第{ExpoRoundDay(e) + 1}天 · {moment.Title}：错过。{e.LastFeedback}");
            e.Stage = ++e.Decision;
        }
    }
}
