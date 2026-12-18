// 在播放模式下将试作网格挂到各人的角色骨架上，拍摄结果输出到独立目录。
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
public static class CastEyesCapture
{
    const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    const string Pending="PCShop.CastEyesCapture";
    static string Output=>Environment.GetEnvironmentVariable("PCSHOP_CHARACTER_SHOTS");
    static CastEyesCapture(){EditorApplication.playModeStateChanged+=state=>{if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Pending,false))EditorApplication.delayCall+=Capture;};}
    public static void Run(){ShaderUtil.allowAsyncCompilation=false;EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);SessionState.SetBool(Pending,true);EditorApplication.EnterPlaymode();}

    const int W=448,H=504;
    static void Photo(Camera cam,string name){
        var rt=RenderTexture.GetTemporary(W,H,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var prev=RenderTexture.active;
        cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;
        var im=new Texture2D(W,H,TextureFormat.RGB24,false);
        im.ReadPixels(new Rect(0,0,W,H),0,0);im.Apply();
        File.WriteAllBytes(Path.Combine(Environment.GetEnvironmentVariable("CAST_PHOTOS"),name+".jpg"),im.EncodeToJPG(95));
        UnityEngine.Object.DestroyImmediate(im);RenderTexture.active=prev;cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);
    }
    static GameObject Figure(Transform stage,string id)
    {
        string person=id,seed=id;
        int recruit=0;
        if(id.StartsWith("crowd_")){
            person=null;
            var look=typeof(Prims).Assembly.GetType("PCShopSell.Game.Runtime.NpcLook");
            var choices=(string[])look.GetField("CrowdHeads",F).GetValue(null);
            for(int k=0;k<500;k++){
                seed=id+k;
                var hash=(uint)look.GetMethod("StableHash",F).Invoke(null,new object[]{seed,ArtDirection.Hex("667667"),true});
                var chosen=choices[hash%choices.Length];
                if("crowd_"+(chosen=="tied"?"bun":chosen)==id)break;
            }
        }
        if(id.StartsWith("recruit_")){person=null;recruit=int.Parse(id.Substring(8));}
        if(id=="player_default")
        {
            var kind=typeof(Prims).Assembly.GetType("PCShopSell.Game.Runtime.FigureAppearance");
            return (GameObject)typeof(Prims).GetMethod("Figure",F,null,new[]{typeof(Transform),typeof(string),typeof(Color),typeof(Color),typeof(float),kind},null).Invoke(null,new object[]{stage,id,Color.gray,Color.white,1f,Enum.Parse(kind,"Player")});
        }
        return (GameObject)typeof(Prims).GetMethod("FigureForPerson",F).Invoke(null,new object[]{stage,id,ArtDirection.Hex("667667"),ArtDirection.Hex("E8AB82"),1f,person,seed,recruit});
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

            var trial=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/WenYinSilk.shader");
            if(!trial)throw new InvalidOperationException("试拍材质不存在");
            var material=new Material(trial);
            var report=new System.Collections.Generic.List<string>{"id\t旧头部\t顶点\t三角面\t骨骼\t身高倍率"};
            cam.orthographic=true;
            cam.transform.rotation=Quaternion.identity;
            cam.aspect=(float)W/H;
            foreach(var id in File.ReadAllLines(Path.Combine(Output,"shots.txt")).Where(x=>x.Length>0)){
                var fig=Figure(stage,id);
                var parts=fig.GetComponentsInChildren<SkinnedMeshRenderer>();
                var anchor=parts.First(r=>r.name=="Character");
                var bones=anchor.bones;
                var bind=anchor.sharedMesh.bindposes;
                var old=anchor.sharedMesh.name;
                float scale=fig.transform.Find("Visual").localScale.y;
                cam.orthographicSize=.233f*scale;
                cam.transform.position=stage.position+Vector3.up*(1.332f*scale)-Vector3.forward*30;
                fig.transform.localRotation=Quaternion.Euler(0,180,0);
                Photo(cam,id+"-old");
                anchor.enabled=false;
                foreach(var r in parts)if(r.name=="Hairstyle")r.enabled=false;
                var renderer=new GameObject(id+".study").AddComponent<SkinnedMeshRenderer>();
                renderer.transform.SetParent(anchor.transform.parent,false);
                var mesh=new Mesh{name=id,indexFormat=IndexFormat.UInt32};
                bool detailed;
                using(var reader=new BinaryReader(File.OpenRead(Path.Combine(Output,id+".meshbin")))){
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
                renderer.sharedMaterial=material;renderer.bones=bones;renderer.rootBone=anchor.rootBone;
                renderer.sharedMesh=mesh;renderer.updateWhenOffscreen=true;renderer.quality=SkinQuality.Bone4;
                bones[2].localScale=Vector3.one*1.055f;bones[2].localPosition=new Vector3(0,1.246f,.004f);
                foreach(int angle in new[]{0,45,65,90}){
                    fig.transform.localRotation=Quaternion.Euler(0,180-angle,0);
                    Photo(cam,id+"-"+angle);
                }
                report.Add($"{id}\t{old}\t{mesh.vertexCount}\t{mesh.triangles.Length/3}\t{bones.Length}\t{scale}");
                Debug.Log("POSE_DONE "+id+" "+old);
                UnityEngine.Object.DestroyImmediate(fig);
                UnityEngine.Object.DestroyImmediate(mesh);
            }
            File.WriteAllLines(Path.Combine(Output,"记录.tsv"),report);
            File.WriteAllLines(Path.Combine(Output,"人口清单.tsv"),new[]{"Id\t姓名\t身份\t年龄"}.Concat(CityLifeCatalog.People.OrderBy(p=>p.Id).Select(p=>$"{p.Id}\t{p.Name}\t{p.Role}\t{p.Age}")));
            if(ShaderUtil.ShaderHasError(trial))throw new InvalidOperationException("人物着色器编译失败");
            Debug.Log("CAST_CAPTURE_DONE");EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
