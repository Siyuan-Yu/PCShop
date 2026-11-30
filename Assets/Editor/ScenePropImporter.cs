using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace PCShopSell.EditorTools
{
    [ScriptedImporter(1, "pcmodel")]
    public sealed class ScenePropImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            using var input = new BinaryReader(File.OpenRead(ctx.assetPath));
            int vertices = input.ReadInt32(), faces = input.ReadInt32();
            var positions = new Vector3[vertices];
            var normals = new Vector3[vertices];
            var texcoords = new Vector2[vertices];
            for (int i = 0; i < vertices; i++)
            {
                positions[i] = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                normals[i] = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                texcoords[i] = new Vector2(input.ReadSingle(), input.ReadSingle());
            }
            var indices = new int[faces * 3];
            for (int i = 0; i < indices.Length; i++) indices[i] = input.ReadUInt16();
            var mesh = new Mesh { name = "模型", vertices = positions, normals = normals, uv = texcoords, triangles = indices };
            mesh.RecalculateBounds();
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, true) {name = "表面颜色", wrapMode = TextureWrapMode.Clamp};
            texture.LoadImage(input.ReadBytes((int)(input.BaseStream.Length - input.BaseStream.Position)));
            EditorUtility.CompressTexture(texture, ctx.selectedBuildTarget == BuildTarget.WebGL ||
                ctx.selectedBuildTarget == BuildTarget.Android ? TextureFormat.ETC2_RGB : TextureFormat.DXT1,
                TextureCompressionQuality.Best);
            texture.Apply(false, true);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) {name = "哑光表面"};
            mat.SetTexture("_BaseMap", texture);
            mat.SetFloat("_Smoothness", .18f);
            var root = new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath), typeof(MeshFilter), typeof(MeshRenderer));
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            root.GetComponent<MeshRenderer>().sharedMaterial = mat;
            ctx.AddObjectToAsset("geometry", mesh);
            ctx.AddObjectToAsset("albedo", texture);
            ctx.AddObjectToAsset("surface", mat);
            ctx.AddObjectToAsset("model", root);
            ctx.SetMainObject(root);
        }
    }
}
