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
            var end = new GameDate(r.EndDay);
            return start.Month == end.Month
                ? GameText.Format("{0}/{1}—{2}", start.Month, start.Day, end.Day)
                : GameText.Format("{0}/{1}—{2}/{3}", start.Month, start.Day, end.Month, end.Day);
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
            var club = team == 0 && season.Football && !season.Joined ? S.MyFootballClub : null;
            if (season.Football) LeagueBadge(row, club?.Crest ?? season.Crest(team), size);
            Ui.Size(Ui.Label(row, club?.Name ?? LeagueCompetitor(season, team), size > 48 ? 24 : 18), 0, size, 1);
            return row;
        }
        private static string LeagueCompetitor(SportSeason season, int index) =>
            index != 0 || (season.Football && !season.Joined) ? GameText.Translate(season.Names[index])
                : season.Football ? season.Names[index] : season.Names[index] + " · " + GameText.Translate("你");
        internal void OpenLeague(LeagueSport sport, int year = 0, bool clubDirectory = false)
        {
            bool football = sport == LeagueSport.Football;
            if ((football ? S.FootballAccessBlocker : S.RacingAccessBlocker) is string locked) { Toast(GameText.Translate(locked)); return; }
            int nowYear = S.Clock.Today.Year;
            int tab = football && clubDirectory ? 5 : year == 0 ? 0 : 1;
            var selectedClub = FootballClubs.All.FirstOrDefault(club => club.HomeVenue == S.CurrentPlace?.Id) ??
                FootballClubs.All.FirstOrDefault(club => S.City.HasPlace(club.HomeVenue));
            if (year == 0) year = nowYear;
            string[] labels = { "总览", football ? "赛历与积分" : "赛事日程", football ? "我的球队" : "车手与车库", "历届冠军" };
            UiIcon[] icons = { football ? UiIcon.Football : UiIcon.Racing, UiIcon.Calendar, football ? UiIcon.Contacts : UiIcon.Garage, UiIcon.Prestige };
            if (football)
            {
                labels = labels.Concat(new[] { "射手榜", "俱乐部" }).ToArray();
                icons = icons.Concat(new[] { UiIcon.Football, UiIcon.Football }).ToArray();
            }
            string title = football ? "足球" : "赛车";
            var window = OpenWindow(title, 1300, 800, w =>
            {
                var nav = Ui.Row(w.Content, 44, 6);
                for (int i = 0; i < labels.Length; i++)
                {
                    int index = i;
                    var button = Ui.Size(Ui.Button(nav, GameText.Translate(labels[i]), () => { tab = index; if (index != 4) year = nowYear; w.Rebuild(); }, 18, Ui.SelectedButton(tab == i)), 0, 40, 1);
                    button.name = "LeagueTab_" + index;
                    Ui.ButtonArtwork(button, icons[i]);
                }
                var season = S.Season(sport, year);
                var next = season.Next(S.Clock.Today.TotalDays);
                var table = season.Table();
                var columns = Ui.Row(w.Content, -1, 12);
                columns.GetComponent<LayoutElement>().flexibleHeight = 1;
                if (tab == 5)
                {
                    BuildFootballClubDirectory(columns, selectedClub, club => { selectedClub = club; w.Rebuild(); });
                    return;
                }
                if (tab == 4)
                {
                    LeagueScorerBoard(LeagueColumn(columns, GameText.Format("第 {0} 年 · 射手榜", year), true, standings: true), season);
                    return;
                }
                if (tab == 3)
                {
                    var list = LeagueList(LeagueColumn(columns, "历届冠军", football, innerTab: true));
                    var archive = S.SeasonHistory(sport).ToArray();
                    if (archive.Length == 0) Line(list, GameText.Translate("首个赛季结束后，这里会留下年度冠军。"), 19, Ui.Dim);
                    foreach (var entry in archive)
                    {
                        var winner = entry.Table()[0];
                        var row = Ui.Row(list, 58, 10);
                        if (entry.Football) LeagueBadge(row, entry.Crest(winner.Team), 48);
                        Ui.Size(Ui.Label(row, GameText.Format("第 {0} 年　{1}　{2} 分", entry.Year, LeagueCompetitor(entry, winner.Team), winner.Points), 21), 0, 52, 1);
                        Ui.Size(Ui.Button(row,GameText.Translate("最终积分榜"),()=>{ year=entry.Year; tab=1; w.Rebuild(); }),145,40);
                        if (winner.Team == 0) Ui.Size(Ui.Button(row,GameText.Translate("冠军纪念"),()=>PlayChampionship(entry),18,Ui.ButtonHot),140,40);
                    }
                    return;
                }
                if (tab == 2)
                {
                    var club = LeagueColumn(columns, football ? "球队资料" : "我的车手资料", football, innerTab: true);
                    LeagueEntrant(club, season, 0, 94);
                    if (!season.Joined) Ui.Size(Ui.Button(club,GameText.Translate("报名本赛季"),()=>LeagueIdentity(season, w),18,
                        football ? Ui.ButtonBg : Ui.ButtonHot),-1,42);
                    else if (football && !season.Finished) Ui.Size(Ui.Button(club,GameText.Translate("更换队徽"),()=>LeagueIdentity(season, w)),-1,40);
                    if (football)
                    {
                        Ui.Size(Ui.Button(club, GameText.Translate(S.MyFootballClub == null ? "成立俱乐部" : "俱乐部经营"),
                            () => ShowFootballClubManagement(refreshParent: w.Rebuild), 19, Ui.ButtonHot), -1, 44);
                        var roster = LeagueColumn(columns, "五人阵容", football, innerTab: true);
                        foreach (string person in S.MyFootballClub?.Starters.Where(id => !string.IsNullOrEmpty(id)) ?? season.Squad)
                            PersonSummary(roster, person, GameText.Translate(S.CityPerson(person)?.Name ?? person), GameText.Translate(S.CityPersonRole(person)), onClick:()=>OpenCityPerson(person));
                        Ui.Size(Ui.Button(club, GameText.Translate("球场与俱乐部"), () => { tab = 5; w.Rebuild(); }), -1, 42);
                    }
                    else
                    {
                        var garage=LeagueColumn(columns, "入库车辆与改装", football, innerTab: true);
                        var list=LeagueList(garage);
                        foreach (var car in S.Garage.Where(v=>MotorCatalog.Get(v.ModelId)?.Kind==VehicleKind.Car))
                        {
                            var row=Ui.Row(list,64,8);
                            MotorThumbnail(row,car.ModelId,64);
                            Ui.Size(Ui.Label(row,GameText.Format("{0}　车况 {1:0}%", GameText.Translate(MotorCatalog.Get(car.ModelId).Name), car.Condition),19),0,58,1);
                            Line(list,GameText.Format("动力 {0} 级　传动 {1} 级　轮胎 {2} 级　悬挂 {3} 级", car.Motor, car.Battery, car.Tyres, car.Steering),16,Ui.Dim);
                        }
                        if (!S.Garage.Any(v=>MotorCatalog.Get(v.ModelId)?.Kind==VehicleKind.Car)) Line(list,GameText.Translate("还没有入库的四轮赛车。"),18,Ui.Dim);
                        var dealerRegion = RegionalGarages.ForDealer(S.CurrentPlace?.Id)
                            ?? RegionalGarages.ForTrack(season.Next(S.Clock.Today.TotalDays)?.Venue)
                            ?? RegionalGarages.All.First();
                        if (dealerRegion.Tier > S.DistrictAccessTier) dealerRegion = RegionalGarages.All.First();
                        RaceDealerLink(garage, dealerRegion);
                    }
                    return;
                }
                if (tab == 1)
                {
                    var schedule = LeagueColumn(columns, GameText.Format("第 {0} 年　{1}", year, GameText.Translate(football ? "双循环赛程" : "八站锦标赛")), football, innerTab: true);
                    if (!football && year==nowYear) Ui.Size(Ui.Button(schedule,GameText.Translate("组织小赛 / 大赛"),()=>OrganizeClubRace()),-1,40);
                    var list = LeagueList(schedule);
                    foreach (var round in season.Rounds)
                    {
                        var row=Ui.Row(list,40,6);
                        if (football) LeagueBadge(row,season.Crest(round.Rival),30);
                        string name=football ? LeagueCompetitor(season, round.Rival) : GameText.Translate(RaceTracks.Get(round.Venue).Name);
                        Ui.Size(Ui.Label(row,$"{round.Number:00}　{WeekLabel(round)}　{name}",17),0,38,1);
                        if(round.Complete) Ui.Size(Ui.Button(row,GameText.Render(season.Result(round), season.ResultCopy(round)),()=>OpenLeagueRound(season,round),16),90,34);
                        else Ui.Size(Ui.Label(row,GameText.Translate(round==next?"下一场":"待赛"),16),82,36);
                    }
                    LeagueBoard(LeagueColumn(columns, "积分榜", football, standings: true), season, table, true);
                    return;
                }
                var feature=LeagueColumn(columns, GameText.Format("{0} · 第 {1} 年", GameText.Translate(season.Title), year), football);
                if (season.Finished)
                {
                    Line(feature,GameText.Translate("年度冠军"),21,Ui.Accent); LeagueEntrant(feature,season,table[0].Team,88);
                    if (table[0].Team==0) Ui.Size(Ui.Button(feature,GameText.Translate("回看夺冠"),()=>PlayChampionship(season)), -1,40);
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
                    var round = Line(feature,GameText.Translate(active?"本周":"下一场") + " · " + GameText.Format(football ? "第 {0} / {1} 轮" : "第 {0} / {1} 站", next.Number, season.Rounds.Length),21,Ui.Accent);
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
                    Line(feature,LocalizedPlaceTitle(place.Id) + " · " + WeekLabel(next),21);
                    Line(feature,GameText.Render(S.LeagueHours(next), S.LeagueHoursCopy(next)),17,Ui.Dim);
                    if (!season.Joined) Ui.Size(Ui.Button(feature,GameText.Translate(football && S.MyFootballClub == null ? "报名本赛季 · 选队徽" : "报名本赛季"),
                        ()=>LeagueIdentity(season,w),19,Ui.ButtonHot),-1,42);
                    if (S.CurrentPlace!=place)
                        Ui.Size(Ui.Button(feature,GameText.Format("前往{0}", LocalizedPlaceTitle(place.Id)),()=>{ if(S.BeginCityTravel(place.Id)) CloseAllWindows(); },18,Ui.ButtonHot,S.DistrictAccessBlocker(place)==null),-1,40);
                    if (season.Joined && active && (S.CurrentPlace == place || football && S.MyFootballClub != null))
                    {
                        Ui.Size(Ui.Button(feature,GameText.Translate(football?"赛前阵容":"选择本站赛车"),
                            ()=>{ if(football) OpenFootballPreparation(league: true); else ChooseLeagueCar(next); },18,Ui.ButtonHot),-1,42);
                    }
                }
                var shortcuts=Ui.Row(feature,42,6);
                if (football) {
                    Ui.Size(Ui.Button(shortcuts, GameText.Translate("球场与俱乐部"), () => { tab = 5; w.Rebuild(); }), 0, 40, 1);
                    if (S.City.HasPlace(CityLifeCatalog.PenaltyVenueId))
                        Ui.Size(Ui.Button(shortcuts,GameText.Translate("旧塔一对一"),()=>OpenCityVenue(S.City.GetPlace(CityLifeCatalog.PenaltyVenueId))),0,40,1);
                } else {
                    Ui.Size(Ui.Button(shortcuts,GameText.Translate("赛场与练习"),OpenRacingDestinations),0,40,1);
                    Ui.Size(Ui.Button(shortcuts,GameText.Translate("组织小赛 / 大赛"),OrganizeClubRace),0,40,1);
                }
                var standings=LeagueColumn(columns, football ? "球队积分榜" : "车手积分榜", football, standings: true);
                LeagueBoard(standings, season, table, false);
                Ui.Size(Ui.Button(standings,GameText.Translate("完整积分榜"),()=>{tab=1;w.Rebuild();}),-1,38);
            }, scrollContent:false);
            if (window.TitleText?.text == GameText.Translate(title))
            {
                var bar = window.TitleText.rectTransform.parent;
                bar.GetComponent<Image>().color = SportLeagueDecoration.TitleColor(football);
                SportLeagueDecoration.Add(bar, SportLeagueDecoration.Part.Title, football);
            }
        }
        private void BuildFootballClubDirectory(Transform parent, FootballClub selected, System.Action<FootballClub> select)
        {
            var grounds = LeagueColumn(parent, "球场与俱乐部", true, innerTab: true);
            foreach (var pitch in S.FootballVenues)
            {
                var header = Ui.Row(grounds, 34, 6);
                Ui.Size(Ui.Label(header, LocalizedPlaceTitle(pitch), 18, color: Ui.Accent), 0, 32, 1);
                string locked = S.DistrictAccessBlocker(pitch);
                if (locked == null)
                    Ui.Size(Ui.Button(header, GameText.Translate(S.CurrentPlace == pitch ? "球场报名" : "前往球场"),
                        () =>
                        {
                            if (S.CurrentPlace == pitch) OpenFiveAsideRegistration(pitch);
                            else if (S.BeginCityTravel(pitch.Id)) CloseAllWindows();
                        }, 15), 108, 30);
                else
                    Ui.Size(Ui.Label(header, GameText.Translate("未开放"), 15, TextAnchor.MiddleRight, Ui.Dim), 100, 30);
                foreach (var club in FootballClubs.All.Where(club => club.HomeVenue == pitch.Id))
                {
                    var row = Ui.Row(grounds, 36, 8);
                    LeagueBadge(row, club.Crest, 30);
                    Ui.Size(Ui.Button(row, GameText.Translate(club.Name), () => select(club), 17,
                        Ui.SelectedButton(club == selected)), 0, 34, 1);
                }
            }
            if (selected == null) return;

            var roster = LeagueColumn(parent, "五人阵容", true, innerTab: true);
            var home = S.City.GetPlace(selected.HomeVenue);
            var identity = Ui.Row(roster, 72, 12);
            LeagueBadge(identity, selected.Crest, 66);
            var text = Ui.Size(Ui.Rect(identity, "ClubIdentity"), 0, 68, 1);
            Ui.VList(text, 3, 0);
            Line(text, GameText.Translate(selected.Name), 25);
            Line(text, GameText.Format("主场 · {0}", LocalizedPlaceTitle(home)), 17, Ui.Dim);
            for (int slot = 0; slot < selected.Lineup.Count; slot++)
            {
                string id = selected.Lineup[slot];
                var row = Ui.Row(roster, 42, 9);
                PortraitThumb(row, id, 38, null);
                Ui.Size(Ui.Label(row, GameText.Translate(S.FootballerName(id) ?? id), 18), 0, 40, 1);
                Ui.Size(Ui.Label(row, GameText.Translate(slot == 0 ? "门将" : "场上球员"), 16,
                    TextAnchor.MiddleRight, Ui.Dim), 122, 40);
            }
            string blocker = S.DistrictAccessBlocker(home);
            bool atHome = S.CurrentPlace == home;
            if (atHome) blocker ??= S.FootballClubChallengeBlocker(selected);
            if (blocker != null) Line(roster, GameText.Translate(blocker), 17, Ui.Dim);
            Ui.Size(Ui.Button(roster, GameText.Translate(atHome ? "挑战俱乐部" : "前往主场"),
                () =>
                {
                    if (atHome) OpenFootballPreparation(rival: selected);
                    else if (S.BeginCityTravel(home.Id)) CloseAllWindows();
                }, 18, Ui.ButtonHot, blocker == null), -1, 44);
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
                    string record=season.Football?GameText.Format("{0}胜 {1}平 {2}负", entry.Won, entry.Drawn, entry.Lost) : GameText.Format("{0} 完赛",entry.Played);
                    Ui.Size(Ui.Label(row,record,16),112,38);
                }
                Ui.Size(Ui.Label(row,GameText.Format("{0} 分", entry.Points),18,TextAnchor.MiddleRight),54,38);
            }
            if(full) Para(parent,GameText.Translate(season.Football?"胜 3 分，平 1 分。同分先比净胜球。":"前十名积分：25、18、15、12、10、8、6、4、2、1。"),15,Ui.Dim);
        }

        private void LeagueScorerBoard(Transform parent, SportSeason season)
        {
            var list = LeagueList(parent);
            var scorers = season.Scorers();
            if (scorers.Length == 0) Line(list, GameText.Translate("暂无球员进球记录。"), 19, Ui.Dim);
            int rank = 0;
            for (int i = 0; i < scorers.Length; i++)
            {
                var entry = scorers[i];
                if (i == 0 || entry.Goals != scorers[i - 1].Goals) rank = i + 1;
                var row = Ui.Row(list, 42, 7);
                SportLeagueDecoration.Add(row, SportLeagueDecoration.Part.TableRow, true, entry.Team == 0);
                Ui.Size(Ui.Label(row, rank.ToString(), 17), 36, 38);
                LeagueBadge(row, season.Crest(entry.Team), 34);
                Ui.Size(Ui.Label(row, GameText.Translate(S.FootballerName(entry.PersonId) ?? entry.PersonId), 17,
                    color: entry.Team == 0 ? Ui.Accent : Ui.TextColor), 0, 38, 1);
                Ui.Size(Ui.Label(row, LeagueCompetitor(season, entry.Team), 17), 172, 38);
                Ui.Size(Ui.Label(row, GameText.Format("{0} 球", entry.Goals), 18, TextAnchor.MiddleRight), 58, 38);
            }
        }
        private void LeagueIdentity(SportSeason season, Window parent)
        {
            if (!season.Football)
            {
                OpenWindow("车手报名", 550, 300, w =>
                {
                    Line(w.Content, GameText.Translate(season.Title), 23);
                    Line(w.Content, GameText.Format("{0} · 参赛车手", season.Names[0]), 19);
                    Para(w.Content, GameText.Translate("报名免费。每站开赛前从本站车库选车。"), 17, Ui.Dim);
                    Ui.Size(Ui.Button(w.Content, GameText.Translate("确认报名"), () =>
                    {
                        if (S.JoinLeague(LeagueSport.Racing)) { w.Close(); parent.Rebuild(); }
                    }, 18, Ui.ButtonHot), -1, 42);
                }, fitContent: true);
                return;
            }

            var club = S.MyFootballClub;
            bool registering = !season.Joined;
            int selected = registering && club != null ? club.Crest : season.Crest(0);
            string draft = club?.Name ?? season.Names[0];
            int[] choices = { 0, 12, 13, 14, 15, 16, 17 };
            string[] titles = { "白鹭", "跃鲤", "朝阳", "山君", "风轮", "赤狐", "方格旗" };
            OpenWindow(registering ? "赛季报名" : "更换队徽", 780, 545, w =>
            {
                var nameInput = registering ? FootballNameInput(w.Content, draft, value => draft = value) : null;
                var preview = Ui.Row(w.Content, 78, 12);
                LeagueBadge(preview, selected, 72);
                Ui.Size(Ui.Label(preview, registering ? GameText.Translate("参赛队徽预览") : season.Names[0], 23), 0, 70, 1);
                if (club == null || !registering)
                {
                    for (int start = 0; start < choices.Length; start += 4)
                    {
                        var row = Ui.Row(w.Content, 86, 6);
                        foreach (int i in Enumerable.Range(start, Math.Min(4, choices.Length - start)))
                        {
                            var button = Ui.Size(Ui.Button(row, "", () => { selected = choices[i]; w.Rebuild(); },
                                16, Ui.SelectedButton(selected == choices[i])), 165, 80);
                            var art = Ui.Rect(button.transform, "徽章").Anchor(.04f, .08f, .44f, .92f).gameObject.AddComponent<Image>();
                            art.sprite = LeagueCrests.Get(choices[i]);
                            art.preserveAspect = true;
                            art.raycastTarget = false;
                            Ui.Label(button.transform, GameText.Translate(titles[i]), 16).rectTransform.Anchor(.46f, 0, .98f, 1);
                        }
                    }
                }
                var buttons = Ui.Row(w.Content, 46, 8);
                Ui.Size(Ui.Button(buttons, L("cancel"), w.Close, 17), 114, 44);
                Ui.Size(Ui.Button(buttons, GameText.Translate(registering ? "确认免费报名" : "保存队徽"), () =>
                {
                    bool ok = registering
                        ? ConfirmFootballName(nameInput) && S.JoinLeague(season.Sport, nameInput.text, selected)
                        : S.SetLeagueCrest(season.Sport, selected);
                    if (ok) { w.Close(); parent.Rebuild(); }
                }, 19, Ui.ButtonHot), 0, 44, 1);
                if (registering && GameSession.FootballTeamNameBlocker(draft) != null) FocusFootballName(nameInput);
            }, scrollContent: false, fitContent: true);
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
                    Line(w.Content,GameText.Translate(track.Name)+"　"+RaceDateText(date)+$"　{hour}:00",22);
                    var list=Ui.Scroll(w.Content,280);
                    foreach(string id in GameSession.ClubRaceInvitees){
                        var why=S.RaceInviteBlocker(id,track.Id,date);
                        var row=Ui.Row(list,38,8);
                        Ui.Size(Ui.Label(row,GameText.Translate(S.CityPerson(id)?.Name??id),18),0,36,1);
                        Ui.Size(Ui.Button(row,GameText.Translate(why??"邀请车友"),()=>{S.InviteRaceOpponent(id,track.Id,date);w.Rebuild();},15,Ui.ButtonBg,why==null),330,36);
                    }
                    return;
                }
                var days=Ui.Row(w.Content,44,8);
                Ui.Size(Ui.Button(days,GameText.Translate("上一天"),()=>{date=date.AddDays(-1);w.Rebuild();},16,Ui.ButtonBg,date>S.Clock.Today),110,40);
                Ui.Size(Ui.Label(days,RaceDateText(date),20,TextAnchor.MiddleCenter),0,40,1);
                Ui.Size(Ui.Button(days,GameText.Translate("下一天"),()=>{date=date.AddDays(1);w.Rebuild();}),110,40);
                bool formal=SportSeason.RacingWeek(date);
                if(formal){
                    Line(w.Content,GameText.Translate("锦标赛周 · 小赛、大赛暂停举办"),20,Ui.Warn);
                    Ui.Size(Ui.Button(w.Content,GameText.Translate("查看下周"),()=>{date=date.AddDays(7-(int)date.Weekday);w.Rebuild();}),-1,40);
                }
                Ui.Size(Ui.Choice(w.Content,tracks.Select(t=>GameText.Translate(t.Name)),venue,i=>{venue=i;w.Rebuild();}),-1,40);
                var types=Ui.Row(w.Content,44,6);
                foreach(var kind in new[]{RaceMeeting.Small,RaceMeeting.Major})
                    Ui.Size(Ui.Button(types,GameText.Translate(kind==RaceMeeting.Small?"小赛":"大赛"),()=>{type=kind;w.Rebuild();},18,Ui.SelectedButton(kind==type),!formal),0,40,1);
                Ui.Size(Ui.Choice(w.Content,Enumerable.Range(9,9).Select(h=>$"{h:00}:00 — {h+1:00}:00"),hour-9,i=>{hour=9+i;w.Rebuild();}),-1,40);
                var blocker=S.OrganizeRaceBlocker(track.Id,date,hour*60,type);
                Para(w.Content,GameText.Translate(blocker) ?? GameText.Format("非积分赛 · 开赛时支付 ¥{0:N0}", RacingSchedule.Fee(type)),17,blocker!=null?Ui.Warn:Ui.Dim);
                Ui.Size(Ui.Button(w.Content,GameText.Translate("确认组织比赛"),()=>{ if(S.OrganizeRace(track.Id,date,hour*60,type)){booked=true;w.Rebuild();}},18,Ui.ButtonHot,blocker==null),-1,42);
            },fitContent:true);
        }
        private void OpenLeagueRound(SportSeason season, LeagueRound round)
        {
            OpenWindow(GameText.Format(season.Football ? "第 {0} 轮成绩" : "第 {0} 站成绩", round.Number), 780, 670, w =>
            {
                Line(w.Content, GameText.Translate(season.Title) + " · " + WeekLabel(round), 20, Ui.Accent);
                if (season.Football)
                {
                    for (int i = 0; i < season.Teams; i++)
                    {
                        int rival = round.Opponent(i);
                        if (i > rival) continue;
                        Line(w.Content, $"{LeagueCompetitor(season, i)}　{round.Scores[i]} ∶ {round.Scores[rival]}　{LeagueCompetitor(season, rival)}", 20);
                    }
                }
                else foreach (int i in Enumerable.Range(0, season.Teams).OrderBy(i => round.Scores[i] == 0 ? int.MaxValue : round.Scores[i]))
                {
                    string place = round.Scores[i] == 0 ? (i == 0 ? GameText.Render(season.Result(round), season.ResultCopy(round)) : GameText.Translate("未完赛"))
                        : GameText.Format("第 {0} 名", round.Scores[i]);
                    Line(w.Content, $"{place}　{LeagueCompetitor(season, i)}　+{GameText.Format("{0} 分", season.Points(round, i))}", 18);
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
            var heading = Line(card, GameText.Translate(title), 21);
            if (!football) heading.color = Ui.ReadableInk(Ui.TextColor, Ui.Chrome);
            return card;
        }
        private void ChooseLeagueCar(LeagueRound round)
        {
            OpenWindow("本站赛车", 680, 520, w =>
            {
                var garage = RegionalGarages.ForTrack(round.Venue);
                var cars = S.Garage.Where(v => v.GarageId == garage.Id && MotorCatalog.Get(v.ModelId)?.Kind == VehicleKind.Car).ToArray();
                if (cars.Length == 0) Para(w.Content, GameText.Format("请先把一辆自有四轮赛车停进{0}。", GameText.Translate(garage.Name)), 19);
                foreach (var car in cars)
                {
                    var row = Ui.Row(w.Content, 68, 8);
                    MotorThumbnail(row, car.ModelId, 64);
                    Ui.Size(Ui.Label(row, GameText.Format("{0}　车况 {1:0}%", GameText.Translate(MotorCatalog.Get(car.ModelId).Name), car.Condition), 19), 0, 64, 1);
                    string why = S.LeagueRaceBlocker(car.Id);
                    Ui.Size(Ui.Button(row, GameText.Translate(why ?? "参加本站正赛"), () => { if (S.StartLeagueRace(car.Id)) CloseAllWindows(); }, 16, Ui.ButtonHot, why == null), 220, 52);
                }
            });
        }
        internal void ShowLeagueResult(SportSeason season)
        {
            var report = GameText.Render(S.LastLeagueReport, S.LastLeagueReportCopy);
            OpenWindow(season.Football ? "本轮成绩" : "本站成绩", 680, 290, w =>
            {
                Line(w.Content, GameText.Format("{0} · 第 {1} 年", GameText.Translate(season.Title), season.Year), 21);
                Para(w.Content, report, 23, Ui.Accent);
                Ui.Size(Ui.Button(w.Content, GameText.Translate("查看积分榜"), () => { w.Close(); OpenLeague(season.Sport, season.Year); }, 18), -1, 40);
            }, fitContent: true);
            MaybePlayChampionship(season);
        }
        private void PlayChampionship(SportSeason season)
        {
            var finish = season.Football ? null : _ctrl.ChampionshipFinish();
            var stats = season.Table()[0];
            OpenWindow("冠军纪念", 980, 700, w =>
            {
                Line(w.Content, GameText.Format("第 {0} 年　{1}冠军　·　{2}", season.Year, GameText.Translate(season.Title), LeagueCompetitor(season, 0)), 25, Ui.Accent);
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
                    Ui.Label(nameplate.transform, GameText.Format("年度车手冠军 · {0}", season.Names[0]), 20, color: Ui.ChromeInk)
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
                Line(w.Content, season.Football ? GameText.Format("{0} 胜　{1} 平　{2} 负　·　{3} 分", stats.Won, stats.Drawn, stats.Lost, stats.Points) :
                    GameText.Format("{0} 次分站冠军　·　{1} 分　·　{2}", stats.Places[0], stats.Points, GameText.Translate(MotorCatalog.Get(season.LastCar)?.Name)), 20);
                var controls = Ui.Row(w.Content, 40, 8);
                if (film != null)
                    Ui.Size(Ui.Button(controls, GameText.Translate("重播夺冠镜头"), () =>
                    {
                        if (emblem != null) emblem.enabled = false;
                        image.texture = film.Frame;
                        film.Replay();
                    }, 18), 0, 38, 1);
                if (illustration != null) Ui.Size(Ui.Button(controls, GameText.Translate("看冠军插画"), ShowIllustration, 18), 0, 38, 1);
                Ui.Size(Ui.Button(controls, GameText.Translate("返回"), w.Close, 18), 0, 38, 1);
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
