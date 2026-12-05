using System;
using System.Collections.Generic;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PCShopSell.Game.Runtime
{
    public sealed partial class ShopInteriorView
    {
        private readonly List<GameObject> _shopCeilingLampMeshes = new List<GameObject>();
        private bool _ceilingMeshesHidden;

        public void SetCeilingMeshesHidden(bool hidden)
        {
            if (_ceilingMeshesHidden == hidden) return;
            _ceilingMeshesHidden = hidden;
            foreach (var mesh in _shopCeilingLampMeshes) mesh.SetActive(!hidden);
        }

        private sealed class PetActor
        {
            public GameObject Figure;
            public Transform Head, Tail, GroundShade;
            public Transform[] Legs;
            public bool Dog;
            public float HeadRestY, WalkWeight, WanderSpeed;
            public readonly PetSceneModels.Gait Gait = new PetSceneModels.Gait();
        }

        private readonly Dictionary<long, PetActor> _petActors = new Dictionary<long, PetActor>();
        private readonly List<long> _retiredPets = new List<long>();
        private readonly Dictionary<string, GameObject> _petOwners = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, NpcRoute> _petOwnerRoutes = new Dictionary<string, NpcRoute>();
        private readonly Dictionary<string,PetStay> _petOwnersHere = new Dictionary<string,PetStay>();
        private readonly List<string> _retiredPetOwners = new List<string>();
        private Rect _petArea;
        private float _petTime, _petActionTime, _petActionDuration;
        private float _petVoiceIn = 4f;
        private string _petAction;
        private long _petActionId;
        private Vector3 _petActionStart, _petActionMeeting, _petActionTarget, _petBallLaunch;
        private Vector3 _petEntrance, _petEntranceForward;
        private List<Vector3> _petApproach;
        private Action _petApproachFinished;
        private PlacedFurniture _borrowedPetToy;
        private int _petApproachIndex;
        private bool _petAtEntrance;
        private bool _petBallReleased;
        private bool _petReachLeft;
        private FigureMotion _petOwnerMotion;
        private GameObject _heldPetToy, _petSelection, _toyOnStand, _petBeingDroppedOff;
        private long _dropOffId = -1;
        private int _petCareDecorVersion = -1;
        private readonly Transform[] _petCareProps = new Transform[4], _petCareFill = new Transform[4];
        private Transform _usedLitter;

        public bool PetHousePresent { get; private set; }
        public bool NearPetHouse => PetHousePresent && PetHouseDistance(OwnerWorld) < 1.13f;
        public Vector3 PetHouseWorld => _root.TransformPoint(new Vector3(_petArea.center.x,.5f,_petArea.center.y));
        public float PetCameraSize => Mathf.Clamp(Mathf.Max(_petArea.width*.55f,_petArea.height*.72f),1.85f,3.65f);
        public bool PetActionPlaying => _petApproach != null || _petActionTime < _petActionDuration;

        public void SetPetReachSide(Vector3 towardsCamera)
        {
            Vector3 facing = FlatPetDirection(PetHouseWorld - OwnerWorld);
            _petReachLeft = Vector3.Dot(towardsCamera, Vector3.Cross(Vector3.up, facing)) < 0;
        }

        private float PetHouseDistance(Vector3 world)
        {
            Vector3 p = _root.InverseTransformPoint(world);
            var closest = new Vector3(Mathf.Clamp(p.x,_petArea.xMin,_petArea.xMax),0,Mathf.Clamp(p.z,_petArea.yMin,_petArea.yMax));
            return Vector3.Distance(new Vector3(p.x,0,p.z),closest);
        }

        private void UpdatePetBoardingView(GameSession session, float realDt)
        {
            var shop = session.CurrentShop;
            if (!session.IsPetShop(shop) && _petActors.Count == 0 && _petOwners.Count == 0 && !PetHousePresent) return;
            var house = session.InPlayerShop ? session.PetHouse(shop) : null;
            PetHousePresent = house != null;
            if (house == null)
            {
                _petVoiceIn = 4f;
                foreach (var actor in _petActors.Values) Kill.It(actor.Figure);
                foreach (var owner in _petOwners.Values) Kill.It(owner);
                _petActors.Clear();
                _petOwners.Clear();
                _petOwnerRoutes.Clear();
                _petOwnersHere.Clear();
                RemoveDropOffVisual();
                EndPetInteraction();
                return;
            }
            var def = FurnitureCatalog.Get(house.Id);
            var bounds = RoomPlanner.Footprint(session.ShopRoom,def,house);
            _petArea = Rect.MinMaxRect((float)bounds.MinX,(float)bounds.MinZ,(float)bounds.MaxX,(float)bounds.MaxZ);
            _petEntranceForward = Quaternion.Euler(0, 90f * house.Rot, 0) * Vector3.forward;
            _petEntrance = new Vector3((float)house.X, 0, (float)house.Z) - _petEntranceForward * ((float)def.Depth * .5f);
            var stays = session.PetGuests(shop);
            if (stays.Count == 0) _petVoiceIn = 4f;
            else if (session.Time.IsRunning && !PetActionPlaying)
            {
                // 按现实时间控制间隔，加速游戏和增加宠物数量都不会刷屏式叠叫。
                _petVoiceIn -= realDt;
                if (_petVoiceIn <= 0)
                {
                    var vocalPet = stays[Random.Range(0, stays.Count)];
                    SoundFx.Play(vocalPet.Dog ? Sfx.DogBark : Sfx.CatMeow);
                    _petVoiceIn = Random.Range(12f, 24f);
                }
            }
            UpdatePetCareProps(session,house,shop);
            _petTime += session.Time.IsRunning ? realDt : 0;
            if (PetActionPlaying && !UpdatePetApproach(realDt))
            {
                _petActionTime = Mathf.Min(_petActionDuration, _petActionTime + realDt);
                if (_petActionTime >= _petActionDuration && _borrowedPetToy != null)
                {
                    var station = _borrowedPetToy;
                    _borrowedPetToy = null;
                    WalkToPetToy(station, () => HoldPetToy(null));
                }
            }
            float idleDt = session.Time.IsRunning ? realDt : 0;
            for (int i = 0; i < stays.Count; i++)
            {
                var stay = stays[i];
                if (!_petActors.TryGetValue(stay.Id,out var actor))
                {
                    var figure = PetSceneModels.BuildAnimal(_root,stay.Dog,stay.Coat,out var head,out var tail,out var legs);
                    // Re-enter the pen with each guest already on its own leg of the wander route.
                    float cycle = PetIdleCycle(i);
                    float beat = Mathf.Floor(cycle);
                    Vector3 from = PetIdleTarget(i, beat - 1);
                    Vector3 to = PetIdleTarget(i, beat);
                    figure.transform.localPosition = Vector3.Lerp(from, to, Mathf.Clamp01((cycle - beat) * 2f));
                    figure.transform.localRotation = Quaternion.LookRotation(FlatPetDirection(to - from));
                    actor = new PetActor { Figure = figure, GroundShade=PetSceneModels.AddGroundShade(figure.transform,stay.Dog), Dog = stay.Dog, Head = head, HeadRestY = head.localPosition.y, Tail = tail, Legs = legs };
                    _petActors.Add(stay.Id,actor);
                }
                UpdatePetPose(stay.Id,actor,i,realDt,idleDt);
            }
            _retiredPets.Clear();
            foreach (long id in _petActors.Keys)
            {
                bool exists = false;
                foreach (var stay in stays) if (stay.Id == id) { exists = true; break; }
                if (!exists) _retiredPets.Add(id);
            }
            foreach (long id in _retiredPets)
            {
                Kill.It(_petActors[id].Figure);
                _petActors.Remove(id);
                if (id == _petActionId)
                {
                    EndPetInteraction();
                }
            }
            UpdatePetOwnerPose(realDt);
            UpdateHeldToy();
            UpdatePetOwners(session,shop,stays,realDt);
        }

        private void UpdatePetCareProps(GameSession session,PlacedFurniture house,OwnedShop shop)
        {
            if (_petCareDecorVersion != _decor.Version)
            {
                _petCareDecorVersion = _decor.Version;
                foreach (var entry in _decor.Entries)
                {
                    if (!ReferenceEquals(entry.Placed,house)) continue;
                    foreach (var action in GameSession.PetCareActions)
                    {
                        int i = (int)action;
                        _petCareProps[i] = entry.Go.transform.Find(action.ToString());
                        _petCareFill[i] = _petCareProps[i]?.Find("Fill");
                    }
                    _usedLitter = _petCareProps[(int)PetCareAction.Litter]?.Find("Used");
                    break;
                }
            }
            foreach (var action in GameSession.PetCareActions)
            {
                int i = (int)action;
                bool done = session.PetCareDoneToday(shop,action);
                if (action == PetCareAction.Litter)
                {
                    bool used = !done && session.HasPetsForCare(shop,action);
                    if (_usedLitter != null && _usedLitter.gameObject.activeSelf != used) _usedLitter.gameObject.SetActive(used);
                }
                else if (_petCareFill[i] != null && _petCareFill[i].gameObject.activeSelf != done)
                    _petCareFill[i].gameObject.SetActive(done);
            }
        }

        public bool TryPickPetCare(Ray ray,out PetCareAction action,out float nearest)
        {
            action = default;
            nearest = float.MaxValue;
            foreach (var candidate in GameSession.PetCareActions)
            {
                var prop = _petCareProps[(int)candidate];
                if (prop == null) continue;
                float width = candidate == PetCareAction.Litter ? .46f : .32f;
                if (!new Bounds(prop.position,new Vector3(width,.16f,width)).IntersectRay(ray,out float distance) || distance >= nearest) continue;
                action = candidate;
                nearest = distance;
            }
            return nearest < float.MaxValue;
        }

        public bool TryPetCarePoint(PetCareAction action, out Vector3 point)
        {
            var prop = _petCareProps[(int)action];
            point = prop == null ? default : prop.position + Vector3.up * .35f;
            return prop != null;
        }

        public bool TryPetNamePoint(long id, out Vector3 point)
        {
            bool found = _petActors.TryGetValue(id, out var actor);
            point = found ? actor.Head.position + Vector3.up * .24f : default;
            return found;
        }

        public Vector3 PetToyPoint(PlacedFurniture toy) =>
            _root.TransformPoint(new Vector3((float)toy.X, .55f, (float)toy.Z));

        private Vector3 ClampToPetArea(Vector3 p) => new Vector3(
            Mathf.Clamp(p.x,_petArea.xMin+.33f,_petArea.xMax-.33f),p.y,
            Mathf.Clamp(p.z,_petArea.yMin+.40f,_petArea.yMax-.54f));

        private static float PetEase(float t, float start, float end) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, t));

        private static Vector3 FlatPetDirection(Vector3 direction)
        {
            direction.y = 0;
            return direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.forward;
        }

        private float PetIdleCycle(int slot) => _petTime / (4.8f + .49f * (slot % 3)) + slot * .61f;

        private Vector3 PetIdleTarget(int slot, float beat)
        {
            int columns = _petArea.width < 3.4f ? 3 : 4;
            float x = Mathf.Lerp(_petArea.xMin+.42f,_petArea.xMax-.42f,(slot%columns+.5f)/columns);
            float z = Mathf.Lerp(_petArea.yMin+.55f,_petArea.yMax-.63f,(slot/columns+.5f)/3f);
            // Each guest keeps its own lane; longer steps alternate with a pause to investigate.
            float depth = Mathf.Min(.51f, _petArea.height * .19f);
            float across = Mathf.Min(.29f, _petArea.width / (columns * 3.4f));
            float along = Mathf.Repeat(beat + slot, 2) < 1 ? 1 : -1;
            return ClampToPetArea(new Vector3(x + Mathf.Cos(beat * 1.6f + slot) * across,
                .067f, z + along * depth));
        }

        private void UpdatePetPose(long id, PetActor actor, int slot, float dt, float idleDt)
        {
            var figure = actor.Figure.transform;
            var previous = figure.localPosition;
            var previousFacing = figure.localRotation;
            bool acting = id == _petActionId && PetActionPlaying && _petApproach == null;
            float t = acting ? _petActionTime / _petActionDuration : 0;
            float paw = 0, headPitch = 0, headTilt = 0;
            Vector3 idleTarget = PetIdleTarget(slot, Mathf.Floor(PetIdleCycle(slot)));
            float moveDt = idleDt;
            if (!acting && PetActionPlaying && _petApproach == null)
            {
                Vector3 away = idleTarget - _petActionMeeting;
                if (away.sqrMagnitude < .68f * .68f)
                {
                    idleTarget = ClampToPetArea(_petActionMeeting + FlatPetDirection(away) * .72f);
                    moveDt = dt;
                }
            }
            Vector3 aim = idleTarget - previous;
            float heading = Vector3.Dot(figure.localRotation * Vector3.forward, aim.normalized);
            float speedLimit = (actor.Dog ? .56f : .44f) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, .95f, heading));
            float desiredSpeed = Mathf.Min(speedLimit, Mathf.Sqrt(2f * aim.magnitude));
            actor.WanderSpeed = Mathf.MoveTowards(actor.WanderSpeed, desiredSpeed, moveDt * 1.3f);
            Vector3 next = Vector3.MoveTowards(previous, idleTarget, moveDt * actor.WanderSpeed);
            Vector3 direction = next - previous;
            if (acting)
            {
                Vector3 owner = _owner.transform.localPosition;
                if (_petAction == PetShopCatalog.Ball)
                {
                    Vector3 chase = FlatPetDirection(_petActionTarget - _petActionStart);
                    Vector3 pickup = ClampToPetArea(_petActionTarget - chase * .36f);
                    float returning = PetEase(t, .66f, .94f);
                    next = Vector3.Lerp(Vector3.Lerp(_petActionStart, pickup, PetEase(t, .23f, .60f)), _petActionMeeting, returning);
                    direction = t < .66f ? chase : FlatPetDirection(owner - next);
                    headPitch = 32f * PetEase(t, .51f, .62f) * (1 - PetEase(t, .64f, .75f));
                }
                else
                {
                    next = Vector3.Lerp(_petActionStart, _petActionMeeting, PetEase(t, 0, .34f));
                    direction = owner - next;
                    if (_petAction == PetShopCatalog.Wand)
                    {
                        Vector3 sideways = Vector3.Cross(Vector3.up, FlatPetDirection(_petActionMeeting - owner));
                        float track = PetEase(t, .26f, .40f) * (1 - PetEase(t, .87f, 1));
                        next += sideways * (Mathf.Sin(t * 17f) * .13f * track);
                        paw = Mathf.Sin(t * 26f) * track;
                        next.y += Mathf.Abs(paw) * .043f;
                        headPitch = -13f * track;
                    }
                    else
                    {
                        float touch = PetEase(t, .31f, .46f) * (1 - PetEase(t, .78f, 1));
                        headPitch = -9f * touch;
                        headTilt = Mathf.Sin(t * 16f) * 8f * touch;
                    }
                }
            }
            // Idle turns follow the target direction even when a single frame covers only millimetres.
            if (!acting) direction = idleTarget - previous;
            direction.y = 0;
            if (direction.sqrMagnitude > .000001f)
                figure.localRotation = Quaternion.RotateTowards(figure.localRotation, Quaternion.LookRotation(direction), (acting ? dt * 650f : moveDt * 155f));
            if (!acting && direction.sqrMagnitude > .000001f)
            {
                float alignment = Vector3.Dot(figure.localRotation * Vector3.forward, direction.normalized);
                next = Vector3.Lerp(previous, next, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.65f, .98f, alignment)));
            }
            figure.localPosition = next;
            actor.GroundShade.localPosition=Vector3.up*(.069f-next.y);
            float distance = Vector2.Distance(new Vector2(next.x, next.z), new Vector2(previous.x, previous.z));
            float pivotTravel = Quaternion.Angle(previousFacing, figure.localRotation) * Mathf.Deg2Rad * (actor.Dog ? .15f : .12f);
            distance = Mathf.Max(distance, pivotTravel);
            float poseDt = acting ? dt : moveDt;
            float walk = acting && _petAction == PetShopCatalog.Wand && t >= .34f ? 0
                : Mathf.Clamp01(distance / Mathf.Max(.001f, poseDt * .45f));
            actor.WalkWeight = Mathf.MoveTowards(actor.WalkWeight, walk, poseDt * 9);
            float idle = _petTime + slot * .7f;
            float resting = acting ? 0 : 1 - actor.WalkWeight;
            float moment = Mathf.Repeat(idle + slot * 1.81f, actor.Dog ? 6.6f : 7.3f);
            float curious = PetEase(moment, .28f, .81f) * (1 - PetEase(moment, 1.65f, 2.18f)) * resting;
            float sniff = PetEase(moment, 2.48f, 3.1f) * (1 - PetEase(moment, 4.02f, 4.6f)) * resting;
            float groom = actor.Dog ? 0 : PetEase(moment, 5.0f, 5.58f) * (1 - PetEase(moment, 6.47f, 6.9f)) * resting;
            headPitch += sniff * (24f + 4f * Mathf.Sin(moment * 10f)) + groom * 19f - curious * 7f;
            headTilt += curious * (actor.Dog ? 15f : -9f) + groom * 13f;
            var headPosition = actor.Head.localPosition;
            headPosition.y = actor.HeadRestY - Mathf.Max(0, headPitch) * .0012f;
            actor.Head.localPosition = headPosition;
            float lead = acting || aim.sqrMagnitude < .0001f ? 0 : Mathf.Clamp(Vector3.SignedAngle(figure.localRotation * Vector3.forward, aim, Vector3.up), -24f, 24f);
            actor.Head.localRotation = Quaternion.Euler(headPitch + Mathf.Sin(idle * 2.1f) * 1.6f,
                lead + curious * 14f, headTilt);
            float wagTime = acting ? _petActionTime : idle;
            float wag = actor.Dog ? (acting ? 39f : 7f + curious * 19f) : 9f;
            actor.Tail.localRotation = Quaternion.Euler(Mathf.Sin(idle * 2f) * 5f,
                Mathf.Sin(wagTime * (actor.Dog ? 7f : 2.3f)) * wag, 0);
            paw += groom * (.73f + .17f * Mathf.Sin(moment * 9f));
            actor.Gait.Advance(actor.Legs, actor.Dog, poseDt, paw);
        }

        private void UpdatePetOwners(GameSession session, OwnedShop shop, IReadOnlyList<PetStay> stays, float dt)
        {
            _petOwnersHere.Clear();
            var offer = session.PetBoarding(shop)?.Offer;
            int index = 0;
            if (session.PetOwnerHere(shop,offer)) Show(offer);
            foreach (var stay in stays)
                if (session.Clock.Now.TotalMinutes >= stay.NextVisitAt && session.PetOwnerHere(shop,stay)) Show(stay);
            _retiredPetOwners.Clear();
            foreach (var id in _petOwners.Keys) if (!_petOwnersHere.ContainsKey(id)) _retiredPetOwners.Add(id);
            foreach (var id in _retiredPetOwners)
            {
                Kill.It(_petOwners[id]);
                _petOwners.Remove(id);
                _petOwnerRoutes.Remove(id);
            }
            if (offer != null && _petOwnersHere.ContainsKey(offer.OwnerId))
            {
                if (_dropOffId != offer.Id)
                {
                    RemoveDropOffVisual();
                    _petBeingDroppedOff = PetSceneModels.BuildAnimal(_root,offer.Dog,offer.Coat,out _,out _,out _);
                    _dropOffId = offer.Id;
                }
                var owner = _petOwners[offer.OwnerId].transform;
                _petBeingDroppedOff.transform.position = ClampIndoorNpc(owner.position + owner.rotation*Vector3.right*.36f);
                _petBeingDroppedOff.transform.localRotation = owner.localRotation;
            }
            else RemoveDropOffVisual();

            void Show(PetStay stay)
            {
                _petOwnersHere.Add(stay.OwnerId,stay);
                if (!_petOwners.TryGetValue(stay.OwnerId,out var actor))
                {
                    actor = Prims.FigureForPerson(_root,"PetOwner_"+stay.OwnerId,new Color(.43f,.56f,.67f),
                        new Color(.91f,.74f,.58f),.93f, stay.OwnerId);
                    actor.AddComponent<CityPersonMarker>().PersonId = stay.OwnerId;
                    CityNpcClothing.Apply(actor,session,stay.OwnerId);
                    actor.transform.localPosition = new Vector3(_doorX,0,1.15f);
                    _petOwners.Add(stay.OwnerId,actor);
                    _petOwnerRoutes.Add(stay.OwnerId,new NpcRoute());
                }
                Vector3 counter = _root.InverseTransformPoint(CounterWorld);
                var target = new Vector3(Mathf.Clamp(counter.x+.55f+index*.42f,.45f,Width-.45f),0,Mathf.Clamp(counter.z-.95f,.62f,Depth-.62f));
                MoveNpc(actor.transform,_petOwnerRoutes[stay.OwnerId],_root.TransformPoint(target),dt*3,true);
                index++;
            }
        }

        public PetStay NearbyPetOwner(out Vector3 world)
        {
            world = default;
            PetStay nearest = null;
            float limit = 1.3f*1.3f;
            foreach (var pair in _petOwnersHere)
            {
                Vector3 position = _petOwners[pair.Key].transform.position;
                float distance = (OwnerWorld-position).sqrMagnitude;
                if (distance >= limit) continue;
                nearest = pair.Value;
                world = position+Vector3.up*1.35f;
                limit = distance;
            }
            return nearest;
        }

        private void RemoveDropOffVisual()
        {
            if (_petBeingDroppedOff != null) Kill.It(_petBeingDroppedOff);
            _petBeingDroppedOff = null;
            _dropOffId = -1;
        }

        public long PickPet(Ray ray,out float nearest)
        {
            long hit = -1;
            nearest = float.MaxValue;
            foreach (var pair in _petActors)
            {
                var bounds = new Bounds(pair.Value.Figure.transform.position+Vector3.up*.25f,new Vector3(.68f,.62f,.70f));
                if (bounds.IntersectRay(ray,out float distance) && distance < nearest) { nearest = distance; hit = pair.Key; }
            }
            return hit;
        }

        public void MarkPet(long id)
        {
            if (!_petActors.TryGetValue(id,out var actor))
            {
                if (_petSelection != null) _petSelection.SetActive(false);
                return;
            }
            if (_petSelection == null)
            {
                _petSelection = new GameObject("SelectedPet");
                _petSelection.transform.SetParent(_root, false);
                var ring = _petSelection.AddComponent<LineRenderer>();
                ring.useWorldSpace = false;
                ring.loop = true;
                ring.startWidth = ring.endWidth = .023f;
                ring.sharedMaterial = Mats.Unlit(new Color(.96f, .71f, .27f));
                ring.positionCount = 36;
                for (int i = 0; i < ring.positionCount; i++)
                {
                    float angle = i * (2 * Mathf.PI / ring.positionCount);
                    ring.SetPosition(i, new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * .32f);
                }
            }
            _petSelection.SetActive(true);
            _petSelection.transform.localPosition = new Vector3(actor.Figure.transform.localPosition.x, .072f, actor.Figure.transform.localPosition.z);
        }

        public void HoldPetToy(string toy, PlacedFurniture station = null)
        {
            if (_toyOnStand != null) _toyOnStand.SetActive(true);
            _toyOnStand = null;
            if (_heldPetToy != null) Kill.It(_heldPetToy);
            _heldPetToy = toy != null ? PetSceneModels.BuildToy(_root, PetShopCatalog.IsDogToy(toy), PetShopCatalog.ToyTier(toy)) : null;
            if (station != null)
                foreach (var entry in _decor.Entries)
                    if (ReferenceEquals(entry.Placed,station))
                    {
                        _toyOnStand = entry.Go.transform.Find(PetShopCatalog.IsDogToy(toy) ? "SoftBall" : "Wand")?.gameObject;
                        if (_toyOnStand != null) _toyOnStand.SetActive(false);
                        break;
                    }
            UpdateHeldToy();
        }

        private FigureMotion PetOwnerMotion => _petOwnerMotion ??= _owner.GetComponent<FigureMotion>();

        private bool AtPetEntrance(Vector3 position)
        {
            Vector3 offset = position - _petEntrance;
            float distance = -Vector3.Dot(offset, _petEntranceForward);
            Vector3 sideways = Vector3.Cross(Vector3.up, _petEntranceForward);
            return distance >= .33f && distance <= .54f && Mathf.Abs(Vector3.Dot(offset, sideways)) <= .13f;
        }

        private bool UpdatePetApproach(float dt)
        {
            if (_petApproach == null) return false;
            bool moving = CityRoomRoute.Advance(_petApproach, ref _petApproachIndex, _owner.transform, dt, 2.5f, _moveAlongRoute);
            if (moving && _petApproachIndex < _petApproach.Count) return true;
            _petApproach = null;
            var finished = _petApproachFinished;
            _petApproachFinished = null;
            finished?.Invoke();
            return true;
        }

        private void UpdatePetOwnerPose(float dt)
        {
            if (_petOwnerMotion?.InteractionPlaying == true) return;
            if (_petApproach != null)
            {
                _petOwnerMotion?.ClearReachPose();
                return;
            }
            if (!PetActionPlaying || !_petActors.TryGetValue(_petActionId, out var actor))
            {
                if (_heldPetToy != null)
                {
                    var tr = _owner.transform;
                    PetOwnerMotion.SetReachPose(tr.TransformPoint(new Vector3(_petReachLeft ? -.24f : .24f, .82f, .36f)),
                        .88f, 0, _petReachLeft);
                }
                else _petOwnerMotion?.ClearReachPose();
                return;
            }

            float t = _petActionTime / _petActionDuration;
            Transform owner = _owner.transform;
            Vector3 look = _petAction == PetShopCatalog.Ball && t < .64f ? _petActionTarget : _petActionMeeting;
            Vector3 forward = FlatPetDirection(look - owner.localPosition);
            float stanceAngle = _petAction == PetShopCatalog.Ball ? 0 : _petReachLeft ? 8 : -8;
            Vector3 stance = Quaternion.AngleAxis(stanceAngle, Vector3.up) * forward;
            owner.localRotation = Quaternion.RotateTowards(owner.localRotation, Quaternion.LookRotation(stance), dt * 620f);
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 handSide = _petReachLeft ? -right : right;
            Vector3 handTarget = owner.localPosition + handSide * .22f + forward * .36f + Vector3.up * .84f;
            float crouch = 0, weight = .9f;
            switch (_petAction)
            {
                case PetShopCatalog.Ball:
                    float throwSwing = PetEase(t, .10f, .25f);
                    var release = owner.localPosition + forward * Mathf.Lerp(-.27f, .55f, throwSwing) + handSide * .28f
                        + Vector3.up * Mathf.Lerp(1.13f, .94f, throwSwing);
                    handTarget = Vector3.Lerp(handTarget, release, PetEase(t, 0, .10f) * (1 - PetEase(t, .29f, .49f)));
                    float receive = PetEase(t, .77f, .90f) * (1 - PetEase(t, .96f, 1));
                    if (_petAtEntrance)
                    {
                        handTarget = Vector3.Lerp(handTarget, _root.InverseTransformPoint(actor.Head.TransformPoint(new Vector3(0,-.055f,.17f))), receive);
                        crouch = .82f * receive;
                    }
                    break;
                case PetShopCatalog.Wand:
                    float tease = PetEase(t, .16f, .35f) * (1 - PetEase(t, .84f, 1));
                    Vector3 wandHand = _petAtEntrance
                        ? _petActionMeeting - forward * .40f + Vector3.up * (.52f + Mathf.Sin(t * 26f) * .045f)
                        : handTarget + Vector3.up * .18f;
                    handTarget = Vector3.Lerp(handTarget, wandHand + right * (Mathf.Sin(t * 17f) * .16f), tease);
                    crouch = _petAtEntrance ? .76f * tease : 0;
                    break;
                default:
                    float touch = PetEase(t, .11f, .37f) * (1 - PetEase(t, .79f, 1));
                    float stroke = Mathf.Sin(PetEase(t, .38f, .79f) * Mathf.PI * 4);
                    handTarget = _petAtEntrance
                        ? _root.InverseTransformPoint(actor.Head.TransformPoint(new Vector3(.04f * stroke, .105f, .02f)))
                        : handTarget + Vector3.up * (.24f + .04f * stroke);
                    weight = touch;
                    crouch = _petAtEntrance ? .97f : 0;
                    break;
            }
            if (weight > 0) PetOwnerMotion.SetReachPose(_root.TransformPoint(handTarget), weight, crouch, _petReachLeft);
            else PetOwnerMotion.ClearReachPose();
        }

        private void UpdateHeldToy()
        {
            if (_heldPetToy == null) return;
            bool show = !PetOwnerMotion.InteractionPlaying;
            if (_heldPetToy.activeSelf != show) _heldPetToy.SetActive(show);
            if (!show) return;
            var handTransform = PetOwnerMotion.ReachingHand;
            Vector3 hand = _root.InverseTransformPoint(handTransform.position);
            Vector3 forward = _owner.transform.localRotation * Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            if (_heldPetToy.name == "SoftBall") hand += forward * .07f;
            var item = _heldPetToy.transform;
            item.localPosition = hand;
            item.localRotation = Quaternion.LookRotation(forward + Vector3.down * .15f);
            if (!PetActionPlaying || _petApproach != null) return;
            float t = _petActionTime / _petActionDuration;
            if (_petAction == PetShopCatalog.Ball)
            {
                if (t < .21f) return;
                if (!_petBallReleased)
                {
                    _petBallReleased = true;
                    _petBallLaunch = hand;
                }
                var landing = _petActionTarget + Vector3.up * .07f;
                float toss = Mathf.InverseLerp(.21f, .43f, t);
                if (t < .59f)
                {
                    item.localPosition = Vector3.Lerp(_petBallLaunch, landing, toss) + Vector3.up * (Mathf.Sin(Mathf.PI * toss) * .37f);
                    return;
                }
                if (!_petActors.TryGetValue(_petActionId, out var dog)) return;
                Vector3 mouth = _root.InverseTransformPoint(dog.Head.TransformPoint(new Vector3(0, -.055f, .17f)));
                item.localPosition = Vector3.Lerp(Vector3.Lerp(landing, mouth, PetEase(t, .59f, .67f)), hand, PetEase(t, .89f, .99f));
            }
            else if (_petAction == PetShopCatalog.Wand)
            {
                forward = FlatPetDirection(_petActionMeeting - _owner.transform.localPosition);
                right = Vector3.Cross(Vector3.up, forward);
                float tease = PetEase(t, .13f, .32f) * (1 - PetEase(t, .86f, 1));
                item.localRotation = Quaternion.LookRotation(forward + right * (Mathf.Sin(t * 17f) * .55f * tease)
                    + Vector3.down * (.15f + .2f * tease));
            }
        }

        public void AnimatePetAction(long id, string toy, PlacedFurniture borrowedToy = null)
        {
            if (!_petActors.TryGetValue(id,out var actor)) return;
            _petActionId = id;
            _petAction = toy;
            _petActionTime = 0;
            _petActionDuration = toy == PetShopCatalog.Ball ? 2.7f : toy == PetShopCatalog.Wand ? 2.25f : 1.6f;
            _petBallReleased = false;
            void ApproachPet() => WalkForPetAction(AtPetEntrance, () => SetPetActionTargets(actor));
            _borrowedPetToy = borrowedToy;
            if (borrowedToy == null) ApproachPet();
            else WalkToPetToy(borrowedToy, () =>
            {
                HoldPetToy(borrowedToy.Id, borrowedToy);
                ApproachPet();
            });
        }

        private void WalkToPetToy(PlacedFurniture station, Action onArrival)
        {
            var target = new Vector2((float)station.X, (float)station.Z);
            WalkForPetAction(position => (new Vector2(position.x, position.z) - target).sqrMagnitude < .64f * .64f,
                onArrival);
        }

        private void WalkForPetAction(Func<Vector3, bool> nearTarget, Action onArrival)
        {
            var start = _owner.transform.localPosition;
            var area = Rect.MinMaxRect(.3f, .4f, Width - .3f, Depth - .3f);
            _petApproach = nearTarget(start) ? null : CityRoomRoute.Find(start, area, nearTarget, _decor.Blockers);
            _petApproachIndex = 0;
            _petApproachFinished = _petApproach == null ? null : onArrival;
            if (_petApproach == null) onArrival();
        }

        private void SetPetActionTargets(PetActor actor)
        {
            SoundFx.Play(actor.Dog ? Sfx.DogBark : Sfx.CatMeow);
            _petVoiceIn = Random.Range(12f, 24f);
            _petActionStart = actor.Figure.transform.localPosition;
            var owner = _owner.transform.localPosition;
            _petAtEntrance = AtPetEntrance(owner);
            owner.y = .052f;
            var middle = new Vector3(_petArea.center.x,.052f,_petArea.center.y);
            Vector3 inward = FlatPetDirection(middle - owner);
            _petActionMeeting = _petAtEntrance
                ? _petEntrance + _petEntranceForward * .32f + Vector3.up * .052f
                : ClampToPetArea(owner + inward * .55f);
            _petActionTarget = ClampToPetArea(middle + inward * .64f + Vector3.Cross(Vector3.up, inward) * .23f);
        }

        public void EndPetInteraction()
        {
            _petActionDuration = 0;
            _petApproach = null;
            _petApproachFinished = null;
            _borrowedPetToy = null;
            _petOwnerMotion?.ClearReachPose();
            HoldPetToy(null);
            MarkPet(-1);
        }
    }
}
