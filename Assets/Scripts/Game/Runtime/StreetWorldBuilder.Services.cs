using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using UnityEngine;
using static PCShopSell.Game.Runtime.VenueMesh;

namespace PCShopSell.Game.Runtime
{
    public sealed partial class StreetWorldBuilder
    {
        // Street-level stairs retain the transit plot. The roof projection follows each painted elevation.
        public static (float width,float depth,float centerZ,float top) StationCanopyLayout(string id,float w,float d)
        {
            (float span,float run,float center,float height) profile=id switch
            {
                "metro_b"         => (1.14f,.96f,.515f,3.59f),
                "metro_community" => (1.16f,.94f,.474f,3.67f),
                "metro_center"    => (1.09f,1.02f,.49f,3.60f),
                "metro_park"      => (1.23f,1.03f,.515f,3.76f),
                "metro_expo"      => (1.18f,.89f,.532f,4.08f),
                "metro_luxury"    => (1.14f,.97f,.55f,4.09f),
                "metro_garden"    => (1.25f,.82f,.544f,3.81f),
                _                 => (1.07f,1.08f,.48f,3.57f)
            };
            return (w*profile.span,d*profile.run,d*profile.center,profile.height);
        }

        private bool BuildServiceExterior(Transform root, PlaceVisual site, float width, float depth)
        {
            var place=site.Place;
            if (place.Kind==PlaceKind.Station)
            {
                if(place.Id==StarterStation) return false;
                ServiceArchitecture.Station(root,place,width,depth,ArtDistrict(place.StreetId));
                return true;
            }
            bool hospital=place.Business==GameSession.HospitalBusiness;
            bool agency=place.Kind==PlaceKind.Agency, bank=place.Business==GameSession.BankBusiness;
            bool centre=place.Id==GameSession.EnterpriseCenterId, local=place.Id==GameSession.LifeServicePlace;
            if(!(hospital||agency||bank||centre||local)) return false;

            int district=ArtDistrict(place.StreetId);
            float height=PlannedPlaceHeight(place);
            ServiceArchitecture.Building(root,place,width,depth,height,district);
            if(hospital || centre)
                ServiceArchitecture.Reception(root,place,width,district,hospital);
            else if(agency)
                ServiceArchitecture.Agency(root,place,width,district,_city.AgencyCoverageName(place));
            else if(bank)
                ServiceArchitecture.Bank(root,place,width);
            else
                ServiceArchitecture.CommunityDesk(root,place,width);

            BuildShopDownlights(root,width*.54f,2.8f);
            var light=V(width*.43f,2.37f,-.31f);
            site.OpenOnly.Add(Prims.Box(root,"门旁营业灯",light,V(.16f,.09f,.05f),Mats.Unlit(UiGreen)));
            site.ClosedOnly.Add(Prims.Box(root,"门旁闭店灯",light,V(.16f,.09f,.05f),Mats.Lit(ArtDirection.Clay)));
            site.LabelPos=root.TransformPoint(V(0,height+1.1f,depth*.34f));
            return true;
        }
    }

