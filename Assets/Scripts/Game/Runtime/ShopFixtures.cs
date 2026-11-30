using System.Collections.Generic;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    /// <summary>一个货架上摆的同类配件。库存多少决定亮出几件。</summary>
    internal sealed class ShelfDisplay
    {
        public PartCategory Category;

        /// <summary>摆的是杂货（烟酒饮料之类），不对应哪类配件。</summary>
        public bool Goods;
        public bool IsDisplay;
        public int MaxItems=int.MaxValue;

        /// <summary>货架还没设置摆什么：空架子。</summary>
        public bool Unset;

        /// <summary>设置的货类（ShelfKinds 的 id），没设置是 null。</summary>
        public string KindId;

        /// <summary>这个货架在店面布局里的下标。</summary>
        public int LayoutIndex;

        public readonly List<SceneProductArt> Items = new List<SceneProductArt>();
        public Vector3 Pos;

        /// <summary>整个货架一件货都没有时亮起的红色“缺货”条。</summary>
        public GameObject EmptyMark;
    }

    /// <summary>店内陈设：分品类的货架（显卡、CPU、内存、硬盘、主板、机箱电源）和整机展示台。全是积木拼的低模。</summary>
    internal static partial class ShopFixtures
    {
        public const int Columns = 4;
        public const int Rows = 3;
        internal const string PhoneStoreStock = "phone_store_stock";
        private static readonly float[] BoardCenters = { 0.03f, 0.63f, 1.23f, 1.81f };

        public static Color CategoryColor(PartCategory c)
        {
            switch (c)
            {
                case PartCategory.Gpu: return ArtDirection.Clay;
                case PartCategory.Cpu: return ArtDirection.Blue;
                case PartCategory.Memory: return ArtDirection.Sage;
                case PartCategory.Storage: return ArtDirection.Brass;
                case PartCategory.Motherboard: return ArtDirection.Hex("958593");
                default: return ArtDirection.Hex("63988F");
            }
        }

        /// <summary>
        /// 货架。局部坐标：x 为宽（1.4 m），z 朝店内为负，靠墙的一面在 +z。
        /// 三层按实际在架型号陈列。
        /// </summary>
        public static ShelfDisplay BuildShelf(Transform parent, Vector3 pos, float yawDeg, PartCategory cat, int district = 0)
        {
            var root = new GameObject("Shelf_" + cat).transform;
            root.SetParent(parent, false);
            root.localPosition = pos;
            root.localRotation = Quaternion.Euler(0, yawDeg, 0);

            BuildShelfFrame(root, district);
            Color cc = CategoryColor(cat);
            Prims.Box(root, "Sign", new Vector3(0, 1.93f, -0.1f), new Vector3(1.0f, 0.14f, 0.04f), Mats.Lit(cc));

            Prims.SignText(root, PartCatalog.CategoryName(cat), new Vector3(0, 1.93f, -0.125f), 0.9f, 0.13f, ArtDirection.Cream);
            var display = new ShelfDisplay { Category = cat, Pos = pos };
            for (int row = 0; row < Rows; row++)
                for (int col = 0; col < 3; col++)
                {
                    var sample = PartCatalog.Find(cat, (row + col) % PartCatalog.TierCount);
                    display.Items.Add(SceneProductArt.Slot(root, new Vector3((col - 1) * .43f, BoardCenters[row] + .021f, -.004f),
                        PartDisplaySize(cat), sample.Id));
                }
            display.EmptyMark = Prims.Box(root, "EmptyMark", new Vector3(0, 0.98f, -0.2f), new Vector3(1.1f, 0.2f, 0.02f), Mats.Glow(new Color(0.8f, 0.15f, 0.1f), new Color(3f, 0.4f, 0.25f), false));
            display.EmptyMark.SetActive(false);
            return display;
        }

        private static Vector3 PartDisplaySize(PartCategory cat) => cat switch
        {
            PartCategory.Cpu => new Vector3(.16f,.17f,.10f),
            PartCategory.Memory => new Vector3(.27f,.14f,.09f),
            PartCategory.Storage => new Vector3(.25f,.15f,.10f),
            PartCategory.PowerCase => new Vector3(.27f,.48f,.32f),
            _ => new Vector3(.37f,.34f,.23f)
        };

        public static ShelfDisplay BuildGoodsShelf(Transform parent, string kindId, int district = 0)
        {
            var root = new GameObject("Shelf_" + kindId).transform;
            root.SetParent(parent, false);

            BuildShelfFrame(root, district);
            var kind = Core.Inventory.ShelfKinds.Get(kindId);
            Color cc = GoodsColor(kindId);
            Prims.Box(root, "Sign", new Vector3(0, 1.93f, -0.1f), new Vector3(1.0f, 0.14f, 0.04f), Mats.Lit(cc));
            Prims.SignText(root,Core.Inventory.ShelfKinds.NameOf(kindId),new Vector3(0,1.93f,-.125f),.94f,.12f,ArtDirection.Cream);

            var display = new ShelfDisplay { Goods = true, Category = PartCategory.Gpu, KindId = kindId };
            const int perRow = 3;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < perRow; c++)
                {
                    float x = (c - 1) * .43f;
                    string sample = SampleGoods(kind, r * perRow + c);
                    display.Items.Add(SceneProductArt.Slot(root, new Vector3(x, BoardCenters[r] + .021f, -.004f),
                        new Vector3(.38f,.45f,.32f),sample));
                }
            display.EmptyMark = Prims.Box(root, "EmptyMark", new Vector3(0, 0.98f, -0.2f), new Vector3(1.1f, 0.2f, 0.02f), Mats.Glow(new Color(0.8f, 0.15f, 0.1f), new Color(3f, 0.4f, 0.25f), false));
            display.EmptyMark.SetActive(false);
            return display;
        }

        private static string SampleGoods(Core.Inventory.ShelfKind kind, int index) =>
            kind.GiftIds.Count > 0 ? kind.GiftIds[index % kind.GiftIds.Count] : "used:" + index % 8;

        public static Color GoodsColor(string kindId)
        {
            switch (kindId)
            {
                case "smoke": return new Color(0.9f, 0.3f, 0.3f);
                case "liquor": return new Color(0.3f, 0.75f, 0.45f);
                case "drink": return new Color(0.35f, 0.7f, 0.95f);
                case "flowers": return new Color(0.9f, 0.45f, 0.65f);
                case "produce": return new Color(0.4f, 0.7f, 0.35f);
                case "meals": return new Color(0.9f, 0.65f, 0.3f);
                case "snack": return new Color(0.95f, 0.65f, 0.25f);
                case "model_harbor": return new Color(.35f, .7f, .75f);
                case "model_rainbot": return new Color(.6f, .65f, .8f);
                case "model_garden": return new Color(.5f, .75f, .45f);
                case "model_starlight": return new Color(.9f, .7f, .35f);
                default: return new Color(0.95f, 0.8f, 0.3f);
            }
        }

        /// <summary>还没设置摆什么的货架：光架子，招牌是灰的。</summary>
        public static ShelfDisplay BuildEmptyShelf(Transform parent, int district = 0)
        {
            var root = new GameObject("Shelf_Unset").transform;
            root.SetParent(parent, false);
            BuildShelfFrame(root, district);
            Prims.Box(root, "Sign", new Vector3(0, 1.93f, -0.1f), new Vector3(1.0f, 0.14f, 0.04f), Mats.Lit(new Color(0.45f, 0.45f, 0.48f)));
            return new ShelfDisplay { Unset = true, Category = PartCategory.Gpu };
        }

        /// <summary>按设置的货类造货架：没设置是空架子，配件类摆那类配件，杂货类摆对应的杂货。</summary>
        public static ShelfDisplay BuildShelfFor(Transform parent, string kindId, int district = 0)
        {
            Core.Inventory.ShelfKind k = Core.Inventory.ShelfKinds.Get(kindId);
            if (k == null) return BuildEmptyShelf(parent, district);
            if (k.IsGoods) return BuildGoodsShelf(parent, k.Id, district);
            ShelfDisplay d = BuildShelf(parent, Vector3.zero, 0f, k.Category, district);
            d.KindId = k.Id;
            return d;
        }

        /// <summary>展示台上的一个机位：一套整机（显示器 + 主机 + 键盘），屏幕颜色表示档次。</summary>
        public sealed class PcSlot
        {
            public GameObject Root;
            public Renderer Screen;
            public SceneProductArt Tower;
        }

        private static Material[] _tierScreens;

        /// <summary>入门 / 中端 / 高端整机的屏幕颜色（蓝 / 青 / 紫）。</summary>
        public static readonly Color[] TierColors = { new Color(0.3f, 1.0f, 1.8f), new Color(0.3f, 1.6f, 1.2f), new Color(1.3f, 0.4f, 1.8f) };

        public static void SetSlotTier(PcSlot slot, int tier)
        {
            if (_tierScreens == null)
            {
                _tierScreens = new Material[3];
                for (int i = 0; i < 3; i++)
                {
                    _tierScreens[i] = Mats.Glow(TierColors[i] * 0.2f, TierColors[i], false);
                }
            }
            tier = Mathf.Clamp(tier, 0, 2);
            slot.Screen.sharedMaterial = _tierScreens[tier];
            slot.Tower.Show(PartCatalog.Find(PartCategory.PowerCase,tier).Id);
        }

        private static Transform BuildDisplayDesk(Transform parent, Vector3 pos, int district, string name, string caption)
        {
            var root = PropForms.Group(parent, name, pos);

            Material table = district == 3 ? PropForms.Pigment("B5B3AB") : FixtureWood(district);
            Material edge = FixtureEdge(district);
            if (district == 0)
            {
                PropForms.Box(root,"DisplayFront",0,.42f,-.436f,2.31f,.71f,.039f,table);
                PropForms.Box(root, "DisplayMat", 0,.012f,0,2.74f,.021f,1.16f,PropForms.Pigment("626F59"));
                foreach (int side in new[] {-1,1})
                    PropForms.Box(root, "DisplaySide", side*1.127f,.405f,0,.101f,.75f,.89f,table);
                PropForms.Box(root, "DisplayApron", 0,.667f,0,2.29f,.258f,.86f,table);
            }
            else
            {
                PropForms.Box(root, "DisplayCase", 0,.435f,0,2.4f,.73f,.88f,table);
                PropForms.Box(root, "RecessedKick", 0,.07f,0,2.27f,.14f,.78f,edge);
                PropForms.Box(root, "InsetFace", 0,.469f,-.45f,2.28f,.563f,.023f,table);
            }
            PropForms.Box(root, "DisplayTop", 0,.8f,0,2.44f,.06f,.94f,FixtureTop(district));
            if (district == 3)
                PropForms.Box(root, "DisplayWarmLight", 0,.757f,-.45f,2.29f,.019f,.014f,FixtureLight());
            else if (district == 0)
            {
                PropForms.Box(root, "DisplaySign", 0,.691f,-.442f,.9f,.109f,.021f,PropForms.Ink);
                Prims.SignText(root, caption, new Vector3(0,.693f,-.457f),.78f,.078f,ArtDirection.Cream);
            }
            return root;
        }

        /// <summary>整机展示台：两个机位，没摆机器时隐藏。</summary>
        public static List<PcSlot> BuildPcDesk(Transform parent, Vector3 pos, int district = 0)
        {
            var root = BuildDisplayDesk(parent, pos, district, "PcDesk", "商 品 展 示");
            Material edge = FixtureEdge(district);
            var slots = new List<PcSlot>();
            for (int i = 0; i < 2; i++)
            {
                float cx = i == 0 ? -0.6f : 0.6f;
                var g = new GameObject("PcSlot" + i).transform;
                g.SetParent(root, false);
                Prims.Box(g, "Stand", new Vector3(cx - 0.1f, 0.88f, 0.12f), new Vector3(0.08f, 0.14f, 0.08f), Mats.Lit(new Color(0.12f, 0.12f, 0.14f)));
                PropForms.Box(g, "ScreenHousing", cx - .1f, 1.12f, .12f, .62f, .38f, district == 3 ? .019f : .043f,
                    district == 3 ? PropForms.Pigment("A7C9CB") : edge);
                GameObject screen = PropForms.Box(g, "Screen", cx - .1f, 1.126f, .095f, .576f, .338f, .009f, Mats.Lit(Color.black));
                Prims.Box(g, "Keyboard", new Vector3(cx - 0.1f, 0.82f, -0.2f), new Vector3(0.4f, 0.02f, 0.13f), Mats.Lit(new Color(0.85f, 0.85f, 0.88f)));
                WorkbenchDetail.Keyboard(g,new Vector3(cx-.10f,.838f,-.20f),.38f,.115f);
                Prims.Shape(PrimitiveType.Sphere,g,"Mouse",new Vector3(cx+.165f,.851f,-.201f),new Vector3(.065f,.039f,.095f),PropForms.Ink);
                var tower = SceneProductArt.Slot(g,new Vector3(cx+.32f,.83f,.09f),new Vector3(.25f,.50f,.36f),"psu0");
                Prims.Box(g, "Tag", new Vector3(cx, 0.84f, -0.42f), new Vector3(0.4f, 0.05f, 0.02f), Mats.Lit(ArtDirection.Cream));
                var slot = new PcSlot { Root = g.gameObject, Screen = screen.GetComponent<Renderer>(), Tower = tower };
                SetSlotTier(slot, 0);
                slots.Add(slot);
            }
            return slots;
        }

        private static void BuildPhoneDesk(Transform parent, int district)
        {
            var root = BuildDisplayDesk(parent, Vector3.zero, district, "PhoneDesk", "手 机 体 验");
            Material stand = FixtureEdge(district);
            Material screen = Mats.Lit(ArtDirection.Hex("547581"), .43f);
            var finishes = new[] { "363B3F", "CBC0A7", "50685F" };
            for (int i = 0; i < finishes.Length; i++)
            {
                float x = (i - 1) * .63f;
                PropForms.Box(root, "PhoneCradle", x, .855f, 0, .24f, .05f, .25f, stand);
                var handset = PropForms.Group(root, "DisplayPhone", new Vector3(x, .946f, 0));
                handset.localRotation = Quaternion.Euler(54f, 0, 0);
                PropForms.Box(handset, "PhoneBody", 0, 0, 0, .195f, .354f, .03f, PropForms.Pigment(finishes[i]));
                PropForms.Box(handset, "PhoneBezel", 0, 0, -.016f, .18f, .336f, .007f, PropForms.Ink);
                PropForms.Box(handset, "PhoneScreen", 0, -.008f, -.021f, .161f, .301f, .004f, screen);
                PropForms.Box(handset, "Earpiece", 0, .151f, -.021f, .037f, .005f, .004f, stand);
            }
        }

        private static ShelfDisplay BuildPhoneShelf(Transform root, int district)
        {
            BuildShelfFrame(root, district);
            PropForms.Box(root, "PhoneShelfSign", 0, 1.93f, -.1f, 1f, .14f, .04f, FixtureEdge(district));
            Prims.SignText(root, "智 能 手 机", new Vector3(0, 1.93f, -.125f), .9f, .12f, ArtDirection.Cream);
            Material box = PropForms.Pigment("C7BCA4");
            Material label = PropForms.Pigment("717F79");
            for (int row = 0; row < Rows; row++)
                for (int i = 0; i < Columns; i++)
                {
                    float x = (i - 1.5f) * .29f, y = BoardCenters[row] + .115f;
                    PropForms.Box(root, "PhoneBox", x, y, 0, .21f, .19f, .25f, box);
                    PropForms.Box(root, "PhoneBoxLabel", x, y, -.127f, .077f, .11f, .004f, label);
                }
            return new ShelfDisplay { Goods = true, KindId = PhoneStoreStock };
        }

        /// <summary>
        /// 一件店面设施的模型（货架 / 收银台 / 展示桌 / 装机操作台），局部坐标：原点在占地中心的地面上，正面朝 -z，
        /// 摆放时由 <see cref="FurnitureVisuals.Place"/> 按 Rot 转。要拿到的东西（货架陈列、机位、发光屏幕）挂在 <see cref="FixtureHandle"/> 上。
        /// </summary>
        public static void BuildFixture(Transform root, FurnitureDef def, bool collider, string kindId = null, int district = 0)
        {
            var h = root.gameObject.AddComponent<FixtureHandle>();
            h.Kind = def.Fixture;
            float w = (float)def.Width, d = (float)def.Depth;
            float pickH = 1.2f;
            switch (def.Fixture)
            {
                case FixtureKind.Shelf:
                    h.Shelf = kindId == PhoneStoreStock ? BuildPhoneShelf(root, district) : BuildShelfFor(root, kindId, district);
                    if (def.ShelfKg > Core.Inventory.ShelfKinds.CapacityKg)
                    {
                        // 加固架用蓝钢，重型用深灰钢，两侧额外增加螺栓和加强柱。
                        Color tier = ArtDirection.Hex(def.Id == Core.Home.FurnitureCatalog.RackHeavy ? "444B4F" : "496D8B");
                        Prims.Box(root, "TierPostL", new Vector3(-0.74f, 0.93f, 0f), new Vector3(0.09f, 1.86f, 0.42f), Mats.Lit(tier, 0.29f));
                        Prims.Box(root, "TierPostR", new Vector3(0.74f, 0.93f, 0f), new Vector3(0.09f, 1.86f, 0.42f), Mats.Lit(tier, 0.29f));
                        foreach (float side in new[] { -.74f, .74f })
                            foreach (float height in new[] { .1f, .62f, 1.22f, 1.82f })
                                PropForms.Box(root, "FrameBolt", side, height, -.214f, .024f, .024f, .012f, PropForms.Pigment("9C9990"));
                    }
                    pickH = 2.0f;
                    break;
                case FixtureKind.Counter:
                    BuildCounter(root, w, d, district);
                    break;
                case FixtureKind.Display:
                    if (kindId == PhoneStoreStock)
                    {
                        BuildPhoneDesk(root, district);
                        pickH = 1.5f;
                        break;
                    }
                    h.Slots.AddRange(BuildPcDesk(root, Vector3.zero, district));
                    var displayKind=Core.Inventory.ShelfKinds.Get(kindId);
                    if(displayKind!=null)
                    {
                        foreach(var slot in h.Slots)slot.Root.SetActive(false);
                        h.Slots.Clear();
                        h.Shelf=new ShelfDisplay {KindId=kindId,Goods=displayKind.IsGoods,Category=displayKind.Category,
                            IsDisplay=true,MaxItems=6};
                        for(int i=0;i<6;i++)
                        {
                            var at=new Vector3((i%3-1)*.65f,.83f,(i/3-.5f)*.38f);
                            if(displayKind.IsGoods)
                            {
                                h.Shelf.Items.Add(SceneProductArt.Slot(root,at,new Vector3(.47f,.49f,.32f),SampleGoods(displayKind,i)));
                            }
                            else h.Shelf.Items.Add(SceneProductArt.Slot(root,at,PartDisplaySize(displayKind.Category),
                                PartCatalog.Find(displayKind.Category,i%PartCatalog.TierCount).Id));
                        }
                    }
                    pickH = 1.5f;
                    break;
                default: // 装机操作台：有装机单时屏幕亮着
                    BuildWorkBench(root, h, w, d, district);
                    break;
            }
            if (collider)
            {
                // 摆放模式里点它就能拾起：整个占地一个盒子碰撞体
                var pick = new GameObject("Pick");
                pick.transform.SetParent(root, false);
                var bc = pick.AddComponent<BoxCollider>();
                bc.center = new Vector3(0, pickH / 2f, 0);
                bc.size = new Vector3(w, pickH, d);
            }
        }
    }

    /// <summary>挂在店面设施模型上，把里面要用到的东西（货架陈列、展示机位、发光屏）交给店内场景。</summary>
    internal sealed class FixtureHandle : MonoBehaviour
    {
        public FixtureKind Kind;
        public ShelfDisplay Shelf;
        public readonly List<ShopFixtures.PcSlot> Slots = new List<ShopFixtures.PcSlot>();
        public readonly List<GameObject> Glow = new List<GameObject>();
    }
}
