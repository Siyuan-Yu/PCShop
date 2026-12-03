using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Time;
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
        private string _barStockInvitePersonId;
        private long _barStockInviteCheckedMinute = -1;
        public const string BarStockInviteKind = "bar_stock_invite";
        private const string BarStockInviteAccepted = "tutorial:bar-stock:accepted";
        private const string BarStockInviteClosed = "tutorial:bar-stock:closed";
        private const string BarStockBartenderId = "life_bartender";
        private const int BarStockInviteStart = 19 * 60, BarStockInviteEnd = 22 * 60;
        private static string BarStockInviteHours => ClockText(BarStockInviteStart) + "–" + ClockText(BarStockInviteEnd);
        private CityPersonDefinition BarStockInviter => CityPerson(_barStockInvitePersonId) ?? CityPerson(CityLifeCatalog.BankTellerId);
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
            if (Clock.MinuteOfDay is >= 360 and < 1080) return;
            foreach (string id in BarPlaces)
                if (City.HasPlace(id)) BarPatrons(City.GetPlace(id));
        }

        private bool TryOfferBarStockInvite()
        {
            long now = Clock.Now.TotalMinutes;
            if (!EventsEnabled || EventRaised == null || PendingEvent != null || CityIntent != null
                || Flags.Contains(BarStockInviteAccepted) || Flags.Contains(BarStockInviteClosed)
                || IncomingInvitations == InvitationMode.DoNotDisturb || !City.HasPlace(BarPlaces[0])
                || !QuestLessonRead(BankLessonId) || _barStockInviteCheckedMinute == now) return false;
            _barStockInviteCheckedMinute = now;
            // Older saves may have an automatically created date. Keep that date as a proposal.
            if (_barStockInviteDayNumber == 0 && (OperatingStorefrontCount >= 2
                || !ShopStaff(FirstStaffingShop, EmployeeRole.Cashier).Any())) return false;
            var bar = City.GetPlace(BarPlaces[0]);
            var inviter = BarStockInviter;
            var bartender = CityPerson(BarStockBartenderId);
            if (inviter == null || bartender == null || !LocalEventPlace(bar, CurrentEventDistrict())) return false;

            int day = Math.Max(_barStockInviteDayNumber - 1, NextBarStockInviteDay);
            FormattableString title = $"{inviter.Name}发来酒吧邀约";
            FormattableString body = $"{bar.Name}的{bartender.Name}最近听到几条云帆的消息。{new GameDate(day)} {BarStockInviteHours} 有空去吧台聊聊吗？";
            Raise(new EventDef
            {
                Id = BarStockInviteKind, Title = title.ToString(), TitleTemplate = title,
                Body = body.ToString(), BodyTemplate = body,
                Cg = new EventCgFrame("event_phone_message", personId: inviter.Id),
                Choices =
                {
                    Choose("答应，加入日程", s => s.AcceptBarStockInvite(day)),
                    Choose("婉拒邀约", s => { s.Flags.Add(BarStockInviteClosed); return null; })
                }
            }, Clock.Today);
            return PendingEvent?.Id == BarStockInviteKind;
        }

        private string AcceptBarStockInvite(int day)
        {
            _barStockInviteDayNumber = day + 1;
            Flags.Add(BarStockInviteAccepted);
            SayFormatted($"已加入日程 · {new GameDate(day)} {BarStockInviteHours} · {City.GetPlace(BarPlaces[0]).Name}。");
            return null;
        }

        private int NextBarStockInviteDay => Clock.Today.TotalDays + (Clock.MinuteOfDay < BarStockInviteEnd ? 0 : 1);
        private int? BarStockInviteDay
        {
            get
            {
                int day = _barStockInviteDayNumber - 1;
                return day >= NextBarStockInviteDay && Flags.Contains(BarStockInviteAccepted)
                    && !Flags.Contains(BarStockInviteClosed) ? day : null;
            }
        }

        public bool DeclineBarStockInvite() => !IsGameOver && BarStockInviteDay.HasValue && Flags.Add(BarStockInviteClosed);

        private void AddBarStockInviteSchedule(List<ScheduleEntry> entries)
        {
            if (BarStockInviteDay is not int day || !City.HasPlace(BarPlaces[0])) return;
            var bar = City.GetPlace(BarPlaces[0]);
            var inviter = BarStockInviter?.Name ?? "银行柜员";
            FormattableString description = $"{bar.Name} · {inviter}的邀约，找吧台聊云帆";
            entries.Add(new ScheduleEntry
            {
                Kind = BarStockInviteKind, DestinationId = bar.Id, Day = DescribeDay(day), HasTime = true,
                Minute = day * 1440L + BarStockInviteStart, TimeText = BarStockInviteHours,
                Text = description.ToString(), TextTemplate = description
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
            d.barStockInvitePersonId = _barStockInvitePersonId;
            d.barTreats = _barTreated.Where(p => p.Value == BarNight)
                .Select(p => new BarTreatRecord { personId = p.Key, night = p.Value }).ToArray();
        }

        private void LoadBar(SaveData d)
        {
            _barBuzzUntil = d.barBuzzUntil;
            _barStockInviteDayNumber = d.barStockInviteDayNumber;
            _barStockInvitePersonId = d.barStockInvitePersonId;
            _barSeating.Clear();
            _barTreated.Clear();
            foreach (var record in d.barTreats ?? Array.Empty<BarTreatRecord>())
                if (record != null && !string.IsNullOrEmpty(record.personId)) _barTreated[record.personId] = record.night;
            ApplyBarDrivingRestriction();
        }
    }
}