    internal static class ServiceArchitecture
    {
        // Each swatch belongs to the same district as the painted elevation it was taken from.
        // The atlas supplies the view behind glass. Frames, reveals, signs and canopies cast real shadows.
        private static readonly Material[] Inserts=new Material[34];
        private static Material Inset(int cell)
        {
            if(Inserts[cell]) return Inserts[cell];
            var material=new Material(Resources.Load<Shader>("OldQuarter/QuarterPaint")) {name="街区 / 服务设施彩绘 "+cell};
            material.SetTexture("_BaseMap",Resources.Load<Texture2D>("OldTown/Surfaces/serviceFronts"));
            material.SetFloat("_Ink",.60f);
            // Recover the painted midtones and dark glass after the game's daytime grading.
            // The pigment still goes through the street shader's sun, weather and night response.
            Vector2 response=cell switch
            {
                0 => new Vector2(2.0f,.067f),
                <4 => new Vector2(1.72f,.031f),
                <8 => new Vector2(1.08f,.009f),
                8 => new Vector2(1.78f,.061f),
                <12 => new Vector2(1.54f,.043f),
                <16 => new Vector2(1.35f,.020f),
                16 => new Vector2(1.40f,.025f),
                17 or 19 => new Vector2(1.48f,.055f),
                18 or 20 or 23 => new Vector2(1.20f,.015f),
                21 => new Vector2(.91f,0),
                22 => new Vector2(.82f,0),
                28 => new Vector2(1.38f,.025f),
                >=29 and <=32 => new Vector2(1.53f,.043f),
                33 => new Vector2(1.17f,.018f),
                _ => new Vector2(2.02f,.031f)
            };
            material.SetVector("_PigmentResponse",new Vector4(response.x,response.y,0,0));
            // Two rows of small opening inserts, followed by three rows of four surface swatches.
            int slot=cell switch {28=>15, >=29 and <=32=>8+cell-29,33=>22,_=>cell};
            int size=slot<16?128:256;
            int x=slot<16?slot%8*size:(slot-16)%4*size;
            int y=slot<16?slot/8*size:256+(slot-16)/4*size;
            int width=size;
            if(slot==15)width=64;
            if(cell==28)x+=64;
            if(slot>=8 && slot<=11)
            {
                width=cell>=29?40:88;
                if(cell>=29)x+=88;
            }
            if(slot==22)
            {
                width=cell==33?64:192;
                if(cell==33)x+=192;
            }
            material.SetTextureScale("_BaseMap",new Vector2(width-5,size-5)/1024f);
            material.SetTextureOffset("_BaseMap",new Vector2((x+2.5f)/1024,(1024-y-size+2.5f)/1024));
            Inserts[cell]=material;
            return material;
        }

        private static Material Metal(int district) => Mats.Lit(ArtDirection.Hex(district switch
            {0=>"695A46",1=>"615A4E",2=>"667974",_=>"70858A"}),.32f,.14f);
        private static Material Edge(int district) => Finish(district==3?"pearlCeramic":"ivoryPlaster",district==0?"E5CEAD":"FFFAEE");
        private static Material Lacquer(string hex) => Mats.Lit(ArtDirection.Hex(hex),.24f);
        private static void Panel(Transform root,string name,Vector3 at,float w,float h,int cell)
        {
            Prims.Shape(PrimitiveType.Quad,root,name,at,V(w,h,1),Inset(cell));
        }

