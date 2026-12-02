using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PCShopSell.Core.Session;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    internal static class WorkshopLibrary
    {
        internal sealed class Item
        {
            internal string Folder, Error;
            internal WorkshopPack Pack;
            internal ulong SteamId;
            internal string Name => Pack?.name ?? Path.GetFileName(Folder);
        }

        internal static string LocalFolder => Path.Combine(Application.persistentDataPath, "WorkshopLocal");
        private static readonly Dictionary<string, Item> Items = new Dictionary<string, Item>(StringComparer.Ordinal);
        private static readonly Dictionary<string, GameObject> Models = new Dictionary<string, GameObject>();
        private static readonly Dictionary<string, Texture2D> Images = new Dictionary<string, Texture2D>();
        private static WorkshopContent _profile;

        internal static List<Item> Scan()
        {
            var result = new List<Item>();
            Items.Clear();
            if (GameSession.FirstChapterTrial || Application.platform == RuntimePlatform.WebGLPlayer) return result;
            Directory.CreateDirectory(LocalFolder);
            foreach (string folder in Directory.EnumerateDirectories(LocalFolder).OrderBy(p => p, StringComparer.Ordinal).Take(160))
                Add(folder, 0);
            foreach (var (id, folder) in SteamWorkshop.Installed()) Add(folder, id);
            return result;

            void Add(string folder, ulong steamId)
            {
                var item = new Item { Folder = folder, SteamId = steamId };
                result.Add(item);
                try
                {
                    if (IsLink(new DirectoryInfo(folder))) throw new InvalidDataException("作品目录不能是链接。");
                    var info = new FileInfo(Path.Combine(folder, "manifest.json"));
                    if (!info.Exists || info.Length > 131072 || IsLink(info)) throw new InvalidDataException("找不到有效的 manifest.json。");
                    item.Pack = JsonUtility.FromJson<WorkshopPack>(File.ReadAllText(info.FullName));
                    if (item.Pack == null) throw new InvalidDataException("作品清单为空。");
                    item.Pack.Validate();
                    if (Items.ContainsKey(item.Pack.id)) throw new InvalidDataException("同编号作品已安装，当前副本未载入。");
                    long size = 0;
                    foreach (string file in Files(item.Pack))
                    {
                        var resource = new FileInfo(Path.Combine(folder, file));
                        if (!resource.Exists || IsLink(resource))
                            throw new InvalidDataException("缺少资源文件 " + file);
                        size += resource.Length;
                        if (size > 64L * 1024 * 1024) throw new InvalidDataException("作品引用的资源超过 64 MB。");
                    }
                    Items.Add(item.Pack.id, item);
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
                { item.Error = error.Message; }
            }
        }

        internal static WorkshopPack[] Installed(IEnumerable<string> selected)
        {
            var requested = selected?.ToHashSet(StringComparer.Ordinal);
            if (requested == null || requested.Count == 0) return Array.Empty<WorkshopPack>();
            try
            {
                var packs = new List<WorkshopPack>();
                foreach (var item in Scan().Where(item => item.Error == null && requested.Contains(item.Pack.id)))
                {
                    item.Error = ValidateModels(item);
                    if (item.Error == null) packs.Add(item.Pack);
                    else
                    {
                        Items.Remove(item.Pack.id);
                        Debug.LogWarning($"工坊作品 {item.Pack.name} 暂停加载：{item.Error}");
                    }
                }
                return packs.ToArray();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            { Debug.LogWarning("工坊目录不可读，继续使用存档内的内容记录：" + error.Message); return Array.Empty<WorkshopPack>(); }
        }

        internal static void SetProfile(WorkshopContent content)
        {
            if (ReferenceEquals(content, _profile)) return;
            _profile = content;
            foreach (var root in Models.Values)
                ReleaseModel(root);
            foreach (var texture in Images.Values) if (texture != null) Kill.It(texture);
            Models.Clear();
            Images.Clear();
        }

        internal static bool InstallExample()
        {
            return WriteTemplate("qingwan-model-club", false);
        }

        internal static string CreateDraft()
        {
            string id = "draft-" + Guid.NewGuid().ToString("N").Substring(0, 12);
            WriteTemplate(id, true);
            return Path.Combine(LocalFolder, id);
        }

        private static bool WriteTemplate(string id, bool draft)
        {
            string dir = Path.Combine(LocalFolder, id);
            if (Directory.Exists(dir)) return false;
            string temp = dir + "." + Guid.NewGuid().ToString("N") + ".install";
            Directory.CreateDirectory(temp);
            foreach (string file in new[] { "manifest.json", "beacon.glb", "head.glb", "jacket.glb", "club_gt.glb", "club_wheel.glb", "preview.png" })
            {
                var asset = Resources.Load<TextAsset>("WorkshopExample/" + file);
                if (asset == null) throw new FileNotFoundException("缺少样板资源", file);
                string path = Path.Combine(temp, file);
                if (draft && file == "manifest.json")
                {
                    var pack = JsonUtility.FromJson<WorkshopPack>(asset.text);
                    pack.id = id;
                    pack.name = "新作品 · " + id.Substring(6);
                    File.WriteAllText(path, JsonUtility.ToJson(pack, true));
                }
                else File.WriteAllBytes(path, asset.bytes);
            }
            Directory.Move(temp, dir);
            return true;
        }

        internal static string ValidateModels(Item item)
        {
            try
            {
                foreach (string file in Files(item.Pack).Where(f => f.EndsWith(".glb")))
                {
                    var parts = WorkshopMesh.Load(Path.Combine(item.Folder, file));
                    WorkshopMesh.Release(parts);
                }
                foreach (string file in Files(item.Pack).Where(f => f.EndsWith(".png")))
                {
                    var texture = ReadImage(Path.Combine(item.Folder, file));
                    Kill.It(texture);
                }
                return null;
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            { return error.Message; }
        }

        internal static GameObject Model(string key)
        {
            if (!WorkshopContent.Active.MeshFile(key, out var spec) || !Items.TryGetValue(spec.Pack.id, out var item)
                || item.Pack.revision != spec.Pack.revision) return null;
            string path = Path.Combine(item.Folder, spec.File);
            if (Models.TryGetValue(path, out var model)) return model;
            try
            {
                var parts = WorkshopMesh.Load(path);
                model = CreateModel(parts, Path.GetFileNameWithoutExtension(path));
                WorkshopMesh.Release(parts, keepTextures: true);
                model.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(model);
                model.SetActive(false);
                Models.Add(path, model);
                return model;
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            { Debug.LogWarning($"工坊模型无法读取 {spec.File}：{error.Message}"); Models[path] = null; return null; }
        }

        internal static GameObject CreateModel(WorkshopMesh.Part[] parts, string name)
        {
            var mesh = new Mesh { name = name };
            mesh.CombineMeshes(parts.Select(part => new CombineInstance { mesh = part.Mesh, transform = Matrix4x4.identity }).ToArray(), false, false);
            mesh.RecalculateBounds();
            var model = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            model.GetComponent<MeshFilter>().sharedMesh = mesh;
            model.GetComponent<MeshRenderer>().sharedMaterials = parts.Select(part =>
            {
                var mapped = new Material(Mats.Lit(Color.white, .14f))
                    { name = part.Texture != null ? "工坊贴图材质" : "工坊材质", color = part.Color };
                if (part.Texture != null) mapped.SetTexture("_BaseMap", part.Texture);
                return mapped;
            }).ToArray();
            return model;
        }

        internal static void ReleaseModel(GameObject root)
        {
            if (root == null) return;
            Kill.It(root.GetComponent<MeshFilter>().sharedMesh);
            foreach (var material in root.GetComponent<MeshRenderer>().sharedMaterials)
            {
                if (material == null) continue;
                if (material.name == "工坊贴图材质" && material.GetTexture("_BaseMap") is Texture2D map) Kill.It(map);
                Kill.It(material);
            }
            Kill.It(root);
        }

        internal static bool AttachFigurePart(string key, Transform slot)
        {
            var source = Model(key);
            if (source == null) return false;
            var target = new GameObject("工坊部件", typeof(MeshFilter), typeof(MeshRenderer));
            target.transform.SetParent(slot, false);
            target.GetComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            target.GetComponent<MeshRenderer>().sharedMaterials = source.GetComponent<MeshRenderer>().sharedMaterials;
            return true;
        }

        internal static Texture2D Preview(Item item) => ReadCachedImage(item, item.Pack?.preview);
        internal static Texture2D Portrait(string id)
        {
            if (!WorkshopContent.IsCustom(id) || !WorkshopContent.Active.Usable(id)) return null;
            string packId = id.Split(':')[1];
            if (!Items.TryGetValue(packId, out var item) || !WorkshopContent.Active.Packs.Any(p => p.id == packId && p.revision == item.Pack.revision)) return null;
            var pack = item.Pack;
            string file = pack.people?.FirstOrDefault(p => pack.Key(p.id) == id)?.portrait
                ?? pack.cars?.FirstOrDefault(c => pack.Key(c.id) == id)?.portrait
                ?? pack.products?.FirstOrDefault(p => pack.Key(p.id) == id)?.icon;
            return ReadCachedImage(item, file);
        }

        private static Texture2D ReadCachedImage(Item item, string file)
        {
            if (string.IsNullOrEmpty(file) || item.Error != null) return null;
            string path = Path.Combine(item.Folder, file);
            if (Images.TryGetValue(path, out var existing)) return existing;
            try { return Images[path] = ReadImage(path); }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            { Debug.LogWarning($"工坊预览无法读取 {file}：{error.Message}"); return Images[path] = null; }
        }

        private static Texture2D ReadImage(string path)
        {
            using var input = File.OpenRead(path);
            if (input.Length < 24 || input.Length > 4 * 1024 * 1024) throw new InvalidDataException("图片文件大小超限。");
            using var binary = new BinaryReader(input);
            return DecodePng(binary.ReadBytes((int)input.Length), Path.GetFileName(path));
        }

        internal static Texture2D DecodePng(byte[] data, string name)
        {
            int Size(int start) => data[start] << 24 | data[start + 1] << 16 | data[start + 2] << 8 | data[start + 3];
            if (data.Length < 24 || data[0] != 137 || data[1] != 80 || data[2] != 78 || data[3] != 71
                || data[12] != 73 || data[13] != 72 || data[14] != 68 || data[15] != 82
                || Size(16) is < 1 or > 1024 || Size(20) is < 1 or > 1024)
                throw new InvalidDataException("图片必须是最大 1024×1024 的 PNG。");
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name };
            if (texture.LoadImage(data, true)) return texture;
            Kill.It(texture);
            throw new InvalidDataException("无法读取 PNG。");
        }

        private static bool IsLink(FileSystemInfo file) => (file.Attributes & FileAttributes.ReparsePoint) != 0;
        internal static IEnumerable<string> Files(WorkshopPack pack) => new[] { pack.preview }
            .Concat((pack.products ?? Array.Empty<WorkshopProduct>()).SelectMany(p => new[] { p.model, p.icon }))
            .Concat((pack.people ?? Array.Empty<WorkshopPerson>()).SelectMany(p => new[] { p.head, p.torso, p.portrait }))
            .Concat((pack.cars ?? Array.Empty<WorkshopCar>()).SelectMany(p => new[] { p.body, p.wheel, p.portrait }))
            .Where(file => !string.IsNullOrEmpty(file)).Distinct();
    }
}
