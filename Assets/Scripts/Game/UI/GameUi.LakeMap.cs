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
        private Window _lakeMapWindow;
        private LakeMapPage _lakeMapPage;

        public void OpenLakeMap()
        {
            if (S == null || _ctrl.World == null || (_lakeMapWindow != null && !_lakeMapWindow.Closed)) return;
            var page = _lakeMapPage = new LakeMapPage(this);
            _lakeMapWindow = CenterPhoneApp(OpenWindow("青湾地图", 1790, 850, page.Build,
                onClosed: () => { page.FinishUnlock(); _lakeMapWindow = null; _lakeMapPage = null; }, scrollContent: false));
        }

        // Page state survives a window rebuild. All scene and UI objects belong to the viewport.
        private sealed partial class LakeMapPage
        {
            private readonly GameUi _ui;
            private readonly GameSession _session;
            private GameSession Session => _session;
            private GameController Game => _ui._ctrl;
            private readonly int _playerDistrict;
            private const int WholeCityMode = -1;
            private int _mode;
            private Place _selected;
            private AgencyStreetMap _view;
            private Window _window;
            private bool _centerPlayer = true, _showRoute;
            private const float PlayerLabelHeight = 36f, PlayerPinSize = 26f;
            private float _playerLabelWidth;
            private RectTransform _routeLayer, _pinLayer, _playerMarker, _playerLabel, _playerPin;
            private Text _details;
            private Button _go, _routeButton;
            private readonly List<Image> _segments = new();
            private readonly List<Badge> _badges = new();
            private readonly List<Rect> _occupied = new();
            private IReadOnlyList<MapPoint> _path = Array.Empty<MapPoint>();
            private Badge _hover, _chosen;

            private sealed class Badge
            {
                public Place Place;
                public Vector3 Roof, Left, Right;
                public UiIcon Category;
                public Image Plate, Icon;
                public Text Caption;
                public Rect Hit;
                public string Name;
                public float CaptionWidth;
                public bool Personal;
                public MapFilter Filter;
                public Image Dot;
                public string SearchText;
                public int Tier, RevealOrder;
            }

            public LakeMapPage(GameUi ui)
            {
                _ui = ui;
                _session = ui.S;
                var position = Game.World.StreetPosition(Session.PlayerPosition);
                var nearest = Session.CurrentPlace ?? Game.World.Places.Values
                    .Where(v => !v.Place.IsElectronicsCounter)
                    .OrderBy(v => (v.Entrance - position).sqrMagnitude).FirstOrDefault()?.Place;
                _playerDistrict = _mode = Session.DistrictTierOf(nearest);
            }

            public void Build(Window window)
            {
                window.TitleText.text = GameText.Translate("青湾地图");
                _window = window;
                PrepareUnlock();
                _segments.Clear();
                _badges.Clear();
                _hover = _chosen = null;
                var tabs = Ui.Row(window.Content, 46, 8);
                FitMapButton(Ui.Tab(tabs, GameText.Translate("全图"), () => Switch(WholeCityMode), _mode == WholeCityMode, 90), 90, 46);
                for (int i = 0; i < 4; i++)
                {
                    int tier = i;
                    string districtLabel = GameText.Translate(GameSession.DistrictName(i));
                    var tab = Ui.Tab(tabs, districtLabel, () => Switch(tier), _mode == tier, 100);
                    FitMapButton(tab, 100, 46);
                    if (!Session.DistrictRoadOpen(i)) AddMapLock(tab.transform, .85f, .51f);
                    tab.interactable = !GameSession.FirstChapterTrial || tier == 0;
                }
                Ui.Size(Ui.Rect(tabs, "Spacer"), 0, 40, 1);
                var search = BuildSearchBox(tabs);
                Ui.Size(Ui.Button(tabs, "−", () => _view.ZoomBy(1 / 1.35f)), 42, 40);
                Ui.Size(Ui.Button(tabs, "+", () => _view.ZoomBy(1.35f)), 42, 40);
                var overview = Ui.Button(tabs, GameText.Translate("复位"), () => { FinishUnlock(); _view.ResetView(); });
                FitMapButton(overview, 110, 40);

                var map = Ui.Rect(window.Content, "LakeMapViewport");
                map.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
                map.gameObject.AddComponent<RawImage>();
                map.gameObject.AddComponent<RectMask2D>();
                var footer = Ui.Row(window.Content, 46, 8);
                _details = Ui.Size(Ui.Label(footer, "", 19), 0, 44, 1);
                var locate = Ui.Button(footer, GameText.Translate("回到我的位置"), Locate);
                FitMapButton(locate, 168, 44);
                _routeButton = Ui.Button(footer, GameText.Translate("预览路线"), ToggleRoute);
                FitMapButton(_routeButton, 148, 44);
                _go = Ui.Size(Ui.Button(footer, GameText.Translate("立即前往"), Travel, 20, Ui.ButtonHot), 190, 44);
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(window.Content);

                _routeLayer = Ui.Rect(map, "Route").Fill();
                _pinLayer = Ui.Rect(map, "Places").Fill();
                _view = map.gameObject.AddComponent<AgencyStreetMap>();
                var places = Session.City.PublicPlaces.Where(p => Game.World.Places.ContainsKey(p.Id)).ToArray();
                _view.Initialize(Game, new AgencyStreetMap.ViewState(), places,
                    Mathf.Max(1,map.rect.width), Mathf.Max(1,map.rect.height), navigationDistrict: _mode,
                    wholeCity: _mode == WholeCityMode, revealFogTier: _revealTier);
                foreach (var p in places.Where(p => Session.DistrictRoadOpen(Session.DistrictTierOf(p)))) AddBadge(p);
                BuildDistrictMapOverlay(map);
                _playerMarker = Ui.Rect(map, "PlayerLocation").Fill();
                var label = Ui.FlatPanel(_playerMarker, "PlayerLabel", new Color32(32, 79, 188, 255), Color.white);
                label.raycastTarget = false;
                _playerLabel = label.rectTransform;
                var caption = Ui.Label(label.transform, GameText.Translate("我的位置"), 23, TextAnchor.MiddleCenter, Color.white);
                caption.fontStyle = FontStyle.Bold;
                _playerLabelWidth = Mathf.Max(128, caption.preferredWidth + 22);
                caption.rectTransform.Fill();

                var ring = AgencyBlock(_playerMarker, "PlayerPin", new Color32(21, 47, 101, 255),
                    0, 0, PlayerPinSize, PlayerPinSize);
                ring.sprite = CircleSprite();
                _playerPin = ring.rectTransform;
                var rim = AgencyBlock(ring.transform, "Rim", Color.white, 3, 3, 20, 20);
                rim.sprite = ring.sprite;
                var dot = AgencyBlock(ring.transform, "Dot", new Color32(43, 101, 255, 255), 6, 6, 14, 14);
                dot.sprite = ring.sprite;
                _view.Selected = Select;
                _view.NavigatorLabelAt = HitBadge;
                _view.NavigatorCanSelect = id => _badges.Exists(b => b.Place.Id == id && (MatchesFilter(b) || b == _chosen || b == _hover));
                _view.NavigatorHovered = Hover;
                _view.Changed = RefreshMap;
                BuildFilterChips(map);
                BuildSearchResults(map, search);
                if (_revealTier >= 0) _view.ShowFogDissolve(_revealTier, 0);
                if (_selected != null && _badges.Find(b => b.Place == _selected) is Badge selected)
                    _view.CenterNavigator(selected.Roof, 26);
                else if (_centerPlayer) CenterOnPlayer();
                UpdateSelection();
                window.RefreshContent = UpdateUnlock;
            }

            private static void FitMapButton(Button button, float minimum, float height)
            {
                var caption = button.GetComponentInChildren<Text>();
                caption.horizontalOverflow = HorizontalWrapMode.Overflow;
                const float textPadding = 36;
                Ui.Size(button, Mathf.Max(minimum, Mathf.Ceil(caption.preferredWidth) + textPadding), height);
            }

            private void AddBadge(Place place)
            {
                var v = Game.World.Places[place.Id];
                var local = _view.MapFootprint(v);
                var top = new Vector3(local.center.x, local.max.y, local.center.z);
                var tr = v.Root.transform;
                var filter = Session.PlaceCategoryOf(place) switch
                {
                    PlaceCategory.Retail or PlaceCategory.Wholesale => MapFilter.Shopping,
                    PlaceCategory.Leisure => MapFilter.Leisure,
                    PlaceCategory.Service or PlaceCategory.Office => MapFilter.Service,
                    _ => MapFilter.All
                };
                int tier = Session.DistrictTierOf(place);
                bool personal = place == Session.Home || Session.IsMyShop(place) || Session.PropertyAt(place.Id) != null;
                if (personal) filter |= MapFilter.Mine;
                _badges.Add(new Badge { Place = place, Roof = tr.TransformPoint(top), Tier = tier, Personal = personal, Filter = filter,
                    RevealOrder = tier == _revealTier ? _badges.Count(b => b.Tier == tier && b.Category != UiIcon.None) : 0,
                    Left = tr.TransformPoint(top - Vector3.right * local.extents.x),
                    Right = tr.TransformPoint(top + Vector3.right * local.extents.x),
                    Category = MapPlaceIcon(filter, place), Name = _ui.LocalizedPlaceTitle(place), SearchText = MapSearchText(place, filter) });
            }

            private void EnsurePlate(Badge badge)
            {
                if (badge.Plate != null) return;
                badge.Plate = Ui.FlatPanel(_pinLayer, "MapPlace_" + badge.Place.Id, Ui.ButtonBg);
                badge.Plate.raycastTarget = false;
                badge.Caption = Ui.Label(badge.Plate.transform, badge.Name, 17, TextAnchor.MiddleCenter);
                badge.Caption.horizontalOverflow = HorizontalWrapMode.Overflow;
                badge.CaptionWidth = Mathf.Max(Mathf.Ceil(badge.Caption.preferredWidth),
                    badge.Name.Sum(c => c > 255 ? badge.Caption.fontSize : badge.Caption.fontSize * .65f));
                if (badge.Category != UiIcon.None)
                {
                    badge.Icon = Ui.Artwork(badge.Plate.transform, badge.Category);
                    badge.Icon.rectTransform.Anchor(0, .5f, 0, .5f, 3, -10, -23, -10);
                }
                badge.Caption.rectTransform.Anchor(0,0,1,1,badge.Icon != null ? 24 : 3,0,3,0);
            }

            private void RefreshMap()
            {
                _occupied.Clear();
                PositionDistrictMapOverlay();
                Vector2 player = _view.Project(Game.World.StreetPosition(Session.PlayerPosition));
                bool playerVisible = player.x >= 0 && player.y >= 0 && player.x <= _view.Width && player.y <= _view.Height;
                _playerMarker.gameObject.SetActive(playerVisible);
                if (playerVisible)
                {
                    const float pinRadius = PlayerPinSize / 2;
                    const float gap = 5f;
                    var pin = new Rect(player.x - pinRadius, player.y - pinRadius, PlayerPinSize, PlayerPinSize);
                    float labelX = Mathf.Clamp(player.x - _playerLabelWidth / 2, 0, Mathf.Max(0, _view.Width - _playerLabelWidth));
                    float labelY = pin.yMin - gap - PlayerLabelHeight;
                    if (labelY < 0) labelY = pin.yMax + gap;
                    var label = new Rect(labelX, labelY, _playerLabelWidth, PlayerLabelHeight);
                    AgencyAt(_playerPin, pin.x, pin.y, pin.width, pin.height);
                    AgencyAt(_playerLabel, label.x, label.y, label.width, label.height);
                    _occupied.Add(pin);
                    _occupied.Add(label);
                }
                DrawBadge(_chosen);
                if (_hover != _chosen) DrawBadge(_hover);
                foreach (var badge in _badges)
                    if (badge != _chosen && badge != _hover) DrawBadge(badge);
                DrawRoute();
            }

            private void DrawBadge(Badge b)
            {
                if (b == null) return;
                b.Hit = Rect.zero;
                if (b.Dot != null) b.Dot.gameObject.SetActive(false);
                float reveal = BadgeReveal(b);
                if (reveal <= 0) { if (b.Plate != null) b.Plate.gameObject.SetActive(false); return; }
                bool active = b == _chosen || b == _hover;
                if (!active && !MatchesFilter(b)) { DrawFilteredDot(b); return; }
                if (!active && b.Category == UiIcon.None && b.Plate == null) return;
                var point = _view.Project(b.Roof);
                if ((!active && b.Category == UiIcon.None) || point.x < 4 || point.y < 4 ||
                    point.x > _view.Width - 4 || point.y > _view.Height - 4)
                {
                    if (b.Plate != null) b.Plate.gameObject.SetActive(false);
                    return;
                }
                EnsurePlate(b);
                float fullWidth = b.CaptionWidth + (b.Icon != null ? 36 : 14);
                bool full = active || b.Personal || Vector2.Distance(_view.Project(b.Left), _view.Project(b.Right)) >= fullWidth * .67f;
                Rect Box(float w, float h) => new Rect(Mathf.Clamp(point.x - w / 2, 0, _view.Width - w),
                    Mathf.Clamp(point.y - h / 2, 0, _view.Height - h), w, h);
                var box = full ? Box(fullWidth,29) : Box(26,25);
                if (!active && _occupied.Exists(other => other.Overlaps(box))) { full = false; box = Box(26,25); }
                if (active && _occupied.Exists(other => other.Overlaps(box)))
                {
                    var above = box;
                    above.y = Mathf.Max(0, box.y - box.height - 4);
                    box.y = !_occupied.Exists(other => other.Overlaps(above)) ? above.y :
                        Mathf.Min(_view.Height - box.height, box.y + box.height + 4);
                }
                bool visible = active || !_occupied.Exists(other => other.Overlaps(box));
                b.Plate.gameObject.SetActive(visible);
                if (!visible) return;
                _occupied.Add(box);
                b.Hit = box;
                b.Caption.gameObject.SetActive(full);
                b.Plate.color = active ? Ui.ButtonHot : Ui.ButtonBg;
                b.Caption.color = active ? Color.white : Ui.TextColor;
                AgencyAt(b.Plate.rectTransform,box.x,box.y,box.width,box.height);
                b.Plate.rectTransform.localScale = Vector3.one * Mathf.Lerp(.60f, 1f, reveal);
            }

            private string HitBadge(Vector2 viewport)
            {
                var point = new Vector2(viewport.x * _view.Width,(1 - viewport.y) * _view.Height);
                return _chosen?.Hit.Contains(point) == true ? _chosen.Place.Id :
                    _badges.Find(b => b.Hit.Contains(point))?.Place.Id;
            }

            private void Hover(string id)
            {
                var next = _badges.Find(b => b.Place.Id == id);
                if (next == _hover) return;
                _hover = next;
                RefreshMap();
            }

            private void Select(string id)
            {
                _selected = Session.City.GetPlace(id);
                if (!Session.DistrictRoadOpen(Session.DistrictTierOf(_selected))) { _selected = null; return; }
                _showRoute = false;
                int district = Session.DistrictTierOf(_selected);
                if (_mode != WholeCityMode && district != _mode)
                {
                    FinishUnlock();
                    _mode = district;
                    _centerPlayer = false;
                    _window.Rebuild();
                    return;
                }
                var badge = _badges.Find(b => b.Place == _selected);
                if (_mode != WholeCityMode && badge != null && _view.VisibleHalfHeight > 32)
                    _view.CenterNavigator(badge.Roof, 26);
                UpdateSelection();
            }

            private void UpdateSelection()
            {
                _chosen = _badges.Find(b => b.Place == _selected);
                if (_mode >= 0 && !Session.DistrictRoadOpen(_mode))
                {
                    _details.text = LockedDistrictCopy(_mode);
                    if (Session.DistrictStoryState.PendingChapter == _mode)
                        _details.text += "　" + Session.DistrictInvitationText((key, args) => GameText.Format(key, args));
                    _go.interactable = _routeButton.interactable = false;
                    _path = Array.Empty<MapPoint>();
                    RefreshMap();
                    return;
                }
                string blocked = Session.CityDestinationTravelBlocker(_selected, out int minutes, out var fare);
                _details.text = _selected == null ? GameText.Translate("选择一个地点") : "<b>" + _ui.LocalizedPlaceTitle(_selected)
                    + "</b>　" + (_selected.Id switch {
                        CityLifeCatalog.PenaltyVenueId => GameText.Translate("一对一足球") + "　",
                        var id when CityLifeCatalog.IsFiveAsideVenue(id) => GameText.Translate("五人制足球") + "　",
                        _ => ""
                    }) + (GameText.Translate(blocked) ?? (GameText.Format("{0} · 约 {1} 分钟", GameText.Translate(Session.CurrentVehicle.Name), minutes)
                    + (fare.IsPositive ? " · " + fare : "")));
                _go.interactable = _routeButton.interactable = blocked == null;
                _path = _showRoute && blocked == null ? Session.DestinationRoutePoints(_selected) : Array.Empty<MapPoint>();
                _routeButton.GetComponentInChildren<Text>().text = GameText.Translate(_showRoute ? "收起路线" : "预览路线");
                RefreshMap();
            }

            private void ToggleRoute()
            {
                _showRoute = !_showRoute;
                UpdateSelection();
                if (_showRoute) _view.FrameNavigatorRoute(_path.Select(p => Game.World.StreetPosition(p)));
            }

            private void DrawRoute()
            {
                int count = Mathf.Max(0, _path.Count - 1);
                for (int i = 0; i < count; i++)
                {
                    if (i == _segments.Count)
                    {
                        var segment = AgencyBlock(_routeLayer, "RouteSegment", Ui.ChromeGold, 0, 0, 0, 4);
                        Ui.FlatBorder(segment, Ui.ChromeEdge);
                        _segments.Add(segment);
                    }
                    var line = _segments[i];
                    line.gameObject.SetActive(true);
                    var a = _view.Project(Game.World.StreetPosition(_path[i]));
                    var b = _view.Project(Game.World.StreetPosition(_path[i+1]));
                    AgencyAt(line.rectTransform,a.x,a.y,(b-a).magnitude,4);
                    line.rectTransform.localRotation = Quaternion.Euler(0,0,-Mathf.Atan2(b.y-a.y,b.x-a.x)*Mathf.Rad2Deg);
                }
                for (int i = count; i < _segments.Count; i++) _segments[i].gameObject.SetActive(false);
            }

            private void Switch(int tier)
            {
                if (tier == _mode) return;
                FinishUnlock();
                _mode = tier;
                _selected = null;
                _centerPlayer = _showRoute = false;
                _window.Rebuild();
            }

            private void CenterOnPlayer() => _view.CenterNavigator(Game.World.StreetPosition(Session.PlayerPosition),43);
            private void Locate()
            {
                FinishUnlock();
                if (_mode == _playerDistrict) { CenterOnPlayer(); return; }
                _mode = _playerDistrict;
                _selected = null;
                _showRoute = false;
                _centerPlayer = true;
                _window.Rebuild();
            }

            private void Travel()
            {
                if (Session.CityDestinationTravelBlocker(_selected,out _,out _) is string blocker)
                { _ui.Toast(GameText.Translate(blocker)); UpdateSelection(); return; }
                _ui.CloseAllWindows();
                Game.GoToPlace(_selected);
            }
        }
    }
}
