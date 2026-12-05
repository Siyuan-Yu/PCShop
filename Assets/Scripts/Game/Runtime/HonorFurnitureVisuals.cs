using System;
using System.Linq;
using PCShopSell.Core.Home;
using UnityEngine;
using UnityEngine.Rendering;
using static PCShopSell.Game.Runtime.VenueMesh;

namespace PCShopSell.Game.Runtime
{
    internal static class HonorFurnitureVisuals
    {
        private static Material Wood => Finish("60412E");
        private static Material Trim => Finish("775236");
        private static Material Oak => Finish("B28B5E");
        private static Material Brass => Mats.Lit(ArtDirection.Hex("C9A15A"), .32f, .10f);
        private static Material Gold => Mats.Lit(ArtDirection.Hex("DBAA43"), .36f, .16f);
        private static Material Steel => Mats.Lit(ArtDirection.Hex("C2C2B5"), .29f, .10f);
        private static Material Ink => Finish("292B29");
        private static Material Paper => Finish("F0E5C9");
        private static Material Blue => Finish("3B537B");
        private static Material Teal => Finish("3D7472");
        private static Material GlassEdge => Mats.Unlit(new Color(.78f, .88f, .86f, .38f));
        private static Material _glass, _dome, _showcaseGlass;
        private static Material Glass => _glass != null ? _glass : _glass = Glazing(0, 0, .15f);
        private static Material Dome => _dome != null ? _dome : _dome = Glazing(1, 0, .68f);
        private static Material ShowcaseGlass => _showcaseGlass != null ? _showcaseGlass : _showcaseGlass = Glazing(0, 1, .18f);
        private const float Mount = 1.54f;

        public static void Build(Transform root, FurnitureDef def, bool collider)
        {
            var mesh = new VenueMesh();
            var glass = new VenueMesh();
            float height, frontDepth = 0;
            switch (def.Id)
            {
                case FurnitureCatalog.HonorRacePlate: height = RacePlate(mesh); frontDepth = .091f; break;
                case FurnitureCatalog.HonorRaceCup: height = RaceCup(mesh, glass); break;
                case FurnitureCatalog.HonorFootballBall: height = SignedBall(mesh, glass); break;
                case FurnitureCatalog.HonorFootballCabinet: height = FootballCabinet(mesh, glass); break;
                case FurnitureCatalog.HonorGoldenBoot: height = GoldenBoot(mesh); frontDepth = .145f; break;
                case FurnitureCatalog.HonorExpoFrame: height = ExpoFrame(mesh); frontDepth = .080f; break;
                case FurnitureCatalog.HonorExpoModel: height = ExpoBooth(mesh, glass); break;
                case FurnitureCatalog.HonorExpoCabinet: height = ExpoCabinet(mesh, glass, root, collider); break;
                default: throw new ArgumentException("Unknown honor furniture", nameof(def));
            }
            mesh.Build(root, def.Id);
            if (def.Slot != FurnitureSlot.Wall)
            {
                glass.Build(root, "Glazing");
                foreach (var pane in root.GetChild(root.childCount - 1).GetComponentsInChildren<MeshRenderer>())
                    pane.shadowCastingMode = ShadowCastingMode.Off;
            }

            if (!collider) return;
            bool wall = def.Slot == FurnitureSlot.Wall;
            var box = root.gameObject.AddComponent<BoxCollider>();
            float depth = wall ? frontDepth : (float)def.Depth;
            box.center = V(0, wall ? Mount : height * .5f, wall ? -depth * .5f : 0);
            box.size = V((float)def.Width, height, depth);
        }

        private static float RacePlate(VenueMesh mesh)
        {
            mesh.Cushion(V(0, Mount, -.036f), .70f, .40f, .069f, .021f, Wood);
            mesh.Cushion(V(0, Mount, -.068f), .679f, .379f, .015f, .006f, Trim);
            const float cellWidth = .071f, cellHeight = .080f;
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 4; col++)
                    mesh.Box(V(-.282f + col * cellWidth, Mount + .12f - row * cellHeight, -.078f),
                        cellWidth, cellHeight, .010f, (row + col) % 2 == 0 ? Paper : Ink);
            mesh.Box(V(.149f, Mount + .04f, -.078f), .292f, .24f, .010f, Paper);
            Plaque(mesh, V(0, Mount - .133f, -.078f), .142f, .047f, true);
            foreach (float x in new[] { -.286f, .286f })
                Stud(mesh, V(x, Mount - .139f, -.078f), .014f);
            return .40f;
        }

