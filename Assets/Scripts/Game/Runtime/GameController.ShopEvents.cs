using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game
{
    public sealed partial class GameController
    {
        private GameObject _eventCatView, _eventCatBowl;
        private PetCompanionMotion _eventCatMotion;
        private readonly Dictionary<string, GameObject> _eventSampleViews = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, GameObject> _flyerPromoters = new Dictionary<string, GameObject>();
        private readonly HashSet<string> _visibleFlyerPromoters = new HashSet<string>();
        private readonly List<string> _retiredFlyerPromoters = new List<string>();

        private void SyncShopEventViews()
        {
            if (Session == null || World == null) return;
            SyncFlyerPromoters();
            Transform Parent(string shopId) => InInterior && Session.CurrentPlace?.Id == shopId ? Interior.Root
                : World.Places.TryGetValue(shopId, out PlaceVisual place) ? place.Root.transform : null;
            SyncShopCatView();
            var samples = Session.ShopEventTasks.Where(t => t.Kind == "sample" && t.Status != "在途").ToArray();
            foreach (string id in _eventSampleViews.Keys.Where(id => !samples.Any(t => t.Id == id)).ToArray())
            { if (_eventSampleViews[id] != null) Kill.It(_eventSampleViews[id]); _eventSampleViews.Remove(id); }
            foreach (var sample in samples)
            {
                var parent = Parent(sample.ShopId); if (parent == null) continue;
                if (!_eventSampleViews.TryGetValue(sample.Id, out GameObject box) || box == null)
                {
                    box = new GameObject("BorrowedSupplierSample"); _eventSampleViews[sample.Id] = box;
                    Prims.Box(box.transform, "SampleBox", new Vector3(0, .3f, 0), new Vector3(.8f, .6f, .45f), Mats.Lit(ArtDirection.Blue));
                    Prims.Box(box.transform, "SampleGpu", new Vector3(0, .65f, 0), new Vector3(.65f, .08f, .3f), Mats.Lit(ArtDirection.Sage));
                    Prims.SignText(box.transform, "试用样品 · 非卖品", new Vector3(0, 1.1f, -.25f), 1.8f, .28f, ArtDirection.Cream);
                }
                box.transform.SetParent(parent, false);
                box.transform.localPosition = InInterior && Session.CurrentPlace?.Id == sample.ShopId ? new Vector3(Interior.Width - 1, 0, 1.2f) : new Vector3(-1.5f, 0, -1);
            }
        }

        private void SyncShopCatView()
        {
            var cat = Session.EventCat;
            if (cat == null || !World.Places.TryGetValue(cat.ShopId, out var shop))
            {
                if (_eventCatView != null) Kill.It(_eventCatView);
                _eventCatView = null;
                return;
            }

            var parent = shop.Root.transform;
            var door = shop.Place.ExplicitEntrance ? shop.Entrance : StreetWorldBuilder.ToWorld(Session.DoorOf(shop.Place));
            var position = door + parent.right * 1.25f - parent.forward * .65f;
            long now = Session.Clock.Now.TotalMinutes;
            bool walkingAway = cat.Response == ShopCatResponse.GuideAway;
            if (walkingAway)
            {
                double elapsed = now - cat.RespondedAt + Session.Time.FractionalMinute;
                float progress = Mathf.Clamp01((float)(elapsed / (cat.Until - cat.RespondedAt)));
                position += parent.right * (3.2f * progress) - parent.forward * (.35f * progress);
            }
            position.y = Mathf.Max(door.y, World.StreetHeightAt(position.x, position.z)) + .025f;

            if (_eventCatView == null)
            {
                _eventCatView = PetSceneModels.BuildAnimal(parent, false, ArtDirection.Hex("B38557"), true, out var head, out var tail, out var legs);
                _eventCatView.name = "TemporaryShopCat";
                _eventCatMotion = _eventCatView.AddComponent<PetCompanionMotion>();
                _eventCatMotion.Bind(false, head, tail, legs);
                var root = _eventCatView.transform;
                root.rotation = Quaternion.LookRotation(-parent.forward);
                _eventCatBowl = Prims.Shape(PrimitiveType.Cylinder, root, "WaterBowl", new Vector3(0, .038f, .45f),
                    new Vector3(.23f, .055f, .23f), Mats.Lit(ArtDirection.Blue));
            }
            if (_eventCatView.transform.parent != parent)
            {
                _eventCatView.transform.SetParent(parent, false);
                _eventCatMotion.ResetTravel();
            }
            _eventCatView.transform.position = position;
            _eventCatBowl.SetActive(cat.Water);
            _eventCatMotion.Playing = Session.Time.IsRunning;
            _eventCatMotion.Drinking = cat.Response == ShopCatResponse.Water && now - cat.RespondedAt < 15;
        }

        private bool TryGetShopCatInteract(out Vector3 world)
        {
            world = default;
            if (InRoom || Session.CurrentPlace != null || Session.Trip != null || !Session.ShopCatAwaitingChoice
                || _eventCatView == null || !_eventCatView.activeInHierarchy) return false;
            Vector3 position = _eventCatView.transform.position;
            Vector3 offset = StreetWorldBuilder.ToWorld(Session.PlayerPosition) - position;
            offset.y = 0;
            if (offset.sqrMagnitude > 1.6f * 1.6f) return false;
            world = position + Vector3.up * .85f;
            return true;
        }

        private void SyncFlyerPromoters()
        {
            _visibleFlyerPromoters.Clear();
            foreach (var shop in Session.FlyerPromoterShops())
            {
                if (!TryFlyerPromoterSpot(shop, out var parent, out var position, out var rotation)) continue;
                if (!_visibleFlyerPromoters.Add(shop.Id)) continue;
                if (!_flyerPromoters.TryGetValue(shop.Id, out var promoter) || promoter == null)
                {
                    promoter = Prims.Figure(parent, "FlyerPromoter", ArtDirection.Hex("50807A"), ArtDirection.Cream, 1.06f);
                    promoter.GetComponent<FigureMotion>().EquipFlyers();
                    _flyerPromoters[shop.Id] = promoter;
                }
                if (promoter.transform.parent != parent)
                {
                    promoter.transform.SetParent(parent, false);
                    promoter.GetComponent<FigureMotion>().ResetMotion();
                }
                promoter.transform.SetPositionAndRotation(position, rotation);
            }

            _retiredFlyerPromoters.Clear();
            foreach (var pair in _flyerPromoters)
            {
                if (_visibleFlyerPromoters.Contains(pair.Key)) continue;
                Kill.It(pair.Value);
                _retiredFlyerPromoters.Add(pair.Key);
            }
            foreach (string id in _retiredFlyerPromoters) _flyerPromoters.Remove(id);
        }

        private bool TryFlyerPromoterSpot(Place shop, out Transform parent, out Vector3 position, out Quaternion rotation)
        {
            parent = null;
            position = default;
            rotation = Quaternion.identity;
            if (InRoom)
            {
                if (!InInterior || Session.CurrentPlace != shop) return false;
                parent = Interior.Root;
                position = Interior.FlyerPromoterWorld;
                rotation = Quaternion.LookRotation(Vector3.back + Vector3.left * .45f);
                return true;
            }

            if (!World.Places.TryGetValue(shop.Id, out var view)) return false;
            parent = view.Root.transform;
            var door = shop.ExplicitEntrance ? view.Entrance : StreetWorldBuilder.ToWorld(Session.DoorOf(shop));
            var offset = ShopInteriorView.FlyerPromoterDoorOffset;
            position = door + parent.right * offset.x + parent.forward * offset.y;
            position.y = Mathf.Max(view.Entrance.y, World.StreetHeightAt(position.x, position.z))
                + (shop.ExplicitEntrance ? .035f : .12f);
            rotation = Quaternion.LookRotation(-parent.forward - parent.right * .45f);
            return true;
        }
    }
}
