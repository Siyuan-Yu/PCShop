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
    static void CameraAt(Camera c,Vector3 focus,float pitch,float size){c.orthographic=true;c.orthographicSize=size;c.aspect=1540f/940f;c.transform.rotation=Quaternion.Euler(pitch,0,0);c.transform.position=focus-c.transform.forward*30;}
    static void Photo(Camera cam,string name)
    {
        var rt=RenderTexture.GetTemporary(1540,940,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);var prev=RenderTexture.active;
        cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;
        var im=new Texture2D(1540,940,TextureFormat.RGB24,false);im.ReadPixels(new Rect(0,0,1540,940),0,0);im.Apply();File.WriteAllBytes(Path.Combine(Output,name+".png"),im.EncodeToPNG());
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
            var figs=ids.Select((id,i)=>Figure(stage,id,(i-.5f)*.535f,game)).ToArray();
            var trial=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/PortraitArt1218.shader");
            if(ids.Length!=2||ids[0]!="res_coder"||ids[1]!="life_singer")throw new Exception("立绘与角色顺序不匹配");
            if(!trial)throw new Exception("试拍材质未载入");
            for(int i=0;i<figs.Length;i++){
                bool girl=i==1;
                var fig=figs[i];
                var art=new Texture2D(2,2,TextureFormat.RGBA32,true);
                art.LoadImage(File.ReadAllBytes("Assets/Resources/PortraitsAnime/"+ids[i]+".png"));
                art.filterMode=FilterMode.Trilinear;
                art.wrapMode=TextureWrapMode.Clamp;
                var parts=fig.GetComponentsInChildren<SkinnedMeshRenderer>();
                var b=parts[0].bones;
                foreach(var part in parts){
                    var mats=part.sharedMaterials;
                    for(int j=0;j<mats.Length;j++){
                        var m=mats[j]=new Material(mats[j]){shader=trial};
                        m.SetTexture("_Art",art);
                        int k=(int)m.GetFloat("_SurfaceKind");
                        if(k==16||k==18)m.EnableKeyword("PORTRAIT_FACE");
                    }
                    part.sharedMaterials=mats;
                    var mesh=UnityEngine.Object.Instantiate(part.sharedMesh);
                    report.Add($"{fig.name}\t{mesh.name}\t{mesh.vertexCount}\t{mesh.triangles.Length/3}\t{mesh.subMeshCount}\t{trial.name}");
                    var v=mesh.vertices;
                    bool coat=mesh.name.Contains("NpcTop"),jean=mesh.name.Contains("NpcBottom");
                    var skirt=new System.Collections.Generic.HashSet<int>(mesh.GetTriangles(0));
                    var weights=mesh.boneWeights;
                    var surface=new System.Collections.Generic.List<Vector3>();
                    mesh.GetUVs(2,surface);
                    for(int j=0;j<v.Length;j++){
                        var p=v[j];
                        float y=p.y,x=Mathf.Abs(p.x),z=p.z,sign=Mathf.Sign(p.x);
                        float Bump(float d,float w)=>Mathf.Exp(-d*d/(w*w));
                        float Step(float a,float c,float u)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,c,u));
                        if(!jean&&!coat){
                            float lift=Step(1.328f,1.45f,y)*(.04f+.057f*Mathf.Sin(26f*p.x));
                            if(!girl) v[j].x*=1+lift;
                            if(girl && surface[j].z<1 && z>.03f && surface[j].y>1.369f && x>.051f){
                                v[j].z+=.009f*Step(1.365f,1.395f,surface[j].y)*Step(.051f,.081f,x);
                            }
                            if(girl && (weights[j].boneIndex0==15||weights[j].boneIndex0==16)){
                                v[j].x*=1-.105f*Step(1.38f,1.16f,y);
                                v[j].z+=.043f*Step(1.38f,1.16f,y);
                            }
                            if(z>.029f&&surface[j].z<1 && y<1.34f){
                                v[j].x*=1-(girl?.017f:.052f)*Bump(y-1.268f,.044f);
                            }
                        }
                        if(jean&&!girl&&y<.706f&&y>.135f){
                            float bend=y+.52f*(x-.09f)-.17f*z;
                            float depth=Step(.141f,.20f,y)*(1-Step(.58f,.7f,y));
                            float roll=.155f*Bump(bend-.215f,.035f)-.123f*Bump(bend-.25f,.018f)+.16f*Bump(bend-.313f,.04f)
                                -.095f*Bump(bend-.335f,.022f)+.09f*Bump(bend-.46f,.037f);
                            float amount=depth*(roll+.055f);
                            v[j].x+=sign*(x-.09f)*amount;
                            v[j].z+=z*amount;
                        }
                        if(jean&&girl){
                            if(skirt.Contains(j)){
                                v[j].x*=1.12f;
                                v[j].y+=.061f*(1-Step(.39f,.74f,y));
                            }
                            else if(y<.425f&&y>.095f){
                                float t=.10f*Bump(y-.298f,.083f)-.14f*Bump(y-.17f,.061f);
                                v[j].x+=sign*(x-.09f)*t;
                                v[j].z+=z*t;
                            }
                        }
                        if(coat){
                            if(x<.046f && y>1.13f){
                                v[j].x*=1+.096f*(1-Step(1.14f,1.24f,y));
                            }
                            if(x>.175f&&y<.666f){
                                float t=1-Step(.605f,.688f,y);
                                v[j].y-=t*(girl?.008f:.018f);
                                v[j].x-=sign*t*.007f;
                            }
                            float sleeve=Step(.145f,.192f,x)*(1-Step(1.05f,1.18f,y))*Step(.704f,.766f,y);
                            float d=y-.84f+.48f*(x-.21f)+.42f*z+.02f*sign;
                            float tuck=sleeve*(.103f+.156f*Bump(d+.02f,.028f)-.14f*Bump(d-.02f,.015f)+.10f*Bump(d-.062f,.02f));
                            v[j].x+=sign*(x-.191f)*tuck;
                            float fold=y-.828f+.51f*(x-.218f)+.26f*z;
                            float arc=sleeve*(.022f*Bump(fold-.032f,.025f)-.017f*Bump(fold,.018f));
                            v[j].y+=arc;
                            v[j].z+=arc*.52f;
                            v[j].z+=z*tuck;
                            if(!girl){
                                v[j].y+=.021f*Step(.0f,.115f,p.x)*(1-Step(.734f,.905f,y))*(1-Step(.14f,.169f,x));
                                v[j].y+=.011f*Step(1.080f,1.16f,y)*(1-Step(.065f,.13f,x));
                            }
                        }
                    }
                    // 几束细发沿原来的弧线生长，只在刘海和外侧弯曲处稍微离开大块面。
                    if(!coat&&!jean){
                        var hair=new System.Collections.Generic.List<Vector3>();
                        var tris=new System.Collections.Generic.List<int>();
                        var normals=mesh.normals;
                        int offset=0;
                        for(int j=0;j+200<v.Length;++j){
                            var uv=surface[j];
                            if(uv.z<2f || uv.z%2!=0 || uv.x<.999f || Mathf.Abs(surface[j+190].z-uv.z-1)>.003f)continue;
                            if(surface[j+195].y<1.26f||weights[j].boneIndex0!=2||offset++%3==2){ j+=199;continue; }
                            int edge=0;
                            float max=-100;
                            var axis=new Vector3(Mathf.Sign(v[j+157].x)*.6f,.67f,.6f);
                            for(int m=0;m<10;m++){
                                float value=Vector3.Dot(axis,normals[j+120+m]);
                                if(value>max){edge=m;max=value;}
                            }
                            var centers=new Vector3[20];
                            for(int l=0;l<20;l++){
                                float t=l/19f;
                                int k=j+l*10+edge;
                                Vector3 dir=Vector3.Slerp(normals[k],axis,.62f).normalized;
                                float swell=Mathf.Pow(Mathf.Sin(Mathf.PI*.999f*t),2.15f);
                                centers[l]=v[k]+dir*(swell*(.009f+.005f*Mathf.Cos(offset*3.21f))-.003f)
                                    +new Vector3(Mathf.Sign(axis.x)*.009f,.006f,0)*Mathf.Pow(t,5);
                            }
                            for(int l=0;l<20;l++){
                                var tangent=centers[Mathf.Min(19,l+1)]-centers[Mathf.Max(0,l-1)];
                                var u=Vector3.Cross(axis,tangent).normalized;
                                var w2=Vector3.Cross(tangent,u).normalized;
                                int start=hair.Count;
                                for(int k=0;k<6;k++){
                                    float theta=k*Mathf.PI/3;
                                    float radius=.00118f*Mathf.Pow(Mathf.Sin(Mathf.PI*(.4f+l)/19.5f),.52f);
                                    hair.Add(centers[l]-new Vector3(0,1.275f,.015f)+radius*(u*Mathf.Cos(theta)+w2*Mathf.Sin(theta)));
                                    if(l==0)continue;
                                    int a=start+k,c=start+(k+1)%6;
                                    tris.AddRange(new[]{a-6,c-6,a,c-6,c,a});
                                }
                            }
                            j+=199;
                        }
                        if(hair.Count>0){
                            var flyaway=new GameObject("碎发");
                            flyaway.transform.SetParent(b[2],false);
                            var locks=new Mesh();locks.SetVertices(hair);locks.SetTriangles(tris,0);
                            locks.RecalculateNormals();locks.RecalculateBounds();
                            flyaway.AddComponent<MeshFilter>().sharedMesh=locks;
                            var tone=new Material(trial);tone.SetColor("_BaseColor",ArtDirection.Hex(girl?"823D28":"553226"));
                            flyaway.AddComponent<MeshRenderer>().sharedMaterial=tone;
                        }
                    }
                    mesh.vertices=v;
                    part.sharedMesh=mesh;
                }
                var pivot=Vector3.up*.755f;
                b[1].localRotation=Quaternion.Euler(girl?3:0,girl?-1:-8,girl?3:-4);
                b[1].localPosition=pivot-b[1].localRotation*pivot;
                b[2].localPosition+=new Vector3(0,girl?-.003f:-.003f,.004f);
                b[2].localRotation=Quaternion.Euler(-3,girl?15:14,girl?-12:-3);
                var aim=typeof(FigureMotion).GetMethod("AimLimb",F);
                void Hand(int k,Vector3 point,Vector3 pole)=>aim.Invoke(null,new object[]{b[k],b[k+1],b[k+2],point,pole});
                if(!girl){
                    Hand(6,new Vector3(.156f,.853f,.005f),new Vector3(.81f,-.23f,-.53f));
                    Hand(3,new Vector3(-.208f,.695f,.011f),new Vector3(-.66f,-.42f,-.57f));
                }
                else{
                    Hand(6,new Vector3(.031f,.736f,.155f),new Vector3(.78f,-.22f,-.68f));
                    Hand(3,new Vector3(-.028f,.741f,.137f),new Vector3(-.86f,-.19f,-.64f));
                }
                void Leg(int k,float bend,float knee,float lean,float foot){
                    b[k].localRotation=Quaternion.Euler(-bend,0,lean);
                    b[k+1].localRotation=Quaternion.Euler(knee,0,0);
                    b[k+2].localRotation=Quaternion.Inverse(b[k].localRotation*b[k+1].localRotation)*Quaternion.Euler(0,foot,0);
                }
                if(girl){
                    Leg(9,5,12,5,-6);Leg(12,5,6,-2,4);
                }else{
                    Leg(9,0,5,3,-12);Leg(12,10,14,11,20);
                }
            }
            foreach(var fig in figs)fig.transform.localPosition=Vector3.right*8;
            for(int i=0;i<figs.Length;i++)
            {
                var original=Figure(stage,ids[i],-.27f,game);
                var variant=figs[i];
                variant.transform.localPosition=Vector3.right*.27f;
                original.transform.localRotation=variant.transform.localRotation=Quaternion.Euler(0,158,0);
                CameraAt(cam,stage.position+Vector3.up*(i==0?1.33f:1.304f),2,.351f);
                Photo(cam,i==0?"陈志衡":"温音");
                variant.transform.localPosition=Vector3.right*8;
                original.SetActive(false);
            }
            for(int i=0;i<figs.Length;i++){
                figs[i].transform.localPosition=Vector3.right*((i-.5f)*.535f);
            }
            foreach(var view in new[]{("正面",180,2),("斜侧",149,2),("转侧",115,2),("对侧",207,2)})
            {
                foreach(var f in figs)f.transform.localRotation=Quaternion.Euler(0,view.Item2,0);
                CameraAt(cam,stage.position+Vector3.up*1.325f,view.Item3,.345f);Photo(cam,view.Item1);
            }
            for(int j=0;j<2;j++)figs[j].transform.localPosition=new Vector3((j-.5f)*.74f,0,0);
            foreach(var view in new[]{("全身",158,3),("站立",180,3),("街景机位",145,35)})
            {
                foreach(var f in figs)f.transform.localRotation=Quaternion.Euler(0,view.Item2,0);
                CameraAt(cam,stage.position+Vector3.up*.814f,view.Item3,.94f);Photo(cam,view.Item1);
            }
            if(ShaderUtil.ShaderHasError(trial))throw new InvalidOperationException("试拍材质有编译错误");

            File.WriteAllLines(Path.Combine(Output,"网格记录.tsv"),report);
            File.WriteAllLines(Path.Combine(Output,"人口清单.tsv"),new[]{"Id\t姓名\t身份\t年龄"}.Concat(CityLifeCatalog.People.OrderBy(p=>p.Id).Select(p=>$"{p.Id}\t{p.Name}\t{p.Role}\t{p.Age}")));
            if(ShaderUtil.ShaderHasError(Resources.Load<Shader>("Characters/PlayerPainted")))throw new InvalidOperationException("人物着色器编译失败");
            Debug.Log("NPC_POPULATION_CAPTURE_DONE");EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
