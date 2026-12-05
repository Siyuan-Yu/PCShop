using System;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private Window _amusementWindow;
        internal AmusementRideCamera AmusementPresentation { get; private set; }
        public bool AmusementInputActive => _amusementWindow is { Closed: false };

        private bool TryOpenAmusementRide(CityActivity activity)
        {
            var ride = GameSession.RideAt(activity);
            if (ride == AmusementRide.None) return false;
            var session = S;
            var place = session.CurrentPlace;
            if (AmusementInputActive || place?.Id != activity.VenueId || _ctrl.Cam == null
                || _ctrl.World == null || !_ctrl.World.Places.TryGetValue(place.Id, out var venue)) return true;

            string title = session.CityActivityService(activity).Name;
            int seat = ride is AmusementRide.RollerCoaster or AmusementRide.Carousel ? -1 : 0;
            AmusementRideCamera view = null;
            _amusementWindow = OpenWindow(title, 0, 0, w =>
            {
                bool ring = ride == AmusementRide.RingToss;
                var header = Ui.Panel(w.Content, "RideHeader", Ui.Chrome).rectTransform.Anchor(0, .92f, 1, 1);
                Ui.Label(header, place.Name, 20).rectTransform.Anchor(.025f, 0, .30f, 1);
                Ui.Label(header, title, 28, TextAnchor.MiddleCenter, Ui.ChromeGold).rectTransform.Anchor(.30f, 0, .70f, 1);
                Ui.Label(header, $"{activity.Duration} 分钟", 18, TextAnchor.MiddleRight).rectTransform.Anchor(.70f, 0, .975f, 1);
                header.gameObject.SetActive(!ring);
                if (seat < 0)
                {
                    var card = Ui.Panel(w.Content, "RideSeatChoice", Ui.PanelBg).rectTransform.Anchor(.32f, .39f, .68f, .61f);
                    Ui.VList(card, 12, 18);
                    Line(card, "选一个座位", 24, Ui.Accent);
                    var choices = Ui.Row(card, 52, 8);
                    Ui.Size(Ui.Button(choices, ride == AmusementRide.RollerCoaster ? "坐前排" : "骑木马", () => Sit(0), 18, Ui.ButtonHot), 0, 48, 1);
                    Ui.Size(Ui.Button(choices, ride == AmusementRide.RollerCoaster ? "坐后排" : "坐马车", () => Sit(1), 18, Ui.ButtonSecondary), 0, 48, 1);
                    return;
                }

                if (view == null)
                {
                    view = new AmusementRideCamera(venue, _ctrl.Cam, ride, seat, session,
                        activity.Participants.Select(person => person.PersonId).ToArray());
                    if (!ring) AmusementPresentation = view;
                    PCShopSell.Game.Runtime.SoundFx.Play(PCShopSell.Game.Runtime.Sfx.AmusementBell);
                }
                var viewport = Ui.Rect(w.Content, "RideViewport").Anchor(.023f, .112f, .977f, .91f);
                if (ring) viewport.Fill();
                var stage = Ui.Rect(viewport, "RideCameraImage").Fill();
                var fit = stage.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = 16f / 9f;
                var raw = stage.gameObject.AddComponent<RawImage>();
                raw.raycastTarget = false;
                raw.texture = view.Texture;

                var footer = Ui.Panel(w.Content, "RideControls", Ui.Chrome).rectTransform.Anchor(.05f, .025f, .95f, .10f);
                if (ring) footer.Anchor(.316f, .026f, .695f, .144f);
                Action<float> step = ride == AmusementRide.RingToss
                    ? BuildRingTossControls(w, activity, stage, footer, view)
                    : BuildRideControls(w, activity, ride, footer, view);
                w.RefreshContent = () =>
                {
                    if (S != session || session.CurrentPlace != place || session.RunningCityActivity?.Id != activity.Id) { w.Close(); return; }
                    if (_windows.LastOrDefault() == w && Application.isFocused) step(Mathf.Min(Time.unscaledDeltaTime, .1f));
                };

                void Sit(int selected)
                {
                    seat = selected;
                    w.Rebuild();
                }
            }, closable: false, onClosed: () => { AmusementPresentation = null; view?.Dispose(); _amusementWindow = null; },
                scrollContent: false, showTitleBar: false, fullScreen: true);
            return true;
        }

        private Action<float> BuildRideControls(Window w, CityActivity activity, AmusementRide ride, RectTransform footer, AmusementRideCamera view)
        {
            var session = S;
            bool wheel = ride == AmusementRide.FerrisWheel;
            bool garden = activity.VenueId == CityLifeCatalog.GardenAmusementVenue;
            float duration = wheel ? 24f : ride == AmusementRide.RollerCoaster ? 10f : 8f;
            float elapsed = 0;
            bool talked = false;
            bool reachedTop = false;
            var companion = activity.Participants.FirstOrDefault(p => session.Relation(p.PersonId) >= 5);
            var name = companion == null ? null : session.CityPerson(companion.PersonId)?.Name;
            string key = "petshop:ride-view:" + (wheel ? "wheel" : ride == AmusementRide.RollerCoaster ? "coaster" : "carousel");
            view.SetThirdPerson(PlayerPrefs.GetInt(key, wheel ? 0 : 1) == 1, instant: true);
            const string wheelLookHint = "方向键 / WASD 或按住鼠标右键转头 · V 回正 · C 切换视角";
            const string orbitHint = "方向键 / WASD 或按住鼠标右键环绕 · V 回正 · C 切换视角";
            const string rideHint = "乘坐中… · C 切换视角";
            var hint = Ui.Label(footer, "", 17, color: Ui.ChromeInk);
            hint.resizeTextForBestFit = true;
            hint.resizeTextMinSize = 13;
            hint.resizeTextMaxSize = 17;
            hint.rectTransform.Anchor(.02f, 0, .52f, 1);
            Ui.Label(footer, GameText.Translate("视角"), 16, TextAnchor.MiddleCenter, Ui.ChromeInk)
                .rectTransform.Anchor(.500f, 0, .540f, 1);
            var first = Ui.Button(footer, GameText.Translate("第一视角"), null, 16, Ui.ButtonSecondary);
            var third = Ui.Button(footer, GameText.Translate("第三视角"), null, 16, Ui.ButtonSecondary);
            bool? paintedView = null;
            first.onClick.AddListener(() => SetView(false));
            third.onClick.AddListener(() => SetView(true));
            first.GetComponent<RectTransform>().Anchor(.54f, .15f, .628f, .85f, 0, 0, 3, 0);
            third.GetComponent<RectTransform>().Anchor(.63f, .15f, .72f, .85f);
            void SetView(bool thirdPerson)
            {
                if (view.DateShotActive || view.ThirdPerson == thirdPerson || _windows.LastOrDefault() != w) return;
                view.SetThirdPerson(thirdPerson, instant: !CanAnimateUi);
                PlayerPrefs.SetInt(key, thirdPerson ? 1 : 0);
                PlayerPrefs.Save();
                SyncViews();
            }
            void SyncViews()
            {
                first.interactable = third.interactable = !view.DateShotActive;
                if (paintedView == view.ThirdPerson) return;
                paintedView = view.ThirdPerson;
                Ui.SetButtonFill(first, view.ThirdPerson ? Ui.ButtonSecondary : Ui.ButtonHot);
                Ui.SetButtonFill(third, view.ThirdPerson ? Ui.ButtonHot : Ui.ButtonSecondary);
                Ui.UseCaptionInk(first, Ui.ChromeInk);
                Ui.UseCaptionInk(third, Ui.ChromeInk);
            }
            string ControlHint() => GameText.Translate(view.ThirdPerson ? orbitHint : wheel ? wheelLookHint : rideHint);
            hint.text = ControlHint();
            SyncViews();
            var talk = Ui.Button(footer, name == null ? "" : "听" + name + "说说", () =>
            {
                if (talked || companion == null) return;
                talked = true;
                string id = companion.PersonId;
                bool returningDate = session.FerrisDatePartner(activity) == id && session.HasFerrisDateMemory(id, activity.VenueId);
                string firstLine = returningDate && garden ? "上回在这里数过两座桥。今天我先找到赛道岛了，你看。" : returningDate ? "还记得上次坐到这儿吗？你看，顺着湖岸又能找到我们走来的路。"
                    : garden ? "你看，赛道岛就在我们脚下。平时从岸边看，可分不清两座桥离得有多远。"
                    : "你看左边。那条贴着湖拐过去的路，就是我们刚才走过来的地方。";
                OpenDialogue(id, name, session.CityPersonRole(id), "", null, start: ctx => ctx.Show(firstLine,
                    new TalkOpt { Label = returningDate ? "继续看湖" : "你最常去哪边？", Act = () => ctx.Finish(
                        returningDate ? "好。我们慢慢看。" : session.CityTalk(id, "life") ?? "我喜欢沿湖走到人少的地方，在水边坐一会儿。",
                        "继续看风景") }));
            }, 17, Ui.ButtonHot);
            talk.GetComponent<RectTransform>().Anchor(.74f, .15f, .98f, .85f);
            talk.gameObject.SetActive(false);

            return dt =>
            {
                elapsed = Mathf.Min(duration, elapsed + dt);
                if (Input.GetKeyDown(KeyCode.C)) SetView(!view.ThirdPerson);
                if (wheel || view.ThirdPerson)
                {
                    var keys = DirectionalInput.Held;
                    view.Look(new Vector2(keys.x, -keys.y) * (dt * 48));
                    if (Input.GetMouseButton(1)) view.Look(new Vector2(Input.GetAxisRaw("Mouse X"), -Input.GetAxisRaw("Mouse Y")) * 2.2f);
                    if (Input.GetKeyDown(KeyCode.V)) view.ResetLook();
                }
                float progress = elapsed / duration;
                if (wheel)
                {
                    if (!reachedTop && elapsed >= duration * .5f)
                    {
                        reachedTop = true;
                        string partner = session.FerrisDatePartner(activity);
                        if (partner != null && !session.HasFerrisDateMemory(partner, activity.VenueId)
                            && TryOpenFerrisDate(view, partner, activity))
                        {
                            talked = true;
                            SyncViews();
                            return;
                        }
                    }
                    // Ease away from the platform and keep moving slowly through the highest part of the arc.
                    const float revolution = 2f * Mathf.PI;
                    float eased = Mathf.SmoothStep(0, 1, progress);
                    progress = eased + .90f * Mathf.Sin(revolution * eased) / revolution;
                    bool canTalk = name != null && !talked && Mathf.Abs(progress - .5f) <= .09f;
                    talk.gameObject.SetActive(canTalk);
                    hint.text = canTalk ? name + "：你看那边。　·　" + ControlHint() : ControlHint();
                }
                else if (ride == AmusementRide.RollerCoaster) progress -= .095f * Mathf.Sin(progress * Mathf.PI * 2);
                if (!wheel) hint.text = ControlHint();
                SyncViews();
                view.Render(progress);
                if (elapsed >= duration) CompleteVenueActivityCg(w, activity);
            };
        }

        private Action<float> BuildRingTossControls(Window w, CityActivity activity, RectTransform stage, RectTransform footer, AmusementRideCamera view)
        {
            var session = S;
            float aim = 0, power = 0, meter = 0, flight = 1.3f, launchAim = 0, launchPower = 0;
            bool hit = false;
            var reticle = Ui.Label(stage, "◯", 37, TextAnchor.MiddleCenter, Ui.ChromeGold);
            reticle.raycastTarget = false;
            var card = SportScoreCard(w.Content, activity, "投圈摊");
            var score = Ui.Label(card, "", 22);
            score.rectTransform.Anchor(.045f, 0, .98f, .6f);
            var help = Ui.FlatPanel(w.Content, "RingKeys", Ui.FlatWell).rectTransform.Anchor(.014f, .025f, .285f, .10f);
            Ui.Label(help, "A / D 或左右键　移动落点", 18).rectTransform.Fill(7);
            var status = Ui.Label(footer, "", 18, color: Ui.ChromeInk);
            status.rectTransform.Anchor(.035f, .53f, .55f, .94f);
            var bar = Ui.Panel(footer, "ThrowPower", Ui.ChromeButton).rectTransform.Anchor(.035f, .26f, .56f, .41f);
            var fill = Ui.Panel(bar, "ThrowPowerFill", Ui.ChromeGold).rectTransform;
            var throwers = new[] { "你" }.Concat(activity.Participants.Select(p => session.CityPerson(p.PersonId)?.Name ?? "同行者")).ToArray();
            var button = Ui.Button(footer, "空格 / 点击投圈", Throw, 18, Ui.ButtonHot);
            var buttonLabel = button.GetComponentInChildren<Text>();
            button.GetComponent<RectTransform>().Anchor(.59f, .17f, .976f, .83f);

            void Throw()
            {
                if (flight < 1.3f || _windows.LastOrDefault() != w) return;
                if (GameSession.RingThrows(activity) % throwers.Length == 0)
                {
                    if (session.ThrowParkRing(activity.Id, aim, power) is not bool result) return;
                    launchAim = aim;
                    launchPower = power;
                    hit = result;
                }
                else
                {
                    var result = session.ThrowCompanionParkRing(activity.Id);
                    if (!result.HasValue) return;
                    launchAim = (float)result.Value.Aim;
                    launchPower = (float)result.Value.Power;
                    hit = result.Value.Hit;
                }
                flight = 0;
            }

            return dt =>
            {
                view.Render(0);
                int used = GameSession.RingThrows(activity);
                int turn = used % throwers.Length;
                flight = Mathf.Min(1.3f, flight + dt);
                if (used == GameSession.RingsPerRound && flight >= 1.3f)
                {
                    if (!FinishActivityBeforeShowingSettlement(activity.Id, () => session.FinishManualCityActivity(activity.Id))) return;
                    var frame = CopySportFrame(view.Texture);
                    w.Close();
                    ShowSportReceipt(session, activity, frame, $"命中 {GameSession.RingHits(activity)} / {used}", "");
                    return;
                }
                if (flight >= 1.3f)
                {
                    if (turn == 0)
                    {
                        aim = Mathf.Clamp(aim + DirectionalInput.Horizontal * dt * 1.25f, -.87f, .87f);
                        meter += dt;
                        power = Mathf.PingPong(meter * .85f, 1);
                    }
                    if (Input.GetKeyDown(KeyCode.Space)) Throw();
                }
                bool throwing = flight < 1.3f;
                float t = Mathf.Clamp01(flight / .58f);
                Vector2 end = view.RingViewport(throwing ? launchAim : aim, throwing ? launchPower : .6f);
                Vector2 target = throwing ? Vector2.Lerp(new Vector2(.5f, .14f), end, t) + Vector2.up * (.23f * Mathf.Sin(t * Mathf.PI)) : end;
                reticle.rectTransform.Anchor(target.x, target.y, target.x, target.y, -24, -24, -24, -24);
                reticle.color = throwing && t >= 1 ? (hit ? Ui.ChromeGood : Ui.ChromeWarn) : Ui.ChromeGold;
                fill.Anchor(0, 0, power, 1);
                int circle = Mathf.Clamp(used + (throwing ? 0 : 1), 1, GameSession.RingsPerRound);
                score.text = $"第 {circle} 圈 / {GameSession.RingsPerRound}　{(throwing ? "已中 " + GameSession.RingHits(activity) : "轮到" + throwers[turn])}";
                status.text = throwing ? t < 1 ? "圈在空中…" : hit ? "套中了！" : "这圈没套中。"
                    : turn == 0 ? $"力度　{power:P0}" : "同行者准备中";
                reticle.enabled = throwing || turn == 0;
                bar.gameObject.SetActive(!throwing && turn == 0);
                buttonLabel.text = turn == 0 ? "空格 / 点击投圈" : $"让{throwers[turn]}投";
                button.interactable = !throwing;
            };
        }
    }
}
