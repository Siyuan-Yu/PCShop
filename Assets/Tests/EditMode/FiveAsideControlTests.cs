using NUnit.Framework;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Tests
{
    public sealed class FiveAsideControlTests
    {
        private const float Step = 1f / 60;

        private static void Tap(FiveAsideMatch match, FootballKick kick, Vector2 aim)
        {
            match.StartKick(kick, aim);
            match.ReleaseKick(kick, aim);
        }

        private static FiveAsideMatch KickOff(FootballFormation formation = FootballFormation.Diamond)
        {
            var match = new FiveAsideMatch(formation: formation);
            for (int frame = 0; frame < 60 && !match.RestartReady; frame++)
                match.Tick(Step, Vector2.zero, false, false);
            Tap(match, FootballKick.ShortPass, Vector2.up);
            Assert.True(match.Receiving);
            return match;
        }

        private static int Collect(FiveAsideMatch match, Vector2 direction, bool sprint = false)
        {
            int receiver = match.Receiver, frames = 0;
            while (match.Owner < 0 && frames < 120)
            {
                match.Tick(Step, direction, sprint, false);
                frames++;
            }
            Assert.AreEqual(receiver, match.Owner);
            Assert.AreEqual(receiver, match.Active);
            return frames;
        }

        [TestCase(FootballFormation.Box)]
        [TestCase(FootballFormation.Diamond)]
        [TestCase(FootballFormation.Anchor)]
        public void TurningWhileTheOpeningPassTravelsLeadsTheFirstTouch(FootballFormation formation)
        {
            var match = KickOff(formation);
            for (int f = 0; f < 12; f++) match.Tick(Step, Vector2.up, false, false);
            Collect(match, Vector2.right, true);
            int player = match.Active;
            for (int f = 0; f < 10; f++) match.Tick(Step, Vector2.right, true, false);
            Assert.AreEqual(player, match.Owner);
            Assert.Greater(match.Players[player].Velocity.x, 3);
            Assert.Greater(match.Ball.x, match.Players[player].Position.x);
        }

        [Test]
        public void EarlyReturnIsAimedFromTheReceiverAndExecutedOnce()
        {
            int arrival = Collect(KickOff(), Vector2.zero);
            var match = KickOff();
            for (int f = 0; f < arrival - 24; f++) match.Tick(Step, Vector2.zero, false, false);
            int receiver = match.Receiver;
            Tap(match, FootballKick.ShortPass, Vector2.right);
            int next = match.PassTarget;
            Assert.That(next, Is.GreaterThanOrEqualTo(0));
            Assert.AreNotEqual(receiver, next);
            Assert.Greater(Vector2.Dot(match.KickDirection,
                (match.Players[next].Position - match.KickOrigin).normalized), .9f);
            for (int f = 0; f < 28; f++) match.Tick(Step, Vector2.right, false, false);
            Assert.AreEqual(2, match.Contacts);
            Assert.AreEqual(receiver, match.LastTouch);
            Assert.AreEqual(next, match.Receiver);
        }

        [Test]
        public void TooEarlyACommandExpiresBeforeTheFirstTouch()
        {
            var match = KickOff();
            Tap(match, FootballKick.Shot, Vector2.right);
            Collect(match, Vector2.zero);
            for (int f = 0; f < 12; f++) match.Tick(Step, Vector2.zero, false, false);
            Assert.Zero(match.Shots[0]);
            Assert.AreEqual(match.Active, match.Owner);
            Assert.Less(match.Players[match.Owner].Velocity.magnitude, .1f);
        }

        [Test]
        public void SwitchingDuringFlightDiscardsThePendingShot()
        {
            var match = KickOff();
            for (int f = 0; f < 44; f++) match.Tick(Step, Vector2.zero, false, false);
            Tap(match, FootballKick.Shot, Vector2.right);
            Assert.Greater(match.KickDirection.sqrMagnitude, .9f);
            match.Switch();
            Assert.AreNotEqual(match.Receiver, match.Active);
            Assert.AreEqual(Vector2.zero, match.KickDirection);
            Collect(match, Vector2.zero);
            Assert.Zero(match.Shots[0]);
        }

        [Test]
        public void DefenderCanInterceptAndCancelTheReceiversCharge()
        {
            var match = KickOff();
            match.Players[6].Position = Vector2.Lerp(match.Ball, match.KickOrigin, .4f);
            match.StartKick(FootballKick.Shot, Vector2.right);
            for (int f = 0; f < 60 && match.Owner < 0; f++) match.Tick(Step, Vector2.right, true, false);
            Assert.That(match.Owner, Is.GreaterThanOrEqualTo(match.TeamSize));
            Assert.False(match.ChargingKick);
            Assert.False(match.Receiving);
            Assert.Zero(match.Shots[0]);
        }

        [Test]
        public void TimedStandingChallengeLeavesTheBallWithinAStep()
        {
            var match = KickOff();
            Collect(match, Vector2.zero);
            int defender = match.Active;
            match.Players[defender].Position = new Vector2(-.78f, 0);
            match.Players[defender].Velocity = Vector2.zero;
            match.Owner = match.LastTouch = 6;
            match.Players[6].Position = new Vector2(.5f, 0);
            match.Players[6].Velocity = Vector2.zero;
            match.Ball = Vector2.zero;
            match.Players[2].Position = new Vector2(-10, -8);
            match.Defend(false, Vector2.right);
            Assert.AreEqual(-1, match.Owner);
            for (int f = 0; f < 16 && match.Owner < 0; f++)
                match.Tick(Step, Vector2.right, true, false);
            Assert.AreEqual(defender, match.Owner);
        }

        private static FiveAsideMatch PassIntoSpace(FootballKick kick)
        {
            var match = KickOff();
            Collect(match, Vector2.zero);
            int passer = match.Active;
            var start = new Vector2(-6, 0);
            match.Players[passer].Position = start;
            match.Ball = start + Vector2.right * .5f;
            match.Players[2].Position = new Vector2(8, 0);
            match.Players[2].Velocity = Vector2.right * 3;
            for (int i = 6; i < 10; i++) match.Players[i].Position = new Vector2(24, (i - 8) * 7);
            Tap(match, kick, Vector2.right);
            Assert.AreEqual(2, match.Receiver);
            return match;
        }

        [Test]
        public void LongPassCanBeTakenAcrossTheLineOfFlight()
        {
            var match = PassIntoSpace(FootballKick.LongPass);
            for (int f = 0; f < 24; f++) match.Tick(Step, Vector2.up, false, false);
            Assert.Greater(match.Height, .5f);
            Collect(match, Vector2.up);
            for (int f = 0; f < 10; f++) match.Tick(Step, Vector2.up, false, false);
            Assert.AreEqual(2, match.Owner);
            Assert.Greater(match.Ball.y, match.Players[2].Position.y);
        }

        [Test]
        public void ThroughBallMeetsTheForwardAtSpeedAndLeavesAReturnOption()
        {
            var match = PassIntoSpace(FootballKick.ThroughBall);
            int passer = match.LastTouch;
            var start = match.Players[passer].Position;
            Collect(match, Vector2.right, true);
            Assert.Greater(match.Players[2].Velocity.x, 1.5f);
            Assert.Greater(match.Players[2].Position.x, 9);
            var run = match.Players[passer].Position - start;
            Assert.Greater(run.x, 2);
            Assert.Greater(Mathf.Abs(run.y), .5f);
        }
    }
}
