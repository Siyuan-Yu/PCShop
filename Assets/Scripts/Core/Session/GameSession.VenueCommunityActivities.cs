using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public enum VenueCommunityKind { Fishing, Billiards, Cinema, Football, Golf, Fitness, Restaurant, Market, Racing, FiveAside, Karaoke, Bar }

    public sealed class VenueCommunityService
    {
        public CityActivityDefinition Definition;
        public int Choice;
        public string Name => GameSession.VenueServiceName(Definition, Choice);
    }

    public sealed partial class GameSession
    {
        private const string VenueCommunityServicePrefix = "walk-in:venue-community:";

        private sealed class VenueCommunityProfile
        {
            public readonly VenueCommunityKind Kind;
            public readonly string Title, Funding, Exposure;
            public readonly int MinimumFee, Capacity, Duration, Hour;

            public VenueCommunityProfile(VenueCommunityKind kind, string title, string funding, string exposure,
                int minimumFee, int capacity, int duration, int hour)
            {
                Kind = kind;
                Title = title;
                Funding = funding;
                Exposure = exposure;
                MinimumFee = minimumFee;
                Capacity = capacity;
                Duration = duration;
                Hour = hour;
            }
        }

        private static readonly VenueCommunityProfile FishingCommunity = new(VenueCommunityKind.Fishing,
            "周末钓鱼会", "租竿、鱼饵和鱼获奖品", "回收柜台与鱼获告示", 1200, 8, 165, 10);
        private static readonly VenueCommunityProfile BilliardsCommunity = new(VenueCommunityKind.Billiards,
            "街坊台球短局", "球台与轮换场次", "前台对阵告示", 1000, 8, 105, 16);
        private static readonly VenueCommunityProfile CinemaCommunity = new(VenueCommunityKind.Cinema,
            "街坊放映场", "电影票与放映场次", "取票处与开场鸣谢", 2000, 12, 140, 16);
        private static readonly VenueCommunityProfile FootballCommunity = new(VenueCommunityKind.Football,
            "街坊一对一足球赛", "球场与比赛器材", "球场签到与比分告示", 2000, 12, 100, 15);
        private static readonly VenueCommunityProfile GolfCommunity = new(VenueCommunityKind.Golf,
            "近旗挑战", "练习球与球位", "休息区与成绩告示", 3000, 8, 165, 14);
        private static readonly VenueCommunityProfile FitnessCommunity = new(VenueCommunityKind.Fitness,
            "街坊健身小组", "器材、饮水和体验名额", "健身场签到板", 1000, 10, 85, 10);
        private static readonly VenueCommunityProfile RestaurantCommunity = new(VenueCommunityKind.Restaurant,
            "街坊试菜小桌", "试吃食材和座位", "接待处与试吃菜单", 1000, 8, 100, 17);
        private static readonly VenueCommunityProfile MarketCommunity = new(VenueCommunityKind.Market,
            "旧物主题寻宝日", "淘货体验与鉴别台", "活动地图和接待柜台", 1000, 10, 105, 15);
        private static readonly VenueCommunityProfile RacePracticeCommunity = new(VenueCommunityKind.Racing,
            "车友练习日", "练习时段、计时和补给", "接待与维修区鸣谢", 5000, 10, 105, 15);
        private static readonly VenueCommunityProfile RaceMeetCommunity = new(VenueCommunityKind.Racing,
            "赛道观赛与挑战日", "赛场补给与观赛席", "观赛区与赛程告示", 8000, 14, 105, 15);
        private static readonly VenueCommunityProfile FiveAsideCommunity = new(VenueCommunityKind.FiveAside,
            "街坊五人制足球赛", "球场、器材和报名名额", "报名告示和开场鸣谢", 2000, 16, 155, 16);
        private static readonly VenueCommunityProfile KaraokeCommunity = new(VenueCommunityKind.Karaoke,
            "街坊点歌夜", "包间与点歌名额", "点歌单署名和开场鸣谢", 1500, 12, 115, 19);
        private static readonly VenueCommunityProfile BarCommunity = new(VenueCommunityKind.Bar,
            "街坊试饮夜", "饮品材料和试饮批次", "试饮桌牌署名和现场鸣谢", 1500, 12, 95, 19);

        private static VenueCommunityProfile VenueCommunityAt(Place venue) => venue?.Id switch
        {
            FishingVenueId => FishingCommunity,
            OldMarketVenueId => MarketCommunity,
            LifeFitnessPlace => FitnessCommunity,
            CityLifeCatalog.PenaltyVenueId => FootballCommunity,
            CityLifeCatalog.FiveAsideVenueId => FiveAsideCommunity,
            CityLifeCatalog.BilliardsVenue => BilliardsCommunity,
            CityLifeCatalog.CommunityCinema or CityLifeCatalog.ParkCinema => CinemaCommunity,
            "race_0" or "race_1" => RacePracticeCommunity,
            "race_2" or "race_3" => RaceMeetCommunity,
            _ => venue?.Business switch
            {
                "venue_golf" => GolfCommunity,
                "venue_restaurant" => RestaurantCommunity,
                "venue_ktv" => KaraokeCommunity,
                "venue_bar" => BarCommunity,
                _ => null
            }
        };

        public VenueCommunityKind? VenueCommunityType(Place venue) => VenueCommunityAt(venue)?.Kind;
        public bool IsVenueCommunityParticipant(CityActivity activity) =>
            activity?.SourceId?.StartsWith(VenueCommunityServicePrefix, StringComparison.Ordinal) == true;

        private bool VenueCommunityOpen(Place venue, VenueCommunityProfile profile, long start, int duration)
        {
            var track = RaceTracks.Get(venue.Id);
            if (track == null) return CityVenueFits(venue, start, duration);
            var raceDay = new GameDate((int)(start / 1440));
            if (profile == RaceMeetCommunity && RacingSchedule.On(raceDay) == RaceMeeting.None) return false;
            int minute = (int)(start % 1440);
            return track.IsOpenAt(minute) && minute + duration <= track.CloseMinute;
        }

        public VenueSponsorship ActiveVenueCommunity(Place venue) =>
            venue == null ? null : _venueSponsorships.LastOrDefault(a => a.VenueId == venue.Id && !a.Completed);

        public Money VenueCommunityRegistrationFee(Place venue, bool sponsored = false) =>
            sponsored ? Money.Zero : Money.FromCents(VenueCommunityServices(venue)
                .Select(service => VenueServicePayment(service.Definition, service.Choice, 1, false).Cents)
                .DefaultIfEmpty(0).Min());

        public string RegisterVenueCommunity(Place venue)
        {
            if (!HasVenueSponsorship(venue) || CurrentPlace != venue) return "请到场所现场报名。";
            var activity = ActiveVenueCommunity(venue);
            if (activity?.PlayerRegistered == true) return null;
            if (activity == null)
            {
                if (VenueSponsorContact(venue) == null) return "现在没有工作人员可以报名。";
                var plan = PlanVenueSponsorship(venue, true);
                if (plan is not { Starts: >= 0 }) return "近期找不到足够街坊有空的时段。";
                activity = CreateVenueCommunity(venue, plan, plan.BaseGuests);
            }

            var fee = VenueCommunityRegistrationFee(venue, activity.FeeCents > 0);
            if (fee.IsPositive && !Ledger.TryDebit(Clock.Today, "城市活动", fee, activity.Title + " · 报名预付",
                VenueCommunityRegistrationLedger(activity, "报名预付")))
                return $"报名需预付 {fee}，可用现金不足。";
            activity.RegistrationCreditCents = fee.Cents;
            activity.PlayerRegistered = true;
            if (!_venueSponsorships.Contains(activity)) _venueSponsorships.Add(activity);
            Say(activity.Title + "已报名，时间已记入日程。" + (fee.IsPositive ? $"已预付 {fee}，到场抵扣。" : ""));
            return null;
        }

        private static LedgerAttribution VenueCommunityRegistrationLedger(VenueSponsorship activity, string action) =>
            new LedgerAttribution(LedgerBusinessKind.Personal, activityId: activity.Id,
                sourceEventId: activity.Id + ":" + action, transactionKind: action);

        private void SettleVenueCommunityRegistration(VenueSponsorship activity, long appliedCents = 0)
        {
            long refundCents = Math.Max(0, activity.RegistrationCreditCents - appliedCents);
            activity.RegistrationCreditCents = 0;
            if (refundCents == 0) return;
            var refund = Money.FromCents(refundCents);
            Ledger.Credit(Clock.Today, "城市活动退款", refund, activity.Title + " · 退回未使用的预付款",
                VenueCommunityRegistrationLedger(activity, "报名退款"));
            Say(activity.Title + "退回预付款 " + refund + "。");
        }

        private bool TryPayCityActivityEntry(CityActivity activity, Money price, string title)
        {
            var community = VenueCommunityOf(activity);
            long credit = community?.RegistrationCreditCents ?? 0;
            var due = Money.FromCents(Math.Max(0, price.Cents - credit));
            if (due.IsPositive && !Ledger.TryDebit(Clock.Today, "城市活动", due, title,
                new LedgerAttribution(LedgerBusinessKind.Personal, activityId: activity.Id,
                    sourceEventId: activity.Id + ":entry", transactionKind: "活动消费")))
                return false;
            if (credit > 0) SettleVenueCommunityRegistration(community, price.Cents);
            return true;
        }

        private VenueSponsorship CreateVenueCommunity(Place venue, VenueSponsorPlan plan, int invited)
        {
            return new VenueSponsorship
            {
                Id = VenueSponsorPrefix + Guid.NewGuid().ToString("N"),
                VenueId = venue.Id, Title = plan.Title, Starts = plan.Starts, Ends = plan.Starts + plan.Duration,
                ContactId = VenueSponsorContact(venue)?.PersonId,
                DispatchedCount = invited, Guests = plan.Guests.Take(invited + 3).ToArray()
            };
        }

        public VenueCommunityService[] VenueCommunityServices(Place venue)
        {
            var kind = VenueCommunityType(venue);
            if (kind is null or VenueCommunityKind.Fitness or VenueCommunityKind.Racing or VenueCommunityKind.FiveAside)
                return Array.Empty<VenueCommunityService>();
            var regular = CityLifeCatalog.Activities.Where(a => a.VenueId == venue.Id && !a.EventOnly);
            var choices = kind switch
            {
                VenueCommunityKind.Fishing => regular.Where(a => a.Id == FishingCatalog.Passes[0].Id),
                VenueCommunityKind.Football => regular.Where(a => a.Id == CityLifeCatalog.FootballPenaltyId),
                VenueCommunityKind.Golf => CityLifeCatalog.SportPasses(venue.Id).Take(1),
                VenueCommunityKind.Billiards or VenueCommunityKind.Market => regular.Take(1),
                VenueCommunityKind.Bar => regular.Where(IsBarDrinkService).Take(2),
                _ => regular.Take(4)
            };
            return choices.SelectMany(def => Enumerable.Range(0, def.ServiceCount)
                .Select(i => new VenueCommunityService { Definition = def, Choice = i })).ToArray();
        }

        public string VenueCommunityPlayBlocker(VenueSponsorship activity)
        {
            if (activity == null || !_venueSponsorships.Contains(activity) || CurrentPlace?.Id != activity.VenueId) return "请到场参加。";
            if (!activity.Running || activity.Completed) return "等街坊到齐后再开始。";
            if (IsGameOver || IsWorking || _sleeping || Racing || CityActivityExclusive) return "请先结束当前活动。";
            return null;
        }

        public static int VenueMarketTheme(long starts) =>
            (int)(starts / (7 * 1440) % OldMarketHuntCatalog.Stalls.Length);

        public int ActiveVenueMarketTheme => IsVenueCommunityParticipant(RunningCityActivity)
            && CurrentPlace?.Id == OldMarketVenueId && ActiveVenueCommunity(CurrentPlace) is VenueSponsorship activity
                ? VenueMarketTheme(activity.Starts) : 0;

        private CityPersonState[] VenueCommunityCompanions(VenueSponsorship activity, int minutes)
        {
            long now = Clock.Now.TotalMinutes;
            var kind = VenueCommunityType(CurrentPlace);
            int seats = kind is VenueCommunityKind.Cinema or VenueCommunityKind.Restaurant or VenueCommunityKind.Karaoke ? 3
                : kind is VenueCommunityKind.Football or VenueCommunityKind.Billiards
                    or VenueCommunityKind.Market or VenueCommunityKind.Bar or VenueCommunityKind.Golf or VenueCommunityKind.Fishing ? 1 : 0;
            return PeopleInPlace(CurrentPlace.Id).Where(p => p.ActivityId == activity.Id
                    && activity.Arrived.Contains(p.PersonId)
                    && !RaceInviteOverlaps(p.PersonId, now, now + minutes))
                .OrderBy(p => activity.PlayedTogether.Contains(p.PersonId)).Take(seats).ToArray();
        }

        public string[] VenueCompanionIds(VenueSponsorship activity, int minutes) =>
            VenueCommunityCompanions(activity, minutes).Select(p => p.PersonId).ToArray();

        public Money VenueCommunityServiceDue(VenueSponsorship activity, VenueCommunityService service) =>
            VenueCommunityServiceDue(activity, service, VenueCommunityCompanions(activity, service.Definition.Minutes).Length + 1);

        private Money VenueCommunityServiceDue(VenueSponsorship activity, VenueCommunityService service, int people) =>
            activity.FeeCents > 0 ? Money.Zero : Money.FromCents(Math.Max(0,
                VenueServicePayment(service.Definition, service.Choice, people, false).Cents - activity.RegistrationCreditCents));

        public bool BeginVenueCommunityService(VenueSponsorship activity, VenueCommunityService service)
        {
            if (VenueCommunityPlayBlocker(activity) is string blocker) return Fail(blocker);
            if (service == null || !VenueCommunityServices(CurrentPlace)
                .Any(x => x.Definition.Id == service.Definition.Id && x.Choice == service.Choice))
                return Fail("该场次不提供这项活动。");
            var def = service.Definition;
            var now = Clock.Now.TotalMinutes;
            if (!CityVenueFits(CurrentPlace, now, def.Minutes)) return Fail("距离场所打烊太近，无法开始");
            bool sponsored = activity.FeeCents > 0;
            var kind = VenueCommunityType(CurrentPlace);
            var companions = VenueCommunityCompanions(activity, def.Minutes);
            if (companions.Length == 0 && kind is VenueCommunityKind.Football or VenueCommunityKind.Billiards)
                return Fail("当前没有可一起参加的街坊。");
            var cost = VenueCommunityServiceDue(activity, service, companions.Length + 1);
            if (cost.IsPositive && !Ledger.CanAfford(cost)) return Fail($"现金不足，需要支付 {cost}");

            foreach (var person in companions)
            {
                person.ActivityId = null;
                person.Task = CityPersonTask.Waiting;
            }
            var booking = ScheduleCityActivityAt(def.Id, companions.Select(p => p.PersonId), now, false,
                VenueCommunityServicePrefix + activity.Id + "/" + _nextCityActivity, null, startOnSite: true);
            if (booking != null)
            {
                booking.HostPays = sponsored;
                booking.ServiceDefinitionId = def.Id;
                booking.ServiceChoice = service.Choice;
                booking.ServiceConfirmed = true;
                PrepareVenueCompanions(CurrentPlace, booking.Id);
                TickCityActivities(now, booking.Id);
                if (booking.State == CityActivityPhase.Running)
                {
                    activity.PlayerRegistered = true;
                    activity.PlayerJoined = true;
                    activity.PlayedTogether = activity.PlayedTogether.Concat(companions.Select(p => p.PersonId)).Distinct().ToArray();
                    if (sponsored && kind == VenueCommunityKind.Market && !activity.MarketPassGranted
                        && _marketHunt.Remaining == 0 && _marketHunt.Pending == null)
                    {
                        _marketHunt.Tier = 0;
                        _marketHunt.PassSize = _marketHunt.Remaining = OldMarketHuntCatalog.PassSizes[0];
                        activity.MarketPassGranted = true;
                        Say("本场赞助包含一次基础淘货。");
                    }
                    return true;
                }
                if (booking.Active) EndCityActivity(booking, CityActivityPhase.Cancelled, "现场活动未能开始", now);
            }
            foreach (var person in companions)
                if (person.ActivityId == null && person.Route == null && person.LocationPlaceId == activity.VenueId)
                {
                    person.ActivityId = activity.Id;
                    person.Task = CityPersonTask.Participating;
                    person.TaskLabel = activity.Title;
                }
            return false;
        }

        private void ReturnVenueCommunityCompanions(CityActivity service)
        {
            var activity = VenueCommunityOf(service);
            if (activity is not { Running: true, Completed: false }) return;
            foreach (var participant in service.Participants)
            {
                var person = CityPersonState(participant.PersonId);
                if (person?.ActivityId != null || person?.Route != null || person?.LocationPlaceId != activity.VenueId) continue;
                person.ActivityId = activity.Id;
                person.Task = CityPersonTask.Participating;
                person.TaskLabel = activity.Title;
            }
        }

        private VenueSponsorship VenueCommunityOf(CityActivity service)
        {
            if (!IsVenueCommunityParticipant(service)) return null;
            string id = service.SourceId.Substring(VenueCommunityServicePrefix.Length).Split('/')[0];
            return _venueSponsorships.FirstOrDefault(a => a.Id == id);
        }

        public CityActivity[] VenueCommunitySettledServices(VenueSponsorship activity)
        {
            string prefix = VenueCommunityServicePrefix + activity.Id + "/";
            return _cityActivities.Where(service => service.SourceId?.StartsWith(prefix, StringComparison.Ordinal) == true
                && service.State is CityActivityPhase.Completed or CityActivityPhase.Interrupted
                && !string.IsNullOrEmpty(service.SettlementSummary)).ToArray();
        }

        public bool DoVenueFitnessRound(VenueSponsorship activity, int mode)
        {
            if (VenueCommunityPlayBlocker(activity) is string blocker) return Fail(blocker);
            if (CurrentPlace?.Id != LifeFitnessPlace || mode is < 0 or > 2 || activity.FitnessRounds >= 3)
                return Fail("本次训练当前不可开始。");
            if (Player.Energy < (mode == 1 ? 6 : 3)) return Fail("精力不足，先休息一下。");
            if (Clock.Now.TotalMinutes + 10 > activity.Ends) return Fail("本次活动快结束了。");
            var before = CityActivityPlayerStats();
            AdvanceClock(10);
            if (CurrentPlace?.Id != LifeFitnessPlace || IsGameOver) return false;
            ApplyFitnessRound(mode);
            CaptureVenueCommunityPlayerChanges(activity, before);
            activity.FitnessRounds++;
            activity.PlayerRegistered = true;
            activity.PlayerJoined = true;
            activity.PlayerResult = $"完成训练 {activity.FitnessRounds} / 3 轮";
            if (activity.FitnessRounds == 3) Say("和街坊一起完成了三轮训练。");
            return true;
        }

        private void ApplyFitnessRound(int mode)
        {
            if (mode == 3) { Player.Energy = Math.Min(Player.MaxEnergy, Player.Energy + 3); return; }
            Player.SpendEnergy(mode == 1 ? 6 : 3);
            Player.Health = Math.Min(100, Player.Health + (mode == 1 ? 2 : 1));
        }

        private void CaptureVenueCommunityResult(CityActivity service, CityActivityPhase phase, BilliardsPlay billiards)
        {
            if (phase != CityActivityPhase.Completed || !IsVenueCommunityParticipant(service)) return;
            string id = service.SourceId.Substring(VenueCommunityServicePrefix.Length).Split('/')[0];
            var activity = _venueSponsorships.FirstOrDefault(a => a.Id == id);
            if (activity == null) return;
            if (billiards != null)
                activity.PlayerResult = $"台球比分　你 {billiards.PlayerScore} : {billiards.OpponentScore} {billiards.OpponentName}";
            else if (VenueSport(service) == "golf" && _onsitePlays.FirstOrDefault(play => play.ActivityId == service.Id) is { Round: > 0 } golf)
                activity.PlayerResult = $"击球 {golf.Round} 杆 · 最近离目标 {golf.BestGolfTargetError:0.0} 米";
            else
                activity.PlayerResult = !string.IsNullOrWhiteSpace(service.EventSettlementNote) ? service.EventSettlementNote.Trim()
                    : $"和街坊一起完成了{VenueServiceName(CityActivityService(service), service.ServiceChoice)}";
        }

        private void CaptureVenueCommunityPlayerChanges(VenueSponsorship activity, double[] before)
        {
            var after = CityActivityPlayerStats();
            if (activity.SupplementalPlayerChanges.Length != after.Length)
                activity.SupplementalPlayerChanges = new double[after.Length];
            for (int i = 0; i < after.Length; i++)
                activity.SupplementalPlayerChanges[i] += after[i] - before[i];
        }

        private void CaptureVenueCommunityRaceResult(VenueSponsorship activity, RaceSimulation race, int position, double[] before)
        {
            if (activity == null) return;
            CaptureVenueCommunityPlayerChanges(activity, before);
            activity.RaceRelationships = activity.RaceRelationships
                .Concat(LastRaceSettlement.Relationships.Select(change => change.Copy())).ToArray();
            if (position > 0) activity.PlayerResult = $"正式比赛第 {position} / {race.CompetitorCount} 名";
            else if (race.Lap > 0 && race.BestLap < double.MaxValue)
                activity.PlayerResult = $"练习完成 {race.Lap} 圈 · 最快单圈 {race.BestLap:0.00} 秒";
        }

        public bool AttendVenueCommunityRace(VenueSponsorship activity)
        {
            if (VenueCommunityPlayBlocker(activity) is string blocker) return Fail(blocker);
            if (RaceTracks.Get(CurrentPlace?.Id) == null || RacingAccessBlocker != null) return false;
            activity.PlayerRegistered = true;
            activity.PlayerJoined = true;
            return true;
        }
    }
}
