using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using PCShopSell.Core.Home;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Core.Shop;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private Image _questPanel;
        private Action _breakDetails, _dismissBreak;
        private Text _questHeading, _questTitle, _questProgress, _questText, _questActionText;
        private RectTransform _questProgressBar, _questProgressFill, _questDetails;
        private Button _questActionButton;
        private Action _questAction;
        private Place _trackedQuestTravelDestination;
        private string _trackedQuestTravelLesson;
        private string _questSeen;
        private string _displayedQuestId, _journalSelectedId;
        private string _defaultTrackerQuestId, _taskTrackingOverride;
        private bool _journalHistory;
        private bool _questInitialized;
        private Window _questWindow;
        private Window _questPopup;
        private bool _questHidden;
        private QuestDef _pendingNext;
        private const string QuestAnnouncementSeenPrefix = "tutorial:announced:";
        private const string OpeningMallTravelLabel = "前往家具城";

        /// <summary>是否显示任务公告（冒烟脚本可关闭）。</summary>
        public bool QuestPopups = true;

        public void ResetGuideState()
        {
            // 新开或读档时，别让上一个存档的营业、邀约提示留在屏幕上。
            for (int i = _toasts.Count - 1; i >= 0; --i) RemoveToastAt(i);
            _pendingLetters.Clear();
            _purchaseDrafts.Clear();
            _openingCounterPendingAction = null;
            _openingCounterRejectedAction = null;
            _scheduledPropertyPopups.Clear();
            _stockMarketPopups.Clear();
            _placementAnnouncements.Clear();
            _placementEvent = null;
            _trackedQuestTravelDestination = null;
            _trackedQuestTravelLesson = null;
            RequiredTravelGuideVisible = false;
            _questSeen = null;
            _displayedQuestId = _journalSelectedId = null;
            _defaultTrackerQuestId = _taskTrackingOverride = null;
            _journalHistory = false;
            _questInitialized = false;
            _questWindow = null;
            _questPopup = null;
            _questHidden = false;
            _pendingNext = null;
            _businessTab = 0;
            _competitionPreviewKind = RetailShopTypes.Default;
        }

        private void BuildQuestTracker(Transform root)
        {
            _questPanel = Ui.PaperPanel(root, "QuestTracker", Ui.NoteStock, lifted: true);
            _questPanel.rectTransform.Anchor(0, 1, 0, 1, 16, -332, -420, 88);
            Ui.Trim(_questPanel.rectTransform, "TaskPaperEdge", Ui.FlatWellEdge, 1);
            var rail = Ui.Panel(_questPanel.transform, "TaskRail", LaneGreen);
            rail.rectTransform.Anchor(0, 0, 0, 1, 1, 8, -4, 8);
            rail.raycastTarget = false;

            _questHeading = Ui.Label(_questPanel.transform, "", 17, color: Ui.Accent);
            _questHeading.fontStyle = FontStyle.Bold;
            _questHeading.rectTransform.Anchor(0, 1, 1, 1, 16, -37, 46, 10);
            _questTitle = Ui.Label(_questPanel.transform, "", 22);
            _questTitle.fontStyle = FontStyle.Bold;
            _questTitle.resizeTextForBestFit = true;
            _questTitle.resizeTextMinSize = 16;
            _questTitle.resizeTextMaxSize = 22;
            _questTitle.rectTransform.Anchor(0, 1, 1, 1, 16, -70, 16, 37);
            _questProgress = Ui.Label(_questPanel.transform, "", 16, color: Ui.Good);
            _questProgress.rectTransform.Anchor(0, 1, 1, 1, 16, -96, 16, 72);
            _questProgressBar = Ui.Panel(_questPanel.transform, "QuestProgressTrack", Ui.PanelBg2).rectTransform;
            _questProgressBar.Anchor(0, 1, 1, 1, 16, -109, 16, 102);
            _questProgressFill = Ui.Panel(_questProgressBar, "QuestProgressFill", Ui.Good).rectTransform;
            _questText = Ui.Label(_questPanel.transform, "", 17, TextAnchor.UpperLeft);
            _questText.rectTransform.Anchor(0, 0, 1, 1, 16, 58, 16, 76);
            _questText.verticalOverflow = VerticalWrapMode.Truncate;

            _questActionButton = Ui.Button(_questPanel.transform, "", ActivateQuestAction, HudActionCaptionSize, Ui.ButtonHot);
            Ui.UseCaptionWeight(_questActionButton, FontStyle.Normal);
            _questActionButton.name = "QuestPrimaryAction";
            _questActionText = _questActionButton.GetComponentInChildren<Text>();
            ((RectTransform)_questActionButton.transform).Anchor(0, 0, .74f, 0, 14, 10, 4, -56);
            var help = Ui.Button(_questPanel.transform, GameText.Translate("详情"), OpenTrackedQuestDetails, HudActionCaptionSize);
            _questDetails = ((RectTransform)help.transform).Anchor(.74f, 0, 1, 0, 4, 10, 14, -56);
            var close = Ui.Button(_questPanel.transform, "×", () =>
            {
                if (_dismissBreak != null) _dismissBreak();
                else if (_displayedQuestId is GameSession.BarStockInviteKind or "venue_sponsorship")
                    S.SetSocialGuideAside(_displayedQuestId, true);
                else _questHidden = true;
                UpdateQuestTracker();
            }, 20);
            ((RectTransform)close.transform).Anchor(1, 1, 1, 1, -46, -46, 6, 6);
            close.Tip("收起任务条（顶栏“任务”按钮可重新打开）");
            _questPanel.gameObject.SetActive(false);
        }

        private void ActivateQuestAction()
        {
            bool guidedTravel = RequiredTravelGuideVisible;
            if (guidedTravel && _requiredGuideTarget != _questActionButton) return;
            _questAction?.Invoke();
            if (guidedTravel) UpdateFirstUseGuide();
        }

        /// <summary>顶栏“任务”按钮：打开任务日志，并重新显示左上角的任务条。</summary>
        public void OpenQuests()
        {
            _questHidden = false;
            OpenQuestWindow();
        }

        /// <summary>冒烟截图用：弹出“完成了租铺任务、接下来去家具城”的任务完成窗口。</summary>
        public void DebugQuestPopup() => OpenQuestPopup(Quests.Get("rent"), Quests.Get("mall"));

        public string QuestTrackerText => _questPanel != null && _questPanel.gameObject.activeSelf
            ? string.Join("\n", _questHeading.text, _questTitle.text, _questProgress.text, _questText.text) : null;
        public void DebugRefreshQuests() => UpdateQuestTracker();

        private bool QuestAnnouncementOpen => _questPopup?.Closed == false;
        private bool QuestAnnouncementBlocksGuide => QuestAnnouncementOpen || (QuestPopups && S.PendingQuestCompletion() != null);

        private void UpdateQuestTracker()
        {
            if (_questPanel == null) return;
            _displayedLead = null;
            if (_breakDetails != null)
            {
                _breakDetails = _dismissBreak = null;
                _questDetails.GetComponentInChildren<Text>().text = GameText.Translate("详情");
            }
            _displayedQuestId = null;
            _trackedQuestTravelDestination = null;
            _trackedQuestTravelLesson = null;
            if (OpeningMealPreludePending || S.PendingShopKindPlaceId != null) { _questPanel.gameObject.SetActive(false); return; }
            QuestDef q = GuideQuestForLanguage();
            bool openingGuidesFinished = S.OpeningGuidesFinished;
            bool barGuide = q?.Target == QuestTarget.BarStockInvite;
            bool requiredVenueGuide = barGuide || q?.Target == QuestTarget.VenueSponsorship;
            var district = S.CurrentDistrictNode;
            string invitation = S.DistrictInvitationText(GameText.Format);
            bool districtTracked = !requiredVenueGuide && (district != null || invitation != null);
            // A shop the player just signed is more immediate than buying a phone.
            // Keep the lesson in the journal, and restore it when preparation is done or dismissed.
            bool optionalErrand = q?.Id is "phone" or "qr" or "scooter" or "bank_securities";
            var branch = !districtTracked && !S.FirstChapterTrialCompleted && !_questHidden && _taskTrackingOverride == null
                && (q == null || optionalErrand || q.Id == "second_shop") && S.MyShopCount == 2 && !S.Flags.Contains("shop:branch-card-dismissed")
                ? S.EarlyBranchGuide(QuestFormatter) : null;
            string noticeId = districtTracked ? district?.Id : branch != null || S.FirstChapterTrialCompleted && !requiredVenueGuide ? null : q?.Id;
            _defaultTrackerQuestId = districtTracked ? district?.Id ?? DistrictInvitationJournalId : q?.Id;
            QuestDef done = S.PendingQuestCompletion();
            bool quietOpening = S.StreetOpening && !openingGuidesFinished;
            while (done != null && (quietOpening && IsOpeningMilestone(done.Id) || done.Id is "phone" or "qr"))
            {
                if (QuestPopups && done.Id == "sale") ShowOpeningReceipt();
                S.ConfirmQuestCompletion(done.Id);
                done = S.PendingQuestCompletion();
            }
            if (!QuestPopups)
            {
                while (done != null)
                {
                    S.ConfirmQuestCompletion(done.Id);
                    done = S.PendingQuestCompletion();
                }
            }
            // A reward saved during the handoff must be shown before announcing the next task.
            if (!_questInitialized && openingGuidesFinished && done == null && noticeId != null)
                S.Flags.Add(QuestAnnouncementSeenPrefix + noticeId);
            bool noticeChanged = _questInitialized ? _questSeen != noticeId : openingGuidesFinished && done != null;
            if (noticeChanged && !S.IsGameOver)
            {
                _pendingNext = null;
                if (barGuide) _questHidden = false;
                if (!barGuide && noticeId != null && !(quietOpening && IsOpeningMilestone(noticeId)) && (done == null || openingGuidesFinished)
                    && (!openingGuidesFinished || noticeId != "community.intro"
                        && !S.Flags.Contains(QuestAnnouncementSeenPrefix + noticeId)))
                {
                    QuestDef next = districtTracked
                        ? new QuestDef { Id = district.Id, Title = district.Title, Short = district.Objective }
                        : q;
                    if (next.Id is "phone" or "qr" or "scooter") S.Flags.Add(QuestAnnouncementSeenPrefix + next.Id);
                    else if (QuestPopups && (openingGuidesFinished || !next.QuietTransition)) _pendingNext = next;
                    else
                    {
                        if (openingGuidesFinished) S.Flags.Add(QuestAnnouncementSeenPrefix + next.Id);
                        Toast(GameText.Format("新任务：{0}", GameText.Translate(next.Title)));
                    }
                }
            }
            _questInitialized = true;
            _questSeen = noticeId;
            if (S.OpeningAgencyGuidePending && _pendingNext?.Id == "rent") _pendingNext = null;

            bool canAnnounce = !MainMenuOpen && !OpeningMealRestricted && !S.IsGameOver && !S.IsWorking
                && !S.Racing && !S.CityActivityExclusive && !FishingInputActive && !OnsiteInputActive
                && !_ctrl.Placing && !_ctrl.PetFocusActive && !PopupOpen && !QuestAnnouncementOpen
                && !PropertyContractOpen && _propertyContractPopups.Count == 0
                && S.PendingShopKindPlaceId == null && S.PendingEvent == null;
            if (done != null)
            {
                if (!openingGuidesFinished) _pendingNext = null;
                _questPanel.gameObject.SetActive(false);
                if (canAnnounce)
                {
                    SoundFx.Play(Sfx.Success);
                    OpenQuestPopup(Quests.ForShop(done, S, QuestFormatter), null, () => S.ConfirmQuestCompletion(done.Id));
                }
                return;
            }
            if (_pendingNext != null && canAnnounce && !AnyModalOpen && !S.RequiredTutorialPaused && !S.OpeningAgencyGuidePending)
            {
                if (openingGuidesFinished)
                    S.Flags.Add(QuestAnnouncementSeenPrefix + _pendingNext.Id);
                OpenQuestPopup(null, _pendingNext);
                _pendingNext = null;
            }

            // A venue dialog or settlement already owns the next action. Keep opening lessons intact.
            if (AnyModalOpen && (openingGuidesFinished || S.QuestCompleted("hire")) && !S.RequiredTutorialPaused)
            {
                _questPanel.gameObject.SetActive(false);
                return;
            }
            bool showMallTravel = q?.Id == "mall" && S.OpeningMallTravelPending;
            bool showRenovationTravel = S.OpeningRenovationStep == OpeningRenovationLesson.Travel;
            if (!barGuide && !showMallTravel && !showRenovationTravel && !OpeningMealRestricted && !S.RequiredTutorialPaused
                && !S.OpeningAgencyGuidePending && !S.IsGameOver && !_ctrl.Placing && S.PendingEvent == null
                && (_taskTrackingOverride == null || _taskTrackingOverride != _defaultTrackerQuestId))
            {
                var tasks = EventJournalTasks().ToArray();
                var eventTask = tasks.FirstOrDefault(task => task.Id == _taskTrackingOverride);
                if (eventTask == null)
                {
                    _taskTrackingOverride = null;
                    eventTask = tasks.FirstOrDefault(task => task.AutoTrack);
                }
                if (eventTask != null)
                {
                    _displayedQuestId = eventTask.Id;
                    _questPanel.gameObject.SetActive(!_questHidden);
                    SetQuestCard("事件任务", eventTask.Title, eventTask.Next, EventQuestLocation(eventTask), eventTask.Progress,
                        eventTask.ActionLabel, eventTask.Action);
                    return;
                }
            }
            if (!requiredVenueGuide && !showMallTravel && !showRenovationTravel && !S.FirstChapterTrialCompleted && S.IsOwnedVenue(S.CurrentPlace))
            {
                _questPanel.gameObject.SetActive(!_questHidden && !S.IsGameOver && !_ctrl.Placing);
                SetQuestCard("场馆经营", S.VenueBusinessName(S.CurrentPlace), "设置价格和营业时间，安排值守后开启接客。",
                    "顾客到场后付费，老板自用免费。", null, "场馆管理", () => OpenVenueManagement(S.CurrentPlace));
                return;
            }
            // 继续刷新任务进度和强制教学；目标窗口已经打开时，外层不再提示打开同一个窗口。
            if (!districtTracked && branch == null && q != null && !showMallTravel && !showRenovationTravel &&
                ((q.Target == QuestTarget.Cooker && _ctrl.InHome && AnyModalOpen) ||
                 (S.InPlayerShop && DockOpen &&
                    ((q.Id == "place" && _tab == ShopTab.Renovate) ||
                     (q.Id == "shelf" && _tab == ShopTab.Stock) ||
                     (q.Id == "sale" && !S.IsRenovating && _tab == ShopTab.Counter &&
                      (S.PlayerShop.Queue.Count > 0 || S.RetailKind == "restaurant" && S.SpecialBusiness(S.CurrentShop.Place.Id).Orders.Any(o => !o.IsFishOrder)))))))
            {
                _questPanel.gameObject.SetActive(false);
                return;
            }
            bool hasCard = q != null || district != null || invitation != null || S.FirstChapterTrialCompleted;
            bool freeTime = !requiredVenueGuide && !districtTracked && !S.FirstChapterTrialCompleted && _taskTrackingOverride == null
                && (optionalErrand || q?.Id is "second_shop" or "third_shop") && !S.HasPendingStorefront;
            // Give the first sale guide a useful action before the visitor arrives.
            if (!_questHidden && !_ctrl.Placing && !S.IsGameOver && !S.RequiredTutorialPaused && !S.CityActivityExclusive
                && !S.IsWorking && !S.Racing && S.Trip == null && S.CityIntent == null && S.PendingEvent == null
                && S.PendingShopKindPlaceId == null && _taskTrackingOverride == null && branch == null
                && (!hasCard || freeTime || !districtTracked && q?.Id == "sale" && S.InPlayerShop)
                && S.ActionableFriend(S.InPlayerShop ? S.CurrentShop : null) is { Ready: false } lead
                && ShowLeadCard(lead))
            {
                _questPanel.gameObject.SetActive(true);
                return;
            }
            if ((!hasCard || branch != null || freeTime) && !_questHidden && !S.IsGameOver && !_ctrl.Placing && !S.RequiredTutorialPaused
                && !S.CityActivityExclusive && !S.IsWorking && !S.Racing && S.Trip == null && S.CityIntent == null
                && S.PendingEvent == null && S.PendingShopKindPlaceId == null && TryShowBreakCard(branch, !hasCard))
            {
                _questPanel.gameObject.SetActive(true);
                return;
            }
            // The next chapter starts tomorrow. Keep the promised return trip visible until then.
            if (!hasCard && S.InPlayerShop && S.NeighborhoodRetail && S.NeighborVisited && TryShowShopPriority(null))
            {
                _questPanel.gameObject.SetActive(!_questHidden && !S.IsGameOver && !_ctrl.Placing);
                return;
            }
            bool visible = hasCard
                && (!_questHidden || showMallTravel || showRenovationTravel) && !S.IsGameOver && !_ctrl.Placing;
            _questPanel.gameObject.SetActive(visible);
            if (!hasCard || S.IsGameOver || _ctrl.Placing) return;
            _displayedQuestId = _defaultTrackerQuestId;
            if (S.FirstChapterTrialCompleted && !requiredVenueGuide)
                SetQuestCard("试玩完成", "旧塔经营目标已达成", "可以继续在旧塔经营。", progress: "5 家店 · 100 万元自有现金 · 无贷款");
            else if (q != null && TryShowShopPriority(q)) return;
            else if (showMallTravel)
                SetQuestCard("当前任务", q.Title, q.Short, GuideLocation(q.Target, q.GuideDestination),
                    progress: ProgressOf(q),
                    actionLabel: OpeningMallTravelLabel, action: S.StartOpeningMallTravel, travelDestination: S.OpeningFurnitureMall);
            else if (showRenovationTravel)
                SetQuestCard("当前任务", q.Title, q.Short, "到店后打开「装修」。", progress: ProgressOf(q),
                    actionLabel: "前往店铺", action: S.StartOpeningRenovationTravel, travelDestination: S.OpeningRenovationTravelDestination);
            else if (districtTracked && district != null) UpdateDistrictQuestCard(district);
            else if (districtTracked) SetQuestCard("主线 · 等待联系", "等待街区引荐", invitation,
                "引荐条件已达成");
            else
            {
                var (label, action, travel) = QuestAction(q.Target, q.GuideDestination);
                if (q.Id == "sale" && S.IsRenovating && S.CarryingOpeningStock)
                {
                    if (!S.InPlayerShop) (label, action, travel) = QuestPlaceAction("回店入库", S.PlayerShopPlace);
                    else
                    {
                        label = S.RetailKind == "computer" ? "配件入库" : "首批货入库";
                        action = () => { if (S.RetailKind == "computer") PutPartsAway(); else if (S.StoreOpeningSupplies()) RebuildDock(); };
                    }
                }
                else if (q.Id == "sale" && S.IsRenovating && q.Target == QuestTarget.Bed && !MarketFriendHere)
                    label = S.CanSleepAt(S.CurrentPlace) ? "准备明早开张" : "回家休息";
                string heading = q.Target == QuestTarget.CommunityGoal ? "主线目标"
                    : requiredVenueGuide ? "可选 · 关闭后继续经营" : "当前任务";
                string next = q.Target == QuestTarget.RacingEnrollment ? S.RacingQualificationBlocker ?? q.Short : q.Short;
                if (q.Id == "sale" && S.IsRenovating && q.Target == QuestTarget.Bed && !MarketFriendHere && S.Clock.MinuteOfDay < 18 * 60)
                {
                    heading = "明早开张";
                    next = "店里已备好货。天还早，可以在镇上逛逛。";
                    (label, action, travel) = ("看看小镇", OpenLakeMap, null);
                }
                if (q.Id == "third_shop" && _taskTrackingOverride == null && S.MyShopCount == 2
                    && S.MyShops.Any(store => store.Lease?.SignedDay >= S.Clock.Today.TotalDays - 3))
                {
                    heading = "两店经营";
                    next = S.MyShops.Any(store => store.RetailKind == "secondhand") && S.MyShops.Any(store => store.RetailKind == "computer")
                        ? "买新配件的客人，会把拆机件带到旧物店估价。" : "一起玩过的店员，能把客人介绍到另一家店。";
                    SetQuestCard(heading, "先让两家店站稳脚跟", next, actionLabel: "看看两家店", action: OpenStoreManagement);
                    return;
                }
                if (q.Target == QuestTarget.BankSecurities && S.AtBank)
                    next = "点借款旁的问号查看说明，再打开「证券交易」。";
                bool preparing = q.Id == "sale" && S.IsRenovating;
                SetQuestCard(heading, q.Title, next, preparing ? $"营业时间 · {Ui.Hm(S.PlayerShop.OpenMinute)} 开门" : GuideLocation(q.Target, q.GuideDestination),
                    preparing ? null : ProgressOf(q)?.Split('\n')[0], label, action,
                    completion: ExpansionProgress(q), travelDestination: travel, travelQuestId: preparing ? null : q.Id);
            }
        }

        private void SetQuestCard(string heading, string title, string next, string status = null, string progress = null,
            string actionLabel = null, Action action = null, float? completion = null, Place travelDestination = null,
            string travelQuestId = null, string friend = null, string product = null)
        {
            LetterArt(friend, product);
            _trackedQuestTravelDestination = travelDestination;
            _trackedQuestTravelLesson = !S.OpeningGuidesFinished && travelDestination != null && travelQuestId != null
                ? $"tutorial:quest-shortcut:{travelQuestId}:{travelDestination.Id}" : null;
            bool showProgress = !string.IsNullOrEmpty(progress);
            title = GameText.Translate(title);
            // 任务换了：任务条晃一下提醒；同一任务内进度条平滑推进。
            bool newQuest = !string.IsNullOrEmpty(_questTitle.text) && _questTitle.text != title && _questPanel.gameObject.activeInHierarchy;
            _questHeading.text = GameText.Translate(heading);
            _questTitle.text = title;
            _questProgress.text = GameText.Translate(progress) ?? "";
            _questProgressBar.gameObject.SetActive(completion.HasValue);
            if (completion.HasValue) SetQuestFill(Mathf.Clamp01(completion.Value), newQuest);
            if (newQuest) { UiFx.Shake(_questPanel.transform); UiFx.Pop(_questPanel.transform, .03f, .3f); }
            float textTop = completion.HasValue ? 116 : showProgress ? 99 : 77;
            _questText.rectTransform.offsetMax = new Vector2(-16, -textTop);
            _questText.text = QuestPaperInk(next)
                + (string.IsNullOrEmpty(status) ? "" : $"\n<size=15><color=#{ColorUtility.ToHtmlStringRGB(Ui.Dim)}>{GameText.Translate(status)}</color></size>");
            float textHeight = Mathf.Max(60, Mathf.Ceil(_questText.preferredHeight) + 4);
            _questPanel.rectTransform.offsetMin = new Vector2(16, -(QuestTrackerTop + textTop + 58 + textHeight));
            _questAction = action;
            _questActionText.text = GameText.Translate(actionLabel) ?? "";
            bool hasAction = action != null;
            if (_questActionButton.gameObject.activeSelf != hasAction)
            {
                _questActionButton.gameObject.SetActive(hasAction);
                _questDetails.Anchor(hasAction ? .74f : 0, 0, 1, 0, hasAction ? 4 : 14, 12, 14, -49);
            }
            RefreshToastPlacement();
        }

        private float _questFillShown, _questFillTarget = -1;
        private int _questFillSerial;

        private void SetQuestFill(float value, bool jump)
        {
            if (!UiFx.Enabled || jump || _questFillTarget < 0)
            {
                _questFillShown = _questFillTarget = value;
                _questProgressFill.Anchor(0, 0, value, 1);
                return;
            }
            if (Mathf.Approximately(_questFillTarget, value)) return;
            float from = _questFillShown;
            _questFillTarget = value;
            int serial = ++_questFillSerial;
            UiFx.Run(_questProgressFill, .35f, p =>
            {
                if (serial != _questFillSerial) return;
                _questFillShown = Mathf.Lerp(from, value, UiFx.OutCubic(p));
                _questProgressFill.Anchor(0, 0, _questFillShown, 1);
            });
        }

        private static string QuestPaperInk(string text) => Ui.EmphasizeReading(GameText.Quest(text)?.Replace("<color=#FFC966>", "<color=#80551F>"));

        private static Func<string, object[], string> QuestFormatter =>
            MenuLocalization.Current == GameLanguage.Chinese ? null : GameText.Format;

        private QuestDef GuideQuestForLanguage() => S.CurrentQuest(QuestFormatter);

        private void RefreshQuestLanguage()
        {
            if (_questTitle == null) return;
            _questHeading.font = _questTitle.font = _questProgress.font = _questText.font = _questActionText.font = Ui.Font;
            var details = _questDetails.GetComponentInChildren<Text>();
            details.font = Ui.Font;
            details.text = GameText.Translate("详情");
            UpdateQuestTracker();
        }

        private string LocalizedQuestReward(QuestDef quest, bool completed = false) =>
            QuestPaperInk(quest.RewardText(S, completed, cash => GameText.Format("现金 {0}", cash)));

        private void OpenTrackedQuestDetails()
        {
            if (_breakDetails != null) _breakDetails();
            else OpenQuestWindow();
        }

        // Use the existing tracker between milestones. Dismissing a lead never rejects the order.
        private bool TryShowBreakCard(QuestDef branch, bool includeListing)
        {
            if (!S.HasShop || !S.QuestCompleted("hire")) return false;
            if (branch == null && S.ShopSuggestionAfterDay <= S.Clock.Today.TotalDays)
            {
                if (TryShowTownLead(ordersOnly: true))
                {
                    _dismissBreak = S.SetShopSuggestionAside;
                    _breakDetails = OpenStoreManagement;
                    return true;
                }
                if (TryShowTodayLoss()) return true;
            }
            if (S.InPlayerShop && S.CurrentShop.Sim.ActiveCustomers.Any(c => !string.IsNullOrEmpty(c.ReferredBy)
                && c.State is CustomerState.Browsing or CustomerState.WaitingCheckout)) return false;
            if (branch == null && (!S.InPlayerShop || !S.ShopLeaveStatus().WillClose) && S.LatestFriendMessage is string id && S.CityPerson(id) is { } friend
                && (S.IncomingQuestion(id) != null || InvitePanelBlocker(id) == null) && S.FriendInvitation(id) is string message)
            {
                // Keep the notice in history, but show the invitation only once on screen.
                if (_toasts.Count > 0)
                {
                    string notice = GameText.Dialogue(GameSession.FriendInvitationNotice(friend.Name, message));
                    int toast = _toasts.FindIndex(item => item.illustration == null && item.message == notice);
                    if (toast >= 0) { RemoveToastAt(toast); LayoutToastCards(); }
                }
                string game = S.InvitedGame(id);
                var suggested = string.IsNullOrEmpty(game) || game == "race" ? null : CityLifeCatalog.Activity(game);
                bool question = S.IncomingQuestion(id) != null;
                string action = question ? "回消息" : suggested != null ? "看邀约 · " + suggested.Name : S.FriendRace(id) != null ? "看看场次" : "看看去哪儿";
                SetQuestCard("朋友来信", GameText.Format(question ? "{0}有事想问你" : "{0}约你出门", friend.Name), message,
                    S.InPlayerShop ? S.ShopLeaveStatus().Message : null, actionLabel: action, action: () =>
                    {
                        if (question) { OpenPersonDialogue(id, remote: true); return; }
                        if (!TryOpenSuggestedActivity(id, game)) OpenQuickOuting(id);
                    }, friend: id);
                _breakDetails = OpenContactsPanel;
                _dismissBreak = () => S.ReadFriendMessage(id);
                _questDetails.GetComponentInChildren<Text>().text = GameText.Translate("联系人");
                return true;
            }
            if (branch != null)
            {
                _dismissBreak = () => S.Flags.Add("shop:branch-card-dismissed");
                var step = QuestAction(branch.Target, branch.GuideDestination);
                if (S.InPlayerShop && S.CurrentPlace == branch.GuideDestination && branch.Target == QuestTarget.Stock)
                {
                    if (S.CarryingOpeningStock)
                    {
                        step.label = "首批货入库";
                        step.action = () => { if (S.RetailKind == "computer") PutPartsAway(); else if (S.StoreOpeningSupplies()) RebuildDock(); };
                    }
                    else if (S.HasKitchenStockToChill) { step.label = "管理食材"; step.action = OpenFridgeWindow; }
                    else if (branch.GuideBranchTransfer) { step.label = "从老店调货"; step.action = OpenBranchDelivery; }
                }
                if (branch.Target == QuestTarget.Bed && S.OpeningTomorrow != null)
                    step.label = S.CanSleepAt(S.CurrentPlace) ? "准备明早开张" : "回家休息";
                SetQuestCard("新店筹备", ProgressOf(branch), branch.Short, branch.Hint?.Split('\n').Last(),
                    actionLabel: step.label, action: step.action, travelDestination: step.travel);
            }
            else if (S.ShopSuggestionAfterDay <= S.Clock.Today.TotalDays && TryShowTownLead())
            {
                _dismissBreak = S.SetShopSuggestionAside;
            }
            else if (includeListing && !S.InAgency && S.AvailableSecondShop() is { } offer)
            {
                var place = S.ListingPlace(offer);
                var agency = S.AgencyFor(place);
                var step = QuestPlaceAction("去看铺面", agency);
                string lead = GameText.Format("签约付 {0}，周租 {1}。", S.LeaseCost(offer, true), offer.Rent);
                SetQuestCard("中介橱窗 · 可随时交房", place.Name, lead,
                    S.ExpansionReserveHint(offer), actionLabel: step.label, action: () =>
                    {
                        _agencySelectedId = offer.PlaceId;
                        _agencyResidential = _agencyMyProperties = _agencyPurchaseSelected = false;
                        step.action();
                    }, travelDestination: step.travel);
                _dismissBreak = () => S.Flags.Add("shop:passed-first-listing");
            }
            else return false;
            _breakDetails = OpenStoreManagement;
            _questDetails.GetComponentInChildren<Text>().text = GameText.Translate("经营");
            return true;
        }

        private bool TryShowTownLead(bool ordersOnly = false)
        {
            var offer = S.CityReferrals.FirstOrDefault(x => x.IsFriendOrder && !x.Settled && x.ContractId == null
                && (x.ReplyBy <= 0 || x.ReplyBy > S.Clock.Now.TotalMinutes));
            if (offer != null && S.ShopAt(offer.ShopId) is { } store && S.PlayerManagesShop(store))
            {
                var step = S.CurrentPlace == store.Place ? QuestShopAction(ShopTab.Orders, "看看报价")
                    : QuestPlaceAction("去店里看单", store.Place);
                SetQuestCard(string.IsNullOrEmpty(offer.Introducer) ? "店里来的客人" : "熟人转介绍", offer.Client, $"{offer.ProductName} ×{offer.Count} · {offer.Total}",
                    offer.ReplyBy > 0 ? "回复期限 · " + LocalizedOrderDeadline(offer.ReplyBy) : S.ShopTitle(store),
                    actionLabel: step.label, action: () => { if (step.travel == null) S.SetShopSuggestionAside(); step.action(); },
                    travelDestination: step.travel, friend: offer.Introducer);
                return true;
            }

            if (ordersOnly) return false;
            // The actual lot is shared with the market window and only generated on the promised trading day.
            if (S.ReservedLotFriend is string source && S.StreetShop != null && S.MarketBatch() is { Sold: false, ReservedBy: not null } lot
                && S.ShopSupplyMarketId("computer") is string market)
            {
                var place = S.PurchaseDestination(S.City.GetPlace(market));
                var item = PartCatalog.Get(lot.PartId);
                if (place != null && S.IsPlaceOpen(place) && S.StallSells(place, item)
                    && (!S.InPlayerShop || !S.ShopLeaveStatus().WillClose))
                {
                    var step = QuestPlaceAction("去市场验货", place);
                    bool here = S.CurrentPlace == place;
                    SetQuestCard("档口留货", S.CityPerson(source)?.Name + "留了一箱货", $"{item.Name} · 整箱九折后 {lot.Cost}",
                        "今天可多验一盒，验完再决定。", actionLabel: here ? "拆箱验货" : step.label,
                        action: here ? OpenStreetTrade : step.action, travelDestination: step.travel);
                    return true;
                }
            }
            if (S.IncomingInvitations != InvitationMode.DoNotDisturb && S.VenturePartners().FirstOrDefault(p => !S.Flags.Contains("venture:seen:" + p) && S.PlayerShop.Reputation >= S.PartnerProposal(p).MinReputation) is string partner
                && S.PartnerProposal(partner) is { } idea)
            {
                SetQuestCard("街坊来信", S.CityPerson(partner).Name + "想合伙", $"要不要一起开「{S.ProjectName(partner,idea.Id)}」？我出 {GameSession.PartnerContribution(idea)} 装修款。",
                    "在分店合同里选择，先看看铺面。", actionLabel: "看看方案", action: () =>
                    {
                        S.Flags.Add("venture:seen:" + partner);
                        _ventureKind = Array.IndexOf(Ventures.All, idea);
                    _invitedPartner = partner;
                        OpenBusinessSection(3);
                    });
                return true;
            }
            if (!S.InPlayerShop || S.CurrentShop == null || S.Clock.MinuteOfDay < 8 * 60 || S.Clock.MinuteOfDay >= 21 * 60) return false;
            var shop = S.CurrentShop;
            bool Show(string title, string line, string detail, string label, Action action)
            {
                SetQuestCard("店里捎来的消息", title, line, detail, actionLabel: label, action: () =>
                {
                    S.SetShopSuggestionAside();
                    action();
                });
                return true;
            }
            // 日常经营提示只占上午，午后回到原来的发展目标。
            if (S.IsSpecialBusiness(shop) || S.Clock.MinuteOfDay >= 13 * 60) return false;
            var yesterday = shop.Sim.WeeklyDays.LastOrDefault();
            if (yesterday?.opened != true || yesterday.day != S.Clock.Today.TotalDays - 1) return false;
            string flow = $"昨日进店 {yesterday.visits} 人 · 成交 {yesterday.sales} 单";
            var display = yesterday.products?.Where(p => p.displayMisses >= 2 && PartCatalog.Exists(p.productId))
                .OrderByDescending(p => p.displayMisses).FirstOrDefault();
            if (display != null)
            {
                var part = PartCatalog.Get(display.productId);
                var response = StockResponse(shop, part);
                if (response.action != null)
                    return Show("昨天有人找这款", flow, $"{part.Name} · {display.displayMisses} 人没找到",
                        response.action, () => RespondToShortage(part));
            }
            var missing = yesterday.products?.Where(p => p.stockouts >= 2 && shop.Sim.WeeklyStockCount(p.productId) == 0)
                .OrderByDescending(p => p.stockouts).FirstOrDefault();
            if (missing != null && (!PartCatalog.Exists(missing.productId) || StockResponse(shop, PartCatalog.Get(missing.productId)).action != null)
                && S.ProcurementCoverageFor(shop.Place.Id,
                PartCatalog.Exists(missing.productId) ? PurchaseGoodsKind.Part : PurchaseGoodsKind.Gift, missing.productId).Effective <= 0)
                return Show("有人想买，店里缺货", flow, $"{GameSession.WeeklyProductName(missing.productId)} · {missing.stockouts} 人没买到",
                    "看看货源", () => {
                        if (PartCatalog.Exists(missing.productId)) OpenPartQuotes(PartCatalog.Get(missing.productId).Category);
                        else OpenCityProcurementFor(shop);
                    });
            if (yesterday.expensive >= 3 && yesterday.expensive >= yesterday.impatient)
                return Show("客人嫌贵", flow, $"{yesterday.expensive} 人因价格离开", "看看定价",
                    () => { OpenDock(); SelectTab(ShopTab.Pricing); });
            if (yesterday.impatient >= 3)
                return Show("收银忙不过来", flow, $"{yesterday.impatient} 人等太久离开", "看看排班",
                    () => { OpenDock(); SelectTab(ShopTab.Staff); });
            if (yesterday.visits < 12 && shop.Sim.TodayLost == 0 && shop.Sim.Queue.Count == 0 && S.OnDisplayCount > 0 && shop.Sim.IsOpen && S.CanTradeOnStreet(shop) && S.PitchBlocker(shop) == null)
                return Show("今天想多来几位客人？", flow, "选一款现货，给来店的客人打个折。", "挑选商品", () => OpenStreetDesk(shop));
            return false;
        }

        private readonly struct DistrictQuestStep
        {
            public readonly string Next, Location, Progress, ActionLabel;
            public readonly Action Action;
            public readonly float? Completion;
            public readonly bool Waiting;
            public readonly int? Lead;

            public DistrictQuestStep(string next, string location = null, string progress = null,
                string actionLabel = null, Action action = null, float? completion = null, bool waiting = false, int? lead = null)
            {
                Next = next;
                Location = location;
                Progress = progress;
                ActionLabel = actionLabel;
                Action = action;
                Completion = completion;
                Waiting = waiting;
                Lead = lead;
            }
        }

        private void UpdateDistrictQuestCard(DistrictNarrativeNode node)
        {
            var step = GetDistrictQuestStep(node);
            string heading = GameText.Format("主线 · {0}引荐", GameText.Translate(GameSession.DistrictName(S.DistrictStoryState.Chapter)));
            if (step.Waiting) heading = GameText.Format("{0} · {1}", heading, GameText.Translate("等待中"));
            if (step.Action == (Action)OpenDistrictCapitalGameplay)
                SetQuestCard("主线", step.Progress, step.Next, actionLabel: step.ActionLabel, action: step.Action, completion: step.Completion);
            else
                SetQuestCard(heading, node.Title, step.Next, step.Location, step.Progress,
                    step.ActionLabel, step.Action, step.Completion);
        }

        private DistrictQuestStep GetDistrictQuestStep(DistrictNarrativeNode node)
        {
            var state = S.DistrictStoryState;
            if (node.Id == "community.intro")
                return new DistrictQuestStep("可在手机通讯录回复李秀兰，或当面和她聊聊。",
                    "李秀兰的来电等待回复", actionLabel: "查看来电", action: OpenDistrictStory);
            if (S.CommunitySearchActive)
            {
                var leads = Enumerable.Range(0, 3).Where(i => !S.CommunityHasPiece(i)).ToArray();
                int found = 3 - leads.Length;
                string progress = GameText.Format("已找到图页 {0}/3", found);
                if (leads.Length == 0)
                    return new DistrictQuestStep("去安居房产·旧塔店旁等唐蔚来收图页。", progress: progress,
                        actionLabel: "前往安居房产·旧塔店", action: () => NavigateToDistrictMeeting("agency"), completion: 1);
                int lead = leads.Where(S.CommunityBoxAvailable).DefaultIfEmpty(leads[0]).First();
                return GetCommunityQuestStep(lead, progress, found / 3f);
            }
            bool meetingBooked = state.MeetingNodeId == node.Id && S.City.HasPlace(state.MeetingPlaceId);
            if (S.DistrictCapitalActive && (!meetingBooked || node.Id == "capital.holdings" || node.Id == "capital.review" && S.GetCapitalStakeBlocker() != null))
            {
                int held = S.CapitalStakeCount, total = DistrictNarrativeCatalog.CapitalCompanyCount;
                return new DistrictQuestStep(node.Id == "capital.invitation" ? node.Objective
                    : S.GetCapitalStakeBlocker(GameText.Format) ?? node.Objective,
                    progress: GameText.Format("主线 · 大股东 {0}/{1}", held, total),
                    actionLabel: "查看大股东进度", action: OpenDistrictCapitalGameplay,
                    completion: Mathf.Clamp01(held / (float)total));
            }
            if (S.DistrictCommerceGameplay)
                return new DistrictQuestStep(S.DistrictCommerceBlocker ?? node.Objective,
                    progress: S.GetDistrictCommerceStatus(GameText.Format).Split('\n')[0],
                    actionLabel: "打开品牌展会", action: OpenDistrictBrandGameplay);
            string contact = S.DistrictMeetingContact ?? DistrictNavigationContact(node.People);
            int foundPages = node.Id == "community.trial" ? Enumerable.Range(0, 3).Count(S.CommunityHasPiece) : -1;
            string mapProgress = foundPages >= 0 ? GameText.Format("已找到图页 {0}/3", foundPages) : null;
            float? mapCompletion = foundPages >= 0 ? (float?)(foundPages / 3f) : null;
            if (meetingBooked)
            {
                string place = GameText.Translate(S.City.GetPlace(state.MeetingPlaceId).Name);
                string where = GameText.Format(S.DistrictMeetingOutdoors ? "{0}旁的街边会面点" : "{0}门前", place);
                string time = MenuLocalization.Current == GameLanguage.Chinese ? S.DistrictMeetingTime : DistrictSpeechTime(state.MeetingAt);
                string meeting = GameText.Format("{0} · {1}", where, time);
                if (S.GetDistrictMeetingWaitBlocker() != null)
                {
                    string next = S.Clock.Now.TotalMinutes < state.MeetingAt ? "等待约定时间。" : "会面人员还在路上，请稍候。";
                    return new DistrictQuestStep(next, meeting, mapProgress, completion: mapCompletion, waiting: true);
                }
                if (contact != null)
                {
                    string name = GameText.Translate(S.CityPerson(contact)?.Name ?? contact);
                    string next = mapProgress != null ? GameText.Translate("把图页交给唐蔚。")
                        : GameText.Format("走到{0}身边按 F 交谈。", name);
                    return new DistrictQuestStep(next, GameText.Format("{0} · {1}", where, GameText.Format("{0}已到会面地点", name)), mapProgress,
                        GameText.Format("前往{0}身边", name), () => { if (S.GoToDistrictMeetingContact()) CloseAllWindows(); }, mapCompletion);
                }
                return new DistrictQuestStep(node.Objective, meeting, mapProgress, completion: mapCompletion);
            }
            if (node.Id == "community.trial" && S.City.HasPlace(node.PlaceId))
                return new DistrictQuestStep("去安居房产·旧塔店旁等唐蔚来收图页。", progress: mapProgress,
                    actionLabel: "前往安居房产·旧塔店", action: () => NavigateToDistrictMeeting(node.PlaceId), completion: mapCompletion);
            return GetDistrictPersonStep(contact, node.Objective, mapProgress, mapCompletion);
        }

        private DistrictQuestStep GetCommunityQuestStep(int lead, string progress = null, float? completion = null)
        {
            string next = S.CommunityLeadStatus(lead, GameText.Format);
            if (S.CommunityBoxAvailable(lead))
            {
                string placeId = GameSession.CommunityBoxPlace(lead);
                string findBox = GameText.Format("去藏箱位置调查{0}。", GameText.Translate(GameSession.CommunityPieceName(lead)));
                return new DistrictQuestStep(findBox, S.City.HasPlace(placeId) ? QuestStreetLocation(S.City.GetPlace(placeId)) : null,
                    progress, "前往藏箱地点", () => { if (S.GoToCommunityBox(lead)) CloseAllWindows(); }, completion, lead: lead);
            }
            var completed = S.CommunityLeadCompletedActivity(lead);
            if (!string.IsNullOrEmpty(completed?.SettlementSummary))
                return new DistrictQuestStep(next, progress: progress, actionLabel: "查看活动结算",
                    action: () => OpenCityActivitySettlement(completed.Id), completion: completion, lead: lead);
            if (S.CommunityLeadAppointment(lead) is CityActivity outing)
            {
                string venue = S.City.HasPlace(outing.VenueId) ? LocalizedPlaceTitle(outing.VenueId) : outing.VenueId;
                string meeting = GameText.Format("已约好：{0} · {1}", venue, CityTime(outing.ScheduledStart));
                return new DistrictQuestStep(next, meeting, progress,
                    S.CurrentPlace?.Id == outing.VenueId ? "打开活动现场" : "前往赴约",
                    () => GoToScheduledCityActivity(outing.Id), completion, lead: lead);
            }
            return GetDistrictPersonStep(GameSession.CommunityLeadPerson(lead), next, progress, completion, lead);
        }

        private DistrictQuestStep GetDistrictPersonStep(string id, string next, string progress, float? completion, int? lead = null)
        {
            var person = S.CityPerson(id);
            if (person == null)
                return new DistrictQuestStep(next, progress: progress, completion: completion, lead: lead);
            bool nearby = S.CitySamePlace(id);
            var state = S.CityPersonState(id);
            var place = S.DistrictPersonCurrentPlace(state);
            bool locked = S.DistrictAccessBlocker(place) != null;
            string name = GameText.Translate(person.Name);
            string status = null;
            if (place != null)
                status = GameText.Translate(place.Name) + (nearby ? " · " + GameText.Translate("已到达")
                    : locked ? " · " + GameText.Format("{0}片区尚未开放", GameText.Translate(GameSession.DistrictName(S.DistrictTierOf(place)))) : "");
            else if (state?.Route != null)
                status = GameText.Format("{0}正在途中", name);
            next = GameText.Quest(next) + "\n" + (nearby ? GameText.Format("走到{0}身边按 F 交谈。", name)
                : DistrictContactHint(id, name));
            bool showNavigation = !nearby && state != null && !locked;
            return new DistrictQuestStep(next, status, progress, showNavigation ? GameText.Format("寻找{0}", name) : null,
                showNavigation ? () => NavigateToDistrictPerson(id) : (Action)null, completion, lead: lead);
        }

        private Place ScooterDealer => S.City.Places.FirstOrDefault(p => MotorCatalog.SoldBy(p.Id, VehicleKind.EBike));

        private bool MarketFriendHere => S.Clock.MinuteOfDay < 18 * 60 && S.CurrentPlace?.Kind == PlaceKind.Wholesaler
            && CanTalkToScenePerson("lin");

        private (string label, Action action, Place travel) QuestAction(QuestTarget target, Place destination = null)
        {
            switch (target)
            {
                case QuestTarget.Cooker:
                    if (_ctrl.InHome) return ("打开电饭锅", OpenCookerWindow, null);
                    return QuestPlaceAction("回家做饭", S.Home);
                case QuestTarget.Bed:
                    if (MarketFriendHere) return ("和林远航聊聊", () => OpenCityPerson("lin"), null);
                    var home = S.CanSleepAt(S.CurrentPlace) ? S.CurrentPlace : SelectedShortcut(SleepShortcut);
                    if (home == null) return default;
                    return home == S.CurrentPlace ? ("去床边睡觉", () => TravelHomeShortcut(home), null)
                        : ("回家睡觉", () => TravelHomeShortcut(home), home);
                case QuestTarget.Agency:
                case QuestTarget.Ventures: return QuestPlaceAction("前往中介", destination ?? (S.City.HasPlace("agency") ? S.City.GetPlace("agency") : null));
                case QuestTarget.Mall: return QuestPlaceAction(OpeningMallTravelLabel, S.OpeningFurnitureMall);
                case QuestTarget.PhoneShop: return QuestPlaceAction("前往手机店", S.City.Places.FirstOrDefault(p => p.Business == GameSession.PhoneBusiness));
                case QuestTarget.BankSecurities:
                    if (S.AtBank) return ("打开银行柜台", () => OpenBank(S.CurrentPlace), null);
                    return QuestPlaceAction("前往银行", S.BankPlace);
                case QuestTarget.BarStockInvite:
                    if (S.BarStockInviteMissed)
                        return ("重新预约", () =>
                        {
                            if (S.RebookBarStockInvite()) _upcomingScheduleDirty = true;
                            UpdateQuestTracker();
                        }, null);
                    if (destination != null && S.CurrentPlace == destination)
                        return S.BarInviteInProgress && !_ctrl.BarPlayerSeated
                            ? (BarInviteActionLabel, () => OpenBarStockInviteDestination(destination), null) : default;
                    return QuestPlaceAction("前往酒吧", destination);
                case QuestTarget.VenueSponsorship:
                {
                    if (destination == null) return default;
                    var visit = QuestPlaceAction("前往" + destination.Name, destination);
                    return (visit.label, () =>
                    {
                        S.SetSocialGuideAside("venue_sponsorship", false);
                        visit.action();
                    }, visit.travel);
                }
                case QuestTarget.ScooterDealer: return QuestPlaceAction("前往启程车行", ScooterDealer);
                case QuestTarget.RacingEnrollment:
                    if (S.RacingUnlocked || S.RacingQualificationBlocker != null) return default;
                    if (S.CurrentPlace?.Id == GameSession.StarterRaceGarageId)
                        return ("找负责人办理登记", OpenMotorGarage, null);
                    return ("前往旧塔赛场车库", () =>
                    {
                        if (!ResumeQuestTravel(GameSession.StarterRaceGarageId))
                            S.BeginCityTravel(GameSession.StarterRaceGarageId, enter: false);
                    }, null);
                case QuestTarget.Market:
                    if (destination != null) return MarketTravelAction("前往进货", destination);
                    if (S.ShopSupplyMarketId(S.RetailKind) is string marketId)
                        return MarketTravelAction("前往批发市场", S.PurchaseDestination(S.City.GetPlace(marketId)));
                    return S.RetailKind == "secondhand" ? QuestShopAction(ShopTab.Counter, "打开柜台")
                        : ("打开采购", OpenCityProcurement, null);
                case QuestTarget.Renovate:
                    if (destination != null && S.PreparingBranch(S.ShopAt(destination.Id)))
                        return S.CurrentPlace != destination ? QuestPlaceAction("去筹备分店", destination)
                            : S.CanPrepareBranch ? ("筹备分店", OpenBranchSetup, null) : QuestShopAction(ShopTab.Renovate, "打开装修", destination);
                    return QuestShopAction(ShopTab.Renovate, "打开装修", destination);
                case QuestTarget.Stock:
                    if (S.InPlayerShop && S.RetailKind == "computer" && S.CarriedPartCount > 0
                        && destination == S.CurrentShop.Place && GuideQuestForLanguage()?.Id is "second_shop" or "third_shop")
                        return ("首批货入库", PutPartsAway, null);
                    return QuestShopAction(ShopTab.Stock, "打开库存", destination);
                case QuestTarget.Counter: return QuestShopAction(ShopTab.Counter, "打开柜台", destination);
                case QuestTarget.Staff: return QuestShopAction(ShopTab.Staff, "打开员工", destination);
                case QuestTarget.Pricing: return QuestShopAction(ShopTab.Pricing, "打开定价");
                case QuestTarget.Orders:
                case QuestTarget.Enterprise: return QuestShopAction(ShopTab.Orders, "打开订单");
                case QuestTarget.Finance: return ("查看经营收支", OpenCityFinanceOverview, null);
                case QuestTarget.Property: return ("查看商铺和住宅", OpenCityProperties, null);
                case QuestTarget.Restock: return ("打开网购", OpenOnlinePanel, null);
                case QuestTarget.Direct: return ("打开采购", OpenCityProcurement, null);
                case QuestTarget.Creators: return ("打开品牌", OpenBrandBusiness, null);
                default: return default;
            }
        }

        private (string label, Action action, Place travel) MarketTravelAction(string label, Place place)
        {
            if (place != null && S.CurrentPlace != place)
            {
                if (!S.IsPlaceOpen(place)) label = "未营业 · 去门口等";
                else if (S.MarketClosingWithinHour(place) is int close)
                    label = GameText.Format("去进货 · {0} 关门", Ui.Hm(close));
            }
            return QuestPlaceAction(label, place);
        }

        private (string label, Action action, Place travel) QuestPlaceAction(string label, Place place)
        {
            if (place == null) return default;
            return S.CurrentPlace == place ? (GameText.Format("打开{0}", GameText.Translate(place.Name)), () => OnEnteredPlace(place), null)
                : (label, () =>
                {
                    if (!ResumeQuestTravel(place.Id) && !HandleOpeningPlaceTravel(place)) S.BeginCityTravel(place.Id);
                }, place);
        }

        private bool ResumeQuestTravel(string destinationId)
        {
            if (S.CityIntent is not { Cancelled: false } intent || intent.TargetPlaceId != destinationId) return false;
            S.Time.SetPaused(false);
            return true;
        }

        private (string label, Action action, Place travel) QuestShopAction(ShopTab tab, string label, Place destination = null)
        {
            if (destination != null && S.CurrentPlace != destination)
                return QuestPlaceAction(tab == ShopTab.Staff ? "前往要招人的店" : tab == ShopTab.Counter ? "前往店铺" : "前往新店", destination);
            if (!S.HasShop) return default;
            if (S.InPlayerShop) return (label, () => { OpenDock(); SelectTab(tab); }, null);
            return QuestPlaceAction(tab == ShopTab.Renovate ? "前往店铺" : "前往自己的店", S.PlayerShopPlace);
        }

        private float? ExpansionProgress(QuestDef q)
        {
            int goal = q.Id == "second_shop" ? 2 : q.Id == "third_shop" ? 3 : 0;
            return goal == 0 ? (float?)null : Mathf.Clamp01(S.OperatingStorefrontCount/(float)goal);
        }

        private string ProgressOf(QuestDef q)
        {
            if (q.Target == QuestTarget.Cooker)
            {
                if (S.Pantry.Cooking != null)
                    return GameText.Format("还要 {0} 分钟", S.Pantry.CookMinutesLeft(S.Clock.Now.TotalMinutes));
                if (S.Pantry.CookedBowls > 0)
                    return GameText.Format("锅里有 {0} 碗熟饭", S.Pantry.CookedBowls);
            }
            string text = q.Progress?.Invoke(S);
            return string.IsNullOrEmpty(text) ? null : GameText.Render(text, q.ProgressCopy?.Invoke(S));
        }

        private void ProgressLine(Transform parent, QuestDef q, int size)
        {
            string text = ProgressOf(q);
            if (text != null) Para(parent, text, size, Ui.Dim);
        }

        public void OpenQuestWindow()
        {
            UpdateQuestTracker();
            _journalHistory = false;
            _journalSelectedId = _displayedQuestId;
            if (_questWindow != null && !_questWindow.Closed) { _questWindow.Rebuild(); return; }
            _questWindow = OpenWindow("任务", 1120, 690, BuildQuestJournal,
                onClosed: () => _questWindow = null, scrollContent: false);
        }

        /// <summary>展示任务完成或新任务。确认完成后再刷新任务卡和教学。</summary>
        private void OpenQuestPopup(QuestDef done, QuestDef next, Action onContinue = null)
        {
            if (_questPopup != null && !_questPopup.Closed) _questPopup.Close();
            bool optionalNotice = done == null && S.OpeningGuidesFinished;
            bool animateOnOpen = true;
            _questPopup = OpenWindow(done != null ? "任务完成" : "新任务", 620, 420, w =>
            {
                w.TitleText.text = GameText.Translate(done != null ? "任务完成" : "新任务");
                bool firstBuild = animateOnOpen;
                var reveal = animateOnOpen ? NewUiReveal() : null;
                animateOnOpen = false;
                if (done != null)
                {
                    var title = Line(w.Content, "✓ " + GameText.Translate(done.Title), 23, Ui.Good);
                    reveal?.Fade(title.transform, .03f);
                    reveal?.Emphasize(title.transform, .03f);
                    if (firstBuild) UiFx.Confetti(w.Root, new Vector2(0, 150));
                    string rewardText = LocalizedQuestReward(done, completed: onContinue != null);
                    if (!string.IsNullOrEmpty(rewardText))
                    {
                        var reward = Para(w.Content, GameText.Format("获得：{0}", rewardText), 18, Ui.Accent);
                        reveal?.Fade(reward.transform, .09f);
                    }
                }
                if (next?.Id == "third_shop" && S.MyShopCount == 2)
                {
                    Line(w.Content, "两家店都开张了", 21, Ui.Accent);
                    Para(w.Content, "先看看两边的生意，准备好后再考虑下一家店。", 18);
                }
                else if (next != null)
                {
                    Line(w.Content, GameText.Format("接下来：{0}", GameText.Translate(next.Title)), 21, Ui.Accent);
                    if (!optionalNotice) Para(w.Content, QuestPaperInk(GuideLocation(next.Target, next.GuideDestination)), 16, Ui.Dim);
                    Para(w.Content, QuestPaperInk(next.Short), 18);
                    if (!optionalNotice) ProgressLine(w.Content, next, 16);
                }
                Ui.Size(Ui.Button(w.Content, GameText.Translate("继续游戏"), () =>
                {
                    onContinue?.Invoke();
                    w.Close();
                    if (onContinue != null)
                    {
                        if (S.OpeningAgencyGuidePending || S.OpeningMallTravelPending || done?.Id == "shelf")
                            RefreshOpeningTutorialHandoff();
                        else UpdateQuestTracker();
                    }
                }, 18, onContinue != null ? Ui.ButtonHot : Ui.ButtonBg), -1, 42);
                PlayUiReveal(reveal);
            }, holds: !optionalNotice,
                closable: onContinue == null, onClosed: () => _questPopup = null, fitContent: true);
        }

        private const string DistrictInvitationJournalId = "district-invitation";
        private static readonly Color CompletedQuestFill = new Color32(235, 233, 229, 255);
        private static readonly Color CompletedQuestSelectedFill = new Color32(213, 211, 207, 255);
        private static readonly Color CompletedQuestEdge = new Color32(200, 197, 191, 255);
        private static readonly Color CompletedQuestSelectedEdge = new Color32(130, 127, 120, 255);
        private static readonly Color CompletedQuestInk = new Color32(84, 83, 79, 255);

        private sealed class JournalEntry
        {
            public string Id, Title, Category;
            public QuestDef Quest;
            public DistrictNarrativeNode District;
            public EventJournalTask Event;
            public bool Completed;
        }

        private IEnumerable<JournalEntry> QuestJournalEntries(QuestDef current)
        {
            JournalEntry Entry(QuestDef quest, string category, bool completed = false) => new JournalEntry
            {
                Id = quest.Id, Title = quest.Title, Category = category, Quest = quest,
                Completed = completed
            };
            string Category(QuestDef quest) => quest.Target is QuestTarget.ScooterDealer or QuestTarget.VenueSponsorship or QuestTarget.BarStockInvite ? "可选" :
                quest.Target == QuestTarget.CommunityGoal ? "主线" : "经营引导";
            var side = Quests.VenueSponsorSideQuest;
            var district = S.CurrentDistrictNode;
            if (!_journalHistory)
            {
                if (current != null) yield return Entry(current, Category(current));
                if (district != null)
                    yield return new JournalEntry { Id = district.Id, Title = district.Title, Category = "主线", District = district };
                else if (S.DistrictInvitationStatus != null)
                    yield return new JournalEntry { Id = DistrictInvitationJournalId, Title = "主线 · 等待联系", Category = "主线" };
                else if (GameSession.FirstChapterTrial && current?.Id != "community_goal" && !S.QuestCompleted("community_goal"))
                    yield return Entry(Quests.Get("community_goal"), "主线");
                foreach (var quest in S.OtherIssuedQuests(current?.Id, QuestFormatter))
                    yield return Entry(quest, Category(quest));
                if (S.VenueSponsorSideQuestAvailable && !S.QuestCompleted(side.Id))
                    yield return Entry(side, "可选支线");
                foreach (var task in EventJournalTasks())
                    yield return new JournalEntry { Id = task.Id, Title = task.Title, Category = "事件任务", Event = task };
                yield break;
            }
            foreach (var task in EventJournalTasks(history: true))
                yield return new JournalEntry { Id = task.Id, Title = task.Title, Category = "事件任务", Event = task, Completed = true };
            if (S.QuestCompleted(side.Id)) yield return Entry(side, "可选支线", true);
            var completedNodes = S.DistrictStoryState.Completed.ToHashSet();
            foreach (var node in DistrictNarrativeCatalog.Nodes.Reverse())
                if (completedNodes.Contains(node.Id))
                    yield return new JournalEntry { Id = node.Id, Title = node.Title, Category = "主线", District = node, Completed = true };
            foreach (var quest in Quests.All.Reverse())
                if (S.QuestCompleted(quest.Id) && !S.QuestSkipped(quest.Id)) yield return Entry(quest, Category(quest), true);
        }

        private void BuildQuestJournal(Window w)
        {
            w.Content.GetComponent<VerticalLayoutGroup>().enabled = false;
            var entries = QuestJournalEntries(GuideQuestForLanguage()).ToArray();
            bool haveEventTasks = !_journalHistory && entries.Any(entry => entry.Event != null);
            var selected = entries.FirstOrDefault(entry => entry.Id == _journalSelectedId) ?? entries.FirstOrDefault();
            _journalSelectedId = selected?.Id;

            const float split = .34f;
            var left = Ui.Panel(w.Content, "QuestJournalListPanel", Ui.PanelBg2).rectTransform
                .Anchor(0, 0, split, 1, 12, 12, 5, 10);
            var tabs = Ui.Row(left, 48, 6).Anchor(0, 1, 1, 1, 8, -56, 8, 8);
            AddTab("进行中", false, "QuestJournalActive");
            AddTab("已完成", true, "QuestJournalHistory");
            void AddTab(string label, bool history, string id)
            {
                bool active = history == _journalHistory;
                var button = Ui.Size(Ui.Button(tabs, GameText.Translate(label), () =>
                {
                    if (_journalHistory == history) return;
                    _journalHistory = history;
                    _journalSelectedId = history ? null : _displayedQuestId;
                    w.ResetScrollOnRebuild = true;
                    w.Rebuild();
                }, 18, history ? CompletedQuestFill : Ui.SelectedButton(active)), 0, 48, 1);
                button.name = id;
                if (history) StyleCompletedQuestButton(button, active);
            }

            var list = Ui.Scroll(left);
            var listScroll = list.parent.parent.GetComponent<ScrollRect>();
            ((RectTransform)listScroll.transform).Anchor(0, 0, 1, 1, 8, 8, 0, 62);
            var right = Ui.Rect(w.Content, "QuestJournalDetails").Anchor(split, 0, 1, 1, 7, 12, 14, 10);
            var details = Ui.Scroll(right);
            var detailScroll = details.parent.parent.GetComponent<ScrollRect>();
            ((RectTransform)detailScroll.transform).Anchor(0, 0, 1, 1, 0, 58, 0, 0);
            var actions = Ui.Rect(right, "QuestJournalActions").Anchor(0, 0, 1, 0, 6, 0, 14, -48);
            var primaryAction = Ui.Rect(actions, "QuestJournalPrimaryAction").Anchor(0, 0, .4f, 1, 0, 0, 5);
            var trackingAction = Ui.Rect(actions, "QuestJournalTrackingAction").Anchor(.4f, 0, .73f, 1, 5, 0, 5);
            var close = Ui.Button(actions, GameText.Translate("继续游戏"), w.Close, 18);
            ((RectTransform)close.transform).Anchor(.73f, 0, 1, 1, 5);

            var rows = new List<(JournalEntry Entry, Button Button)>();
            foreach (var entry in entries)
            {
                string status = entry.Id == _displayedQuestId && !entry.Completed
                    ? entry.Event == null ? "当前任务" : "事件任务 · 追踪中" : entry.Category;
                var button = Ui.Size(Ui.Button(list, GameText.Translate(entry.Title), () => ShowEntry(entry), 18,
                    entry.Completed ? CompletedQuestFill : Ui.SelectedButton(entry == selected)), -1, 76);
                button.name = "QuestJournal_" + entry.Id;
                var caption = button.GetComponentInChildren<Text>();
                caption.alignment = TextAnchor.LowerLeft;
                caption.verticalOverflow = VerticalWrapMode.Truncate;
                caption.rectTransform.Anchor(0, 0, 1, 1, 14, 26, 14, 3);
                var badge = Ui.Label(button.transform, GameText.Translate(status), 15, TextAnchor.MiddleLeft,
                    entry.Completed ? CompletedQuestInk : Ui.Dim);
                badge.rectTransform.Anchor(0, 0, 1, 0, 14, 3, 14, -24);
                rows.Add((entry, button));
            }
            ShowEntry(selected);

            void ShowEntry(JournalEntry entry)
            {
                _journalSelectedId = entry?.Id;
                foreach (var row in rows)
                {
                    bool active = row.Entry == entry;
                    if (row.Entry.Completed) StyleCompletedQuestButton(row.Button, active);
                    else Ui.SetButtonFill(row.Button, Ui.SelectedButton(active));
                }
                Ui.Clear(details);
                Ui.Clear(primaryAction);
                Ui.Clear(trackingAction);
                if (entry == null)
                    Para(details, GameText.Translate(_journalHistory ? "还没有已完成的任务。" : "暂无进行中的任务。"), 20, Ui.Dim);
                else
                {
                    bool manual = _taskTrackingOverride == entry.Id;
                    bool canTrack = !entry.Completed && (entry.Event != null || entry.Id == _defaultTrackerQuestId && (haveEventTasks || manual));
                    BuildJournalDetail(w, details, primaryAction, canTrack ? null : trackingAction, entry);
                    if (canTrack)
                    {
                        var tracking = Ui.Button(trackingAction, GameText.Translate(manual ? "恢复自动追踪" : "追踪此任务"), () =>
                        {
                            _taskTrackingOverride = manual ? null : entry.Id;
                            _questHidden = false;
                            UpdateQuestTracker();
                            w.Rebuild();
                        }, 17);
                        tracking.name = "QuestJournalTrack";
                        ((RectTransform)tracking.transform).Fill();
                    }
                }
                LayoutRebuilder.ForceRebuildLayoutImmediate(details);
                detailScroll.StopMovement();
                detailScroll.verticalNormalizedPosition = 1;
            }
        }

        private static void StyleCompletedQuestButton(Button button, bool selected)
        {
            Ui.SetButtonFill(button, selected ? CompletedQuestSelectedFill : CompletedQuestFill);
            Ui.UseCaptionInk(button, CompletedQuestInk);
            Ui.FlatBorder(button.image, selected ? CompletedQuestSelectedEdge : CompletedQuestEdge, selected ? 1.7f : 1f);
            button.GetComponent<Outline>().enabled = true;
        }

        private static void JournalHeading(Transform body, string text, UiIcon icon, Color? fill = null)
        {
            var strip = Ui.Size(Ui.FlatPanel(body,"JournalHeading",fill ?? Ui.FlatBand,Ui.FlatCardEdge),-1,43);
            Ui.Artwork(strip.transform,icon)?.rectTransform.Anchor(0,.5f,0,.5f,9,-15,-39,-15);
            Ui.Label(strip.transform,"<b>"+GameText.Translate(text)+"</b>",19).rectTransform.Anchor(0,0,1,1,51,1,8,1);
        }

        private void BuildJournalDetail(Window w, Transform body, Transform footer, Transform secondaryAction, JournalEntry entry)
        {
            Color headingInk = entry.Completed ? CompletedQuestInk : Ui.Accent;
            Color? bandFill = entry.Completed ? CompletedQuestSelectedFill : (Color?)null;
            var step = entry.Completed ? default
                : entry.District != null ? GetDistrictQuestStep(entry.District)
                : entry.Id == DistrictInvitationJournalId ? new DistrictQuestStep(S.DistrictInvitationText(GameText.Format), waiting: true)
                : default;
            void DetailParagraph(string text, int size, Color? color = null)
            {
                if (entry.Completed)
                    Para(body, Regex.Replace(GameText.Quest(text) ?? "", @"</?color(?:=[^<>]+)?>", ""), size, CompletedQuestInk);
                else
                    Para(body, QuestPaperInk(text), size, color);
            }

            var heading = Ui.Row(body, -1, 12);
            var title = Ui.Size(Ui.Label(heading, GameText.Translate(entry.Title), 25, color: headingInk), 0, -1, 1);
            title.fontStyle = FontStyle.Bold;
            string state = entry.Completed ? "已完成" : step.Waiting ? "等待中" : "进行中";
            var status = Ui.Label(heading, GameText.Translate(state), 16, TextAnchor.MiddleRight, headingInk);
            Ui.Size(status, Mathf.Max(80, status.preferredWidth + 8));

            if (entry.Event is EventJournalTask task)
            {
                JournalHeading(body,entry.Completed ? "完成结果" : "下一步", UiIcon.Play,bandFill);
                DetailParagraph(task.Next, 19);
                if (!string.IsNullOrEmpty(task.Progress)) DetailParagraph(task.Progress, 18, Ui.Dim);
                if (EventQuestLocation(task) is string place) DetailParagraph(place, 18);
                if (!entry.Completed && task.Action != null)
                    JournalAction(footer, task.ActionLabel, () => { w.Close(); task.Action(); });
                return;
            }

            var q = entry.Quest;
            JournalHeading(body,"任务目标",UiIcon.Quests,bandFill);
            if (q == null)
            {
                string objective = entry.District?.Objective ?? "引荐条件已达成";
                DetailParagraph(objective, 19);
                if (entry.Completed) return;
                string next = step.Next;
                string objectiveText = GameText.Quest(objective);
                if (next?.StartsWith(objectiveText + "\n", StringComparison.Ordinal) == true)
                    next = next.Substring(objectiveText.Length + 1);
                if (!string.IsNullOrEmpty(next) && next != objective && next != objectiveText)
                {
                    JournalHeading(body,"下一步",UiIcon.Play);
                    DetailParagraph(next, 19);
                }
                if (!string.IsNullOrEmpty(step.Location)) DetailParagraph(step.Location, 18, Ui.Dim);
                BuildDistrictJournalProgress(w, body, entry.District, step);

                if (step.Action != null)
                    JournalAction(footer, step.ActionLabel, () => { w.Close(); step.Action(); }).name =
                        step.Action == (Action)OpenDistrictStory ? "DistrictStoryMessage" : "QuestJournalDistrictAction";
                if (step.Action == null)
                    JournalAction(footer, entry.District == null ? "查看主线等待详情" : "查看主线消息",
                        () => { w.Close(); OpenDistrictStory(); }).name = "DistrictStoryMessage";
                else if (step.Action != (Action)OpenDistrictStory)
                {
                    var link = Ui.Button(secondaryAction ?? body, GameText.Translate("查看主线消息"),
                        () => { w.Close(); OpenDistrictStory(); }, 17);
                    link.name = "DistrictStoryMessage";
                    if (secondaryAction != null) ((RectTransform)link.transform).Fill();
                    else Ui.Size(link, -1, 38);
                }
                return;
            }

            DetailParagraph(q.Hint ?? q.Short, 19);
            if (entry.Completed)
            {
                if (S.QuestRewardReceived(entry.Id))
                    DetailParagraph(GameText.Format("获得：{0}", LocalizedQuestReward(q, true)), 18);
                return;
            }

            string nextStep = q.Target == QuestTarget.RacingEnrollment ? S.RacingQualificationBlocker ?? q.Short : q.Short;
            if (!string.IsNullOrEmpty(nextStep) && nextStep != q.Hint)
            {
                JournalHeading(body,"下一步",UiIcon.Play);
                Para(body, QuestPaperInk(nextStep), 19,
                    q.Target == QuestTarget.RacingEnrollment && S.RacingQualificationBlocker != null ? Ui.Warn : Ui.TextColor);
            }
            string progress = ProgressOf(q);
            if (!string.IsNullOrEmpty(progress))
            {
                JournalHeading(body,"达成进度",UiIcon.Report);
                Para(body, QuestPaperInk(progress), 18);
                if (ExpansionProgress(q).HasValue)
                {
                    int total = q.Id == "third_shop" ? 3 : 2;
                    var built = S.OperatingStorefronts.Take(total).ToArray();
                    var stores = Ui.Row(body,56,9);
                    for (int i = 0; i < total; i++)
                    {
                        bool open = i < built.Length;
                        var plate = Ui.Size(Ui.FlatPanel(stores,"Store",open ? Ui.SelectionSurface : Ui.FlatBand),0,56,1);
                        string storeTitle = open ? GameText.Translate(RetailShopTypes.Name(built[i].RetailKind)) : GameText.Format("第 {0} 家",i+1);
                        if (open && RetailShopTypes.All.Contains(built[i].RetailKind))
                            FillItemPortrait(plate.transform,OpeningKindPortrait(built[i].RetailKind)).Anchor(0,.5f,0,.5f,9,-22,-53,-22);
                        else Ui.Artwork(plate.transform,UiIcon.Shop)?.rectTransform.Anchor(0,.5f,0,.5f,12,-20,-52,-20);
                        var caption = Ui.Label(plate.transform,storeTitle,18);
                        caption.rectTransform.Anchor(0,0,1,1,62,0,4,0);
                        FitText(caption,15,18);
                    }
                }
            }
            string location = GuideLocation(q.Target, q.GuideDestination);
            if (!string.IsNullOrEmpty(location))
            {
                Line(body, GameText.Translate("办理地点 / 入口"), 19, Ui.Accent);
                Para(body, QuestPaperInk(location), 18);
            }
            Para(body, GameText.Format("完成奖励　{0}", LocalizedQuestReward(q)), 18, Ui.Good);
            if (q.Lesson && q.Target != QuestTarget.BankSecurities)
            {
                bool canComplete = S.CanCompleteQuestLesson(q.Id);
                if (!canComplete) Para(body, GameText.Translate("按上面的指引操作后，回来确认完成。"), 16, Ui.Dim);
                JournalAction(footer, "已了解，完成这一步", () =>
                {
                    if (!S.CompleteQuestLesson(q.Id)) return;
                    w.Close();
                    UpdateQuestTracker();
                }, canComplete);
                return;
            }
            var (label, action, _) = QuestAction(q.Target, q.GuideDestination);
            if (q.Id is GameSession.BarStockInviteKind or "venue_sponsorship")
            {
                bool later = S.SocialGuideDeferred(q.Id);
                var toggle = Ui.Button(footer, later ? "继续引导" : "先去经营", () =>
                {
                    S.SetSocialGuideAside(q.Id, !later);
                    _questHidden = false;
                    w.Close();
                    UpdateQuestTracker();
                }, 17);
                ((RectTransform)toggle.transform).Anchor(0,0,.42f,1,0,0,4,0);
                if (action != null)
                    ((RectTransform)JournalAction(footer, label, () =>
                    {
                        S.SetSocialGuideAside(q.Id, false);
                        w.Close(); action();
                    }).transform).Anchor(.42f,0,1,1,4,0,0,0);
            }
            else if (action != null)
                JournalAction(footer, label, () => { w.Close(); action(); });
        }

        private void BuildDistrictJournalProgress(Window w, Transform body, DistrictNarrativeNode node, DistrictQuestStep step)
        {
            if (node == null) return;
            string progress = S.DistrictCommerceActive ? S.GetDistrictCommerceStatus(GameText.Format) : step.Progress;
            if (string.IsNullOrEmpty(progress)) return;
            JournalHeading(body,"达成进度",UiIcon.Report);
            Para(body, QuestPaperInk(progress), 18, Ui.Good);
            if (step.Completion.HasValue)
            {
                var track = Ui.Size(Ui.Panel(body, "QuestJournalProgressTrack", Ui.PanelBg2), -1, 7).rectTransform;
                Ui.Panel(track, "QuestJournalProgressFill", Ui.Good).rectTransform.Anchor(0, 0, Mathf.Clamp01(step.Completion.Value), 1);
            }
            if (node.Id == "community.search") BuildCommunityJournalLeads(w, body, step.Lead);
            if (S.DistrictCapitalActive)
            {
                var stakes = S.CapitalStakeProgress();
                for (int i = 0; i < stakes.Length; i += 2)
                {
                    var row = Ui.Row(body, 32, 8);
                    foreach (var stake in stakes.Skip(i).Take(2))
                        Ui.Size(Ui.Label(row, GameText.Translate(stake.Company.Name) + " · " + CapitalRatioText(stake)
                            + (stake.Reached ? " ✓" : ""), 16, color: stake.Reached ? Ui.Good : Ui.Dim), 0, 32, 1);
                }
            }
        }

        private void BuildCommunityJournalLeads(Window w, Transform body, int? currentLead)
        {
            for (int i = 0; i < 3; i++)
            {
                bool found = S.CommunityHasPiece(i);
                bool current = i == currentLead;
                var card = Ui.FlatPanel(body, "QuestJournalCommunityLead_" + i, current ? Ui.FlatRow : Ui.FlatWell,
                    current ? Ui.FlatHotEdge : Ui.FlatCardEdge).rectTransform;
                Ui.VList(card, 3, 8);
                var row = Ui.Row(card, 36, 8);
                string id = GameSession.CommunityLeadPerson(i);
                string person = GameText.Translate(S.CityPerson(id)?.Name ?? id);
                string piece = GameText.Translate(GameSession.CommunityPieceName(i));
                var heading = Ui.Label(row, GameText.Format("{0} · {1}", piece, person), 18);
                heading.fontStyle = FontStyle.Bold;
                Ui.Size(heading, 0, -1, 1);
                if (found)
                {
                    DialoguePill(row, GameText.Translate("已完成"), 15, Ui.FlatBand, Ui.Good);
                    continue;
                }
                if (current)
                {
                    if (S.CommunityBoxAvailable(i)) Para(card, QuestPaperInk(S.CommunityLeadStatus(i, GameText.Format)), 17);
                    continue;
                }
                var step = GetCommunityQuestStep(i);
                if (step.Action != null)
                    Ui.FitButtonWidth(Ui.Button(row, GameText.Translate(step.ActionLabel), () => { w.Close(); step.Action(); }, 17), 36);
                Para(card, QuestPaperInk(S.CommunityBoxAvailable(i) ? S.CommunityLeadStatus(i, GameText.Format) : step.Next), 17);
                if (!string.IsNullOrEmpty(step.Location)) Para(card, QuestPaperInk(step.Location), 16, Ui.Dim);
            }
        }

        private static Button JournalAction(Transform footer, string label, Action onClick, bool enabled = true)
        {
            var button = Ui.Button(footer, GameText.Translate(label), onClick, 18, Ui.ButtonHot, enabled);
            ((RectTransform)button.transform).Fill();
            return button;
        }

        private static QuestTarget TargetFor(ShopTab tab)
        {
            switch (tab)
            {
                case ShopTab.Stock: return QuestTarget.Stock;
                case ShopTab.Pricing: return QuestTarget.Pricing;
                case ShopTab.Orders: return QuestTarget.Orders;
                case ShopTab.Renovate: return QuestTarget.Renovate;
                case ShopTab.Staff: return QuestTarget.Staff;
                default: return QuestTarget.Counter;
            }
        }
        private static readonly QuestTarget[] BusinessTargets = { QuestTarget.Finance, QuestTarget.Direct, QuestTarget.Enterprise, QuestTarget.Ventures, QuestTarget.Creators, QuestTarget.Property, QuestTarget.Park };
        private string GuideLocation(QuestTarget target, Place destination = null)
        {
            if (destination != null)
            {
                string step = target == QuestTarget.Renovate ? "装修"
                    : target == QuestTarget.Stock ? "库存" : target == QuestTarget.Counter ? "柜台" : null;
                string name = S.ShopAt(destination) is OwnedShop shop ? S.ShopTitle(shop) : destination.Name;
                string location = GameText.Format("地点：{0}", GameText.Translate(name));
                return step == null ? location : location + " → " + GameText.Translate(step);
            }
            if (target == QuestTarget.Market && S.ShopSupplyMarketId(S.RetailKind) is string marketId)
            {
                var market = S.PurchaseDestination(S.City.GetPlace(marketId));
                return QuestStreetLocation(market);
            }
            if(S.RetailKind!="computer")
            {
                if(target==QuestTarget.Market)return S.RetailKind=="restaurant"?"地点：农贸市场 · 采购大米与配菜":S.RetailKind=="secondhand"?"位置：自己的店 → 柜台 · 收购旧物":S.RetailKind==PetShopCatalog.ShopKind?"地点：水塔北路 · 暖爪宠物用品批发市场":"地点：对应品类的批发店 · 或手机网购";
                if(target==QuestTarget.Stock)return "位置：自己的店 → 右侧“库存”页";
                if(target==QuestTarget.Counter)return "位置：自己的店 → 右侧“柜台”页";
            }
            switch (target)
            {
                case QuestTarget.Cooker: return "位置：家里 · 电饭锅";
                case QuestTarget.Bed: return MarketFriendHere ? "位置：电子批发市场" : "位置：家里 · 床边";
                case QuestTarget.Agency:
                    return S.City.HasPlace("agency") && S.City.GetPlace("agency") is Place agency
                        ? QuestStreetLocation(agency)
                        : "";
                case QuestTarget.Renovate: return "位置：自己的店 → 右侧“装修”页";
                case QuestTarget.Stock: return "位置：自己的店 · 货架";
                case QuestTarget.Market: return "地点：<color=#80551F>电子市场</color> · 配件档口";
                case QuestTarget.Counter: return "位置：自己的店 · 收银台";
                case QuestTarget.Staff: return "位置：自己的店 → 右侧“员工”页";
                case QuestTarget.PhoneShop: return "地点：商业街 · <color=#80551F>手机店</color>";
                case QuestTarget.BankSecurities: return "地点：旧塔支行柜台";
                case QuestTarget.CommunityGoal: return "片区：旧塔";
                case QuestTarget.RacingEnrollment: return "地点：旧塔赛场车库";
                case QuestTarget.ScooterDealer:
                    return ScooterDealer is Place dealer
                        ? QuestStreetLocation(dealer)
                        : "";
                case QuestTarget.Mall: return "地点：商业街 · <color=#80551F>宜居家具城</color>";
                case QuestTarget.Upgrades: return "设备在街上的对应商店购买，家具在店铺“装修”页摆放。";
                case QuestTarget.Pricing: return "位置：自己的店 → 右侧“定价”页";
                case QuestTarget.Orders: return "位置：自己的店 → 右侧“订单”页";
                case QuestTarget.Restock: return "入口：手机 → 网购";
                case QuestTarget.Finance: return "入口：资产 → 经营中的店铺。";
                case QuestTarget.Enterprise: return "入口：电脑店 → 订单 → 企业订单。";
                case QuestTarget.Direct: return "入口：经营 → 店 → 直供协议与账款。";
                case QuestTarget.Ventures: return "地点：安居房产·旧塔店";
                case QuestTarget.Park: return "入口：前往园区 → 园区管理";
                case QuestTarget.Creators: return "入口：品牌 → “代言人（KOL）”。";
                case QuestTarget.Property: return "入口：资产 → 我的物业；购买前往所属中介。";
                default: return "";
            }
        }

        private string QuestStreetLocation(Place place) => GameText.Format("地点：{0} · {1}",
            GameText.Translate(S.City.StreetName(place.StreetId)), $"<color=#80551F>{GameText.Translate(place.Name)}</color>");
    }
}
