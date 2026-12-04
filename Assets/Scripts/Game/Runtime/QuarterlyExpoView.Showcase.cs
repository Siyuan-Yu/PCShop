using UnityEngine;
using static PCShopSell.Game.Runtime.VenueMesh;

namespace PCShopSell.Game.Runtime
{
    public sealed partial class QuarterlyExpoView
    {
        private void BuildSideStands()
        {
            SideStand(-17.6f, 8.6f,  7, "新品体验",   "DFCEAB", "A77555", "ssd0", 0);
            SideStand( 17.8f, 8.6f, -6, "原创设计",   "D7C9DE", "867391", "ram0", 1);
            SideStand(-17.6f,19.9f,  8, "兴华电脑城", "E1B9C1", "AB5054", "gpu0", 6);
            SideStand( 17.8f,20.0f, -7, "嘉联电子",   "ACC9DD", "607F9F", "psu0", 3);
            SideStand(-13.8f,32.2f,  7, "新品首发",   "EAD1B8", "CB8E66", "cpu1", 4);
            SideStand( 15.6f,32.3f, -8, "创作者专区", "C7D0E2", "808DAE", "gpu1", 5);
            SideStand(-31.1f,17.7f,  6, "蓝鲸硬件",   "AACBBE", "628678", "mb0", 2);
            SideStand( 31.4f,24.0f, -8, "展品体验",   "BED2C3", "719989", "cpu0", 7);
        }

        private void SideStand(float x,float z,float yaw,string name,string pastel,string trim,string product,int style)
        {
            var root=Child(_permanent,"Exhibitor_"+name);
            root.localPosition=V(x,FY+.01f,z);
            root.localRotation=Quaternion.Euler(0,yaw,0);
            var m=new VenueMesh(); var walls=new VenueMesh();
            var color=Mats.Lit(Hx(pastel)); var accent=Mats.Lit(Hx(trim));
            var ivory=Mats.Lit(Hx("FAF4EB")); var oak=Mats.Lit(Hx("C19F79"));
            int wing=x<0?-1:1;
            m.Cushion(V(0,.029f,0),7.1f,.058f,5.85f,.09f,color);
            walls.Box(V(0,1.67f,2.73f),6.85f,3.22f,.18f,ivory);
            walls.Box(V(0,1.67f,2.62f),6.70f,3.06f,.05f,color);
            BlockWalk(root,V(0,0,2.70f),6.86f,.26f);
            float returnDepth=style%2==0?2.55f:1.4f;
            walls.Box(V(wing*3.37f,1.26f,2.70f-returnDepth*.5f),.14f,2.41f,returnDepth,ivory);
            BlockWalk(root,V(wing*3.37f,0,2.7f-returnDepth*.5f),.15f,returnDepth);
            float graphicX=style%2==0?-1.48f:1.48f;
            BrandShowcaseArt.ApplyProduct(WorldArtwork(root,"WallIllustration",V(graphicX,1.65f,2.57f),2.84f,2.38f),product);
            float lettering=-graphicX;
            m.Box(V(lettering,2.28f,2.54f),2.55f,.77f,.08f,style==6?accent:ivory);
            Label(root,style==6?"SALE":name,V(lettering,2.29f,2.486f),2.4f,.56f,style==6?Color.white:ArtDirection.Ink);
            if(style==6) Label(root,name,V(lettering,1.56f,2.56f),2.55f,.42f,ArtDirection.Ink);
            // 后排小棚只覆盖后半台面；前沿敞开，俯视仍能看清样品和人。
            if(style is 1 or 4 or 5 or 7)
            {
                var cloth=style==7?ivory:accent;
                foreach(int s in new[]{-1,1})
                {
                    float px=s*2.85f;
                    walls.Rod(V(px,.06f,1.12f),V(px,3.28f,1.12f),.088f,_metal);
                    BlockWalk(root,V(px,0,1.12f),.14f,.14f);
                    walls.Parts.Box(V(s*1.52f,3.56f,2.04f),V(3.11f,.12f,2.14f),cloth,Quaternion.Euler(0,0,-s*11));
                }
                walls.Box(V(0,3.68f,.99f),.12f,.15f,.07f,ivory);
            }
            if(style==3)
            {
                m.Box(V(lettering,1.29f,2.51f),2.05f,.87f,.12f,_dark);
                m.Box(V(lettering,1.29f,2.435f),1.89f,.72f,.025f,Mats.Lit(Hx("789DAF")));
            }
            if(style==0 || style==7)
            {
                m.Box(V(lettering,1.13f,2.31f),2.36f,.08f,.47f,oak);
                for(int k=0;k<3;k++) m.Box(V(lettering+(k-1)*.54f,1.34f,2.30f),.36f,.34f,.20f,k==1?accent:ivory);
            }
            float width=style is 1 or 4?3.64f:4.65f;
            Counter(m,V(0,.06f,.14f),width,1.32f,.90f,oak,ivory);
            BlockWalk(root,V(0,0,.14f),width+.16f,1.47f);
            int samples=style is 1 or 3 or 4?2:3;
            for(int i=0;i<samples;i++)
            {
                float px=(i-(samples-1)*.5f)*1.36f;
                string id=i==0&&samples==3&&style!=2?"ram0":product;
                var sample=ExpoProductVisual.Build(root,id).transform;
                sample.localPosition=V(px,1.057f,.22f);
                sample.localScale=Vector3.one*(style==3?.76f:.92f);
                sample.localRotation=Quaternion.Euler(0,(i-1)*8f,0);
                m.Box(V(px,1.07f,-.37f),.34f,.026f,.16f,accent);
            }
            if(style==4)
            {
                m.Turn(V(2.63f,.06f,.97f),ivory,new(.47f,0),new(.46f,.07f),new(.36f,.79f),new(.51f,.86f),new(0,.86f));
                BlockWalk(root,V(2.63f,0,.97f),1.04f,1.04f);
                ExpoProductVisual.Build(root,"cpu0").transform.localPosition=V(2.63f,.92f,.97f);
            }
            BuildPanels(walls,root,"GraphicWalls");
            m.Build(root,"ExhibitionJoinery");
            HallGuest(root,"Exhibitor_"+style,V(.45f,.06f,1.56f),175);
            int count=style==2?4:style is 0 or 1 or 4 or 7?1:2;
            for(int i=0;i<count;i++)
            {
                var at=style==2?V(-1.69f+i*1.05f,.06f,-1.42f-i*.18f)
                    : V(i==0?-1.35f:1.53f,.06f,i==0?-1.29f:-1.71f);
                HallGuest(root,"Browsing_"+style+"_"+i,at,style==2?-32:i==0?12:-23);
            }
        }