        internal static void Building(Transform root,Place p,float w,float d,float h,int district)
        {
            bool bank=p.Business==GameSession.BankBusiness,agency=p.Kind==PlaceKind.Agency;
            bool tall=h>8;
            var wall=Inset(24+district);
            var body=Prims.Box(root,"服务楼外墙",V(0,h*.5f,d*.5f),V(w,h,d),wall,true);
            body.AddComponent<PlaceMarker>().PlaceId=p.Id;
            var stone=Edge(district);
            var m=new VenueMesh();
            m.Box(V(0,.18f,d*.5f),w+.17f,.36f,d+.17f,stone);
            m.Box(V(0,h+.085f,d*.5f),w+.25f,.17f,d+.25f,stone);
            var roof=district==0?Inset(bank?18:agency?17:16):district==1?Inset(23):
                DistrictFinishes.Tile(district==2?"parkSlate":"brushedAlloy",new Vector2(w/5,d/5));
            Prims.Box(root,"平屋面",V(0,h+.19f,d*.5f),V(w+.09f,.12f,d+.09f),
                roof);
            float coping=district==0 && agency?.12f:.32f;
            for(int side=-1;side<=1;side+=2)
            {
                var rim=district==0 && agency?Lacquer("435044"):stone;
                m.Box(V(side*w*.5f,h+.24f,d*.5f),.19f,coping,d+.22f,rim);
                m.Box(V(0,h+.24f,(side+1)*d*.5f),w+.18f,coping,.16f,rim);
            }
            if(district==3)
                GardenStructures.StreetFront(root,w,d,h,windowDisplay:false);
            else if(!(agency && district==0))
                RoofVent(root,m,w,d,h,district==0);
            if(bank)
                for(int side=-1;side<=1;side+=2)
                    m.Box(V(side*w*.32f,h+.39f,d*.73f),w*.24f,.35f,d*.27f,Lacquer("78844C"));
            if(tall && (district==0||district==3))
            {
                var pilaster=Edge(district);
                int divisions=district==3?4:1;
                for(int i=0;i<=divisions;i++)
                    m.Box(V((i/(float)divisions-.5f)*(w-.38f),h*.5f,-.08f),district==3?.24f:.33f,h,.22f,pilaster);
            }
            bool community=p.Id==GameSession.LifeServicePlace;
            bool enterprise=p.Id==GameSession.EnterpriseCenterId;
            int levels=tall?(enterprise?5:4):community?1:0;
            for(int face=0;face<4;face++)
            {
                var elevation=DistrictRoomArt.Group(root,"外墙窗列",V(0,0,d*.5f),face*90);
                float span=face%2==0?w:d,front=-(face%2==0?d:w)*.5f;
                int bays=tall?(enterprise && face%2==0?5:face%2==0?4:3):community?Mathf.Max(2,Mathf.RoundToInt(span/3.5f)):2;
                int first=face==0 || district==0?1:0;
                var frames=new VenueMesh();
                for(int floor=first;floor<=levels;floor++)
                    for(int bay=0;bay<bays;bay++)
                    {
                        float baseY=tall && !enterprise?4.88f:3.85f,top=h-(district==3?1.35f:.32f);
                        float y=floor==0?1.53f:baseY+(floor-.5f)*(top-baseY)/levels;
                        float x=((bay+.5f)/bays-.5f)*span*(tall && district==0?.88f:1);
                        float ww=span/bays*(community?.78f:district==0?.55f:district==1?.63f:.78f);
                        Window(elevation,frames,V(x,y,front),ww,floor==0?1.55f:community?1.88f:district==1?1.53f:1.75f,district,community?28:enterprise?15:-1);
                    }
                frames.Build(elevation,"内退窗框与滴水台");
            }
            m.Build(root,"基座、檐口和屋面收边");
            var apron=district==0?DistrictFinishes.Tile("creamTile",new Vector2(w/4,.9f),ArtDirection.Hex("DAC2AA")):
                DistrictFinishes.Tile("graniteWalk",new Vector2(w/4,.9f));
            CityArchitecture.StreetApron(root,w,paving:apron);
        }

        private static void RoofVent(Transform root,VenueMesh m,float w,float d,float h,bool large)
        {
            float span=large?w*.26f:.81f,depth=large?d*.20f:.75f,height=large?.92f:.64f;
            var at=V(w*(large?.17f:.22f),h+.24f+height*.5f,d*.68f);
            var alloy=Finish("brushedAlloy","BCB8A8");
            Prims.Box(root,"通风机箱",at,V(span,height,depth),alloy);
            m.Box(at+V(0,height*.5f,0),span+.08f,.07f,depth+.09f,Edge(0));
            for(int i=0;i<5;i++)m.Box(at+V((i-2)*span*.14f,0,-depth*.51f),span*.047f,height*.62f,.034f,Metal(0));
            if(large)m.Box(at+V(-span*.72f,-height*.31f,.18f),span*.57f,height*.28f,depth*.44f,alloy);
            if(large)
            {
                var vent=V(-w*.32f,h+.71f,d*.68f);
                m.Turn(vent,Metal(0),new Vector2(.16f,-.47f),new Vector2(.15f,.41f),
                    new Vector2(.23f,.46f),new Vector2(.23f,.54f),new Vector2(0,.54f));
            }
        }
        private static void Window(Transform root,VenueMesh m,Vector3 at,float width,float height,int district,int insert=-1)
        {
            var trim=Edge(district);var frame=Metal(district);
            m.Box(at+V(0,0,-.032f),width+.24f,height+.19f,.10f,trim);
            m.Box(at+V(0,0,-.092f),width+.09f,height+.08f,.095f,frame);
            Panel(root,"窗内玻璃",at+V(0,0,-.145f),width-.025f,height-.025f,insert<0?district:insert);
            m.Box(at+V(0,height*.5f+.055f,-.10f),width+.25f,.12f,.32f,trim);
            m.Box(at+V(.04f,0,-.163f),.047f,height,.04f,frame);
            m.Box(at+V(0,-height*.5f-.055f,-.12f),width+.27f,.105f,.32f,trim);
        }

