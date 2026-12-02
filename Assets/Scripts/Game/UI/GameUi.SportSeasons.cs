using System;
using System.Linq;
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
        private static string WeekLabel(LeagueRound r)
        {
            var start = new GameDate(r.StartDay);
            return $"{start.Month}/{start.Day}—{new GameDate(r.EndDay).Day}";
        }
        private static void LeagueBadge(Transform parent, int id, int size)
        {
            var image = Ui.Rect(parent, "队徽").gameObject.AddComponent<Image>();
            image.sprite = LeagueCrests.Get(id);
            image.preserveAspect = true;
            image.raycastTarget = false;
            Ui.Size(image.rectTransform, size, size);
        }
        private RectTransform LeagueEntrant(Transform parent, SportSeason season, int team, int size)
        {
            var row = Ui.Row(parent, size, 9);
            if (season.Football) LeagueBadge(row, season.Crest(team), size);
            Ui.Size(Ui.Label(row, LeagueCompetitor(season, team), size > 48 ? 24 : 18), 0, size, 1);
            return row;
        }
        private static string LeagueCompetitor(SportSeason season, int index) =>
            season.Names[index] + (!season.Football && index == 0 ? " · 你" : "");
        internal void OpenLeague(LeagueSport sport, int year = 0)
        {
            bool football = sport == LeagueSport.Football;
            if ((football ? S.FootballAccessBlocker : S.RacingAccessBlocker) is string locked) { Toast(locked); return; }
            int nowYear = S.Clock.Today.Year;
            int tab = year == 0 ? 0 : 1;
            if (year == 0) year = nowYear;
            string[] labels = { "总览", football ? "赛历与积分" : "赛事日程", football ? "我的球队" : "车手与车库", "历届冠军" };
            UiIcon[] icons = { football ? UiIcon.Football : UiIcon.Racing, UiIcon.Calendar, football ? UiIcon.Contacts : UiIcon.Garage, UiIcon.Prestige };
            if (football)
            {
                labels = labels.Append("射手榜").ToArray();
                icons = icons.Append(UiIcon.Football).ToArray();
            }
            string title = football ? "足球" : "赛车";
            var window = OpenWindow(title, 1300, 800, w =>
            {
                var nav = Ui.Row(w.Content, 44, 6);
                for (int i = 0; i < labels.Length; i++)
                {
                    int index = i;
                    var button = Ui.Size(Ui.Button(nav, labels[i], () => { tab = index; if (index != 4) year = nowYear; w.Rebuild(); }, 18, Ui.SelectedButton(tab == i)), 0, 40, 1);
                    Ui.ButtonArtwork(button, icons[i]);
                }
                var season = S.Season(sport, year);
                var next = season.Next(S.Clock.Today.TotalDays);
                var table = season.Table();
                var columns = Ui.Row(w.Content, -1, 12);
                columns.GetComponent<LayoutElement>().flexibleHeight = 1;
                if (tab == 4)
                {
                    LeagueScorerBoard(LeagueColumn(columns, $"第 {year} 年 · 射手榜", true, standings: true), season);
                    return;
                }
                if (tab == 3)
                {
                    var list = LeagueList(LeagueColumn(columns, "历届冠军", football, innerTab: true));
                    var archive = S.SeasonHistory(sport).ToArray();
                    if (archive.Length == 0) Line(list, "首个赛季结束后，这里会留下年度冠军。", 19, Ui.Dim);
                    foreach (var entry in archive)
                    {
                        var winner = entry.Table()[0];
                        var row = Ui.Row(list, 58, 10);
                        if (entry.Football) LeagueBadge(row, entry.Crest(winner.Team), 48);
                        Ui.Size(Ui.Label(row, $"第 {entry.Year} 年　{LeagueCompetitor(entry, winner.Team)}　{winner.Points} 分", 21), 0, 52, 1);
                        Ui.Size(Ui.Button(row,"最终积分榜",()=>{ year=entry.Year; tab=1; w.Rebuild(); }),145,40);
                        if (winner.Team == 0) Ui.Size(Ui.Button(row,"冠军纪念",()=>PlayChampionship(entry),18,Ui.ButtonHot),140,40);
                    }
                    return;
                }
                if (tab == 2)
                {
                    var club = LeagueColumn(columns, football ? "球队资料" : "我的车手资料", football, innerTab: true);
                    LeagueEntrant(club, season, 0, 94);
                    if (!season.Joined) Ui.Size(Ui.Button(club,"报名本赛季",()=>LeagueIdentity(season, w),18,Ui.ButtonHot),-1,42);
                    else if (football && !season.Finished) Ui.Size(Ui.Button(club,"更换队徽",()=>LeagueIdentity(season, w)),-1,40);
                    if (football)
                    {
                        var roster = LeagueColumn(columns, "五人阵容", football, innerTab: true);
                        foreach (string person in season.Squad)
                            PersonSummary(roster, person, S.CityPerson(person)?.Name ?? person, S.CityPersonRole(person), onClick:()=>OpenCityPerson(person));
                        Ui.Size(Ui.Button(club,"桥东友谊赛",()=>OpenFiveAsideRegistration(S.City.GetPlace(CityLifeCatalog.FiveAsideVenueId))),-1,42);
                    }
                    else
                    {
                        var garage=LeagueColumn(columns, "入库车辆与改装", football, innerTab: true);
                        var list=LeagueList(garage);
                        foreach (var car in S.Garage.Where(v=>MotorCatalog.Get(v.ModelId)?.Kind==VehicleKind.Car))
                        {
                            var row=Ui.Row(list,64,8);
                            MotorThumbnail(row,car.ModelId,64);
                            Ui.Size(Ui.Label(row,$"{MotorCatalog.Get(car.ModelId).Name}　车况 {car.Condition:0}%",19),0,58,1);
                            Line(list,$"动力 {car.Motor} 级　传动 {car.Battery} 级　轮胎 {car.Tyres} 级　悬挂 {car.Steering} 级",16,Ui.Dim);
                        }
                        if (!S.Garage.Any(v=>MotorCatalog.Get(v.ModelId)?.Kind==VehicleKind.Car)) Line(list,"还没有入库的四轮赛车。",18,Ui.Dim);
                        Ui.Size(Ui.Button(garage,"前往湖岸汽车城整备",()=>{ if(S.CurrentPlace?.Id=="motor_cars") OpenMotorWorkshop(); else if(S.BeginCityTravel("motor_cars")) CloseAllWindows(); }),-1,40);
                    }
                    return;
                }
                if (tab == 1)
                {
                    var schedule = LeagueColumn(columns, $"第 {year} 年　{(football ? "双循环赛程" : "八站锦标赛")}", football, innerTab: true);
                    if (!football && year==nowYear) Ui.Size(Ui.Button(schedule,"组织小赛 / 大赛",()=>OrganizeClubRace()),-1,40);
                    var list = LeagueList(schedule);
                    foreach (var round in season.Rounds)
                    {
                        var row=Ui.Row(list,40,6);
                        if (football) LeagueBadge(row,season.Crest(round.Rival),30);
                        string name=football ? season.Names[round.Rival] : RaceTracks.Get(round.Venue).Name;
                        Ui.Size(Ui.Label(row,$"{round.Number:00}　{WeekLabel(round)}　{name}",17),0,38,1);
                        if(round.Complete) Ui.Size(Ui.Button(row,season.Result(round),()=>OpenLeagueRound(season,round),16),90,34);
                        else Ui.Size(Ui.Label(row,round==next?"下一场":"待赛",16),82,36);
                    }
                    LeagueBoard(LeagueColumn(columns, "积分榜", football, standings: true), season, table, true);
                    return;
                }
                var feature=LeagueColumn(columns, season.Title + "　·　第 " + year + " 年", football);
                if (season.Finished)
                {
                    Line(feature,"年度冠军",21,Ui.Accent); LeagueEntrant(feature,season,table[0].Team,88);
                    if (table[0].Team==0) Ui.Size(Ui.Button(feature,"回看夺冠",()=>PlayChampionship(season)), -1,40);
                }
                else if(next!=null && S.City.HasPlace(next.Venue))
                {
                    bool active = S.Clock.Today.TotalDays >= next.StartDay;
                    if (football)
                    {
                        var pitch = SportLeagueDecoration.Add(feature, SportLeagueDecoration.Part.Pitch, true);
                        pitch.SetSiblingIndex(1);
                        pitch.Anchor(0, 1, 1, 1, 7, -221, 7, 45);
                    }
                    var round = Line(feature,(active?"本周":"下一场")+$"　·　第 {next.Number} / {season.Rounds.Length} "+(football?"轮":"站"),21,Ui.Accent);
                    var entrant = LeagueEntrant(feature, season, 0, 64);
                    if (football)
                    {
                        round.color = Ui.ReadableInk(Ui.TextColor, Ui.FlatWell);
                        LeagueEntrant(feature, season, next.Rival, 64);
                    }
                    else
                    {
                        SportLeagueDecoration.Add(entrant, SportLeagueDecoration.Part.RaceLane, false);
                        var driver = entrant.GetComponentInChildren<Text>();
                        driver.GetComponent<LayoutElement>().ignoreLayout = true;
                        driver.rectTransform.Anchor(0, 0, SportLeagueDecoration.RaceIdentityWidth, 1, 0, 1, 6, 1);
                        var station = SportLeagueDecoration.Add(feature, SportLeagueDecoration.Part.RaceStation, false);
                        station.SetSiblingIndex(1);
                        station.Anchor(0, 1, 1, 1, 9, -81, 9, 52);
                        round.color = Ui.ReadableInk(Ui.Accent, Ui.Chrome);
                    }
                    var place=S.City.GetPlace(next.Venue);
                    Line(feature,place.Name+"　·　"+WeekLabel(next),21);
                    Line(feature,S.LeagueHours(next),17,Ui.Dim);
                    if (!season.Joined) Ui.Size(Ui.Button(feature,football?"报名本赛季 · 选队徽":"报名本赛季",()=>LeagueIdentity(season,w),19,Ui.ButtonHot),-1,42);
                    if (S.CurrentPlace!=place)
                        Ui.Size(Ui.Button(feature,"前往"+place.Name,()=>{ if(S.BeginCityTravel(place.Id)) CloseAllWindows(); },18,Ui.ButtonHot,S.DistrictAccessBlocker(place)==null),-1,40);
                    else if (season.Joined && active)
                    {
                        string why=football?S.LeagueFootballBlocker():null;
                        Ui.Size(Ui.Button(feature,why??(football?"踢本轮联赛":"选择本站赛车"),()=>{ if(football)_ctrl.StartFiveAside(true); else ChooseLeagueCar(next); },18,Ui.ButtonHot,why==null),-1,42);
                    }
                }
                var shortcuts=Ui.Row(feature,42,6);
                if (football) {
                    Ui.Size(Ui.Button(shortcuts,"桥东友谊赛",()=>OpenFiveAsideRegistration(S.City.GetPlace(CityLifeCatalog.FiveAsideVenueId))),0,40,1);
                    Ui.Size(Ui.Button(shortcuts,"旧塔点球练习",()=>OpenCityVenue(S.City.GetPlace(CityLifeCatalog.PenaltyVenueId))),0,40,1);
                } else {
                    Ui.Size(Ui.Button(shortcuts,"赛场与练习",OpenRacingDestinations),0,40,1);
                    Ui.Size(Ui.Button(shortcuts,"组织小赛 / 大赛",OrganizeClubRace),0,40,1);
                }
                var standings=LeagueColumn(columns, football ? "球队积分榜" : "车手积分榜", football, standings: true);
                LeagueBoard(standings, season, table, false);
                Ui.Size(Ui.Button(standings,"完整积分榜",()=>{tab=1;w.Rebuild();}),-1,38);
            }, scrollContent:false);
            if (window.TitleText?.text == GameText.Translate(title))
            {
                var bar = window.TitleText.rectTransform.parent;
                bar.GetComponent<Image>().color = SportLeagueDecoration.TitleColor(football);
                SportLeagueDecoration.Add(bar, SportLeagueDecoration.Part.Title, football);
            }
        }
        private void LeagueBoard(Transform parent, SportSeason season, LeagueRow[] standings, bool full)
        {
            var list = LeagueList(parent);
            for(int i=0;i<standings.Length;i++)
            {
                var entry=standings[i];
                if(!full && i>=5 && entry.Team!=0) continue;
                var row=Ui.Row(list,42,7);
                SportLeagueDecoration.Add(row, SportLeagueDecoration.Part.TableRow, season.Football, entry.Team == 0);
                Ui.Size(Ui.Label(row,(i+1).ToString(),17),30,38);
                if (season.Football) LeagueBadge(row,season.Crest(entry.Team),34);
                Ui.Size(Ui.Label(row,LeagueCompetitor(season, entry.Team),17,color:entry.Team==0?Ui.Accent:Ui.TextColor),0,38,1);
                if(full){
                    string record=season.Football?$"{entry.Won}胜 {entry.Drawn}平 {entry.Lost}负":$"{entry.Played} 完赛";
                    Ui.Size(Ui.Label(row,record,16),112,38);
                }
                Ui.Size(Ui.Label(row,entry.Points+" 分",18,TextAnchor.MiddleRight),54,38);
            }
            if(full) Para(parent,season.Football?"胜 3 分，平 1 分。同分先比净胜球。":"前十名积分：25、18、15、12、10、8、6、4、2、1。",15,Ui.Dim);
        }

        private void LeagueScorerBoard(Transform parent, SportSeason season)
        {
            var list = LeagueList(parent);
            var scorers = season.Scorers();
            if (scorers.Length == 0) Line(list, "暂无球员进球记录。", 19, Ui.Dim);
            int rank = 0;
            for (int i = 0; i < scorers.Length; i++)
            {
                var entry = scorers[i];
                if (i == 0 || entry.Goals != scorers[i - 1].Goals) rank = i + 1;
                var row = Ui.Row(list, 42, 7);
                SportLeagueDecoration.Add(row, SportLeagueDecoration.Part.TableRow, true, entry.Team == 0);
                Ui.Size(Ui.Label(row, rank.ToString(), 17), 36, 38);
                LeagueBadge(row, season.Crest(entry.Team), 34);
                Ui.Size(Ui.Label(row, S.CityPerson(entry.PersonId)?.Name ?? entry.PersonId, 17,
                    color: entry.Team == 0 ? Ui.Accent : Ui.TextColor), 0, 38, 1);
                Ui.Size(Ui.Label(row, season.Names[entry.Team], 17), 172, 38);
                Ui.Size(Ui.Label(row, entry.Goals + " 球", 18, TextAnchor.MiddleRight), 58, 38);
            }
        }
        private void LeagueIdentity(SportSeason season, Window parent)
        {
            if (!season.Football)
            {
                OpenWindow("车手报名", 550, 300, w =>
                {
                    Line(w.Content, season.Title, 23);
                    Line(w.Content, season.Names[0] + " · 参赛车手", 19);
                    Para(w.Content, "报名免费。每站开赛前从本站车库选车。", 17, Ui.Dim);
                    Ui.Size(Ui.Button(w.Content, "确认报名", () =>
                    {
                        if (S.JoinLeague(LeagueSport.Racing)) { w.Close(); parent.Rebuild(); }
                    }, 18, Ui.ButtonHot), -1, 42);
                }, fitContent: true);
                return;
            }

            int selected=season.Crest(0);
            string draft=season.Names[0];
            int[] choices={0,12,13,14,15,16,17};
            string[] titles={"白鹭","跃鲤","朝阳","山君","风轮","赤狐","方格旗"};
            OpenWindow(season.Joined?"更换队徽":"赛季报名",780,545,w=>{
                if(!season.Joined) Ui.Size(Ui.TextInput(w.Content,draft,"输入队名",v=>draft=v),-1,44).characterLimit=8;
                var preview=Ui.Row(w.Content,78,12);
                LeagueBadge(preview,selected,72);
                Ui.Size(Ui.Label(preview,season.Joined?season.Names[0]:"参赛队徽预览",23),0,70,1);
                for(int start=0;start<choices.Length;start+=4){
                    var row=Ui.Row(w.Content,86,6);
                    foreach(int i in Enumerable.Range(start,Math.Min(4,choices.Length-start))){
                        var button=Ui.Size(Ui.Button(row,"",()=>{selected=choices[i];w.Rebuild();},16,Ui.SelectedButton(selected==choices[i])),165,80);
                        var art=Ui.Rect(button.transform,"徽章").Anchor(.04f,.08f,.44f,.92f).gameObject.AddComponent<Image>();
                        art.sprite=LeagueCrests.Get(choices[i]);art.preserveAspect=true;art.raycastTarget=false;
                        Ui.Label(button.transform,titles[i],16).rectTransform.Anchor(.46f,0,.98f,1);
                    }
                }
                Ui.Size(Ui.Button(w.Content,season.Joined?"保存队徽":"确认免费报名",()=>{
                    bool ok=season.Joined?S.SetLeagueCrest(season.Sport,selected):S.JoinLeague(season.Sport,draft,selected);
                    if(ok){w.Close();parent.Rebuild();}
                },19,Ui.ButtonHot),-1,44);
            },fitContent:true);
        }
        private void OrganizeClubRace()
        {
            var tracks=RaceTracks.All.Where(t=>S.City.HasPlace(t.Id)&&t.Tier<=S.DistrictAccessTier).ToArray();
            if(tracks.Length==0)return;
            var date=S.Clock.Today;
            int venue=0,hour=Mathf.Clamp((S.Clock.MinuteOfDay+59)/60,9,17);
            RaceMeeting type=RaceMeeting.Small;
            bool booked=false;
            OpenWindow("组织赛车比赛",780,640,w=>{
                var track=tracks[venue];
                if(booked){
                    Line(w.Content,track.Name+"　"+RaceDateText(date)+$"　{hour}:00",22);
                    var list=Ui.Scroll(w.Content,280);
                    foreach(string id in GameSession.ClubRaceInvitees){
                        var why=S.RaceInviteBlocker(id,track.Id,date);
                        var row=Ui.Row(list,38,8);
                        Ui.Size(Ui.Label(row,S.CityPerson(id)?.Name??id,18),0,36,1);
                        Ui.Size(Ui.Button(row,why??"邀请车友",()=>{S.InviteRaceOpponent(id,track.Id,date);w.Rebuild();},15,Ui.ButtonBg,why==null),330,36);
                    }
                    return;
                }
                var days=Ui.Row(w.Content,44,8);
                Ui.Size(Ui.Button(days,"上一天",()=>{date=date.AddDays(-1);w.Rebuild();},16,Ui.ButtonBg,date>S.Clock.Today),110,40);
                Ui.Size(Ui.Label(days,RaceDateText(date),20,TextAnchor.MiddleCenter),0,40,1);
                Ui.Size(Ui.Button(days,"下一天",()=>{date=date.AddDays(1);w.Rebuild();}),110,40);
                bool formal=SportSeason.RacingWeek(date);
                if(formal){
                    Line(w.Content,"锦标赛周 · 小赛、大赛暂停举办",20,Ui.Warn);
                    Ui.Size(Ui.Button(w.Content,"查看下周",()=>{date=date.AddDays(7-(int)date.Weekday);w.Rebuild();}),-1,40);
                }
                Ui.Size(Ui.Choice(w.Content,tracks.Select(t=>t.Name),venue,i=>{venue=i;w.Rebuild();}),-1,40);
                var types=Ui.Row(w.Content,44,6);
                foreach(var kind in new[]{RaceMeeting.Small,RaceMeeting.Major})
                    Ui.Size(Ui.Button(types,kind==RaceMeeting.Small?"小赛":"大赛",()=>{type=kind;w.Rebuild();},18,Ui.SelectedButton(kind==type),!formal),0,40,1);
                Ui.Size(Ui.Choice(w.Content,Enumerable.Range(9,9).Select(h=>$"{h:00}:00 — {h+1:00}:00"),hour-9,i=>{hour=9+i;w.Rebuild();}),-1,40);
                var blocker=S.OrganizeRaceBlocker(track.Id,date,hour*60,type);
                Para(w.Content,blocker??$"非积分赛　·　开赛时支付 ¥{RacingSchedule.Fee(type):N0}",17,blocker!=null?Ui.Warn:Ui.Dim);
                Ui.Size(Ui.Button(w.Content,"确认组织比赛",()=>{ if(S.OrganizeRace(track.Id,date,hour*60,type)){booked=true;w.Rebuild();}},18,Ui.ButtonHot,blocker==null),-1,42);
            },fitContent:true);
        }
        private void OpenLeagueRound(SportSeason season, LeagueRound round)
        {
            OpenWindow($"第 {round.Number} {(season.Football ? "轮" : "站")}成绩", 780, 670, w =>
            {
                Line(w.Content, season.Title + "　" + WeekLabel(round), 20, Ui.Accent);
                if (season.Football)
                {
                    for (int i = 0; i < season.Teams; i++)
                    {
                        int rival = round.Opponent(i);
                        if (i > rival) continue;
                        Line(w.Content, $"{season.Names[i]}　{round.Scores[i]} ∶ {round.Scores[rival]}　{season.Names[rival]}", 20);
                    }
                }
                else foreach (int i in Enumerable.Range(0, season.Teams).OrderBy(i => round.Scores[i] == 0 ? int.MaxValue : round.Scores[i]))
                {
                    string place = round.Scores[i] == 0 ? (i == 0 ? season.Result(round) : "未完赛") : $"第 {round.Scores[i]} 名";
                    Line(w.Content, $"{place}　{LeagueCompetitor(season, i)}　+{season.Points(round, i)} 分", 18);
                }
            }, fitContent: season.Football);
        }
        private static RectTransform LeagueList(Transform parent)
        {
            var content = Ui.Scroll(parent);
            Ui.Size((RectTransform)content.parent.parent, -1, 0).GetComponent<LayoutElement>().flexibleHeight = 1;
            return content;
        }

        private RectTransform LeagueColumn(Transform parent, string title, bool football,
            bool standings = false, bool innerTab = false)
        {
            var card = Ui.FlatPanel(parent, title, Ui.FlatWell).rectTransform;
            Ui.Size(card, 0, -1, 1); Ui.VList(card, 5, 10);
            var artwork = innerTab ? SportLeagueDecoration.Part.InnerColumn : SportLeagueDecoration.Part.Column;
            SportLeagueDecoration.Add(card, artwork, football, standings);
            var heading = Line(card, title, 21);
            if (!football) heading.color = Ui.ReadableInk(Ui.TextColor, Ui.Chrome);
            return card;
        }
        private void ChooseLeagueCar(LeagueRound round)
        {
            OpenWindow("本站赛车", 680, 520, w =>
            {
                var garage = RegionalGarages.ForTrack(round.Venue);
                var cars = S.Garage.Where(v => v.GarageId == garage.Id && MotorCatalog.Get(v.ModelId)?.Kind == VehicleKind.Car).ToArray();
                if (cars.Length == 0) Para(w.Content, "请先把一辆自有四轮赛车停进" + garage.Name + "。", 19);
                foreach (var car in cars)
                {
                    var row = Ui.Row(w.Content, 68, 8);
                    MotorThumbnail(row, car.ModelId, 64);
                    Ui.Size(Ui.Label(row, MotorCatalog.Get(car.ModelId).Name + $"　车况 {car.Condition:0}%", 19), 0, 64, 1);
                    string why = S.LeagueRaceBlocker(car.Id);
                    Ui.Size(Ui.Button(row, why ?? "参加本站正赛", () => { if (S.StartLeagueRace(car.Id)) CloseAllWindows(); }, 16, Ui.ButtonHot, why == null), 220, 52);
                }
            });
        }
        internal void ShowLeagueResult(SportSeason season)
        {
            var report = S.LastLeagueReport;
            OpenWindow(season.Football ? "本轮成绩" : "本站成绩", 680, 290, w =>
            {
                Line(w.Content, season.Title + $"　·　第 {season.Year} 年", 21);
                Para(w.Content, report, 23, Ui.Accent);
                Ui.Size(Ui.Button(w.Content, "查看积分榜", () => { w.Close(); OpenLeague(season.Sport, season.Year); }, 18), -1, 40);
            }, fitContent: true);
            MaybePlayChampionship(season);
        }
        private void PlayChampionship(SportSeason season)
        {
            var finish = season.Football ? null : _ctrl.ChampionshipFinish();
            var stats = season.Table()[0];
            OpenWindow("冠军纪念", 980, 700, w =>
            {
                Line(w.Content, $"第 {season.Year} 年　{season.Title}冠军　·　{season.Names[0]}", 25, Ui.Accent);
                var frame = Ui.Size(Ui.Rect(w.Content, "SeasonFilm"), 880, 495);
                var image = frame.gameObject.AddComponent<RawImage>();
                image.raycastTarget = false;
                var illustration = Resources.Load<Texture2D>("EventCg/championship_" + (season.Football ? "football" : "racing"));
                Image emblem = null;
                if (season.Football)
                {
                    emblem = Ui.Rect(frame, "年度队徽").Anchor(.025f, .77f, .13f, .96f).gameObject.AddComponent<Image>();
                    emblem.sprite = LeagueCrests.Get(season.Crest(0));
                    emblem.preserveAspect = true;
                    emblem.raycastTarget = false;
                }
                else
                {
                    var nameplate = Ui.FlatPanel(frame, "年度冠军", Ui.Chrome, Ui.ChromeEdge);
                    nameplate.rectTransform.Anchor(0, 0, .45f, 0, 18, 18, 0, -78);
                    nameplate.raycastTarget = false;
                    Ui.Label(nameplate.transform, "年度车手冠军  ·  " + season.Names[0], 20, color: Ui.ChromeInk)
                        .rectTransform.Fill(10);
                }
                ChampionshipFilm film = null;
                void ShowIllustration()
                {
                    if (illustration == null) return;
                    film?.Hold();
                    image.texture = illustration;
                    if (emblem != null) emblem.enabled = true;
                }
                if (season.Football || MotorCatalog.Get(season.LastCar) != null)
                {
                    if (emblem != null) emblem.enabled = false;
                    film = frame.gameObject.AddComponent<ChampionshipFilm>();
                    film.Begin(_ctrl.Cam, finish, season, image);
                    film.Finished = ShowIllustration;
                }
                else ShowIllustration();
                Line(w.Content, season.Football ? $"{stats.Won} 胜　{stats.Drawn} 平　{stats.Lost} 负　·　{stats.Points} 分" :
                    $"{stats.Places[0]} 次分站冠军　·　{stats.Points} 分　·　{MotorCatalog.Get(season.LastCar)?.Name}", 20);
                var controls = Ui.Row(w.Content, 40, 8);
                if (film != null)
                    Ui.Size(Ui.Button(controls, "重播夺冠镜头", () =>
                    {
                        if (emblem != null) emblem.enabled = false;
                        image.texture = film.Frame;
                        film.Replay();
                    }, 18), 0, 38, 1);
                if (illustration != null) Ui.Size(Ui.Button(controls, "看冠军插画", ShowIllustration, 18), 0, 38, 1);
                Ui.Size(Ui.Button(controls, "返回", w.Close, 18), 0, 38, 1);
            }, scrollContent: false);
            S.ViewedChampionship(season);
        }
        internal void MaybePlayChampionship(SportSeason season)
        {
            if (season != null && season.Finished && !season.CelebrationSeen && season.Table()[0].Team == 0)
            {
                _ctrl.PlayStinger(GameController.MusicStinger.Champion);
                PlayChampionship(season);
            }
        }
    }
}