        private GameObject _stageModerator;

        private void BuildShowStage(string brand)
        {
            _stage=Child(_live,"BrandStage");
            Vector3 center=LocalPoint("stage");
            _stage.localPosition=V(center.x,FY,center.z);
            var m=new VenueMesh();
            var navy=Mats.Lit(Hx("253854")); var black=Mats.Lit(Hx("202B39"));
            var ivory=Mats.Lit(Hx("FAF6EB"));
            for(int step=0;step<3;step++)
                m.Box(V(0,(step+1)*.06f,-4.18f+step*.34f),3.8f,(step+1)*.12f,.35f,navy);
            m.Cushion(V(0,.24f,0),15.4f,.48f,6.4f,.14f,navy);
            m.Box(V(0,.16f,-3.19f),15.1f,.12f,.06f,black);
            var stagePanels=new VenueMesh();
            stagePanels.Box(V(0,3.0f,2.86f),15.4f,5.06f,.32f,navy);
            stagePanels.Cushion(V(0,3.16f,2.58f),8.4f,4.4f,.24f,.07f,black);
            var screen=Prims.Shape(PrimitiveType.Quad,_stage,"Screen",V(0,3.16f,2.445f),V(8.18f,4.17f,1),LedArtwork());
            screen.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            _banner=Label(_stage,brand,V(0,3.45f,2.415f),7.3f,.93f,Color.white);
            _dayLabel=Label(_stage,"",V(0,2.50f,2.41f),7.6f,.48f,Color.white);
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*5.75f;
                m.Cushion(V(x,.57f,2),2.15f,.17f,.78f,.08f,_metal);
                m.Box(V(x,2.04f,2.1f),1.92f,2.9f,.095f,ivory);
                m.Box(V(x,3.39f,2.03f),1.87f,.14f,.03f,navy);
                m.Box(V(x,.73f,2.03f),1.87f,.13f,.03f,Mats.Lit(Hx("82B2BA")));
                for(int j=0;j<3;j++)
                {
                    float px=side*(4.65f+j*.94f);
                    m.Cushion(V(px,5.2f,2.52f),.46f,.22f,.46f,.04f,black);
                    m.Box(V(px,5.15f,2.26f),.35f,.1f,.03f,Strip("FFE6B6"));
                }
                for(int j=0;j<3;j++)
                {
                    float px=side*(4.7f+j*1.08f);
                    m.Turn(V(px,0,-3.6f),_metal,new(.15f,0),new(.14f,.05f),new(.038f,.1f),new(.038f,.87f),new(.067f,.90f),new(0,.94f));
                    if(j<2) m.Rod(V(px,.68f,-3.6f),V(px+side*1.08f,.68f,-3.6f),.037f,navy);
                }
                // Fabric banners hung beside the screen rather than across the sight line.
                float bx=side*9.85f;
                var fabric=Mats.Lit(Hx(side<0?"CF8366":"6C99B8"));
                m.Box(V(bx,2.7f,3.4f),.09f,5.4f,.09f,_metal);
                m.Box(V(bx,5.38f,3.38f),2.1f,.075f,.13f,_metal);
                stagePanels.Box(V(bx,4.02f,3.32f),2.02f,2.65f,.052f,fabric);
                stagePanels.Triangle(fabric,V(bx-1.01f,2.13f,3.29f),V(bx-1.01f,2.71f,3.29f),V(bx,2.71f,3.29f));
                stagePanels.Triangle(fabric,V(bx,2.71f,3.29f),V(bx+1.01f,2.71f,3.29f),V(bx+1.01f,2.13f,3.29f));
            }
            m.Cushion(V(-.7f,1.06f,-1.86f),.97f,1.16f,.69f,.07f,ivory);
            m.Cushion(V(-.7f,1.69f,-1.86f),1.14f,.1f,.82f,.05f,ivory);
            m.Rod(V(-.7f,1.74f,-1.62f),V(-.67f,1.97f,-1.62f),.033f,black);
            var cameraAt=V(6.85f,0,-5.10f);
            for(int leg=0;leg<3;leg++)
                m.Rod(cameraAt + Quaternion.Euler(0,120*leg,0)*Vector3.forward*.47f,cameraAt+V(0,1.19f,0),.055f,black);
            m.Box(cameraAt+V(0,1.31f,0),.20f,.25f,.20f,_metal);
            m.Cushion(cameraAt+V(0,1.60f,0),.43f,.34f,.62f,.055f,black);
            m.Box(cameraAt+V(0,1.6f,.38f),.27f,.26f,.18f,_metal);
            m.Box(cameraAt+V(0,1.6f,.49f),.21f,.20f,.05f,black);
            BlockWalk(_stage,cameraAt,1.02f,1.02f);
            foreach(int s in new[]{-1,1}) BlockWalk(_stage,V(s*9.85f,0,3.4f),.18f,.18f);
            BuildPanels(stagePanels,_stage,"StageBackdrop");
            m.Build(_stage,"PresentationPlatform");
            var moderator=Prims.Figure(_stage,"StageModerator",Hx("35465B"),Hx("E1C4AE"),1.22f);
            _stageModerator=moderator;
            moderator.SetActive(false);
            moderator.transform.localPosition=V(-.7f,.48f,-1.24f);
            moderator.transform.localRotation=Quaternion.Euler(0,165,0);
            var presenting=moderator.GetComponent<FigureMotion>();
            presenting.ActivityKind="expo";
            presenting.PresentationAnimation=true;
            BlockWalk(_stage,V(0,0,2.86f),15.4f,.4f);
            BlockWalk(_stage,V(-.7f,0,-1.86f),1.14f,.82f);
            for(int side=-1;side<=1;side+=2)
            {
                BlockWalk(_stage,V(side*5.75f,0,2f),2.2f,.85f);
                BlockWalk(_stage,V(side*5.78f,0,-3.6f),2.52f,.16f);
            }
            ZoneHit(_stage,"StageDeck",V(0,.24f,0),V(15.4f,.48f,6.4f),"stage");
            BuildScreenArtwork(15.4f);
        }

