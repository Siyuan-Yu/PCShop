using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private const KeyCode QuestHotkey = KeyCode.R;
        private const KeyCode ContactsHotkey = KeyCode.K;
        private const KeyCode StockHotkey = KeyCode.J;
        private const KeyCode RacingHotkey = KeyCode.T;

        private const int HudTopInset = 6;
        private const int HudCompactTopHeight = 58;
        private const int HudStackedPrimaryHeight = 48;
        private const int HudStackedStatusHeight = 48;
        private const int HudStackedTopHeight = HudStackedPrimaryHeight + HudStackedStatusHeight + 4;
        private const int HudOverlayReferenceHeight = 78;
        private const int HudFunctionGap = 4;
        private const int HudFunctionHeight = 60;
        private const int HudFunctionButtonWidth = 144;
        private const int HudActionCaptionSize = 18;
        private const int HudStatusGap = 6;
        private const int HudDateWidth = 254, HudCashWidth = 250;
        private const int HudLocationWidth = 230, HudStatsWidth = 324;
        private const int HudFoldWidth = 166, HudNoticeWidth = 134, HudMenuWidth = 106;
        private const int HudSystemWidth = HudFoldWidth + HudNoticeWidth + HudMenuWidth + 2 * HudStatusGap;
        private int _hudTopHeight = HudCompactTopHeight;
        private RectTransform _hudTopBar, _hudTopRow, _hudStatusRow;
        private Text _hudShopState;
        private Text _hudHunger, _hudHealth, _hudStress, _hudEnergy, _hudFame;
        private Image _hudEnergyFill;
        private LayoutElement _hudTimeLayout;
        private float _hudTimePreferredWidth;
        private RectTransform _hudTravelRow;
        private RectTransform _hudFunctionBar;
        private RectTransform _hudShortcutRow;
        private Text _hudBackpackLoad;
        private (double carried, double limit)? _shownBackpackLoad;
        private Button _hudFoldButton;
        private bool _hudFunctionsCollapsed;
        private bool HudFunctionsVisible => !_hudFunctionsCollapsed;
        private const int HudTravelHeight = 62;
        private const int HudTravelTop = 8 + HudTravelHeight;
        private const int HudTravelButtonHeight = 48;
        private float HudFunctionOffset => _hudTopHeight - HudOverlayReferenceHeight
            + (HudFunctionsVisible ? HudFunctionGap + HudFunctionHeight + 2 : 0);
        private float _appliedHudFunctionOffset = -1;
        private RectTransform _appliedShopDock, _appliedHomeDock;
        private Button _brandButton;
        private Button _stockMarketButton;
        private Button _racingButton, _footballButton;
        private float _fittedHudWidth;
        private float _fittedTravelWidth;
        private Button _pauseButton;
        private Text _pauseLabel;
        private readonly List<(Button button, int speed)> _speedButtons = new List<(Button, int)>();

        private RectTransform BuildHudStatusRow(string name)
        {
            var row = Ui.Row(_hudTopBar, 36, HudStatusGap);
            row.name = name;
            row.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(7, 7, 0, 0);
            return row;
        }

        private static void PlaceHudTileIcon(Image icon)
        {
            if (icon != null) icon.rectTransform.Anchor(0, .5f, 0, .5f, 7, -15, -37, -15);
        }

        private static Text HudTileText(Transform tile, string text, int size, Color color, bool upper)
        {
            var label = Ui.Label(tile, text, size, TextAnchor.MiddleLeft, color);
            if (upper) label.rectTransform.Anchor(0, .53f, 1, 1, 46, 0, 10, 2);
            else label.rectTransform.Anchor(0, 0, 1, .53f, 46, 2, 10, 0);
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            return label;
        }

        private void BuildHudLocation(Transform parent)
        {
            var location = Ui.Size(Ui.Rect(parent, "HudLocation"), HudLocationWidth, flexWidth: 1);
            _placeText = Ui.Label(location, "", Ui.BodyTextSize, TextAnchor.MiddleCenter, Ui.ChromeInk);
            _placeText.rectTransform.Anchor(0, .5f, 1, 1, 2, 0, 2, 0);
            _placeText.resizeTextForBestFit = true;
            _placeText.resizeTextMinSize = Ui.SecondaryTextSize;
            _placeText.resizeTextMaxSize = Ui.BodyTextSize;
            _placeText.verticalOverflow = VerticalWrapMode.Truncate;
            _hudShopState = Ui.Label(location, "", Ui.SecondaryTextSize, TextAnchor.MiddleCenter, Ui.ChromeDim);
            _hudShopState.rectTransform.Anchor(0, 0, 1, .5f, 2, 0, 2, 0);
            _hudShopState.verticalOverflow = VerticalWrapMode.Truncate;
            var hit = location.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.Tip(() => _placeText.text + "\n" + _hudShopState.text);
        }

        private void BuildHudPlayerStats(Transform parent)
        {
            var stats = Ui.Size(Ui.Panel(parent, "HudPlayerStats", Color.clear), HudStatsWidth);
            stats.Tip(StatsTip);
            var upper = Ui.Row(stats.transform, 20, 4).Anchor(0, .5f, 1, 1, 6, 2, 6, 0);
            var lower = Ui.Row(stats.transform, 20, 4).Anchor(0, 0, 1, .5f, 6, 0, 6, 2);

            _hudHunger = BuildHudStat(upper, UiIcon.Hunger);
            _hudHealth = BuildHudStat(upper, UiIcon.Health);
            _hudStress = BuildHudStat(upper, UiIcon.Stress);
            _hudEnergy = BuildHudStat(lower, UiIcon.Energy, width: 196, surface: Ui.SelectionSurface);
            _hudFame = BuildHudStat(lower, UiIcon.Prestige, width: 112);

            _hudEnergy.rectTransform.Anchor(0, 0, 0, 1, 26, 0, -137, 0);
            var energyCell = _hudEnergy.transform.parent;
            _hudEnergyFill = Ui.Bar(energyCell, 0, Ui.ButtonHot);
            var track = _hudEnergyFill.transform.parent.GetComponent<Image>();
            track.color = new Color32(220, 193, 152, 255);
            track.rectTransform.Anchor(0, .5f, 1, .5f, 137, -4, 7, -4);
            track.raycastTarget = _hudEnergyFill.raycastTarget = false;
        }

        private static Text BuildHudStat(Transform parent, UiIcon icon, int width = 0, Color? surface = null)
        {
            var cell = Ui.Size(Ui.Panel(parent, "HudStat_" + icon, surface ?? Ui.HudTile), width, flexWidth: 1);
            Ui.Round(cell);
            cell.raycastTarget = false;
            var artwork = Ui.Artwork(cell.transform, icon);
            if (artwork != null) artwork.rectTransform.Anchor(0, .5f, 0, .5f, 5, -9, -23, -9);
            var label = Ui.Label(cell.transform, "", Ui.CompactButtonTextSize);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.rectTransform.Anchor(0, 0, 1, 1, 26, 0, 4, 0);
            return label;
        }

        private void RefreshHudPlayerStats(PlayerStats player)
        {
            _hudHunger.text = GameText.Format("饱腹 {0:0}", System.Math.Ceiling(player.Hunger));
            _hudHunger.color = player.Hunger <= HungerCriticalThreshold ? Ui.Warn
                : player.Hunger <= HungerWarningThreshold ? Ui.Accent : Ui.TextColor;
            _hudHealth.text = GameText.Format("健康 {0:0}", player.Health);
            _hudStress.text = GameText.Format("压力 {0:0}", player.Stress);
            _hudStress.color = player.Stress >= PlayerStats.HighStressThreshold ? Ui.Warn : Ui.TextColor;
            _hudFame.text = GameText.Format("名望 {0:0.0}", S.PlayerShop.Reputation);

            bool exhausted = S.EnergyExhausted;
            _hudEnergy.text = exhausted ? GameText.Format("精力耗尽 {0}", Ui.Hm(S.EnergyAwakeMinutesLeft))
                : GameText.Format("精力 {0:0}/{1:0}", player.Energy, player.MaxEnergy);
            _hudEnergy.color = exhausted ? Ui.Warn : Ui.TextColor;
            float energy = exhausted ? 0 : Mathf.Clamp01((float)(player.Energy / player.MaxEnergy));
            _hudEnergyFill.rectTransform.anchorMax = new Vector2(energy, 1);
            _hudEnergyFill.enabled = energy > 0;
        }

        private void BuildHudTimeControls(Transform parent)
        {
            const int padding = 3;
            const int gap = 2;
            const int pauseWidth = 88;
            const int speedWidth = 56;
            var panel = Ui.FlatPanel(parent, "HudTimeControls", Ui.ChromeWell, Ui.ChromeEdge);
            _hudTimePreferredWidth = padding * 2 + pauseWidth + TimeController.Speeds.Length * (speedWidth + gap);
            _hudTimeLayout = Ui.Size(panel, _hudTimePreferredWidth).GetComponent<LayoutElement>();
            var controls = Ui.Row(panel.transform, 36, gap).Fill();
            controls.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(padding, padding, 1, 1);
            controls.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;

            _pauseButton = Ui.Size(Ui.Button(controls, GameText.Translate("暂停"), () => S.Time.TogglePause(), 17, Ui.HudTile), pauseWidth, 36);
            Ui.UseCaptionWeight(_pauseButton, FontStyle.Normal);
            _pauseButton.name = "HudPauseTime";
            _pauseLabel = _pauseButton.GetComponentInChildren<Text>();
            _pauseLabel.rectTransform.Anchor(0, 0, 1, 1, 8, 6, 8, 6);
            _pauseLabel.resizeTextForBestFit = true;
            _pauseLabel.resizeTextMinSize = 13;
            _pauseLabel.resizeTextMaxSize = 17;
            _pauseButton.Tip(() => GameText.Translate(S.Time.IsHeld
                ? "窗口打开或装修时自动暂停，结束后恢复。"
                : S.Time.IsUserPaused ? "继续 · 快捷键 空格" : "暂停 · 快捷键 空格"));
            for (int i = 0; i < TimeController.Speeds.Length; i++)
            {
                int speed = TimeController.Speeds[i];
                string label = TimeController.SpeedLabel(speed);
                var button = Ui.Size(Ui.Button(controls, label, () => S.Time.SetSpeed(speed), 17, Ui.HudTile), speedWidth, 36);
                Ui.UseCaptionWeight(button, FontStyle.Normal);
                button.name = "HudSpeed_" + speed;
                var caption = button.GetComponentInChildren<Text>();
                caption.rectTransform.Anchor(0, 0, 1, 1, 8, 6, 8, 6);
                caption.horizontalOverflow = HorizontalWrapMode.Overflow;
                int shortcut = i + 1;
                button.Tip(() => GameText.Format("{0} 游戏速度 · 快捷键 {1}", label, shortcut));
                _speedButtons.Add((button, speed));
            }
        }

        private void RefreshHudTimeControls()
        {
            bool tutorialPaused = S.OpeningClockFrozen || S.RequiredTutorialPaused;
            bool paused = !S.Time.IsRunning || tutorialPaused || S.ManualActivityClockPaused;
            Ui.SetButtonFill(_pauseButton, paused ? Ui.ButtonHot : Ui.HudTile);
            _pauseLabel.text = GameText.Translate(S.ManualActivityClockPaused ? "活动暂停" : S.Time.IsHeld ? "窗口暂停"
                : tutorialPaused ? "教学暂停" : S.Time.IsUserPaused ? "继续" : "暂停");
            foreach (var (button, speed) in _speedButtons)
                Ui.SetButtonFill(button, S.Time.Speed == speed ? Ui.SelectedButton(true) : Ui.HudTile);
        }

        private void RefreshHudLanguage()
        {
            foreach (var caption in _hudPanelCaptions)
            {
                caption.Key.font = Ui.Font;
                caption.Key.text = GameText.Translate(caption.Value);
            }
            _pauseLabel.font = Ui.Font;
            RefreshHudTimeControls();
            _hudHunger.font = _hudHealth.font = _hudStress.font = _hudFame.font = _hudEnergy.font = _placeText.font = _hudShopState.font = Ui.Font;
            _hintText.font = Ui.Font;
            _cashCaption.font = Ui.Font;
            _cashCaption.text = GameText.Translate("可用现金");
            _dateText.font = _timeWeatherText.font = Ui.Font;
            foreach (var menu in _shortcutMenus) menu.Stamp = null;
            RefreshShortcutMenus();
            _hudBackpackLoad.font = Ui.Font;
            _shownBackpackLoad = (-1, -1);
            UpdateHudFoldCaption();
            if (_cityActivityHud != null)
                foreach (var label in _cityActivityHud.GetComponentsInChildren<Text>(true)) label.font = Ui.Font;
        }

        private void UpdateHudFoldCaption()
        {
            var caption = _hudFoldButton.GetComponentInChildren<Text>();
            caption.font = Ui.Font;
            caption.text = GameText.Translate(HudFunctionsVisible ? "收起功能栏 ▲  Tab" : "展开功能栏 ▼  Tab");
        }

        private void BuildHudSystemControls(Transform parent)
        {
            _hudFunctionsCollapsed = PlayerPrefs.GetInt("petshop:hud-functions-collapsed", 0) != 0;
            _hudFoldButton = Ui.Size(Ui.Button(parent, "", ToggleHudFunctions, 17, Ui.HudTile), HudFoldWidth);
            _hudFoldButton.name = "HudFoldFunctions";
            _hudFoldButton.Tip(() => GameText.Translate("Tab · 收起或展开功能栏"));
            var notice = Ui.Size(HudPanelButton(parent, "通知", NoticeHotkey, OpenNoticeHistory,
                "查看本次会话的通知记录。", Ui.HudTile, iconSize: 24, labelSize: 17), HudNoticeWidth, -1, 0);
            notice.name = "HudNotifications";
            var badge = Ui.Panel(notice.transform, "UnreadCount", Ui.PendingSurface);
            badge.raycastTarget = false;
            badge.rectTransform.Anchor(1, .5f, 1, .5f, -62, -11, 32, -11);
            _noticeCountText = Ui.Label(badge.transform, "", 15, TextAnchor.MiddleCenter, Ui.Accent);
            _noticeCountText.fontStyle = FontStyle.Bold;
            _noticeCountText.rectTransform.Fill();
            badge.gameObject.SetActive(false);
            Ui.Size(HudPanelButton(parent, "菜单", KeyCode.Escape, OpenSystemPanel,
                "存档、读档、重新开始和音效设置。", Ui.HudTile, iconSize: 24, labelSize: 17), HudMenuWidth, -1, 0).name = "HudMenu";
        }

        private void BuildHudShortcuts(Transform parent)
        {
            _hudFunctionBar = Ui.Panel(parent, "HudFunctionBar", Ui.Chrome).rectTransform;
            PlaceHudFunctionBar();
            var row = Ui.Row(_hudFunctionBar, 52, 8).Fill();
            _hudShortcutRow = row;
            row.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(10, 10, 5, 5);
            HudPanelButton(row, "我的", KeyCode.U, OpenMyPanel, "个人资料、饮食、住处、我的资产与人物关系。");
            var backpack = HudPanelButton(row, "背包", KeyCode.B, ToggleBackpack, "身上带的物品与负重。");
            backpack.name = "HudBackpack";
            _hudBackpackLoad = Ui.Label(backpack.transform, "", 15, TextAnchor.MiddleLeft, Ui.Dim);
            _hudBackpackLoad.name = "HudBackpackLoad";
            _hudBackpackLoad.rectTransform.Anchor(0, 0, 1, 0, 52, 1, 12, -16);
            _hudBackpackLoad.horizontalOverflow = HorizontalWrapMode.Overflow;
            HudPanelButton(row, "手机", KeyCode.P, OpenPhone, "通讯录与智能手机应用。");
            HudPanelButton(row, "地图", KeyCode.M, OpenLakeMap, "查看青湾地图、预览路线并前往地点。").name = "HudMap";
            var contacts = HudPanelButton(row, "联系人", ContactsHotkey, OpenContactsPanel, "直接打开手机里的通讯录。");
            contacts.name = "HudContacts";
            HudPanelButton(row, "任务", QuestHotkey, OpenQuests, "当前任务与待办。");
            HudPanelButton(row, "日程", KeyCode.C, OpenSchedulePanel, "按天查看已经安排的事项。").name = "HudCalendar";
            HudPanelButton(row, "经营", KeyCode.H, OpenStoreManagement, "各门店的经营、员工、采购与补货。").name = "HudManagement";
            HudPanelButton(row, "物价", KeyCode.I, OpenMarketPanel, "查看本期物价、历史涨跌和报价走势。").name = "HudPrices";
            _stockMarketButton = HudPanelButton(row, "股市", StockHotkey, () =>
            {
                if (S?.HasSmartphone == true) OpenCityInvestments();
            }, "打开手机里的「证券」。");
            _stockMarketButton.interactable = S?.HasSmartphone == true;
            _stockMarketButton.name = "HudStockMarket";
            _stockMarketButton.Tip(() => S?.HasSmartphone == true
                ? GameText.Format("<b>{0}</b>　快捷键：{1}\n{2}", GameText.Translate("股市"),
                    HotkeyLabel(StockHotkey), GameText.Translate("打开手机里的「证券」。"))
                : GameText.Translate("购买智能手机后可用。"));
            if (!GameSession.FirstChapterTrial)
            {
                const string racingDescription = "查看赛场和比赛安排。";
                _racingButton = HudPanelButton(row, "赛车", RacingHotkey, () =>
                {
                    if (S?.RacingUnlocked == true) OpenLeague(LeagueSport.Racing);
                }, racingDescription);
                _racingButton.name = "HudRacing";
                _racingButton.interactable = S?.RacingUnlocked == true;
                _racingButton.Tip(() => GameText.Translate(S?.RacingAccessBlocker)
                    ?? GameText.Format("<b>{0}</b>　快捷键：{1}\n{2}", GameText.Translate("赛车"),
                        HotkeyLabel(RacingHotkey), GameText.Translate(racingDescription)));
            }
            _footballButton = HudPanelButton(row, "足球", KeyCode.Y, () => OpenLeague(LeagueSport.Football),
                "查看五人制赛历和积分，前往桥东运动场。");
            _footballButton.name = "HudFootball";
            _footballButton.interactable = S?.FootballUnlocked == true;
            _footballButton.Tip(() => GameText.Translate(S?.FootballAccessBlocker ?? "五人制联赛 · 快捷键 Y"));
            _brandButton = HudPanelButton(row, "品牌", KeyCode.L, OpenBrandOverview, "品牌、展会、代言人与直播。");
            _brandButton.name = "HudBrand";
            _brandButton.gameObject.SetActive(S?.BrandManagementUnlocked == true);
            // Leave the same room for every caption, including the longest three-character title.
            foreach (RectTransform child in row)
                child.GetComponent<LayoutElement>().minWidth = HudFunctionButtonWidth;
            _hudFunctionBar.gameObject.SetActive(HudFunctionsVisible);
        }

        private void PlaceHudFunctionBar()
        {
            int top = HudTopInset + _hudTopHeight + HudFunctionGap;
            _hudFunctionBar.Anchor(0, 1, 1, 1, 12, -top - HudFunctionHeight, 12, top);
        }

        private void RefreshHudBackpackLoad()
        {
            var load = (S.CarriedKg, S.CarryLimitKg);
            if (_shownBackpackLoad == load) return;
            _shownBackpackLoad = load;
            _hudBackpackLoad.color = load.CarriedKg > load.CarryLimitKg ? Ui.Warn : Ui.Dim;
            _hudBackpackLoad.text = GameText.Format("{0:0.##}/{1:0.##} 千克", load.CarriedKg, load.CarryLimitKg);
        }

        private void ToggleHudFunctions()
        {
            _hudFunctionsCollapsed = !_hudFunctionsCollapsed;
            PlayerPrefs.SetInt("petshop:hud-functions-collapsed", _hudFunctionsCollapsed ? 1 : 0);
            ApplyHudFunctionLayout();
        }

        private void ApplyHudFunctionLayout()
        {
            bool barHeader = _barHud != null;
            if (_appliedHudFunctionOffset == HudFunctionOffset && _appliedShopDock == _dock && _appliedHomeDock == _homeDock
                && _appliedBarHeader == barHeader)
                return;
            _appliedBarHeader = barHeader;
            _appliedHudFunctionOffset = HudFunctionOffset;
            _appliedShopDock = _dock;
            _appliedHomeDock = _homeDock;
            _hudFunctionBar.gameObject.SetActive(HudFunctionsVisible);
            UpdateHudFoldCaption();
            float shift = HudFunctionOffset;
            if (_questPanel != null)
            {
                var rect = _questPanel.rectTransform;
                rect.offsetMax = new Vector2(rect.offsetMax.x, -QuestTrackerTop);
                rect.offsetMin = new Vector2(16, -(QuestTrackerTop - _questText.rectTransform.offsetMax.y + 118));
            }
            foreach (var button in new[] { _shopDockToggle, _homeDockToggle })
                if (button != null)
                {
                    var rect = (RectTransform)button.transform;
                    rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -93 - shift);
                }
            foreach (var dock in new[] { _dock, _homeDock })
                if (dock != null) dock.offsetMax = new Vector2(dock.offsetMax.x, -120 - shift);
            foreach (var panel in new[] { _placePanel, _homePlacementPanel })
                if (panel != null) panel.offsetMax = new Vector2(panel.offsetMax.x, -80 - shift);
            if (_storageWarning != null)
            {
                var rect = (RectTransform)_storageWarning.transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -90 - shift);
            }
            if (_chaseText != null)
            {
                var rect = (RectTransform)_chaseText.transform.parent;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -102.5f - shift);
            }
            if (_hungerBanner != null)
            {
                var rect = _hungerBanner.rectTransform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -176 - shift);
            }
            RefreshToastPlacement();
        }

        private bool _appliedBarHeader;
        private float QuestTrackerTop => 82 + HudFunctionOffset + (_barHud != null ? 52 : 0);

        private void FitHudTopRow()
        {
            float availableWidth = _hudTopBar.rect.width;
            float primaryWidth = HudRowPreferredWidth(_hudTopRow) - _hudTimeLayout.preferredWidth + _hudTimePreferredWidth;
            bool stacked = availableWidth < primaryWidth + HudRowPreferredWidth(_hudStatusRow)
                || availableWidth * _hudCanvas.scaleFactor < 1440;
            int height = stacked ? HudStackedTopHeight : HudCompactTopHeight;
            if (availableWidth > 0 && (!Mathf.Approximately(availableWidth, _fittedHudWidth) || _hudTopHeight != height))
            {
                _fittedHudWidth = availableWidth;
                _hudTopHeight = height;
                _hudTimeLayout.preferredWidth = stacked ? HudSystemWidth : _hudTimePreferredWidth;
                _hudTopBar.offsetMin = new Vector2(_hudTopBar.offsetMin.x, -HudTopInset - height);
                if (stacked)
                {
                    _hudTopRow.Anchor(0, 1, 1, 1, 0, -1 - HudStackedPrimaryHeight, 0, 1);
                    _hudStatusRow.Anchor(0, 0, 1, 0, 0, 1, 0, -1 - HudStackedStatusHeight);
                    FitHudRow(_hudTopRow, availableWidth);
                    FitHudRow(_hudStatusRow, availableWidth);
                }
                else
                {
                    _hudTopRow.Anchor(0, 0, 0, 1, 0, 4, -primaryWidth, 4);
                    _hudStatusRow.Anchor(0, 0, 1, 1, primaryWidth, 4, 0, 4);
                    _hudTopRow.localScale = _hudStatusRow.localScale = Vector3.one;
                }
                PlaceHudFunctionBar();
                FitHudRow(_hudShortcutRow, _hudFunctionBar.rect.width);
                ApplyHudFunctionLayout();
            }
            float travelWidth = ((RectTransform)_hudTravelRow.parent).rect.width;
            if (travelWidth > 0 && !Mathf.Approximately(travelWidth, _fittedTravelWidth))
            {
                _fittedTravelWidth = travelWidth;
                FitHudRow(_hudTravelRow, travelWidth);
            }
        }

        private static void FitHudRow(RectTransform row, float availableWidth)
        {
            if (availableWidth <= 0) return;
            float rowWidth = Mathf.Max(availableWidth, HudRowPreferredWidth(row));
            row.sizeDelta = new Vector2(rowWidth - availableWidth, row.sizeDelta.y);
            row.localScale = Vector3.one * (availableWidth / rowWidth);
        }

        private static float HudRowPreferredWidth(RectTransform row)
        {
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            float preferredWidth = layout.padding.horizontal;
            int visible = 0;
            foreach (RectTransform child in row)
            {
                if (!child.gameObject.activeSelf) continue;
                preferredWidth += LayoutUtility.GetPreferredWidth(child);
                visible++;
            }
            return preferredWidth + Mathf.Max(0, visible - 1) * layout.spacing;
        }

    }
}
