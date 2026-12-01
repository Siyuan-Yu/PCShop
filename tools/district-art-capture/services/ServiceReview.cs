using System;
using System.IO;
using System.Linq;
using PCShopSell.Game;
using PCShopSell.Game.Runtime;
using UnityEditor;
using UnityEngine;

public static partial class TownMatchCamera
{
    // Three roof corners traced on each approved working concept at 425 × 239.
    // Camera-only registration; the normal fixed-angle view is always captured separately.
    private static void PhotographStationConcept(Camera camera, PlaceVisual site)
    {
        var p=site.Place;
        (Vector2 left,Vector2 right,Vector2 rear) corners;
        switch(p.Id)
        {
            case "metro_b": corners=(new(170,147),new(326,100),new(88,86));break;
            case "metro_community": corners=(new(171,145),new(330,106),new(91,83));break;
            case "metro_center": corners=(new(178,147),new(327,101),new(91,88));break;
            case "metro_park": corners=(new(167,139),new(335,95),new(79,85));break;
            case "metro_expo": corners=(new(163,129),new(324,84),new(87,82));break;
            case "metro_luxury": corners=(new(168,124),new(323,86),new(85,77));break;
            case "metro_garden": corners=(new(154,134),new(325,95),new(84,79));break;
            default:return;
        }
        bool flat=p.Id=="metro_b"||p.Id=="metro_center"||p.Id=="metro_community";
        var roof=StreetWorldBuilder.StationCanopyLayout(p.Id,(float)p.Width,(float)p.Depth);
        float width=roof.width,depth=roof.depth;
        float height=roof.top+(flat?depth*.5f*Mathf.Sin(3*Mathf.Deg2Rad):0);
        var across=(corners.right-corners.left)/width;
        var back=(corners.rear-corners.left)/depth;
        float scale=Mathf.Sqrt(across.x*across.x+back.x*back.x),angle=Mathf.Atan2(-back.x,across.x);
        float pitch=Mathf.Asin(Mathf.Clamp(-(across.y*Mathf.Sin(angle)+back.y*Mathf.Cos(angle))/scale,-1,1))*Mathf.Rad2Deg;
        float yaw=(float)p.Heading+angle*Mathf.Rad2Deg;
        var corner=site.Root.transform.TransformPoint(new Vector3(-width*.5f,height,roof.centerZ-depth*.5f));
        var focus=corner+Quaternion.Euler(pitch,yaw,0)*new Vector3(212.5f-corners.left.x,corners.left.y-119.5f,0)/scale;
        Shot(camera,p.Id+"-matched",focus,yaw,pitch,119.5f/scale,1440,Mathf.Max(12,207/scale));
    }

    static partial void CaptureServices(GameController game, ref bool handled)
    {
        handled = true;
        var camera = game.Cam;
        game.enabled = false;
        game.Session.EventsEnabled = false;
        game.Session.DebugRentStarterShop(computerScenario:true);
        game.Session.Leave();
        game.Session.Clock.Restore(game.Session.Clock.Today,630);
        game.Step(0);
        foreach (var canvas in game.Ui.Canvases) canvas.gameObject.SetActive(false);
        game.World.Root.SetActive(true);
        bool baked = game.World.Root.TryGetComponent<BakedCityMap>(out var map);
        if (!baked && Environment.GetEnvironmentVariable("PCSHOP_BAKED_REVIEW") == "1")
            throw new InvalidOperationException("未载入烘焙地图。");
        var ids = new[]{"hospital_outskirts","agency","metro_b","city_bank","metro_a",
            "hospital_community","agency_s_services","metro_community","metro_center","life_service","enterprise_service_center",
            "hospital_park","agency_s_sports","metro_park","metro_expo",
            "hospital_garden","agency_s_night","metro_luxury","metro_garden"};
        foreach (string id in ids)
        {
            var site=game.World.Places[id];
            var p=site.Place;
            game.Session.ArriveAtNode(p.NodeId);
            game.Step(.03f);
            game.SnapCamera();
            if (!site.Root.activeInHierarchy || camera.cullingMask == 0)
                throw new InvalidOperationException("场景未进入街景 "+id);
            if (!site.Root.GetComponentsInChildren<PlaceMarker>(true).Any(marker=>marker.PlaceId==id))
                throw new InvalidOperationException("找不到地点的交互标记 "+id);
            camera.nearClipPlane=.06f;
            camera.farClipPlane=2500;
            camera.aspect=16f/9;
            bool tower=id.StartsWith("hospital_") || id=="enterprise_service_center";
            var center=site.Root.transform.TransformPoint(new Vector3(0,tower?7.5f:2.35f,(float)p.Depth*.45f));
            float size=tower?13.8f:(float)Math.Max(p.Width,p.Depth)*.60f+1.1f;
            float yaw=(float)p.Heading;
            Shot(camera,id,center,yaw+32,32,size,1440,size*1.72f);
            Shot(camera,id+"-return",center,yaw-37,29,size,1024,size*1.72f);
            Shot(camera,id+"-wide",center,yaw+32,48,size*1.9f,1024);
            if(baked && Environment.GetEnvironmentVariable("PCSHOP_SERVICE_ORBIT")=="1")
            {
                PhotographStationConcept(camera,site);
                for(int i=0;i<=8;i++)
                    Shot(camera,id+"-orbit-"+i,center,yaw+Mathf.Lerp(32,-37,i/8f),Mathf.Lerp(32,29,i/8f),size,640,size*1.72f);
                if(id=="hospital_outskirts" || id=="agency_s_services" || id=="metro_expo" || id=="metro_garden")
                {
                    game.Session.Clock.Restore(game.Session.Clock.Today,1150);
                    game.Step(0);
                    Shot(camera,id+"-dusk",center,yaw+32,32,size,1024,size*1.72f);
                    game.Session.Clock.Restore(game.Session.Clock.Today,630);
                    game.Step(0);
                }
            }
        }
        File.WriteAllText(Path.Combine(Output,"capture.txt"),Application.unityVersion+" / "+SystemInfo.graphicsDeviceType+
            " / seed 914 / 10:30 / "+(baked?"map v"+map.Version+" "+map.SourceHash:"runtime"));
        EditorApplication.Exit(0);
    }
}
