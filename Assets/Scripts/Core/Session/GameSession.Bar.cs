using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public readonly struct BarPatron
    {
        public readonly string PersonId;
        public readonly int Seat;
        public readonly long Arrived, Leaves;

        internal BarPatron(string personId, int seat, long arrived, long leaves)
        {
            PersonId = personId;
            Seat = seat;
            Arrived = arrived;
            Leaves = leaves;
        }
    }

    [Serializable]
    public sealed class BarTreatRecord
    {
        public string personId;
        public int night;
    }

    public sealed partial class GameSession
    {
        private sealed class BarSeating
        {
            internal long At = -1;
            internal readonly Dictionary<string, long> Arrivals = new Dictionary<string, long>();
            internal IReadOnlyList<BarPatron> Seated = Array.Empty<BarPatron>();
        }

        private static readonly string[] BarPlaces = { "life_bar", "life_bar_tier2", "life_bar_tier3", "life_bar_tier4" };
        private readonly Dictionary<string, BarSeating> _barSeating = new Dictionary<string, BarSeating>();
        private readonly Dictionary<string, int> _barTreated = new Dictionary<string, int>();
        private long _barBuzzUntil;
        private int _barStockInviteDayNumber;
        public const string BarStockInviteKind = "bar_stock_invite";
        private const string BarStockInviteClosed = "tutorial:bar-stock:closed";
        private const int BarStockInviteStart = 19 * 60, BarStockInviteEnd = 22 * 60;
        private const string BarWalkInSource = "walk-in:bar:";
        private const int BarTreatYuan = 28, BarTreatRelation = 3;
        private static readonly string[] BarThanks = { "谢谢你的酒。", "难得有人请我，下一杯我来。", "这杯我收下了，谢谢你。" };
        public static Money BarTreatPrice => Money.FromYuan(BarTreatYuan);
        public int BarNight => Clock.Today.TotalDays - (Clock.MinuteOfDay < 18 * 60 ? 1 : 0);
        public bool BarBuzzed => Clock.Now.TotalMinutes < _barBuzzUntil;
        public string BarVehicleBlocker(VehicleKind kind) => BarBuzzed && kind is VehicleKind.EBike or VehicleKind.Tricycle or VehicleKind.Car
            ? "微醺了，换个方式回家" : null;

        public IReadOnlyList<BarPatron> BarPatrons(Place bar)
        {
            if (bar?.Business != "venue_bar") return Array.Empty<BarPatron>();
            if (!_barSeating.TryGetValue(bar.Id, out var state)) _barSeating.Add(bar.Id, state = new BarSeating());
            long now = Clock.Now.TotalMinutes;
            if (state.At == now) return state.Seated;
            state.At = now;
            var eligible = PeopleInPlace(bar.Id).Where(p => p.Task == CityPersonTask.Leisure
                && p.LeisureTargetId == bar.Id && p.LeisureNextMove > now).ToDictionary(p => p.PersonId);
            foreach (string old in state.Arrivals.Keys.Where(id => !eligible.ContainsKey(id)).ToArray())
                state.Arrivals.Remove(old);
            foreach (string id in eligible.Keys)
                if (!state.Arrivals.ContainsKey(id)) state.Arrivals.Add(id, now);
            var seated = state.Seated.Where(p => eligible.ContainsKey(p.PersonId)).ToList();
            foreach (var arrival in state.Arrivals.OrderBy(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal))
            {
                if (seated.Count == 4) break;
                if (seated.Any(p => p.PersonId == arrival.Key)) continue;
                var available = Enumerable.Range(1, 4).Where(index => seated.All(p => p.Seat != index)).ToArray();
                int seat = available[(int)(((long)ConversationSeed(arrival.Key) + Clock.Today.TotalDays) % available.Length)];
                seated.Add(new BarPatron(arrival.Key, seat, arrival.Value, eligible[arrival.Key].LeisureNextMove));
            }
            state.Seated = Array.AsReadOnly(seated.OrderBy(p => (p.Seat + 2) % 5).ToArray());
            return state.Seated;
        }

        private void TickBarSeating()
        {
            OfferBarStockInvite();
            if (Clock.MinuteOfDay is >= 360 and < 1080) return;
            foreach (string id in BarPlaces)
                if (City.HasPlace(id)) BarPatrons(City.GetPlace(id));
        }

        private void OfferBarStockInvite()
        {
            if (_barStockInviteDayNumber > 0 || IsGameOver || !QuestLessonRead(BankLessonId)
                || IncomingInvitations == InvitationMode.DoNotDisturb || !City.HasPlace(BarPlaces[0])
                || OperatingStorefrontCount >= 2
                || !ShopStaff(FirstStaffingShop, EmployeeRole.Cashier).Any()) return;
            var bar = City.GetPlace(BarPlaces[0]);
            if (DistrictAccessBlocker(bar) != null) return;
            _barStockInviteDayNumber = Clock.Today.TotalDays + (Clock.MinuteOfDay < BarStockInviteEnd ? 1 : 2);
            string when = _barStockInviteDayNumber == Clock.Today.TotalDays + 1 ? "今晚" : "明晚";
            Say($"柜员给你留了句话：{when}去{bar.Name}坐坐？吧台的人也在聊云帆。邀约已记到日程。");
        }

        private int? BarStockInviteDay => _barStockInviteDayNumber <= 0 || Flags.Contains(BarStockInviteClosed)
            ? null : Math.Max(_barStockInviteDayNumber - 1, Clock.Today.TotalDays + (Clock.MinuteOfDay < BarStockInviteEnd ? 0 : 1));

        public bool RescheduleBarStockInvite()
        {
            if (IsGameOver || BarStockInviteDay is not int day) return false;
            _barStockInviteDayNumber = day + 2;
            Say("酒吧邀约已改到下一晚。");
            return true;
        }

        public bool DeclineBarStockInvite() => !IsGameOver && BarStockInviteDay.HasValue && Flags.Add(BarStockInviteClosed);

        private void AddBarStockInviteSchedule(List<ScheduleEntry> entries)
        {
            if (BarStockInviteDay is not int day || !City.HasPlace(BarPlaces[0])) return;
            var bar = City.GetPlace(BarPlaces[0]);
            entries.Add(new ScheduleEntry
            {
                Kind = BarStockInviteKind, DestinationId = bar.Id, Day = DescribeDay(day), HasTime = true,
                Minute = day * 1440L + BarStockInviteStart, TimeText = ClockText(BarStockInviteStart) + "–" + ClockText(BarStockInviteEnd),
                Text = $"{bar.Name} · 找吧台聊聊云帆",
                TextTemplate = $"{bar.Name} · 找吧台聊聊云帆"
            });
        }

        public bool HasBarStockConversation(string personId) => personId != null && !IsGameOver && CurrentPlace?.Id == BarPlaces[0]
            && BarStockInviteDay == Clock.Today.TotalDays && Clock.MinuteOfDay >= BarStockInviteStart
            && personId == BartenderAt(CurrentPlace)?.PersonId;

        public string HearBarStockLead(string personId, Func<string, string> emphasize = null)
        {
            if (!HasBarStockConversation(personId) || !CitySamePlace(personId)) return null;
            string reply = ExchangeMarketTalk(personId, workplaceHint: CurrentPlace, emphasize: emphasize, stockFocus: OpeningStoryStockId);
            Flags.Add(BarStockInviteClosed);
            return reply;
        }

        public string BarTreatBlocker(Place bar, string personId)
        {
            var person = CityPersonState(personId);
            if (CurrentPlace != bar || person?.LocationPlaceId != bar?.Id || person?.Route != null
                || person?.Task != CityPersonTask.Leisure || person.LeisureNextMove <= Clock.Now.TotalMinutes
                || !BarPatrons(bar).Any(p => p.PersonId == personId)) return "对方已离开";
            if (_barTreated.TryGetValue(personId, out int night) && night == BarNight) return "今晚已请过";
            return Ledger.CanAfford(BarTreatPrice) ? null : "现金不足";
        }

        public bool TreatBarPatron(Place bar, string personId, out string reply, out double relationGain)
        {
            reply = null;
            relationGain = 0;
            if (BarTreatBlocker(bar, personId) is string why) return Fail(why);
            if (!Ledger.TryDebit(Clock.Today, "酒吧请客", BarTreatPrice, CityPerson(personId)?.Name)) return Fail("现金不足");
            _barTreated[personId] = BarNight;
            double before = RelationPoints(personId);
            if (!HasGreeted(personId)) Meet(personId, 0);
            AddSocialRelation(personId, BarTreatRelation);
            _lifeContact[personId] = Clock.Now.TotalMinutes;
            relationGain = RelationPoints(personId) - before;
            reply = BarThanks[Random.Next(0, BarThanks.Length)];
            return true;
        }

        public static bool IsBarWalkIn(CityActivity activity) =>
            IsBarVisit(activity) && activity.SourceId?.StartsWith(BarWalkInSource, StringComparison.Ordinal) == true;

        public string BarOrderBlocker(CityActivityDefinition def, int choice)
        {
            if (CurrentPlace?.Business != "venue_bar" || !IsBarDrinkService(def)) return "到酒吧后才能点单";
            if (IsBarWalkIn(PendingVenueActivity(CurrentPlace))) return "正在走向吧台";
            var current = RunningCityActivity;
            return VenueServiceBlocker(def.Id, choice, walkInCompanions: Array.Empty<string>(),
                afterBarDrink: IsBarWalkIn(current) ? current : null);
        }

        public bool OrderBarDrink(CityActivityDefinition def, int choice)
        {
            if (BarOrderBlocker(def, choice) is string blocker) return Fail(blocker);
            var earlier = RunningCityActivity;
            if (IsBarWalkIn(earlier) && !FinishBarDrink()) return false;
            return SelectVenueService(def.Id, choice, walkInCompanions: Array.Empty<string>(), barWalkIn: true);
        }

        public bool FinishBarDrink()
        {
            var drink = RunningCityActivity;
            if (!IsBarWalkIn(drink) || CurrentPlace?.Id != drink.VenueId) return false;
            if (!SettleManualActivity(drink, drink.Duration, CityActivityPhase.Completed, CityActivityService(drink).EndText))
                return false;
            return drink.State == CityActivityPhase.Completed;
        }

        private void ApplyBarBuzz(int alcohol, long now)
        {
            if (alcohol <= 0) return;
            _barBuzzUntil = Math.Max(_barBuzzUntil, now + (alcohol == 2 ? 270 : 180));
            ApplyBarDrivingRestriction();
        }

        private void ApplyBarDrivingRestriction()
        {
            if (BarVehicleBlocker(Vehicle) == null) return;
            Vehicle = VehicleKind.Walk;
            Trip?.ChangeVehicle(Vehicles.Walk);
            ApplyCargoLimit();
        }

        private void SaveBar(SaveData d)
        {
            d.barBuzzUntil = _barBuzzUntil;
            d.barStockInviteDayNumber = _barStockInviteDayNumber;
            d.barTreats = _barTreated.Where(p => p.Value == BarNight)
                .Select(p => new BarTreatRecord { personId = p.Key, night = p.Value }).ToArray();
        }

        private void LoadBar(SaveData d)
        {
            _barBuzzUntil = d.barBuzzUntil;
            _barStockInviteDayNumber = d.barStockInviteDayNumber;
            _barSeating.Clear();
            _barTreated.Clear();
            foreach (var record in d.barTreats ?? Array.Empty<BarTreatRecord>())
                if (record != null && !string.IsNullOrEmpty(record.personId)) _barTreated[record.personId] = record.night;
            ApplyBarDrivingRestriction();
        }
    }
}
