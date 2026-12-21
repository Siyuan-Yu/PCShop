using System;
using System.Collections.Generic;
using System.IO;
using PCShopSell.Core.Session;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    internal sealed partial class PlayerCharacterModel
    {
        private static PlayerIdentity current = new PlayerIdentity();
        private static ArraySegment<byte>[] hairstyles;
        private SkinnedMeshRenderer _hair;
        private PlayerIdentity _look;
        private MaterialPropertyBlock _tint;
        private bool _holdEyesOpen;

        // 静态预览没有连续帧，避免定格在一次眨眼的中间。
        internal void HoldEyesOpen()
        {
            _holdEyesOpen = true;
            ApplyLook(_core, GetModel(_coreId, _cookingGrip, false));
        }
        private static readonly int Tint = Shader.PropertyToID("_BaseColor");

        internal static void UseIdentity(PlayerIdentity identity)
        {
            current = identity;
            foreach (var figure in UnityEngine.Object.FindObjectsOfType<PlayerCharacterModel>(true))
                if (figure._hair != null) figure.SetLook(identity);
        }

        internal void SetLook(PlayerIdentity look)
        {
            if (_hair == null) return;
            _look = look;
            Apply(_core, _coreId);
            Apply(_hair, "CreatorHair" + look.Hair);
            if (_topId != null) ApplyLook(_top, GetModel(_topId, false, false));
            if (_legwearId != null) ApplyLook(_legs, GetModel(_legwearId, false, _bedPose && IsSkirt(_legwearId)));
        }

        private static ArraySegment<byte> HairData(int index)
        {
            if (hairstyles == null)
            {
                var data = Resources.Load<TextAsset>("Characters/PlayerHairstyles").bytes;
                using var reader = new BinaryReader(new MemoryStream(data));
                if (reader.ReadInt32() != 0x31524841 || reader.ReadInt32() != PlayerIdentity.HairCount)
                    throw new InvalidDataException("Invalid player hairstyles");
                var entries = new ArraySegment<byte>[PlayerIdentity.HairCount];
                for (int i = 0; i < entries.Length; i++)
                {
                    int length = reader.ReadInt32();
                    entries[i] = new ArraySegment<byte>(data, (int)reader.BaseStream.Position, length);
                    reader.BaseStream.Seek(length, SeekOrigin.Current);
                }
                hairstyles = entries;
            }
            return hairstyles[index];
        }

        private void ApplyLook(SkinnedMeshRenderer renderer, ModelMesh model)
        {
            if (_look == null)
            {
                if (renderer == _core && PaintedSample)
                {
                    int skin = Array.IndexOf(model.Paints, Paint.Skin);
                    if (skin >= 0)
                    {
                        _tint ??= new MaterialPropertyBlock();
                        _tint.Clear();
                        var features = _residentFeatures;
                        if (_holdEyesOpen) features.w = 1;
                        _tint.SetVector(FaceStyle, features);
                        if (model.Hairline != null) _tint.SetTexture(Hairline, model.Hairline);
                        renderer.SetPropertyBlock(_tint,skin);
                    }
                }
                return;
            }
            for (int i = 0; i < model.Paints.Length; i++)
            {
                var paint = model.Paints[i];
                if (paint != Paint.Skin && paint != Paint.Hair) continue;
                Color color = paint == Paint.Skin ? ArtDirection.Hex(PlayerIdentity.SkinColors[_look.Skin])
                    : (Color)new Color32((byte)(_look.HairRgb >> 16), (byte)(_look.HairRgb >> 8), (byte)_look.HairRgb, 255);
                _tint ??= new MaterialPropertyBlock();
                _tint.Clear();
                _tint.SetColor(Tint, color);
                if (renderer == _core && paint == Paint.Skin)
                {
                    _tint.SetVector(FaceStyle,new Vector4(_look.Brows,_look.Eyes,0,_holdEyesOpen ? 1 : 0));
                    var cut = GetModel("CreatorHair" + _look.Hair, false, false);
                    if (cut.Hairline != null) _tint.SetTexture(Hairline, cut.Hairline);
                }
                renderer.SetPropertyBlock(_tint, i);
            }
            if (renderer != _core && renderer != _hair) return;
            for (int i = 0; i < model.Mesh.blendShapeCount; i++)
            {
                renderer.SetBlendShapeWeight(i, _look.Face == i + 1 ? 100 : 0);
            }
        }

        // 横向单位为米。颧骨、下颌角、下巴、下巴下移分别独立，耳朵只跟随颧骨平移。
        private static readonly Vector4[] Faces = {
            Vector4.zero,
            new(.011f, .006f, .001f,-.007f),  // 圆
            new(.014f, .012f, .005f,-.017f),  // 短圆
            new(.003f, .002f, .001f, .015f),  // 长圆
            new(-.004f,-.010f,-.006f, .005f), // 鹅蛋
            new(-.010f,-.012f,-.002f, .019f), // 长椭圆
            new(.005f, .015f, .021f, .002f),  // 方
            new(.008f, .015f, .021f,-.012f),  // 短方
            new(-.006f,.006f, .018f, .017f),  // 长方
            new(.004f,-.010f,-.016f, .003f),  // 心形
            new(.009f,-.005f,-.012f, .010f),  // 菱形
            new(-.003f,.011f, .010f,-.004f)   // 梨形
        };

        private static float Ease(float from,float to,float value)
        {
            float t = Mathf.InverseLerp(from,to,value);
            return t*t*(3f-2f*t);
        }

        private static Vector3 FaceOffset(Vector3 p,int index,bool hair)
        {
            var shape = Faces[index];
            float x = Mathf.Abs(p.x);
            float jaw = Ease(1.317f,1.265f,p.y);
            float cheek = Ease(1.393f,1.323f,p.y);
            float width = Mathf.Lerp(cheek*shape.x,shape.y,jaw);
            width = Mathf.Lerp(width,shape.z,Ease(1.278f,1.246f,p.y));
            if (index == 10) width -= .007f*Ease(1.335f,1.378f,p.y)*Ease(1.421f,1.379f,p.y);
            // 五官附近保留原始间距。到达耳根以后，偏移量不再随横向距离增加。
            float span = Mathf.Lerp(.103f,.052f,Ease(1.305f,1.241f,p.y));
            float outer = Ease(.43f*span,span,x);
            float chin = Mathf.Pow(Ease(1.334f,1.238f,p.y),1.25f);
            var delta = new Vector3(Mathf.Sign(p.x)*width*outer, -shape.w*chin,0);
            if (hair)
            {
                float radius = new Vector2(p.x,p.z+.015f).magnitude;
                delta *= Ease(.174f,.127f,radius)*Ease(1.244f,1.300f,p.y);
            }
            return delta;
        }

        private static int ResidentFace(string model) => model switch
        {
            "NpcHead-painted_date_pixel" or "NpcHead-painted_date_ivy" => 4,
            "NpcHead-twintail" or "NpcHead-painted_young" => 1,
            "NpcHead-painted_crop" or "NpcHead-painted_worker" => 6,
            "NpcHead-painted_officer" or "NpcHead-painted_receding" => 8,
            "NpcHead-painted_date_racer" or "NpcHead-painted_date_driver" => 9,
            "NpcHead-painted_senior" or "NpcHead-painted_senior_glasses" => 3,
            "NpcHead-painted_date_runner" or "NpcHead-painted_date_street" => 10,
            "NpcHead-painted_curlymale" or "NpcHead-baker" => 7,
            "NpcHead-painted_waves" or "NpcHead-painted_bun" => 4,
            _ => 0
        };

        // 共享头模的居民也可有各自的眉眼。只改材质属性，不复制网格或材质。
        private static readonly int FaceStyle = Shader.PropertyToID("_FaceStyle");
        private static readonly int Hairline = Shader.PropertyToID("_Hairline");
        private Vector4 _residentFeatures;
        private int _fringeVariant;
        private Vector4 ResidentFeatures(NpcLook npc)
        {
            uint h=17;
            foreach (char ch in npc.Identity ?? npc.Head) h=unchecked(h*31+ch);
            // 连号的招聘外观也要有不同的轮廓与眨眼节奏。
            h = unchecked((h ^ (h >> 15)) * 2654435761u);
            h ^= h >> 16;
            // 同角色在商店、街景、预览使用同一分缝。共享头模最多拆成四组，与服装和出场次序无关。
            _fringeVariant = npc.Head is "painted_crop" or "painted_tousled" or "painted_swept"
                or "painted_spectacles" or "painted_shortfemale" or "painted_bob" or "painted_fringe" or "painted_waves"
                ? (int)((h >> 9) & 3) : 0;
            (int brow,int eye) = npc.Identity switch
            {
                "res_coder" => (1,0), "life_singer" => (5,1), "racer_0" => (7,9),
                "landlady" => (5,0), "life_ning" => (0,8), "res_baker" => (4,10),
                "res_grandpa" => (10,10), "res_pupil" => (2,1), "life_curator" => (3,6),
                "life_chef" => (11,4), "life_librarian" => (5,6), "life_ming" => (7,0),
                "keeper_farm" => (6,3), "service_officer" => (4,3), "ake" => (7,0),
                "res_flower" => (6,1), "life_teacher" => (5,3), "life_designer" => (0,9),
                "life_coach" => (4,0), "life_cousin" => (7,3), "life_qiao" => (3,0),
                "lin" => (3,1), "jie" => (7,4), "li" => (1,0), "life_creator" => (5,1),
                "life_bartender" => (7,3), "life_clothier" => (2,1), "qiao" => (6,9),
                "racer_1" => (5,8), "racer_2" => (3,7), "racer_3" => (7,1),
                _ => ((int)(h%12), (int)((h/17)%11) switch { 10 => 11, var n => n })
            };
            return new Vector4(brow,eye,(h%113)*.043f,0);
        }

        private static void AddCreatorShapes(Mesh mesh,List<Vector3> positions,List<BoneWeight> weights,bool hair)
        {
            for (int choice=1; choice<Faces.Length; choice++)
            {
                var delta = new Vector3[positions.Count];
                for (int j=0;j<delta.Length;j++)
                    if (weights[j].boneIndex0==2) delta[j]=FaceOffset(positions[j],choice,hair);
                mesh.AddBlendShapeFrame("Creator0_"+choice,100,delta,null,null);
            }
        }
    }
}
