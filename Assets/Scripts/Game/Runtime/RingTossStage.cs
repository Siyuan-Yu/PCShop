using System;
using System.Collections.Generic;
using PCShopSell.Core.Session;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    internal sealed class RingTossStage : IDisposable
    {
        private const float Ground = .16f;
        private readonly Transform _court, _round, _aim, _marker;
        private readonly Camera _camera;
        private readonly Mesh _ringMesh;
        private readonly MeshRenderer _indicator;
        private readonly Material _ivory, _green, _woodRing;
        private readonly Transform[] _prizes, _glows;
        private readonly FigureMotion[] _people;
        private readonly string[] _guests;
        private readonly Stack<Transform> _unused = new();
        private float _yaw, _yawVelocity;
        private Transform _projectile;
        private Vector3 _launchFrom, _landing;
        private RingThrowResult _throw;
        private int _thrower;

        internal static void Build(Transform park)
        {
            var court = new GameObject("RingTossStall").transform;
            court.SetParent(park, false);
            court.localPosition = new Vector3(33.5f, 0, 8.0f);
            var pine = DistrictFinishes.Tile("walnut", new Vector2(2, 1));
            var mat = Mats.Lit(ArtDirection.Hex("7E835D"), .15f);
            var edge = Mats.Lit(ArtDirection.Hex("A99A62"));
            var hemp = Mats.Lit(ArtDirection.Hex("BDA07A"));
            Prims.Box(court, "Prize mat", new Vector3(0, .135f, 4.70f), new Vector3(6, .040f, 4.50f), mat);
            Prims.Box(court, "Throwing line", new Vector3(0, .13f, 0), new Vector3(6.20f, .045f, .12f), pine);
            foreach (float z in new[] { 2.46f, 6.94f })
                Prims.Box(court, "Mat binding", new Vector3(0, Ground, z), new Vector3(6, .012f, .06f), edge);
            foreach (float x in new[] { -2.98f, 2.98f })
            {
                Prims.Box(court, "Mat binding", new Vector3(x, Ground, 4.70f), new Vector3(.06f, .012f, 4.50f), edge);
                for (int i = 0; i < 4; i++)
                {
                    float z = 2.34f + i * 1.57f;
                    Post(x * 1.07f, z);
                    if (i < 3) Rope(new Vector3(x * 1.07f, .61f, z), new Vector3(x * 1.07f, .61f, z + 1.57f));
                }
            }
            for (int i = 0; i < 5; i++)
            {
                float x = -3.1886f + i * 1.5943f;
                if (i > 0 && i < 4) Post(x, 7.05f);
                if (i < 4) Rope(new Vector3(x, .61f, 7.05f), new Vector3(x + 1.5943f, .61f, 7.05f));
            }
            var canopy = DistrictFinishes.Tile("venueCanvas", new Vector2(3, 1), ArtDirection.Hex("386962"));
            var ivoryHem = DistrictFinishes.Tile("venueCanvas", Vector2.one, ArtDirection.Hex("EFE4C9"));
            Prims.Box(court, "Awning", new Vector3(0, 3.1f, 10.56f), new Vector3(6.4f, .4f, 3.2f), canopy);
            Prims.SignText(court, "投圈摊", new Vector3(0, 3.1f, 8.91f), 3.4f, .54f, ArtDirection.Cream);
            for (int i = -4; i <= 4; i++)
                Prims.Box(court, "CanopyHem", new Vector3(i * .68f, 2.81f, 8.97f), new Vector3(.68f, .2f, .09f), i % 2 == 0 ? canopy : ivoryHem);
            foreach (float x in new[] { -2.76f, 2.76f })
                Prims.Box(court, "AwningPost", new Vector3(x, 1.58f, 11.52f), new Vector3(.13f, 3.04f, .13f), pine);

            void Post(float x, float z) => Prims.Shape(PrimitiveType.Cylinder, court, "Rope post",
                new Vector3(x, .45f, z), new Vector3(.15f, .34f, .15f), pine);
            void Rope(Vector3 from, Vector3 to)
            {
                var middle = (from + to) * .5f - Vector3.up * .13f;
                Segment(from, middle);
                Segment(middle, to);
                void Segment(Vector3 a, Vector3 b)
                {
                    var rope = Prims.Shape(PrimitiveType.Cylinder, court, "Hemp rope", (a + b) * .5f,
                        new Vector3(.033f, (a - b).magnitude * .5f, .033f), hemp);
                    rope.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
                }
            }
        }

        internal RingTossStage(Transform court, Camera camera, GameSession session, string[] participants)
        {
            _court = court;
            _camera = camera;
            _round = Child(court, "Ring toss round");
            _ringMesh = CreateRingMesh();
            _ivory = Mats.Unlit(ArtDirection.Hex("FCF6DB"));
            _green = Mats.Unlit(ArtDirection.Hex("80E375"));
            _woodRing = Mats.Lit(ArtDirection.Hex("B4704A"), .20f);
            _aim = Child(_round, "Aim direction");
            for (int i = 1; i <= 17; i++)
                Prims.Box(_aim, "Aim dash", new Vector3(0, Ground + .017f, i * .37f), new Vector3(.029f, .008f, .19f), _ivory);
            foreach (float side in new[] { -1, 1 })
                Prims.Box(_aim, "Aim arrow", new Vector3(side * .055f, Ground + .017f, 6.55f), new Vector3(.026f, .008f, .18f), _ivory)
                    .transform.localRotation = Quaternion.Euler(0, side * -45, 0);
            _marker = MakeRing("Landing marker", _ivory);
            _indicator = _marker.GetComponent<MeshRenderer>();
            _marker.gameObject.SetActive(false);
            _aim.gameObject.SetActive(false);
            var layout = GameSession.RingTossLayout;
            _prizes = new Transform[layout.Count];
            _glows = new Transform[layout.Count];
            var gold = Mats.Glow(ArtDirection.Hex("C78A40"), ArtDirection.Hex("F3CF83"));
            var halo = Mats.Unlit(ArtDirection.Hex("FADA82"));
            for (int i = 0; i < layout.Count; i++)
            {
                var item = layout[i];
                var root = _prizes[i] = Child(_round, "Prize " + item.Id);
                root.localPosition = ItemPoint(i);
                var modelRoot = Child(root, "Model");
                float radius = (float)item.Radius;
                var prop = SceneProductArt.Slot(modelRoot, Vector3.zero, new Vector3(radius * 2, item.Grand ? .27f : .39f, radius * 2), item.Id);
                if (prop.GetComponent<MeshFilter>().sharedMesh is Mesh mesh)
                {
                    var bounds = mesh.bounds;
                    prop.transform.localPosition = -prop.transform.localScale.x * new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                }
                var glow = _glows[i] = MakeRing("Prize outline", _green);
                glow.SetParent(root, false);
                glow.localPosition = new Vector3(0, .008f, 0);
                glow.gameObject.SetActive(false);
                if (!item.Grand) continue;
                Prims.Shape(PrimitiveType.Cylinder, root, "Golden plinth", new Vector3(0, -.040f, 0), new Vector3(.37f, .04f, .37f), gold);
                for (int dot = 0; dot < 8; dot++)
                {
                    float angle = dot * Mathf.PI / 4;
                    Prims.Shape(PrimitiveType.Sphere, modelRoot, "Gold light", new Vector3(Mathf.Sin(angle) * .24f,
                        .04f + .025f * (dot % 3), Mathf.Cos(angle) * .24f), Vector3.one * .035f, halo);
                }
            }
            _guests = participants ?? Array.Empty<string>();
            _people = new FigureMotion[session == null ? 0 : _guests.Length + 1];
            for (int i = 0; i < _people.Length; i++)
            {
                var slot = Child(_round, "Thrower " + i);
                slot.localPosition = new Vector3(i == 0 ? 0 : (i % 2 == 1 ? -1 : 1) * (1.6f + (i - 1) / 2 * 1.4f), .12f, -.34f);
                GameObject person;
                if (i == 0)
                {
                    person = Prims.Figure(slot, "Throwing player", ArtDirection.Clay, new Color(.95f, .80f, .65f), 1.1f, FigureAppearance.Player);
                    Prims.Dress(person, session.EquippedOutfit);
                }
                else
                {
                    string id = _guests[i - 1];
                    var resident = session.CityPerson(id);
                    if (resident == null) continue;
                    person = CrowdView.CityPersonFigure(slot, resident.Name, id, resident.RecruitAppearance);
                    CityNpcClothing.Apply(person, session, id);
                }
                var motion = _people[i] = person.GetComponent<FigureMotion>();
                motion.LocomotionEnabled = false;
            }
        }

        internal bool HasPlayer => _people.Length > 0;
        internal bool HasGuest(string person) => Array.IndexOf(_guests, person) >= 0;
        internal Vector3 ItemPoint(int index)
        {
            var item = GameSession.RingTossLayout[index];
            return new Vector3((float)item.X, Ground + (item.Grand ? .079f : 0), (float)item.Z);
        }
        internal Vector3 Project(Vector3 local) => _camera.WorldToViewportPoint(_court.TransformPoint(local));

        internal bool TryPointerAim(Vector2 viewport, out float angle)
        {
            var ray = _camera.ViewportPointToRay(viewport);
            var floor = new Plane(_court.up, _court.TransformPoint(Vector3.up * Ground));
            angle = 0;
            if (!floor.Raycast(ray, out float distance)) return false;
            var at = _court.InverseTransformPoint(ray.GetPoint(distance));
            if (at.z < .35f) return false;
            angle = Mathf.Clamp(Mathf.Atan2(at.x, at.z) * Mathf.Rad2Deg, -60, 60);
            return true;
        }

        internal void Aim(float angle, Vector2 point, int item, bool visible)
        {
            if (_people.Length != 0) _people[0].transform.localRotation = Quaternion.Euler(0, angle, 0);
            _aim.gameObject.SetActive(visible);
            _marker.gameObject.SetActive(visible);
            _aim.localRotation = Quaternion.Euler(0, angle, 0);
            _marker.localPosition = new Vector3(point.x, Ground + .023f, point.y);
            _indicator.sharedMaterial = item >= 0 ? _green : _ivory;
            for (int i = 0; i < _glows.Length; i++) _glows[i].gameObject.SetActive(visible && i == item && _prizes[i].gameObject.activeSelf);
        }

        internal void Frame(float angle, float delta, float push, bool animate)
        {
            _yaw = animate && delta > 0 ? Mathf.SmoothDampAngle(_yaw, angle * .30f, ref _yawVelocity, .15f, Mathf.Infinity, delta) : angle * .30f;
            var start = Quaternion.Euler(0, _yaw, 0) * new Vector3(0, 3.80f, -4.15f);
            var at = _court.TransformPoint(start);
            var target = _court.TransformPoint(new Vector3(0, .35f, 4.25f));
            _camera.transform.SetPositionAndRotation(Vector3.Lerp(at, target, push), Quaternion.LookRotation(target - at, _court.up));
            _camera.fieldOfView = 48;
            var grand = _prizes[_prizes.Length - 1];
            if (animate && grand.gameObject.activeSelf) grand.GetChild(0).localRotation = Quaternion.Euler(0, Time.unscaledTime * 29, 0);
        }

        internal void Restore((int Person, int Item, string Prize, double X, double Z) record)
        {
            if (record.Item >= 0) RemovePrize(record.Item);
            if (!double.IsFinite(record.X) || !double.IsFinite(record.Z)) return;
            var ring = TakeRing();
            ring.localPosition = record.Item >= 0 ? ItemPoint(record.Item) + Vector3.up * .022f
                : new Vector3((float)record.X, Ground + .022f, (float)record.Z);
        }

        internal void Launch(int person, RingThrowResult result, bool motion)
        {
            _throw = result;
            _thrower = person;
            _projectile = TakeRing();
            if (_people[person] is FigureMotion actor)
            {
                if (person != 0)
                {
                    var from = actor.transform.parent.localPosition;
                    float heading = Mathf.Atan2((float)result.X - from.x, (float)result.Z - from.z) * Mathf.Rad2Deg;
                    actor.transform.localRotation = Quaternion.Euler(0, heading, 0);
                }
                _launchFrom = _court.InverseTransformPoint(actor.PoseRingThrow(motion ? .15f : .45f));
            }
            else _launchFrom = new Vector3(0, 1.23f, 0);
            float height = result.ItemIndex >= 0 && GameSession.RingTossLayout[result.ItemIndex].Grand ? .079f : 0;
            _landing = new Vector3((float)result.X, Ground + .022f + height, (float)result.Z);
            AnimateThrow(motion ? 0 : .8f);
        }

        internal void AnimateThrow(float age)
        {
            if (_projectile == null) return;
            float flight = Mathf.Clamp01(age / .55f);
            float settle = Mathf.Clamp01((age - .55f) / .25f);
            float bounce = Mathf.Sin(settle * Mathf.PI) * (1 - settle);
            var end = _landing;
            if (_throw.Kind == RingThrowKind.Hit) end = Vector3.Lerp(end, ItemPoint(_throw.ItemIndex) + Vector3.up * .022f, settle);
            float tilt = _throw.Kind == RingThrowKind.NearMiss ? 22f * settle : 8f * bounce;
            float rimLift = .22f * Mathf.Sin(tilt * Mathf.Deg2Rad);
            _projectile.localPosition = Vector3.Lerp(_launchFrom, end, flight)
                + Vector3.up * (2.6f * flight * (1 - flight) + .10f * bounce + rimLift);
            _projectile.localRotation = Quaternion.Euler((1 - flight) * 48 + tilt, flight * 245, (1 - flight) * 26);
            if (_people[_thrower] is FigureMotion actor) actor.PoseRingThrow(Mathf.Clamp01(age / .30f));
            if (age < .8f) return;
            if (_thrower != 0 && _people[_thrower] != null) _people[_thrower].transform.localRotation = Quaternion.identity;
            _projectile = null;
        }

        internal void RemovePrize(int index) => _prizes[index].gameObject.SetActive(false);

        internal void LiftPrize(int index, float amount)
        {
            _prizes[index].localPosition = ItemPoint(index) + Vector3.up * amount * .45f;
            _glows[index].gameObject.SetActive(true);
        }

        private Transform TakeRing()
        {
            if (_unused.Count == 0)
            {
                for (int i = 0; i < GameSession.RingsPerTurn; i++)
                {
                    var spare = MakeRing("Thrown ring", _woodRing);
                    spare.gameObject.SetActive(false);
                    _unused.Push(spare);
                }
            }
            var ring = _unused.Pop();
            ring.gameObject.SetActive(true);
            return ring;
        }

        private Transform MakeRing(string name, Material material)
        {
            var ring = Child(_round, name);
            ring.gameObject.AddComponent<MeshFilter>().sharedMesh = _ringMesh;
            ring.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            return ring;
        }

        private static Mesh CreateRingMesh()
        {
            const int sides = 40, tube = 8;
            const float wire = .015f;
            float radius = (float)GameSession.RingInnerRadius + wire;
            var vertices = new Vector3[sides * tube];
            var triangles = new int[vertices.Length * 6];
            for (int side = 0; side < sides; side++)
            for (int section = 0; section < tube; section++)
            {
                float yaw = 2 * Mathf.PI * side / sides, roll = 2 * Mathf.PI * section / tube;
                float reach = radius + wire * Mathf.Cos(roll);
                int index = side * tube + section, around = side * tube + (section + 1) % tube, next = (side + 1) % sides * tube;
                vertices[index] = new Vector3(Mathf.Cos(yaw) * reach, Mathf.Sin(roll) * wire, Mathf.Sin(yaw) * reach);
                int first = index * 6;
                triangles[first] = index; triangles[first + 1] = around; triangles[first + 2] = next + section;
                triangles[first + 3] = around; triangles[first + 4] = next + (section + 1) % tube; triangles[first + 5] = next + section;
            }
            var mesh = new Mesh { name = "Ring toss hoop", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Transform Child(Transform root, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(root, false);
            return child;
        }

        public void Dispose()
        {
            _round.gameObject.SetActive(false);
            Kill.It(_round.gameObject);
            Kill.It(_ringMesh);
        }
    }
}
