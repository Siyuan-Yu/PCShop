using NUnit.Framework;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Tests
{
    public class FigureMotionTests
    {
        private GameObject _figure;
        private FigureMotion _motion;
        private const float Dt = 1f / 60f;

        [SetUp]
        public void SetUp()
        {
            _figure = Prims.Figure(null, "MotionTest", Color.white, Color.gray, 1.1f);
            _motion = _figure.GetComponent<FigureMotion>();
            _motion.Advance(Dt);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_figure);

        private void Walk(int frames = 30)
        {
            for (int i = 0; i < frames; i++)
            {
                _figure.transform.position += _figure.transform.forward * (1.8f * Dt);
                _motion.Advance(Dt);
            }
        }

        [Test]
        public void Walking_AlternatesFeetAndArms_AndKeepsSupportFootOnFloor()
        {
            Transform left = _figure.transform.Find("Visual/HipL/KneeL/FootL");
            Transform right = _figure.transform.Find("Visual/HipR/KneeR/FootR");
            Transform hand = _motion.Torso.Find("ShoulderL/Elbow/Hand");
            bool leftForward = false, rightForward = false, lifted = false, oppositeArm = false;
            for (int i = 0; i < 120; i++)
            {
                Walk(1);
                float l = left.TransformPoint(0, -PlayerCharacterModel.AnkleHeight, 0).y;
                float r = right.TransformPoint(0, -PlayerCharacterModel.AnkleHeight, 0).y;
                Assert.That(l, Is.GreaterThanOrEqualTo(-.002f), "left shoe must not penetrate the floor");
                Assert.That(r, Is.GreaterThanOrEqualTo(-.002f), "right shoe must not penetrate the floor");
                Assert.That(Mathf.Min(l, r), Is.LessThan(.004f), "one foot must support the figure");
                leftForward |= left.position.z - right.position.z > .2f;
                rightForward |= right.position.z - left.position.z > .2f;
                lifted |= Mathf.Max(l, r) > .08f;
                oppositeArm |= left.position.z - _figure.transform.position.z > .1f && hand.position.z - _figure.transform.position.z < -.03f;
            }
            Assert.IsTrue(leftForward && rightForward && lifted && oppositeArm);
            Assert.That(_figure.transform.position.y, Is.Zero, "animation must never lift the gameplay root");
        }

        [Test]
        public void StoppingOrBeingBlocked_ReturnsToRest_WithoutMovingTheRoot()
        {
            Walk();
            Vector3 stopped = _figure.transform.position;
            for (int i = 0; i < 30; i++) _motion.Advance(Dt);
            Assert.That(_motion.WalkBlend, Is.Zero);
            Assert.AreEqual(stopped, _figure.transform.position);
            Assert.That(_figure.transform.Find("Visual/HipL/KneeL/FootL").position.z, Is.EqualTo(stopped.z).Within(.001f));
        }

        [Test]
        public void PausingFreezesPose_AndResumingContinuesMovement()
        {
            Walk();
            Transform knee = _figure.transform.Find("Visual/HipL/KneeL");
            Quaternion pose = knee.localRotation;
            for (int i = 0; i < 30; i++) _motion.Advance(Dt, false);
            Assert.AreEqual(pose, knee.localRotation);
            float change = 0;
            for (int i = 0; i < 36; i++)
            {
                Walk(1);
                change = Mathf.Max(change, Quaternion.Angle(pose, knee.localRotation));
            }
            Assert.That(change, Is.GreaterThan(2f), "a full stride must resume knee flexion");
        }

        [Test]
        public void TeleportAndReactivation_DoNotBecomeSteps()
        {
            Walk();
            _figure.transform.position += Vector3.right * 500f;
            _motion.Advance(Dt);
            Assert.That(_motion.WalkBlend, Is.Zero);
            _figure.SetActive(false);
            _figure.transform.position += Vector3.forward * .5f;
            FigureMotion.AdvanceAll(Dt, true);
            _figure.SetActive(true);
            FigureMotion.AdvanceAll(Dt, true);
            Assert.That(_motion.WalkBlend, Is.Zero);
        }

        [Test]
        public void VehiclesAndTurningInPlace_DoNotPlayWalking()
        {
            for (int i = 0; i < 20; i++)
            {
                _figure.transform.Rotate(0, 9, 0);
                _motion.Advance(Dt);
            }
            Assert.That(_motion.WalkBlend, Is.Zero);
            _motion.LocomotionEnabled = false;
            Walk();
            Assert.That(_motion.WalkBlend, Is.Zero);
            _motion.LocomotionEnabled = true;
            Walk();
            Assert.That(_motion.WalkBlend, Is.GreaterThan(.9f));
        }

        [Test]
        public void ClothesStayBoundToTheTorsoAndBothLegsAfterAChange()
        {
            Prims.Dress(_figure, "suit");
            Walk();
            var visual = _figure.transform.Find("Visual");
            var top = (visual.Find("Clothing") ?? visual.Find("Shirt")).GetComponent<SkinnedMeshRenderer>();
            var legs = (visual.Find("Legwear and shoes") ?? visual.Find("Trousers")).GetComponent<SkinnedMeshRenderer>();
            var formal = top.sharedMesh;
            Assert.NotNull(formal);
            CollectionAssert.Contains(top.bones, _motion.Torso);
            Prims.Dress(_figure, "jacket");
            Assert.NotNull(top.sharedMesh);
            Assert.AreNotSame(formal, top.sharedMesh);
            Assert.NotNull(legs.sharedMesh);
            foreach (string side in new[] { "L", "R" })
            {
                var hip = visual.Find("Hip" + side);
                CollectionAssert.Contains(legs.bones, hip);
                CollectionAssert.Contains(legs.bones, hip.Find("Knee" + side));
            }
        }

        [Test]
        public void WalkingRenderedShoesStayAboveGroundAndCloseToIt()
        {
            var visual = _figure.transform.Find("Visual");
            var legs = (visual.Find("Legwear and shoes") ?? visual.Find("Trousers")).GetComponent<SkinnedMeshRenderer>();
            var mesh = new Mesh();
            try
            {
                for (int frame = 0; frame < 42; frame++)
                {
                    Walk(1);
                    legs.BakeMesh(mesh);
                    float sole = float.PositiveInfinity;
                    foreach (var vertex in mesh.vertices) sole = Mathf.Min(sole, legs.transform.TransformPoint(vertex).y);
                    Assert.That(sole, Is.InRange(-.002f, .016f), $"sole height at frame {frame}");
                }
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void ZeroTimeRendering_DoesNotAlterTheWalkingPose()
        {
            Walk();
            var knee = _figure.transform.Find("Visual/HipL/KneeL");
            Quaternion pose = knee.localRotation;
            _motion.Advance(0);
            Assert.AreEqual(pose, knee.localRotation);
        }

        [TestCase(FigureWorkAction.Cook, "CookingSpatula")]
        [TestCase(FigureWorkAction.Assemble, "AssemblyScrewdriver")]
        public void WorkActionsMoveTheArmsAndToolWhileStandingStill(FigureWorkAction action, string toolName)
        {
            var shoulder = _motion.Torso.Find("ShoulderR");
            _motion.WorkAction = action;
            var tool = shoulder.Find("Elbow/Hand/" + toolName);
            Assert.NotNull(tool);
            if (action == FigureWorkAction.Cook)
            {
                Assert.False(tool.gameObject.activeSelf);
                for (int i = 0; i < 8; i++) _motion.Advance(Dt);
            }
            Assert.That(tool.gameObject.activeSelf, Is.True);
            var start = shoulder.localRotation;
            var initialToolRotation = tool.rotation;
            var rootPosition = _figure.transform.position;
            for (int i = 0; i < 16; i++) _motion.Advance(Dt, false);
            Assert.AreEqual(start, shoulder.localRotation);
            float armMotion = 0, toolMotion = 0;
            for (int i = 0; i < 60; i++)
            {
                _motion.Advance(Dt);
                armMotion = Mathf.Max(armMotion, Quaternion.Angle(start, shoulder.localRotation));
                toolMotion = Mathf.Max(toolMotion, Quaternion.Angle(initialToolRotation, tool.rotation));
            }
            Assert.That(armMotion, Is.GreaterThan(5));
            Assert.That(toolMotion, Is.GreaterThan(5));
            Assert.AreEqual(rootPosition, _figure.transform.position);
            _motion.WorkAction = FigureWorkAction.None;
            Assert.That(tool.gameObject.activeSelf, Is.False);
        }
    }
}
