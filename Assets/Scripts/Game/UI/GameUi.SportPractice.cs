using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private Text _practiceCursorHint, _practiceScore, _practiceFeedback, _practiceMeter, _practiceAction, _practiceWind;
        private Button _practiceExit, _practiceCharge, _practiceDone, _practiceLeft, _practiceRight;
        private Button[] _practiceClubs;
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
            bool football = shot.IsFootballPenalty, basket = shot.IsBasketball, golf = !football && !basket;
            _ctrl.RenderOnsiteScene();
            var view = Ui.Rect(w.Content, "SportCamera").Fill();
            var image = view.gameObject.AddComponent<RawImage>();
            image.texture = _ctrl.OnsiteTexture;
            image.raycastTarget = false;
            if (football) { _footballCourt = view; _footballMouse = Input.mousePosition; }

            var score = SportScoreCard(w.Content, activity, basket ? "自由投篮" : football ? "足球点球" : "高尔夫练习");
            _practiceScore = Ui.Label(score, "", 22, color: Ui.TextColor);
            _practiceScore.rectTransform.Anchor(.045f, 0, .97f, .60f);
            _practiceExit = Ui.Button(w.Content, "提前结算", FinishOnsiteSportAndReturn, 19, Ui.ButtonBg);
            _practiceExit.GetComponent<RectTransform>().Anchor(.886f, .913f, .983f, .974f);
            var hint = Ui.FlatPanel(w.Content, "PracticeKeys", Ui.FlatWell).rectTransform.Anchor(.014f, .026f, .298f, .11f);
            var controls = Ui.Label(hint, basket ? BasketballControlHint(false) : football
                ? "鼠标 / A、D / 左右键　瞄准\n按住按钮或空格蓄力" : "A、D / 左右键　调整方向\n按住按钮或空格蓄力", 16, color: Ui.TextColor);
            controls.rectTransform.Fill(8);
            if (basket)
            {
                var cursor = Ui.Panel(w.Content, "MouseLookHint", Ui.Chrome).rectTransform.Anchor(.856f, .913f, .983f, .974f);
                _practiceCursorHint = Ui.Label(cursor, "Tab　显示鼠标", 18, TextAnchor.MiddleCenter, Ui.ChromeInk);
                _practiceCursorHint.rectTransform.Fill(4);
                _onsiteBasketballControls = controls;
                _onsiteBasketballAimDot = Ui.Label(w.Content, "•", 21, TextAnchor.MiddleCenter, Color.white);
                _onsiteBasketballAimDot.raycastTarget = false;
                _onsiteBasketballAimDot.rectTransform.Anchor(.5f, .5f, .5f, .5f, -14, -14, -14, -14);
            }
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

            if (football || golf)
            {
                void Aim(int direction)
                {
                    if (football) AimFootballStep(direction);
                    else AdjustGolfAim(direction);
                }
                _practiceLeft = Ui.Button(w.Content, "←  方向", () => Aim(-1), 16, Ui.ButtonBg);
                _practiceLeft.GetComponent<RectTransform>().Anchor(.419f, .165f, .497f, .213f);
                _practiceRight = Ui.Button(w.Content, "方向  →", () => Aim(1), 16, Ui.ButtonBg);
                _practiceRight.GetComponent<RectTransform>().Anchor(.505f, .165f, .583f, .213f);
            }
            if (golf)
            {
                var clubs = Ui.FlatPanel(w.Content, "ClubSelection", Ui.FlatWell).rectTransform.Anchor(.014f, .543f, .165f, .813f);
                Ui.Label(clubs, "选择球杆", 19).rectTransform.Anchor(.06f, .80f, .97f, 1);
                _practiceClubs = new Button[GolfClubNames.Length];
                for (int i = 0; i < _practiceClubs.Length; i++)
                {
                    int mode = i;
                    var button = _practiceClubs[i] = Ui.Button(clubs, GolfClubNames[i] + "   " + GolfClubRanges[i] + " m",
                        () => S.SelectOnsiteSportMode(mode), 17, Ui.ButtonBg);
                    button.GetComponent<RectTransform>().Anchor(.045f, .57f - .25f * i, .955f, .78f - .25f * i);
                }
                var wind = Ui.Panel(w.Content, "RangeConditions", Ui.Chrome).rectTransform.Anchor(.014f, .443f, .165f, .528f);
                _practiceWind = Ui.Label(wind, "", 17, color: Ui.ChromeInk);
                _practiceWind.rectTransform.Fill(6);
                if (activity.DefinitionId == "golf")
                {
                    var def = S.CityActivityService(activity);
                    int index = 0;
                    foreach (int topic in ActivityTopicIndices(activity, def))
                    {
                        var talk = Ui.Button(w.Content, def.Choices[topic], () => { if (SelectCityActivityOption(activity, def, topic, "回到练习场")) w.RequestRebuild(); },
                            16, Ui.ButtonBg, !activity.Choices.Contains(topic.ToString()));
                        talk.GetComponent<RectTransform>().Anchor(.014f, .375f - index * .055f, .202f, .427f - index * .055f);
                        index++;
                    }
                }
            }
            RefreshSportPractice(shot);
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
            var activity = S.RunningCityActivity;
            bool basket = shot.IsBasketball, football = shot.IsFootballPenalty, golf = !basket && !football;
            int total = CityLifeCatalog.ManualPlayAttempts(activity.Duration, S.CityActivityService(activity));
            bool done = S.ManualAttemptsLeft == 0;
            bool flying = shot.Phase == "flight", charging = shot.Phase == "charging", result = shot.Phase == "result";
            int attempt = Mathf.Clamp(shot.Round + (!result || football && shot.FootballPreparing ? 1 : 0), 1, total);
            string unit = golf ? "杆" : "球";
            string tally = golf ? GolfClubNames[shot.Mode] : basket ? "得分 " + shot.BasketballPoints : "进球 " + shot.Success;
            _practiceScore.text = $"第 {attempt} {unit} / {total}　 {tally}";
            _practiceExit.gameObject.SetActive(!done && (!basket || !_onsiteBasketballMouseLook));
            if (basket) _practiceCursorHint.transform.parent.gameObject.SetActive(!done && _onsiteBasketballMouseLook);
            _practiceExit.interactable = S.CanFinishOnsiteSport;
            _practiceDone.gameObject.SetActive(done);
            _practiceCharge.gameObject.SetActive(!done);
            _practiceCharge.interactable = !flying && (!football || shot.FootballPreparing);
            _practiceAction.text = flying ? "球在飞行中" : charging ? (basket ? "松开投篮" : football ? "松开射门" : "松开击球") : "按住蓄力";
            _practiceMeter.text = $"力度　{shot.Power:P0}";
            _onsitePower.rectTransform.Anchor(0, 0, (float)shot.Power, 1);
            _practiceFeedback.text = result ? shot.Message : "";
            bool canAim = !flying && !charging && !done && (!football || shot.FootballPreparing);
            if (!basket) _practiceLeft.interactable = _practiceRight.interactable = canAim;
            if (golf)
            {
                _practiceWind.text = $"目标纵深  {shot.TargetZ:0} m\n风偏  {shot.Wind:+0.0;-0.0;0} m";
                for (int i = 0; i < _practiceClubs.Length; i++)
                {
                    _practiceClubs[i].interactable = canAim;
                    Ui.SetButtonFill(_practiceClubs[i], i == shot.Mode ? Ui.ButtonHot : Ui.ButtonBg);
                }
            }
        }
    }
}
