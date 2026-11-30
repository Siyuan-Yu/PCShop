using PCShopSell.Core.World;
using UnityEngine;
using static PCShopSell.Game.Runtime.VenueMesh;

namespace PCShopSell.Game.Runtime
{
    internal sealed partial class LeisureRoomArt
    {
        private readonly Transform room;
        private readonly Place place;
        private readonly float width,depth;
        private readonly int tier;
        private readonly VenueMesh m=new();
        private readonly Material timber,metal,wall,cloth,cream,dark;
        private readonly Material felt=Mats.Lit(ArtDirection.Hex("56845D"));
        private LeisureRoomArt(Transform root,Place p,float w,float d)
        {
            room=root;place=p;width=w;depth=d;tier=p.Tier;
            timber=Finish("venueTimber",tier==0?"E5C6A4":tier==3?"E5DBCA":"EEE0CD");
            metal=Finish("steel",tier==3?"C1CED1":tier==2?"B8A99A":"C9BAA3");
            wall=Finish(tier switch {0=>"venueRoughcast",1=>"roomLimewash",2=>"venueStone",_=>"pearlCeramic"});
            cloth=Finish("venueCanvas",p.Business switch {
                "venue_cinema"=>"A13F52", "venue_ktv"=>tier switch {0=>"947298",1=>"7D879D",2=>"91849A",_=>"CDC0B7"},
                "venue_bar"=>tier switch {0=>"A65F59",1=>"E5D5C1",2=>"AA9B87",_=>"85A7A3"},
                _=>tier==3?"859CA2":"C8B397"});
            cream=Finish("creamTile","E5D8BB");dark=Finish("slate","736D6B");
        }
        internal static void Build(Transform root,Place p,float w,float d)
        {
            var a=new LeisureRoomArt(root,p,w,d);a.Shell();a.WallLights();
            switch(p.Business)
            {
                case "venue_restaurant": a.Restaurant();break;
                case "venue_bar": a.Bar();break;
                case "venue_ktv": a.Karaoke();break;
                case "venue_cinema": a.Cinema();break;
                case "venue_billiards": a.Billiards();break;
                case "venue_pachinko": a.Pachinko();break;
                case "venue_claw": a.Claw();break;
                case "venue_poker": a.Poker();break;
            }
            if(p.Tier>0 && (p.Business is "venue_ktv" or "venue_restaurant" or "venue_bar" or "venue_billiards"))a.Plants();
            a.m.Build(root,"场内木作、座席及专用设备");
        }
        private void Plants()
        {
            var leaves=new StreetPlanting(maintained:true);
            for(int s=-1;s<=1;s+=2)
            {
                var pot=V(s*(width*.5f-.98f),.095f,depth-1.18f);
                m.Turn(pot,cream,new(.36f,0),new(.38f,.082f),new(.50f,.71f),new(.52f,.78f),new(.46f,.78f));
                leaves.Add(PlantSpecies.Broadleaf,pot+Vector3.up*.69f,1.44f,1.42f,92+s);
                leaves.Add(PlantSpecies.Reeds,pot+Vector3.up*.72f,1.10f,1.83f,17+s);
            }
            leaves.Build(room,"营业厅角落的盆栽");
        }
        private void Shell()
        {
            bool pit=place.Business=="venue_poker",cinema=place.Business=="venue_cinema";
            float floorDepth=pit?CellarFront:depth;
            bool lounge=place.Business=="venue_ktv";
            bool bar=place.Business=="venue_bar";
            string tile=place.Business=="venue_pachinko"?"suburbCement":bar?(tier==3?"interiorPorcelain":"officeSlate"):cinema||lounge?"officeCarpet":tier switch {
                0=>"suburbShopTile",1=>"creamTile",2=>"venueStone",_=>"interiorPorcelain"};
            string tint=cinema?"997482":bar?(tier==0?"988984":tier==3?"EADDD1":"C9BAB3"):lounge?(tier==0?"AD97B3":tier==3?"B0A8B8":"CBBDCB"):tier==3?"EBE0D8":"F2E3CA";
            var floor=DistrictFinishes.Tile(tile,new Vector2(width/3.2f,floorDepth/3.2f),ArtDirection.Hex(tint));
            Prims.Box(room,place.Business=="venue_pachinko"?"PachinkoFloor":"Body",V(0,.045f,floorDepth*.5f),V(width,.09f,floorDepth),floor,true)
                .AddComponent<PlaceMarker>().PlaceId=place.Id;
            float h=cinema?4.25f:3.18f;
            // The rear eave still shades the equipment when the street-facing roof is cut away.
            var ceiling=Prims.Box(room,"剖切后檐投影",V(0,h+.14f,depth*.90f),V(width,.16f,depth*.20f),wall);
            ceiling.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            LightAt(V(0,pit?-1.05f:h-.40f,depth*(pit?.69f:.83f)),pit?6.5f:width*.51f,pit?3.6f:2.25f);
            m.Box(V(0,h*.5f,depth),width,h,.23f,wall);
            var dado=bar||lounge||cinema?Finish("officeSlate",bar?"596268":cinema?"71434D":"6A626E"):Finish("suburbEnamel","859075");
            m.Box(V(0,.51f,depth-.14f),width-.20f,.92f,.11f,dado);
            m.Box(V(0,1.02f,depth-.19f),width,.085f,.13f,metal);
            if(bar||lounge||cinema)
            {
                var panels=Finish(bar?"suburbEnamel":"venueCanvas",bar?(tier==0?"41434D":tier==2?"61766B":"607683"):cinema?"744351":tier switch {0=>"79647F",1=>"9B919E",2=>"847B87",_=>"C8BFC4"});
                float bay=width/Mathf.Ceil(width/1.35f);
                for(float x=-width*.5f+bay*.5f;x<width*.5f;x+=bay)
                {
                    m.Box(V(x,(h+1.05f)*.5f,depth-.142f),bay-.035f,h-1.07f,.068f,panels);
                    m.Box(V(x-bay*.5f+.025f,(h+1.05f)*.5f,depth-.186f),.025f,h-1.1f,.035f,metal);
                }
                m.Box(V(0,h-.06f,depth-.24f),width,.12f,.28f,timber);
            }
            float wing=(width-2.6f)*.5f;
            for(int s=-1;s<=1;s+=2)
            {
                float x=s*(width*.5f-.10f);
                m.Box(V(x,.42f,depth*.5f),.20f,.84f,depth,wall);
                m.Box(V(x,.88f,depth*.5f),.24f,.09f,depth,timber);
                m.Box(V(s*(wing+2.6f)*.5f,.31f,0),wing,.62f,.19f,wall);
                m.Box(V(s*(wing+2.6f)*.5f,.65f,0),wing,.065f,.22f,timber);
                for(float z=2;z<depth-1;z+=3)
                    m.Box(V(x-s*.115f,.46f,z),.052f,.68f,.11f,timber);
                if(pit)continue;
                // Reveal the equipment through the open front. Return walls carry the windows
                // and acoustic panels visible along both sides of the painted cutaways.
                float end=depth*(cinema?.23f:.36f);
                m.Box(V(x,1.85f,(depth+end)*.5f),.20f,2.04f,depth-end,wall);
                for(float z=end+.9f;z<depth-.6f;z+=2.5f)
                {
                    m.Box(V(x-s*.127f,1.90f,z),.061f,1.35f,1.66f,timber);
                    m.Box(V(x-s*.169f,1.90f,z),.031f,1.19f,1.50f,cinema||lounge?cloth:Finish("civicGlazing","CCC2AD"));
                    m.Box(V(x-s*.188f,1.90f,z),.035f,1.2f,.059f,metal);
                    if(tier>0)
                    {
                        m.Box(V(x+s*.11f,1.65f,z),.065f,1.56f,1.52f,timber);
                        m.Box(V(x+s*.151f,1.66f,z),.033f,1.37f,1.35f,Finish("civicGlazing","DBE2CF"));
                        m.Box(V(x+s*.18f,1.66f,z),.045f,1.40f,.069f,cream);
                    }
                }
                for(float z=end+.42f;z<depth-.35f;z+=3.9f)
                {
                    m.Box(V(x-s*.14f,2.37f,z),.18f,.38f,.19f,metal);
                    m.Box(V(x-s*.25f,2.40f,z),.11f,.28f,.13f,Mats.Glow(ArtDirection.Hex("F6D69C"),new Color(1,.64f,.25f),false));
                }
                m.Box(V(x,2.91f,(depth+end)*.5f),.28f,.10f,depth-end+.18f,timber);
                if(cinema||LeisureArchitecture.IsHall(place.Business))
                {
                    float xbay=s*(width*.28f);
                    m.Box(V(xbay,1.41f,0),width*.24f,1.44f,.13f,wall);
                    OldTownSurfaces.Panel(room,"venueAmberDisplay",V(xbay,1.43f,-.10f),new Vector2(width*.22f,1.16f));
                    for(int j=-1;j<=1;j++)m.Box(V(xbay+j*width*.096f,1.42f,-.13f),.069f,1.20f,.10f,timber);
                    m.Box(V(xbay,2.10f,0),width*.25f,.088f,.34f,metal);
                    if(tier>0)
                    {
                        float outer=width*.5f,inner=1.35f,bay=width*.22f;
                        float a=Mathf.Abs(xbay)-bay*.5f,b=Mathf.Abs(xbay)+bay*.5f;
                        m.Box(V(s*(inner+a)*.5f,1.44f,0),a-inner,2.78f,.22f,wall);
                        m.Box(V(s*(b+outer)*.5f,1.44f,0),outer-b,2.78f,.22f,wall);
                        m.Box(V(s*(outer+inner)*.5f,2.49f,0),outer-inner,.68f,.22f,wall);
                        m.Box(V(s*(outer+inner)*.5f,2.88f,0),outer-inner,.14f,.32f,cream);
                        m.Box(V(s*1.30f,1.43f,-.09f),.15f,2.8f,.3f,timber);
                    }
                }
            }
            if(tier>0)
            {
                m.Box(V(0,2.72f,0),2.63f,.24f,.31f,metal);
                m.Box(V(0,2.94f,-.33f),3.06f,.15f,.93f,Finish("venueCanvas",tier<=1?"57858B":"C3B79D"));
            }
            m.Box(V(0,.105f,0),2.65f,.065f,.46f,metal);
        }
        private void LightAt(Vector3 at,float range,float intensity)
        {
            var lamp=PropForms.Group(room,"室内暖光",at).gameObject.AddComponent<Light>();
            lamp.type=LightType.Point;lamp.color=ArtDirection.Hex("FFCD8E");lamp.range=range;
            lamp.intensity=intensity;lamp.shadows=LightShadows.None;
        }
        private void Desk(string name,Vector3 at,float w,float h=1.10f)
        {
            Prims.Box(room,name,at+Vector3.up*h*.5f,V(w,h,1.2f),timber);
            var surface=place.Business=="venue_bar"?Finish(tier<2?"officeSlate":"interiorPorcelain",tier==0?"99938C":"DDD2BE"):tier>=2?cream:timber;
            m.Cushion(at+Vector3.up*(h+.035f),w+.16f,.12f,1.37f,.10f,surface);
            m.Box(at+V(0,.14f,-.61f),w-.05f,.13f,.075f,metal);
            var front=place.Business=="venue_bar"?Finish("suburbEnamel",tier==0?"526054":tier==3?"617C7C":"7A8073"):timber;
            int doors=Mathf.Max(2,Mathf.RoundToInt(w/1.3f));
            for(int j=0;j<doors;j++)
            {
                float x=((j+.5f)/doors-.5f)*w;
                m.Box(at+V(x,h*.55f,-.617f),w/doors-.12f,h*.65f,.065f,front);
                m.Box(at+V(x,h*.78f,-.66f),.23f,.032f,.045f,metal);
            }
        }
        private void Reception(bool cinema=false)
        {
            float x=width*(cinema?.25f:.34f),z=cinema?3.8f:2.8f;
            Desk(LeisureVenueEntrance.Counter,V(x,0,z),cinema?3.7f:2.6f);
            PropForms.Group(room,LeisureVenueEntrance.Reception,V(x,.09f,z+1.07f));
            m.Cushion(V(x+.58f,1.25f,z+.08f),.51f,.11f,.34f,.04f,dark);
            CounterTerminal(V(x+.22f,1.21f,z+.07f));
            SmallPlant(V(x-.78f,1.21f,z),.55f);
        }
        private void Chair(Vector3 at,float yaw,Material upholstery)
        {
            var rot=Quaternion.Euler(0,yaw,0);
            Vector3 P(float x,float y,float z)=>at+rot*V(x,y,z);
            m.Cushion(P(0,.54f,0),.68f,.12f,.65f,.12f,upholstery);
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                m.Rod(P(x*.29f,.10f,z*.28f),P(x*.23f,z==1?1.02f:.53f,z*.23f),.072f,timber);
            for(int i=-1;i<=1;i++)m.Rod(P(i*.16f,.63f,.25f),P(i*.16f,1.02f,.28f),.05f,timber);
            m.Parts.Box(P(0,1.01f,.27f),V(.67f,.13f,.09f),timber,rot);
        }
        private void Table(Vector3 at,float w,float d,bool set)
        {
            DistrictRoomArt.ContactShadow(room,at+Vector3.up*(place.Business=="venue_poker"?.014f:.098f),w+.32f,d+.26f);
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                m.Rod(at+V(x*(w*.5f-.19f),.08f,z*(d*.5f-.15f)),at+V(x*(w*.5f-.24f),.91f,z*(d*.5f-.20f)),.11f,timber);
            m.Cushion(at+Vector3.up*.95f,w,.16f,d,.14f,timber);
            if(!set)return;
            if(tier>0)m.Cushion(at+Vector3.up*1.033f,w-.36f,.025f,d-.27f,.09f,cream);
            for(int s=-1;s<=1;s+=2)
            {
                var bowl=at+V(s*w*.28f,1.035f,0);
                m.Turn(bowl,cream,new(.07f,0),new(.14f,.035f),new(.19f,.12f),new(.16f,.13f),new(.055f,.04f),new(0,.04f));
                for(int j=0;j<2;j++)m.Rod(bowl+V(-.14f,.012f,.30f+j*.044f),bowl+V(.21f,.012f,.30f+j*.044f),.016f,timber);
            }
        }
        private void Restaurant()
        {
            for(int table=0;table<2*LeisureRoomLayout.DiningRows(tier)*LeisureRoomLayout.DiningColumns(tier);table++)
            {
                    var (x,z)=LeisureRoomLayout.DiningTable(place,table);
                    var at=V(x,0,z);
                    Table(at,2.85f,1.65f,true);
                    for(int k=-1;k<=1;k+=2)
                    {
                        Chair(at+V(k*.69f,0,1.13f),0,cloth);
                        Chair(at+V(k*.69f,0,-1.13f),180,cloth);
                    }
                    Prims.Shape(PrimitiveType.Cylinder,room,"ServingDish",at+Vector3.up*1.055f,V(.45f,.024f,.33f),cream);
            }
            Desk("ServiceCounter",V(0,0,depth-1.45f),width*.73f,1.25f);
            DisplayShelf(depth-.40f,width*.58f,false);
            ServiceCounterEquipment();
        }
        private void DisplayShelf(float z,float span,bool drinks)
        {
            m.Box(V(0,2.08f,z+.11f),span,1.53f,.18f,timber);
            for(int j=0;j<2;j++)
            {
                float y=1.49f+j*.71f;
                m.Box(V(0,y,z-.12f),span+.12f,.10f,.55f,metal);
                if(drinks)m.Box(V(0,y+.11f,z-.055f),span-.25f,.034f,.05f,
                    Mats.Glow(ArtDirection.Hex("E9BA7F"),new Color(.98f,.56f,.23f),false));
                int count=Mathf.Max(5,Mathf.RoundToInt(span/.65f));
                for(int i=0;i<count;i++)
                {
                    var baseAt=V(((i+.5f)/count-.5f)*(span-.45f),y+.05f,z-.14f);
                    if(drinks)
                    {
                        var glass=Finish("civicGlazing",i%3==0?"6F835C":i%3==1?"C08859":"9A7254");
                        float h=.33f+((i+j*3)%4)*.055f;
                        m.Turn(baseAt,glass,new(.094f,0),new(.11f,.04f),new(.11f,h*.66f),new(.046f,h*.81f),new(.045f,h),new(0,h));
                        m.Turn(baseAt,cream,new(.111f,h*.20f),new(.111f,h*.47f));
                    }
                    else m.Turn(baseAt,cream,new(.065f,0),new(.14f,.035f),new(.17f,.15f),new(.14f,.15f),new(.07f,.045f));
                }
            }
        }
        private void Bar()
        {
            Desk("Counter",V(0,0,depth-2.50f),width*.76f,1.32f);
            DisplayShelf(depth-.35f,width*.72f,true);
            for(int j=-1;j<=1;j++)
            {
                var lamp=V(j*width*.225f,2.80f,depth-2.25f);
                m.Rod(lamp,lamp+Vector3.up*.55f,.029f,metal);
                m.Turn(lamp,metal,new(.31f,0),new(.32f,.04f),new(.09f,.23f),new(.03f,.25f));
                m.Parts.Lobe(lamp-Vector3.up*.015f,V(.16f,.042f,.16f),cream,j+2);
            }
            for(int i=-2;i<=2;i++)
            {
                var at=V(LeisureRoomLayout.BarStoolX(place,i+2),.10f,LeisureRoomLayout.BarStoolZ(place));
                var glass=V(at.x+.16f,1.42f,depth-2.60f);
                m.Turn(glass,cream,new(.058f,0),new(.088f,.016f),new(.083f,.18f),new(.060f,.22f));
                if(tier==0)m.Turn(at,dark,new(.33f,0),new(.34f,.08f),new(.29f,.58f),new(.33f,.67f));
                else m.Turn(at,metal,new(.33f,0),new(.32f,.06f),new(.12f,.14f),new(.085f,.59f),new(.28f,.64f));
                m.Turn(at,cloth,new(.27f,.62f),new(.39f,.67f),new(.40f,.76f),new(.35f,.80f),new(0,.80f));
                m.Arc(at+Vector3.up*.35f,Vector3.right*.26f,Vector3.forward*.26f,0,360,18,.035f,metal);
            }
            BarFittings();
            int rounds=tier switch {1=>3,2=>5,3=>2,_=>1};
            for(int i=0;i<rounds;i++)
            {
                bool pair=tier==3||i>=3;
                var at=V(tier==0?width*.34f:pair?((i%2)*2-1)*width*.29f:(i-1)*width*.29f,0,depth*(tier==0?.40f:i>=3?.53f:.27f));
                m.Turn(at,metal,new(.47f,.09f),new(.46f,.15f),new(.13f,.29f),new(.13f,.88f),new(.44f,.92f));
                m.Turn(at,timber,new(.93f,.90f),new(.96f,.94f),new(.96f,1.03f),new(.90f,1.06f),new(0,1.06f));
                for(int seat=0;seat<3;seat++)
                {
                    float angle=seat*120f+22f;
                    Chair(at+Quaternion.Euler(0,angle,0)*Vector3.forward*1.18f,angle,cloth);
                }
                m.Turn(at+Vector3.up*1.06f,cream,new(.11f,0),new(.15f,.04f),new(.13f,.29f));
            }
        }
        private void Karaoke()
        {
            float back=depth-.28f,span=Mathf.Min(7.9f,width*.54f);
            float stageX=LeisureRoomLayout.StageX(place),seatingX=tier==1?-width*.21f:width*.19f;
            float seatingZ=depth*(tier==0?.61f:.63f);
            m.Cushion(V(stageX,.16f,back-1.3f),span+3,.20f,2.8f,.39f,tier==3?LightStrip("A9DDD7"):dark);
            m.Cushion(V(stageX,.25f,back-1.3f),span+2.91f,.045f,2.71f,.37f,
                tier==1?timber:Finish(tier==3?"interiorPorcelain":"officeSlate",tier==0?"AF939F":"D4C2AF"));
            SongTerminal(V(stageX-span*.5f-1.56f,.09f,back-2.19f));
            if(tier==0)span*=.54f;
            m.Box(V(stageX,2.10f,back-.12f),span,2.25f,.17f,dark);
            OldTownSurfaces.Panel(room,tier==3?"venueGardenScreen":"venueSingingScreen",V(stageX,2.10f,back-.228f),new Vector2(span-.24f,2.04f));
            for(int s=-1;s<=1;s+=2)
            {
                float x=stageX+s*(tier==0?width*.38f:span*.5f+.78f);
                m.Cushion(V(x,1.24f,back-.19f),.92f,2.10f,.67f,.09f,dark);
                foreach(float y in new[]{.91f,1.66f})
                    m.Arc(V(x,y,back-.542f),Vector3.right*.27f,Vector3.up*.27f,0,360,24,.055f,metal);
                var stand=V(stageX+s*1.38f,.27f,LeisureRoomLayout.MicrophoneZ(place));
                m.Turn(stand,metal,new(.30f,0),new(.27f,.06f),new(.036f,.12f),new(.030f,1.14f));
                m.Rod(stand+V(0,1.13f,0),stand+V(-.21f,1.38f,-.1f),.065f,dark);
                m.Parts.Lobe(stand+V(-.22f,1.39f,-.10f),V(.066f,.074f,.06f),metal,2);
                var couch=PropForms.Group(room,"点歌卡座",V(seatingX+(s<0?-1.10f:2.07f),.09f,seatingZ+(s<0?-2.10f:.52f)));
                couch.localRotation=Quaternion.Euler(0,s<0?180:90,0);
                float length=s<0?4.85f:4.02f;
                var c=new VenueMesh();var frame=Finish("officeSlate","6F6372");
                var seat=cloth;
                c.Cushion(V(0,.29f,0),length,.36f,1.47f,.14f,frame);
                c.Cushion(V(0,.72f,.55f),length,.79f,.36f,.11f,seat);
                for(int j=-1;j<=1;j++)
                {
                    c.Cushion(V(j*(length-.46f)/3,.56f,-.12f),(length-.48f)/3-.035f,.22f,1.02f,.13f,seat);
                    c.Parts.Box(V(j*(length-.53f)/3,.87f,.34f),V((length-.53f)/3-.11f,.55f,.20f),cloth,Quaternion.Euler(-11,0,0));
                }
                foreach(int end in new[]{-1,1})c.Cushion(V(end*(length*.5f-.12f),.64f,-.03f),.23f,.34f,1.38f,.10f,seat);
                c.Build(couch,"分缝座垫、靠包与木底座");
            }
            var center=V(seatingX-.69f,.10f,seatingZ+.12f);
            m.Cushion(center,5.26f,.035f,4.82f,.17f,cloth);
            m.Cushion(center+Vector3.up*.48f,2.20f,.13f,1.24f,.20f,Finish("officeSlate","786D70"));
            m.Box(center+Vector3.up*.25f,1.62f,.36f,.75f,dark);
            m.Turn(center+V(.62f,.55f,0),cream,new(.09f,0),new(.105f,.11f),new(.07f,.21f),new(.05f,.20f));
            SmallPlant(center+V(-.52f,.55f,0),tier==3?.69f:.44f);
        }
    }
}
