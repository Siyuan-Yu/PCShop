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

        public void OpenLakeMap()
        {
            if (S == null || _ctrl.World == null || (_lakeMapWindow != null && !_lakeMapWindow.Closed)) return;
            var page = new LakeMapPage(this);
            _lakeMapWindow = CenterPhoneApp(OpenWindow("青湾地图", 1790, 850, page.Build,
                onClosed: () => _lakeMapWindow = null, scrollContent: false));
        }

        // Page state survives a window rebuild. All scene and UI objects belong to the viewport.
        private sealed class LakeMapPage
        {
            private readonly GameUi _ui;
            private GameSession Session => _ui.S;
            private GameController Game => _ui._ctrl;
            private readonly int _playerDistrict;
            private int _district;
            private Place _selected;
            private AgencyStreetMap _view;
            private Window _window;
            private bool _centerPlayer = true, _showRoute;
            private RectTransform _routeLayer, _pinLayer, _playerMarker;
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
            }

            public LakeMapPage(GameUi ui)
            {
                _ui = ui;
                var position = Game.World.StreetPosition(Session.PlayerPosition);
                var nearest = Session.CurrentPlace ?? Game.World.Places.Values
                    .Where(v => !v.Place.IsElectronicsCounter)
                    .OrderBy(v => (v.Entrance - position).sqrMagnitude).FirstOrDefault()?.Place;
                _playerDistrict = _district = Session.DistrictTierOf(nearest);
            }

            public void Build(Window window)
            {
                _window = window;
                _segments.Clear();
                _badges.Clear();
                _hover = _chosen = null;
                var tabs = Ui.Row(window.Content, 46, 8);
                for (int i = 0; i < 4; i++)
                {
                    int tier = i;
                    var tab = Ui.Tab(tabs, GameSession.DistrictName(i), () => Switch(tier), _district == tier, 100);
                    tab.interactable = !GameSession.FirstChapterTrial || tier == 0;
                }
                Ui.Size(Ui.Rect(tabs, "Spacer"), 0, 40, 1);
                Legend(tabs, UiIcon.OnlineShopping, "购物");
                Legend(tabs, UiIcon.Leisure, "休闲");
                Ui.Size(Ui.Button(tabs, "−", () => _view.ZoomBy(1 / 1.35f)), 42, 40);
                Ui.Size(Ui.Button(tabs, "+", () => _view.ZoomBy(1.35f)), 42, 40);
                Ui.Size(Ui.Button(tabs, "片区全景", () => _view.ResetView()), 110, 40);

                var map = Ui.Rect(window.Content, "LakeMapViewport");
                map.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
                map.gameObject.AddComponent<RawImage>();
                map.gameObject.AddComponent<RectMask2D>();
                var footer = Ui.Row(window.Content, 46, 8);
                _details = Ui.Size(Ui.Label(footer, "", 19), 0, 44, 1);
                Ui.Size(Ui.Button(footer, "回到我的位置", Locate), 168, 44);
                _routeButton = Ui.Size(Ui.Button(footer, "预览路线", ToggleRoute), 148, 44);
                _go = Ui.Size(Ui.Button(footer, "立即前往", Travel, 20, Ui.ButtonHot), 190, 44);
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(window.Content);

                _routeLayer = Ui.Rect(map, "Route").Fill();
                _pinLayer = Ui.Rect(map, "Places").Fill();
                _view = map.gameObject.AddComponent<AgencyStreetMap>();
                var places = Session.City.PublicPlaces.Where(p => Game.World.Places.ContainsKey(p.Id)).ToArray();
                _view.Initialize(Game, new AgencyStreetMap.ViewState(), places,
                    Mathf.Max(1,map.rect.width), Mathf.Max(1,map.rect.height), navigationDistrict: _district);
                foreach (var p in places) AddBadge(p);
                var marker = Ui.FlatPanel(map, "PlayerLocation", Ui.Good);
                marker.raycastTarget = false;
                _playerMarker = marker.rectTransform;
                Ui.Label(marker.transform, "我的位置", 16, TextAnchor.MiddleCenter, Color.white).rectTransform.Fill();
                var dot = Ui.FlatPanel(marker.transform, "PlayerPin", Ui.Good);
                dot.raycastTarget = false;
                Ui.FlatBorder(dot, Color.white, 1.5f);
                dot.rectTransform.Anchor(.5f, 0, .5f, 0, -4, -10, -4, 2);
                _view.Selected = Select;
                _view.NavigatorLabelAt = HitBadge;
                _view.NavigatorHovered = Hover;
                _view.Changed = RefreshMap;
                if (_selected != null) _view.CenterNavigator(_badges.Find(b => b.Place == _selected).Roof, 26);
                else if (_centerPlayer) CenterOnPlayer();
                UpdateSelection();
            }

            private static void Legend(Transform row, UiIcon icon, string label)
            {
                Ui.Size(Ui.Artwork(row, icon), 30, 32);
                Ui.Size(Ui.Label(row, label, 17), 46, 36);
            }

            private void AddBadge(Place place)
            {
                var v = Game.World.Places[place.Id];
                var local = _view.MapFootprint(v);
                var top = new Vector3(local.center.x, local.max.y, local.center.z);
                var tr = v.Root.transform;
                var category = _ui.IsCarryStore(place) ? UiIcon.OnlineShopping :
                    (Session.IsDedicatedVenue(place) || RaceTracks.Get(place.Id) != null ? UiIcon.Leisure : UiIcon.None);
                _badges.Add(new Badge { Place = place, Roof = tr.TransformPoint(top),
                    Left = tr.TransformPoint(top - Vector3.right * local.extents.x),
                    Right = tr.TransformPoint(top + Vector3.right * local.extents.x),
                    Category = category, Name = Session.PlaceTitle(place) });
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
                Vector2 player = _view.Project(Game.World.StreetPosition(Session.PlayerPosition));
                Rect playerBox = new Rect(player.x - 44, player.y - 34, 88, 28);
                bool playerVisible = player.x >= 0 && player.y >= 0 && player.x <= _view.Width && player.y <= _view.Height;
                _playerMarker.gameObject.SetActive(playerVisible);
                if (playerVisible)
                {
                    AgencyAt(_playerMarker, playerBox.x, playerBox.y, playerBox.width, playerBox.height);
                    _occupied.Add(playerBox);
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
                bool active = b == _chosen || b == _hover;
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
                bool full = active || Vector2.Distance(_view.Project(b.Left), _view.Project(b.Right)) >= fullWidth * .67f;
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
                _showRoute = false;
                int district = Session.DistrictTierOf(_selected);
                if (district != _district && (!GameSession.FirstChapterTrial || district == 0))
                {
                    _district = district;
                    _centerPlayer = false;
                    _window.Rebuild();
                    return;
                }
                var badge = _badges.Find(b => b.Place == _selected);
                if (badge != null && _view.VisibleHalfHeight > 32)
                    _view.CenterNavigator(badge.Roof, 26);
                UpdateSelection();
            }

            private void UpdateSelection()
            {
                _chosen = _badges.Find(b => b.Place == _selected);
                string blocked = Session.CityDestinationTravelBlocker(_selected, out int minutes, out var fare);
                _details.text = _selected == null ? "选择一个地点" : "<b>" + Session.PlaceTitle(_selected)
                    + "</b>　" + (_selected.Id switch {
                        CityLifeCatalog.PenaltyVenueId => "足球射门　",
                        CityLifeCatalog.FiveAsideVenueId => "篮球 / 五人制足球　",
                        _ => ""
                    }) + (blocked ?? (Session.CurrentVehicle.Name + " · 约 " + minutes + " 分钟"
                    + (fare.IsPositive ? " · " + fare : "")));
                _go.interactable = _routeButton.interactable = blocked == null;
                _path = _showRoute && blocked == null ? Session.DestinationRoutePoints(_selected) : Array.Empty<MapPoint>();
                _routeButton.GetComponentInChildren<Text>().text = _showRoute ? "收起路线" : "预览路线";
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
                if (tier == _district) return;
                _district = tier;
                _selected = null;
                _centerPlayer = _showRoute = false;
                _window.Rebuild();
            }

            private void CenterOnPlayer() => _view.CenterNavigator(Game.World.StreetPosition(Session.PlayerPosition),43);
            private void Locate()
            {
                if (_district == _playerDistrict) { CenterOnPlayer(); return; }
                _district = _playerDistrict;
                _selected = null;
                _showRoute = false;
                _centerPlayer = true;
                _window.Rebuild();
            }

            private void Travel()
            {
                if (Session.CityDestinationTravelBlocker(_selected,out _,out _) is string blocker)
                { _ui.Toast(blocker); UpdateSelection(); return; }
                _ui.CloseAllWindows();
                Game.GoToPlace(_selected);
            }
        }
    }
}
