using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Tests
{
    public class NeighborhoodTests
    {
        private static GameSession NewGame(bool kitchen = true) =>
            new GameSession(CityLayout.FromData(GameSessionTests.Layout()), 7, Money.FromYuan(30000),
                GameTimestamp.From(new GameDate(0), 480), true, true, false, kitchen);

        private static GameSession Reload(GameSession s) => GameSession.Load(s.City,
            UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(s.CreateSave())));

        [Test]
        public void BreakfastResumesAcrossSaveAndLeadsStraightToShopHunt()
        {
            using var s = NewGame();
            var cash = s.Ledger.Balance;
            Assert.True(s.CookRice(.5, null));
            using var resumed = Reload(s);
            Assert.AreEqual(cash, resumed.Ledger.Balance);
            Assert.AreEqual("first_meal", resumed.CurrentQuest().Id);
            Assert.AreEqual("做第一顿饭", resumed.CurrentQuest().Title);
            resumed.AdvanceClock(Pantry.CookMinutes);
            Assert.True(resumed.EatBowlAtHome());
            Assert.True(resumed.PackLunch(resumed.Pantry.CookedBowls));
            Assert.IsFalse(resumed.NeighborServed);
            Assert.AreEqual("rent", resumed.CurrentQuest().Id);
        }

        [TestCase("opening:lane:budget")]
        [TestCase("opening:lane:upgrade")]
        public void LegacyReferralDoesNotReplaceBreakfastOrRent(string flag)
        {
            using var s = NewGame();
            s.Flags.Add(flag);
            Assert.True(s.CookRice(.5, null));
            using var loaded = Reload(s);
            Assert.True(loaded.NeighborServed);
            Assert.AreEqual("做第一顿饭", loaded.CurrentQuest().Title);
            loaded.AdvanceClock(Pantry.CookMinutes);
            Assert.True(loaded.EatBowlAtHome());
            Assert.True(loaded.PackLunch(loaded.Pantry.CookedBowls));
            Assert.AreEqual("rent", loaded.CurrentQuest().Id);
            // Other milestones can complete in this fixture. A legacy referral must not
            // change the payout relative to an otherwise identical fresh breakfast.
            using var control = NewGame();
            Assert.True(control.CookRice(.5, null));
            using var clean = Reload(control);
            clean.AdvanceClock(Pantry.CookMinutes);
            Assert.True(clean.EatBowlAtHome());
            Assert.True(clean.PackLunch(clean.Pantry.CookedBowls));
            Assert.AreEqual("rent", clean.CurrentQuest().Id);
            Assert.AreEqual(clean.Ledger.Balance, loaded.Ledger.Balance);
            var reward = loaded.Ledger.Entries.Single(entry => entry.SourceEventId == "quest-reward:first_meal");
            Assert.AreEqual(Money.FromYuan(50), reward.Amount);
        }

        [Test]
        public void AdvanceListingWaitDistribution()
        {
            var draw = typeof(GameSession).GetMethod("ListingWaitDays", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.NotNull(draw);
            var days = Enumerable.Range(0, 160).Select(i => (int)draw.Invoke(null, new object[] { i })).ToArray();
            Assert.AreEqual(7, days.Min());
            Assert.AreEqual(60, days.Max());
            Assert.AreEqual(128, days.Count(d => d <= 14));
            Assert.AreEqual(24, days.Count(d => d > 14 && d <= 30));
            Assert.AreEqual(8, days.Count(d => d > 30));
        }

        [TestCase(0, 14)]
        [TestCase(55, 60)]
        [TestCase(120, 121)]
        [TestCase(149, 150)]
        public void LegacyAdvanceLeaseMigratesOnceAndHandsOverWithoutSigningAgain(int today, int handover)
        {
            using var s = NewGame(false);
            s.PlayerShop.Reputation = 80;
            s.DebugAddListing("tea", 150, 180, Money.FromYuan(2000));
            GameSessionTests.Teleport(s, "agency");
            Assert.True(s.SignLease("tea"));
            s.Leave();
            s.Clock.Restore(new GameDate(today), 600);
            using var loaded = Reload(s);
            Assert.AreEqual(handover, loaded.PendingLease.StartDay);
            using var again = Reload(loaded);
            Assert.AreEqual(handover, again.PendingLease.StartDay);
            Assert.AreEqual(s.Ledger.Balance, again.Ledger.Balance);
            again.Clock.Restore(new GameDate(handover - 1), 1410);
            again.AdvanceClock(60);
            Assert.IsNull(again.PendingLease);
            Assert.IsTrue(again.HasShop);
            Assert.AreEqual("tea", again.PlayerShopPlace.Id);
        }

        [Test]
        public void FirstTenantCanReleaseAtAgencyAndSignAvailableUnitWithoutRefund()
        {
            using var s = NewGame(false);
            s.PlayerShop.Reputation = 80;
            s.DebugAddListing("tea", 14, 54, Money.FromYuan(2000));
            GameSessionTests.Teleport(s, "agency");
            Assert.True(s.SignLeaseThenChooseKind("tea", false));
            Assert.True(s.ConfirmOpeningKind("tea", "computer"));
            var paid = s.Ledger.Balance;
            s.Leave();
            Assert.False(s.ReleaseFirstLease("tea"));
            GameSessionTests.Teleport(s, "agency");
            Assert.False(s.ReleaseFirstLease("pc"));
            Assert.True(s.ReleaseFirstLease("tea"));
            Assert.IsNull(s.PendingLease);
            Assert.False(s.ReleaseFirstLease("tea"));
            Assert.AreEqual(paid, s.Ledger.Balance);
            Assert.AreEqual(14, s.Listings.Single(l => l.PlaceId == "tea").OpenDay);
            Assert.True(s.SignLease(s.City.PlayerShop().Id));
            Assert.True(s.HasShop);
        }

        [Test]
        public void OldUnsignedListingKeepsItsWindowAndDoesNotReroll()
        {
            using var s = NewGame(false);
            s.DebugAddListing("tea", 150, 180, Money.FromYuan(2000));
            using var loaded = Reload(s);
            var listing = loaded.Listings.Single(l => l.PlaceId == "tea");
            Assert.AreEqual(14, listing.OpenDay);
            Assert.AreEqual(44, listing.CloseDay);
            using var again = Reload(loaded);
            Assert.AreEqual(listing.OpenDay, again.Listings.Single(l => l.PlaceId == "tea").OpenDay);
        }
    }
}
