using UnityEngine;
using static PCShopSell.Game.Runtime.VenueMesh;

namespace PCShopSell.Game.Runtime
{
    internal sealed partial class LeisureRoomArt
    {
        private static Texture2D falloff;
        private static Material contact, bouncedLight;

        private static Material DiffuseWash(bool shadow)
        {
            if(falloff==null)
            {
                const int size=48;
                falloff=new Texture2D(size,size,TextureFormat.RGBA32,false){name="室内散射光衰减",wrapMode=TextureWrapMode.Clamp};
                var pixels=new Color32[size*size];
                for(int z=0;z<size;z++)for(int x=0;x<size;x++)
                {
                    float dx=2f*x/(size-1)-1,dz=2f*z/(size-1)-1;
                    float weight=Mathf.Max(0,1-dx*dx-dz*dz);
                    pixels[z*size+x]=new Color32(255,255,255,(byte)(weight*weight*255));
                }
                falloff.SetPixels32(pixels);falloff.Apply(false,true);
            }
            if(contact==null)contact=new Material(Mats.Unlit(new Color(.11f,.07f,.06f,.37f))){mainTexture=falloff,name="陈设接触阴影"};
            if(bouncedLight==null)bouncedLight=new Material(Mats.Unlit(new Color(1,.73f,.46f,.23f))){mainTexture=falloff,name="灯下暖色反光"};
            return shadow?contact:bouncedLight;
        }
        private void Wash(Vector3 center,float w,float h,bool shadow,bool wall)
        {
            var quad=Prims.Shape(PrimitiveType.Quad,room,shadow?"陈设投影":"灯下反光",center,V(w,h,1),DiffuseWash(shadow));
            if(!wall)quad.transform.localRotation=Quaternion.Euler(90,0,0);
            var renderer=quad.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
        }
        private void FloorWash(Vector3 center,float w,float d,bool shadow) => Wash(center,w,d,shadow,false);

        // Low-frequency indirect light under the cutaway. The tint follows walls and actual
        // lamps in room coordinates and remains in place when the player turns the camera.
        private void FloorLighting()
        {
            if(place.Business=="venue_poker")return; // The cellar has two different floor levels.
            var lamps=room.GetComponentsInChildren<Light>(true);
            var sources=new System.Collections.Generic.List<(Vector3 point,float radius,float warmth)>();
            foreach(var lamp in lamps)
            {
                var p=room.InverseTransformPoint(lamp.transform.position);
                float reach=Mathf.Min(lamp.range*.78f,4.6f);
                sources.Add((p,reach,Mathf.Clamp01(lamp.intensity*.13f)*.23f));
            }
            const int n=96;
            var pixels=new Color32[n*n];
            for(int row=0;row<n;row++)
            for(int col=0;col<n;col++)
            {
                float x=((col+.5f)/n-.5f)*width,z=(row+.5f)/n*depth;
                float edge=Mathf.Min(width*.5f-Mathf.Abs(x),depth-z);
                float shade=.27f*Mathf.Exp(-edge*.73f)+.10f*Mathf.Exp(-z*.72f);
                float light=0;
                foreach(var lamp in sources)
                {
                    float dx=x-lamp.point.x,dz=z-lamp.point.z;
                    float t=Mathf.Max(0,1-(dx*dx+dz*dz)/(lamp.radius*lamp.radius));
                    light+=t*t*lamp.warmth;
                }
                light=Mathf.Min(light,.27f);
                float alpha=Mathf.Clamp01(shade+light);
                Color wash=Color.Lerp(new Color(.085f,.055f,.065f),new Color(.99f,.70f,.42f),light/Mathf.Max(.001f,alpha));
                wash.a=alpha;pixels[row*n+col]=wash;
            }
            var texture=new Texture2D(n,n,TextureFormat.RGBA32,false){name=place.Name+" 地面漫反射",wrapMode=TextureWrapMode.Clamp};
            texture.SetPixels32(pixels);texture.Apply(false,true);
            var mat=new Material(Mats.Unlit(new Color(1,1,1,.99f))){mainTexture=texture,name=texture.name};
            var quad=Prims.Shape(PrimitiveType.Quad,room,"室内地面间接光",V(0,.093f,depth*.5f),V(width-.04f,depth-.04f,1),mat);
            var resources=quad.AddComponent<CityLandscapeResources>();
            resources.Owned.Add(mat);resources.Owned.Add(texture);
            quad.transform.localRotation=Quaternion.Euler(90,0,0);
            var renderer=quad.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
        }

        private static Material LightStrip(string hex)
        {
            Color color=ArtDirection.Hex(hex);
            return Mats.Glow(color,color*1.35f,false);
        }

        private void SmallPlant(Vector3 at,float height)
        {
            float r=height*.23f;
            m.Turn(at,cream,new(r*.65f,0),new(r,height*.35f),new(r*.85f,height*.36f));
            for(int i=0;i<7;i++)
            {
                float a=i*2.40f;
                var leaf=at+V(Mathf.Sin(a)*r,height*(.53f+i%3*.1f),Mathf.Cos(a)*r);
                m.Rod(at+Vector3.up*height*.29f,leaf,.024f,felt);
                m.Parts.Lobe(leaf,V(r*.71f,height*.16f,r*.85f),felt,i);
            }
        }

