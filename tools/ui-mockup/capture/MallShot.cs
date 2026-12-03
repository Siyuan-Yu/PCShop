// 家具城实机截图抓取：复制到隔离镜像工程的 Assets/Editor 后用
//   Unity.exe -batchmode -projectPath <镜像> -executeMethod MallShot.Run
// 运行（环境变量 PCSHOP_QA_RESULTS 为输出目录）。不要在正在打开的主工程上运行。
// 用法和注意事项见 docs/art-direction/商店筛选-需求与改版方案.md §5。
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using PCShopSell.Core.Session;
using PCShopSell.Core.Common;
using PCShopSell.Game;
using PCShopSell.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[InitializeOnLoad]
public static class MallShot
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const string Key = "PCShop.MallShot";
    static string Output => Environment.GetEnvironmentVariable("PCSHOP_QA_RESULTS");
    static GameController game; static double next; static int stage;
    static MallShot() { EditorApplication.playModeStateChanged += st => { if (st == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false)) { Application.logMessageReceived += Log; EditorApplication.update += Tick; } }; }
    public static void Run() { CityMapBaker.EnsureBaked(false); Directory.CreateDirectory(Output); SessionState.SetBool(Key, true); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); EditorApplication.EnterPlaymode(); }
    static void Log(string m, string s, LogType t) { if (t == LogType.Error || t == LogType.Exception) File.AppendAllText(Path.Combine(Output, "errors.txt"), m + "\n" + s + "\n"); }
    static void Click(string name)
    {
        var b = game.Ui.Canvases.SelectMany(c => c.GetComponentsInChildren<Button>()).LastOrDefault(x => x.name == name);
        if (b == null) { File.AppendAllText(Path.Combine(Output, "missing.txt"), name + "\n"); return; }
        ExecuteEvents.Execute(b.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
        game.Ui.Update(.5f); Canvas.ForceUpdateCanvases();
    }
    static void Shot(string name, int width = 1920, int height = 1080)
    {
        foreach (var c in game.Ui.Canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = game.Cam; c.planeDistance = 1; }
        var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4); var prev = RenderTexture.active;
        game.Cam.targetTexture = rt;
        Canvas.ForceUpdateCanvases(); game.Ui.Update(.5f); Canvas.ForceUpdateCanvases();
        foreach (var fit in UnityEngine.Object.FindObjectsOfType<WindowFit>()) fit.Fit(); Canvas.ForceUpdateCanvases();
        game.Cam.Render(); game.Cam.Render(); RenderTexture.active = rt;
        var img = new Texture2D(width, height, TextureFormat.RGB24, false); img.ReadPixels(new Rect(0, 0, width, height), 0, 0); img.Apply();
        File.WriteAllBytes(Path.Combine(Output, name + ".png"), img.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(img);
        game.Cam.targetTexture = null; RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
        File.WriteAllLines(Path.Combine(Output, name + "-text.txt"), game.Ui.Canvases.SelectMany(c => c.GetComponentsInChildren<Text>()).Select(t => t.text));
        File.WriteAllLines(Path.Combine(Output, name + "-buttons.txt"), game.Ui.Canvases.SelectMany(c => c.GetComponentsInChildren<Button>()).Select(t => t.name));
    }
    static void Tick()
    {
        if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + .3;
        try
        {
            if (stage == 0 && game == null)
            {
                SaveStore.DirectoryOverride = Path.Combine(Output, "saves");
                game = new GameObject("MallShot").AddComponent<GameController>(); game.Bootstrap(false, 914); game.enabled = false;
                var s = game.Session; s.EventsEnabled = false; game.Ui.QuestPopups = false; s.DebugAddCash(864000); s.SetSmartphone(true); s.DebugRentStarterShop(true); s.DebugSetHomeWorkbench(true);
                s.Time.SetPaused(true);
                s.StopTrip(); s.Leave(); s.ArriveAtNode(s.PlayerShopPlace.NodeId); s.Enter(s.PlayerShopPlace);
                game.Step(0); game.Ui.CloseAllWindows(); game.Ui.CloseDock(); game.SnapCamera();
                File.WriteAllText(Path.Combine(Output, "mainshop.txt"), (s.MainShop == null ? "null" : s.MainShop.Rented + " " + s.MainShop.RetailKind));
                return;
            }
            else if (stage == 0)
            {
                var s = game.Session; s.Clock.Restore(s.Clock.Today, 600); var place = s.OpeningFurnitureMall; s.StopTrip(); s.Leave(); s.ArriveAtNode(place.NodeId); s.Enter(place);
                game.Ui.CloseAllWindows(); game.Ui.OnEnteredPlace(place); game.Step(0); game.SnapCamera();
                File.WriteAllText(Path.Combine(Output, "mainshop2.txt"), (s.MainShop == null ? "null" : s.MainShop.Rented + " " + s.MainShop.RetailKind));
                game.Ui.GetType().GetMethod("OpenMall", F).Invoke(game.Ui, new object[] { place });
            }
            else if (stage >= 1 && stage <= 6) { game.Ui.Update(.5f); }
            else if (stage == 7) { Click("ShopTab_全部"); Shot("01-mall-all"); Click("ShopTab_宠物用品店"); }
            else if (stage == 8) { Shot("02-mall-pet"); Click("ShopTab_家里"); Click("ShopTab_purpose_睡眠"); }
            else if (stage == 9) { Shot("03-mall-home-sleep"); }
            else if (stage == 10)
            {
                File.WriteAllText(Path.Combine(Output, "result.txt"), "ok");
                SessionState.SetBool(Key, false); EditorApplication.Exit(0); return;
            }
            stage++;
        }
        catch (Exception e) { File.WriteAllText(Path.Combine(Output, "fail.txt"), e.ToString()); SessionState.SetBool(Key, false); EditorApplication.Exit(2); }
    }
}
