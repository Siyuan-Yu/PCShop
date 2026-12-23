using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Core.Session
{
    public enum RacingIntroStep { GetVehicle, GetParking, ParkVehicle, Drive, Complete }

    [Serializable] public sealed class RaceRecord
    {
        public string Key;
        public double BestSeconds;
        public int Wins, Starts, BestCourseRevision, BestDistanceLaps;
        public bool BestOnCurrentCourse
        {
            get
            {
                if (Key == null) return false;
                int separator = Key.IndexOf(':');
                if (BestSeconds <= 0 || separator <= 0) return false;
                var track = RaceTracks.Get(Key.Substring(0, separator));
                if (track == null || track.CourseRevision != BestCourseRevision) return false;
                bool singleLapTime = Key.EndsWith(":practice-lap", StringComparison.Ordinal);
                int distance = BestDistanceLaps;
                // Saves from before the two-lap format only recorded the course revision.
                if (distance == 0)
                    distance = singleLapTime || Key.EndsWith(":event:rider", StringComparison.Ordinal) ? 1 : track.Tier >= 2 ? 3 : 2;
                return distance == (singleLapTime ? 1 : track.Laps);
            }
        }
        public RaceRecord Copy() => (RaceRecord)MemberwiseClone();
    }
    [Serializable] public sealed class RacingSave
    {
        public GarageVehicle[] Garage;
        public RegionalGarageLease[] RegionalGarages;
        public RaceRecord[] Records;
        public RaceInvitation[] Invitations;
        public RaceRegistration[] Registrations;
        public RaceOpponentResult[] OpponentResults;
        public UsedMotor[] Stock;
        public string[] BoughtLeads;
        public int Serial;
        public int ScooterImpoundDays;
    }
    public sealed partial class SaveData {public RacingSave racing;}
    public sealed partial class GameSession
    {
        private readonly List<GarageVehicle> _garage=new List<GarageVehicle>();
        private readonly List<RaceRecord> _raceRecords=new List<RaceRecord>();
        private int _motorSerial;private string _raceVehicle;
        private int _raceCitySpeed=1;private bool _raceCityPaused;
        public RaceSimulation ActiveRace {get;private set;}
        public string LastRaceReport {get;private set;}
        public bool Racing=>ActiveRace!=null;
        public IReadOnlyList<GarageVehicle> Garage {get{return _garage.Select(v=>v.Copy()).ToArray();}}
        public IReadOnlyList<RaceRecord> RacingRecords=>_raceRecords.Select(r=>r.Copy()).ToArray();
        public int RacingWins=>_raceRecords.Sum(r=>r.Wins);
        public RaceMeeting CurrentRaceMeeting=>MeetingAt(CurrentPlace?.Id, Clock.Today);
        public string RaceMeetingSummary(Func<string, FormattableString, string> render = null)
        {
            string Format(FormattableString value) => render == null ? value.ToString() : render(value.ToString(), value);
            var meeting = CurrentRaceMeeting;
            var next = RacingSchedule.Next(Clock.Today);
            string description = meeting == RaceMeeting.None
                ? (render == null ? "今天无比赛，可报名自由练习" : render("今天无比赛，可报名自由练习", null))
                : Format($"{RacingSchedule.Name(meeting)} · 全天 · 参赛 ¥{RacingSchedule.Fee(meeting)} · 冠军 ¥{RacingSchedule.ChampionPrize(meeting)}");
            return description + "\n" + Format($"下一场：{next} · {RacingSchedule.Name(RacingSchedule.On(next))}");
        }
        public const string StarterRaceTrackId = "race_0";
        public const string StarterRaceGarageId = "garage_0";
        public const int RacingCashMinimumYuan = 60_000;
        private const string RacingAccessFlag = "racing:access";
        public bool RacingEnrollmentAvailable => !FirstChapterTrial
            && City.HasPlace(StarterRaceGarageId) && City.HasPlace(StarterRaceTrackId);
        public bool RacingUnlocked => Flags.Contains(RacingAccessFlag);
        public string RacingAccessBlocker => RacingAccessReason();

        public string RacingAccessReason(Func<string, FormattableString, string> render = null)
        {
            string reason = FirstChapterTrial ? "赛车场暂未开放。" : RacingUnlocked ? null
                : RacingRegistrationReason(render) ?? "请到旧塔赛场车库门口按 F，找负责人办理赛车登记。";
            return render == null ? reason : render(reason, null);
        }

        public string RacingQualificationBlocker => RacingRegistrationReason();

        private string RacingRegistrationReason(Func<string, FormattableString, string> render = null)
        {
            if (!RacingEnrollmentAvailable || IsGameOver) return "当前无法办理赛车登记。";
            if (HasOutstandingLoans) return "请先结清所有贷款，再来办理赛车登记。";
            if (Ledger.Balance >= Money.FromYuan(RacingCashMinimumYuan)) return null;
            FormattableString message = $"现金需达到 {Money.FromYuan(RacingCashMinimumYuan)} 才能办理赛车登记。";
            return render == null ? message.ToString() : render(message.ToString(), message);
        }
        public string RacingEnrollmentBlocker => RacingUnlocked ? "已办理赛车登记。"
            : RacingQualificationBlocker ?? (CurrentPlace?.Id != StarterRaceGarageId || Trip != null
                ? "请到旧塔赛场车库找负责人办理赛车登记。" : null);

        public bool RacingGarageRegistrationOnly(string id) => id == StarterRaceGarageId
            && RacingEnrollmentAvailable && !RacingUnlocked;

        public string RacingGarageEntryBlocker(string id) =>
            RacingGarageRegistrationOnly(id) ? RacingQualificationBlocker : null;

        public RacingIntroStep RacingIntroduction
        {
            get
            {
                if (_raceRecords.Any(record => record.Key.StartsWith(StarterRaceTrackId + ":", StringComparison.Ordinal)
                    && record.BestSeconds > 0)) return RacingIntroStep.Complete;
                bool IsStarterVehicle(GarageVehicle vehicle) =>
                    MotorCatalog.Get(vehicle.ModelId)?.Kind is VehicleKind.EBike or VehicleKind.Tricycle;
                if (!_garage.Any(IsStarterVehicle)) return RacingIntroStep.GetVehicle;
                if (!HasGarage(StarterRaceGarageId)) return RacingIntroStep.GetParking;
                return _garage.Any(vehicle => IsStarterVehicle(vehicle) && !vehicle.Commuter && vehicle.GarageId == StarterRaceGarageId)
                    ? RacingIntroStep.Drive : RacingIntroStep.ParkVehicle;
            }
        }

        public bool UnlockRacingAtGarage()
        {
            if (RacingEnrollmentBlocker is string blocker) return Fail(blocker);
            Flags.Add(RacingAccessFlag);
            RefreshQuestProgress();
            Say("车库负责人已办好赛车登记。可以到旧塔试车场练习或报名参赛。");
            return true;
        }
        private GarageVehicle NewMotor(string model)=>new GarageVehicle{Id="motor_"+(++_motorSerial),ModelId=model};
        public bool DealerSells(string modelId)
        {
            if (!Workshop.Usable(modelId)) return false;
            var m=MotorCatalog.Get(modelId);if(m==null||CurrentPlace?.Kind!=PlaceKind.Dealer)return false;
            return MotorCatalog.SoldBy(CurrentPlace.Id,m.Kind);
        }
        public string MotorPurchaseBlocker(string modelId,bool forCommute=true,string garageId=null)
        {
            if (ListedOutletBlocker(CurrentPlace) is string closed) return closed;
            if(!DealerSells(modelId)||!IsDealerOpen)return "请在对应车行营业时间购买";
            if (DealerStockCount(CurrentPlace, modelId) == 0) return "这款车暂时无现货。";
            string why=MotorStorageBlocker(modelId,forCommute,garageId);if(why!=null)return why;
            return Ledger.CanAfford(Money.FromYuan(MotorCatalog.Get(modelId).Price))?null:"购车现金不足";
        }
        public const string ScooterGuidePending = "guide:scooter:pending";
        public const string ScooterGuideCompleted = "guide:scooter:completed";

        public bool BuyMotor(string modelId,bool forCommute=true,string garageId=null)
        {
            string why=MotorPurchaseBlocker(modelId,forCommute,garageId);if(why!=null)return Fail(why);
            var m=MotorCatalog.Get(modelId);
            if (OutletAt(CurrentPlace?.Id) is ListedOutlet outlet)
            {
                BeginOutletTrading(outlet);
                if (DealerStockCount(CurrentPlace, modelId) == 0) return Fail("这款车暂时无现货。");
            }
            bool firstScooter = m.Kind == VehicleKind.EBike && !Owns(VehicleKind.EBike)
                && !Flags.Contains(ScooterGuideCompleted) && !Flags.Contains("guide:scooter:purchased");
            if(!Ledger.TryDebit(Clock.Today,"购车",Money.FromYuan(m.Price),m.Name))return Fail("购车现金不足。");
            RecordPlayerDealerPurchase(m);
            PlaceAcquiredMotor(NewMotor(modelId),forCommute,garageId);
            if (firstScooter)
            {
                Flags.Add("guide:scooter:purchased");
                Flags.Add(ScooterGuidePending);
                RefreshQuestProgress();
            }
            Say(m.Name+(m.Kind==VehicleKind.Van?"已加入员工进货车队，不占车位，不可通勤或参赛。":forCommute?"已设为通勤车，不占车库车位；参赛前需在车库改为入库车辆。":"已停入"+RegionalGarages.Get(garageId).Name+"。"));return true;
        }
        public bool MotorAvailable(GarageVehicle v)
        {
            return v!=null&&MotorCatalog.Get(v.ModelId)!=null&&MotorUsable(v);
        }

        public static bool MotorWorkshopSupports(string placeId, VehicleKind kind) => kind switch
        {
            VehicleKind.EBike => placeId == "motor_scooter_mod",
            VehicleKind.Tricycle => placeId == ListedCarPlaceId,
            VehicleKind.Car or VehicleKind.Van => RegionalGarages.ForDealer(placeId) != null,
            _ => false
        };

        public string MotorWorkshopBlocker(GarageVehicle v)
        {
            if (ListedOutletBlocker(CurrentPlace) is string closed) return closed;
            if(v==null||IsGameOver||Racing)return "当前不能改装";
            if (!Workshop.Usable(v.ModelId)) return "缺少这辆车的工坊作品";
            if(!MotorAvailable(v))return "车辆正在运输或被扣押";
            var kind = MotorCatalog.Get(v.ModelId).Kind;
            if (!MotorWorkshopSupports(CurrentPlace?.Id, kind))
                return kind switch
                {
                    VehicleKind.EBike => "请到启程改装办理",
                    VehicleKind.Tricycle => "请到湖岸汽车城整备车间办理",
                    _ => "请到赛道旁的车行整备车间办理"
                };
            if (!IsPlaceOpen(CurrentPlace)) return "车间 9:00–19:00 营业";
            var local = RegionalGarages.ForDealer(CurrentPlace.Id) ?? RegionalGarages.ForTrack(StarterRaceTrackId);
            if (!v.Commuter && kind != VehicleKind.Van && v.GarageId != local.Id)
                return $"请先将车辆调入{(City.HasPlace(local.Id) ? City.GetPlace(local.Id).Name : local.Name)}";
            return null;
        }
        public bool UpgradeMotor(string id,int part)
        {
            var v=_garage.Find(g=>g.Id==id);if(part<0||part>3)return false;string why=MotorWorkshopBlocker(v);if(why!=null)return Fail(why);
            if(MotorCatalog.Level(v,part)>=3)return false;
            Money price = Money.FromYuan(MotorCatalog.UpgradePrice(v, part));
            if(!Ledger.TryDebit(Clock.Today,"车辆改装",price,MotorCatalog.PartName(v,part)))return Fail("改装资金不足。");
            RecordDealerWorkshopPayment(price);
            MotorCatalog.IncrementPart(v,part);
            AdvanceClock(30);return true;
        }
        public long MotorRepairPrice(GarageVehicle v)=>(long)Math.Ceiling((100-v.Condition)*MotorCatalog.Get(v.ModelId).Price*.002);
        public bool RepairMotor(string id)
        {
            var v=_garage.Find(g=>g.Id==id);string why=MotorWorkshopBlocker(v);if(why!=null)return Fail(why);
            if(v.Condition>=100)return false;
            Money price = Money.FromYuan(MotorRepairPrice(v));
            if(!Ledger.TryDebit(Clock.Today,"车辆整备",price,MotorCatalog.Get(v.ModelId).Name))return Fail("维修资金不足。");
            RecordDealerWorkshopPayment(price);
            v.Condition=100;AdvanceClock(30);return true;
        }
        public bool SellMotor(string id)
        {
            if (ListedOutletBlocker(CurrentPlace) is string closed) return Fail(closed);
            var v=_garage.Find(g=>g.Id==id);if(v==null||Racing||IsGameOver||CurrentPlace?.Kind!=PlaceKind.Dealer||!IsDealerOpen||!MotorAvailable(v))return false;
            var price=Money.FromYuan(MotorCatalog.ResaleValue(v));
            if (DealerTradeInFundsBlocker(price) is string shortage) return Fail(shortage);
            var m=MotorCatalog.Get(v.ModelId);if(v.Commuter&&Vehicle==m.Kind&&!SetVehicle(VehicleKind.Walk))return false;
            RecordDealerTradeIn(price);
            _garage.Remove(v);
            if(price.IsPositive)Ledger.Credit(Clock.Today,"载具出售",price,m.Name);
            return true;
        }
        public string RaceBlocker(string trackId,string motorId,bool practice)
            => RaceBlocker(trackId, motorId, practice, null);

        private string RaceBlocker(string trackId, string motorId, bool practice, int? eventEntryFee, bool league = false)
        {
            var t=RaceTracks.Get(trackId,City);var v=_garage.Find(g=>g.Id==motorId);
            if(RacingAccessBlocker is string accessBlocker)return accessBlocker;
            if(Racing||IsGameOver||IsWorking||_sleeping||CityActivityExclusive||PendingEvent!=null)return "请先结束当前活动";
            if(t==null||CurrentPlace?.Id!=trackId)return "请实际前往赛场";
            if(DistrictAccessTier<t.Tier)return "先解锁"+DistrictName(t.Tier)+"片区";
            if(practice && !eventEntryFee.HasValue && !t.IsOpenAt(Clock.MinuteOfDay))return "自由练习开放时间 "+t.OpeningHours;
            var appointment = FindRaceRegistration(trackId, Clock.Today.TotalDays);
            if (!league && !practice && appointment != null && appointment.Organized != RaceMeeting.None
                && (Clock.MinuteOfDay < appointment.StartMinute || Clock.MinuteOfDay > appointment.StartMinute + 30))
                return $"本场可开赛时间 {ClockText(appointment.StartMinute)}—{ClockText(appointment.StartMinute + 30)}";
            if(!league&&!practice&&CurrentRaceMeeting==RaceMeeting.None)return "今天没有比赛；下一场 "+RacingSchedule.Next(Clock.Today)+"，现在可报名练习";
            if (v != null && !Workshop.Usable(v.ModelId)) return "缺少这辆车的工坊作品";
            if(v==null||!MotorAvailable(v))return "请准备一辆空闲且未被扣押的自有车辆";
            if(!MotorCatalog.CanRace(MotorCatalog.Get(v.ModelId).Kind))return "货车仅供员工进货，不可比赛或练习";
            if(v.Commuter)return "通勤车不能比赛或练习，请先在当地车库改为入库车辆";
            string garageId=RegionalGarages.ForTrack(trackId).Id;
            if(!HasGarage(garageId)||v.GarageId!=garageId)return "只能使用本区车库的入库车辆，可付费从其他车库调入";
            if(v.Condition<40)return "车况低于40%，先去车间修复";
            if(!practice&&RacingWins<t.RequiredWins)return "需要累计赢得 "+t.RequiredWins+" 场低级别比赛";
            int fee = eventEntryFee ?? (practice ? RacingSchedule.PracticeFee : RacingSchedule.Fee(CurrentRaceMeeting));
            if (Ledger.Balance < Money.FromYuan(fee)) return practice ? $"练习费不足，需要 ¥{fee:N0}" : "参赛费不足";
            if (practice && !eventEntryFee.HasValue && t.CloseMinute - t.OpenMinute < 1440
                && Clock.MinuteOfDay + t.Laps * CityLifeCatalog.ManualAttemptMinutes > t.CloseMinute)
                return "赛场关闭前没有足够时间";
            if (!league && !practice && FindRaceRegistration(trackId, Clock.Today.TotalDays)?.Started == true) return "已经参加本场比赛";
            return null;
        }
        public bool StartRace(string trackId,string motorId,bool practice)
        {
            if (RaceBlocker(trackId, motorId, practice) is string why) return Fail(why);
            var t=RaceTracks.Get(trackId,City);var v=_garage.Find(g=>g.Id==motorId);
            var meeting=CurrentRaceMeeting;
            int fee = practice ? RacingSchedule.PracticeFee : RacingSchedule.Fee(meeting);
            string activity = practice ? $"自由练习 · {t.Laps} 圈" : RacingSchedule.Name(meeting);
            if(!Ledger.TryDebit(Clock.Today,practice?"赛车练习":"赛车报名",Money.FromYuan(fee),t.Name+" · "+activity))return false;
            var opponents = practice ? Array.Empty<RaceOpponent>() : BuildRaceOpponents(t, MotorCatalog.Get(v.ModelId));
            if (!practice) RecordRaceRegistrationStart(trackId);
            StartDriving(new RaceSimulation(t,MotorCatalog.Performance(v),practice,meeting,opponents,
                paidPractice: practice), v.Id);
            ApplyEventBatteryFailure(v);
            return true;
        }
        private void StartDriving(RaceSimulation race, string vehicleId)
        {
            _raceCitySpeed=Time.StandardSpeed;_raceCityPaused=Time.IsUserPaused;Time.SetSpeed(1);
            _raceVehicle=vehicleId;ActiveRace=race;
            race.SponsorSticker = _garage.Any(v => v.Id == vehicleId && v.SponsorRacesRemaining > 0);
            race.ProtectiveHelmet = _racingGear.Any(g => g.Equipped && g.Slot == "helmet" && g.Condition > 0);
            race.ProtectiveSuit = _racingGear.Any(g => g.Equipped && g.Slot == "suit" && g.Condition > 0);
            LastRaceReport = null;
            LastRaceSettlement = null;
        }
        public string FinishRace()
        {
            var r=ActiveRace;if(r==null||!r.Finished)return null;
            var v=_garage.Find(g=>g.Id==_raceVehicle);ActiveRace=null;_raceVehicle=null;
            Time.SetSpeed(_raceCitySpeed);Time.SetPaused(_raceCityPaused);
            bool league = _playingSeason?.Sport == LeagueSport.Racing;
            if (_collectorTrialDriving) return FinishCollectorTrial(r);
            var community = _venueSponsorships.LastOrDefault(a => a.VenueId == r.Track.Id && a.Running && a.PlayerJoined);
            var communityStatsBefore = community == null ? null : CityActivityPlayerStats();
            v.Condition=Math.Max(0,v.Condition-2-r.Damage);double injury=0;
            if(r.Damage>5&&Random.Chance(Math.Min(.8,r.Damage/60))){injury=Math.Min(30,5+r.Damage*.4)*(1-RacingInjuryReduction);Player.Health=Math.Max(1,Player.Health-injury);}
            Player.SpendEnergy(8);string key=r.Track.Id+":"+MotorCatalog.RaceClass(r.Model.Kind)+(league ? ":league" : _drivingEventBooking != null ? ":event:"+_drivingEventBooking.Kind : r.PaidPractice ? ":practice-lap" : r.Practice?":practice":r.Meeting==RaceMeeting.None?":event":":race");
            var record=_raceRecords.Find(x=>x.Key==key);if(record==null){record=new RaceRecord{Key=key};_raceRecords.Add(record);}record.Starts++;
            double score = r.Elapsed + r.Penalty;
            double recordTime = r.PaidPractice ? r.BestLap : score;
            bool eligible = r.PaidPractice ? r.Lap > 0 : !r.Abandoned;
            bool best = eligible && (!record.BestOnCurrentCourse || recordTime < record.BestSeconds);
            if (best)
            {
                record.BestSeconds = recordTime;
                record.BestCourseRevision = r.Track.CourseRevision;
                record.BestDistanceLaps = r.PaidPractice ? 1 : r.Laps;
            }
            int position = r.Practice || r.Abandoned ? 0 : r.Position;
            long prize = r.Meeting == RaceMeeting.None ? 0 : r.PrizeForPosition(position);
            if (position == 1 && (league || r.Meeting != RaceMeeting.None)) record.Wins++;
            if (prize > 0) Ledger.Credit(Clock.Today, "赛事奖金", Money.FromYuan(prize), r.Track.Name + " · " + RacingSchedule.Name(r.Meeting));
            if (position > 0 && !PersonHasWork(Ming) && r.Opponents.Any(o => o.PersonId == Ming)
                && RaceInviteFor(Ming, Clock.Today.TotalDays) is RaceInvitation invitation && invitation.TrackId == r.Track.Id
                && Flags.Add("ming-race-meal:" + Clock.Today.TotalDays)) _mingAfterRace = true;
            if (position > 0 && !league && r.Meeting != RaceMeeting.None)
            {
                foreach (var opponent in r.Opponents)
                {
                    string id = opponent.PersonId;
                    if (string.IsNullOrEmpty(id) || RaceInviteFor(id, Clock.Today.TotalDays)?.TrackId != r.Track.Id || !IsMet(id)) continue;
                    if (Friend(id).LastRaceDayPlusOne == Clock.Today.TotalDays + 1) continue;
                    Friend(id).LastRaceDayPlusOne = Clock.Today.TotalDays + 1;
                    AddRelation(id, 2);
                    RememberSocial(id, $"一起跑完了{r.Track.Name}，你拿到第 {position} 名。");
                    if (FriendToIntroduce(id) is { } newcomer && MakeFriendIntroduction(id, newcomer.PersonId)) break;
                }
            }
            LastRaceSettlement = new RaceSettlement
            {
                Track = r.Track.Name, Vehicle = r.Model.Name, Meeting = r.Meeting, Practice = r.Practice, Abandoned = r.Abandoned,
                PersonalBest = best, Position = position, Competitors = r.CompetitorCount, Prize = prize, Seconds = score,
                Penalty = r.Penalty, Condition = v.Condition, Injury = injury, Collisions = r.Collisions,
                Standings = position > 0 ? (league ? LeagueRaceStandings(r) : RaceStandings(r)) : Array.Empty<RaceStanding>(),
                Relationships = position > 0 ? SettleRaceRelationships(r) : Array.Empty<RaceRelationshipChange>()
            };
            string raceTitle = _drivingEventBooking?.Kind == "wet" ? "人工洒水湿地训练" : _drivingEventBooking?.Kind == "rider" ? "吴磊两圈挑战" : _drivingEventBooking?.Kind == "charity" ? "慈善赛" : null;
            if (league) raceTitle = "年度锦标赛 · 第" + _playingRound.Number + "站";
            LastRaceSettlement.EventTitle = r.PaidPractice ? "自由练习" : raceTitle;
            if (position > 0 && r.Meeting != RaceMeeting.None && _drivingEventBooking == null)
                RecordRaceOpponentResults(r.Track, LastRaceSettlement.Standings);
            string resultTitle = r.Practice ? r.Abandoned ? "练习已结束" : "练习完成"
                : r.Abandoned ? "已退赛" : $"{raceTitle ?? RacingSchedule.Name(r.Meeting)} · 第 {r.Position} / {r.CompetitorCount} 名";
            LastRaceReport=resultTitle+" · 用时 "+(r.Elapsed+r.Penalty).ToString("0.00")+"秒（罚时 "+r.Penalty.ToString("0")+"秒）\n奖金 ¥"+prize.ToString("N0")+" · 车况 "+v.Condition.ToString("0")+"% · "+(injury>0?"碰撞受伤，健康 -"+injury.ToString("0"):"未受伤");
            CaptureVenueCommunityRaceResult(community, r, position, communityStatsBefore);
            LastRaceSettlement.Extra = SettleRacingBatchRace(r, v);
            int minutes = r.PaidPractice ? Math.Min(r.Lap, r.Laps) * CityLifeCatalog.ManualAttemptMinutes : 30;
            if (league)
            {
                FinishLeagueRace(r, v);
                LastRaceSettlement.ExtraAfterCopy = LastRaceSettlement.Extra;
                LastRaceSettlement.ExtraCopy = LastLeagueReportCopy;
                LastRaceSettlement.Extra = (LastRaceSettlement.Extra + "\n" + LastLeagueReport).Trim();
            }
            if (r.PaidPractice)
            {
                LastRaceSettlement.ExtraAfterCopy = LastRaceSettlement.Extra;
                LastRaceSettlement.ExtraCopy = r.Lap == 0
                    ? (FormattableString)$"未完成整圈 · 结算 {minutes} 游戏分钟"
                    : (FormattableString)$"完成 {r.Lap} 圈 · 最快单圈 {r.BestLap:0.00} 秒 · 结算 {minutes} 游戏分钟";
                string laps = LastRaceSettlement.ExtraCopy.ToString();
                LastRaceSettlement.Extra = string.IsNullOrEmpty(LastRaceSettlement.Extra) ? laps : laps + "\n" + LastRaceSettlement.Extra;
            }
            if (!string.IsNullOrEmpty(LastRaceSettlement.Extra)) LastRaceReport += "\n" + LastRaceSettlement.Extra;
            if (minutes > 0) AdvanceClock(minutes);
            return LastRaceReport;
        }
        public string RaceReceptionUnavailableReason(string trackId)
        {
            var track = RaceTracks.Get(trackId);
            if (track == null || !City.HasPlace(trackId)) return "该赛场没有人工接待";
            if (!CityWithinHours(Clock.MinuteOfDay, RacingSchedule.ReceptionOpenMinute, RacingSchedule.ReceptionCloseMinute))
                return "人工接待 " + RacingSchedule.ReceptionHours;

            var host = CityPersonState(track.Npc);
            if (IsOnDutyVenueNpc(City.GetPlace(trackId), host)) return null;
            if (host?.Task == CityPersonTask.Waiting && RaceAttendeeHere(track.Npc, trackId))
                return "接待员正在备赛";
            return "接待员暂未在岗";
        }

        public bool RaceReceptionStaffed(string trackId) => RaceReceptionUnavailableReason(trackId) == null;

        public bool MeetRacer(string trackId)
        {
            if (!RacingUnlocked || Racing || CurrentPlace?.Id != trackId || !RaceReceptionStaffed(trackId)) return false;
            var t = RaceTracks.Get(trackId);
            Meet(t.Npc);string flag="race_chat:"+t.Id+":"+Clock.Today.TotalDays;if(Flags.Add(flag))AddRelation(t.Npc,2);return true;
        }
        private void SaveRacing(SaveData d)
        {
            d.racing = new RacingSave
            {
                Garage = _garage.Select(v => v.Copy()).ToArray(), RegionalGarages = _regionalGarages.Select(g => g.Copy()).ToArray(),
                Records = _raceRecords.Select(r => r.Copy()).ToArray(), Invitations = RaceInvitations.ToArray(),
                Registrations = _raceRegistrations.Where(r => r.Day >= Clock.Today.TotalDays).Select(r => r.Copy()).ToArray(),
                OpponentResults = _lastRaceOpponentResults.Values.Select(r => r.Copy()).ToArray(),
                Serial = _motorSerial, Stock = _usedMotors.Select(s => s.Copy()).ToArray(), BoughtLeads = _boughtMotorLeads.ToArray(),
                ScooterImpoundDays = VehicleImpoundDays
            };
        }
        private void LoadRacing(SaveData d)
        {
            _garage.Clear();_regionalGarages.Clear();_raceRecords.Clear();_usedMotors.Clear();_boughtMotorLeads.Clear();_motorSerial=d.racing?.Serial??0;
            _raceInvitations.Clear();
            _raceInvitations.AddRange((d.racing?.Invitations ?? Array.Empty<RaceInvitation>())
                .Where(i => i != null && i.Day >= Clock.Today.TotalDays && (LikesRacing(i.PersonId) || Workshop.KnowsClubDriver(i.PersonId)) && RaceTracks.Get(i.TrackId) != null && City.HasPlace(i.TrackId))
                .GroupBy(i => (i.PersonId, i.Day)).Select(group => group.First().Copy()));
            _raceRegistrations.Clear();
            _raceRegistrations.AddRange((d.racing?.Registrations ?? Array.Empty<RaceRegistration>())
                .Where(r => r != null && r.Day >= Clock.Today.TotalDays && RaceTracks.Get(r.TrackId) != null
                    && City.HasPlace(r.TrackId) && (r.Organized != RaceMeeting.None && !SportSeason.RacingWeek(new GameDate(r.Day)) || RacingSchedule.On(new GameDate(r.Day)) != RaceMeeting.None))
                .GroupBy(r => (r.TrackId, r.Day)).Select(group => group.OrderByDescending(r => r.Started).First().Copy()));
            _lastRaceOpponentResults.Clear();
            foreach (var result in d.racing?.OpponentResults ?? Array.Empty<RaceOpponentResult>())
                if (result != null && (LikesRacing(result.PersonId) || Workshop.KnowsClubDriver(result.PersonId)) && RaceTracks.Get(result.TrackId) != null
                    && result.Day >= 0 && result.Place > 0 && result.Place <= result.Competitors && result.Seconds > 0)
                    _lastRaceOpponentResults[result.PersonId] = result.Copy();
            _regionalGarages.AddRange((d.racing?.RegionalGarages??Array.Empty<RegionalGarageLease>()).Where(g=>RegionalGarages.Get(g.PlaceId)!=null).Select(g=>g.Copy()));
            foreach(var v in d.racing?.Garage??Array.Empty<GarageVehicle>())if(MotorCatalog.Get(v.ModelId)!=null)_garage.Add(v.Copy());
            _raceRecords.AddRange((d.racing?.Records??Array.Empty<RaceRecord>()).Select(r=>r.Copy()));
            _usedMotors.AddRange((d.racing?.Stock??Array.Empty<UsedMotor>()).Where(s=>MotorCatalog.Get(s.Vehicle?.ModelId)!=null).Select(s=>s.Copy()));
            foreach(var l in d.racing?.BoughtLeads??Array.Empty<string>())_boughtMotorLeads.Add(l);
            // One-time import at the persistence boundary, never in a getter or purchase command.
            if (d.racing?.Garage == null)
            {
                foreach (int value in d.ownedVehicles ?? Array.Empty<int>())
                {
                    var kind = (VehicleKind)value;
                    var model = MotorCatalog.Legacy(kind);
                    if (model == null) continue;
                    var vehicle = NewMotor(model.Id);
                    vehicle.Commuter = MotorCatalog.CanRace(kind) && !_garage.Any(v => v.Commuter && MotorCatalog.Get(v.ModelId).Kind == kind);
                    _garage.Add(vehicle);
                }
                foreach (var kind in new[] { VehicleKind.EBike, VehicleKind.Tricycle })
                {
                    int count = kind == VehicleKind.EBike ? d.impoundedEBikes : Math.Max(d.impoundedTricycles, d.tricycleImpounded ? 1 : 0);
                    foreach (var vehicle in _garage.Where(v => MotorCatalog.Get(v.ModelId).Kind == kind).Take(Math.Max(0, count))) vehicle.Impounded = true;
                }
            }
            long now = Clock.Now.TotalMinutes;
            const int legacyScooterImpoundDays = 7;
            bool legacyScooterDeadline = (d.racing?.ScooterImpoundDays ?? 0) == 0;
            foreach (var vehicle in _garage.Where(v => v.Impounded))
            {
                if (vehicle.ImpoundReleaseAt <= 0)
                    vehicle.ImpoundReleaseAt = now + VehicleImpoundDays * GameTimestamp.MinutesPerDay;
                else if (legacyScooterDeadline && MotorCatalog.Get(vehicle.ModelId).Kind == VehicleKind.EBike)
                    vehicle.ImpoundReleaseAt = Math.Max(1, vehicle.ImpoundReleaseAt
                        - (legacyScooterImpoundDays - VehicleImpoundDays) * GameTimestamp.MinutesPerDay);
            }
            UpdateImpoundedVehicles(now);
            foreach (var vehicle in _garage.Where(v => MotorCatalog.Get(v.ModelId).Kind == VehicleKind.Van))
            { vehicle.Commuter = false; vehicle.GarageId = null; }
        }
    }
}
