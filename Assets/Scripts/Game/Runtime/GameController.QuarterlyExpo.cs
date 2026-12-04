using System.Collections.Generic;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using PCShopSell.Game.UI;
using UnityEngine;

namespace PCShopSell.Game
{
    public sealed partial class GameController
    {
        private QuarterlyExpoView _expoView;
        private string _expoFocus;
        private float _panoramaAspect;
        internal bool ExpoHallOverview { get; private set; }
        internal void SetExpoHallOverview(bool on)
        {
            if(ExpoHallOverview==on) return;
            ExpoHallOverview=on;
            if(ExpoView?.Open==true) SnapCamera();
        }
        private bool _expoWasOpen, _monthlyWasOpen;
        private readonly Queue<Vector2> _expoRoute = new();
        private int _expoRouteLayout, _expoRouteDay = -1, _expoWalkSurface;
        private Quaternion _expoFacing;
        private GameSession _expoWalkingSession;
        private QuarterlyExpoView ExpoView
        {
            get
            {
                if (_expoView == null && World != null && World.Places.TryGetValue("life_expo", out var place) && place.VenueInterior != null)
                    _expoView = place.VenueInterior.GetComponent<QuarterlyExpoView>();
                return _expoView;
            }
        }

        private void SyncExpoView(float dt)
        {
            var view = ExpoView;
            if (view == null) return;
            view.Sync(Session, dt);
            if (view.MonthlyOpen != _monthlyWasOpen) { _monthlyWasOpen = view.MonthlyOpen; SnapCamera(true); }
            bool walk = view.Open && Session.ExpoWalkable;
            Quaternion venueFacing = view.transform.rotation * Quaternion.Euler(0, 180, 0);
            int today = Session.Clock.Today.TotalDays;
            if (_expoWalkingSession != Session || !walk || _expoRouteLayout != view.BuildVersion || _expoRouteDay != today)
            {
                SetExpoHallOverview(false);
                _expoWalkingSession = Session;
                _expoRoute.Clear();
                _expoRouteLayout = view.BuildVersion;
                _expoRouteDay = today;
                _expoFacing = venueFacing;
                if (walk) Session.PrepareExpoFloor();
            }
            if(walk && _expoWalkSurface!=view.WalkSurfaceVersion)
            {
                _expoWalkSurface=view.WalkSurfaceVersion;
                if(_expoRoute.Count>0)
                {
                    var route=_expoRoute.ToArray();
                    RouteExpo(route[route.Length-1]);
                }
            }
            bool moving = false;
            if (walk && Ui.ExpoFloorInputAvailable && dt > 0)
            {
                var (x, z) = Session.ExpoFloorPosition;
                Vector2 origin = new((float)x, (float)z);
                Vector2 keys = DirectionalInput.Held;
                if (keys.sqrMagnitude > 0) _expoRoute.Clear();
                while (_expoRoute.Count>0 && Vector2.Distance(origin,_expoRoute.Peek())<.05f) _expoRoute.Dequeue();
                var movement = keys.sqrMagnitude>0 ? view.WalkToward(origin,keys.normalized)
                    : _expoRoute.Count>0 ? _expoRoute.Peek() : origin;
                moving = Session.StepExpoFloor(movement.x, movement.y, dt);
                if (moving)
                {
                    var (nextX, nextZ) = Session.ExpoFloorPosition;
                    Vector3 direction = view.ExpoFloorPoint(nextX, nextZ) - view.ExpoFloorPoint(x, z);
                    direction.y = 0;
                    if (direction.sqrMagnitude > .000001f) _expoFacing = Quaternion.LookRotation(direction);
                }
            }
            var (floorX, floorZ) = Session.ExpoFloorPosition;
            _avatar.PresentInExpo(!view.Open ? null : walk ? view.ExpoFloorPoint(floorX, floorZ) : view.PlayerPoint(view.FocusZone),
                walk ? _expoFacing : venueFacing, dt, moving);
            bool changedFloor=view.Open!=_expoWasOpen;
            bool panorama=view.Open && (ExpoHallOverview || !walk && view.FocusZone=="overview");
            bool resized=panorama && !Mathf.Approximately(_panoramaAspect,Cam.aspect);
            if(panorama) _panoramaAspect=Cam.aspect;
            if (resized || changedFloor || view.Open && !walk && _expoFocus != view.FocusZone)
            { _expoWasOpen=view.Open; _expoFocus=view.FocusZone; SnapCamera(!changedFloor); }
        }

