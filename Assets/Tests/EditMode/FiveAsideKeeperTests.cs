using NUnit.Framework;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Tests
{
    public sealed class FiveAsideKeeperTests
    {
        private const float Step = 1f / 60;
        private const int Keeper = 5;

        private static FiveAsideMatch SetUpShot(float metres, int half = 1)
        {
            var m = new FiveAsideMatch { RestartDelay = 0 };
            m.StartKick(FootballKick.ShortPass, Vector2.up);
            m.ReleaseKick(FootballKick.ShortPass, Vector2.up);
            for (int f = 0; f < 100 && m.Owner < 0; f++) m.Tick(Step, Vector2.zero, false, false);
            Assert.AreEqual(m.Active, m.Owner);
            m.Half = half;
            int side = m.AttackSign(m.Active);
            for (int i = 0; i < m.Players.Length; i++)
            {
                var p = m.Players[i];
                p.Position = new Vector2(-14 + (i % 5) * 3, i > 4 ? -12 : 12) * side;
                p.Velocity = Vector2.zero;
                p.Recovery = 0;
            }
            m.Players[Keeper].Position = new Vector2(28 * side, 0);
            m.Ball = new Vector2((FiveAsideMatch.HalfLength - metres) * side, 0);
            m.Players[m.Active].Position = m.Ball - Vector2.right * (.5f * side);
            return m;
        }

        private static void Shoot(FiveAsideMatch m, float targetY, float speed)
        {
            Vector2 path = new Vector2(FiveAsideMatch.HalfLength, targetY) * m.AttackSign(m.Active) - m.Ball;
            m.StartKick(FootballKick.Shot, path);
            m.ReleaseKick(FootballKick.Shot, path);
            // Isolate keeper movement from the shooter's accuracy spread.
            m.BallVelocity = path.normalized * speed;
        }

        private static void PlayUntilContact(FiveAsideMatch m)
        {
            int saves = m.Saves[1];
            for (int f = 0; f < 100 && m.Saves[1] == saves && !m.Stopped; f++)
                m.Tick(Step, Vector2.zero, false, false);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void KeeperClosesTheAngleAndReturnsWithoutSwitchingDefender(int half)
        {
            var m = SetUpShot(10, half);
            int defender = m.Active;
            int side = m.AttackSign(0);
            var keeper = m.Players[0];
            keeper.Position = new Vector2(-28 * side, 0);
            m.Players[defender].Position = new Vector2(-16 * side, 9);
            m.Owner = m.LastTouch = 7;
            m.Players[7].Position = new Vector2(-12 * side, 0);
            m.Players[7].Decision = 4;
            m.Ball = m.Players[7].Position + Vector2.left * (.5f * side);

            m.UpdateKeeperRush(true, true);
            for (int f = 0; f < 36; f++) m.Tick(Step, Vector2.down, false, false);
            float advanced = keeper.Position.x * side;
            Assert.Greater(advanced, -26);
            Assert.AreEqual(defender, m.Active);
            Assert.Less(m.Players[defender].Position.y, 8);
            m.UpdateKeeperRush(false, false);
            for (int f = 0; f < 45; f++) m.Tick(Step, Vector2.zero, false, false);
            Assert.Less(keeper.Position.x * side, advanced);
            Assert.False(m.ChargingKick);
        }

        [Test]
        public void OnlyANewDefensivePressCanStartARush()
        {
            var m = SetUpShot(10);
            m.UpdateKeeperRush(true, true);
            m.Owner = m.LastTouch = 7;
            m.UpdateKeeperRush(false, true);
            Assert.False(m.KeeperRushing);
            m.UpdateKeeperRush(true, true);
            Assert.True(m.KeeperRushing);
            m.Switch();
            Assert.True(m.KeeperRushing);
            m.CancelInput();
            m.UpdateKeeperRush(false, true);
            Assert.False(m.KeeperRushing);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void KeeperCannotReadTheCornerAtTheInstantOfTheShot(int half)
        {
            var m = SetUpShot(6, half);
            Shoot(m, 1.70f, 27);
            for (int f = 0; f < 6; f++) m.Tick(Step, Vector2.zero, false, false);
            Assert.AreEqual(0, m.Players[Keeper].Position.y, .01f);
            Assert.Zero(m.Players[Keeper].Stretch);
            PlayUntilContact(m);
            Assert.AreEqual(1, m.Goals[0]);
            Assert.Zero(m.Saves[1]);
        }

        [TestCase(1)]
        [TestCase(2)]
        public void CentralTapIsHeldAndHardDriveIsParriedAwayFromTheRunner(int half)
        {
            var tap = SetUpShot(10, half);
            Shoot(tap, 0, 15);
            PlayUntilContact(tap);
            Assert.AreEqual(Keeper, tap.Owner);
            Assert.True(tap.KeeperHolding);
            Assert.AreEqual(1, tap.Saves[1]);

            var drive = SetUpShot(10, half);
            int side = drive.AttackSign(drive.Active);
            drive.Players[1].Position = new Vector2(26, 3) * side;
            Shoot(drive, 0, 27);
            PlayUntilContact(drive);
            Assert.AreEqual(1, drive.Saves[1]);
            Assert.AreEqual(-1, drive.Owner);
            Assert.Less(drive.BallVelocity.y * side, 0);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ClearViewAllowsTheKeeperToGetAcross(bool screened)
        {
            var m = SetUpShot(9);
            if (screened)
            {
                m.Players[8].Position = new Vector2(26.3f, -.19f);
                m.Players[8].Recovery = 1;
            }
            Shoot(m, 1.72f, 23);
            PlayUntilContact(m);
            Assert.AreEqual(screened ? 1 : 0, m.Goals[0]);
            Assert.AreEqual(screened ? 0 : 1, m.Saves[1]);
        }

        [TestCase(0f, 0)]
        [TestCase(1.4f, 1)]
        public void OnAnImmediateFollowUpOnlyTheKeepersBodyCanBlock(float targetY, int goals)
        {
            var m = SetUpShot(8);
            Shoot(m, 0, 27);
            PlayUntilContact(m);
            Assert.AreEqual(1, m.Saves[1]);
            Assert.Greater(m.Players[Keeper].Recovery, 0);

            m.Ball = m.Players[Keeper].Position - Vector2.right * 2.8f;
            m.Owner = m.LastTouch = m.Active = 3;
            m.Players[3].Position = m.Ball - Vector2.right * .5f;
            Shoot(m, targetY, 21);
            PlayUntilContact(m);
            Assert.AreEqual(goals, m.Goals[0]);
            Assert.AreEqual(2 - goals, m.Saves[1]);
        }
    }
}