        private static float RaceCup(VenueMesh mesh, VenueMesh glass)
        {
            mesh.Cushion(V(0, .030f, 0), .60f, .060f, .50f, .018f, Wood);
            mesh.Cushion(V(0, .064f, 0), .575f, .020f, .475f, .014f, Trim);
            GlazedCase(mesh, glass, .564f, .464f, .066f, .294f, .022f, Trim, lid: true);
            Plaque(mesh, V(0, .182f, -.241f), .208f, .083f);
            mesh.Turn(V(0, .294f, .01f), Wood, new(0, 0), new(.123f, 0), new(.128f, .013f),
                new(.124f, .058f), new(.105f, .068f), new(0, .068f));
            Vector3 cupBase = V(0, .361f, .01f);
            Cup(mesh, cupBase, .539f, Gold, true);
            Star(mesh, V(0, .723f, -.141f), .072f, .034f, .023f, Brass);
            var knot = V(.207f, .690f, -.032f);
            mesh.Cushion(knot, .058f, .054f, .046f, .018f, Blue);
            Ribbon(mesh, Blue, knot, V(.247f, .539f, -.063f), .044f, .081f);
            Ribbon(mesh, Blue, knot, V(.189f, .553f, -.078f), .041f, .066f);
            return .90f;
        }

        private static float SignedBall(VenueMesh mesh, VenueMesh glass)
        {
            mesh.Turn(Vector3.zero, Wood, new(0, 0), new(.166f, 0), new(.175f, .012f),
                new(.175f, .069f), new(.167f, .079f), new(0, .079f));
            mesh.Turn(V(0, .073f, 0), Trim, new(0, 0), new(.165f, 0), new(.166f, .012f),
                new(.154f, .017f), new(0, .017f));
            mesh.Turn(V(0, .087f, 0), Wood, new(0, 0), new(.087f, 0), new(.073f, .011f),
                new(.048f, .022f), new(0, .022f));
            Football(mesh, V(0, .232f, 0), .125f);
            glass.Turn(V(0, .086f, 0), Dome, new(.157f, 0), new(.158f, .119f), new(.157f, .155f),
                new(.152f, .196f), new(.133f, .238f), new(.102f, .274f), new(.055f, .301f),
                new(.026f, .308f), new(0, .313f));
            glass.Turn(V(0, .085f, 0), GlassEdge, new(.159f, 0), new(.159f, .007f));
            Plaque(mesh, V(0, .041f, -.165f), .100f, .037f, true);
            return .40f;
        }

        private static float FootballCabinet(VenueMesh mesh, VenueMesh glass)
        {
            const float x = -.172f, panelZ = -.230f;
            foreach (float footX in new[] { -.532f, .188f })
                foreach (float footZ in new[] { -.190f, .190f })
                    mesh.Cushion(V(footX, .033f, footZ), .120f, .066f, .106f, .012f, Wood);
            mesh.Cushion(V(x, .088f, 0), .850f, .067f, .485f, .015f, Trim);
            mesh.Box(V(x, .854f, .216f), .818f, 1.546f, .037f, Wood);
            foreach (float side in new[] { x - .387f, x + .387f })
            {
                mesh.Box(V(side, .866f, 0), .047f, 1.58f, .466f, Wood);
                mesh.Box(V(side, .970f, -.235f), .057f, 1.36f, .027f, Trim);
            }
            mesh.Box(V(x, .220f, 0), .770f, .236f, .460f, Wood);
            for (int i = -1; i <= 1; i++)
            {
                float drawerX = x + i * .247f;
                mesh.Cushion(V(drawerX, .204f, panelZ), .231f, .162f, .018f, .008f, Trim);
                mesh.Box(V(drawerX, .204f, -.243f), .035f, .025f, .014f, Brass);
            }
            foreach (float y in new[] { .318f, .705f, 1.115f })
                mesh.Cushion(V(x, y, .018f), .749f, .038f, .411f, .009f, Trim);
            foreach (float door in new[] { x - .178f, x + .178f })
            {
                Frame(mesh, door, .985f, -.229f, .343f, 1.289f, .028f, .025f, Wood);
                glass.Face(Glass, V(door - .149f, .364f, -.224f), V(door - .149f, 1.608f, -.224f),
                    V(door + .149f, 1.608f, -.224f), V(door + .149f, .364f, -.224f));
                float handle = door < x ? x - .033f : x + .033f;
                mesh.Box(V(handle, .923f, -.243f), .015f, .078f, .014f, Brass);
            }
            mesh.Cushion(V(x, 1.661f, 0), .849f, .078f, .50f, .016f, Trim);
            Cup(mesh, V(x - .259f, .337f, .035f), .222f, Steel);
            Cup(mesh, V(x - .089f, .337f, .011f), .190f, Steel);
            Cup(mesh, V(x + .111f, .337f, .033f), .228f, Gold, true);
            Cup(mesh, V(x + .260f, .337f, .016f), .195f, Steel);
            Cup(mesh, V(x - .240f, .724f, -.015f), .281f, Gold, true);
            Cup(mesh, V(x, .724f, .038f), .249f, Gold);
            Cup(mesh, V(x + .220f, .724f, .032f), .271f, Gold, true);
            Cup(mesh, V(x - .242f, 1.134f, -.019f), .241f, Gold);
            Cup(mesh, V(x - .060f, 1.134f, .042f), .189f, Steel);
            Cup(mesh, V(x + .136f, 1.134f, .042f), .204f, Steel);
            Cup(mesh, V(x + .264f, 1.134f, -.028f), .173f, Steel);

            const float flagX = .435f, flagZ = -.090f;
            mesh.Turn(V(flagX, 0, flagZ), Brass, new(0, 0), new(.098f, 0), new(.104f, .013f),
                new(.089f, .032f), new(.064f, .052f), new(.029f, .074f), new(.013f, 1.007f),
                new(.026f, 1.025f), new(.021f, 1.054f), new(0, 1.067f));
            mesh.Rod(V(.290f, .914f, flagZ - .035f), V(.580f, .914f, flagZ - .035f), .022f, Brass);
            mesh.Rod(V(.304f, .927f, flagZ - .041f), V(flagX, 1.017f, flagZ - .019f), .007f, Trim);
            mesh.Rod(V(.566f, .927f, flagZ - .041f), V(flagX, 1.017f, flagZ - .019f), .007f, Trim);
            Pennant(mesh, flagX, .901f, flagZ - .049f, .261f, .418f, Teal);
            Pennant(mesh, flagX, .832f, flagZ - .053f, .204f, .308f, Paper, false);
            Pennant(mesh, flagX, .774f, flagZ - .057f, .110f, .168f, Teal, false);
            return 1.70f;
        }

