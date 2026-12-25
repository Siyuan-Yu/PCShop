using System;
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
        private RectTransform _barHud, _barMenu, _barPeople, _barPopup, _barToast, _barTitle, _barLeave, _barManage;
        private Text _barClock, _barRemaining, _barMovement, _barEmptyState, _barOrderReason, _barTreatReason;
        private long _barEmptyStateMinute = -1;
        private RectTransform _barSeatCue;
        private Image _barProgress;
        private Button _barOrder, _barTreatButton;
        private GameSession _barSession;
        private Place _barPlace;
        private IReadOnlyList<BarPatron> _barPrevious = Array.Empty<BarPatron>();
        private readonly Dictionary<string, Text> _barPatronStates = new Dictionary<string, Text>();
        private readonly Dictionary<string, Button> _barNames = new Dictionary<string, Button>();
        private readonly HashSet<string> _barNotified = new HashSet<string>();
        private (CityActivityDefinition Def, int Choice)[] _barDrinks;
        private string _barActivityId, _barSelectedPerson, _barLastMovement, _barPeopleKey;
        private int _barSelectedDrink, _barNoticeNight = int.MinValue;
        private bool _barNextDrink;
        private float _barToastUntil;
        private Vector2 _barSize;
        private float _barHeaderTop;
        private float BarHeaderTop => 90 + HudFunctionOffset;

        private void OpenBarRoom(Place place)
        {
            if (S.CurrentPlace != place) return;
            if (_barPlace != place || _barSession != S) CreateBarRoom(place);
            _barHud.gameObject.SetActive(true);
        }

        internal bool BarRoomAvailable(Place place)
        {
            if (place?.Business != "venue_bar" || S.IsGameOver || MainMenuOpen || _barCounterWindow is { Closed: false }
                || S.CurrentOnsite != null) return false;
            var running = S.RunningCityActivity;
            if (GameSession.IsBarVisit(running) && !GameSession.IsBarWalkIn(running)) return false;
            var pending = S.PendingVenueActivity(place);
            return (pending == null || GameSession.IsBarWalkIn(pending)) && S.OnsiteActivityAt(place) == null;
        }

        private void CreateBarRoom(Place place)
        {
            ClearBarRoom();
            _barPlace = place;
            _barSession = S;
            _barPrevious = S.BarPatrons(place);
            _barDrinks = CityLifeCatalog.Activities.Where(d => d.VenueId == place.Id && !d.EventOnly && GameSession.IsBarDrinkService(d))
                .SelectMany(d => Enumerable.Range(0, d.ServiceCount).Select(choice => (Def: d, Choice: choice)))
                .OrderBy(d => d.Def.Service(d.Choice).Alcohol > 0 ? 0 : d.Def.Services?.Length > 1 ? 1 : 2)
                .ToArray();
            _barHud = Ui.Rect(_hudCanvas.transform, "BarRoomHud").Fill();
            _barClock = Ui.Label(_barHud, "", 21, color: Ui.ChromeInk);
            var title = Ui.FlatPanel(_barHud, "BarTitle", Ui.Chrome);
            _barTitle = title.rectTransform;
            _barClock.rectTransform.SetParent(title.transform, false);
            _barClock.rectTransform.Fill(10);
            _barClock.fontStyle = FontStyle.Bold;
            _barClock.horizontalOverflow = HorizontalWrapMode.Overflow;
            var leave = Ui.Button(_barHud, "返回街上", _ctrl.LeaveCurrentPlace, 18, Ui.Chrome);
            _barLeave = (RectTransform)leave.transform;
            if (S.IsOwnedVenue(place))
            {
                var manage = Ui.Button(_barHud, "经营酒吧", () => OpenVenueManagement(place), 17);
                _barManage = (RectTransform)manage.transform;
            }
            _barMenu = Ui.FlatPanel(_barHud, "BarDrinks", Ui.FlatWindow).rectTransform;
            _barMenu.pivot = new Vector2(1, 1);
            _barPeople = Ui.FlatPanel(_barHud, "BarPatrons", Ui.FlatWindow).rectTransform;
            var cue = Ui.FlatPanel(_barHud, "BarSeatCue", Ui.Chrome);
            cue.raycastTarget = false;
            _barSeatCue = cue.rectTransform;
            Ui.Label(_barSeatCue, GameText.Translate("你的吧台座位"), 17, TextAnchor.MiddleCenter, Ui.ChromeGold)
                .rectTransform.Fill(5);
            _barSeatCue.SetAsFirstSibling();
            _barSeatCue.gameObject.SetActive(false);
            LayoutBarRoom();
            BuildBarMenu();
            _barMenu.gameObject.SetActive(_ctrl.BarPlayerSeated);
            _barPeople.gameObject.SetActive(false);
        }

        private void ClearBarRoom()
        {
            if (_barHud != null)
            {
                _barHud.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_barHud.gameObject);
            }
            _barHud = _barMenu = _barPeople = _barPopup = _barToast = null;
            _barSeatCue = null;
            _barTitle = _barLeave = _barManage = null;
            _barTreatButton = null;
            _barEmptyState = null;
            _barPlace = null;
            _barPrevious = Array.Empty<BarPatron>();
            _barActivityId = _barSelectedPerson = _barLastMovement = _barPeopleKey = null;
            _barSelectedDrink = 0;
            _barNextDrink = false;
            _barPatronStates.Clear();
            foreach (var button in _barNames.Values)
                if (button != null) UnityEngine.Object.Destroy(button.gameObject);
            _barNames.Clear();
        }

        private void LayoutBarRoom()
        {
            _barSize = _barHud.rect.size;
            _barHeaderTop = BarHeaderTop;
            _barTitle.Anchor(0, 1, 0, 1, 18, -_barHeaderTop - 42, -430, _barHeaderTop);
            _barLeave.Anchor(1, 1, 1, 1, -159, -_barHeaderTop - 42, 18, _barHeaderTop);
            if (_barManage != null) _barManage.Anchor(1, 1, 1, 1, -295, -_barHeaderTop - 42, 171, _barHeaderTop);
            float menuWidth = Mathf.Clamp(_barSize.x * .224f, 292, 420);
            float menuTop = _barHeaderTop + 53;
            float menuHeight = Mathf.Clamp(_barSize.y - menuTop - 80, 320, 493);
            _barMenu.Anchor(1, 1, 1, 1, -18 - menuWidth, -menuTop - menuHeight, 18, menuTop);
            float peopleWidth = Mathf.Clamp(_barSize.x - menuWidth - 85, 510, 770);
            _barPeople.Anchor(0, 0, 0, 0, 18, 70, -18 - peopleWidth, -320);
        }

        private void UpdateBarRoom()
        {
            var place = S.CurrentPlace;
            if (_barSession != S)
            {
                ClearBarRoom();
                _barSession = S;
                _barNotified.Clear();
            }
            if (!BarRoomAvailable(place))
            {
                if (_barHud != null) ClearBarRoom();
                return;
            }
            if (_barPlace != place) CreateBarRoom(place);
            bool seated = _ctrl.BarPlayerSeated;
            _barMenu.gameObject.SetActive(seated);
            _barPeople.gameObject.SetActive(seated);
            UpdateBarSeatCue(seated);
            if (_barSize != _barHud.rect.size || _barHeaderTop != BarHeaderTop) BuildBarMenu();
            if (!seated || AnyModalOpen) CloseBarPopup();
            if (_barTreatButton != null)
            {
                string blocker = S.BarTreatBlocker(place, _barSelectedPerson);
                _barTreatButton.interactable = blocker == null;
                _barTreatReason.text = blocker ?? "";
            }
            if (S.BarNight != _barNoticeNight) { _barNoticeNight = S.BarNight; _barNotified.Clear(); }
            if (_barToast != null && (!seated || Time.unscaledTime >= _barToastUntil))
            {
                _barToast.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_barToast.gameObject);
                _barToast = null;
            }
            long now = S.Clock.Now.TotalMinutes;
            var patrons = S.BarPatrons(place);
            var active = GameSession.IsBarWalkIn(S.RunningCityActivity) ? S.RunningCityActivity : null;
            _barClock.text = place.Name + " · 夜场 " + BarClock(now);
            if (_barActivityId != active?.Id)
            {
                _barActivityId = active?.Id;
                _barNextDrink = false;
                BuildBarMenu();
            }
            if (_barRemaining != null && active != null)
            {
                var remaining = Math.Max(0, active.ActualStart + active.Duration - now);
                _barRemaining.text = $"剩余 {remaining} 分钟";
                _barProgress.fillAmount = 1 - (float)remaining / Math.Max(1, active.Duration);
            }
            if (_barOrder != null && _barDrinks.Length > 0)
            {
                var selected = _barDrinks[_barSelectedDrink];
                var reason = S.BarOrderBlocker(selected.Def, selected.Choice);
                _barOrder.interactable = reason == null;
                _barOrderReason.text = reason ?? "";
            }
            if (!ReferenceEquals(_barPrevious, patrons))
            {
                foreach (var before in _barPrevious)
                    if (patrons.All(p => p.PersonId != before.PersonId))
                        _barLastMovement = BarClock(now) + " " + BarName(before.PersonId) + "结账离开了";
                foreach (var patron in patrons)
                {
                    if (_barPrevious.Any(p => p.PersonId == patron.PersonId)) continue;
                    _barLastMovement = BarClock(now) + " " + BarName(patron.PersonId) + "坐下了";
                    if (seated && !AnyModalOpen && patron.Seat is 1 or 4 && _barNotified.Add(patron.PersonId))
                        ShowBarNeighbor(patron.PersonId);
                }
                _barPrevious = patrons;
            }
            if (seated) UpdateBarPeople(patrons, now);
            UpdateBarNames(seated ? patrons : Array.Empty<BarPatron>(), seated);
        }

        private void UpdateBarSeatCue(bool seated)
        {
            Vector2 point = default;
            bool visible = false;
            if (!seated && !AnyModalOpen && _ctrl.TryGetBarSeatCue(out var seat))
            {
                var screen = _ctrl.Cam.WorldToScreenPoint(seat);
                var camera = _hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _hudCanvas.worldCamera;
                visible = screen.z > 0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(_barHud, screen, camera, out point);
            }
            _barSeatCue.gameObject.SetActive(visible);
            if (!visible) return;
            const float halfWidth = 85f;
            _barSeatCue.Anchor(.5f, .5f, .5f, .5f, point.x - halfWidth, point.y, -point.x - halfWidth, -point.y - 30);
        }

        private void BuildBarMenu()
        {
            Ui.Clear(_barMenu);
            LayoutBarRoom();
            _barRemaining = _barOrderReason = null;
            _barOrder = null;
            var active = GameSession.IsBarWalkIn(S.RunningCityActivity) ? S.RunningCityActivity : null;
            var layout = Ui.Rect(_barMenu, "BarOrderContents").Fill(12);
            Ui.VList(layout, 5, 0);
            var title = Ui.Row(layout, 32, 10);
            var heading = Ui.Size(Ui.Label(title, active != null && !_barNextDrink ? "你的这杯" : "酒单", 25), 0, 32, 1);
            heading.fontStyle = FontStyle.Bold;
            if (active != null && !_barNextDrink)
            {
                var def = S.CityActivityService(active);
                Ui.Size(_barRemaining = Ui.Label(title, "", 15, TextAnchor.MiddleRight, Ui.Dim), 125, 26);
                var progress = Ui.Size(Ui.FlatPanel(layout, "BarDrinkProgress", Ui.PanelBg2), -1, 8);
                _barProgress = Ui.Panel(progress.transform, "Fill", Ui.Good);
                _barProgress.rectTransform.Fill();
                _barProgress.sprite = BarProgressSprite();
                _barProgress.type = Image.Type.Filled;
                _barProgress.fillMethod = Image.FillMethod.Horizontal;
                BuildBarDrinkRow(layout, def, active.ServiceChoice, null);
                var controls = Ui.Row(layout, 40);
                Ui.Size(Ui.Button(controls, "再来一杯", () => { _barNextDrink = true; BuildBarMenu(); }, 17), 0, 40, 1);
                Ui.Size(Ui.Button(controls, "喝完结算", () => S.FinishBarDrink(), 17, Ui.ButtonHot), 0, 40, 1);
                _barMenu.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 177);
                return;
            }
            var bartender = S.BartenderAt(_barPlace);
            if (bartender != null)
                Ui.Size(Ui.Button(title, BarName(bartender.PersonId) + " · 交谈", () => OpenPersonDialogue(bartender.PersonId, _barPlace), 15), 136, 29);
            if (_barDrinks.Length == 0) return;

            float rowHeight = 32;
            const float spaceForControls = 156;
            float listHeight = Mathf.Min(10 * rowHeight, Mathf.Max(128, _barMenu.rect.height - spaceForControls));
            var drinks = Ui.Scroll(layout, listHeight);
            var scroll = drinks.GetComponentInParent<ScrollRect>(true);
            var listLayout = drinks.GetComponent<VerticalLayoutGroup>();
            listLayout.padding = new RectOffset();
            listLayout.spacing = 0;
            bool scrollDrinks = _barDrinks.Length * rowHeight > listHeight;
            scroll.vertical = scrollDrinks;
            if (scroll.verticalScrollbar != null) scroll.verticalScrollbar.gameObject.SetActive(scrollDrinks);
            var rows = new Image[_barDrinks.Length];
            var effects = Ui.Size(Ui.Label(layout, "", 16, color: Ui.Good), -1, 24);
            _barOrderReason = Ui.Size(Ui.Label(layout, "", 14, color: Ui.Warn), -1, 21);
            var orderButtons = Ui.Row(layout, 42);
            if (_barNextDrink) Ui.Size(Ui.Button(orderButtons, GameText.Translate("返回"), () => { _barNextDrink = false; BuildBarMenu(); }, 17), 66, 42);
            _barOrder = Ui.Size(Ui.Button(orderButtons, "", () =>
            {
                var drink = _barDrinks[_barSelectedDrink];
                if (S.OrderBarDrink(drink.Def, drink.Choice)) { _barNextDrink = false; CloseBarPopup(); }
            }, 18, Ui.ButtonHot), 0, 42, 1);
            var orderCaption = _barOrder.GetComponentInChildren<Text>();
            for (int i = 0; i < _barDrinks.Length; i++)
            {
                int index = i;
                var drink = _barDrinks[index];
                rows[index] = BuildBarDrinkRow(drinks, drink.Def, drink.Choice, () =>
                {
                    _barSelectedDrink = index;
                    Highlight();
                });
            }
            Highlight();

            void Highlight()
            {
                for (int i = 0; i < rows.Length; i++)
                    Ui.SetButtonFill(rows[i].GetComponent<Button>(), Ui.SelectedButton(i == _barSelectedDrink), amberSelected: i == _barSelectedDrink);
                var drink = _barDrinks[_barSelectedDrink];
                var stats = drink.Def.Service(drink.Choice);
                effects.text = $"心情 {stats.Mood:+0;-0;0}    精力 {stats.Energy:+0;-0;0}    关系 {stats.Relation:+0;-0;0}";
                orderCaption.text = $"点这杯 · {BarPrice(drink.Def, drink.Choice)} · {drink.Def.Minutes} 分钟";
            }
        }

        private static Sprite _barProgressSprite;
        private static Sprite BarProgressSprite() => _barProgressSprite != null ? _barProgressSprite
            : _barProgressSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);

        private string BarPrice(CityActivityDefinition def, int choice) =>
            S.IsOwnedVenue(_barPlace) ? "自用" : S.VenuePlayerPrice(def, choice).ToString();

        private string BarName(string id) => S.CityPerson(id)?.Name ?? id;

        private Image BuildBarDrinkRow(Transform parent, CityActivityDefinition def, int choice, Action select)
        {
            var service = def.Service(choice);
            var name = GameSession.VenueServiceName(def, choice);
            Image row;
            if (select == null) row = Ui.FlatPanel(parent, "BarDrink", Ui.PanelBg2);
            else
            {
                var button = Ui.Button(parent, "", select, 16, Ui.ButtonBg);
                button.GetComponentInChildren<Text>().enabled = false;
                row = button.image;
                row.name = "BarDrink_" + service.BarDrink;
            }
            Ui.Size(row, -1, 32);
            var icon = Ui.Rect(row.transform, "Cup").Anchor(0, 0, 0, 1, 6, 3, -33, 3);
            var cup = icon.gameObject.AddComponent<VenueDrinkGraphic>();
            cup.Drink = service.BarDrink;
            cup.raycastTarget = false;
            Ui.Label(row.transform, name, 16).rectTransform.Anchor(0, 0, .49f, 1, 38, 0, 1, 0);
            string taste = service.Alcohol == 0 ? "无酒精" : service.Description;
            Ui.Label(row.transform, taste, 14, color: Ui.Dim).rectTransform.Anchor(.49f, 0, 1, 1, 0, 0, 68, 0);
            Ui.Label(row.transform, BarPrice(def, choice), 16, TextAnchor.MiddleRight, Ui.Accent).rectTransform.Anchor(1, 0, 1, 1, -67, 0, 9, 0);
            return row;
        }

        private long _barPatronStateMinute = -1;
        private void UpdateBarPeople(IReadOnlyList<BarPatron> patrons, long now)
        {
            string key = S.BarInviteInProgress + "|" + _barSelectedPerson + "|" + _barActivityId + "|"
                + string.Join("|", patrons.Select(p => p.PersonId + ":" + (now - p.Arrived < 5) + ":" + S.HasGreeted(p.PersonId)
                    + ":" + (S.Relation(p.PersonId) >= DialogueRegularRelation)));
            if (_barPeopleKey != key)
            {
                _barPeopleKey = key;
                _barPatronStateMinute = -1;
                BuildBarPeople(patrons);
            }
            _barMovement.text = _barLastMovement ?? "";
            if (_barEmptyState != null && _barEmptyStateMinute != now)
            {
                _barEmptyStateMinute = now;
                _barEmptyState.text = BarEmptyCaption();
            }
            if (_barPatronStateMinute == now) return;
            _barPatronStateMinute = now;
            foreach (var patron in patrons)
            {
                string id = patron.PersonId;
                string interest = SocialInterest(id);
                string plan = SocialPlan(id) ?? (S.PlayedCoasters(id) ? "再来一局" : "推杯垫");
                string state = patron.Leaves - now <= 45 ? BarClock(patron.Leaves) + " 离开" : plan;
                _barPatronStates[id].text = (interest != null ? "喜欢" + interest + "\n" : "") + state;
            }
        }

        private void BuildBarPeople(IReadOnlyList<BarPatron> patrons)
        {
            Ui.Clear(_barPeople);
            _barPatronStates.Clear();
            _barEmptyState = null;
            _barEmptyStateMinute = -1;
            var layout = Ui.Rect(_barPeople, "BarPeopleContent").Fill(10);
            Ui.VList(layout, 6, 0);
            var title = Ui.Row(layout, 26);
            Ui.Size(Ui.Label(title, "在场的人", 22), 104, 26).fontStyle = FontStyle.Bold;
            Ui.Size(Ui.Label(title, $"{patrons.Count} 人 · 点头像聊聊，或免费推杯垫", 15, TextAnchor.MiddleRight, Ui.Dim), 0, 26, 1);
            if (patrons.Count > 0)
            {
                string a = patrons[0].PersonId;
                string b = patrons.Count > 1 ? patrons[1].PersonId : null;
                var table = Ui.Row(layout, 42, 8);
                FrontTable(table, a, b);
            }
            else Ui.Size(Ui.Label(layout, "先歇一会儿，有人落座时可以直接打招呼。", 16, color: Ui.Dim), -1, 42);
            if (patrons.Count == 0)
                _barEmptyState = Ui.Size(Ui.Label(layout, "", 17, color: Ui.Dim), -1, 114);
            else
            {
                var row = Ui.Row(layout, 114, 6);
                foreach (var patron in patrons)
                {
                    string id = patron.PersonId;
                    Button card = null;
                    card = Ui.Size(Ui.Button(row, "", () => OpenBarPerson(id, (RectTransform)card.transform), 17,
                        Ui.SelectedButton(_barSelectedPerson == id)), 0, 114, 1);
                    card.name = "BarPatron_" + id;
                    var portrait = Ui.Rect(card.transform, "Avatar").Anchor(0, 1, 0, 1, 8, -55, -53, 9);
                    BarPortrait(portrait, id);
                    Ui.Label(card.transform, BarName(id), 17).rectTransform.Anchor(0, 1, 1, 1, 58, -34, 4, 8);
                    bool familiar = S.HasGreeted(id);
                    bool regular = familiar && S.Relation(id) >= DialogueRegularRelation;
                    string tag = S.MarketTalkTopic(id) ?? ProfileRoleText(S.CityPersonRole(id));
                    if (string.IsNullOrEmpty(tag) || tag.Length > 7) tag = regular ? "常客" : familiar ? "熟人" : "新面孔";
                    var badges = Ui.Row(card.transform, 23, 3).Anchor(0, 1, 1, 1, 58, -58, 5, 34);
                    badges.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                    DialoguePill(badges, tag, 13, regular ? new Color32(232, 196, 106, 255)
                        : familiar ? new Color32(194, 213, 229, 255) : new Color32(212, 222, 232, 255), Ui.Accent);
                    if (!familiar && tag.Length <= 4)
                        DialoguePill(badges, "新", 12, new Color32(185, 70, 55, 255), Color.white);
                    _barPatronStates[id] = Ui.Label(card.transform, "", 14, color: Ui.Dim);
                    _barPatronStates[id].resizeTextForBestFit = true;
                    _barPatronStates[id].resizeTextMinSize = 12;
                    _barPatronStates[id].resizeTextMaxSize = 14;
                    _barPatronStates[id].rectTransform.Anchor(0, 0, 1, 0, 8, 7, 6, -50);
                }
            }
            var foot = Ui.Row(layout, 24);
            int free = LeisureRoomLayout.BarStoolCount - patrons.Count - 1;
            Ui.Size(Ui.Label(foot, $"还有 {free} 个空位", 15, color: Ui.Dim), 128, 24);
            Ui.Size(_barMovement = Ui.Label(foot, "", 15, TextAnchor.MiddleRight, Ui.Dim), 0, 24, 1);
        }

        private void FrontTable(RectTransform row, string a, string b)
        {
            bool group = b != null && !GameSession.IsBarWalkIn(S.RunningCityActivity);
            string line = group ? $"{BarName(a)}和{BarName(b)}在商量接下来去哪儿。"
                : S.PlayedCoasters(a) ? BarName(a) + "把杯垫又推了过来。" : BarName(a) + "在桌上摆好了两块杯垫。";
            Ui.Size(Ui.Label(row, line, 16, color: Ui.Accent), 0, 42, 1);
            Ui.Size(Ui.Button(row, group ? "凑过去一起玩" : "来一局", () =>
            {
                CloseBarPopup();
                if (group) OpenQuickOuting(a, b);
                else OpenCoasters(a);
            }, 16, Ui.ButtonHot), 143, 40);
        }

        private string BarEmptyCaption()
        {
            if (!S.IsPlaceOpen(_barPlace))
                return S.NpcVenueStaffingBlocker(_barPlace) is string reason
                    ? GameText.Translate(reason) : GameText.Format("暂未营业 · {0}", CityPlaceHours(_barPlace));
            if (S.NextBarPatronArrival(_barPlace) is long arrival)
                return GameText.Format("有客人在路上，预计 {0} 到店。", BarClock(arrival));
            return GameText.Format("吧台暂时空着。通常 {0}–次日 {1} 比较热闹。",
                BarClock(GameSession.BarPeakStartMinute), BarClock(GameSession.BarPeakEndMinute));
        }

        private bool RequireBarSeat()
        {
            if (!_ctrl.InBarRoom || _ctrl.BarPlayerSeated) return true;
            Toast(GameText.Translate("请走到吧台空座，按 F 坐下。"));
            return false;
        }

        private bool TryOpenBarPerson(string id)
        {
            if (_barHud == null || S.CurrentPlace != _barPlace) return false;
            bool bartender = S.BartenderAt(_barPlace)?.PersonId == id;
            if (!bartender && !S.BarPatrons(_barPlace).Any(p => p.PersonId == id)) return false;
            if (!RequireBarSeat()) return true;
            if (bartender)
            {
                OpenPersonDialogue(id, _barPlace);
                return true;
            }
            _barNames.TryGetValue(id, out var name);
            OpenBarPerson(id, name != null ? (RectTransform)name.transform : null);
            return true;
        }

        private void OpenBarPerson(string id, RectTransform anchor)
        {
            if (!_ctrl.BarPlayerSeated) return;
            CloseBarPopup();
            _barSelectedPerson = id;
            _barPopup = Ui.Rect(_barHud, "BarPersonPopup").Fill();
            if (anchor != null)
            {
                var card = anchor.GetComponentInChildren<Button>();
                if (card != null) Ui.SetButtonFill(card, Ui.ButtonHot, amberSelected: true);
            }
            var outside = Ui.Panel(_barPopup, "Dismiss", Color.clear);
            outside.rectTransform.Fill();
            outside.gameObject.AddComponent<Button>().onClick.AddListener(CloseBarPopup);
            var box = Ui.FlatPanel(_barPopup, "BarPersonActions", Ui.FlatWindow).rectTransform;
            const float width = 500, height = 152;
            var hud = _barHud;
            var camera = _hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _hudCanvas.worldCamera;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(hud, Input.mousePosition, camera, out var local)) local = Vector2.zero;
            if (anchor != null)
                local = hud.InverseTransformPoint(anchor.TransformPoint(new Vector3(anchor.rect.center.x, anchor.rect.yMax)));
            float x = Mathf.Clamp(local.x - width * .5f, hud.rect.xMin + 8, hud.rect.xMax - width - 8);
            if (anchor != null && anchor.IsChildOf(_barPeople))
            {
                float left = x - hud.rect.xMin;
                float bottom = _barPeople.offsetMax.y + 8;
                box.Anchor(0, 0, 0, 0, left, bottom, -left - width, -bottom - height);
            }
            else
            {
                float y = Mathf.Clamp(local.y + 10, hud.rect.yMin + 8, hud.rect.yMax - height - 8);
                box.Anchor(.5f, .5f, .5f, .5f, x, y, -x - width, -y - height);
            }
            string topic = S.MarketTalkTopic(id);
            string title = BarName(id) + (topic == null ? "" : "  ·  " + topic) + (S.WillDiscussPrices(id) ? "  ·  愿意细聊" : "");
            var heading = Ui.Label(box, title, 19);
            heading.rectTransform.Anchor(0, 1, 1, 1, 12, -35, 10, 5);
            FitText(heading, 15, 19);
            string hint = S.FriendOpener(id) ?? S.SharedMemory(id) ??
                (SocialInterest(id) is string hobby ? S.CityPersonRole(id) + "  ·  喜欢" + hobby : S.CityPersonRole(id));
            Ui.Label(box, hint, 16, color: Ui.Dim).rectTransform.Anchor(0, 1, 1, 1, 12, -75, 10, 34);
            var actions = Ui.Row(box, 44, 6).Anchor(0, 0, 1, 0, 10, 27, 10, -71);
            Ui.Size(Ui.Button(actions, "聊天", () => { CloseBarPopup(); OpenBarDialogue(id); }, 17), 70, 42);
            var coaster = Ui.Size(Ui.Button(actions, "推杯垫", () =>
            { CloseBarPopup(); OpenCoasters(id); }, 17, Ui.ButtonHot), 96, 42);
            coaster.name = "BarCoasters";
            coaster.Tip(S.CoasterPreview(id));
            Ui.Size(Ui.Button(actions, "一起出去玩", () => { CloseBarPopup(); OpenQuickOuting(id); }, 17), 122, 42);
            var blocker = S.BarTreatBlocker(_barPlace, id);
            _barTreatButton = Ui.Size(Ui.Button(actions, GameText.Format("请喝一杯 · {0}", GameSession.BarTreatPrice), () =>
            {
                if (!S.TreatBarPatron(_barPlace, id, out var reply, out double gain)) return;
                CloseBarPopup();
                string badge = $"请喝一杯 −{GameSession.BarTreatPrice} · 熟悉度 +{gain:0.#}" + (gain > 0 ? " ↑" : "");
                OpenBarDialogue(id, reply, badge);
            }, 17, Ui.ButtonBg, blocker == null), 0, 42, 1);
            _barTreatReason = Ui.Label(box, blocker ?? "", 14, color: Ui.Warn);
            _barTreatReason.rectTransform.Anchor(0, 0, 1, 0, 12, 4, 10, -23);
        }

        private void CloseBarPopup()
        {
            _barSelectedPerson = null;
            _barTreatButton = null;
            if (_barPopup == null) return;
            _barPopup.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(_barPopup.gameObject);
            _barPopup = null;
        }

        private void OpenBarDialogue(string id, string reply = null, string badge = null)
        {
            if (!_ctrl.BarPlayerSeated) return;
            var place = _barPlace;
            if (S.CurrentPlace != place || !S.BarPatrons(place).Any(p => p.PersonId == id))
            {
                Toast("对方已经离开了");
                return;
            }
            OpenPersonDialogue(id, firstReply: reply, badge: badge, onClosed: () =>
            {
                if (S.CurrentPlace != place) return;
                UpdateBarRoom();
                if (!S.BarPatrons(place).Any(p => p.PersonId == id)) Toast("对方已经离开了");
            });
        }

        private void ShowBarNeighbor(string id)
        {
            if (_barToast != null) UnityEngine.Object.Destroy(_barToast.gameObject);
            var toast = Ui.Button(_barHud, "", () => OpenBarDialogue(id), 17, Ui.ButtonBg);
            _barToast = (RectTransform)toast.transform;
            _barToast.name = "BarNeighborToast";
            _barToast.Anchor(.5f, 1, .5f, 1, -213, -BarHeaderTop - 61, -213, BarHeaderTop);
            var avatar = Ui.Rect(_barToast, "Avatar").Anchor(0, 0, 0, 1, 9, 6, -55, 6);
            BarPortrait(avatar, id);
            Ui.Label(_barToast, BarName(id) + (S.SharedMemory(id) == null ? "在你旁边坐下了" : "认出了你，过来打招呼"), 18).rectTransform.Anchor(0, .47f, 1, 1, 65, 0, 8, 4);
            Ui.Label(_barToast, S.FriendOpener(id) ?? "点头像就能聊聊，也可以一起玩", 14, color: Ui.Dim).rectTransform.Anchor(0, 0, 1, .5f, 65, 4, 8, 0);
            _barToastUntil = Time.unscaledTime + 3.5f;
        }

        private void BarPortrait(RectTransform parent, string id)
        {
            var backing = parent.gameObject.AddComponent<Image>();
            backing.sprite = CircleSprite();
            backing.raycastTarget = false;
            parent.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            FitPortrait(parent, id).raycastTarget = false;
        }

        private void UpdateBarNames(IReadOnlyList<BarPatron> patrons, bool seated)
        {
            var world = _ctrl.World;
            if (world == null || !world.Places.TryGetValue(_barPlace.Id, out var visual) || visual.VenueInterior == null) return;
            var bartender = seated ? S.BartenderAt(_barPlace) : null;
            var wanted = patrons.Select(p => p.PersonId).ToHashSet();
            if (bartender != null) wanted.Add(bartender.PersonId);
            wanted.Add("");
            foreach (string id in _barNames.Keys.Where(id => !wanted.Contains(id)).ToArray())
            {
                _barNames[id].gameObject.SetActive(false);
                UnityEngine.Object.Destroy(_barNames[id].gameObject);
                _barNames.Remove(id);
            }
            foreach (var patron in patrons)
                if (CityVenueView.TryRoomSpot(_barPlace, world, patron.Seat, out var feet, out _, out var height))
                    NameAt(patron.PersonId, feet + Vector3.up * (height + 1.24f));
            if (bartender != null && visual.VenueInterior.transform.Find(LeisureVenueEntrance.Reception) is { } counter)
                NameAt(bartender.PersonId, counter.position + Vector3.up * 1.96f);
            NameAt("", _ctrl.PlayerAvatarPosition + Vector3.up * (seated ? 2.05f : 1.96f));

            void NameAt(string id, Vector3 worldPoint)
            {
                if (!_barNames.TryGetValue(id, out var name))
                {
                    name = Ui.Button(_barHud, id.Length == 0 ? "你" : BarName(id), () => TryOpenBarPerson(id), 15, new Color32(54, 50, 44, 215));
                    name.GetComponentInChildren<Text>().color = Color.white;
                    if (id.Length == 0) name.image.raycastTarget = false;
                    _barNames.Add(id, name);
                    name.transform.SetAsFirstSibling();
                }
                var screen = _ctrl.Cam.WorldToScreenPoint(worldPoint);
                name.gameObject.SetActive(screen.z > 0 && !AnyModalOpen);
                var camera = _hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _hudCanvas.worldCamera;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_barHud, screen, camera, out var point)) return;
                float half = Mathf.Max(id.Length == 0 ? 24 : 38, (name.GetComponentInChildren<Text>().preferredWidth + 32) * .5f);
                ((RectTransform)name.transform).Anchor(.5f, .5f, .5f, .5f, point.x - half, point.y, -point.x - half, -point.y - 28);
            }
        }
    }
}