        private static void Entrance(Transform root,VenueMesh m,float width,int district,float height=2.7f)
        {
            var frame=Metal(district);
            m.Box(V(0,height*.5f+.07f,-.05f),width+.16f,height+.12f,.18f,frame);
            Panel(root,"玻璃门扇",V(0,height*.5f+.06f,-.151f),width-.055f,height-.085f,district+8);
            m.Box(V(0,height*.5f+.06f,-.178f),.049f,height-.09f,.047f,frame);
            for(int side=-1;side<=1;side+=2)
            {
                m.Box(V(side*.104f,1.12f,-.21f),.036f,.43f,.074f,frame);
                if(width>4)m.Box(V(side*width*.31f,height*.5f+.06f,-.177f),.054f,height-.09f,.046f,frame);
            }
            m.Box(V(0,height-.53f,-.177f),width,.053f,.054f,frame);
            m.Box(V(0,.065f,-.21f),width+.12f,.095f,.42f,Edge(district));
        }
        private static void Sign(Transform root,VenueMesh m,string name,float w,float y,float z,float h,Material board,Color ink)
        {
            m.Box(V(0,y,z),w,h,.16f,board);
            Prims.SignText(root,name,V(0,y,z-.097f),w*.90f,h*.97f,ink);
        }
        private static void Canopy(Transform root,VenueMesh m,float w,float projection,int district,Material surface,bool posts,float height=3.02f)
        {
            var at=V(0,height,-projection*.5f);
            if(district==3) GardenStructures.Plate(root,"圆角门廊檐",at,V(w,.18f,projection),surface);
            else Prims.Box(root,"门廊雨棚",at,V(w,.16f,projection),surface);
            var metal=Metal(district);
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*(w*.5f-.14f);
                if(posts)m.Box(V(x,height*.5f,-projection+.16f),.13f,height,.13f,metal);
                else m.Rod(V(x,height-.47f,-.10f),V(x,height-.08f,-projection+.11f),.052f,metal);
            }
        }

        internal static void Reception(Transform root,Place p,float w,int district,bool hospital)
        {
            var m=new VenueMesh();var metal=Metal(district);var stone=Edge(district);
            Entrance(root,m,w*(hospital?.40f:.42f),district,3.65f);
            for(int side=-1;side<=1;side+=2)
                Window(root,m,V(side*w*.367f,1.68f,0),w*(district==0?.135f:.213f),2.45f,district,29+district);
            float span=w*(district==0?.55f:district==1?.69f:.90f);
            var fascia=district>=2?stone:Lacquer(district==0?"859079":"5A7776");
            Canopy(root,m,span,1.76f,district,!hospital?stone:district==2?Finish("brushedAlloy","97AFA9"):fascia,true,4.03f);
            Sign(root,m,p.Name,span*(district==0?1:.83f),4.52f,district==0?-1.66f:-.64f,.98f,fascia,district>=2?ArtDirection.Hex("345653"):ArtDirection.Cream);
            if(hospital)
            {
                float x=w*(district==0?.326f:district==2?-.17f:-.38f);
                m.Box(V(x,1.91f,-.54f),1.37f,3.69f,.81f,stone);
                var green=Lacquer(district==3?"24735E":"477962");
                m.Box(V(x,2.15f,-.97f),.24f,.85f,.055f,green);
                m.Box(V(x,2.15f,-.975f),.78f,.24f,.061f,green);
                if(district==0)
                    for(int side=-1;side<=1;side+=2)
                        m.Parts.FlowerBed(V(side*w*.407f,.12f,-.53f),1.87f,.46f,4+side);
            }
            else
            {
                for(int side=-1;side<=1;side+=2)
                    m.Box(V(side*w*.255f,2.03f,-.44f),.58f,3.96f,.72f,stone);
                m.Box(V(w*.30f,1.36f,-.16f),.63f,1.21f,.14f,metal);
                for(int i=0;i<4;i++)m.Box(V(w*.30f,1.66f-i*.17f,-.25f),.46f,.05f,.026f,stone);
            }
            m.Build(root,hospital?"门诊接待与医疗标识":"办事大厅入口");
        }

