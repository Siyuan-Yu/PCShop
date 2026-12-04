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
        private int _barStockQuestEarliestDay;
        private int _barStockInviteDayNumber;
        private readonly HashSet<int> _missedBarStockInviteDays = new HashSet<int>();
        private string _barStockInvitePersonId;
        public const string BarStockInviteKind = "bar_stock_invite";
        private const string BarStockInviteAccepted = "tutorial:bar-stock:accepted";
        private const string LegacyBarStockInviteClosed = "tutorial:bar-stock:closed";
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

        private Place BarStockVenue => City.HasPlace(BarPlaces[0]) ? City.GetPlace(BarPlaces[0]) : null;
        internal bool SkipBarStockQuest => BarStockVenue?.Business != "venue_bar" || QuestCompleted("second_shop")
            || Flags.Contains(LegacyBarStockInviteClosed)
            || QuestCompleted(BankLessonId) && !QuestLessonRead(BankLessonId);

        private void PrepareBarStockQuest()
        {
            _barStockQuestEarliestDay = Clock.Today.TotalDays + 1;
            _barStockInvitePersonId = BankTellerOnDuty(CurrentPlace)?.PersonId;
        }

        public bool CanAcceptBarStockInvite => !QuestCompleted(BarStockInviteKind) && !SkipBarStockQuest
            && QuestLessonRead(BankLessonId) && (BookedBarStockInviteDay == null || BarStockInviteMissed)
            && OpeningQuestTimeReached(_barStockQuestEarliestDay) && QuestStageReady(Quests.Get(BarStockInviteKind));

        public bool AcceptBarStockInvite()
        {
            if (!CanAcceptBarStockInvite) return false;
            if (BarStockInviteMissed && BookedBarStockInviteDay is int missedDay)
                _missedBarStockInviteDays.Add(missedDay);
            int day = NextBarStockInviteDay;
            _barStockInviteDayNumber = day + 1;
            Flags.Add(BarStockInviteAccepted);
            SayFormatted($"已加入日程 · {new GameDate(day)} {BarStockInviteHours} · {BarStockVenue.Name}。");
            return true;
        }

        private int NextBarStockInviteDay => Math.Max(_barStockQuestEarliestDay,
            Clock.Today.TotalDays + (Clock.MinuteOfDay < BarStockInviteEnd ? 0 : 1));

        private int? BookedBarStockInviteDay => !QuestCompleted(BarStockInviteKind) && !SkipBarStockQuest
            && QuestLessonRead(BankLessonId) && Flags.Contains(BarStockInviteAccepted) && _barStockInviteDayNumber > 0
                ? Math.Max(_barStockInviteDayNumber - 1, _barStockQuestEarliestDay) : (int?)null;

        public bool BarStockInviteMissed => BookedBarStockInviteDay is int day
            && Clock.Now.TotalMinutes >= (long)day * GameTimestamp.MinutesPerDay + BarStockInviteEnd;

        private int? BarStockInviteDay => BarStockInviteMissed ? null : BookedBarStockInviteDay;

        internal QuestDef BarStockQuestCopy(QuestDef source, Func<string, object[], string> text)
        {
            string Text(string input, params object[] args) => text(input, args);
            var quest = source.Copy();
            quest.GuideDestination = BarStockVenue;
            int? scheduledDay = BarStockInviteDay;
            quest.Short = scheduledDay.HasValue
                ? Text("到街坊酒吧找吧台店员，选择「交流物价」。")
                : BarStockInviteMissed ? Text("已错过这次酒吧邀约，可重新预约。")
                : Text("{0}邀你去街坊酒吧聊云帆。", Text(BarStockInviter?.Name ?? "银行柜员"));
            int day = scheduledDay ?? NextBarStockInviteDay;
            var date = new GameDate(day);
            quest.Progress = _ => Text("{0}月{1}日 · {2}", date.Month, date.Day, BarStockInviteHours);
            return quest;
        }

        private void AddBarStockInviteSchedule(List<ScheduleEntry> entries)
        {
            if (BarStockInviteDay is not int day || BarStockVenue is not Place bar) return;
            var inviter = BarStockInviter?.Name ?? "银行柜员";
            FormattableString description = $"{bar.Name} · {inviter}的邀约，找吧台聊云帆";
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

        private ScheduleEntry BarStockScheduleEntry(int day, Place bar, FormattableString description) => new ScheduleEntry
        {
            Kind = BarStockInviteKind, DestinationId = bar.Id, Day = DescribeDay(day), HasTime = true,
            Minute = (long)day * GameTimestamp.MinutesPerDay + BarStockInviteStart, TimeText = BarStockInviteHours,
            Text = description.ToString(), TextTemplate = description
        };

        public bool HasBarStockConversation(string personId) => personId != null && !IsGameOver && CurrentPlace?.Id == BarPlaces[0]
            && BarStockInviteDay == Clock.Today.TotalDays && Clock.MinuteOfDay >= BarStockInviteStart
            && personId == BartenderAt(CurrentPlace)?.PersonId;

        public string HearBarStockLead(string personId, Func<string, string> emphasize = null)
        {
            if (!HasBarStockConversation(personId) || !CitySamePlace(personId)) return null;
            string reply = ExchangeMarketTalk(personId, workplaceHint: CurrentPlace, emphasize: emphasize, stockFocus: OpeningStoryStockId);
            CompleteQuest(Quests.Get(BarStockInviteKind));
            RefreshQuestProgress();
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
            d.barStockQuestEarliestDay = _barStockQuestEarliestDay;
            d.barStockInviteDayNumber = _barStockInviteDayNumber;
            d.missedBarStockInviteDays = _missedBarStockInviteDays.OrderBy(day => day).ToArray();
            d.barStockInvitePersonId = _barStockInvitePersonId;
            d.barTreats = _barTreated.Where(p => p.Value == BarNight)
                .Select(p => new BarTreatRecord { personId = p.Key, night = p.Value }).ToArray();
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
            _missedBarStockInviteDays.Clear();
            _missedBarStockInviteDays.UnionWith(d.missedBarStockInviteDays ?? Array.Empty<int>());
            _barStockInvitePersonId = d.barStockInvitePersonId;
            _barSeating.Clear();
            _barTreated.Clear();
            foreach (var record in d.barTreats ?? Array.Empty<BarTreatRecord>())
                if (record != null && !string.IsNullOrEmpty(record.personId)) _barTreated[record.personId] = record.night;
            ApplyBarDrivingRestriction();
        }
    }
}
