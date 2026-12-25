using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private RectTransform _fiveHud, _fiveBoard, _fiveRadar, _fivePowerTrack, _fivePower, _fivePause;
        private Text _fiveScore, _fiveClock, _fiveHalf, _fiveEvent, _fiveControls, _fiveTitle, _fiveSummary;
        private int _fiveShownTime, _fiveHomeScore, _fiveAwayScore;
        private string _fiveHomeName, _fiveAwayName;
        private Button _fiveResume, _fiveLeave, _fiveReturn;
        private readonly RectTransform[] _fiveDots = new RectTransform[11];
        private Text[] _fivePlayerLabels;
        private Rect[] _fiveLabelBounds;
        private readonly List<Canvas> _fiveHidden = new();
        private static readonly Color PitchInk = ArtDirection.Hex("263D36"), PitchGold = ArtDirection.Hex("FFD16B");
        private Color _fiveOpponentKit;
        private static readonly Color HomeKit = ArtDirection.Hex("74D5CB"), AwayKit = ArtDirection.Hex("FC9474");
        private static readonly Color KeeperRushColor = ArtDirection.Hex("B5FFAB");
        private const string FootballMoveControls = "方向键 移动 · E 冲刺";
        private const string FootballTeamMoveControls = "方向键 移动 · E 冲刺 · Q 切人";
        private const string FootballAttackControls = "{0} 射门 · {1} 短传 · {2} 直塞 · {3} 长传";
        private const string FootballDefenseControls = "{0} 抢断 · {1} 铲球 · 按住 {2} 协防";
        private const string FootballKeeperRush = "按住 {0} 门将出击";
        private (string shoot, string pass, string through, string lob) FootballKeys =>
            _ctrl.FootballWasd ? ("L", "K", "I", "J") : ("D", "S", "W", "A");
        private const string FootballDuelDefenseControls = "D 抢断 · A 铲球 · 按住 S 跟防";

        private void OpenFiveAsideRegistration(Place place)
        {
            if (S.FootballAccessBlocker is string locked) { Toast(locked); return; }
            if (S.DistrictAccessBlocker(place) is string blocked) { Toast(blocked); return; }
            var frame = _ctrl.PhotographSportVenue(place,false);
            var sponsor = new VenueSponsorView();
            bool showPeople = false;
            bool showLineup = false;
            OpenWindow(place.Name,790,560,w =>
            {
                SportBackdrop(w,frame);
                bool expanded = showPeople || showLineup || sponsor.Page != VenueSponsorPage.Services;
                DockSportPanel(w, expanded ? 1060 : 790, expanded ? 690 : 560, expanded);
                BuildVenueSponsorHeader(w, place, sponsor);
                if (BuildVenueSponsorPage(w, place, sponsor, w.Content)) return;
                if (showLineup)
                {
                    BuildFriendlyFootballLineup(w.Content);
                    Ui.Size(Ui.Button(w.Content, GameText.Translate("返回"), () => { showLineup = false; w.Rebuild(); }), -1, 48);
                    return;
                }
                if (showPeople)
                {
                    BuildRosterFrame(w, place, 449, rosterWidth: 480);
                    Ui.Size(Ui.Button(w.Content, GameText.Translate("返回"), () => { showPeople = false; w.Rebuild(); }), -1, 48);
                    return;
                }
                bool here = S.CurrentPlace == place;
                var season = S.Season(LeagueSport.Football, S.Clock.Today.Year);
                var next = season.Next(S.Clock.Today.TotalDays);
                Ui.Size(Ui.Button(w.Content, next != null && next.StartDay <= S.Clock.Today.TotalDays ? "本周联赛 · " + season.Names[next.Rival] : "五人制联赛 · 赛历与积分",
                    () => OpenLeague(LeagueSport.Football), 19, Ui.ButtonHot), -1, 38);
                var heading = Ui.Row(w.Content, 46, 8);
                Ui.Size(Ui.Label(heading, GameText.Translate("五人制足球"), 27), 0, 44, 1);
                Ui.Size(Ui.Button(heading, GameText.Translate("俱乐部"),
                    () => OpenLeague(LeagueSport.Football, clubDirectory: true), 17), 126, 42);
                Ui.Size(Ui.Button(heading, GameText.Translate(S.MyFootballClub == null ? "成立俱乐部" : "俱乐部经营"),
                    () => ShowFootballClubManagement(refreshParent: w.Rebuild), 17), 130, 42);
                if (here)
                {
                    Ui.Size(Ui.Button(heading, GameText.Translate("友谊赛名单"), () => { showLineup = true; w.Rebuild(); }, 17), 145, 42);
                    Ui.Size(Ui.Button(heading, GameText.Translate("在场人物"), () => { showPeople = true; w.Rebuild(); }, 17), 125, 42);
                }
                Line(w.Content,"4 名场上球员 + 1 名门将　·　免费报名",21,Ui.Good);
                Para(w.Content,"上下半场各 2 分钟，中场交换方向。完整比赛计入 30 游戏分钟，提前离场按已踢时间计入。",18);
                var (shoot, pass, through, lob) = FootballKeys;
                Line(w.Content, (_ctrl.FootballWasd ? "WASD / " : "") + GameText.Translate(FootballTeamMoveControls), 18);
                Line(w.Content, GameText.Format(FootballAttackControls, shoot, pass, through, lob), 18);
                Para(w.Content, GameText.Format(FootballDefenseControls, shoot, lob, pass)
                    + " · " + GameText.Format(FootballKeeperRush, through), 18);
                Line(w.Content, GameText.Translate("短传到脚下，直塞给身前，长传找远处队友。轻点出球，长按提速。"), 16, Ui.Dim);
                string why = here ? S.FiveAsideBlocker() : null;
                if (why!=null) Line(w.Content,why,17,Ui.Warn);
                var row=Ui.Row(w.Content,50,8);
                Ui.Size(Ui.Button(row, GameText.Translate(here ? "返回街上" : "返回"), () =>
                {
                    w.Close();
                    if (here) _ctrl.LeaveCurrentPlace();
                }, 18), 132, 48);
                Ui.Size(Ui.Button(row, here ? GameText.Translate("赛前阵容") : GameText.Format("前往{0}", LocalizedPlaceTitle(place)), () =>
                {
                    if (here) OpenFootballPreparation();
                    else { CloseAllWindows(); _ctrl.GoToPlace(place); }
                },20,Ui.ButtonHot,why==null),0,48,1).name="KickOffFiveAside";
            },scrollContent:false,onClosed:()=>{ if(frame!=null) RenderTexture.ReleaseTemporary(frame); });
        }

        private void BuildFriendlyFootballLineup(Transform parent)
        {
            var lineup = S.FiveAsideFriendlyLineup();
            Line(parent, GameText.Translate("友谊赛名单"), 26, Ui.Accent);
            if (lineup.Length != 10)
            {
                Line(parent, GameText.Translate("这场球还没凑齐人。"), 18, Ui.Dim);
                return;
            }
            var columns = Ui.Row(parent, 318, 12);
            for (int team = 0; team < 2; team++)
            {
                var panel = Ui.FlatPanel(columns, "Squad", Ui.PanelBg2).rectTransform;
                Ui.Size(panel, 0, 318, 1);
                Ui.VList(panel, 5, 11);
                Line(panel, GameText.Translate(team == 0 ? "青队" : "橙队"), 22, Ui.Accent);
                for (int slot = 0; slot < 5; slot++)
                {
                    string id = lineup[team * 5 + slot];
                    string name = S.FootballerName(id) ?? id;
                    string caption = id == GameSession.FiveAsidePlayerId ? GameText.Format("{0}（你）", name)
                        : slot == 0 ? GameText.Format("{0} · 门将", GameText.Translate(name)) : GameText.Translate(name);
                    Ui.Size(Ui.Label(panel, caption, 19), -1, 40);
                }
            }
        }

        private static RectTransform PitchPanel(Transform parent,string name,Color color)
        {
            var image=Ui.Panel(parent,name,color);
            image.raycastTarget=false;
            return image.rectTransform;
        }

        private static Text PitchLabel(Transform parent,string value,int size,Color color,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var label=Ui.Label(parent,value,size,align,color);
            label.raycastTarget=false;
            return label;
        }

        private RectTransform _duelPortrait;

        internal void ShowFiveAsideHud(FiveAsideMatch match, FiveAsidePitch pitch)
        {
            _fiveShownTime = _fiveHomeScore = _fiveAwayScore = -1;
            var opponent = match.IsDuel ? S.RunningCityActivity.Participants.FirstOrDefault() : null;
            _fiveHomeName = match.IsDuel ? GameText.Translate("你")
                : S.FiveAsideUsesClubKit ? S.MyFootballClub.Name : GameText.Translate(S.FiveAsideTeamName ?? "青队");
            _fiveAwayName = match.IsDuel ? GameText.Translate(S.CityPerson(opponent?.PersonId)?.Name ?? "球场陪练")
                : GameText.Translate(S.FiveAsideOpponent?.Name ?? "橙队");
            foreach (var canvas in Canvases)
                if (canvas != null && canvas != _modalCanvas && canvas.enabled)
                { _fiveHidden.Add(canvas); canvas.enabled=false; }
            _fiveOpponentKit = S.FiveAsideOpponent == null ? AwayKit : ArtDirection.Hex(S.FiveAsideOpponent.KitColor);
            _fiveHud=Ui.Rect(_modalCanvas.transform,"FiveAsideHud").Fill();
            _fivePlayerLabels = new Text[match.Players.Length];
            _fiveLabelBounds = new Rect[match.Players.Length];
            for (int i = 0; i < _fivePlayerLabels.Length; i++)
            {
                var tag = PitchPanel(_fiveHud, "Player name " + i, PitchInk);
                var label = PitchLabel(tag, pitch.PlayerName(i), 15, Color.white, TextAnchor.MiddleCenter);
                label.rectTransform.Fill(3);
                label.fontStyle = FontStyle.Bold;
                tag.sizeDelta = new Vector2(Mathf.Clamp(label.preferredWidth + 14, 46, 155), 22);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = 15;
                _fivePlayerLabels[i] = label;
            }
            var score=Ui.FlatPanel(_fiveHud, "Scoreboard", Ui.FlatWindow).rectTransform.Anchor(0,1,0,1,22,-99,-409,19);
            PitchPanel(score,"Team stripe",HomeKit).Anchor(0,0,0,1,0,8,-5,8);
            _duelPortrait=null;
            if (opponent!=null)
            {
                score.offsetMax+=Vector2.right*79;
                _duelPortrait=(RectTransform)PortraitThumb(score,opponent.PersonId,64,null).transform.parent;
                _duelPortrait.Anchor(1,.5f,1,.5f,-72,-32,8,-32);
                score=Ui.Rect(score,"DuelScore").Anchor(0,0,1,1,0,0,79,0);
            }
            string title = match.IsDuel ? $"一对一足球  ·  先到 {CityLifeCatalog.FootballDuelTarget} 球"
                : S.PlayingSeason == null ? GameText.Format("{0} · 友谊赛", LocalizedPlaceTitle(S.CurrentPlace))
                : GameText.Format("五人制联赛 · 第 {0} 轮", S.PlayingRound.Number);
            var matchTitle = PitchLabel(score, title, 17, Ui.TextColor);
            matchTitle.resizeTextForBestFit = true;
            matchTitle.resizeTextMinSize = 15;
            matchTitle.resizeTextMaxSize = 17;
            matchTitle.rectTransform.Anchor(0,.51f,.67f,1,14,0,0,0);
            _fiveScore=PitchLabel(score,"",25,Ui.TextColor);
            _fiveScore.resizeTextForBestFit = true;
            _fiveScore.resizeTextMinSize = Ui.CompactButtonTextSize;
            _fiveScore.resizeTextMaxSize = 23;
            _fiveScore.fontStyle=FontStyle.Bold;
            _fiveScore.rectTransform.Anchor(0,0,.67f,.58f,13,2,0,0);
            _fiveHalf=PitchLabel(score,"",16,Ui.TextColor);
            _fiveHalf.rectTransform.Anchor(.68f,.52f,1,1,2,0,5,0);
            _fiveClock=PitchLabel(score,"",24,Ui.Accent);
            _fiveClock.rectTransform.Anchor(.68f,0,1,.59f,2,3,5,0);
            _fivePause=(RectTransform)Ui.Button(_fiveHud,"暂停  Esc",_ctrl.ToggleFiveAsidePause,17,Ui.ButtonBg).transform;
            _fivePause.Anchor(1,1,1,1,-137,-65,20,20);
            _fiveEvent=PitchLabel(_fiveHud,"",24,Ui.Accent,TextAnchor.MiddleCenter);
            var eventBg=Ui.FlatPanel(_fiveHud, "Referee call", Ui.FlatWindow).rectTransform.Anchor(.5f,1,.5f,1,-185,-74,-185,24);
            _fiveEvent.transform.SetParent(eventBg,false); _fiveEvent.rectTransform.Fill();
            var controls=Ui.FlatPanel(_fiveHud, "On ball controls", Ui.FlatWindow).rectTransform.Anchor(0,0,0,0,22,18,match.IsDuel ? -540 : -670,-96);
            _fiveControls=PitchLabel(controls,"",17,Ui.TextColor);
            _fiveControls.rectTransform.Anchor(0,0,1,1,12,2,12,2);
            _fivePowerTrack = Ui.Meter(_fiveHud, "BallKickPower", Ui.ButtonHot, out var power);
            _fivePowerTrack.sizeDelta = new Vector2(76, 12);
            _fivePower = power.rectTransform;
            _fivePowerTrack.gameObject.SetActive(false);
            _fiveRadar=PitchPanel(_fiveHud,"Radar",PitchInk).Anchor(1,0,1,0,-210,18,18,-125);
            _fiveRadar.gameObject.SetActive(!match.IsDuel);
            var field=PitchPanel(_fiveRadar,"Field",ArtDirection.Hex("799387")).Fill(9);
            var grass=PitchPanel(field,"Field surface",PitchInk).Fill(1.5f);
            PitchPanel(grass,"Halfway",ArtDirection.Hex("93AB9A")).Anchor(.5f,0,.5f,1,-.7f,0,-.7f,0);
            foreach (int side in new[]{0,1})
            {
                float x = side==0 ? .13f : .87f;
                float edge = side==0 ? 0 : 1;
                Color line=ArtDirection.Hex("93AB9A");
                PitchPanel(grass,"Penalty area",line).Anchor(x,.28f,x,.72f,-.5f,0,-.5f,0);
                foreach (float y in new[]{.28f,.72f})
                    PitchPanel(grass,"Penalty line",line).Anchor(Mathf.Min(edge,x),y,Mathf.Max(edge,x),y,0,-.5f,0,-.5f);
            }
            for(int i=0;i<_fiveDots.Length;i++)
                _fiveDots[i]=PitchPanel(grass,i==10?"Football":"Player"+i,i==10?Color.white:i<5?HomeKit:_fiveOpponentKit);
            _fiveBoard=PitchPanel(_fiveHud,"Interval",PitchInk).Anchor(.5f,.5f,.5f,.5f,-234,-140,-234,-140);
            _fiveBoard.GetComponent<Image>().raycastTarget=true;
            _fiveTitle=PitchLabel(_fiveBoard,"",29,PitchGold,TextAnchor.MiddleCenter);
            _fiveTitle.rectTransform.Anchor(0,.72f,1,.97f);
            _fiveSummary=PitchLabel(_fiveBoard,"",21,Color.white,TextAnchor.MiddleCenter);
            _fiveSummary.rectTransform.Anchor(0,.29f,1,.73f);
            _fiveResume=Ui.Button(_fiveBoard,"继续比赛",_ctrl.ToggleFiveAsidePause,19,Ui.ButtonHot);
            ((RectTransform)_fiveResume.transform).Anchor(.06f,.08f,.49f,.27f);
            _fiveLeave=Ui.Button(_fiveBoard,S.PlayingSeason == null ? "提前结束" : "弃赛（0∶3）",_ctrl.AbandonFiveAside,18);
            ((RectTransform)_fiveLeave.transform).Anchor(.51f,.08f,.94f,.27f);
            _fiveReturn=Ui.Button(_fiveBoard, GameText.Translate("结算并返回"), _ctrl.ReturnFromFiveAside, 20, Ui.ButtonHot);
            ((RectTransform)_fiveReturn.transform).Anchor(.16f,.08f,.84f,.27f);
            _fiveBoard.gameObject.SetActive(false);
        }

        internal void RefreshFiveAsideHud(FiveAsideMatch m, bool abandoned, FiveAsidePitch pitch)
        {
            if (_fiveHud==null) return;
            _fiveHalf.text = m.IsDuel ? GameText.Translate("进攻  →") : m.Half == 1 ? "上半场  →" : "下半场  ←";
            int seconds=Mathf.CeilToInt(m.TimeLeft);
            if (_fiveShownTime!=seconds)
            {
                _fiveShownTime=seconds;
                _fiveClock.text=$"{seconds/60:00}:{seconds%60:00}";
            }
            if (_fiveHomeScore!=m.Goals[0] || _fiveAwayScore!=m.Goals[1])
            {
                bool scored=m.Goals[0]+m.Goals[1]>_fiveHomeScore+_fiveAwayScore && _fiveHomeScore>=0 && _fiveAwayScore>=0;
                _fiveHomeScore=m.Goals[0]; _fiveAwayScore=m.Goals[1];
                if (scored)
                {
                    UiFx.Pop(_fiveScore.transform,.14f,.36f);
                    if (_duelPortrait!=null) UiFx.Pop(_duelPortrait,.14f,.36f);
                    Vector2 at=(Vector2)_fiveHud.InverseTransformPoint(_fiveScore.transform.position)-_fiveHud.rect.center;
                    UiFx.Confetti(_fiveHud,at+new Vector2(0,-10),32);
                }
                _fiveScore.text = $"{_fiveHomeName}  {_fiveHomeScore} – {_fiveAwayScore}  {_fiveAwayName}";
            }
            string notice = GameText.Translate(m.Event);
            if (m.RestartTeam >= 0)
                notice = GameText.Format("{0} · {1}", m.RestartTeam == 0 ? _fiveHomeName : _fiveAwayName, notice);
            _fiveEvent.transform.parent.gameObject.SetActive((m.Stopped || m.EventTime > 0) && !m.Paused && !m.Finished && !abandoned);
            _fiveEvent.text = notice;
            _fiveControls.text = FootballControlsText(m);
            int nextDefender = !m.Attacking ? m.SwitchCandidate : -1;
            RefreshFootballPlayerLabels(m, pitch, abandoned, nextDefender);
            RefreshFootballPower(m, abandoned, m.Receiving ? pitch.PlayerLabelWorld(m.Active) : pitch.BallWorld);
            for(int i=0;!m.IsDuel && i<_fiveDots.Length;i++)
            {
                Vector2 p=i==10?m.Ball:m.Players[i].Position;
                var dot=_fiveDots[i]; dot.anchorMin=dot.anchorMax=new Vector2(Mathf.Clamp01(.5f+p.x/(2*m.PitchHalfLength)),
                    Mathf.Clamp01(.5f+p.y/(2*m.PitchHalfWidth)));
                bool rushing = i == 0 && m.KeeperRushing;
                dot.sizeDelta = Vector2.one * (i == 10 ? 4 : i == m.Active || rushing ? 8 : 6);
                dot.anchoredPosition=Vector2.zero;
                dot.GetComponent<Image>().color = i == 10 ? Color.white : i == m.Active ? PitchGold
                    : rushing ? KeeperRushColor : i == m.PassTarget || i == nextDefender ? Color.white
                    : i < 5 ? HomeKit : _fiveOpponentKit;
            }
            bool done=m.Finished || abandoned;
            _fivePause.gameObject.SetActive(!done && !m.Paused);
            _fiveBoard.gameObject.SetActive(done || m.Paused);
            if (!done && !m.Paused) return;
            _fiveTitle.text = abandoned ? "提前结束" : !done ? "比赛暂停" : m.Goals[0] == m.Goals[1] ? "全场结束 · 平局"
                : GameText.Format("全场结束 · {0}获胜", m.Goals[0] > m.Goals[1] ? _fiveHomeName : _fiveAwayName);
            _fiveSummary.text = _fiveScore.text + "\n" + GameText.Format("射门  {0} : {1}", m.Shots[0], m.Shots[1])
                + (m.IsDuel ? "" : $"     扑救  {m.Saves[0]} : {m.Saves[1]}") + (done ? "\n" + GameText.Format("计入 {0} 游戏分钟", m.CityMinutes) : "");
            _fiveResume.gameObject.SetActive(!done); _fiveLeave.gameObject.SetActive(!done); _fiveReturn.gameObject.SetActive(done);
        }

        private string FootballControlsText(FiveAsideMatch match)
        {
            bool wasd = _ctrl.FootballWasd;
            var (shoot, pass, through, lob) = FootballKeys;
            string move = (wasd ? "WASD / " : "") + GameText.Translate(match.IsDuel ? FootballMoveControls : FootballTeamMoveControls);
            if (match.Stopped && !match.CanKick)
                return (match.RestartTeam == 1 ? GameText.Translate("对方发球") : GameText.Translate("等待开球")) + "\n"
                    + (match.RestartTeam == 1 && !match.IsDuel ? GameText.Translate("Q 切人") + "  ·  " : "")
                    + GameText.Translate("F2 切换键位");

            string actions;
            if (match.KeeperDistributing)
                actions = GameText.Format("{0} 短抛 · {1} 抛向前方 · {2} 长抛", pass, through, lob);
            else if (match.IsDuel && match.CanKick)
                actions = GameText.Format("按住 {0} 蓄力，松开射门", shoot);
            else if (match.RestartKind == FootballRestart.Kickoff)
                actions = GameText.Format("{0} 短传开球", pass);
            else if (match.RestartKind == FootballRestart.KickIn)
                actions = GameText.Format("{0} 短传 · {1} 直塞 · {2} 长传", pass, through, lob);
            else if (match.CanKick)
                actions = GameText.Format(FootballAttackControls, shoot, pass, through, lob);
            else
                actions = GameText.Format(match.IsDuel ? "{0} 抢断 · {1} 铲球 · 按住 {2} 跟防" : FootballDefenseControls,
                    shoot, lob, pass);
            string firstLine = match.IsDuel && match.RestartReady && match.CanKick ? "按方向或轻点带球开出，蓄力可远射"
                : match.Stopped || match.KeeperDistributing
                ? (wasd ? "WASD / " : "") + GameText.Translate("方向键瞄准，松开动作键发球") : move;
            string hint = match.Receiving
                ? GameText.Translate("按方向领球，提前传射可一脚出球") + "  ·  "
                : match.CanRushKeeper
                ? GameText.Format(match.KeeperRushing ? "松开 {0} 门将回位" : FootballKeeperRush, through) + "  ·  "
                : match.CanKick && !match.IsDuel && !match.Stopped
                ? GameText.Translate("轻点传球，长按加快球速") + "  ·  " : "";
            return firstLine + "\n" + actions + "\n" + hint + GameText.Translate("F2 切换键位");
        }

        private void RefreshFootballPlayerLabels(FiveAsideMatch match, FiveAsidePitch pitch, bool abandoned, int nextDefender)
        {
            int target = match.PassTarget >= 0 ? match.PassTarget : match.Receiver >= 0 && match.TeamOf(match.Receiver) == 0
                ? match.Receiver : nextDefender;
            int drawn = 0;
            int active = match.Active;
            bool visible = !abandoned && !match.Paused && !match.Finished && _ctrl.Cam != null;
            DrawLabel(active);
            if (target >= 0 && target != active) DrawLabel(target);
            for (int i = 0; i < _fivePlayerLabels.Length; i++)
                if (i != active && i != target) DrawLabel(i);
            return;

            void DrawLabel(int i)
            {
                Text label = _fivePlayerLabels[i];
                var tag = (RectTransform)label.transform.parent;
                if (visible && ProjectFootballPoint(pitch.PlayerLabelWorld(i), out Vector2 position))
                {
                    Vector2 size = tag.sizeDelta;
                    position.x = Mathf.Clamp(position.x, _fiveHud.rect.xMin + size.x / 2, _fiveHud.rect.xMax - size.x / 2);
                    position.y = Mathf.Min(position.y, _fiveHud.rect.yMax - size.y / 2);
                    var bounds = new Rect(position - size / 2, size);
                    for (int j = 0; j < drawn; j++)
                    {
                        var other = _fiveLabelBounds[j];
                        if (bounds.Overlaps(other))
                        {
                            bounds.y = other.yMax + 2;
                            j = -1;
                        }
                    }
                    tag.anchoredPosition = bounds.center;
                    label.color = i == active ? PitchGold : i == target ? Color.white : match.TeamOf(i) == 0 ? HomeKit
                        : Color.Lerp(_fiveOpponentKit, Color.white, .57f);
                    bool highlight = i == target || i == 0 && match.KeeperRushing;
                    tag.GetComponent<Image>().color = highlight
                        ? i == nextDefender ? ArtDirection.Hex("395C77") : ArtDirection.Hex("256859") : PitchInk;
                    _fiveLabelBounds[drawn++] = bounds;
                    tag.gameObject.SetActive(true);
                }
                else tag.gameObject.SetActive(false);
            }
        }

        private bool ProjectFootballPoint(Vector3 world, out Vector2 position)
        {
            Vector3 point = _ctrl.Cam.WorldToViewportPoint(world);
            position = Rect.NormalizedToPoint(_fiveHud.rect, point);
            return point.z > 0 && point.x >= 0 && point.x <= 1 && point.y >= 0 && point.y <= 1;
        }

        private void RefreshFootballPower(FiveAsideMatch match, bool abandoned, Vector3 ballWorld)
        {
            bool visible = match.ChargingKick && !abandoned && !match.Paused && !match.Finished && _ctrl.Cam != null;
            if (visible)
            {
                visible = ProjectFootballPoint(ballWorld, out Vector2 position);
                if (visible)
                {
                    float x = Mathf.Clamp(position.x, _fiveHud.rect.xMin + 40, _fiveHud.rect.xMax - 40);
                    float y = Mathf.Clamp(position.y + 26, _fiveHud.rect.yMin + 8, _fiveHud.rect.yMax - 8);
                    _fivePowerTrack.anchoredPosition = new Vector2(x, y);
                    _fivePower.anchorMax = new Vector2(match.Power, 1);
                }
            }
            _fivePowerTrack.gameObject.SetActive(visible);
        }

        internal void SettleFootballDuel(CityActivity activity, FiveAsideMatch match)
        {
            var session = S;
            if (!FinishActivityBeforeShowingSettlement(activity.Id, () => session.FinishFootballDuel(activity.Id,
                match.CityMinutes, match.Goals[0], match.Goals[1], match.Shots[0], match.Finished))) return;

            if (S == session && !session.IsGameOver) PresentVenueActivitySettlement(activity.Id);
        }

        internal void HideFiveAsideHud()
        {
            if (_fiveHud!=null) { _fiveHud.gameObject.SetActive(false); Kill.It(_fiveHud.gameObject); }
            _fiveHud=null;
            foreach(var canvas in _fiveHidden) if(canvas!=null) canvas.enabled=true;
            _fiveHidden.Clear();
        }
    }
}
