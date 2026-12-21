using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using PCShopSell.Core.Session;
using PCShopSell.Game;
using PCShopSell.Game.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[InitializeOnLoad]
public static class SimpleStyleCapture
{
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    const string Pending="PCShop.SimpleStyleCapture";
    static string Output=>Environment.GetEnvironmentVariable("PCSHOP_CHARACTER_SHOTS");
    static SimpleStyleCapture(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false))EditorApplication.delayCall+=Capture;};}
    public static void Run(){ShaderUtil.allowAsyncCompilation=false;EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();}

    const int W=400,H=432;
    static void Photo(Camera cam,string name,int width=W,int height=H){
        var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var prev=RenderTexture.active;
        cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;
        var im=new Texture2D(width,height,TextureFormat.RGB24,false);
        im.ReadPixels(new Rect(0,0,width,height),0,0);im.Apply();
        File.WriteAllBytes(Path.Combine(Output,name+".jpg"),im.EncodeToJPG(95));
        UnityEngine.Object.DestroyImmediate(im);RenderTexture.active=prev;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
    }
    static GameObject Figure(Transform stage,string id)
    {
        string person=id,seed=id;
        int recruit=0;
        if(id.StartsWith("recruit_")){person=null;recruit=int.Parse(id.Substring(8));}
        if(id=="player_default")
        {
            var kind=typeof(Prims).Assembly.GetType("PCShopSell.Game.Runtime.FigureAppearance");
            return (GameObject)typeof(Prims).GetMethod("Figure",F,null,new[]{typeof(Transform),typeof(string),typeof(Color),typeof(Color),typeof(float),kind},null).Invoke(null,new object[]{stage,id,Color.gray,Color.white,1f,Enum.Parse(kind,"Player")});
        }
        return (GameObject)typeof(Prims).GetMethod("FigureForPerson",F).Invoke(null,new object[]{stage,id,ArtDirection.Hex("667667"),ArtDirection.Hex("E8AB82"),1f,person,seed,recruit});
    }
    // 用实际蒙皮后的三角面复核发尾。只在编辑器拍摄时运行，描边壳不参与相交判定。
    sealed class Sheet : IDisposable
    {
        readonly SkinnedMeshRenderer renderer;
        readonly Mesh baked=new Mesh();
        public readonly List<Vector3> v=new List<Vector3>();
        public readonly List<int> tri=new List<int>();
        public Sheet(SkinnedMeshRenderer renderer,bool hair,int lower=0)
        {
            this.renderer=renderer;
            var mesh=renderer.sharedMesh;
            var uv=new List<Vector2>();
            mesh.GetUVs(1,uv);
            // 只测会变形的裙片，剔除安全裤、袜子、鞋等本来就贴着腿的部件。
            Vector3[] folds=null;
            if(lower==1 && !hair && mesh.blendShapeCount>0)
            {
                folds=new Vector3[mesh.vertexCount];
                mesh.GetBlendShapeFrameVertices(0,0,folds,null,null);
            }
            var materials=renderer.sharedMaterials;
            for (int m=0;m<mesh.subMeshCount;m++)
            {
                float kind=materials[m].GetFloat("_SurfaceKind");
                bool skin=kind is 1 or 12 or 16 or 18;
                if(lower==1 ? skin != hair : lower==2 ? skin : hair ? kind!=2 : skin) continue;
                var a=mesh.GetTriangles(m);
                for(int i=0;i<a.Length;i+=3)
                {
                    if(uv.Count>0 && uv[a[i]].x>.5f)continue;
                    if(folds!=null && folds[a[i]].sqrMagnitude+folds[a[i+1]].sqrMagnitude+folds[a[i+2]].sqrMagnitude<1e-10f)continue;
                    tri.Add(a[i]);tri.Add(a[i+1]);tri.Add(a[i+2]);
                }
            }
        }
        public void Update(){renderer.BakeMesh(baked);baked.GetVertices(v);}
        public void Dispose()=>UnityEngine.Object.DestroyImmediate(baked);
    }

    // 输入为同一个 Visual 下的局部坐标。先将发束投到 XZ 格子，再检查衣服的三角面。
    static readonly List<int>[] cells=Enumerable.Range(0,32*32).Select(_=>new List<int>()).ToArray();
    static int Cell(float x)=>Mathf.Clamp(Mathf.FloorToInt(x*32)+16,0,31);
    static bool Pierce(Vector3 a,Vector3 b,Vector3 p,Vector3 q,Vector3 r)
    {
        var u=q-p;var v=r-p;var s=a-p;var d=b-a;
        var h=Vector3.Cross(d,v);
        float det=Vector3.Dot(h,u);
        if(Mathf.Abs(det)<1e-11f)return false;
        float x=Vector3.Dot(s,h)/det;
        if(x<0 || x>1)return false;
        var k=Vector3.Cross(s,u);
        float y=Vector3.Dot(d,k)/det;
        if(y<0 || x+y>1)return false;
        float t=Vector3.Dot(v,k)/det;
        return t>0 && t<1;
    }
    static int Contacts(Sheet hair,Sheet shirt,out Vector3 centre)
    {
        centre=Vector3.zero;
        hair.Update();shirt.Update();
        foreach(var list in cells)list.Clear();
        var v=hair.v;var t=hair.tri;
        float bottom=9,top=-9;
        foreach(int i in t)bottom=Mathf.Min(bottom,v[i].y);
        foreach(int j in shirt.tri)top=Mathf.Max(top,shirt.v[j].y);
        if(top<=bottom)return 0;
        for(int i=0;i<t.Count;i+=3)
        {
            var a=v[t[i]];var b=v[t[i+1]];var c=v[t[i+2]];
            if(a.y>top && b.y>top && c.y>top)continue;
            var lo=Vector3.Min(a,Vector3.Min(b,c));var hi=Vector3.Max(a,Vector3.Max(b,c));
            for(int x=Cell(lo.x);x<=Cell(hi.x);x++)
                for(int z=Cell(lo.z);z<=Cell(hi.z);z++)cells[x*32+z].Add(i);
        }
        int count=0;
        for(int i=0;i<shirt.tri.Count;i+=3)
        {
            var p=shirt.v[shirt.tri[i]];var q=shirt.v[shirt.tri[i+1]];var r=shirt.v[shirt.tri[i+2]];
            if(p.y<bottom && q.y<bottom && r.y<bottom)continue;
            var lo=Vector3.Min(p,Vector3.Min(q,r));var hi=Vector3.Max(p,Vector3.Max(q,r));
            for(int x=Cell(lo.x);x<=Cell(hi.x);x++)
            for(int z=Cell(lo.z);z<=Cell(hi.z);z++)
            foreach(int k in cells[x*32+z])
            {
                var a=v[t[k]];var b=v[t[k+1]];var c=v[t[k+2]];
                if(a.y>hi.y && b.y>hi.y && c.y>hi.y || a.y<lo.y && b.y<lo.y && c.y<lo.y)continue;
                if(Pierce(a,b,p,q,r)||Pierce(b,c,p,q,r)||Pierce(c,a,p,q,r)
                    ||Pierce(p,q,a,b,c)||Pierce(q,r,a,b,c)||Pierce(r,p,a,b,c))
                {
                    count++;
                    centre+=(a+b+c)/3;
                    goto NextFace;
                }
            }
            NextFace:;
        }
        if(count>0)centre/=count;
        return count;
    }

    static void MotionStudy(Transform stage,Camera cam,string list)
    {
        using var report=new StreamWriter(Path.Combine(Output,"contacts.csv"));
        report.WriteLine("role,mesh,shirt,action,frame,hits,x,y,z");
        var samples=(Environment.GetEnvironmentVariable("PCSHOP_ACTION_PHOTOS")??"").Split(' ');
        void Study(string key, int index=-1, string cut=null)
        {
            var fig=Figure(stage,index>=0?"player_default":key);
            var model=fig.GetComponent("PlayerCharacterModel");
            var type=model.GetType();
            if(index>=0)
            {
                type.GetMethod("SetLook",F).Invoke(model,new object[]{new PlayerIdentity{Hair=index}});
                if(cut!=null)type.GetMethod("Dress",F).Invoke(model,new object[]{cut,ArtDirection.Hex("85674B"),Color.gray,null,null});
            }
            type.GetMethod("HoldEyesOpen",F).Invoke(model,null);
            var m=fig.GetComponent<FigureMotion>();
            var mt=typeof(FigureMotion);
            var vis=fig.transform.Find("Visual");
            float scale=vis.localScale.y;
            var head=(SkinnedMeshRenderer)type.GetField(index>=0?"_hair":"_core",F).GetValue(model);
            var body=(SkinnedMeshRenderer)type.GetField("_top",F).GetValue(model);
            var legs=(SkinnedMeshRenderer)type.GetField("_legs",F).GetValue(model);
            int lower=Environment.GetEnvironmentVariable("PCSHOP_LOWER")=="1"?
                (legs.sharedMesh.GetBlendShapeIndex("SkirtStride")==1?1:2):0;
            using var hair=new Sheet(lower>0?legs:head,true,lower);
            using var shirt=new Sheet(lower==1?legs:body,false,lower);
            if(hair.tri.Count==0||shirt.tri.Count==0)throw new Exception(key+(lower>0?" 缺少下装检测网格":" 缺少发束或上装"));
            bool shoot=samples.Contains(key);
            void Shot(string name,int yaw,float center,float zoom,int size)
            {
                fig.transform.localRotation=Quaternion.Euler(0,180-yaw,0);
                cam.transform.position=fig.transform.position+Vector3.up*(center*scale)-Vector3.forward*30;
                cam.orthographicSize=zoom*scale;
                Photo(cam,key+"-"+name,size,Mathf.RoundToInt(size*1.08f));
            }
            if(shoot){Shot("face",0,1.347f,.224f,400);Shot("side",58,1.347f,.315f,400);}
            void Check(string action,int frame)
            {
                int n=Contacts(hair,shirt,out var p);
                report.WriteLine(FormattableString.Invariant($"{key},{(lower>0?legs:head).sharedMesh.name},{(lower==1?legs:body).sharedMesh.name},{action},{frame},{n},{p.x:F4},{p.y:F4},{p.z:F4}"));
                if(shoot && action!="rest")
                {
                    float center=m.Torso.TransformPoint(Vector3.up*1.228f).y-fig.transform.position.y;
                    if(lower>0)
                    {
                        Shot(action+frame,action=="walk"?146:action=="run"?113:action=="check"?15:action=="seat"?96:-40,center/scale-.664f,.555f,420);
                        return;
                    }
                    Shot(action+frame,action=="walk"?138:action=="run"?69:action=="check"?-45:action=="seat"?96:30,center/scale,.480f,340);
                }
            }
            m.LocomotionEnabled=true;m.ResetMotion();m.Advance(.035f);Check("rest",0);
            foreach(bool run in new[]{false,true})
            {
                mt.GetProperty("SportsLocomotion",F).SetValue(m,run);
                int steps=lower>0?36:12;
                for(int i=0;i<steps+steps/3;i++)
                {
                    fig.transform.position+=Vector3.right*(scale*(run?1.65f:.88f)/steps);
                    m.Advance((run? .415f:.78f)/steps);
                    if(i>=steps/3 && (lower>0||i%2==0))Check(run?"run":"walk",lower>0 ? i-steps/3 : i/2-2);
                }
            }
            mt.GetProperty("SportsLocomotion",F).SetValue(m,false);
            m.ResetMotion();
            foreach(string act in new[]{"Stocktake","Greet"})
            {
                var play=mt.GetMethod("PlayInteraction",F);
                if(!(bool)play.Invoke(m,new object[]{Enum.Parse(play.GetParameters()[0].ParameterType,act),null}))
                    throw new Exception("未进入动作 "+act);
                int frames=act=="Stocktake"?8:4;
                for(int i=0;i<frames*2;i++)
                {
                    m.Advance((act=="Stocktake"?1.42f:.65f)/(frames*2));
                    if(i%2==0)Check(act=="Stocktake"?"check":"greet",i/2);
                }
                m.ResetMotion();
            }
            for(int i=0;i<4;i++)
            {
                mt.GetMethod("SetFurnitureSeatPose",F).Invoke(m,new object[]{.45f,(i+1)/4f});
                m.Advance(.05f);Check("seat",i);
            }
            UnityEngine.Object.DestroyImmediate(fig);
        }
        foreach(string id in File.ReadAllLines(list))Study(id);
        if(Environment.GetEnvironmentVariable("PCSHOP_SKIP_HAIRS")==null)
        for(int i=0;i<PlayerIdentity.HairCount;i++)
        {
            if(Environment.GetEnvironmentVariable("PCSHOP_SELECTED_ONLY")=="1" && !samples.Contains("hair"+i))continue;
            Study("hair"+i,i);
            Study("winter"+i,i,"winter");
            Study("short"+i,i,"short");
            if(Environment.GetEnvironmentVariable("PCSHOP_COATS")=="1")
            {
                Study("long"+i,i,"long");
                Study("formal"+i,i,"formal");
            }
        }
        Debug.Log("SIMPLE_CAPTURE_DONE motion");
    }

    // 同一时钟连续推进 4 位角色。相机跟随移动，只输出编辑器复核用的序列帧。
    static void MotionReel(Transform stage,Camera cam)
    {
        const int rate=30, frames=240;
        var mt=typeof(FigureMotion);
        var seat=mt.GetMethod("SetFurnitureSeatPose",F);
        var play=mt.GetMethod("PlayInteraction",F);
        var sports=mt.GetProperty("SportsLocomotion",F);
        var motions=new FigureMotion[4];
        var models=new[]{"life_singer","life_teacher","player_default","player_default"};
        var scales=new float[4];
        for(int i=0;i<4;i++)
        {
            var actor=Figure(stage,models[i]);
            if(i>=2)
            {
                var model=actor.GetComponent("PlayerCharacterModel");
                var type=model.GetType();
                type.GetMethod("SetLook",F).Invoke(model,new object[]{new PlayerIdentity{Hair=i==2?30:24,HairRgb=i==2?0x654337:0x3A3043,Face=i==2?4:1,Eyes=i==2?1:9}});
                if(i==3)type.GetMethod("Dress",F).Invoke(model,new object[]{"winter",ArtDirection.Hex("47726D"),Color.gray,null,null});
            }
            motions[i]=actor.GetComponent<FigureMotion>();
            motions[i].LocomotionEnabled=true;
            motions[i].ResetMotion();
            sports.SetValue(motions[i],true);
            scales[i]=actor.transform.Find("Visual").localScale.y;
        }
        cam.aspect=2.5f;
        float mean=scales.Average();
        for(int f=0;f<frames;f++)
        {
            float t=(float)f/rate;
            float speed=Mathf.Lerp(1.10f,3.80f,Mathf.SmoothStep(0,1,(t-1.25f)/.5f))*(1-Mathf.SmoothStep(0,1,(t-2.8f)/.45f));
            float yaw=Mathf.Lerp(145,75,Mathf.SmoothStep(0,1,(t-.9f)/1.1f))
                -110*Mathf.SmoothStep(0,1,(t-2.7f)/1.1f)+127*Mathf.SmoothStep(0,1,(t-5.7f)/1.7f);
            float sit=Mathf.SmoothStep(0,1,(t-6.4f)/.75f);
            float full=1-Mathf.SmoothStep(0,1,(t-2.8f)/.7f)+Mathf.SmoothStep(0,1,(t-6f)/.65f);
            cam.orthographicSize=Mathf.Lerp(.699f,.969f,full)*mean;
            float center=0;
            for(int i=0;i<4;i++)
            {
                var m=motions[i];
                m.transform.localRotation=Quaternion.Euler(0,180-yaw,0);
                m.transform.position+=m.transform.forward*(speed*scales[i]/rate);
                if(f==115 || f==164)
                    play.Invoke(m,new object[]{Enum.Parse(play.GetParameters()[0].ParameterType,f==115?"Stocktake":"Greet"),null});
                if(f>=192)seat.Invoke(m,new object[]{.45f,sit});
                m.Advance(1f/rate);
                // 记录本帧位移后再移回横排，避免摄影机或其他演员影响下一步步态。
                center+=m.Torso.TransformPoint(Vector3.up*(1.125f-(.30f-.09f*sit)*full)).y*.25f;
            }
            var positions=motions.Select(m=>m.transform.position).ToArray();
            for(int i=0;i<4;i++)motions[i].transform.position=stage.position+Vector3.right*((i-1.5f)*(.74f+.37f*full)*mean);
            cam.transform.position=new Vector3(stage.position.x,center,stage.position.z-30);
            Photo(cam,"frame"+f.ToString("D3"),1400,560);
            for(int i=0;i<4;i++)motions[i].transform.position=positions[i];
        }
        Debug.Log("SIMPLE_CAPTURE_DONE reel");
    }

    static void Capture()
    {
        try
        {
            SessionState.SetBool(Pending,false);Directory.CreateDirectory(Output);SaveStore.DirectoryOverride=Path.Combine(Output,"临时存档");
            var game=new GameObject("全体人物复拍").AddComponent<GameController>();game.Bootstrap(false,914);game.enabled=false;game.Ui.CloseAllWindows();foreach(var c in game.Ui.Canvases)c.gameObject.SetActive(false);
            game.World.Root.SetActive(false);((Transform)typeof(GameController).GetField("_actors",F).GetValue(game)).gameObject.SetActive(false);
            RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.62f,.63f,.65f);RenderSettings.ambientIntensity=1;
            var lamps=UnityEngine.Object.FindObjectsOfType<Light>().Select(l=>(light:l,on:l.enabled)).ToArray();
            foreach(var pair in lamps){var l=pair.light;l.enabled=l.type==LightType.Directional&&l.name=="Sun";if(l.enabled){l.intensity=.9f;l.color=Color.white;l.transform.rotation=Quaternion.Euler(52,-22,0);}}
            var cam=game.Cam;cam.nearClipPlane=.1f;cam.farClipPlane=200;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=ArtDirection.Hex("F8F2E8");
            var data=cam.GetUniversalAdditionalCameraData();data.renderPostProcessing=false;data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var stage=new GameObject("全员样板").transform;stage.position=new Vector3(0,300,0);


            cam.orthographic=true;cam.transform.rotation=Quaternion.identity;cam.aspect=(float)W/H;
            if(Environment.GetEnvironmentVariable("PCSHOP_MOTION_REEL")=="1")
            {
                MotionReel(stage,cam);
                EditorApplication.Exit(0);return;
            }
            string study=Environment.GetEnvironmentVariable("PCSHOP_ACTION_LIST");
            if(!string.IsNullOrEmpty(study))
            {
                MotionStudy(stage,cam,study);
                if(Environment.GetEnvironmentVariable("PCSHOP_MOTION_REEL")=="after")MotionReel(stage,cam);
                EditorApplication.Exit(0);return;
            }
            void Frame(GameObject fig,string name,int angle){
                var portrait=fig.GetComponent("PlayerCharacterModel");
                portrait.GetType().GetMethod("HoldEyesOpen",F)?.Invoke(portrait,null);
                float scale=fig.transform.Find("Visual").localScale.y;
                bool wide=name.StartsWith("Turn") || name.StartsWith("Wide") || name.StartsWith("Back") || name.StartsWith("Profile");
                bool combo=name.StartsWith("Check");
                cam.orthographicSize=(combo ? .349f : wide ? .315f : .224f)*scale;
                cam.transform.position=stage.position+Vector3.up*((combo ? 1.305f : 1.347f)*scale)-Vector3.forward*30;
                fig.transform.localRotation=Quaternion.Euler(0,180-angle,0);
                Photo(cam,name);
            }
            var actor=Figure(stage,"player_default");
            var model=actor.GetComponent("PlayerCharacterModel");
            var set=model.GetType().GetMethod("SetLook",F);
            int[] palette={0x854538,0xC49569,0x655373,0x4F352B,0x384961,0xA09A95,0x834954};
            foreach(string field in new[]{"Face","Brows","Eyes","Hair"}){
                for(int index=0;index<(field=="Hair"?PlayerIdentity.HairCount:PlayerIdentity.FeatureCount);index++){
                    var look=new PlayerIdentity();
                    typeof(PlayerIdentity).GetField(field).SetValue(look,index);
                    set.Invoke(model,new object[]{look});
                    Frame(actor,field+index,0);
                    if(field=="Hair")
                    {
                        Frame(actor,"Turn"+index,58);
                        Frame(actor,"Wide"+index,0);
                        Frame(actor,"Back"+index,138);
                        var alternate=new PlayerIdentity{Hair=index,Face=(index*5+3)%12,Brows=4,Eyes=1,HairRgb=palette[index%palette.Length]};
                        set.Invoke(model,new object[]{alternate});
                        Frame(actor,"Check"+index,18);
                    }
                }
            }
            foreach(var x in new[]{(0,3,10,10),(2,8,1,6),(8,9,4,7),(5,6,3,25),(11,11,6,2),(10,4,8,28),(7,10,9,15),(1,5,7,4)}){
                var look=new PlayerIdentity{Face=x.Item1,Brows=x.Item2,Eyes=x.Item3,Hair=x.Item4};
                set.Invoke(model,new object[]{look});
                Frame(actor,"Mix"+x.Item1,35);
            }
            UnityEngine.Object.DestroyImmediate(actor);
            foreach(var id in new[]{"res_coder","life_singer","racer_0","res_grandpa","landlady","life_ning","res_baker","res_pupil","life_curator","keeper_farm","service_officer","life_chef","life_librarian","ake","life_ming","res_flower"}){
                var npc=Figure(stage,id);
                Frame(npc,id,0);
                Frame(npc,id+"-side",45);
                Frame(npc,"Profile-"+id,58);
                if(id=="life_singer")
                {
                    float scale=npc.transform.Find("Visual").localScale.y;
                    cam.orthographicSize=.431f*scale;
                    cam.transform.position=stage.position+Vector3.up*(1.174f*scale)-Vector3.forward*30;
                    foreach(int yaw in new[]{-35,0,70,145}){
                        npc.transform.localRotation=Quaternion.Euler(0,180-yaw,0);
                        Photo(cam,"wen"+yaw,600,648);
                    }
                }
                UnityEngine.Object.DestroyImmediate(npc);
            }
            var extra=Environment.GetEnvironmentVariable("PCSHOP_EXTRA_HEADS");
            if(!string.IsNullOrEmpty(extra))
            {
                foreach(string id in File.ReadAllLines(extra)){
                    var npc=Figure(stage,id);
                    Frame(npc,id,0);
                    Frame(npc,"Profile-"+id,58);
                    UnityEngine.Object.DestroyImmediate(npc);
                }
                var mirror=new AvatarPreview(creatorStage:1);
                int number=0;
                foreach(var x in new[]{(0,0,0,0),(1,5,9,24),(6,4,3,3),(9,7,10,7),(7,10,2,12),(4,6,8,26)})
                {
                    var look=new PlayerIdentity{Face=x.Item1,Brows=x.Item2,Eyes=x.Item3,Hair=x.Item4};
                    typeof(AvatarPreview).GetMethod("SetCreatorAppearance",F).Invoke(mirror,new object[]{look,look.StarterOutfit,-12f});
                    var zoom=typeof(AvatarPreview).GetField("CreatorFaceZoom",F).GetRawConstantValue();
                    typeof(AvatarPreview).GetMethod("RenderCreatorFrame",F).Invoke(mirror,new[]{zoom});
                    var prev=RenderTexture.active;
                    var rt=mirror.Texture;
                    RenderTexture.active=rt;
                    var shot=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                    shot.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);shot.Apply();
                    File.WriteAllBytes(Path.Combine(Output,"mirror"+number++ +".jpg"),shot.EncodeToJPG(95));
                    UnityEngine.Object.DestroyImmediate(shot);RenderTexture.active=prev;
                }
                mirror.Destroy();
            }
            game.World.Root.SetActive(true);foreach(var p in lamps)if(p.light!=null)p.light.enabled=p.on;
            var place=game.World.Places[game.City.PlayerShop().Id];
            // 人物排在镜头一侧的开阔位置，避免样板被屋顶遮挡；不改真实场景布局。
            var cameraYaw=Quaternion.Euler(0,CameraRig.DefaultYaw,0);
            var streetPoint=place.Entrance;float nearest=float.PositiveInfinity;
            foreach(var node in game.City.Map.Nodes)foreach(var edge in game.City.Map.NeighborsOf(node.Id))
            {
                var a=StreetWorldBuilder.ToWorld(game.City.ViewPosition(node.Id));var b=StreetWorldBuilder.ToWorld(game.City.ViewPosition(edge.To));
                var ab=b-a;if(ab.sqrMagnitude<.01f)continue;
                var candidate=a+ab*Mathf.Clamp01(Vector3.Dot(place.Entrance-a,ab)/ab.sqrMagnitude);
                float distance=(candidate-place.Entrance).sqrMagnitude;
                if(distance<nearest){nearest=distance;streetPoint=candidate;}
            }
            stage.position=streetPoint+Vector3.up*.025f;
            stage.rotation=cameraYaw;
            var lighting=(DayNightLighting)typeof(GameController).GetField("_lighting",F).GetValue(game);data.renderPostProcessing=true;cam.farClipPlane=2000;
            lighting.Apply(720,false,false);
            int slot=-2;
            foreach(string id in new[]{"res_coder","life_singer","racer_0","res_grandpa","landlady"}){
                var npc=Figure(stage,id);
                npc.transform.localPosition=new Vector3(.81f*slot,0,.12f*Mathf.Abs(slot));
                npc.transform.localRotation=Quaternion.Euler(0,180+slot*13,0);
                slot++;
            }
            cam.aspect=16f/9;
            cam.transform.rotation=Quaternion.Euler(CameraRig.DefaultPitch,CameraRig.DefaultYaw,0);
            cam.transform.position=stage.position+Vector3.up*.8f-cam.transform.forward*30;
            cam.orthographicSize=16;Photo(cam,"street",1440,810);
            cam.orthographicSize=1.5f;Photo(cam,"close",1440,810);
            if(ShaderUtil.ShaderHasError(Resources.Load<Shader>("Characters/PlayerPainted")))throw new Exception("角色着色器异常");
            Debug.Log("SIMPLE_CAPTURE_DONE");EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
