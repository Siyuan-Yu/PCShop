using System;
using System.Linq;
using System.Collections.Generic;
using PCShopSell.Core.World;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    /// <summary>A separate, inspectable camera on the real street. It never controls the player camera or travel.</summary>
    [ExecuteAlways]
    public sealed class AgencyStreetMap : MonoBehaviour, IPointerDownHandler, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public sealed class ViewState { public float Zoom = 1; public Vector2 Offset; }
        public readonly struct PedestrianBand
        {
            public readonly Vector2 From, To;
            public readonly float Height, Width;
            public readonly int Level;
            public PedestrianBand(Vector2 from,Vector2 to,float height,float width,int level)
            { From=from; To=to; Height=height; Width=width; Level=level; }
        }

        public static readonly Color RentalAvailable = new Color32(22, 110, 94, 255);
        public static readonly Color RentalUpcoming = new Color32(156, 77, 30, 255);
        private static readonly Color[] PedestrianBandColors =
        {
            new Color32(174,234,244,255), new Color32(80,179,201,255), new Color32(16,106,132,255)
        };
        public static Color PedestrianBandColor(int level) => PedestrianBandColors[level];

        private GameObject _rentalGlow;
        private GameObject _pedestrianOverlay;
        private readonly List<Mesh> _pedestrianMeshes = new List<Mesh>();
        private Camera _camera;
        private RenderTexture _texture;
        private Material _mapGrade;
        private static readonly int SoftLuma = Shader.PropertyToID("_MapSoftLuma");
        private GameController _game;
        private RectTransform _rect;
        private readonly Dictionary<PlaceVisual, Bounds> _buildingBounds = new Dictionary<PlaceVisual, Bounds>();
        private int _renderFrame = -1;
        private bool _notifyAfterRender;
        private ViewState _state;
        private Vector3 _overview;
        private float _overviewSize;
        private const float DefaultCameraDistance = 240f;
        private const float DefaultFarClip = 600f;
        private const float FullDistrictPanZoom = 2f;
        private float _cameraDistance = DefaultCameraDistance;
        private Bounds _cityBounds;
        private Vector2[] _districtOutline;
        private bool _assetOverview;
        private bool _navigator;
        private bool _wholeCity;
        private readonly Bounds?[] _navigationBounds = new Bounds?[4];
        private MapFogAnimator _mapFog;
        private bool _agencyOverview;
        private readonly Dictionary<PlaceVisual, Bounds> _localFootprints = new();
        private float MaxZoom => _navigator ? Mathf.Max(1f, _overviewSize / 10f) : 8f;
        private HashSet<string> _placeIds;
        private HashSet<string> _selectableIds;
        private bool _dragged, _dragging, _pointerInside, _hoverDirty;
        private Camera _eventCamera;
        private Vector2 _lastHoverPosition;
        internal Func<Vector2, string> NavigatorLabelAt;
        internal Func<string, bool> NavigatorCanSelect;
        internal Action<string> NavigatorHovered;
        internal float VisibleHalfHeight => _camera.orthographicSize;
        private Vector2 _previousPointer;
        public Action Changed;
        public Action<string> Selected;
        public float Width { get; private set; }
        public float Height { get; private set; }
        public float Zoom => _state.Zoom;
        public bool CanSelect(string id)=>id!=null&&_selectableIds!=null&&_selectableIds.Contains(id);
        internal bool ShowsPlace(string id) => id != null && _placeIds != null && _placeIds.Contains(id);
        public static Place[] DistrictPlaces(GameSession session,Place agency)=>session.City.Places
            .Where(p=>session.AgencyServes(agency,p)).OrderBy(p=>session.City.ViewPosition(p.NodeId).X).ToArray();

        public void FrameArea(Vector3 center, float radius)
        {
            _overview = center;
            _overviewSize = radius * 1.15f;
            _cityBounds = new Bounds(center, new Vector3(radius * 3, 20, radius * 3));
            _districtOutline = null;
            _cameraDistance = DefaultCameraDistance;
            _camera.farClipPlane = DefaultFarClip;
            _state.Zoom = 1; _state.Offset = Vector2.zero;
            RequestMapRender();
        }

        public void Initialize(GameController game, ViewState state, Place[] units, float width, float height,
            bool residential = false,IReadOnlyList<PedestrianBand> pedestrianBands = null, bool assetOverview = false,
            int navigationDistrict = -1, bool agencyOverview = false, bool wholeCity = false, int revealFogTier = -1)
        {
            _game = game; _state = state; _rect = (RectTransform)transform; _assetOverview = assetOverview;
            _wholeCity = wholeCity; _navigator = navigationDistrict >= 0 || wholeCity;
            _agencyOverview = agencyOverview;
            bool flatOverview = _navigator || _agencyOverview;
            Width = width; Height = height;
            _camera = new GameObject("AgencyStreetCamera").AddComponent<Camera>();
            _camera.enabled = false;
            _camera.orthographic = true;
            _camera.nearClipPlane = .3f; _camera.farClipPlane = DefaultFarClip;
            _camera.aspect = width / height;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color32(159, 179, 156, 255);
            _camera.allowHDR = false;
            // Property markers are drawn by the map UI. Keep the street's translucent effects out of the render texture.
            _camera.cullingMask &= ~(1 << ShopBeacon.StreetPropertyEffectLayer);
            _camera.cullingMask &= ~MapFogAnimator.LayerMask;
            var extra = _camera.GetUniversalAdditionalCameraData();
            extra.renderPostProcessing = false;
            extra.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            _camera.transform.rotation = flatOverview ? Quaternion.Euler(52, 161, 0)
                : assetOverview ? Quaternion.Euler(68, 5, 0) : Quaternion.Euler(60, 45, 0);
            _placeIds = new HashSet<string>(units.Select(p => p.Id));
            var listings = _agencyOverview && !residential
                ? _game.Session.Listings.Select(listing => listing.PlaceId).ToHashSet() : null;
            _selectableIds = new HashSet<string>(units.Where(p => _navigator ? _game.Session.DistrictRoadOpen(_game.Session.DistrictTierOf(p))
                : assetOverview || (residential ? p.Kind == PlaceKind.Home
                : _agencyOverview ? IsCommercialFramePlace(p) || _game.Session.IsPendingShop(p) || listings.Contains(p.Id)
                : CanSelectCommercial(p))).Select(p => p.Id));
            if (_navigator || assetOverview) CollectNavigationBounds(_navigator);
            if (_wholeCity) FrameWholeCity();
            else if (_navigator) FrameNavigationDistrict(navigationDistrict);
            else if (assetOverview) FrameWholeCity();
            else FrameDistrict(units);
            if (game.Session.City.IsLakeCity && (_navigator || assetOverview))
            {
                var world = game.World;
                var user = world.StreetPosition(game.Session.PlayerPosition);
                _mapFog = new MapFogAnimator(world.Root.transform, _camera, _navigationBounds,
                    game.Session.DistrictAccessTier, revealFogTier, user, () => RequestMapRender(notify: false));
                _camera.cullingMask |= MapFogAnimator.LayerMask;
            }
            float scale = flatOverview ? Mathf.Clamp(GetComponentInParent<Canvas>().rootCanvas.scaleFactor, 1.5f, 2f) : 1f;
            scale = Mathf.Min(scale, Mathf.Min(SystemInfo.maxTextureSize > 0 ? SystemInfo.maxTextureSize : 4096, 4096) / Mathf.Max(width,height));
            if (flatOverview)
            {
                var shader = Resources.Load<Shader>("Shaders/MapGrade");
                if (shader != null && shader.isSupported) _mapGrade = new Material(shader);
            }
            _texture = new RenderTexture(Mathf.Max(1,Mathf.RoundToInt(width*scale)), Mathf.Max(1,Mathf.RoundToInt(height*scale)),
                _mapGrade == null ? 24 : 0)
            { name = "AgencyStreetOverview", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            _camera.targetTexture = _texture;
            GetComponent<RawImage>().texture = _texture;
            if (pedestrianBands?.Count>0 && SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
                BuildPedestrianOverlay(pedestrianBands);
            RequestMapRender(notify: false);
        }

        private void CollectNavigationBounds(bool keepFootprints)
        {
            foreach (var p in _game.Session.City.PublicPlaces)
            {
                if (p.IsElectronicsCounter) continue;
                Bounds world;
                if (_game.World.Places.TryGetValue(p.Id, out var visual))
                {
                    var local = MainBuildingBounds(visual);
                    var corners = Corners(local).Select(visual.Root.transform.TransformPoint).ToArray();
                    world = new Bounds(corners[0], Vector3.zero);
                    foreach (var corner in corners) world.Encapsulate(corner);
                    _buildingBounds[visual] = world;
                }
                else
                {
                    var door = _game.World.NodeWorld(p.NodeId) + new Vector3((float)p.EntranceX, 0, (float)p.EntranceY);
                    world = new Bounds(door + Vector3.up * 3, new Vector3(Mathf.Max(6, (float)p.Width), 6, Mathf.Max(6, (float)p.Depth)));
                }
                int tier = _game.Session.DistrictTierOf(p);
                if (_navigationBounds[tier] is Bounds area) { area.Encapsulate(world); _navigationBounds[tier] = area; }
                else _navigationBounds[tier] = world;
            }
            for (int i = 0; i < 4; i++)
                if (_navigationBounds[i] is Bounds area)
                {
                    area.Expand(new Vector3(48, 0, 48));
                    _navigationBounds[i] = area;
                }
            if (!keepFootprints) _localFootprints.Clear();
        }

        internal Bounds? DistrictWorldBounds(int tier) => _navigationBounds[tier];

        private void FrameNavigationDistrict(int district)
        {
            if (DistrictWorldBounds(district) is not Bounds area) { FrameWholeCity(); return; }
            _cityBounds = area;
            var projected = ProjectedBuildingBounds(new[] { area }, _camera.transform.rotation);
            var center = _camera.transform.rotation * projected.center;
            var forward = _camera.transform.forward;
            _overview = center - forward * (center.y / forward.y);
            _overviewSize = Mathf.Max(16, Mathf.Max(projected.extents.x / _camera.aspect, projected.extents.y) * 1.06f);
            _cameraDistance = Mathf.Max(135, projected.extents.z + 135);
            _camera.farClipPlane = _cityBounds.size.magnitude + _cameraDistance + 100;
        }

        internal void ShowFogDissolve(int tier, float elapsed)
        {
            _mapFog?.Dissolve(tier, elapsed);
            if (elapsed <= .83f || _revealFraming)
            {
                var full = _game.World.CityBounds;
                var target = _overview;
                float progress = Mathf.Clamp01(elapsed / .8f);
                progress *= 2f - progress;
                var bounds = ProjectedBuildingBounds(new[] { new Bounds(full.center, new Vector3(full.size.x, 0, full.size.z)) },
                    _camera.transform.rotation);
                float fullSize = Mathf.Max(bounds.extents.y, bounds.extents.x / _camera.aspect) * 1.08f;
                _state.Zoom = _overviewSize / Mathf.Lerp(fullSize, _overviewSize, progress);
                _state.Offset = Vector2.Lerp(new Vector2(full.center.x - target.x, full.center.z - target.z), Vector2.zero, progress);
                _revealFraming = progress < 1;
                _revealDistance = Mathf.Lerp(Mathf.Max(DefaultCameraDistance, fullSize * 2.2f), _cameraDistance, progress);
                if (_revealFraming)
                    _camera.farClipPlane = _revealDistance + Mathf.Max(DefaultFarClip, full.size.magnitude);
                else RestoreDistrictFarClip();
                RequestMapRender();
            }
        }

        private bool _revealFraming;
        private float _revealDistance;

        private void RestoreDistrictFarClip() => _camera.farClipPlane = _cityBounds.size.magnitude + _cameraDistance + 100;

        internal void FinishFogDissolve(int tier)
        {
            _revealFraming = false;
            RestoreDistrictFarClip();
            _mapFog?.Dissolve(tier, 3.2f);
            ResetView();
        }

        internal void CenterNavigator(Vector3 point, float halfHeight)
        {
            _state.Zoom = Mathf.Clamp(_overviewSize / halfHeight, 1, MaxZoom);
            var forward = _camera.transform.forward;
            var target = point - forward * ((point.y - _overview.y) / forward.y);
            _state.Offset = new Vector2(target.x - _overview.x, target.z - _overview.z);
            RequestMapRender();
        }

        internal void FrameNavigatorRoute(IEnumerable<Vector3> points)
        {
            var rotation = _camera.transform.rotation;
            var inverse = Quaternion.Inverse(rotation);
            var frame = new Bounds();
            bool first = true, fits = true;
            foreach (var point in points)
            {
                if (first) { frame = new Bounds(inverse * point, Vector3.zero); first = false; }
                else frame.Encapsulate(inverse * point);
                var uv = _camera.WorldToViewportPoint(point);
                fits &= uv.x > .06f && uv.x < .94f && uv.y > .1f && uv.y < .9f;
            }
            if (first || fits) return;
            float size = Mathf.Max(VisibleHalfHeight, frame.extents.y / .8f, frame.extents.x / (_camera.aspect * .88f));
            CenterNavigator(rotation * frame.center, size);
        }

        internal Bounds MapFootprint(PlaceVisual visual) => _localFootprints[visual];

        private static bool CanSelectCommercial(Place place) => place.Kind != PlaceKind.Home && !place.IsElectronicsCounter;

        private bool IsCommercialFramePlace(Place place) => IsDistrictOverviewPlace(place)
            || (place.Kind == PlaceKind.Shop && (_game.Session.IsMyShop(place)
                || _game.Session.VentureAt(place.Id) != null || _game.Session.PropertyAt(place.Id) != null));

        private void FrameWholeCity()
        {
            _districtOutline = null;
            _cityBounds = _navigator ? StreetWorldBuilder.BoundsOf(_game.Session.City) : _game.World.CityBounds;
            var footprint = new Bounds(new Vector3(_cityBounds.center.x, 0, _cityBounds.center.z),
                new Vector3(_cityBounds.size.x, 0, _cityBounds.size.z));
            var projected = ProjectedBuildingBounds(new[] { footprint }, _camera.transform.rotation);
            _overview = footprint.center;
            _overviewSize = Mathf.Max(projected.extents.y, projected.extents.x / _camera.aspect) * 1.08f;
            _cameraDistance = Mathf.Max(DefaultCameraDistance, _overviewSize * 2.2f);
            _camera.farClipPlane = _cameraDistance + Mathf.Max(DefaultFarClip, footprint.size.magnitude);
        }

        public void FrameAssetRegion(LayoutAgencyDistrictData district, bool reset = true)
        {
            if (district == null) FrameWholeCity();
            else
            {
                FrameDistrict(_game.Session.City.PublicPlaces.Where(place => district.streets.Contains(place.StreetId)).ToArray());
                _districtOutline = null;
                _cityBounds = _game.World.CityBounds;
            }
            if (reset) ResetView();
            else RequestMapRender();
        }

        private void FrameDistrict(Place[] units)
        {
            var points = new List<Vector3>();
            foreach (var unit in units)
            {
                // 房源和日常街面界定片区。独立会展设施、赛道等专用场地不拉大片区。
                bool isDistrictFrontage = unit.Kind == PlaceKind.Home || unit.Kind == PlaceKind.Agency
                    || unit.Kind == PlaceKind.Wholesaler || unit.Kind == PlaceKind.Station
                    || (unit.Kind == PlaceKind.Shop && unit.Business != "venue_expo");
                if (!_game.World.Places.TryGetValue(unit.Id, out var visual)) continue;
                var local = _agencyOverview ? MainBuildingBounds(visual) : default;
                if (!isDistrictFrontage && !IsCommercialFramePlace(unit)) continue;
                if (_agencyOverview)
                    points.AddRange(Corners(local).Select(visual.Root.transform.TransformPoint));
                else points.AddRange(Corners(BoundsOf(visual)));
                points.Add(visual.Entrance);
            }
            if (points.Count == 0) points.AddRange(Corners(new Bounds(Vector3.zero, new Vector3(40, 20, 40))));
            _districtOutline = ConvexOutline(points.Select(point => new Vector2(point.x, point.z)).ToList());

            var rotation = _camera.transform.rotation;
            var inverse = Quaternion.Inverse(rotation);
            var projected = new Bounds(inverse * points[0], Vector3.zero);
            foreach (var point in points) projected.Encapsulate(inverse * point);
            var center = rotation * projected.center;
            var forward = _camera.transform.forward;
            var groundCenter = center - forward * (center.y / forward.y);
            var overviewCenter = ClampToOutline(new Vector2(groundCenter.x, groundCenter.z), _districtOutline);
            _overview = new Vector3(overviewCenter.x, 0, overviewCenter.y);
            var projectedCenter = Quaternion.Inverse(rotation) * _overview;
            float halfWidth = projected.extents.x + Mathf.Abs(projected.center.x - projectedCenter.x);
            float halfHeight = projected.extents.y + Mathf.Abs(projected.center.y - projectedCenter.y);
            _overviewSize = Mathf.Max(12, Mathf.Max(halfHeight, halfWidth / _camera.aspect) * 1.12f + 2);

            float minDepth = projected.min.z;
            float maxDepth = projected.max.z;
            foreach (var point in _districtOutline)
            {
                float depth = forward.x * point.x + forward.z * point.y;
                minDepth = Mathf.Min(minDepth, depth);
                maxDepth = Mathf.Max(maxDepth, depth);
            }
            float depthSpan = maxDepth - minDepth;
            _cameraDistance = Mathf.Max(DefaultCameraDistance, depthSpan + 16);
            _camera.farClipPlane = Mathf.Max(DefaultFarClip, _cameraDistance + depthSpan + 16);
        }

        private void BuildPedestrianOverlay(IReadOnlyList<PedestrianBand> bands)
        {
            _pedestrianOverlay = new GameObject("AgencyPedestrianOverlay");
            _pedestrianOverlay.SetActive(false);
            var roadIndex = new RoadSurfaceGeometry.Index();
            var vertices = new[] { new List<Vector3>(), new List<Vector3>(), new List<Vector3>() };
            var indices = new[] { new List<int>(), new List<int>(), new List<int>() };
            // Use the same ownership order as the road mesh so intersections have one fill.
            foreach (var band in bands.OrderByDescending(b => b.Height).ThenByDescending(b => (b.To - b.From).sqrMagnitude))
            {
                var road = RoadSurfaceGeometry.Road(band.From, band.To, band.Width);
                var parts = roadIndex.Cut(new List<Vector2[]> { road }, road);
                roadIndex.Add(road);
                var points = vertices[band.Level];
                var triangles = indices[band.Level];
                foreach (var part in parts)
                {
                    int first = points.Count;
                    foreach (var point in part) points.Add(new Vector3(point.x, band.Height, point.y));
                    for (int i = 1; i < part.Length - 1; i++)
                    {
                        triangles.Add(first);
                        triangles.Add(first + i + 1);
                        triangles.Add(first + i);
                    }
                }
            }
            BuildBandMesh("StreetFlowLow", 0);
            BuildBandMesh("StreetFlowMedium", 1);
            BuildBandMesh("StreetFlowHigh", 2);

            void BuildBandMesh(string name,int level)
            {
                if (vertices[level].Count==0) return;
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(vertices[level]);
                mesh.SetTriangles(indices[level],0);
                _pedestrianMeshes.Add(mesh);
                var go = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(_pedestrianOverlay.transform,false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = Mats.Unlit(PedestrianBandColor(level));
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        public static Bounds BuildingBounds(PlaceVisual place)
        {
            return place.BuildingBounds();
        }

        public static Bounds ProjectedBuildingBounds(IEnumerable<Bounds> buildings, Quaternion cameraRotation)
        {
            var inverse = Quaternion.Inverse(cameraRotation);
            bool found = false; var result = new Bounds();
            foreach (var building in buildings)
            foreach (var corner in Corners(building))
            {
                var point = inverse * corner;
                if (!found) { result = new Bounds(point, Vector3.zero); found = true; }
                else result.Encapsulate(point);
            }
            return result;
        }

        public static bool IsDistrictOverviewPlace(Place place) => place.Kind == PlaceKind.Agency
            || GameSession.IsCommercialPremises(place);

        public static Vector3[] Corners(Bounds b) => new[]
        {
            new Vector3(b.min.x,b.min.y,b.min.z), new Vector3(b.max.x,b.min.y,b.min.z),
            new Vector3(b.max.x,b.min.y,b.max.z), new Vector3(b.min.x,b.min.y,b.max.z),
            new Vector3(b.min.x,b.max.y,b.min.z), new Vector3(b.max.x,b.max.y,b.min.z),
            new Vector3(b.max.x,b.max.y,b.max.z), new Vector3(b.min.x,b.max.y,b.max.z)
        };

        private void ApplyCamera()
        {
            float halfHeight = _overviewSize / _state.Zoom;
            var cameraTransform = _camera.transform;
            var center = new Vector2(_overview.x, _overview.z);
            var target = center + _state.Offset;
            if (_districtOutline != null)
            {
                // 让全景留在片区中央，放大后逐步开放到完整的片区边界。
                float pan = Mathf.InverseLerp(1f, FullDistrictPanZoom, _state.Zoom);
                target = pan > 0 ? ClampToOutline(target, _districtOutline, center, pan) : center;
            }
            else if (!_revealFraming)
            {
                target.x = Mathf.Clamp(target.x, _cityBounds.min.x, _cityBounds.max.x);
                target.y = Mathf.Clamp(target.y, _cityBounds.min.z, _cityBounds.max.z);
            }
            _state.Offset = target - center;
            _camera.orthographicSize = halfHeight;
            float distance = _revealFraming ? _revealDistance : _cameraDistance;
            cameraTransform.position = new Vector3(target.x, _overview.y, target.y) - cameraTransform.forward * distance;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static Vector2[] ConvexOutline(List<Vector2> points)
        {
            var sorted = points.Distinct().OrderBy(p => p.x).ThenBy(p => p.y).ToArray();
            if (sorted.Length < 3) return sorted;
            var hull = new List<Vector2>();
            foreach (var p in sorted)
            {
                while (hull.Count >= 2 && Cross(hull[hull.Count - 1] - hull[hull.Count - 2], p - hull[hull.Count - 1]) <= 0)
                    hull.RemoveAt(hull.Count - 1);
                hull.Add(p);
            }
            int lowerCount = hull.Count;
            for (int i = sorted.Length - 2; i >= 0; i--)
            {
                var p = sorted[i];
                while (hull.Count > lowerCount && Cross(hull[hull.Count - 1] - hull[hull.Count - 2], p - hull[hull.Count - 1]) <= 0)
                    hull.RemoveAt(hull.Count - 1);
                hull.Add(p);
            }
            hull.RemoveAt(hull.Count - 1);
            return hull.ToArray();
        }

        private static Vector2 ClampToOutline(Vector2 target, Vector2[] outline, Vector2 center = default, float scale = 1f)
        {
            bool inside = outline.Length >= 3;
            var closest = Vector2.LerpUnclamped(center, outline[0], scale);
            float bestDistance = float.PositiveInfinity;
            for (int i = 0; i < outline.Length; i++)
            {
                var a = Vector2.LerpUnclamped(center, outline[i], scale);
                var b = Vector2.LerpUnclamped(center, outline[(i + 1) % outline.Length], scale);
                var edge = b - a;
                if (Cross(edge, target - a) < -.001f) inside = false;
                float t = edge.sqrMagnitude > .000001f ? Mathf.Clamp01(Vector2.Dot(target - a, edge) / edge.sqrMagnitude) : 0;
                var candidate = a + edge * t;
                float distance = (candidate - target).sqrMagnitude;
                if (distance < bestDistance) { closest = candidate; bestDistance = distance; }
            }
            return inside ? target : closest;
        }

        private void RequestMapRender(bool notify = true)
        {
            _hoverDirty = true;
            ApplyCamera();
            if (!Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) CaptureMap();
                if (notify) Changed?.Invoke();
                return;
            }
            if (_renderFrame < 0) _renderFrame = Time.frameCount + 1;
            _notifyAfterRender |= notify;
        }

        private void LateUpdate()
        {
            _mapFog?.Tick();
            if (_renderFrame >= 0 && Time.frameCount >= _renderFrame) RenderMap();
            if (!_navigator || !_pointerInside || _dragging || !Application.isPlaying || _camera == null) return;
            Vector2 screen = Input.mousePosition;
            if (!_hoverDirty && (screen - _lastHoverPosition).sqrMagnitude < 1f) return;
            _hoverDirty = false;
            _lastHoverPosition = screen;
            NavigatorHovered?.Invoke(PlaceAt(ViewportPoint(screen, _eventCamera)));
        }

        public void RenderMap()
        {
            _renderFrame = -1;
            bool notify = _notifyAfterRender;
            _notifyAfterRender = false;
            ApplyCamera();
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) CaptureMap();
            if (notify || !Application.isPlaying) Changed?.Invoke();
        }

        private void CaptureMap()
        {
            // Keep the map legible at night, without modifying the scene's lighting after the capture.
            bool fog = RenderSettings.fog;
            AmbientMode ambientMode = RenderSettings.ambientMode;
            Color ambient = RenderSettings.ambientLight;
            var canvases = _game.Ui.Canvases.Where(c => c != null && c.enabled).ToArray();
            var suns = FindObjectsOfType<Light>().Where(l => l.type == LightType.Directional).ToArray();
            var intensities = suns.Select(l => l.intensity).ToArray();
            var colors = suns.Select(l => l.color).ToArray();
            var rotations = suns.Select(l => l.transform.rotation).ToArray();
            bool worldWasActive = _game.World.Root.activeSelf;
            var patrol = _navigator || _agencyOverview ? _game.StreetPatrolActors?.GetComponentsInChildren<Renderer>() : null;
            var patrolHidden = patrol?.Select(renderer => renderer.forceRenderingOff).ToArray();
            var previousTarget = RenderTexture.active;
            RenderTexture capture = null;
            try
            {
                _game.World.Root.SetActive(true);
                _mapFog?.SetVisible(true);
                if (patrol != null)
                    foreach (var renderer in patrol) renderer.forceRenderingOff = true;
                if (_pedestrianOverlay != null) _pedestrianOverlay.SetActive(true);
                foreach (var c in canvases) c.enabled = false;
                if (_rentalGlow != null) _rentalGlow.SetActive(false);
                RenderSettings.fog = false;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = _assetOverview ? new Color(.39f, .45f, .49f) : new Color(.48f, .56f, .65f);
                foreach (var sun in suns)
                {
                    sun.intensity = _assetOverview ? 1.12f : 1.35f;
                    sun.color = new Color(1, .97f, .90f);
                    sun.transform.rotation = Quaternion.Euler(52, -32, 0);
                }
                if (_mapGrade == null) _camera.Render();
                else
                {
                    capture = RenderTexture.GetTemporary(_texture.width, _texture.height, 24, _texture.format);
                    capture.filterMode = FilterMode.Bilinear;
                    capture.wrapMode = TextureWrapMode.Clamp;
                    _camera.targetTexture = capture;
                    _camera.Render();
                    ApplyMapGrade(capture);
                }
            }
            finally
            {
                _camera.targetTexture = _texture;
                RenderTexture.active = previousTarget;
                if (capture != null) RenderTexture.ReleaseTemporary(capture);
                if (_pedestrianOverlay != null) _pedestrianOverlay.SetActive(false);
                if (_rentalGlow != null) _rentalGlow.SetActive(false);
                RenderSettings.fog = fog;
                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientLight = ambient;
                for (int i = 0; i < suns.Length; i++) { suns[i].intensity = intensities[i]; suns[i].color = colors[i]; suns[i].transform.rotation=rotations[i]; }
                foreach (var c in canvases) if (c != null) c.enabled = true;
                _game.World.Root.SetActive(worldWasActive);
                _mapFog?.SetVisible(false);
                if (patrol != null)
                    for (int i = 0; i < patrol.Length; i++) patrol[i].forceRenderingOff = patrolHidden[i];
            }
        }

        private void ApplyMapGrade(RenderTexture capture)
        {
            var descriptor = new RenderTextureDescriptor(Mathf.Max(1, capture.width / 2), Mathf.Max(1, capture.height / 2),
                RenderTextureFormat.ARGB32, 0) { sRGB = false };
            var horizontal = RenderTexture.GetTemporary(descriptor);
            var blurred = RenderTexture.GetTemporary(descriptor);
            var previousTarget = RenderTexture.active;
            bool previousSrgb = GL.sRGBWrite;
            try
            {
                horizontal.filterMode = blurred.filterMode = FilterMode.Bilinear;
                horizontal.wrapMode = blurred.wrapMode = TextureWrapMode.Clamp;
                GL.sRGBWrite = false;
                Graphics.Blit(capture, horizontal, _mapGrade, 0);
                Graphics.Blit(horizontal, blurred, _mapGrade, 1);
                _mapGrade.SetTexture(SoftLuma, blurred);
                GL.sRGBWrite = _texture.sRGB;
                Graphics.Blit(capture, _texture, _mapGrade, 2);
            }
            finally
            {
                _mapGrade.SetTexture(SoftLuma, null);
                RenderTexture.active = previousTarget;
                GL.sRGBWrite = previousSrgb;
                RenderTexture.ReleaseTemporary(horizontal);
                RenderTexture.ReleaseTemporary(blurred);
            }
        }

        internal Bounds MainBuildingBounds(PlaceVisual building)
        {
            if (_localFootprints.TryGetValue(building, out var cached)) return cached;
            var root = building.Root.transform;
            var exterior = building.Exterior != null ? building.Exterior.transform : root;
            var bounds = building.BuildingBounds(root);
            if (_agencyOverview && building.Place.Kind != PlaceKind.Home)
            {
                // The building collider marks the frontage. Crop ground, terraces and yard geometry outside that shell.
                var body = exterior.GetComponentsInChildren<BoxCollider>(true)
                    .Where(box => !box.isTrigger && box.size.y >= 2 && box.GetComponentInParent<PlaceMarker>(true)?.PlaceId == building.Place.Id)
                    .OrderByDescending(box => box.size.x * box.size.y * box.size.z).FirstOrDefault();
                if (body != null)
                {
                    var bodyBounds = new Bounds(root.InverseTransformPoint(body.transform.TransformPoint(body.center)), Vector3.zero);
                    foreach (var p in Corners(new Bounds(body.center, body.size)))
                        bodyBounds.Encapsulate(root.InverseTransformPoint(body.transform.TransformPoint(p)));
                    var rim = new Vector3(bodyBounds.size.x * .06f + .24f, 0, bodyBounds.size.z * .06f + .24f);
                    var min = Vector3.Max(bounds.min, bodyBounds.min - rim * .5f);
                    var max = Vector3.Min(bounds.max, bodyBounds.max + rim * .5f);
                    min.y = bodyBounds.min.y;
                    max.y = bounds.max.y;
                    if (max.x > min.x && max.y > min.y && max.z > min.z) bounds.SetMinMax(min, max);
                }
            }
            _localFootprints.Add(building, bounds);
            return bounds;
        }

        internal Vector2 ProjectRoof(PlaceVisual building)
        {
            var bounds = MainBuildingBounds(building);
            var roof = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            return Project(building.Root.transform.TransformPoint(roof));
        }

        internal Bounds BoundsOf(PlaceVisual building)
        {
            if (!_buildingBounds.TryGetValue(building, out var bounds))
            {
                bounds = BuildingBounds(building);
                _buildingBounds.Add(building, bounds);
            }
            return bounds;
        }

        public Vector2 Project(Vector3 world)
        {
            Vector3 v = _camera.WorldToViewportPoint(world);
            return new Vector2(v.x * Width, (1 - v.y) * Height);
        }

        public void ZoomBy(float factor)
        {
            float zoom = Mathf.Clamp(_state.Zoom * factor, 1, MaxZoom);
            if (Mathf.Approximately(_state.Zoom, zoom)) return;
            _state.Zoom = zoom;
            RequestMapRender();
        }
        public void ResetView() { _state.Zoom = 1; _state.Offset = Vector2.zero; RequestMapRender(); }
        internal bool EnsureVisible(Place place)
        {
            if (!ShowsPlace(place?.Id) || !_game.World.Places.TryGetValue(place.Id, out var visual)) return false;
            var point = ProjectRoof(visual);
            const float margin = 24;
            if (point.x >= margin && point.x <= Width - margin && point.y >= margin && point.y <= Height - margin)
                return false;
            var bounds = MainBuildingBounds(visual);
            var center = visual.Root.transform.TransformPoint(bounds.center);
            var forward = _camera.transform.forward;
            var ground = center - forward * ((center.y - _overview.y) / forward.y);
            if (_districtOutline != null && _state.Zoom < FullDistrictPanZoom)
                _state.Zoom = FullDistrictPanZoom;
            _state.Offset = new Vector2(ground.x - _overview.x, ground.z - _overview.z);
            RequestMapRender();
            return true;
        }

        public void Focus(Place p)
        {
            if (!ShowsPlace(p?.Id)) return;
            Vector3 at = _game.World.NodeWorld(p.NodeId);
            float size = 18;
            if (_game.World.Places.TryGetValue(p.Id, out var visual))
            {
                var bounds = _agencyOverview ? MainBuildingBounds(visual) : BoundsOf(visual);
                size = Mathf.Max(14, Mathf.Max(bounds.size.x, bounds.size.z) * 1.3f);
                if (_agencyOverview)
                {
                    var center = visual.Root.transform.TransformPoint(bounds.center);
                    var forward = _camera.transform.forward;
                    at = center - forward * ((center.y - _overview.y) / forward.y);
                }
                else at = visual.Entrance;
            }
            float minZoom = _districtOutline != null ? FullDistrictPanZoom : 1f;
            _state.Zoom = Mathf.Clamp(_overviewSize / size, minZoom, 8);
            _state.Offset = new Vector2(at.x - _overview.x, at.z - _overview.z);
            RequestMapRender();
        }

        private Vector2 ViewportPoint(Vector2 screen, Camera eventCamera)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, screen, eventCamera, out Vector2 local);
            return new Vector2((local.x - _rect.rect.xMin) / _rect.rect.width, (local.y - _rect.rect.yMin) / _rect.rect.height);
        }

        private Vector3 GroundPoint(Vector2 screen, Camera eventCamera)
        {
            Ray ray = _camera.ViewportPointToRay(ViewportPoint(screen, eventCamera));
            var plane = new Plane(Vector3.up, Vector3.zero);
            return plane.Raycast(ray, out float distance) ? ray.GetPoint(distance) : _overview;
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (_dragged || e.button != PointerEventData.InputButton.Left) return;
            string place = PlaceAt(ViewportPoint(e.position, e.pressEventCamera));
            if (place != null) Selected?.Invoke(place);
        }

        public string PlaceAt(Vector2 viewport)
        {
            if (_navigator || _agencyOverview)
            {
                var label = _navigator ? NavigatorLabelAt?.Invoke(viewport) : null;
                if (label != null) return label;
                // Rendered streets can be inactive while the player is indoors. Use each actual
                // building's local bounds, including individual homes in a batched residential mesh.
                var sight = _camera.ViewportPointToRay(viewport);
                float nearest = float.PositiveInfinity;
                string id = null;
                foreach (var pair in _localFootprints)
                {
                    var tr = pair.Key.Root.transform;
                    var local = new Ray(tr.InverseTransformPoint(sight.origin), tr.InverseTransformVector(sight.direction));
                    if (!pair.Value.IntersectRay(local, out float distance)) continue;
                    float worldDistance = Vector3.Distance(sight.origin,tr.TransformPoint(local.GetPoint(distance)));
                    if (worldDistance >= nearest) continue;
                    nearest = worldDistance;
                    id = pair.Key.Place.Id;
                }
                return CanSelect(id) && (!_navigator || NavigatorCanSelect?.Invoke(id) != false) ? id : null;
            }
            Physics.SyncTransforms();
            Ray ray = _camera.ViewportPointToRay(viewport);
            if (!Physics.Raycast(ray, out RaycastHit hit, _camera.farClipPlane)) return null;
            PlaceMarker marker = hit.collider.GetComponentInParent<PlaceMarker>();
            return marker != null && CanSelect(marker.PlaceId) ? marker.PlaceId : null;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            _pointerInside = _hoverDirty = true;
            _eventCamera = e.enterEventCamera;
        }

        public void OnPointerExit(PointerEventData e)
        {
            _pointerInside = false;
            NavigatorHovered?.Invoke(null);
        }

        public void OnBeginDrag(PointerEventData e) { _dragging = _dragged = true; _previousPointer = e.position; }
        public void OnDrag(PointerEventData e)
        {
            Vector3 delta = GroundPoint(_previousPointer, e.pressEventCamera) - GroundPoint(e.position, e.pressEventCamera);
            _state.Offset += new Vector2(delta.x, delta.z);
            _previousPointer = e.position;
            RequestMapRender();
        }
        public void OnEndDrag(PointerEventData e) { _dragging = false; _hoverDirty = true; }
        public void OnScroll(PointerEventData e) => ZoomBy(Mathf.Pow(1.18f, e.scrollDelta.y));
        public void OnPointerDown(PointerEventData e) => _dragged = false;

        private void OnDisable() => ReleasePreview();
        private void OnDestroy() => ReleasePreview();

        private void ReleasePreview()
        {
            _renderFrame = -1;
            _notifyAfterRender = false;
            _buildingBounds.Clear();
            _localFootprints.Clear();
            _mapFog?.Dispose();
            _mapFog = null;
            if (_pedestrianOverlay != null)
            {
                _pedestrianOverlay.SetActive(false);
                Kill.It(_pedestrianOverlay);
                _pedestrianOverlay = null;
            }
            foreach (var mesh in _pedestrianMeshes) Kill.It(mesh);
            _pedestrianMeshes.Clear();
            if (_rentalGlow != null) { _rentalGlow.SetActive(false); Kill.It(_rentalGlow); _rentalGlow = null; }
            if (_camera != null)
            {
                _camera.targetTexture = null;
                _camera.gameObject.SetActive(false);
                Kill.It(_camera.gameObject);
                _camera = null;
            }
            if (_texture != null) { _texture.Release(); Kill.It(_texture); _texture = null; }
            if (_mapGrade != null) { Kill.It(_mapGrade); _mapGrade = null; }
            Changed = null; Selected = null; NavigatorLabelAt = null; NavigatorCanSelect = null; NavigatorHovered = null;
        }
    }
}
