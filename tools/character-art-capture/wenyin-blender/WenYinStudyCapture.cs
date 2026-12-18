// 在播放模式下将试作网格挂到温音的角色骨架上，拍摄结果输出到独立目录。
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
public static class WenYinStudyCapture
{
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    const string Pending="PCShop.WenYinStudyCapture";
    static string Output=>Environment.GetEnvironmentVariable("PCSHOP_CHARACTER_SHOTS");
    static WenYinStudyCapture(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false))EditorApplication.delayCall+=Capture;};}
    public static void Census()
    {
        Directory.CreateDirectory(Output);
        File.WriteAllLines(Path.Combine(Output,"人口清单.tsv"),new[]{"Id\t姓名\t身份\t年龄"}.Concat(CityLifeCatalog.People.OrderBy(p=>p.Id).Select(p=>$"{p.Id}\t{p.Name}\t{p.Role}\t{p.Age}")));
        Debug.Log("NPC_CENSUS_DONE");EditorApplication.Exit(0);
    }
    public static void Run(){ShaderUtil.allowAsyncCompilation=false;EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();}
    static void CameraAt(Camera c,Vector3 focus,float pitch,float size){c.orthographic=true;c.orthographicSize=size;c.aspect=884f/1360f;c.transform.rotation=Quaternion.Euler(pitch,0,0);c.transform.position=focus-c.transform.forward*30;}
    static void Photo(Camera cam,string name)
    {
        var rt=RenderTexture.GetTemporary(884,1360,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);var prev=RenderTexture.active;
        cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;
        var im=new Texture2D(884,1360,TextureFormat.RGB24,false);im.ReadPixels(new Rect(0,0,884,1360),0,0);im.Apply();File.WriteAllBytes(Path.Combine(Output,name+".png"),im.EncodeToPNG());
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
            var report=new System.Collections.Generic.List<string>{"角色\t模型\t顶点\t三角面\t子网格\t材质"};
            var fig=Figure(stage,"life_singer",0,game);
            var motion=fig.GetComponent<FigureMotion>();
            var parts=fig.GetComponentsInChildren<SkinnedMeshRenderer>();
            var anchor=parts[0];
            var bones=anchor.bones;

            var bind=anchor.sharedMesh.bindposes;
            foreach(var part in parts)part.enabled=false;
            var renderer=new GameObject("温音 · Blender 新造型").AddComponent<SkinnedMeshRenderer>();
            renderer.transform.SetParent(anchor.transform.parent,false);
            var mesh=new Mesh{name="WenYin",indexFormat=IndexFormat.UInt32};
            bool detailed;
            using(var reader=new BinaryReader(File.OpenRead(Path.Combine(Output,"WenYin.meshbin")))){
                var version=new string(reader.ReadChars(4));
                detailed=version=="WEN2";
                if(!detailed&&version!="WEN1")throw new InvalidDataException("版本不符");
                int n=reader.ReadInt32(),count=reader.ReadInt32();
                Vector3 Vec()=>new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                var v=new Vector3[n];var normals=new Vector3[n];var bw=new BoneWeight[n];var colors=new Color32[n];
                var flow=new System.Collections.Generic.List<Vector2>(n);
                var shades=new System.Collections.Generic.List<Vector4>(n);
                for(int j=0;j<n;j++){
                    v[j]=Vec();normals[j]=Vec();
                    bw[j]=new BoneWeight{boneIndex0=reader.ReadByte(),boneIndex1=reader.ReadByte(),boneIndex2=reader.ReadByte(),boneIndex3=reader.ReadByte(),weight0=reader.ReadSingle(),weight1=reader.ReadSingle(),weight2=reader.ReadSingle(),weight3=reader.ReadSingle()};
                    colors[j]=new Color32(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),255);
                    shades.Add(new Vector4(reader.ReadByte()/255f,reader.ReadByte()/255f,reader.ReadByte()/255f,reader.ReadByte()));
                    byte ao=reader.ReadByte();
                    if(detailed){
                        colors[j].a=ao;
                        flow.Add(new Vector2(reader.ReadSingle(),reader.ReadSingle()));
                    }
                }
                int[] triangles=new int[count];
                for(int j=0;j<count;j++)triangles[j]=reader.ReadInt32();
                mesh.vertices=v;mesh.normals=normals;mesh.colors32=colors;mesh.boneWeights=bw;
                if(detailed)mesh.SetUVs(2,flow);
                mesh.SetUVs(0,shades);mesh.SetUVs(1,v);mesh.bindposes=bind;mesh.triangles=triangles;
                mesh.RecalculateBounds();
            }
            var trial=AssetDatabase.LoadAssetAtPath<Shader>(detailed?"Assets/Editor/WenYinSilk.shader":"Assets/Editor/WenYinStudy.shader");
            if(!trial)throw new InvalidOperationException("试拍材质不存在");
            renderer.sharedMaterial=new Material(trial);renderer.bones=bones;renderer.rootBone=anchor.rootBone;
            renderer.sharedMesh=mesh;renderer.updateWhenOffscreen=true;renderer.quality=SkinQuality.Bone4;
            report.Add($"温音\tWenYin\t{mesh.vertexCount}\t{mesh.triangles.Length/3}\t1\t{trial.name}");
            bones[2].localScale=Vector3.one;bones[2].localPosition=new Vector3(0,1.275f,.015f);
            void Leg(int k,float bend,float knee,float lean,float foot){
                bones[k].localRotation=Quaternion.Euler(-bend,0,lean);
                bones[k+1].localRotation=Quaternion.Euler(knee,0,0);
                bones[k+2].localRotation=Quaternion.Inverse(bones[k].localRotation*bones[k+1].localRotation)*Quaternion.Euler(0,foot,0);
            }
            void Rest(){
                for(int i=0;i<bones.Length;i++)bones[i].localRotation=Quaternion.identity;
                bones[1].localPosition=Vector3.zero;
                var waist=Vector3.up*.755f;
                bones[1].localRotation=Quaternion.Euler(-1,0,2);
                bones[1].localPosition=waist-bones[1].localRotation*waist;
                bones[2].localRotation=Quaternion.Euler(-1,6,-12);
                for(int i=0;i<2;i++){
                    int k=3+3*i;int sign=i==0?-1:1;
                    bones[k].localRotation=Quaternion.Euler(2,0,sign*2);
                    bones[k+1].localRotation=Quaternion.Euler(-9,0,-sign*3);
                    bones[k+2].localRotation=Quaternion.Euler(0,sign*6,-sign*2);
                }
                Leg(9,4,11,5,-4);Leg(12,7,9,-1.5f,6);
            }
            Rest();
            // 棚拍使用同一个低矮的接触阴影，进入街道时隐藏。
            var ground=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ground.transform.SetParent(stage,false);
            ground.transform.localPosition=new Vector3(.012f,.0015f,0);
            ground.transform.localScale=new Vector3(.414f,.011f,.228f);
            var gm=ground.GetComponent<MeshFilter>().mesh;
            gm.SetUVs(0,Enumerable.Repeat(new Vector4(0,0,0,4),gm.vertexCount).ToList());
            ground.GetComponent<MeshRenderer>().sharedMaterial=renderer.sharedMaterial;
            void Snap(string label,float yaw,float pitch,float height,float zoom){
                fig.transform.localRotation=Quaternion.Euler(0,yaw,0);
                CameraAt(cam,stage.position+Vector3.up*height,pitch,zoom);Photo(cam,label);
            }
            Snap("全身",167,3,.763f,.846f);
            for(int angle=0;angle<24;angle++)
                Snap($"方向{angle:00}",167-angle*15,3,.763f,.846f);
            Snap("近照",162,2,1.295f,.382f);
            Snap("双马尾",165,2,1.28f,.435f);
            Snap("面部",167,2,1.38f,.314f);
            Snap("四分之三",136,2,1.36f,.328f);
            Snap("侧脸",90,2,1.35f,.335f);
            Snap("侧面",90,3,.763f,.846f);
            Snap("俯视",145,35,.763f,.947f);
            Snap("背面",6,8,.763f,.858f);
            bones[2].localRotation=Quaternion.identity;bones[1].localRotation=Quaternion.identity;bones[1].localPosition=Vector3.zero;
            // 同一编辑器帧切换姿势时显式获取骨架当下的形变。
            var poseMesh=new Mesh();
            var pose=new GameObject("棚拍 · 切换站姿");
            pose.transform.SetParent(renderer.transform,false);
            pose.AddComponent<MeshFilter>().sharedMesh=poseMesh;
            pose.AddComponent<MeshRenderer>().sharedMaterial=renderer.sharedMaterial;
            renderer.BakeMesh(poseMesh);poseMesh.RecalculateBounds();renderer.enabled=false;
            Snap("正面",180,2,.763f,.846f);
            Snap("正脸",180,2,1.35f,.324f);
            // 造型核对使用水平相机与归零的头骨，和上方歪头的角色摆姿分开保留。
            foreach(var angle in new[]{0,30,45,60,75,90,-45})
                Snap($"平视{angle}",180-angle,0,1.35f,.324f);
            for(int i=0;i<bones.Length;i++)bones[i].localRotation=Quaternion.identity;
            typeof(FigureMotion).GetMethod("ApplyStandingStyle",F).Invoke(motion,new object[]{1f});
            renderer.BakeMesh(poseMesh);poseMesh.RecalculateBounds();
            Snap("游戏站姿",167,3,.763f,.846f);
            bones[2].localRotation=Quaternion.Euler(-1,6,-13);
            renderer.BakeMesh(poseMesh);poseMesh.RecalculateBounds();
            Snap("设定站姿",165,3,.763f,.846f);
            Snap("设定半身",165,2,1.286f,.461f);
            Snap("设定特写",165,2,1.325f,.367f);
            // 五人图里温音身体侧向一边，回头看镜头。另存这组摆姿，保留原始游戏站姿。
            bones[2].localRotation=Quaternion.Euler(-5,13,-13);
            for(int i=0;i<2;i++){
                float side=i==0?-1:1;
                int k=3+3*i;
                var target=new Vector3(side*.047f,.728f+i*.008f,.139f+i*.028f);
                typeof(FigureMotion).GetMethod("AimLimb",F).Invoke(null,new object[]{bones[k],bones[k+1],bones[k+2],target,new Vector3(side,-.24f,-.6f)});
                var palm=Quaternion.Euler(-7,-side*9,-side*26);
                var offset=Quaternion.Inverse(bones[k].localRotation*bones[k+1].localRotation)*palm;
                bones[k+2].localRotation=Quaternion.Slerp(Quaternion.identity,offset,.67f);
            }
            Leg(9,1,4,1.36f,4);Leg(12,10,16,-2.44f,-3);
            renderer.BakeMesh(poseMesh);poseMesh.RecalculateBounds();
            Snap("原画站姿",151,3,.763f,.846f);
            Snap("原画半身",151,2,1.286f,.461f);
            pose.SetActive(false);renderer.enabled=true;
            if(ShaderUtil.ShaderHasError(trial))throw new InvalidOperationException("着色器编译失败");
            ground.SetActive(false);
            motion.LocomotionEnabled=true;motion.ResetMotion();
            fig.transform.localRotation=Quaternion.Euler(0,125,0);
            for(int i=0;i<12;i++){
                fig.transform.position+=fig.transform.forward*.062f;
                FigureMotion.AdvanceAll(1f/24,true);
                Debug.Log($"WEN_STEP {i} {bones[9].localEulerAngles.x} {bones[12].localEulerAngles.x} {(bones[11].position-bones[14].position).magnitude}");
                if(i==5||i==7||i==10){
                    var baked=new Mesh();
                    renderer.BakeMesh(baked);baked.RecalculateBounds();
                    var snapshot=new GameObject("单帧步态");
                    snapshot.transform.SetParent(renderer.transform,false);
                    snapshot.AddComponent<MeshFilter>().sharedMesh=baked;
                    snapshot.AddComponent<MeshRenderer>().sharedMaterial=renderer.sharedMaterial;
                    renderer.enabled=false;
                    CameraAt(cam,fig.transform.position+Vector3.up*.78f,13,.898f);
                    Photo(cam,"步态"+i);snapshot.SetActive(false);renderer.enabled=true;
                }
            }
            motion.ResetMotion();fig.transform.localPosition=Vector3.zero;Rest();
            fig.transform.localRotation=Quaternion.Euler(0,167,0);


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
                foreach(var state in new[]{("白天",720,false)})
                {
                    lighting.Apply(state.Item2,false,state.Item3);
                    cam.transform.rotation=Quaternion.Euler(CameraRig.DefaultPitch,CameraRig.DefaultYaw,0);cam.orthographicSize=16;cam.transform.position=stage.position+Vector3.up*.65f-cam.transform.forward*30;
                    Photo(cam,"街道-默认距离-"+state.Item1);
                    cam.orthographicSize=1.78f;Photo(cam,"街道-拉近查看-"+state.Item1);
                }

            File.WriteAllLines(Path.Combine(Output,"网格记录.tsv"),report);
            File.WriteAllLines(Path.Combine(Output,"人口清单.tsv"),new[]{"Id\t姓名\t身份\t年龄"}.Concat(CityLifeCatalog.People.OrderBy(p=>p.Id).Select(p=>$"{p.Id}\t{p.Name}\t{p.Role}\t{p.Age}")));
            if(ShaderUtil.ShaderHasError(Resources.Load<Shader>("Characters/PlayerPainted")))throw new InvalidOperationException("人物着色器编译失败");
            Debug.Log("NPC_POPULATION_CAPTURE_DONE");EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
