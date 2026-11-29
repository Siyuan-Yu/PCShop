using System;
using System.IO;
using PCShopSell.Game;
using PCShopSell.Game.Runtime;
using UnityEditor;
using UnityEngine;

// Copy beside TownMatchCamera.cs in the isolated review project's Editor folder.
public static partial class TownMatchCamera
{
    private static readonly string[] VenueIds = {
        "pachinko","claw","poker","ktv","restaurant","bar","court","oldmarket",
        "billiards","cinema_community","ktv_tier2","restaurant_tier2","bar_tier2","court_mid",
        "cinema_park","ktv_tier3","restaurant_tier3","bar_tier3","fitness",
        "ktv_tier4","restaurant_tier4","bar_tier4","golf"
    };
    // Landmarks read on 425 x 239 copies of the model sheets: left/right street-facing
    // parapet corners and left rear corner. Courts use the inside of the painted boundary.
    private static readonly (Vector2 left,Vector2 right,Vector2 rear)[] Artwork = {
        (new(140,139),new(326,78),new(67,67)),(new(122,133),new(283,75),new(52,65)),
        (new(120,127),new(260,78),new(61,66)),(new(141,130),new(327,66),new(66,57)),
        (new(136,144),new(325,77),new(66,68)),(new(135,150),new(325,82),new(64,74)),
        (new(178,175),new(287,138),new(107,100)),(new(169,203),new(330,147),new(75,104)),
        (new(152,129),new(322,68),new(82,59)),(new(152,139),new(319,78),new(84,73)),
        (new(148,127),new(311,66),new(82,60)),(new(151,136),new(320,76),new(83,66)),
        (new(144,137),new(300,82),new(78,72)),(new(169,188),new(313,139),new(79,106)),
        (new(151,129),new(317,67),new(85,63)),(new(152,111),new(315,48),new(84,44)),
        (new(142,120),new(305,60),new(79,54)),(new(150,126),new(317,67),new(81,60)),
        (new(170,190),new(309,142),new(81,104)),(new(154,113),new(322,52),new(82,46)),
        (new(152,122),new(320,61),new(82,57)),(new(151,129),new(319,73),new(81,62)),
        (new(142,187),new(282,143),new(95,144))
    };

    private static void MatchPainting(Camera cam,int index,PlaceVisual site,string tag)
    {
        var p=site.Place;var marks=Artwork[index];
        float w=(float)p.Width,d=(float)p.Depth,z=0,y;
        if(p.Business=="venue_court"){w-=1.6f;d-=.97f;z=.47f;y=.145f;}
        else if(p.Business=="venue_oldmarket"){z=-4;d+=6;y=.09f;}
        else if(p.Business=="venue_golf"){w=17;d=10;z=0;y=.10f;}
        else y=index<3?5.47f:CityArchitecture.VenueHeight(p)+(p.Tier==3?.81f:.76f);
        Vector2 x=(marks.right-marks.left)/w,back=(marks.rear-marks.left)/d;
        float px=Mathf.Sqrt(x.x*x.x+back.x*back.x),yaw=Mathf.Atan2(-back.x,x.x);
        float pitch=Mathf.Asin(Mathf.Clamp(-(x.y*Mathf.Sin(yaw)+back.y*Mathf.Cos(yaw))/px,-1,1));
        var rotation=Quaternion.Euler(pitch*Mathf.Rad2Deg,(float)p.Heading+yaw*Mathf.Rad2Deg,0);
        var a=site.Root.transform.TransformPoint(new Vector3(-w*.5f,y,z));
        var target=a+rotation*(new Vector3(212.5f-marks.left.x,marks.left.y-119.5f,0)/px);
        Shot(cam,tag+"-matched",target,(float)p.Heading+yaw*Mathf.Rad2Deg,pitch*Mathf.Rad2Deg,119.5f/px,1600);
        bool open=p.Business is "venue_court" or "venue_oldmarket" or "venue_golf";
        var points=new System.Collections.Generic.List<string>();
        float front=open&&p.Business!="venue_court"?-4:0;
        foreach(float level in new[]{.13f,open?.13f:y})
            foreach(float sx in new[]{-.5f,.5f})foreach(float end in new[]{front,(float)p.Depth})
            {
                var world=site.Root.transform.TransformPoint(new Vector3(sx*(float)p.Width,level,end));
                var vp=cam.WorldToViewportPoint(world);
                points.Add(Mathf.RoundToInt(vp.x*425)+"\t"+Mathf.RoundToInt((1-vp.y)*239));
            }
        File.WriteAllLines(Path.Combine(Output,tag+"-footprint.tsv"),points);
    }

