using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    public sealed partial class StreetWorldBuilder
    {
        private void BuildRaceDealer(Transform root, PlaceVisual visual, int tier, float width, float depth)
        {
            var exterior = DistrictRoomArt.Group(root, "车行外壳", Vector3.zero);
            var interior = DistrictRoomArt.Group(root, "车行剖面", Vector3.zero);
            var trim = Mats.Lit(ArtDirection.Hex(tier switch { 0 => "51605A", 1 => "415C53", 2 => "627D76", _ => "49616D" }), .25f, .14f);
            var frame = Mats.Lit(ArtDirection.Hex("333E3E"), .36f, .15f);
            var concrete = IndustrialMaterials.Surface("paving", ArtDirection.Hex(tier < 2 ? "C5BCA8" : "DEE0D8"), new Vector2(width / 4, depth / 4));
            var workshopFloor = IndustrialMaterials.Surface("paving", ArtDirection.Hex("818986"), new Vector2(width / 8, depth / 4));
            var wall = tier == 0
                ? IndustrialMaterials.Surface("brick", ArtDirection.Hex("C4A48D"), new Vector2(width / 3, 1.4f))
                : DistrictFinishes.Tile(tier == 3 ? "pearlCeramic" : "ivoryPlaster", new Vector2(width / 5, 1));
            var glass = Mats.Unlit(new Color(.61f, .76f, .77f, .17f));
            var ivory = ArtDirection.Hex("F1E9D5");
            var lamp = Mats.Glow(ArtDirection.Hex("E9E1C8"), new Color(1.08f, .83f, .49f));
            float showWidth = width * .56f;
            float serviceWidth = width - showWidth;
            float divide = showWidth - width * .5f;
            float show = -width * .5f + showWidth * .5f;
            float service = divide + serviceWidth * .5f;
            float showHeight = tier switch { 0 => 4.15f, 1 => 4.9f, 2 => 5.3f, _ => 5.8f };
            float shopHeight = tier < 2 ? 4.1f : 4.6f;

            var foundation = Prims.Box(root, "临水基座及进车场地", new Vector3(0, -.28f, (depth - 6) * .5f),
                new Vector3(width + 2.2f, .54f, depth + 7.6f), concrete, true);
            foundation.AddComponent<PlaceMarker>().PlaceId = visual.Place.Id;
            Prims.Box(root, "展厅地面", new Vector3(show, .01f, depth * .5f), new Vector3(showWidth, .05f, depth), concrete);
            Prims.Box(root, "防滑车间地面", new Vector3(service, .012f, depth * .5f), new Vector3(serviceWidth, .053f, depth), workshopFloor);
            var fittings = new MiniatureDetailMesh();
            var edge = Mats.Lit(ArtDirection.Hex("D7BD77"), .14f);
            var rubber = Mats.Lit(ArtDirection.Hex("353A38"));
            var steel = Mats.Lit(ArtDirection.Hex("839492"), .42f, .21f);

            // 两个翼各有独立开的门和可辨认的工位。中间是展厅通道。
            Part(exterior, "展厅背墙", new Vector3(show, showHeight * .5f, depth - .13f), new Vector3(showWidth, showHeight, .26f), wall);
            Part(exterior, "车间背墙", new Vector3(service, shopHeight * .5f, depth - .13f), new Vector3(serviceWidth, shopHeight, .26f), wall);
            Part(exterior, "展厅玻璃侧墙", new Vector3(-width * .5f + .055f, showHeight * .46f, depth * .5f),
                new Vector3(.11f, showHeight * .78f, depth), glass);
            Part(exterior, "车间侧墙", new Vector3(width * .5f - .12f, shopHeight * .5f, depth * .5f), new Vector3(.24f, shopHeight, depth), wall);
            for (int bay = 0; bay <= 4; bay++)
            {
                float x = Mathf.Lerp(-width * .5f + .10f, divide - .09f, bay / 4f);
                if (Mathf.Abs(x) <= .93f) continue;
                fittings.Box(new Vector3(x, showHeight * .47f, .025f), new Vector3(.13f, showHeight * .94f, .21f), frame);
            }
            const float doorHalf = .86f;
            var displayWidth = width * .5f - doorHalf - .12f;
            Part(exterior, "展厅通透橱窗", new Vector3(-doorHalf - displayWidth * .5f, showHeight * .42f, .052f),
                new Vector3(displayWidth, showHeight * .79f, .08f), glass);
            var windowWidth = divide - doorHalf - .08f;
            Part(exterior, "入口侧窗", new Vector3(doorHalf + windowWidth * .5f, showHeight * .42f, .052f),
                new Vector3(windowWidth, showHeight * .79f, .08f), glass);
            Part(exterior, "入口门楣气窗", new Vector3(0, (showHeight * .815f + 2.45f) * .5f, .049f),
                new Vector3(doorHalf * 2, showHeight * .815f - 2.45f, .08f), glass);
            foreach (int side in new[] { -1, 1 })
            {
                Prims.Box(exterior, "展厅玻璃门", new Vector3(side * doorHalf * .5f, 1.23f, .061f),
                    new Vector3(doorHalf - .055f, 2.36f, .082f), glass);
                fittings.Box(new Vector3(side * doorHalf, showHeight * .47f, .028f), new Vector3(.09f, showHeight * .94f, .22f), frame);
                fittings.Box(new Vector3(side * .055f, 1.25f, .02f), new Vector3(.046f, 2.38f, .13f), frame);
                fittings.Box(new Vector3(side * .16f, 1.07f, -.065f), new Vector3(.035f, .33f, .055f), steel);
            }
            fittings.Box(new Vector3(0, 2.44f, .028f), new Vector3(doorHalf * 2, .12f, .20f), frame);
            fittings.Box(new Vector3(show, .12f, .052f), new Vector3(showWidth, .20f, .16f), trim);
            fittings.Box(new Vector3(show, showHeight - .36f, -.09f), new Vector3(showWidth, .74f, .30f), trim);
            Prims.SignText(exterior, visual.Place.Name, new Vector3(show, showHeight - .36f, -.26f), showWidth - .85f, .60f, ivory);
            fittings.Box(new Vector3(divide, shopHeight * .5f, .07f), new Vector3(.29f, shopHeight, .46f), trim);
            fittings.Box(new Vector3(service, shopHeight - .36f, .05f), new Vector3(serviceWidth, .83f, .45f), trim);
            Prims.SignText(exterior, "改装车间", new Vector3(service, shopHeight - .36f, -.20f), serviceWidth - .75f, .56f, ivory);
            float bayWidth = Mathf.Min(serviceWidth - 1.55f, 5.9f);
            foreach (int side in new[] { -1, 1 })
            {
                float x = service + side * bayWidth * .5f;
                fittings.Box(new Vector3(x, 1.69f, .10f), new Vector3(.17f, 3.35f, .39f), steel);
                fittings.Box(new Vector3(x, .044f, -2.4f), new Vector3(.12f, .017f, 4.4f), edge);
                fittings.Box(new Vector3(service + side * (bayWidth * .5f + .34f), .45f, -.29f), new Vector3(.14f, .90f, .16f), edge);
            }
            fittings.Box(new Vector3(service, shopHeight - .94f, .16f), new Vector3(bayWidth, .28f, .44f), steel);
            var roller = Prims.Box(exterior, "打烊卷帘", new Vector3(service, (shopHeight - .77f) * .5f, .14f),
                new Vector3(bayWidth, shopHeight - .82f, .11f), steel);
            for (int slat = 1; slat < 12; slat++)
                Prims.Box(roller.transform, "卷帘折边", new Vector3(0, -.5f + slat / 12f, -.58f),
                    new Vector3(.99f, .012f, .19f), frame);
            visual.ClosedOnly.Add(roller);
            roller.SetActive(false);
            var openLamp = Prims.Box(exterior, "车间营业灯", new Vector3(divide + .39f, 2.55f, -.23f),
                new Vector3(.19f, .13f, .06f), Mats.Unlit(UiGreen));
            visual.OpenOnly.Add(openLamp);
            fittings.Build(exterior, "车行立面框架与门头");
            // 入口标线和实车留在剖面里，卷门、整片玻璃和屋盖只在街景时显示。
            var apron = new MiniatureDetailMesh();
            apron.Box(new Vector3(service, .034f, -.48f), new Vector3(bayWidth, .024f, .16f), steel);
            apron.Box(new Vector3(0, .043f, -.29f), new Vector3(1.7f, .024f, .55f), trim);
            apron.Box(new Vector3(divide, .051f, depth * .51f), new Vector3(.10f, .018f, depth * .92f), edge);
            if (tier == 3)
            {
                // The inlet site sits on a service deck. Keep both front approaches clear.
                foreach (int side in new[] { -1, 1 })
                {
                    float x = side * (width * .5f + .82f);
                    for (int pylon = 0; pylon < 4; pylon++)
                    {
                        float z = Mathf.Lerp(-5.45f, depth + .48f, pylon / 3f);
                        apron.Box(new Vector3(x, -.48f, z), new Vector3(.53f, .89f, .64f), frame);
                        apron.Box(new Vector3(x, .37f, z), new Vector3(.099f, .72f, .11f), steel);
                    }
                    apron.Box(new Vector3(x, .72f, (depth - 5.45f + .48f) * .5f), new Vector3(.09f, .09f, depth + 5.93f), steel);
                }
            }
            apron.Build(root, "车辆进出线与人行入口");
            DealerRoof(exterior, tier, width, depth, show, showWidth, showHeight, service, serviceWidth, shopHeight, trim, frame, lamp);

            var room = new MiniatureDetailMesh();
            room.Box(new Vector3(0, 1.20f, depth - .14f), new Vector3(width, 2.4f, .28f), wall);
            room.Box(new Vector3(-width * .5f + .12f, .74f, depth * .5f), new Vector3(.24f, 1.48f, depth), wall);
            room.Box(new Vector3(width * .5f - .12f, .74f, depth * .5f), new Vector3(.24f, 1.48f, depth), wall);
            room.Box(new Vector3(divide, .85f, depth * .76f), new Vector3(.16f, 1.7f, depth * .48f), trim);
            room.Build(interior, "展厅与整备区矮墙剖面");
            var contents = new MiniatureDetailMesh();
            float frontCarX = show - showWidth * .18f;
            float backCarX = show + showWidth * .19f;
            float frontCarZ = depth * .29f;
            float backCarZ = depth * .65f;
            contents.Box(new Vector3(frontCarX, .095f, frontCarZ), new Vector3(3.4f, .14f, 5.0f), wall, Quaternion.Euler(0, -8, 0));
            contents.Box(new Vector3(backCarX, .095f, backCarZ), new Vector3(3.4f, .14f, 5.05f), wall);
            string showroomCar = tier switch { 0 => "c_city", 1 => "c_redr", 2 => "c_su7", _ => "c_fa" };
            var paint = ArtDirection.Hex(tier switch { 0 => "6E8790", 1 => "943F30", 2 => "6F8D7F", _ => "AD4C3A" });
            Car("展厅轿车", showroomCar, paint, new Vector3(frontCarX, .17f, frontCarZ), 168);
            Car("展厅货车", tier < 2 ? "v_basic" : "v_cargo", ArtDirection.Hex(tier == 0 ? "D1C2A5" : "C5CBC4"),
                new Vector3(backCarX, .17f, backCarZ), 180);
            contents.Box(new Vector3(show - showWidth * .21f, .54f, depth - .78f), new Vector3(2.75f, 1.04f, .77f), trim);
            contents.Box(new Vector3(show - showWidth * .21f, 1.09f, depth - .78f), new Vector3(2.87f, .11f, .84f), concrete);
            contents.Box(new Vector3(show - showWidth * .28f, 1.28f, depth - .7f), new Vector3(.50f, .32f, .085f), frame);
            contents.Box(new Vector3(show - showWidth * .19f, .29f, depth - 1.5f), new Vector3(.49f, .34f, .48f), rubber);
            contents.Box(new Vector3(show - showWidth * .19f, .58f, depth - 1.65f), new Vector3(.46f, .34f, .09f), trim);

            float liftZ = depth * .51f;
            foreach (int side in new[] { -1, 1 })
            {
                contents.Box(new Vector3(service + side * 1.73f, 1.30f, liftZ), new Vector3(.23f, 2.56f, .30f), trim);
                contents.Box(new Vector3(service + side * 1.73f, .082f, liftZ), new Vector3(.49f, .10f, .56f), steel);
                contents.Box(new Vector3(service + side * 1.10f, .89f, liftZ - .60f), new Vector3(1.60f, .13f, .27f), steel, Quaternion.Euler(0, side * 24, 0));
                contents.Box(new Vector3(service + side * 1.10f, .89f, liftZ + .60f), new Vector3(1.60f, .13f, .27f), steel, Quaternion.Euler(0, -side * 24, 0));
            }
            Car("举升机上的整备车", tier == 0 ? "c_k27" : tier == 1 ? "c_68" : tier == 2 ? "c_718" : "c_921",
                ArtDirection.Hex(tier >= 2 ? "65737F" : "9F8069"), new Vector3(service, .79f, liftZ), 180);
            var toolRed = Mats.Lit(ArtDirection.Hex(tier == 3 ? "577881" : "90554B"), .29f);
            contents.Box(new Vector3(service - .55f, .46f, depth - .76f), new Vector3(3.0f, .88f, .75f), toolRed);
            contents.Box(new Vector3(service - .55f, .96f, depth - .76f), new Vector3(3.08f, .13f, .85f), steel);
            contents.Box(new Vector3(service - .55f, 1.46f, depth - .38f), new Vector3(2.85f, .84f, .14f), frame);
            for (int i = 0; i < 5; i++)
                contents.Box(new Vector3(service - 1.67f + .34f * i, 1.46f, depth - .46f), new Vector3(.079f, .35f + .045f * (i % 3), .045f),
                    steel, Quaternion.Euler(0, 0, i % 2 == 0 ? 21 : -12));
            for (int i = 0; i < 3; i++)
                Prims.Shape(PrimitiveType.Cylinder, root, "备胎", new Vector3(width * .5f - .65f, .13f + .19f * i, depth - .93f),
                    new Vector3(.75f, .10f, .75f), rubber);
            contents.Box(new Vector3(service + 2.37f, .46f, depth * .27f), new Vector3(.61f, .83f, .44f), toolRed);
            contents.Box(new Vector3(service, .055f, liftZ - 2.8f), new Vector3(4.1f, .019f, .36f), rubber);
            for (int stripe = -4; stripe <= 4; stripe++)
                contents.Box(new Vector3(service + stripe * .44f, .068f, liftZ - 2.8f), new Vector3(.17f, .012f, .36f),
                    edge, Quaternion.Euler(0, 24, 0));
            for (int i = 0; i < 3; i++)
                contents.Box(new Vector3(service + 2.37f, .38f + .15f * i, depth * .27f - .24f), new Vector3(.39f, .027f, .063f), steel);
            contents.Build(root, "展台、接待台、举升机与维修工具");

            visual.Exterior = exterior.gameObject;
            visual.VenueInterior = interior.gameObject;
            visual.LabelPos = root.TransformPoint(new Vector3(0, showHeight + (tier == 0 ? 1.7f : 1.2f), depth * .22f));
            interior.gameObject.SetActive(false);
            _venueVisuals.Add(visual);

            void Part(Transform parent, string label, Vector3 at, Vector3 size, Material finish) =>
                Prims.Box(parent, label, at, size, finish, true).AddComponent<PlaceMarker>().PlaceId = visual.Place.Id;

            void Car(string label, string model, Color color, Vector3 at, float yaw)
            {
                var vehicle = VehiclePropArt.Car(root, model, color);
                vehicle.name = label;
                vehicle.localPosition = at;
                vehicle.localRotation = Quaternion.Euler(0, yaw, 0);
            }
        }

        private static void DealerRoof(Transform root, int tier, float width, float depth, float show, float showWidth,
            float showHeight, float service, float serviceWidth, float shopHeight, Material trim, Material frame, Material lamp)
        {
            var details = new MiniatureDetailMesh();
            var showroom = new Vector3(show, showHeight + .09f, depth * .5f);
            var repair = new Vector3(service, shopHeight + .03f, depth * .5f - .32f);
            var lightRoof = Mats.Lit(ArtDirection.Hex("E1E7DC"), .24f, .16f);
            if (tier == 0)
            {
                CityArchitecture.Roof(root, showroom, showWidth + .70f, depth + .66f, 1.13f, ArtDirection.Hex("766955"));
                Prims.Box(root, "旧塔车间浅檐", repair, new Vector3(serviceWidth + .36f, .21f, depth + 1.35f),
                    IndustrialMaterials.Surface("metal", ArtDirection.Hex("607471"), new Vector2(2, 3)));
                details.Box(new Vector3(service, shopHeight + .35f, depth * .75f), new Vector3(1.09f, .52f, .74f), frame);
            }
            else if (tier == 1)
            {
                Prims.Box(root, "桥东阶梯檐", showroom, new Vector3(showWidth + .56f, .37f, depth + .64f), lightRoof);
                details.Box(showroom + new Vector3(0, .33f, depth * .07f), new Vector3(showWidth * .73f, .43f, depth * .67f), trim);
                Prims.Box(root, "桥东车间入口挑檐", repair, new Vector3(serviceWidth + .56f, .22f, depth + 1.5f), trim);
            }
            else if (tier == 2)
            {
                GardenStructures.Plate(root, "林荫里展厅薄檐", showroom, new Vector3(showWidth + .60f, .28f, depth + .80f), lightRoof);
                GardenStructures.Plate(root, "林荫里整备车棚", repair, new Vector3(serviceWidth + .52f, .23f, depth + 1.19f), lightRoof);
                var slats = Mats.Lit(ArtDirection.Hex("8C8168"), .16f);
                for (int i = 0; i < 13; i++)
                    details.Box(new Vector3(show - showWidth * .46f + i * showWidth * .92f / 12, showHeight - .15f, -.78f),
                        new Vector3(.115f, .21f, 1.56f), slats);
            }
            else
            {
                GardenStructures.Plate(root, "云庭悬浮展厅屋盖", showroom, new Vector3(showWidth + 1.02f, .39f, depth + .69f), lightRoof, true);
                GardenStructures.Plate(root, "云庭前挑整备棚", repair, new Vector3(serviceWidth + .80f, .27f, depth + 2.05f), lightRoof, true);
                GardenStructures.SolarFins(details, showroom + new Vector3(0, .22f, 1.2f), showWidth * .73f, depth * .56f, 5);
                details.Box(new Vector3(service, shopHeight - .195f, -.59f), new Vector3(serviceWidth * .80f, .041f, .063f), lamp);
            }
            for (int i = 0; i < 3; i++)
                details.Box(new Vector3(-width * .45f + showWidth * (i + .5f) / 3, showHeight - .22f, depth * .41f),
                    new Vector3(1.32f, .052f, .16f), lamp);
            details.Build(root, "分区屋盖设备及灯具");
        }
    }
}
