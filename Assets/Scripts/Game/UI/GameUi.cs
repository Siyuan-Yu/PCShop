using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.Trade;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    /// <summary>模态窗口：打开时暂停时间（Hold），关闭时恢复。内容通过 builder 重建。</summary>
    public sealed class Window
    {
        public RectTransform Root;
        public RectTransform Content;
        public Text TitleText;
        public Text TimeStatusText;
        internal RectTransform TitleExtras;
        internal string DefaultTitleSource, DefaultTitleShown;
        internal Text AvailableCashText;
        internal Text AvailableCashLabel;
        internal Money? ShownAvailableCash;
        internal Button CloseButton;
        internal string TimeStatusOverride;
        internal Action RefreshContent;
        internal Action<float> AnimateContent;
        // 工作台固定外壳只构建一次，刷新时仅替换侧栏与当前页。
        internal Action RebuildContent;
        public Action<Window> Builder;
        public Action OnClosed;
        public bool Holds;
        public bool LiveConversation;
        public float LiveInterval = 1f;
        public Func<string> LiveKey;
        internal string LiveStamp;
        internal float LiveRefreshAt;
        public bool Closed;
        public bool Closable = true;
        internal bool RebuildPending;
        private bool _rebuildAfterQuantityEdit, _quantityOnly;
        internal Action RefreshQuantityContent;
        internal bool ResetScrollOnRebuild;
        internal WindowFit Fitter;
        internal bool FitContent;
        internal RectTransform DialogIllustration;
        internal GameUi Owner;
        internal bool OpeningMealSystem;
        internal bool WindowSound;
        internal Button[] DialogueKeys;
        internal Button DialoguePreviousPage, DialogueNextPage;
        internal Image DialogueGradient;
        // Owned by the loading coroutine, not by session/menu window cleanup.
        internal bool PreserveDuringTransition;

        public void Rebuild()
        {
            if (Closed) return;
            _rebuildAfterQuantityEdit = false;
            RebuildPending = false;
            _quantityOnly = false;
            RefreshQuantityContent = null;
            if (RebuildContent != null) { RebuildContent(); return; }
            RefreshContent = null;
            DialogIllustration = null;
            var scrolled = Ui.SaveScroll(Root);
            Ui.Clear(Content);
            Builder?.Invoke(this);
            if (!Closed && FitContent) GameUi.FitWindowToContent(this);
            Ui.RestoreScroll(Root, Root, scrolled);
            // 刚点了标签页：新页内容快速淡入，而不是硬切。
            if (UiFx.RecentTab && !Closed) UiFx.Stagger(Content, 8, .018f, .14f);
            if (ResetScrollOnRebuild)
            {
                ResetScrollOnRebuild = false;
                Canvas.ForceUpdateCanvases();
                foreach (var scroll in Root.GetComponentsInChildren<ScrollRect>())
                {
                    scroll.StopMovement();
                    scroll.verticalNormalizedPosition = 1;
                }
            }
        }

        internal void RefreshTitleLanguage()
        {
            if (TitleText == null) return;
            TitleText.font = Ui.Font;
            if (TitleText.text != DefaultTitleShown) return;
            DefaultTitleShown = GameText.Translate(DefaultTitleSource);
            TitleText.text = DefaultTitleShown;
        }

        public void Close() => Owner.CloseWindow(this);
        // InputField ends editing during pointer selection. Defer reconstruction so
        // the same click can still reach its original action button.
        public void RequestRebuild()
        {
            _quantityOnly = false;
            RebuildPending = true;
        }

        internal void ApplyPendingRebuild()
        {
            if (!_quantityOnly || RefreshQuantityContent == null) { Rebuild(); return; }
            RebuildPending = false;
            _quantityOnly = false;
            _rebuildAfterQuantityEdit = false;
            RefreshQuantityContent();
        }

        internal void RequestQuantityRebuild(bool waitForPointer)
        {
            _rebuildAfterQuantityEdit |= waitForPointer;
            if (!RebuildPending) _quantityOnly = RefreshQuantityContent != null;
            RebuildPending = true;
        }

        internal bool CanApplyPendingRebuild(bool pointerBusy)
        {
            if (ListScrollbar.PressedInside(Root)) return false;
            if (_quantityOnly && RefreshQuantityContent != null && !_rebuildAfterQuantityEdit) return true;
            // A full refresh must leave the active control alive through the click or edit.
            return !pointerBusy && !HasFocusedInput() && !ChoiceDropdown.OpenInside(Root);
        }

        internal bool HasFocusedInput()
        {
            var selected = EventSystem.current?.currentSelectedGameObject;
            return selected != null && selected.TryGetComponent<InputField>(out var field)
                && field.isFocused && field.transform.IsChildOf(Root);
        }
    }

    public sealed partial class GameUi
    {
        private readonly GameController _ctrl;
        private readonly Canvas _labelCanvas;
        private readonly Canvas _hudCanvas;
        private readonly CanvasGroup _expoHudGate;
        private readonly Canvas _dockCanvas;
        private readonly Canvas _modalCanvas;
        private readonly Canvas _toastCanvas;
        private readonly Canvas _invitationCanvas;
        private readonly List<Window> _windows = new List<Window>();
        private readonly List<(Text label, string message, RectTransform illustration, float until)> _toasts = new();
        private readonly Dictionary<string, (RectTransform rt, Text text, Button button, Outline textEdge)> _labels =
            new Dictionary<string, (RectTransform, Text, Button, Outline)>();
        private sealed class QueueLabel
        {
            public RectTransform Rect;
            public Text Caption;
            public Button Button;
            public int CustomerId;
            public (string ItemName, Money? Charge) Quote;
        }

        private readonly List<QueueLabel> _queueLabels = new();
        private RectTransform _toastList;
        private readonly Vector3[] _toastQuestCorners=new Vector3[4];

        private Button _storageWarning;
        private Text _noticeCountText;
        private const KeyCode NoticeHotkey = KeyCode.N;
        private int _unreadNotices;
        private Text _dateText, _timeWeatherText, _cashText, _placeText, _hintText, _chaseText;
        private readonly List<(Button b, VehicleKind kind)> _vehicleButtons = new List<(Button, VehicleKind)>();
        private float _slowTimer;
        private int _slowHudPhase;
        private float _uiTime;
        private float _hudRefreshTimer;

        private GameSession S => _ctrl.Session;

        public bool AnyModalOpen => _windows.Count > 0;

        /// <summary>冒烟 / 调试：刷新所有打开的窗口。</summary>
        public void RebuildWindows()
        {
            foreach (Window w in _windows.ToArray()) w.Rebuild();
        }

        /// <summary>鼠标是否在 UI 上（这时不处理场景点击）。</summary>
        public static bool PointerOverUi => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        private readonly List<RaycastResult> _cameraDragHits = new List<RaycastResult>();

        /// <summary>场景浮标可以左键操作，也允许从其上开始拖动镜头。</summary>
        internal bool BlocksCameraDrag(Vector2 screenPosition)
        {
            var events = EventSystem.current;
            if (events == null) return false;
            events.RaycastAll(new PointerEventData(events) { position = screenPosition }, _cameraDragHits);
            bool blocked = false;
            foreach (var hit in _cameraDragHits)
            {
                if (hit.module is not GraphicRaycaster || hit.gameObject == null
                    || hit.gameObject.transform.IsChildOf(_labelCanvas.transform)) continue;
                blocked = true;
                break;
            }
            _cameraDragHits.Clear();
            return blocked;
        }

        public GameUi(GameController ctrl)
        {
            _ctrl = ctrl;
            Ui.EnsureEventSystem();
            _labelCanvas = Ui.CreateCanvas("UI_Labels", 0);
            _hudCanvas = Ui.CreateCanvas("UI_Hud", 10);
            _expoHudGate=_hudCanvas.gameObject.AddComponent<CanvasGroup>();
            _dockCanvas = Ui.CreateCanvas("UI_Dock", 20);
            _modalCanvas = Ui.CreateCanvas("UI_Modal", 30);

            _toastCanvas = Ui.CreateCanvas("UI_Toast", 25);
            _invitationCanvas = Ui.CreateCanvas("UI_Invitation", 27);
            BuildHud();
            BuildOpeningMealGuide();
            BuildToasts();
            BuildTip();
        }

        public IEnumerable<Canvas> Canvases => new[] { _labelCanvas, _hudCanvas, _dockCanvas, _modalCanvas, _toastCanvas, _invitationCanvas, _tipCanvas, _tutorialCanvas };

        // ---------- 每帧 ----------

        private static readonly Unity.Profiling.ProfilerMarker UpdateLabelsMarker = new Unity.Profiling.ProfilerMarker("PCShop.UI.UpdateLabels");
        private static readonly Unity.Profiling.ProfilerMarker UpdateHudMarker = new Unity.Profiling.ProfilerMarker("PCShop.UI.UpdateHud");
        private static readonly Unity.Profiling.ProfilerMarker UpdateDistrictPersonMarkersMarker = new Unity.Profiling.ProfilerMarker("PCShop.UI.UpdateDistrictPersonMarkers");
        private static readonly Unity.Profiling.ProfilerMarker UpdateInteractMarkerMarker = new Unity.Profiling.ProfilerMarker("PCShop.UI.UpdateInteractMarker");
        private static readonly Unity.Profiling.ProfilerMarker UpdateTipMarker = new Unity.Profiling.ProfilerMarker("PCShop.UI.UpdateTip");
        private static readonly Unity.Profiling.ProfilerMarker UpdateQuestTrackerMarker = new Unity.Profiling.ProfilerMarker("PCShop.UI.UpdateQuestTracker");
        private static readonly Unity.Profiling.ProfilerMarker RefreshShortcutMenusMarker = new Unity.Profiling.ProfilerMarker("PCShop.UI.RefreshShortcutMenus");
        private static readonly Unity.Profiling.ProfilerMarker UpdateUpcomingScheduleHudMarker = new Unity.Profiling.ProfilerMarker("PCShop.UI.UpdateUpcomingScheduleHud");
        private static readonly Unity.Profiling.ProfilerMarker RefreshWorkbenchAccessMarker = new Unity.Profiling.ProfilerMarker("PCShop.UI.RefreshWorkbenchAccess");
        private static readonly Unity.Profiling.ProfilerMarker UpdateCityLifeHudMarker = new Unity.Profiling.ProfilerMarker("PCShop.UI.UpdateCityLifeHud");

        public void Update(float dt)
        {
            if (S == null) return;
            FitHudLayout();
            if (S.IsTimeAdvancing) { RefreshTimeAdvance(); return; }
            bool acceptsInput = !Application.isPlaying || Application.isFocused || Application.isBatchMode;
            if (acceptsInput) UpdateFishingInteraction(dt);
            UpdateOnsitePlay(dt);
            UpdateBarRoom();
            MaybeResumeLeisure();
            PresentPendingDateScene();
            EnsureQuarterlyExpoWindow();
            bool expoOpen = ExpoHudOpen;
            _expoHudGate.interactable = _expoHudGate.blocksRaycasts = !expoOpen;
            _expoHudGate.alpha = expoOpen ? 0 : 1;
            _dockCanvas.enabled = !expoOpen;
            _labelCanvas.enabled = !expoOpen && !_ctrl.PetFocusActive;
            RefreshShopDockVisibility();
            CheckPromotionReceipt();
            RefreshHomeDockVisibility();
            using (UpdateUpcomingScheduleHudMarker.Auto()) UpdateUpcomingScheduleHud();
            UpdateLoanReminderHud();
            PositionRightHudCards();
            using (RefreshWorkbenchAccessMarker.Auto()) RefreshWorkbenchAccess();
            ApplyHudFunctionLayout();
            var selectedControl = EventSystem.current?.currentSelectedGameObject;
            var selectedInput = selectedControl != null ? selectedControl.GetComponent<InputField>() : null;
            if (acceptsInput && Input.GetKeyDown(KeyCode.Tab) && !S.RequiredTutorialPaused && !AnyModalOpen && !_ctrl.Placing
                && (selectedInput == null || !selectedInput.isFocused)
                && !FishingInputActive && !OnsiteInputActive && !MainMenuOpen)
                ToggleHudFunctions();
            if (!acceptsInput || S.ScooterTutorialPaused) HoldRepeat.CancelActiveHold();
            else HoldRepeat.AdvanceActiveHold(Time.unscaledDeltaTime);
            bool pointerBusy = Input.GetMouseButton(0) || Input.GetMouseButtonUp(0);
            foreach (var window in _windows.ToArray())
            {
                RefreshWindowHeader(window);
                window.RefreshContent?.Invoke();
                window.AnimateContent?.Invoke(acceptsInput ? dt : 0f);
                if (window.LiveConversation && Time.unscaledTime >= window.LiveRefreshAt)
                {
                    window.LiveRefreshAt = Time.unscaledTime + window.LiveInterval;
                    string stamp = window.LiveKey?.Invoke();
                    if (stamp != window.LiveStamp) { window.LiveStamp = stamp; window.RequestRebuild(); }
                }
                if (window.RebuildPending && window.CanApplyPendingRebuild(pointerBusy))
                    window.ApplyPendingRebuild();
            }
            UpdateAutoExpoChoices();
            UpdateDisplayPreview();
            _slowTimer -= dt;
            bool refreshSlowHud = _slowTimer <= 0;
            int slowPhase = _slowHudPhase;
            if (refreshSlowHud)
            {
                // 每项仍约 0.4 秒刷新一次，错开四组，避免同一帧集中重排所有 HUD。
                _slowTimer = 0.1f;
                _slowHudPhase = (_slowHudPhase + 1) % 4;
                if (slowPhase == 0) { UpdateEmployeeWellbeingWidgets(); UpdateGovernanceWindows(); }
                if (slowPhase == 1 && !MainMenuOpen && !S.IsWorking) using (UpdateQuestTrackerMarker.Auto()) UpdateQuestTracker();
            }
            UpdateOpeningMealGuide();
            UpdateFirstUseGuide();
            bool tutorialPaused = S.RequiredTutorialPaused;
            if (!tutorialPaused) CheckCookTasting();
            if (MainMenuOpen) return;
            if (refreshSlowHud && slowPhase == 0 && !tutorialPaused) TryShowCompanyHandover();
            if (!tutorialPaused && !QuestAnnouncementOpen && !_ctrl.Placing)
            {
                ShowDeferredPlacementAnnouncement();
                ShowPendingCommunityIntroCall();
                UpdateEventBatch();
                ShowPendingPropertyContractPopup();
                ShowPendingScheduledPropertyPopup();
                ShowPendingStockMarketPopup();
                if (refreshSlowHud && slowPhase == 0) CheckVenueSponsorSettlement();
            }
            RefreshOpeningKindChoice();
            UpdateWorkScreen();
            if (S.IsWorking) return;
            if (!tutorialPaused)
            {
                CheckNegativeCashBankReminder();
                using (PCShopSell.Core.Common.RuntimePerformanceProbe.Measure("UI.CheckCustomerEventFeedback")) CheckCustomerEventFeedback();
                using (PCShopSell.Core.Common.RuntimePerformanceProbe.Measure("UI.CheckEconomicReport")) CheckEconomicReport();
            }
            _uiTime += dt;
            UpdateTradingSlip();
            _hudRefreshTimer -= dt;
            if (_hudRefreshTimer <= 0 || dt <= 0) { _hudRefreshTimer = .1f; using (UpdateHudMarker.Auto()) UpdateHud(); }
            UpdateHudCashMotion();
            if (dt <= 0) _labelContentAt = 0;
            using (UpdateCityLifeHudMarker.Auto()) UpdateCityLifeHud(dt);
            using (UpdateLabelsMarker.Auto()) UpdateLabels();
            UpdatePlayerMarker();
            using (UpdateDistrictPersonMarkersMarker.Auto()) UpdateDistrictPersonMarkers();
            UpdatePlacementStatus();
            UpdateEditHud();
            UpdateQueueLabels();
            using (UpdateInteractMarkerMarker.Auto()) UpdateInteractMarker();
            UpdateToasts();
            using (UpdateTipMarker.Auto()) UpdateTip(dt);
            if (refreshSlowHud)
            {
                if (slowPhase == 2) { using (RefreshShortcutMenusMarker.Auto()) RefreshShortcutMenus(); UpdateVehicleButtons(); }
                if (slowPhase == 3 && !pointerBusy)
                {
                    using (PCShopSell.Core.Common.RuntimePerformanceProbe.Measure("UI.RefreshDocks"))
                    { RefreshDock(); RefreshHomeDock(); }
                }
            }
            RefreshToastPlacement();
        }

        partial void UpdateEventBatch();

        // ---------- HUD ----------

        private void BuildHud()
        {
            Transform root = _hudCanvas.transform;
            _hudTopLayout = Ui.Rect(root, "HudTopLayout");
            _hudTopLayout.anchorMin = _hudTopLayout.anchorMax = new Vector2(.5f, 1);
            _hudTopLayout.pivot = new Vector2(.5f, 1);
            _hudTopLayout.anchoredPosition = Vector2.zero;
            _hudTopLayout.sizeDelta = new Vector2(HudTopLayoutWidth, HudTopInset + HudTopBarHeight + HudFunctionGap + HudFunctionHeight);

            var top = Ui.Panel(_hudTopLayout, "TopBar", Ui.Chrome).rectTransform;
            top.Anchor(0, 1, 1, 1, HudSideInset, -HudTopInset - HudTopBarHeight, HudSideInset, HudTopInset);
            var row = BuildHudStatusRow(top, "Row");
            var statusRow = BuildHudStatusRow(top, "HudStatusRow");

            AddCheatButton(row);
            var weatherButton = Ui.Size(Ui.Button(row, "", OpenCityClimate, 17, Ui.HudTile), HudDateWidth, flexWidth: 1);
            var weatherIcon = Ui.Artwork(weatherButton.transform, UiIcon.Weather);
            if (weatherIcon != null) Ui.UseCaptionIcon(weatherButton, weatherIcon);
            PlaceHudTileIcon(weatherIcon);
            weatherButton.GetComponentInChildren<Text>().gameObject.SetActive(false);
            _dateText = HudTileText(weatherButton.transform, "", Ui.SecondaryTextSize, Ui.Dim, upper: true);
            _timeWeatherText = HudTileText(weatherButton.transform, "", 18, Ui.TextColor, upper: false);
            _weatherIcon = weatherIcon;
            weatherButton.Tip(()=>"点击查看天气预报与穿衣建议\n"+S.Clock.Today+" "+Ui.WeekdayName(S.Clock.Today.Weekday)+"\n"+S.CityWeatherForecast);
            var cashButton = Ui.Size(Ui.Button(row, "", OpenLedger, 17, Ui.HudTile), HudCashWidth, flexWidth: 1);
            cashButton.name = "HudCash";
            var cashIcon = Ui.Artwork(cashButton.transform, UiIcon.Cash);
            if (cashIcon != null) Ui.UseCaptionIcon(cashButton, cashIcon);
            PlaceHudTileIcon(cashIcon);
            cashButton.GetComponentInChildren<Text>().gameObject.SetActive(false);
            var cashCaption = HudTileText(cashButton.transform, GameText.Translate("可用现金"), Ui.SecondaryTextSize, Ui.Dim, upper: true);
            _cashText = HudTileText(cashButton.transform, "", 23, Ui.Accent, upper: false);
            _cashText.name = "HudCashAmount";
            _cashText.fontStyle = FontStyle.Bold;
            _cashText.resizeTextForBestFit = true;
            _cashText.resizeTextMinSize = 18;
            _cashText.resizeTextMaxSize = 23;
            _cashText.horizontalOverflow = HorizontalWrapMode.Wrap;
            BuildHudCashDelta(cashButton.transform, cashCaption);
            cashButton.Tip(() => S == null ? null : GameText.Format("可用现金 {0}", GameText.Amount(S.Ledger.Balance))
                + "\n<b>总收支账本</b>：点击查看每天、每周、每月的全部收支和逐笔明细。\n资金紧张时可缩减经营、处置资产或打工继续，不会因现金为负自动清档。");

            BuildHudTimeControls(row);
            float primaryWidth = HudRowPreferredWidth(row);
            row.Anchor(0, 0, 0, 1, 0, 4, -primaryWidth, 4);
            statusRow.Anchor(0, 0, 1, 1, primaryWidth, 4, 0, 4);

            BuildHudLocation(statusRow);
            BuildHudPlayerStats(statusRow);
            BuildHudSystemControls(statusRow);
            BuildHudShortcuts(_hudTopLayout);

            Image bottom = Ui.Panel(root, "BottomBar", Ui.Chrome);
            _travelBar = bottom.gameObject;
            bottom.rectTransform.Anchor(0, 0, 1, 0, 12, 8, 12, -HudTravelTop);
            RectTransform brow = Ui.Rect(bottom.transform, "Row").Fill();
            _hudTravelRow = brow;
            var bh = brow.gameObject.AddComponent<HorizontalLayoutGroup>();
            bh.padding = new RectOffset(9, 9, 5, 5);
            bh.spacing = 6;
            bh.childControlWidth = true;
            bh.childControlHeight = true;
            bh.childForceExpandWidth = false;
            bh.childForceExpandHeight = false;
            bh.childAlignment = TextAnchor.MiddleLeft;
            var travelLabel = Ui.Size(Ui.Label(brow, GameText.Translate("出行"), 18), 66, HudTravelButtonHeight);
            _hudPanelCaptions.Add(travelLabel, "出行");
            foreach (var vehicle in Vehicles.All.Where(v=>v.Kind!=VehicleKind.Van))
            {
                var kind = vehicle.Kind;
                string mode = kind == VehicleKind.Car ? "开车" : vehicle.Name;
                var button = Ui.Size(Ui.Button(brow, GameText.Translate(mode), () =>
                {
                    if (!S.SetVehicle(kind)) return;
                    if (kind == VehicleKind.EBike && S.Flags.Remove(GameSession.ScooterGuidePending))
                    {
                        S.Flags.Add(GameSession.ScooterGuideCompleted);
                        UpdateQuestTracker();
                    }
                    UpdateVehicleButtons();
                    RefreshHudBackpackLoad();
                }, HudActionCaptionSize, Ui.HudTile, interactable: S?.CanUse(kind) ?? !vehicle.Purchasable), 102, HudTravelButtonHeight);
                button.name = "TravelMode_" + kind;
                TravelButtonArtwork(button, kind switch
                {
                    VehicleKind.Walk => UiIcon.Walk,
                    VehicleKind.Taxi => UiIcon.Taxi,
                    VehicleKind.EBike => UiIcon.EBike,
                    VehicleKind.Tricycle => UiIcon.Tricycle,
                    _ => UiIcon.Car
                });
                var caption = button.GetComponentInChildren<Text>();
                caption.horizontalOverflow = HorizontalWrapMode.Wrap;
                caption.resizeTextForBestFit = true;
                caption.resizeTextMinSize = 13;
                caption.resizeTextMaxSize = HudActionCaptionSize;
                _hudPanelCaptions.Add(caption, mode);
                button.Tip(() => GameText.Dialogue(S.BarVehicleBlocker(kind)) ?? VehicleTip(S.CommuteVehicle(kind)));
                _vehicleButtons.Add((button, kind));
            }
            var separation = Ui.Size(Ui.Rect(brow, "TravelDivider"), 40, 34);
            var divider = Ui.Panel(separation, "Divider", Ui.ChromeEdge);
            divider.raycastTarget = false;
            divider.rectTransform.Anchor(.5f, 0, .5f, 1, -.5f, 0, -.5f, 0);
            var shortcutLabel = Ui.Size(Ui.Label(brow, GameText.Translate("快捷前往"), 17), 92, HudTravelButtonHeight);
            _hudPanelCaptions.Add(shortcutLabel, "快捷前往");
            BuildShortcutButton(brow, SleepShortcutLabel, SleepShortcut);
            BuildShortcutButton(brow, "我的店", OwnedShopShortcut);
            BuildShortcutButton(brow, "批发", WholesaleShortcut);
            BuildShortcutButton(brow, "中介", AgencyShortcut);
            BuildShortcutButton(brow, "选择目的地", CustomShortcut);
            RefreshShortcutMenus();

            Ui.Size(Ui.Rect(brow, "TravelBarSpace"), 0, -1, 1);
            var truck = Ui.Size(Ui.Button(brow, GameText.Translate("叫货车"), OpenTruckWindow, HudActionCaptionSize, Ui.ButtonHot), 110, HudTravelButtonHeight);
            TravelButtonArtwork(truck, UiIcon.Truck);
            var truckCaption = truck.GetComponentInChildren<Text>();
            truckCaption.horizontalOverflow = HorizontalWrapMode.Wrap;
            truckCaption.resizeTextForBestFit = true;
            truckCaption.resizeTextMinSize = 13;
            truckCaption.resizeTextMaxSize = HudActionCaptionSize;
            _hudPanelCaptions.Add(truckCaption, "叫货车");
            truck.Tip(() => GameText.Translate("打开货车装货单，选货物和目的地；手机通讯录里的入口也保留。"));
            BuildCityLifeHud();
            BuildShopDockToggle(root);
            BuildHomeDockToggle(root);

            Image hint = Ui.Panel(root, "HintStrip", Ui.Chrome);
            _worldHintStrip = hint.gameObject;
            _hintStrip = hint;
            hint.rectTransform.pivot = Vector2.zero;
            hint.rectTransform.Anchor(0, 0, 0, 0, 16, HudTravelTop + 7, -500, -HudTravelTop - 51);
            hint.raycastTarget = false;
            _hintText = Ui.Label(hint.transform, "", 16, TextAnchor.MiddleLeft, Ui.TextColor);
            _hintText.rectTransform.Anchor(0, 0, 1, 1, 16, 9, 16, 6);

            _storageWarning = Ui.Button(root, "", () => { if (S.InPlayerShop) OpenShopLockerWindow(); else OpenStorageWindow(); }, 16, Ui.Warn);
            ((RectTransform)_storageWarning.transform).Anchor(0.33f, 1, 0.67f, 1, 0, -108, 0, 72);
            _storageWarning.gameObject.SetActive(false);
            BuildQuestTracker(root);
            BuildUpcomingScheduleHud(root);
            BuildLoanReminderHud(root);
            BuildSleepBanner(root);
            BuildHungerBanner(root);

            _chaseText = Ui.Notice(root, "交警在追你！快跑或躲进店里！", 27);
            ((RectTransform)_chaseText.transform.parent).Anchor(.35f, 1, .65f, 1, 0, -130, 0, 75);
            _chaseText.transform.parent.gameObject.SetActive(false);
            FitHudLayout();
            ApplyHudFunctionLayout();
        }

        /// <summary>编辑器里才有的作弊工具按钮（打包时整段不编译）。</summary>
        partial void AddCheatButton(Transform row);

        private void UpdateHud()
        {
            TryShowAnnualCompanyMeeting();
            if (S.PendingChampionship is SportSeason champion && !AnyModalOpen && !MainMenuOpen && !S.IsGameOver &&
                !S.IsTimeAdvancing && !S.IsWorking && !S.Racing && !S.FiveAsideInProgress && !S.RequiredTutorialPaused && S.PendingEvent == null)
                MaybePlayChampionship(champion);
            if (S.HasPendingHonorFurniture && !AnyModalOpen && !MainMenuOpen && !S.IsGameOver && !S.IsTimeAdvancing && !S.IsWorking && !S.Racing
                && !S.FiveAsideInProgress && !S.CityActivityExclusive && !S.RequiredTutorialPaused && !_ctrl.Placing && S.PendingEvent == null)
                ShowHonorFurnitureAwards();
            GameTimestamp now = S.Clock.Now;
            var noticeBadge = _noticeCountText.transform.parent.gameObject;
            int unread = Math.Max(_unreadNotices, S.OpeningStockReportUnread ? 1 : 0);
            if (noticeBadge.activeSelf != (unread > 0)) noticeBadge.SetActive(unread > 0);
            _noticeCountText.text = Math.Min(99, unread).ToString();
            UpdateSleepBanner();
            if (_brandButton.gameObject.activeSelf != S.BrandManagementUnlocked)
                _brandButton.gameObject.SetActive(S.BrandManagementUnlocked);
            _stockMarketButton.interactable = S.HasSmartphone;
            if (_racingButton != null) _racingButton.interactable = S.RacingUnlocked;
            _footballButton.interactable = S.FootballUnlocked;
            RefreshHudBackpackLoad();
            string weekday = GameText.Translate(Ui.WeekdayName(now.Date.Weekday));
            _dateText.text = (S.IsCityLifeTest ? GameText.Translate("测试") + " " : "")
                + GameText.Format("{0}年{1}/{2} {3}", now.Date.Year, now.Date.Month, now.Date.Day, weekday);
            var season = GameText.Translate(CityWeather.Season(now.TotalMinutes));
            var skies = GameText.Translate(S.CityIsRaining ? "小雨" : "晴");
            string weather = GameText.Format("{0} · {1} · {2:0}℃", season, skies, S.CityAirTemperature);
            _timeWeatherText.text = $"<b>{Ui.Hm(now.MinuteOfDay)}</b>  {Ui.SecondaryText(weather)}";
            TintWeatherIconByDaylight(now.MinuteOfDay);
            RefreshHudTimeControls();

            PlayerStats p = S.Player;
            UpdateHungerBanner(p.Hunger);
            RefreshHudPlayerStats(p);

            string where;
            if (S.Trip != null)
            {
                Place target = S.City.PlaceAtNode(S.Trip.TargetNode);
                where = GameText.Format("{0}前往 {1}", GameText.Translate(S.CurrentVehicle.Name),
                    target != null ? LocalizedPlaceTitle(target.Id) : GameText.Translate("路口"));
            }
            else if (S.CurrentPlace != null) where = GameText.Format("在 {0}", LocalizedPlaceTitle(S.CurrentPlace.Id));
            else where = GameText.Translate("在街上");
            string shopName = S.MyShopCount > 1 ? S.ShopTitle(S.CurrentShop, GameText.Render) : GameText.Translate("店");
            bool shopOpen = S.HasShop && S.IsPlaceOpen(S.PlayerShopPlace);
            bool finishing = S.HasShop && !shopOpen && S.ShopFinishingService(S.CurrentShop);
            _placeText.text = where;
            _hudShopState.text = !S.HasShop ? GameText.Translate("还没有店铺")
                : GameText.Format("{0}：{1}", shopName, GameText.Translate(shopOpen ? "营业中" : finishing ? "打烊收尾" : "关门"));
            if (S.HasShop && !S.InPlayerShop && !S.BarBuzzed)
            {
                if (S.MyShopCount > 1)
                    _hudShopState.text = GameText.Format("{0}/{1} 家营业 · 今日销售 {2}", S.MyShops.Count(x => x.Sim.IsOpen),
                        S.MyShopCount, PCShopSell.Core.Common.Money.FromCents(S.MyShops.Sum(x => x.Sim.TodaySales.Cents)));
                else if (S.PlayerShop.TodaySales.IsPositive)
                    _hudShopState.text += GameText.Format(" · 今日销售 {0}", S.PlayerShop.TodaySales);
            }
            if (S.BarBuzzed) _hudShopState.text += " · " + GameText.Translate("微醺");
            _hudShopState.color = shopOpen ? Ui.ChromeGood : S.HasShop && !finishing ? Ui.ChromeWarn : Ui.ChromeGold;

            bool warnStorage = S.HasTempHere && S.TempMinutesLeftHere <= 1440 && !S.IsGameOver && !AnyModalOpen && !_ctrl.Placing;
            _storageWarning.gameObject.SetActive(warnStorage);
            if (warnStorage) _storageWarning.GetComponentInChildren<Text>().text = GameText.Translate(S.TempDueHere
                ? "临时存放已到期 · 点击清理（可稍后处理）" : "临时存放不足1天 · 点击整理");

            if (_hintBaseDay < -1000000) _hintBaseDay = S.Clock.Today.TotalDays;
            bool early = S.Clock.Today.TotalDays - _hintBaseDay < 2;
            if (S.IsGameOver) _hintText.text = GameText.Format("游戏结束：{0}", GameText.Translate(S.GameOverReason));
            else if (_ctrl.Placing) _hintText.text = GameText.Translate(_ctrl.PlacingShop
                ? "左键放置 · R 旋转 · X 收纳 · Esc 取消 · Q/E 转视角 · V 复位"
                : "左键选位置 · 侧栏确认 · R 旋转 · X 收回 · Esc 取消 · Q/E 转视角 · V 复位");
            else if (_ctrl.InInterior) _hintText.text = early ? GameText.Translate("WASD 移动 · 靠近人物或设施按 F 交互 · 门口按 F 离店") : "";
            else if (_ctrl.InPachinkoRoom) _hintText.text = GameText.Translate("WASD / 方向键走动 · F 与店员交谈、使用机台或离店");
            else if (_ctrl.InBarRoom) _hintText.text = _ctrl.BarPlayerSeated ? ""
                : GameText.Translate("WASD / 方向键走动 · 靠近吧台空座按 F 坐下");
            else if (S.CurrentPlace?.Model == "office_tower") _hintText.text = GameText.Translate("WASD 走动 · 左侧前台按 F 办理 · 门口按 F 离开");
            else if (S.Trip != null) _hintText.text = GameText.Format("快捷前往中，约 {0} 分钟 · 按 WASD 随时接管", S.Trip.EstimateRemainingMinutes(S.Time.SecondsPerMinuteAt1x));
            else if (S.NearbyCommunityBox>=0)
                _hintText.text = $"<color=#DDC18B>{GameText.Format("按 F 调查{0}，取回这一份图页", GameText.Translate(GameSession.CommunityBoxName(S.NearbyCommunityBox)))}</color>";
            else if (S.NearbyPlace is Place residence && residence.Kind == PlaceKind.Home)
                _hintText.text = $"<color=#DDC18B>{GameText.Format(S.CanSleepAt(residence) ? "按 F 回家 · {0}" : "按 F 查看住户 · {0}", LocalizedPlaceTitle(residence.Id))}</color>";
            else if (S.NearbyPlace is Place shopfront && S.ShopfrontEntryBlocker(shopfront) != null)
                _hintText.text = $"<color=#DDC18B>{GameText.Format("按 F 查看铺位 · {0}", LocalizedPlaceTitle(shopfront.Id))}</color>";
            else if (S.NearbyPlace is Place nearby)
                _hintText.text = S.ClosedReason(nearby) is string closed
                    ? $"<color=#9C4634>{GameText.Translate(closed)}</color>"
                    : $"<color=#DDC18B>{GameText.Format(nearby.Business == GameSession.PhoneBusiness ? "按 F 打开 {0}" : "按 F 进入 {0}", LocalizedPlaceTitle(nearby.Id))}</color>";
            else if (_ctrl.InVisit)
                _hintText.text = _ctrl.VisitRoom?.NearbyLabel is string visitHint
                    ? GameText.Format("按 F：{0}", GameText.Translate(visitHint))
                    : !early ? "" : GameText.Translate(S.CanSleepAt(S.CurrentPlace) ? "WASD 在屋里走动 · 走近床或房门按 F" : "WASD 在屋里走动 · 走近住户或房门按 F");
            else if (_ctrl.InHome) _hintText.text = _ctrl.HomeRoom.NearbyId != null
                ? $"<color=#DDC18B>{GameText.Format("按 F：{0}", GameText.Translate(_ctrl.HomeRoom.NearbyLabel))}</color>"
                : early ? GameText.Translate("WASD 在屋里走动 · 靠近家具按 F 交互 · 摆放家具请打开右侧住处面板") : "";
            else if (S.CurrentPlace != null) _hintText.text = early ? GameText.Translate("按 WASD 离开 · 空格暂停") : "";
            else _hintText.text = early ? GameText.Translate("WASD 移动 · F 进入 · 空格暂停 · 右键拖动 / 滚轮缩放") : "";
            RefreshWorldHintVisibility();

            _chaseText.transform.parent.gameObject.SetActive(S.Police.AnyChasing && S.CurrentPlace == null);
        }

        private void RefreshWorldHintVisibility()
        {
            bool invitationShowsRoute = !_ctrl.Placing && _invitationCanvas.enabled && _cityActivityHud.gameObject.activeInHierarchy
                && S.Trip != null && S.CityIntent is { Cancelled: false, ActivityId: not null } intent && intent.ActivityId == _cityHudActivityId;
            bool show = !invitationShowsRoute && !string.IsNullOrEmpty(_hintText.text);
            _hintStrip.enabled = show;
            _hintText.enabled = show;
            if (show && _lastHintWidthText != _hintText.text)
            {
                _lastHintWidthText = _hintText.text;
                float width = Mathf.Clamp(_hintText.preferredWidth + 42, 120, 1040);
                var strip = _hintStrip.rectTransform;
                strip.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                strip.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(44, _hintText.preferredHeight + 20));
            }
        }


        private static void TravelButtonArtwork(Button button, UiIcon key)
        {
            Ui.UseCaptionWeight(button, FontStyle.Normal);
            var icon = Ui.Artwork(button.transform, key);
            if (icon == null) return;
            Ui.UseCaptionIcon(button, icon);
            icon.rectTransform.Anchor(0, .5f, 0, .5f, 8, -15, -38, -15);
            var caption = button.GetComponentInChildren<Text>();
            caption.alignment = TextAnchor.MiddleLeft;
            caption.horizontalOverflow = HorizontalWrapMode.Overflow;
            caption.rectTransform.Anchor(0, 0, 1, 1, 41, 6, 4, 6);
        }

        private void UpdateVehicleButtons()
        {
            foreach (var (b, kind) in _vehicleButtons)
            {
                b.interactable = S.CanUse(kind);
                bool active = S.Vehicle == kind;
                Ui.SetButtonFill(b, active ? Ui.ButtonHot : Ui.HudTile, amberSelected: active);
            }
        }

        // ---------- 地点名牌 ----------

        private const int StreetLabelSize = 18;
        private const int StreetLabelHeight = 36;
        private static string StreetClosedStatus => "\n" + Ui.SecondaryText(GameText.Translate("关门"), Ui.ChromeWarn);
        private bool _streetLabelsVisible = true;
        private float _labelContentAt;
        private (StreetWorldBuilder World, int PlaceCount, Matrix4x4 View, Matrix4x4 Projection,
            Rect Viewport, Matrix4x4 CanvasTransform, Rect CanvasRect) _streetLabelProjection;

        private void UpdateLabels()
        {
            Camera cam = _ctrl.Cam;
            bool show = !_ctrl.InRoom && !_ctrl.InPachinkoRoom && S.CurrentPlace?.Business != "venue_bar";
            if (!show)
            {
                if (_streetLabelsVisible)
                    foreach (var label in _labels.Values) label.rt.gameObject.SetActive(false);
                _streetLabelsVisible = false;
                return;
            }
            bool refresh = !_streetLabelsVisible || _uiTime >= _labelContentAt;
            _streetLabelsVisible = true;
            if (refresh) _labelContentAt = _uiTime + .25f;
            var world = _ctrl.World;
            var canvasRt = (RectTransform)_labelCanvas.transform;
            var labelCam = LabelCam;
            var projection = (world, world.Places.Count, cam.worldToCameraMatrix, cam.projectionMatrix,
                cam.pixelRect, canvasRt.localToWorldMatrix, canvasRt.rect);
            if (!refresh && labelCam == null && _streetLabelProjection.Equals(projection)) return;
            _streetLabelProjection = projection;
            var canvasCenter = canvasRt.rect.size * .5f;
            float maxX = cam.pixelWidth + 100;
            float maxY = cam.pixelHeight + 50;
            foreach (var kv in world.Places)
            {
                PlaceVisual pv = kv.Value;
                if (refresh && pv.Sign != null)
                {
                    string title = LocalizedPlaceTitle(pv.Place);
                    if (pv.Sign.text != title)
                    {
                        pv.Sign.text = title;
                        Vector2 size = ((RectTransform)pv.Sign.transform.parent).sizeDelta;
                        pv.Sign.fontSize = Mathf.RoundToInt(Mathf.Min(size.y * .76f, size.x * .9f / Mathf.Max(1, title.Length)));
                    }
                }
                Vector3 sp = cam.WorldToScreenPoint(pv.LabelPos);
                bool visible = sp.z > 0 && sp.x > -100 && sp.x < maxX && sp.y > -50 && sp.y < maxY;
                bool created = false;
                if (!_labels.TryGetValue(kv.Key, out var label))
                {
                    if (!visible) continue;
                    created = true;
                    Place place = pv.Place;
                    Button b = Ui.Button(_labelCanvas.transform, LocalizedPlaceTitle(place), () => OpenStreetPlace(place),
                        StreetLabelSize, LabelColor(place));
                    Ui.UseCaptionWeight(b, FontStyle.Normal);
                    RectTransform rt = (RectTransform)b.transform;
                    rt.anchorMin = rt.anchorMax = Vector2.zero;
                    rt.pivot = new Vector2(0.5f, 0);
                    var text = b.GetComponentInChildren<Text>();
                    text.horizontalOverflow = HorizontalWrapMode.Overflow;
                    text.rectTransform.Anchor(0, 0, 1, 1, 12, 4, 12, 4);
                    var textEdge = text.gameObject.AddComponent<Outline>();
                    textEdge.effectColor = new Color(0.07f, 0.10f, 0.13f, 0.9f);
                    textEdge.effectDistance = new Vector2(1f, -1f);
                    label = (rt, text, b, textEdge);
                    _labels[kv.Key] = label;
                }

                bool appeared = visible && !label.rt.gameObject.activeSelf;
                label.rt.gameObject.SetActive(visible);
                if (!visible) continue;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, labelCam, out Vector2 local);
                label.rt.anchoredPosition = local + canvasCenter;
                if (!refresh && !created && !appeared) continue;
                Place location = pv.Place;
                var shop = S.ShopAt(location);
                bool owned = shop != null || S.VentureAt(location.Id) != null || S.PropertyAt(location.Id) != null;
                bool residential = location.Kind == PlaceKind.Home;
                bool justName = location.Kind == PlaceKind.Shop && !owned && !location.IsPlayerShop
                    && !S.IsVacant(location) && !HasStreetShopService(location);
                string caption = justName ? LocalizedPlaceTitle(location) : LabelText(location);
                if (created || label.text.text != caption || label.text.font != Ui.Font)
                {
                    label.text.font = Ui.Font;
                    label.text.text = caption;
                    float width = Mathf.Max(92, Mathf.Ceil(label.text.preferredWidth) + 24);
                    label.rt.sizeDelta = new Vector2(width, caption.Contains('\n') ? 58 : StreetLabelHeight);
                }
                Color plate = LabelColor(location);
                label.textEdge.enabled = residential;
                label.text.raycastTarget = residential;
                label.button.image.enabled = !residential;
                if (!residential) Ui.SetButtonFill(label.button, plate);
                Ui.UseCaptionInk(label.button, residential ? Ui.ChromeDim : Ui.ReadableInk(S.IsMyShop(location) ? Ui.Accent : Ui.TextColor, plate));
            }
        }

        private bool HasStreetShopService(Place place) => IsCarryStore(place) || UsesCityVenuePanel(place)
            || place.Business == GameSession.BankBusiness
            || RaceTracks.Get(place.Id) != null || place.Id == "motor_scooter_mod" || place.Id == "life_expo"
            || place.Id == GameSession.CommunityMcnId || place.Id == S.ParkPlaceId;

        /// <summary>按地点类型区分街景名牌。</summary>
        private void OpenStreetPlace(Place p)
        {
            if (S.VentureAt(p.Id) != null || S.IsPlayerPropertyOccupied(p.Id) && !S.IsMyShop(p))
            {
                _businessTab = p.Id == S.ParkPlaceId ? 6 : S.VentureAt(p.Id) != null ? 3 : 5;
                OpenBusinessPanel();
            }
            else _ctrl.GoToPlace(p);
        }

        private Color LabelColor(Place p)
        {
            var venture = S.VentureAt(p.Id);
            if (venture != null) return venture.Paused ? Ui.WarningSurface : Ui.PendingSurface;
            if (S.IsPlayerPropertyOccupied(p.Id) && !S.IsMyShop(p)) return Ui.PendingSurface;
            if (S.IsMyShop(p)) return Ui.Chrome;
            if (S.IsVacant(p)) return Ui.PendingSurface;
            if (p.Kind == PlaceKind.Agency || p.Business == GameSession.BankBusiness) return Ui.InfoSurface;
            var surface = Ui.Chrome;
            surface.a = .90f;
            return surface;
        }

        private RectTransform _playerMark;
        private Text _playerMarkCaption;
        private RawImage _interiorVignette;
        private static Texture2D _interiorVignetteTexture;

        internal void SetInteriorBackdrop(bool interior)
        {
            if (_interiorVignette == null)
            {
                if (!interior) return;
                _interiorVignette = Ui.Rect(_hudCanvas.transform, "InteriorVignette").Fill().gameObject.AddComponent<RawImage>();
                _interiorVignette.transform.SetAsFirstSibling();
                _interiorVignette.raycastTarget = false;
                _interiorVignette.texture = _interiorVignetteTexture ??= MakeInteriorVignette();
            }
            if (_interiorVignette.gameObject.activeSelf != interior) _interiorVignette.gameObject.SetActive(interior);
        }

        private static Texture2D MakeInteriorVignette()
        {
            const int size = 96;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Interior Vignette",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y));
                float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(distance / (size * .18f)));
                pixels[y * size + x] = new Color32(26, 24, 22, (byte)Mathf.RoundToInt(89f * fade));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>街上头顶的"我"标记：镜头转到建筑背后时，人被楼挡住也找得到自己。</summary>
        private void UpdatePlayerMarker()
        {
            if (_playerMark == null)
            {
                var marker = Ui.Panel(_labelCanvas.transform, "PlayerMarker", Ui.ButtonHot);
                Ui.Round(marker);
                Ui.FlatBorder(marker, Ui.FlatHotEdge);
                marker.raycastTarget = false;
                _playerMarkCaption = Ui.Label(marker.transform, GameText.Translate("我"), 16, TextAnchor.MiddleCenter, Color.white);
                _playerMarkCaption.horizontalOverflow = HorizontalWrapMode.Overflow;
                _playerMarkCaption.rectTransform.Anchor(0, 0, 1, 1, 8, 5, 8, 5);
                _playerMark = marker.rectTransform;
                _playerMark.anchorMin = _playerMark.anchorMax = Vector2.zero;
                _playerMark.pivot = new Vector2(0.5f, 0);
                UpdatePlayerMarkerCaption();
            }
            Camera cam = _ctrl.Cam;
            bool show = !_ctrl.InRoom && S.CurrentPlace == null;
            Vector3 sp = cam.WorldToScreenPoint(_ctrl.World.StreetPosition(S.PlayerPosition) + Vector3.up * 2.6f);
            show &= sp.z > 0;
            _playerMark.gameObject.SetActive(show);
            if (!show) return;
            var canvasRt = (RectTransform)_labelCanvas.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, LabelCam, out Vector2 local);
            _playerMark.anchoredPosition = local + canvasRt.rect.size * 0.5f;
        }

        private void UpdatePlayerMarkerCaption()
        {
            if (_playerMarkCaption == null) return;
            _playerMarkCaption.font = Ui.Font;
            _playerMarkCaption.text = GameText.Translate("我");
            _playerMark.sizeDelta = new Vector2(Mathf.Max(46, Mathf.Ceil(_playerMarkCaption.preferredWidth) + 16), 34);
        }

        private string LabelText(Place p)
        {
            var venture = S.VentureAt(p.Id);
            if (venture != null) return LocalizedPlaceTitle(p) + "\n" + (venture.Paused
                ? Ui.SecondaryText(GameText.Translate("停业 · 点击管理"), Ui.Warn)
                : Ui.SecondaryText(GameText.Translate("营业中 · 点击管理"), Ui.Good));
            if (p.Id == S.ParkPlaceId) return GameText.Translate("电脑乐园") + "\n"
                + Ui.SecondaryText(GameText.Translate("点击查看布局"), Ui.ReadableInk(Ui.Dim, LabelColor(p)));
            if (S.IsPlayerPropertyOccupied(p.Id) && !S.IsMyShop(p))
                return GameText.Translate(p.Name) + "\n" + Ui.SecondaryText(GameText.Translate("已购") + " · " + GameText.Translate(OwnedPropertyStatus(p)));
            switch (p.Kind)
            {
                case PlaceKind.Wholesaler:
                    return GameText.Translate(p.Name) + (S.IsWholesalerOpen ? "" : StreetClosedStatus);
                case PlaceKind.Dealer:
                    return GameText.Translate(p.Name) + (S.IsDealerOpen ? "" : StreetClosedStatus);
                case PlaceKind.Shop when S.IsMyShop(p):
                    return LocalizedPlaceTitle(p) + (S.IsPlaceOpen(p) ? "\n" + Ui.SecondaryText(GameText.Translate("营业中"), Ui.ChromeGood) : StreetClosedStatus);
                case PlaceKind.Agency:
                    return GameText.Translate(p.Name) + (!S.IsPlaceOpen(p) ? "\n" + Ui.SecondaryText(GameText.Translate("已打烊"), Ui.Warn)
                        : S.HasShop ? "" : "\n" + Ui.SecondaryText(GameText.Translate("先来这里租铺子"), Ui.Accent));
                default:
                    return LocalizedPlaceTitle(p) + (p.Kind == PlaceKind.Shop && !S.IsVacant(p) && !S.IsPlaceOpen(p)
                        ? "\n" + Ui.SecondaryText(GameText.Translate("已打烊"), Ui.ReadableInk(Ui.Warn, LabelColor(p))) : "");
            }
        }

        private readonly System.Collections.Generic.List<Text> _emoteLabels = new System.Collections.Generic.List<Text>();
        private readonly List<Button> _emoteChatButtons = new List<Button>();
        private readonly List<string> _emoteChatIds = new List<string>();

        private readonly System.Collections.Generic.List<ShopInteriorView.EmoteInfo> _emoteBuf = new System.Collections.Generic.List<ShopInteriorView.EmoteInfo>();

        private sealed class SceneConversation
        {
            public Window Window;
            public GameSession Session;
            public Func<string> Speaker;
            public Func<bool> Reaction;
            public float OpenedAt, ClosedAt;
        }

        private SceneConversation _sceneConversation;

        private void AddConversationBubble()
        {
            var conversation = _sceneConversation;
            if (conversation == null) return;
            float now = Time.unscaledTime;
            if (conversation.Session != S || (conversation.Window.Closed && now - conversation.ClosedAt > 1.1f))
            {
                _sceneConversation = null;
                return;
            }
            if (_windows.Count > 0 && _windows[_windows.Count - 1] != conversation.Window) return;
            string person = conversation.Speaker();
            if (string.IsNullOrEmpty(person) || !S.CitySamePlace(person)
                || !_ctrl.TryConversationAnchor(person, out Vector3 world)) return;
            int beat = (int)((now - conversation.OpenedAt) * 3f) % 3;
            bool reaction = conversation.Reaction();
            _emoteBuf.Add(new ShopInteriorView.EmoteInfo
            {
                Pos = world, Text = reaction ? "♥" : beat switch
                {
                    0 => "•<color=#00000000> • •</color>",
                    1 => "• •<color=#00000000> •</color>",
                    _ => "• • •"
                },
                Color = reaction ? new Color(.72f, .31f, .36f) : Ui.Dim, Size = 19, Bubble = true
            });
        }

        /// <summary>显示顾客行为、交谈和电饭锅取饭提醒。</summary>
        private void UpdateEmoteLabels()
        {
            int n = 0;
            _emoteBuf.Clear();
            if (_ctrl.InInterior) _emoteBuf.AddRange(_ctrl.Interior.Emotes);
            AddConversationBubble();
            AddPetHouseReminder();
            if (_ctrl.InHome && S.Pantry.CookedBowls > 0 && _ctrl.HomeRoom.CookerWorld is Vector3 cooker)
            {
                _emoteBuf.Add(new ShopInteriorView.EmoteInfo
                {
                    Pos = cooker,
                    Text = $"<b>饭好了！</b>\n<size=16>{S.Pantry.CookedBowls} 碗，按 F 取饭</size>",
                    Color = new Color(1f, 0.85f, 0.25f),
                    Size = 26,
                });
            }
            int nb = 0;
            _bubbleBounds.Clear();
            if (_emoteBuf.Count > 0)
            {
                var canvasRt = (RectTransform)_labelCanvas.transform;
                foreach (var e in _emoteBuf)
                {
                    if (e.Bubble)
                    {
                        if (nb >= _bubbles.Count) _bubbles.Add(NewBubble());
                        var (brt, btext) = _bubbles[nb++];
                        UpdateBubbleFriend(brt, e.Introducer);
                        btext.text = e.Text;
                        btext.fontSize = Mathf.Max(15, e.Size);
                        btext.color = e.Color;
                        Vector3 bsp = _ctrl.Cam.WorldToScreenPoint(e.Pos);
                        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, bsp, LabelCam, out Vector2 blocal);
                        Vector2 anchor = blocal + canvasRt.rect.size * .5f;
                        bool visible = bsp.z > 0;
                        float width = btext.preferredWidth + (e.Introducer == null ? 28 : 80);
                        if (DockOpen && _ctrl.InInterior)
                        {
                            // While walking in from behind the dock, show the bubble only once its tail can point to the guest.
                            float right = canvasRt.rect.width + _dock.offsetMin.x - 8;
                            float half = width * .5f;
                            float shift = Mathf.Max(0, anchor.x + half - right);
                            visible &= shift <= half - 12;
                            anchor.x -= shift;
                            ((RectTransform)brt.Find("Tail")).anchoredPosition = new Vector2(Mathf.Min(shift,half-12),-1);
                        }
                        else ((RectTransform)brt.Find("Tail")).anchoredPosition = Vector2.down;
                        brt.anchoredPosition = anchor;
                        float height = Mathf.Max(btext.preferredHeight, e.Introducer == null ? 0 : 45) + 18;
                        // Keep the introduction readable as customers cross at the entrance.
                        var bounds = new Rect(anchor.x - width * .5f - 4, anchor.y - 9, width + 8, height + 13);
                        bool referral = !string.IsNullOrEmpty(e.Introducer);
                        for (int j = 0; visible && j < _bubbleBounds.Count; j++)
                        {
                            var other = _bubbleBounds[j];
                            if (!other.visible || !bounds.Overlaps(other.rect)) continue;
                            if (referral && !other.referral) _bubbleBounds[j] = (other.rect, false, false);
                            else visible = false;
                        }
                        _bubbleBounds.Add((bounds, referral, visible));
                        continue;
                    }
                    if (n >= _emoteLabels.Count)
                    {
                        Text lt = Ui.Label(_labelCanvas.transform, "", 14, TextAnchor.LowerCenter);
                        lt.horizontalOverflow = HorizontalWrapMode.Overflow;
                        lt.verticalOverflow = VerticalWrapMode.Overflow;
                        lt.supportRichText = true;
                        lt.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.85f);
                        RectTransform r = lt.rectTransform;
                        r.anchorMin = r.anchorMax = Vector2.zero;
                        r.pivot = new Vector2(0.5f, 0);
                        r.sizeDelta = new Vector2(260, 28);
                        int slot = _emoteLabels.Count;
                        var chat = lt.gameObject.AddComponent<Button>(); chat.targetGraphic = lt;
                        chat.onClick.AddListener(() =>
                        {
                            string person = _emoteChatIds[slot];
                            if (!string.IsNullOrEmpty(person) && S.CitySamePlace(person)) OpenCityPerson(person);
                        });
                        _emoteChatButtons.Add(chat); _emoteChatIds.Add(null);
                        _emoteLabels.Add(lt);
                    }
                    Text label = _emoteLabels[n];
                    label.text = e.Text;
                    _emoteChatIds[n] = e.PersonId;
                    bool canTalk = !string.IsNullOrEmpty(e.PersonId);
                    label.raycastTarget = canTalk; _emoteChatButtons[n].interactable = canTalk;
                    if (canTalk && S.Flags.Add("hint_named_people")) Toast("点头顶的名字就能聊天。");
                    label.fontSize = Mathf.Max(15, e.Size);
                    label.color = e.Color;
                    Vector3 sp = _ctrl.Cam.WorldToScreenPoint(e.Pos);
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, sp, LabelCam, out Vector2 local);
                    label.rectTransform.anchoredPosition = local + canvasRt.rect.size * 0.5f;
                    label.gameObject.SetActive(sp.z > 0);
                    n++;
                }
            }
            for (; n < _emoteLabels.Count; n++) _emoteLabels[n].gameObject.SetActive(false);
            for (int i = 0; i < _bubbles.Count; i++)
            {
                bool visible = i < nb && _bubbleBounds[i].visible;
                if (_bubbles[i].rt.gameObject.activeSelf != visible) _bubbles[i].rt.gameObject.SetActive(visible);
            }
        }

        private readonly System.Collections.Generic.List<(Rect rect, bool referral, bool visible)> _bubbleBounds = new();
        private readonly System.Collections.Generic.Dictionary<RectTransform, (RectTransform slot, string id)> _bubbleFaces = new();
        private void UpdateBubbleFriend(RectTransform bubble, string id)
        {
            if (!_bubbleFaces.TryGetValue(bubble, out var face))
            {
                if (string.IsNullOrEmpty(id)) return;
                face = (Ui.Size(Ui.Rect(bubble, "Introducer"), 45, 45), null);
                face.slot.SetAsFirstSibling();
                var layout = bubble.GetComponent<HorizontalLayoutGroup>();
                layout.spacing = 7;
                layout.childAlignment = TextAnchor.MiddleCenter;
            }
            bool show = !string.IsNullOrEmpty(id);
            if (show && face.id != id)
            {
                Ui.Clear(face.slot);
                SocialFace(face.slot, id);
                face.slot.GetComponentInChildren<RawImage>().raycastTarget = false;
                _bubbleFaces[bubble] = (face.slot, id);
            }
            if (face.slot.gameObject.activeSelf != show) face.slot.gameObject.SetActive(show);
        }

        private readonly System.Collections.Generic.List<(RectTransform rt, Text text)> _bubbles = new System.Collections.Generic.List<(RectTransform, Text)>();

        /// <summary>白底圆角的对话气泡，底下一个小尖角指着说话的人；大小跟着字数走。</summary>
        private (RectTransform, Text) NewBubble()
        {
            Color bg = new Color(Ui.PanelBg.r, Ui.PanelBg.g, Ui.PanelBg.b, .96f);
            Image panel = Ui.Panel(_labelCanvas.transform, "Bubble", bg);
            panel.raycastTarget = false;
            RectTransform rt = panel.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0);
            var h = panel.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(14, 14, 8, 10);
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            var fit = panel.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Image tail = Ui.Panel(rt, "Tail", bg);
            tail.raycastTarget = false;
            tail.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform trt = tail.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0);
            trt.sizeDelta = new Vector2(12, 12);
            trt.anchoredPosition = new Vector2(0, -1);
            trt.localRotation = Quaternion.Euler(0, 0, 45);

            Text text = Ui.Label(rt, "", 16, TextAnchor.MiddleCenter);
            text.raycastTarget = false;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.lineSpacing = 1.05f;
            rt.anchoredPosition = new Vector2(-9999, -9999);
            return (rt, text);
        }

        /// <summary>Esc：关掉最上面一层窗口。返回有没有关。</summary>
        public bool CloseTopWindow()
        {
            if (AnnualMeetingBlocksEscape) return true;
            if (_departmentOverlay != null) { CloseDepartmentPopover(); return true; }
            if(_windows.Any(window=>window.PreserveDuringTransition&&!window.Closed))return true;
            if (_windows.Count > 0 && _windows[_windows.Count - 1] == _mealDeliveryTutorialWindow
                && !_mealDeliveryTutorialWindow.Closable) return true;
            if(ChoiceDropdown.CancelFrame==UnityEngine.Time.frameCount)return true;
            foreach(var canvas in Canvases)foreach(var choice in canvas.GetComponentsInChildren<ChoiceDropdown>())if(choice.CloseChoice())return true;
            if (_windows.Count == 0) return false;
            Window top = _windows[_windows.Count - 1];
            if (top == _lakeMapWindow && _lakeMapPage?.CancelSearch() == true) return true;
            if (!top.Closable) return false;
            if (top == _homeWorkbench && _wbPage != null && _wbPage.parent == top.Root)
            {
                ReturnFromWorkbenchInvestment(top);
                return true;
            }
            top.Close();
            return true;
        }

        private void UpdateQueueLabels()
        {
            UpdateEmoteLabels();
            int i = 0;
            if (_ctrl.InInterior)
            {
                bool canCheckout = _ctrl.CanRequestCheckout;
                var canvas = (RectTransform)_labelCanvas.transform;
                var canvasCenter = canvas.rect.size * .5f;
                var labelCamera = LabelCam;
                foreach (var kv in _ctrl.Interior.QueueHeads())
                {
                    if (!S.InPlayerShop || S.PlayerShop.Queue.Count == 0 || kv.Key != S.PlayerShop.Queue[0].Id) continue;
                    if (i >= _queueLabels.Count)
                    {
                        var created = new QueueLabel();
                        Button b = Ui.Button(canvas, "结账", () => _ctrl.Checkout(created.CustomerId), 16, new Color(0.85f, 0.6f, 0.1f, 0.92f));
                        RectTransform rt = (RectTransform)b.transform;
                        rt.anchorMin = rt.anchorMax = Vector2.zero;
                        rt.pivot = new Vector2(0.5f, 0);
                        rt.sizeDelta = new Vector2(170, 44);
                        created.Rect = rt;
                        created.Caption = b.GetComponentInChildren<Text>();
                        created.Button = b;
                        _queueLabels.Add(created);
                    }
                    var label = _queueLabels[i];
                    label.CustomerId = kv.Key;
                    label.Button.interactable = canCheckout;
                    var customer = FindCustomer(kv.Key);
                    Money? charge = customer == null ? (Money?)null : customer.Spend - S.MembershipCheckoutDiscount(S.CurrentShop, customer);
                    var quote = (ItemName: customer?.ItemName, Charge: charge);
                    if (label.Quote != quote)
                    {
                        label.Quote = quote;
                        label.Caption.text = charge.HasValue ? $"收款 {charge.Value}" : "结账";
                    }
                    Vector3 sp = _ctrl.Cam.WorldToScreenPoint(kv.Value);
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, sp, labelCamera, out Vector2 local);
                    label.Rect.anchoredPosition = local + canvasCenter;
                    if (!label.Rect.gameObject.activeSelf) label.Rect.gameObject.SetActive(true);
                    i++;
                }
            }
            for (; i < _queueLabels.Count; i++)
                if (_queueLabels[i].Rect.gameObject.activeSelf) _queueLabels[i].Rect.gameObject.SetActive(false);
        }

        private Camera LabelCam => _labelCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _labelCanvas.worldCamera;

        private PCShopSell.Core.Shop.ShopCustomer FindCustomer(int id)
        {
            foreach (var c in S.PlayerShop.Queue)
            {
                if (c.Id == id) return c;
            }
            return null;
        }

        // ---------- 飘字 ----------

        private const int ToastMaxCards = 3;
        private const int ToastPaddingX = 14, ToastPaddingY = 10;
        private const float ToastSpacing = 4, ToastIllustrationHeight = 150;
        private static readonly Regex ToastMarkup = new Regex(@"</?(?:b|i|size|color)(?:=[^<>]+)?>");

        private void BuildToasts()
        {
            _toastList = Ui.Rect(_toastCanvas.transform, "Toasts").Anchor(0, 1, 0, 1, 16, -684, -476, 284);
            _toastList.gameObject.AddComponent<RectMask2D>();
            var v = _toastList.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = ToastSpacing;
            v.childControlHeight = true;
            v.childControlWidth = true;
            v.childForceExpandHeight = false;
            v.childAlignment = TextAnchor.UpperLeft;
            RefreshToastPlacement();
        }

        private void RefreshToastPlacement()
        {
            if(_toastList==null)return;
            var canvas=(RectTransform)_toastCanvas.transform;
            float top=82+HudFunctionOffset+12;
            if(_questPanel!=null&&_questPanel.gameObject.activeInHierarchy)
            {
                // Read the visible card's real bottom, including changing progress text
                // and HUD folding. Convert coordinates across the two canvases.
                _questPanel.rectTransform.GetWorldCorners(_toastQuestCorners);
                float cardBottom=canvas.InverseTransformPoint(_toastQuestCorners[0]).y;
                top=Mathf.Max(top,canvas.rect.yMax-cardBottom+12);
            }
            float width=Mathf.Max(160,Mathf.Min(460,canvas.rect.width-32));
            float height=Mathf.Clamp(canvas.rect.height-top-124,0,400);
            var bottomLeft=new Vector2(16,-top-height);
            var topRight=new Vector2(16+width,-top);
            var previousSize = _toastList.rect.size;
            if((_toastList.offsetMin-bottomLeft).sqrMagnitude>.01f)_toastList.offsetMin=bottomLeft;
            if((_toastList.offsetMax-topRight).sqrMagnitude>.01f)_toastList.offsetMax=topRight;
            if ((_toastList.rect.size - previousSize).sqrMagnitude > .01f) LayoutToastCards();
        }

        private void LayoutToastCards()
        {
            if (_toasts.Count == 0) return;
            float width = _toastList.rect.width - 2 * ToastPaddingX;
            float remaining = _toastList.rect.height;
            var firstLabel = _toasts[0].label;
            var firstSettings = firstLabel.GetGenerationSettings(new Vector2(width, 0));
            float minimumCardHeight = ToastTextHeight(firstLabel, "…", firstSettings) + 2 * ToastPaddingY;
            // Give recent messages priority, with space for a preview of each older card that can fit.
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                var toast = _toasts[i];
                var card = (RectTransform)toast.label.transform.parent;
                if (remaining < minimumCardHeight)
                {
                    card.gameObject.SetActive(false);
                    continue;
                }

                float minimumWithSpacing = minimumCardHeight + ToastSpacing;
                int olderCards = Mathf.Min(i, Mathf.FloorToInt((remaining - minimumCardHeight) / minimumWithSpacing));
                float cardBudget = remaining - olderCards * minimumWithSpacing;
                float artHeight = 0;
                if (toast.illustration != null)
                {
                    artHeight = Mathf.Min(ToastIllustrationHeight, cardBudget - minimumCardHeight);
                    if (artHeight < 60) artHeight = 0;
                    toast.illustration.gameObject.SetActive(artHeight > 0);
                    if (artHeight > 0) Ui.Size(toast.illustration, -1, artHeight);
                }

                int inset = card.GetComponent<VerticalLayoutGroup>().padding.left - ToastPaddingX;
                float textHeight = FitToastText(toast.label, toast.message, width - inset, cardBudget - artHeight - 2 * ToastPaddingY);
                if (inset > 0) textHeight = Mathf.Max(textHeight, Mathf.Min(46, cardBudget - 2 * ToastPaddingY));
                float cardHeight = textHeight + artHeight + 2 * ToastPaddingY;
                Ui.Size(toast.label, -1, textHeight);
                Ui.Size(card, -1, cardHeight);
                card.gameObject.SetActive(true);
                remaining -= cardHeight + ToastSpacing;
            }
        }

        private static float ToastTextHeight(Text label, string text, TextGenerationSettings settings) =>
            Mathf.Max(Mathf.Ceil(label.fontSize * 1.45f),
                Mathf.Ceil(label.cachedTextGeneratorForLayout.GetPreferredHeight(text, settings) / label.pixelsPerUnit) + 4);

        private static float FitToastText(Text label, string message, float width, float maxHeight)
        {
            var settings = label.GetGenerationSettings(new Vector2(width, 0));
            float Measure(string value) => ToastTextHeight(label, value, settings);

            float height = Measure(message);
            if (height <= maxHeight)
            {
                label.text = message;
                return height;
            }

            string plain = ToastMarkup.Replace(message, "");
            var characters = StringInfo.ParseCombiningCharacters(plain);
            string preview = "…";
            height = Measure(preview);
            int low = 0, high = characters.Length - 1;
            while (low <= high)
            {
                int mid = low + (high - low) / 2;
                string candidate = plain.Substring(0, characters[mid]).TrimEnd() + "…";
                float candidateHeight = Measure(candidate);
                if (candidateHeight <= maxHeight)
                {
                    preview = candidate;
                    height = candidateHeight;
                    low = mid + 1;
                }
                else high = mid - 1;
            }
            label.text = Ui.EmphasizeReading(preview, signedMoneyOnly: true);
            return height;
        }

        private readonly List<string> _noticeHistory = new List<string>();
        private readonly Dictionary<string, string> _noticeFaces = new();
        private readonly Queue<(string message, string friend)> _pendingLetters = new();
        private float _nextLetterAt;

        public void LogReceipt(string text) => RecordNotice(Ui.EmphasizeReading(text, signedMoneyOnly: true), text, false);
        private Image _hintStrip;
        private string _lastHintWidthText;
        private int _hintBaseDay = int.MinValue / 2;
        private string _lastToast;
        private float _lastToastAt;
        // Older saves store rendered notices, not event IDs. Unknown entries keep the bell.
        private static UiIcon NoticeArt(string text)
        {
            if (text.Contains("持仓近况") || text.Contains("股东") || text.Contains("分红")) return UiIcon.Stocks;
            if (text.Contains("存档")) return UiIcon.Save;
            if (text.Contains("空手走了") || text.Contains("流失")) return UiIcon.Door;
            if (text.Contains("已售出") || text.Contains("到账") || text.Contains("收款")) return UiIcon.Cash;
            if (text.Contains("到货") || text.Contains("快递")) return UiIcon.Parcel;
            if (text.Contains("进货") || text.Contains("采购")) return UiIcon.Procurement;
            if (text.Contains("员工") || text.Contains("工资")) return UiIcon.Employees;
            if (text.Contains("邀约") || text.Contains("赴约")) return UiIcon.Calendar;
            if (text.Contains("租金") || text.Contains("租约")) return UiIcon.Agency;
            return UiIcon.Notice;
        }

        // Saved notices only contain the rendered date, time and company name.
        private string HoldingNoticeKey(int i)
        {
            string entry = _noticeHistory[i];
            const string prefix = "　持仓近况 · ";
            int start = entry.IndexOf(prefix, StringComparison.Ordinal);
            if (start < 0 || _noticeFaces.ContainsKey(entry)) return null;
            int end = entry.IndexOf(" · ", start + prefix.Length, StringComparison.Ordinal);
            return end < 0 ? null : entry.Substring(0, end);
        }

        public void OpenNoticeHistory()
        {
            _unreadNotices = 0;
            _pendingLetters.Clear();
            _noticeAttention.Clear();
            var expanded = new HashSet<int>();
            bool initial = true;
            OpenWindow("通知记录", 850, 700, w =>
            {
                w.ResetScrollOnRebuild = initial;
                initial = false;
                BuildRecentHandoverLinks(w.Content);
                if (S.OpeningStockReportUnread) BuildOpeningStockReportLink(w.Content, w);
                foreach (var company in S.GovernanceCompanies.Where(g => g.MonthlyReport != null
                    && S.CompanyRoleOf(g) == CompanyRole.Controller))
                    CompanyButton(w.Content, GameText.Format("{0} · {1}月月报", LocalizedGovernanceName(company.Ticker),
                        company.MonthlyReport.Month % 12 + 1), () => OpenCompanyMonthlyReport(company));
                string date = null;
                for (int i = _noticeHistory.Count - 1; i >= 0; i--)
                {
                    string body = _noticeHistory[i];
                    int stamp = body.IndexOf('　');
                    int split = stamp > 0 ? body.LastIndexOf(' ',stamp) : -1;
                    string time = null;
                    if (split > 0 && stamp - split == 6 && body[split+3] == ':')
                    {
                        string day = body.Substring(0,split);
                        if (day != date)
                        {
                            Line(w.Content,day,19,Ui.Accent).fontStyle = FontStyle.Bold;
                            date = day;
                        }
                        time = body.Substring(split+1,5);
                        body = body.Substring(stamp+1);
                    }
                    var entry = Ui.FlatPanel(w.Content, "NoticeEntry").rectTransform;
                    Ui.VList(entry, 0, 8);
                    var row = Ui.Row(entry, -1, 12);
                    if (_noticeFaces.TryGetValue(_noticeHistory[i], out var author)) PortraitThumb(row, author, 44, null);
                    else Ui.Size(Ui.Artwork(row, NoticeArt(body)), 40, 40);
                    if (time != null) Ui.Size(Ui.Label(row,time,16,TextAnchor.MiddleCenter,Ui.Dim),56,40);
                    var message = Ui.Label(row, body, 18, TextAnchor.MiddleLeft);
                    var messageSize = Ui.Size(message, 0, -1, 1).GetComponent<LayoutElement>();
                    messageSize.minHeight = 44;
                    row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                    string key = HoldingNoticeKey(i);
                    if (key == null || (i + 1 < _noticeHistory.Count && HoldingNoticeKey(i + 1) == key)) continue;
                    int first = i;
                    while (first > 0 && HoldingNoticeKey(first - 1) == key) first--;
                    if (first == i) continue;
                    int latest = i;
                    bool show = expanded.Contains(latest);
                    Ui.Size(Ui.Button(row, show ? "收起" : GameText.Format("另 {0} 条", latest - first), () =>
                    {
                        if (!expanded.Add(latest)) expanded.Remove(latest);
                        w.Rebuild();
                    }, 16), 100, 44);
                    if (!show) i = first;
                }
                if (_noticeHistory.Count == 0 && !S.OpeningStockReportUnread) Line(w.Content, "还没有通知。", 18, Ui.Dim);
            }, fitContent: true);
        }
        public void Toast(string message, EventCgFrame cg = null, bool slideIn = false, string noticeSource = null)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            message = Ui.EmphasizeReading(message, signedMoneyOnly: true);
            _upcomingScheduleDirty = true;
            for (int i = 0; i < _toasts.Count; i++)
            {
                var live = _toasts[i];
                if (live.message != message) continue;
                live.until = _uiTime + 5f;
                _toasts[i] = live;
                return;
            }
            if (_lastToast == message && _uiTime - _lastToastAt < 8) return;
            _lastToast = message; _lastToastAt = _uiTime;
            string source = noticeSource ?? message;
            RecordNotice(message, source, slideIn || cg != null);
            if (!slideIn && cg == null)
            {
                // Routine receipts already have a dedicated result view or a loss breakdown.
                if (source.EndsWith("空手走了。", StringComparison.Ordinal)
                    || source.StartsWith("林姨把一袋米", StringComparison.Ordinal)
                    || source == "已提前结束，按已用次数结算时间" || source == "本场垂钓已完成") return;
                if (S?.NoticeFriendId is string sender && source.StartsWith("股东来信", StringComparison.Ordinal))
                {
                    _pendingLetters.Enqueue((message, sender));
                    _nextLetterAt = _uiTime + .6f;
                    return;
                }
            }
            ShowToastCard(message, cg, slideIn, S?.NoticeFriendId);
        }

        private void ShowToastCard(string message, EventCgFrame cg, bool slideIn, string person)
        {
            RefreshToastPlacement();
            Image bg = Ui.Panel(_toastList, "Toast", Ui.PanelBg);
            var fit = bg.gameObject.AddComponent<VerticalLayoutGroup>();
            fit.padding = new RectOffset(ToastPaddingX, ToastPaddingX, ToastPaddingY, ToastPaddingY);
            fit.childControlHeight = true;
            fit.childControlWidth = true;
            fit.childForceExpandHeight = false;
            if (person is string friend)
            {
                fit.padding.left += 55;
                var face = Ui.Rect(bg.transform,"Introducer").Anchor(0,.5f,0,.5f,10,-23,-56,-23);
                face.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                SocialFace(face,friend);
                face.GetComponentInChildren<RawImage>().raycastTarget = false;
            }
            Text label = Ui.Label(bg.transform, "", 18);
            label.verticalOverflow = VerticalWrapMode.Truncate;
            RectTransform illustration = null;
            if (cg != null)
            {
                for (int i = _toasts.Count - 1; i >= 0; i--)
                    if (_toasts[i].illustration != null) RemoveToastAt(i);
                illustration = BuildEventCg(bg.transform, cg, ToastIllustrationHeight);
            }
            _toasts.Add((label, message, illustration, _uiTime + 5f));
            if (_toasts.Count > ToastMaxCards) RemoveToastAt(0);
            LayoutToastCards();
            RevealAppearance(bg.transform, .18f, .25f);
            if (!slideIn) UiFx.PopIn(bg.transform, .93f, .24f);
            else if (NewUiReveal() is UiReveal reveal)
            {
                // Move the text independently so the toast stack can still lay out the card.
                reveal.Slide(label.rectTransform, 0, new Vector2(0, 12), .25f);
                PlayUiReveal(reveal);
            }
        }

        private void RemoveToastAt(int index)
        {
            var card = _toasts[index].label.transform.parent.gameObject;
            card.SetActive(false);
            Kill.It(card);
            _toasts.RemoveAt(index);
        }

        private void UpdateToasts()
        {
            int previousCount = _toasts.Count;
            for (int i = _toasts.Count - 1; i >= 0; i--)
                if (_uiTime > _toasts[i].until) RemoveToastAt(i);
            if (_toasts.Count != previousCount) LayoutToastCards();
            if (_pendingLetters.Count == 0) return;
            if (_noticeSession != S || S == null || MainMenuOpen) { _pendingLetters.Clear(); return; }
            if (AnyModalOpen || S.PendingEvent != null || S.Trip != null || S.CityIntent != null) { _nextLetterAt = _uiTime + .6f; return; }
            if (_uiTime < _nextLetterAt) return;
            var letter = _pendingLetters.Dequeue();
            ShowToastCard(letter.message, null, false, letter.friend);
            _nextLetterAt = _uiTime + 5f;
        }

        // ---------- 窗口 ----------

        public Window OpenWindow(string title, float width, float height, Action<Window> builder, bool holds = true, bool closable = true, Action onClosed = null, bool scrollContent = true, bool allowDuringOpeningMeal = false, bool systemWindow = false, bool showTitleBar = true, bool fullScreen = false, bool fitContent = false, bool animateOpen = true, Sfx? openingSound = Sfx.WindowOpen, bool bottomDocked = false)
        {
            bool system = systemWindow || _windows.Any(window => window.OpeningMealSystem && !window.Closed);
            if (OpeningMealRestricted && !allowDuringOpeningMeal && !system)
            {
                title = "先做饭"; width = 700; height = 390; holds = true; closable = true; onClosed = null; scrollContent = true;
                showTitleBar = true;
                fullScreen = false;
                fitContent = false;
                bottomDocked = false;
                builder = BuildOpeningMealReminder;
            }
            var w = new Window { Builder = builder, Holds = holds, Owner = this, OnClosed = onClosed, Closable = closable, FitContent = fitContent };
            w.OpeningMealSystem = system;
            w.WindowSound = animateOpen && showTitleBar && !system && !_ctrl.AudioSuspended;
            Image dim = Ui.Panel(_modalCanvas.transform, "Window_" + title,
                fullScreen ? Ui.ChromeWell : Ui.WorldShade);
            w.Root = dim.rectTransform.Fill();
            RectTransform prt = w.Root;
            if (!fullScreen)
            {
                prt = Ui.FlatPanel(dim.transform, "Panel", Ui.FlatWindow).rectTransform;
                prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
                prt.sizeDelta = new Vector2(width, height);
                w.Fitter = prt.gameObject.AddComponent<WindowFit>();
                w.Fitter.Fit();
                prt.anchoredPosition = new Vector2(0, -10 * _windows.Count);
                if (bottomDocked)
                {
                    Canvas.ForceUpdateCanvases();
                    DockDialogue(w, prt, true);
                }
            }

            const float titleBarHeight = 56;
            if (!fullScreen && !showTitleBar) Ui.StyleWindow(prt.GetComponent<Image>(), null);
            if (showTitleBar)
            {
                Image bar = Ui.Panel(prt, "TitleBar", Ui.Chrome);
                if (!fullScreen) Ui.StyleWindow(prt.GetComponent<Image>(), bar);
                bar.rectTransform.Anchor(0, 1, 1, 1, 0, -titleBarHeight, 0, 0);
                bar.raycastTarget = false;
                var icon = Ui.Artwork(bar.transform, Ui.WindowIcon(title));
                if (icon != null) icon.rectTransform.Anchor(0, .5f, 0, .5f, 14, -18, -50, -18);
                w.DefaultTitleSource = title;
                w.DefaultTitleShown = GameText.Translate(title);
                w.TitleText = Ui.Label(bar.transform, w.DefaultTitleShown, 28);
                w.TitleText.rectTransform.Anchor(0, 0, 1, 1, icon == null ? 18 : 59, 4, closable ? 168 : 126, 4);
                w.TitleText.fontStyle = FontStyle.Bold;
                w.TitleText.verticalOverflow = VerticalWrapMode.Truncate;
                w.TitleText.resizeTextForBestFit = true;
                w.TitleText.resizeTextMinSize = 24;
                w.TitleText.resizeTextMaxSize = 28;
                w.TimeStatusText = Ui.Label(bar.transform, "", 17, TextAnchor.MiddleRight, Ui.Dim);
                float statusRight = closable ? 62 : 16;
                w.TimeStatusText.rectTransform.Anchor(1, 0, 1, 1, -statusRight - 108, 0, statusRight, 0);
                if (closable)
                {
                    Button close = w.CloseButton = Ui.Button(bar.transform, MenuLocalization.Get("close"), w.Close, 24, Ui.Chrome);
                    ((RectTransform)close.transform).Anchor(1, 0, 1, 1, -53, 6, 8, 6);
                    close.GetComponentInChildren<Text>().enabled = false;
                    Ui.Label(close.transform, "×", 31, TextAnchor.MiddleCenter, Ui.ChromeInk).rectTransform.Fill();
                    close.Tip(() => MenuLocalization.Get("close"));
                }
            }

            float topInset = showTitleBar ? titleBarHeight : 0;
            if(scrollContent)
            {
                w.Content = Ui.Scroll(prt);
                ((RectTransform)w.Content.parent.parent).Anchor(0, 0, 1, 1, 0, 0, 0, topInset);
            }
            else
            {
                w.Content = Ui.Rect(prt,"FixedContent").Anchor(0,0,1,1,0,0,0,topInset);
                if (!fullScreen) Ui.VList(w.Content);
            }
            if (w.Content.TryGetComponent<VerticalLayoutGroup>(out var contentLayout))
            {
                contentLayout.spacing = 8;
                contentLayout.padding = new RectOffset(14, 14, 12, 12);
            }
            _windows.Add(w);
            if (holds) S?.Time.Hold();
            // The opener can stay selected after a click. Keyboard submit must start inside the new modal.
            var events = EventSystem.current;
            if (events != null && !events.alreadySelecting) events.SetSelectedGameObject(null);
            w.Rebuild();
            RefreshWindowHeader(w);
            if (animateOpen && !w.Closed)
            {
                if (showTitleBar) RevealAppearance(prt, .14f, .72f);
                UiFx.WindowOpen(dim, fullScreen ? null : prt, w.Content, fullScreen);
                if (w.WindowSound && openingSound.HasValue) SoundFx.Play(openingSound.Value);
            }
            return w;
        }

        private void RefreshWindowHeader(Window w)
        {
            if (w.TimeStatusText != null)
            {
                string status = GameText.Translate(w.TimeStatusOverride
                    ?? (S?.Time.IsRunning == true && !S.OpeningClockFrozen && !S.RequiredTutorialPaused && !S.ManualActivityClockPaused ? "时间在推进" : "时间已暂停"));
                if (w.TimeStatusText.text != status)
                {
                    bool changed = !string.IsNullOrEmpty(w.TimeStatusText.text);
                    w.TimeStatusText.text = status;
                    if (changed) UiFx.Pop(w.TimeStatusText.transform, .12f, .3f);
                }
            }
            if (w.AvailableCashText == null || S == null) return;
            Money balance = S.Ledger.Balance;
            if (w.ShownAvailableCash == balance) return;
            w.ShownAvailableCash = balance;
            w.AvailableCashText.text = GameText.CompactAmount(balance);
            w.AvailableCashText.color = balance.IsNegative ? Ui.ChromeWarn : Ui.ChromeGold;
        }

        private void ShowAvailableCash(Window w, string caption = "可用现金", bool capsule = false)
        {
            if (w.TitleText == null || w.TimeStatusText == null) return;
            var title = w.TitleText.rectTransform;
            var header = (RectTransform)title.parent;
            if (w.AvailableCashText == null)
            {
                w.TitleExtras ??= Ui.Rect(header, "TitleExtras").Fill();
                var badge = Ui.Panel(w.TitleExtras, "WindowAvailableCash", Ui.ChromeButton);
                if (capsule) Ui.Capsule(badge);
                else Ui.FlatBorder(badge, Ui.ChromeEdge);
                badge.raycastTarget = false;
                var icon = Ui.Artwork(badge.transform, UiIcon.Cash);
                if (icon != null) icon.rectTransform.Anchor(0, .5f, 0, .5f, 4, -16, -48, -16);
                var label = w.AvailableCashLabel = Ui.Label(badge.transform, GameText.Translate(caption), capsule ? 15 : 17,
                    TextAnchor.MiddleLeft, Ui.ChromeDim);
                label.rectTransform.Anchor(0, 0, 0, 1, capsule ? 48 : 52, 0, capsule ? -103 : -122, 0);
                if (capsule) AgencyFitText(label, 12);
                w.AvailableCashText = Ui.Label(badge.transform, "", 25, TextAnchor.MiddleRight, Ui.ChromeGold);
                w.AvailableCashText.fontStyle = FontStyle.Bold;
                w.AvailableCashText.resizeTextForBestFit = true;
                w.AvailableCashText.resizeTextMinSize = 18;
                w.AvailableCashText.resizeTextMaxSize = 25;
                w.AvailableCashText.verticalOverflow = VerticalWrapMode.Truncate;
                w.AvailableCashText.rectTransform.Anchor(0, 0, 1, 1, capsule ? 105 : 122, 0, 12, 0);
                badge.Tip(() => S != null && GameText.UsesCompactAmount(S.Ledger.Balance)
                    ? GameText.Amount(S.Ledger.Balance) : null);
            }

            const float gap = 14;
            float right = gap - w.TimeStatusText.rectTransform.offsetMin.x;
            float width = capsule ? 250 : Mathf.Clamp(header.rect.width - right - 218, 242, 270);
            ((RectTransform)w.AvailableCashText.transform.parent)
                .Anchor(1, .5f, 1, .5f, -right - width - (capsule ? 22 : 0), -21, right + (capsule ? 22 : 0), -21);
            title.offsetMax = new Vector2(-right - width - gap - (capsule ? 22 : 0), title.offsetMax.y);
            w.AvailableCashLabel.font = Ui.Font;
            w.AvailableCashLabel.text = GameText.Translate(caption);
            w.AvailableCashText.font = Ui.Font;
            w.ShownAvailableCash = null;
        }

        internal static void FitWindowToContent(Window w)
        {
            if (w.Fitter == null) return;
            var body = w.Content.parent == w.Fitter.transform ? w.Content : (RectTransform)w.Content.parent.parent;
            w.Fitter.FitContent(w.Content, body, w.DialogIllustration);
        }

        public void CloseWindow(Window w)
        {
            if (w.Closed) return;
            _upcomingScheduleDirty = true;
            w.Closed = true;
            _windows.Remove(w);
            if (w.WindowSound && !_ctrl.AudioSuspended) SoundFx.Play(Sfx.WindowClose);
            if (w.Holds && S != null && S.Time.IsHeld) S.Time.Release();
            UiFx.WindowClose(w.Root, w.Root.childCount > 0 ? w.Root.Find("Panel") as RectTransform : null);
            w.OnClosed?.Invoke();
        }

        public void CloseAllWindows()
        {
            CloseModalWindows();
            CloseDock();
        }

        public void CloseModalWindows()
        {
            using var silence = SoundFx.Suppress();
            for (int i = _windows.Count - 1; i >= 0; i--)
                if(!_windows[i].PreserveDuringTransition)CloseWindow(_windows[i]);
        }

        private readonly System.Collections.Generic.List<Window> _popups = new System.Collections.Generic.List<Window>();
        private readonly Queue<(string Title, string Body, EventCgFrame Cg)> _scheduledPropertyPopups = new();
        private readonly Queue<Action> _placementAnnouncements = new();
        private EventDef _placementEvent;
        private bool PopupOpen
        {
            get
            {
                _popups.RemoveAll(p => p == null || p.Closed);
                return _popups.Count > 0;
            }
        }

        public void Popup(string title, string body, EventCgFrame cg = null)
        {
            if (title == GameSession.MealDeliveryUnlockedTitle) return;
            if (GameSession.IsScheduledPropertyPopup(title))
            {
                _scheduledPropertyPopups.Enqueue((title, body, cg));
                return;
            }
            if (_ctrl.Placing)
            {
                _placementAnnouncements.Enqueue(() => Popup(title, body, cg));
                return;
            }
            if (PropertyContractOpen)
            {
                _propertyContractPopups.Enqueue(() => Popup(title, body, cg));
                return;
            }
            if (S.IsWorking) { Toast(title + "：" + body); _workMessages.Add(title); return; }
            OpenPopup(title, body, cg);
        }

        private void ShowDeferredPlacementAnnouncement()
        {
            if (_ctrl.Placing || AnyModalOpen || S.IsWorking || S.IsGameOver || S.Racing || S.CityActivityExclusive
                || S.BrandExpoExclusive || OpeningMealRestricted || _ctrl.PetFocusActive) return;
            if (_placementEvent != null && (S.Trip != null || S.CityIntent != null)) return;
            var pending = _placementEvent;
            _placementEvent = null;
            if (pending != null && S.PendingEvent == pending) ShowEvent(pending);
            else if (S.PendingEvent == null && _placementAnnouncements.Count > 0) _placementAnnouncements.Dequeue().Invoke();
        }

        private void ShowPendingScheduledPropertyPopup()
        {
            if (_scheduledPropertyPopups.Count == 0 || PopupOpen || PropertyContractOpen || S.PendingEvent != null
                || S.IsWorking || S.IsGameOver || S.Racing || S.CityActivityExclusive || S.OpeningAgencyGuidePending
                || OpeningMealRestricted || _ctrl.Placing || _ctrl.PetFocusActive) return;
            var notice = _scheduledPropertyPopups.Dequeue();
            OpenPopup(notice.Title, notice.Body, notice.Cg);
        }

        private readonly Dictionary<string, (string entry, int count)> _repeatNotices = new();
        private int _repeatNoticeDay = -1;

        private readonly HashSet<string> _noticeAttention = new();
        private GameSession _noticeSession;

        // 红点是待关注的事。历史保留操作回执，同一日同一件事只占一个红点。
        private static string AttentionKey(string text)
        {
            if (text.EndsWith("空手走了。", StringComparison.Ordinal))
            {
                int start = text.IndexOf("有顾客想买", StringComparison.Ordinal);
                return (start > 0 ? text.Substring(0, start) : "") + "顾客缺货";
            }
            if (text.Contains("日历提醒") || text.Contains("邀请") || text.Contains("邀约") || text.Contains("来电") || text.Contains("通讯录")
                || text.Contains("介绍你认识") || text.Contains("转介绍") || text.Contains("报价单")
                || text.Contains("订单页") || text.Contains("明天 9 点") || text.Contains("约好")
                || text.Contains("合伙") || text.Contains("留货") || text.Contains("股东来信")) return text;
            foreach (var reason in NoticeRisks)
            {
                if (!text.Contains(reason)) continue;
                int split = text.IndexOf(" · ", StringComparison.Ordinal);
                return (split > 0 && split < 25 ? text.Substring(0, split) : "") + reason;
            }
            return null;
        }

        private static readonly string[] NoticeRisks =
        {
            "不足", "未完成", "即将", "到期", "逾期", "欠款", "欠薪", "强平", "强制平仓", "预警", "失败",
            "违约", "解约", "停业", "暂停营业", "破产", "离职", "断货", "售罄", "库存过低", "低于", "未能",
            "失效", "无法", "退市", "受伤", "生病", "危险", "缺少", "损坏", "被扣", "流拍", "待确认", "待处理"
        };

        private void RecordNotice(string message, string source, bool important)
        {
            int day = S?.Clock.Today.TotalDays ?? -1;
            if (_noticeSession != S)
            {
                _noticeSession = S;
                _unreadNotices = 0;
                _noticeHistory.Clear();
                _noticeFaces.Clear();
                if (S != null)
                    foreach (var previous in S.RecentNotices)
                    {
                        _noticeHistory.Add(previous.Text);
                        if (!string.IsNullOrEmpty(previous.Author)) _noticeFaces[previous.Text] = previous.Author;
                    }
                _pendingLetters.Clear();
                _noticeAttention.Clear();
                _repeatNotices.Clear();
            }
            if (day != _repeatNoticeDay)
            {
                _repeatNoticeDay = day;
                _repeatNotices.Clear();
                _noticeAttention.Clear();
            }
            var key = important ? source : AttentionKey(source);
            if (key != null && _noticeAttention.Add(key)) _unreadNotices++;
            var entry = (S == null ? "" : S.Clock.Now + "　") + message;
            int count = 1;
            if (_repeatNotices.TryGetValue(message, out var last) && _noticeHistory.Remove(last.entry))
            {
                _noticeFaces.Remove(last.entry);
                S?.RecentNotices.RemoveAll(item => item.Text == last.entry);
                count += last.count;
                entry += GameText.Format("  ·  今日 {0} 次", count);
            }
            _repeatNotices[message] = (entry, count);
            _noticeHistory.Add(entry);
            if (S != null)
            {
                S.RecentNotices.Add((entry, S.NoticeFriendId));
                if (S.RecentNotices.Count > 50) S.RecentNotices.RemoveAt(0);
            }
            if (S?.NoticeFriendId is string friend) _noticeFaces[entry] = friend;
            if (_noticeHistory.Count > 150)
            {
                _noticeFaces.Remove(_noticeHistory[0]);
                _noticeHistory.RemoveAt(0);
            }
        }

        private void OpenPopup(string title, string body, EventCgFrame cg, Action onClosed = null, bool requireConfirmation = false)
        {
            bool purchaseResult = title == GameSession.EmployeePurchaseDeliveryTitle || title == GameSession.EmployeePurchaseIncompleteTitle;
            string windowTitle = title;
#if UNITY_EDITOR
            if (_eventBatchCurrent == 126) windowTitle = $"#{_eventBatchCurrent:00} · {title}";
#endif
            string titlePrefix = windowTitle == title ? "" : windowTitle.Substring(0, windowTitle.Length - title.Length);
            _popups.Add(OpenWindow(windowTitle, cg != null ? 960 : purchaseResult ? 780 : 640, 440, w =>
            {
                w.TitleText.text = titlePrefix + GameText.Translate(title);
                if (cg != null) w.DialogIllustration = BuildEventCg(w.Content, cg, 300);
                Para(w.Content, Ui.EmphasizeReading(GameText.Dialogue(body)), purchaseResult ? 19 : 20);
                if (title.EndsWith("发来主线邀请", StringComparison.Ordinal))
                {
                    var actions = Ui.Row(w.Content, 48, 10);
                    Ui.Size(Ui.Button(actions, GameText.Translate("知道了"), w.Close, 18), 0, 48, 1);
                    Ui.Size(Ui.Button(actions, GameText.Translate("查看并回复邀请"), () => { w.Close(); OpenDistrictStory(); }, 20, Ui.ButtonHot), 0, 48, 2);
                }
                else if (title == GameSession.NpcRepaymentTitle)
                {
                    var actions = Ui.Row(w.Content, 48);
                    Ui.Size(Ui.Button(actions, GameText.Translate("查看现金流水"), () => { w.Close(); _ledgerFilter = 1; OpenLedger(); }, 20), -1, 48, 1);
                    Ui.Size(Ui.Button(actions, GameText.Translate("知道了"), w.Close, 20, Ui.ButtonHot), -1, 48, 1);
                }
                else Ui.Size(Ui.Button(w.Content, GameText.Translate("知道了"), w.Close, 20, Ui.ButtonHot), -1, 48);
            }, closable: !requireConfirmation, onClosed: onClosed, fitContent: true,
                openingSound: title is "快递到了" or "订单取消" ? null : Sfx.PopupAlert));
        }

        /// <summary>随机事件：必须选一个选项才能继续（不可关闭）。</summary>
        public void ShowEvent(EventDef def)
        {
            if (def == null || S?.PendingEvent != def) return;
            if (_ctrl.Placing) { _placementEvent = def; return; }
            if (_placementEvent == def) _placementEvent = null;
            if (S.IsWorking) { _workEvent = def; return; }
            var choices = def.Choices.Select((choice, index) => (Choice: choice, Index: index))
                .ToLookup(entry => entry.Choice.Selection?.Key);
            var selections = choices.Where(group => group.Key != null).ToArray();
            bool appointment = selections.Length > 0
                && selections.All(group => group.All(entry => entry.Choice.Appointment.HasValue));
            int selected = 0;
            string selectedPayment = null;
            EventChoice detailsChoice = null;
            int purchaseChoice = -1, purchaseQuantity = 1;
            int visibleChoices = choices[null].Count() + (selections.Length == 0 ? 0 : selections.Max(group => group.Count()));
            float width = !appointment && visibleChoices >= 6 ? 1060 : def.Cg != null ? 960 : 760;
            string titlePrefix = "";
#if UNITY_EDITOR
            if (_eventBatchCurrent > 0) titlePrefix = $"#{_eventBatchCurrent:00} · ";
#endif
            OpenWindow(def.Title, width, 500, w =>
            {
                if (S == null || S.PendingEvent != def)
                {
                    w.Close();
                    return;
                }
                w.TitleText.text = titlePrefix + GameText.Render(def.Title, def.TitleTemplate);
                if (purchaseChoice >= 0)
                {
                    BuildOnlinePurchase(w, purchaseChoice);
                    return;
                }
                if (def.Cg != null) w.DialogIllustration = BuildEventCg(w.Content, def.Cg, appointment ? 228 : 300);
                if (appointment)
                {
                    BuildAppointment(w);
                    return;
                }
                Para(w.Content, Ui.EmphasizeReading(GameText.Render(def.Body, def.BodyTemplate)), 20);
                if (selections.Length > 0)
                {
                    var selector = Ui.Row(w.Content, 42, 10);
                    var prompt = Ui.Label(selector, GameText.Translate(def.SelectionPrompt ?? "请选择"), 17, color: Ui.Dim);
                    Ui.Size(prompt, Mathf.Max(96, prompt.preferredWidth + 8));
                    Ui.Size(Ui.Choice(selector, selections.Select(group => GameText.Translate(group.First().Choice.Selection.Value.Label)),
                        selected, index => { selected = index; detailsChoice = null; w.RequestRebuild(); }), 0, 42, 1).name = "EventChoiceSelection";
                }
                var entries = selections.Length > 0 ? selections[selected].Concat(choices[null]).ToArray() : choices[null].ToArray();
                int columns = entries.Length >= 6 || def.Id.StartsWith("scheduled-", StringComparison.Ordinal) ? 2 : 1;
                for (int first = 0; first < entries.Length; first += columns)
                {
                    var group = entries.Skip(first).Take(columns);
                    var parent = columns == 2 && first + 1 < entries.Length ? Ui.Row(w.Content, -1, 8) : w.Content;
                    foreach (var (choice, index) in group)
                    {
                        bool enabled = S.IsChoiceEnabled(choice);
                        string label = choice == detailsChoice ? GameText.Translate("收起详情") : GameText.Render(choice.Text, choice.TextTemplate);
                        if (choice.OutcomePreview != null)
                            label += $"\n<size=15>{GameText.Render(null, choice.OutcomePreview)}</size>";
                        if (!enabled && !string.IsNullOrEmpty(choice.DisabledReason))
                            label += $"\n<size=15><color=#9C4634>{GameText.Render(choice.DisabledReason, choice.DisabledReasonTemplate)}</color></size>";
                        var button = Ui.Button(parent, label, () => SelectChoice(w, index), 19, interactable: enabled);
                        Ui.VList((RectTransform)button.transform, 0, 8, expandHeight: true);
                        Ui.Size(button, 0, -1, 1).GetComponent<LayoutElement>().minHeight = 44;
                    }
                    if (detailsChoice != null && group.Any(entry => entry.Choice == detailsChoice))
                    {
                        var details = Ui.FlatPanel(w.Content, "EventInlineDetails", Ui.PanelBg2).rectTransform;
                        Ui.VList(details, 0, 12);
                        Para(details, Ui.EmphasizeReading(GameText.Render(detailsChoice.Details, detailsChoice.DetailsTemplate)), 18);
                    }
                }
            }, true, false, fitContent: true,
                // 其他窗口发起行程时会收起对话框。未做决定的事件须在下一次空闲时恢复，否则会一直禁止存档。
                onClosed: () => { if (S?.PendingEvent == def) _placementEvent = def; },
                openingSound: def.Cg?.Background == "event_phone_message" ? Sfx.MessageIn : Sfx.PopupAlert);

            void SelectChoice(Window w, int index)
            {
                if (S?.PendingEvent != def) return;
                var choice = def.Choices[index];
                if (!S.IsChoiceEnabled(choice)) return;
                if (choice.OnlinePurchase.HasValue)
                {
                    purchaseChoice = index;
                    w.ResetScrollOnRebuild = true;
                    w.Rebuild();
                }
                else if (choice.Details == null)
                {
                    if (choice.Conversation.HasValue)
                    {
                        if (!S.ResolveEventConversation(index, out var reply, GameText.Render)) return;
                        w.Close();
                        if (!S.IsGameOver) OpenActivityReply(reply.PersonId, reply.Text, "继续");
                        return;
                    }
                    bool scratchLottery = def.Id == "money_win_lottery";
                    int? previousTicket = scratchLottery ? S.ScratchTicket?.Id : null;
                    if (!S.ResolveEvent(index, 0, GameText.Render)) return;
                    w.Close();
                    if (scratchLottery && S.ScratchTicket is { Paid: false } ticket && ticket.Id != previousTicket)
                        OpenEventScratch();
                }
                else
                {
                    detailsChoice = detailsChoice == choice ? null : choice;
                    w.Rebuild();
                }
            }

            void BuildOnlinePurchase(Window w, int index)
            {
                var (part, destination, maxQuantity) = def.Choices[index].OnlinePurchase.Value;
                var product = Ui.Row(w.Content, 54, 10);
                ItemPortrait(product, part.Id, 50);
                Ui.Size(Ui.Label(product, GameText.Translate(part.Name), 22), 0, 54, 1);
                Line(w.Content, GameText.Format("送到 {0} · 次日 10:00 · 本次限购 {1} 件", S.ShopTitle(destination), maxQuantity), 17, Ui.Dim);
                var quantity = Ui.Row(w.Content, 42, 10);
                var quantityLabel = Ui.Label(quantity, GameText.Translate("采购数量"), 18);
                Ui.Size(quantityLabel, Mathf.Max(94, quantityLabel.preferredWidth + 8));
                var prices = Line(w.Content, "", 18);
                var status = Line(w.Content, "", 17);
                status.Tip(() => S != null && GameText.UsesCompactAmount(S.Ledger.Balance)
                    ? GameText.Amount(S.Ledger.Balance) : null);
                var actions = Ui.Row(w.Content, 46, 8);
                Ui.FitButtonWidth(Ui.Button(actions, GameText.Translate("返回上一页"), () =>
                {
                    purchaseChoice = -1;
                    w.ResetScrollOnRebuild = true;
                    w.Rebuild();
                }, 18), 46);
                var pay = Ui.Size(Ui.Button(actions, "", null, 19, Ui.ButtonHot), 0, 46, 1);
                var payText = pay.GetComponentInChildren<Text>();
                pay.onClick.AddListener(() =>
                {
                    if (S?.PendingEvent != def) return;
                    if (S.ResolveEvent(index, purchaseQuantity, GameText.Render)) w.Close();
                    else Refresh();
                });
                PurchaseQuantity(w, quantity, "eventOnlinePurchase", purchaseQuantity, 1, maxQuantity,
                    value => purchaseQuantity = (int)value, changed: _ => Refresh(), trackWidth: 0);
                Refresh();
                w.RefreshQuantityContent = Refresh;

                void Refresh()
                {
                    var quote = S.QuoteOnlinePartOrder(part, purchaseQuantity, destination, maxQuantity);
                    prices.text = GameText.Format("单价 {0} · 运费 {1}", quote.UnitPrice, Online1788.ShippingFee)
                        + (quote.Discount.IsPositive ? " · " + GameText.Format("采购券减 {0}", quote.Discount) : "");
                    status.text = GameText.Translate(quote.Blocker) ?? GameText.Format("可用现金 {0}", GameText.CompactAmount(S.Ledger.Balance));
                    status.color = quote.Blocker == null ? Ui.Dim : Ui.Warn;
                    payText.text = GameText.Format("确认付款 · {0}", quote.Total);
                    pay.interactable = quote.Blocker == null;
                }
            }

            void BuildAppointment(Window w)
            {
                Para(w.Content, Ui.EmphasizeReading(GameText.Render(def.Body, def.BodyTemplate)), 19);
                var packages = Ui.Row(w.Content, 42, 6);
                var packageLabel = Ui.Label(packages, GameText.Translate("套餐"), 17, color: Ui.Dim);
                Ui.Size(packageLabel, Mathf.Max(84, packageLabel.preferredWidth + 8), -1);
                for (int i = 0; i < selections.Length; i++)
                {
                    int index = i;
                    string label = GameText.Translate(selections[i].First().Choice.Selection.Value.Label);
                    Ui.Size(Ui.Button(packages, label, () =>
                    {
                        if (selected == index) return;
                        selected = index;
                        w.Rebuild();
                    }, 18, Ui.SelectedButton(selected == i)), -1, 42, 1).name = "EventAppointmentPackage_" + i;
                }

                var options = selections[selected].ToArray();
                var chosen = options.FirstOrDefault(item => item.Choice.Appointment.Value.Payment == selectedPayment);
                if (chosen.Choice == null) chosen = options[0];
                selectedPayment = chosen.Choice.Appointment.Value.Payment;
                var payment = Ui.Row(w.Content, 42, 6);
                var paymentLabel = Ui.Label(payment, GameText.Translate("谁付钱"), 17, color: Ui.Dim);
                Ui.Size(paymentLabel, Mathf.Max(84, paymentLabel.preferredWidth + 8), -1);
                foreach (var item in options)
                {
                    string label = item.Choice.Appointment.Value.Payment;
                    Ui.Size(Ui.Button(payment, GameText.Translate(label), () =>
                    {
                        if (selectedPayment == label) return;
                        selectedPayment = label;
                        w.Rebuild();
                    }, 17, Ui.SelectedButton(selectedPayment == label)), -1, 42, 1).name = "EventAppointmentPayment_" + item.Index;
                }

                var details = chosen.Choice.Appointment.Value;
                bool available = S.IsChoiceEnabled(chosen.Choice);
                string fare = details.AskHost ? GameText.Translate("对方同意后免费") : GameText.Format("到场付 {0}", details.Price);
                string duration = GameText.Format("{0} 分钟", details.Minutes);
                string summary = available ? $"{EventAppointmentTime(details.Start)} · {duration} · {fare}"
                    : $"{duration} · {fare} · {GameText.Translate(chosen.Choice.DisabledReason)}";
                Para(w.Content, summary, 19, available ? Ui.Accent : Ui.Warn).name = "EventAppointmentSummary";
                if (details.Note != null) Para(w.Content, GameText.Translate(details.Note), 16, Ui.Dim);
                Ui.Size(Ui.Button(w.Content, GameText.Translate(details.AskHost ? "商量请客" : "确认预约"), () => SelectChoice(w, chosen.Index),
                    20, Ui.ButtonHot, available), -1, 46).name = "EventAppointmentConfirm";

                var secondary = Ui.Row(w.Content, 36, 6);
                foreach (var entry in choices[null])
                    Ui.Size(Ui.Button(secondary, GameText.Translate(entry.Choice.Text), () => SelectChoice(w, entry.Index),
                        16, Ui.ButtonBg, S.IsChoiceEnabled(entry.Choice)), -1, 36, 1);
            }
        }

        private string EventAppointmentTime(long start)
        {
            var time = new GameTimestamp(start);
            int days = time.Date.TotalDays - S.Clock.Today.TotalDays;
            string hour = $"{time.MinuteOfDay / 60:00}:{time.MinuteOfDay % 60:00}";
            return days == 0 ? GameText.Format("今天 {0}", hour) : days == 1 ? GameText.Format("明天 {0}", hour) : time.ToString();
        }

        /// <summary>开局介绍。</summary>
        public void ShowIntro(bool cinematicSeen = false)
        {
            if (cinematicSeen && OpeningMealIntroPending) S.Flags.Add(OpeningMealIntroSeen);
            if (S.OpeningMealTutorialPending) { UpdateOpeningMealGuide(); return; }
            OpenWindow(L("welcome"), 740, 460, w =>
            {
                MenuTitle(w, "welcome");
                Para(w.Content, L(S.HasShop ? "intro_existing" : "intro_body"), 20);
                Para(w.Content, L("intro_move"), 18);
                Para(w.Content, L("intro_tasks"), 17, Ui.Accent);
                Ui.Size(Ui.Button(w.Content, L("begin_business"), w.Close, 20, Ui.ButtonHot), -1, 50);
            });
        }
    }
}