        private static float GoldenBoot(VenueMesh mesh)
        {
            mesh.Cushion(V(0, Mount, -.031f), .60f, .40f, .062f, .018f, Wood);
            mesh.Cushion(V(0, Mount, -.059f), .566f, .368f, .014f, .005f, Trim);
            Plaque(mesh, V(0, Mount - .123f, -.066f), .197f, .054f);
            var origin = V(-.016f, Mount + .010f, -.101f);
            // Sections run toe to heel. Paired front/back strips leave a recessed ankle opening.
            float[] x = { -.209f, -.194f, -.127f, -.067f, .010f, .061f, .113f, .170f, .188f };
            float[] sole = { -.010f, -.022f, -.026f, -.020f, -.012f, -.003f, .010f, .015f, .030f };
            float[] top = { .011f, .028f, .046f, .064f, .100f, .084f, .079f, .112f, .100f };
            float[] w = { .013f, .031f, .037f, .038f, .031f, .029f, .030f, .030f, .020f };
            var heelLining = Finish("665037");
            var sidePanel = Finish("C79847");
            var soleMetal = Finish("B18037");
            Vector3 Point(int i, float y, float z) => origin + V(x[i], y, z);
            for (int i = 0; i < x.Length - 1; i++)
            {
                int j = i + 1;
                foreach (float side in new[] { -1f, 1f })
                {
                    var a = Point(i, sole[i], side * w[i]);
                    var b = Point(i, Mathf.Lerp(sole[i], top[i], .58f), side * w[i]);
                    var c = Point(i, top[i], side * w[i] * .68f);
                    var aNext = Point(j, sole[j], side * w[j]);
                    var bNext = Point(j, Mathf.Lerp(sole[j], top[j], .58f), side * w[j]);
                    var cNext = Point(j, top[j], side * w[j] * .68f);
                    Surface(mesh, sidePanel, a, b, bNext, aNext, side > 0);
                    Surface(mesh, Gold, b, c, cNext, bNext, side > 0);
                    Surface(mesh, soleMetal, a - V(0, .011f, 0), a, aNext, aNext - V(0, .011f, 0), side > 0);
                }
                var left = Point(i, top[i], -w[i] * .68f);
                var right = Point(i, top[i], w[i] * .68f);
                var nextLeft = Point(j, top[j], -w[j] * .68f);
                var nextRight = Point(j, top[j], w[j] * .68f);
                if (i < 4 || i >= 7)
                    mesh.Face(Gold, left, right, nextRight, nextLeft);
                else
                {
                    var recess = Vector3.down * .032f;
                    mesh.Face(heelLining, left, nextLeft, nextLeft + recess, left + recess);
                    mesh.Face(heelLining, right, right + recess, nextRight + recess, nextRight);
                    mesh.Face(heelLining, left + recess, right + recess, nextRight + recess, nextLeft + recess);
                    if (i == 4) mesh.Face(heelLining, left, left + recess, right + recess, right);
                    if (i == 6) mesh.Face(heelLining, nextRight, nextRight + recess, nextLeft + recess, nextLeft);
                }
                mesh.Face(soleMetal, Point(i, sole[i] - .011f, w[i]), Point(i, sole[i] - .011f, -w[i]),
                    Point(j, sole[j] - .011f, -w[j]), Point(j, sole[j] - .011f, w[j]));
            }
            foreach (int i in new[] { 0, x.Length - 1 })
            {
                float mid = Mathf.Lerp(sole[i], top[i], .58f);
                Surface(mesh, Gold, Point(i, mid, -w[i]), Point(i, top[i], -w[i] * .68f),
                    Point(i, top[i], w[i] * .68f), Point(i, mid, w[i]), i == 0);
                Surface(mesh, sidePanel, Point(i, sole[i], -w[i]), Point(i, mid, -w[i]),
                    Point(i, mid, w[i]), Point(i, sole[i], w[i]), i == 0);
                Surface(mesh, soleMetal, Point(i, sole[i] - .011f, -w[i]), Point(i, sole[i], -w[i]),
                    Point(i, sole[i], w[i]), Point(i, sole[i] - .011f, w[i]), i == 0);
            }
            foreach (int i in new[] { 1, 2, 3, 6, 7 })
                foreach (float side in new[] { -1f, 1f })
                    mesh.Cushion(Point(i, sole[i] - .017f, side * w[i] * .68f), .023f, .020f, .016f, .006f, Brass);
            Vector3 Eyelet(float atX, float side)
            {
                int from = atX < x[3] ? 2 : 3;
                float relative = Mathf.InverseLerp(x[from], x[from + 1], atX);
                float atY = Mathf.Lerp(top[from], top[from + 1], relative);
                float atZ = Mathf.Lerp(w[from], w[from + 1], relative) * .70f;
                return origin + V(atX, atY + .0017f, side * atZ);
            }
            for (int i = 0; i < 5; i++)
            {
                float laceX = Mathf.Lerp(x[2] + .009f, x[4] - .021f, i / 4f);
                mesh.Rod(Eyelet(laceX, -1), Eyelet(laceX + .013f, 1), .004f, Brass, .003f);
                if (i < 4) mesh.Rod(Eyelet(laceX + .018f, -1), Eyelet(laceX + .013f, 1), .004f, Brass, .003f);
            }
            Vector3 Stitch(int i, float fraction, float offset) =>
                Point(i, Mathf.Lerp(sole[i], top[i], fraction), -w[i] - offset);
            mesh.Rod(Stitch(5, .33f, .001f), Stitch(6, .58f, .001f), .004f, Brass, .003f);
            mesh.Rod(Stitch(6, .58f, .001f), Stitch(7, .63f, .001f), .004f, Brass, .003f);
            return .40f;
        }

