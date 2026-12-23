using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    [Serializable]
    public sealed class RaceInvitation
    {
        public string PersonId, TrackId;
        public int Day;
        public RaceInvitation Copy() => (RaceInvitation)MemberwiseClone();
    }

    [Serializable]
    public sealed class RaceRegistration
    {
        public string TrackId;
        public int Day;
        public bool Started;
        public RaceMeeting Organized;
        public int StartMinute;
        public long StartAt => Day * 1440L + StartMinute;
        public RaceRegistration Copy() => (RaceRegistration)MemberwiseClone();
    }

    [Serializable]
    public sealed class RaceOpponentResult
    {
        public string PersonId, TrackId, Vehicle;
        public int Day, Place, Competitors;
        public double Seconds;
        public RaceOpponentResult Copy() => (RaceOpponentResult)MemberwiseClone();
    }

    public sealed class RaceOpponent
    {
        public string PersonId;
        public MotorModel Motor;
        public double Pace;
    }

    public sealed class RaceStanding
    {
        public string PersonId, Name, Vehicle;
        public int Place;
        public double Seconds;
        public bool Player, Invited;
    }

    [Serializable]
    public sealed class RaceRelationshipChange
    {
        public string PersonId, Name;
        public int Before, After;
        public bool Invited;
        internal RaceRelationshipChange Copy() => (RaceRelationshipChange)MemberwiseClone();
    }

    public sealed class RaceSettlement
    {
        public string Track, Vehicle, Extra, EventTitle;
        public FormattableString ExtraCopy;
        public string ExtraAfterCopy;
        public RaceMeeting Meeting;
        public bool Practice, Abandoned, PersonalBest;
        public int Position, Competitors, Collisions;
        public long Prize;
        public double Seconds, Penalty, Condition, Injury;
        public RaceStanding[] Standings = Array.Empty<RaceStanding>();
        public RaceRelationshipChange[] Relationships = Array.Empty<RaceRelationshipChange>();
    }

    public sealed partial class GameSession
    {
        private readonly List<RaceInvitation> _raceInvitations = new List<RaceInvitation>();
        private readonly List<RaceRegistration> _raceRegistrations = new List<RaceRegistration>();
        private readonly Dictionary<string, RaceOpponentResult> _lastRaceOpponentResults = new Dictionary<string, RaceOpponentResult>();
        public RaceSettlement LastRaceSettlement { get; private set; }

        public static IReadOnlyList<string> ClubRaceInvitees => CityLifeCatalog.RacingEnthusiasts.Concat(WorkshopContent.Active.ClubDrivers).ToArray();
        public static bool LikesRacing(string personId) => Array.IndexOf(CityLifeCatalog.RacingEnthusiasts, personId) >= 0
            || WorkshopContent.Active.ClubDrivers.Contains(personId);
        public IReadOnlyList<RaceInvitation> RaceInvitations => _raceInvitations.Where(i => i.Day >= Clock.Today.TotalDays)
            .OrderBy(i => i.Day).Select(i => i.Copy()).ToArray();

        private static long RaceDayStart(int day) => day * 1440L;
        private static long RaceDayEnd(int day) => RaceDayStart(day + 1);
        private RaceInvitation RaceInviteFor(string personId, int day) => _raceInvitations.Find(i => i.Day == day && i.PersonId == personId);

        private RaceRegistration FindRaceRegistration(string trackId, int day)
            => _raceRegistrations.Find(r => r.TrackId == trackId && r.Day == day);

        public RaceRegistration RaceRegistrationAt(string trackId, GameDate day)
            => FindRaceRegistration(trackId, day.TotalDays)?.Copy();

        public RaceOpponentResult LastRaceOpponentResult(string personId)
            => _lastRaceOpponentResults.TryGetValue(personId, out var result) ? result.Copy() : null;

        public RaceMeeting MeetingAt(string trackId, GameDate day)
        {
            if (SportSeason.RacingWeek(day)) return RaceMeeting.None;
            var booking = FindRaceRegistration(trackId, day.TotalDays);
            return booking != null && booking.Organized != RaceMeeting.None ? booking.Organized : RacingSchedule.On(day);
        }
        private bool OrganizedRaceOverlaps(long from, long until) => _raceRegistrations.Any(r =>
            !r.Started && r.Organized != RaceMeeting.None && from < r.StartAt + 60 && until > r.StartAt);
        public string OrganizeRaceBlocker(string trackId, GameDate day, int minute, RaceMeeting type)
        {
            if (RacingAccessBlocker is string locked) return locked;
            if (type != RaceMeeting.Small && type != RaceMeeting.Major) return "请选择小赛或大赛";
            if (SportSeason.RacingWeek(day)) return "锦标赛周不举办小赛或大赛";
            var track = RaceTracks.Get(trackId);
            if (track == null || !City.HasPlace(trackId) || DistrictAccessTier < track.Tier) return "赛场还未开放";
            if (RacingWins < track.RequiredWins) return $"本站需要累计 {track.RequiredWins} 胜";
            long start = RaceDayStart(day.TotalDays) + minute, end = start + 60;
            if (start < Clock.Now.TotalMinutes || minute < RacingSchedule.ReceptionOpenMinute || minute + 60 > RacingSchedule.ReceptionCloseMinute) return "请选择接待时间内尚未开始的一小时";
            if (FindRaceRegistration(trackId, day.TotalDays) != null) return "你在本站当天已有一场报名";
            if (OrganizedRaceOverlaps(start, end)) return "与已组织的比赛时间重叠";
            if (_cityActivities.Any(a => a.Active && (a.OccupiedUntil > a.ScheduledStart ? a.OccupiedFrom : a.ScheduledStart) < end
                && (a.OccupiedUntil > a.ScheduledStart ? a.OccupiedUntil : a.ScheduledStart + a.Duration) > start)) return "与已约活动时间重叠";
            if (Schedule().Any(e => e.HasTime && e.Minute >= start && e.Minute < end && e.Kind != "race_registration")) return "与已有日程时间重叠";
            return null;
        }
        public bool OrganizeRace(string trackId, GameDate day, int minute, RaceMeeting type)
        {
            if (OrganizeRaceBlocker(trackId, day, minute, type) is string why) return Fail(why);
            _raceRegistrations.Add(new RaceRegistration { TrackId = trackId, Day = day.TotalDays, StartMinute = minute, Organized = type });
            Say("比赛已加入日程，到场后选车参赛。");
            return true;
        }

        public string RaceRegistrationBlocker(string trackId, GameDate day)
        {
            if (RacingAccessBlocker is string accessBlocker) return accessBlocker;
            if (IsGameOver || Racing) return "请先结束当前比赛";
            var track = RaceTracks.Get(trackId);
            if (track == null || !City.HasPlace(trackId) || DistrictAccessTier < track.Tier) return "赛场还未开放";
            if (RacingWins < track.RequiredWins) return $"需要累计赢得 {track.RequiredWins} 场低级别比赛";
            if (MeetingAt(trackId, day) == RaceMeeting.None || day < Clock.Today)
                return "请选择尚未结束的正式场次";
            var existing = FindRaceRegistration(trackId, day.TotalDays);
            return existing == null ? null : existing.Started ? "已经参加本场比赛" : "已经报名本场比赛";
        }

        public bool RegisterForRace(string trackId, GameDate day)
        {
            string reason = RaceRegistrationBlocker(trackId, day);
            if (reason != null) return Fail(reason);
            _raceRegistrations.RemoveAll(r => r.Day < Clock.Today.TotalDays);
            _raceRegistrations.Add(new RaceRegistration { TrackId = trackId, Day = day.TotalDays });
            Say($"已报名{RaceTracks.Get(trackId).Name}的{RacingSchedule.Name(RacingSchedule.On(day))}，已加入日程。");
            return true;
        }

        public bool CanCancelRaceRegistration(string trackId, GameDate day)
        {
            if (Racing || day < Clock.Today) return false;
            var entry = FindRaceRegistration(trackId, day.TotalDays);
            return entry != null && !entry.Started
                && !_raceInvitations.Any(i => i.Day == entry.Day && i.TrackId == trackId);
        }

        public bool CancelRaceRegistration(string trackId, GameDate day) => CanCancelRaceRegistration(trackId, day)
            && _raceRegistrations.RemoveAll(r => r.TrackId == trackId && r.Day == day.TotalDays) > 0;

        private void RecordRaceRegistrationStart(string trackId)
        {
            int day = Clock.Today.TotalDays;
            var registration = FindRaceRegistration(trackId, day);
            if (registration == null)
            {
                _raceRegistrations.RemoveAll(r => r.Day < day);
                registration = new RaceRegistration { TrackId = trackId, Day = day };
                _raceRegistrations.Add(registration);
            }
            registration.Started = true;
        }

        private void RecordRaceOpponentResults(RaceTrack track, RaceStanding[] standings)
        {
            foreach (var entry in standings.Where(e => !e.Player && !string.IsNullOrEmpty(e.PersonId)))
                _lastRaceOpponentResults[entry.PersonId] = new RaceOpponentResult
                {
                    PersonId = entry.PersonId, TrackId = track.Id, Day = Clock.Today.TotalDays, Vehicle = entry.Vehicle,
                    Place = entry.Place, Competitors = standings.Length, Seconds = entry.Seconds
                };
        }

        public string RaceInviteBlocker(string personId, string trackId, GameDate day)
            => RaceInviteBlocker(personId, trackId, day, false);

        private string RaceInviteBlocker(string personId, string trackId, GameDate day, bool invitedByNpc)
        {
            if (RacingAccessBlocker is string accessBlocker) return accessBlocker;
            var track = RaceTracks.Get(trackId);
            var person = CityPersonState(personId);
            if (IsGameOver || Racing) return "请先结束当前比赛";
            if (person == null || !LikesRacing(personId)) return "对方平时不参加赛车";
            if (!invitedByNpc && CityInviteBlocker(personId) is string inviteBlocker) return inviteBlocker;
            if (track == null || !City.HasPlace(trackId) || DistrictAccessTier < track.Tier) return "赛场还未开放";
            if (RacingWins < track.RequiredWins) return "这座赛场的正赛需要累计 " + track.RequiredWins + " 胜";
            int date = day.TotalDays;
            var organized = FindRaceRegistration(trackId, date);
            bool timed = organized != null && organized.Organized != RaceMeeting.None;
            long end = timed ? organized.StartAt + 60 : RaceDayEnd(date);
            if (MeetingAt(trackId, day) == RaceMeeting.None || end <= Clock.Now.TotalMinutes) return "请选择尚未结束的正式场次";
            if (FindRaceRegistration(trackId, date)?.Started == true) return "已经参加本场比赛";
            var booked = RaceInviteFor(personId, date);
            if (booked != null) return booked.TrackId == trackId ? "已经约好这场比赛" : "对方当天已经约好去另一个赛场";
            if (_raceInvitations.Count(i => i.Day == date && i.TrackId == trackId) >= RaceSimulation.RivalCount) return "这场比赛的邀请席位已满";
            long depart = timed ? organized.StartAt - CityTravelMinutes(City.GetPlace(trackId)) : RaceDayStart(date) + RacingSchedule.DriverDepartureMinute;
            var employee = Employees.FirstOrDefault(e => PersonIdOf(e.Person) == personId)?.Person;
            if (employee != null && EmployeeShiftOverlaps(employee, depart, end)) return "对方当天要为你的店值班";
            if (_candidates.Any(c => PersonIdOf(c) == personId && c.CandidateLeavesAt > depart)) return "对方还在等店铺面试";
            if (_cityActivities.Any(a => a.Active && a.Participants.Any(p => p.PersonId == personId)
                && (a.OccupiedUntil > a.ScheduledStart ? a.OccupiedFrom : a.ScheduledStart) < end
                && (a.OccupiedUntil > a.ScheduledStart ? a.OccupiedUntil : a.ScheduledStart + a.Duration) > depart))
                return "对方当天已有其他活动";
            if (_district.MeetingAt >= depart && _district.MeetingAt < end && _district.MeetingPeople?.Contains(personId) == true)
                return "对方当天有主线会面";
            if (person.LocationPlaceId != trackId || person.Route != null)
            {
                var route = PlanCityRoute(person, trackId, Clock.Now.TotalMinutes, end);
                if (route == null || Math.Max(Clock.Now.TotalMinutes, depart) + route.ArriveMinute - route.DepartMinute >= end)
                    return "对方来不及在比赛结束前到达";
            }
            return null;
        }

        public bool InviteRaceOpponent(string personId, string trackId, GameDate day)
        {
            string why = RaceInviteBlocker(personId, trackId, day);
            if (why != null) return Fail(why);
            _raceInvitations.RemoveAll(i => i.Day < Clock.Today.TotalDays);
            _raceInvitations.Add(new RaceInvitation { PersonId = personId, TrackId = trackId, Day = day.TotalDays });
            if (FriendRace(personId) != null) PassOnFriendInvitation(personId);
            Say(CityPerson(personId).Name + "接受邀请，将参加 " + day + " 的" + RaceTracks.Get(trackId).Name + "比赛。");
            return true;
        }

        /// <summary>事件里约对方参加下一场正式比赛；约不成时返回原因（不弹窗、不扣任何东西）。</summary>
        internal string EventRaceInvite(string personId, string trackId)
        {
            string name = CityPerson(personId)?.Name ?? personId;
            var day = Clock.Today;
            string why = RaceInviteBlocker(personId, trackId, day);
            if (why != null)
            {
                day = RacingSchedule.Next(day);
                why = RaceInviteBlocker(personId, trackId, day);
            }
            if (why != null) return "（" + name + "的赛车邀约这次没约成：" + why + "。）";
            _raceInvitations.RemoveAll(i => i.Day < Clock.Today.TotalDays);
            _raceInvitations.Add(new RaceInvitation { PersonId = personId, TrackId = trackId, Day = day.TotalDays });
            return name + "约好和你一起参加 " + day + " 的" + RaceTracks.Get(trackId).Name + "比赛，记得去报名。";
        }

        private bool RaceInviteOverlaps(string personId, long from, long until)
            => _raceInvitations.Any(i => i.PersonId == personId
                && from < RaceDayEnd(i.Day)
                && until > RaceDayStart(i.Day) + RacingSchedule.DriverDepartureMinute);

        private string RaceDestination(string personId, GameDate day)
        {
            int driver = Array.IndexOf(CityLifeCatalog.RacingEnthusiasts, personId);
            if (driver < 0 || SportSeason.RacingWeek(day)) return null;
            var invited = RaceInviteFor(personId, day.TotalDays);
            if (invited != null) return invited.TrackId;
            if (RacingSchedule.On(day) == RaceMeeting.None) return null;
            if (driver < RaceTracks.All.Length) return RaceTracks.All[driver].Id;
            // Rotate the hobbyists between open districts. Each person has one destination for the day.
            int districts = Math.Min(RaceTracks.All.Length, Math.Max(1, DistrictAccessTier + 1));
            return RaceTracks.All[(driver - RaceTracks.All.Length + day.TotalDays / 3) % districts].Id;
        }

        private bool TickRaceAttendee(CityPersonState person, long now, bool workingForPlayer)
        {
            int minute = (int)(now % 1440);
            if (workingForPlayer || minute < RacingSchedule.DriverDepartureMinute) return false;
            var date = new GameDate((int)(now / 1440));
            string trackId = RaceDestination(person.PersonId, date);
            if (trackId == null || !City.HasPlace(trackId)) return false;
            if (person.LocationPlaceId != trackId)
            {
                long end = RaceDayEnd(date.TotalDays);
                var route = PlanCityRoute(person, trackId, now, end);
                if (route == null || route.ArriveMinute >= end) return false;
                person.Route = route;
                person.LocationPlaceId = null;
                person.Task = CityPersonTask.Travelling;
                person.TaskLabel = "前往" + RaceTracks.Get(trackId).Name + "参赛";
                return true;
            }
            person.Task = CityPersonTask.Waiting;
            person.TaskLabel = "已到赛场，准备参加" + RacingSchedule.Name(RacingSchedule.On(date));
            return true;
        }

        public bool RaceAttendeeHere(string personId, string trackId)
        {
            var person = CityPersonState(personId);
            return Workshop.Usable(personId) && person != null && person.Route == null && person.LocationPlaceId == trackId
                && person.ActivityId == null && person.VisitId == null && RaceDestination(personId, Clock.Today) == trackId;
        }

        public IReadOnlyList<string> RaceParticipantIds(string trackId)
        {
            var track = RaceTracks.Get(trackId);
            if (track == null || CurrentRaceMeeting == RaceMeeting.None)
                return Array.Empty<string>();
            return ClubRaceInvitees.Where(id => RaceAttendeeHere(id, trackId))
                .OrderByDescending(id => RaceInviteFor(id, Clock.Today.TotalDays) != null)
                .ThenByDescending(id => id == track.Npc)
                .ThenBy(id => (ConversationSeed(id) + Clock.Today.TotalDays * 17L) % 101)
                .Take(RaceSimulation.RivalCount).ToArray();
        }

        private RaceOpponent[] BuildRaceOpponents(RaceTrack track, MotorModel playerModel, string eventHost = null)
        {
            // Use the factory model to choose the field. Tuning and wear still affect the race itself.
            bool club = playerModel.Kind == VehicleKind.Car && track.Tier > 0;
            var models = MotorCatalog.All.Where(model => model.Kind == playerModel.Kind
                && (club ? model.Speed >= 190 + 12 * track.Tier :
                    model.Speed >= playerModel.Speed * .74 && model.Speed <= playerModel.Speed * 1.32))
                .OrderBy(model => model.Speed).ToArray();
            IEnumerable<string> participants = RaceParticipantIds(track.Id);
            if (eventHost != null) participants = participants.Prepend(eventHost).Distinct().Take(RaceSimulation.RivalCount);
            return participants.DefaultIfEmpty("").Select((id, index) =>
            {
                int seed = index == 0 ? 0 : ConversationSeed(id);
                var model = index == 0 ? models[models.Length - 1] : models[(seed / 11) % models.Length];
                int tuning = index == 0
                    ? (model.Speed <= playerModel.Speed * 1.07 ? 1 : 0) + (track.Tier >= 2 ? 1 : 0)
                    : (track.Tier > 0 && index < 4 ? 1 : 0);
                return new RaceOpponent
                {
                    PersonId = id,
                    Motor = club && index == 0 ? MotorCatalog.ClubLeader(track.Tier) : tuning == 0 ? model : MotorCatalog.Performance(new GarageVehicle
                    {
                        ModelId = model.Id, Motor = tuning, Battery = tuning, Steering = tuning, Tyres = club ? tuning : 0
                    }),
                    Pace = index == 0 ? .985 : .89 + .012 * (seed % 8)
                };
            }).ToArray();
        }

        public string RaceOpponentName(string personId, int index)
        {
            return CityPerson(personId)?.Name ?? $"车手 {index + 1}";
        }

        private RaceRelationshipChange[] SettleRaceRelationships(RaceSimulation race)
        {
            var changes = new List<RaceRelationshipChange>();
            foreach (var rival in race.Opponents)
            {
                string id = rival.PersonId;
                var person = CityPersonState(id);
                if (person == null || person.LastRaceTogetherDayPlusOne == Clock.Today.TotalDays + 1) continue;
                person.LastRaceTogetherDayPlusOne = Clock.Today.TotalDays + 1;
                int before = Relation(id);
                bool invited = RaceInviteFor(id, Clock.Today.TotalDays) != null;
                if (id == race.Track.Npc && !IsMet(id)) Meet(id, 0);
                AddRelation(id, invited ? 3 : race.Position <= 3 ? 2 : 1);
                int after = Relation(id);
                if (invited || id == race.Track.Npc)
                {
                    int index = Array.FindIndex(race.Opponents.ToArray(), opponent => opponent.PersonId == id);
                    double margin = race.RivalResultSeconds(index) - (race.Elapsed + race.Penalty);
                    string result = Math.Abs(margin) < .01 ? "几乎同时冲线" : (margin > 0 ? "你领先" : "你落后") + $"{Math.Abs(margin):0.00} 秒";
                    ShareOuting(id, "race", race.Track.Name + " · " + result, $"上回在{race.Track.Name}，{result}。有空再去跑两圈？");
                }
                if (after == before) continue;
                RememberSocial(id, "在" + race.Track.Name + "同场完赛。");
                changes.Add(new RaceRelationshipChange { PersonId = id, Name = CityPerson(id)?.Name ?? id, Before = before, After = after, Invited = invited });
            }
            return changes.ToArray();
        }

        private RaceStanding[] RaceStandings(RaceSimulation race)
        {
            double seconds = race.Elapsed + race.Penalty;
            var entries = race.Opponents.Select((rival, i) => new RaceStanding
            {
                PersonId = rival.PersonId, Name = RaceOpponentName(rival.PersonId, i),
                Vehicle = rival.Motor.Name, Seconds = race.RivalResultSeconds(i),
                Invited = RaceInviteFor(rival.PersonId, Clock.Today.TotalDays) != null
            }).ToList();
            entries.Add(new RaceStanding { Player = true, Name = Identity.Name, Vehicle = race.Model.Name, Seconds = seconds });
            var ordered = entries.OrderBy(entry => entry.Seconds - (entry.Player ? 1e-7 : 0)).ToArray();
            for (int i = 0; i < ordered.Length; i++) ordered[i].Place = i + 1;
            return ordered;
        }
    }
}
