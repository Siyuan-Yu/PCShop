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
        private readonly List<Canvas> _fiveHidden = new();
        private static readonly Color PitchInk = ArtDirection.Hex("263D36"), PitchGold = ArtDirection.Hex("FFD16B");
        private Color _fiveOpponentKit;
        private static readonly Color HomeKit = ArtDirection.Hex("74D5CB"), AwayKit = ArtDirection.Hex("FC9474");
        private const string FootballMoveControls = "方向键 移动 · E 冲刺";
        private const string FootballTeamMoveControls = "方向键 移动 · E 冲刺 · Tab 切人";
        private const string FootballAttackControls = "D 射门 · S 短传 · W 直塞 · A 长传";
        private const string FootballDefenseControls = "D 抢断 · A 铲球 · 按住 S 协防";
        private const string FootballDuelDefenseControls = "D 抢断 · A 铲球 · 按住 S 跟防";

        private void OpenFiveAsideRegistration(Place place)
        {
            if (S.FootballAccessBlocker is string locked) { Toast(locked); return; }
            var frame = _ctrl.PhotographSportVenue(place,false);
            OpenWindow("桥东五人制",680,550,w =>
            {
                SportBackdrop(w,frame);
                DockSportPanel(w,680,550);
                var season = S.Season(LeagueSport.Football, S.Clock.Today.Year);
                var next = season.Next(S.Clock.Today.TotalDays);
                Ui.Size(Ui.Button(w.Content, next != null && next.StartDay <= S.Clock.Today.TotalDays ? "本周联赛 · " + season.Names[next.Rival] : "五人制联赛 · 赛历与积分",
                    () => OpenLeague(LeagueSport.Football), 19, Ui.ButtonHot), -1, 38);
                Line(w.Content,"桥东友谊赛",30);
                Line(w.Content,"4 名场上球员 + 1 名门将　·　免费报名",21,Ui.Good);
                Para(w.Content,"上下半场各 2 分钟，中场交换方向。完整比赛计入 30 游戏分钟，提前离场按已踢时间计入。",18);
                Line(w.Content, GameText.Translate(FootballTeamMoveControls), 18);
                Line(w.Content, GameText.Translate(FootballAttackControls), 18);
                Line(w.Content, GameText.Translate(FootballDefenseControls), 18);
                Line(w.Content, GameText.Translate("按住蓄力，松开出脚"), 16, Ui.Dim);
                bool here = S.CurrentPlace == place;
                string why = here ? S.FiveAsideBlocker() : null;
                if (why!=null) Line(w.Content,why,17,Ui.Warn);
                var row=Ui.Row(w.Content,50,8);
                Ui.Size(Ui.Button(row,GameText.Translate("返回"),w.Close,18),120,48);
                Ui.Size(Ui.Button(row,here ? "上场比赛" : "前往桥东运动场",() =>
                {
                    if (here) _ctrl.StartFiveAside();
                    else { CloseAllWindows(); _ctrl.GoToPlace(place); }
                },20,Ui.ButtonHot,why==null),0,48,1).name="KickOffFiveAside";
            },scrollContent:false,onClosed:()=>{ if(frame!=null) RenderTexture.ReleaseTemporary(frame); });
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

        internal void ShowFiveAsideHud(FiveAsideMatch match)
        {
            _fiveShownTime = _fiveHomeScore = _fiveAwayScore = -1;
            var opponent = match.IsDuel ? S.RunningCityActivity.Participants.FirstOrDefault() : null;
            _fiveHomeName = match.IsDuel ? GameText.Translate("你") : S.PlayingSeason?.Names[0] ?? "青队";
            _fiveAwayName = match.IsDuel ? GameText.Translate(S.CityPerson(opponent?.PersonId)?.Name ?? "球场陪练")
                : S.PlayingSeason?.Names[S.PlayingRound.Rival] ?? "橙队";
            foreach (var canvas in Canvases)
                if (canvas != null && canvas != _modalCanvas && canvas.enabled)
                { _fiveHidden.Add(canvas); canvas.enabled=false; }
            _fiveOpponentKit = S.PlayingRound == null ? AwayKit : ArtDirection.Hex(FiveAsidePitch.AwayKits[S.PlayingRound.Rival]);
            _fiveHud=Ui.Rect(_modalCanvas.transform,"FiveAsideHud").Fill();
            var score=PitchPanel(_fiveHud,"Scoreboard",PitchInk).Anchor(0,1,0,1,22,-99,-409,19);
            PitchPanel(score,"Team stripe",HomeKit).Anchor(0,0,0,1,0,8,-5,8);
            string title = match.IsDuel ? GameText.Translate("一对一足球")
                : S.PlayingSeason == null ? "桥东友谊赛" : $"五人制联赛 · 第 {S.PlayingRound.Number} 轮";
            PitchLabel(score,title,17,Color.white).rectTransform.Anchor(0,.51f,.62f,1,14,0,0,0);
            _fiveScore=PitchLabel(score,"",25,Color.white);
            _fiveScore.resizeTextForBestFit = true;
            _fiveScore.resizeTextMinSize = Ui.CompactButtonTextSize;
            _fiveScore.resizeTextMaxSize = 23;
            _fiveScore.fontStyle=FontStyle.Bold;
            _fiveScore.rectTransform.Anchor(0,0,.67f,.58f,13,2,0,0);
            _fiveHalf=PitchLabel(score,"",16,Color.white);
            _fiveHalf.rectTransform.Anchor(.68f,.52f,1,1,2,0,5,0);
            _fiveClock=PitchLabel(score,"",24,PitchGold);
            _fiveClock.rectTransform.Anchor(.68f,0,1,.59f,2,3,5,0);
            _fivePause=(RectTransform)Ui.Button(_fiveHud,"暂停  Esc",_ctrl.ToggleFiveAsidePause,17,Ui.ButtonBg).transform;
            _fivePause.Anchor(1,1,1,1,-137,-65,20,20);
            _fiveEvent=PitchLabel(_fiveHud,"",24,PitchGold,TextAnchor.MiddleCenter);
            var eventBg=PitchPanel(_fiveHud,"Referee call",PitchInk).Anchor(.5f,1,.5f,1,-146,-74,-146,24);
            _fiveEvent.transform.SetParent(eventBg,false); _fiveEvent.rectTransform.Fill();
            var controls=PitchPanel(_fiveHud,"On ball controls",PitchInk).Anchor(0,0,0,0,22,18,match.IsDuel ? -540 : -670,-96);
            _fiveControls=PitchLabel(controls,"",17,Color.white);
            _fiveControls.rectTransform.Anchor(0,0,1,1,12,2,12,2);
            _fivePowerTrack = PitchPanel(_fiveHud, "BallKickPower", PitchInk);
            _fivePowerTrack.sizeDelta = new Vector2(76, 12);
            var trough = PitchPanel(_fivePowerTrack, "Track", ArtDirection.Hex("54685F")).Fill(2);
            _fivePower = PitchPanel(trough, "Charge", PitchGold).Anchor(0, 0, 0, 1);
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
            _fiveReturn=Ui.Button(_fiveBoard,match.IsDuel ? "结算并返回" : "回到桥东运动场",_ctrl.ReturnFromFiveAside,20,Ui.ButtonHot);
            ((RectTransform)_fiveReturn.transform).Anchor(.16f,.08f,.84f,.27f);
            _fiveBoard.gameObject.SetActive(false);
        }

        internal void RefreshFiveAsideHud(FiveAsideMatch m, bool abandoned, Vector3 ballWorld)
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
                    Vector2 at=(Vector2)_fiveHud.InverseTransformPoint(_fiveScore.transform.position)-_fiveHud.rect.center;
                    UiFx.Confetti(_fiveHud,at+new Vector2(0,-10),32);
                }
                _fiveScore.text = $"{_fiveHomeName}  {_fiveHomeScore} – {_fiveAwayScore}  {_fiveAwayName}";
            }
            _fiveEvent.transform.parent.gameObject.SetActive(m.EventTime>0 && !m.Finished && !abandoned);
            _fiveEvent.text = m.IsDuel ? GameText.Translate(m.Event) : m.Event;
            string controls = m.Attacking
                ? m.IsDuel ? "按住 D 蓄力，松开射门" : FootballAttackControls
                : m.IsDuel ? FootballDuelDefenseControls : FootballDefenseControls;
            _fiveControls.text = GameText.Translate(m.IsDuel ? FootballMoveControls : FootballTeamMoveControls)
                + "\n" + GameText.Translate(controls)
                + (m.Attacking && !m.IsDuel ? "\n" + GameText.Translate("按住蓄力，松开出脚") : "");
            RefreshFootballPower(m, abandoned, ballWorld);
            for(int i=0;!m.IsDuel && i<_fiveDots.Length;i++)
            {
                Vector2 p=i==10?m.Ball:m.Players[i].Position;
                var dot=_fiveDots[i]; dot.anchorMin=dot.anchorMax=new Vector2(Mathf.Clamp01(.5f+p.x/40),Mathf.Clamp01(.5f+p.y/22));
                dot.sizeDelta=Vector2.one*(i==10?4:i==m.Active?8:6);
                dot.anchoredPosition=Vector2.zero;
                dot.GetComponent<Image>().color=i==10?Color.white:i==m.Active?PitchGold:i<5?HomeKit:_fiveOpponentKit;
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

        private void RefreshFootballPower(FiveAsideMatch match, bool abandoned, Vector3 ballWorld)
        {
            bool visible = match.ChargingKick && !abandoned && !match.Paused && !match.Finished && _ctrl.Cam != null;
            if (visible)
            {
                Vector3 point = _ctrl.Cam.WorldToScreenPoint(ballWorld);
                visible = point.z > 0 && _ctrl.Cam.pixelRect.Contains(point);
                if (visible && RectTransformUtility.ScreenPointToLocalPointInRectangle(_fiveHud, point, null, out var position))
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
