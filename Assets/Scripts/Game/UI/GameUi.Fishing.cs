using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private Window _fishingWindow;
        private FishingWaterGraphic _fishingWater;
        private FishingFightGraphic _fishingTrack;
        private Image _fishingPower, _fishingTension;
        private Image _fishingProgress, _fishingZone;
        private Text _fishingPercent;
        private Text _fishingBuddy;
        private Text _fishingStatus, _fishingReadout, _fishingActionText;
        private RectTransform _fishingBiteHint;
        private Button _fishingAction;
        private bool _fishingPointerHeld, _fishingWasHeld;
        private FishingPhase _fishingRenderedPhase;
        public bool FishingInputActive => _fishingWindow != null && !_fishingWindow.Closed && S.FishingActive;

        private void OpenFishingVenue(Place place, string activityId = null)
        {
            bool here = S.CurrentPlace == place;
            if (here && S.FishingActive) { OpenFishing(); return; }
            if (here) S.PrepareVenueCompanions(place, activityId);

            var sponsor = new VenueSponsorView();
            OpenWindow(place.Name, 1060, 620, w =>
            {
                BuildVenueSponsorHeader(w, place, sponsor);
                if (BuildVenueSponsorPage(w, place, sponsor, w.Content)) return;
                var booking = here ? S.PendingVenueActivity(place, activityId) : null;
                if (!GameSession.IsInteractiveFishingActivity(booking)) booking = null;
                var goods = BuildRosterFrame(w, place, 460, scrollGoods: true, rosterWidth: 165);
                Line(goods, GameText.Translate(booking == null ? "购买抛竿次数" : S.CityActivityService(booking).Name), 24, Ui.Accent);
                if (booking != null)
                {
                    foreach (var companion in booking.Participants)
                        Line(goods, GameText.Translate(S.CityPerson(companion.PersonId)?.Name ?? "同行者")
                            + " · " + CityParticipantText(companion.Phase), 17);
                }
                Para(goods, GameText.Translate("含租杆和 12 份鱼饵。垂钓时游戏时钟暂停，收竿后按已用次数结算时间。"), 17, Ui.Dim);
                var definitions = booking == null
                    ? FishingCatalog.Passes.Select(pass => CityLifeCatalog.Activity(pass.Id)).Where(pass => !pass.EventOnly).ToArray()
                    : new[] { S.CityActivityService(booking) };

                BuildVenuePasses(w, goods, definitions, booking, here, "钓鱼", "FishingPass_", OpenFishing);

                var footer = Ui.Row(w.Content, 46, 10);
                if (!here)
                {
                    Ui.Size(Ui.Button(footer, GameText.Translate("前往钓场"), () => { CloseAllWindows(); _ctrl.GoToPlace(place); },
                        18, Ui.ButtonHot), 0, 46, 1);
                    return;
                }

                int count = FishingCatalog.Fish.Sum(fish => S.Backpack.Food.IngredientCount(fish.Id));
                Ui.Size(Ui.Button(footer, GameText.Format("鱼获回收 · 背包 {0} 条",count), () => OpenFishBuyback(w), 17), 0, 46, 1).name = "FishingBuyback";
                Ui.Size(Ui.Button(footer, GameText.Translate("返回街上"), () => { w.Close(); _ctrl.LeaveCurrentPlace(); }, 17, Ui.ButtonDanger), 180, 46);
            }, scrollContent: false);
        }

        public void OpenFishing()
        {
            if (!S.FishingActive || _fishingWindow != null && !_fishingWindow.Closed) return;
            CloseAllWindows();
            _fishingPointerHeld = _fishingWasHeld = false;
            _fishingWindow = OpenWindow("青湾垂钓", 1920, 1080, BuildFishingWindow, holds: false, closable: false, onClosed: () =>
            { _fishingPointerHeld = _fishingWasHeld = false; S.CloseFishingInterface(); _fishingWindow = null; },
                scrollContent: false, showTitleBar: false);
        }
        private void BuildFishingWindow(Window w)
        {
            var fish = S.CurrentFishing;
            _fishingRenderedPhase = fish?.Phase ?? FishingPhase.Ended;
            w.TimeStatusOverride = GameText.Translate("时间暂停 · 收竿后结算");
            var panel = w.Root.Find("Panel") as RectTransform;
            if (w.Fitter != null) w.Fitter.enabled = false;
            if (panel != null) { panel.localScale = Vector3.one; panel.Fill(); }
            w.Content.GetComponent<VerticalLayoutGroup>().enabled = false;
            w.Content.Fill();
            _fishingWater = null; _fishingTrack = null; _fishingActionText = null; _fishingAction = null;
            _fishingPower = _fishingTension = null;
            _fishingProgress = _fishingZone = null;
            _fishingPercent = null;
            _fishingStatus = _fishingReadout = null;
            _fishingBiteHint = null;
            bool illustrated = BuildLeisureBackdrop(w.Content, "event_fishing_pond_play", fill: false);
            var water = Ui.Rect(w.Content, "FishingPondScene"); water.Fill();
            _fishingWater = water.gameObject.AddComponent<FishingWaterGraphic>(); _fishingWater.raycastTarget = true;
            _fishingWater.Illustrated = illustrated;
            BindFishingHold(water.gameObject);
            _fishingWater.State = fish;
            var header = Ui.FlatPanel(w.Content, "FishingSceneHeader", Ui.FlatWindow);
            header.rectTransform.Anchor(0, 1, 0, 1, 22, -101, -348, 20);
            Ui.Label(header.transform, GameText.Translate("青湾垂钓场"), 21, color: Ui.Accent)
                .rectTransform.Anchor(0, .47f, 1, 1, 18, 0, 14, 6);
            Ui.Label(header.transform, GameText.Format("剩余 {0} 竿   ·   鱼获 {1} 条   ·   时间暂停", S.ManualAttemptsLeft, fish?.Catches ?? 0), 16, color: Ui.Dim)
                .rectTransform.Anchor(0, 0, 1, .47f, 18, 7, 10, 0);
            var companions = S.FishingCompanions;
            _fishingWater.OtherAnglers = companions.Length;
            if (fish?.Phase == FishingPhase.Waiting && fish.Casts > 0 && companions.Length > 0)
            {
                _fishingWater.CatchIcons = new RectTransform[companions.Length];
                for (int i=0; i<companions.Length; i++)
                {
                    var catchAt = S.FriendCatchAt(companions[i],fish.Casts-1);
                    if (catchAt == null) continue;
                    _fishingWater.Hooked |= 1 << i;
                    var icon = FillItemPortrait(water, catchAt.Id);
                    icon.sizeDelta = new Vector2(68,68);
                    icon.anchoredPosition = Vector2.zero;
                    icon.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
                    icon.gameObject.SetActive(false);
                    _fishingWater.CatchIcons[i] = icon;
                }
            }
            _fishingBuddy = null;
            if (companions.Length > 0)
            {
                var card = Ui.FlatPanel(w.Content, "FishRivals", Ui.FlatWindow).rectTransform;
                card.Anchor(.02f, 1, .02f, 1, 0, -153, -(152 + 180 * companions.Length), 105);
                var roster = Ui.Row(card, 40, 6).Anchor(0, 0, 1, 1, 10, 4, 10, 4);
                if (fish != null && fish.Phase is not (FishingPhase.Ended or FishingPhase.Landed) && (fish.Phase != FishingPhase.Ready || S.ManualAttemptsLeft > 0))
                {
                    var speech = Ui.FlatPanel(w.Content, "DockTalk",Ui.FlatWindow).rectTransform;
                    speech.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
                    speech.Anchor(.5f,1,.5f,1,-220,-154,-220,112);
                    _fishingBuddy = Ui.Label(speech,"",17,TextAnchor.MiddleCenter,Ui.Accent);
                    _fishingBuddy.rectTransform.Fill(4);
                    int turn = fish.Phase == FishingPhase.Ready ? fish.Casts : Math.Max(0,fish.Casts-1);
                    string lead = fish.Spotter != null && fish.Phase == FishingPhase.Fighting ? fish.Spotter : companions[turn % companions.Length];
                    _fishingBuddy.text = S.CityPerson(lead).Name + "   " + (S.DockRole(lead) switch
                    {
                        "reel" => "线绷太紧我会帮你松一次。",
                        "watch" => "我盯水纹，蓝线标出鱼下一步往哪游。",
                        "net" => "快跑鱼时我帮你兜一下，竿可得握住。",
                        _ => "我要甩到远处去。看谁钓的鱼大！"
                    });
                }
                var mine = FishingCatalog.Get(fish?.BiggestFishId);
                Ui.Size(Ui.Label(roster, mine == null ? "比鱼重  ·  你 —" : $"你 {mine.Kg:0.##} 千克", 16, color: Ui.Accent), 122, 38);
                foreach (string person in companions)
                {
                    PortraitThumb(roster, person, 34, null);
                    // The score changes after the float bites, never before the companion reels in.
                    int pending = fish?.Phase is FishingPhase.Waiting or FishingPhase.Casting ? 1 : 0;
                    var rival = S.FriendCatch(person, (fish?.Casts ?? 0) - pending);
                    string weight = rival == null ? "—" : $"{rival.Kg:0.##} 千克";
                    Ui.Size(Ui.Label(roster, $"{S.CityPerson(person)?.Name} {weight}", 16, color: Ui.Accent), 136, 38);
                }
            }
            if (fish?.Phase == FishingPhase.Ready && S.ManualAttemptsLeft > 0 && S.RunningCityActivity is CityActivity outing)
            {
                var wanted = S.FishNeededForOrders().GroupBy(x => x.Id).Select(g => g.First()).ToArray();
                if (wanted.Length > 0)
                {
                    var note = Ui.FlatPanel(w.Content, "KitchenFish", Ui.FlatWindow).rectTransform;
                    note.Anchor(.5f, 1, .5f, 1, -188, -70, -188, 20);
                    var row = Ui.Row(note, 40, 6).Anchor(0, 0, 1, 1, 12, 5, 12, 5);
                    Ui.Size(Ui.Label(row, GameText.Translate("店里缺"), 16, color: Ui.Accent), 58, 40);
                    var target = wanted[0];
                    ItemPortrait(row, target.Id, 36);
                    string cast = target.Habitat switch { 0 => "轻抛", 1 => "半力", _ => "远投" };
                    string tactic = string.Join(" · ", GameText.Translate(FishingCatalog.Spots[target.Habitat]),
                        GameText.Translate(FishingCatalog.Baits[target.Bait]), GameText.Translate(cast));
                    Ui.Size(Ui.Label(row, GameText.Translate(target.Name) + "   " + tactic, 16), 0, 40, 1);
                    if (wanted.Length > 1) Ui.Size(Ui.Label(row, "+" + (wanted.Length - 1), 14), 26, 40);
                }
                var service = S.CityActivityService(outing);
                var topics = ActivityTopicIndices(outing, service);
                var talks = Ui.Rect(w.Content, "FishingConversation").Anchor(.025f, .64f, .27f, .82f);
                Ui.VList(talks, 6, 0);
                BuildRelationshipOutingButton(talks, outing, w.RequestRebuild, "继续钓鱼");
                if (topics.Length > 0)
                {
                    foreach (int topic in topics)
                    {
                        bool unused = !outing.Choices.Contains(topic.ToString()) && (outing.DefinitionId != "social_60" || fish.Style == 0);
                        Ui.Size(Ui.Button(talks, GameText.Dialogue(service.Choices[topic]), () =>
                        {
                            if (SelectCityActivityOption(outing, service, topic, "继续钓鱼")) w.RequestRebuild();
                        }, 17, Ui.ButtonBg, unused), -1, 40);
                    }
                }
            }
            void FinishFishing()
            {
                if (S.FishingActive && S.RunningCityActivity is CityActivity activity)
                    FinishVenueActivity(w, activity, () => S.CancelCityActivity(activity.Id, true));
                else w.Close();
            }
            if (!S.FishingActive || fish.Phase == FishingPhase.Ready && S.ManualAttemptsLeft > 0)
                Ui.Button(w.Content, GameText.Translate(S.FishingActive ? "收竿并结算" : "完成"), FinishFishing, 17, Ui.ButtonSecondary)
                    .GetComponent<RectTransform>().Anchor(1, 1, 1, 1, -202, -68, 22, 20);
            if (S.FishingActive && fish.Phase == FishingPhase.Landed)
            {
                BuildFishingCatchResult(w, fish);
                return;
            }
            if (S.FishingActive && fish.Phase is FishingPhase.Casting or FishingPhase.Waiting)
            {
                var wait = Ui.FlatPanel(w.Content, "WatchFloat", Ui.FlatWindow);
                wait.raycastTarget = false;
                wait.rectTransform.Anchor(.5f, 0, .5f, 0, -193, 35, -193, -89);
                Ui.Label(wait.transform, GameText.Translate(fish.Phase == FishingPhase.Casting ? "浮漂即将落水" : "看着浮漂，鱼咬钩时提竿"),
                    17, TextAnchor.MiddleCenter, Ui.TextColor).rectTransform.Fill(8);
                return;
            }

            if (S.FishingActive && fish.Phase == FishingPhase.Bite)
            {
                var hint = Ui.FlatPanel(w.Content, "BiteAtFloat", Ui.SelectionSurface, Ui.SelectionEdge);
                hint.raycastTarget = false;
                _fishingBiteHint = hint.rectTransform;
                Ui.Label(hint.transform, GameText.Translate("咬钩了！"), 22, TextAnchor.MiddleCenter, Ui.Accent).rectTransform.Fill(6);
                var bite = Ui.FlatPanel(w.Content, "LiftRod", Ui.FlatWindow).rectTransform.Anchor(.5f, 0, .5f, 0, -210, 34, -210, -116);
                _fishingReadout = Ui.Label(bite, "", 18, color: Ui.Accent);
                _fishingReadout.rectTransform.Anchor(.05f, .1f, .55f, .90f);
                _fishingAction = Ui.Button(bite, GameText.Translate("提竿"), null, 18, Ui.ButtonHot);
                _fishingAction.GetComponent<RectTransform>().Anchor(.58f, .19f, .96f, .81f);
                BindFishingHold(_fishingAction.gameObject);
                RefreshFishingGraphics();
                return;
            }

            if (S.FishingActive && fish.Phase == FishingPhase.Ready && S.ManualAttemptsLeft == 0)
            {
                var summary = Ui.FlatPanel(w.Content, "FishingSummary", Ui.FlatWindow).rectTransform;
                summary.Anchor(.5f, 0, .5f, 0, -348, 24, -348, -120);
                Ui.Label(summary, GameText.Format("本场结束  ·  钓获 {0} 条", fish.Catches), 18, color: Ui.Accent)
                    .rectTransform.Anchor(0, .5f, 1, 1, 18, 0, 206, 8);
                Ui.Label(summary, GameText.Render(fish.Message, fish.MessageCopy), 16, color: Ui.TextColor)
                    .rectTransform.Anchor(0, 0, 1, .5f, 18, 8, 206, 0);
                Ui.Button(summary, GameText.Translate("收竿并结算"), FinishFishing, 18, Ui.ButtonHot)
                    .GetComponent<RectTransform>().Anchor(1, .5f, 1, .5f, -191, -25, 17, -25);
                return;
            }
            bool fighting = fish?.Phase == FishingPhase.Fighting;
            var rail = Ui.FlatPanel(w.Content, "FishingControls", Ui.FlatWindow);
            float width = fighting ? 596 : 888;
            rail.rectTransform.Anchor(.5f, 0, .5f, 0, -width / 2, 24, -width / 2, fighting ? -149 : -171);
            _fishingStatus = Ui.Label(rail.transform, "", 17, TextAnchor.MiddleLeft, Ui.TextColor);
            _fishingReadout = Ui.Label(rail.transform, "", 16, color: Ui.Dim);
            if (!S.FishingActive)
            {
                _fishingReadout.rectTransform.Fill(18);
                _fishingReadout.text = fish == null ? GameText.Translate("本场垂钓已结束。") : GameText.Render(fish.Message, fish.MessageCopy);
                return;
            }
            if (fighting)
            {
                BuildFishingFightPanel(w.Content, rail.rectTransform);
            }
            else
            {
                _fishingStatus.rectTransform.Anchor(0, 1, .40f, 1, 20, -43, 0, 9);
                _fishingReadout.rectTransform.Anchor(.40f, 1, 1, 1, 0, -43, 18, 9);
                _fishingReadout.alignment = TextAnchor.MiddleRight;
            }
            if (fish.Phase == FishingPhase.Ready && S.ManualAttemptsLeft > 0)
            {
                var baits = Ui.Row(rail.transform, 42, 8);
                baits.Anchor(0, 0, 1, 0, 17, 51, 377, -96);
                for (int i = 0; i < 3; i++)
                {
                    int index = i;
                    var dock = Ui.Button(w.Content, GameText.Translate(FishingCatalog.Spots[i]), () => { S.SelectFishingSpot(index); w.Rebuild(); }, 17,
                        Ui.SelectedButton(fish.Spot == i));
                    float dockX = _fishingWater.DockCenter(i);
                    dock.GetComponent<RectTransform>().Anchor(dockX, .215f, dockX, .215f, -78, -21, -78, -21);
                    var dockHit = Ui.Rect(w.Content, "DockHitArea" + i);
                    dockHit.Anchor(dockX - .052f, .242f, dockX + .052f, .38f);
                    var hitImage = dockHit.gameObject.AddComponent<Image>(); hitImage.color = Color.clear;
                    var hitButton = dockHit.gameObject.AddComponent<Button>(); hitButton.targetGraphic = hitImage;
                    hitButton.onClick.AddListener(() => { if (S.SelectFishingSpot(index)) w.Rebuild(); });
                    var bait = Ui.Size(Ui.Button(baits, GameText.Translate(FishingCatalog.Baits[i]) + " ×" + fish.Baits[i], () => { S.SelectFishingBait(index); w.Rebuild(); }, 17,
                        Ui.SelectedButton(fish.Bait == i)), -1, 36, 1);
                    ItemButtonPortrait(bait, i == 0 ? "fishing:dough" : i == 1 ? "fishing:worm" : "fishing:lure", 28);
                }
            }
            if (fish.Phase is FishingPhase.Ready or FishingPhase.Charging)
            {
                var meter = Ui.Rect(rail.transform, "CastMeter").Anchor(0, 0, 1, 0, 20, 12, 217, -42);
                Ui.Label(meter, GameText.Translate("甩竿力度"), 16, color: Ui.Dim).rectTransform.Anchor(0, 0, 0, 1, 0, 0, -94, 0);
                Ui.Meter(meter, "Power", Ui.ButtonHot, out _fishingPower).Anchor(0, .5f, 1, .5f, 95, -6, 0, -6);
            }
            {
                var action = Ui.Button(rail.transform, "", null, 18, Ui.ButtonHot);
                _fishingAction = action;
                action.GetComponent<RectTransform>().Anchor(1, .5f, 1, .5f, -191, -25, 17, -25);
                _fishingActionText = action.GetComponentInChildren<Text>();
                BindFishingHold(action.gameObject);
            }
            if (fish.Phase == FishingPhase.Ready && S.ManualAttemptsLeft > 0)
            {
                int selected = fish.Bait;
                Ui.Button(rail.transform, GameText.Format("补饵 +5 · ¥{0:N0}", new[] { 100, 200, 500 }[selected]), () => { S.BuyFishingBait(selected); w.Rebuild(); }, 16)
                    .GetComponent<RectTransform>().Anchor(1, 0, 1, 0, -367, 51, 207, -96);
            }
            RefreshFishingGraphics();
        }

        private void BuildFishingCatchResult(Window w, FishingState state)
        {
            var fish = FishingCatalog.Get(state.PendingFishId);
            var shade = Ui.Panel(w.Content, "FishingCatchBackdrop", Ui.WorldShade);
            shade.rectTransform.Fill();
            var result = Ui.FlatPanel(shade.transform, "FishingCatchResult", Ui.FlatWindow).rectTransform;
            var companions = S.FishingCompanions;
            float margin = .32f - .048f * companions.Length;
            result.Anchor(margin, .5f, 1-margin, .5f);
            Ui.VList(result, 10, 22);
            result.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            const int portraitSize = 208;
            var summary = Ui.Row(result, fish == null ? 92 : portraitSize, 18);
            if (fish != null) ItemPortrait(summary, fish.Id, portraitSize);
            var details = Ui.Size(Ui.Rect(summary, "FishingCatchDetails"), 0, -1, 1);
            Ui.VList(details, 4, 0).childAlignment = TextAnchor.MiddleLeft;
            void Caption(string text, int font, int height, Color color)
                => Ui.Size(Ui.Label(details, text, font, TextAnchor.MiddleLeft, color), -1, height);
            Caption(GameText.Translate("本次鱼获"), 16, 23, Ui.Dim);
            Caption(GameText.Translate(fish?.Name ?? "鱼已上岸"), 24, 34, Ui.Accent);
            if (fish != null)
            {
                Caption(GameText.Format("{0} · {1:0.##} 千克", GameText.Translate(fish.Rarity), fish.Kg), 17, 25, Ui.TextColor);
                Caption(GameText.Format("回收价 {0}", Money.FromYuan(fish.SalePrice)), 17, 25, Ui.TextColor);
            }

            foreach (var id in companions)
            {
                var other = S.FriendCatchAt(id, state.Casts - 1);
                var card = Ui.Size(Ui.Rect(summary,"TodayCatch"), 155, -1);
                if (other != null)
                {
                    var catchArt = FillItemPortrait(card, other.Id).Anchor(0,.26f,1,1);
                    UiFx.Pop(catchArt,.15f,.36f);
                }
                Ui.Label(card, S.CityPerson(id)?.Name ?? id, 17, TextAnchor.MiddleCenter, Ui.Accent)
                    .rectTransform.Anchor(0,.13f,1,.26f);
                Ui.Label(card, other == null ? GameText.Translate("这竿没钓到") :
                    GameText.Format("{0} · {1:0.##} 千克", GameText.Translate(other.Name), other.Kg),
                    16,TextAnchor.MiddleCenter,Ui.Dim).rectTransform.Anchor(0,0,1,.13f);
            }
            var actions = Ui.Row(result, 48, 12);
            bool canKeep = fish != null && fish.Kg <= S.FreeKg + 1e-9;
            Ui.Size(Ui.Button(actions, GameText.Translate(fish != null && S.FishNeededForOrders().Any(x => x.Id == fish.Id) ? "带走 · 店里需要" : "带走 · 放入背包"), () => { if (S.KeepCaughtFish()) w.Rebuild(); }, 17,
                Ui.ButtonHot, canKeep).Tip(GameText.Translate(canKeep ? "放进背包食材。" : "背包负重不足。")), 0, 48, 1);
            Ui.Size(Ui.Button(actions, GameText.Translate("放生 · 心情 +1"), () => { if (S.ReleaseCaughtFish()) w.Rebuild(); }, 17), 0, 48, 1);
            if (companions.Length == 0) return;
            var gifts = Ui.Row(result, 42, 8);
            foreach (string id in companions)
            {
                bool received = S.ReceivedFishRecently(id);
                string label = GameText.Format(received ? "{0}已收过礼物" : "送给 {0}", GameText.Translate(S.CityPerson(id)?.Name ?? id));
                Ui.Size(Ui.Button(gifts, label, () => { if (S.GiveCaughtFish(id)) w.Rebuild(); }, 17, Ui.ButtonBg, !received), 0, 42, 1);
            }
        }
        private void BuildFishingFightPanel(RectTransform scene, RectTransform rail)
        {
            // 与浮漂相邻，左右侧的钓位都不遮住鱼竿。收线过程中固定位置。
            var anchor = _fishingWater.BobberPosition;
            float x = Mathf.Clamp(anchor.x + .105f, .15f, .89f);
            float y = Mathf.Clamp(anchor.y, .47f, .64f);
            var card = Ui.FlatPanel(scene, "FishControl", Ui.FlatWindow).rectTransform;
            card.Anchor(x, y, x, y, -61, -171, -61, -171);
            Ui.Label(card, GameText.Translate("鱼位"), 16, TextAnchor.MiddleCenter, Ui.TextColor)
                .rectTransform.Anchor(0, 1, 0, 1, 10, -36, -68, 6);
            Ui.Label(card, GameText.Translate("张力"), 16, TextAnchor.MiddleCenter, Ui.TextColor)
                .rectTransform.Anchor(1, 1, 1, 1, -49, -36, 7, 6);
            var lane = Ui.Meter(card, "ReelZone", Ui.Good, out _fishingZone).Anchor(0, 0, 0, 1, 12, 14, -66, 42);
            Ui.Meter(card, "LineTension", Ui.ButtonHot, out _fishingTension).Anchor(1, 0, 1, 1, -35, 14, 21, 42);
            _fishingTrack = Ui.Rect(lane, "FishMarker").Fill().gameObject.AddComponent<FishingFightGraphic>();
            foreach (var graphic in card.GetComponentsInChildren<Graphic>()) graphic.raycastTarget = false;
            _fishingStatus.rectTransform.Anchor(0, 1, 1, 1, 19, -40, 198, 8);
            _fishingReadout.rectTransform.Anchor(0, 0, 1, 0, 19, 8, 194, -42);
            Ui.Label(rail, GameText.Translate("收鱼进度"), 16, color: Ui.Dim).rectTransform.Anchor(0, .5f, 0, .5f, 19, -15, -109, -15);
            Ui.Meter(rail, "CatchProgress", Ui.Good, out _fishingProgress).Anchor(0, .5f, 1, .5f, 110, -6, 267, -6);
            _fishingPercent = Ui.Label(rail, "", 16, TextAnchor.MiddleRight, Ui.TextColor);
            _fishingPercent.rectTransform.Anchor(1, .5f, 1, .5f, -262, -16, 207, -16);
        }

        private void BindFishingHold(GameObject target)
        {
            var input = target.AddComponent<FishingHoldInput>();
            input.ReleaseOnDisable = false;
            input.Held = value => _fishingPointerHeld = value;
        }

        private void UpdateFishingInteraction(float dt)
        {
            if (_fishingWindow == null || _fishingWindow.Closed)
            {
                if (S.FishingActive && !AnyModalOpen && !MainMenuOpen) OpenFishing();
                return;
            }
            if (!S.FishingActive)
            {
                if (_fishingRenderedPhase != FishingPhase.Ended) _fishingWindow.Rebuild();
                return;
            }
            // 按下必须来自水面或操作键。换阶段时旧控件会消失，松手由窗口继续检测。
            if (!Application.isFocused || !Input.GetMouseButton(0)) _fishingPointerHeld = false;
            if (_windows.LastOrDefault() != _fishingWindow)
            {
                _fishingPointerHeld = false;
                return;
            }
            var previousPhase = S.CurrentFishing.Phase;
            bool held = Application.isFocused && (_fishingPointerHeld || Input.GetKey(KeyCode.Space));
            if (held && !_fishingWasHeld)
            {
                if (S.CurrentFishing.Phase == FishingPhase.Ready) S.BeginFishingCast();
                else if (S.CurrentFishing.Phase == FishingPhase.Bite) S.HookFishingFish();
            }
            if (!held && _fishingWasHeld && S.CurrentFishing.Phase == FishingPhase.Charging) S.ReleaseFishingCast();
            _fishingWasHeld = held; S.AdvanceFishingInteraction(dt, held);
            // Keep the pressed pointer target alive throughout charging.
            var phase = S.CurrentFishing.Phase;
            if (phase != previousPhase)
            {
                if (phase == FishingPhase.Casting) SoundFx.Play(Sfx.FishingCast);
                else if (phase == FishingPhase.Waiting) SoundFx.Play(Sfx.FloatSplash);
                else if (phase == FishingPhase.Bite) SoundFx.Play(Sfx.FishBite);
                else if (phase == FishingPhase.Fighting) SoundFx.Play(Sfx.Reel);
                else if (phase == FishingPhase.Landed) SoundFx.Play(Sfx.FishCatch);
                else if (phase == FishingPhase.Ready && previousPhase is FishingPhase.Bite or FishingPhase.Fighting)
                    SoundFx.Play(Sfx.FishEscape);
            }
            if (phase != _fishingRenderedPhase && !(phase == FishingPhase.Charging && _fishingRenderedPhase == FishingPhase.Ready)) _fishingWindow.Rebuild();
            RefreshFishingGraphics();
        }
        private void RefreshFishingGraphics()
        {
            var f = S.CurrentFishing;
            if (f == null) return;
            if (_fishingBuddy != null && f.Phase == FishingPhase.Fighting && f.LastHelper != null)
            {
                bool helping = f.HelpUntil > f.FightSeconds;
                _fishingBuddy.color = helping ? Ui.Good : Ui.Accent;
                _fishingBuddy.text = S.CityPerson(f.LastHelper).Name + (S.DockRole(f.LastHelper) == "net"
                    ? helping ? "   兜住了！跟紧它！" : "   这下得靠你了，稳住。"
                    : helping ? "   我松开线轮了！慢点收。" : "   线轮调好了，盯着竿尖。");
            }
            if (_fishingWater != null) { _fishingWater.State = f; _fishingWater.UpdateCatchIcons(); _fishingWater.SetVerticesDirty(); }
            if (_fishingBiteHint != null && _fishingWater != null)
            {
                Vector2 p = _fishingWater.BobberPosition;
                _fishingBiteHint.Anchor(p.x - .063f, p.y + .039f, p.x + .063f, p.y + .090f);
                _fishingReadout.text = GameText.Format("还剩 {0:0.0} 秒", Math.Max(0, FishingState.BiteWindowSeconds - f.PhaseSeconds));
                return;
            }
            if (_fishingStatus == null) return;
            _fishingStatus.text = GameText.Translate(f.Phase switch
            {
                FishingPhase.Ready => "选钓位和鱼饵，按住空格或水面甩竿",
                FishingPhase.Charging => "正在蓄力",
                FishingPhase.Fighting => f.LineTension >= .65 ? "鱼线绷紧了，松手！"
                    : Math.Abs(f.FishPosition - f.ControlPosition) <= S.FishingControlSize / 2 ? "跟住了，保持在绿区"
                    : f.FishPosition > f.ControlPosition ? "鱼在上方，按住让绿区上移" : "鱼在下方，松手让绿区下沉",
                FishingPhase.Ended => "收竿休息，下次再来。",
                _ => ""
            });
            if (_fishingTrack != null)
            {
                _fishingTrack.State = f;
                _fishingTrack.SetVerticesDirty();
                float half = (float)S.FishingControlSize / 2;
                float center = Mathf.Clamp((float)f.ControlPosition, half, 1 - half);
                _fishingZone.rectTransform.Anchor(0, center - half, 1, center + half, 2, 0, 2, 0);
                _fishingProgress.rectTransform.Anchor(0, 0, Mathf.Clamp01((float)f.CatchProgress), 1);
                _fishingPercent.text = GameText.Format("{0:0}%", f.CatchProgress * 100);
                _fishingTension.rectTransform.Anchor(0, 0, 1, Mathf.Clamp01((float)f.LineTension));
                _fishingTension.color = f.LineTension >= .65 ? Ui.Warn : Ui.ButtonHot;
                _fishingStatus.color = f.LineTension >= .65 ? Ui.Warn : Ui.TextColor;
            }
            if (_fishingPower != null) _fishingPower.rectTransform.Anchor(0, 0, Mathf.Clamp01((float)f.CastPower), 1);
            if (_fishingReadout != null) _fishingReadout.text = f.Phase switch
            {
                FishingPhase.Charging => GameText.Format("力度 {0:P0} · 预计落点 {1:0.0} 米", f.CastPower, 4 + 26 * f.CastPower),
                FishingPhase.Fighting => GameText.Translate(f.LineTension >= .65 ? "松开放线，张力就会下降" : FishingCatalog.Get(f.PendingFishId)?.BehaviorHint),
                FishingPhase.Ready when S.FishingCastBlocker is string blocker => GameText.Translate(blocker),
                FishingPhase.Ready when f.Message?.StartsWith("本次包含", StringComparison.Ordinal) == true =>
                    GameText.Format("{0}  ·  {1}", GameText.Translate(FishingCatalog.Spots[f.Spot]), GameText.Translate(FishingCatalog.Baits[f.Bait])),
                _ => GameText.Render(f.Message, f.MessageCopy)
            };
            if (_fishingAction != null) _fishingAction.interactable = f.Phase == FishingPhase.Ready
                ? S.FishingCastBlocker == null : f.Phase != FishingPhase.Waiting && f.Phase != FishingPhase.Casting;
            if (_fishingActionText != null) _fishingActionText.text = GameText.Translate(f.Phase == FishingPhase.Ready ? "按住甩竿"
                : f.Phase == FishingPhase.Charging ? "松手甩出" : f.Phase == FishingPhase.Bite ? "提竿！"
                : f.Phase == FishingPhase.Fighting ? (_fishingWasHeld ? "松手放线" : "按住收线") : "等鱼咬钩…");
        }
        private void OpenFishBuyback(Window venue)
        {
            bool showAll = false;
            OpenWindow("鱼获回收", 760, 560, w =>
            {
                var tabs = Ui.Row(w.Content, 40);
                void Select(bool all) { showAll = all; w.ResetScrollOnRebuild = true; w.Rebuild(); }
                Ui.Size(Ui.Button(tabs, GameText.Translate("背包鱼获"), () => Select(false), 17, Ui.SelectedButton(!(showAll))), -1, 40, 1);
                Ui.Size(Ui.Button(tabs, GameText.Translate("全部鱼种"), () => Select(true), 17, Ui.SelectedButton(showAll)), -1, 40, 1);
                var list = Ui.Scroll(w.Content, 410);
                bool hasFish = false;
                foreach (var fish in FishingCatalog.Fish)
                {
                    int count = S.Backpack.Food.IngredientCount(fish.Id);
                    if (!showAll && count == 0) continue;
                    hasFish = true;
                    var row = Ui.Row(list, 60, 10);
                    ItemPortrait(row, fish.Id, 50);
                    string info = showAll
                        ? GameText.Format("{0} · {1} · 偏好{2} · {3}", GameText.Translate(fish.Rarity), GameText.Translate(new[] { "近岸", "中水", "远水" }[fish.Habitat]),
                            GameText.Translate(FishingCatalog.Baits[fish.Bait]), GameText.Translate(fish.MovementName))
                        : GameText.Format("{0:0.##} 千克/条 · 背包 {1} 条", fish.Kg, count);
                    Ui.Size(ProductText(row, $"<b>{GameText.Translate(fish.Name)}</b>\n<size=15>{info}</size>", 18), -1, -1, 1);
                    string price = GameText.Format("{0}／条", Money.FromYuan(fish.SalePrice));
                    Ui.Size(Ui.Label(row, price, 17, TextAnchor.MiddleRight, Ui.Good), 118);
                    if (count > 0)
                        Ui.Size(Ui.Button(row, GameText.Translate("卖出 1 条"), () =>
                        {
                            if (!S.SellFishingCatch(fish.Id, 1)) return;
                            venue.RequestRebuild();
                            w.Rebuild();
                        }, 16, Ui.ButtonBg), 108, 36);
                }
                if (!hasFish) Line(list, GameText.Translate("背包里还没有鱼获。"), 17, Ui.Dim);
            }, scrollContent: false);
        }
    }
    public sealed class FishingHoldInput : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public Action<bool> Held;
        public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Held?.Invoke(true); }
        public void OnPointerUp(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Held?.Invoke(false); }
        public bool ReleaseOnDisable = true;
        private void OnDisable() { if (ReleaseOnDisable) Held?.Invoke(false); }
    }
}
