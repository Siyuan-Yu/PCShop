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

        private void BuildAgencyMap(RectTransform map, Place[] units, Window w, Place agency, System.Action refreshProperty)
        {
            AgencyMapText(map, GameText.Format("{0} · 商铺集中区",GameText.Translate(S.City.AgencyCoverageName(agency))), 23, 16, 6, 280, 34, Ui.TextColor);
            AgencyMapControl(map,_showAgencyFlow?"✓ 街道人流":"街道人流","AgencyTrafficToggle",276,132,()=>
            {
                _showAgencyFlow = !_showAgencyFlow;
                SoundFx.Play(_showAgencyFlow ? Sfx.ToggleOn : Sfx.ToggleOff);
                w.Rebuild();
            });
            if (_showAgencyFlow)
            {
                for (int i = 0; i < 3; i++)
                {
                    float x = 414 + i * 48;
                    AgencyBlock(map,"StreetFlowKey",AgencyStreetMap.PedestrianBandColor(i),x,18,17,10);
                    AgencyMapText(map,i==0?"少":i==1?"中":"多",14,x+15,8,35,30,Ui.TextColor);
                }
            }
            var raw = Ui.Rect(map, "StreetViewport");
            AgencyAt(raw, 0, 46, 1120, 650);
            raw.gameObject.AddComponent<RawImage>();
            raw.gameObject.AddComponent<RectMask2D>();
            var view = raw.gameObject.AddComponent<AgencyStreetMap>();
            view.Initialize(_ctrl, _agencyViewState, units, 1120, 650,
                pedestrianBands: _showAgencyFlow ? AgencyPedestrianBands(units,agency) : null, agencyOverview: true);
            var overlay = Ui.Rect(raw, "MapAnnotations").Fill();
            var zoom = Ui.Label(map, "", 16, TextAnchor.MiddleCenter, Ui.Dim);
            AgencyAt(zoom.rectTransform, 664, 8, 62, 30);
            view.Selected = id =>
            {
                if (!view.CanSelect(id) || _agencySelectedId == id) return;
                _agencySelectedId = id;
                refreshProperty();
                view.Changed?.Invoke();
            };
            view.Changed = () =>
            {
                zoom.text = $"{view.Zoom:0.0}×";
                BuildAgencyMapAnnotations(overlay, view, units, agency);
            };
            AgencyMapControl(map,"定位中介","AgencyFocusCurrent",548,108,()=>view.Focus(agency));
            AgencyMapControl(map, "−", "AgencyZoomOut", 738, 44, () => view.ZoomBy(1 / 1.35f));
            AgencyMapControl(map, "+", "AgencyZoomIn", 788, 44, () => view.ZoomBy(1.35f));
            AgencyMapControl(map, "本片区", "AgencyResetView", 842, 80, view.ResetView);
            AgencyMapControl(map, "放大这间", "AgencyFocusUnit", 932, 172,
                () => { Place p = units.FirstOrDefault(u => u.Id == _agencySelectedId); if (p != null) view.Focus(p); });
            view.Changed();
            BuildAgencyMapLegend(map, residential: false);
        }

        private static void BuildAgencyMapLegend(Transform map, bool residential)
        {
            AgencyMapText(map, "房源标记", 14, 16, 703, 90, 24, Ui.Dim);
            AgencyMapKey(map, 120, AgencyStreetMap.RentalAvailable, residential ? "空房" : "现在可租");
            AgencyMapKey(map, 246, AgencyStreetMap.RentalUpcoming, residential ? "有住户，可购产权" : "之后可租");
            AgencyMapKey(map, 432, PropertyOwnedColor, "已购");
            AgencyMapKey(map, 532, PropertyRentedColor, "已租");
            AgencyMapKey(map, 632, AgencyLocationColor, "当前中介", pin: true);
            AgencyMapText(map, residential ? "点击住宅标记查看租购条件" : "点击建筑或标记查看租购条件",
                14, 780, 702, 324, 26, Ui.Dim, TextAnchor.MiddleRight);
        }

        private static void AgencyMapControl(Transform parent, string label, string name, float x, float width, System.Action action)
        {
            var button = Ui.Button(parent, GameText.Translate(label), action, 17);
            button.name = name;
            var caption = button.GetComponentInChildren<Text>();
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 12;
            caption.resizeTextMaxSize = caption.fontSize;
            caption.verticalOverflow = VerticalWrapMode.Truncate;
            AgencyAt((RectTransform)button.transform, x, 7, width, 32);
        }

        private static void AgencyMapKey(Transform parent, float x, Color color, string text, bool pin = false)
        {
            var swatch = AgencyBlock(parent, "Legend", color, x, 709, 12, 12);
            if (pin) swatch.sprite = CircleSprite();
            AgencyMapText(parent, text, 14, x + 19, 702, 210, 26, Ui.TextColor);
        }

        private static void AgencyMapGlow(RectTransform overlay, AgencyStreetMap view, string name, PlaceVisual building,
            Color color, bool emphasized = false, bool dashed = false)
        {
            var bounds = view.MainBuildingBounds(building);
            var corners = AgencyStreetMap.Corners(bounds).Select(building.Root.transform.TransformPoint).Select(view.Project).ToArray();
            if (corners.All(p => p.x < -4) || corners.All(p => p.x > view.Width + 4)
                || corners.All(p => p.y < -4) || corners.All(p => p.y > view.Height + 4)) return;
            var rect = Ui.Rect(overlay, name);
            rect.pivot = new Vector2(0, 1);
            rect.Fill();
            rect.gameObject.AddComponent<AgencyBuildingGlow>().Initialize(
                corners, color, emphasized, crispOutline: true, projectionSize: new Vector2(view.Width, view.Height), dashed: dashed);
        }

        private void BuildAgencyMapAnnotations(RectTransform overlay, AgencyStreetMap view, Place[] units, Place agency)
        {
            Ui.Clear(overlay);
            var outlines = Ui.Rect(overlay, "AgencyPropertyOutlines").Fill();
            var pins = Ui.Rect(overlay, "AgencyPlacePins").Fill();
            var labels = Ui.Rect(overlay, "AgencySelectedLabels").Fill();
            var occupied = new List<Rect>();
            foreach (var place in units)
            {
                if (place.Kind == PlaceKind.Agency || !view.CanSelect(place.Id)
                    || !_ctrl.World.Places.TryGetValue(place.Id, out var building)) continue;
                var tint = AgencyPropertyMapColor(place);
                bool selected = place.Id == _agencySelectedId;
                Vector2 roof = view.ProjectRoof(building);
                bool visible = OnMap(roof);
                if (tint.HasValue)
                {
                    bool upcoming = tint.Value == AgencyStreetMap.RentalUpcoming;
                    if (upcoming || tint.Value == AgencyStreetMap.RentalAvailable)
                        AgencyMapGlow(outlines, view, "PropertyOutline_" + place.Id, building,
                            tint.Value, selected, dashed: upcoming);
                    if (!visible) continue;
                    string title = S.IsMyShop(place) ? LocalizedPlaceTitle(place.Id) : GameText.Translate(place.Name);
                    var pin = DrawPin(pins, "AgencyPlacePin_" + place.Id, roof, tint.Value);
                    var button = pin.gameObject.AddComponent<Button>();
                    button.targetGraphic = pin;
                    button.onClick.AddListener(() => view.Selected?.Invoke(place.Id));
                    button.Tip(title + "\n" + AgencyStatus(place, AgencyListing(place)));
                }
            }

            if (_ctrl.World.Places.TryGetValue(agency.Id, out var agentBuilding))
                Badge(view.ProjectRoof(agentBuilding), "CurrentAgencyMarker", $"<b>● {GameText.Translate("当前中介 · 你在这里")}</b>\n{GameText.Translate(agency.Name)}",
                    AgencyLocationColor, Color.white, 232, showPin: true);
            if (_agencySelectedId != null && _ctrl.World.Places.TryGetValue(_agencySelectedId, out var chosen)
                && chosen.Place.Kind != PlaceKind.Agency)
            {
                var place = chosen.Place;
                var tint = AgencyPropertyMapColor(place);
                string status = AgencyStatus(place, AgencyListing(place));
                string title = S.IsMyShop(place) ? LocalizedPlaceTitle(place.Id) : GameText.Translate(place.Name);
                Badge(view.ProjectRoof(chosen), "SelectedPropertyMarker", $"<b>✓ {GameText.Format("已选中 · {0}", GameText.Translate(status))}</b>\n{title}",
                    tint ?? Ui.PanelBg, tint.HasValue ? Color.white : AgencyInk, 256, showPin: !tint.HasValue);
            }

            bool OnMap(Vector2 point) => point.x >= 0 && point.x <= view.Width && point.y >= 0 && point.y <= view.Height;

            void Badge(Vector2 roof, string name, string text, Color tint, Color ink, float width, bool showPin)
            {
                bool visible = OnMap(roof);
                var box = AgencyNameBox(roof - Vector2.up * 13, width, occupied, view.Width, view.Height, 48);
                occupied.Add(box);
                if (visible)
                {
                    AgencyMapLine(labels, new Vector2(box.center.x, box.yMax), roof, tint);
                    if (showPin) DrawPin(pins, name + "Pin", roof, tint).raycastTarget = false;
                }
                var panel = Ui.FlatPanel(labels, name, tint, new Color(1, 1, 1, .9f));
                panel.raycastTarget = false;
                AgencyAt(panel.rectTransform, box.x, box.y, box.width, box.height);
                var label = Ui.Label(panel.transform, text + (visible ? "" : GameText.Translate("（画面外）")), 15, TextAnchor.MiddleCenter, ink);
                label.rectTransform.Fill(3);
                label.raycastTarget = false;
            }
        }

        private static Image DrawPin(Transform parent, string name, Vector2 roof, Color tint)
        {
            const float size = 28;
            var pin = AgencyBlock(parent, name, tint, roof.x - size / 2, roof.y - size / 2, size, size);
            Ui.Round(pin);
            Ui.FlatBorder(pin, Color.white, 1.6f);
            pin.raycastTarget = true;
            var dot = AgencyBlock(pin.transform, "Dot", Color.white, 10, 10, 8, 8);
            dot.sprite = CircleSprite();
            return pin;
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
            var paper = Ui.Panel(parent, "AgencyFloorPlan", AgencyPaper);
            const float thumbnailWidth = 170, thumbnailHeight = 110;
            Ui.Size(paper, thumbnailWidth, thumbnailHeight);
            string caption = room.IsShop ? "临街入口 · 黄色区域留通道" : "右侧入口 · 黄色区域留通道 · 蓝色为窗";
            paper.Tip($"室内平面 {room.Width:0.#} × {room.Depth:0.#} 米\n{caption}");
            var drawing = paper.rectTransform;
            float scale = Mathf.Min(9, Mathf.Min((thumbnailWidth - 20) / (float)room.Width, (thumbnailHeight - 18) / (float)room.Depth));
            float width = (float)room.Width * scale, height = (float)room.Depth * scale;
            float x = (thumbnailWidth - width) / 2, y = (thumbnailHeight - height) / 2;
            AgencyBlock(drawing, "Walls", AgencyInk, x - 3, y - 3, width + 6, height + 6);
            AgencyBlock(drawing, "Floor", new Color32(247, 242, 226, 255), x, y, width, height);
            for (int i = 1; i < room.Width; i++) AgencyBlock(drawing, "Grid", new Color(0, .15f, .1f, .08f), x + i * scale, y, 1, height);
            for (int i = 1; i < room.Depth; i++) AgencyBlock(drawing, "Grid", new Color(0, .15f, .1f, .08f), x, y + i * scale, width, 1);
            float doorX = x + (float)room.DoorClear.MinX * scale;
            float doorWidth = (float)(room.DoorClear.MaxX - room.DoorClear.MinX) * scale;
            AgencyBlock(drawing, "DoorClearance", Ui.Accent, doorX, y + height - (float)room.DoorClear.MaxZ * scale,
                doorWidth, (float)(room.DoorClear.MaxZ-room.DoorClear.MinZ) * scale);
            if (room.IsShop)
                AgencyBlock(drawing, "Door", AgencyFuture, doorX, y + height, doorWidth, 4);
            else
            {
                AgencyBlock(drawing,"Door",AgencyFuture,x+width,y+height-(float)room.DoorMaxZ*scale,4,(float)(room.DoorMaxZ-room.DoorMinZ)*scale);
                AgencyBlock(drawing,"Window",new Color32(83,147,170,255),
                    x+(float)room.WindowMinX*scale,y-3,(float)(room.WindowMaxX-room.WindowMinX)*scale,4);
            }
            AgencyMapText(drawing, $"{room.Width*room.Depth:0.#}㎡", 17, x, y, width, height, AgencyInk, TextAnchor.MiddleCenter);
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
