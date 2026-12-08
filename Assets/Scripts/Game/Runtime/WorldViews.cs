using System.Collections.Generic;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    /// <summary>鏂滀刊瑙嗘浜ら暅澶达細榛樿淇 35掳銆佸亸鑸?45掳銆傝涓婂彲浠ユ棆杞?淇话锛堝彸閿嫋鍔ㄣ€丵/R锛夛紝搴楀唴鍥哄畾锛涘钩婊戣窡闅忕洰鏍囷紝婊氳疆缂╂斁銆?/summary>
    public sealed class CameraRig
    {
        public const float DefaultYaw = 45f;
        public const float DefaultPitch = 35f;
        public const float MinPitch = 18f;
        public const float MaxPitch = 78f;
        private const float StreetMinPitch = -6f;
        private const float StreetPerspectivePitch = 10f;
        private const float DefaultDistance = 120f;

        public static float Yaw = DefaultYaw;
        public static float Pitch = DefaultPitch;
        public static Quaternion Rotation => Quaternion.Euler(Pitch, Yaw, 0f);

        private bool _locked;
        internal bool ExhibitionLens { get; set; }
        private float _streetYaw = DefaultYaw, _streetPitch = DefaultPitch;
        private readonly Camera _cam;
        private Vector3 _focus;
        public Vector3 Focus => _focus;
        public float Size = 16f;
        public float MinSize = 5f;
        public float MaxSize = 60f;
        private Bounds? _cityBounds;
        private readonly RaycastHit[] _streetCameraHits = new RaycastHit[16];

        public void SetCityBounds(Bounds bounds) => _cityBounds = bounds;

        public CameraRig(Camera cam)
        {
            _cam = cam;
            _cam.orthographic = true;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 2600f;
            _curRot = Rotation;
            _cam.transform.rotation = Rotation;
        }

        public void Snap(Vector3 focus, float size)
        {
            _curRot = Rotation;
            _focus = focus;
            Size = size;
            _cam.orthographicSize = size;
            Apply();
        }

        /// <summary>杩涘嚭搴楅摵锛氬簵鍐呭浐瀹氶粯璁よ瑙掞紝鍑烘潵鏃舵仮澶嶈涓婄殑瑙嗚銆?/summary>
        public void SetInterior(bool interior)
        {
            if (interior == _locked) return;
            _locked = interior;
            if (interior)
            {
                _streetYaw = Yaw;
                _streetPitch = Pitch;
                Yaw = DefaultYaw;
                Pitch = DefaultPitch;
            }
            else
            {
                Yaw = _streetYaw;
                Pitch = _streetPitch;
            }
        }
        /// <summary>A temporary venue shot preserves the street orbit cached by SetInterior.</summary>
        public void SetPlaceAngles(float yaw,float pitch)
        {
            if(!_locked)return;
            Yaw=Mathf.Repeat(yaw,360f);Pitch=Mathf.Clamp(pitch,MinPitch,MaxPitch);
        }

        /// <summary>缂栬緫妯″紡鐨勪刊瑙掞細70掳锛屼刊瑙嗕絾杩樼湅寰楀嚭瀹跺叿鐨勭珛闈€?/summary>
        public const float EditPitch = 55f;
        private Quaternion _curRot = Quaternion.Euler(DefaultPitch, DefaultYaw, 0f);
        private float _slowTurn;

        private bool _edit;
        private float _editYaw, _editPitch;

        /// <summary>瑁呬慨 / 鎽嗗鍏风殑缂栬緫妯″紡锛氶暅澶磋浆鎴愭涓婃柟淇锛堝睆骞曞彸 = 鎴块棿 X锛屽睆骞曚笂 = 鎴块棿 Z锛夛紱閫€鍑烘椂鎭㈠鍘熸潵鐨勮瑙掋€?/summary>
        public bool Edit => _edit;

        public void SetEdit(bool on)
        {
            if (on == _edit) return;
            _edit = on;
            if (on)
            {
                _editYaw = Yaw;
                _editPitch = Pitch;
                Yaw = 0f;
                Pitch = EditPitch;
                _slowTurn = 1.6f;
            }
            else
            {
                _slowTurn = 1.6f;
                Yaw = _editYaw;
                Pitch = _editPitch;
            }
        }

        public void Orbit(float dYaw, float dPitch)
        {
            Yaw = Mathf.Repeat(Yaw + dYaw, 360f);
            float minPitch = !_locked && !_edit && _cityBounds.HasValue ? StreetMinPitch : MinPitch;
            Pitch = Mathf.Clamp(Pitch + dPitch, minPitch, MaxPitch);
        }

        public void ResetView()
        {
            if (_edit)
            {
                Yaw = 0f;
                Pitch = EditPitch;
                return;
            }
            Yaw = DefaultYaw;
            Pitch = DefaultPitch;
        }

        public void Zoom(float scroll)
        {
            if (Mathf.Abs(scroll) < 1e-4f) return;
            Size = Mathf.Clamp(Size * (1f - scroll * 0.12f), MinSize, MaxSize);
        }

        public void Follow(Vector3 focus, float dt)
        {
            _focus = Vector3.Lerp(_focus, focus, 1f - Mathf.Exp(-dt * (_slowTurn > 0 ? 4f : 6f)));
            // 瑙嗚骞虫粦杞繃鍘伙紙杩涘嚭缂栬緫妯″紡鏃舵參涓€鐐癸紝鍍忛暅澶寸紦缂撴姮璧锋潵锛?
            float rate = _slowTurn > 0 ? 3.5f : 14f;
            _slowTurn -= dt;
            _curRot = Quaternion.Slerp(_curRot, Rotation, 1f - Mathf.Exp(-dt * rate));
            Apply();
        }

        private void Apply()
        {
            _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, Size, 0.25f);
            Vector3 forward = _curRot * Vector3.forward;
            if (ExhibitionLens && _locked && !_edit)
            {
                const float fieldOfView = 27f;
                float reach = _cam.orthographicSize / Mathf.Tan(fieldOfView * Mathf.Deg2Rad * .5f);
                _cam.orthographic = false;
                _cam.fieldOfView = fieldOfView;
                _cam.transform.SetPositionAndRotation(_focus - forward * reach, _curRot);
                return;
            }
            float distance = DefaultDistance;
            if (!_locked && !_edit && _cityBounds is Bounds bounds)
            {
                _focus.x = Mathf.Clamp(_focus.x, bounds.min.x, bounds.max.x);
                _focus.z = Mathf.Clamp(_focus.z, bounds.min.z, bounds.max.z);

                float pitch = Mathf.Asin(Mathf.Clamp(-forward.y, -1f, 1f)) * Mathf.Rad2Deg;
                if (pitch < StreetPerspectivePitch)
                {
                    ApplyStreetPerspective(forward, pitch, bounds.max.y + 1f - _focus.y);
                    return;
                }

                // Keep the bottom of the near plane above street geometry at shallow angles.
                float lowerEdge = _cam.orthographicSize * (_curRot * Vector3.up).y;
                float clearance = bounds.max.y + 1f - _focus.y;
                float requiredDistance = _cam.nearClipPlane + (lowerEdge + clearance) / -forward.y;
                distance = Mathf.Max(distance, requiredDistance);
            }
            _cam.orthographic = true;
            _cam.transform.SetPositionAndRotation(_focus - forward * distance, _curRot);
        }

        private void ApplyStreetPerspective(Vector3 forward, float pitch, float clearance)
        {
            float size = _cam.orthographicSize;
            float transitionAngle = StreetPerspectivePitch * Mathf.Deg2Rad;
            float transitionDistance = Mathf.Max(DefaultDistance, _cam.nearClipPlane
                + (size * Mathf.Cos(transitionAngle) + clearance) / Mathf.Sin(transitionAngle));
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(StreetPerspectivePitch, 0f, pitch));
            float distance = Mathf.Lerp(transitionDistance, size / Mathf.Tan(32f * Mathf.Deg2Rad), blend);
            Vector3 position = _focus - forward * distance;
            Vector3 eye = _focus + Vector3.up * .5f;
            position.y = Mathf.Max(position.y, eye.y);

            Vector3 offset = position - eye;
            float reach = offset.magnitude;
            Vector3 direction = offset / reach;
            int count = Physics.SphereCastNonAlloc(eye, .25f, direction, _streetCameraHits, reach,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float unobstructed = reach;
            for (int i = 0; i < count; i++)
            {
                var hit = _streetCameraHits[i];
                if (hit.collider.TryGetComponent<PlaceMarker>(out _))
                    unobstructed = Mathf.Min(unobstructed, Mathf.Max(0f, hit.distance - .15f));
            }
            position = eye + direction * unobstructed;

            // 在切换处保持跟随目标的画面比例，贴近建筑时限制广角变形。
            float depth = Mathf.Max(_cam.nearClipPlane, Vector3.Dot(_focus - position, forward));
            _cam.orthographic = false;
            _cam.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(size / depth) * Mathf.Rad2Deg, 1f, 105f);
            _cam.transform.SetPositionAndRotation(position, _curRot);
        }
    }

    /// <summary>鐜╁灏忎汉 + 杞藉叿銆?/summary>
    public sealed class AvatarView
    {
        private readonly GameObject _root;
        private readonly GameObject _figure;
        private GameObject _commuteVehicle;
        private MotorWheelMotion _commuteWheels;
        private readonly MotorWheelMotion _taxiWheels = new();
        private string _commuteModelId;
        private readonly GameObject _taxi;
        private readonly FigureMotion _motion;
        private readonly GameObject _streetRing;
        private bool _paintedRing;
        private Transform _activityName;
        private string _dressed;

        public Vector3 Position => _root.transform.position;

        internal bool Greet(Transform other)
        {
            if (other == null || !other.gameObject.activeInHierarchy || ShopInteriorView.PlanarDistance(Position, other.position) > 2.2f)
                return false;
            if (!GreetToward(other.position)) return false;
            ShopInteriorView.FaceInteraction(other, Position, FigureInteraction.Greet);
            return true;
        }

        internal bool GreetToward(Vector3 point)
        {
            if (!_motion.PlayInteraction(FigureInteraction.Greet)) return false;
            Vector3 direction = point - Position;
            direction.y = 0;
            if (direction.sqrMagnitude > .0025f) _root.transform.rotation = Quaternion.LookRotation(direction);
            return true;
        }

        private Vector3? _expoPosition;
        public void PresentInExpo(Vector3? target, Quaternion facing,float dt,bool walking = false)
        {
            _motion.PresentationAnimation=target.HasValue;
            if(!target.HasValue){_expoPosition=null;return;}
            _expoPosition=_expoPosition.HasValue?Vector3.MoveTowards(_expoPosition.Value,target.Value,Mathf.Min(dt,.1f)*5):target;
            Vector3 delta=target.Value-_expoPosition.Value;delta.y=0;
            _root.transform.position=_expoPosition.Value;
            _root.transform.rotation=Quaternion.RotateTowards(_root.transform.rotation,delta.sqrMagnitude>.05f?Quaternion.LookRotation(delta):facing,Mathf.Min(dt,.1f)*240);
            _motion.ActivityKind=walking||delta.sqrMagnitude>.05f?null:"expo";
        }

        public AvatarView(Transform parent)
        {
            _root = new GameObject("Player");
            _root.transform.SetParent(parent, false);
            _figure = Prims.Figure(_root.transform, "Figure", ArtDirection.Clay, new Color(0.95f, 0.8f, 0.65f), 1.1f, FigureAppearance.Player);
            _motion = _figure.GetComponent<FigureMotion>();
            _streetRing = Prims.Shape(PrimitiveType.Cylinder, _root.transform, "Ring", new Vector3(0, 0.03f, 0), new Vector3(1.4f, 0.01f, 1.4f), Mats.Unlit(new Color(1f, 0.85f, 0.2f, 0.6f)));

            _taxi = VehiclePropArt.Car(_root.transform, "taxi", ArtDirection.Hex("DAB044"), _taxiWheels).gameObject;
        }

        public void Update(GameSession s, float dt, StreetWorldBuilder streets = null,
            Vector3? roomPosition = null, Vector3 roomFacing = default, bool seatedInBar = false,
            bool onAmusementRide = false, bool hidden = false)
        {
            bool publicSpace=roomPosition.HasValue || s.CurrentPlace!=null&&((s.CurrentPlace.Business??"").StartsWith("venue_",System.StringComparison.Ordinal)||((s.CurrentPlace.Business=="服装"||s.IsCityActivityVenue(s.CurrentPlace))&&s.ShopAt(s.CurrentPlace.Id)==null));
            publicSpace |= s.RunningCityActivity != null && s.RunningCityActivity.VenueId == s.CurrentPlace?.Id;
            bool nightRide = s.RunningCityActivity?.DefinitionId == "race_night";
            bool visible = !hidden && !onAmusementRide && (s.CurrentPlace == null || publicSpace) && !GameSession.IsVenueFootball(s.RunningCityActivity);
            _root.SetActive(visible);
            if (!visible) return;
            if (_dressed != s.EquippedOutfit)
            {
                _dressed = s.EquippedOutfit;
                Prims.Dress(_figure, _dressed);
            }

            Vector3 p = roomPosition ?? streets?.StreetPosition(s.PlayerPosition) ?? StreetWorldBuilder.ToWorld(s.PlayerPosition);
            _root.transform.position = p;
            bool nearOldHome = !publicSpace && streets != null && streets.IsOldQuarterStreet(p);
            if (nearOldHome != _paintedRing)
            {
                _paintedRing = nearOldHome;
                float width = nearOldHome ? .90f : 1.4f;
                _streetRing.transform.localScale = new Vector3(width,.01f,width);
                _streetRing.GetComponent<Renderer>().sharedMaterial = nearOldHome
                    ? Resources.Load<Material>("OldQuarter/Footmark")
                    : Mats.Unlit(new Color(1f,.85f,.2f,.6f));
            }
            var activity=publicSpace?s.RunningCityActivity:null;
            _motion.ActivityKind=activity!=null?s.CityActivityService(activity)?.LogicalId??s.CityActivityService(activity)?.Id:null;
            _motion.ActivityOption=activity?.ServiceChoice??-1;
            bool atFixture = seatedInBar
                ? CityVenueView.TryRoomSpot(s.CurrentPlace, streets, LeisureRoomLayout.BarPlayerSeat, out var feet, out var facing, out float seatHeight)
                : CityVenueView.TryActivitySpot(s, streets, 0, out feet, out facing, out seatHeight);
            _streetRing.SetActive(!atFixture);
            if (seatedInBar && activity == null) _motion.SetVenueRefreshment(seatHeight, null, null, LeisureRoomLayout.BarPlayerSeat);
            else CityVenueView.SetActivitySeat(_motion, s.CurrentPlace, seatHeight, 0);
            _motion.Seated=!atFixture && activity!=null&&s.City.GetPlace(activity.VenueId).Business=="venue_restaurant";
            if(activity!=null)
            {
                foreach(var participant in activity.Participants)
                {
                    var person=s.CityPersonState(participant.PersonId);if(person==null)continue;
                    Vector3 face=new Vector3((float)person.X,0,(float)person.Y)-p;face.y=0;
                    if(face.sqrMagnitude>.01f)_root.transform.rotation=Quaternion.LookRotation(face.normalized);
                    break;
                }
                if(_activityName==null)
                {
                    _activityName=new GameObject("ActivityPlayerName").transform;_activityName.SetParent(_root.transform,false);_activityName.localPosition=Vector3.up*1.9f;
                    Prims.SignText(_activityName,"我",Vector3.zero,1,.38f,ArtDirection.Cream);
                }
            }
            if(_activityName!=null){_activityName.gameObject.SetActive(activity!=null && s.CurrentPlace?.Business is not ("venue_restaurant" or "venue_bar"));_activityName.rotation=CameraRig.Rotation;}
            if (atFixture)
            {
                _root.transform.SetPositionAndRotation(feet, facing);
            }
            else if (roomPosition.HasValue)
            {
                _root.transform.rotation = Quaternion.Slerp(_root.transform.rotation, Quaternion.LookRotation(roomFacing),
                    1f - Mathf.Exp(-dt * 12f));
            }
            else if (s.IsWalking)
            {
                var dir = s.Trip != null ? new Vector3((float)s.Trip.DirX, 0, (float)s.Trip.DirY) : new Vector3((float)s.HeadingX, 0, (float)s.HeadingY);
                if (dir.sqrMagnitude > 0.01f)
                    _root.transform.rotation = Quaternion.Slerp(_root.transform.rotation, Quaternion.LookRotation(dir), 1f - Mathf.Exp(-dt * 12f));
            }

            VehicleKind v = s.Vehicle;
            string modelId=nightRide?s.NightRideModelId:s.CommuteMotorModelId(v);
            if(modelId!=_commuteModelId)
            {
                if(_commuteVehicle!=null)Object.Destroy(_commuteVehicle);
                _commuteModelId=modelId;
                var model=MotorCatalog.Get(modelId);
                _commuteWheels = null;
                _commuteVehicle=model==null?null:MotorVisual.BuildDriven(_root.transform,model,MotorVisual.Paint(model.Id),out _commuteWheels,false).gameObject;
            }
            if(_commuteVehicle!=null)_commuteVehicle.SetActive(!publicSpace || nightRide);
            _taxi.SetActive(v == VehicleKind.Taxi && s.Trip != null);
            if (_taxi.activeSelf && dt > 0 && s.IsWalking)
                AmbientFx.Exhaust(_taxi.transform.position - _root.transform.forward * 1.9f + Vector3.up * .3f, 9f);
            bool ridingScooter = _commuteVehicle != null && (nightRide || !publicSpace && (v == VehicleKind.EBike || v == VehicleKind.Tricycle));
            _figure.SetActive(ridingScooter || publicSpace || (!(v == VehicleKind.Taxi && s.Trip != null) && v != VehicleKind.Car && v != VehicleKind.Van));
            _motion.LocomotionEnabled = !atFixture && !nightRide && !ridingScooter && (publicSpace || v is VehicleKind.Walk or VehicleKind.Taxi or VehicleKind.EBike);
            if (nightRide)
            {
                var route = activity.PlayerVenueRoute;
                double now = s.Clock.Now.TotalMinutes + s.Time.FractionalMinute;
                _root.transform.position = StreetWorldBuilder.ToWorld(route.Position(now));
                Vector3 direction = StreetWorldBuilder.ToWorld(route.Position(now + 1)) - _root.transform.position;
                if (direction.sqrMagnitude > .001f) _root.transform.rotation = Quaternion.LookRotation(direction);
            }
            _figure.transform.localPosition = Vector3.zero;
            _motion.SetScooterPose(ridingScooter ? _commuteVehicle.transform : null);
            if (_commuteVehicle != null && _commuteVehicle.activeSelf && s.IsWalking && dt > 0)
                _commuteWheels?.Advance(_root.transform.position, _root.transform.forward);
            else _commuteWheels?.ResetTracking();
            if (_taxi.activeSelf && s.IsWalking && dt > 0)
                _taxiWheels.Advance(_root.transform.position, _root.transform.forward);
            else _taxiWheels.ResetTracking();
        }
    }

    /// <summary>浜よ涓庤閲庢墖褰€?/summary>
    public sealed class PoliceView
    {
        private readonly List<(Officer o, GameObject go, MeshRenderer cone, FigureMotion motion)> _items = new List<(Officer, GameObject, MeshRenderer, FigureMotion)>();
        private static Material _calm, _alarm;
        private static Mesh _beam;

        private static void PrepareFlashlightBeam()
        {
            if (_beam != null) return;
            float range = (float)Officer.SightRange;
            _beam = Prims.Fan(range, (float)Officer.SightHalfAngleDeg);
            var points = _beam.vertices;
            var uv = new Vector2[points.Length];
            for (int i = 1; i < points.Length; i++)
            {
                uv[i] = new Vector2(points[i].x / (2 * range) + .5f, points[i].z / range);
                points[i].y = -.88f;
            }
            uv[0] = new Vector2(.5f, 0);
            _beam.vertices = points;
            _beam.uv = uv;
            _beam.RecalculateBounds();
            _beam.RecalculateNormals();

            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                { name = "Patrol beam falloff", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            float spread = Mathf.Tan((float)Officer.SightHalfAngleDeg * Mathf.Deg2Rad);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float z = (y + .5f) / size, across = (2 * x + 1f) / size - 1;
                float edge = Mathf.Clamp01(1 - Mathf.Abs(across) / (z * spread));
                float fade = Mathf.Clamp01(1 - Mathf.Sqrt(z*z + across*across));
                pixels[y * size + x] = new Color32(255,255,255,(byte)(255 * edge * fade));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _calm = new Material(Mats.Unlit(new Color(1f, .91f, .62f, .32f)));
            _alarm = new Material(Mats.Unlit(new Color(1f, .32f, .18f, .55f)));
            _calm.mainTexture = texture;
            _alarm.mainTexture = texture;
        }

        private readonly StreetWorldBuilder _streets;

        public PoliceView(Transform parent, PoliceSystem police, StreetWorldBuilder streets)
        {
            _streets = streets;
            PrepareFlashlightBeam();
            foreach (Officer o in police.Officers)
            {
                GameObject go = Prims.FigureForPerson(parent, "Officer_" + o.RouteId, new Color(0.15f, 0.25f, 0.55f),
                    new Color(0.9f, 0.75f, 0.6f), 1.1f, "service_officer");
                var coneGo = new GameObject("Cone");
                var motion = go.GetComponent<FigureMotion>();
                coneGo.transform.SetParent(motion.EquipPatrolLamp(), false);
                coneGo.transform.localPosition = Vector3.forward * .165f;
                coneGo.AddComponent<MeshFilter>().sharedMesh = _beam;
                var mr = coneGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _calm;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _items.Add((o, go, mr, motion));
            }
        }

        public void Update(bool streetVisible, float dt)
        {
            foreach (var (o, go, cone, motion) in _items)
            {
                bool show = streetVisible && o.State != OfficerState.OffDuty;
                bool entering = !go.activeSelf;
                go.SetActive(show);
                if (!show) continue;
                go.transform.position = _streets.StreetPosition(o.Position);
                var dir = new Vector3((float)o.DirX, 0, (float)o.DirY);
                if (dir.sqrMagnitude > 0.01f)
                {
                    var facing = Quaternion.LookRotation(dir);
                    motion.PatrolFacing = facing;
                    go.transform.rotation = entering ? facing : Quaternion.RotateTowards(go.transform.rotation, facing, 300f * dt);
                }
                cone.sharedMaterial = o.State == OfficerState.Chase ? _alarm : _calm;
                cone.gameObject.SetActive(o.State != OfficerState.Cooldown);
            }
        }
    }

}