        // The display uses its own emissive graphic so the LED remains legible at every city light level.
        private Material LedArtwork()
        {
            const int w=384,h=192;
            var pixels=new Color32[w*h];
            Color left=Hx("367EC0"),right=Hx("8178C4"),cyan=Hx("60AFCE"),violet=Hx("AB8BD2");
            for(int y=0;y<h;y++) for(int x=0;x<w;x++)
            {
                float u=x/(float)(w-1),v=y/(float)(h-1),k=u+.28f*v;
                Color c=Color.Lerp(left,right,u);
                if(k<.24f || (k>.91f && k<1.08f)) c=Color.Lerp(c,cyan,.65f);
                if(k>1.08f || (u>.79f && v<.16f && u+v<1.06f)) c=Color.Lerp(c,violet,.82f);
                if(u<.115f && v>.46f && v<.62f-1.15f*u) c=Hx("F8D096");
                if(u>.77f && u<.96f && Mathf.Abs(v-(.21f+u*.12f))<.009f) c=Hx("DBC1DF");
                pixels[y*w+x]=c;
            }
            var tex=new Texture2D(w,h,TextureFormat.RGB24,false){name="ExpoLED",wrapMode=TextureWrapMode.Clamp};
            tex.SetPixels32(pixels);tex.Apply(false,true);
            var material=new Material(Mats.Unlit(Color.white)){name="Expo LED",mainTexture=tex};
            var owner=_stage.gameObject.AddComponent<CityLandscapeResources>();owner.Owned.Add(tex);owner.Owned.Add(material);
            return material;
        }