        public void FocusExpo(string zone)
        {
            var view = ExpoView;
            if (view?.Open != true) return;
            if (Session.ExpoWalkable)
            {
                SetExpoHallOverview(zone=="overview");
                if (ExpoZoneDestination(zone) is Vector2 point) RouteExpo(point);
                return;
            }
            view.Focus(zone); _expoFocus = view.FocusZone; SnapCamera(true);
        }

        public void FocusExpoPerson(string id)
        {
            var view = ExpoView;
            if (view == null) return;
            view.Sync(Session, 0, true);
            if (!view.Open) return;
            if (Session.ExpoWalkable)
            {
                var e = Session.ExpoAtVenue;
                FocusExpo(e == null ? "booth" : Session.ExpoKolZone(e, id));
                return;
            }
            if (!view.FocusPerson(id)) return;
            _expoFocus = view.FocusZone;
            SnapCamera(true);
        }

        internal Vector2? ExpoZoneViewport(string id)
        {
            if (ExpoView?.Open != true || QuarterlyExpoRules.Zone(id) is not ExpoZone zone) return null;
            var point = Cam.WorldToViewportPoint(ExpoView.ExpoFloorPoint(zone.X, zone.Z) + Vector3.up * 1.2f);
            return point.z > 0 ? new Vector2(point.x, point.y) : null;
        }

        private Vector3 ExpoCameraFocus(float size)
        {
            if(ExpoHallOverview || !Session.ExpoWalkable && ExpoView.FocusZone=="overview")
                return ExpoView.WorldPoint("overview");
            if (!Session.ExpoWalkable)
                return ExpoView.WorldPoint(ExpoView.FocusZone) + Vector3.up;
            var (x, z) = Session.ExpoFloorPosition;
            var point = ExpoView.ExpoFloorPoint(x, z);
            var e = Session.ActiveBrandExpo;
            if (e != null && e.Decision < GameSession.ExpoRoundCount(e) && Session.ExpoActionBlocker(e.Id) == null)
            {
                var zone = QuarterlyExpoRules.Zone(GameSession.ExpoRoundZone(e));
                if (zone != null) point = Vector3.Lerp(point, ExpoView.ExpoFloorPoint(zone.X, zone.Z), .2f);
            }
            // Looking beyond the player keeps the stands, orange aisle and presentation screen in one view.
            return point + Vector3.up + ExpoView.transform.forward * 3.2f;
        }

        private static Vector2? ExpoZoneDestination(string zone)
        {
            if (QuarterlyExpoRules.Zone(zone) is not ExpoZone point) return null;
            float front = zone == "stage" ? -3.55f : zone == "reception" ? -1.65f : 0;
            return new Vector2((float)point.X, (float)point.Z + front);
        }

        internal int? EstimateExpoWalkMinutes(string zone)
        {
            var view = ExpoView;
            if (view?.Open != true || ExpoZoneDestination(zone) is not Vector2 to) return null;
            if (Session.ExpoAtZone(zone)) return 0;
            var (x, z) = Session.ExpoFloorPosition;
            Vector2 from = new((float)x, (float)z);
            var path = new Queue<Vector2>();
            view.RouteAcrossHall(from, to, path);
            if (path.Count == 0) return null;
            float distance = 0;
            foreach (var point in path)
            {
                distance += Vector2.Distance(from, point);
                from = point;
            }
            return Mathf.CeilToInt(distance * (float)QuarterlyExpoRules.MinutesPerMetre);
        }

        private void RouteExpo(Vector2 to)
        {
            var (x,z)=Session.ExpoFloorPosition;
            ExpoView.RouteAcrossHall(new Vector2((float)x,(float)z),to,_expoRoute);
        }

        private void HandleExpoPointer()
        {
            if (GameUi.PointerOverUi || !Input.GetMouseButtonDown(0) || ExpoView?.Open != true) return;
            Ray ray = Cam.ScreenPointToRay(Input.mousePosition);
            if (!Session.ExpoWalkable)
            {
                string zone = ExpoView.Pick(ray);
                if (zone != null) FocusExpo(zone);
                return;
            }
            if (Ui.ExpoFloorInputAvailable && ExpoView.TryExpoFloorPoint(ray, out Vector2 point)) RouteExpo(point);
        }
    }
}
