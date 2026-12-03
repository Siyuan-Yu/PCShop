using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private readonly Dictionary<string, (Vector2 from, Vector2 to, float height, float width, double strength, string street)[]> _agencyFlows =
            new Dictionary<string, (Vector2, Vector2, float, float, double, string)[]>();
        private bool _showAgencyFlow = true;

        private const int AgencyMapWidth = 1112, AgencyMapHeight = 612;
        private static Texture2D _agencySpotlight;

        private void BuildAgencyMap(RectTransform map, Place[] units, Window w, Place agency, System.Action refreshProperty) =>
            BuildAgencyMapSurface(map, units, w, agency, refreshProperty, residential: false);

        private void BuildAgencyMapSurface(RectTransform map, Place[] units, Window w, Place agency,
            System.Action refreshProperty, bool residential)
        {
            string prefix = residential ? "Residential" : "Agency";
            string SelectedId() => residential ? _residentialSelectedId : _agencySelectedId;
            Place SelectedUnit() => units.FirstOrDefault(unit => unit.Id == SelectedId() && unit.Kind != PlaceKind.Agency);
            string heading = GameText.Format(residential ? "{0} · 本片区住宅" : "{0} · 商铺集中区",
                GameText.Translate(S.City.AgencyCoverageName(agency)));
            AgencyMapText(map, $"<b>{heading}</b>", 22, 16, 6, 255, 35, Ui.TextColor);

            var flow = Ui.Button(map, "", () =>
            {
                _showAgencyFlow = !_showAgencyFlow;
                SoundFx.Play(_showAgencyFlow ? Sfx.ToggleOn : Sfx.ToggleOff);
                w.Rebuild();
            }, 17, Ui.Chrome);
            flow.name = prefix + "TrafficToggle";
            AgencyAt((RectTransform)flow.transform, 280, 8, 150, 32);
            Ui.Round(flow.image);
            var track = AgencyBlock(flow.transform, "TrafficSwitchTrack", _showAgencyFlow ? Ui.ChromeGold : Ui.ChromeEdge, 8, 6, 38, 20);
            Ui.Round(track);
            var thumb = AgencyBlock(track.transform, "TrafficSwitchThumb", Color.white, _showAgencyFlow ? 20 : 2, 2, 16, 16);
            thumb.sprite = CircleSprite();
            AgencyMapText(flow.transform, "<b>" + GameText.Translate("街道人流") + "</b>", 17, 54, 3, 88, 26, Ui.ChromeInk);
            for (int i = 0; i < 3; i++)
            {
                float x = 448 + i * 54;
                Ui.Round(AgencyBlock(map, "StreetFlowKey", AgencyStreetMap.PedestrianBandColor(i), x, 14, 18, 20));
                AgencyMapText(map, i == 0 ? "少" : i == 1 ? "中" : "多", 15, x + 22, 8, 31, 30, Ui.Dim);
            }

            var raw = Ui.Rect(map, residential ? "ResidentialViewport" : "StreetViewport");
            AgencyAt(raw, 4, 48, AgencyMapWidth, AgencyMapHeight);
            raw.gameObject.AddComponent<RawImage>();
            raw.gameObject.AddComponent<RectMask2D>();
            var view = raw.gameObject.AddComponent<AgencyStreetMap>();
            var district = residential ? AgencyStreetMap.DistrictPlaces(S, agency) : units;
            view.Initialize(_ctrl, _agencyViewState, district, AgencyMapWidth, AgencyMapHeight,
                residential: residential, pedestrianBands: _showAgencyFlow ? AgencyPedestrianBands(district, agency) : null, agencyOverview: true);
            var overlay = Ui.Rect(raw, residential ? "ResidentialMarkers" : "MapAnnotations").Fill();
            var zoomGroup = Ui.FlatPanel(map, "AgencyZoomGroup", Ui.ButtonBg, Ui.FlatCardEdge);
            AgencyAt(zoomGroup.rectTransform, 738, 8, 148, 32);
            var zoom = Ui.Label(zoomGroup.transform, "", 16, TextAnchor.MiddleCenter, Ui.Dim);
            AgencyAt(zoom.rectTransform, 44, 0, 60, 32);
            string animatedPin = null;
            view.Selected = id =>
            {
                if (!view.CanSelect(id) || !units.Any(unit => unit.Id == id) || SelectedId() == id) return;
                if (residential) _residentialSelectedId = id;
                else _agencySelectedId = id;
                animatedPin = id;
                refreshProperty();
                if (!view.EnsureVisible(SelectedUnit())) view.Changed?.Invoke();
            };
            view.Changed = () =>
            {
                zoom.text = $"{view.Zoom:0.0}×";
                BuildAgencyMapAnnotations(overlay, view, units, agency, SelectedId(), animatedPin, residential);
                animatedPin = null;
            };
            AgencyMapControl(map, "定位中介", prefix + "FocusCurrent", 620, 110, () => view.Focus(agency));
            ZoomButton("−", prefix + "ZoomOut", 0, () => view.ZoomBy(1 / 1.35f));
            ZoomButton("+", prefix + "ZoomIn", 104, () => view.ZoomBy(1.35f));
            AgencyMapControl(map, "本片区", prefix + "ResetView", 901, 84, view.ResetView);
            AgencyMapControl(map, residential ? "放大这套" : "放大这间", prefix + "FocusUnit", 993, 110,
                () => { if (SelectedUnit() is Place unit) view.Focus(unit); });
            view.Changed();
            view.EnsureVisible(SelectedUnit());
            BuildAgencyMapLegend(map, residential);

            void ZoomButton(string text, string name, float x, System.Action onClick)
            {
                var button = Ui.Button(zoomGroup.transform, text, onClick, 21, Color.clear);
                button.name = name;
                Ui.UseCaptionWeight(button, FontStyle.Bold);
                AgencyAt((RectTransform)button.transform, x, 0, 44, 32);
            }
        }

        private static void BuildAgencyMapLegend(Transform map, bool residential)
        {
            AgencyMapText(map, "房源标记", 15, 16, 666, 82, 26, Ui.Dim);
            AgencyMapKey(map, 101, AgencyStreetMap.RentalAvailable, residential ? "空房" : "现在可租", 100);
            AgencyMapKey(map, 222, AgencyStreetMap.RentalUpcoming, residential ? "有住户，可购产权" : "之后可租", 134);
            AgencyMapKey(map, 382, PropertyOwnedColor, "已购", 60);
            AgencyMapKey(map, 468, PropertyRentedColor, "已租", 60);
            AgencyMapKey(map, 555, Ui.Chrome, "当前中介", 124, pin: true);
            AgencyMapText(map, residential ? "点击住宅标记查看租购条件" : "点击建筑或标记查看租购条件",
                15, 730, 666, 374, 26, Ui.Dim, TextAnchor.MiddleRight);
        }

        private static void AgencyMapControl(Transform parent, string label, string name, float x, float width, System.Action action)
        {
            var button = Ui.Button(parent, GameText.Translate(label), action, 17);
            button.name = name;
            Ui.UseCaptionWeight(button, FontStyle.Bold);
            AgencyFitText(button.GetComponentInChildren<Text>(), 12);
            AgencyAt((RectTransform)button.transform, x, 8, width, 32);
        }

        private static void AgencyMapKey(Transform parent, float x, Color color, string text, float width, bool pin = false)
        {
            var swatch = AgencyBlock(parent, "Legend", color, x, 672, 14, 14);
            if (pin) swatch.sprite = CircleSprite();
            else Ui.Round(swatch);
            AgencyMapText(parent, text, 15, x + 21, 666, width, 26, Ui.TextColor);
        }

        private static void AgencyMapGlow(RectTransform overlay, AgencyStreetMap view, string name, PlaceVisual building,
            Color color, bool emphasized = false, bool dashed = false)
        {
            var bounds = view.MainBuildingBounds(building);
            var corners = AgencyStreetMap.Corners(bounds).Select(building.Root.transform.TransformPoint).Select(view.Project).ToArray();
            if (corners.All(p => p.x < -8) || corners.All(p => p.x > view.Width + 8)
                || corners.All(p => p.y < -8) || corners.All(p => p.y > view.Height + 8)) return;
            if (emphasized)
            {
                // Keep the true projected shape readable at district zoom, where the number pin
                // can otherwise cover the entire roof and all three strokes.
                var center = new Vector2(corners.Average(p => p.x), corners.Average(p => p.y));
                float width = corners.Max(p => p.x) - corners.Min(p => p.x);
                float height = corners.Max(p => p.y) - corners.Min(p => p.y);
                var scale = new Vector2(Mathf.Max(1, 60 / Mathf.Max(1, width)), Mathf.Max(1, 45 / Mathf.Max(1, height)));
                for (int i = 0; i < corners.Length; i++)
                    corners[i] = center + Vector2.Scale(corners[i] - center, scale);
            }
            var rect = Ui.Rect(overlay, name);
            rect.pivot = new Vector2(0, 1);
            rect.Fill();
            rect.gameObject.AddComponent<AgencyBuildingGlow>().Initialize(
                corners, color, emphasized, crispOutline: true, projectionSize: new Vector2(view.Width, view.Height), dashed: dashed);
        }

        private void BuildAgencyMapAnnotations(RectTransform overlay, AgencyStreetMap view, Place[] units, Place agency,
            string selectedId, string animatedPin, bool residential)
        {
            Ui.Clear(overlay);
            var outlines = Ui.Rect(overlay, "AgencyPropertyOutlines").Fill();
            var selectedUnit = units.FirstOrDefault(unit => unit.Id == selectedId && unit.Kind != PlaceKind.Agency);
            if (selectedUnit != null && _ctrl.World.Places.TryGetValue(selectedId, out var selectedVisual))
                BuildAgencySpotlight(overlay, view, view.ProjectRoof(selectedVisual));
            var pins = Ui.Rect(overlay, "AgencyPlacePins").Fill();
            var labels = Ui.Rect(overlay, "AgencySelectedLabels").Fill();
            Rect? selectionLabel = null;

            Color? Tint(Place p) => !residential ? AgencyPropertyMapColor(p) : ResidentialMapColor(p);
            string Title(Place p) => residential ? LocalizedCityPlaceName(p) : AgencyPropertyTitle(p);
            string Status(Place p) => residential ? ResidentialBadge(p) : AgencyPropertyBadge(p, AgencyListing(p));
            string Facts(Place p) => residential ? ResidentialRoomCaption(p, S.RoomForResidence(p))
                : GameText.Translate(AgencyShopSize(p)) + " · " + GameText.Translate(RealEstate.SizeArea(p.Size));
            bool OnMap(Vector2 point) => point.x >= 0 && point.x <= view.Width && point.y >= 0 && point.y <= view.Height;
            void DrawUnit(Place place, int index, bool selected)
            {
                if (place.Kind == PlaceKind.Agency || !view.CanSelect(place.Id)
                    || !_ctrl.World.Places.TryGetValue(place.Id, out var building)) return;
                var tint = Tint(place);
                bool upcoming = tint == AgencyStreetMap.RentalUpcoming;
                if (selected || (residential ? tint == PropertyRentedColor || tint == PropertyOwnedColor
                    : upcoming || tint == AgencyStreetMap.RentalAvailable))
                    AgencyMapGlow(outlines, view, (residential ? "ResidenceOutline_" : "PropertyOutline_") + place.Id, building,
                        tint ?? Ui.ButtonSecondary, selected, dashed: upcoming && !residential);
                Vector2 roof = view.ProjectRoof(building);
                if (!OnMap(roof) || !selected && !tint.HasValue) return;
                string number = (index + 1).ToString("00");
                var pin = DrawPin(pins, (residential ? "ResidenceMap_" : "AgencyPlacePin_") + place.Id, roof,
                    tint ?? Ui.ButtonSecondary, selected, selected || residential ? number : null);
                var button = pin.gameObject.AddComponent<Button>();
                button.targetGraphic = pin;
                button.onClick.AddListener(() => view.Selected?.Invoke(place.Id));
                button.Tip(Title(place) + "\n" + (residential ? ResidentialStatus(place) : AgencyStatus(place, AgencyListing(place))));
                if (!selected) return;
                if (animatedPin == place.Id) UiFx.Pop(pin.transform);
                selectionLabel = AgencySelectionCallout(labels, view, roof, number, Title(place), Status(place),
                    Facts(place), tint ?? Ui.ButtonSecondary);
            }

            for (int i = 0; i < units.Length; i++)
                if (units[i] != selectedUnit) DrawUnit(units[i], i, false);
            if (selectedUnit != null) DrawUnit(selectedUnit, System.Array.IndexOf(units, selectedUnit), true);

            if (!_ctrl.World.Places.TryGetValue(agency.Id, out var agentBuilding)) return;
            var agentRoof = view.ProjectRoof(agentBuilding);
            if (!OnMap(agentRoof)) return;
            var occupied = new List<Rect>();
            if (selectionLabel.HasValue) occupied.Add(selectionLabel.Value);
            var box = AgencyNameBox(agentRoof - Vector2.up * 13, 232, occupied, view.Width, view.Height, 47);
            AgencyMapLine(labels, new Vector2(box.center.x, box.yMax), agentRoof, Ui.Chrome);
            DrawPin(pins, "CurrentAgencyMarkerPin", agentRoof, Ui.Chrome).raycastTarget = false;
            if (selectedUnit != null)
                pins.Find((residential ? "ResidenceMap_" : "AgencyPlacePin_") + selectedId)?.SetAsLastSibling();
            var agencyBadge = Ui.FlatPanel(labels, "CurrentAgencyMarker", Ui.ButtonBg, Ui.FlatCardEdge);
            agencyBadge.raycastTarget = false;
            AgencyAt(agencyBadge.rectTransform, box.x, box.y, box.width, box.height);
            AgencyMapText(agencyBadge.transform, $"<b>● {GameText.Translate("当前中介 · 你在这里")}</b>",
                15, 4, 3, box.width - 8, 21, AgencyInk, TextAnchor.MiddleCenter);
            AgencyMapText(agencyBadge.transform, LocalizedPlaceTitle(agency.Id),
                14, 4, 23, box.width - 8, 20, Ui.Dim, TextAnchor.MiddleCenter);
        }

        private Color ResidentialMapColor(Place p) => OwnsPropertyAt(p) ? PropertyOwnedColor : LeasesPropertyAt(p)
            ? PropertyRentedColor : S.ResidentialTenants(p.Id).Length > 0 ? AgencyStreetMap.RentalUpcoming : AgencyStreetMap.RentalAvailable;

        private string ResidentialBadge(Place p) => OwnsPropertyAt(p) ? "已购" : LeasesPropertyAt(p)
            ? "已租" : S.ResidentialTenants(p.Id).Length > 0 ? "有住户，可购产权" : "空房";

        private static Rect AgencySelectionCallout(Transform labels, AgencyStreetMap view, Vector2 roof, string number,
            string title, string status, string facts, Color tint)
        {
            const float width = 352, height = 76;
            float x = Mathf.Clamp(roof.x - width / 2, 4, view.Width - width - 4);
            bool above = roof.y > 104;
            float y = above ? roof.y - 27 - height : Mathf.Min(roof.y + 29, view.Height - height - 3);
            float arrowX = Mathf.Clamp(roof.x, x + 16, x + width - 16);
            float arrowY = above ? y + height - 2 : y + 2;
            var tip = Ui.Rect(labels, "SelectedPropertyArrow");
            AgencyAt(tip, arrowX - 10, arrowY - 10, 20, 20);
            tip.pivot = new Vector2(.5f, .5f);
            tip.anchoredPosition = new Vector2(arrowX, -arrowY);
            tip.localRotation = Quaternion.Euler(0, 0, 45);
            AgencyBlock(tip, "Edge", Ui.ChromeGold, 0, 0, 20, 20);
            AgencyBlock(tip, "Face", Ui.Chrome, 2, 2, 16, 16);
            var panel = Ui.FlatPanel(labels, "SelectedPropertyMarker", Ui.Chrome, Ui.ChromeGold);
            panel.raycastTarget = false;
            Ui.FlatBorder(panel, Ui.ChromeGold, 2);
            AgencyAt(panel.rectTransform, x, y, width, height);
            AgencyMapText(panel.transform, "✓", 22, 14, 10, 25, 30, Ui.ChromeGold);
            AgencyMapText(panel.transform, $"<b>{number}　{title}</b>", 21, 43, 8, width - 57, 33, Ui.ChromeInk);
            var info = Ui.Row(panel.transform, 24, 10);
            AgencyAt(info, 43, 43, width - 54, 24);
            AgencyChip(info, GameText.Translate(status), tint, Color.white, 178);
            Ui.Size(AgencyFitText(Ui.Label(info, facts, 15, color: Ui.ChromeDim), 12), 0, 24, 1);
            return new Rect(x, y, width, height);
        }

        private static Image DrawPin(Transform parent, string name, Vector2 roof, Color tint, bool selected = false, string number = null)
        {
            float size = selected ? 44 : 24;
            var pin = AgencyBlock(parent, name, selected ? Color.white : new Color(tint.r, tint.g, tint.b, .85f),
                roof.x - size / 2, roof.y - size / 2, size, size);
            pin.raycastTarget = true;
            if (selected)
            {
                pin.sprite = CircleSprite();
                var ring = AgencyBlock(pin.transform, "GoldRing", Ui.ChromeGold, 3, 3, 38, 38);
                ring.sprite = CircleSprite();
                var center = AgencyBlock(pin.transform, "PinCenter", Ui.Chrome, 7, 7, 30, 30);
                center.sprite = CircleSprite();
            }
            else
            {
                Ui.Round(pin);
                Ui.FlatBorder(pin, new Color(1, 1, 1, .85f), 1.4f);
                if (number == null) AgencyBlock(pin.transform, "Dot", Color.white, 9, 9, 6, 6).sprite = CircleSprite();
            }
            if (number != null)
            {
                var text = Ui.Label(pin.transform, number, selected ? 18 : 13, TextAnchor.MiddleCenter,
                    selected ? Ui.ChromeGold : Color.white);
                text.fontStyle = FontStyle.Bold;
                text.rectTransform.Fill(1);
            }
            return pin;
        }

        private static void BuildAgencySpotlight(Transform overlay, AgencyStreetMap view, Vector2 roof)
        {
            const float diameter = 1024;
            if (_agencySpotlight == null)
            {
                const int pixels = 256;
                _agencySpotlight = new Texture2D(pixels, pixels, TextureFormat.RGBA32, false)
                {
                    name = "AgencySpotlight", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                    hideFlags = HideFlags.HideAndDontSave
                };
                var data = new Color32[pixels * pixels];
                for (int y = 0; y < pixels; y++)
                for (int x = 0; x < pixels; x++)
                {
                    var point = new Vector2((x + .5f) / pixels - .5f, (y + .5f) / pixels - .5f);
                    float alpha = .30f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(140, 430, point.magnitude * diameter));
                    data[y * pixels + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(alpha * 255));
                }
                _agencySpotlight.SetPixels32(data);
                _agencySpotlight.Apply(false, true);
            }
            var shade = Ui.Rect(overlay, "AgencySpotlight").Fill().gameObject.AddComponent<RawImage>();
            shade.texture = _agencySpotlight;
            shade.raycastTarget = false;
            shade.uvRect = new Rect(.5f - roof.x / diameter, .5f - (view.Height - roof.y) / diameter,
                view.Width / diameter, view.Height / diameter);
        }

        private AgencyStreetMap.PedestrianBand[] AgencyTrafficBands((Vector2 from, Vector2 to, float height, float width, double strength, string street)[] bands)
        {
            var result = new AgencyStreetMap.PedestrianBand[bands.Length];
            for (int i = 0; i < bands.Length; i++)
            {
                var band = bands[i];
                double strength = band.strength * System.Math.Sqrt(S.StreetTrafficMultiplier(band.street));
                int level = strength >= .67 ? 2 : strength >= .34 ? 1 : 0;
                result[i] = new AgencyStreetMap.PedestrianBand(band.from, band.to, band.height, band.width, level);
            }
            return result;
        }

        private AgencyStreetMap.PedestrianBand[] AgencyPedestrianBands(Place[] units, Place agency)
        {
            if (_agencyFlows.TryGetValue(agency.Id,out var cached)) return AgencyTrafficBands(cached);
            var city = S.City;
            var map = city.Map;
            var paths = new Dictionary<(string from,string to),double>();
            var homes = city.OfKind(PlaceKind.Home).GroupBy(p=>p.NodeId)
                .Select(g=>(node:g.Key,weight:System.Math.Min(3,g.Count()))).ToArray();
            var stations = city.OfKind(PlaceKind.Station).Select(p=>p.NodeId).Distinct().ToArray();
            // Estimate walking demand from trips between homes, stations and local destinations.
            var destinations = units.Where(p=>p.Kind==PlaceKind.Shop || p.Kind==PlaceKind.Wholesaler || p.Kind==PlaceKind.Agency)
                .GroupBy(p=>p.StreetId)
                .SelectMany(group=>
                {
                    var nodes = group.Select(p=>p.NodeId).Distinct().OrderBy(id=>city.ViewPosition(id).X)
                        .ThenBy(id=>city.ViewPosition(id).Y).ToArray();
                    int stride = Mathf.Max(1,Mathf.CeilToInt(nodes.Length/6f));
                    return nodes.Where((id,index)=>index%stride==0);
                }).Distinct();
            foreach (string destination in destinations)
            {
                foreach (var home in homes.Where(h=>h.node!=destination).OrderBy(h=>map.StraightDistance(h.node,destination)).Take(3))
                    AddRoute(home.node,destination,home.weight);
                foreach (string station in stations.Where(id=>id!=destination).OrderBy(id=>map.StraightDistance(id,destination)).Take(1))
                    AddRoute(station,destination,3);
            }
            void AddRoute(string origin,string destination,int weight)
            {
                if (map.StraightDistance(origin,destination)>700) return;
                var path = Pathfinder.FindPath(map,origin,destination);
                if (!path.Found || path.Distance>700) return;
                double contribution = weight/(1+path.Distance/100);
                for (int i=1; i<path.NodeIds.Count; i++)
                {
                    string a = path.NodeIds[i-1], b = path.NodeIds[i];
                    var segment = string.CompareOrdinal(a,b)<0 ? (a,b) : (b,a);
                    paths.TryGetValue(segment,out double previous);
                    paths[segment] = previous+contribution;
                }
            }

            var local = units.Select(p=>p.NodeId).Distinct().Select(Point).ToArray();
            var localStreets = new HashSet<string>(units.Select(p => p.StreetId));
            double peak = paths.Values.DefaultIfEmpty(1).Max();
            var bands = new List<(Vector2 from, Vector2 to, float height, float width, double strength, string street)>();
            foreach (var node in map.Nodes)
            foreach (var edge in map.NeighborsOf(node.Id))
            {
                string from = node.Id, to = edge.To;
                if (string.CompareOrdinal(from,to)>=0) continue;
                paths.TryGetValue((from,to),out double flow);
                Vector2 a = Point(from), b = Point(to), delta = b-a;
                if (delta.sqrMagnitude < 1) continue;
                string street = S.TrafficStreetOfSegment(from,to);
                if (flow == 0 && !localStreets.Contains(street) && !local.Any(p=>NearSegment(p,a,delta))) continue;
                double strength = System.Math.Sqrt(flow/peak);
                bool raised = city.IsLakeCity && (StreetWorldBuilder.IsLakeAccessNode(from) || StreetWorldBuilder.IsLakeAccessNode(to));
                float height = raised ? StreetWorldBuilder.LakeAccessHeight(city) + .008f : city.IsLakeCity ? .032f : .055f;
                bands.Add((a,b,height,RoadWidth(a,b),strength,street));
            }
            cached = bands.ToArray();
            _agencyFlows.Add(agency.Id,cached);
            return AgencyTrafficBands(cached);

            Vector2 Point(string id)
            {
                MapPoint p = city.ViewPosition(id);
                return new Vector2((float)p.X,(float)p.Y);
            }
            float RoadWidth(Vector2 a,Vector2 b)
            {
                var from = new MapPoint(a.x,a.y);
                var to = new MapPoint(b.x,b.y);
                return city.LayoutVersion>=7 ? (float)GameSession.CityRoadWidth(from,to)
                    : GameSession.IsShoppingStreet(from,to) ? 14 : GameSession.IsMainRoad(from,to) ? 7 : 5;
            }
        }

        private static bool NearSegment(Vector2 p,Vector2 a,Vector2 delta)
        {
            float t = Mathf.Clamp01(Vector2.Dot(p-a,delta)/delta.sqrMagnitude);
            return (p-a-delta*t).sqrMagnitude<40*40;
        }

        private static Rect AgencyNameBox(Vector2 roof, float width, List<Rect> occupied, float mapWidth, float mapHeight, float height=22)
        {
            Rect best = default; float bestScore = float.MaxValue;
            for (int row = 0; row < 6; row++)
            foreach (int offset in new[] { 0, -28, 28 })
            {
                var box = new Rect(Mathf.Clamp(roof.x - width / 2 + offset, 3, mapWidth - width - 3),
                    Mathf.Clamp(roof.y - height - 4 - row * (height+3), 3, mapHeight - height - 3), width, height);
                float score = occupied.Count(other => new Rect(other.x - 3, other.y - 2, other.width + 6, other.height + 4).Overlaps(box)) * 100000
                    + (box.center - roof).sqrMagnitude;
                if (score < bestScore) { best = box; bestScore = score; }
            }
            return best;
        }

        private static void BuildAgencyFloorPlan(Transform parent, RoomSpec room)
        {
            var paper = Ui.FlatPanel(parent, "AgencyFloorPlan", Ui.FlatWell, Ui.FlatCardEdge);
            const float thumbnailWidth = 128, thumbnailHeight = 84;
            Ui.Size(paper, thumbnailWidth, thumbnailHeight);
            string caption = room.IsShop ? "临街入口 · 黄色区域留通道" : "右侧入口 · 黄色区域留通道 · 蓝色为窗";
            paper.Tip($"室内平面 {room.Width:0.#} × {room.Depth:0.#} 米\n{caption}");
            var drawing = paper.rectTransform;
            float scale = Mathf.Min(9, Mathf.Min((thumbnailWidth - 20) / (float)room.Width, (thumbnailHeight - 18) / (float)room.Depth));
            float width = (float)room.Width * scale, height = (float)room.Depth * scale;
            float x = (thumbnailWidth - width) / 2, y = (thumbnailHeight - height) / 2;
            AgencyBlock(drawing, "Walls", AgencyMuted, x - 2, y - 2, width + 4, height + 4);
            AgencyBlock(drawing, "Floor", new Color32(247, 242, 226, 255), x, y, width, height);
            float doorX = x + (float)room.DoorClear.MinX * scale;
            float doorWidth = (float)(room.DoorClear.MaxX - room.DoorClear.MinX) * scale;
            var clearance = new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, .20f);
            AgencyBlock(drawing, "DoorClearance", clearance, doorX, y + height - (float)room.DoorClear.MaxZ * scale,
                doorWidth, (float)(room.DoorClear.MaxZ-room.DoorClear.MinZ) * scale);
            if (room.IsShop)
                AgencyBlock(drawing, "Door", AgencyFuture, doorX, y + height, doorWidth, 4);
            else
            {
                AgencyBlock(drawing,"Door",AgencyFuture,x+width,y+height-(float)room.DoorMaxZ*scale,4,(float)(room.DoorMaxZ-room.DoorMinZ)*scale);
                AgencyBlock(drawing,"Window",new Color32(83,147,170,255),
                    x+(float)room.WindowMinX*scale,y-3,(float)(room.WindowMaxX-room.WindowMinX)*scale,4);
            }
            AgencyMapText(drawing, $"<b>{GameText.Format("{0:0.#}㎡", room.Width * room.Depth)}</b>", 18,
                x, y + height * .48f, width, height * .48f, AgencyMuted, TextAnchor.MiddleCenter);
        }

        private static void AgencyAt(RectTransform rt, float x, float y, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(width, height);
        }

        private static Image AgencyBlock(Transform parent, string name, Color color, float x, float y, float width, float height)
        {
            Image img = Ui.Panel(parent, name, color);
            img.raycastTarget = false;
            AgencyAt(img.rectTransform, x, y, width, height);
            return img;
        }

        private static void AgencyMapText(Transform parent, string text, int size, float x, float y, float width, float height,
            Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var label = Ui.Label(parent, GameText.Translate(text), size, anchor, color);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Min(12, size);
            label.resizeTextMaxSize = size;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            AgencyAt(label.rectTransform, x, y, width, height);
        }

        private static void AgencyMapLine(Transform parent, Vector2 from, Vector2 to, Color color)
        {
            Vector2 delta = to - from;
            Image line = AgencyBlock(parent, "Leader", color, from.x, from.y, delta.magnitude, 1.5f);
            line.rectTransform.localRotation = Quaternion.Euler(0, 0, -Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }
    }
}
