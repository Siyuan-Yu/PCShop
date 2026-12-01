using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace PCShopSell.EditorTools
{
    [ScriptedImporter(4, "pcmodel")]
    public sealed class ScenePropImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            using var input = new BinaryReader(File.OpenRead(ctx.assetPath));
            int vertices = input.ReadInt32(), faces = input.ReadInt32();
            bool hasGlass = faces < 0;
            faces = System.Math.Abs(faces);
            int solidFaces = hasGlass ? input.ReadInt32() : faces;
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
            var mesh = new Mesh { name = "模型", vertices = positions, normals = normals, uv = texcoords };
            mesh.subMeshCount = hasGlass ? 2 : 1;
            mesh.SetTriangles(indices, 0, solidFaces * 3, 0);
            if (hasGlass) mesh.SetTriangles(indices, solidFaces * 3, (faces - solidFaces) * 3, 1);
            mesh.RecalculateBounds();
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, true) {name = "表面颜色", wrapMode = TextureWrapMode.Clamp};
            byte[] image = input.ReadBytes((int)(input.BaseStream.Length - input.BaseStream.Position));
            int end = image.Length;
            // PCSG after the PNG opts into a gloss value in each albedo tile's alpha channel.
            bool hasGloss = end >= 4 && image[end-4] == 'P' && image[end-3] == 'C'
                && image[end-2] == 'S' && image[end-1] == 'G';
            if (hasGloss) System.Array.Resize(ref image, end-4);
            texture.LoadImage(image);
            bool etc = ctx.selectedBuildTarget == BuildTarget.WebGL || ctx.selectedBuildTarget == BuildTarget.Android;
            var format = hasGloss ? (etc ? TextureFormat.ETC2_RGBA8 : TextureFormat.DXT5)
                : (etc ? TextureFormat.ETC2_RGB : TextureFormat.DXT1);
            EditorUtility.CompressTexture(texture, format, TextureCompressionQuality.Best);
            texture.Apply(false, true);
            const string litPath = "Packages/com.unity.render-pipelines.universal/Shaders/Lit.shader";
            ctx.DependsOnArtifact(litPath);
            var mat = new Material(AssetDatabase.LoadAssetAtPath<Shader>(litPath)) {name = "哑光表面"};
            mat.SetTexture("_BaseMap", texture);
            mat.SetFloat("_Smoothness", hasGloss ? 1f : .18f);
            if (hasGloss)
            {
                mat.name = "分区光泽";
                mat.SetFloat("_SmoothnessTextureChannel", 1f);
                mat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            }
            var root = new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath), typeof(MeshFilter), typeof(MeshRenderer));
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            root.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (hasGlass)
            {
                var glass = new Material(mat.shader) { name = "透光表面", renderQueue = 3000 };
                glass.SetTexture("_BaseMap", texture);
                glass.SetColor("_BaseColor", new Color(1, 1, 1, .19f));
                glass.SetFloat("_Surface", 1);
                glass.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                glass.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                glass.SetFloat("_ZWrite", 0);
                glass.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
                glass.SetFloat("_Smoothness", .72f);
                glass.SetOverrideTag("RenderType", "Transparent");
                glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                glass.SetShaderPassEnabled("ShadowCaster", false);
                root.GetComponent<MeshRenderer>().sharedMaterials = new[] { mat, glass };
                ctx.AddObjectToAsset("transparent", glass);
            }
            ctx.AddObjectToAsset("geometry", mesh);
            ctx.AddObjectToAsset("albedo", texture);
            ctx.AddObjectToAsset("surface", mat);
            ctx.AddObjectToAsset("model", root);
            ctx.SetMainObject(root);
        }
    }
}
