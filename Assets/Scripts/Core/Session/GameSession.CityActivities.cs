using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private readonly List<CityActivity> _cityActivities = new List<CityActivity>();
        private const int NoShowRelationPenalty = 8;
        public event Action<string> CityActivitySettled;
        private long _nextCityActivity=1, _nextCityIntent=1;
        private readonly List<string> _cityFavorites = new List<string>(), _cityRecent = new List<string>();
        public string CityDefaultDestination { get; private set; }
        public string CityAgencyShortcut { get; private set; } = "agency";
        private string _cityMarketShortcut;
        public string CityMarketShortcut => _cityMarketShortcut ?? ShopSupplyMarketId(MainShop?.RetailKind) ?? Stalls.Cpu;
        public string ShopSupplyMarketId(string kind)
        {
            string id = kind switch
            {
                PCShopSell.Core.Home.PetShopCatalog.ShopKind => PCShopSell.Core.Home.PetShopCatalog.SupplierId,
                "clothing" => "clothing_wholesale",
                "models" => "model_market",
                "restaurant" => City.Places.FirstOrDefault(p => p.Business == FarmBusiness)?.Id,
                "computer" => Stalls.Cpu,
                _ => null
            };
            return City.HasPlace(id) ? id : null;
        }
        public string CityShopShortcut { get; private set; }
        public void SetCityShopShortcut(string placeId)
        {
            if (ShopAt(placeId) != null || VentureAt(placeId) != null) CityShopShortcut = placeId;
        }
        public IReadOnlyList<string> CityFavorites => _cityFavorites;
        public IReadOnlyList<string> CityRecent => _cityRecent;
        public IReadOnlyList<CityActivity> CityActivities => _cityActivities;
        public CityTravelIntent CityIntent { get; private set; }
        // 进屋会结束街上导航，睡觉目标要保留到室内走到床边。
        public string CitySleepDestinationId { get; private set; }
        public bool CitySleepRequested => CitySleepDestinationId != null;
        public event Action<CityTravelIntent> CityTravelRequested;
        public event Action<Place, string> CityPlaceEntered;
        public CityActivity RunningCityActivity => _cityActivities.FirstOrDefault(a=>a.State==CityActivityPhase.Running);
        public bool CityActivityExclusive => RunningCityActivity!=null||BrandExpoExclusive;
        public bool IsCityActivityVenue(Place place)=>place!=null&&CityLifeCatalog.Activities.Any(a=>!a.EventOnly&&a.VenueId==place.Id);
        public static string CityPhaseText(CityActivityPhase phase) => phase==CityActivityPhase.Scheduled?"已预约":phase==CityActivityPhase.Gathering?"赴约集合":phase==CityActivityPhase.Running?"活动中":phase==CityActivityPhase.Completed?"已完成":phase==CityActivityPhase.NoShow?"未赴约":phase==CityActivityPhase.Blocked?"路线阻塞":phase==CityActivityPhase.Interrupted?"已中断":phase==CityActivityPhase.Cancelled?"已取消":"待接受";

        public bool CityExpoOpen(bool comic)
        {
            int day=Clock.Today.Day;
            return comic?day>=22&&day<=24:Clock.Today.TotalDays%90>=75&&Clock.Today.TotalDays%90<=78;
        }
        public string CityExpoCalendar => "品牌展会：每季度一次，每届4天09:00—17:00；原创漫展：每月22—24日。";
        public long SuggestCityActivityStart(string definitionId,string personId=null,long earliest=0)
            => SuggestCityActivityStartAt(definitionId, personId, earliest, null);
        private long SuggestCityActivityStartAt(string definitionId,string personId,long earliest,string venueId)
        {
            long found = FindCityActivityStartAt(definitionId, personId, earliest, venueId, out long first);
            return found >= 0 ? found : first;
        }
        private long FindCityActivityStartAt(string definitionId, string personId, long earliest, string venueId,
            out long first, Func<long, bool> timeFilter = null, string guest = null, long latest = long.MaxValue)
        {
            long now = Clock.Now.TotalMinutes;
            first = now;
            var def = CityLifeCatalog.Activity(definitionId)?.AtVenue(venueId);
            if (def == null || !City.HasPlace(def.VenueId) || IsWorking || _sleeping || IsGameOver) return -1;
            var venue = City.GetPlace(def.VenueId);
            if (CityActivityRacingAccessBlocker(def.Id) != null || CityActivityVenueAccessBlocker(venue) != null) return -1;
            // The player stays in the same place while we search candidate times synchronously.
            int playerTravel = CityTravelMinutes(venue);
            if (playerTravel >= int.MaxValue / 4) return -1;
            int trip = playerTravel;
            var person=CityPersonState(personId);var npcRoute=person!=null?PlanCityRoute(person,venue.Id,now):null;
            if(npcRoute!=null)trip=Math.Max(trip,(int)(npcRoute.ArriveMinute-now));
            long start=Math.Max(now+trip+8,earliest);
            var employee=Employees.FirstOrDefault(e=>PersonIdOf(e.Person)==personId)?.Person;
            if(employee!=null&&employee.TryShift(now,out _,out long shiftEnd))start=Math.Max(start,shiftEnd+trip+5);
            // Offer only quarter-hour appointments, rounding later so the journey still fits.
            first = (start + 14) / 15 * 15;
            var ids = string.IsNullOrEmpty(personId) ? Array.Empty<string>() : guest == null ? new[] { personId } : new[] { personId, guest };
            for(int i=0;i<60*24*35;i+=15)
            {
                long candidate = first + i;
                if (candidate > latest) break;
                if (guest != null && CompetitionInvitationCooldown(guest, candidate) != null) continue;
                if (timeFilter != null && !timeFilter(candidate)) continue;
                if (CityActivityBlockerForVenue(def, ids, candidate, false, venue, playerTravel) == null) return candidate;
            }
            return -1;
        }
        // Reserve the route from the expected departure place. Each person's work check uses
        // their own journey, rather than another participant's much longer trip across town.
        private int CityActivityTravelReserve(Place venue,IEnumerable<string> ids,long start=0,int? playerTravel=null)
        {
            int reserve=playerTravel ?? CityTravelMinutes(venue);
            foreach(string id in ids)
            {
                var person=CityPersonState(id);if(person==null)continue;
                reserve=Math.Max(reserve,CityPersonActivityTravel(person,venue,start));
            }
            return Math.Max(5,reserve);
        }
        private int CityPersonActivityTravel(CityPersonState person,Place venue,long start)
        {
            long now=Clock.Now.TotalMinutes;var probe=person.Copy();
            if(start>now+120)
            {
                var employee=Employees.FirstOrDefault(e=>PersonIdOf(e.Person)==person.PersonId)?.Person;
                string origin=person.WorkPlaceId!=null && (employee!=null?employee.TryShift(start,out _,out _):AuthoredCityWorkAt(person,start))?person.WorkPlaceId:person.HomePlaceId;
                if(origin!=null&&City.HasPlace(origin)){var at=StandOf(City.GetPlace(origin));probe.X=at.X;probe.Y=at.Y;probe.LocationPlaceId=origin;}
            }
            var route=PlanCityRoute(probe,venue.Id,now,start>0?start-3:long.MaxValue);
            return route==null?int.MaxValue/4:Math.Max(1,(int)(route.ArriveMinute-now));
        }
        private static bool CityShiftOverlaps(long from,long until,int open,int close)
        {
            if(open==close)return false;
            for(long day=from/1440-1;day<=until/1440;day++)
            {
                long begin=day*1440+open,end=day*1440+close+(close<open?1440:0);
                if(from<end&&until>begin)return true;
            }
            return false;
        }
        private static bool CityExpoDay(long minute,bool comic)
        {
            int d=(int)(minute/1440)%30+1;return comic?d>=22&&d<=24:d>=10&&d<=12;
        }
        private bool CityVenueFits(Place venue,long start,int minutes)
        {
            if(NeighborhoodVenueFits(venue,start,minutes))return true;
            if(IsOwnedVenue(venue))return true;
            if(SupplierClosesOnWeekend(venue))
                for(long day=start/1440;day<=(start+Math.Max(1,minutes)-1)/1440;day++)
                    if(new GameDate((int)day).IsWeekend)return false;
            CityVenueHours(venue,out int open,out int close);
            int minuteOfDay = (int)(start % 1440);
            if (!CityWithinHours(minuteOfDay, open, close)) return false;
            if (open == close || open == 0 && close == 1440) return true;
            int untilClosing = (close - minuteOfDay + 1440) % 1440;
            return Math.Max(1, minutes) <= untilClosing;
        }
        private void CityVenueHours(Place venue,out int open,out int close)
        {
            if (SupplierClosesOnWeekend(venue))
            {
                open = WholesalerOpenMinute;
                close = WholesalerCloseMinute;
                return;
            }
            // An authored entrance with 00:00–00:00 inherits the building's normal
            // business hours, just as IsPlaceOpen does; it is not a 24-hour venue.
            bool customHours=venue.ExplicitEntrance&&venue.OpenMinute!=venue.CloseMinute;
            open=customHours?venue.OpenMinute:venue.Kind==PlaceKind.Dealer?DealerOpenMinute:venue.Business==FarmBusiness?FarmOpenMinute
                :venue.Kind==PlaceKind.Shop||venue.Kind==PlaceKind.Agency?StreetShopOpenMinute:0;
            close=customHours?venue.CloseMinute:venue.Kind==PlaceKind.Dealer?DealerCloseMinute:venue.Business==FarmBusiness?FarmCloseMinute
                :venue.Kind==PlaceKind.Shop||venue.Kind==PlaceKind.Agency?StreetShopCloseMinute:0;
        }
        private bool AuthoredCityWorkAt(CityPersonState person,long minute)
        {
            var definition=CityPerson(person.PersonId);
            if(definition==null||!City.HasPlace(person.WorkPlaceId))return false;
            // These long shifts and transfers overlap the hours of their usual leisure venues.
            if (person.PersonId is "life_creator" or "life_designer" or "keeper_phone" or "keeper_agent" or "life_golfer" or "racer_3"
                or "life_curator" or "resident_ningxi"
                && new GameDate((int)(minute / 1440)).Weekday == GameWeekday.Sunday) return false;
            if (!CityWithinHours((int)(minute % 1440), definition.WorkStart, definition.WorkEnd)) return false;
            var workplace=City.GetPlace(person.WorkPlaceId);
            if (!CityNpcWorkAllowed(workplace, person.HomePlaceId)) return false;
            if (workplace.Kind == PlaceKind.Shop && IsVacant(workplace)
                && !(person.PersonId.StartsWith("market-owner:", StringComparison.Ordinal) && _competitionPreparingOpenings.Contains(workplace.Id)))
                return false;
            if (CityLifeCatalog.LeisureAt(workplace.Id) != LeisureGame.None && IsOwnedVenue(workplace)) return false;
            if (workplace.Id.StartsWith("expansion_shop_", StringComparison.Ordinal) &&
                (IsMyShop(workplace) || VentureAt(workplace.Id) != null || IsPlayerPropertyOccupied(workplace.Id))) return false;
            return person.WorkPlaceId==person.HomePlaceId||CityVenueFits(workplace,minute,1);
        }
        private bool AuthoredCityWorkOverlaps(CityPersonState person,long from,long until)
        {
            var definition=CityPerson(person.PersonId);
            if(definition==null||!City.HasPlace(person.WorkPlaceId)||until<=from)return false;
            CityVenueHours(City.GetPlace(person.WorkPlaceId),out int open,out int close);
            // Work and shop status can only change at these boundaries or at midnight.
            // Check intervals, rather than iterating every simulated minute per suggestion.
            var boundaries=new[]{0,definition.WorkStart,definition.WorkEnd,open,close,1440}.Distinct().OrderBy(x=>x).ToArray();
            for(long day=Math.Max(0,from/1440);day<=until/1440;day++)
                for(int i=0;i<boundaries.Length-1;i++)
                {
                    long begin=Math.Max(from,day*1440+boundaries[i]);
                    long end=Math.Min(until,day*1440+boundaries[i+1]);
                    if(begin<end&&AuthoredCityWorkAt(person,begin))return true;
                }
            return false;
        }
        public int CityTravelMinutes(Place target)
        {
            // A player already at the venue does not need to go back to its road node.
            if (target != null && CurrentPlace == target) return 0;
            var route=PlanTrip(target.NodeId,StandOf(target),out double meters);
            return route==null?int.MaxValue/4:Math.Max(1,route.EstimateRemainingMinutes(Time.SecondsPerMinuteAt1x));
        }
        private string CityActivityVenueAccessBlocker(Place venue)
        {
            if (DistrictAccessBlocker(venue) is string reason) return reason;
            if (CurrentPlace == venue || !City.IsLakeCity) return null;
            var route = PlanTrip(venue.NodeId, StandOf(venue), out _);
            if (route == null) return "目的地路线不可达";
            int blockedTier = BlockedDistrictOnTrip(route);
            return blockedTier > 0 ? $"赴约路线经过尚未开放的{DistrictName(blockedTier)}片区" : null;
        }
        public string CityActivityBlocker(string definitionId, IEnumerable<string> persons, long start, bool approveEmployee = false,
            Func<string, FormattableString, string> render = null) =>
            CityActivityBlockerAt(definitionId, persons, start, approveEmployee, null, render);
        private string CityActivityRacingAccessBlocker(string definitionId) =>
            definitionId is "race_watch" or "social_43" or "race_night" ? RacingAccessBlocker : null;
        private string CityActivityBlockerAt(string definitionId, IEnumerable<string> persons, long start, bool approveEmployee, string venueId,
            Func<string, FormattableString, string> render = null)
        {
            var def=CityLifeCatalog.Activity(definitionId)?.AtVenue(venueId);
            if(def==null||!City.HasPlace(def.VenueId))return "找不到活动或实际场所";
            return CityActivityBlockerForVenue(def, persons, start, approveEmployee, City.GetPlace(def.VenueId), render: render);
        }
        private string CityActivityBlockerForVenue(CityActivityDefinition def, IEnumerable<string> persons, long start,
            bool approveEmployee, Place venue, int? playerTravel = null, bool startOnSite = false,
            Func<string, FormattableString, string> render = null)
        {
            string Copy(FormattableString template) => render == null ? template.ToString() : render(template.ToString(), template);
            string definitionId = def.Id;
            if (CityActivityRacingAccessBlocker(definitionId) is string racingBlocker) return racingBlocker;
            if (def.Id == "race_night" && (start % 1440 < 19 * 60 || start % 1440 + def.Minutes > 23 * 60)) return "夜骑集合时间为 19:00–21:30";
            if ((def.Id == "race_watch" || def.Id == "social_43") && (RacingSchedule.On(new GameDate((int)(start / 1440))) == RaceMeeting.None
                || start % 1440 < 540 || start % 1440 + def.Minutes > 1080)) return "请在正式比赛日 09:00–17:00 到场观赛";
            if (def.Id == "social_59" && !new GameDate((int)(start / 1440)).IsWeekend) return "邵安约的是周末钓鱼，请选周六或周日";
            if (OutdoorScheduleBlocker(def, start) is string outdoorBlocker) return outdoorBlocker;
            if(IsGameOver||IsWorking||_sleeping)return "当前状态不能参加活动";
            if(start<Clock.Now.TotalMinutes)return "预约时间已经过去";
            if (!playerTravel.HasValue && CityActivityVenueAccessBlocker(venue) is string accessBlocker) return accessBlocker;
            if(SupplierClosesOnWeekend(venue)&&new GameDate((int)(start/1440)).IsWeekend)return "该场所周末休息，请选择工作日赴约";
            if(!CityVenueFits(venue,start,def.Minutes))return "该时段不能在闭店前完成，请改约其他时间";
            string logicalId = def.LogicalId ?? definitionId;
            if(logicalId.StartsWith("expo_")&&!CityExpoDay(start,logicalId=="expo_comic"))return "不在本届展期，下一届按固定月历开放";
            var ids=(persons??Array.Empty<string>()).Where(id=>!string.IsNullOrEmpty(id)).Distinct().ToArray();
            if (def.Id == ParkRowingActivityId && ids.Length > 1) return "一条小船可坐两人（含玩家）。";
            if (RideFor(def.Id) != AmusementRide.None && ids.Length + 1 > def.WalkInCapacity(0)) return "这个项目最多四人（含玩家）。";
            if (ids.Length > 1 && CityLifeCatalog.LeisureAt(venue.Id) is LeisureGame.Poker or LeisureGame.Billiards)
                return "本场只约一位同行者。";
            if(ids.Length>5)return "一个活动最多六人（含玩家）";
            if(IsOwnedVenue(venue)&&ids.Length+1>VenueCapacity(venue))return Copy($"该场地最多容纳 {VenueCapacity(venue)} 人（含玩家），请减少同行人数");
            long end=start+def.Minutes;
            int routeMinutes = startOnSite ? 0 : playerTravel ?? CityTravelMinutes(venue);
            int travel = startOnSite ? 0 : CityActivityTravelReserve(venue, ids, start, routeMinutes);
            if(travel>=int.MaxValue/4)return "目的地路线不可达";
            if(Clock.Now.TotalMinutes+routeMinutes>start+15)return "按真实路线来不及到达，请选择稍晚时段";
            long occupiedFrom=start-travel,occupiedUntil=end+travel;
            if (OrganizedRaceOverlaps(occupiedFrom, occupiedUntil)) return "这段时间已安排赛车比赛";
            foreach(var existing in _cityActivities.Where(a=>a.Active))
            {
                if(!City.HasPlace(existing.VenueId))continue;
                int oldTravel=existing.OccupiedUntil>existing.ScheduledStart?0:CityActivityTravelReserve(City.GetPlace(existing.VenueId),existing.Participants.Select(p=>p.PersonId),existing.ScheduledStart);
                long from=existing.OccupiedUntil>existing.ScheduledStart?existing.OccupiedFrom:existing.ScheduledStart-oldTravel;
                long until=existing.OccupiedUntil>existing.ScheduledStart?existing.OccupiedUntil:existing.ScheduledStart+existing.Duration+oldTravel;
                if(occupiedFrom<until && occupiedUntil>from)return "玩家已有重叠日程（含真实往返路程），请选择其他时段";
            }
            foreach(string id in ids)
            {
                if (startOnSite)
                {
                    if (WalkInVenueCompanionBlocker(id, def) is string unavailable)
                        return Copy($"{CityPerson(id)?.Name ?? "同行者"}：{unavailable}");
                    continue;
                }
                var p=CityPersonState(id);if(p==null)return "尚未认识或无法联系该人物";
                if (RaceInviteOverlaps(id, occupiedFrom, occupiedUntil)) return Copy($"{CityPerson(id)?.Name}已约好参加这段时间的比赛");
                var route=PlanCityRoute(p,venue.Id,Clock.Now.TotalMinutes,start-3);if(route==null)return "人物到场路线不可达";
                var row=Employees.FirstOrDefault(e=>PersonIdOf(e.Person)==id);
                int personTravel=CityPersonActivityTravel(p,venue,start);
                bool working=row!=null&&EmployeeShiftOverlaps(row.Person,start-personTravel,end+personTravel);
                if(working&&!approveEmployee)return "该员工届时当班；需要明确批准离岗，页面会说明无人值守影响";
                var d=CityPerson(id);
                bool hostedActivity = definitionId == "race_watch" || IsRaceAidActivity(definitionId)
                    || definitionId == "social_43" || definitionId == "social_59" || definitionId == "social_60" || definitionId == "social_61"
                    || definitionId == "social_70" || definitionId == "social_75"
                    || definitionId == "social_77" && new GameDate((int)(start / 1440)).IsWeekend
                    || logicalId == "social_62" && id == FishingAttendantId
                    || def.EventOnly && p.WorkPlaceId == venue.Id;
                // An outing at the person's workplace needs no commute between the outing and their shift.
                int workTravel = p.WorkPlaceId == venue.Id ? 0 : personTravel;
                if(row==null&&!hostedActivity&&!OnsiteWorkingMeeting(def.Id,id)&&!definitionId.StartsWith("expo_")&&p.WorkPlaceId!=null&&d!=null&&AuthoredCityWorkOverlaps(p,start-workTravel,end+workTravel))return Copy($"{d.Name}届时还在工作，建议下班后再约");
                if(route.ArriveMinute>start+15)return "对方按真实路线来不及在宽限内到达，请晚一点预约";
            }
            int seats=_cityActivities.Where(a=>a.Active&&a.VenueId==venue.Id&&start<a.ScheduledStart+a.Duration&&end>a.ScheduledStart).Sum(a=>a.Participants.Length+1);
            return seats+ids.Length+1>18?"这个时段座位不足，请选择下一时段":null;
        }
        public string CityActivityContactBlocker(string definitionId, string personId) =>
            IsCommunityLeadInvitation(definitionId, personId) || definitionId != null && (InvitedGame(personId) == definitionId
                || ChapterRoute(personId)?.Game == definitionId)
                ? RemoteConversationBlocker(personId) : CityInviteBlocker(personId);

        public long SuggestedMeetingTime(string definitionId, string personId)
        {
            var guest = OutingGuest(personId, definitionId);
            if (string.IsNullOrEmpty(personId)) return SuggestCityActivityStart(definitionId, personId);
            // 不默认约在次日正常起床之前。保留当晚能赶上的时间，手选时段仍按实际日程校验。
            long now = Clock.Now.TotalMinutes;
            var def = CityLifeCatalog.Activity(definitionId);
            int trip = def != null && City.HasPlace(def.VenueId) ? CityTravelMinutes(City.GetPlace(def.VenueId)) : 0;
            int afterSleep = Math.Max(9 * 60, 8 * 60 + Math.Min(180, trip) + 8);
            bool CanMeet(long t) => (t / 1440 == now / 1440 || t % 1440 >= afterSleep)
                && (guest == null || DaytimeMeeting(t)) && CompetitionInvitationCooldown(personId, t) == null;
            long found = FindCityActivityStartAt(definitionId, personId, 0, null, out long first, CanMeet,
                guest: guest, latest: guest == null ? long.MaxValue : now + 7 * 1440);
            if (found >= 0) return found;
            return guest == null ? SuggestCityActivityStart(definitionId, personId) : first;
        }

        public string CityActivityInvitationBlocker(string definitionId, string personId, long start, bool approveEmployee,
            Func<string, FormattableString, string> render = null)
        {
            var guest = OutingGuest(personId, definitionId);
            if (guest != null && !GuestCanJoin(guest)) return "同行的朋友临时有事，改天再约吧";
            return CityActivityContactBlocker(definitionId, personId) ?? CompetitionInvitationCooldown(personId, start)
                ?? (guest == null ? null : CompetitionInvitationCooldown(guest, start))
                ?? CityActivityBlocker(definitionId, guest == null ? new[] { personId } : new[] { personId, guest }, start, approveEmployee, render);
        }

        public CityActivity ScheduleCityActivityInvitation(string definitionId, string personId, long start, bool approveEmployee)
        {
            if ((CityActivityContactBlocker(definitionId, personId) ?? CompetitionInvitationCooldown(personId, start)) is string reason) { Fail(reason); return null; }
            if (IsCommunityLeadInvitation(definitionId, personId))
            {
                var appointment = ScheduleCityActivity(definitionId, new[] { personId }, start, approveEmployee,
                    "community-lead:" + _nextCityActivity);
                if (IsCommunityMarketOuting(appointment))
                {
                    appointment.ServiceConfirmed = true;
                    appointment.ServiceChoice = 0;
                }
                return appointment;
            }
            string guest = OutingGuest(personId, definitionId);
            if (guest != null && CityActivityInvitationBlocker(definitionId, personId, start, approveEmployee) is string problem)
            { Fail(problem); return null; }
            var booked = guest == null ? ScheduleCityActivity(definitionId, new[] { personId }, start, approveEmployee)
                : ScheduleCityActivity(definitionId, new[] { personId, guest }, start, approveEmployee, CircleSource + _nextCityActivity);
            if (booked != null) ConfirmFriendPlan(personId, definitionId);
            return booked;
        }

        public CityActivity ScheduleCityActivity(string definitionId,IEnumerable<string> persons,long start,bool approveEmployee=false,string sourceId=null)
            => ScheduleCityActivityAt(definitionId, persons, start, approveEmployee, sourceId, null);
        private CityActivity ScheduleCityActivityAt(string definitionId,IEnumerable<string> persons,long start,bool approveEmployee,string sourceId,string venueId,
            bool startOnSite = false)
        {
            InitializeCityPeople();var ids=(persons??Array.Empty<string>()).Distinct().ToArray();
            if(!string.IsNullOrEmpty(sourceId)) {var old=_cityActivities.FirstOrDefault(a=>a.SourceId==sourceId);if(old!=null)return old;}
            // Invitations cannot be backdated. Immediate venue purchases have their own
            // explicit walk-in source and may start at the current clock minute.
            if ((sourceId==null || !sourceId.StartsWith("walk-in:",StringComparison.Ordinal))
                && start<=Clock.Now.TotalMinutes+Time.FractionalMinute)
            { Fail("请选择尚未到达的邀约时间"); return null; }
            var def = CityLifeCatalog.Activity(definitionId)?.AtVenue(venueId);
            if (def == null || !City.HasPlace(def.VenueId)) { Fail("找不到活动或实际场所"); return null; }
            var venue = City.GetPlace(def.VenueId);
            string reason = CityActivityBlockerForVenue(def, ids, start, approveEmployee, venue, startOnSite: startOnSite);
            if (reason != null) { Fail(reason); return null; }
            int travel = startOnSite ? 0 : CityActivityTravelReserve(venue, ids, start);
            var activity=new CityActivity {Id="activity_"+_nextCityActivity++,DefinitionId=def.LogicalId??def.Id,ServiceDefinitionId=def.LogicalId==null?null:def.Id,VenueId=def.VenueId,SourceId=sourceId,
                HostId="player",ScheduledStart=start,Duration=def.Minutes,EmployeeLeaveApproved=approveEmployee,
                OccupiedFrom=start-travel,OccupiedUntil=start+def.Minutes+travel,State=CityActivityPhase.Scheduled,Seat=_cityActivities.Count%3,
                  Participants=ids.Select(id=>
                  {
                      var route=startOnSite ? null : PlanCityRoute(CityPersonState(id),def.VenueId,Clock.Now.TotalMinutes,start-3,
                          IsRaceAidActivity(definitionId) ? VehicleKind.Taxi : (VehicleKind?)null);
                      return new CityActivityParticipant {PersonId=id,Phase=CityParticipantPhase.NotDeparted,
                          TravelTransportChosen=route!=null,TravelTransport=route?.Transport??VehicleKind.Walk};
                  }).ToArray()};
            _cityActivities.Add(activity);
            bool raceAid = IsRaceAidActivity(definitionId);
            foreach (string id in ids)
                RememberSocial(id, startOnSite ? "在" + venue.Name + "接受了你的现场邀请"
                    : raceAid ? "答应陪同前往" + City.GetPlace(def.VenueId).Name
                    : "约好去" + venue.Name + " · " + def.Name);
            if (IsQuickOuting(activity))
                Say($"一起去{venue.Name} · 到场后各付各的。");
            else if (!raceAid && (sourceId == null || !sourceId.StartsWith("walk-in:", StringComparison.Ordinal)))
            {
                // An imminent invitation already has a departure card. Show only that card.
                if (ids.Length == 1 && start - Clock.Now.TotalMinutes <= Math.Max(30, CityTravelMinutes(venue)))
                    activity.Reminder = true;
                else if (IsOwnedVenue(venue))
                    SayFormatted($"已约好 · {def.Name} · 自营免费");
                else
                    SayFormatted($"已约好 · {def.Name} · 到场支付 {VenuePriceRange(def)}");
            }
            return activity;
        }
        public bool GoToCityActivity(string id)
        {
            var a=_cityActivities.FirstOrDefault(x=>x.Id==id&&x.Active);
            if(a==null)return Fail("活动已结束或无效");
            string why = CityActivityTravelBlocker(id); if (why != null) return Fail(why);
            if (CityIntent is { Cancelled: false } intent && intent.TargetPlaceId == a.VenueId)
            {
                CancelCitySleepTravel();
                intent.ActivityId = a.Id;
                intent.EnterOnArrival = !RacingGarageRegistrationOnly(a.VenueId);
                a.PlayerIntentId = intent.Id;
                Time.SetPaused(false);
                return true;
            }
            // Keep the current trip and its arrival instructions if the new route is unavailable.
            if (Trip != null && CityDestinationTravelBlocker(City.GetPlace(a.VenueId), out _, out _) is string rerouteBlocker)
                return Fail(rerouteBlocker);
            return BeginCityTravel(a.VenueId,a.Id);
        }
        public bool IsTravelingToResidence(Place residence) => residence != null
            && CityIntent is { Cancelled: false, EnterOnArrival: true } intent
            && intent.TargetPlaceId == residence.Id && string.IsNullOrEmpty(intent.ActivityId);

        public bool BeginCitySleepTravel(Place residence)
        {
            if (IsGameOver || IsWorking || IsTimeAdvancing || !CanSleepAt(residence)) return false;
            if (CurrentPlace == residence || IsTravelingToResidence(residence))
            {
                if (CurrentPlace == residence) CancelCityTravel();
                CitySleepDestinationId = residence.Id;
            }
            else if (!BeginCityTravel(residence.Id, activityId: null, enter: true, sleepOnArrival: true)
                || CitySleepDestinationId != residence.Id) return false;

            SetSteer(0, 0);
            Time.SetPaused(false);
            return true;
        }

        public void CancelCitySleepTravel() => CitySleepDestinationId = null;

        public bool BeginCityTravel(string placeId,string activityId=null,bool enter=true) =>
            BeginCityTravel(placeId, activityId, enter, sleepOnArrival: false);

        private bool BeginCityTravel(string placeId, string activityId, bool enter, bool sleepOnArrival)
        {
            if(IsGameOver)return false;
            if(Racing)return Fail("请先完成或退出当前比赛。");
            if(!City.HasPlace(placeId))return Fail("目的地不存在，请重新选择");
            if(CityActivityExclusive)return Fail("正在参加活动，请先明确提前离开");
            if(IsWorking)return Fail("正在打工，收工后才能出发");
            if (RacingGarageEntryBlocker(placeId) is string garageBlock) return Fail(garageBlock);
            if (RacingGarageRegistrationOnly(placeId)) enter = false;
            if(CurrentPlace?.Id!=placeId && LeaveBlocker is string leaveBlocker)return Fail(leaveBlocker);
            if (enter && string.IsNullOrEmpty(activityId) && OpeningStockRequiresRest(City.GetPlace(placeId))
                && !CanDepartForOpeningStock(City.GetPlace(placeId)))
                return Fail("批发商还没营业，先回家休息。");
            CancelCityTravel();
            CityIntent=new CityTravelIntent {Id="travel_"+_nextCityIntent++,TargetPlaceId=placeId,ActivityId=activityId,EnterOnArrival=enter};
            if (sleepOnArrival) CitySleepDestinationId = placeId;
            if(activityId!=null){var a=_cityActivities.FirstOrDefault(x=>x.Id==activityId);if(a!=null)a.PlayerIntentId=CityIntent.Id;}
            _cityRecent.Remove(placeId);_cityRecent.Insert(0,placeId);if(_cityRecent.Count>6)_cityRecent.RemoveAt(6);
            if(CityTravelRequested!=null)CityTravelRequested(CityIntent);else ActivateCityTravel(CityIntent.Id);
            return true;
        }
        public bool ActivateCityTravel(string id)
        {
            if(CityIntent==null||CityIntent.Id!=id||CityIntent.Cancelled||!City.HasPlace(CityIntent.TargetPlaceId))return false;
            var place=City.GetPlace(CityIntent.TargetPlaceId);
            if (RacingGarageEntryBlocker(place.Id) is string garageBlock)
            {
                CancelCityTravel();
                return Fail(garageBlock);
            }
            if (CurrentPlace == place)
            {
                var intent = CityIntent;
                CityIntent = null;
                Time.SetPaused(false);
                // 关闭地点窗口后，再次快捷前往同一地点应重新打开服务界面。
                if (intent.EnterOnArrival && ShopfrontEntryBlocker(place) == null)
                    CityPlaceEntered?.Invoke(place, intent.ActivityId);
                return true;
            }
            if (CurrentPlace == null && Trip == null && NearbyPlace == place
                && CityIntent.EnterOnArrival && ShopfrontEntryBlocker(place) == null && EntryClosedReason(place, CityIntent.ActivityId) == null)
            {
                var intent = CityIntent;
                CityIntent = null;
                bool entered = EnterNearby(intent.ActivityId);
                if (entered) CityPlaceEntered?.Invoke(place, intent.ActivityId);
                else CancelCitySleepTravel();
                return entered;
            }
            bool result=GoTo(place);
            if(!result) {CancelCityTravel();return false;}
            CompleteCityTravel();return true;
        }
        public void CancelCityTravel()
        {
            var cancelled = CityIntent;
            if(cancelled!=null)cancelled.Cancelled=true;
            CityIntent=null;
            CancelCitySleepTravel();
            if (cancelled?.ActivityId == null) return;
            var outing = _cityActivities.FirstOrDefault(a => a.Id == cancelled.ActivityId && a.Active);
            RestoreOutingWalk(outing);
            if (IsQuickOuting(outing) && !outing.EntryPaid && outing.State != CityActivityPhase.Running)
                EndCityActivity(outing, CityActivityPhase.Cancelled, "临时改道，改天再一起去。", Clock.Now.TotalMinutes);
        }

        public bool ReleaseClosedOpeningStockArrival()
        {
            if (CityIntent is not { EnterOnArrival: true, Cancelled: false } intent || Trip != null
                || CurrentPlace != null || !string.IsNullOrEmpty(intent.ActivityId)
                || OpeningSupplyMarket is not Place market || market.Id != intent.TargetPlaceId
                || PlayerNodeId != market.NodeId || DistanceCity(PlayerPosition, StandOf(market)) > EnterRadius
                || !OpeningStockRequiresRest(market))
                return false;
            CancelCityTravel();
            Say($"{market.Name}未营业，先回家休息。");
            return true;
        }

        private void CompleteCityTravel()
        {
            var intent=CityIntent;if(intent==null||intent.Cancelled||Trip!=null||!City.HasPlace(intent.TargetPlaceId))return;
            var p=City.GetPlace(intent.TargetPlaceId);
            if(CurrentPlace==p){CityIntent=null;return;}
            if(PlayerNodeId!=p.NodeId||DistanceCity(PlayerPosition,StandOf(p))>EnterRadius)return;
            if(!string.IsNullOrEmpty(intent.ActivityId)&&!_cityActivities.Any(a=>a.Id==intent.ActivityId&&a.Active)) {CancelCityTravel();return;}
            bool enter = intent.EnterOnArrival && !RacingGarageRegistrationOnly(p.Id);
            if (enter && ShopfrontEntryBlocker(p) is string shopfront)
            {
                CancelCityTravel();
                Say($"{PlaceTitle(p)} · 已到门口。{shopfront}");
                return;
            }
            if (enter && EntryClosedReason(p, intent.ActivityId) is string closed)
            {
                if (ReleaseClosedOpeningStockArrival()) return;
                if(!intent.NotifiedClosed){intent.NotifiedClosed=true;Say(closed.TrimEnd('。', '，')+"。已到门口，开门后会自动进入。手动移动可取消等待。");}
                return;
            }
            CityIntent=null;
            if (intent.ActivityId != null) RestoreOutingWalk(_cityActivities.FirstOrDefault(a => a.Id == intent.ActivityId));
            if (enter && Enter(p, intent.ActivityId)) CityPlaceEntered?.Invoke(p, intent.ActivityId);
            else CancelCitySleepTravel();
        }
        public bool SetCityFavorite(string placeId,bool favorite)
        {
            if(!City.HasPlace(placeId))return false;
            if(!favorite){_cityFavorites.Remove(placeId);return true;}
            if(_cityFavorites.Contains(placeId))return true;
            if(_cityFavorites.Count>=5)return Fail("最多收藏五个地点");_cityFavorites.Add(placeId);return true;
        }
        public void SetCityDefault(string placeId) {if(City.HasPlace(placeId))CityDefaultDestination=placeId;}
        public void SetCityShortcut(string placeId,bool agencySlot) {if(City.HasPlace(placeId)){if(agencySlot)CityAgencyShortcut=placeId;else _cityMarketShortcut=placeId;}}

        private MapPoint? CityActivityPlayerPosition()
        {
            var a=_cityActivities.LastOrDefault(x=>x.Active&&CurrentPlace?.Id==x.VenueId&&x.PlayerVenueRoute!=null);
            return a?.PlayerVenueRoute.Position(a.State == CityActivityPhase.Running && IsManualPlayActivity(a)
                ? ManualOperationTime(a) : Clock.Now.TotalMinutes);
        }
        private MapPoint CityActivityAnchor(Place venue,int seat)
        {
            double yaw=venue.Heading;
            if(Math.Abs(yaw)<.001)yaw=Math.Atan2(venue.EntranceX,venue.EntranceY)*180/Math.PI;
            double x=seat%2==0?-venue.Width*.27-1.15:-venue.Width*.27+1.15;
            double z=2.3+(seat/2)*1.7;
            if(venue.Business!="venue_restaurant"){x=(seat%3-1)*1.6;z=2.5+(seat/3)*1.8;}
            if(!venue.ExplicitEntrance)z=-1.7-(seat/3)*1.4;
            if (venue.ExplicitEntrance && LeisureRoomLayout.TrySpot(venue, seat, out var spot))
            {
                x = spot.X; z = spot.Z; yaw = venue.Heading;
            }
            var door=DoorOf(venue);double r=yaw*Math.PI/180;
            return new MapPoint(door.X+x*Math.Cos(r)+z*Math.Sin(r),door.Y-x*Math.Sin(r)+z*Math.Cos(r));
        }
        private CityRoute CityActivityLocalRoute(CityActivity a,MapPoint start,int seat,long now)
        {
            var venue=City.GetPlace(a.VenueId);var end=CityActivityAnchor(venue,seat);var door=DoorOf(venue);
            double yaw=venue.Heading;if(Math.Abs(yaw)<.001)yaw=Math.Atan2(venue.EntranceX,venue.EntranceY)*180/Math.PI;
            double r=yaw*Math.PI/180,tx=Math.Cos(r),ty=-Math.Sin(r),nx=Math.Sin(r),ny=Math.Cos(r);
            double lateral=(end.X-door.X)*tx+(end.Y-door.Y)*ty;
            // Use the clear entrance aisle, then approach the chair from its side instead of
            // crossing the dining table on a direct diagonal from the door.
            double aisle=venue.ExplicitEntrance?.6:-.6;
            var front=new MapPoint(door.X+nx*aisle,door.Y+ny*aisle);
            var side=new MapPoint(front.X+tx*lateral,front.Y+ty*lateral);
            bool alreadyAtBar = seat == 0 && IsBarWalkIn(a) && DistanceCity(start, end) < .18;
            var points=alreadyAtBar ? new[]{start,end} : new[]{start,front,side,end};
            if (venue.ExplicitEntrance && venue.Business=="venue_restaurant" && LeisureRoomLayout.TrySpot(venue,seat,out var dining))
            {
                double heading=venue.Heading*Math.PI/180;
                MapPoint RoomPoint(double x,double z) => new MapPoint(door.X+x*Math.Cos(heading)+z*Math.Sin(heading),
                    door.Y-x*Math.Sin(heading)+z*Math.Cos(heading));
                double approach=dining.Z+(dining.Facing==0?-.64:.64);
                points=new[]{start,RoomPoint(0,.6),RoomPoint(0,approach),RoomPoint(dining.X,approach),end};
            }
            var meters=Enumerable.Range(0,points.Length-1).Select(i=>DistanceCity(points[i],points[i+1])*City.TravelDistanceScale).ToArray();
            return new CityRoute{IntentId=a.Id+":seat:"+seat,TargetPlaceId=a.VenueId,Nodes=Array.Empty<string>(),
                X=points.Select(p=>p.X).ToArray(),Y=points.Select(p=>p.Y).ToArray(),Meters=meters,DepartMinute=now,
                ArriveMinute=alreadyAtBar ? now
                    : now + Math.Max(1, seat == 0 ? CityTravelTiming.PlayerMinutes(meters.Sum(),Vehicles.Walk)
                        : CityTravelTiming.NpcMinutes(meters.Sum(),Vehicles.Walk))};
        }
        private void TickCityActivities(long now, string startingAppointmentId = null)
        {
            if (!ManualActivityClockPaused) TickOldMarket(now);
            foreach(var a in _cityActivities.Where(a=>a.Active).ToArray())
            {
                var def=CityActivityService(a);
                if(def==null||!City.HasPlace(a.VenueId)){EndCityActivity(a,CityActivityPhase.Blocked,"场所配置失效；保留记录，不惩罚履约",now);continue;}
                var venue=City.GetPlace(a.VenueId);
                if (a.State == CityActivityPhase.Running && IsManualPlayActivity(a))
                {
                    if (_settlingManualActivity) ApplyCityActivityMidpoint(a, def, now);
                    continue;
                }
                if (a.State != CityActivityPhase.Running && (DistrictAccessBlocker(venue) != null || CityActivityRacingAccessBlocker(a.DefinitionId) != null))
                {
                    CancelLockedCityAppointment(a, now);
                    continue;
                }
                if(!a.Reminder && now>=a.ScheduledStart-Math.Max(30,CityTravelMinutes(venue))) {
                    a.Reminder = true;
                    object activityName = (object)VenueActivityNameCopy(def) ?? def.Name;
                    if (a.Participants.Length != 1 || IsRaceAidActivity(a.DefinitionId))
                        SayFormatted($"日程提醒 · {activityName} · {venue.Name}");
                }
                if (a.State!=CityActivityPhase.Running && CurrentPlace==venue) PrepareVenueCompanions(venue);
                bool participantsReady=true;
                if(CurrentPlace==venue&&a.PlayerVenueRoute==null&&now>=a.ScheduledStart-CityArrivalWindowMinutes)a.PlayerVenueRoute=CityActivityLocalRoute(a,PlayerPosition,0,now);
                bool playerReady=CurrentPlace==venue&&a.PlayerVenueRoute!=null&&now>=a.PlayerVenueRoute.ArriveMinute;
                bool immediateDeparture = IsRaceAidActivity(a.DefinitionId);
                foreach(var participant in a.Participants)
                {
                    var person=CityPersonState(participant.PersonId);
                    if(person==null) {participantsReady=false;EndCityActivity(a,CityActivityPhase.Blocked,"参与者记录缺失，暂缓活动",now);break;}
                    if(participant.Phase==CityParticipantPhase.NotDeparted)
                    {
                        if(person.VisitId!=null){participantsReady=false;continue;}
                        var route=PlanCityRoute(person,venue.Id,now,a.ScheduledStart-3,
                            participant.TravelTransportChosen?participant.TravelTransport:(VehicleKind?)null);
                        if(route==null){EndCityActivity(a,CityActivityPhase.Blocked,"参与者路线不可达；不按玩家爽约处理",now);break;}
                        participant.TravelTransportChosen=true;participant.TravelTransport=route.Transport;
                        if(immediateDeparture || IsQuickOuting(a) || now>=a.ScheduledStart-(route.ArriveMinute-now)-3)
                        {
                            var worker=Employees.FirstOrDefault(e=>PersonIdOf(e.Person)==participant.PersonId);
                            if(worker!=null&&EmployeeTrip(worker.Person.Id)!=null)
                            {EndCityActivity(a,CityActivityPhase.Blocked,"员工仍在已确认采购途中，请返程后改约；不扣消费与关系",now);break;}
                            if(worker!=null&&!a.EmployeeLeaveApproved&&EmployeeShiftOverlaps(worker.Person,now,a.ScheduledStart+a.Duration))
                            {EndCityActivity(a,CityActivityPhase.Blocked,"班次发生变化且未批准离岗，请改约下班后；不扣消费与关系",now);break;}
                            if(person.ActivityId!=null&&person.ActivityId!=a.Id)
                            {EndCityActivity(a,CityActivityPhase.Blocked,"参与者正在另一项活动，请重新约定时段",now);break;}
                            person.ActivityId=a.Id;participant.IntentId=route.IntentId;participant.DepartMinute=now;
                            if(person.LocationPlaceId==venue.Id && person.Route==null)participant.Phase=CityParticipantPhase.Waiting;
                            else {person.Route=route;person.LocationPlaceId=null;person.Task=CityPersonTask.Travelling;person.TaskLabel=route.Transport==VehicleKind.Taxi?"搭乘出租车赴约（个人支付）":"步行赴约";participant.Phase=CityParticipantPhase.Travelling;}
                            a.State=CityActivityPhase.Gathering;
                        }
                    }
                    if(participant.Phase==CityParticipantPhase.Travelling && person.Route==null && person.LocationPlaceId==venue.Id)
                    {
                        var anchor=CityActivityAnchor(venue,Array.IndexOf(a.Participants,participant)+1);
                        if(DistanceCity(new MapPoint(person.X,person.Y),anchor)>.1)
                        {person.Route=CityActivityLocalRoute(a,new MapPoint(person.X,person.Y),Array.IndexOf(a.Participants,participant)+1,now);participant.IntentId=person.Route.IntentId;participantsReady=false;}
                        else participant.Phase=CityParticipantPhase.Waiting;
                    }
                    if(participant.Phase!=CityParticipantPhase.Waiting&&participant.Phase!=CityParticipantPhase.Participating)participantsReady=false;
                    else {person.ActivityId=a.Id;person.Task=a.State==CityActivityPhase.Running?CityPersonTask.Participating:CityPersonTask.Waiting;}
                }
                if(!a.Active)continue;
                if(a.State!=CityActivityPhase.Running)
                {
                    if(now>a.ScheduledStart+CityArrivalWindowMinutes && CurrentPlace!=venue)
                    {EndCityActivity(a,participantsReady?CityActivityPhase.NoShow:CityActivityPhase.Blocked,participantsReady?"未在宽限时间内到场":"参与者未能准时到达，请改约；不扣关系",now);continue;}
                    if (now > a.ScheduledStart + CityArrivalWindowMinutes && !participantsReady)
                    { EndCityActivity(a, CityActivityPhase.Blocked, "同行者未能到齐，请改约；不扣消费与关系", now); continue; }
                    if((now<a.ScheduledStart && !a.RendezvousReady && !immediateDeparture)||!playerReady||!participantsReady)continue;
                    if (!CityVenueFits(venue, now, 1))
                    { EndCityActivity(a, CityActivityPhase.Cancelled, "场所已经打烊，尚未消费", now); continue; }
                    if (NpcVenueStaffingBlocker(venue,a) != null)
                    {
                        if (now > a.ScheduledStart + CityArrivalWindowMinutes)
                            EndCityActivity(a, CityActivityPhase.Blocked, "场所暂时无人值班，尚未消费", now);
                        continue;
                    }
                    if ((immediateDeparture || IsAutomaticMeal(a)) && !a.ServiceConfirmed)
                    {
                        a.ServiceConfirmed = true;
                        a.ServiceChoice = 0;
                    }
                    // Arriving with friends is not a purchase. Choose a service/menu at the venue first.
                    if (!a.ServiceConfirmed && !a.EntryPaid)
                    {
                        if (now > a.ScheduledStart + CityArrivalWindowMinutes && (!a.RendezvousReady || a.DefinitionId == SignHelpActivityId || IsOnsiteActivity(a)))
                            EndCityActivity(a, CityActivityPhase.Cancelled, IsOnsiteActivity(a) ? "等候时间已过，现场活动未开始，未扣费用"
                                : a.DefinitionId == SignHelpActivityId ? "等候时间已过，没能开始换招牌" : "本次等候结束，尚未选择服务，不扣消费", now);
                        continue;
                    }
                    if(!CityVenueFits(venue,now,a.Duration)){EndCityActivity(a,CityActivityPhase.Interrupted,"闭店前无法完成，未收整场费用，请改约",now);continue;}
                    if (!string.IsNullOrEmpty(a.EventGiftId) && !a.EventGiftDelivered && Backpack.GiftCount(a.EventGiftId) == 0)
                    { EndCityActivity(a,CityActivityPhase.Blocked,"约定的伴手礼不在背包，请取回后重新预约；尚未收餐费。",now);continue; }
                    if (a.DefinitionId == "social_70" && !HasOpenedComputerShop)
                    { EndCityActivity(a, CityActivityPhase.Blocked, "\u7535\u8111\u5e97\u5df2\u4e0d\u53ef\u7528", now); continue; }
                    if (ManualActivityClockPaused) continue;
                    if ((IsOutdoorMarketVisit(a) || IsInteractiveFishingActivity(a)) && a.Id != startingAppointmentId) continue;
                    Money cost = CityActivityEntryPrice(def, a.ServiceChoice, a);
                    string serviceTitle = a.ServiceConfirmed ? VenueServiceName(def, a.ServiceChoice) : def.Name;
                    if (!a.EntryPaid && !TryPayCityActivityEntry(a, cost, serviceTitle))
                    {EndCityActivity(a,CityActivityPhase.Cancelled,"开始时现金不足，未扣活动费",now);continue;}
                    a.PlayerStatsBefore=CityActivityPlayerStats();
                    a.EntryCostCents=cost.Cents;a.EntryCostRecorded=true;
                    foreach(var participant in a.Participants)
                    {
                        participant.ResultCaptured=true;
                        participant.RelationBefore=RelationPoints(participant.PersonId);
                        participant.TrustBefore=CityTrust(participant.PersonId);
                        participant.RelationGainTracked = true;
                        participant.RelationGained = 0;
                    }
                    a.EntryPaid=true;a.State=CityActivityPhase.Running;a.ActualStart=now;a.Stage=0;
                    if (IsManualPlayActivity(a)) a.ManualOperationMinute = now;
                    foreach(var participant in a.Participants){participant.Phase=CityParticipantPhase.Participating;var p=CityPersonState(participant.PersonId);p.Task=CityPersonTask.Participating;}
                    StartRacingBatchActivity(a, now);
                    StartSocialBatchActivity(a);
                    StartFishingActivity(a);
                    StartOutdoorBatch(a);
                    StartOnsitePlay(a);
                    StartParkRowing(a);
                    StartLeisurePlay(a);
                    foreach(var shop in _shops)shop.Sim.PlayerPresent=false;
                    if (a.ServiceConfirmed && a.ServiceChoice >= 0 && a.DefinitionId != "fishing" && !IsVenueSport(a)
                        && !IsCookTasting(a) && !IsAutomaticMeal(a) && a.DefinitionId != SignHelpActivityId)
                    {
                        if (IsBarWalkIn(a) || IsOldMarketVisit(a)) ChooseCityActivity(a.Id, a.ServiceChoice, out _);
                        else ChooseCityActivity(a.Id, a.ServiceChoice);
                    }
                    if (IsAutomaticMeal(a))
                        Say($"已入座，开始{serviceTitle}。");
                    else if (IsDrinkTasting(a))
                        Say($"开始{def.Name}。三杯尝完后，统一结算 {a.Duration} 分钟。");
                    else if (IsManualPlayActivity(a) && !IsOldMarketVisit(a))
                        SayFormatted($"开始{(object)VenueServiceNameCopy(def) ?? serviceTitle}。操作时暂停游戏时间，结束后结算。");
                    else if (!IsBarWalkIn(a) && !IsOldMarketVisit(a))
                        Say("开始"+serviceTitle+"："+def.StartText+"。世界时间和后台经营正常继续。");
                }
                // A service ending exactly at closing has fulfilled its full duration.
                if(CurrentPlace!=venue||now<a.ActualStart+a.Duration&&!CityVenueFits(venue,now,1)||_sleeping||IsWorking||IsGameOver)
                {EndCityActivity(a,CityActivityPhase.Interrupted,"离开场所或被必要状态中断，只保留已发生阶段",now);continue;}
                if (IsManualPlayActivity(a)) continue;
                long elapsed=now-a.ActualStart;
                ApplyCityActivityMidpoint(a, def, now);
                if(elapsed>=a.Duration)EndCityActivity(a,CityActivityPhase.Completed,def.EndText,now);
            }
            CompleteCityTravel();
        }

        private void ApplyCityActivityMidpoint(CityActivity a, CityActivityDefinition def, long now)
        {
            if (now - a.ActualStart < a.Duration / 3 || a.Stage >= 1) return;
            a.Stage = 1;
            if (!a.MealApplied)
            {
                a.MealApplied = true;
                var service = def.Service(a.ServiceChoice);
                Player.Hunger = Math.Min(100, Player.Hunger + service.Hunger);
                if (service.Energy < 0) Player.SpendEnergy(-service.Energy);
                else Player.Energy = Math.Min(Player.MaxEnergy, Player.Energy + service.Energy);
                Player.Mood = Math.Max(0, Math.Min(100, Player.Mood + service.Mood));
                Player.Nutrition = Math.Max(0, Math.Min(100, Player.Nutrition + service.Nutrition));
            }
            if (!IsManualPlayActivity(a)) Say(CityActivityMidText(a));
        }
        private void CancelLockedCityAppointment(CityActivity activity, long now)
        {
            bool racingLocked = CityActivityRacingAccessBlocker(activity.DefinitionId) != null;
            string reason = racingLocked
                ? "赛车尚未解锁，预约已取消。没有扣费，也不会影响关系"
                : "会面地点所在片区尚未开放，预约已取消。没有扣费，也不会影响关系";
            EndCityActivity(activity, racingLocked ? CityActivityPhase.Cancelled : CityActivityPhase.Blocked, reason, now);
            var task = _lifeTasks.FirstOrDefault(t => t.Activity == activity.Id);
            if (task != null) task.Done = true;
        }

        private void CancelLockedCityAppointmentsOnLoad()
        {
            foreach (var activity in _cityActivities.Where(a => a.Active && a.State != CityActivityPhase.Running
                && (CityActivityRacingAccessBlocker(a.DefinitionId) != null
                    || City.HasPlace(a.VenueId) && DistrictAccessBlocker(City.GetPlace(a.VenueId)) != null)).ToArray())
                CancelLockedCityAppointment(activity, Clock.Now.TotalMinutes);
        }
        public static string CityActivityChoiceText(CityActivityDefinition definition, string key, string marketSpeaker = null)
        {
            if (key == HoldHandsChoice) return "牵手";
            if (key == PersonalTalkChoice) return "聊聊心事";
            if (key == PersonalMomentChoice) return "专属相处";
            if (!int.TryParse(key, out int index) || index < 0 || definition?.Choices == null || index >= definition.Choices.Length) return null;
            string label = definition.Choices[index];
            return !string.IsNullOrEmpty(marketSpeaker) && label == "听旧设备故事"
                ? FriendChapter.MarketFriendTopic(marketSpeaker).Label : label;
        }

        // Leave room for optional interactions on top of the planned activity reward.
        public static int CityActivityRelationLimit(CityVenueService service) => Math.Max(5, Math.Min(10, service.Relation + 2));

        private int AwardCityActivityRelation(CityActivity activity, string personId, double amount)
        {
            var participant = activity.Participants.FirstOrDefault(p => p.PersonId == personId);
            var definition = CityActivityService(activity);
            if (participant == null || definition == null || amount <= 0) return 0;

            double current = RelationPoints(personId);
            int before = (int)Math.Floor(current);
            if (!participant.RelationGainTracked)
            {
                // Older in-progress activities may already have granted an arrival or interaction bonus.
                participant.RelationGained = participant.ResultCaptured ? Math.Max(0, current - participant.RelationBefore) : 0;
                participant.RelationGainTracked = true;
            }

            int limit = CityActivityRelationLimit(definition.Service(activity.ServiceChoice));
            double gain = Math.Min(amount, Math.Min(limit - participant.RelationGained, Npcs.MaxRelation - current));
            if (gain <= 0) return 0;

            AddRelation(personId, gain);
            participant.RelationGained += gain;
            return Relation(personId) - before;
        }

        private void AddSocialRelation(string personId, double amount)
        {
            var activity = RunningCityActivity;
            if (activity != null && CurrentPlace?.Id == activity.VenueId && activity.Participants.Any(p => p.PersonId == personId))
                AwardCityActivityRelation(activity, personId, amount);
            else
                AddRelation(personId, amount);
        }

        public bool ChooseCityActivity(string activityId, int choice)
        {
            if (!ChooseCityActivity(activityId, choice, out var detail)) return false;
            if (detail != null) Say(detail);
            return true;
        }

        public bool ChooseCityActivity(string activityId, int choice, out string detail)
        {
            detail = null;
            var a=_cityActivities.FirstOrDefault(x=>x.Id==activityId&&x.State==CityActivityPhase.Running);
            var def=CityActivityService(a);
            if (def == null || a.DefinitionId == SignHelpActivityId || IsOnsiteBasketball(a) || (IsAutomaticMeal(a) && !IsRestaurantMeal(a))
                || choice < 0 || choice >= def.Choices.Length || CurrentPlace?.Id != a.VenueId) return false;
            if (IsCookTasting(a) && choice > 0) return Fail("请在新菜试吃页面尝过菜后，再给罗师傅具体意见。");
            if (a.DefinitionId == "social_60" && choice == 3 && FishingActive && _fishing.Phase != FishingPhase.Ready)
                return Fail("请先处理当前鱼口或鱼获，再换钓位");
            if (a.ServiceConfirmed && choice < def.ServiceCount && choice != a.ServiceChoice) return false;
            string key=choice.ToString();
            if (a.Choices.Contains(key) && !OutdoorRepeatChoice(a, choice))
            {
                detail = "已经做过这个互动。";
                return true;
            }
            if (a.DefinitionId == "social_60" && choice > 0 && FishingActive && _fishing.Style != 0)
                return Fail("本场已选定相处方式。");
            string outdoorReply = null;
            if (!TryOutdoorChoice(a,choice,out outdoorReply)) return false;
            if (def.Id == "oldmarket_visit" && def.Choices[choice] == "听旧设备故事")
                a.MarketStorySpeaker = MarketStoryCompanion(a);
            a.Choices=a.Choices.Union(new[]{key}).ToArray();
            if(!a.MidApplied)
            {
                a.MidApplied=true;
                foreach(var p in a.Participants)
                {
                    if (!a.DefinitionId.StartsWith("social_", StringComparison.Ordinal)) AwardCityActivityRelation(a, p.PersonId, 1);
                    RememberSocial(p.PersonId,"活动中："+def.Choices[choice]);
                }
            }
            OnCityActivityChoice(a,choice);
            detail = outdoorReply ?? FishingInvitationChoiceReply(a, choice) ?? SocialBatchChoiceReply(a, choice);
            if (detail == null && choice < def.ServiceCount)
            {
                string progress = CityActivityMidText(a);
                if (!string.IsNullOrEmpty(progress))
                    detail = PresentText(NoticeRenderer, (FormattableString)$"{def.Choices[choice]}：{progress}");
            }
            return true;
        }
        public static bool CanEndCityActivity(CityActivity activity) => activity?.Active == true
            && (activity.State == CityActivityPhase.Running || activity.Participants.Length == 0 && !activity.HostPays
                || IsCircleVisit(activity) && activity.State == CityActivityPhase.Scheduled && !activity.EntryPaid
                    && string.IsNullOrEmpty(activity.PlayerIntentId)
                    && activity.Participants.All(p => p.Phase == CityParticipantPhase.NotDeparted));

        public bool CancelCityActivity(string id,bool early=false)
        {
            var a = _cityActivities.FirstOrDefault(activity => activity.Id == id);
            if (!CanEndCityActivity(a)) return false;
            if (a.State == CityActivityPhase.Running && IsVenueFootball(a))
                return SettleManualActivity(a, 0, CityActivityPhase.Interrupted, "已提前结束一对一足球");
            if (a.State == CityActivityPhase.Running && UsesManualVenuePass(a))
                return SettleManualAttempts(a, UsedManualAttempts(a));
            if (a.State == CityActivityPhase.Running && IsParkRowing(a))
                return SettleParkRowing(a);
            if (a.State == CityActivityPhase.Running && MarketHuntMinutes(a) > 0)
                return SettleManualActivity(a, MarketHuntMinutes(a), CityActivityPhase.Interrupted, "已提前离开，按用掉的淘货次数结算时间。");
            bool freeWalk = IsParkWalk(CityActivityService(a)) && a.EntryCostCents == 0;
            EndCityActivity(a,a.State==CityActivityPhase.Running?CityActivityPhase.Interrupted:CityActivityPhase.Cancelled,
                IsInteractiveFishingActivity(a) && a.EntryPaid ? "已收竿，带走的鱼获仍在背包"
                    : freeWalk ? a.State == CityActivityPhase.Running ? "已提前结束散步" : "已取消散步"
                    : a.EntryPaid ? "提前离开，已支付的费用和已发生的阶段效果保留"
                    : "提前取消：未发生消费，不扣整场费用", Clock.Now.TotalMinutes);
            if(CityIntent?.ActivityId==id){StopTrip();CancelCityTravel();}
            return true;
        }
        private void EndCityActivity(CityActivity a,CityActivityPhase phase,string reason,long now)
        {
            if(!a.Active)return;
            if (IsQuickOuting(a) && phase == CityActivityPhase.NoShow)
            {
                phase = CityActivityPhase.Cancelled;
                reason = "临时没能碰面，改天再约吧。";
            }
            if (phase == CityActivityPhase.Completed && (!OutdoorCompletionReady(a) || !LifeActivityReady(a)||!OnsiteCompletionReady(a)
                || a.DefinitionId == SignHelpActivityId && !a.SignHelpSecured))
            { phase = CityActivityPhase.Interrupted; reason = "现场任务提前结束"; }
            double relationProgress = 1;
            if (a.State == CityActivityPhase.Running && a.ActualStart >= 0 && a.Participants.Length > 0
                && (phase == CityActivityPhase.Interrupted || phase == CityActivityPhase.Completed && UsesManualVenuePass(a)))
            {
                double progress = IsManualPlayActivity(a) ? ManualParticipationProgress(a, now)
                    : (now - a.ActualStart) / (double)Math.Max(1, a.Duration);
                relationProgress = Math.Max(0, Math.Min(1, progress));
                a.HasPartialSettlement = phase == CityActivityPhase.Interrupted || relationProgress < 1;
                a.PartialSettlementProgress = relationProgress;
            }
            double routeTime = IsManualPlayActivity(a) ? ManualOperationTime(a) : now;
            if(CurrentPlace?.Id==a.VenueId&&a.PlayerVenueRoute!=null)_free=a.PlayerVenueRoute.Position(routeTime);
            if (a.VenueId == OldMarketVenueId && IsManualPlayActivity(a)) _oldMarket.LastMinute = now;
            if (phase == CityActivityPhase.Completed && a.EntryPaid) RememberMarketReturn(a);
            a.State=phase;a.ActualEnd=now;a.EndReason=reason;a.Stage=phase==CityActivityPhase.Completed?2:a.Stage;
            if(CityIntent?.ActivityId==a.Id&&CityIntent.Id==a.PlayerIntentId){StopTrip();CancelCityTravel();}
            if(phase==CityActivityPhase.Completed&&!a.RewardApplied)
            {
                a.RewardApplied=true;var def=CityActivityService(a);
                CompletePartnerDate(a);
                var service = def.Service(a.ServiceChoice);
                ApplyBarBuzz(service.Alcohol, now);
                SettleAmusementPrize(a);
                foreach(var participant in a.Participants)
                {
                    if (service.Alcohol > 0 && participant.Phase == CityParticipantPhase.Participating && CitySamePlace(participant.PersonId))
                        ApplyPersonBarBuzz(participant.PersonId, service.Alcohol, now);
                    AwardCityActivityRelation(a, participant.PersonId, service.Relation * relationProgress);_cityTrust[participant.PersonId]=CityTrust(participant.PersonId)+1;
                    _outingDay[participant.PersonId]=Clock.Today.TotalDays;
                    _lifeContact[participant.PersonId]=now;
                    RememberSocial(participant.PersonId,"实际完成"+def.Name+"。"+reason);
                    RememberOuting(a, participant.PersonId);
                }
                Player.Health=Math.Max(0,Math.Min(100,Player.Health+service.Health));
                Player.ChangeStress(-Math.Max(0, service.Mood) * .5);
                Player.Charm=Math.Min(100,Player.Charm+service.Charm);
                Player.Intelligence=Math.Min(100,Player.Intelligence+service.Intelligence);
                SettleTableIntroduction(a);
                ApplyKaraokeSongRewards(a);
                RecordCommunityOuting(a);
                OnCityActivityCompleted(a);
                CompleteRacingBatchActivity(a);
                CompleteSocialBatchActivity(a);
                CompleteLifeActivity(a);
                CompleteFishingInvitation(a);
                CompleteOutdoorBatch(a);
                CompleteOnsitePlay(a);
            }
            else if (phase == CityActivityPhase.Interrupted && a.HasPartialSettlement && a.PartialSettlementProgress > 0 && !a.RewardApplied
                && CityActivityService(a) is CityActivityDefinition partialDefinition)
            {
                double reward = partialDefinition.Service(a.ServiceChoice).Relation * a.PartialSettlementProgress;
                foreach (var participant in a.Participants)
                {
                    AwardCityActivityRelation(a, participant.PersonId, reward);
                    if (IsInteractiveFishingActivity(a)) RememberOuting(a, participant.PersonId);
                }
            }
            SettleRelationshipStoryOuting(a, phase);
            RecordActivityFarewells(a, phase);
            RecordCompetitionOuting(a, phase);
            var billiards = _leisurePlay?.ActivityId == a.Id ? _leisurePlay.Billiards : null;
            EndLeisurePlay(a);
            EndFishingActivity(a);
            CaptureVenueCommunityResult(a, phase, billiards);
            foreach(var participant in a.Participants)
            {
                participant.Phase=CityParticipantPhase.Left;
                var p=CityPersonState(participant.PersonId);
                if(p!=null&&p.ActivityId==a.Id)
                {
                    if(p.Route!=null&&p.Route.IntentId==participant.IntentId)
                    {var position=p.Route.Position(routeTime);p.X=position.X;p.Y=position.Y;p.Route=null;p.LocationPlaceId=null;}
                    ReleaseCityActivityPerson(p, now);
                    if(participant.WorkForEmployer)
                    {
                        var worker=Employees.FirstOrDefault(e=>PersonIdOf(e.Person)==participant.PersonId);
                        if(worker?.Shop!=null&&worker.Person.OnDuty(Clock.Now))
                        {if(worker.Person.Schedule==null)worker.Person.Schedule=new EmployeeSchedule();worker.Person.Schedule.WorkTravelTarget=worker.Shop.Place.Id;}
                    }
                }
                _appointments.RemoveAll(x=>x.NpcId==participant.PersonId && Math.Abs((long)x.Day*1440+x.StartMinute-a.ScheduledStart)<240);
            }
            ReturnVenueCommunityCompanions(a);
            RememberGardenParty(a, phase);
            if (phase == CityActivityPhase.NoShow)
            {
                string name = CityActivityService(a)?.Name ?? "预约活动";
                foreach (var participant in a.Participants)
                {
                    string id = participant.PersonId;
                    participant.RelationBefore = Relation(id);
                    participant.TrustBefore = CityTrust(id);
                    AddRelation(id, -NoShowRelationPenalty);
                    if (participant.TrustBefore > 0) _cityTrust[id] = participant.TrustBefore - 1;
                    participant.RelationAfter = Relation(id);
                    participant.TrustAfter = CityTrust(id);
                    participant.ResultCaptured = true;
                    RememberSocial(id, $"约好一起参加「{name}」，对方到场等候，你未赴约。");
                }
                a.SettlementSummary = $"你{reason}。本次未扣活动费。";
                Say($"未赴约 · {name}。");
                return;
            }
            if (a.EntryPaid && (phase==CityActivityPhase.Completed || phase==CityActivityPhase.Interrupted))
            {
                var def=CityActivityService(a);
                a.PlayerStatsAfter=CityActivityPlayerStats();
                string attendance=a.Participants.Length==0?"你独自":"你和"+string.Join("、",a.Participants.Select(p=>CityPerson(p.PersonId)?.Name??"朋友"));
                string route = VenueServiceName(def, Math.Max(0, a.ServiceChoice));
                string serviceSummary = IsParkWalk(def) && a.EntryCostCents == 0 ? "散步路线：" + route
                    : "本次服务：" + route + " · 支出 " + (a.EntryCostRecorded ? Money.FromCents(a.EntryCostCents) : Money.FromYuan(def?.PriceYuan ?? 0));
                var lines=new List<string> {attendance+"在"+City.GetPlace(a.VenueId).Name+"参加了"+(def?.Name??"活动")+"。",
                    serviceSummary,
                    "体验时长："+Math.Max(0,now-a.ActualStart)+" 分钟", ""};
                if (!string.IsNullOrEmpty(a.EventSettlementNote)) lines.Add(a.EventSettlementNote);
                lines.Add("你的变化（含这段时间的正常消耗）：");
                for(int i=0;i<CityActivityStatNames.Count;i++)
                {
                    double after=a.PlayerStatsAfter[i];
                    if(a.PlayerStatsBefore!=null && a.PlayerStatsBefore.Length==CityActivityStatNames.Count)
                    {
                        double before=a.PlayerStatsBefore[i]; double delta=Math.Round(after-before,1);
                        lines.Add(CityActivityStatNames[i]+" "+before.ToString("0.#")+" → "+after.ToString("0.#")
                            +"（"+(delta>0?"+":"")+delta.ToString("0.#")+"）");
                    }
                    else lines.Add(CityActivityStatNames[i]+"："+after.ToString("0.#"));
                }
                lines.Add("");
                foreach(var participant in a.Participants)
                {
                    participant.RelationAfter=RelationPoints(participant.PersonId); participant.TrustAfter=CityTrust(participant.PersonId);
                    string name=CityPerson(participant.PersonId)?.Name??"朋友";
                    lines.Add(name+"：");
                    if(participant.ResultCaptured)
                    {
                        double delta = participant.RelationAfter - participant.RelationBefore;
                        lines.Add($"好感 {participant.RelationBefore:0.#} → {participant.RelationAfter:0.#}"
                            + (delta == 0 && participant.RelationAfter >= Npcs.MaxRelation ? "（已满）" : $"（{delta:+0.#;-0.#;0}）"));
                        lines.Add("履约信任 "+participant.TrustBefore+" → "+participant.TrustAfter);
                    }
                    else lines.Add($"当前好感 {participant.RelationAfter:0.#} · 履约信任 {participant.TrustAfter}");
                    if (a.HasPartialSettlement) lines.Add($"活动进度 {a.PartialSettlementProgress:P0}，基础好感按比例结算。");
                    else if (phase == CityActivityPhase.Completed) lines.Add("共同经历已记入人脉记录。");
                    if (!IsCircleVisit(a) && phase == CityActivityPhase.Completed && FriendOf(participant.PersonId)?.LastPlayed == now && IsMet(participant.PersonId))
                        lines.Add("已互留联系方式 · 按 K 可再约。");
                    lines.Add("");
                }
                var interactions=a.Choices.Select(key=>CityActivityChoiceText(def,key,a.MarketStorySpeaker)).Where(text=>text!=null).ToArray();
                if(interactions.Length>0)lines.Add((a.Participants.Length==0?"体验内容：":"一起做过：")+string.Join("、",interactions));
                lines.Add(reason);
                a.SettlementSummary=string.Join("\n",lines);
                CityActivitySettled?.Invoke(a.Id);
            }
            SayFormatted($"{reason}");
        }

        private void ReleaseCityActivityPerson(CityPersonState person, long now)
        {
            person.ActivityId = null;
            if (person.Route != null) return;
            if (person.LocationPlaceId == person.WorkPlaceId && AuthoredCityWorkAt(person, now))
            {
                person.Task = CityPersonTask.Working;
                person.TaskLabel = "当班工作";
            }
            else
            {
                person.Task = person.LocationPlaceId == person.HomePlaceId ? CityPersonTask.Home : CityPersonTask.Leisure;
                person.TaskLabel = person.Task == CityPersonTask.Home ? "在家休息" : null;
            }
        }

        public static IReadOnlyList<string> CityActivityStatNames { get; } = Array.AsReadOnly(new[] { "饱腹", "精力", "心情", "健康", "魅力", "见识", "营养" });

        private double[] CityActivityPlayerStats() => new double[] {
            Player.Hunger,Player.Energy,Player.Mood,Player.Health,Player.Charm,Player.Intelligence,Player.Nutrition
        };

        private void MigrateCityAppointments()
        {
            foreach(var old in _appointments.ToArray())
            {
                string source="legacy_appointment:"+old.NpcId+":"+old.Day+":"+(int)old.Slot;
                if(_cityActivities.Any(a=>a.SourceId==source))continue;
                long start=(long)old.Day*1440+old.StartMinute;
                var a=new CityActivity{Id="activity_"+_nextCityActivity++,DefinitionId="dinner",VenueId="life_restaurant",SourceId=source,
                    ScheduledStart=start,Duration=60,State=start+CityArrivalWindowMinutes<Clock.Now.TotalMinutes?CityActivityPhase.NoShow:CityActivityPhase.Scheduled,
                    EndReason=start+CityArrivalWindowMinutes<Clock.Now.TotalMinutes?"迁移时预约已过期，保留历史且不重新消费":null,
                    Participants=new[]{new CityActivityParticipant{PersonId=old.NpcId}}};
                _cityActivities.Add(a);
            }
        }
    }
}
