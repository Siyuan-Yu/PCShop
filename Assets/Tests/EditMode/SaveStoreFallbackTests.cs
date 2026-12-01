using System.IO;
using NUnit.Framework;
using PCShopSell.Game;

namespace PCShopSell.Tests
{
    /// <summary>主存档损坏（无论读取阶段抛什么异常）都必须回退到 .bak，并保留原文件。</summary>
    public sealed class SaveStoreFallbackTests
    {
        private string _dir;
        private string _previous;

        [SetUp] public void SetUp()
        {
            _previous = SaveStore.DirectoryOverride;
            _dir = Path.Combine(Path.GetTempPath(), "pcshop-save-fallback-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            SaveStore.DirectoryOverride = _dir;
        }

        [TearDown] public void TearDown()
        {
            SaveStore.DirectoryOverride = _previous;
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [TestCase("{\"rngState\":\"1\",\"day\":-5,\"cityPeople\":[null]}", TestName = "PrimaryThrowsWhileRestoring")]
        [TestCase("not json at all", TestName = "PrimaryNotJson")]
        public void CorruptPrimary_FallsBackToBackup_AndKeepsTheBrokenFile(string brokenContent)
        {
            using var session = DistrictProgressionTests.Make();
            Assert.IsTrue(SaveStore.TrySave(session, 1));
            session.Clock.Restore(new PCShopSell.Core.Time.GameDate(session.Clock.Today.TotalDays + 1), 600);
            Assert.IsTrue(SaveStore.TrySave(session, 1), "第二次存档会把第一次的内容挤到 .bak");
            string primary = Path.Combine(_dir, "save1.json");
            Assert.IsTrue(File.Exists(primary + ".bak"));

            File.WriteAllText(primary, brokenContent);
            using var loaded = SaveStore.LoadSlot(session.City, 1, false, out _);
            Assert.NotNull(loaded, "主档损坏时应从 .bak 恢复：" + SaveStore.LastLoadMessage);
            StringAssert.Contains("备用", SaveStore.LastLoadMessage);
            Assert.AreEqual(brokenContent, File.ReadAllText(primary), "损坏的原文件应保留，不被覆盖或删除");
        }

        [Test] public void BothCorrupt_ReturnsNullAndKeepsFiles()
        {
            using var session = DistrictProgressionTests.Make();
            string primary = Path.Combine(_dir, "save1.json");
            File.WriteAllText(primary, "not json");
            File.WriteAllText(primary + ".bak", "{\"rngState\":\"1\",\"day\":-5}");
            Assert.IsNull(SaveStore.LoadSlot(session.City, 1, false, out _));
            StringAssert.Contains("原文件已保留", SaveStore.LastLoadMessage);
            Assert.IsTrue(File.Exists(primary) && File.Exists(primary + ".bak"));
        }

        [Test]
        public void CopyToEmptySlotPreservesBackupAndDeletingCopyLeavesSourceAndAutosave()
        {
            using var session = DistrictProgressionTests.Make();
            Assert.True(SaveStore.TrySave(session, 1));
            Assert.True(SaveStore.TrySave(session, 1));
            Assert.True(SaveStore.TrySave(session, automatic: true));
            string original = Path.Combine(_dir, "save1.json");
            string copy = Path.Combine(_dir, "save2.json");
            File.WriteAllText(original, "invalid primary");
            Assert.True(SaveStore.TryRenameSlot(1, "测试副本"));
            Assert.True(SaveStore.TryCopySlot(1, 2));
            Assert.False(SaveStore.TryCopySlot(1, 2));
            Assert.AreEqual("测试副本", SaveStore.InspectSlot(2, false).Name);
            using (var loaded = SaveStore.LoadSlot(session.City, 2, false, out _))
                Assert.NotNull(loaded, "副本应能像源档一样回退到备用版本");

            Assert.True(SaveStore.TryDeleteSlot(2));
            Assert.False(SaveStore.IsOccupied(2));
            Assert.False(File.Exists(copy) || File.Exists(copy + ".bak"));
            Assert.False(SaveStore.TryDeleteSlot(SaveStore.AutomaticSlot));
            Assert.True(SaveStore.InspectSlot(true).Readable);
            Assert.AreEqual("invalid primary", File.ReadAllText(original));
            Assert.True(File.Exists(original + ".bak"));
        }
    }
}
