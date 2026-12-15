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

    [Serializable] public sealed class BarPatronBuzzRecord
    {
        public string personId;
        public long until;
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
        private readonly Dictionary<string, long> _barPatronBuzzUntil = new Dictionary<string, long>();
        private long _lastEveningBarPulse = -1;
        public const int BarPeakStartMinute = 20 * 60, BarPeakEndMinute = 30;
        private long _barBuzzUntil;
        private int _barStockQuestEarliestDay;
        private int _barStockInviteDayNumber;
        private readonly HashSet<int> _missedBarStockInviteDays = new HashSet<int>();
        private string _barStockInvitePersonId;
        public const string BarStockInviteKind = "bar_stock_invite";
        private const string LegacyBarStockInviteClosed = "tutorial:bar-stock:closed";
        private CityPersonDefinition BarStockInviter => CityPerson(_barStockInvitePersonId) ?? CityPerson(CityLifeCatalog.BankTellerId);
        private const string BarWalkInSource = "walk-in:bar:";
        private const int BarTreatYuan = 28, BarTreatRelation = 3;
        private static readonly string[] BarThanks = { "谢谢你的酒。", "难得有人请我，下一杯我来。", "这杯我收下了，谢谢你。" };
        public static Money BarTreatPrice => Money.FromYuan(BarTreatYuan);
        public int BarNight => Clock.Today.TotalDays - (Clock.MinuteOfDay < 18 * 60 ? 1 : 0);
        public bool BarBuzzed => Clock.Now.TotalMinutes < _barBuzzUntil;
        public bool PersonBarBuzzed(string personId) => !string.IsNullOrEmpty(personId)
            && _barPatronBuzzUntil.TryGetValue(personId, out long until) && Clock.Now.TotalMinutes < until;
        public string BarVehicleBlocker(VehicleKind kind) => BarBuzzed && kind is VehicleKind.EBike or VehicleKind.Tricycle or VehicleKind.Car
            ? "微醺了，换个方式回家" : null;

        public IReadOnlyList<BarPatron> BarPatrons(Place bar)
        {
            if (bar?.Business != "venue_bar") return Array.Empty<BarPatron>();
            if (!_barSeating.TryGetValue(bar.Id, out var state)) _barSeating.Add(bar.Id, state = new BarSeating());
            long now = Clock.Now.TotalMinutes;
            if (state.At == now) return state.Seated;
            state.At = now;
            var eligible = PeopleInPlace(bar.Id).Where(p => BarVisitorExpectedAt(p, bar.Id, now))
                .ToDictionary(p => p.PersonId);
            foreach (string old in state.Arrivals.Keys.Where(id => !eligible.ContainsKey(id)).ToArray())
                state.Arrivals.Remove(old);
            foreach (string id in eligible.Keys)
                if (!state.Arrivals.ContainsKey(id)) state.Arrivals.Add(id, now);
            var seated = state.Seated.Where(p => eligible.ContainsKey(p.PersonId))
                .Select(p => new BarPatron(p.PersonId, p.Seat, p.Arrived, eligible[p.PersonId].LeisureNextMove)).ToList();
            foreach (var arrival in state.Arrivals.OrderBy(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal))
            {
                if (seated.Count == LeisureRoomLayout.BarStoolCount - 1) break;
                if (seated.Any(p => p.PersonId == arrival.Key)) continue;
                var available = Enumerable.Range(0, LeisureRoomLayout.BarStoolCount)
                    .Where(index => index != LeisureRoomLayout.BarPlayerSeat && seated.All(p => p.Seat != index)).ToArray();
                int seat = available[(int)(((long)ConversationSeed(arrival.Key) + Clock.Today.TotalDays) % available.Length)];
                seated.Add(new BarPatron(arrival.Key, seat, arrival.Value, eligible[arrival.Key].LeisureNextMove));
            }
            state.Seated = Array.AsReadOnly(seated.OrderBy(p => (p.Seat + 2) % LeisureRoomLayout.BarStoolCount).ToArray());
            return state.Seated;
        }

        private void TickBarSeating()
        {
            if (Clock.MinuteOfDay is >= 360 and < 1080) return;
            long now = Clock.Now.TotalMinutes;
            long pulse = now / 6;
            bool planVisitors = !IsGameOver && pulse != _lastEveningBarPulse;
            _lastEveningBarPulse = pulse;
            foreach (string id in BarPlaces)
            {
                if (!City.HasPlace(id)) continue;
                var bar = City.GetPlace(id);
                if (planVisitors) PlanEveningBarVisit(bar, now);
                BarPatrons(bar);
            }
        }

        private void PlanEveningBarVisit(Place bar, long now)
        {
            if (bar.Business != "venue_bar" || DistrictAccessBlocker(bar) != null || !IsPlaceOpen(bar)) return;
            CityVenueHours(bar, out int open, out int close);
            if (VenueOperation(bar.Id) is VenueBusiness business)
                (open, close) = (business.Open, business.Close);
            int minute = Clock.MinuteOfDay;
            if (!CityWithinHours(minute, open, close)) return;
            int remaining = open == close ? GameTimestamp.MinutesPerDay :
                (close - minute + GameTimestamp.MinutesPerDay) % GameTimestamp.MinutesPerDay;
            const int minimumStay = 30;
            if (remaining <= minimumStay) return;

            int night = Math.Max(0, BarNight);
            bool busyNight = new GameDate(night).Weekday is GameWeekday.Friday or GameWeekday.Saturday or GameWeekday.Sunday;
            bool peak = minute >= BarPeakStartMinute || minute < BarPeakEndMinute;
            int seats = LeisureRoomLayout.BarStoolCount - 1;
            int desired = Math.Min(seats, remaining <= 65 ? 1 : peak ? (busyNight ? 4 : 3) : 2);
            int comingOrSeated = 0, staying = 0;
            foreach (var person in _cityTickPeople)
            {
                if (!BarVisitorExpectedAt(person, bar.Id, now)) continue;
                comingOrSeated++;
                if (person.LeisureNextMove > now + 32) staying++;
            }
            // Send a replacement a little before another guest leaves. Only actual arrivals can take a stool.
            if (staying >= desired || comingOrSeated >= seats + 1) return;

            long closing = now + remaining;
            var entrance = StandOf(bar);
            string branchTonight = bar.Id + ":" + night + ":";
            // Leave room for new faces while giving one old friend a chance to show up.
            bool welcomeFriend = !BarPatrons(bar).Any(p => SharedMemory(p.PersonId) != null);
            var candidates = _cityTickPeople
                .Where(person => person.Route == null && string.IsNullOrEmpty(person.ActivityId) && string.IsNullOrEmpty(person.VisitId)
                    && (person.Task is CityPersonTask.Home or CityPersonTask.Leisure) && person.LocationPlaceId != bar.Id
                    && person.WorkPlaceId != bar.Id && person.LastEveningBarNightPlusOne != night + 1
                    && person.PersonId != CityLifeCatalog.InvitationTestPersonId && !_cityTickCandidates.ContainsKey(person.PersonId)
                    && (person.LeisureTargetId == null || person.LeisureNextMove <= now) && Workshop.Usable(person.PersonId))
                .Select(person =>
                {
                    int seed = ConversationSeed(branchTonight + person.PersonId);
                    bool regular = CityPerson(person.PersonId)?.LeisurePlaces?.Contains(bar.Id) == true;
                    double distance = DistanceCity(new MapPoint(person.X, person.Y), entrance);
                    bool friend = welcomeFriend && SharedMemory(person.PersonId) != null;
                    return (Person: person, Seed: seed, Score: distance + seed % 19 - (regular ? 12 : 0) - (friend ? 32 : 0));
                })
                .OrderBy(candidate => candidate.Score).ThenBy(candidate => candidate.Person.PersonId, StringComparer.Ordinal);
            foreach (var (person, seed, _) in candidates.Take(32))
            {
                var route = PlanCityRoute(person, bar.Id, now);
                if (route == null || route.ArriveMinute - now > 50 || route.ArriveMinute + minimumStay > closing) continue;
                long leaves = Math.Min(closing, route.ArriveMinute + 100 + seed % 71);
                long availableAfter = leaves + 30;
                if (_cityTickJobs.TryGetValue(person.PersonId, out var job)
                    ? EmployeeShiftOverlaps(job.Person, now, availableAfter)
                    : AuthoredCityWorkOverlaps(person, now, availableAfter)) continue;
                if (_cityActivities.Any(activity => activity.Active && activity.ScheduledStart < availableAfter
                    && activity.Participants.Any(participant => participant.PersonId == person.PersonId))) continue;
                if (person.PersonId == BarStockInviter?.Id && BarInviteHoursNow(out _)) continue;

                person.LastEveningBarNightPlusOne = night + 1;
                person.LeisureTargetId = bar.Id;
                person.LeisureNextMove = leaves;
                person.LocationPlaceId = null;
                person.Route = route;
                person.Task = CityPersonTask.Travelling;
                person.TaskLabel = route.Transport == VehicleKind.Taxi ? "搭乘出租车出行（个人支付）" : "步行前往";
                return;
            }
        }

        private static bool BarVisitorExpectedAt(CityPersonState person, string barId, long now) =>
            person.LeisureTargetId == barId && person.LeisureNextMove > now
            && string.IsNullOrEmpty(person.ActivityId) && string.IsNullOrEmpty(person.VisitId)
            && (person.Route == null ? person.LocationPlaceId == barId && person.Task == CityPersonTask.Leisure
                : person.Route.TargetPlaceId == barId && person.Route.ArriveMinute < person.LeisureNextMove);

        public long? NextBarPatronArrival(Place bar)
        {
            if (bar?.Business != "venue_bar" || !IsPlaceOpen(bar)) return null;
            long now = Clock.Now.TotalMinutes;
            long? arrival = null;
            foreach (var person in _cityPeople.Values)
                if (person.Route is CityRoute route && route.ArriveMinute >= now
                    && BarVisitorExpectedAt(person, bar.Id, now)
                    && (!arrival.HasValue || route.ArriveMinute < arrival.Value))
                    arrival = route.ArriveMinute;
            return arrival;
        }

        private Place BarStockVenue => City.HasPlace(BarPlaces[0]) ? City.GetPlace(BarPlaces[0]) : null;
        private (int Open, int End) BarStockInviteHours
        {
            get
            {
                CityVenueHours(BarStockVenue, out int open, out int close);
                // Closing is measured from the start date of the appointment.
                return (open, close > open ? close : close + GameTimestamp.MinutesPerDay);
            }
        }

        public FormattableString BarStockInviteHoursCopy
        {
            get
            {
                var (open, end) = BarStockInviteHours;
                string start = ClockText(open), close = ClockText(end % GameTimestamp.MinutesPerDay);
                if (end >= GameTimestamp.MinutesPerDay) return $"{start}–次日 {close}";
                return $"{start}–{close}";
            }
        }

        internal bool SkipBarStockQuest => BarStockVenue?.Business != "venue_bar" || QuestCompleted("second_shop")
            || Flags.Contains(LegacyBarStockInviteClosed)
            || QuestCompleted(BankLessonId) && !QuestLessonRead(BankLessonId);

        private void PrepareBarStockQuest()
        {
            _barStockQuestEarliestDay = Clock.Today.TotalDays + 1;
            _barStockInviteDayNumber = _barStockQuestEarliestDay + 1;
            _barStockInvitePersonId = BankTellerOnDuty(CurrentPlace)?.PersonId;
        }

        public bool RebookBarStockInvite()
        {
            if (IsGameOver || !BarStockInviteMissed || BookedBarStockInviteDay is not int missedDay) return false;
            _missedBarStockInviteDays.Add(missedDay);
            int day = NextBarStockInviteDay;
            _barStockInviteDayNumber = day + 1;
            SayFormatted($"已加入日程 · {new GameDate(day)} {BarStockInviteHoursCopy} · {BarStockVenue.Name}。");
            return true;
        }

        private int NextBarStockInviteDay => Math.Max(_barStockQuestEarliestDay,
            Clock.Today.TotalDays + (Clock.MinuteOfDay < BarStockInviteHours.End ? 0 : 1));

        private int? BookedBarStockInviteDay => !QuestCompleted(BarStockInviteKind) && !SkipBarStockQuest
            && QuestLessonRead(BankLessonId) && OpeningQuestTimeReached(_barStockQuestEarliestDay) && _barStockInviteDayNumber > 0
                ? Math.Max(_barStockInviteDayNumber - 1, _barStockQuestEarliestDay) : (int?)null;

        public bool BarStockInviteMissed => BookedBarStockInviteDay is int day
            && Clock.Now.TotalMinutes >= (long)day * GameTimestamp.MinutesPerDay + BarStockInviteHours.End;

        private int? BarStockInviteDay => BarStockInviteMissed ? null : BookedBarStockInviteDay;

        internal QuestDef BarStockQuestCopy(QuestDef source, Func<string, object[], string> text)
        {
            string Text(string input, params object[] args) => text(input, args);
            var quest = source.Copy();
            quest.GuideDestination = BarStockVenue;
            quest.Short = BarStockInviteMissed ? Text("已错过这次酒吧邀约，可重新预约。")
                : Text("{0}约你去酒吧。和邻座聊聊，或玩一局杯垫。", Text(BarStockInviter?.Name ?? "银行柜员"));
            if (BarStockInviteDay is int day)
            {
                var date = new GameDate(day);
                var hours = BarStockInviteHoursCopy;
                quest.Progress = _ => Text("{0}月{1}日 · {2}", date.Month, date.Day, Text(hours.Format, hours.GetArguments()));
            }
            return quest;
        }

        private void AddBarStockInviteSchedule(List<ScheduleEntry> entries)
        {
            if (BarStockInviteDay is not int day || BarStockVenue is not Place bar) return;
            var inviter = BarStockInviter?.Name ?? "银行柜员";
            FormattableString description = $"{bar.Name} · {inviter}的邀约，和邻座认识一下";
            entries.Add(BarStockScheduleEntry(day, bar, description));
        }

        public IEnumerable<ScheduleEntry> MissedBarStockInvites(int firstDay, int untilDay)
        {
            if (BarStockVenue is not Place bar) yield break;
            IEnumerable<int> days = _missedBarStockInviteDays;
            if (BarStockInviteMissed && BookedBarStockInviteDay is int latestMissed) days = days.Append(latestMissed);
            foreach (int day in days.Where(day => day >= firstDay && day < untilDay))
                yield return BarStockScheduleEntry(day, bar, $"{bar.Name} · {"已错过"}");
        }

        private ScheduleEntry BarStockScheduleEntry(int day, Place bar, FormattableString description)
        {
            var hours = BarStockInviteHoursCopy;
            return new ScheduleEntry
            {
                Kind = BarStockInviteKind, DestinationId = bar.Id, Day = DescribeDay(day), HasTime = true,
                Minute = (long)day * GameTimestamp.MinutesPerDay + BarStockInviteHours.Open,
                TimeText = hours.ToString(), TimeTemplate = hours,
                Text = description.ToString(), TextTemplate = description
            };
        }

        public bool BarInviteInProgress => CurrentPlace?.Id == BarPlaces[0] && BarInviteHoursNow(out _);

        private bool BarInviteHoursNow(out long closingTime)
        {
            closingTime = 0;
            if (IsGameOver || BarStockInviteDay is not int day) return false;
            var (open, closing) = BarStockInviteHours;
            long startOfDay = (long)day * GameTimestamp.MinutesPerDay;
            closingTime = startOfDay + closing;
            return Clock.Now.TotalMinutes >= startOfDay + open;
        }

        private string BarInviterOuting(CityPersonState person, long now)
        {
            string inviter = string.IsNullOrEmpty(_barStockInvitePersonId) ? CityLifeCatalog.BankTellerId : _barStockInvitePersonId;
            if (person.PersonId != inviter
                || !BarInviteHoursNow(out long closingTime) || BarStockVenue is not Place bar) return null;
            if (person.LeisureTargetId == bar.Id && person.LeisureNextMove == closingTime) return bar.Id;
            if (!IsPlaceOpen(bar)) return null;
            long travel = EstimateCityCommute(person, bar.Id, now);
            if (travel < 0 || now + travel >= closingTime) return null;
            person.LeisureTargetId = bar.Id;
            person.LeisureNextMove = closingTime;
            return bar.Id;
        }

        private bool AtBarTableWith(string personId)
        {
            var visit = RunningCityActivity;
            return CurrentPlace?.Business == "venue_bar" && IsBarVisit(visit) && visit.VenueId == CurrentPlace.Id
                && visit.Participants.Any(p => p.PersonId == personId && p.Phase == CityParticipantPhase.Participating)
                && CitySamePlace(personId);
        }

        public string BarTreatBlocker(Place bar, string personId)
        {
            var person = CityPersonState(personId);
            if (IsGameOver || bar?.Business != "venue_bar" || CurrentPlace != bar || person?.LocationPlaceId != bar.Id
                || person.Route != null) return "对方已离开";
            if (!AtBarTableWith(personId) && (person.Task != CityPersonTask.Leisure
                || person.LeisureNextMove <= Clock.Now.TotalMinutes || !BarPatrons(bar).Any(p => p.PersonId == personId)))
                return "对方已离开";
            if (BarPatronTreatedTonight(personId)) return "今晚已请过";
            return Ledger.CanAfford(BarTreatPrice) ? null : "现金不足";
        }

        private bool BarPatronTreatedTonight(string personId) =>
            _barTreated.TryGetValue(personId, out int night) && night == BarNight;

        public bool TreatBarPatron(Place bar, string personId, out string reply, out double relationGain)
        {
            reply = null;
            relationGain = 0;
            if (BarTreatBlocker(bar, personId) is string why) return Fail(why);
            if (!Ledger.TryDebit(Clock.Today, "酒吧请客", BarTreatPrice, CityPerson(personId)?.Name)) return Fail("现金不足");
            _barTreated[personId] = BarNight;
            ApplyPersonBarBuzz(personId, 1, Clock.Now.TotalMinutes);
            double before = RelationPoints(personId);
            if (!HasGreeted(personId)) Meet(personId, 0);
            AddSocialRelation(personId, BarTreatRelation);
            _lifeContact[personId] = Clock.Now.TotalMinutes;
            RememberSocial(personId, "在酒吧请他喝了一杯。");
            relationGain = RelationPoints(personId) - before;
            reply = BarThanks[Random.Next(0, BarThanks.Length)];
            CheckBarIntroduction(personId);
            return true;
        }

        private void CheckBarIntroduction(string personId)
        {
            if (BarInviteInProgress && BarPatrons(CurrentPlace).Any(p => p.PersonId == personId)
                && CompleteQuest(Quests.Get(BarStockInviteKind))) RefreshQuestProgress();
        }

        public static bool IsBarWalkIn(CityActivity activity) =>
            IsBarVisit(activity) && activity.SourceId?.StartsWith(BarWalkInSource, StringComparison.Ordinal) == true;

        public string BarOrderBlocker(CityActivityDefinition def, int choice)
        {
            if (CurrentPlace?.Business != "venue_bar" || !IsBarDrinkService(def)) return "到酒吧后才能点单";
            if (def.EventOnly) return "这款饮品已停止供应。";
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
            _barBuzzUntil = Math.Max(_barBuzzUntil, now + BarBuzzMinutes(alcohol));
            ApplyBarDrivingRestriction();
        }

        private static int BarBuzzMinutes(int alcohol) => alcohol == 2 ? 270 : 180;

        private void ApplyPersonBarBuzz(string personId, int alcohol, long now)
        {
            if (alcohol <= 0 || string.IsNullOrEmpty(personId)) return;
            _barPatronBuzzUntil.TryGetValue(personId, out long until);
            _barPatronBuzzUntil[personId] = Math.Max(until, now + BarBuzzMinutes(alcohol));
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
            d.barStockQuestEarliestDay = _barStockQuestEarliestDay;
            d.barStockInviteDayNumber = _barStockInviteDayNumber;
            d.missedBarStockInviteDays = _missedBarStockInviteDays.OrderBy(day => day).ToArray();
            d.barStockInvitePersonId = _barStockInvitePersonId;
            d.barTreats = _barTreated.Where(p => p.Value == BarNight)
                .Select(p => new BarTreatRecord { personId = p.Key, night = p.Value }).ToArray();
            d.barPatronBuzz = _barPatronBuzzUntil.Where(p => p.Value > Clock.Now.TotalMinutes)
                .Select(p => new BarPatronBuzzRecord { personId = p.Key, until = p.Value }).ToArray();
        }

        private void LoadBar(SaveData d)
        {
            _barBuzzUntil = d.barBuzzUntil;
            _barStockQuestEarliestDay = d.barStockQuestEarliestDay;
            if (_barStockQuestEarliestDay == 0 && QuestLessonRead(BankLessonId))
            {
                var lessonReward = Ledger.Entries.LastOrDefault(entry => entry.SourceEventId == Quests.CashRewardSource(BankLessonId));
                _barStockQuestEarliestDay = lessonReward.SourceEventId == null ? Clock.Today.TotalDays : lessonReward.Date.TotalDays + 1;
            }
            _barStockInviteDayNumber = d.barStockInviteDayNumber;
            // Older saves could leave the first invitation awaiting confirmation.
            if (_barStockInviteDayNumber <= 0 && QuestLessonRead(BankLessonId)
                && !QuestCompleted(BarStockInviteKind) && !SkipBarStockQuest)
                _barStockInviteDayNumber = NextBarStockInviteDay + 1;
            _missedBarStockInviteDays.Clear();
            _missedBarStockInviteDays.UnionWith(d.missedBarStockInviteDays ?? Array.Empty<int>());
            _barStockInvitePersonId = d.barStockInvitePersonId;
            _barSeating.Clear();
            _lastEveningBarPulse = -1;
            _barTreated.Clear();
            foreach (var record in d.barTreats ?? Array.Empty<BarTreatRecord>())
                if (record != null && !string.IsNullOrEmpty(record.personId)) _barTreated[record.personId] = record.night;
            _barPatronBuzzUntil.Clear();
            foreach (var record in d.barPatronBuzz ?? Array.Empty<BarPatronBuzzRecord>())
                if (record != null && !string.IsNullOrEmpty(record.personId) && record.until > Clock.Now.TotalMinutes)
                    _barPatronBuzzUntil[record.personId] = record.until;
            ApplyBarDrivingRestriction();
        }
    }
}