        internal static void Agency(Transform root,Place p,float w,int district,string coverage)
        {
            var m=new VenueMesh();var frame=Metal(district);
            var fascia=Lacquer(district==0?"9C7948":district==3?"486A64":"557776");
            Entrance(root,m,w*.21f,district);
            for(int side=-1;side<=1;side+=2)
            {
                var at=V(side*w*.298f,1.48f,-.09f);float span=w*.29f;
                m.Box(at,span+.23f,1.98f,.21f,frame);
                Panel(root,"两排房源卡",at+V(0,0,-.12f),span,1.76f,district+4);
                m.Box(at+V(0,-1.00f,-.08f),span+.29f,.14f,.33f,Edge(district));
            }
            Canopy(root,m,w*(district==0?.42f:.94f),district==0?.92f:.7f,district,district==0?Lacquer("77846D"):fascia,false);
            Sign(root,m,p.Name,w*.96f,district==3?3.55f:3.66f,district==3?-1.09f:-.22f,.88f,fascia,ArtDirection.Cream);
            Prims.SignText(root,() => GameText.Format("{0} · 租售办理", GameText.Translate(coverage)),V(0,2.42f,-.21f),w*.20f,.18f,ArtDirection.Cream);
            if(district==0)
                foreach(int side in new[]{-1,1})m.Parts.FlowerBed(V(side*w*.30f,.14f,-.52f),w*.27f,.48f,4+side);
            m.Build(root,"房源橱窗和租售门厅");
        }

        internal static void Bank(Transform root,Place p,float w)
        {
            var m=new VenueMesh();var green=Lacquer("4E6552");
            Entrance(root,m,w*.225f,0);
            for(int side=-1;side<=1;side+=2)
            {
                float x=w*(side<0?-.32f:.24f),span=w*.17f;
                Window(root,m,V(x,1.56f,0),span,1.76f,0,8);
                for(int bar=-2;bar<=2;bar++)m.Box(V(x+bar*span*.16f,1.56f,-.23f),.037f,1.72f,.047f,Metal(0));
                m.Box(V(x,1.59f,-.23f),span,.049f,.052f,Metal(0));
                m.Parts.FlowerBed(V(x,.12f,-.51f),span,.46f,3+side);
            }
            float atm=w*.413f;
            m.Box(V(atm,1.22f,-.18f),1.04f,2.10f,.38f,green);
            Panel(root,"柜员机屏幕和出钞口",V(atm,1.22f,-.384f),.88f,1.87f,12);
            m.Box(V(atm,1.04f,-.42f),.69f,.09f,.20f,Metal(0));
            Canopy(root,m,w*.94f,.76f,0,green,false);
            Sign(root,m,p.Name,w*.96f,3.67f,-.20f,.72f,green,ArtDirection.Cream);
            m.Build(root,"银行临街自助服务");
        }

