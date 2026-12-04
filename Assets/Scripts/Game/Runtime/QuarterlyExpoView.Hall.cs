using UnityEngine;
using static PCShopSell.Game.Runtime.VenueMesh;

namespace PCShopSell.Game.Runtime
{
    public sealed partial class QuarterlyExpoView
    {
        private const float CW = 84, CD = 40, FY = .12f;
        private Transform _permanent, _fittings;
        private static Color Hx(string hex) => ArtDirection.Hex(hex);

        private void BuildHall()
        {
            if (_permanent != null) return;
            _permanent = Child(_live, "HallFittings");
            _fittings = _permanent;
            _walkSources.Add(new UnityEngine.AI.NavMeshBuildSource {
                shape=UnityEngine.AI.NavMeshBuildSourceShape.Box,
                transform=Matrix4x4.TRS(V(0,-.10f,19.5f),Quaternion.identity,Vector3.one),
                size=V(80.85f,.2f,40.2f)
            });
            KitInit();
            Shell();
            Floors();
            Gate();
            ReceptionDecor();
            _fittings = Child(_permanent, "NegotiationLounge");
            _fittings.localPosition = LocalPoint("talk") - Vector3.up * FY;
            Lounge();
            _fittings = _permanent;
            Rest();
            Banners();
            Planting();
            BuildSideStands();
            _permanentSources = _walkSources.Count;
            LightAt(_permanent, V(0, 7, 20), 20, .95f, "FFF7EB");
            LightAt(_permanent, V(-24, 4, 5), 8, .85f, "FFF7EB");
            LightAt(_permanent, V(34, 4, 10), 10, .85f, "FFF7EB");
        }

        // 将通道画进整张地面，转角和交汇处共用 UV，远看也不会有重叠闪烁。
        static float RunnerDistanceSquared(float x,float z,float ax,float az,float bx,float bz)
        {
            float dx=bx-ax,dz=bz-az;
            float t=Mathf.Clamp01(((x-ax)*dx+(z-az)*dz)/(dx*dx+dz*dz));
            float rx=x-ax-t*dx,rz=z-az-t*dz;
            return rx*rx+rz*rz;
        }

        static bool OnRunner(float x,float z)
        {
            const float radiusSquared=2.05f*2.05f;
            if(z<8 && (RunnerDistanceSquared(x,z,-28,-2,-13,5.7f)<radiusSquared ||
                        RunnerDistanceSquared(x,z,-13,5.7f,8,5.7f)<radiusSquared)) return true;
            if(x< -18 && z<32 && (RunnerDistanceSquared(x,z,-28,0,-29.5f,8.3f)<radiusSquared ||
                                    RunnerDistanceSquared(x,z,-29.5f,8.3f,-24.2f,12)<radiusSquared ||
                                    RunnerDistanceSquared(x,z,-24.2f,12,-25.1f,29.8f)<radiusSquared)) return true;
            if(x>5 && (RunnerDistanceSquared(x,z,8,5.7f,10.75f,10)<radiusSquared ||
                       RunnerDistanceSquared(x,z,10.75f,10,10.75f,24)<radiusSquared ||
                       RunnerDistanceSquared(x,z,10.75f,24,34.3f,35.5f)<radiusSquared)) return true;
            return Mathf.Abs(x)<2.6f && z>=5.7f && z<=21;
        }

