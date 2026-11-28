using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Game;
using PCShopSell.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.EditorTools
{
    public static partial class GameSceneBuilder
    {
        /// <summary>
        /// 界面缺陷普查（只读，不改任何界面）：
        ///  1. 文字贴边：任一可见 Text 与其所在底板（按钮/卡片）的左右/上下留白不足，或文字溢出底板。
        ///  2. 强调色被降灰：按钮声明了 Ui.ButtonHot，但实际渲染色不是琥珀（被 ResolveButtonEmphasis 单赢家规则降成灰色）。
        /// 结果写到 docs/previews/ui-defects/defects.txt，并同时输出到 Editor 日志。
        /// 命令：Unity -batchmode -executeMethod PCShopSell.EditorTools.GameSceneBuilder.UiDefectAuditFromBatch
        /// </summary>
        public static void UiDefectAuditFromBatch() => RunSmokeBatch(() =>
        {
            _outDir = Path.GetFullPath("docs/previews/ui-defects"); Directory.CreateDirectory(_outDir);
            ShaderUtil.allowAsyncCompilation = false; UrpSetup.Ensure(); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); BuildRig();
            _game = new GameObject("Game").AddComponent<GameController>(); _game.Bootstrap(false, 11); _game.Ui.QuestPopups = false;
            var s = _game.Session; s.EventsEnabled = false; s.Time.SetPaused(true);
            s.DebugAddCash(3000000); s.SetSmartphone(true);
            foreach (var canvas in _game.Ui.Canvases) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = _game.Cam; canvas.planeDistance = 1; }
            Log("STARTER " + s.DebugRentStarterShop(true));
            s.Clock.Restore(new GameDate(16), 10 * 60);
            Feed(s);
            s.Player.Energy = s.Player.MaxEnergy;
            _game.Ui.CloseAllWindows();
            for (int i = 0; i < 5; i++) Frame(.12f);
            GameObject.Find("HudCheats")?.SetActive(false);
            var ui = _game.Ui; var t = typeof(GameUi);
            var report = new StringBuilder();
            int edgeTotal = 0, demotedTotal = 0;

            void Scan(string ctx)
            {
                for (int step = 0; step < 4; step++) Frame(.11f);
                _game.SnapCamera();
                Shot("ctx-" + Sanitize(ctx), 1920, 1080);
                if (ctx.StartsWith("ShopDock/") || ctx.StartsWith("HUD@") || ctx is "OpenMyPanel" or "Dialogue" or "MainMenu")
                    Shot("ctx-" + Sanitize(ctx) + "-720", 1280, 720);
                if (_scanTarget == null) _scanTarget = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
                _game.Cam.targetTexture = _scanTarget;
                foreach (var scaler in UnityEngine.Object.FindObjectsOfType<CanvasScaler>()) scaler.SendMessage("Update", SendMessageOptions.DontRequireReceiver);
                Canvas.ForceUpdateCanvases(); Frame(0); Canvas.ForceUpdateCanvases();
                var (edge, demoted) = ScanCurrentUi(ctx, ui, report);
                edgeTotal += edge; demotedTotal += demoted;
                Log($"CTX {ctx}: edge={edge} demoted={demoted}");
            }

            void Call(string method)
            {
                var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                var m = t.GetMethod(method, flags, null, Type.EmptyTypes, null);
                object[] args = null;
                if (m == null)
                {
                    m = t.GetMethods(flags).FirstOrDefault(x => x.Name == method && x.GetParameters().All(p => p.IsOptional));
                    if (m != null) args = m.GetParameters().Select(_ => Type.Missing).ToArray();
                }
                if (m == null) { Log("NO METHOD " + method); return; }
                s.StopTrip();
                ui.CloseAllWindows();
                try { m.Invoke(ui, args); Scan(method); }
                catch (Exception e) { Log("FAIL " + method + " :: " + (e.InnerException ?? e).Message); }
            }

            var shop = s.MyShops.FirstOrDefault();
            if (shop != null)
            {
                Teleport(s, shop.Place.Id);
                Frame(0.1f);
                Scan("HUD@MyShop");
                s.Flags.Add("tutorial:hire");
                var addStaff = typeof(GameSession).GetMethod("AddShopEmployee", BindingFlags.Static | BindingFlags.NonPublic);
                var roles = new[] { EmployeeRole.Cashier, EmployeeRole.Buyer, EmployeeRole.Salesperson };
                for (int index = 0; index < roles.Length; index++)
                    AddStaff(index, roles[index]);
                void AddStaff(int index, EmployeeRole role)
                {
                    var person = new Employee { Id = $"ui-audit-{index}", Name = $"员工{index + 1}", DailyWageYuan = 145 };
                    addStaff?.Invoke(null, new object[] { shop, role, person });
                }
                void SetOrders(int count)
                {
                    shop.Sim.RestoreOrders(Enumerable.Range(1, count).Select(id =>
                        new BuildOrder(id, 0, Money.FromYuan(2100 + id * 25), s.Clock.Now, s.Clock.Now.AddMinutes(1440))), count + 1);
                }
                SetOrders(5);
                var extraShelves = shop.Layout.Where(p => FurnitureCatalog.Get(p.Id)?.Fixture == FixtureKind.Shelf).Skip(2).ToArray();
                foreach (var shelf in extraShelves) shop.Layout.Remove(shelf);
                var tabType = t.GetNestedType("ShopTab", BindingFlags.NonPublic | BindingFlags.Public);
                var select = t.GetMethod("SelectTab", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (tabType != null && select != null)
                {
                    void ScanDock(string fixture)
                    {
                        foreach (var tab in Enum.GetValues(tabType))
                        {
                            ui.OpenDock();
                            select.Invoke(ui, new[] { tab });
                            Scan("ShopDock/" + fixture + "/" + tab);
                        }
                    }
                    ScanDock("典型");
                    shop.Layout.AddRange(extraShelves);
                    for (int i = roles.Length; i < 8; i++) AddStaff(i, roles[i % roles.Length]);
                    SetOrders(20);
                    ScanDock("高负载");

                    shop.RetailKind = shop.Sim.RetailKind = PetShopCatalog.ShopKind;
                    shop.Layout.Clear();
                    shop.Layout.AddRange(FurnitureCatalog.DefaultShopFixtures(shop.Sim.Size, shop.RetailKind));
                    shop.Layout.Add(new PlacedFurniture { Id = FurnitureCatalog.Shelf, X = 4, Z = 5.75 });
                    var petStates = (Dictionary<string, PetBoardingState>)typeof(GameSession)
                        .GetField("_petBoarding", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(s);
                    if (petStates != null)
                        petStates[shop.Place.Id] = new PetBoardingState
                        {
                            ShopId = shop.Place.Id,
                            Stays = new[]
                            {
                                new PetStay { Id = 1, OwnerId = "life_ming", Name = "雪球", Weeks = 2,
                                    NextVisitAt = s.Clock.Now.AddMinutes(1440).TotalMinutes }
                            }
                        };
                    ui.CloseAllWindows();
                    ui.OpenDock();
                    select.Invoke(ui, new[] { Enum.Parse(tabType, "Counter") });
                    Scan("ShopDock/寄养/Counter");
                    select.Invoke(ui, new[] { Enum.Parse(tabType, "Orders") });
                    Scan("ShopDock/寄养/Orders");
                }
            }
            ui.CloseAllWindows();
            s.Leave();
            Scan("HUD@Street");
            var oldCash = s.Ledger.Balance;
            var entries = s.Ledger.Entries.ToArray();
            foreach (long cents in new long[] { 0, 44640, 301000000, 9999999999, -1234500 })
            {
                s.Ledger.Restore(Money.FromCents(cents), entries);
                Scan("HUD@Cash-" + cents);
            }
            s.Ledger.Restore(oldCash, entries);
            foreach (var name in new[]
            {
                "OpenBackpackPanel", "OpenEmployeesPanel", "OpenMyPanel", "OpenBusinessPanel", "OpenQuests", "OpenPhone", "OpenLedger",
                "OpenCityProcurement", "OpenCityProperties", "OpenBrandOverview", "OpenSchedulePanel", "OpenContactsPanel",
                "OpenReportWindow", "OpenShopBuyers", "OpenRelationsPanel", "OpenCityPeople", "OpenCityWardrobe", "OpenCityClimate",
                "OpenBenchWindow", "OpenIndustryNews", "OpenCityModelCatalog", "OpenMotorWorkshop", "OpenRacingDestinations", "OpenPetOrders",
                "OpenProcurementBudget", "OpenQuarterlyExpo", "OpenExpoReception", "OpenCityResidence", "OpenSpecialBusinessPanel",
                "OpenStockFees", "OpenMotorGarage", "OpenNoticeHistory", "OpenCityFinanceOverview", "OpenCityInvestments",
                "OpenCityStories", "OpenEconomicReport", "OpenFleetPanel", "OpenGoalsPanel", "OpenHomeWorkbench",
                "OpenDisplayWindow", "OpenRetailTypeChooser", "OpenMarketPanel", "OpenSettingsMenu",
            })
                Call(name);
            s.StopTrip();
            ui.CloseAllWindows();
            ui.OpenMyPanel();
            for (int tab = 1; tab < 6; tab++)
            {
                var button = ui.Canvases.SelectMany(canvas => canvas.GetComponentsInChildren<Button>())
                    .FirstOrDefault(b => b.name == "MyTab_" + tab);
                if (button == null) continue;
                button.onClick.Invoke();
                Scan("MyPanel/" + tab);
            }
            foreach (var id in new[] { "mall", "stall_cpu", "shop04" })
            {
                if (!s.City.HasPlace(id)) continue;
                Teleport(s, id);
                ui.OnEnteredPlace(s.City.GetPlace(id));
                Scan("Merchant/" + id);
            }
            s.StopTrip();
            ui.CloseAllWindows();
            s.Meet("life_ming", 35);
            ui.OpenPersonDialogue("life_ming", remote: true);
            Scan("Dialogue");
            s.StopTrip();
            ui.CloseAllWindows();
            Teleport(s, s.Home.Id);
            Scan("Residence");
            s.StopTrip();
            ui.ShowMainMenu();
            Scan("MainMenu");
            ui.CloseAllWindows();

            File.WriteAllText(Path.Combine(_outDir, "defects.txt"), report.ToString(), new UTF8Encoding(true));
            Log($"UI DEFECT AUDIT COMPLETE edge={edgeTotal} demoted={demotedTotal}");
        });

        private static RenderTexture _scanTarget;

        private static string Sanitize(string value) => new string(value.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());

        private static string PathOf(Transform tr, int depth = 5)
        {
            var parts = new List<string>();
            for (var cur = tr; cur != null && parts.Count < depth; cur = cur.parent) parts.Add(cur.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static (int edge, int demoted) ScanCurrentUi(string ctx, GameUi ui, StringBuilder report)
        {
            int edge = 0, demoted = 0, hot = 0, hotAmber = 0, scrollRows = 0;
            var flatType = typeof(Ui).GetNestedType("FlatStyledButton", BindingFlags.NonPublic);
            var fillField = flatType?.GetField("_requestedFill", BindingFlags.Instance | BindingFlags.NonPublic);
            var seen = new HashSet<string>();
            foreach (var canvas in ui.Canvases)
            {
                if (canvas == null || !canvas.isActiveAndEnabled) continue;
                float unit = canvas.rootCanvas.transform.lossyScale.x;
                if (unit <= 0) continue;
                if (canvas.name == "UI_Dock") { var cr = ((RectTransform)canvas.transform).rect; Log($"CANVAS {ctx} {canvas.name} {cr.width:0}x{cr.height:0} scale={canvas.scaleFactor:0.###}"); }

                if (flatType != null)
                    foreach (var button in canvas.GetComponentsInChildren<Button>(false))
                    {
                        if (!flatType.IsInstanceOfType(button) || !button.IsActive() || !VisibleOnCanvas(button.image.rectTransform, canvas)) continue;
                        var requested = (Color?)fillField.GetValue(button);
                        if (!requested.HasValue) continue;
                        bool selected = requested.Value == Ui.FlatRow;
                        bool available = button.IsInteractable();
                        var outline = button.GetComponent<Outline>();
                        var captionText = button.GetComponentInChildren<Text>(true);
                        bool quiet = button.image.color == Ui.DisabledFill || button.image.color == Ui.HudDisabledFill;
                        if (!available && !selected && (!quiet || outline?.enabled == true || captionText?.color != Ui.DisabledInk))
                            report.AppendLine($"[按钮状态] {ctx} | 禁用样式不符 | {PathOf(button.transform)} | {captionText?.text}");
                        if (available && requested == Ui.ButtonBg && outline?.enabled != true)
                            report.AppendLine($"[按钮状态] {ctx} | 纸色按钮缺描边 | {PathOf(button.transform)} | {captionText?.text}");
                        if (!available || requested.Value != Ui.ButtonHot) continue;
                        hot++;
                        if (button.image.color == Ui.ButtonHot) { hotAmber++; continue; }
                        string caption = button.GetComponentInChildren<Text>(true)?.text ?? "";
                        string key = ctx + "|D|" + PathOf(button.transform) + "|" + caption;
                        if (!seen.Add(key)) continue;
                        demoted++;
                        report.AppendLine($"[降灰] {ctx} | \"{caption.Replace('\n', ' ')}\" | {PathOf(button.transform)}");
                    }

                foreach (var scroll in canvas.GetComponentsInChildren<ScrollRect>(false))
                {
                    if (scroll.content == null || scroll.viewport == null && scroll.GetComponent<RectTransform>() == null) continue;
                    var viewport = scroll.viewport != null ? scroll.viewport : scroll.GetComponent<RectTransform>();
                    LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                    float viewH = viewport.rect.height, contentH = scroll.content.rect.height;
                    if (viewH < 60) continue;
                    float over = contentH - viewH;
                    string key = ctx + "|S|" + PathOf(scroll.transform);
                    if (!seen.Add(key)) continue;
                    scrollRows++;
                    report.AppendLine($"[滚动{(over > 1 ? "/超一屏" : "")}] {ctx} | 视口高{viewH:0} 内容高{contentH:0} 超出{Mathf.Max(0, over):0} ({(viewH > 0 ? contentH / viewH : 0):0.00}屏) | {PathOf(scroll.transform)}");
                }

                foreach (var text in canvas.GetComponentsInChildren<Text>(false))
                {
                    if (!text.isActiveAndEnabled || string.IsNullOrWhiteSpace(text.text)
                        || !VisibleOnCanvas(text.rectTransform, canvas)) continue;
                    if (text.GetComponentInParent<InputField>() != null) continue;
                    var gen = text.cachedTextGenerator;
                    if (gen == null || gen.vertexCount < 4) continue;
                    var rt = text.rectTransform;
                    float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                    var verts = gen.verts;
                    int count = Mathf.Min(gen.vertexCount, verts.Count);
                    for (int i = 0; i < count; i++)
                    {
                        var p = verts[i].position / text.pixelsPerUnit;
                        minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                        minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
                    }
                    if (minX > maxX) continue;
                    var surface = SurfaceOf(text);
                    if (surface == null) continue;
                    var corners = new Vector3[4]; surface.GetWorldCorners(corners);
                    var left = rt.TransformPoint(new Vector3(minX, minY)); var right = rt.TransformPoint(new Vector3(maxX, maxY));
                    float marginL = (left.x - corners[0].x) / unit, marginR = (corners[2].x - right.x) / unit;
                    float marginB = (left.y - corners[0].y) / unit, marginT = (corners[2].y - right.y) / unit;
                    float width = (corners[2].x - corners[0].x) / unit;
                    if (width < 24) continue;
                    bool overflow = marginL < 0 || marginR < 0 || marginB < -1 || marginT < -1;
                    bool tight = marginL < 8 || marginR < 8 || marginT < 3 || marginB < 3;
                    if (!overflow && !tight) continue;
                    string key = ctx + "|E|" + PathOf(text.transform) + "|" + text.text;
                    if (!seen.Add(key)) continue;
                    edge++;
                    report.AppendLine($"[贴边{(overflow ? "/溢出" : "")}] {ctx} | \"{text.text.Replace('\n', ' ')}\" | 字号{text.fontSize} | 留白 L{marginL:0} R{marginR:0} T{marginT:0} B{marginB:0} | 底板宽{width:0} | {PathOf(text.transform)}");
                }
            }
            Log($"HOT {ctx}: 声明琥珀且可点 {hot}，实际琥珀 {hotAmber}");
            return (edge, demoted);
        }

        private static bool VisibleOnCanvas(RectTransform rect, Canvas canvas)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var center = (corners[0] + corners[2]) / 2;
            for (var parent = rect.parent; parent != null; parent = parent.parent)
            {
                if (parent is not RectTransform clip) continue;
                bool clips = parent == canvas.transform || parent.TryGetComponent<RectMask2D>(out var mask) && mask.isActiveAndEnabled;
                if (clips && !clip.rect.Contains(clip.InverseTransformPoint(center))) return false;
            }
            return true;
        }

        private static RectTransform SurfaceOf(Text text)
        {
            var own = text.rectTransform;
            var button = text.GetComponentInParent<Button>();
            if (button != null && button.image != null) return button.image.rectTransform;
            int depth = 0;
            for (var cur = text.transform.parent; cur != null && depth < 4; cur = cur.parent, depth++)
            {
                var image = cur.GetComponent<Image>();
                if (image == null || !image.enabled || image.color.a < .3f) continue;
                if (cur.GetComponent<Mask>() != null || cur.GetComponent<RectMask2D>() != null) continue;
                var rect = (RectTransform)cur;
                if (rect.rect.width * rect.lossyScale.x + .5f < own.rect.width * own.lossyScale.x * .5f) continue;
                return rect;
            }
            return null;
        }
    }
}
