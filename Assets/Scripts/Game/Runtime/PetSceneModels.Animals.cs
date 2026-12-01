using System.Collections.Generic;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    // 动物只用基础形体、纯色和现有 Lit；不接入人物的雕刻贴图或描边着色器。
    internal static partial class PetSceneModels
    {
        private static readonly Dictionary<string, Mesh> AnimalMeshes = new Dictionary<string, Mesh>();
        private static Mesh _ear;

        internal static GameObject BuildAnimal(Transform parent, bool dog, int coat,
            out Transform head, out Transform tail, out Transform[] legs) =>
            BuildAnimal(parent, dog, ArtDirection.Hex(coat == 0 ? "D68F4D" : coat == 1 ? "C4A178" : coat == 2 ? "8C8F8C" : "E8DBC4"),
                !dog && coat < 2, out head, out tail, out legs);

        internal static GameObject BuildAnimal(Transform parent, bool dog, Color fur, bool tabby,
            out Transform head, out Transform tail, out Transform[] legs)
        {
            var figure = new GameObject(dog ? "BoardingDog" : "BoardingCat");
            var root = figure.transform;
            root.SetParent(parent, false);
            Color cream = Color.Lerp(fur, Color.white, .45f), dark = Color.Lerp(fur, Ink, .35f);
            Color pink = new Color(.77f, .46f, .43f);
            Material coatMat = Mats.Lit(fur, 0), lightMat = Mats.Lit(cream, 0);
            Material darkMat = Mats.Lit(dark, 0), inkMat = Mats.Lit(Ink, 0), pinkMat = Mats.Lit(pink, 0);
            var trunk = Joint(root, "Spine", Vector3.zero);
            BuildTorso(trunk, dog, tabby, coatMat, darkMat);
            Vector3 poll = new Vector3(0, dog ? .498f : .414f, dog ? .331f : .289f);
            Vector3 brisket = new Vector3(0, dog ? .331f : .278f, dog ? .170f : .141f);
            Vector3 neckAxis = poll - brisket;
            var neck = Ball(trunk, "Neck", brisket + neckAxis*.48f,
                new Vector3(dog ? .178f : .142f, neckAxis.magnitude + .115f, dog ? .188f : .152f),coatMat);
            neck.transform.localRotation=Quaternion.FromToRotation(Vector3.up,neckAxis);
            head = Joint(trunk, "PetHead", poll);
            var skull = Ball(head, "Head", Vector3.zero,
                dog ? new Vector3(.264f, .242f, .279f) : new Vector3(.277f, .236f, .240f), coatMat);
            if (dog)
            {
                // 额头白线是头部同一曲面上的色块，不额外叠一张会浮起的贴片。
                var blaze = PaintBlaze();
                skull.GetComponent<MeshFilter>().sharedMesh = blaze;
                skull.GetComponent<MeshRenderer>().sharedMaterials = new[] { coatMat, lightMat };
            }
            Ball(head, "Muzzle", new Vector3(0, dog ? -.068f : -.054f, dog ? .133f : .099f),
                dog ? new Vector3(.177f, .128f, .173f) : new Vector3(.147f, .079f, .063f), lightMat);
            Ball(head, "Nose", new Vector3(0, dog ? -.05f : -.045f, dog ? .218f : .132f),
                dog ? new Vector3(.046f, .034f, .029f) : new Vector3(.026f, .021f, .013f), dog ? inkMat : pinkMat);
            for (int side = -1; side <= 1; side += 2)
            {
                Ball(head, "Eye", new Vector3(side * (dog ? .083f : .076f), dog ? .002f : -.003f, dog ? .109f : .103f),
                    new Vector3(dog ? .030f : .036f, dog ? .041f : .044f, .022f), inkMat);
                if (dog)
                {
                    var ear = Ball(head, "FloppyEar", new Vector3(side * .124f, -.021f, -.018f), new Vector3(.081f, .189f, .136f), darkMat);
                    ear.transform.localRotation = Quaternion.Euler(10, 0, -side * 8);
                }
                else
                {
                    var ear = Joint(head, "Ear", new Vector3(side * .088f, .079f, -.014f));
                    ear.localRotation = Quaternion.Euler(-6, 0, -side * 15);
                    ear.localScale = new Vector3(.120f, .121f, .083f);
                    ear.gameObject.AddComponent<MeshFilter>().sharedMesh = EarMesh();
                    ear.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { coatMat, pinkMat };
                    for (int j = 0; j < 2; j++)
                    {
                        var whisker = Prims.Shape(PrimitiveType.Cube, head, "Whisker", new Vector3(side * .093f, -.051f + j * .018f, .108f),
                            new Vector3(.072f, .0035f, .0035f), darkMat);
                        whisker.transform.localRotation = Quaternion.Euler(0, side * 8, side * (j == 0 ? -9 : 10));
                    }
                }
            }
            legs = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                bool hind = i < 2;
                float hipY = dog ? .303f : .262f;
                var hip = Joint(root, "PetHip", new Vector3((i % 2 == 0 ? -1 : 1) * (dog ? .096f : .078f), hipY,
                    (i < 2 ? -.170f : .155f)));
                legs[i] = hip;
                float heel = hind ? (dog ? .068f : .050f) : 0;
                float segment = (hipY - .028f - heel) * (hind ? .555f : .523f);
                float width = dog ? .082f : .066f;
                var knee = Joint(hip, "Knee", Vector3.down * segment);
                var ankle = Joint(knee, "Ankle", Vector3.down * segment);
                // A single tapered sleeve spans the knee; Skin blends it across both bones.
                string legKey = (dog ? "Dog" : "Cat") + (hind ? "Thigh" : "Foreleg");
                var limb = RingMesh(legKey, 16, 18, (t, angle) =>
                {
                    float top = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .16f, t));
                    float thigh = Mathf.Exp(-Mathf.Pow((t - .27f) / .27f, 2));
                    float radius = width * (.43f + (hind ? .48f : .25f) * thigh - .10f * t);
                    radius *= top * Mathf.Sqrt(Mathf.Clamp01((1-t) / .10f));
                    return new Vector3(radius * Mathf.Cos(angle), Mathf.Lerp(.080f, -2 * segment + .004f, t),
                        radius * (hind ? 1.25f : 1.07f) * Mathf.Sin(angle));
                });
                Part(hip, "LegSleeve", limb, coatMat);
                float toeLead = heel*.52f;
                if (hind)
                {
                    var hock=Ball(ankle,"Hock",new Vector3(0,-heel*.46f,toeLead*.48f),
                        new Vector3(width*.70f,heel*1.47f,width*.74f),coatMat);
                    hock.transform.localRotation=Quaternion.Euler(-26,0,0);
                }
                Ball(ankle, "Paw", new Vector3(0,-heel-.005f,toeLead+.015f),
                    new Vector3(width*1.05f,.046f,width*1.49f), Mats.Lit(Color.Lerp(fur,cream,.68f),0));
            }
            tail = Joint(trunk, "TailPivot", new Vector3(0, dog ? .335f : .286f, dog ? -.234f : -.214f));
            var tailMesh = RingMesh(dog ? "DogTail" : "CatTail", 24, 14, (t, angle) =>
            {
                Vector3 Center(float u) => dog
                    ? new Vector3(0, .08f*u, -.142f*u)
                    : new Vector3(.020f*u*u, .30f*u+.024f*Mathf.Sin(u*Mathf.PI), -.174f*Mathf.Sin(u*Mathf.PI*.97f));
                Vector3 tangent = (Center(t+.001f)-Center(t-.001f)).normalized;
                Vector3 radial = Vector3.Cross(tangent, Vector3.right).normalized;
                float radius = Mathf.Lerp(dog ? .040f : .037f, dog ? .032f : .018f, t);
                radius *= Mathf.Sqrt(Mathf.Clamp01((1-t)/.08f));
                return Center(t) + radius*(Vector3.Cross(radial,tangent)*Mathf.Cos(angle) + radial*Mathf.Sin(angle));
            });
            Part(tail, "Tail", tailMesh, dog ? darkMat : coatMat);
            // 全身只保留一只蒙皮 Renderer。同色部件跨关节共用一个子网格，
            // 四种毛色只替换材质；头、四个髋、尾仍由原动作独立驱动。
            Skin(root, trunk, dog ? "Dog" : tabby ? "Tabby" : "Cat", head, tail, legs);
            for (int i = 0; i < legs.Length; i++) PlacePaw(legs[i], i, dog, legs[i].localPosition, RestPaw(legs[i].localPosition));
            return figure;
        }

        private static GameObject Ball(Transform parent, string name, Vector3 at, Vector3 size, Material material) =>
            Prims.Shape(PrimitiveType.Sphere, parent, name, at, size, material);

        private static Transform Joint(Transform parent, string name, Vector3 position)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = position;
            return joint;
        }

        private static void Part(Transform parent, string name, Mesh mesh, params Material[] materials)
        {
            var part = Joint(parent, name, Vector3.zero);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterials = materials;
        }

        private static Mesh RingMesh(string key, int rings, int sides, System.Func<float,float,Vector3> vertex,
            System.Func<float,float,bool> marking = null)
        {
            if (AnimalMeshes.TryGetValue(key, out var cached)) return cached;
            var points = new Vector3[(rings+1)*sides];
            var coat = new List<int>();
            var patch = new List<int>();
            for (int i=0; i<=rings; i++)
                for (int j=0; j<sides; j++)
                {
                    int a=i*sides+j, b=i*sides+(j+1)%sides;
                    points[a]=vertex(i/(float)rings, j*2*Mathf.PI/sides);
                    if (i==rings) continue;
                    var faces = marking != null && marking((i+.5f)/rings, (j+.5f)*2*Mathf.PI/sides) ? patch : coat;
                    faces.Add(a); faces.Add(b); faces.Add(a+sides);
                    faces.Add(b); faces.Add(b+sides); faces.Add(a+sides);
                }
            var mesh = new Mesh { name=key, vertices=points, subMeshCount=marking==null ? 1 : 2 };
            mesh.SetTriangles(coat,0);
            if (marking!=null) mesh.SetTriangles(patch,1);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AnimalMeshes.Add(key,mesh);
            return mesh;
        }

        private static void BuildTorso(Transform root, bool dog, bool tabby, Material fur, Material marking)
        {
            // Rings broaden at the hips and shoulders, then draw in below the last rib.
            bool Patch(float t,float a)
            {
                float up=Mathf.Sin(a);
                if (dog) return t>.14f && t<.70f && a<Mathf.PI;
                float stripe = Mathf.Repeat(t-.16f, .19f);
                return t>.16f && t<.63f && stripe<.040f && up>.21f;
            }
            var mesh = RingMesh(dog ? "DogBody" : tabby ? "TabbyBody" : "CatBody", 54, 40, (t,a) =>
            {
                if (dog)
                {
                    float dx=(t-.42f)/.28f;
                    float span=.055f+1.14f*Mathf.Sqrt(Mathf.Clamp01(1-dx*dx));
                    float end=Mathf.PI*.5f+span, start=Mathf.PI*.5f-span;
                    a=a<Mathf.PI ? Mathf.Lerp(start,end,a/Mathf.PI) : Mathf.Lerp(end,start+2*Mathf.PI,(a-Mathf.PI)/Mathf.PI);
                }
                float envelope = Mathf.Sqrt(Mathf.Max(0, 4*t*(1-t)));
                float haunch = Mathf.Exp(-Mathf.Pow((t-.22f)/.20f,2));
                float shoulder = Mathf.Exp(-Mathf.Pow((t-.76f)/.22f,2));
                float width = (dog ? .139f : .107f) * envelope * (.90f+.32f*haunch+.32f*shoulder);
                float depth = (dog ? .138f : .102f) * envelope * (.89f+.19f*haunch+.29f*shoulder);
                float axisY = (dog ? .309f : .258f) + .018f*Mathf.Sin(t*Mathf.PI);
                return new Vector3(width*Mathf.Cos(a),axisY+depth*Mathf.Sin(a),Mathf.Lerp(dog?-.289f:-.265f,dog?.252f:.236f,t));
            }, dog || tabby ? (System.Func<float,float,bool>)Patch : null);
            Part(root,"Torso",mesh,dog||tabby ? new[]{fur,marking} : new[]{fur});
        }

        private static Mesh PaintBlaze()
        {
            const string key = "Dog.Blaze";
            if (AnimalMeshes.TryGetValue(key, out var cached)) return cached;
            // 用确定的经线分区。按原球体三角形中心染色会把白线切成闪电形和孤立白斑。
            var mesh = new Mesh {name=key};
            var vertices = new List<Vector3>(); var normals = new List<Vector3>();
            var angles = new List<float>();
            for (int i = 0; i <= 32; i++) angles.Add(-Mathf.PI + i * Mathf.PI / 16);
            angles.Add(-.16f); angles.Add(.16f); angles.Sort();
            const int rings = 24;
            int columns = angles.Count;
            var coat = new List<int>(); var cream = new List<int>();
            for (int ring = 0; ring <= rings; ring++)
                foreach (float angle in angles)
                {
                    float theta = ring * Mathf.PI / rings;
                    var normal = new Vector3(Mathf.Sin(theta) * Mathf.Sin(angle), Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Cos(angle));
                    vertices.Add(normal * .5f); normals.Add(normal);
                }
            for (int ring = 0; ring < rings; ring++)
                for (int col = 0; col < columns - 1; col++)
                {
                    float angle = (angles[col] + angles[col+1]) * .5f;
                    var target = Mathf.Abs(angle) < .16f && ring < 18 ? cream : coat;
                    int top = ring * columns + col, bottom = top + columns;
                    target.Add(top); target.Add(bottom); target.Add(bottom+1);
                    target.Add(top); target.Add(bottom+1); target.Add(top+1);
                }
            mesh.SetVertices(vertices); mesh.SetNormals(normals);
            mesh.subMeshCount = 2; mesh.SetTriangles(coat, 0); mesh.SetTriangles(cream, 1); mesh.RecalculateBounds();
            return AnimalMeshes[key] = mesh;
        }

        private static Mesh EarMesh()
        {
            if (_ear != null) return _ear;
            // 粉色内耳嵌在同一三角锥正面；避免另一只小锥体的双层边和穿插。
            _ear = new Mesh { name = "PetTriangleEar" };
            _ear.vertices = new[] {
                new Vector3(-.5f,0,.5f),new Vector3(.5f,0,.5f),new Vector3(0,1,0),
                new Vector3(-.5f,0,-.5f),new Vector3(.5f,0,-.5f),new Vector3(0,1,-.25f),
                new Vector3(-.31f,.12f,.44f),new Vector3(.31f,.12f,.44f),new Vector3(0,.78f,.11f) };
            _ear.subMeshCount = 2;
            _ear.SetTriangles(new[] {0,1,7,0,7,6,1,2,8,1,8,7,2,0,6,2,6,8,4,3,5,3,4,1,3,1,0,1,4,5,1,5,2,3,0,2,3,2,5},0);
            _ear.SetTriangles(new[] {6,7,8},1);
            _ear.RecalculateNormals(); _ear.RecalculateBounds(); return _ear;
        }

        private static Material _groundShade;
        internal static Transform AddGroundShade(Transform figure,bool dog)
        {
            if (_groundShade==null)
            {
                const int size=48;
                var texture=new Texture2D(size,size,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                var pixels=new Color32[size*size];
                for(int y=0;y<size;y++) for(int x=0;x<size;x++)
                {
                    float u=(x+.5f)*2/size-1, v=(y+.5f)*2/size-1;
                    float falloff=Mathf.Clamp01(1-u*u-v*v);
                    pixels[y*size+x]=new Color32(255,255,255,(byte)(255*falloff*falloff));
                }
                texture.SetPixels32(pixels); texture.Apply(false,true);
                _groundShade=new Material(Mats.Unlit(new Color(.105f,.081f,.060f,.28f))){name="Pet ground shade",mainTexture=texture};
            }
            var shade=Prims.Shape(PrimitiveType.Quad,figure,"GroundShade",Vector3.up*.002f,
                new Vector3(dog?.52f:.42f,dog?.88f:.72f,1),_groundShade);
            shade.transform.localRotation=Quaternion.Euler(90,0,0);
            var renderer=shade.GetComponent<Renderer>();
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            return shade.transform;
        }

        private static Vector3 RestPaw(Vector3 hip) => new Vector3(hip.x,.028f,hip.z);

        // Two-link IK. The toes stay level while the rear knee and the fore elbow fold in opposite directions.
        private static void PlacePaw(Transform hip, int index, bool dog, Vector3 restHip, Vector3 localTarget)
        {
            var knee = hip.GetChild(0);
            var ankle = knee.GetChild(0);
            float heel=index<2 ? (dog ? .068f : .050f) : 0;
            Vector3 heelTarget=localTarget+new Vector3(0,heel,-heel*.52f);
            Vector3 stride=heelTarget-restHip;
            stride.y=0;
            float length=-knee.localPosition.y;
            float down=restHip.y-heelTarget.y;
            float reach=Mathf.Sqrt(Mathf.Max(0,3.99f*length*length-down*down));
            // The shoulder blade glides along the ribcage as the forepaw reaches.
            Vector3 residual=Vector3.ClampMagnitude(stride*(index<2 ? .84f : .70f),reach);
            hip.localPosition=restHip+stride-residual;
            Vector3 delta=heelTarget-hip.localPosition;
            float distance = Mathf.Clamp(delta.magnitude,.002f,2*length-.00001f);
            Vector3 axis = delta.normalized;
            Vector3 pole = Vector3.ProjectOnPlane(index < 2 ? Vector3.forward : Vector3.back, axis).normalized;
            Vector3 joint = axis*(distance*.5f) + pole*Mathf.Sqrt(Mathf.Max(0,length*length-distance*distance*.25f));
            hip.localRotation = Quaternion.FromToRotation(Vector3.down,joint);
            Quaternion shin = Quaternion.FromToRotation(Vector3.down,axis*distance-joint);
            knee.localRotation = Quaternion.Inverse(hip.localRotation)*shin;
            ankle.localRotation = Quaternion.Inverse(shin);
        }

        internal sealed class Gait
        {
            private struct Step
            {
                public Vector3 Anchor, Nominal, Landing, RestHip;
                public float Elapsed, Duration;
                public bool Swing;
            }

            private readonly Step[] _feet = new Step[4];
            private bool _ready;
            private Transform _trunk;
            private float _liftDelay;
            private int _nextLeg;
            private static readonly int[] WalkOrder = {0,2,1,3};

            internal void Reset() => _ready=false;

            internal void Advance(Transform[] legs, bool dog, float dt, float swipe)
            {
                Transform root=legs[0].parent;
                float stride=dog ? .105f : .084f;
                float scale=Mathf.Abs(root.lossyScale.z);
                if (_trunk==null)
                {
                    _trunk=root.Find("Spine");
                    for (int i=0;i<4;i++) _feet[i].RestHip=legs[i].localPosition;
                }
                var first=root.TransformPoint(RestPaw(_feet[0].RestHip));
                if (!_ready || (first-_feet[0].Nominal).sqrMagnitude > scale*scale*.36f)
                {
                    for (int i=0;i<4;i++)
                    {
                        Vector3 hip=_feet[i].RestHip;
                        Vector3 rest=root.TransformPoint(RestPaw(hip));
                        _feet[i]=new Step { Anchor=rest, Nominal=rest, RestHip=hip };
                    }
                    _ready=true; _liftDelay=0; _nextLeg=0;
                }
                int airborne=0;
                float load=0, roll=0;
                for (int i=0;i<4;i++) if (_feet[i].Swing) airborne++;
                _liftDelay-=dt;
                int firstBeat=_nextLeg;
                for (int beat=0;beat<4;beat++)
                {
                    int order=(firstBeat+beat)%4, i=WalkOrder[order];
                    ref Step foot=ref _feet[i];
                    Vector3 nominal=root.TransformPoint(RestPaw(foot.RestHip));
                    Vector3 drift=nominal-foot.Anchor;
                    drift.y=0;
                    Vector3 travel=nominal-foot.Nominal;
                    travel.y=0;
                    foot.Nominal=nominal;
                    // A four-beat walk: rear paw advances first, then the forepaw on that side.
                    float threshold=stride*scale*(.64f+.09f*order);
                    if (!foot.Swing && dt>0 && _liftDelay<=0 && airborne<2 && drift.magnitude>threshold)
                    {
                        _nextLeg=(order+1)%4; airborne++;
                        float speed=travel.magnitude/Mathf.Max(.001f,dt);
                        foot.Duration=Mathf.Clamp(stride*scale/Mathf.Max(.001f,speed),.11f,dog ? .23f : .27f);
                        _liftDelay=foot.Duration*(dog ? .42f : .54f);
                        Vector3 lead=Vector3.ClampMagnitude(travel*(foot.Duration*1.55f/Mathf.Max(.001f,dt)),stride*scale*1.35f);
                        foot.Landing=nominal+lead;
                        foot.Elapsed=0; foot.Swing=true;
                    }
                    Vector3 target=foot.Anchor;
                    float lift=0;
                    if (foot.Swing)
                    {
                        foot.Elapsed+=dt;
                        float t=Mathf.Clamp01(foot.Elapsed/foot.Duration);
                        target=Vector3.Lerp(foot.Anchor,foot.Landing,Mathf.SmoothStep(0,1,t));
                        lift=Mathf.Pow(Mathf.Sin(t*Mathf.PI),2)*(dog ? .065f : .054f);
                        load+=lift;
                        roll+=lift*(i%2==0 ? 1 : -1);
                        if (t>=1) { foot.Anchor=foot.Landing; foot.Swing=false; }
                    }
                    Vector3 local=root.InverseTransformPoint(target);
                    local.y=.028f+lift;
                    float reach=i==2 ? Mathf.Max(0,swipe) : i==3 ? Mathf.Max(0,-swipe) : 0;
                    local+=new Vector3(0,.11f*reach,.068f*reach);
                    PlacePaw(legs[i],i,dog,foot.RestHip,local);
                }
                _trunk.localPosition=new Vector3(roll*(dog ? .09f : .16f),load*(dog ? .12f : .065f),0);
                _trunk.localRotation=Quaternion.Euler(0,0,roll*(dog ? 12 : 18));
            }
        }

        private static void Skin(Transform root, Transform trunk, string variant, Transform head, Transform tail, Transform[] legs)
        {
            var joints = new List<Transform> { root, trunk, head, tail };
            foreach (var hip in legs)
            {
                var knee = hip.GetChild(0);
                joints.Add(hip);
                joints.Add(knee);
                joints.Add(knee.GetChild(0));
            }
            var bones = joints.ToArray();
            var filters = root.GetComponentsInChildren<MeshFilter>();
            var materials = new List<Material>();
            foreach (var filter in filters)
                foreach (var material in filter.GetComponent<MeshRenderer>().sharedMaterials)
                    if (!materials.Contains(material)) materials.Add(material);
            string key = "Rig." + variant;
            if (!AnimalMeshes.TryGetValue(key, out var mesh))
            {
                var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var weights = new List<BoneWeight>();
                var groups = new List<int>[materials.Count]; for (int i = 0; i < groups.Length; i++) groups[i] = new List<int>();
                foreach (var filter in filters)
                {
                    int bone = 0;
                    for (Transform owner = filter.transform; owner != null; owner = owner.parent)
                    { int index = System.Array.IndexOf(bones, owner); if (index >= 0) { bone = index; break; } }
                    Matrix4x4 matrix = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    Matrix4x4 normalMatrix = matrix.inverse.transpose;
                    var source = filter.sharedMesh; int offset = vertices.Count;
                    foreach (var position in source.vertices) vertices.Add(matrix.MultiplyPoint3x4(position));
                    foreach (var normal in source.normals) normals.Add(normalMatrix.MultiplyVector(normal).normalized);
                    if (filter.name == "LegSleeve")
                    {
                        int knee = System.Array.IndexOf(bones, bones[bone].GetChild(0));
                        float joint = bones[knee].localPosition.y;
                        foreach (var v in source.vertices)
                        {
                            float lower = Mathf.SmoothStep(0,1,Mathf.InverseLerp(joint+.032f,joint-.032f,v.y));
                            weights.Add(lower<=.5f
                                ? new BoneWeight { boneIndex0=bone, weight0=1-lower, boneIndex1=knee, weight1=lower }
                                : new BoneWeight { boneIndex0=knee, weight0=lower, boneIndex1=bone, weight1=1-lower });
                        }
                    }
                    else for (int i=0;i<source.vertexCount;i++) weights.Add(new BoneWeight {boneIndex0=bone,weight0=1});
                    var sourceMaterials = filter.GetComponent<MeshRenderer>().sharedMaterials;
                    for (int sub = 0; sub < source.subMeshCount; sub++)
                    {
                        var triangles = groups[materials.IndexOf(sourceMaterials[sub])];
                        foreach (int vertex in source.GetTriangles(sub)) triangles.Add(offset + vertex);
                    }
                }
                var bindposes = new Matrix4x4[bones.Length];
                for (int i = 0; i < bones.Length; i++) bindposes[i] = bones[i].worldToLocalMatrix * root.localToWorldMatrix;
                mesh = new Mesh {name=key+" ("+filters.Length+" shapes)"}; mesh.SetVertices(vertices); mesh.SetNormals(normals);
                mesh.boneWeights = weights.ToArray(); mesh.bindposes = bindposes; mesh.subMeshCount = groups.Length;
                for (int i = 0; i < groups.Length; i++) mesh.SetTriangles(groups[i],i);
                mesh.RecalculateBounds(); AnimalMeshes.Add(key,mesh);
            }
            var renderer = root.gameObject.AddComponent<SkinnedMeshRenderer>(); renderer.sharedMesh = mesh;
            renderer.sharedMaterials = materials.ToArray(); renderer.bones = bones; renderer.rootBone = root; renderer.quality = SkinQuality.Bone2;
            renderer.localBounds = new Bounds(mesh.bounds.center, mesh.bounds.size + Vector3.one * .4f);
            foreach (var filter in filters)
            { Object.DestroyImmediate(filter.GetComponent<MeshRenderer>()); Object.DestroyImmediate(filter); }
        }
    }
}
