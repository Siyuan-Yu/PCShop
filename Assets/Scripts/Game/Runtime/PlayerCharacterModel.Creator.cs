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
            if (_look == null) return;
            for (int i = 0; i < model.Paints.Length; i++)
            {
                var paint = model.Paints[i];
                if (paint != Paint.Skin && paint != Paint.Hair) continue;
                Color color = paint == Paint.Skin ? ArtDirection.Hex(PlayerIdentity.SkinColors[_look.Skin])
                    : (Color)new Color32((byte)(_look.HairRgb >> 16), (byte)(_look.HairRgb >> 8), (byte)_look.HairRgb, 255);
                _tint ??= new MaterialPropertyBlock();
                _tint.Clear();
                _tint.SetColor(Tint, color);
                renderer.SetPropertyBlock(_tint, i);
            }
            if (renderer != _core && renderer != _hair) return;
            for (int i = 0; i < model.Mesh.blendShapeCount; i++)
            {
                int selected = i < 11 ? _look.Face : i < 22 ? _look.Brows : _look.Eyes;
                renderer.SetBlendShapeWeight(i, selected == 1 + i % 11 ? 100 : 0);
            }
        }

        // Width changes at cheek and chin, then vertical jaw extension in rest-pose metres.
        private static readonly Vector3[] Faces = {
            new(.11f,.17f,-.009f), new(.16f,.22f,-.022f), new(.06f,.07f,.016f), new(-.02f,-.13f,.007f),
            new(-.10f,-.16f,.021f), new(.10f,.32f,.001f), new(.13f,.37f,-.017f), new(-.03f,.27f,.020f),
            new(.11f,-.26f,.006f), new(.19f,-.16f,.009f), new(-.06f,.30f,-.004f)
        };
        // Width, thickness, tilt, arch for each non-default brow or eye.
        private static readonly Vector4[] Brows = {
            new(1,.75f,.006f,-.005f),new(.69f,.80f,.005f,-.005f),new(1.27f,.83f,.006f,-.005f),
            new(1.06f,1.75f,.005f,-.004f),new(1.1f,.64f,0,.004f),new(1.04f,1.08f,0,.008f),
            new(1,.85f,.011f,.001f),new(1.06f,1.12f,.017f,.004f),new(.98f,1.18f,.012f,.010f),
            new(.97f,.91f,-.007f,.002f),new(.73f,1.75f,.001f,0)
        };
        private static readonly Vector4[] Eyes = {
            new(1.14f,.91f,0,0),new(.76f,.66f,0,0),new(1.32f,.81f,0,0),new(1.26f,.52f,0,0),
            new(.84f,1.31f,0,0),new(.72f,.91f,0,0),new(1.04f,.73f,.005f,0),
            new(1.08f,.73f,-.005f,0),new(1.26f,.72f,.002f,.002f),new(1.15f,.41f,0,.004f),new(.98f,.93f,.003f,-.004f)
        };

        private static void AddCreatorShapes(Mesh mesh, List<Vector3> positions, List<BoneWeight> weights,
            Dictionary<Paint,List<int>> triangles, bool hair)
        {
            var marks = new Paint[positions.Count];
            foreach (var pair in triangles) foreach (int vertex in pair.Value) marks[vertex] = pair.Key;
            for (int group = 0; group < (hair ? 1 : 3); group++)
            for (int choice = 0; choice < 11; choice++)
            {
                var delta = new Vector3[positions.Count];
                for (int j = 0; j < delta.Length; j++)
                {
                    if (weights[j].boneIndex0 != 2) continue;
                    var p = positions[j];
                    if (group == 0)
                    {
                        var shape = Faces[choice];
                        float jaw = 1 - Mathf.InverseLerp(1.251f,1.352f,p.y);
                        float cheek = Mathf.Exp(-Mathf.Pow((p.y-1.324f)/.038f,2));
                        delta[j] = new Vector3(p.x*(shape.x*cheek + shape.y*jaw), -shape.z*jaw, 0);
                        if (hair)
                        {
                            // Follow the cheeks at the temples, with a gradual falloff into free lengths.
                            float radial = new Vector2(p.x, p.z + .015f).magnitude;
                            delta[j] *= (1 - Mathf.InverseLerp(.122f, .16f, radial))
                                * Mathf.InverseLerp(1.235f, 1.295f, p.y);
                        }
                    }
                    else
                    {
                        bool brow = group == 1;
                        if (marks[j] != (brow ? Paint.Brow : Paint.Eye)) continue;
                        var shape = brow ? Brows[choice] : Eyes[choice];
                        float direction = Mathf.Sign(p.x);
                        float x = Mathf.Abs(p.x) - .047f;
                        float t = Mathf.Clamp(x/(brow ? .024f : .012f), -1, 1);
                        float centerY = brow ? 1.387f - .004f*t : 1.351f;
                        float dx = x*(shape.x-1);
                        delta[j] = new Vector3(direction*dx,(p.y-centerY)*(shape.y-1)+shape.z*t+shape.w*(1-t*t),-.47f*dx);
                    }
                }
                mesh.AddBlendShapeFrame("Creator"+group+"_"+(choice+1),100,delta,null,null);
            }
        }
    }
}