    static partial void CaptureVenues(GameController game, ref bool handled)
    {
        handled = true;
        bool cached=game.World.Root.TryGetComponent<BakedCityMap>(out var map);
        if(Environment.GetEnvironmentVariable("PCSHOP_BAKED_REVIEW")=="1"&&!cached)
            throw new InvalidOperationException("复核没有载入预生成地图。");
        game.enabled = false;
        game.Session.EventsEnabled = false;
        game.Session.DebugRentStarterShop(computerScenario:true);
        game.Session.Leave();
        game.Session.Clock.Restore(game.Session.Clock.Today,630);
        game.Step(0);
        foreach (var canvas in game.Ui.Canvases) canvas.gameObject.SetActive(false);
        game.World.Root.SetActive(true);
        var cam = game.Cam;
        cam.nearClipPlane=.08f; cam.farClipPlane=2500; cam.aspect=16f/9;
        for(int i=0;i<VenueIds.Length;i++)
        {
            var id="life_"+VenueIds[i];
            var visual=game.World.Places[id];
            var site=visual.Root.transform;
            var p=visual.Place;
            game.Session.ArriveAtNode(p.NodeId);
            game.Step(.03f);
            game.SnapCamera();
            if(!site.gameObject.activeInHierarchy) throw new InvalidOperationException("地点未显示 "+id);
            game.World.SetVenueFocus(null);
            var center=site.TransformPoint(new Vector3(0,2.3f,(float)p.Depth*.34f));
            float size=Mathf.Clamp((float)Math.Max(p.Width,p.Depth)*.62f,9,60);
            string tag=(i+1).ToString("00")+"-"+id;
            Shot(cam,tag,center,(float)p.Heading+32,36,size,1280);
            Shot(cam,tag+"-reverse",center,(float)p.Heading-42,28,size*.88f,960);
            MatchPainting(cam,i,visual,tag);
            if(cached)
            {
                Shot(cam,tag+"-district",center,(float)p.Heading+32,43,size*1.68f,960);
                for(int frame=0;frame<=12;frame++)
                {
                    float t=frame/12f;
                    Shot(cam,tag+"-orbit-"+frame.ToString("00"),center,(float)p.Heading+Mathf.Lerp(32,-42,t),
                        Mathf.Lerp(36,28,t),size*Mathf.Lerp(1,.88f,t),512);
                }
            }
            if(visual.VenueInterior!=null)
            {
                game.World.SetVenueFocus(id);
                var room=site.TransformPoint(new Vector3(0,1.15f,(float)p.Depth*.47f));
                Shot(cam,tag+"-room",room,(float)p.Heading+16,42,size*.69f,1280);
                if(p.Business=="venue_ktv"||p.Business=="venue_bar"||p.Business=="venue_cinema")
                {
                    float x=p.Business=="venue_cinema"?-1.65f:0;
                    float z=(float)p.Depth*(p.Business=="venue_bar"?.8f:.69f);
                    var furnishing=site.TransformPoint(new Vector3(x,1.35f,z));
                    Shot(cam,tag+"-detail",furnishing,(float)p.Heading+24,27,Mathf.Min(5.75f,size*.5f),1280,16);
                }
                if(i==2)
                    Shot(cam,tag+"-cellar",site.TransformPoint(new Vector3(.1f,-1.48f,(float)p.Depth*.70f)),(float)p.Heading+10,66,3.8f,1280);
                game.World.SetVenueFocus(null);
            }
        }
        File.WriteAllText(Path.Combine(Output,"capture.txt"),"Unity "+Application.unityVersion+" / "+SystemInfo.graphicsDeviceType
            +" / 10:30 / seed 914 / "+(cached?"map v"+map.Version+" "+map.SourceHash:"runtime geometry"));
        EditorApplication.Exit(0);
    }
}
