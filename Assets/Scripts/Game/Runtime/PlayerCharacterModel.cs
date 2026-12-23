using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace PCShopSell.Game.Runtime
{
    /// <summary>Shared rig and materials for sculpted characters.</summary>
    internal sealed partial class PlayerCharacterModel : MonoBehaviour
    {
        internal const float HipHeight = .755f, LegSegment = .3425f, AnkleHeight = .07f;

        private enum Paint : byte { Skin, Hair, Brow, Eye, Lip, Top, Trim, Pants, Sole, Shoe, Cream, Tie, Ink, HairLight, Bow, Ivory }

        private sealed class ModelMesh
        {
            public Mesh Mesh;
            public Paint[] Paints;
            public Texture2D Hairline;
        }

        private static readonly Dictionary<string, ModelMesh> Meshes = new Dictionary<string, ModelMesh>();
        private SkinnedMeshRenderer _core, _top, _legs;
        private static readonly Dictionary<Mesh, Mesh> WorkshopSleeves = new Dictionary<Mesh, Mesh>();
        private bool _workshopTorso;
        private Transform[] _bones;
        private string _coreId, _topId, _legwearId;
        private bool _bedPose;
        private bool _cookingGrip;
        private Matrix4x4[] _bindPoses;
        private Material[] _paint;
        private bool _prefersSkirt;
        internal bool PaintedSample { get; private set; }
        internal enum Stance { Default, HandOnPocket, HandsTogether }
        internal Stance StandingStyle => _coreId switch
        {
            "NpcHead-painted_date_pixel" => Stance.HandOnPocket,
            "NpcHead-twintail" => Stance.HandsTogether,
            _ => Stance.Default
        };

        internal void Build(Transform visual, Transform torso, FigureAppearance appearance, NpcLook npc)
        {
            PaintedSample = appearance == FigureAppearance.Player || npc.Head is "baker" or "twintail" || npc.Head?.StartsWith("painted_",StringComparison.Ordinal)==true;
            _bones = new Transform[18];
            // Root-weighted vertices include the shirt hem, waistband and upper legs.
            // Give them their own pelvis transform so a bed pose can tilt them without moving the rig.
            _bones[0] = Joint(visual, "PelvisSkin", Vector3.zero);
            _bones[1] = torso;
            _bones[2] = Joint(torso, "Head", new Vector3(0, 1.275f, .015f));
            for (int i = 0; i < 2; i++)
            {
                float sign = i == 0 ? -1 : 1;
                string side = i == 0 ? "L" : "R";
                int arm = 3 + i * 3;
                _bones[arm] = Joint(torso, "Shoulder" + side, new Vector3(sign * .133824f, 1.165f, .00384f));
                _bones[arm + 1] = Joint(_bones[arm], "Elbow", new Vector3(sign * .055896f, -.269f, .00672f));
                _bones[arm + 2] = Joint(_bones[arm + 1], "Hand", new Vector3(sign * .03964f, -.191f, .01344f));
                int leg = 9 + i * 3;
                _bones[leg] = Joint(visual, "Hip" + side, new Vector3(sign * .09064f, HipHeight, 0));
                _bones[leg + 1] = Joint(_bones[leg], "Knee" + side, Vector3.down * LegSegment);
                _bones[leg + 2] = Joint(_bones[leg + 1], "Foot" + side, Vector3.down * LegSegment);
            }
            _bones[15] = Joint(_bones[2], "HairTailL", new Vector3(-.151f, .10f, -.08f));
            _bones[16] = Joint(_bones[2], "HairTailR", new Vector3(.151f, .10f, -.08f));
            _bones[17] = Joint(visual, "GarmentHem", new Vector3(0, HipHeight, 0));
            _bindPoses = new Matrix4x4[_bones.Length];
            Matrix4x4 meshToWorld = visual.localToWorldMatrix;
            for (int i = 0; i < _bones.Length; i++)
                _bindPoses[i] = _bones[i].worldToLocalMatrix * meshToWorld;
            if (PaintedSample)
            {
                _bones[2].localScale = Vector3.one * 1.18f;
                _bones[2].localPosition += Vector3.down * .010f;
            }

            _core = Renderer(visual, "Character");
            _paint = new Material[Enum.GetValues(typeof(Paint)).Length];
            SetPaint(Paint.Skin, "ECA16F", .25f, 1);
            SetPaint(Paint.Hair, "765039", .31f, 2);
            SetPaint(Paint.Brow, "523527");
            SetPaint(Paint.Eye, "30221E", .70f, 3);
            SetPaint(Paint.Lip, "96523F");
            SetPaint(Paint.Sole, "514335");
            SetPaint(Paint.Shoe, "6C5744", .23f, 4);
            SetPaint(Paint.Cream, "F0DDC0");
            SetPaint(Paint.Tie, "683C3F");
            if (PaintedSample)
            {
                SetPaint(Paint.Skin, "F4B080", .12f, 1);
                SetPaint(Paint.Hair, "39302E", .12f, 2);
                SetPaint(Paint.Brow, "79543F", .12f, 11);
                SetPaint(Paint.Eye, "50362A", .12f, 3);
                SetPaint(Paint.Lip, "B47554");
                SetPaint(Paint.Ink, "39302A");
                SetPaint(Paint.HairLight, "493B38", .12f, 2);
                SetPaint(Paint.Cream, "EADAC5");
                SetPaint(Paint.Ivory, "E8DEC9", .12f);
                SetPaint(Paint.Shoe, "89613E", .12f, 4);
            }
            if (appearance == FigureAppearance.Npc)
            {
                _prefersSkirt = npc.PrefersSkirt;
                _paint[(int)Paint.Skin] = PlayerPaint(npc.Skin, .25f, PaintedSample && npc.Head == "twintail" ? 12 : 1);
                _paint[(int)Paint.Hair] = PlayerPaint(npc.Hair, .31f, 2);
                if (npc.HeadAccent.HasValue && npc.Head.StartsWith("painted_date_", StringComparison.Ordinal))
                    _paint[(int)Paint.Tie] = PlayerPaint(npc.HeadAccent.Value, .14f);
                _paint[(int)Paint.Brow] = PaintedSample ? PlayerPaint(ArtDirection.Hex("79543F"), .12f, 11)
                    : PlayerPaint(Color.Lerp(npc.Hair, ArtDirection.Hex("382729"), .68f), .12f);
                if (PaintedSample) _paint[(int)Paint.HairLight] = PlayerPaint(Color.Lerp(npc.Hair, ArtDirection.Hex("B57A58"), .19f), .12f, 2);
                if (PaintedSample) SetPaint(Paint.Shoe, npc.Head == "twintail" ? "805935" : "89613E", .12f, 4);
                if (PaintedSample) _residentFeatures = ResidentFeatures(npc);
                _top = Renderer(visual, "Clothing");
                _legs = Renderer(visual, "Legwear and shoes");
                Apply(_core, "NpcHead-" + npc.Head);
                return;
            }
            if (appearance is FigureAppearance.Florist or FigureAppearance.Coach)
            {
                bool florist = appearance == FigureAppearance.Florist;
                SetPaint(Paint.Skin, florist ? "ECB090" : "DEA078", .25f, 1);
                SetPaint(Paint.Hair, florist ? "51353F" : "3C2C2C", .31f, 2);
                SetPaint(Paint.Brow, florist ? "69434C" : "3C2C2C");
                SetPaint(Paint.Lip, florist ? "A85862" : "955F50");
                SetPaint(Paint.Top, florist ? "A15C72" : "363B48");
                SetPaint(Paint.Trim, florist ? "7B4A62" : "9398A4");
                SetPaint(Paint.Pants, florist ? "68516D" : "343845");
                SetPaint(Paint.Cream, florist ? "F3DFCD" : "E2E1DC");
                SetPaint(Paint.Tie, "CFAB72", .28f, 4);
                SetPaint(Paint.Shoe, florist ? "63444E" : "4D535C", .23f, 4);
                SetPaint(Paint.Sole, florist ? "42333C" : "C3C2BC");
                Apply(_core, florist ? "Su" : "Zheng");
                return;
            }
            if (appearance != FigureAppearance.Player)
            {
                bool clerk = appearance == FigureAppearance.PhoneClerk;
                SetPaint(Paint.Skin, clerk ? "F0AE89" : "E7A37D", .25f, 1);
                SetPaint(Paint.Hair, clerk ? "473037" : "614139", .31f, 2);
                SetPaint(Paint.Brow, clerk ? "573741" : "322A2B");
                SetPaint(Paint.Lip, clerk ? "A45554" : "96523F");
                SetPaint(Paint.Top, clerk ? "41415C" : "984D3E");
                SetPaint(Paint.Trim, clerk ? "53536A" : "A35646");
                SetPaint(Paint.Pants, clerk ? "BCA99B" : "44404A");
                SetPaint(Paint.Cream, clerk ? "F4DFCC" : "35313B");
                SetPaint(Paint.Tie, clerk ? "CDA879" : "454359", .24f);
                SetPaint(Paint.Shoe, clerk ? "4B3940" : "524038", .23f, 4);
                SetPaint(Paint.Sole, "392F33");
                Apply(_core, clerk ? "Tang" : "Chen");
                return;
            }
            _top = Renderer(visual, "Shirt");
            _legs = Renderer(visual, "Trousers");
            _look = current;
            _hair = Renderer(visual, "Hairstyle");
            Apply(_core, "PaintedCore");
            Apply(_hair, "CreatorHair" + _look.Hair);
        }

        internal void Dress(string cut, Color shirt, Color trousers, string topMesh = null, string bottomMesh = null)
        {
            bool shortSleeve = cut is "short" or "sport";
            if (bottomMesh != null) SetPaint(Paint.Shoe, "706961", .12f);
            else if (PaintedSample) SetPaint(Paint.Shoe, "89613E", .12f, 4);
            else SetPaint(Paint.Shoe, "6C5744", .23f, 4);
            Apply(_core, shortSleeve ? "PaintedCoreShort" : "PaintedCore");
            _paint[(int)Paint.Top] = PlayerPaint(shirt, .14f, cut == "paintedJacket" ? 5 : 0);
            _paint[(int)Paint.Trim] = PlayerPaint(Color.Lerp(shirt, ArtDirection.Hex("5E352A"), .23f), .12f, cut == "paintedJacket" ? 5 : 0);
            _paint[(int)Paint.Pants] = PlayerPaint(Color.Lerp(trousers, ArtDirection.Hex("677186"), .18f), .10f, 10);
            Apply(_top, topMesh ?? (cut == "paintedJacket" ? "PaintedJacket" : shortSleeve ? "short" : cut is "winter" or "formal" ? cut : "long"));
            Apply(_legs, bottomMesh ?? (shortSleeve ? "shorts" : cut == "paintedJacket" ? "PaintedTrousers" : "trousers"));
        }

        internal void DressNpc(string cut, Color shirt, Color trousers, Color layer, Color accent, string bottom=null)
        {
            bool population=cut.StartsWith("painted_",StringComparison.Ordinal);
            string style=population?cut.Substring(8):cut;
            bool uniform = cut is "uniform" or "apron" or "patrol";
            string bottoms = cut is "singer" or "chef" ? cut : _prefersSkirt && !uniform && cut != "coat" ? "skirt"
                : cut == "short" ? "shorts" : "pants";
            if(bottom!=null)bottoms=bottom;
            else if(population)bottoms="painted_"+(_prefersSkirt?"skirt":"pants");
            _paint[(int)Paint.Top] = PlayerPaint(shirt, .14f, !PaintedSample ? 0 : cut == "chef" ? 6 : cut == "singer" ? 8 : 0);
            Color trim = style == "patrol" ? accent : style is "apron" or "apronbow" or "chef" or "singer" or "waistapron" or "hoodie" or "windbreaker" ? layer : Color.Lerp(shirt, layer, .32f);
            _paint[(int)Paint.Trim] = PlayerPaint(trim, .14f, !PaintedSample ? 0 : cut == "chef" ? 7 : cut == "singer" ? 19 : 0);
            _paint[(int)Paint.Pants] = PlayerPaint(trousers, .10f, !PaintedSample ? 0 : cut == "singer" ? 9 : 10);
            _paint[(int)Paint.Cream] = PlayerPaint(cut == "singer" ? accent : cut == "chef" ? ArtDirection.Hex("DAB36A") : layer, .12f);
            _paint[(int)Paint.Tie] = PlayerPaint(accent, .22f);
            if(population)
            {
                int surface = style switch
                {
                    "floral" or "floralblazer" or "flowerblouse" => 13,
                    "knitvest" => 14,
                    "date_golf" or "date_sailor" => 15,
                    "jacket" or "workjacket" or "workbadge" or "date_moto" or "date_driver"
                        or "date_denim" or "date_map" or "date_critic" or "date_cape" or "date_pixel" => 5,
                    "date_clockwork" or "date_rose" or "date_pinafore" => 8,
                    _ => 0
                };
                _paint[(int)Paint.Top]=PlayerPaint(shirt,.12f,surface);
                _paint[(int)Paint.Trim]=PlayerPaint(trim,.12f,style is "apron" or "apronbow" or "waistapron"?7:0);
                _paint[(int)Paint.Pants]=PlayerPaint(trousers,.10f,bottoms.Contains("skirt")?9:10);
                if(style=="landlady")_paint[(int)Paint.Cream]=PlayerPaint(layer,.12f,13);
            }
            if (bottoms == "painted_cuffed")
            {
                SetPaint(Paint.Shoe, "ECD7B8", .12f, 4);
                SetPaint(Paint.Sole, "847978");
            }
            else if (bottoms == "singer")
            {
                SetPaint(Paint.Shoe, "443033", .12f, 4);
                SetPaint(Paint.Sole, "352D37");
            }
            Apply(_top, "NpcTop-" + cut);
            Apply(_legs, "NpcBottom-" + bottoms);
        }

        private void SetPaint(Paint part, string hex, float smoothness = .12f, int surface = 0) =>
            _paint[(int)part] = PlayerPaint(ArtDirection.Hex(hex), smoothness, surface);

        private static readonly Dictionary<(Color, float, int, bool), Material> PlayerMaterials = new Dictionary<(Color, float, int, bool), Material>();
        private Material PlayerPaint(Color color, float smoothness, int surface = 0)
        {
            if (PlayerMaterials.TryGetValue((color, smoothness, surface, PaintedSample), out var material) && material != null) return material;
            var shader = Resources.Load<Shader>(PaintedSample ? "Characters/PlayerPainted" : "Characters/PlayerSoftClay");
            material = shader != null ? new Material(shader) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = "Player soft clay " + color;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Grain", surface == 0 || PaintedSample && surface >= 5 && surface <= 10 ? .009f : .002f);
            material.SetFloat("_SurfaceKind", surface);
            if (PaintedSample && surface is 1 or 12) material.EnableKeyword("TOWN_FACE");
            PlayerMaterials[(color, smoothness, surface, PaintedSample)] = material;
            return material;
        }

        private SkinnedMeshRenderer Renderer(Transform parent, string name)
        {
            var renderer = Joint(parent, name, Vector3.zero).gameObject.AddComponent<SkinnedMeshRenderer>();
            renderer.rootBone = parent;
            renderer.localBounds = new Bounds(new Vector3(0, .78f, 0), new Vector3(1.45f, 2.02f, 1.45f));
            renderer.quality = SkinQuality.Bone4;
            renderer.forceMatrixRecalculationPerRender = true;
            return renderer;
        }

        private bool _strideSkirt, _strideCoat;

        private void Apply(SkinnedMeshRenderer renderer, string id)
        {
            if (renderer == _core) _coreId = id;
            if (renderer == _top) _topId = id;
            if (renderer == _legs) _legwearId = id;
            var model = GetModel(id, renderer == _core && _cookingGrip, _bedPose && renderer == _legs && IsSkirt(id));
            var geometry = renderer == _top && _workshopTorso ? SleevesOf(model.Mesh) : model.Mesh;
            if (renderer.sharedMesh != geometry)
            {
                if (_look != null && renderer.sharedMesh != null)
                    for (int i = 0; i < renderer.sharedMesh.subMeshCount; i++) renderer.SetPropertyBlock(null, i);
                renderer.sharedMesh = geometry;
                if (renderer == _legs)
                {
                    _longSkirt = geometry.GetBlendShapeIndex("HemFollow") == 3;
                    _strideSkirt = !_longSkirt && geometry.GetBlendShapeIndex("SkirtStride") == 1;
                    _sweep = _trail = _sway = 0;
                }
                if (renderer == _top) _strideCoat = geometry.GetBlendShapeIndex("SkirtStride") == 1;
                renderer.bones = _bones;
            }
            var materials = new Material[model.Paints.Length];
            for (int i = 0; i < materials.Length; i++) materials[i] = _paint[(int)model.Paints[i]];
            renderer.sharedMaterials = materials;
            ApplyLook(renderer, model);
        }

        internal void ApplyWorkshopLook(string id)
        {
            if (WorkshopLibrary.AttachFigurePart(id + ":head", _bones[2])) _core.enabled = false;
            _workshopTorso = WorkshopLibrary.AttachFigurePart(id + ":torso", _bones[1]);
            if (_workshopTorso && _topId != null) Apply(_top, _topId);
        }

        private static Mesh SleevesOf(Mesh original)
        {
            if (WorkshopSleeves.TryGetValue(original, out var cached) && cached != null) return cached;
            var mesh = Instantiate(original);
            mesh.name = original.name + " · 工坊袖部";
            var weights = original.boneWeights;
            bool IsChest(int vertex) => weights[vertex].boneIndex0 is 0 or 1 or 17;
            for (int section = 0; section < original.subMeshCount; section++)
            {
                int[] source = original.GetTriangles(section);
                var keep = new List<int>();
                for (int i = 0; i < source.Length; i += 3)
                    if (!(IsChest(source[i]) && IsChest(source[i + 1]) && IsChest(source[i + 2])))
                    { keep.Add(source[i]); keep.Add(source[i + 1]); keep.Add(source[i + 2]); }
                mesh.SetTriangles(keep, section, false);
            }
            return WorkshopSleeves[original] = mesh;
        }

        private static bool IsSkirt(string id) => id.Contains("skirt") || id == "NpcBottom-singer";

        internal void SetBedClothingPose(bool active)
        {
            if (!active && !_bedPose) return;
            var pelvis = _bones[0];
            var rotation = Quaternion.identity;
            if (active)
            {
                var thighs = Quaternion.Slerp(_bones[9].localRotation, _bones[12].localRotation, .5f);
                rotation = Quaternion.Slerp(_bones[1].localRotation, thighs, .35f);
            }
            Vector3 pivot = Vector3.up * HipHeight;
            pelvis.SetLocalPositionAndRotation(pivot - rotation * pivot, rotation);
            if (_bedPose == active) return;
            _bedPose = active;
            if (_legwearId != null && IsSkirt(_legwearId)) Apply(_legs, _legwearId);
        }

        // A skirt is one continuous surface. Blend across the centre seam as the legs swing off
        // the bed at different times, and across the knee only where the skirt reaches the shin.
        private static BoneWeight BedSkirtWeight(Vector3 point, (float weight, int bone)[] influences)
        {
            float right = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.08f, .08f, point.x));
            float waist = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(HipHeight - .09f, HipHeight + .01f, point.y));
            if (waist > 0)
            {
                influences[0] = (waist, 0);
                influences[1] = ((1 - waist) * (1 - right), 9);
                influences[2] = ((1 - waist) * right, 12);
                influences[3] = (0, 0);
            }
            else
            {
                const float knee = HipHeight - LegSegment;
                float thigh = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(knee - .07f, knee + .07f, point.y));
                influences[0] = (thigh * (1 - right), 9);
                influences[1] = (thigh * right, 12);
                influences[2] = ((1 - thigh) * (1 - right), 10);
                influences[3] = ((1 - thigh) * right, 13);
            }
            Array.Sort(influences, (a, b) => b.weight.CompareTo(a.weight));
            return new BoneWeight {
                boneIndex0 = influences[0].bone, weight0 = influences[0].weight,
                boneIndex1 = influences[1].bone, weight1 = influences[1].weight,
                boneIndex2 = influences[2].bone, weight2 = influences[2].weight,
                boneIndex3 = influences[3].bone, weight3 = influences[3].weight
            };
        }

        internal void SetCookingGrip(bool gripping)
        {
            if (_cookingGrip == gripping) return;
            _cookingGrip = gripping;
            Apply(_core, _coreId);
        }

        internal void SetGarmentSeat(float blend,float stride,float dt)
        {
            SetGarmentSeat(_top,blend);SetGarmentSeat(_legs,blend);
            SetSkirtStride(stride, blend);
            if (_longSkirt) DrapeLongSkirt(blend, dt);
        }

        private static void SetGarmentSeat(SkinnedMeshRenderer renderer, float blend)
        {
            if (renderer != null && renderer.sharedMesh != null && renderer.sharedMesh.blendShapeCount > 0)
                renderer.SetBlendShapeWeight(0, Mathf.Clamp01(blend) * 100f);
        }

        // 后摆跟随后撤的膝盖与脚踝，前片仍由原来的裙摆骨抬起。
        private static void AddSkirtStride(Mesh mesh,List<Vector3> points,List<bool> cloth)
        {
            var shift=new Vector3[points.Count];
            var lift=new Vector3[points.Count];
            for(int i=0;i<points.Count;i++)
            {
                if (!cloth[i])continue;
                Vector3 p=points[i];
                float length=Mathf.Max(0,.737f-p.y);
                float rear=Ease(.064f,-.063f,p.z);
                float side=Ease(.07f,.15f,Mathf.Abs(p.x));
                shift[i]=new Vector3(.093f*side*Mathf.Sign(p.x),.16f*rear,-.63f*rear)*length;
                float front=Ease(-.024f,.08f,p.z)*Ease(.758f,.598f,p.y);
                lift[i]=new Vector3(.031f*side*Mathf.Sign(p.x),0,.047f)*front;
            }
            mesh.AddBlendShapeFrame("SkirtStride",100,shift,null,null);
            mesh.AddBlendShapeFrame("SkirtKnee",100,lift,null,null);
        }
        private void SetSkirtStride(float stride, float seated)
        {
            if (!_strideSkirt && !_strideCoat)return;
            float back=0,forward=0;
            for(int hip=9;hip<=12;hip+=3)
            {
                var thigh=_bones[hip].localRotation;
                var knee=thigh*_bones[hip+1].localPosition;
                forward=Mathf.Max(forward,knee.z);
                var foot=knee+(thigh*_bones[hip+1].localRotation)*_bones[hip+2].localPosition;
                back=Mathf.Max(back,Mathf.Max((-knee.z-.023f)/.164f,(-foot.z-.064f)/.28f));
            }
            // 窄裙在原地蹲下和收步时仍要给膝盖留空。宽松短裙有余量，额外抬起会挤到手腕。
            float amount = 100 * (1 - seated);
            float trail = amount * Mathf.Clamp01(back) * stride;
            float narrow = amount * Ease(.005f, .108f, forward);
            float regular = amount * stride * Ease(.027f, .176f, forward);
            if (_strideSkirt) ApplyStride(_legs, trail, _legwearId == "NpcBottom-painted_pencilskirt" ? narrow : regular);
            if (_strideCoat) ApplyStride(_top, trail, narrow);
        }

        private static void ApplyStride(SkinnedMeshRenderer part,float trail,float lift)
        {
            part.SetBlendShapeWeight(1,trail);
            part.SetBlendShapeWeight(2,lift);
        }

        private static Vector3 SeatedSkirt(Vector3 p)
        {
            // 坐下后裙子围住大腿，长裙越过膝盖后下垂，后摆收在坐面上。
            float d=Mathf.Max(0,HipHeight-p.y);
            float front=Ease(-.09f,.095f,p.z);
            float reach=Mathf.Min(d,.347f);
            float over=Mathf.Max(0,d-.347f);
            float y=.755f-.19f*reach+Mathf.Lerp(-.090f,.105f,front);
            y+=.023f*Mathf.Sin(reach*9f);
            float z=reach+.037f*front-(.048f+.058f*Ease(.192f,.33f,d))*(1-front);
            // 在坐骨下方压平布料。越过膝盖的长摆随褶子垂下，保留左右弧度。
            y += (.018f - .030f * Ease(.152f, .267f, d)) * (1 - front);
            float drop = Ease(.28f, .503f, d);
            float edge = Ease(.10f, .222f, Mathf.Abs(p.x));
            float ripple = Mathf.Cos(41 * p.x);
            y -= over * (.77f + .66f * front);
            y -= drop * (.035f * front + .011f * edge + .006f * ripple);
            z += Mathf.Min(over, .059f) * Mathf.Lerp(-.46f, 1.02f, front);
            z += drop * front * (.012f * ripple - .047f * edge);
            var folded = new Vector3(p.x * (1.04f + .026f * drop), y, z);
            return Vector3.Lerp(p,folded,Ease(.788f,.616f,p.y));
        }

        private static Vector3 SeatedClothPoint(Vector3 p, bool skirt, float clearance)
        {
            if (p.y >= .81f) return p;
            if(skirt)
            {
                var seat=SeatedSkirt(p);
                if (clearance>=.03f)
                {
                    float edge=Ease(.736f,.589f,p.y);
                    seat.x*=1+.065f*edge;
                    seat.y+=.024f*edge*Ease(-.04f,.06f,p.z);
                }
                return seat;
            }
            float t = Mathf.Clamp01((.81f - p.y) / .334f);
            float along = Mathf.SmoothStep(0, 1, t);
            float y = .81f + .04f * Mathf.Sin(Mathf.PI * t) - .010f * t * t * t;
            y += clearance * Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.25f));
            return new Vector3(p.x, y, p.z + .275f * along);
        }

        private static void AddSeatedCloth(Mesh mesh, List<Vector3> positions, List<Vector3> normals,
            List<BoneWeight> weights, List<bool> cloth, bool skirt, float clearance)
        {
            if (!cloth.Contains(true)) return;
            var delta = new Vector3[positions.Count];var deltaNormal = new Vector3[positions.Count];
            var pivot = new Vector3(0, HipHeight, 0);
            var hem = Matrix4x4.Translate(pivot) * Matrix4x4.Rotate(Quaternion.Euler(-78, 0, 0)) * Matrix4x4.Translate(-pivot);
            for (int i = 0; i < positions.Count; i++)
            {
                if (!cloth[i]) continue;
                var w = weights[i];
                float amount = (w.boneIndex0 == 17 ? w.weight0 : 0) + (w.boneIndex1 == 17 ? w.weight1 : 0)
                    + (w.boneIndex2 == 17 ? w.weight2 : 0) + (w.boneIndex3 == 17 ? w.weight3 : 0);
                var skin = Matrix4x4.identity;
                for (int row = 0; row < 3; row++)
                    for (int col = 0; col < 4; col++)skin[row,col] = Mathf.Lerp(skin[row,col],hem[row,col],amount);
                var inverse = skin.inverse;var p = positions[i];
                delta[i] = inverse.MultiplyPoint3x4(SeatedClothPoint(p,skirt,clearance)) - p;
                const float step = .0001f;
                var jacobian = Matrix4x4.identity;
                for (int axis = 0; axis < 3; axis++)
                {
                    var h = Vector3.zero;h[axis] = step;
                    var derivative = (SeatedClothPoint(p+h,skirt,clearance)-SeatedClothPoint(p-h,skirt,clearance))/(2*step);
                    jacobian.SetColumn(axis,new Vector4(derivative.x,derivative.y,derivative.z,0));
                }
                // 曲面铺平时三维雅可比可奇异，直接变换两条切线，避免法线变零或翻面。
                var n = normals[i];
                var tangent = Vector3.Cross(n,Mathf.Abs(n.y) < .8f ? Vector3.up : Vector3.right).normalized;
                var bitangent = Vector3.Cross(n,tangent);
                var targetNormal = Vector3.Cross(jacobian.MultiplyVector(tangent),jacobian.MultiplyVector(bitangent)).normalized;
                if (targetNormal.sqrMagnitude < .1f) targetNormal = n;
                deltaNormal[i] = inverse.MultiplyVector(targetNormal).normalized - normals[i];
            }
            mesh.AddBlendShapeFrame("SeatedCloth",100,delta,deltaNormal,null);
        }

        // The asset stores vertex data in rest-pose world units. This keeps the sculpt out of the frame loop.
        private ModelMesh GetModel(string id, bool gripping, bool bedSkirt)
        {
            string cacheKey = PaintedSample ? id + ":painted" : id;
            int variant = _fringeVariant != 0 && id.StartsWith("NpcHead-",StringComparison.Ordinal) ? _fringeVariant : 0;
            if (variant != 0) cacheKey += ":fringe" + variant;
            if (gripping) cacheKey += ":spatula";
            if (bedSkirt) cacheKey += ":bed";
            if (Meshes.TryGetValue(cacheKey, out var model) && model.Mesh != null) return model;
            bool creatorCore = id == "PaintedCore" || id == "PaintedCoreShort";
            bool townHead = PaintedSample && (creatorCore || id.StartsWith("NpcHead-", StringComparison.Ordinal));
            int profile = townHead && !creatorCore ? ResidentFace(id) : 0;
            bool creatorHair = id.StartsWith("CreatorHair", StringComparison.Ordinal);
            ArraySegment<byte> data;
            if (creatorHair)
                data = HairData(int.Parse(id.Substring("CreatorHair".Length)));
            else
            {
                var asset = Resources.Load<TextAsset>("Characters/PlayerB-" + id);
                if (asset == null) throw new InvalidOperationException("Missing player character mesh " + id);
                data = new ArraySegment<byte>(asset.bytes);
            }
            using var bytes = new MemoryStream(data.Array, data.Offset, data.Count, false);
            using var body = new BinaryReader(bytes);
            uint format = body.ReadUInt32();
            bool authoredSurface = format == 0x324D4250;
            if (format != 0x314D4250 && !authoredSurface) throw new InvalidDataException("Unsupported player mesh " + id);
            int count = body.ReadInt32();
            var gripAsset = gripping ? Resources.Load<TextAsset>("Characters/PlayerB-SpatulaHand") : null;
            using var grip = gripping ? new BinaryReader(new MemoryStream(gripAsset.bytes, false)) : null;
            if (gripping && (grip.ReadUInt32() != 0x314D4250 || grip.ReadInt32() != 1))
                throw new InvalidDataException("Invalid spatula hand mesh");
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var weights = new List<BoneWeight>();
            var layers = new List<Vector2>();
            var surfacePositions = new List<Vector3>();
            var surfaceNormals = new List<Vector3>();
            var cloth = new List<bool>();
            var triangles = new Dictionary<Paint, List<int>>();
            var paints = new List<Paint>();
            var bedInfluences = bedSkirt ? new (float weight, int bone)[4] : null;
            int faceVertices = 0;
            // 与 TownFace 的口型约定相同。只替换能识别的旧五官片，配件仍独立保留。
            const int original = -1, closedSmile = -2, openSmile = -3, toothyGrin = -4;
            int expression = original;
            bool spectacles = false;
            for (int section = 0; section < count + (gripping ? 1 : 0); section++)
            {
                bool handSection = section == count;
                var reader = handSection ? grip : body;
                byte paintCode = reader.ReadByte();
                bool authoredEdge = (paintCode & 128) != 0;
                bool clothSection = authoredSurface && (paintCode & 64) != 0;
                var paint = (Paint)(paintCode & 63);
                bool bedCloth = bedSkirt && (clothSection || id == "NpcBottom-skirt" && paint == Paint.Pants);
                bool outlinedBow = paint == Paint.Bow;
                bool authoredInk = paint == Paint.Ink;
                if (outlinedBow) paint = Paint.Brow; // 发结沿用眉色子网格，不新增材质批次。
                if (authoredInk) paint = id.StartsWith("NpcBottom", StringComparison.Ordinal) ? Paint.Pants : Paint.Top;
                float surfaceMark = authoredInk ? 2 : outlinedBow ? 1 : 0;
                if (paint == Paint.Hair && id is ("NpcHead-painted_worker" or "NpcHead-painted_officer" or "NpcHead-painted_cap"))
                    surfaceMark = 1; // 制服帽沿用发色，表面不加发丝高光。
                int vertexCount = reader.ReadInt32();
                int indexCount = reader.ReadInt32();
                // 原始点眼、眉条由贴在皮肤上的笔触接管。帽檐和眼镜也用同类材质，仍保留。
                bool feature = townHead && ((paintCode == (byte)Paint.Eye && vertexCount == 122)
                    || (paintCode == (byte)Paint.Brow && vertexCount == 142));
                if (townHead && faceVertices > 0)
                {
                    if (paintCode == (byte)Paint.Lip && vertexCount == 142) { expression = closedSmile; feature = true; }
                    if (paintCode == (byte)Paint.Lip && vertexCount == 92) feature = true;
                    if (authoredEdge && paint == Paint.Brow && vertexCount == 46) { expression = openSmile; feature = true; }
                    if (authoredEdge && paint == Paint.Ivory && vertexCount == 38 && expression == openSmile) { expression = toothyGrin; feature = true; }
                    if (authoredEdge && paint == Paint.Brow && vertexCount == 599) { spectacles = true; feature = true; }
                }
                if (feature || (creatorCore && paint == Paint.Hair))
                {
                    reader.BaseStream.Seek((long)vertexCount * (authoredSurface ? 68 : 44) + indexCount * 2L, SeekOrigin.Current);
                    continue;
                }
                bool faceSkin = townHead && section == 0 && paint == Paint.Skin;
                if (faceSkin) { surfaceMark = original; faceVertices = vertexCount; }
                int offset = positions.Count;
                for (int vertex = 0; vertex < vertexCount; vertex++)
                {
                    positions.Add(ReadVector(reader));
                    normals.Add(ReadVector(reader));
                    layers.Add(new Vector2(0, surfaceMark));
                    cloth.Add(clothSection);
                    weights.Add(new BoneWeight
                    {
                        boneIndex0 = reader.ReadByte(), boneIndex1 = reader.ReadByte(),
                        boneIndex2 = reader.ReadByte(), boneIndex3 = reader.ReadByte(),
                        weight0 = reader.ReadSingle(), weight1 = reader.ReadSingle(),
                        weight2 = reader.ReadSingle(), weight3 = reader.ReadSingle()
                    });
                    if (bedCloth) weights[weights.Count - 1] = BedSkirtWeight(positions[positions.Count - 1], bedInfluences);
                    surfacePositions.Add(authoredSurface && !handSection ? ReadVector(reader) : positions[positions.Count-1]);
                    surfaceNormals.Add(authoredSurface && !handSection ? ReadVector(reader) : normals[normals.Count-1]);
                    if (faceSkin)
                    {
                        var p = positions[positions.Count-1];
                        // 在变形前的真实脸面上绘制。温音的原款头模眼线偏低。
                        if (id == "NpcHead-twintail") p.y += .013f;
                        surfacePositions[surfacePositions.Count-1] = p;
                    }
                    if (profile > 0 && weights[weights.Count-1].boneIndex0 == 2)
                        positions[positions.Count-1] += FaceOffset(positions[positions.Count-1], profile, paint == Paint.Hair);
                }
                if ((creatorHair || townHead) && paint==Paint.Hair)
                    DrapeHair(id,offset,vertexCount,positions,weights);
                if (!triangles.TryGetValue(paint, out var indices))
                {
                    paints.Add(paint);
                    triangles.Add(paint, indices = new List<int>(indexCount));
                }
                var sectionIndices = new int[indexCount];
                for (int index = 0; index < indexCount; index++)
                    sectionIndices[index] = reader.ReadUInt16();
                if (gripping && !handSection && paint == Paint.Skin)
                {
                    // Omit the open right hand from both the skin and its outline. The overlap is inside the cuff.
                    int keep = 0;
                    for (int i = 0; i < indexCount; i += 3)
                    {
                        int first = offset + sectionIndices[i];
                        int bone = weights[first].boneIndex0;
                        float y = (positions[first].y + positions[offset + sectionIndices[i+1]].y
                            + positions[offset + sectionIndices[i+2]].y) / 3f;
                        if ((bone == 7 || bone == 8) && y < .719f) continue;
                        for (int j = 0; j < 3; j++) sectionIndices[keep++] = sectionIndices[i+j];
                    }
                    indexCount = keep;
                }
                for (int i = 0; i < indexCount; i++) indices.Add(offset + sectionIndices[i]);
                // 缓存的同一子网格内追加反面壳，与主体合在一次前向绘制。
                // 不创建额外 Renderer / Material / 每个人物独有的 Mesh。
                if (PaintedSample && !authoredEdge && !authoredInk && (outlinedBow || paint is not (Paint.Brow or Paint.Eye or Paint.Lip or Paint.Ink or Paint.HairLight)))
                {
                    // 衣片正面使用硬法线；轮廓壳在共位切边处平滑，避免薄衣片的描边断开。
                    var shellNormals = new Dictionary<Vector3, Vector3>();
                    for (int vertex = 0; vertex < vertexCount; vertex++)
                    {
                        var position=positions[offset+vertex];
                        shellNormals.TryGetValue(position,out var sum);
                        shellNormals[position]=sum+normals[offset+vertex];
                    }
                    int shellOffset = positions.Count;
                    for (int vertex = 0; vertex < vertexCount; vertex++)
                    {
                        positions.Add(positions[offset+vertex]);normals.Add(shellNormals[positions[offset+vertex]].normalized);
                        weights.Add(weights[offset+vertex]);layers.Add(new Vector2(1, surfaceMark));
                        surfacePositions.Add(surfacePositions[offset+vertex]);surfaceNormals.Add(surfaceNormals[offset+vertex]);
                        cloth.Add(clothSection);
                    }
                    for (int index = 0; index < indexCount; index += 3)
                    {
                        indices.Add(shellOffset+sectionIndices[index]);
                        indices.Add(shellOffset+sectionIndices[index+2]);
                        indices.Add(shellOffset+sectionIndices[index+1]);
                    }
                }
            }
            for (int i = 0; i < faceVertices; i++) layers[i] = new Vector2(0, expression);
            if (spectacles)
            {
                if (!triangles.TryGetValue(Paint.Brow, out var rims))
                {
                    paints.Add(Paint.Brow);
                    triangles.Add(Paint.Brow, rims = new List<int>());
                }
                AddSpectacles(positions, normals, surfacePositions, surfaceNormals, layers, weights, cloth, rims);
            }
            if (creatorHair || (townHead && !creatorCore))
                AddFringe(id,variant,positions,normals,surfacePositions,surfaceNormals,layers,weights,cloth,triangles);
            var mesh = new Mesh { name = "Player B · " + id, indexFormat = positions.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            if (PaintedSample)
            {
                mesh.SetUVs(1, layers);
                mesh.SetUVs(2, surfacePositions);
                mesh.SetUVs(3, surfaceNormals);
            }
            if (id == LongSkirt && !bedSkirt)
                for (int i = 0; i < cloth.Count; i++)
                    if (cloth[i]) weights[i] = new BoneWeight { boneIndex0 = 0, weight0 = 1 };
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = _bindPoses;
            if (IsSkirt(id) && triangles.TryGetValue(Paint.Skin, out var legs) && triangles.TryGetValue(Paint.Pants, out var fabric))
                AddUndershorts(positions, legs, fabric);
            mesh.subMeshCount = paints.Count;
            for (int i = 0; i < paints.Count; i++) mesh.SetTriangles(triangles[paints[i]], i, false);
            mesh.RecalculateBounds();
            if (PaintedSample && !bedSkirt) AddSeatedCloth(mesh, positions, normals, weights, cloth,
                id == "NpcBottom-singer" || id.Contains("skirt") || id.EndsWith("labcoat",StringComparison.Ordinal),
                id.Contains("painted_") || id == "NpcBottom-starter_wide" ? id.StartsWith("NpcTop",StringComparison.Ordinal) ? .034f : .018f : 0f);
            if (!bedSkirt && id == LongSkirt && mesh.blendShapeCount == 1)
                AddLongSkirtFolds(mesh, positions, cloth);
            else if (!bedSkirt && (IsSkirt(id) || id.EndsWith("labcoat",StringComparison.Ordinal)) && mesh.blendShapeCount==1)
                AddSkirtStride(mesh,positions,cloth);
            if (creatorCore || creatorHair) AddCreatorShapes(mesh, positions, weights, creatorHair);
            model = new ModelMesh { Mesh = mesh, Paints = paints.ToArray() };
            if ((creatorHair || townHead) && triangles.TryGetValue(Paint.Hair, out var hair))
                model.Hairline = TraceHairline(positions, hair, id == "NpcHead-twintail" ? .013f : 0);
            Meshes[cacheKey] = model;
            return model;
        }

        // Use the existing upper-leg surface for matching undershorts, including its outline.
        // This keeps the lining underneath the skirt on bent knees without adding a second shell.
        private static void AddUndershorts(List<Vector3> vertices, List<int> legs, List<int> fabric)
        {
            const float shortsHem = HipHeight - .19f;
            int keep = 0;
            for (int i = 0; i < legs.Count; i += 3)
            {
                int a = legs[i], b = legs[i + 1], c = legs[i + 2];
                if (vertices[a].y + vertices[b].y + vertices[c].y >= 3 * shortsHem)
                {
                    fabric.Add(a);
                    fabric.Add(b);
                    fabric.Add(c);
                }
                else
                {
                    legs[keep++] = a;
                    legs[keep++] = b;
                    legs[keep++] = c;
                }
            }
            legs.RemoveRange(keep, legs.Count - keep);
        }

        private static Vector3 ReadVector(BinaryReader reader) =>
            new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

        private static Transform Joint(Transform parent, string name, Vector3 position)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = position;
            return joint;
        }
    }
}
