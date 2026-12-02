using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace PCShopSell.Game.Runtime
{
    /// <summary>Reads the static, self-contained GLB subset exported by the workshop template.</summary>
    internal static class WorkshopMesh
    {
        private const int MaxFile = 6 * 1024 * 1024, MaxVertices = 24000, MaxIndices = 72000;
        internal readonly struct Part
        {
            internal readonly Mesh Mesh;
            internal readonly Color Color;
            internal readonly Texture2D Texture;
            internal Part(Mesh mesh, Color color, Texture2D texture) { Mesh = mesh; Color = color; Texture = texture; }
        }

        [Serializable] private sealed class Document
        {
            public GltfMesh[] meshes;
            public Accessor[] accessors;
            public View[] bufferViews;
            public Finish[] materials;
            public TextureLink[] textures;
            public EmbeddedImage[] images;
            public string[] extensionsRequired;
        }
        [Serializable] private sealed class GltfMesh { public Primitive[] primitives; }
        [Serializable] private sealed class Primitive
        {
            public Attributes attributes;
            public int indices = -1, material = -1, mode = 4;
        }
        [Serializable] private sealed class Attributes { public int POSITION = -1, NORMAL = -1, TEXCOORD_0 = -1; }
        [Serializable] private sealed class Accessor
        {
            public int bufferView = -1, byteOffset, componentType, count;
            public string type;
        }
        [Serializable] private sealed class View { public int buffer, byteOffset, byteLength, byteStride; }
        [Serializable] private sealed class Finish { public Pbr pbrMetallicRoughness; }
        [Serializable] private sealed class Pbr { public float[] baseColorFactor; public TextureBinding baseColorTexture; }
        [Serializable] private sealed class TextureBinding { public int index = -1, texCoord; }
        [Serializable] private sealed class TextureLink { public int source = -1; }
        [Serializable] private sealed class EmbeddedImage { public int bufferView = -1; public string mimeType, uri; }

        internal static Part[] Load(string path)
        {
            using var stream = File.OpenRead(path);
            using var reader = new BinaryReader(stream, Encoding.UTF8);
            if (stream.Length < 28 || stream.Length > MaxFile || reader.ReadUInt32() != 0x46546C67
                || reader.ReadUInt32() != 2 || reader.ReadUInt32() != stream.Length) throw Invalid();
            int textLength = reader.ReadInt32();
            if (textLength < 1 || textLength > 262144 || reader.ReadUInt32() != 0x4E4F534A || textLength > stream.Length - stream.Position - 8)
                throw Invalid();
            var doc = JsonUtility.FromJson<Document>(Encoding.UTF8.GetString(reader.ReadBytes(textLength)));
            int bytes = reader.ReadInt32();
            if (bytes < 1 || reader.ReadUInt32() != 0x004E4942 || bytes != stream.Length - stream.Position
                || doc?.meshes?.Length != 1 || doc.accessors == null || doc.bufferViews == null
                || doc.extensionsRequired?.Length > 0) throw Invalid();
            byte[] bin = reader.ReadBytes(bytes);
            var primitives = doc.meshes[0]?.primitives;
            if (primitives == null || primitives.Length < 1 || primitives.Length > 8) throw Invalid();
            var parts = new Part[primitives.Length];
            int vertices = 0, indices = 0;
            try
            {
                for (int i = 0; i < parts.Length; i++)
                {
                    var prim = primitives[i];
                    if (prim?.attributes == null || prim.mode != 4) throw Invalid();
                    var positions = Vectors(prim.attributes.POSITION);
                    int[] triangles = Triangles(prim.indices, positions.Length);
                    vertices += positions.Length; indices += triangles.Length;
                    if (vertices > MaxVertices || indices > MaxIndices) throw Invalid();
                    var normals = prim.attributes.NORMAL >= 0 ? Vectors(prim.attributes.NORMAL) : null;
                    if (normals != null && normals.Length != positions.Length) throw Invalid();
                    var material = prim.material >= 0 && prim.material < (doc.materials?.Length ?? 0)
                        ? doc.materials[prim.material]?.pbrMetallicRoughness : null;
                    var uv = prim.attributes.TEXCOORD_0 >= 0 ? Texcoords(prim.attributes.TEXCOORD_0, positions.Length) : null;
                    if (material?.baseColorTexture != null && (uv == null || material.baseColorTexture.texCoord != 0)) throw Invalid();
                    var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path), vertices = positions, triangles = triangles };
                    if (uv != null) mesh.uv = uv;
                    if (normals != null) mesh.normals = normals; else mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                    parts[i] = new Part(mesh, Surface(material), null);
                    if (material?.baseColorTexture != null)
                        parts[i] = new Part(mesh, Surface(material), ReadTexture(material.baseColorTexture.index));
                }
                var bounds = parts[0].Mesh.bounds;
                foreach (var part in parts) bounds.Encapsulate(part.Mesh.bounds);
                if (bounds.size.sqrMagnitude < .000001f) throw Invalid();
                return parts;
            }
            catch
            {
                Release(parts);
                throw;
            }

            (Accessor data, int offset, int stride) Layout(int index, int width, int maximum)
            {
                if (index < 0 || index >= doc.accessors.Length) throw Invalid();
                var data = doc.accessors[index];
                if (data == null || data.bufferView < 0 || data.bufferView >= doc.bufferViews.Length || data.count < 1 || data.count > maximum)
                    throw Invalid();
                var view = doc.bufferViews[data.bufferView];
                if (view == null || view.buffer != 0 || view.byteOffset < 0 || view.byteLength < 1 || data.byteOffset < 0)
                    throw Invalid();
                int stride = view.byteStride == 0 ? width : view.byteStride;
                if (stride < width || (long)data.byteOffset + (long)(data.count - 1) * stride + width > view.byteLength
                    || (long)view.byteOffset + view.byteLength > bin.Length) throw Invalid();
                return (data, view.byteOffset + data.byteOffset, stride);
            }

            Vector3[] Vectors(int accessor)
            {
                var (data, offset, stride) = Layout(accessor, 12, MaxVertices);
                if (data.type != "VEC3" || data.componentType != 5126) throw Invalid();
                var output = new Vector3[data.count];
                for (int i = 0; i < output.Length; i++, offset += stride)
                {
                    var v = new Vector3(-BitConverter.ToSingle(bin, offset), BitConverter.ToSingle(bin, offset + 4), BitConverter.ToSingle(bin, offset + 8));
                    if (!(v.sqrMagnitude <= 400)) throw Invalid();
                    output[i] = v;
                }
                return output;
            }

            int[] Triangles(int accessor, int count)
            {
                if (accessor < 0 || accessor >= doc.accessors.Length) throw Invalid();
                int type = doc.accessors[accessor]?.componentType ?? 0;
                int width = type == 5125 ? 4 : type == 5123 ? 2 : type == 5121 ? 1 : throw Invalid();
                var (data, offset, stride) = Layout(accessor, width, MaxIndices);
                if (data.type != "SCALAR" || data.count % 3 != 0) throw Invalid();
                var output = new int[data.count];
                for (int i = 0; i < output.Length; i++, offset += stride)
                {
                    uint index = width == 4 ? BitConverter.ToUInt32(bin, offset) : width == 2 ? BitConverter.ToUInt16(bin, offset) : bin[offset];
                    if (index >= count) throw Invalid();
                    output[i] = (int)index;
                }
                for (int i = 0; i < output.Length; i += 3) (output[i + 1], output[i + 2]) = (output[i + 2], output[i + 1]);
                return output;
            }

            Vector2[] Texcoords(int accessor, int verticesCount)
            {
                var (data, offset, stride) = Layout(accessor, 8, MaxVertices);
                if (data.componentType != 5126 || data.type != "VEC2" || data.count != verticesCount) throw Invalid();
                var uv = new Vector2[data.count];
                for (int i = 0; i < uv.Length; i++, offset += stride)
                {
                    var point = new Vector2(BitConverter.ToSingle(bin, offset), 1 - BitConverter.ToSingle(bin, offset + 4));
                    if (!(point.sqrMagnitude < 10000)) throw Invalid();
                    uv[i] = point;
                }
                return uv;
            }

            Texture2D ReadTexture(int index)
            {
                if (index < 0 || index >= (doc.textures?.Length ?? 0)) throw Invalid();
                int id = doc.textures[index]?.source ?? -1;
                if (id < 0 || id >= (doc.images?.Length ?? 0)) throw Invalid();
                var image = doc.images[id];
                if (image == null || image.mimeType != "image/png" || !string.IsNullOrEmpty(image.uri)
                    || image.bufferView < 0 || image.bufferView >= doc.bufferViews.Length) throw Invalid();
                var view = doc.bufferViews[image.bufferView];
                if (view == null || view.buffer != 0 || view.byteOffset < 0 || view.byteLength < 24 || view.byteLength > 4194304
                    || (long)view.byteOffset + view.byteLength > bin.Length) throw Invalid();
                var png = new byte[view.byteLength];
                Buffer.BlockCopy(bin, view.byteOffset, png, 0, png.Length);
                return WorkshopLibrary.DecodePng(png, Path.GetFileNameWithoutExtension(path));
            }

            Color Surface(Pbr material)
            {
                var factor = material?.baseColorFactor;
                return factor?.Length == 4 && factor.All(v => v >= 0 && v <= 1)
                    ? new Color(factor[0], factor[1], factor[2]) : material?.baseColorTexture != null ? Color.white : new Color(.72f, .68f, .60f);
            }
        }

        internal static void Release(Part[] parts, bool keepTextures = false)
        {
            foreach (var part in parts)
            {
                if (part.Mesh != null) Kill.It(part.Mesh);
                if (!keepTextures && part.Texture != null) Kill.It(part.Texture);
            }
        }

        private static InvalidDataException Invalid() => new InvalidDataException("模型需要是单一网格、三角面、未压缩的 GLB，且尺寸和面数在限制内。");
    }
}
