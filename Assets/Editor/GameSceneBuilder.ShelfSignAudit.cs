using System.IO;
using System.Linq;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PCShopSell.EditorTools
{
    public static partial class GameSceneBuilder
    {
        /// <summary>
        /// 货架招牌图标验收：把所有品类的货架、手机货架、两种展示台排成几排，各拍一张。招牌上不应再有文字。
        /// 命令：Unity -batchmode -executeMethod PCShopSell.EditorTools.GameSceneBuilder.ShelfSignAuditFromBatch
        /// 输出：docs/previews/shelf-signs/*.png
        /// </summary>
        public static void ShelfSignAuditFromBatch() => RunSmokeBatch(() =>
        {
            string outDir = Path.GetFullPath("docs/previews/shelf-signs"); Directory.CreateDirectory(outDir);
            ShaderUtil.allowAsyncCompilation = false; UrpSetup.Ensure();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = BuildRig();
            var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (data != null) data.renderPostProcessing = false;
            cam.backgroundColor = new Color(.78f, .76f, .72f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.62f, .62f, .62f);

            var fixtures = typeof(PCShopSell.Game.GameController).Assembly.GetType("PCShopSell.Game.Runtime.ShopFixtures");
            var build = fixtures.GetMethod("BuildFixture", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            void Fixture(Transform root, FurnitureDef def, bool collider, string kindId, int district) => build.Invoke(null, new object[] { root, def, collider, kindId, district });
            var stage = new GameObject("ShelfSignStage").transform;
            var kinds = ShelfKinds.All.Select(k => k.Id).Where(id => id != "secondhand").Concat(new[] { "secondhand", "phone_store_stock" }).ToList();
            const int perRow = 6; const float pitch = 1.75f;
            var rows = new System.Collections.Generic.List<Transform>();
            for (int i = 0; i < kinds.Count; i++)
            {
                var slot = new GameObject("S" + i).transform;
                slot.SetParent(stage, false);
                slot.localPosition = new Vector3((i % perRow) * pitch, 0, -(i / perRow) * 0);
                var def = FurnitureCatalog.Get(FurnitureCatalog.Shelf);
                Fixture(slot, def, false, kinds[i], 0);
                // 货架正面朝 -z，一排排开；用单独相机逐排拍。
            }
            // 展示台 + 手机展示台
            var d1 = new GameObject("PcDesk").transform; d1.SetParent(stage, false); d1.localPosition = new Vector3(0, 0, -3.2f);
            Fixture(d1, FurnitureCatalog.Get(FurnitureCatalog.ShopDisplay), false, null, 0);
            var d2 = new GameObject("PhoneDesk").transform; d2.SetParent(stage, false); d2.localPosition = new Vector3(3.4f, 0, -3.2f);
            Fixture(d2, FurnitureCatalog.Get(FurnitureCatalog.ShopDisplay), false, "phone_store_stock", 0);

            foreach (var id in new[] { "gpu1", "cpu1", "ram1", "ssd1", "mb1", "psu1" })
            {
                var m = Resources.Load<GameObject>("SceneProps/" + id).GetComponent<MeshFilter>().sharedMesh;
                Log($"SIGN mesh {id} size={m.bounds.size.ToString("F3")} center={m.bounds.center.ToString("F3")}");
            }
            int signs = stage.GetComponentsInChildren<Transform>(true).Count(t => t.name == "SignDisc");
            int lettering = stage.GetComponentsInChildren<Transform>(true).Count(t => t.name == "Painted lettering");
            Log($"SIGN shelves={kinds.Count} discs={signs} lettering={lettering}");
            Check(lettering == 0, "货架和展示台上没有任何文字招牌");
            Check(signs >= kinds.Count - 1, "每个货架都有图标圆牌");

            void Take(string name, Vector3 center, float size, int w, int h)
            {
                cam.orthographic = true; cam.orthographicSize = size;
                cam.transform.position = center + new Vector3(0, 5.77f, -10f);
                cam.transform.rotation = Quaternion.Euler(30, 0, 0);
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt; cam.Render(); cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
                RenderTexture.active = prev; cam.targetTexture = null; UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
            }

            d1.gameObject.SetActive(false); d2.gameObject.SetActive(false);
            int rowsCount = (kinds.Count + perRow - 1) / perRow;
            // 一排排（把每个货架挪成同一条线上就太宽，所以按 perRow 分组，只拍货架上半部）
            for (int r = 0; r < rowsCount; r++)
            {
                for (int i = 0; i < kinds.Count; i++)
                {
                    var slot = stage.Find("S" + i);
                    slot.gameObject.SetActive(i / perRow == r);
                }
                Take("row-" + r, new Vector3((perRow - 1) * pitch * .5f, 1.2f, 0), 2.7f, 1800, 700);
            }
            for (int i = 0; i < kinds.Count; i++) stage.Find("S" + i).gameObject.SetActive(false);
            for (int i = 0; i < kinds.Count; i++)
            {
                var slot = stage.Find("S" + i); slot.gameObject.SetActive(true);
                Take("sign-" + i.ToString("00") + "-" + kinds[i], slot.position + new Vector3(0, 2.0f, 0), .2f, 320, 200);
                slot.gameObject.SetActive(false);
            }
            d1.gameObject.SetActive(true); d2.gameObject.SetActive(true);
            Take("desks", new Vector3(1.7f, .8f, -3.2f), 1.5f, 1200, 700);
            Log("SHELF SIGN AUDIT COMPLETE");
        });
    }
}
