using System.IO;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Game;
using PCShopSell.Game.Runtime;
using PCShopSell.Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PCShopSell.EditorTools
{
    public static partial class GameSceneBuilder
    {
        /// <summary>
        /// 氛围粒子验收：室内灰尘（日/夜）、成交飘字 + 闪光、蒸汽、彩纸、街道落叶，并检查粒子总数上限。
        /// 命令：Unity -batchmode -executeMethod PCShopSell.EditorTools.GameSceneBuilder.AmbientFxAuditFromBatch
        /// 输出：docs/previews/ambient-fx/*.png 与日志里的 FX 行。
        /// </summary>
        public static void AmbientFxAuditFromBatch() => RunSmokeBatch(() =>
        {
            _outDir = Path.GetFullPath("docs/previews/ambient-fx"); Directory.CreateDirectory(_outDir);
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
            var fx = AmbientFx.Instance;
            Check(fx != null, "AmbientFx 已创建");
            AmbientFx.DebugDelta = 1f / 30f;
            UiFx.ForceEnabled = true;
            try
            {
                void Tick(float seconds)
                {
                    float left = seconds;
                    while (left > 0) { float d = Mathf.Min(left, 1f / 60f); UiFx.Tick(d); left -= d; }
                }
                void Snap(string name) { Canvas.ForceUpdateCanvases(); Shot(name, 1920, 1080); }

                var shop = s.MyShops.First();
                Teleport(s, shop.Place.Id);
                for (int i = 0; i < 4; i++) Frame(.1f);

                // 1) 室内灰尘：白天 / 夜里
                Snap("dust-day");
                int dust = fx.ParticleCount();
                Log($"FX dust day particles={dust}");
                Check(dust >= 20, "白天店里有灰尘粒子");
                s.Clock.Restore(s.Clock.Now.Date, 22 * 60); for (int i = 0; i < 3; i++) Frame(.1f);
                Snap("dust-night");
                s.Clock.Restore(s.Clock.Now.Date, 10 * 60); for (int i = 0; i < 3; i++) Frame(.1f);

                // 2) 成交：飘字 + 小星星
                Vector3 counter = _game.Interior.CounterWorld;
                ui.SaleFloat(counter, Money.FromYuan(48));
                ui.SaleFloat(counter, Money.FromCents(12850));
                AmbientFx.Sparkle(counter - Vector3.up * 1.1f);
                Tick(.3f); fx.Advance(.25f); Snap("sale-0300");
                Tick(.45f); fx.Advance(.2f); Snap("sale-0750");
                int floats = ui.Canvases.First().GetComponentsInChildren<UnityEngine.UI.Text>(true).Count(t => t.name == "SaleFloat");
                Tick(1.2f);
                int left = ui.Canvases.First().GetComponentsInChildren<UnityEngine.UI.Text>(true).Count(t => t.name == "SaleFloat");
                Log($"FX sale floats during={floats} after={left}");
                Check(floats == 2 && left == 0, "成交飘字出现 2 条，播完后全部销毁");

                // 3) 蒸汽 + 烟
                Vector3 pot = counter - Vector3.up * 1.0f;
                for (int i = 0; i < 70; i++)
                {
                    AmbientFx.Steam(pot, 24f);
                    AmbientFx.Smoke(pot + Vector3.right * .8f, 20f);
                    fx.Advance(1f / 30f);
                }
                Snap("steam-smoke");
                Log($"FX steam+smoke particles total={fx.ParticleCount()}");

                // 4) 彩纸
                AmbientFx.Confetti(counter - Vector3.up * 1.2f, 40);
                fx.Advance(.5f); Snap("confetti-0500");
                fx.Advance(.6f); Snap("confetti-1100");
                int total = fx.ParticleCount();
                Log($"FX total particles={total}");
                Check(total <= 660, "粒子总数不超过 660");

                // 5) 秋天的街道落叶
                s.Leave();
                for (int day = 180; day < 270; day++)
                {
                    s.Clock.Restore(new PCShopSell.Core.Time.GameDate(day), 15 * 60);
                    if (!s.CityIsRaining) break;
                }
                Log("FX street raining=" + s.CityIsRaining);
                for (int i = 0; i < 4; i++) Frame(.1f);
                Snap("street-leaves");
                int street = fx.LeafCount;
                Log($"FX street particles={street} inView={fx.LeavesInView()} cameraSize={_game.Cam.orthographicSize:0.0} ortho={_game.Cam.orthographic}");
                if (_game.Cam.orthographic) { _game.Cam.orthographicSize = Mathf.Min(_game.Cam.orthographicSize, 9f); Snap("street-leaves-close"); }
                Check(street >= 5, "秋天晴天的街上有落叶粒子");
                Check(street <= 60 && fx.DustCount == 0, "街上落叶不超过 60 且没有室内灰尘");

                // 6) 回到店里，灰尘重新铺好
                Teleport(s, shop.Place.Id);
                for (int i = 0; i < 4; i++) Frame(.1f);
                Check(fx.ParticleCount() >= 20, "回到店里灰尘重新铺满");

                // 7) 家里
                Teleport(s, s.Home.Id);
                for (int i = 0; i < 4; i++) Frame(.1f);
                Snap("dust-home");
                Log($"FX home particles={fx.ParticleCount()}");
                Check(fx.ParticleCount() >= 20, "家里有灰尘粒子");

                // 8) 进店 / 出门的暗场过渡（0.28 秒）
                s.Leave(); for (int i = 0; i < 3; i++) Frame(.1f);
                Teleport(s, shop.Place.Id);
                Frame(.05f);
                var fadeObject = GameObject.Find("SceneFade");
                float fadeStart = fadeObject != null ? fadeObject.GetComponent<UnityEngine.UI.Image>().color.a : -1;
                Tick(.5f);
                float fadeEnd = fadeObject != null ? fadeObject.GetComponent<UnityEngine.UI.Image>().color.a : -1;
                Log($"FX scene fade start={fadeStart:0.00} end={fadeEnd:0.00}");
                Check(fadeStart > .5f && fadeEnd < .01f, "进店时盖一层暗色，0.5 秒后完全淡掉");

                // 9) 冬天飘雪 + 夜里路灯呼吸
                s.Leave();
                bool snowFound = false;
                for (int day = 275; day < 340 && !snowFound; day++)
                {
                    s.Clock.Restore(new PCShopSell.Core.Time.GameDate(day), 15 * 60);
                    snowFound = !s.CityIsRaining && s.Clock.Today.TotalDays % 4 == 1;
                }
                Log($"FX winter snowFound={snowFound} temp={s.CityAirTemperature:0.0} season={PCShopSell.Core.Session.CityWeather.Season(s.Clock.Now.TotalMinutes)}");
                for (int i = 0; i < 4; i++) Frame(.1f);
                Log($"FX snow={fx.SnowCount} leaves={fx.LeafCount}");
                if (snowFound)
                {
                    if (_game.Cam.orthographic) _game.Cam.orthographicSize = Mathf.Min(_game.Cam.orthographicSize, 9f);
                    Tick(.5f); Log($"FX snow shot fade={(GameObject.Find("SceneFade")?.GetComponent<UnityEngine.UI.Image>().color.a ?? -1):0.00} minute={s.Clock.Now.MinuteOfDay} day={s.Clock.Today.TotalDays}"); GameObject.Find("FirstUseGuide")?.SetActive(false); Snap("snow-street");
                    Check(fx.SnowCount >= 10 && fx.LeafCount == 0, "冬天符合条件的日子飘雪、不再有落叶");
                }
                else Log("FX snow test skipped (no dry snow day found)");

                s.Clock.Restore(s.Clock.Now.Date, 22 * 60);
                for (int i = 0; i < 4; i++) Frame(.1f);
                var lamps = _game.World.NightLights;
                float lampMin = float.MaxValue, lampMax = 0;
                foreach (var lamp in lamps) if (lamp != null) { lampMin = Mathf.Min(lampMin, lamp.intensity); lampMax = Mathf.Max(lampMax, lamp.intensity); }
                Log($"FX lamps count={lamps.Count} min={lampMin:0.000} max={lampMax:0.000}");
                Check(lamps.Count == 0 || lampMax > lampMin * 1.02f, "夜里路灯亮度各不相同（在呼吸）");
            }
            finally { UiFx.ForceEnabled = false; AmbientFx.DebugDelta = 0; }
            Log("AMBIENT FX AUDIT COMPLETE");
        });
    }
}
