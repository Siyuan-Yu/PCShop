using System;
using System.IO;
using System.Reflection;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using PCShopSell.Game;
using PCShopSell.Game.Runtime;
using UnityEditor;
using UnityEngine;

public static partial class TownMatchCamera
{
    static partial void CaptureLeisureRooms(GameController game, ref bool handled)
    {
        handled = true;
        game.enabled = false;
        string[] names = {
            "01-pachinko","02-claw","03-poker","04-ktv","05-restaurant","06-bar",
            "09-billiards","10-cinema_community","11-ktv_tier2","12-restaurant_tier2","13-bar_tier2",
            "15-cinema_park","16-ktv_tier3","17-restaurant_tier3","18-bar_tier3",
            "20-ktv_tier4","21-restaurant_tier4","22-bar_tier4"};
        var map = game.World.Root.GetComponent<BakedCityMap>();
        if (Environment.GetEnvironmentVariable("PCSHOP_BAKED_REVIEW")=="1" && map==null)
            throw new InvalidOperationException("没有载入预生成地图。");
        File.WriteAllText(Path.Combine(Output,"场景来源.txt"),"Unity "+Application.unityVersion+" / "+SystemInfo.graphicsDeviceType+
            (map==null?" / 实时生成":" / 预生成地图 v"+map.Version+" / "+map.SourceHash));
        var start = typeof(GameController).GetMethod("StartSession",BindingFlags.NonPublic|BindingFlags.Instance);
        foreach(bool districtActivity in new[]{false,true})
        foreach (string name in names)
        {
            var site=game.World.Places["life_"+name.Substring(3)];
            var place=site.Place;
            bool tableGame=place.Business is "venue_cinema" or "venue_poker" or "venue_billiards";
            if(districtActivity && !tableGame && (place.Tier==0 || place.Business is not ("venue_bar" or "venue_ktv" or "venue_restaurant")))continue;
            int minute=place.Tier==0 || districtActivity ? place.Business switch {
                "venue_ktv"=>1070, "venue_restaurant"=>900, "venue_bar"=>1110, _=>630 } : 630;
            if(districtActivity && tableGame)minute=place.Business=="venue_poker"?1200:840;
            bool activity=minute!=630;
            bool arcade=place.Id==CityLifeCatalog.PachinkoVenue || place.Id==CityLifeCatalog.ClawVenue;
            bool visit=activity || arcade;
            var session=GameSession.CreateCityLifePreset(game.City,"solo");
            if(districtActivity)
                typeof(GameSession).GetMethod("GrantDistrictAccess",BindingFlags.NonPublic|BindingFlags.Instance)
                    .Invoke(session,new object[]{place.Tier});
            session.Leave();
            start.Invoke(game,new object[]{session,0,null});
            session.Clock.Restore(new GameDate(visit?21:0),visit?minute-150:minute);
            if(visit)session.AdvanceClock(150);
            session.ArriveAtNode(place.NodeId);
            if(districtActivity)
            {
                // Bartenders have different shift starts and commutes across districts.
                for(int wait=0;session.ClosedReason(place)!=null && wait<240;wait+=10)
                    session.AdvanceClock(10);
            }
            if(visit && !session.Enter(place))throw new InvalidOperationException("无法进场 "+place.Name+" "+session.ClosedReason(place));
            if(arcade)
            {
                bool started=place.Id==CityLifeCatalog.PachinkoVenue
                    ? session.BuyPachinkoBead(0) && session.StartPachinkoMachine(1)
                    : session.SelectVenueService("leisure_claw",0,walkInCompanions:Array.Empty<string>());
                if(!started)throw new InvalidOperationException("复拍时机台未开局 "+place.Name);
            }
            else if(activity)
            {
                string service=place.Business=="venue_restaurant"?"dinner":place.Business.Substring(6);
                if(tableGame)service=place.Business=="venue_cinema"?"leisure_cinema_comedy_"+(place.Tier==1?"community":"park"):"leisure_"+service;
                else if(place.Tier>0)service+="_tier"+(place.Tier+1);
                // 复核档的初始条件为许明已在店内。扣款、开场、分座与动作走普通到店服务。
                var guest=session.CityPersonState("life_ming");
                guest.LocationPlaceId=place.Id;guest.Route=null;guest.Task=CityPersonTask.Leisure;
                var companions=place.Business=="venue_poker"?Array.Empty<string>():new[]{guest.PersonId};
                if(!session.SelectVenueService(service,0,walkInCompanions:companions) ||
                    session.RunningCityActivity?.Participants.Length!=companions.Length)
                    throw new InvalidOperationException("复拍活动未开始 "+place.Name+" "+session.VenueServiceBlocker(service,0,walkInCompanions:companions));
            }
            game.Step(.03f);game.SnapCamera();game.Step(.35f);game.SnapCamera();
            foreach(var canvas in game.Ui.Canvases)canvas.gameObject.SetActive(false);
            game.World.Root.SetActive(true);game.World.SetVenueFocus(place.Id);
            var room=site.VenueInterior.transform;
            if(!room.gameObject.activeInHierarchy)throw new InvalidOperationException("室内未启用 "+place.Name);
            var cam=game.Cam;
            cam.nearClipPlane=.08f;cam.farClipPlane=2500;cam.orthographic=true;
            if(districtActivity)
            {
                CaptureActors(cam,place,room,name);
                continue;
            }
            cam.aspect=activity?1.6f:16f/9;
            cam.orthographicSize=activity?Mathf.Max(7,(float)place.Width*.46f):
                Mathf.Clamp((float)Math.Max(place.Width,place.Depth)*.62f,9,60)*.69f;
            cam.transform.rotation=Quaternion.Euler(activity?39:42,(float)place.Heading+(activity?15:16),0);
            var focus=room.TransformPoint(new Vector3(0,activity?.9f:1.15f,(float)place.Depth*(activity?.43f:.47f)));
            if(name=="12-restaurant_tier2")
            {
                // 用剖面四角对齐定稿中裁切后的邻里餐厅。
                cam.orthographicSize/=1.030f;
                focus+=(cam.transform.up*10-cam.transform.right*10.5f)*cam.orthographicSize/225;
            }
            cam.transform.position=focus-cam.transform.forward*Mathf.Max(30,cam.orthographicSize*2.6f);
            using(var corners=new StreamWriter(Path.Combine(Output,name+"-corners.tsv")))
            {
                float height=place.Business=="venue_cinema"?4.25f:3.18f;
                foreach(float y in new[]{.09f,height})
                foreach(float x in new[]{-.5f,.5f})
                foreach(float z in new[]{0f,1f})
                {
                    var vertex=cam.WorldToViewportPoint(room.TransformPoint(new Vector3((float)place.Width*x,y,(float)place.Depth*z)));
                    corners.WriteLine(FormattableString.Invariant($"{vertex.x:F6}\t{1-vertex.y:F6}"));
                }
            }
            RoomPhoto(cam,name,activity?1440:1280,activity?900:720);
            if(arcade)
            {
                cam.aspect=1.6f;cam.orthographicSize=2.55f;
                cam.transform.rotation=Quaternion.Euler(26,(float)place.Heading+32,0);
                var operatorPosition=room.TransformPoint(new Vector3(place.Id==CityLifeCatalog.PachinkoVenue?0:-1.65f,
                    1.1f,(float)place.Depth-3.16f));
                cam.transform.position=operatorPosition-cam.transform.forward*5.2f;
                RoomPhoto(cam,name+"-actors",960,600);
            }
            if(!activity)continue;
            CaptureActors(cam,place,room,name);
        }
        EditorApplication.Exit(0);
    }

