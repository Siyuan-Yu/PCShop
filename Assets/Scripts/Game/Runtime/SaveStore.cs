using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game
{
    /// <summary>手动和自动存档分开写；原子替换保留上一个有效版本。</summary>
    public static class SaveStore
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void PCShop_SyncStorage();
#endif
        public static string DirectoryOverride { get; set; }
        private static string SaveDirectory => DirectoryOverride ?? (GameSession.FirstChapterTrial
            ? Path.Combine(Application.persistentDataPath, "first-chapter-trial") : Application.persistentDataPath);
        public static string PathOf => Path.Combine(SaveDirectory, "save1.json");
        public static string AutoPath => Path.Combine(SaveDirectory, "autosave.json");
        public static string CityTestPath => Path.Combine(SaveDirectory,"city-life-test.json");
        public const int SlotCount = 20;
        public const int AutomaticSlot = 0;
        public const int SlotNameLimit = 20;

        // Put this optional metadata first so renaming can preserve the entire game payload.
        private static readonly Regex SlotNamePrefix = new Regex(
            @"\A(\s*\{\s*)(?:""saveSlotName""\s*:\s*""(?:\\.|[^""\\])*""\s*,\s*)?");

        private static string SlotPath(int slot, bool automatic)
        {
            if (automatic) return AutoPath;
            if (slot < 1 || slot > SlotCount) throw new ArgumentOutOfRangeException(nameof(slot));
            return Path.Combine(SaveDirectory, $"save{slot}.json");
        }

        private static int LegacySlot(bool automatic) => automatic ? AutomaticSlot : 1;
        private static IEnumerable<string> AutomaticPaths() => new[] { AutoPath }
            .Concat(Enumerable.Range(1, SlotCount).Select(slot => Path.Combine(SaveDirectory, $"save{slot}.auto.json")));
        private static string CampaignId(string savedId, int slot, bool automatic) =>
            string.IsNullOrEmpty(savedId) ? $"legacy-{slot}-{automatic}" : savedId;

        public static string LastSaveMessage { get; private set; }
        public static bool TrySave(GameSession session, bool automatic = false) =>
            TrySave(session, LegacySlot(automatic), automatic);

        public static bool TrySave(GameSession session, int slot, bool automatic = false, string campaignId = null)
        {
            try { Save(session, slot, automatic, campaignId); LastSaveMessage = "存档成功。"; return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                LastSaveMessage = "存档失败：无法写入存档目录，原存档已保留。";
                Debug.LogWarning(LastSaveMessage + e.Message); return false;
            }
        }
        public static string LastLoadMessage { get; private set; }
        public static bool Exists => AutomaticPaths().Any(HasFile) || Enumerable.Range(1, SlotCount).Any(IsOccupied);
        public static int FirstEmptySlot => Enumerable.Range(1, SlotCount).FirstOrDefault(slot => !IsOccupied(slot));

        private static bool HasFile(string path) => File.Exists(path) || File.Exists(path + ".bak");
        public static bool IsOccupied(int slot) => HasFile(SlotPath(slot, false));

        [Serializable]
        private sealed class SlotHeader
        {
            public string savedAt, saveCampaignId, saveSlotName, rngState, currentPlace, shopCustomName, leasePlace;
            public int day, minute;
            public long balanceCents;
            public SaveShop[] extraShops;
        }

        [Serializable]
        private sealed class SlotNameMetadata { public string saveSlotName; }

        public sealed class SlotInfo
        {
            public bool Exists;
            public bool Readable;
            public bool Automatic;
            public string SavedAt;
            public string Campaign;
            public string Name;
            public string Place;
            public string ShopName;
            public int Day, Minute, Slot, ShopCount;
            public long BalanceCents;
            public DateTime Stamp;
        }

        public static SlotInfo InspectSlot(bool automatic) => InspectSlot(LegacySlot(automatic), automatic);

        public static SlotInfo LatestReadable() =>
            Enumerable.Range(1, SlotCount).Select(slot => InspectSlot(slot, false))
                .Append(InspectSlot(true)).Where(info => info.Readable)
                .OrderByDescending(info => info.Stamp).FirstOrDefault();

        public static SlotInfo InspectSlot(int slot, bool automatic)
        {
            if (!automatic) return InspectPath(SlotPath(slot, false), slot, false);
            var candidates = new List<SlotInfo> { InspectPath(AutoPath, 2, true) };
            for (int legacySlot = 1; legacySlot <= SlotCount; legacySlot++)
                candidates.Add(InspectPath(Path.Combine(SaveDirectory, $"save{legacySlot}.auto.json"), legacySlot, true));
            return candidates.Where(info => info.Readable).OrderByDescending(info => info.Stamp).FirstOrDefault()
                ?? new SlotInfo { Automatic = true, Exists = candidates.Any(info => info.Exists) };
        }

        private static SlotInfo InspectPath(string path, int slot, bool automatic)
        {
            var info = new SlotInfo { Automatic = automatic, Slot = slot };
            foreach (string candidate in new[] { path, path + ".bak" })
            {
                if (!File.Exists(candidate)) continue;
                info.Exists = true;
                try
                {
                    var data = ReadSlotHeader(File.ReadAllText(candidate));
                    if (data != null)
                    {
                        info.SavedAt = data.savedAt;
                        info.Campaign = CampaignId(data.saveCampaignId, slot, automatic);
                        info.Name = data.saveSlotName;
                        info.Day = data.day;
                        info.Minute = data.minute;
                        info.Place = data.currentPlace;
                        info.ShopName = data.shopCustomName;
                        info.BalanceCents = data.balanceCents;
                        info.ShopCount = (string.IsNullOrEmpty(data.leasePlace) ? 0 : 1) + (data.extraShops?.Length ?? 0);
                        info.Stamp = File.GetLastWriteTimeUtc(candidate);
                        info.Readable = true;
                        return info;
                    }
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { }
            }
            return info;
        }

        private static SlotHeader ReadSlotHeader(string json)
        {
            var data = JsonUtility.FromJson<SlotHeader>(json);
            return data != null && ulong.TryParse(data.rngState, out _) && data.day >= 0 ? data : null;
        }

        public static bool TryRenameSlot(int slot, string name)
        {
            name = name?.Trim() ?? "";
            if (slot < 1 || slot > SlotCount || name.Length > SlotNameLimit || name.Any(char.IsControl))
                return false;

            string path = SlotPath(slot, false);
            foreach (string candidate in new[] { path, path + ".bak" })
            {
                if (!File.Exists(candidate)) continue;
                try
                {
                    string json = File.ReadAllText(candidate);
                    var header = ReadSlotHeader(json);
                    if (header == null) continue;
                    if (name == (header.saveSlotName ?? "")) return true;
                    WriteSlotJson(candidate, WithSlotName(json, name), keepBackup: false, stamp: File.GetLastWriteTimeUtc(candidate));
                    return true;
                }
                catch (ArgumentException) { } // Try the backup if the primary JSON is invalid.
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Debug.LogWarning("无法重命名存档：" + e.Message);
                    return false;
                }
            }
            return false;
        }

        public static bool TryCopySlot(int sourceSlot, int targetSlot)
        {
            if (sourceSlot < 1 || sourceSlot > SlotCount || targetSlot < 1 || targetSlot > SlotCount
                || sourceSlot == targetSlot || IsOccupied(targetSlot) || !InspectSlot(sourceSlot, false).Readable)
                return false;

            string source = SlotPath(sourceSlot, false);
            string target = SlotPath(targetSlot, false);
            string staged = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            bool backupPublished = false;
            try
            {
                bool hasPrimary = File.Exists(source);
                File.Copy(hasPrimary ? source : source + ".bak", staged);
                if (hasPrimary && File.Exists(source + ".bak")) File.Copy(source + ".bak", staged + ".bak");
                if (HasFile(target)) return false;
                if (File.Exists(staged + ".bak"))
                {
                    File.Move(staged + ".bak", target + ".bak");
                    backupPublished = true;
                }
                File.Move(staged, target);
#if UNITY_WEBGL && !UNITY_EDITOR
                PCShop_SyncStorage();
#endif
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                if (backupPublished) RemoveStagedSlotFile(target + ".bak");
                Debug.LogWarning("无法复制存档：" + e.Message);
                return false;
            }
            finally
            {
                RemoveStagedSlotFile(staged);
                RemoveStagedSlotFile(staged + ".bak");
            }
        }

        public static bool TryDeleteSlot(int slot)
        {
            if (slot < 1 || slot > SlotCount) return false;
            string path = SlotPath(slot, false);
            string suffix = "." + Guid.NewGuid().ToString("N") + ".deleted";
            var staged = new List<string>(2);
            try
            {
                // Move both versions out of the slot before removing either one.
                foreach (string file in new[] { path + ".bak", path })
                {
                    if (!File.Exists(file)) continue;
                    File.Move(file, file + suffix);
                    staged.Add(file);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                foreach (string file in staged)
                {
                    try { File.Move(file + suffix, file); }
                    catch (Exception restore) when (restore is IOException || restore is UnauthorizedAccessException)
                    {
                        Debug.LogWarning($"无法还原档位，存档仍保存在 {file + suffix}：{restore.Message}");
                    }
                }
                Debug.LogWarning("无法删除存档：" + e.Message);
                return false;
            }
            if (staged.Count == 0) return false;
            foreach (string file in staged) RemoveStagedSlotFile(file + suffix);
#if UNITY_WEBGL && !UNITY_EDITOR
            PCShop_SyncStorage();
#endif
            return true;
        }

        private static void RemoveStagedSlotFile(string path)
        {
            if (!File.Exists(path)) return;
            try { File.Delete(path); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("无法清理存档临时文件：" + e.Message);
            }
        }

        private static string WithSlotName(string json, string name)
        {
            var prefix = SlotNamePrefix.Match(json);
            if (!prefix.Success) throw new ArgumentException("存档格式无效。", nameof(json));
            string metadata = string.IsNullOrEmpty(name) ? "" : JsonUtility.ToJson(new SlotNameMetadata { saveSlotName = name });
            if (metadata.Length > 0) metadata = metadata.Substring(1, metadata.Length - 2) + ",";
            return prefix.Groups[1].Value + metadata + json.Substring(prefix.Length);
        }

        public static void Save(GameSession session, bool automatic = false) =>
            Save(session, LegacySlot(automatic), automatic, null);

        private static void Save(GameSession session, int slot, bool automatic, string campaignId)
        {
            SaveData data = session.CreateSave();
            data.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            data.saveCampaignId = CampaignId(campaignId, slot, automatic);
            string path = session.IsCityLifeTest ? CityTestPath : SlotPath(slot, automatic);
            string json = JsonUtility.ToJson(data);
            if (!automatic && !session.IsCityLifeTest)
            {
                var previous = InspectPath(path, slot, false);
                if (previous.Campaign == data.saveCampaignId && !string.IsNullOrEmpty(previous.Name))
                    json = WithSlotName(json, previous.Name);
            }
            WriteSlotJson(path, json, keepBackup: true);
        }

        private static void WriteSlotJson(string path, string json, bool keepBackup, DateTime? stamp = null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, json);
                if (stamp.HasValue) File.SetLastWriteTimeUtc(temp, stamp.Value);
#if UNITY_WEBGL && !UNITY_EDITOR
                if (File.Exists(path))
                {
                    if (keepBackup) File.Copy(path, path + ".bak", true);
                    File.Delete(path);
                }
                File.Move(temp, path);
                PCShop_SyncStorage();
#else
                if (File.Exists(path)) File.Replace(temp, path, keepBackup ? path + ".bak" : null);
                else File.Move(temp, path);
#endif
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        public static GameSession Load(CityLayout city, bool automatic = false) =>
            LoadPaths(city, LegacySlot(automatic), automatic, out _, includeLegacyFallback: true);

        public static GameSession LoadSlot(CityLayout city, int slot, bool automatic, out string campaignId) =>
            LoadPaths(city, slot, automatic, out campaignId, includeLegacyFallback: false);

        private static GameSession LoadPaths(CityLayout city, int slot, bool automatic, out string campaignId, bool includeLegacyFallback)
        {
            LastLoadMessage = null;
            campaignId = null;
            string preferred = SlotPath(slot, automatic);
            string other = SlotPath(LegacySlot(!automatic), !automatic);
            var paths = automatic ? AutomaticPaths().SelectMany(path => new[] { path, path + ".bak" })
                    .Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).ToArray()
                : new[] { preferred, preferred + ".bak" };
            if (includeLegacyFallback)
            {
                var fallback = automatic ? new[] { other, other + ".bak" }
                    : AutomaticPaths().SelectMany(path => new[] { path, path + ".bak" })
                        .Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).ToArray();
                paths = paths.Concat(fallback).Distinct().ToArray();
            }
            foreach (string path in paths)
            {
                if (!File.Exists(path)) continue;
                try
                {
                    var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                    if (data == null || string.IsNullOrEmpty(data.rngState)) throw new InvalidDataException("存档数据不完整");
                    GameSession session = GameSession.Load(city, data, WorkshopLibrary.Installed(data.workshopSelected));
                    bool sourceAutomatic = AutomaticPaths().Any(autoPath => path == autoPath || path == autoPath + ".bak");
                    int sourceSlot = slot;
                    if (sourceAutomatic)
                    {
                        sourceSlot = 2;
                        if (path != AutoPath && path != AutoPath + ".bak")
                            int.TryParse(Path.GetFileName(path).Substring(4).Split('.')[0], out sourceSlot);
                    }
                    else if (automatic) sourceSlot = 1;
                    campaignId = CampaignId(data.saveCampaignId, sourceSlot, sourceAutomatic);
                    LastLoadMessage = path == preferred ? "读档成功。" : "已从备用存档恢复：" + Path.GetFileName(path);
                    return session;
                }
                catch (Exception e)  // 含空引用/越界等：任何读档失败都继续尝试下一个候选（.bak），原文件保留
                {
                    Debug.LogWarning("无法读取 " + Path.GetFileName(path) + "：" + e);
                }
            }
            LastLoadMessage = paths.Any(File.Exists) ? "存档无法读取，原文件已保留。" : "没有存档。";
            return null;
        }
        internal static void BackupBeforeWorkshopChange(SaveData data, int slot)
        {
            string name = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N") + ".json";
            string json = JsonUtility.ToJson(data);
            if (slot > 0 && InspectSlot(slot, false) is { Name: { Length: > 0 } slotName } previous && previous.Campaign == data.saveCampaignId)
                json = WithSlotName(json, slotName);
            WriteSlotJson(Path.Combine(SaveDirectory, "WorkshopBackups", name), json, keepBackup: false);
        }

        public static GameSession LoadCityLifeTest(CityLayout city)
        {
            foreach(string path in new[]{CityTestPath,CityTestPath+".bak"})
            {
                if(!File.Exists(path))continue;
                try
                {
                    var data=JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                    if(data==null||!data.cityLifeTest)throw new InvalidDataException("不是独立测试档");
                    return GameSession.Load(city,data);
                }
                catch(Exception e) when(e is IOException||e is ArgumentException||e is InvalidOperationException||e is FormatException)
                {Debug.LogWarning("测试档无法读取，原文件保留："+e.Message);}
            }
            return null;
        }

        public static void Delete()
        {
            var paths = Enumerable.Range(1, SlotCount).Select(slot => SlotPath(slot, false)).Concat(AutomaticPaths());
            foreach (string path in paths)
            {
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            PCShop_SyncStorage();
#endif
        }
    }
}