        internal static void CommunityDesk(Transform root,Place p,float w)
        {
            var m=new VenueMesh();var trim=Metal(1);var blue=Lacquer("51777A");
            Entrance(root,m,w*.24f,1);
            for(int side=-1;side<=1;side+=2)
            {
                var at=V(side*w*.32f,1.48f,-.10f);
                m.Box(at,w*.25f,1.76f,.22f,trim);
                Panel(root,side<0?"通知栏":"办事窗口",at+V(0,0,-.12f),w*.25f-.14f,1.61f,side<0?13:14);
                m.Box(at+V(0,-.92f,-.08f),w*.25f+.09f,.13f,side<0?.25f:.50f,Edge(1));
            }
            Canopy(root,m,w*.94f,.87f,1,blue,false);
            Sign(root,m,p.Name,w*.95f,3.52f,-.18f,.79f,blue,ArtDirection.Cream);
            m.Build(root,"社区办事及公示窗口");
        }

        internal static void Station(Transform root,Place p,float w,float d,int district)
        {
            var m=new VenueMesh();
            var frame=Metal(district);
            var stone=Finish(district<2?"cutStone":"ivoryPlaster",district==0?"C9B397":"EFEAE4");
            var paving=DistrictFinishes.Tile(district==0?"creamTile":"limestoneWalk",new Vector2(w/4,d/4));
            var landing=Prims.Box(root,"站口基座",V(0,.11f,d*.50f),V(w,.22f,d),paving,true);
            landing.AddComponent<PlaceMarker>().PlaceId=p.Id;
            // The public travel point is at grade. The short flight leads to the covered landing.
            const int steps=5;
            const float rise=.142f,run=.53f;
            for(int i=0;i<steps;i++)
            {
                float y=.22f+(i+1)*rise;
                var at=V(0,y*.5f,.25f+(i+.5f)*run);
                m.Box(at,w-.82f,y,run+.025f,stone);
                m.Box(V(0,y-.023f,at.z-run*.5f),w-.84f,.044f,.063f,paving);
            }
            float rearStart=.25f+steps*run;
            m.Box(V(0,.47f,(d+rearStart)*.5f),w-.82f,.94f,d-rearStart,paving);
            var cheek=DistrictFinishes.Tile(district==1?"buffBrick":district==3?"pearlCeramic":"cutStone",new Vector2(d/3,1));
            float wallHeight=district<2?1.35f:1.18f;
            var roof=StreetWorldBuilder.StationCanopyLayout(p.Id,w,d);
            float roofFront=roof.centerZ-roof.depth*.5f;
            float supportTop=roof.top-(district<2?.11f:.24f);
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*(w*.5f-.25f);
                Prims.Box(root,"踏步侧墙",V(x,wallHeight*.5f,d*.50f),V(.48f,wallHeight,d),cheek);
                m.Box(V(x,wallHeight+.04f,d*.5f),.57f,.09f,d+.09f,stone);
                foreach(float z in new[]{Mathf.Max(.26f,roofFront+.26f),Mathf.Min(d-.26f,roofFront+roof.depth-.26f)})
                {
                    float postTop=supportTop-(district<2?(z-roof.centerZ)*Mathf.Tan(3*Mathf.Deg2Rad):0);
                    m.Box(V(x,(postTop+wallHeight)*.5f,z),.20f,postTop-wallHeight,.22f,frame);
                    m.Box(V(x,1.46f,z),.27f,.12f,.29f,stone);
                }
                float railX=side*(w*.5f-.94f);
                var bottom=V(railX,1.15f,.26f);
                var top=bottom+V(0,rise*steps,run*steps);
                m.Rod(bottom,top,.062f,frame);
                m.Rod(top,top+V(0,0,1.36f),.062f,frame);
                for(int i=0;i<3;i++)
                {
                    var joint=Vector3.Lerp(bottom,top,i*.5f);
                    m.Box(joint+V(0,-.44f,0),.047f,.90f,.047f,frame);
                }
                m.Box(top+V(0,-.45f,1.36f),.048f,.92f,.048f,frame);
            }
            var roofAt=V(0,roof.top-(district<2?.09f:.18f),roof.centerZ);
            if(district>=2)
            {
                var ceramic=Inset(district==2?21:22);
                GardenStructures.Plate(root,"站棚金属包边",roofAt,V(roof.width+.11f,.25f,roof.depth+.10f),district==3?Finish("brushedAlloy"):stone);
                GardenStructures.Plate(root,"站棚屋面",roofAt+V(0,.13f,0),V(roof.width,.10f,roof.depth),ceramic);
                if(district==3)
                {
                    bool garden=p.Id=="metro_garden";
                    var tilt=Quaternion.Euler(0,0,garden?-24:-11);
                    var alloy=Finish("brushedAlloy");
                    var solar=Inset(33);
                    for(int lane=-1;lane<=1;lane++)
                    {
                        float panelWidth=w*(garden?.15f:.118f);
                        var at=roofAt+V(lane*w*.239f,garden?.56f:.42f,.02f);
                        foreach(float z in new[]{-.27f,.27f})
                            m.Box(at+V(0,garden?-.20f:-.13f,z*d),.14f,garden?.40f:.26f,.13f,frame);
                        m.Parts.Box(at,V(panelWidth,.09f,roof.depth*.76f),alloy,tilt);
                        var module=Prims.Box(root,"光伏电池板",at+tilt*V(0,.058f,0),
                            V(panelWidth-.045f,.032f,roof.depth*.75f),solar);
                        module.transform.localRotation=tilt;
                    }
                }
            }
            else
            {
                var pigment=Inset(district==0?19:20);
                var tilt=Quaternion.Euler(3,0,0);
                Prims.Box(root,"咬合金属板站棚",roofAt,V(roof.width,.18f,roof.depth),pigment).transform.localRotation=tilt;
                int seams=district==0?8:p.Id=="metro_center"?5:6;
                for(int i=0;i<=seams;i++)
                {
                    float offset=(i/(float)seams-.5f)*(district==0?roof.width-.08f:roof.depth-.12f);
                    var local=district==0?V(offset,.109f,0):V(0,.109f,offset);
                    var seam=district==0?V(.032f,.047f,roof.depth-.12f):V(roof.width-.07f,.047f,.032f);
                    m.Parts.Box(roofAt+tilt*local,seam,frame,tilt);
                }
            }
            var enamel=Lacquer(district==3?"3E6066":district==0?"435656":"495D72");
            float signY=district<2?roof.top+.03f:roof.top-.19f;
            float signSpan=p.Id=="metro_garden"?.82f:p.Id=="metro_luxury"?.87f:p.Id=="metro_park"?.65f:.45f;
            Sign(root,m,p.Name,w*signSpan,signY,roofFront-.13f,.69f,enamel,ArtDirection.Cream);
            var marker=V(-w*.50f+.03f,1.03f,-.18f);
            m.Box(marker,.42f,2.06f,.43f,enamel);
            m.Box(marker+V(0,.89f,0),.63f,.53f,.46f,enamel);
            Prims.SignText(root,"M",marker+V(0,.89f,-.24f),.51f,.39f,ArtDirection.Cream);
            var board=DistrictRoomArt.Group(root,"站内导向牌",V(w*.5f-.52f,1.99f,d*.60f),90);
            foreach(float x in new[]{-.80f,.80f})
                Prims.Box(board,"牌架立柱",V(x,-.54f,.09f),V(.07f,1.00f,.08f),frame);
            Prims.Box(board,"搪瓷站牌",Vector3.zero,V(2.28f,.84f,.08f),frame);
            Prims.Box(board,"导向面",V(0,0,-.06f),V(2.15f,.72f,.035f),stone);
            Prims.SignText(board,() => GameText.Format("{0}   进站 →",GameText.Translate(p.Name)),V(0,.02f,-.088f),2.02f,.39f,ArtDirection.Ink);
            m.Build(root,"进站踏步、金属栏杆与顶棚构架");
        }
    }
}