    private static void CaptureActors(Camera cam,Place place,Transform room,string name)
    {
        Vector3 Actor(int seat)
        {
            LeisureRoomLayout.TrySpot(place,seat,out var s);
            return room.TransformPoint(new Vector3(s.X,s.Floor+.8f,s.Z));
        }
        cam.aspect=1.6f;cam.orthographicSize=2.55f;
        float angle=place.Business switch {"venue_bar"=>50,"venue_poker"=>92,"venue_cinema"=>152,"venue_restaurant"=>87,_=>24};
        cam.transform.rotation=Quaternion.Euler(place.Business=="venue_poker"?37:26,(float)place.Heading+angle,0);
        cam.transform.position=(Actor(0)+Actor(1))*.5f-cam.transform.forward*5.2f;
        RoomPhoto(cam,name+"-actors",960,600);
    }

    private static void RoomPhoto(Camera cam,string name,int w,int h)
    {
        var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var previous=RenderTexture.active;
        var original=cam.targetTexture;
        var image=new Texture2D(w,h,TextureFormat.RGB24,false);
        try
        {
            cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;
            image.ReadPixels(new Rect(0,0,w,h),0,0);image.Apply();
            File.WriteAllBytes(Path.Combine(Output,name+".jpg"),image.EncodeToJPG(94));
        }
        finally
        {
            cam.targetTexture=original;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
