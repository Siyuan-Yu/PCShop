using System;
using System.IO;
using System.Linq;
using System.Reflection;
using PCShopSell.Game;
using PCShopSell.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PCShopSell.EditorTools
{
    public static partial class GameSceneBuilder
    {
        /// <summary>
        /// 界面动效验收（只读）：打开 UiFx.ForceEnabled，手动推进补间，按时间点截图并检查终态。
        /// 命令：Unity -batchmode -executeMethod PCShopSell.EditorTools.GameSceneBuilder.UiFxAuditFromBatch
        /// 输出：docs/previews/ui-fx/*.png 与日志里的 FX 行。
        /// </summary>
        public static void UiFxAuditFromBatch() => RunSmokeBatch(() =>
        {
            _outDir = Path.GetFullPath("docs/previews/ui-fx"); Directory.CreateDirectory(_outDir);
            ShaderUtil.allowAsyncCompilation = false; UrpSetup.Ensure(); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); BuildRig();
            _game = new GameObject("Game").AddComponent<GameController>(); _game.Bootstrap(false, 11); _game.Ui.QuestPopups = false;
            var s = _game.Session; s.EventsEnabled = false; s.Time.SetPaused(true);
            s.DebugAddCash(3000000); s.SetSmartphone(true);
            foreach (var canvas in _game.Ui.Canvases) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = _game.Cam; canvas.planeDistance = 1; }
            s.DebugRentStarterShop(true);
            s.Clock.Restore(new PCShopSell.Core.Time.GameDate(16), 10 * 60);
            Feed(s); s.Player.Energy = s.Player.MaxEnergy;
            var ui = _game.Ui;
            ui.CloseAllWindows();
            for (int i = 0; i < 5; i++) Frame(.12f);
            GameObject.Find("HudCheats")?.SetActive(false);
            var shop = s.MyShops.First();
            Teleport(s, shop.Place.Id); Frame(.1f);
            _extraTarget = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            _game.Cam.targetTexture = _extraTarget;
            foreach (var scaler in UnityEngine.Object.FindObjectsOfType<CanvasScaler>()) scaler.SendMessage("Update", SendMessageOptions.DontRequireReceiver);
            _game.Cam.targetTexture = null;
            Frame(.1f);

            UiFx.ForceEnabled = true;
            try
            {
                void Tick(float seconds)
                {
                    float left = seconds;
                    while (left > 0) { float d = Mathf.Min(left, 1f / 60f); UiFx.Tick(d); left -= d; }
                }
                void Snap(string name) { Canvas.ForceUpdateCanvases(); Shot(name, 1920, 1080); }
                void Open(string method)
                {
                    var m = typeof(GameUi).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                        .First(x => x.Name == method && x.GetParameters().All(p => p.IsOptional));
                    m.Invoke(ui, m.GetParameters().Select(_ => Type.Missing).ToArray());
                }
                Transform ModalPanelRoot() => ui.Canvases.Skip(3).First().transform;

                // 1) 窗口打开：0 / 0.06 / 0.12 / 0.5 秒
                Open("OpenBusinessPanel");
                Snap("open-0000"); Tick(.06f); Snap("open-0060"); Tick(.06f); Snap("open-0120"); Tick(.5f); Snap("open-0500");
                // 终态：窗口根透明度 1、面板缩放 1
                var root = ModalPanelRoot().GetChild(ModalPanelRoot().childCount - 1);
                var group = root.GetComponent<CanvasGroup>();
                var panel = root.Find("Panel");
                Log($"FX open-final alpha={group?.alpha:0.000} panelScale={panel?.localScale}");
                Check(group != null && Mathf.Approximately(group.alpha, 1), "窗口打开后根透明度回到 1");
                Check(panel != null && (panel.localScale - Vector3.one).sqrMagnitude < 1e-6f, "窗口打开后面板缩放回到 1");

                // 2) 窗口关闭：0.05 秒（半透明）与 0.3 秒（已销毁）
                string closingName = root.name;
                ui.CloseAllWindows();
                Tick(.05f); Snap("close-0050");
                bool lingering = ModalPanelRoot().Cast<Transform>().Any(t => t.name.StartsWith("Closing_"));
                Tick(.3f);
                bool gone = !ModalPanelRoot().Cast<Transform>().Any(t => t.name.StartsWith("Closing_") || t.name.StartsWith("Window_"));
                Check(lingering, "关闭后退场动画期间窗口还在（改名 Closing_）");
                Check(gone, "退场结束后窗口已销毁");

                // 3) 空状态
                Open("OpenEmployeesPanel"); Tick(.6f); Snap("empty-state"); ui.CloseAllWindows(); Tick(.3f);

                // 3b) “还没有通知。”换成带漂浮图标的空状态
                typeof(GameUi).GetField("_noticeHistory", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?.FieldType.GetMethod("Clear")?.Invoke(typeof(GameUi).GetField("_noticeHistory", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui), null);
                Open("OpenNoticeHistory"); Tick(.8f); Snap("empty-notice");
                Check(ModalPanelRoot().GetComponentsInChildren<Transform>(true).Any(t => t.name == "EmptyState"), "无通知时出现空状态卡");
                ui.CloseAllWindows(); Tick(.3f);

                // 3c) 标签页：点击后新选中的标签弹出，终态回到 1
                Open("OpenCityProcurement"); Tick(.6f);
                Button FindButton(string caption) => ModalPanelRoot().GetComponentsInChildren<Button>(true)
                    .FirstOrDefault(b => b.GetComponentInChildren<Text>(true)?.text == caption);
                var tabEv = EventSystem.current ?? new GameObject("ES2", typeof(EventSystem)).GetComponent<EventSystem>();
                var tabData = new PointerEventData(tabEv) { button = PointerEventData.InputButton.Left };
                var tab = FindButton("员工");
                if (tab != null)
                {
                    ExecuteEvents.Execute(tab.gameObject, tabData, ExecuteEvents.pointerClickHandler);
                    Frame(.02f);
                    var picked = FindButton("员工");
                    float early = picked != null ? picked.transform.localScale.x : -1;
                    Tick(.8f);
                    picked = FindButton("员工");
                    float late = picked != null ? picked.transform.localScale.x : -1;
                    Log($"FX tab selected scale early={early:0.000} late={late:0.000}");
                    Check(late > 0 && Mathf.Abs(late - 1) < 1e-4f, "标签弹出结束后缩放回到 1");
                }
                else Log("FX tab test skipped (no tab named 员工)");
                ui.CloseAllWindows(); Tick(.3f);

                // 4) 图表从左到右画出来
                Open("OpenLedger"); Tick(.2f); Snap("chart-wipe-0200"); Tick(.6f); Snap("chart-wipe-done");
                ui.CloseAllWindows(); Tick(.3f);

                // 5) 任务完成：纸屑
                ui.DebugQuestPopup(); Tick(.15f); Snap("confetti-0150"); Tick(.35f); Snap("confetti-0500"); Tick(2f);
                int leftovers = ModalPanelRoot().GetComponentsInChildren<Transform>(true).Count(t => t.name == "FxConfetti");
                Check(leftovers == 0, "纸屑播完后全部销毁");
                ui.CloseAllWindows(); Tick(.3f);

                // 6) 现金变动：绿色闪光 + 卡片弹一下
                Frame(.1f);
                s.DebugAddCash(250000); Frame(.05f); Tick(.1f); Snap("cash-flash-0100");
                Tick(1.2f);
                var cashButton = GameObject.Find("HudCash");
                Check(cashButton != null && (cashButton.transform.localScale - Vector3.one).sqrMagnitude < 1e-6f, "现金卡弹动结束后缩放回到 1");
                Check(cashButton.transform.Cast<Transform>().All(t => t.name != "FxFlash"), "现金卡闪光层播完后已销毁");

                // 7) 按钮悬停 / 按下 / 回弹
                var ev = EventSystem.current ?? new GameObject("ES", typeof(EventSystem)).GetComponent<EventSystem>();
                var data = new PointerEventData(ev) { button = PointerEventData.InputButton.Left };
                var btn = cashButton.GetComponent<Button>();
                ExecuteEvents.Execute(btn.gameObject, data, ExecuteEvents.pointerEnterHandler); Tick(.25f);
                float hover = btn.transform.localScale.y;
                ExecuteEvents.Execute(btn.gameObject, data, ExecuteEvents.pointerDownHandler); Tick(.2f);
                float press = btn.transform.localScale.y;
                ExecuteEvents.Execute(btn.gameObject, data, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(btn.gameObject, data, ExecuteEvents.pointerExitHandler);
                float peak = 0; for (int i = 0; i < 30; i++) { Tick(1f / 60f); peak = Mathf.Max(peak, btn.transform.localScale.y); }
                Tick(1f);
                float rest = btn.transform.localScale.y;
                Log($"FX button hover={hover:0.0000} press={press:0.0000} reboundPeak={peak:0.0000} rest={rest:0.0000}");
                Check(hover > 1.02f && press < .98f && peak > 1f && Mathf.Abs(rest - 1) < 1e-4f, "按钮悬停放大、按下缩小、松开回弹并回到 1");

                // 7b) 逐帧序列（30fps），用来合成预览动图：窗口打开、任务完成纸屑
                Open("OpenBackpackPanel");
                for (int i = 0; i < 14; i++) { Snap($"seq-open-{i:00}"); Tick(1f / 30f); }
                Tick(.5f); ui.CloseAllWindows();
                for (int i = 0; i < 8; i++) { Snap($"seq-close-{i:00}"); Tick(1f / 30f); }
                Tick(.5f);
                ui.DebugQuestPopup();
                for (int i = 0; i < 36; i++) { Snap($"seq-confetti-{i:00}"); Tick(1f / 30f); }
                Tick(2f); ui.CloseAllWindows(); Tick(.3f);

                // 8) 天气图标昼夜变色
                s.Clock.Restore(s.Clock.Now.Date, 23 * 60); Frame(.2f);
                var icon = GameObject.Find("HudCash")?.transform.parent.GetComponentsInChildren<Image>().FirstOrDefault(i => i.name == "Artwork" && i.transform.parent.name != "HudCash");
                Log("FX night weather icon tint = " + (icon != null ? icon.color.ToString() : "n/a"));
                Snap("night-hud");
            }
            finally { UiFx.ForceEnabled = false; }
            Log("UI FX AUDIT COMPLETE");
        });
    }
}