        private static void ZoneHit(Transform parent,string name,Vector3 position,Vector3 size,string zone)
        {
            var hit=Child(parent,name);
            hit.localPosition=position;
            hit.gameObject.AddComponent<BoxCollider>().size=size;
            hit.gameObject.AddComponent<ExpoPointMarker>().Zone=zone;
        }

        private void DressBooth(float width)
        {
            var m=new VenueMesh();
            var steel=Mats.Lit(Hx("30353A"));
            float depth=BoothDepth;
            m.Cushion(V(0,.037f,0),width,.074f,depth,.10f,Mats.Lit(Hx("85A782")));
            ZoneHit(_booth,"BoothCarpet",V(0,.037f,0),V(width,.074f,depth),"booth");
            float brandWidth=width*.58f;
            float back=depth*.5f-.28f;
            var panels=new VenueMesh();
            // 中央悬牌，两翼低背板给主持人留出轮廓，保留舞台视线。
            foreach(int side in new[]{-1,1})
            {
                float px=side*brandWidth*.38f;
                panels.Box(V(px,1.02f,back),brandWidth*.24f,1.88f,.17f,Mats.Lit(Hx("334D67")));
                panels.Box(V(px,1.83f,back-.10f),brandWidth*.23f,.08f,.035f,Mats.Lit(Hx("96BDB8")));
                BlockWalk(_booth,V(px,0,back),brandWidth*.24f,.18f);
                panels.Box(V(side*(brandWidth*.5f-.10f),1.36f,back),.12f,2.58f,.16f,steel);
                BlockWalk(_booth,V(side*(brandWidth*.5f-.1f),0,back),.18f,.20f);
            }
            panels.Cushion(V(0,2.67f,back),brandWidth,.70f,.19f,.07f,Mats.Lit(Hx("304760")));
            BuildPanels(panels,_booth,"BrandHeader");
            for(int side=-1;side<=1;side+=2)
            {
                Vector3 foot=V(side*(width*.5f-.91f),.074f,1.91f);
                BlockWalk(_booth,foot,1.05f,1.05f);
                for(int leg=0;leg<3;leg++)
                {
                    Vector3 tip=foot+Quaternion.Euler(0,120*leg,0)*Vector3.forward*.52f;
                    m.Rod(tip,foot+Vector3.up*.94f,.048f,steel);
                }
                m.Rod(foot+Vector3.up*.47f,foot+Vector3.up*1.95f,.06f,steel);
                Vector3 ring=foot+V(0,2.18f,0);
                m.Arc(ring,Vector3.right*.38f,(Vector3.up*.40f+Vector3.forward*.12f),0,360,32,.095f,steel);
                m.Arc(ring+Vector3.back*.047f,Vector3.right*.38f,(Vector3.up*.40f+Vector3.forward*.12f),0,360,32,.065f,Strip("FFFAE8"));
                m.Rod(ring+Vector3.down*.34f,ring,.035f,steel);
                m.Box(ring,.12f,.23f,.08f,steel);
            }
            m.Build(_booth,"BroadcastFittings");
        }
    }
}
