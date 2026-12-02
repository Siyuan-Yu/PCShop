using System;
using System.IO;
using System.Linq;
using PCShopSell.Core.Time;
using PCShopSell.Game;
using PCShopSell.Game.Runtime;
using UnityEditor;
using UnityEngine;

public static partial class TownMatchCamera
{
    public static void RunBakedSeasons()
    {
        Environment.SetEnvironmentVariable("PCSHOP_SEASON_SHOTS","1");
        Environment.SetEnvironmentVariable("PCSHOP_BAKED_REVIEW","1");
        CityMapBaker.EnsureBaked(false);
        Run();
    }

    static partial void CaptureSeasons(GameController game, bool baked, ref bool handled)
    {
        if (Environment.GetEnvironmentVariable("PCSHOP_SEASON_SHOTS") != "1") return;
        handled = true;
        if (baked && !game.World.Root.GetComponent<BakedCityMap>())
            throw new InvalidOperationException("未载入预生成地图。");
        game.enabled = false;
        var session = game.Session;
        session.EventsEnabled = false;
        game.Ui.QuestPopups = false;
        game.Ui.CloseAllWindows();
        session.DebugRentStarterShop(computerScenario:true);
        session.Leave();
        var cam = game.Cam;
        cam.farClipPlane = 5000;
        cam.aspect = 16f / 9;
        foreach (var canvas in game.Ui.Canvases) canvas.gameObject.SetActive(false);
        var log = new System.Collections.Generic.List<string> { "capture\tday\tminute\train\tweights" };
        void Date(int day, int minute)
        {
            session.Clock.Restore(new GameDate(day), minute);
            game.Step(0);
            game.World.Root.SetActive(true);
        }
        void SetWeather(int season, int minute, bool rain)
        {
            for (int d = season * 90 + 19; d < season * 90 + 89; d++)
            {
                Date(d, minute);
                if (session.CityIsRaining == rain) return;
            }
            throw new InvalidOperationException("未找到目标天气");
        }
        void Record(string key)
        {
            log.Add(string.Join("\t", key, session.Clock.Today.TotalDays, session.Clock.MinuteOfDay,
                session.CityIsRaining, Shader.GetGlobalVector("_CitySeason").ToString("F2")));
        }
        var wheel = game.World.Places["life_community_ferris"].Root.transform;
        var fishing = game.World.Places["life_fishing"];
        var race = game.World.Root.GetComponentsInChildren<RaceTrackView>(true).First(r => r.Track.Id == "race_1");
        var baseline = Environment.GetEnvironmentVariable("PCSHOP_SEASON_BASELINE") == "1";
        var timings=new System.Collections.Generic.List<string> { "season\tview\tms_per_render" };
        for (int season = 0; season < (baseline ? 1 : 4); season++)
        {
            string prefix = (season + 1).ToString("00") + "/";
            SetWeather(season,554,false);
            var oldTownYard = new Vector3(-438.2376f,2.5f,-527.1912f);
            Shot(cam,prefix+"01",oldTownYard,210.7277f,34.4f,16,1280);
            Record(prefix+"01");
            if (Environment.GetEnvironmentVariable("PCSHOP_TOWN_ORBIT") == "1")
            {
                for (int frame = 0; frame < 48; frame++)
                {
                    float yaw = 210.7277f + 30f * Mathf.Sin(frame * Mathf.PI / 24f);
                    Shot(cam,prefix+"orbit/"+frame.ToString("00"),oldTownYard,yaw,34.4f,16,640);
                }
            }
            SetWeather(season,630,false);
            for (int i = 1; i < 4; i++)
            {
                var site = game.World.Places[Sites[i].id];
                var center = site.Root.transform.TransformPoint(new Vector3(0,2.2f,(float)site.Place.Depth*.25f));
                Shot(cam,prefix+(i+1).ToString("00"),center,(float)site.Place.Heading+34,36,Sites[i].size,1280);
            }
            Shot(cam,prefix+"05",wheel.Find("FerrisWheel").position,wheel.eulerAngles.y+20,29,54,1280);
            SetWeather(season,554,false);
            Shot(cam,prefix+"06",fishing.Root.transform.TransformPoint(new Vector3(0,1,(float)fishing.Place.Depth*.48f)),(float)fishing.Place.Heading+34,36,16,1280);
            SetWeather(season,630,false);
            Shot(cam,prefix+"07",race.transform.TransformPoint(race.Track.Tier==0?new Vector3(-35,1,-19):new Vector3(-10,1,0)),154,36,26,1280);
            // Recovered from the archived flight frame using the track islands and bridge intersections.
            cam.orthographic=false;
            cam.fieldOfView=53.88f;
            cam.transform.SetPositionAndRotation(new Vector3(-1.30f,1052.47f,141.51f),Quaternion.Euler(78.212f,.323f,0));
            Save(cam,prefix+"08",1280);

            Record(prefix+"08");
            if (Environment.GetEnvironmentVariable("PCSHOP_SEASON_PERF")=="1")
            {
                timings.Add($"{season+1}\taerial\t{TimeCamera(cam):F3}");
                var site=game.World.Places[Sites[1].id];
                var center=site.Root.transform.TransformPoint(new Vector3(0,2.2f,(float)site.Place.Depth*.25f));
                Shot(cam,prefix+"02",center,(float)site.Place.Heading+34,36,Sites[1].size,1280);
                timings.Add($"{season+1}\tstreet\t{TimeCamera(cam):F3}");
            }
            if (baseline) continue;
            foreach (var weather in new[]{(minute:630,rain:true,name:"rain"),(minute:1260,rain:false,name:"night")})
            {
                SetWeather(season,weather.minute,weather.rain);
                var site = game.World.Places[Sites[1].id];
                var center = site.Root.transform.TransformPoint(new Vector3(0,2.2f,(float)site.Place.Depth*.25f));
                Shot(cam,prefix+weather.name,center,(float)site.Place.Heading+34,36,Sites[1].size,960);
                Record(prefix+weather.name);
            }
            // Start spring at the next year boundary so the previous day is a real winter date.
            int firstDay = season == 0 ? 360 : season * 90;
            Date(firstDay - 1, 630);
            Record(prefix+"previous-season");
            for (int day=0;day<=10;day++)
            {
                Date(firstDay + day,630);
                Record(prefix+"transition");
                if (day!=0 && day!=4 && day!=9) continue;
                var site=game.World.Places[Sites[1].id];
                var center=site.Root.transform.TransformPoint(new Vector3(0,2.2f,(float)site.Place.Depth*.25f));
                Shot(cam,prefix+"transition-"+(day+1).ToString("00"),center,(float)site.Place.Heading+34,36,Sites[1].size,960);
            }
        }
        File.WriteAllLines(Path.Combine(Output,"clock.tsv"),log);
        if(timings.Count>1) File.WriteAllLines(Path.Combine(Output,"render-timing.tsv"),timings);
        Debug.Log($"SEASON_CAPTURE baked={baked} dates={log.Count-1}");
        EditorApplication.Exit(0);
    }

    // Compare identical fixed views after warm-up. The readback after each series
    // waits for the GPU. PNG encoding and asset loading are outside the timing.
    private static double TimeCamera(Camera camera)
    {
        var target=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var previousTarget=camera.targetTexture;
        var previousActive=RenderTexture.active;
        var pixel=new Texture2D(1,1,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture=target;
            void Drain(){RenderTexture.active=target;pixel.ReadPixels(new Rect(0,0,1,1),0,0);}
            for(int i=0;i<4;i++) camera.Render();
            Drain();
            var series=new double[5];
            for(int run=0;run<series.Length;run++)
            {
                var elapsed=System.Diagnostics.Stopwatch.StartNew();
                for(int i=0;i<12;i++) camera.Render();
                Drain();
                series[run]=elapsed.Elapsed.TotalMilliseconds/12;
            }
            Array.Sort(series);
            return series[2];
        }
        finally
        {
            camera.targetTexture=previousTarget;
            RenderTexture.active=previousActive;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(pixel);
        }
    }
}