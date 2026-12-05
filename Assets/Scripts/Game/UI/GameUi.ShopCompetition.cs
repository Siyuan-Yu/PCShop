using System.Linq;
using System.Collections.Generic;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private string _competitionPreviewKind = RetailShopTypes.Default;
        private string CompetitionPreviewKind(Place place) => S.ShopAt(place)?.RetailKind
            ?? (S.IsPendingShop(place) ? S.PendingRetailKind : _competitionPreviewKind);

        private string CompetitionSummary(Place place, string kind)
        {
            int count = S.ShopCompetitionCount(place, kind);
            return GameText.Format("{0:0}米内同类自营店 {1} 家（含本店） · 客流保留 1/{1}\n分流后预计每日入店约 {2:N0} 人",
                GameSession.ShopCompetitionRadiusMeters,count,S.ExpectedDailyShopEntrants(place,kind));
        }

        private void BuildCompetitionEntry(Transform parent)
        {
            if (S.IsDedicatedVenue(S.PlayerShopPlace)) return;
            var place = S.PlayerShopPlace;
            var button = Ui.Size(Ui.Button(parent,GameText.Format("同类店 {0}",S.ShopCompetitionCount(place)), () => OpenShopCompetition(place), 16), 132, 40);
            button.name = "ShopCompetitionEntry";
            button.Tip(GameText.Translate("查看附近同类店和客流分流"));
        }

        private void AddCompetitionRing(RectTransform overlay, AgencyStreetMap view, Place place)
        {
            if (place == null || place.Kind != PlaceKind.Shop || S.IsDedicatedVenue(place)) return;
            var door = S.DoorOf(place); float radius = (float)S.ShopCompetitionRadiusWorld;
            var points = new Vector2[96];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = i * Mathf.PI * 2 / points.Length;
                points[i] = view.Project(new Vector3((float)door.X + Mathf.Cos(angle) * radius, .2f, (float)door.Y + Mathf.Sin(angle) * radius));
            }
            var ring = Ui.Rect(overlay, "ShopCompetitionRadius").Fill();
            ring.gameObject.AddComponent<CompetitionRangeGraphic>().Initialize(points);
        }

        public void OpenShopCompetition(Place place) => OpenShopCompetition(place, null);

        private void OpenShopCompetition(Place place, Window agency)
        {
            const int mapWidth = 660, mapHeight = 442, mapPadding = 12;
            const int bodyHeight = mapHeight + mapPadding * 2;
            bool previewChanged = false;
            OpenWindow(GameText.Format("店铺商圈 · {0}", LocalizedPlaceTitle(place.Id)), 1180, bodyHeight + 80, w =>
            {
                var columns = Ui.Row(w.Content, bodyHeight, 12);
                System.Action refreshMap = null;
                if (_ctrl.World != null)
                {
                    var holder = Ui.Size(Ui.FlatPanel(columns, "CompetitionStreetFrame", Ui.FlatBand),
                        mapWidth + mapPadding * 2, bodyHeight).rectTransform;
                    refreshMap = BuildCompetitionMap(holder, place, agency != null ? S.CurrentPlace : null, mapWidth, mapHeight, mapPadding);
                }
                var panel = Ui.Size(AgencyPropertyCard(columns, "ShopCompetitionDetails"), 0, bodyHeight, 1);
                var estimate = Ui.FlatPanel(panel, "CompetitionEstimate", Ui.FlatBand).rectTransform;
                Ui.VList(estimate, 7, 12);
                var summary = Para(estimate, "", 19, Ui.Good);
                summary.name = "ShopCompetitionSummary";
                summary.fontStyle = FontStyle.Bold;
                if (agency != null) BuildAgencyShopFacts(panel, place);
                var competitors = PhoneFlexibleScroll(panel, "CompetitionPeerList");
                var peers = Para(competitors, "", 17, Ui.Dim);

                if (!S.IsMyShop(place) && !S.IsPendingShop(place))
                {
                    var row = Ui.Row(estimate, 40, 8);
                    Ui.Size(AgencyFitText(Ui.Label(row, GameText.Translate("试算店型"), 17), 14), 158, 40);
                    string[] kinds = RetailShopTypes.All;
                    var choice = Ui.Size(Ui.Choice(row, kinds.Select(kind => GameText.Translate(RetailShopTypes.Name(kind))),
                        System.Array.IndexOf(kinds, CompetitionPreviewKind(place)), index =>
                        {
                            _competitionPreviewKind = kinds[index];
                            previewChanged = true;
                            RefreshEstimate();
                        }, bg: Ui.ButtonBg, fitOptions: true), 0, 40, 1);
                    choice.name = "CompetitionShopType";
                    AgencyFitText(choice.captionText, 14);
                }

                var help = Ui.Row(panel, 38, 8);
                AddHelp("商圈规则", "橙圈半径40米，每店统计自己圈内的同类自营店，含本店共N家时客流保留1/N。不同店型、空铺、待交付店不计入；临时关门仍计入，退租或转型后重算。整日预估会随营业时间、知名度、品牌口碑、街道人流和同类店数量变化。");
                if (agency != null) AddHelp("租赁与客流说明", AgencyShopHelp(place));
                RefreshEstimate();

                void AddHelp(string label, string text)
                {
                    var button = Ui.Size(Ui.Button(help, GameText.Translate(label), () => OpenHelp(label, text), 16, Ui.ButtonSecondary), 0, 38, 1);
                    AgencyFitText(button.GetComponentInChildren<Text>(), 14);
                }

                void RefreshEstimate()
                {
                    string kind = CompetitionPreviewKind(place);
                    summary.text = CompetitionSummary(place, kind);
                    var others = S.NearbyCompetingShops(place, kind);
                    peers.text = others.Count == 0 ? GameText.Translate("圈内暂无其他同类自营店。")
                        : GameText.Format("圈内同类店：{0}", string.Join(GameText.Translate("、"), others.Select(shop => S.ShopTitle(shop, GameText.Render))));
                    refreshMap?.Invoke();
                }
            }, onClosed: () => { if (previewChanged) agency?.RequestRebuild(); }, scrollContent: false);
        }

        private System.Action BuildCompetitionMap(Transform parent, Place place, Place agency, int width, int height, int padding)
        {
            var raw = Ui.Rect(parent, "CompetitionStreetViewport");
            AgencyAt(raw, padding, padding, width, height);
            raw.gameObject.AddComponent<RawImage>();
            raw.gameObject.AddComponent<RectMask2D>();
            var view = raw.gameObject.AddComponent<AgencyStreetMap>();
            var center = S.DoorOf(place);
            double range = S.ShopCompetitionRadiusWorld * 1.6;
            var units = S.City.Places.Where(p =>
            {
                if (agency != null && !S.AgencyServes(agency, p)) return false;
                var door = S.DoorOf(p);
                return System.Math.Abs(door.X - center.X) <= range && System.Math.Abs(door.Y - center.Y) <= range;
            }).ToArray();
            view.Initialize(_ctrl, new AgencyStreetMap.ViewState(), units, width, height);
            view.FrameArea(new Vector3((float)center.X, .2f, (float)center.Y), (float)S.ShopCompetitionRadiusWorld);
            var overlay = Ui.Rect(raw, "CompetitionAnnotations").Fill();
            view.Changed = () =>
            {
                Ui.Clear(overlay);
                AddCompetitionRing(overlay, view, place);
                AddCompetitionMarkers(overlay, view, place);
            };
            return view.Changed;
        }

        private void AddCompetitionMarkers(RectTransform overlay, AgencyStreetMap view, Place place)
        {
            var occupied = new List<Rect>();
            var competitors = new HashSet<string>(S.NearbyCompetingShops(place, CompetitionPreviewKind(place)).Select(s => s.Place.Id));
            void Mark(Place target, string name, string kind, bool selected)
            {
                if (!view.ShowsPlace(target.Id)) return;
                if (!_ctrl.World.Places.TryGetValue(target.Id, out var building)) return;
                var bounds = AgencyStreetMap.BuildingBounds(building);
                var point = view.Project(new Vector3(bounds.center.x, bounds.max.y + 1, bounds.center.z));
                if (point.x < 0 || point.y < 0 || point.x > view.Width || point.y > view.Height) return;
                bool competing = competitors.Contains(target.Id);
                var color = selected ? Ui.Accent : competing ? Ui.Warn : Ui.Dim;
                if (selected || competing)
                {
                    var glow = Ui.Rect(overlay, "CompetitionShop_" + target.Id); AgencyAt(glow, 0, 0, view.Width, view.Height);
                    glow.SetAsFirstSibling();
                    glow.gameObject.AddComponent<CanvasRenderer>();
                    glow.gameObject.AddComponent<AgencyBuildingGlow>().Initialize(AgencyStreetMap.Corners(bounds).Select(view.Project).ToArray(), color, selected);
                }
                Rect box = AgencyNameBox(point, 210, occupied, view.Width, view.Height, 44); occupied.Add(box);
                var panel = AgencyBlock(overlay, "CompetitionName_" + target.Id, selected ? Ui.Accent : new Color(.08f,.16f,.14f,.95f), box.x, box.y, box.width, box.height);
                var label = Ui.Label(panel.transform, name + "\n" + GameText.Translate(RetailShopTypes.Name(kind))
                    + (competing ? " · " + GameText.Translate("参与分流") : ""), 14, TextAnchor.MiddleCenter, selected ? AgencyInk : Color.white);
                label.rectTransform.Fill(2); label.raycastTarget = false;
            }
            Mark(place, GameText.Translate(S.IsMyShop(place) ? "本店" : "拟开店铺"), CompetitionPreviewKind(place), true);
            foreach (var shop in S.MyShops) if (shop.Place != place) Mark(shop.Place, S.ShopTitle(shop,GameText.Render), shop.RetailKind, false);
        }
    }
}
