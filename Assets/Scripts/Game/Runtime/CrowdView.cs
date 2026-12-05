using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Session;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    public sealed class CityPersonMarker : MonoBehaviour { public string PersonId; }
    /// <summary>
    /// 街上的人：每个都是住在这一带的真实街坊（Residents），按作息上班、下班、出门逛；
    /// 上班的人走到店门口进去，回家的人走到街头（地铁站或城中村路口）离开。另有走进玩家店里的顾客（不能搭话）。
    /// </summary>
    public sealed partial class CrowdView
    {
        internal AmusementRideCamera AmusementPresentation;
        private sealed class Walker
        {
            public GameObject Go;
            public Vector3 Target;
            public bool VanishOnArrive;
            public ResidentDef Resident;
            public ResidentTrip Trip;
            public bool Leaving;
            public Transform ActivityName;
            public FigureMotion Motion;
            public Transform NightBike;
            public int ClothingStamp = -1;
        }

        private const float MetroEndX = -97f, VillageEndX = 102f;

        private readonly List<Walker> _walkers = new List<Walker>();
        private readonly Dictionary<string, ResidentTrip> _arrived = new Dictionary<string, ResidentTrip>();
        private readonly Transform _parent;
        private readonly System.Random _rng = new System.Random(11);
        private readonly float _minX, _maxX;
        private bool _synced;
        private bool _cityMode;
        private GameSession _citySession;
        private StreetWorldBuilder _streets;
        private readonly Dictionary<string, Walker> _cityWalkers = new Dictionary<string, Walker>();

        internal Transform CityActor(string personId) =>
            _cityWalkers.TryGetValue(personId, out var actor) && actor.Go != null ? actor.Go.transform : null;
        private readonly Dictionary<string, Walker> _cityWalkerPool = new Dictionary<string, Walker>();
        private readonly List<string> _cityPoolOrder = new List<string>();
        private readonly HashSet<string> _cityWanted = new HashSet<string>();
        private readonly List<string> _cityLeaving = new List<string>();
        private int _cityPoolDay = -1;
        private const int CityWalkerPoolLimit = 32;
        private readonly Dictionary<string, ResidentDef> _cityResidents = new Dictionary<string, ResidentDef>();
        private readonly HashSet<string> _expoPresented=new HashSet<string>();

        /// <summary>玩家店门口（搬店后改到新铺子）。</summary>
        public Vector3 ShopDoor { get; set; }

        /// <summary>正在和玩家说话的人（停下来面向玩家）；没有是 null。</summary>
        public string Talking { get; set; }

        public Vector3 TalkFace { get; set; }

        /// <summary>Views follow the session's one authoritative person position. Visibility never advances a person or deletes history.</summary>
        public void SyncCity(GameSession session, Vector3 playerWorld, Camera camera = null, StreetWorldBuilder streets = null)
        {
            bool sessionChanged = _citySession != session;
            if (sessionChanged || _cityPoolDay != session.Clock.Today.TotalDays)
            {
                // 已定稿人物造型不随日期变化；仅淘汰确实换季的动态人物，避免零点批量销毁。
                for (int i = _cityPoolOrder.Count - 1; i >= 0; i--)
                {
                    string id = _cityPoolOrder[i];
                    var cached = _cityWalkerPool[id];
                    if (!sessionChanged && cached.ClothingStamp == CityNpcClothing.StyleStamp(session, id)) continue;
                    if (cached.Go != null) Kill.It(cached.Go);
                    _cityWalkerPool.Remove(id); _cityPoolOrder.RemoveAt(i);
                }
                _cityPoolDay = session.Clock.Today.TotalDays;
                if (sessionChanged)
                {
                    foreach (var active in _cityWalkers.Values)
                    {
                        if (active.Go != null) Kill.It(active.Go);
                        _walkers.Remove(active);
                    }
                    _cityWalkers.Clear(); _cityResidents.Clear();
                }
            }
            _citySession = session;
            _streets = streets;
            _expoPresented.Clear();
            if(session.CurrentPlace?.Id=="life_expo"&&session.CityExpoOpen(false) && session.ExpoAtVenue is BrandExhibit exhibit)
            {
                var opening = exhibit.Day == session.Clock.Today.TotalDays ? session.ExpoEndorsers(exhibit) : Array.Empty<string>();
                foreach (string id in exhibit.KolIds.Union(opening))
                    if (session.ExpoPersonArrived(id)) _expoPresented.Add(id);
            }
            if (!_cityMode)
            {
                foreach (var old in _walkers) if (old.Go != null) Kill.It(old.Go);
                _walkers.Clear(); _arrived.Clear(); _cityMode = true;
            }
            var wanted = _cityWanted;
            wanted.Clear();
            foreach (var state in session.CityPeople)
            {
                if (!session.Workshop.Usable(state.PersonId)) continue;
                var definition = session.CityPerson(state.PersonId); if (definition == null) continue;
                bool atReception = TryLeisureReception(session, state, out Vector3 reception);
                bool atFixture = TryParticipantSpot(session, state, out var feet, out _, out _, out _);
                bool privateInterior = !atFixture && !atReception && !IsNightRider(session, state)
                    && (session.CityPersonInside(state) || CityPersonInVehicle(state) || _expoPresented.Contains(state.PersonId));
                if (privateInterior) continue;
                Vector3 position = atFixture ? feet : atReception ? reception : CityPresentationPosition(session, state);
                if (camera != null)
                {
                    Vector3 screen = camera.WorldToViewportPoint(position + Vector3.up);
                    float margin = _cityWalkers.ContainsKey(state.PersonId) ? .2f : .08f;
                    if (screen.z <= 0 || screen.x < -margin || screen.x > 1 + margin || screen.y < -margin || screen.y > 1 + margin) continue;
                }
                else if ((position - playerWorld).sqrMagnitude > 80 * 80) continue;
                wanted.Add(state.PersonId);
                if (!_cityWalkers.TryGetValue(state.PersonId, out var view))
                {
                    if (!_cityResidents.TryGetValue(state.PersonId, out var resident))
                    {
                        resident = new ResidentDef(definition.Staff, state.WorkPlaceId, definition.WorkStart, definition.WorkEnd, false, stories: definition.Stories);
                        _cityResidents[state.PersonId] = resident;
                    }
                    if (_cityWalkerPool.TryGetValue(state.PersonId, out view) && view.Go != null)
                    {
                        _cityWalkerPool.Remove(state.PersonId); _cityPoolOrder.Remove(state.PersonId);
                        view.Go.transform.position = position;
                        view.Go.SetActive(true);
                        view.Motion?.ResetMotion();
                    }
                    else
                    {
                        _cityWalkerPool.Remove(state.PersonId); _cityPoolOrder.Remove(state.PersonId);
                        view = Spawn(resident, position, definition.RecruitAppearance);
                        CityNpcClothing.Apply(view.Go, session, state.PersonId);
                        view.ClothingStamp = CityNpcClothing.StyleStamp(session, state.PersonId);
                    }
                    _cityWalkers[state.PersonId] = view; _walkers.Add(view);
                }
                // Membership and labels are refreshed at low frequency. Never snap an existing
                // actor here: its root and walking rig are advanced every rendered frame below.
                bool participating = state.Route == null && !string.IsNullOrEmpty(state.ActivityId)
                    && (session.RunningCityActivity?.Id == state.ActivityId || session.VenueSponsorGuest(state));
                if(view.ActivityName==null)
                {
                    var label=new GameObject("ActivityName").transform;label.SetParent(view.Go.transform,false);label.localPosition=Vector3.up*1.8f;
                    Prims.SignText(label,definition.Staff.Name,Vector3.zero,3f,.38f,ArtDirection.Cream);view.ActivityName=label;
                }
                bool diningSeat = (atFixture || atReception) && session.CurrentPlace?.Business is ("venue_restaurant" or "venue_bar");
                if(view.ActivityName!=null){view.ActivityName.gameObject.SetActive(!diningSeat && (participating || (position-playerWorld).sqrMagnitude <= 18*18));view.ActivityName.rotation=CameraRig.Rotation;}
            }
            SyncAmbient(session, camera);
            _cityLeaving.Clear();
            foreach (string id in _cityWalkers.Keys) if (!wanted.Contains(id)) _cityLeaving.Add(id);
            foreach (string id in _cityLeaving)
            {
                var view = _cityWalkers[id];
                if (view.Go != null && view.ClothingStamp == CityNpcClothing.StyleStamp(session, id))
                {
                    view.Go.SetActive(false);
                    _cityWalkerPool[id] = view; _cityPoolOrder.Add(id);
                }
                else if (view.Go != null) Kill.It(view.Go);
                _walkers.Remove(view); _cityWalkers.Remove(id);
            }
            while (_cityPoolOrder.Count > CityWalkerPoolLimit)
            {
                string id = _cityPoolOrder[0]; _cityPoolOrder.RemoveAt(0);
                if (_cityWalkerPool.TryGetValue(id, out var cached) && cached.Go != null) Kill.It(cached.Go);
                _cityWalkerPool.Remove(id);
            }
        }

        // Passengers are inside their transport, not pedestrians sprinting at vehicle speed.
        private static bool CityPersonInVehicle(CityPersonState person) =>
            person.Route != null && person.Route.Transport != VehicleKind.Walk;

        private static bool IsNightRider(GameSession session, CityPersonState person) => person != null
            && session.RunningCityActivity?.DefinitionId == "race_night" && session.RunningCityActivity.Id == person.ActivityId;

        internal bool TryLeisureReception(GameSession session, CityPersonState person, out Vector3 position)
        {
            position = default;
            if (session.CurrentPlace is not { } place || person?.LocationPlaceId != place.Id || person.Task!=CityPersonTask.Working
                || _streets == null
                || !_streets.Places.TryGetValue(place.Id, out var visual)) return false;
            if(place.Business=="venue_bar")
            {
                if(session.BartenderAt(place)?.PersonId!=person.PersonId)return false;
            }
            else if(!session.IsLeisureVenueWorker(person))return false;
            bool oldMarket = place.Id == GameSession.OldMarketVenueId;
            var desk = oldMarket ? visual.Root.transform.Find("OldMarketStall_1")
                : visual.VenueInterior?.transform.Find(LeisureVenueEntrance.Reception);
            if (desk == null) return false;
            // Overlapping Pachinko shifts use separate spots behind the same counter.
            float offset = place.Id == CityLifeCatalog.PachinkoVenue ? session.CityPerson(person.PersonId).WorkStart switch
            {
                0 => -.72f, 480 => 0, 960 => .72f,
                _ => (StableHash(person.PersonId) % 3 - 1) * .72f
            } : 0;
            position = desk.TransformPoint(new Vector3(offset, 0, oldMarket ? 1.12f : 0));
            return true;
        }

        private bool TryParticipantSpot(GameSession session, CityPersonState person,
            out Vector3 feet, out Quaternion facing, out float seatHeight, out int seatIndex)
        {
            feet = default; facing = Quaternion.identity; seatHeight = 0; seatIndex = 0;
            var place = session.CurrentPlace;
            if (person == null || person.Route != null || place == null) return false;
            if (place.Business == "venue_bar" && person.LocationPlaceId == place.Id && person.Task == CityPersonTask.Leisure)
            {
                foreach (var patron in session.BarPatrons(place))
                {
                    if (patron.PersonId != person.PersonId) continue;
                    seatIndex = patron.Seat;
                    return CityVenueView.TryRoomSpot(place, _streets, seatIndex, out feet, out facing, out seatHeight);
                }
                return false;
            }
            if (person.ActivityId == null) return false;
            var activity = session.RunningCityActivity;
            if (activity == null || person.ActivityId != activity.Id) return false;
            for (int i = 0; i < activity.Participants.Length; i++)
                if (activity.Participants[i].PersonId == person.PersonId)
                {
                    seatIndex = i + 1;
                    return CityVenueView.TryActivitySpot(session, _streets, seatIndex, out feet, out facing, out seatHeight);
                }
            return false;
        }

        private Vector3 CityPresentationPosition(GameSession session, CityPersonState person)
        {
            var point = person.Route != null
                ? person.Route.Position(session.CityPersonRouteTime(person))
                : new PCShopSell.Core.World.MapPoint(person.X, person.Y);
            return _streets?.StreetPosition(point) ?? StreetWorldBuilder.ToWorld(point);
        }

        private void UpdateCityPresentation(float dt, bool visible, Vector3? playerRoomPosition)
        {
            if (_citySession == null) return;
            var activity = _citySession.RunningCityActivity;
            Transform barRoom = null;
            if (_citySession.CurrentPlace is { Business: "venue_bar" } bar && _streets != null
                && _streets.Places.TryGetValue(bar.Id, out var barSite))
                barRoom = barSite.VenueInterior?.transform;
            var footballKeeper = GameSession.IsVenueFootball(activity) ? activity.Participants.FirstOrDefault()?.PersonId : null;
            foreach (var pair in _cityWalkers)
            {
                var view = pair.Value;
                if (view.Go == null) continue;
                var state = _citySession.CityPersonState(pair.Key);
                bool nightRide = IsNightRider(_citySession, state);
                bool atReception = TryLeisureReception(_citySession, state, out Vector3 reception);
                bool atFixture = TryParticipantSpot(_citySession, state, out var feet, out var facing, out float seatHeight, out int seatIndex);
                bool show = visible && state != null && pair.Key != footballKeeper && AmusementPresentation?.HasPassenger(pair.Key) != true
                    && (atFixture || atReception || nightRide || !_citySession.CityPersonInside(state) && !CityPersonInVehicle(state) && !_expoPresented.Contains(state.PersonId));
                if (view.Go.activeSelf != show) view.Go.SetActive(show);
                if (!show) continue;
                if (nightRide && view.NightBike == null)
                {
                    var bike = MotorCatalog.Get("e_city");
                    view.NightBike = MotorVisual.Build(view.Go.transform, bike, MotorVisual.Paint(bike.Id), false);
                    view.NightBike.localScale = Vector3.one * .9f;
                }
                if (view.NightBike != null) view.NightBike.gameObject.SetActive(nightRide);
                Vector3 position = atFixture ? feet : atReception ? reception : CityPresentationPosition(_citySession, state);
                Vector3 direction = position - view.Go.transform.position;
                view.Go.transform.position = position;
                bool participating = state.Route == null && !string.IsNullOrEmpty(state.ActivityId)
                    && _citySession.RunningCityActivity?.Id == state.ActivityId;
                if (participating || atReception)
                    direction = (playerRoomPosition ?? StreetWorldBuilder.ToWorld(_citySession.PlayerPosition)) - position;
                if (pair.Key == Talking && state.Route == null) direction = TalkFace - position;
                direction.y = 0;
                if (atFixture) view.Go.transform.rotation = facing;
                else if (atReception && barRoom != null)
                    view.Go.transform.rotation = Quaternion.LookRotation(-barRoom.forward);
                else if (direction.sqrMagnitude > .00001f && dt > 0)
                    view.Go.transform.rotation = Quaternion.RotateTowards(view.Go.transform.rotation,
                        Quaternion.LookRotation(direction.normalized), 540 * dt);
                if (view.Motion != null)
                {
                    var definition = participating ? _citySession.CityActivityService(_citySession.RunningCityActivity) : null;
                    view.Motion.ActivityKind = definition?.LogicalId ?? definition?.Id;
                    view.Motion.ActivityOption = participating ? _citySession.RunningCityActivity.ServiceChoice : -1;
                    view.Motion.LocomotionEnabled = state.Route != null && !nightRide;
                    CityVenueView.SetActivitySeat(view.Motion, _citySession.CurrentPlace, seatHeight, seatIndex);
                    view.Motion.Seated = !atFixture && participating && _citySession.City.GetPlace(_citySession.RunningCityActivity.VenueId).Business == "venue_restaurant";
                    view.Motion.SetScooterPose(nightRide ? view.NightBike : null);
                }
            }
        }

        private static readonly Color[] Clothes =
        {
            new Color(0.8f, 0.2f, 0.2f), new Color(0.2f, 0.4f, 0.8f), new Color(0.9f, 0.9f, 0.9f), new Color(0.2f, 0.2f, 0.2f),
            new Color(0.3f, 0.7f, 0.4f), new Color(0.85f, 0.65f, 0.2f), new Color(0.6f, 0.3f, 0.7f),
        };

        public static Color PersonClothing(string personId) => Clothes[new System.Random(StableHash(personId ?? "visitor")).Next(Clothes.Length)];

        public CrowdView(Transform parent, float minX, float maxX, Vector3 shopDoor)
        {
            _parent = parent;
            _minX = minX;
            _maxX = maxX;
            ShopDoor = shopDoor;
        }

        /// <summary>离 pos 最近、radius 以内能搭话的人（不算正要进店的顾客）。</summary>
        public bool Nearest(Vector3 pos, float radius, out ResidentDef who, out Vector3 world)
        {
            who = null;
            world = Vector3.zero;
            float best = radius;
            foreach (Walker w in _walkers)
            {
                if (w.Resident == null || !w.Go.activeSelf) continue;
                Vector3 p = w.Go.transform.position;
                float d = new Vector2(p.x - pos.x, p.z - pos.z).magnitude;
                if (d >= best) continue;
                best = d;
                who = w.Resident;
                world = p;
            }
            return who != null;
        }

        /// <summary>
        /// 按此刻谁在街上增减行人。doorOf 给出店门口的位置。
        /// 第一次同步（刚进游戏）时人直接散在半路上，之后新出门的人从门口或街头走出来。
        /// </summary>
        public void Sync(List<KeyValuePair<ResidentDef, ResidentTrip>> outside, Func<string, Vector3?> doorOf)
        {
            var want = new Dictionary<string, KeyValuePair<ResidentDef, ResidentTrip>>();
            foreach (var kv in outside) want[kv.Key.Id] = kv;

            foreach (string id in new List<string>(_arrived.Keys))
                if (!want.TryGetValue(id, out var kv) || kv.Value != _arrived[id]) _arrived.Remove(id);

            var present = new HashSet<string>();
            foreach (Walker w in _walkers)
            {
                if (w.Resident == null) continue;
                present.Add(w.Resident.Id);
                if (want.TryGetValue(w.Resident.Id, out var kv))
                {
                    if (kv.Value != w.Trip || w.Leaving) Retarget(w, kv.Value, doorOf);
                }
                else if (!w.Leaving)
                {
                    w.Leaving = true;
                    w.VanishOnArrive = true;
                    if (w.Trip == ResidentTrip.Stroll) w.Target = HomeOrShop(w.Resident, doorOf);
                }
            }

            foreach (var kv in want.Values)
            {
                if (present.Contains(kv.Key.Id) || _arrived.ContainsKey(kv.Key.Id)) continue;
                Walker w = Spawn(kv.Key, Vector3.zero);
                Retarget(w, kv.Value, doorOf);
                Vector3 start = StartOf(w, doorOf);
                w.Go.transform.position = _synced ? start : Vector3.Lerp(start, w.Target, (float)_rng.NextDouble() * 0.8f);
                _walkers.Add(w);
            }
            _synced = true;
        }

        private void Retarget(Walker w, ResidentTrip trip, Func<string, Vector3?> doorOf)
        {
            w.Trip = trip;
            w.Leaving = false;
            switch (trip)
            {
                case ResidentTrip.ToWork:
                    w.Target = doorOf(w.Resident.WorkPlaceId) ?? EndOf(w.Resident);
                    w.VanishOnArrive = true;
                    break;
                case ResidentTrip.ToHome:
                    w.Target = EndOf(w.Resident);
                    w.VanishOnArrive = true;
                    break;
                default:
                    w.Target = RandomSidewalk();
                    w.VanishOnArrive = false;
                    break;
            }
        }

        /// <summary>下班回家、上班间隙出来逛的人从自己店门口走出来；其余从街头走进来。</summary>
        private Vector3 StartOf(Walker w, Func<string, Vector3?> doorOf) =>
            w.Trip == ResidentTrip.ToWork ? EndOf(w.Resident) : HomeOrShop(w.Resident, doorOf);

        /// <summary>有工作的人逛完回店里，没工作的回家（走到街头）。</summary>
        private Vector3 HomeOrShop(ResidentDef r, Func<string, Vector3?> doorOf) =>
            r.WorkPlaceId != null ? doorOf(r.WorkPlaceId) ?? EndOf(r) : EndOf(r);

        private Vector3 EndOf(ResidentDef r) => new Vector3(r.FromMetro ? MetroEndX : VillageEndX, 0, SidewalkZ());

        /// <summary>有顾客进玩家的某家店：从街上某处走向那家店的门（只是画面，不能搭话）。door 为空就去 ShopDoor。</summary>
        public void SendShopper(Vector3? door = null)
        {
            if (_cityMode) return; // Shop visitors are drawn by the interior; street foot traffic has its own bounded pool.
            Vector3 target = door ?? ShopDoor;
            float x = Mathf.Clamp(target.x + ((float)_rng.NextDouble() * 2f - 1f) * 45f, _minX, _maxX);
            float widen = StreetWorldBuilder.ShoppingWiden;
            Walker w = Spawn(null, new Vector3(x, 0, _rng.NextDouble() < 0.5 ? 2.6f + widen : -2.8f - widen));
            w.Target = target;
            w.VanishOnArrive = true;
            _walkers.Add(w);
        }

        public void Update(float dt, bool visible, Vector3? playerRoomPosition = null)
        {
            if (_cityMode)
            {
                UpdateCityPresentation(dt, visible, playerRoomPosition);
                UpdateAmbient(dt, visible);
                return;
            }
            for (int i = _walkers.Count - 1; i >= 0; i--)
            {
                Walker w = _walkers[i];
                w.Go.SetActive(visible);
                Vector3 p = w.Go.transform.position;
                if (w.Resident != null && w.Resident.Id == Talking)
                {
                    Vector3 face = TalkFace - p;
                    face.y = 0;
                    if (face.sqrMagnitude > 0.01f) w.Go.transform.rotation = Quaternion.LookRotation(face.normalized);
                    continue;
                }
                Vector3 d = w.Target - p;
                if (d.magnitude < 0.2f)
                {
                    if (w.VanishOnArrive)
                    {
                        if (w.Resident != null && !w.Leaving) _arrived[w.Resident.Id] = w.Trip;
                        Kill.It(w.Go);
                        _walkers.RemoveAt(i);
                        continue;
                    }
                    w.Target = RandomSidewalk();
                    continue;
                }
                float distance=(float)(PCShopSell.Core.World.CityTravelTiming.ScaledSecondsMeters(Vehicles.Walk,dt,
                    _citySession?.Time.SecondsPerMinuteAt1x??PCShopSell.Core.Time.TimeController.DefaultSecondsPerMinute)
                    *PCShopSell.Core.World.CityTravelTiming.NpcWalkSpeedFactor);
                if(_citySession!=null)distance/=(float)PCShopSell.Core.World.CityTravelTiming.LocalScale(_citySession.City,
                    new PCShopSell.Core.World.MapPoint(p.x,p.z));
                Vector3 step = d.normalized * Mathf.Min(d.magnitude,distance);
                w.Go.transform.position = p + step;
                w.Go.transform.rotation = Quaternion.LookRotation(d.normalized);
            }
        }

        private float SidewalkZ()
        {
            float widen = StreetWorldBuilder.ShoppingWiden;
            return _rng.NextDouble() < 0.5 ? 2.4f + widen + (float)_rng.NextDouble() * 1.2f : -2.4f - widen - (float)_rng.NextDouble() * 1.4f;
        }

        private Vector3 RandomSidewalk() => new Vector3(Mathf.Lerp(_minX, _maxX, (float)_rng.NextDouble()), 0, SidewalkZ());

        private Walker Spawn(ResidentDef r, Vector3 at, int recruitAppearance = 0)
        {
            GameObject go = r == null ? PersonFigure(_parent, "Shopper", null, _rng.Next(), recruitAppearance)
                : CityPersonFigure(_parent, "Resident_" + r.Id, r.Id, recruitAppearance);
            go.transform.position = at;
            if (r != null)
            {
                go.AddComponent<CityPersonMarker>().PersonId = r.Id;
                var collider = go.AddComponent<SphereCollider>(); collider.center = Vector3.up * .9f; collider.radius = .55f;
            }
            return new Walker { Go = go, Resident = r, Motion = go.GetComponent<FigureMotion>() };
        }

        internal static GameObject CityPersonFigure(Transform parent, string name, string id, int recruitAppearance) =>
            PersonFigure(parent, name, id, StableHash(id), recruitAppearance);

        private static GameObject PersonFigure(Transform parent, string name, string id, int seed, int recruitAppearance)
        {
            var look = new System.Random(seed);
            return Prims.FigureForPerson(parent, name, Clothes[look.Next(Clothes.Length)], new Color(.92f, .78f, .62f),
                .95f, id, seed.ToString(), recruitAppearance);
        }

        private static int StableHash(string s)
        {
            int h = 17;
            foreach (char c in s) h = h * 31 + c;
            return h & 0x7fffffff;
        }
    }
}
