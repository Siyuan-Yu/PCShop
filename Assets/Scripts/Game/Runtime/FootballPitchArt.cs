using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    internal static class FootballPitchArt
    {
        private const float FootballGoalHalfWidth = 2.72f, FootballGoalHeight = 1.95f, FootballBallRadius = .16f;
        private const float NetDepth = .85f;

        internal static void BuildGoals(Transform root, float halfLength, float goalHalfWidth, float heightScale = 1)
        {
            foreach (int side in new[] { -1, 1 })
            {
                var goal = Child(root, "Goal");
                goal.localPosition = new Vector3(side * halfLength, .075f, 0);
                goal.localRotation = Quaternion.Euler(0, side * 90, 0);
                goal.localScale = new Vector3(goalHalfWidth / FootballGoalHalfWidth, heightScale, 1);
                BuildGoal(goal, Child(goal, "GoalNet"));
            }
        }

        internal static void BuildCommunityPitch(Transform root, float width, float depth, bool fiveAside = false)
        {
            var field = Child(root, "CommunityFootballPitch");
            field.localPosition = new Vector3(0, .09f, depth / 2);
            field.localRotation = Quaternion.Euler(0, fiveAside ? 0 : -90, 0);
            float halfLength = fiveAside ? FiveAsideMatch.HalfLength : FiveAsideMatch.DuelHalfLength;
            float halfWidth = fiveAside ? FiveAsideMatch.HalfWidth : FiveAsideMatch.DuelHalfWidth;
            float scale = fiveAside
                ? Mathf.Min(1, (width - 3.5f) / (2 * halfLength), (depth - 2.5f) / (2 * halfWidth))
                : Mathf.Min(1, (depth - 3.5f) / (2 * halfLength), (width - 2) / (2 * halfWidth));
            BuildSurface(field, halfLength * scale, halfWidth * scale);
            BuildGoals(field, halfLength * scale, fiveAside ? FiveAsideMatch.GoalHalfWidth * .68f : FiveAsideMatch.DuelGoalHalfWidth,
                fiveAside ? .82f : 1);
            BuildBall(field).localPosition = Vector3.up * .22f;
        }

        internal static void BuildSurface(Transform root, float halfLength, float halfWidth)
        {
            var stripe = DistrictFinishes.Tile("venueFairway", new Vector2(2, 7), ArtDirection.Hex("88AE8D"));
            var turf = DistrictFinishes.Tile("venueFairway", new Vector2(13, 8), ArtDirection.Hex("97B99B"));
            var paint = Mats.Lit(ArtDirection.Hex("FAF6E7"));
            Prims.Box(root, "Turf", Vector3.up * .015f, new Vector3(2 * halfLength + 3, .04f, 2 * halfWidth + 2), turf);
            float stripeWidth = halfLength / 5;
            for (int i = 0; i < 5; i++)
                Prims.Box(root, "Mown strip", new Vector3(-halfLength + stripeWidth * (.5f + i * 2), .037f, 0),
                    new Vector3(stripeWidth, .008f, 2 * halfWidth + 1.98f), stripe);

            var lines = new VenueMesh();
            void Stroke(float x, float z, float endX, float endZ) =>
                lines.Rod(new Vector3(x, .063f, z), new Vector3(endX, .063f, endZ), .10f, paint, .012f);
            void Arc(float x, float radius, float from, float to)
            {
                for (int i = 0; i < 48; i++)
                {
                    float a = Mathf.Lerp(from, to, i / 48f) * Mathf.Deg2Rad;
                    float b = Mathf.Lerp(from, to, (i + 1) / 48f) * Mathf.Deg2Rad;
                    Stroke(x + radius * Mathf.Cos(a), radius * Mathf.Sin(a), x + radius * Mathf.Cos(b), radius * Mathf.Sin(b));
                }
            }
            float boxDepth = halfLength * .25f, boxHalfWidth = halfWidth * (5f / 11);
            foreach (int side in new[] { -1, 1 })
            {
                float end = side * halfLength, box = side * (halfLength - boxDepth);
                Stroke(end, -halfWidth, end, halfWidth);
                Stroke(-halfLength, side * halfWidth, halfLength, side * halfWidth);
                Stroke(box, -boxHalfWidth, box, boxHalfWidth);
                Stroke(box, -boxHalfWidth, end, -boxHalfWidth);
                Stroke(box, boxHalfWidth, end, boxHalfWidth);
                Arc(box, boxDepth * .48f, side > 0 ? 90 : -90, side > 0 ? 270 : 90);
            }
            Stroke(0, -halfWidth, 0, halfWidth);
            Arc(0, halfWidth * (3.2f / 11), 0, 360);
            lines.Build(root, "Field markings");
            Prims.Shape(PrimitiveType.Cylinder, root, "Center spot", Vector3.up * .071f, new Vector3(.22f, .01f, .22f), paint);
        }

        internal static void BuildGoal(Transform stage, Transform net)
        {
            var frame = Mats.Lit(ArtDirection.Cream);
            var cord = Mats.Lit(ArtDirection.Hex("AEBBB2"));
            Vector3 Front(float x, float y, float depth = 0) => net.localPosition + new Vector3(x, y, depth);

            foreach (float side in new[] { -FootballGoalHalfWidth, FootballGoalHalfWidth })
            {
                Rod(stage, Front(side, 0), Front(side, FootballGoalHeight), .11f, frame);
                Rod(stage, Front(side, .03f), Front(side, .03f, NetDepth), .08f, frame);
                Rod(stage, Front(side, FootballGoalHeight), Front(side, .05f, NetDepth), .07f, frame);
                for (int i = 1; i < 4; i++)
                {
                    float t = i / 4f;
                    Rod(net, new Vector3(side, FootballGoalHeight * t, 0),
                        new Vector3(side, FootballGoalHeight * t, NetDepth * (1 - t)), .018f, cord);
                }
            }
            Rod(stage, Front(-FootballGoalHalfWidth, FootballGoalHeight),
                Front(FootballGoalHalfWidth, FootballGoalHeight), .11f, frame);
            for (int i = 1; i < 17; i++)
            {
                float x = Mathf.Lerp(-FootballGoalHalfWidth, FootballGoalHalfWidth, i / 17f);
                Rod(net, new Vector3(x, FootballGoalHeight, 0), new Vector3(x, 0, NetDepth), .021f, cord);
            }
            for (int i = 0; i <= 7; i++)
            {
                float t = i / 7f;
                float y = FootballGoalHeight * t, depth = NetDepth * (1 - t);
                Rod(net, new Vector3(-FootballGoalHalfWidth, y, depth),
                    new Vector3(FootballGoalHalfWidth, y, depth), .021f, cord);
            }
        }

        internal static Transform BuildBall(Transform stage)
        {
            var assembly = Child(stage, "Football");
            Prims.Shape(PrimitiveType.Sphere, assembly, "BallShell", Vector3.zero,
                Vector3.one * (2 * FootballBallRadius), Mats.Lit(ArtDirection.Cream));
            var dark = Mats.Lit(ArtDirection.Ink);
            for (int i = 0; i < 10; i++)
            {
                float y = i / 9f * 2 - 1, angle = i * 2.4f;
                float radial = Mathf.Sqrt(1 - y * y);
                var normal = new Vector3(Mathf.Sin(angle) * radial, y, Mathf.Cos(angle) * radial);
                var panel = Prims.Shape(PrimitiveType.Sphere, assembly, "BallPanel", normal * (FootballBallRadius - .005f),
                    new Vector3(.10f, .025f, .10f), dark);
                panel.transform.localRotation = Quaternion.FromToRotation(Vector3.up, normal);
            }
            return assembly;
        }

        private static Transform Child(Transform parent, string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static void Rod(Transform parent, Vector3 start, Vector3 end, float width, Material material)
        {
            var delta = end - start;
            var rod = Prims.Box(parent, "GoalRod", (start + end) / 2, new Vector3(width, width, delta.magnitude), material);
            rod.transform.localRotation = Quaternion.LookRotation(delta);
        }
    }
}
