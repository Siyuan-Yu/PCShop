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
                    // Reuse the preview camera when choosing the first seat. No ride time elapses here.
                    if (view == null)
                    {
                        view = new AmusementRideCamera(venue, _ctrl.Cam, ride, 0, session,
                            activity.Participants.Select(person => person.PersonId).ToArray());
                        AmusementPresentation = view;
                        view.SetThirdPerson(true, instant: true);
                        view.Render(0);
                    }
                    var preview = Ui.Rect(w.Content, "RideSeatPreview").Fill();
                    header.SetAsLastSibling();
                    var previewFit = preview.gameObject.AddComponent<AspectRatioFitter>();
                    previewFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                    previewFit.aspectRatio = 16f / 9f;
                    var previewImage = preview.gameObject.AddComponent<RawImage>();
                    previewImage.texture = view.Texture;
                    previewImage.raycastTarget = false;
                    var card = Ui.Panel(w.Content, "RideSeatChoice", Ui.PanelBg).rectTransform.Anchor(.29f, .055f, .71f, .055f, 0, 0, 0, -142);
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
                    AmusementPresentation = view;
                    PCShopSell.Game.Runtime.SoundFx.Play(PCShopSell.Game.Runtime.Sfx.AmusementBell);
                }
                var viewport = Ui.Rect(w.Content, "RideViewport").Anchor(.023f, .112f, .977f, .91f);
                if (ring) viewport.Anchor(.01f, .161f, .99f, .988f);
                var stage = Ui.Rect(viewport, "RideCameraImage").Fill();
                var fit = stage.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = 16f / 9f;
                var raw = stage.gameObject.AddComponent<RawImage>();
                raw.raycastTarget = false;
                raw.texture = view.Texture;

                var footer = Ui.Panel(w.Content, "RideControls", Ui.Chrome).rectTransform.Anchor(.05f, .025f, .95f, .10f);
                if (ring) footer.Anchor(.05f, .018f, .95f, .095f);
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
                    if (seat != 0)
                    {
                        view.Dispose();
                        view = null;
                        AmusementPresentation = null;
                    }
                    else SoundFx.Play(Sfx.AmusementBell);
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
            bool fast = false;
            var speed = Ui.Button(footer, GameText.Translate("快进 ×2"), null, 17, Ui.ButtonSecondary);
            speed.name = "RideSpeed";
            speed.GetComponent<RectTransform>().Anchor(.76f, .15f, .98f, .85f);
            var speedCaption = speed.GetComponentInChildren<Text>();
            speed.onClick.AddListener(() =>
            {
                fast = !fast;
                speedCaption.text = GameText.Translate(fast ? "恢复原速" : "快进 ×2");
                Ui.SetButtonFill(speed, fast ? Ui.ButtonHot : Ui.ButtonSecondary);
            });
            var journey = Ui.Panel(footer, "RideProgress", Ui.ChromeGold);
            journey.raycastTarget = false;
            journey.rectTransform.Anchor(0, 1, 0, 1, 0, 0, 0, -4);
            view.Render(0);

            return dt =>
            {
                elapsed = Mathf.Min(duration, elapsed + dt * (fast && !talk.gameObject.activeSelf ? 2 : 1));
                journey.rectTransform.anchorMax = new Vector2(elapsed / duration, 1);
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
                speed.gameObject.SetActive(!canTalk);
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

    }
}
