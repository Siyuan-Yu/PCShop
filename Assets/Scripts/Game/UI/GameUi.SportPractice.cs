using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private Text _practiceCursorHint, _practiceScore, _practiceFeedback, _practiceMeter, _practiceAction;
        private Button _practiceExit, _practiceCharge, _practiceDone;
        private static readonly string[] GolfClubNames = { "铁杆", "木杆", "挖起杆" };
        private static readonly int[] GolfClubRanges = { 100, 180, 55 };

        private RectTransform SportScoreCard(Transform parent, CityActivity activity, string title)
        {
            var card = Ui.FlatPanel(parent, "ScoreCard", Ui.FlatWell).rectTransform.Anchor(.014f, .832f, .207f, .972f);
            var bar = Ui.Panel(card, "ScoreHeader", Ui.Chrome).rectTransform.Anchor(0, .60f, 1, 1);
            var service = S.CityActivityService(activity);
            AddVenueServiceIcon(bar, service, 0, 32).Anchor(0, .5f, 0, .5f, 8, -16, -40, -16);
            Ui.Label(bar, title, 22, color: Ui.ChromeInk).rectTransform.Anchor(0, 0, 1, 1, 47, 0, 5, 0);
            return card;
        }

        private void BuildSportPractice(Window w, OnsitePlayState shot)
        {
            var activity = S.RunningCityActivity;
            _ctrl.RenderOnsiteScene();
            var view = Ui.Rect(w.Content, "SportCamera").Fill();
            var image = view.gameObject.AddComponent<RawImage>();
            image.texture = _ctrl.OnsiteTexture;
            image.raycastTarget = false;
            if (!shot.IsBasketball)
            {
                BuildGolfPractice(w, shot);
                return;
            }
            _golf = null;
            var score = SportScoreCard(w.Content, activity, "自由投篮");
            _practiceScore = Ui.Label(score, "", 22, color: Ui.TextColor);
            _practiceScore.rectTransform.Anchor(.045f, 0, .97f, .60f);
            _practiceExit = Ui.Button(w.Content, "提前结算", FinishOnsiteSportAndReturn, 19, Ui.ButtonBg);
            _practiceExit.GetComponent<RectTransform>().Anchor(.886f, .913f, .983f, .974f);
            var hint = Ui.FlatPanel(w.Content, "PracticeKeys", Ui.FlatWell).rectTransform.Anchor(.014f, .026f, .298f, .11f);
            var controls = Ui.Label(hint, BasketballControlHint(false), 16, color: Ui.TextColor);
            controls.rectTransform.Fill(8);
            var cursor = Ui.Panel(w.Content, "MouseLookHint", Ui.Chrome).rectTransform.Anchor(.856f, .913f, .983f, .974f);
            _practiceCursorHint = Ui.Label(cursor, "Tab　显示鼠标", 18, TextAnchor.MiddleCenter, Ui.ChromeInk);
            _practiceCursorHint.rectTransform.Fill(4);
            _onsiteBasketballControls = controls;
            _onsiteBasketballAimDot = Ui.Label(w.Content, "•", 21, TextAnchor.MiddleCenter, Color.white);
            _onsiteBasketballAimDot.raycastTarget = false;
            _onsiteBasketballAimDot.rectTransform.Anchor(.5f, .5f, .5f, .5f, -14, -14, -14, -14);
            var rail = Ui.FlatPanel(w.Content, "PracticeControls", Ui.Chrome).rectTransform.Anchor(.314f, .025f, .696f, .142f);
            _practiceMeter = Ui.Label(rail, "", 19, color: Ui.ChromeInk);
            _practiceMeter.rectTransform.Anchor(.03f, .48f, .54f, .95f);
            var meter = Ui.Panel(rail, "PowerBackground", Ui.ChromeEdge).rectTransform.Anchor(.03f, .24f, .54f, .39f);
            _onsitePower = Ui.Panel(meter, "Power", Ui.ButtonHot);
            _practiceCharge = Ui.Button(rail, "按住蓄力", null, 23, Ui.ButtonHot);
            _practiceCharge.GetComponent<RectTransform>().Anchor(.58f, .16f, .98f, .84f);
            _practiceCharge.gameObject.AddComponent<FishingHoldInput>().Held = value => _onsiteHeld = value;
            _practiceAction = _practiceCharge.GetComponentInChildren<Text>();
            _practiceDone = Ui.Button(rail, "结束并结算", FinishOnsiteSportAndReturn, 22, Ui.ButtonHot);
            _practiceDone.GetComponent<RectTransform>().Anchor(.58f, .16f, .98f, .84f);
            _practiceFeedback = Ui.Label(w.Content, "", 22, TextAnchor.MiddleCenter, Ui.ChromeInk);
            _practiceFeedback.rectTransform.Anchor(.28f, .82f, .72f, .91f);
            _practiceFeedback.raycastTarget = false;
            _practiceFeedback.gameObject.AddComponent<Outline>().effectColor = Ui.Chrome;
            RefreshSportPractice(shot);
        }

        // Keep the physical controls anchored while the course camera follows the shot.
        private sealed class GolfHud
        {
            public RectTransform Rail, Controls, Recap, Advice, Topics, Weather, Pin;
            public Text Direction, Estimate, Wind, Tip, Summary, Landing;
            public CanvasGroup Setup, Fade;
            public RectTransform Map, Ball;
            public readonly RectTransform[] Dots = new RectTransform[24];
            public int MarkedRound = -1;
            public bool Showing = true;
            public readonly Button[] Clubs = new Button[GolfClubNames.Length];
            public GolfGraphic Dial, Compass, Sock, Shots;
            public Text Distance;
            public int Selected = -1;
        }
        private GolfHud _golf;

        private void BuildGolfPractice(Window w, OnsitePlayState shot)
        {
            var hud = _golf = new GolfHud();
            var activity = S.RunningCityActivity;
            var service = S.CityActivityService(activity);
            // Keep the same paper tiles, tab selection and shortcuts as the town HUD.
            var header = Ui.FlatPanel(w.Content, "GolfCard", Ui.FlatWell, Ui.FlatButtonEdge)
                .rectTransform.Anchor(0, 1, 0, 1, 26, -124, -398, 24);
            GolfGraphic.Add(header, GolfGraphic.Part.Flag).rectTransform.Anchor(0, .5f, 0, .5f, 12, -38, -88, -38);
            Ui.Label(header, $"<b>{S.CurrentPlace.Name}</b>", 22).rectTransform.Anchor(0, .49f, 1, 1, 100, 0, 8, 6);
            _practiceScore = Ui.Label(header, "", 19, color: Ui.Accent);
            _practiceScore.rectTransform.Anchor(0, 0, 0, .5f, 100, 8, -220, 0);
            hud.Shots = GolfGraphic.Add(header, GolfGraphic.Part.Shots);
            hud.Shots.rectTransform.Anchor(1, 0, 1, .5f, -139, 8, 17, 0);

            var wind = hud.Weather = Ui.FlatPanel(w.Content, "Wind", Ui.FlatWell, Ui.FlatButtonEdge)
                .rectTransform.Anchor(0, 1, 0, 1, 407, -124, -628, 24);
            hud.Sock = GolfGraphic.Add(wind, GolfGraphic.Part.Wind);
            hud.Sock.rectTransform.Anchor(0, .5f, 0, .5f, 12, -39, -90, -39);
            Ui.Label(wind, "风偏", 18, color: Ui.Dim).rectTransform.Anchor(0, .5f, 1, 1, 98, 0, 12, 7);
            hud.Wind = Ui.Label(wind, "", 23, color: Ui.Accent);
            hud.Wind.rectTransform.Anchor(0, 0, 1, .53f, 98, 8, 6, 0);
            _practiceExit = Ui.Button(w.Content, "提前结算", FinishOnsiteSportAndReturn, 19);
            Ui.ButtonArtwork(_practiceExit, UiIcon.Door, size:32);
            _practiceExit.GetComponent<RectTransform>().Anchor(1, 1, 1, 1, -207, -84, 26, 24);

            var flag = hud.Pin = Ui.Panel(w.Content, "FlagDistance", Ui.Chrome).rectTransform;
            flag.sizeDelta = new Vector2(140, 50);
            hud.Distance = Ui.Label(flag, "", 23, TextAnchor.MiddleCenter, Ui.Accent);
            hud.Distance.rectTransform.Fill(3);
            GolfGraphic.Add(flag, GolfGraphic.Part.Pointer).rectTransform.Anchor(.5f, 0, .5f, 0, -13, -18, -13, -8);

            var rail = hud.Rail = Ui.Rect(w.Content, "PracticeControls").Fill();
            hud.Fade = rail.gameObject.AddComponent<CanvasGroup>();
            var controls = hud.Controls = Ui.Rect(rail, "GolfControls").Fill();
            var setup = Ui.Rect(controls, "ClubAndAim").Fill();
            hud.Setup = setup.gameObject.AddComponent<CanvasGroup>();
            var clubs = Ui.FlatPanel(setup,"GolfBag",Ui.Chrome,Ui.ChromeEdge).rectTransform
                .Anchor(0, 0, 0, 0, 29, 29, -498, -208);
            for (int i = 0; i < hud.Clubs.Length; i++)
            {
                int mode = i;
                var club = Ui.Button(clubs, GolfClubNames[i], () => S.SelectOnsiteSportMode(mode), 21);
                hud.Clubs[i] = club;
                var tab = club.GetComponent<RectTransform>();
                tab.Anchor(i/3f,0,(i+1)/3f,1,i==0 ? 8 : 3,8,i==2 ? 8 : 3,8);
                club.GetComponentInChildren<Text>().rectTransform.Anchor(0,.215f,1,.45f);
                GolfGraphic.Add(tab, GolfGraphic.Part.Club, mode).rectTransform.Anchor(.1f,.465f,.9f,.972f);
                Ui.Label(tab,$"{GolfClubRanges[i]} 米",18,TextAnchor.MiddleCenter,Ui.Dim)
                    .rectTransform.Anchor(0,.03f,1,.246f);
            }

            var aim = Ui.FlatPanel(setup,"Aim",Ui.Chrome,Ui.ChromeEdge).rectTransform
                .Anchor(.5f, 0, .5f, 0, -250, 29, -250, -131);
            Ui.Button(aim, "◀  A", () => AdjustGolfAim(-1), 21)
                .GetComponent<RectTransform>().Anchor(0,0,0,1,10,10,-92,10);
            Ui.Button(aim, "D  ▶", () => AdjustGolfAim(1), 21)
                .GetComponent<RectTransform>().Anchor(1,0,1,1,-92,10,10,10);
            hud.Compass = GolfGraphic.Add(aim, GolfGraphic.Part.Compass);
            hud.Compass.rectTransform.Anchor(.5f, .68f, .5f, .68f, -150, -28, -150, -28);
            hud.Direction = Ui.Label(aim, "", 20, TextAnchor.MiddleCenter);
            hud.Direction.rectTransform.Anchor(.23f,.025f,.77f,.444f);

            // The painted ball itself is the hold target. Leave the rest of the field free.
            hud.Dial = GolfGraphic.Add(controls, GolfGraphic.Part.Swing);
            var dial = hud.Dial.rectTransform.Anchor(1, 0, 1, 0, -315, 21, 25, -311);
            dial.gameObject.AddComponent<FishingHoldInput>().Held = value => _onsiteHeld = value;
            _practiceAction = Ui.Label(dial,"按住蓄力",24,TextAnchor.MiddleCenter,Ui.AmberInk);
            _practiceAction.rectTransform.Anchor(.2f,.29f,.8f,.436f);
            hud.Estimate = Ui.Label(dial, "", 21, TextAnchor.MiddleCenter, Ui.ChromeInk);
            hud.Estimate.rectTransform.Anchor(.21f,.032f,.79f,.18f);
            _practiceMeter = Ui.Label(dial, "", 35, TextAnchor.MiddleCenter, Ui.AmberInk);
            _practiceMeter.rectTransform.Anchor(.18f,.45f,.82f,.73f);

            if (activity.Participants.Any(p => p.PersonId == "life_golfer" && p.Phase == CityParticipantPhase.Participating))
            {
                var bubble = hud.Advice = Ui.FlatPanel(w.Content, "GolfPartner", Ui.FlatWindow).rectTransform
                    .Anchor(.685f, .453f, .685f, .453f, -171, 0, -171, -82);
                var face = PortraitThumb(bubble, "life_golfer", 62, null);
                ((RectTransform)face.transform.parent).Anchor(0, .5f, 0, .5f, 11, -31, -73, -31);
                hud.Tip = Ui.Label(bubble, "", 19);
                hud.Tip.rectTransform.Anchor(0, 0, 1, 1, 85, 4, 8, 4);
            }

            hud.Map = Ui.Rect(w.Content, "LandingGuide").Fill();
            hud.Map.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            RectTransform Dot(Transform parent, float size, Color color)
            {
                var dot = Ui.Rect(parent, "Mark").Anchor(.5f, .5f, .5f, .5f, -size, -size, -size, -size);
                var image = dot.gameObject.AddComponent<Image>();
                image.sprite = CircleSprite();
                image.color = color;
                image.raycastTarget = false;
                return dot;
            }
            for (int i=0; i<hud.Dots.Length; i++)
                hud.Dots[i] = Dot(hud.Map, 3f, Ui.PaperStock);
            hud.Ball = Dot(hud.Map, 13, Ui.Chrome);
            Dot(hud.Ball, 10, Ui.ChromeGold);
            Dot(hud.Ball, 6, Color.white);
            var landing = Ui.FlatPanel(hud.Map, "LastShot", Ui.Chrome, Ui.ChromeEdge).rectTransform
                .Anchor(.5f, .5f, .5f, .5f, -173, -23, -173, -23);
            hud.Landing = Ui.Label(landing, "", 20, TextAnchor.MiddleCenter);
            hud.Landing.rectTransform.Fill(6);
            hud.Recap = Ui.FlatPanel(rail, "GolfSummary", Ui.FlatWell).rectTransform
                .Anchor(.5f,0,.5f,0,-430,31,-430,-128);
            hud.Summary = Ui.Label(hud.Recap, "", 21);
            hud.Summary.rectTransform.Anchor(.024f, 0, .82f, 1);
            _practiceDone = Ui.Button(hud.Recap, "结束并结算", FinishOnsiteSportAndReturn, 22, Ui.ButtonHot);
            _practiceDone.GetComponent<RectTransform>().Anchor(.752f, .14f, .986f, .86f);

            // Retain the conversation choices on the original social booking.
            if (activity.DefinitionId == "golf")
            {
                hud.Topics = Ui.Rect(w.Content, "GolfTopics").Anchor(.016f, .216f, .26f, .271f);
                int index = 0;
                foreach (int topic in ActivityTopicIndices(activity, service))
                {
                    var talk = Ui.Button(hud.Topics, service.Choices[topic], () =>
                    {
                        if (SelectCityActivityOption(activity, service, topic, "回到练习场")) w.RequestRebuild();
                    }, 18, Ui.ButtonBg, !activity.Choices.Contains(topic.ToString()));
                    talk.GetComponent<RectTransform>().Anchor(index*.5f, 0, (index+1)*.5f, 1, 0, 0, 8, 0);
                    index++;
                }
            }
            RefreshGolfPractice(shot);
        }

        // The camera pulls back for a short shot and pans for a long one. Project the
        // actual landing and the base of the flag instead of guessing screen coordinates.
        private void MarkGolfLanding(GolfHud hud, OnsitePlayState shot)
        {
            if (hud.MarkedRound == shot.Round) return;
            hud.MarkedRound = shot.Round;
            var (ball, flag) = _ctrl.GolfLandingPoints();
            hud.Ball.anchorMin = hud.Ball.anchorMax = ball;
            var span = Vector2.Scale(flag-ball, hud.Map.rect.size);
            int count = Mathf.Clamp(Mathf.RoundToInt(span.magnitude/20) - 1, 0, hud.Dots.Length);
            for (int i=0; i<hud.Dots.Length; i++)
            {
                var dot = hud.Dots[i];
                dot.gameObject.SetActive(i < count);
                if (i < count) dot.anchorMin = dot.anchorMax = Vector2.Lerp(ball,flag,(i+1f)/(count+1));
            }
            var tag = (RectTransform)hud.Landing.transform.parent;
            float y = ball.y + (ball.y < .32f || flag.y < ball.y ? .067f : -.067f);
            tag.anchorMin = tag.anchorMax = new Vector2(Mathf.Clamp(ball.x,.13f,.87f),Mathf.Clamp(y,.204f,.86f));
            hud.Landing.text = $"飞行 {shot.Distance:0.0} 米　·　距旗 <b>{shot.SportTargetError:0.0} 米</b>";
            UiFx.Pop(hud.Ball,.5f,.32f);
        }

        private static void ShowGolfControls(GolfHud hud, bool visible)
        {
            if (hud.Showing == visible) return;
            hud.Showing = visible;
            var group = hud.Fade;
            group.blocksRaycasts = visible;
            float from = group.alpha;
            UiFx.Run(group, visible ? .21f : .14f, t =>
            {
                group.alpha = Mathf.Lerp(from,visible ? 1 : 0,UiFx.OutCubic(t));
                hud.Rail.anchoredPosition = Vector2.down*(1-group.alpha)*36;
            });
        }

        private void RefreshGolfPractice(OnsitePlayState shot)
        {
            var hud = _golf;
            bool flying = shot.Phase == "flight", charging = shot.Phase == "charging", landed = shot.Phase == "result";
            bool done = S.ManualAttemptsLeft == 0 && !flying;
            int total = CityLifeCatalog.ManualPlayAttempts(S.RunningCityActivity.Duration);
            ShowGolfControls(hud, !flying);
            hud.Controls.gameObject.SetActive(!done);
            hud.Recap.gameObject.SetActive(done);
            bool exit = !done && !charging && !flying && S.CanFinishOnsiteSport;
            _practiceExit.gameObject.SetActive(exit);
            if (hud.Topics != null) hud.Topics.gameObject.SetActive(!charging && !flying);
            if (hud.Advice != null)
            {
                hud.Advice.gameObject.SetActive(!done && (!flying || shot.Flight < .65));
                var point = landed ? new Vector2(.5f,.143f) : new Vector2(.685f,.453f);
                hud.Advice.anchorMin = hud.Advice.anchorMax = point;
            }
            hud.Map.gameObject.SetActive(landed);
            if (landed) MarkGolfLanding(hud,shot);
            hud.Weather.gameObject.SetActive(!done);
            hud.Shots.SetShots(shot.Round, total);
            hud.Pin.gameObject.SetActive(!flying && !landed && !done);
            if (done)
            {
                _practiceScore.text = "练习结束";
                hud.Summary.text = $"完成 {total} 杆　　最佳距旗 <b>{shot.BestGolfTargetError:0.0} 米</b>";
                return;
            }

            var target = GameSession.GolfPracticeTarget(shot.Round);
            float distance = new Vector2((float)target.x, (float)target.z).magnitude;
            int attempt = Mathf.Clamp(shot.Round+1,1,total);
            _practiceScore.text = $"第 {attempt} / {total} 杆";
            hud.Wind.text = $"<b>{(target.wind < 0 ? "←" : "→")} {System.Math.Abs(target.wind):0.#} 米</b>";
            hud.Sock.SetValue((float)target.wind);
            if (flying)
            {
                if (hud.Tip != null) hud.Tip.text = "<b>陶川</b>　看旗子那边！";
                return;
            }
            if (!landed)
            {
                var pin = _ctrl.GolfFlagPoint();
                hud.Pin.anchorMin = hud.Pin.anchorMax = pin;
                hud.Pin.anchoredPosition = Vector2.up*60;
                hud.Distance.text = $"<b>{distance:0} 米</b>";
            }

            hud.Setup.blocksRaycasts = !charging;
            if (hud.Selected != shot.Mode)
            {
                for (int i=0; i<hud.Clubs.Length; i++)
                    Ui.SetButtonFill(hud.Clubs[i], Ui.SelectedButton(i == shot.Mode));
                hud.Selected = shot.Mode;
            }
            hud.Compass.SetValue((float)shot.Angle);
            hud.Direction.text = landed ? $"下一杆　{distance:0} 米" : System.Math.Abs(shot.Angle) < .01 ? "正前方"
                : $"{(shot.Angle < 0 ? "偏左" : "偏右")} {System.Math.Abs(shot.Angle):0}°";
            float power = charging ? (float)shot.Power : 0;
            int reach = GolfClubRanges[shot.Mode];
            _practiceMeter.text = charging ? $"<b>{power:P0}</b>" : "";
            hud.Estimate.text = charging ? $"约 {reach*power*power:0} 米" : "空格";
            _practiceAction.text = charging ? "松开击球" : "<b>按住蓄力</b>";
            if (hud.Tip != null) RefreshGolfPartner(shot, target, reach, landed);
            else hud.Dial.SetValue(power, holding:charging);
        }

        private void RefreshGolfPartner(OnsitePlayState shot, (double x, double z, double wind) target, int reach, bool landed)
        {
            var aim = new Vector2((float)(target.x-target.wind), (float)target.z);
            float angle = Mathf.Atan2(aim.x, aim.y)*Mathf.Rad2Deg - (float)shot.Angle;
            float lo = Mathf.Sqrt((aim.magnitude-6)/reach);
            float hi = Mathf.Min(1, Mathf.Sqrt((aim.magnitude+6)/reach));
            bool charging = shot.Phase == "charging";
            _golf.Dial.SetValue(charging ? (float)shot.Power : 0,lo,hi,charging);
            string tip = lo >= hi ? "换根长杆试试。"
                : angle < -2.6f ? "朝左调一点。" : angle > 2.6f ? "朝右调一点。"
                : "到绿区就松手。";
            _golf.Tip.text = landed ? "<b>陶川</b>　下一杆" + tip : "<b>陶川</b>　" + tip;
        }

        private void AdjustGolfAim(int direction)
        {
            var shot = S.CurrentOnsite;
            if (shot == null || (GameSession.IsVenueSport(S.RunningCityActivity) && S.ManualAttemptsLeft == 0)) return;
            if (shot.Phase == "result") S.SelectOnsiteSportMode(shot.Mode);
            S.AimOnsiteSport(shot.Angle + direction * 3);
        }

        private void RefreshSportPractice(OnsitePlayState shot)
        {
            if (!shot.IsBasketball)
            {
                RefreshGolfPractice(shot);
                return;
            }
            int total = CityLifeCatalog.ManualPlayAttempts(S.RunningCityActivity.Duration);
            bool done = S.ManualAttemptsLeft == 0;
            bool flying = shot.Phase == "flight", charging = shot.Phase == "charging", result = shot.Phase == "result";
            int attempt = Mathf.Clamp(shot.Round + (!result ? 1 : 0), 1, total);
            _practiceScore.text = $"第 {attempt} 球 / {total}　 得分 {shot.BasketballPoints}";
            _practiceExit.gameObject.SetActive(!done && !_onsiteBasketballMouseLook);
            _practiceCursorHint.transform.parent.gameObject.SetActive(!done && _onsiteBasketballMouseLook);
            _practiceExit.interactable = S.CanFinishOnsiteSport;
            _practiceDone.gameObject.SetActive(done);
            _practiceCharge.gameObject.SetActive(!done);
            _practiceCharge.interactable = !flying;
            _practiceAction.text = flying ? "球在飞行中" : charging ? "松开投篮" : "按住蓄力";
            _practiceMeter.text = $"力度　{shot.Power:P0}";
            _onsitePower.rectTransform.Anchor(0, 0, (float)shot.Power, 1);
            _practiceFeedback.text = result ? shot.Message : "";
        }
    }
}