        private static float ExpoFrame(VenueMesh mesh)
        {
            const float frameY = Mount - .072f;
            mesh.Cushion(V(0, frameY, -.025f), .60f, .392f, .048f, .012f, Oak);
            Frame(mesh, 0, frameY, -.049f, .586f, .379f, .023f, .016f, Finish("CCA574"));
            mesh.Box(V(0, frameY, -.048f), .537f, .329f, .007f, Finish("8C8270"));
            mesh.Box(V(0, frameY, -.054f), .507f, .302f, .005f, Paper);
            var gray = Finish("898472");
            var cornerColor = Finish("ACA28F");
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sy in new[] { -1f, 1f })
                {
                    var corner = V(sx * .251f, frameY + sy * .150f, -.058f);
                    var across = corner - V(sx * .046f, 0, 0);
                    var along = corner - V(0, sy * .046f, 0);
                    if (sx == sy) mesh.Triangle(cornerColor, corner, along, across);
                    else mesh.Triangle(cornerColor, corner, across, along);
                }
            foreach (float y in new[] { -.012f, .026f, .064f })
                mesh.Box(V(-.01f, frameY + y, -.057f), .377f, .004f, .002f, gray);
            mesh.Box(V(0, frameY + .112f, -.058f), .224f, .015f, .002f, gray);
            mesh.Box(V(.168f, frameY - .095f, -.058f), .079f, .004f, .002f, gray);
            mesh.Box(V(.168f, frameY - .111f, -.058f), .079f, .004f, .002f, gray);
            Ribbon(mesh, Blue, V(0, frameY - .090f, -.060f), V(-.019f, frameY - .146f, -.062f), .017f, .020f);
            Ribbon(mesh, Blue, V(0, frameY - .090f, -.060f), V(.016f, frameY - .148f, -.062f), .018f, .021f);
            DiscOnFront(mesh, V(0, frameY - .087f, -.067f), .035f, .009f, Finish("9A4539"));
            DiscOnFront(mesh, V(0, frameY - .087f, -.073f), .024f, .005f, Finish("AE5240"));
            var pin = V(0, Mount + .218f, -.019f);
            mesh.Rod(V(-.246f, frameY + .167f, -.029f), pin, .007f, Wood);
            mesh.Rod(pin, V(.246f, frameY + .167f, -.029f), .007f, Wood);
            Stud(mesh, pin, .009f);
            return .55f;
        }

        private static float ExpoBooth(VenueMesh mesh, VenueMesh glass)
        {
            mesh.Cushion(V(0, .018f, 0), .50f, .036f, .40f, .011f, Wood);
            mesh.Cushion(V(0, .053f, 0), .475f, .054f, .375f, .009f, Wood);
            mesh.Cushion(V(0, .085f, 0), .480f, .018f, .382f, .008f, Trim);
            GlazedCase(glass, glass, .449f, .350f, .094f, .448f, .004f, GlassEdge, lid: true);
            mesh.Box(V(.025f, .098f, -.037f), .258f, .007f, .192f, Blue);
            mesh.Box(V(0, .210f, .119f), .352f, .231f, .027f, Teal);
            mesh.Box(V(0, .210f, .102f), .316f, .197f, .009f, Paper);
            mesh.Box(V(0, .338f, .111f), .233f, .086f, .023f, Teal);
            mesh.Cushion(V(0, .343f, .098f), .065f, .029f, .006f, .002f, Paper);
            foreach (float x in new[] { -.091f, .088f })
                foreach (float y in new[] { .150f, .201f, .251f })
                {
                    mesh.Cushion(V(x, y, .072f), .118f, .011f, .062f, .004f, Oak);
                    mesh.Cushion(V(x - .028f, y + .020f, .066f), .029f, .032f, .028f, .004f, x < 0 ? Blue : Finish("AD7151"));
                    mesh.Box(V(x + .016f, y + .016f, .065f), .035f, .022f, .031f, y > .20f ? Gold : Teal);
                }
            mesh.Cushion(V(-.041f, .138f, -.094f), .189f, .078f, .088f, .010f, Wood);
            mesh.Cushion(V(-.041f, .181f, -.094f), .207f, .014f, .100f, .007f, Trim);
            mesh.Box(V(-.041f, .139f, -.140f), .139f, .044f, .004f, Paper);
            foreach (float x in new[] { -.166f, .168f })
            {
                var lamp = V(x, .097f, -.047f);
                mesh.Turn(lamp, Brass, new(0, 0), new(.021f, 0), new(.020f, .008f),
                    new(.006f, .013f), new(.004f, .141f), new(0, .141f));
                mesh.Turn(lamp + V(0, .118f, 0), Paper, new(0, 0), new(.024f, 0), new(.020f, .041f), new(0, .041f));
            }
            Plaque(mesh, V(0, .052f, -.188f), .137f, .037f);
            return .45f;
        }

        private static float ExpoCabinet(VenueMesh mesh, VenueMesh glass, Transform root, bool placed)
        {
            var baseDark = Finish("3D403E");
            var baseLight = Finish("51534D");
            var seal = Finish("58716B");
            mesh.Cushion(V(0, .034f, 0), .60f, .068f, .50f, .019f, baseDark);
            mesh.Cushion(V(0, .246f, 0), .572f, .386f, .472f, .013f, baseDark);
            mesh.Cushion(V(0, .442f, 0), .582f, .055f, .480f, .010f, baseLight);
            mesh.Cushion(V(0, 1.744f, 0), .60f, .112f, .50f, .015f, baseDark);
            mesh.Cushion(V(0, 1.680f, 0), .571f, .028f, .470f, .011f, baseLight);
            GlazedCase(mesh, glass, .547f, .448f, .457f, 1.684f, .013f, seal);
            foreach (float x in new[] { -.132f, .132f })
            {
                mesh.Cushion(V(x, .170f, -.235f), .248f, .158f, .018f, .006f, baseLight);
                mesh.Box(V(x, .176f, -.250f), .038f, .025f, .012f, Brass);
            }
            Plaque(mesh, V(0, .344f, -.237f), .157f, .057f);
            mesh.Cushion(V(0, .529f, -.003f), .455f, .132f, .350f, .013f, Finish("73746A"));
            var plastic = Finish("C5B99C");
            var paintedGray = Finish("97927F");
            mesh.Cushion(V(-.142f, .745f, .078f), .120f, .300f, .168f, .013f, plastic);
            mesh.Box(V(-.142f, .829f, -.009f), .077f, .016f, .006f, Ink);
            mesh.Box(V(-.142f, .794f, -.009f), .074f, .014f, .006f, paintedGray);
            mesh.Box(V(-.162f, .718f, -.009f), .017f, .017f, .006f, seal);
            mesh.Cushion(V(.026f, .728f, .034f), .187f, .153f, .103f, .018f, plastic);
            mesh.Cushion(V(.026f, .730f, -.018f), .150f, .115f, .012f, .005f, Ink);
            mesh.Cushion(V(.026f, .617f, .033f), .114f, .043f, .084f, .007f, paintedGray);
            mesh.Cushion(V(.015f, .609f, -.072f), .180f, .025f, .066f, .007f, plastic);
            mesh.Cushion(V(.172f, .610f, -.022f), .077f, .028f, .078f, .007f, Wood);
            mesh.Turn(V(.172f, .623f, -.021f), Brass, new(0, 0), new(.032f, 0), new(.028f, .015f),
                new(.013f, .024f), new(.010f, .093f), new(0, .093f));
            Star(mesh, V(.172f, .742f, -.029f), .066f, .027f, .014f, Gold);
            mesh.Turn(V(0, 1.648f, -.004f), baseDark, new(0, 0), new(.062f, 0), new(.064f, .026f), new(0, .026f));
            mesh.Turn(V(0, 1.644f, -.004f), Mats.Unlit(ArtDirection.Hex("FFE0A2")), new(0, 0), new(.051f, 0), new(.051f, .007f));

            // The rear pane catches the warm pool of light from inside the cabinet.
            glass.Face(ShowcaseGlass, V(-.265f, .461f, .218f), V(-.265f, 1.676f, .218f),
                V(.265f, 1.676f, .218f), V(.265f, .461f, .218f));
            if (!placed) return 1.80f;
            var lamp = new GameObject("Display spotlight").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = V(0, 1.641f, -.004f);
            lamp.transform.localRotation = Quaternion.Euler(90, 0, 0);
            lamp.type = LightType.Spot;
            lamp.color = ArtDirection.Hex("FFE0A2");
            lamp.range = 1.34f;
            lamp.spotAngle = 47;
            lamp.innerSpotAngle = 30;
            lamp.intensity = 1.30f;
            lamp.shadows = LightShadows.None;
            return 1.80f;
        }

        private static void Cup(VenueMesh mesh, Vector3 at, float h, Material metal, bool handles = false)
        {
            mesh.Turn(at, metal, new(0, 0), new(h * .191f, 0), new(h * .198f, h * .044f),
                new(h * .187f, h * .090f), new(h * .133f, h * .116f), new(h * .069f, h * .201f),
                new(h * .072f, h * .265f), new(h * .126f, h * .314f), new(h * .173f, h * .354f),
                new(h * .211f, h * .431f), new(h * .250f, h * .556f), new(h * .284f, h * .743f),
                new(h * .303f, h * .962f), new(h * .308f, h), new(h * .263f, h),
                new(h * .257f, h * .827f), new(h * .227f, h * .653f), new(h * .174f, h * .519f), new(0, h * .467f));
            if (!handles) return;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector2[] outside = { new(.267f, .916f), new(.445f, .916f), new(.468f, .894f),
                    new(.463f, .779f), new(.432f, .668f), new(.374f, .566f), new(.298f, .500f), new(.206f, .452f) };
                Vector2[] inside = { new(.267f, .851f), new(.393f, .851f), new(.401f, .836f),
                    new(.399f, .778f), new(.376f, .690f), new(.330f, .600f), new(.270f, .539f), new(.206f, .506f) };
                Vector3 At(Vector2 p, float z) => at + V(side * p.x, p.y, z) * h;
                for (int i = 1; i < outside.Length; i++)
                {
                    var a = outside[i - 1]; var b = outside[i];
                    var c = inside[i]; var d = inside[i - 1];
                    const float front = -.026f, back = .026f;
                    bool flip = side < 0;
                    Surface(mesh, metal, At(a, front), At(b, front), At(c, front), At(d, front), flip);
                    Surface(mesh, metal, At(a, back), At(d, back), At(c, back), At(b, back), flip);
                    Surface(mesh, metal, At(a, front), At(a, back), At(b, back), At(b, front), flip);
                    Surface(mesh, metal, At(d, front), At(c, front), At(c, back), At(d, back), flip);
                }
            }
        }

        private static void GlazedCase(VenueMesh edges, VenueMesh panes, float width, float depth, float bottom,
            float top, float trim, Material edge, bool lid = false)
        {
            float x = width * .5f, z = depth * .5f, h = top - bottom, mid = (bottom + top) * .5f;
            float px = x - trim * .3f, pz = z - trim * .3f;
            panes.Face(Glass, V(-px, bottom, -pz), V(-px, top, -pz), V(px, top, -pz), V(px, bottom, -pz));
            panes.Face(Glass, V(px, bottom, pz), V(px, top, pz), V(-px, top, pz), V(-px, bottom, pz));
            panes.Face(Glass, V(-px, bottom, pz), V(-px, top, pz), V(-px, top, -pz), V(-px, bottom, -pz));
            panes.Face(Glass, V(px, bottom, -pz), V(px, top, -pz), V(px, top, pz), V(px, bottom, pz));
            if (lid) panes.Face(Glass, V(-px, top, -pz), V(-px, top, pz), V(px, top, pz), V(px, top, -pz));
            foreach (float sx in new[] { -x, x })
            {
                foreach (float sz in new[] { -z, z })
                    edges.Box(V(sx, mid, sz), trim, h, trim, edge);
                foreach (float y in new[] { bottom, top })
                    edges.Box(V(sx, y, 0), trim, trim, depth - trim, edge);
            }
            foreach (float sz in new[] { -z, z })
                foreach (float y in new[] { bottom, top })
                    edges.Box(V(0, y, sz), width + trim, trim, trim, edge);
        }

        private static void Frame(VenueMesh mesh, float x, float y, float z, float w, float h, float rail, float thickness, Material material)
        {
            foreach (float sign in new[] { -1f, 1f })
            {
                mesh.Box(V(x, y + sign * (h - rail) * .5f, z), w, rail, thickness, material);
                mesh.Box(V(x + sign * (w - rail) * .5f, y, z), rail, h - 2 * rail, thickness, material);
            }
        }

        private static void Plaque(VenueMesh mesh, Vector3 p, float w, float h, bool fasteners = false)
        {
            mesh.Cushion(p - V(0, 0, .004f), w, h, .012f, .004f, Brass);
            if (!fasteners) return;
            foreach (float side in new[] { -1f, 1f })
                Stud(mesh, p + V(side * (w * .5f - .011f), 0, -.012f), h * .097f);
        }

        private static void Stud(VenueMesh mesh, Vector3 p, float r) => DiscOnFront(mesh, p, r, .007f, Brass);

        private static void DiscOnFront(VenueMesh mesh, Vector3 p, float r, float depth, Material material)
        {
            const int sides = 12;
            Vector3 Rim(int i) => V(Mathf.Cos(i * Mathf.PI * 2 / sides), Mathf.Sin(i * Mathf.PI * 2 / sides), 0) * r;
            for (int i = 0; i < sides; i++)
            {
                var a = p + Rim(i);
                var b = p + Rim(i + 1);
                var delta = V(0, 0, -depth);
                mesh.Triangle(material, p + delta, b + delta, a + delta);
                mesh.Triangle(material, p, a, b);
                mesh.Face(material, a, a + delta, b + delta, b);
            }
        }

        private static void Star(VenueMesh mesh, Vector3 p, float r, float inner, float thickness, Material material)
        {
            Vector3 Point(int i) => p + V(Mathf.Cos((90 + i * 36) * Mathf.Deg2Rad),
                Mathf.Sin((90 + i * 36) * Mathf.Deg2Rad), 0) * (i % 2 == 0 ? r : inner);
            for (int i = 0; i < 10; i++)
            {
                var a = Point(i);
                var b = Point(i + 1);
                var back = V(0, 0, thickness);
                mesh.Triangle(material, p - V(0, 0, thickness * .3f), b, a);
                mesh.Triangle(material, p + back, a + back, b + back);
                mesh.Face(material, a, b, b + back, a + back);
            }
        }

        private static void Pennant(VenueMesh mesh, float x, float y, float z, float w, float h, Material color, bool doubleSided = true)
        {
            Vector3 a = V(x - w * .5f, y, z), b = V(x + w * .5f, y, z);
            Vector3 c = V(x + w * .5f, y - h * .64f, z), d = V(x - w * .5f, y - h * .64f, z);
            Vector3 tip = V(x, y - h, z);
            mesh.Face(color, a, b, c, d);
            mesh.Triangle(color, d, c, tip);
            if (!doubleSided) return;
            mesh.Face(color, d, c, b, a);
            mesh.Triangle(color, tip, c, d);
        }

        private static void Ribbon(VenueMesh mesh, Material material, Vector3 top, Vector3 end, float w, float hem)
        {
            var a = top - V(w * .5f, 0, 0);
            var b = top + V(w * .5f, 0, 0);
            var c = end + V(hem * .5f, 0, 0);
            var d = end - V(hem * .5f, .006f, 0);
            var notch = end + V(0, .020f, -.004f);
            mesh.Face(material, a, b, c, notch);
            mesh.Triangle(material, a, notch, d);
            mesh.Face(material, notch, c, b, a);
            mesh.Triangle(material, d, notch, a);
        }

        private static void Surface(VenueMesh mesh, Material color, Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool reverse)
        {
            if (reverse) mesh.Face(color, d, c, b, a);
            else mesh.Face(color, a, b, c, d);
        }

        private static void Football(VenueMesh mesh, Vector3 center, float radius)
        {
            float g = (1 + Mathf.Sqrt(5)) / 2;
            var vertices = new[]
            {
                V(-1,g,0), V(1,g,0), V(-1,-g,0), V(1,-g,0), V(0,-1,g), V(0,1,g),
                V(0,-1,-g), V(0,1,-g), V(g,0,-1), V(g,0,1), V(-g,0,-1), V(-g,0,1)
            };
            int[,] faces = {
                {0,11,5},{0,5,1},{0,1,7},{0,7,10},{0,10,11},
                {1,5,9},{5,11,4},{11,10,2},{10,7,6},{7,1,8},
                {3,9,4},{3,4,2},{3,2,6},{3,6,8},{3,8,9},
                {4,9,5},{2,4,11},{6,2,10},{8,6,7},{9,8,1}
            };
            var facing = Quaternion.Euler(13, 19, 8);
            Vector3 Edge(int a, int b) => facing * (2 * vertices[a] + vertices[b]).normalized;
            var signed = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < faces.GetLength(0); i++)
            {
                int a = faces[i, 0], b = faces[i, 1], c = faces[i, 2];
                var n = Panel(Paper, Edge(a, b), Edge(b, a), Edge(b, c), Edge(c, b), Edge(c, a), Edge(a, c));
                if (n.z < -.62f && n.y > -.3f) signed.Add(n);
            }
            for (int i = 0; i < vertices.Length; i++)
            {
                int index = i;
                var normal = (facing * vertices[i]).normalized;
                var right = Vector3.Cross(normal, Vector3.up).normalized;
                var up = Vector3.Cross(normal, right);
                var points = Enumerable.Range(0, vertices.Length)
                    .Where(j => (vertices[j] - vertices[index]).sqrMagnitude < 4.01f && j != index)
                    .Select(j => Edge(index, j)).OrderBy(p => Mathf.Atan2(Vector3.Dot(up, p), Vector3.Dot(right, p))).ToArray();
                Panel(Ink, points);
            }
            foreach (var n in signed.OrderByDescending(n => n.y).Take(2))
            {
                var horizontal = Vector3.Cross(n, Vector3.up).normalized;
                var vertical = Vector3.Cross(horizontal, n).normalized;
                Vector2[] strokes = { new(-.19f,-.08f), new(-.045f,.06f), new(-.076f,-.045f),
                    new(.068f,.083f), new(.045f,-.017f), new(.17f,.045f) };
                Vector3 Mark(Vector2 p) => center + (n + horizontal*p.x + vertical*p.y).normalized * (radius + .0012f);
                for (int i = 1; i < strokes.Length; i++)
                    mesh.Rod(Mark(strokes[i - 1]), Mark(strokes[i]), .0018f, Ink);
            }

            Vector3 Panel(Material material, params Vector3[] corners)
            {
                var sum = Vector3.zero;
                foreach (var p in corners) sum += p;
                var n = sum.normalized;
                if (Vector3.Dot(Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]), n) < 0)
                    Array.Reverse(corners);
                var seam = Finish("59564E");
                for (int j = 0; j < corners.Length; j++)
                {
                    var a = corners[j];
                    var b = corners[(j + 1) % corners.Length];
                    var middle = (a + b).normalized;
                    Patch(a, middle);
                    Patch(middle, b);
                }
                return n;

                void Patch(Vector3 a, Vector3 b)
                {
                    var insetA = Vector3.Lerp(a, n, .035f).normalized;
                    var insetB = Vector3.Lerp(b, n, .035f).normalized;
                    Vector3 At(Vector3 p) => center + p * radius;
                    var mA = Vector3.Lerp(insetA, n, .47f).normalized;
                    var mB = Vector3.Lerp(insetB, n, .47f).normalized;
                    mesh.Face(seam, At(a), At(b), At(insetB), At(insetA));
                    mesh.Face(material, At(insetA), At(insetB), At(mB), At(mA));
                    mesh.Triangle(material, At(mA), At(mB), At(n));
                }
            }
        }

        private static Material Finish(string hex) => Mats.Lit(ArtDirection.Hex(hex));

        private static Material Glazing(float dome, float showcaseGlow, float edgeOpacity)
        {
            var material = new Material(Resources.Load<Shader>("Shaders/HonorDisplayGlass")) { name = "Honor display glass" };
            material.SetFloat("_Dome", dome);
            material.SetFloat("_ShowcaseGlow", showcaseGlow);
            material.SetFloat("_EdgeOpacity", edgeOpacity);
            return material;
        }
    }
}