        private void Terminal(Vector3 at,float scale,bool songbook)
        {
            var tilt=Quaternion.Euler(-22,0,0);
            void Panel(Vector3 p,Vector3 size,Material mat) =>
                m.Parts.Box(at+tilt*(p*scale),size*scale,mat,tilt);
            Panel(Vector3.zero,V(.85f,.59f,.11f),dark);
            Panel(V(0,0,-.062f),V(.74f,.48f,.021f),LightStrip(songbook?"5C719A":"699397"));
            if(songbook)
            {
                for(int i=0;i<6;i++)
                    Panel(V((i%3-1)*.23f,.105f-(i/3)*.21f,-.08f),V(.20f,.16f,.012f),
                        LightStrip(i%2==0?"B184B6":"8FB6D4"));
            }
            else Panel(V(0,-.095f,-.078f),V(.53f,.046f,.012f),cream);
        }

        private void SongTerminal(Vector3 at)
        {
            m.Cushion(at+Vector3.up*.055f,.78f,.11f,.68f,.09f,dark);
            m.Rod(at+Vector3.up*.09f,at+V(0,1.25f,.10f),.16f,metal);
            Terminal(at+V(0,1.44f,.09f),1.20f,true);
        }

        private void CounterTerminal(Vector3 at)
        {
            m.Cushion(at+Vector3.up*.045f,.51f,.09f,.35f,.04f,dark);
            m.Box(at+V(0,.21f,.07f),.107f,.32f,.12f,metal);
            Terminal(at+V(0,.43f,.05f),.83f,false);
        }

        private void ServiceCounterEquipment()
        {
            float z=depth-1.45f;
            Vector3 top=V(0,1.35f,z);
            for(int s=-1;s<=1;s+=2)
            {
                SmallPlant(V(s*width*.27f,2.25f,depth-.68f),.75f);
                LightAt(V(s*width*.23f,2.64f,depth-.91f),4.75f,5.5f);
            }
            if(tier>0)CounterTerminal(top+Vector3.right*width*.28f);
            if(tier<2)
            {
                for(int j=0;j<3;j++)
                {
                    var o=top+V((j-1)*.95f,0,0);
                    m.Turn(o,cream,new(.21f,0),new(.32f,.08f),new(.31f,.42f),new(.34f,.45f),new(.28f,.47f),new(0,.47f));
                    m.Box(o+V(0,.51f,0),.21f,.07f,.09f,metal);
                }
                return;
            }
            m.Box(top+V(-1.12f,.055f,0),4.80f,.11f,.84f,metal);
            for(int i=0;i<5;i++)
            {
                var tray=top+V(-2.98f+i*.93f,.13f,0);
                m.Cushion(tray,.85f,.09f,.71f,.08f,cream);
                for(int k=0;k<5;k++)
                    m.Parts.Lobe(tray+V((k%3-1)*.19f,.06f,(k/3-.5f)*.28f),
                        V(.115f,.066f,.11f),i%2==0?felt:timber,i*5+k);
            }
            if(tier==3)
            {
                m.Box(V(0,.22f,z-.66f),width*.72f,.047f,.05f,LightStrip("92CFCA"));
                var oven=top+V(-width*.26f,0,0);
                m.Cushion(oven+Vector3.up*.06f,2.75f,.12f,.86f,.10f,metal);
                for(int side=-1;side<=1;side+=2)
                    m.Box(oven+V(side*1.32f,.42f,0),.07f,.78f,.85f,metal);
                m.Cushion(oven+V(0,.85f,0),2.78f,.095f,.89f,.11f,metal);
                m.Box(oven+V(0,.77f,.18f),2.59f,.06f,.068f,LightStrip("F9C182"));
                Prims.Shape(PrimitiveType.Quad,room,"保温柜前玻璃",oven+V(0,.45f,-.42f),V(2.59f,.68f,1),DistrictFinishes.VillaPane(balustrade:true));
                for(int k=0;k<6;k++)
                    m.Parts.Lobe(oven+V((k%3-1)*.67f,.24f,(k/3-.5f)*.28f),V(.25f,.12f,.16f),timber,k);
                CounterTerminal(top+Vector3.left*width*.065f);
                for(int k=0;k<2;k++)
                    m.Turn(top+V(width*(.12f+.05f*k),0,0),cream,new(.32f,0),new(.41f,.09f),new(.40f,.43f),new(.34f,.49f),new(0,.50f));
            }
        }

