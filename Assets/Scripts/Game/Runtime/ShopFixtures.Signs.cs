using PCShopSell.Core.Catalog;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    /// <summary>
    /// 货架 / 展示台的招牌：不写字，用该品类的代表商品当图标，放在奶油色圆牌上。
    /// 图标就是货架上摆的同一套 <c>SceneProps</c> 小模型，所以画风天然一致；
    /// 分档的品类（服装 / 宠物用品）在圆牌旁用 1–4 颗小圆点表示档次。
    /// </summary>
    internal static partial class ShopFixtures
    {
        private const float SignY = 2.03f;
        private const float SignZ = -.13f;

        private static void ShelfIconSign(Transform root, string sampleId, Color plate, int pips, float roll = 0f)
        {
            SignPlate(root, plate);
            var icon = SceneProductArt.Slot(root, new Vector3(0, SignY, SignZ - .018f), new Vector3(.25f, .20f, .10f), sampleId);
            var mesh = icon.GetComponent<MeshFilter>().sharedMesh;
            if (mesh != null)
            {
                // 内存条 / 固态硬盘是细长条，斜放 30° 更像图标也更填满圆牌。
                Quaternion turn = Quaternion.Euler(0, 0, roll);
                icon.transform.localRotation = turn;
                // 模型原点在底部或中心都有，按包围盒把它居中到圆牌上。
                Vector3 c = turn * Vector3.Scale(mesh.bounds.center, icon.transform.localScale);
                icon.transform.localPosition = new Vector3(-c.x, SignY - c.y, SignZ - .03f - c.z);
            }

            for (int i = 0; i < pips; i++) PipAt(root, i);
        }

        private static void PipAt(Transform root, int index) =>
            Prims.Shape(PrimitiveType.Sphere, root, "TierPip", new Vector3(.255f + index * .066f, 1.93f, SignZ), new Vector3(.046f, .046f, .02f), Mats.Lit(ArtDirection.Cream));

        private static int TierPips(string kindId)
        {
            if (kindId.StartsWith("clothing_")) return kindId[kindId.Length - 1] - '0' + 1;
            if (kindId == "pet_supplies") return 1;
            if (kindId == "pet_supplies_mid") return 2;
            if (kindId == "pet_supplies_high") return 3;
            return 0;
        }

        /// <summary>奶油色圆牌，外圈是品类色。</summary>
        private static Material SignPlate(Transform root, Color plate)
        {
            Material cream = Mats.Lit(ArtDirection.Cream);
            var ring = Prims.Shape(PrimitiveType.Cylinder, root, "SignRing", new Vector3(0, SignY, SignZ + .008f), new Vector3(.345f, .010f, .345f), Mats.Lit(plate));
            ring.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var disc = Prims.Shape(PrimitiveType.Cylinder, root, "SignDisc", new Vector3(0, SignY, SignZ), new Vector3(.30f, .012f, .30f), cream);
            disc.transform.localRotation = Quaternion.Euler(90, 0, 0);
            return cream;
        }

        /// <summary>服装的图标：一件 T 恤。服装的模型是叠好的衣服，在小圆牌上看不出是什么。颜色按档次区分。</summary>
        private static void ShirtGlyph(Transform root, Color plate, int tier)
        {
            SignPlate(root, plate);
            Color[] tints = { ArtDirection.Hex("5E8F8A"), ArtDirection.Hex("9A6B4A"), ArtDirection.Hex("35507A"), ArtDirection.Hex("8F8A80") };
            Material cloth = Mats.Lit(tints[Mathf.Clamp(tier, 0, 3)]);
            float z = SignZ - .02f;
            PropForms.Box(root, "GlyphShirtBody", 0, SignY - .02f, z, .13f, .15f, .018f, cloth);
            foreach (int side in new[] { -1, 1 })
            {
                var sleeve = Prims.Box(root, "GlyphShirtSleeve", new Vector3(side * .085f, SignY + .035f, z), new Vector3(.09f, .05f, .018f), cloth);
                sleeve.transform.localRotation = Quaternion.Euler(0, 0, -side * 28f);
            }
            Prims.Shape(PrimitiveType.Sphere, root, "GlyphShirtNeck", new Vector3(0, SignY + .062f, z - .006f), new Vector3(.05f, .036f, .014f), Mats.Lit(ArtDirection.Cream));
        }

        private static void GoodsShelfIcon(Transform root, string kindId, Color plate)
        {
            if (kindId.StartsWith("clothing_")) { ShirtGlyph(root, plate, kindId[kindId.Length - 1] - '0'); for (int i = 0; i < TierPips(kindId); i++) PipAt(root, i); return; }
            var kind = Core.Inventory.ShelfKinds.Get(kindId);
            ShelfIconSign(root, kind == null ? "used:0" : SampleGoods(kind, 0), plate, TierPips(kindId), kindId == "smoke" || kindId == "snack" ? 22f : 0f);
        }

        private static void PartShelfIcon(Transform root, PartCategory cat, Color plate) =>
            ShelfIconSign(root, PartCatalog.Find(cat, 1).Id, plate, 0, cat == PartCategory.Memory || cat == PartCategory.Storage ? 30f : 0f);

        /// <summary>手机货架：奶油圆牌上画一部立着的手机。</summary>
        private static void PhoneShelfIcon(Transform root, Color plate)
        {
            SignPlate(root, plate);
            PhoneGlyph(root, new Vector3(0, SignY, SignZ - .02f), .2f);
        }

        /// <summary>一部手机的图形：深色机身、浅色屏幕、一个小听筒。尺寸按高度 <paramref name="height"/>。</summary>
        private static void PhoneGlyph(Transform root, Vector3 at, float height)
        {
            float w = height * .56f;
            PropForms.Box(root, "GlyphPhone", at.x, at.y, at.z, w, height, .018f, PropForms.Ink);
            PropForms.Box(root, "GlyphPhoneScreen", at.x, at.y - height * .02f, at.z - .011f, w * .82f, height * .8f, .006f, PropForms.Pigment("8FB2B8"));
        }

        /// <summary>一台显示器的图形：深色边框、浅色屏幕、底座。</summary>
        private static void MonitorGlyph(Transform root, Vector3 at, float height)
        {
            float w = height * 1.45f;
            PropForms.Box(root, "GlyphMonitor", at.x, at.y + height * .12f, at.z, w, height * .74f, .018f, PropForms.Ink);
            PropForms.Box(root, "GlyphMonitorScreen", at.x, at.y + height * .13f, at.z - .011f, w * .88f, height * .6f, .006f, PropForms.Pigment("8FB2B8"));
            PropForms.Box(root, "GlyphMonitorNeck", at.x, at.y - height * .3f, at.z, w * .1f, height * .2f, .018f, PropForms.Ink);
            PropForms.Box(root, "GlyphMonitorFoot", at.x, at.y - height * .42f, at.z, w * .45f, height * .06f, .018f, PropForms.Ink);
        }

        /// <summary>展示台正面的小招牌：原来写的是「商品展示 / 手机体验」，现在换成奶油色底上的图形。</summary>
        private static void DeskSignGlyph(Transform root, bool phone)
        {
            const float y = .691f, z = -.462f;
            PropForms.Box(root, "GlyphPlate", 0, y, z + .008f, .17f, .094f, .006f, PropForms.Cream);
            if (phone) PhoneGlyph(root, new Vector3(0, y, z - .004f), .082f);
            else MonitorGlyph(root, new Vector3(0, y, z - .004f), .082f);
        }
    }
}