        private void Floors()
        {
            var m = new VenueMesh();
            // The live interior is staged above the city. The matte surrounds the cutaway at wide zoom.
            m.Box(V(0,-1.12f,20), 340, .25f, 340, Mats.Unlit(Hx("A6A49D")));
            m.Box(V(0,-.36f,20), CW+.8f,.9f,CD+.8f, _timber);
            // One continuous UV surface for the stone courses and daylight from the side windows.
            var stone = new Material(Mats.Lit(Color.white,.24f)) { name="Expo limestone" };
            const int w=1344,h=640; // sixteen texels per metre, with mipmaps for the wide camera
            var pixels=new Color32[w*h];
            var baseTile=Hx("D5CBBB"); var sunTile=Hx("EFE3D1"); var grout=Hx("B8AD9D");
            var runner=Hx("D19268"); var oakLight=Hx("E0C8A4"); var oakDark=Hx("C8AD88");
            for(int row=0;row<h;row++) for(int col=0;col<w;col++)
            {
                float x=(col+.5f)/16-42,z=(row+.5f)/16;
                int tx=Mathf.FloorToInt(x/2),tz=Mathf.FloorToInt(z/2);
                float variation=((tx*73+tz*31)&15)/200f;
                float light=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.48f,Mathf.Repeat((x-.66f*z)/14,1)));
                float shadow=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.95f,.76f,Mathf.Repeat((x-.66f*z)/14,1)));
                var color=Color.Lerp(baseTile,sunTile,.12f+.67f*light*shadow+variation);
                float noise=Mathf.PerlinNoise(x*2.4f,z*2.4f)-.5f;
                color*=1+noise*.048f;
                if(col%32==0 || row%32==0) color=Color.Lerp(color,grout,.62f);
                if (OnRunner(x,z)) color = runner * (1f + noise * .025f + .045f * light * shadow);
                if(Mathf.Abs(x-33)<7.5f && Mathf.Abs(z-11)<6.5f)
                {
                    int plank=row/6, joint=(col+plank%3*13)%44;
                    float grain=.18f+.16f*Mathf.Sin(x*.73f+plank)+noise*.15f;
                    color=Color.Lerp(oakLight,oakDark,grain+(row%6==0 || joint==0 ? .31f : 0));
                }
                pixels[row*w+col]=color;
            }
            var texture=new Texture2D(w,h,TextureFormat.RGB24,true){name="Expo tiled stone",wrapMode=TextureWrapMode.Clamp};
            texture.SetPixels32(pixels);texture.Apply(true,true);stone.mainTexture=texture;
            var owner=_permanent.gameObject.AddComponent<CityLandscapeResources>();owner.Owned.Add(stone);owner.Owned.Add(texture);
            var floor=Prims.Shape(PrimitiveType.Quad,_fittings,"Limestone",V(0,FY,20),V(CW,CD,1),stone);
            floor.transform.localRotation=Quaternion.Euler(90,0,0);
            floor.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            m.Box(V(-26,FY+.018f,32),14,.032f,10,Mats.Lit(Hx("DECCAE")));
            m.Build(_fittings,"TiledFloorAndRunners");
        }
        static Material F(string tile, string hex, float rep = .42f) => VenueMesh.Finish(tile, hex, rep);
        static Material Strip(string hex) { Color c = Hx(hex); return Mats.Glow(c, c * 1.35f, false); }
        Material _timber, _metal, _cream, _dark;

        void KitInit()
        {
            _timber = F("venueTimber", "DCC29F"); _metal = F("brushedAlloy", "C9BAA3");
            _cream = F("creamTile", "E5D8BB"); _dark = F("slate", "6C6663");
        }

        Light LightAt(Transform parent, Vector3 at, float range, float intensity, string hex = "FFCD8E")
        {
            var g = new GameObject("ExpoLamp"); g.transform.SetParent(parent, false); g.transform.localPosition = at;
            var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = Hx(hex); l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            return l;
        }

        void Chair(VenueMesh m, Vector3 at, float yaw, Material up, Material frame)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            Vector3 P(float x, float y, float z) => at + rot * V(x, y, z);
            BlockWalk(_fittings,at,.69f,.69f);
            m.Cushion(P(0, .54f, 0), .68f, .12f, .65f, .12f, up);
            for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2)
                m.Rod(P(x * .29f, 0, z * .28f), P(x * .23f, z == 1 ? 1.02f : .53f, z * .23f), .072f, frame);
            m.Parts.Box(P(0, .89f, .29f), V(.64f, .40f, .13f), up, rot);
            m.Parts.Box(P(0, 1.01f, .27f), V(.67f, .13f, .09f), frame, rot);
        }
        void RoundTable(VenueMesh m, Vector3 at, float scale, Material top)
        {
            BlockWalk(_fittings,at,1.88f*scale,1.88f*scale);
            m.Turn(at, _metal, new(.47f * scale, .0f), new(.46f * scale, .06f), new(.13f * scale, .22f), new(.13f * scale, .70f), new(.44f * scale, .74f));
            m.Turn(at, top, new(.93f * scale, .72f), new(.96f * scale, .76f), new(.96f * scale, .85f), new(.90f * scale, .88f), new(0, .88f));
            DistrictRoomArt.ContactShadow(_fittings, at + Vector3.up * .006f, 2.6f * scale + .4f, 2.6f * scale + .4f);
        }
        void Sofa(VenueMesh m, Vector3 at, float w, Material cloth, float yaw = 0)
        {
            var rot = Quaternion.Euler(0, yaw, 0);
            Vector3 P(float x, float y, float z) => at + rot * V(x, y, z);
            BlockWalk(_fittings,at,w,1.02f);
            m.Cushion(P(0, .40f, 0), w, .30f, .95f, .12f, cloth);
            m.Cushion(P(0, .80f, .38f), w, .62f, .24f, .10f, cloth);
            for (int s = -1; s <= 1; s += 2) m.Cushion(P(s * (w * .5f - .13f), .56f, 0), .26f, .52f, .98f, .10f, cloth);
            for (int x = -1; x <= 1; x += 2) for (int z = -1; z <= 1; z += 2) m.Rod(P(x * (w * .5f - .1f), 0, z * .38f), P(x * (w * .5f - .1f), .26f, z * .38f), .06f, _metal);
            DistrictRoomArt.ContactShadow(_fittings, at + Vector3.up * .006f, w + .5f, 1.5f);
        }
        void PlantPot(VenueMesh m, StreetPlanting leaves, Vector3 at, float scale, int seed)
        {
            BlockWalk(_fittings,at,scale,scale);
            m.Turn(at, _cream, new(.36f * scale, 0), new(.38f * scale, .082f * scale), new(.50f * scale, .71f * scale), new(.52f * scale, .78f * scale), new(.46f * scale, .78f * scale));
            leaves.Add(PlantSpecies.Broadleaf, at + Vector3.up * .69f * scale, 1.44f * scale, 1.42f * scale, 92 + seed);
            leaves.Add(PlantSpecies.Reeds, at + Vector3.up * .72f * scale, 1.10f * scale, 1.83f * scale, 17 + seed);
        }
        void Counter(VenueMesh m, Vector3 at, float w, float d, float h, Material front, Material top)
        {
            m.Cushion(at + V(0, h * .47f, 0), w, h * .93f, d, .12f, front);
            m.Cushion(at + V(0, h + .035f, 0), w + .16f, .12f, d + .14f, .10f, top);
            m.Box(at + V(0, .14f, -d * .5f - .005f), w - .05f, .13f, .06f, _metal);
            m.Box(at + V(0, .045f, -d * .5f - .02f), w - .3f, .04f, .03f, Strip("FFD49C"));
        }
        void Shell()
        {
            var m = new VenueMesh();
            var limestone = Mats.Lit(Hx("DDD4C4"));
            var sill = Mats.Lit(Hx("CAB899"));
            var frame = Mats.Lit(Hx("EEE6D6"));
            var sky = Mats.Unlit(Hx("C4DFEB"));
            m.Box(V(0,1.45f,40.15f),84.6f,2.9f,.34f,limestone);
            m.Box(V(0,4.7f,40.20f),84.5f,3.5f,.10f,sky);
            foreach (float y in new[]{2.94f,4.63f,6.52f})
                m.Box(V(0,y,40),84.6f,.14f,.31f,frame);
            for(int i=0;i<=20;i++)
            {
                float x=-42+i*4.2f;
                m.Box(V(x,4.74f,40),.11f,3.6f,.21f,frame);
                if(i%2!=0) continue;
                m.Box(V(x,3.31f,39.78f),.58f,6.62f,.61f,sill);
                m.Box(V(x,6.48f,39.3f),.72f,.32f,1.54f,frame);
                BlockWalk(_fittings,V(x,0,39.78f),.6f,.65f);
            }
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*42.15f;
                m.Box(V(x,1.04f,20),.35f,2.08f,40,limestone);
                m.Box(V(x,3.27f,20),.12f,2.4f,40,sky);
                foreach(float y in new[]{2.1f,3.25f,4.54f}) m.Box(V(x-side*.11f,y,20),.23f,.12f,40,frame);
                for(int i=0;i<=10;i++)
                    m.Box(V(x-side*.1f,3.28f,i*4),.25f,2.58f,i%2==0?.32f:.10f,frame);
            }
            // 南面留作剖面，矮石沿标出馆界，入口保持通透。
            foreach(var span in new[]{new Vector2(-42,-32.5f),new Vector2(-23.5f,42)})
            {
                float x=(span.x+span.y)*.5f;
                m.Box(V(x,.25f,-.13f),span.y-span.x,.5f,.26f,sill);
                BlockWalk(_fittings,V(x,0,-.13f),span.y-span.x,.26f);
            }
            m.Build(_fittings,"DaylightHall");
        }

        void Gate()
        {
            var m=new VenueMesh();
            var blue=Mats.Lit(Hx("304B69")); var glass=Mats.Lit(Hx("BACED3"));
            foreach(int side in new[]{-1,1})
            {
                float x=-28+side*3.5f;
                m.Box(V(x,2.10f,.08f),.49f,4.20f,.63f,blue);
                m.Box(V(x-side*.64f,1.59f,.13f),.99f,2.95f,.11f,glass);
                m.Box(V(x-side*1.16f,1.6f,.10f),.08f,3.02f,.19f,_metal);
                m.Box(V(x-side*.67f,.17f,.10f),1.05f,.13f,.20f,_metal);
                BlockWalk(_fittings,V(x-side*.52f,0,.1f),1.58f,.68f);
                BroadleafPot(m,V(x+side*.85f,FY,1.22f),1.12f,side*32);
            }
            m.Cushion(V(-28,3.75f,.08f),7.5f,1.08f,.68f,.09f,blue);
            Label(_fittings,"云帆会展中心",V(-28,3.76f,-.285f),6.65f,.72f,Color.white);
            m.Build(_fittings,"WelcomePortal");
        }

        void InfoBoard(VenueMesh m, Vector3 foot, string caption, Material accent)
        {
            m.Cushion(foot+V(0,.07f,0),1.48f,.14f,.67f,.06f,_metal);
            m.Box(foot+V(0,1.09f,0),1.36f,2.0f,.12f,_cream);
            m.Box(foot+V(0,.42f,-.07f),1.33f,.45f,.03f,accent);
            Label(_fittings,caption,foot+V(0,1.31f,-.08f),1.23f,.40f,ArtDirection.Ink);
            BlockWalk(_fittings,foot,1.48f,.68f);
        }

        void ReceptionDecor()
        {
            var m=new VenueMesh(); var panels=new VenueMesh();
            Vector3 c=V(-24,FY,5.5f);
            var sage=Mats.Lit(Hx("AEC7BA"));var powder=Mats.Lit(Hx("AFCCD9"));
            Counter(m,c,4.65f,1.05f,1.05f,_timber,Mats.Lit(Hx("FFF9EB")));
            BlockWalk(_fittings,c,4.82f,1.21f);
            panels.Box(c+V(0,1.60f,2.02f),6.35f,3.2f,.17f,powder);
            panels.Box(c+V(3.12f,1.42f,1.39f),.14f,2.84f,1.24f,sage);
            BlockWalk(_fittings,c+V(0,0,2.02f),6.35f,.18f);
            BlockWalk(_fittings,c+V(3.12f,0,1.39f),.16f,1.24f);
            Label(_fittings,"接待",c+V(.35f,2.52f,1.91f),3.4f,.58f,ArtDirection.Ink);
            for(int i=0;i<2;i++)
            {
                float x=-1.2f+i*2.1f;
                m.Box(c+V(x,1.18f,.02f),.38f,.1f,.27f,_metal);
                m.Box(c+V(x,1.38f,.04f),.48f,.34f,.07f,_dark);
                HallGuest(_fittings,"Reception_"+i,c+V(x,0,1.12f),177+i*9);
            }
            InfoBoard(m,V(-34.4f,FY,2.8f),"入口",powder);
            InfoBoard(m,V(-20.5f,FY,5.7f),"报到",sage);
            for(int i=0;i<4;i++)
            {
                var p=c+V(-2.55f+i*.96f,0,-2.40f);
                m.Turn(p,_metal,new(.16f,0),new(.16f,.05f),new(.042f,.10f),new(.042f,.85f),new(.075f,.88f),new(0,.92f));
                if(i<3) m.Rod(p+V(.06f,.76f,0),p+V(.90f,.76f,0),.035f,_dark);
            }
            BlockWalk(_fittings,c+V(-1.11f,0,-2.40f),3.18f,.24f);
            BuildPanels(panels,_fittings,"ReceptionPanels");
            m.Build(_fittings,"RegistrationDesk");
        }

        static void BuildPanels(VenueMesh panels, Transform parent, string name)
        {
            panels.Build(parent,name);
            foreach(var renderer in parent.Find(name).GetComponentsInChildren<Renderer>())
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void HallGuest(Transform parent,string id,Vector3 at,float yaw,float seat=0,bool cup=false)
        {
            var guest=Prims.Figure(parent,id,CrowdView.PersonClothing(id),Hx("DCB99E"),1.14f);
            guest.transform.SetLocalPositionAndRotation(at,Quaternion.Euler(0,yaw,0));
            var motion=guest.GetComponent<FigureMotion>();
            motion.PresentationAnimation=true;
            if(seat>0) motion.SetVenueRefreshment(seat,null,cup ? V(.18f,.64f,.76f) : (Vector3?)null,id[id.Length-1]+(int)at.x);
        }

        void Lounge()
        {
            var m=new VenueMesh(); var panels=new VenueMesh();
            var peach=Mats.Lit(Hx("D9B5AA"));var mint=Mats.Lit(Hx("C0CDBB"));
            panels.Box(V(0,1.62f,4.7f),13.1f,3.0f,.18f,peach);
            panels.Box(V(-6.48f,1.42f,2.37f),.18f,2.6f,4.66f,mint);
            BlockWalk(_fittings,V(0,0,4.7f),13.1f,.18f);
            BlockWalk(_fittings,V(-6.48f,0,2.37f),.18f,4.66f);
            Label(_fittings,"洽谈区",V(.7f,2.5f,4.58f),3.3f,.64f,ArtDirection.Ink);
            var oak=Mats.Lit(Hx("B59470"));
            for(int t=0;t<2;t++)
            {
                var at=V(t==0?-3.55f:2.8f,FY+.035f,t==0?1.7f:-.25f);
                RoundTable(m,at,1.08f,_timber);
                m.Cushion(at+V(-.24f,.925f,.05f),.53f,.06f,.34f,.025f,_dark);
                m.Box(at+V(-.24f,.96f,.05f),.45f,.015f,.27f,Mats.Lit(Hx("839EA9")));
                m.Cushion(at+V(.32f,.96f,-.12f),.35f,.12f,.22f,.026f,_cream);
                for(int k=0;k<3;k++)
                {
                    float angle=30+120*k+t*20;
                    var chair=at+Quaternion.Euler(0,angle,0)*Vector3.forward*1.42f;
                    Chair(m,chair,angle,oak,_timber);
                    if(k!=2 || t==0) HallGuest(_fittings,"Buyer_"+t+"_"+k,chair,angle+180,.60f);
                }
            }
            BuildPanels(panels,_fittings,"ConversationPanels");
            m.Build(_fittings,"BuyerTables");
        }

        void Rest()
        {
            var m=new VenueMesh();var panels=new VenueMesh();var blue=Mats.Lit(Hx("819DAD"));
            var oak=Mats.Lit(Hx("BE9D7B"));
            panels.Box(V(33,FY+1.5f,17.15f),13.5f,3,.17f,Mats.Lit(Hx("B7C9D0")));
            BlockWalk(_fittings,V(33,0,17.15f),13.5f,.18f);
            Label(_fittings,"休息区",V(30.4f,FY+2.40f,17.04f),3.1f,.57f,ArtDirection.Ink);
            for(int i=0;i<2;i++)
            {
                float x=29.8f+i*3.9f;
                Sofa(m,V(x,FY+.04f,14.8f),3.25f,blue);
                for(int j=0;j<2;j++)
                    HallGuest(_fittings,"RestGuest_"+i+"_"+j,V(x+(j-.5f)*1.26f,FY+.04f,14.68f),177+j*5,.55f,true);
            }
            var table=V(31.75f,FY+.04f,13.52f);
            m.Cushion(table+V(0,.56f,0),6.39f,.16f,1.02f,.11f,_cream);
            foreach(float dx in new[]{-2.77f,2.77f})
                m.Box(table+V(dx,.25f,0),.18f,.50f,.90f,oak);
            BlockWalk(_fittings,table,6.39f,1.02f);
            Counter(m,V(37.9f,FY+.04f,13.4f),3.5f,1.15f,1.04f,_timber,_cream);
            BlockWalk(_fittings,V(37.9f,0,13.4f),3.68f,1.31f);
            m.Cushion(V(38.9f,1.49f,13.44f),.64f,.48f,.55f,.06f,_dark);
            m.Box(V(38.9f,1.5f,13.14f),.45f,.25f,.10f,_metal);
            for(int j=0;j<3;j++)
                m.Turn(V(36.8f+j*.22f,1.30f,13.25f),_cream,new(.075f,0),new(.09f,.17f),new(0,.17f));
            HallGuest(_fittings,"DrinksAttendant",V(37.65f,FY+.04f,14.60f),180);
            BroadleafPot(m,V(26.9f,FY+.04f,16.0f),1.1f,24);
            BuildPanels(panels,_fittings,"RestBackdrop");
            m.Build(_fittings,"VisitorLounge");
        }

        void Banners()
        {
            var m=new VenueMesh();
            string[] colors={"56718E","CF9269","C297A2","607D98","CA9072"};
            for(int i=0;i<colors.Length;i++)
            {
                float x=(i-2)*16.8f;
                var cloth=Mats.Lit(Hx(colors[i]));
                m.Rod(V(x-1.03f,6.34f,39.22f),V(x+1.03f,6.34f,39.22f),.075f,_metal);
                m.Box(V(x,4.94f,39.23f),1.86f,2.72f,.06f,cloth);
                m.Triangle(cloth,V(x-.93f,3.61f,39.19f),V(x,3.61f,39.19f),V(x-.93f,3.08f,39.19f));
                m.Triangle(cloth,V(x,3.61f,39.19f),V(x+.93f,3.61f,39.19f),V(x+.93f,3.08f,39.19f));
            }
            m.Build(_fittings,"ColumnPennants");
        }

        private void BroadleafPot(VenueMesh m,Vector3 at,float size,float offset)
        {
            BlockWalk(_fittings,at,.95f*size,.95f*size);
            var terra=F("venueHonedStone","BA835E");
            var soil=Mats.Lit(Hx("594738"));
            m.Turn(at,terra,new(.36f*size,0),new(.39f*size,.05f*size),new(.54f*size,.70f*size),
                new(.55f*size,.78f*size),new(.48f*size,.78f*size),new(.47f*size,.70f*size));
            m.Turn(at,soil,new(.47f*size,.71f*size),new(0,.71f*size));
            for(int i=0;i<13;i++)
            {
                var direction=Quaternion.Euler(0,i*137.5f+offset,0)*Vector3.forward;
                var lateral=Vector3.Cross(Vector3.up,direction);
                var stem=at+Vector3.up*(.71f*size);
                float reach=(i%3==0?.6f:1f)*size, height=(i%3==0?1.70f:1.26f)*size;
                var joint=stem+direction*(reach*.32f)+Vector3.up*(height*.67f);
                var tip=stem+direction*reach+Vector3.up*(height*(i%2==0?.82f:.98f));
                var ridge=joint+(tip-joint)*.48f+Vector3.up*(.19f*size);
                var rim=ridge-Vector3.up*(.09f*size);
                var left=rim-lateral*(.15f*size);var right=rim+lateral*(.15f*size);
                var light=Mats.Lit(Hx(i%2==0?"77944C":"839943"));
                var dark=Mats.Lit(Hx(i%2==0?"526B37":"607A3E"));
                m.Rod(stem,joint,.035f*size,dark);
                m.Triangle(light,joint,left,ridge);m.Triangle(light,left,tip,ridge);
                m.Triangle(dark,joint,ridge,right);m.Triangle(dark,ridge,tip,right);
                m.Triangle(dark,joint,tip,left);m.Triangle(dark,joint,right,tip);
            }
        }

        void Planting()
        {
            var m = new VenueMesh(); var leaves = new StreetPlanting(maintained: true);
            int s = 10;
            foreach (var p in new[] { new Vector2(-40, 1.4f), new Vector2(40, 1.4f), new Vector2(-40, 38), new Vector2(40, 38), new Vector2(-35.9f, 20.8f), new Vector2(22.8f, 17.9f), new Vector2(40, 21) })
                PlantPot(m, leaves, V(p.x, FY, p.y), 1.2f, s++);
            foreach(int side in new[]{-1,1})
            {
                BroadleafPot(m,V(side*9.34f,FY,25.8f),1.3f,side*26);
                BroadleafPot(m,V(side*4.7f,FY+.48f,25.55f),.68f,side*42);
            }
            // 小树靠外侧边墙，宽走道和展位入口保持净空。
            foreach(var at in new[]{V(-36,FY,10.4f),V(24.1f,FY,29.6f),V(-21.5f,FY,37.9f),V(8.5f,FY,36.7f)})
            {
                float crown=2.02f;
                m.Turn(at,_timber,new(.39f,0),new(.53f,.62f),new(.47f,.68f),new(0,.68f));
                m.Rod(at+V(0,.63f,0),at+V(0,crown+.12f,0),.13f,_timber);
                for(int i=0;i<3;i++)
                {
                    var offset=Quaternion.Euler(0,120*i+17,0)*Vector3.forward*.39f;
                    m.Rod(at+V(0,1.62f,0),at+offset+V(0,crown+.16f,0),.08f,_timber);
                    leaves.Add(PlantSpecies.Boxwood,at+offset+V(0,crown,0),1.38f,1.23f,s++);
                }
                BlockWalk(_fittings,at,1.07f,1.07f);
            }
            m.Build(_fittings, "展厅花槽与盆栽"); leaves.Build(_fittings, "展厅绿植");
        }

    }
}
