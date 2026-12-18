// 全体 NPC 的正式入口复拍，安装在独立工程 Assets/Editor；不改主项目场景或存档。
using System;
using System.IO;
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
public static class PortraitPairCapture1218
{
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    const string Pending="PCShop.PortraitPairCapture1218";
    static string Output=>Environment.GetEnvironmentVariable("PCSHOP_CHARACTER_SHOTS");
    static PortraitPairCapture1218(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false))EditorApplication.delayCall+=Capture;};}
    public static void Census()
    {
        Directory.CreateDirectory(Output);
        File.WriteAllLines(Path.Combine(Output,"人口清单.tsv"),new[]{"Id\t姓名\t身份\t年龄"}.Concat(CityLifeCatalog.People.OrderBy(p=>p.Id).Select(p=>$"{p.Id}\t{p.Name}\t{p.Role}\t{p.Age}")));
        Debug.Log("NPC_CENSUS_DONE");EditorApplication.Exit(0);
    }
    public static void Run(){ShaderUtil.allowAsyncCompilation=false;EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();}
    static void CameraAt(Camera c,Vector3 focus,float pitch,float size){c.orthographic=true;c.orthographicSize=size;c.aspect=1086f/1448f;c.transform.rotation=Quaternion.Euler(pitch,0,0);c.transform.position=focus-c.transform.forward*30;}
    static void Photo(Camera cam,string name)
    {
        var rt=RenderTexture.GetTemporary(1086,1448,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);var prev=RenderTexture.active;
        cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;
        var im=new Texture2D(1086,1448,TextureFormat.RGB24,false);im.ReadPixels(new Rect(0,0,1086,1448),0,0);im.Apply();File.WriteAllBytes(Path.Combine(Output,name+".png"),im.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(im);RenderTexture.active=prev;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
    }
    static GameObject Figure(Transform stage,string id,float x,GameController game)
    {
        string person=id.StartsWith("crowd:")?null:id;
        GameObject fig;
        if(id.StartsWith("legacy:"))
        {
            var kind=typeof(Prims).Assembly.GetType("PCShopSell.Game.Runtime.FigureAppearance");
            fig=(GameObject)typeof(Prims).GetMethod("Figure",F,null,new[]{typeof(Transform),typeof(string),typeof(Color),typeof(Color),typeof(float),kind},null).Invoke(null,new object[]{stage,id,Color.gray,Color.white,1f,Enum.Parse(kind,id.Substring(7))});
            person=null;
        }
        else fig=(GameObject)typeof(Prims).GetMethod("FigureForPerson",F).Invoke(null,new object[]{stage,id,ArtDirection.Hex("667667"),ArtDirection.Hex("E8AB82"),1f,person,id,0});
        CityNpcClothing.Apply(fig,game.Session,person);fig.transform.localPosition=new Vector3(x,0,0);fig.transform.localRotation=Quaternion.Euler(0,180,0);return fig;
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
            var ids=File.ReadAllLines(Path.Combine(Output,"角色列表.txt")).Where(s=>!string.IsNullOrWhiteSpace(s)).ToArray();
            var report=new System.Collections.Generic.List<string>{"角色\t模型\t顶点\t三角面\t子网格\t材质"};
            if(ids.Length!=2||ids[0]!="res_coder"||ids[1]!="life_singer")throw new Exception("角色顺序不符");
            var figs=ids.Select((id,i)=>Figure(stage,id,(i-.5f)*.569f,game)).ToArray();
            var trial=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/PortraitArt1218.shader");
            if(!trial)throw new Exception("试拍材质未载入");
            for(int i=0;i<2;i++){
                bool girl=i==1;
                var fig=figs[i];
                var parts=fig.GetComponentsInChildren<SkinnedMeshRenderer>();
                var b=parts[0].bones;
                foreach(var part in parts){
                    var src=part.sharedMesh;
                    int group=src.name.Contains("NpcHead")?1:src.name.Contains("NpcTop")?2:3;
                    var m=new Material(trial);m.SetFloat("_Girl",i);m.SetFloat("_Part",group);
                    var tags=new System.Collections.Generic.List<Vector2>();
                    string id=src.name.Substring(src.name.IndexOf("Npc",StringComparison.Ordinal));
                    using(var reader=new BinaryReader(File.OpenRead("Assets/Resources/Characters/PlayerB-"+id+".bytes"))){
                        if(new string(reader.ReadChars(4))!="PBM2")throw new Exception(id);
                        int sections=reader.ReadInt32();
                        for(int s=0;s<sections;s++){
                            int bits=reader.ReadByte(),paint=bits&63;
                            int count=reader.ReadInt32(),indices=reader.ReadInt32();
                            reader.BaseStream.Seek(68*count+indices*2,SeekOrigin.Current);
                            bool outline=(bits&128)==0&&paint!=2&&paint!=3&&paint!=4&&paint!=12&&paint!=13;
                            for(int j=0;j<count*(outline?2:1);j++)tags.Add(new Vector2(s,paint));
                        }
                    }
                    if(tags.Count!=src.vertexCount)throw new Exception(id+" 顶点与部件不一致");
                    var mesh=UnityEngine.Object.Instantiate(src);
                    var v=mesh.vertices;
                    var rest=new System.Collections.Generic.List<Vector3>();mesh.GetUVs(2,rest);
                    var omit=new System.Collections.Generic.HashSet<int>();
                    if(group==1)omit.UnionWith(girl?new[]{12,13,14,18,22,23,32,33,34,35,36,37,41,45,46,55,56,57,58,59,60}
                        :new[]{12,14,15,16,17,18,21,22,26,27,30,34,38,39,42,46});
                    if(group==2)omit.UnionWith(girl?new[]{4,5,8,9,10,11,12,13,16,17,18,19}:new[]{5,31,32,33,34});
                    float Smooth(float a,float z,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,z,x));
                    for(int j=0;j<v.Length;j++){
                        int k=(int)tags[j].x,paint=(int)tags[j].y;
                        var p=v[j];float x=Mathf.Abs(p.x),y=p.y,z=p.z;
                        if(group==1){
                            if(k==(girl?3:8)){
                                v[j].z+=.018f*Smooth(1.355f,1.40f,rest[j].y)*Smooth(.0f,.06f,z);
                                v[j].y+=.009f*Smooth(1.41f,1.48f,rest[j].y);
                            }
                            if(paint==0){
                                v[j].x*=1-.05f*Smooth(1.326f,1.251f,y);
                                if(z>.06f)v[j].z-=.006f*Mathf.Exp(-Mathf.Pow(p.x/.015f,2)-Mathf.Pow((y-1.305f)/.04f,2));
                            }
                            if(!girl && paint==3){
                                v[j].x*=1.024f;
                                v[j].y=1.333f+(y-1.333f)*1.058f;
                            }
                            if(girl&&(k==31||k==54)){
                                v[j].x*=1-.067f*Smooth(1.37f,1.12f,y);
                                v[j].z+=.030f*Smooth(1.37f,1.12f,y);
                                v[j].y+=.026f*Smooth(1.3f,.96f,y);
                            }
                            if(girl&&(k==1||k==2)){
                                v[j].x+=(x-.095f)*Mathf.Sign(p.x)*.28f;
                                v[j].y+=.25f*(y-1.30f);
                            }
                        }else if(group==2){
                            if(girl&&(k==30||k==33||k==31||k==34)){
                                float center=.229f+.105f*(.70f-y);
                                v[j].x-=Mathf.Sign(p.x)*(.035f*(x-center)+.0025f);
                                v[j].z*=1.028f;
                            }
                            if(k==1&&y<.669f){
                                float thumb=Smooth(.241f,.213f,Mathf.Abs(rest[j].x))*Smooth(.66f,.63f,rest[j].y);
                                v[j].y-=thumb*.006f;
                                v[j].x+=thumb*.0028f*Mathf.Sign(p.x);
                                float t=1-Smooth(.607f,.68f,y);
                                v[j].y-=t*.022f;
                                v[j].x-=Mathf.Sign(p.x)*.009f*t;
                            }
                            if(k==0){v[j].x*=1+.145f*(1-Smooth(1.14f,1.239f,y));}
                            if(girl&&k==3){
                                v[j].y=1.189f-(1.13f-rest[j].y)*.30f;
                                v[j].x*=.73f;v[j].z*=.98f;
                            }
                            if(!girl&&k==3){
                                v[j].x*=1-.038f*(1-Smooth(.963f,1.099f,y));
                            }
                            if(!girl&&(k==11||k==12||k==13||k==22||k==23||k==24)){
                                v[j].y+=.035f*(1-Smooth(1.022f,1.16f,y));
                                v[j].x*=.92f;
                                v[j].z*=.93f;
                            }
                            if(girl&&(k==30||k==33)){
                                v[j].x-=.0005f*Mathf.Sign(p.x);
                                v[j].y+=.001f;
                            }
                            if((!girl&&(k==35||k==38))||(girl&&(k==29||k==32))){
                                float t=Smooth(.73f,.82f,y)*(1-Smooth(1.09f,1.165f,y));
                                float arm=.192f+(1-y)*.17f;
                                v[j].x+=Mathf.Sign(p.x)*(.0015f-(x-arm)*.105f)*t;
                            }
                        }else{
                            if(girl&&k==0){
                                v[j].x*=1.016f;
                                v[j].y+=.072f*(1-Smooth(.41f,.74f,y));
                            }
                            if(girl&&paint==8){
                                float amount=-.11f*Mathf.Exp(-Mathf.Pow((y-.167f)/.065f,2));
                                v[j].x+=Mathf.Sign(p.x)*(x-.091f)*amount;v[j].z*=1+amount;
                            }
                        }
                    }
                    var tris=new System.Collections.Generic.List<int>();
                    var old=mesh.triangles;
                    for(int t=0;t<old.Length;t+=3){
                        if(omit.Contains((int)tags[old[t]].x))continue;
                        tris.Add(old[t]);tris.Add(old[t+1]);tris.Add(old[t+2]);
                    }
                    if(group==2){
                        var sum=new Vector3[v.Length];var degree=new int[v.Length];
                        for(int it=0;it<4;it++){
                            Array.Clear(sum,0,sum.Length);Array.Clear(degree,0,degree.Length);
                            for(int a=0;a<old.Length;a+=3){
                                int tag=(int)tags[old[a]].x;
                                if(tag!=1 && !(girl?(tag==29||tag==32):(tag==35||tag==38)))continue;
                                for(int j=0;j<3;j++){
                                    int p=old[a+j];
                                    sum[p]+=v[old[a+(j+1)%3]]+v[old[a+(j+2)%3]];degree[p]+=2;
                                }
                            }
                            for(int j=0;j<v.Length;j++)if(degree[j]>0){
                                float amount=(tags[j].x==1)?.48f:.33f*(1-Smooth(.93f,1.08f,v[j].y))*Smooth(.773f,.839f,v[j].y);
                                v[j]=Vector3.Lerp(v[j],sum[j]/degree[j],amount);
                            }
                        }
                    }
                    mesh.vertices=v;mesh.SetUVs(0,tags);mesh.subMeshCount=1;mesh.SetTriangles(tris,0);
                    part.sharedMesh=mesh;part.sharedMaterials=new[]{m};
                    report.Add($"{fig.name}\t{mesh.name}\t{mesh.vertexCount}\t{tris.Count/3}\t1\t{trial.name}");
                }
                var ground=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ground.transform.SetParent(fig.transform,false);
                ground.transform.localPosition=new Vector3(girl?0:.032f,.002f,.04f);
                ground.transform.localScale=new Vector3(girl?.395f:.532f,.012f,.245f);
                var drop=new Material(trial);drop.SetFloat("_Part",4);
                ground.GetComponent<Renderer>().sharedMaterial=drop;
                var pivot=Vector3.up*.755f;
                b[1].localRotation=Quaternion.Euler(0,girl?1:-2,girl?1:-2);
                b[1].localPosition=pivot-b[1].localRotation*pivot;
                b[2].localPosition+=new Vector3(0,girl?-.005f:.002f,.005f);
                b[2].localScale=Vector3.Scale(b[2].localScale,girl?new Vector3(1.02f,1.01f,1):new Vector3(1.087f,1.04f,1));
                b[2].localRotation=Quaternion.Euler(-3,girl?13:6,girl?-12:-2);
                for(int k=0;k<2;k++){
                    int arm=3+3*k;
                    float sign=k==0?-1:1;
                    b[arm].localRotation=Quaternion.Euler(2,0,-sign*(girl?-.3f:1.7f));
                    b[arm+1].localRotation=Quaternion.Euler(-9,0,-sign*5);
                    b[arm+2].localRotation=Quaternion.Euler(1,sign*2,sign*2);
                }
                void Leg(int k,float bend,float knee,float lean,float foot){
                    b[k].localRotation=Quaternion.Euler(-bend,0,lean);
                    b[k+1].localRotation=Quaternion.Euler(knee,0,0);
                    b[k+2].localRotation=Quaternion.Inverse(b[k].localRotation*b[k+1].localRotation)*Quaternion.Euler(0,foot,0);
                }
                if(girl){Leg(9,5,12,5,-6);Leg(12,5,6,-2,4);}
                else{Leg(9,0,5,2,-10);Leg(12,8,13,8,14);}
            }
            foreach(var view in new[]{("全身",162,3),("正面",180,3),("侧面",119,3),("俯视",145,35)}){
                foreach(var f in figs)f.transform.localRotation=Quaternion.Euler(0,view.Item2,0);
                CameraAt(cam,stage.position+Vector3.up*.76f,view.Item3,.868f);Photo(cam,view.Item1);
            }
            if(ShaderUtil.ShaderHasError(trial))throw new InvalidOperationException("试拍材质编译失败");

            File.WriteAllLines(Path.Combine(Output,"网格记录.tsv"),report);
            File.WriteAllLines(Path.Combine(Output,"人口清单.tsv"),new[]{"Id\t姓名\t身份\t年龄"}.Concat(CityLifeCatalog.People.OrderBy(p=>p.Id).Select(p=>$"{p.Id}\t{p.Name}\t{p.Role}\t{p.Age}")));
            if(ShaderUtil.ShaderHasError(Resources.Load<Shader>("Characters/PlayerPainted")))throw new InvalidOperationException("人物着色器编译失败");
            Debug.Log("NPC_POPULATION_CAPTURE_DONE");EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