        private void BarFittings()
        {
            float z=depth-2.5f;
            var strip=LightStrip(tier==3?"B7DDD2":"F8BE78");
            m.Box(V(0,.31f,z-.70f),width*.75f,.064f,.075f,strip);
            for(int i=-1;i<=1;i++)
            {
                LightAt(V(i*width*.25f,.61f,z-.82f),3.8f,2.0f);
                FloorWash(V(i*width*.24f,.098f,z-1.18f),width*.33f,3.4f,false);
            }
            float span=width*.72f;
            for(int s=-1;s<=1;s+=2)
            {
                SmallPlant(V(s*span*.46f,2.25f,depth-.55f),.71f);
                if(tier>=2)m.Box(V(s*span*.5f,2.08f,depth-.53f),.064f,1.56f,.43f,metal);
            }
            if(tier>0)CounterTerminal(V(span*.32f,1.43f,z));
            if(tier==2)
            {
                var cold=V(width*.425f,1.40f,depth-.66f);
                float cabinetWidth=width*.11f;
                m.Box(cold+V(0,0,.22f),cabinetWidth,2.70f,.25f,Finish("venueTimber","BBA080"));
                for(int s=-1;s<=1;s+=2)m.Box(cold+V(s*(cabinetWidth-.06f)*.5f,0,-.10f),.09f,2.70f,.71f,metal);
                for(int i=0;i<3;i++)
                {
                    var shelf=cold+V(0,(i-1)*.71f-.26f,-.09f);
                    m.Box(shelf,cabinetWidth-.08f,.075f,.58f,metal);
                    m.Box(shelf+V(0,.045f,.17f),cabinetWidth-.19f,.035f,.044f,strip);
                    for(int j=0;j<6;j++)
                        m.Turn(shelf+V((j-2.5f)*cabinetWidth*.14f,.038f,-.04f),j%2==0?cream:felt,
                            new(.10f,0),new(.10f,.25f),new(.045f,.31f),new(.044f,.39f),new(0,.39f));
                }
                var glass=DistrictFinishes.VillaPane(balustrade:true);
                Prims.Shape(PrimitiveType.Quad,room,"冷柜玻璃门",cold+V(0,0,-.47f),V(cabinetWidth-.13f,2.47f,1),glass);
                m.Box(cold+V(0,0,-.48f),.058f,2.62f,.07f,metal);
            }
            for(int i=0;i<4;i++)
            {
                var at=V((i-1.5f)*.26f,1.42f,z+.05f);
                m.Turn(at,metal,new(.068f,0),new(.085f,.023f),new(.107f,.23f),new(.096f,.26f));
            }
            var sink=V(-span*.27f,1.43f,z);
            m.Cushion(sink,.85f,.04f,.49f,.07f,metal);
            m.Cushion(sink+Vector3.up*.024f,.68f,.021f,.33f,.08f,dark);
            m.Arc(sink+V(.18f,.18f,.15f),Vector3.right*.14f,Vector3.up*.20f,0,180,10,.038f,metal);
        }

        private void WallLights()
        {
            bool karaoke=place.Business=="venue_ktv", cinema=place.Business=="venue_cinema";
            Color color=ArtDirection.Hex(karaoke && tier<2?"DFC2EE":karaoke && tier==3?"EBE9DA":"FFCD8E");
            int count=tier==3?7:tier==2?6:4;
            if(place.Business=="venue_poker")return;
            bool arcade=place.Business is "venue_pachinko" or "venue_claw";
            if(arcade)count=3;
            float h=cinema?4.14f:3.08f;
            for(int i=0;i<count;i++)
            {
                float x=((i+.5f)/count-.5f)*width;
                if(place.Business=="venue_pachinko")x=(i-1)*2.6f;
                bool inScreen=(cinema && Mathf.Abs(x+1.7f)<4.1f) ||
                    (karaoke && Mathf.Abs(x-PCShopSell.Core.World.LeisureRoomLayout.StageX(place))<
                    Mathf.Min(7.9f,width*.54f)*(tier==0?.27f:.5f));
                if(inScreen)continue;
                Vector3 at=V(x,h-.06f,depth-.60f);
                if(arcade)
                {
                    m.Rod(at+V(0,0,.39f),at+V(0,.17f,0),.057f,metal);
                    m.Turn(at-Vector3.up*.09f,metal,new(.23f,0),new(.24f,.035f),new(.09f,.17f),new(.046f,.24f));
                    m.Turn(at-Vector3.up*.10f,LightStrip("FFDC9D"),new(.214f,0),new(0,0));
                }
                else
                {
                    m.Box(at+V(0,.03f,.11f),.23f,.075f,.38f,metal);
                    m.Turn(at-Vector3.up*.09f,cream,new(.095f,0),new(.111f,.024f),new(.09f,.09f));
                }
                var lamp=PropForms.Group(room,"背墙射灯",at-Vector3.up*.09f).gameObject.AddComponent<Light>();
                Wash(V(x,h-1.02f,depth-.266f),arcade?2.55f:1.58f,1.95f,false,true);
                lamp.type=LightType.Spot;lamp.transform.localRotation=Quaternion.Euler(60,0,0);
                lamp.color=color;lamp.intensity=4.3f;lamp.range=4.1f;lamp.spotAngle=78;lamp.innerSpotAngle=33;
                lamp.shadows=LightShadows.None;
            }
        }
    }
}
