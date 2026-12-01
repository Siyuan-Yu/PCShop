// 在独立项目副本中临时放入 Assets/Editor，使用 Unity -executeMethod ScenePropReviewOnce.Run。输出位于 work/prop-review。
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using PCShopSell.Game;
using PCShopSell.Game.Runtime;
using PCShopSell.Core.Home;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Session;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[InitializeOnLoad]
static class ScenePropReviewOnce
{
    const string Work = "work/prop-review";
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static string Folder => Path.GetFullPath(Work+"/shots");
    static ScenePropReviewOnce(){EditorApplication.update+=Tick;}
    static void Tick()
    {
        if(EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(Work+"/request"))
        {
            File.Delete(Work+"/request");
            Directory.CreateDirectory(Folder);
            SessionState.SetBool("pcshop.capture.props",true);
            EditorApplication.EnterPlaymode();
        }
        if(!EditorApplication.isPlaying || !SessionState.GetBool("pcshop.capture.props",false))return;
        SessionState.SetBool("pcshop.capture.props",false);
        EditorApplication.delayCall+=Begin;
    }
    public static void Run() { Directory.CreateDirectory(Folder); SessionState.SetBool("pcshop.capture.props",true); EditorApplication.EnterPlaymode(); }
    static void Fail(Exception e){File.WriteAllText(Work+"/capture-error.txt",e.ToString());EditorApplication.ExitPlaymode(); if(Application.isBatchMode) EditorApplication.delayCall+=()=>EditorApplication.Exit(File.Exists(Work+"/captured")?0:1);}
    static void Begin()
    {
        try
        {
            SaveStore.DirectoryOverride=Path.GetFullPath(Work+"/isolated");
            var g=Object.FindObjectOfType<GameController>() ?? new GameObject("实机取景").AddComponent<GameController>();
            g.Bootstrap(true,914);
            typeof(GameController).GetMethod("EnterGame",Flags).Invoke(g,new object[]{(Action)(()=>
            {
                try
                {
                    var s=(GameSession)typeof(GameController).GetMethod("NewSession",Flags).Invoke(g,new object[]{(ulong?)914});
                    typeof(GameController).GetMethod("StartSession",Flags).Invoke(g,new object[]{s,0,null});
                    EditorApplication.delayCall+=()=>{try{Shoot(g,s);}catch(Exception e){Fail(e);}};
                }catch(Exception e){Fail(e);}
            })});
        }catch(Exception e){Fail(e);}
    }
    static void Shoot(GameController g,GameSession s)
    {
        g.enabled=false;s.EventsEnabled=false;s.DebugRentStarterShop(true);
        s.Clock.Restore(s.Clock.Today,720);
        s.Leave();s.ArriveAtNode(s.MainShop.Place.NodeId);s.Enter(s.MainShop.Place);
        var layout=s.MainShop.Layout;layout.Clear();
        void Place(string id,float x,float z,string kind=null) => layout.Add(new PlacedFurniture{Id=id,X=x,Z=z,Item=kind});
        Place("shelf",1.05f,5.6f,"gpu"); Place("rack_strong",2.72f,5.6f,"produce");
        Place("shelf",4.40f,5.6f,"pet_supplies");Place("shelf",6.04f,5.6f,"clothing_0");
        Place("pet_house_small",5.3f,3.67f);Place("shop_bench",1.06f,3.85f);
        Place("used_buydesk",2.56f,3.85f);Place("used_repairbench",1.04f,2.1f);
        Place("model_paintbench",2.54f,2.1f);
        foreach(var p in PartCatalog.InCategory(PartCategory.Gpu))s.PlayerShop.Stock.ForceAdd(p,3);
        foreach(var id in new[]{"produce:rice","produce:egg","produce:veg","produce:tofu","pet:catfood","pet:dogfood","pet:treat","clothing:cotton_short","clothing:sport_basic","clothing:shirt"})
            s.PlayerShop.Stock.ForceAddGoods(id,3);
        typeof(GameSession).GetMethod("UpdateShopFit",Flags).Invoke(s,null);
        typeof(GameController).GetMethod("SyncViews",Flags).Invoke(g,new object[]{.03f,true});
        g.SnapCamera();
        g.Interior.Update(s,.05f,1);
        foreach(var canvas in g.Ui.Canvases)canvas.gameObject.SetActive(false);
        var cam=g.Cam;cam.orthographic=true;cam.nearClipPlane=.03f;cam.farClipPlane=1800;
        var origin=ShopInteriorView.Origin;
        void Room(string name,Vector3 target,float scale,float pitch,float yaw)
        {
            cam.transform.rotation=Quaternion.Euler(pitch,yaw,0);
            cam.transform.position=origin+target-cam.transform.forward*18;cam.orthographicSize=scale;
            var hidden=new List<Renderer>();
            void Hide(Renderer r){if(r.enabled){r.enabled=false;hidden.Add(r);}}
            if(name!="店内全景")
            {
                foreach(var r in Object.FindObjectsOfType<Renderer>())
                {
                    var b=r.bounds;
                    if(b.max.z<origin.z+1.3f && b.max.y>origin.y+.05f) Hide(r);
                }
                var owner=(GameObject)typeof(ShopInteriorView).GetField("_owner",Flags).GetValue(g.Interior);
                foreach(var r in owner.GetComponentsInChildren<Renderer>())Hide(r);
                foreach(var prop in Object.FindObjectsOfType<PlacedVisual>())
                {
                    int n=prop.Index;
                    bool obscure=name=="货架"?n>=4:name=="代养区"?(n>=5):name=="装机与鉴定"?(n==4 || n>=7):false;
                    if(obscure)foreach(var r in prop.GetComponentsInChildren<Renderer>())Hide(r);
                }
            }
            try { Image(cam,name,1280,820); }
            finally { foreach(var r in hidden)r.enabled=true; }
        }
        Room("店内全景",new Vector3(3.9f,.55f,3.6f),4.4f,35,36);
        Room("代养区",new Vector3(5.3f,.22f,3.65f),1.58f,32,34);
        Room("货架",new Vector3(3.55f,1.01f,5.6f),2.08f,18,8);
        Room("装机与鉴定",new Vector3(1.83f,.75f,3.83f),1.01f,28,20);
        Room("修复与喷漆",new Vector3(1.78f,.72f,2.07f),1.01f,28,20);
        // Photograph every catalog entry with the same runtime mesh, shader and camera.
        cam.nearClipPlane=.03f;
        var art=new GameObject("模型近摄").transform;
        art.position=origin+new Vector3(35,5,0);
        var table=GameObject.CreatePrimitive(PrimitiveType.Cube);
        table.transform.SetParent(art,false);table.transform.localPosition=new Vector3(0,-.07f,0);table.transform.localScale=new Vector3(25,.10f,25);
        table.GetComponent<Renderer>().sharedMaterial=Mats.Lit(new Color(.78f,.70f,.57f));
        var index=File.ReadAllLines(Directory.GetFiles("docs/art-direction/concept","图件索引.tsv",SearchOption.AllDirectories).First());
        var counts=new List<string>();
        for(int i=1;i<index.Length;i++)
        {
            var cols=index[i].Split('\t');int n=int.Parse(cols[0]);string id=cols[3];GameObject model;
            if(n<=53)
            {
                var furniture=FurnitureCatalog.Get(id);
                if(furniture==null)continue; // 历史概念图可包含已下架的家具。
                model=FurnitureVisuals.Build(art,furniture,false);
            }
            else if(n==195)
            {
                model=new GameObject("整机");model.transform.SetParent(art,false);
                var fixtures=typeof(FurnitureVisuals).Assembly.GetType("PCShopSell.Game.Runtime.ShopFixtures");
                var slots=(System.Collections.IList)fixtures.GetMethod("BuildPcDesk").Invoke(null,new object[]{model.transform,Vector3.zero,0});
                var first=(GameObject)slots[0].GetType().GetField("Root").GetValue(slots[0]);
                first.transform.SetParent(art,false);Object.DestroyImmediate(model);model=first;
            }
            else
            {
                if(n>=187)id="used:"+(n-187);
                var prefab=Resources.Load<GameObject>("SceneProps/"+id.Replace(':','_'));
                if(prefab==null)throw new Exception("缺失模型 "+id);
                model=Object.Instantiate(prefab,art,false);
            }
            var renderers=model.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();
            if(renderers.Length==0)throw new Exception("无可见网格 "+id);
            Bounds bounds=renderers[0].bounds;foreach(var renderer in renderers)bounds.Encapsulate(renderer.bounds);
            var q=Quaternion.Euler(27,35,0);cam.transform.rotation=q;cam.transform.position=bounds.center-cam.transform.forward*12;
            Vector3 ext=bounds.extents;float half=0;
            for(int j=0;j<8;j++)
            {
                var corner=Quaternion.Inverse(q)*Vector3.Scale(ext,new Vector3((j&1)==0?-1:1,(j&2)==0?-1:1,(j&4)==0?-1:1));
                half=Mathf.Max(half,Mathf.Max(Mathf.Abs(corner.x),Mathf.Abs(corner.y)));
            }
            cam.orthographicSize=Mathf.Max(.1f,half*1.06f);
            table.transform.position=new Vector3(bounds.center.x,bounds.min.y-.052f,bounds.center.z);
            Image(cam,n.ToString("000"),400,400);
            counts.Add(n+"\t"+id+"\t"+renderers.Length);
            Object.DestroyImmediate(model);
        }
        File.WriteAllLines(Work+"/captures.tsv",counts);
        Object.DestroyImmediate(art.gameObject);
        File.WriteAllText(Work+"/captured",counts.Count.ToString());
        EditorApplication.ExitPlaymode(); if(Application.isBatchMode) EditorApplication.delayCall+=()=>EditorApplication.Exit(File.Exists(Work+"/captured")?0:1);
    }
    static void Image(Camera cam,string name,int width,int height)
    {
        var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
        var old=RenderTexture.active;var previous=cam.targetTexture;
        var tex=new Texture2D(width,height,TextureFormat.RGB24,false);
        try
        {
            cam.aspect=(float)width/height;cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,width,height),0,0,false);tex.Apply();
            File.WriteAllBytes(Path.Combine(Folder,name+".png"),tex.EncodeToPNG());
        }
        finally{cam.targetTexture=previous;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(tex);}
    }
}
