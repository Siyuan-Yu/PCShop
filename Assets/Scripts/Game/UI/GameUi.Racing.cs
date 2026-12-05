using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private RectTransform _drivingHud;
        private Text _drivingLap, _drivingStats, _drivingBestLap, _drivingSpeed, _drivingCountdown, _drivingHint, _drivingHandbrake, _drivingBrakeLabel;
        private RectTransform[] _drivingRivalNames = Array.Empty<RectTransform>();
        private bool _raceHadToasts;
        private RectTransform _racePauseActions;
        private Text _raceAhead, _raceBehind, _drivingSector;
        private RaceInstrumentGraphic _raceDrivers, _raceDial;
        private static readonly Color RaceSlate = new Color32(20,31,39,227);
        private static readonly Color RaceGold = new Color32(247,189,67,255);
        private static readonly Color RaceSilver = new Color32(210,224,221,255);
        private Image _drivingThrottle, _drivingBrake;
        private string _raceSelection;
        private int _dealerMotorClass;private string _dealerMotorPlace;
        private void BuildMotorPerformance(Transform parent,MotorModel model,double? condition=null,bool showSummary=true)
        {
            if(showSummary)Line(parent, condition.HasValue
                ? GameText.Format("极速 {0:0} km/h · 加速 {1:0.0} · 车况 {2:0}%",model.Speed,model.Acceleration,condition.Value)
                : GameText.Format("极速 {0:0} km/h · 加速 {1:0.0}",model.Speed,model.Acceleration),17);
            RectTransform detail=null;
            Button toggle=null;
            toggle=Ui.Button(parent,GameText.Translate("展开性能") + " ▼",()=>
            {
                bool expanded=!detail.gameObject.activeSelf;
                detail.gameObject.SetActive(expanded);
                toggle.GetComponentInChildren<Text>().text=expanded ? GameText.Translate("收起性能") + " ▲"
                    : GameText.Translate("展开性能") + " ▼";
                LayoutRebuilder.MarkLayoutForRebuild((RectTransform)parent);
            },16);
            toggle.name = "MotorPerformanceToggle";
            Ui.Size(toggle,-1,32);
            detail=BuildMotorRadar(parent,model,condition);
            detail.gameObject.SetActive(false);
        }
        private RectTransform BuildMotorRadar(Transform parent,MotorModel model,double? condition)
        {
            var row=Ui.Row(parent,210,16);
            var graph=Ui.Rect(row,"MotorPerformanceRadar");
            Ui.Size(graph,270,210).GetComponent<LayoutElement>().minWidth=270;
            graph.gameObject.AddComponent<MotorRadarGraphic>().Initialize(model);
            var details=Ui.Rect(row,"PerformanceDetails");Ui.Size(details,-1,210,1);
            var layout=Ui.VList(details,6,4);layout.childAlignment=TextAnchor.MiddleLeft;
            Line(details,GameText.Format("极速 {0:0} km/h",model.Speed),22,Ui.Accent);
            Line(details,GameText.Format("动力加速 {0:0.0}",model.Acceleration),17);
            if(condition.HasValue)Line(details,GameText.Format("车况 {0:0}% · 含当前改装",condition.Value),16,Ui.Dim);
            Line(details,GameText.Translate("六项统一评分 0—100"),15,Ui.Dim);
            Line(details,GameText.Translate("越靠外，性能越强"),15,Ui.Dim);
            if(model.Kind==VehicleKind.Van)Line(details,GameText.Translate("货车仅供员工采购，不可参赛"),15,Ui.Dim);
            return row;
        }
        private void BuildDealerVehicleCard(Window window, MotorModel model)
        {
            var card = Ui.FlatPanel(window.Content, "VehicleCard", Ui.FlatWell).rectTransform;
            Ui.VList(card, 8, 12);
            var commuter = MotorCatalog.CommuteSpec(model.Id);
            var header = Ui.Row(card, -1, 14);
            header.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            MotorThumbnail(header, model.Id, 104);
            var details = Ui.Rect(header, "VehicleInfo");
            Ui.Size(details, 0, -1, 1).GetComponent<LayoutElement>().minWidth = 0;
            Ui.VList(details, 4, 0);
            Line(details, GameText.Translate(model.Name), 22, Ui.TextColor).fontStyle = FontStyle.Bold;
            Line(details, GameText.Amount(Money.FromYuan(model.Price)), 20, Ui.Accent);
            Line(details, GameText.Format("极速 {0:0} km/h · 加速 {1:0.0}", model.Speed, model.Acceleration), 17);
            if (commuter != null) Line(details, TravelSpeedText(commuter), 16, Ui.Dim);
            int? stock = S.DealerStockCount(S.CurrentPlace, model.Id);
            if (stock.HasValue) Line(details, GameText.Format("现货 {0} 台", stock.Value), 16, stock > 0 ? Ui.Dim : Ui.Warn);
            else if (S.CurrentPlace?.Id == GameSession.ListedCarPlaceId)
                Line(details, GameText.Translate("厂商调货"), 16, Ui.Dim);
            var actions = Ui.Rect(header, "VehicleActions");
            Ui.Size(actions, 220);
            Ui.VList(actions, 6, 0);
            Ui.Size(Ui.Button(actions, GameText.Format("购买车辆 · {0}", Money.FromYuan(model.Price)),
                () => OpenMotorAcquisition(window, model.Id, false), 17, Ui.ButtonHot, S.IsDealerOpen && stock != 0), -1, 52);
            BuildMotorPerformance(card, model, showSummary: false);
        }
        private void BuildMotorDealer(Window w,Place p)
        {
            ShowAvailableCash(w);
            BuildListedOutletCompany(w, p);
            bool scooterWorkshop = p.Id == "motor_scooter_mod";
            var local = RegionalGarages.ForDealer(p.Id);
            var services = Ui.Row(w.Content, 42, 8);
            Ui.Size(Ui.Label(services, GameText.Translate(scooterWorkshop ? "小电驴改装" : local == null ? "小电驴与三轮车" : "四轮车与货车"),
                20, color: Ui.Accent), 0, 40, 1);
            if (scooterWorkshop || local != null)
                Ui.Size(Ui.Button(services, GameText.Translate("进入改装车间"), OpenMotorWorkshop, 17, Ui.ButtonSecondary), 182, 39);
            else if (p.Id == "dealer")
                Ui.Size(Ui.Button(services, GameText.Translate("回收车辆"), OpenMotorWorkshop, 17, Ui.ButtonSecondary), 144, 39);
            if (scooterWorkshop) return;
            var models = MotorCatalog.Available.Where(m => S.DealerSells(m.Id)).ToArray();
            int[] choices = models.Select(m => MotorCatalog.DealerClass(m.Kind)).Distinct().OrderBy(i => i).ToArray();
            if (_dealerMotorPlace != p.Id || !choices.Contains(_dealerMotorClass))
            {
                _dealerMotorPlace = p.Id;
                _dealerMotorClass = local == null ? choices.FirstOrDefault() : MotorCatalog.DealerClass(VehicleKind.Car);
            }
            BuildDealerMotorTabs(w.Content, _dealerMotorClass, choices, c => { _dealerMotorClass = c; w.Rebuild(); });
            foreach (var model in models.Where(m => MotorCatalog.DealerClass(m.Kind) == _dealerMotorClass))
                BuildDealerVehicleCard(w, model);
        }
        private int _workshopTrackTier = 1;
        private string _workshopMotorPlace;

        private void RaceDealerLink(Transform parent, RegionalGarage garage, int width = -1)
        {
            if (garage == null || !S.City.HasPlace(garage.DealerId)) return;
            var dealer = S.City.GetPlace(garage.DealerId);
            if (S.DistrictAccessTier < garage.Tier) return;
            string text = width < 0 ? GameText.Format("前往{0} · 买车与改装", LocalizedPlaceTitle(dealer.Id))
                : GameText.Translate("车行与改装");
            Ui.Size(Ui.Button(parent, text, () =>
            {
                if (S.CurrentPlace == dealer) OpenMotorWorkshop();
                else if (S.BeginCityTravel(dealer.Id)) CloseAllWindows();
            }, 16, Ui.ButtonSecondary), width, 37).Tip(LocalizedPlaceTitle(dealer.Id));
        }

        private void ShowClubPace(Transform parent, RaceTrack track, GarageVehicle car, bool showUpgrade)
        {
            var current = MotorCatalog.Performance(car);
            var race = new RaceSimulation(track,current,true);
            double lap = race.ForecastFlyingLap(current,1);
            double leader = race.ForecastFlyingLap(MotorCatalog.ClubLeader(track.Tier),1);
            var timing = Ui.Row(parent,40,8);
            Ui.Size(Ui.Label(timing,GameText.Format("整备估算   {0:0.00} 秒 / 圈",lap),18, color:Ui.TextColor),0,40,1);
            Ui.Size(Ui.Label(timing,GameText.Format("领跑参考   {0:0.00} 秒 / 圈",leader),18, color:Ui.Accent),0,40,1);
            double gap=lap-leader;
            Line(parent,Math.Abs(gap)<.01 ? GameText.Translate("预计与领跑车同速") :
                GameText.Format(gap > 0 ? "按同样走线，预计每圈比领跑车慢 {0:0.00} 秒。"
                    : "按同样走线，预计每圈比领跑车快 {0:0.00} 秒。", Math.Abs(gap)),16,gap>.01?Ui.Dim:Ui.Good);
            if (!showUpgrade) return;
            double bestGain = 0;
            int best = -1;
            for (int part=0;part<4;part++)
            {
                if (MotorCatalog.Level(car,part)>=3) continue;
                var preview=MotorCatalog.WithNextUpgrade(car,part);
                double gain=lap-race.ForecastFlyingLap(MotorCatalog.Performance(preview),1);
                if (gain>bestGain) { bestGain=gain;best=part; }
            }
            if (best>=0 && bestGain>=.005)
                Line(parent,GameText.Format("{0}建议先升{1}，预计每圈快 {2:0.00} 秒。",GameText.Translate(track.Name),
                    GameText.Translate(MotorCatalog.PartName(car,best)),bestGain),16,Ui.Good);
        }

        private void OpenMotorWorkshop()
        {
            var place = S.CurrentPlace;
            if (place == null) return;
            bool tradeInOnly = place.Id == "dealer";
            var kinds = new[] { VehicleKind.Car, VehicleKind.Van, VehicleKind.Tricycle, VehicleKind.EBike }
                .Where(kind => tradeInOnly ? MotorCatalog.SoldBy(place.Id, kind) : GameSession.MotorWorkshopSupports(place.Id, kind)).ToArray();
            if (kinds.Length == 0) { Toast(GameText.Translate("请到赛道车行或启程改装办理整备。")); return; }
            var local = RegionalGarages.ForDealer(place.Id);
            var choices = kinds.Select(MotorCatalog.DealerClass).ToArray();
            if (_workshopMotorPlace != place.Id)
            {
                _workshopMotorPlace = place.Id;
                _workshopMotorClass = choices[0];
                _workshopTrackTier = local?.Tier ?? 0;
            }
            string title = tradeInOnly ? "回收车辆" : GameText.Format("{0} · 改装车间", LocalizedPlaceTitle(place.Id));
            OpenWindow(title,1100,850,w=>
            {
                ShowAvailableCash(w);
                var vehicles = S.Garage.Where(v => MotorCatalog.DealerClass(MotorCatalog.Get(v.ModelId).Kind) == _workshopMotorClass)
                    .OrderBy(v => tradeInOnly ? !S.MotorAvailable(v) : S.MotorWorkshopBlocker(v) != null).ToArray();
                BuildDealerMotorTabs(w.Content, _workshopMotorClass, choices, c => { _workshopMotorClass = c; w.Rebuild(); });
                if (local != null)
                    Line(w.Content, GameText.Format("服务车辆 · {0}入库车辆、通勤车与进货货车", GameText.Translate(local.Name)), 16, Ui.Dim);
                if (_workshopMotorClass == MotorCatalog.DealerClass(VehicleKind.Car))
                {
                    var tracks=Ui.Row(w.Content,36,6);
                    for(int tier=0;tier<=Math.Min(3, S.DistrictAccessTier);tier++)
                    {
                        int pick=tier;
                        Ui.Size(Ui.Button(tracks,GameText.Translate(RaceTracks.All[tier].Name),()=>{_workshopTrackTier=pick;w.Rebuild();},
                            16,tier==_workshopTrackTier?Ui.ButtonHot:Ui.ButtonBg),0,36,1);
                    }
                }
                foreach(var item in vehicles)
                {
                    var v=item;var model=MotorCatalog.Get(v.ModelId);var card=MotorCard(w.Content,model,GameText.Translate(model.Name)+" · "+v.Id);
                    Line(card,S.MotorLocationText(v,GameText.Render),16,Ui.Dim);
                    if (tradeInOnly)
                    {
                        BuildMotorPerformance(card, MotorCatalog.Performance(v), v.Condition);
                        BuildMotorTradeIn(Ui.Row(card, 36, 6), v, model, w, S.IsDealerOpen && S.MotorAvailable(v));
                        continue;
                    }
                    BuildMotorPerformance(card,MotorCatalog.Performance(v),v.Condition);string blocker=S.MotorWorkshopBlocker(v);if(blocker!=null)Line(card,GameText.Dialogue(blocker),15,Ui.Dim);
                    if(model.Kind==VehicleKind.Car) ShowClubPace(card,RaceTracks.All[_workshopTrackTier],v,true);
                    var row=Ui.Row(card,38,6);
                    bool electric=MotorCatalog.ClassOf(model.Kind)==0;
                    string[] partPortraits={electric?"motor:electric":"motor:engine",electric?"motor:battery":"motor:drive","motor:tyres","motor:steering"};
                    for(int part=0;part<4;part++)
                    {
                        int index=part;int level=MotorCatalog.Level(v,part);
                        string upgrade = GameText.Translate(MotorCatalog.PartName(v,part))+" "+level+"/3"
                            +(level<3?" · "+GameText.Amount(Money.FromYuan(MotorCatalog.UpgradePrice(v,part))):"");
                        var button=Ui.Size(Ui.Button(row,upgrade,()=>{S.UpgradeMotor(v.Id,index);w.Rebuild();},15,Ui.ButtonBg,blocker==null&&level<3),-1,38,1);
                        ItemButtonPortrait(button,partPortraits[part],30);
                    }
                    var actions=Ui.Row(card,36,6);
                    Ui.Size(Ui.Button(actions,GameText.Format("修复车况 · {0}",Money.FromYuan(S.MotorRepairPrice(v))),
                        ()=>{S.RepairMotor(v.Id);w.Rebuild();},16,Ui.ButtonBg,blocker==null&&v.Condition<100),-1,36,1);
                    if (v.EventBatteryWorn)
                    {
                        string batteryBlocker = S.EventBatteryRepairBlocker(v.Id);
                        Ui.Size(Ui.Button(card, GameText.Format("更换老化电池 · {0} · 30 分钟", Money.FromYuan(S.EventBatteryReplacementPrice(v))),
                            () => { S.ReplaceEventBattery(v.Id); w.Rebuild(); }, 16, Ui.ButtonHot, batteryBlocker == null), -1, 38);
                        if (batteryBlocker != null) Line(card, GameText.Dialogue(batteryBlocker), 15, Ui.Dim);
                    }
                    if (place.Kind == PlaceKind.Dealer) BuildMotorTradeIn(actions, v, model, w, blocker == null);
                }
                if (vehicles.Length == 0) Line(w.Content, GameText.Translate("没有这一类自有车辆。"), 18, Ui.Dim);
                foreach (var vehicle in Vehicles.All)
                {
                    var kind = vehicle.Kind;
                    if (S.VehicleReturnHint(kind) is not string hint) continue;
                    Para(w.Content, GameText.Dialogue(hint), 17, Ui.Accent);
                    Ui.Size(Ui.Button(w.Content, GameText.Format("赎回{0} · {1}",GameText.Translate(vehicle.Name),PoliceSystem.RedeemFee),
                        () => { S.RedeemVehicle(kind); w.Rebuild(); }, 17), -1, 38);
                }
            });
        }

        private void BuildMotorTradeIn(Transform row, GarageVehicle vehicle, MotorModel model, Window window, bool available)
        {
            var sale = Money.FromYuan(MotorCatalog.ResaleValue(vehicle));
            Ui.Size(Ui.Button(row, GameText.Format("回收出售 · {0}", sale), () => ConfirmBusiness(GameText.Translate("出售车辆"),
                GameText.Format("{0}将从车库移除，收到 {1}", GameText.Translate(model.Name), sale),
                () => { if (S.SellMotor(vehicle.Id)) window.Rebuild(); }, danger: true), 16, Ui.ButtonDanger, available), 0, 36, 1);
        }

        public void OpenRacingDestinations()
        {
            OpenWindow("湖区赛车",840,670,w=>
            {
                if (S.RacingAccessReason(GameText.Render) is string blocker)
                {
                    Para(w.Content, blocker, 20, Ui.Warn);
                    if (S.RacingEnrollmentAvailable)
                    {
                        ProgressLine(w.Content, Quests.Get("racing_enrollment"), 17);
                        var (label, action, _) = QuestAction(QuestTarget.RacingEnrollment);
                        if (action != null)
                            Ui.Size(Ui.Button(w.Content, GameText.Translate(label), () => { w.Close(); action(); }, 18, Ui.ButtonHot), -1, 42);
                    }
                    return;
                }
                Ui.Size(Ui.Button(w.Content, GameText.Translate("年度锦标赛 · 赛历与积分"), () => OpenLeague(LeagueSport.Racing), 19, Ui.ButtonHot), -1, 42);
                BuildRacingIntroduction(w);
                Line(w.Content,GameText.Format("比赛胜场 {0} · 参赛和练习使用对应片区的入库车辆",S.RacingWins),20,Ui.Accent);
                Para(w.Content, GameText.Format("周一大赛冠军 ¥{0:N0} · 三日小赛冠军 ¥{1:N0}。同日优先举行大赛，最多10名车友同场。",
                    RacingSchedule.ChampionPrize(RaceMeeting.Major),RacingSchedule.ChampionPrize(RaceMeeting.Small)), 17);
                Para(w.Content,S.RaceMeetingSummary(GameText.Render),17,Ui.Accent);
                foreach(var track in RaceTracks.All.Where(track => !GameSession.FirstChapterTrial || track.Tier <= S.DistrictAccessTier))
                {
                    var t=track;var card=BusinessCard(w.Content,GameText.Translate(t.Name));Line(card,GameText.Format("比赛日全天开放 · 自由练习 {0}", GameText.Translate(t.OpeningHours)),16,Ui.Dim);Line(card,GameText.Format("{0}进度 · 正赛需 {1} 胜 · 每场 {2} 圈 · 练习 ¥{3}/场",
                        GameText.Translate(GameSession.DistrictName(t.Tier)), t.RequiredWins, t.Laps, RacingSchedule.PracticeFee),17);
                    var actions = Ui.Row(card, 39, 8);
                    Ui.Size(Ui.Button(actions,GameText.Translate("前往赛场"),()=>{CloseWindowSilently(w);S.BeginCityTravel(t.Id);},18,Ui.ButtonHot,S.DistrictAccessTier>=t.Tier),0,38,1);
                    RaceDealerLink(actions, RegionalGarages.ForTrack(t.Id), 165);
                }
            });
        }

        private void BuildRacingIntroduction(Window w, bool compact = false)
        {
            if (!S.RacingUnlocked) return;
            string destination, instruction;
            switch (S.RacingIntroduction)
            {
                case RacingIntroStep.GetVehicle:
                    destination = "dealer";
                    instruction = "先到启程车行买一辆小电驴或三轮车。";
                    break;
                case RacingIntroStep.GetParking:
                    destination = GameSession.StarterRaceGarageId;
                    instruction = "到旧塔赛场车库全款购买一个车位。";
                    break;
                case RacingIntroStep.ParkVehicle:
                    destination = GameSession.StarterRaceGarageId;
                    instruction = "把小电驴或三轮车停入旧塔赛场车库。通勤车入库时会取消通勤用途，也可从其他车库调入。";
                    break;
                case RacingIntroStep.Drive:
                    destination = GameSession.StarterRaceTrackId;
                    instruction = GameText.Format("在旧塔试车场选择入库车辆，报名练习或参加正式比赛，每场 {0} 圈。",RacingSchedule.SessionLaps);
                    break;
                default: return;
            }
            bool canTravel = S.CurrentPlace?.Id != destination && S.City.HasPlace(destination);
            if (compact)
            {
                var row = Ui.Row(w.Content, 52, 12);
                Ui.Size(Ui.Label(row, GameText.Translate("赛车入门"), 17, TextAnchor.MiddleLeft, Ui.Accent), 144);
                Ui.Size(Ui.Label(row, GameText.Translate(instruction), 16, TextAnchor.MiddleLeft, Ui.Dim), 0, -1, 1);
                if (canTravel)
                    Ui.Size(Ui.Button(row, GameText.Format("前往{0}", LocalizedPlaceTitle(destination)), Travel, 17), 180, 36);
                return;
            }
            var card = BusinessCard(w.Content, GameText.Translate("许星澜 · 赛车入门"));
            Para(card, GameText.Translate(instruction), 17);
            if (canTravel)
                Ui.Size(Ui.Button(card, GameText.Format("前往{0}", LocalizedPlaceTitle(destination)), Travel, 18, Ui.ButtonHot), -1, 38);

            void Travel()
            {
                if (S.BeginCityTravel(destination)) CloseWindowSilently(w);
            }
        }

        private enum RaceReceptionTab { Registration, Practice, Special }

        private sealed class RaceReceptionView
        {
            public RaceReceptionTab Tab;
            public int? SelectedDay;
            public bool ChoosingVehicle;
        }

        private void OpenRaceReception(Place place)
        {
            var track = RaceTracks.Get(place?.Id);
            if (track == null) return;
            if (S.ClosedReason(place) is string closed)
            {
                OpenPlaceWindow(place, (w, _) => Ui.Notice(w.Content, GameText.Translate(closed)), 500, 300);
                return;
            }

            bool raceToday = S.CurrentRaceMeeting != RaceMeeting.None
                && S.RaceRegistrationAt(track.Id, S.Clock.Today)?.Started != true;
            var view = new RaceReceptionView { Tab = raceToday ? RaceReceptionTab.Registration : RaceReceptionTab.Practice };
            var sponsor = new VenueSponsorView
            {
                RaceActivityEntry = () =>
                {
                    bool formal = track.Tier >= 2 && S.CurrentRaceMeeting != RaceMeeting.None;
                    view.Tab = formal ? RaceReceptionTab.Registration : RaceReceptionTab.Practice;
                    if (formal) view.SelectedDay = S.Clock.Today.TotalDays;
                    view.ChoosingVehicle = false;
                }
            };
            OpenPlaceWindow(place, (w, _) => BuildRaceReception(w, track, view), 1430, 810, sponsor: sponsor);
        }

        private void BuildRaceReception(Window w, RaceTrack track, RaceReceptionView view)
        {
            if (S.ClosedReason(S.CurrentPlace) is string blocker) { Ui.Notice(w.Content, GameText.Translate(blocker)); return; }
            var today = S.Clock.Today;
            var bookings = S.EventRaceBookings.Where(b => b.Day == today.TotalDays && b.TrackId == track.Id).ToArray();
            bool collectorTrial = track.Id == "race_3" && S.HasCollectorTrial;
            if (bookings.Length == 0 && !collectorTrial && view.Tab == RaceReceptionTab.Special) view.Tab = RaceReceptionTab.Registration;
            var tabs = Ui.Row(w.Content, 42, 8);
            Ui.Size(Ui.Button(tabs, GameText.Translate("年度锦标赛"), () => OpenLeague(LeagueSport.Racing), 18, Ui.ButtonHot), 210, 40);
            Tab("报名参赛", RaceReceptionTab.Registration, 226);
            Tab("自由练习", RaceReceptionTab.Practice, 177);
            if (bookings.Length > 0 || collectorTrial) Tab("专属活动", RaceReceptionTab.Special, 177);
            RaceDealerLink(tabs, RegionalGarages.ForTrack(track.Id), 138);
            Ui.Size(Ui.Label(tabs, $"{RaceDateText(today)}  {Ui.Hm(S.Clock.MinuteOfDay)}", 16, TextAnchor.MiddleRight, Ui.Dim), 0, 42, 1);

            string receptionUnavailable = S.RaceReceptionUnavailableReason(track.Id);
            if (receptionUnavailable != null)
                Ui.Size(Ui.Label(w.Content, GameText.Format("{0} · 赛道自助", GameText.Translate(receptionUnavailable)), 16, TextAnchor.MiddleLeft, Ui.Dim), -1, 26);
            if (track.Id == GameSession.StarterRaceTrackId) BuildRacingIntroduction(w, compact: true);
            var columns = Ui.Row(w.Content, -1, 12);
            columns.GetComponent<LayoutElement>().flexibleHeight = 1;
            if (receptionUnavailable == null)
            {
                var reception = RaceReceptionColumn(columns, "赛场接待", 172);
                BuildRaceDesk(reception, track, w);
            }

            if (view.Tab != RaceReceptionTab.Registration)
            {
                var vehicles = RaceReceptionColumn(columns, view.Tab == RaceReceptionTab.Practice ? "自由练习" : "专属活动", 0, 1);
                var options = RaceReceptionBody(vehicles);
                BuildRaceVehicleSelection(options, track, view, bookings, collectorTrial, w);
                return;
            }

            var days = Enumerable.Range(0, 7).Select(today.AddDays).Where(d => S.MeetingAt(track.Id, d) != RaceMeeting.None).ToArray();
            if (days.Length == 0)
            {
                Line(columns, GameText.Translate("本周没有小赛或大赛"), 20);
                Ui.Button(columns, GameText.Translate("查看赛事日程"), () => OpenLeague(LeagueSport.Racing));
                return;
            }
            if (!days.Any(d => d.TotalDays == view.SelectedDay))
                view.SelectedDay = days[0].TotalDays;
            var date = new GameDate(view.SelectedDay.Value);
            var schedule = RaceReceptionColumn(columns, "未来 7 天赛程", 292);
            var scheduleBody = RaceReceptionBody(schedule);
            foreach (var day in days)
            {
                var entry = S.RaceRegistrationAt(track.Id, day);
                string status = entry?.Started == true ? "已参赛" : entry != null ? "已报名" : "可报名";
                string label = (day == today ? GameText.Translate("今天") + " · " : "") + RaceDateText(day) + "\n"
                    + GameText.Translate(RacingSchedule.Name(S.MeetingAt(track.Id, day))) + "  ·  " + GameText.Translate(status);
                var button = Ui.Size(Ui.Button(scheduleBody, label, () =>
                {
                    view.SelectedDay = day.TotalDays;
                    view.ChoosingVehicle = false;
                    w.ResetScrollOnRebuild = true;
                    w.Rebuild();
                }, 17, Ui.SelectedButton(day == date)), -1, 76);
                button.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
            }

            var detail = RaceReceptionColumn(columns, "比赛信息", 0, 1);
            var body = RaceReceptionBody(detail);
            var registration = S.RaceRegistrationAt(track.Id, date);
            bool canStart = registration != null && !registration.Started && date == today;
            if (view.ChoosingVehicle && canStart)
                BuildRaceVehicleSelection(body, track, view, bookings, collectorTrial, w);
            else
                BuildRaceMeetingDetail(body, track, date, registration, canStart, view, w);

            var next = days
                .Select(d => S.RaceRegistrationAt(track.Id, d)).FirstOrDefault(r => r != null && !r.Started);
            if (next != null)
            {
                var bookedDay = new GameDate(next.Day);
                var footer = Ui.Row(w.Content, 39, 10);
                Ui.Size(Ui.Label(footer, GameText.Translate("已加入日程"), 17, TextAnchor.MiddleLeft, Ui.Good), 130);
                string start = next.Organized == RaceMeeting.None ? GameText.Translate("全天") : GameSession.ClockText(next.StartMinute);
                string meeting = GameText.Translate(RacingSchedule.Name(S.MeetingAt(track.Id, bookedDay)));
                Ui.Size(Ui.Label(footer, $"{RaceDateText(bookedDay)} · {start} · {meeting}", 16, TextAnchor.MiddleLeft), 0, 39, 1);
                Ui.Size(Ui.Button(footer, GameText.Translate("查看日程"), () => OpenCalendar(next.Day), 16), 146, 34);
            }

            void Tab(string title, RaceReceptionTab tab, int width)
            {
                Ui.Size(Ui.Button(tabs, GameText.Translate(title), () =>
                {
                    if (view.Tab != tab) SoundFx.Play(Sfx.TabSwitch);
                    view.Tab = tab;
                    view.ChoosingVehicle = false;
                    w.ResetScrollOnRebuild = true;
                    w.Rebuild();
                }, 18,
                    Ui.SelectedButton(view.Tab == tab)), width, 40).name = "RaceReceptionTab_" + tab;
            }
        }

        private static string RaceDateText(GameDate day) => GameText.Format("{0}月{1}日 {2}", day.Month, day.Day, GameText.Translate(Ui.WeekdayName(day.Weekday)));

        private static RectTransform RaceReceptionColumn(Transform parent, string title, int width, int flex = 0)
        {
            var column = Ui.Rect(parent, title);
            Ui.Size(column, width, -1, flex);
            Ui.VList(column, 5, 0);
            Line(column, GameText.Translate(title), 20);
            return column;
        }

        private static RectTransform RaceReceptionBody(Transform parent)
        {
            var body = Ui.Panel(parent, "RaceReceptionBody", Ui.FlatWell).rectTransform;
            Ui.VList(body, 8, 10);
            Ui.Size(body).GetComponent<LayoutElement>().flexibleHeight = 1;
            return body;
        }

        private void BuildRaceDesk(Transform parent, RaceTrack track, Window w)
        {
            var npc = S.CityPerson(track.Npc);
            if (npc == null) return;
            var card = RaceReceptionBody(parent);
            var portraitRow = Ui.Row(card, 154, 0);
            portraitRow.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            var portrait = Ui.Panel(portraitRow, "RaceHostPortrait", Ui.PanelBg2).rectTransform;
            Ui.Size(portrait, 154 * NpcPortraitAspect, 154);
            FitPortrait(portrait, track.Npc, 3);
            Ui.Label(card, GameText.Translate(npc.Name), 21, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;
            Ui.Label(card, GameText.Translate(npc.Role), 15, TextAnchor.MiddleCenter, Ui.Dim);
            Ui.Size(Ui.Button(card, GameText.Translate("交谈"), () =>
            {
                if (S.MeetRacer(track.Id)) OpenPersonDialogue(track.Npc, parent: w);
                else
                {
                    w.Close();
                    if (S.CurrentPlace?.Id == track.Id) OpenRaceReception(S.CurrentPlace);
                }
            }, 17), -1, 38);
            Ui.Label(card, GameText.Format("接待 {0}", RacingSchedule.ReceptionHours), 14, TextAnchor.MiddleCenter, Ui.Dim);
            if (S.IsMet(track.Npc)) Ui.Label(card, GameText.Format("熟悉度 {0}", S.Relation(track.Npc)), 15, TextAnchor.MiddleCenter, Ui.Good);
        }

        private void BuildRaceMeetingDetail(Transform parent, RaceTrack track, GameDate date, RaceRegistration registration,
            bool canStart, RaceReceptionView view, Window w)
        {
            var meeting = S.MeetingAt(track.Id, date);
            bool today = date == S.Clock.Today;
            var header = Ui.Row(parent, 59, 12);
            Metric(0, RacingSchedule.Name(meeting), GameText.Format("{0} · 全天 · {1} 圈", RaceDateText(date), track.Laps), Ui.TextColor);
            Metric(126, "参赛费", $"¥{RacingSchedule.Fee(meeting):N0}", Ui.TextColor);
            Metric(138, "冠军奖金", $"¥{RacingSchedule.ChampionPrize(meeting):N0}", Ui.Good);

            var invited = S.RaceInvitations.Where(i => i.TrackId == track.Id && i.Day == date.TotalDays).Select(i => i.PersonId).ToArray();
            var arrived = today ? S.RaceParticipantIds(track.Id) : Array.Empty<string>();
            var people = arrived.Concat(invited).Distinct().ToArray();
            var heading = Ui.Row(parent, 35, 8);
            Ui.Size(Ui.Label(heading, GameText.Translate(today ? "参赛车友" : "已约同行"), 21, TextAnchor.MiddleLeft), 0, 35, 1).fontStyle = FontStyle.Bold;
            string rosterStatus = today ? GameText.Format("{0} 人已到场",arrived.Count) : GameText.Format("{0} 人已确认",invited.Length);
            Ui.Size(Ui.Label(heading, rosterStatus, 16, TextAnchor.MiddleRight, Ui.Good), 150, 35);
            var list = Ui.Scroll(parent);
            Ui.Size((RectTransform)list.parent.parent, -1, 0).GetComponent<LayoutElement>().flexibleHeight = 1;
            if (people.Length == 0) Line(list, GameText.Translate(!today ? "比赛日显示到场车友，可从人物交谈里邀请同行。"
                : "车友尚未到场，开赛时由赛场安排对手。"), 17, Ui.Dim);
            int perRow = people.Length > 8 ? 5 : 4;
            for (int first = 0; first < people.Length; first += perRow)
            {
                var row = Ui.Row(list, 110, 7);
                foreach (string person in people.Skip(first).Take(perRow))
                    BuildRaceRosterCard(row, person, invited.Contains(person), arrived.Contains(person), today, w);
                for (int i = Math.Min(people.Length - first, perRow); i < perRow; i++)
                    Ui.Size(Ui.Rect(row, "EmptyRacerCell"), 0, -1, 1);
            }

            if (registration?.Started == true) { Line(parent, GameText.Translate("你已参加本场比赛"), 17, Ui.Good); return; }
            var actions = Ui.Row(parent, 43, 8);
            if (registration == null)
            {
                string reason = S.RaceRegistrationBlocker(track.Id, date);
                Ui.Size(Ui.Label(actions, GameText.Translate(reason ?? "报名后加入日程，参赛费在开赛时扣除。"), 16, TextAnchor.MiddleLeft, reason == null ? Ui.Dim : Ui.Warn), 0, 43, 1);
                Ui.Size(Ui.Button(actions, GameText.Translate("确认报名"), () =>
                {
                    if (S.RegisterForRace(track.Id, date)) _upcomingScheduleDirty = true;
                    w.Rebuild();
                }, 19, Ui.ButtonHot, reason == null), 228, 42);
                return;
            }
            Ui.Size(Ui.Label(actions, GameText.Translate(canStart ? "开赛前选择本区车库的车辆" : "已报名 · 比赛当天全天可到场"), 16, TextAnchor.MiddleLeft, Ui.Dim), 0, 43, 1);
            if (S.CanCancelRaceRegistration(track.Id, date))
                Ui.Size(Ui.Button(actions, GameText.Translate("取消报名"), () =>
                {
                    if (S.CancelRaceRegistration(track.Id, date)) _upcomingScheduleDirty = true;
                    w.Rebuild();
                }, 16, Ui.ButtonSecondary), 100, 36);
            if (canStart)
                Ui.Size(Ui.Button(actions, GameText.Translate("选车并开赛"), () =>
                {
                    view.ChoosingVehicle = true;
                    w.ResetScrollOnRebuild = true;
                    w.Rebuild();
                }, 19, Ui.ButtonHot), 168, 42);

            void Metric(int width, string label, string value, Color color)
            {
                var col = Ui.Rect(header, label);
                Ui.Size(col, width, 59, width == 0 ? 1 : 0);
                Ui.VList(col, 0, 0);
                Ui.Size(Ui.Label(col, GameText.Translate(label), width == 0 ? 22 : 15, TextAnchor.MiddleLeft, width == 0 ? Ui.Accent : Ui.Dim),
                    -1, width == 0 ? 31 : 24);
                Ui.Size(Ui.Label(col, value, width == 0 ? 15 : 21, TextAnchor.MiddleLeft, color),
                    -1, width == 0 ? 26 : 33);
            }
        }

        private void BuildRaceRosterCard(Transform row, string id, bool invited, bool arrived, bool today, Window w)
        {
            var npc = S.CityPerson(id);
            if (npc == null) return;
            var result = S.LastRaceOpponentResult(id);
            var button = Ui.Size(Ui.Button(row, "", () => OpenRaceRosterPerson(id, arrived, result, w),
                bg: invited ? Ui.Accent : Ui.Edge), 0, 110, 1);
            var card = Ui.Panel(button.transform, "RacerCard", Ui.PanelBg2).rectTransform.Fill(1);
            var content = Ui.VList(card, 0, 6);
            content.childForceExpandHeight = true;
            var inner = Ui.Row(card, 96, 6);
            var portrait = Ui.Rect(inner, "RacerPortrait");
            Ui.Size(portrait, 57, 94);
            FitPortrait(portrait, id);
            var info = Ui.Rect(inner, "RacerDetails");
            Ui.Size(info, 0, 94, 1);
            Ui.VList(info, 2, 0).childAlignment = TextAnchor.MiddleLeft;
            Ui.Label(info, GameText.Translate(npc.Name), 18, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
            Ui.Label(info, result == null ? GameText.Translate("暂无成绩") : GameText.Format("上次第 {0} 名",result.Place), 14, TextAnchor.MiddleLeft, Ui.Dim);
            if (result != null) Ui.Label(info, GameText.Format("{0:0.00} 秒",result.Seconds), 14, TextAnchor.MiddleLeft);
            if (invited) Ui.Label(info, GameText.Translate(today && !arrived ? "受邀 · 未到" : "受你邀请"), 14, TextAnchor.MiddleLeft, Ui.Accent);
        }

        private void OpenRaceRosterPerson(string id, bool arrived, RaceOpponentResult result, Window parent)
        {
            var npc = S.CityPerson(id);
            OpenWindow(GameText.Translate(npc.Name), 525, 350, w =>
            {
                PersonSummary(w.Content, id, GameText.Translate(npc.Name), ProfileRoleText(npc.Role), 70, () => OpenCityPersonProfile(id));
                Line(w.Content, GameText.Translate("上次比赛成绩"), 20, Ui.Accent);
                if (result == null) Line(w.Content, GameText.Translate("暂无比赛成绩"), 16, Ui.Dim);
                else
                {
                    Line(w.Content, GameText.Format("第 {0} / {1} 名 · {2:0.00} 秒",result.Place,result.Competitors,result.Seconds), 18);
                    Line(w.Content, string.Join(" · ", LocalizedDate(new GameDate(result.Day)),
                        GameText.Translate(RaceTracks.Get(result.TrackId)?.Name ?? result.TrackId), GameText.Translate(result.Vehicle)), 15, Ui.Dim);
                }
                if (arrived)
                {
                    var actions = Ui.Row(w.Content, 40, 8);
                    Ui.Size(Ui.Button(actions, GameText.Translate("交谈"), () => OpenPersonDialogue(id, parent: w, onClosed: parent.Rebuild), 17), 108, 38);
                }
            });
        }

        private void BuildRaceVehicleSelection(Transform parent, RaceTrack track, RaceReceptionView view,
            IReadOnlyList<EventRaceBooking> bookings, bool collectorTrial, Window w)
        {
            bool practice = view.Tab == RaceReceptionTab.Practice;
            bool special = view.Tab == RaceReceptionTab.Special;
            var garage = RegionalGarages.ForTrack(track.Id);
            var heading = Ui.Row(parent, 38, 8);
            if (view.ChoosingVehicle)
                Ui.Size(Ui.Button(heading, GameText.Translate("‹ 返回赛程"), () => { view.ChoosingVehicle = false; w.Rebuild(); }, 16, Ui.ButtonSecondary), 117, 36);
            Ui.Size(Ui.Label(heading, GameText.Translate(garage.Name), 19, TextAnchor.MiddleLeft, Ui.Accent), 0, 38, 1);
            Ui.Size(Ui.Button(heading, GameText.Translate("从其他车库调入"), () => OpenWindow(GameText.Format("调入{0}",GameText.Translate(MotorCatalog.ClassName(_raceMotorClass))), 680, 575, transfer =>
                BuildMotorTransferPanel(transfer, garage, _raceMotorClass, "race:" + track.Id, () => { transfer.Close(); w.Rebuild(); })), 16), 218, 36);
            if (S.OwnedRacingGear.Count > 0 || S.Flags.Contains("racing:charity-medal"))
                Ui.Size(Ui.Button(heading, GameText.Translate("护具"), () => OpenWindow(GameText.Translate("赛车护具"), 650, 530, BuildRacingEventEquipment), 16), 62, 36);
            BuildMotorClassTabs(parent, _raceMotorClass, category =>
            { _raceMotorClass = category; _raceSelection = null; w.ResetScrollOnRebuild = true; w.Rebuild(); });

            var list = Ui.Scroll(parent);
            Ui.Size((RectTransform)list.parent.parent, -1, 0).GetComponent<LayoutElement>().flexibleHeight = 1;
            var motors = S.Garage.Where(v => !v.Commuter && v.GarageId == garage.Id
                && MotorCatalog.RaceClass(MotorCatalog.Get(v.ModelId).Kind) == _raceMotorClass).ToArray();
            if (motors.All(v => v.Id != _raceSelection)) _raceSelection = motors.FirstOrDefault()?.Id;
            foreach (var car in motors)
                MotorChoice(list, car.ModelId, GameText.Format("{0} · 车况 {1:0}%", GameText.Translate(MotorCatalog.Get(car.ModelId).Name), car.Condition),
                    () => { _raceSelection = car.Id; w.Rebuild(); }, selected: car.Id == _raceSelection);

            var selected = motors.FirstOrDefault(v => v.Id == _raceSelection);
            if (selected != null)
            {
                BuildMotorPerformance(list, MotorCatalog.Performance(selected), selected.Condition);
                if (track.Tier>0 && !special && !practice && MotorCatalog.Get(selected.ModelId).Kind==VehicleKind.Car)
                    ShowClubPace(list,track,selected,false);
                if (selected.EventBatteryWorn) Para(list, GameText.Format("电池老化 · 动力下降 25% · 有概率断电退赛并支付 {0} 救援费。",Money.FromYuan(1500)), 16, Ui.Warn);
                if (selected.SponsorRacesRemaining > 0) Line(list, GameText.Format("手机店贴纸赞助 · 正赛完赛 {0}/场 · 剩余 {1} 场",
                    Money.FromYuan(3000),selected.SponsorRacesRemaining), 16, Ui.Accent);
            }
            else if (!special || bookings.Count > 0)
                Line(list, GameText.Translate(S.HasGarage(garage.Id) ? "本区没有这一类入库车辆，可从其他车库调入。"
                    : "请到本区车库购买车位并停入车辆。"), 16, Ui.Warn);

            if (special)
            {
                if (collectorTrial)
                {
                    string reason = S.CollectorTrialBlocker;
                    Ui.Size(Ui.Button(list, GameText.Format("试驾顾若宁的收藏车 · {0} 圈",track.Laps), () =>
                    { if (S.StartCollectorTrial()) CloseWindowSilently(w); }, 18, Ui.ButtonBg, reason == null), -1, 44);
                    if (reason != null) Line(list, GameText.Dialogue(reason), 15, Ui.Dim);
                }
                foreach (var booking in bookings)
                {
                    string kind = booking.Kind;
                    string reason = S.EventRaceStartBlocker(kind, _raceSelection);
                    string title = kind == "wet" ? GameText.Format("湿地训练 · {0} · 抓地 60%", Money.FromYuan(1000))
                        : GameText.Format(kind == "rider" ? "吴磊挑战 · 输家请 {0} 夜宵" : "慈善赛 · {0} · 无奖金", Money.FromYuan(2000));
                    title = GameText.Format("{0} · {1} 圈",title,track.Laps);
                    Ui.Size(Ui.Button(list, title, () =>
                    { if (S.StartEventRace(kind, _raceSelection)) CloseWindowSilently(w); }, 18, Ui.ButtonBg, reason == null), -1, 44);
                    if (reason != null) Line(list, GameText.Dialogue(reason), 15, Ui.Dim);
                }
                return;
            }

            string recordKey = $"{track.Id}:{_raceMotorClass}:" + (practice ? "practice-lap" : "race");
            var record = S.RacingRecords.FirstOrDefault(r => r.Key == recordKey);
            if (record?.BestOnCurrentCourse == true)
                Line(list, GameText.Format("{0} · {1:0.00} 秒",GameText.Translate(practice ? "最快单圈" : "个人最佳"),record.BestSeconds), 16, Ui.Good);
            string blocker = S.RaceBlocker(track.Id, _raceSelection, practice);
            if (blocker != null) Para(parent, GameText.Translate(blocker), 16, Ui.Warn);
            if (practice)
                Line(parent, GameText.Format("驾驶时时钟暂停，结束后每完成一圈结算 {0} 游戏分钟",CityLifeCatalog.ManualAttemptMinutes), 16, Ui.Dim);
            int fee = practice ? RacingSchedule.PracticeFee : RacingSchedule.Fee(S.CurrentRaceMeeting);
            string start = GameText.Format(practice ? "报名练习 · {0} 圈 · ¥{1:N0}" : "开始比赛 · {0} 圈 · ¥{1:N0}", track.Laps, fee);
            var action = Ui.Size(Ui.Button(parent, start, () =>
            {
                if (S.StartRace(track.Id, _raceSelection, practice)) CloseWindowSilently(w);
                else w.Rebuild();
            }, 19, Ui.ButtonHot, blocker == null), -1, 44);
            action.Tip(GameText.Translate("固定 1× · W/S 加速或减速 · A/D 转向 · Shift 手刹 · 空格暂停 · R 复位罚 5 秒。"));
        }

        private void BuildRacingEventEquipment(Window w)
        {
            if (S.Flags.Contains("racing:charity-medal")) Line(w.Content, GameText.Translate("已获慈善赛纪念奖牌"), 16, Ui.Good);
            if (S.OwnedRacingGear.Count == 0) return;
            Line(w.Content, GameText.Format("赛车护具 · 当前防伤 {0:0.#}%", S.RacingInjuryReduction * 100), 18, Ui.Accent);
            foreach (var item in S.OwnedRacingGear)
            {
                var gear = item;
                Line(w.Content, GameText.Format("{0} · 成色 {1}% · {2}", GameText.Translate(gear.Name),gear.Condition,
                    GameText.Translate(gear.Equipped ? "已装备" : "未装备")), 16);
                var row = Ui.Row(w.Content, 36, 6);
                Ui.Size(Ui.Button(row, GameText.Translate(gear.Equipped ? "卸下" : "装备"), () => { S.EquipRacingGear(gear.Id, !gear.Equipped); w.Rebuild(); }, 16), -1, 36, 1);
                Ui.Size(Ui.Button(row, GameText.Format("整修 · {0} / 30 分钟",Money.FromYuan(1000)),
                    () => { S.RepairRacingGear(gear.Id); w.Rebuild(); }, 16, Ui.ButtonBg, gear.Condition < 100), -1, 36, 1);
            }
        }

        private void BuildRaceInvitationChoices(Window w, string personId, string selectedTrack, Action<string> selectTrack)
        {
            var person = S.CityPerson(personId);
            var tracks = RaceTracks.All.Where(t => S.City.HasPlace(t.Id) && S.DistrictAccessTier >= t.Tier).ToArray();
            if (person == null || tracks.Length == 0)
            {
                Para(w.Content, GameText.Translate("当前没有可邀约的赛场。"), 18, Ui.Dim);
                return;
            }
            int trackIndex = Math.Max(0, Array.FindIndex(tracks, t => t.Id == selectedTrack));
            var track = tracks[trackIndex];
            PersonSummary(w.Content, personId, GameText.Translate(person.Name), GameText.Translate("邀请同场参赛"));
            Ui.Size(Ui.Choice(w.Content, tracks.Select(t => GameText.Translate(t.Name)), trackIndex, index =>
            { selectTrack(tracks[index].Id); w.Rebuild(); }), -1, 40);
            var day = S.Clock.Today;
            if (S.CurrentRaceMeeting == RaceMeeting.None)
                day = RacingSchedule.Next(day);
            var bookings = S.RaceInvitations;
            for (int i = 0; i < 3; i++, day = RacingSchedule.Next(day))
            {
                GameDate date = day;
                var card = BusinessCard(w.Content, LocalizedDate(date) + " · " + GameText.Translate(RacingSchedule.Name(RacingSchedule.On(date))));
                Line(card, GameText.Format("全天 · {0}",GameText.Translate(track.Name)), 16, Ui.Dim);
                bool booked = bookings.Any(invite => invite.PersonId == person.Id && invite.TrackId == track.Id && invite.Day == date.TotalDays);
                if (booked)
                {
                    Line(card, GameText.Translate("已预约"), 16, Ui.Good);
                }
                else
                {
                    string why = S.RaceInviteBlocker(person.Id, track.Id, date);
                    if (why != null) Para(card, GameText.Dialogue(why), 15, Ui.Dim);
                    Ui.Size(Ui.Button(card, GameText.Format("邀请 {0}",GameText.Translate(person.Name)), () =>
                    { if (S.InviteRaceOpponent(person.Id, track.Id, date)) w.Rebuild(); },
                        17, Ui.ButtonHot, why == null), -1, 38);
                }
            }
        }
        public void BeginDrivingHud()
        {
            foreach (var w in _windows.ToArray()) CloseWindowSilently(w);
            CloseDock();
            _hudCanvas.enabled = false;
            _raceHadToasts = _toastCanvas.enabled;
            _toastCanvas.enabled = false;
            _invitationCanvas.enabled = false;
            _labelCanvas.enabled = false;
            _dockCanvas.enabled = false;
            _drivingHud = Ui.Rect(_modalCanvas.transform, "DrivingHud").Fill();
            Color surface = RaceSlate;
            var race = S.ActiveRace;

            _drivingRivalNames = new RectTransform[race.RivalProgress.Length];
            for (int i = 0; i < _drivingRivalNames.Length; i++)
            {
                string id = i < race.Opponents.Count ? race.Opponents[i].PersonId : null;
                var plate = _drivingRivalNames[i] = RaceHudSurface(_drivingHud, "RaceRivalName_" + i, surface);
                plate.anchorMin = plate.anchorMax = Vector2.one * .5f;
                plate.pivot = new Vector2(.5f, 0);
                var caption = Ui.Label(plate, LocalizedRaceOpponent(id, i), 16, TextAnchor.MiddleCenter, Color.white);
                caption.fontStyle = FontStyle.Bold;
                caption.rectTransform.Fill(2);
                plate.sizeDelta = new Vector2(Mathf.Ceil(caption.preferredWidth) + 14, 24);
                plate.gameObject.SetActive(false);
            }

            var timing = RaceHudSurface(_drivingHud,"RaceTiming",surface).Anchor(0,1,0,1,30,-151,-330,26);
            string mode = S.PlayingRound != null ? GameText.Format("年度锦标赛 · 第 {0} 站",S.PlayingRound.Number)
                : GameText.Translate(race.PaidPractice ? "自由练习" : race.Practice ? "计时练习" : RacingSchedule.Name(race.Meeting));
            RaceLabel(timing,GameText.Translate(race.Track.Name)+"  /  "+mode,18,Color.white).rectTransform.Anchor(0,1,1,1,11,-35,8,4);
            RaceLabel(timing,GameText.Translate(race.Practice ? "练习" : "POS"),16,RaceGold).rectTransform.Anchor(0,1,0,1,12,-67,-114,40);
            RaceLabel(timing,GameText.Translate("LAP"),16,RaceGold).rectTransform.Anchor(.5f,1,1,1,2,-67,8,40);
            _drivingStats=RaceLabel(timing,"",36,Color.white);
            _drivingStats.rectTransform.Anchor(0,0,.5f,0,12,6,3,-65);
            _drivingLap=RaceLabel(timing,"",36,Color.white);
            _drivingLap.rectTransform.Anchor(.5f,0,1,0,2,6,4,-65);
            if (!race.Practice)
            {
                _raceAhead=RowAt(158,surface,Color.white);
                _racePlayerRow=RowAt(194,RaceGold,Color.black);
                _raceBehind=RowAt(230,surface,Color.white);
            }
            Text RowAt(int top,Color bg,Color fg)
            {
                var panel=RaceHudSurface(_drivingHud,"RacePositionRow",bg).Anchor(0,1,0,1,30,-top-32,-330,top);
                var label=RaceLabel(panel,"",18,fg);
                label.rectTransform.Anchor(0,0,1,1,12,0,8,0);
                return label;
            }
            var clock=RaceHudSurface(_drivingHud,"RaceLapClock",surface).Anchor(1,1,1,1,-318,-158,30,26);
            _raceClock=RaceLabel(clock,"",29,Color.white);
            _raceClock.rectTransform.Anchor(0,1,1,1,13,-48,8,4);
            _drivingBestLap=RaceLabel(clock,"",19,RaceSilver);
            _drivingBestLap.rectTransform.Anchor(0,1,1,1,13,-84,8,49);
            _drivingSector=RaceLabel(clock,"",17,RaceGold);
            _drivingSector.rectTransform.Anchor(0,0,1,0,13,5,8,-39);

            _drivingHint=RaceLabel(_drivingHud,"",21,RaceGold);
            _drivingHint.rectTransform.Anchor(0,1,0,1,30,-319,-485,270);
            var hintOutline=_drivingHint.gameObject.AddComponent<Outline>();
            hintOutline.effectColor=Color.black;

            var map=RaceHudSurface(_drivingHud,"CircuitMap",surface).Anchor(0,0,0,0,30,28,-282,-209);
            Instrument(map,RaceInstrumentGraphic.Kind.Course,7,18);
            _raceDrivers=Instrument(map,RaceInstrumentGraphic.Kind.Drivers,7,18);
            var symbols=RaceLabel(map,GameText.Translate(race.Practice ? "● 我" : "<color=#F7BD43>● 我</color>       ● 对手"),14,RaceSilver);
            symbols.rectTransform.Anchor(0,0,1,0,12,1,8,-24);

            var instruments=Ui.Rect(_drivingHud,"RaceInstruments").Anchor(1,0,1,0,-258,28,30,-256);
            _raceDial=Instrument(instruments,RaceInstrumentGraphic.Kind.Speed,0,0);
            _drivingSpeed=Ui.Label(instruments,"",49,TextAnchor.MiddleCenter,Color.white);
            _drivingSpeed.color=Color.white;
            _drivingSpeed.fontStyle=FontStyle.Bold;
            _drivingSpeed.rectTransform.Anchor(0,.40f,1,.75f);
            Ui.Label(instruments,"km/h",18,TextAnchor.MiddleCenter,RaceSilver).rectTransform.Anchor(0,.32f,1,.46f);
            _drivingThrottle=BuildRacePedal(instruments,"油门",155,new Color(.44f,.86f,.66f),out _);
            _drivingBrake=BuildRacePedal(instruments,"制动",179,RaceGold,out _drivingBrakeLabel);
            _drivingHandbrake=Ui.Label(instruments,GameText.Translate("手刹"),16,TextAnchor.MiddleCenter,RaceGold);
            _drivingHandbrake.rectTransform.Anchor(0,.70f,1,.84f);

            _racePauseActions=RaceHudSurface(_drivingHud,"RacePauseActions",RaceSlate).Anchor(.5f,.5f,.5f,.5f,-312,-99,-312,-99);
            Ui.Label(_racePauseActions,GameText.Translate("比赛已暂停"),26,TextAnchor.MiddleCenter,Color.white).rectTransform.Anchor(0,1,1,1,12,-47,12,5);
            Ui.Label(_racePauseActions,GameText.Translate("WASD / 方向键驾驶    Shift 手刹    R 复位    Tab 全景"),18,TextAnchor.MiddleCenter,RaceSilver)
                .rectTransform.Anchor(0,1,1,1,8,-86,8,48);
            Ui.Label(_racePauseActions,GameText.Translate("右键转动视角    滚轮缩放    V 回正"),16,TextAnchor.MiddleCenter,RaceSilver)
                .rectTransform.Anchor(0,1,1,1,8,-119,8,83);
            var row=Ui.Row(_racePauseActions,42,7).Anchor(0,0,1,0,16,14,16,-60);
            Ui.Size(Ui.Button(row,GameText.Translate("继续比赛"),()=>race.Paused=false,17,Ui.ButtonHot),0,42,1);
            Ui.Size(Ui.Button(row,GameText.Translate("复位 +5 秒"),()=>{race.Recover();race.Paused=false;},16),0,42,1);
            Ui.Size(Ui.Button(row,GameText.Translate(race.Practice?"结束练习":"退赛"),race.Abandon,16),0,42,1);
            var pausePlate = RaceHudSurface(_drivingHud, "RacePauseControl", surface).Anchor(1, 1, 1, 1, -157, -197, 30, 162);
            var pause = pausePlate.gameObject.AddComponent<Button>();
            pause.targetGraphic = pausePlate.GetComponent<RaceTimingPlate>();
            pause.targetGraphic.raycastTarget = true;
            Ui.SteadyButtonFeedback(pause);
            pause.onClick.AddListener(() => race.Paused = !race.Paused);
            var pauseLabel = Ui.Label(pausePlate, GameText.Translate("Esc  暂停"), 17, TextAnchor.MiddleCenter, RaceSilver);
            pauseLabel.raycastTarget = false;
            pauseLabel.rectTransform.Fill();

            RaceInstrumentGraphic Instrument(RectTransform parent,RaceInstrumentGraphic.Kind kind,int pad,int bottom)
            {
                var layer=Ui.Rect(parent,kind.ToString()).Anchor(0,0,1,1,pad,bottom,pad,pad);
                var g=layer.gameObject.AddComponent<RaceInstrumentGraphic>();g.Bind(race,kind);return g;
            }
            _drivingCountdown = Ui.Label(_drivingHud, "", 142, TextAnchor.MiddleCenter, new Color(1, .87f, .57f));
            _drivingCountdown.fontStyle = FontStyle.Bold;
            _drivingCountdown.rectTransform.Anchor(.5f, .59f, .5f, .59f, -210, -106, -210, -106);
            var outline = _drivingCountdown.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(.18f, .085f, .02f, .94f);
            outline.effectDistance = new Vector2(4, -4);
            UpdateDrivingHud();
        }

        private Text _racePlayerRow, _raceClock;
        private static Text RaceLabel(Transform parent,string text,int size,Color color) =>
            Ui.Label(parent,text,size,TextAnchor.MiddleLeft,color);

        private string LocalizedRaceOpponent(string id, int index) => S.CityPerson(id) is CityPersonDefinition person
            ? GameText.Translate(person.Name) : GameText.Format("车手 {0}",index + 1);

        private static string LapClock(double seconds) =>
            TimeSpan.FromSeconds(Math.Max(0,seconds)).ToString(@"mm\:ss\.fff");

        private static RectTransform RaceHudSurface(Transform parent, string name, Color color)
        {
            var panel = Ui.Rect(parent,name).gameObject.AddComponent<RaceTimingPlate>();
            panel.color=color;
            panel.raycastTarget = false;
            return panel.rectTransform;
        }

        internal void UpdateDrivingRivalNames(Camera camera, RaceTrackView view)
        {
            for (int i = 0; i < _drivingRivalNames.Length; i++)
            {
                var plate = _drivingRivalNames[i];
                var screen = camera.WorldToScreenPoint(view.RivalNamePosition(i));
                bool visible = screen.z > camera.nearClipPlane && camera.pixelRect.Contains(screen);
                if (plate.gameObject.activeSelf != visible) plate.gameObject.SetActive(visible);
                if (visible && RectTransformUtility.ScreenPointToLocalPointInRectangle(_drivingHud, screen, null, out Vector2 local))
                    plate.anchoredPosition = local;
            }
        }

        private static Image BuildRacePedal(RectTransform parent, string title, int top, Color color, out Text label)
        {
            label = Ui.Label(parent, GameText.Translate(title), 15, color: RaceSilver);
            label.rectTransform.Anchor(0, 1, 0, 1, 44, -top - 21, -91, top);
            var rail = RaceHudSurface(parent, title + "Bar", new Color32(63,78,84,255));
            rail.Anchor(0, 1, 1, 1, 90, -top - 15, 46, top + 7);
            var track = RaceHudSurface(rail, "Track", RaceSlate).Fill(1);
            var fill = Ui.Panel(track, "PedalFill", color);
            fill.raycastTarget = false;
            fill.rectTransform.Anchor(0, 0, 0, 1);
            return fill;
        }

        public void UpdateDrivingHud()
        {
            var race = S.ActiveRace;
            if (race == null || _drivingHud == null) return;
            int position=race.Position;
            _drivingLap.text=$"{Math.Min(race.Laps,race.Lap+1)} / {race.Laps}";
            _drivingStats.text=race.Practice ? GameText.Translate("单人") : $"{position:00} / {race.CompetitorCount:00}";
            _racePauseActions.gameObject.SetActive(race.Paused);
            _raceClock.text=GameText.Format("本圈   {0}",LapClock(race.CurrentLapSeconds));
            _drivingBestLap.text=GameText.Format("最佳圈    {0}",race.Lap>0 ? LapClock(race.BestLap) : "—");
            _drivingSector.text=GameText.Format("计时段  {0} / 4",race.CompletedSectors+1)
                +(race.Penalty>0?GameText.Format("     罚时 +{0:0.#} s",race.Penalty):"");
            if (!race.Practice)
            {
                int ahead=-1,behind=-1;
                for(int i=0;i<race.RivalProgress.Length;i++)
                {
                    double at=race.RivalProgress[i];
                    if(at>race.Progress && (ahead<0 || at<race.RivalProgress[ahead])) ahead=i;
                    if(at<=race.Progress && (behind<0 || at>race.RivalProgress[behind])) behind=i;
                }
                RivalRow(_raceAhead,ahead,position-1);
                RivalRow(_raceBehind,behind,position+1);
                _racePlayerRow.text=GameText.Format("{0:00}     我     {1}",position,GameText.Translate(race.Model.Name));
            }
            void RivalRow(Text label,int index,int place)
            {
                label.transform.parent.gameObject.SetActive(index>=0);
                if(index<0)return;
                string id=index<race.Opponents.Count ? race.Opponents[index].PersonId : null;
                label.text=$"{place:00}     {LocalizedRaceOpponent(id,index)}     {Math.Abs(race.RivalProgress[index]-race.Progress):0} m";
            }
            _raceDrivers.SetVerticesDirty();
            _raceDial.SetVerticesDirty();
            _drivingSpeed.text=$"{race.DisplayKph:0}";
            _drivingThrottle.rectTransform.anchorMax = new Vector2((float)race.ThrottleInput, 1);
            _drivingBrake.rectTransform.anchorMax = new Vector2((float)race.BrakeInput, 1);
            _drivingBrakeLabel.text = GameText.Translate(race.Reversing ? "倒车" : "刹车");
            _drivingHandbrake.gameObject.SetActive(race.HandbrakeHeld);
            _drivingHint.text = race.Paused ? "" : GameText.Dialogue(race.ContactFeedback ?? (!race.Drifting ? ""
                : race.HandbrakeHeld ? "松开手刹 · 修正车头" : "修正车头 · 恢复抓地"));

            int lights = race.StartLights;
            _drivingCountdown.gameObject.SetActive(!race.Paused && (lights > 0 || race.ShowGo));
            if (lights > 0 || race.ShowGo)
            {
                _drivingCountdown.text = lights > 0 ? lights.ToString() : GameText.Translate("GO!");
                _drivingCountdown.color = lights > 0 ? new Color(1, .87f, .57f) : new Color(.6f, 1f, .55f);
                float age = lights > 0 ? lights - (float)race.Countdown : (float)race.Elapsed;
                _drivingCountdown.rectTransform.localScale = Vector3.one * (1 + .22f * (1 - Mathf.Clamp01(age / .23f)));
            }
        }

        public void EndDrivingHud(string report)
        {
            if(_drivingHud!=null)Kill.It(_drivingHud.gameObject);_drivingHud=null;
            _drivingRivalNames = Array.Empty<RectTransform>();
            _hudCanvas.enabled=true;_labelCanvas.enabled=true;_dockCanvas.enabled=true;
            _invitationCanvas.enabled = true;
            _toastCanvas.enabled = _raceHadToasts;
            var result = S.LastRaceSettlement;
            bool animateOnOpen = true;
            OpenWindow(result?.Practice == true ? "练习结算" : "比赛结算", 980, 400, w =>
            {
                var reveal = animateOnOpen ? NewUiReveal() : null;
                animateOnOpen = false;
                if (result == null) Para(w.Content, report, 20);
                else BuildRaceSettlement(w.Content, result, reveal);
                var footer = Ui.Row(w.Content, 40);
                Ui.Size(Ui.Rect(footer, "FooterSpace"), 0, -1, 1);
                Ui.Size(Ui.Button(footer, GameText.Translate("回到赛场接待处"), () =>
                { CloseWindowSilently(w); if (S.CurrentPlace != null) OnEnteredPlace(S.CurrentPlace); }, 17, Ui.ButtonHot), 270, 40);

                PlayUiReveal(reveal);
            }, fitContent: true);
        }

        private void BuildRaceSettlement(Transform content, RaceSettlement result, UiReveal reveal)
        {
            string mode = GameText.Translate(result.EventTitle ?? (result.Practice ? "计时练习" : RacingSchedule.Name(result.Meeting)));
            Line(content, GameText.Translate(result.Track) + " · " + mode + " · " + GameText.Translate(result.Vehicle), 21, Ui.Accent);
            var summary = Ui.Row(content, 50, 8);
            reveal?.Fade(summary, .03f);
            string place = result.Abandoned ? GameText.Translate(result.Practice ? "练习已结束" : "已退赛")
                : result.Practice ? GameText.Translate("练习完成") : GameText.Format("第 {0} / {1} 名", result.Position, result.Competitors);
            Ui.Size(Ui.Label(summary, $"<b>{place}</b>", 28, TextAnchor.MiddleCenter, Ui.Accent), 0, 50, 1);
            if (!result.Practice)
            {
                var prize = Ui.Size(Ui.Label(summary, "<b>" + GameText.Format("奖金 {0}",Money.FromYuan(result.Prize)) + "</b>", 24, TextAnchor.MiddleCenter, Ui.Good), 0, 50, 1);
                reveal?.CountMoney(prize, Money.FromYuan(result.Prize), amount => "<b>" + GameText.Format("奖金 {0}", amount) + "</b>");
            }
            Ui.Size(Ui.Label(summary, GameText.Format("用时 {0:0.00} 秒", result.Seconds), 21, TextAnchor.MiddleCenter), 0, 50, 1);
            Line(content, GameText.Format("罚时 {0:0} 秒 · 碰撞 {1} 次 · 车况 {2:0}%", result.Penalty, result.Collisions, result.Condition)
                + " · " + (result.Injury > 0 ? GameText.Format("健康 -{0:0}", result.Injury) : GameText.Translate("未受伤"))
                + (result.PersonalBest ? " · " + GameText.Translate("个人最佳") : ""), 16, Ui.Dim);
            if (result.Standings.Length > 0) BuildRaceStandings(content, result);
            if (result.ExtraCopy != null)
            {
                Para(content, GameText.Render(result.ExtraCopy.ToString(), result.ExtraCopy), 16, Ui.Accent);
                if (!string.IsNullOrEmpty(result.ExtraAfterCopy)) Para(content, GameText.Dialogue(result.ExtraAfterCopy), 16, Ui.Accent);
            }
            else if (!string.IsNullOrEmpty(result.Extra)) Para(content, GameText.Dialogue(result.Extra), 16, Ui.Accent);
        }

        private void BuildRaceStandings(Transform parent, RaceSettlement result)
        {
            var table = Ui.Rect(parent, "RaceStandings");
            Ui.VList(table, 2, 0);
            var changes = result.Relationships.ToDictionary(change => change.PersonId);
            var header = Ui.Row(table, 28, 8);
            AddRank(header, GameText.Translate("名次"), Ui.Dim);
            Ui.Size(Ui.Rect(header, "PortraitSpace"), 28);
            AddCells(header, GameText.Translate("车手"), GameText.Translate("车辆"), GameText.Translate("用时"), GameText.Translate("交情变化"), Ui.Dim, Ui.Dim);
            foreach (var entry in result.Standings)
            {
                var row = Ui.Row(table, 34, 8);
                if (entry.Player || entry.Place % 2 == 0)
                {
                    var fill = row.gameObject.AddComponent<Image>();
                    fill.color = entry.Player ? Ui.PanelBg2 : Ui.FlatBand;
                    fill.raycastTarget = false;
                }
                Color color = entry.Player ? Ui.Accent : Ui.TextColor;
                AddRank(row, entry.Place.ToString(), color);
                if (entry.Player || string.IsNullOrEmpty(entry.PersonId)) Ui.Size(Ui.Rect(row, "PortraitSpace"), 28);
                else PortraitThumb(row, entry.PersonId, 28, null);
                int delta = !entry.Player && changes.TryGetValue(entry.PersonId, out var change) ? change.After - change.Before : 0;
                string name = entry.Player ? entry.Name + " · " + GameText.Translate("你") : GameText.Translate(entry.Name)
                    + (entry.Invited ? " · " + GameText.Translate("受邀") : "");
                AddCells(row, name, GameText.Translate(entry.Vehicle),
                    GameText.Format("{0:0.00} 秒",entry.Seconds), delta == 0 ? "—" : $"{delta:+0;-0}", color,
                    delta > 0 ? Ui.Good : delta < 0 ? Ui.Warn : Ui.Dim);
            }

            void AddRank(Transform row, string label, Color color) =>
                Ui.Size(Ui.Label(row, label, 16, TextAnchor.MiddleCenter, color), 56);

            void AddCells(Transform row, string name, string vehicle, string time, string relation, Color color, Color relationColor)
            {
                Ui.Size(Ui.Label(row, name, 17, color: color), 0, -1, 1);
                Ui.Size(Ui.Label(row, vehicle, 16, color: Ui.Dim), 0, -1, 1);
                Ui.Size(Ui.Label(row, time, 16, TextAnchor.MiddleRight, color), 104);
                Ui.Size(Ui.Label(row, relation, 16, TextAnchor.MiddleCenter, relationColor), 100);
            }
        }
    }
}
