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
            cloth=Finish("venueUpholstery",p.Business switch {
                "venue_cinema"=>"A13F52", "venue_ktv"=>tier switch {0=>"947298",1=>"7D879D",2=>"91849A",_=>"CDC0B7"},
                "venue_bar"=>tier switch {0=>"A65F59",1=>"B3A589",2=>"86856A",_=>"85A7A3"},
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
            a.FloorLighting();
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
            string tile=place.Business=="venue_pachinko"?"venueStone":bar||lounge||cinema||tier>0&&place.Business=="venue_restaurant"?"venueHonedStone":tier==0?"suburbShopTile":"venueStone";
            string tint=cinema?"704746":bar?tier switch {0=>"E5AF78",1=>"9E8069",2=>"A28368",_=>"DCB597"}:
                lounge?tier switch {0=>"A89098",1=>"9D8984",2=>"AA8276",_=>"84747A"}:
                place.Business switch {"venue_billiards"=>"FFE8CC","venue_pachinko"=>"C6AC99",
                    "venue_restaurant"=>tier switch {0=>"FFDFB9",1=>"FFCEA2",2=>"FBC092",_=>"FFCCA9"},_=>"F2E3CA"};
            var floor=DistrictFinishes.Tile(tile,new Vector2(width/3.2f,floorDepth/3.2f),ArtDirection.Hex(tint));
            if(tier>=2 && (bar||lounge))
            {
                var probe=PropForms.Group(room,"石材与金属室内反射",V(0,1.70f,depth*.50f)).gameObject.AddComponent<ReflectionProbe>();
                probe.mode=UnityEngine.Rendering.ReflectionProbeMode.Custom;
                probe.customBakedTexture=Resources.Load<Cubemap>("OldTown/Surfaces/roomReflection");
                probe.size=V(width,3.6f,depth);probe.boxProjection=true;probe.intensity=tier==3?.68f:.46f;
            }
            Prims.Box(room,place.Business=="venue_pachinko"?"PachinkoFloor":"Body",V(0,.045f,floorDepth*.5f),V(width,.09f,floorDepth),floor,true)
                .AddComponent<PlaceMarker>().PlaceId=place.Id;
            float h=cinema?4.25f:3.18f;
            // The open cutaway shows light from the full room. Keep contact shading local
            // to the back counter instead of casting a roof-edge stripe through the aisle.
            if(!pit)FloorWash(V(0,.096f,depth*.92f),width*.99f,depth*.28f,true);
            if(!pit)
            {
                var cornice=Prims.Box(room,"背柜上檐投影",V(0,h+.07f,depth-.65f),V(width,.15f,1.45f),wall);
                cornice.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            }
            LightAt(V(0,pit?-1.05f:h-.40f,depth*(pit?.69f:.83f)),pit?6.5f:width*.51f,pit?3.6f:2.25f);
            var rearWall=place.Business=="venue_restaurant"?Finish("roomLimewash",tier==3?"FFE4C9":"FFCA98"):
                place.Business=="venue_billiards"?Finish("roomLimewash","FFE1C5"):wall;
            m.Box(V(0,h*.5f,depth),width,h,.23f,rearWall);
            var dado=Finish("roomLimewash",bar?"788384":cinema?"975E58":lounge?"88838B":"9BA783");
            m.Box(V(0,.51f,depth-.14f),width-.20f,.92f,.11f,dado);
            m.Box(V(0,1.02f,depth-.19f),width,.085f,.13f,metal);
            if(bar||lounge||cinema)
            {
                var panels=Finish("venueUpholstery",bar?(tier==0?"8F8080":tier==2?"8C8A64":"837D7B"):cinema?"A26565":tier switch {0=>"AE8590",1=>"A28D8B",2=>"AC9288",_=>"DBCDC1"});
                float bay=width/Mathf.Ceil(width/1.35f);
                for(float x=-width*.5f+bay*.5f;x<width*.5f;x+=bay)
                {
                    m.Box(V(x,(h+1.05f)*.5f,depth-.142f),bay-.035f,h-1.07f,.068f,panels);
                    m.Box(V(x-bay*.5f+.025f,(h+1.05f)*.5f,depth-.186f),.025f,h-1.1f,.035f,metal);
                }
                m.Box(V(0,h-.06f,depth-.24f),width,.12f,.28f,tier==0?timber:metal);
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
            var surface=place.Business=="venue_bar"?Finish("venueHonedStone",tier switch {0=>"C6A582",1=>"D5B189",2=>"CAB29C",_=>"E6CEB3"}):
                place.Business=="venue_restaurant"&&tier>0?Finish("venueHonedStone","F2D5AD"):tier>=2?cream:timber;
            m.Cushion(at+Vector3.up*(h+.035f),w+.16f,.12f,1.37f,.10f,surface);
            m.Box(at+V(0,.14f,-.61f),w-.05f,.13f,.075f,metal);
            var front=place.Business=="venue_bar"?Finish("roomLimewash",tier switch {0=>"927B54",1=>"72684F",2=>"4E5038",_=>"747C6E"}):timber;
            if(place.Business=="venue_bar")
            {
                m.Cushion(at+V(0,h*.47f,-.06f),w+.04f,h*.93f,1.25f,.17f,front);
                return;
            }
            if(place.Business=="venue_restaurant"&&tier>0)
            {
                var finish=Finish("roomLimewash",tier==1?"BA8E62":tier==2?"AA907A":"929D92");
                m.Box(at+V(0,h*.54f,-.622f),w-.10f,h*.83f,.065f,finish);
                return;
            }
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
            var frame=place.Business=="venue_bar"?Finish("officeSlate","7A7164"):timber;
            m.Cushion(P(0,.54f,0),.68f,.12f,.65f,.12f,upholstery);
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                m.Rod(P(x*.29f,.10f,z*.28f),P(x*.23f,z==1?1.02f:.53f,z*.23f),.072f,frame);
            if(tier>=2)
                m.Parts.Box(P(0,.89f,.29f),V(.64f,.40f,.13f),upholstery,rot);
            else for(int i=-1;i<=1;i++)m.Rod(P(i*.16f,.63f,.25f),P(i*.16f,1.02f,.28f),.05f,timber);
            m.Parts.Box(P(0,1.01f,.27f),V(.67f,.13f,.09f),timber,rot);
        }
        private void Table(Vector3 at,float w,float d,bool set, bool contactShadow = true)
        {
            if (contactShadow) DistrictRoomArt.ContactShadow(room,at+Vector3.up*(place.Business=="venue_poker"?.014f:.098f),w+.32f,d+.26f);
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                m.Rod(at+V(x*(w*.5f-.19f),.08f,z*(d*.5f-.15f)),at+V(x*(w*.5f-.24f),.91f,z*(d*.5f-.20f)),.11f,timber);
            m.Cushion(at+Vector3.up*.95f,w,.16f,d,.14f,timber);
            if(!set)return;
            if(tier>0)m.Cushion(at+Vector3.up*1.033f,w-.36f,.025f,d-.27f,.09f,cream);
            for(int s=-1;s<=1;s+=2)for(int edge=-1;edge<=1;edge+=2)
            {
                var bowl=at+V(s*w*.25f,1.058f,edge*.42f);
                m.Turn(bowl,cream,new(.07f,0),new(.14f,.035f),new(.19f,.12f),new(.16f,.13f),new(.055f,.04f),new(0,.04f));
                m.Turn(bowl,Finish("venueHonedStone","DAB982"),new(.12f,.085f),new(.11f,.106f),new(0,.11f));
                m.Turn(bowl+V(.06f,0,-.035f),Finish("roomLimewash","748444"),new(.04f,.106f),new(0,.121f));
            }
        }
        private void Restaurant()
        {
            int tables=2*LeisureRoomLayout.DiningRows(tier)*LeisureRoomLayout.DiningColumns(tier);
            for(int table=0;table<tables;table++)
            {
                var (x,z)=LeisureRoomLayout.DiningTable(place,table);
                var at=V(x,0,z);
                Table(at,tier==1?3.09f:2.85f,tier==0?1.65f:1.80f,true);
                for(int i=0;i<4;i++)
                {
                    LeisureRoomLayout.TrySpot(place,table*4+i,out var spot);
                    Chair(V(spot.X,0,spot.Z),spot.Facing+180,cloth);
                }
                Prims.Shape(PrimitiveType.Cylinder,room,"ServingDish",at+Vector3.up*1.055f,V(.45f,.024f,.33f),cream);
                if(tier==3)
                {
                    m.Box(at+V(.39f,1.08f,.03f),.24f,.055f,.14f,dark);
                    Terminal(at+V(.39f,1.23f,.05f),.44f,false);
                }
            }
            Desk("ServiceCounter",V(0,0,depth-1.45f),width*.73f,1.25f);
            DisplayShelf(depth-.40f,width*.58f,false);
            ServiceCounterEquipment();
        }
        private void DisplayShelf(float z,float span,bool drinks)
        {
            if(drinks && tier>=2)m.Box(V(0,2.08f,z+.11f),span,1.53f,.18f,Finish("brushedAlloy",tier==3?"96A29B":"A49B83"));
            for(int j=0;j<2;j++)
            {
                float y=1.49f+j*.71f;
                m.Box(V(0,y,z-.12f),span+.12f,.10f,.55f,drinks?Finish("venueTimber","DABE98"):metal);
                if(drinks)m.Box(V(0,y+.11f,z-.055f),span-.25f,.034f,.05f,
                    Mats.Glow(ArtDirection.Hex("E9BA7F"),new Color(.98f,.56f,.23f),false));
                int count=Mathf.Max(5,Mathf.RoundToInt(span/(drinks?.47f:.83f)));
                for(int i=0;i<count;i++)
                {
                    if((i+j*2)%7==3 || !drinks && (i+j)%4==1)continue;
                    var baseAt=V(((i+.5f)/count-.5f)*(span-.45f),y+.05f,z-.14f);
                    if(drinks)
                    {
                        var glass=Finish("brushedAlloy",i%3==0?"94AE7C":i%3==1?"DEAD66":"B88762");
                        float h=.41f+((i+j*3)%4)*.077f;
                        m.Turn(baseAt,glass,new(.095f,0),new(.123f,.04f),new(.12f,h*.66f),new(.05f,h*.81f),new(.049f,h),new(0,h));
                        if(i%3!=1)m.Turn(baseAt,cream,new(.124f,h*.22f),new(.123f,h*.42f));
                    }
                    else m.Turn(baseAt,cream,new(.065f,0),new(.14f,.035f),new(.17f,.15f),new(.14f,.15f),new(.07f,.045f));
                }
            }
        }
        private void Bar()
        {
            Desk("Counter",V(0,0,depth-2.50f),width*.76f,LeisureRoomLayout.BarCounterHeight);
            PropForms.Group(room,LeisureVenueEntrance.Reception,V(width*.10f,.09f,depth-1.48f));
            DisplayShelf(depth-.35f,width*.72f,true);
            LightAt(V(0, 2.8f, depth - .86f), 4.2f, 3.5f);
            int pendants=tier==3?3:2;
            for(int j=0;j<pendants;j++)
            {
                var lamp=V((j-(pendants-1)*.5f)*width*(tier==0?.14f:.25f),2.74f,depth-2.45f);
                m.Rod(lamp,lamp+Vector3.up*.84f,.033f,metal);
                m.Turn(lamp,Finish("brushedAlloy","C38E55"),new(.39f,0),new(.40f,.05f),new(.24f,.27f),new(.08f,.34f));
                m.Turn(lamp-Vector3.up*.014f,LightStrip("FFD49C"),new(.37f,0),new(0,0));
                LightAt(lamp-Vector3.up*.18f,5.8f,7.5f);
            }
            for(int i=-2;i<=2;i++)
            {
                var at=V(LeisureRoomLayout.BarStoolX(place,i+2),.10f,LeisureRoomLayout.BarStoolZ(place));
                FloorWash(V(at.x,.101f,at.z),1.42f,1.22f,true);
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
                FloorWash(at+Vector3.up*.095f,3.4f,3.1f,true);
                var top=tier==3?Finish("venueHonedStone","D1BD9F"):Finish("venueTimber",tier==0?"D2AD8A":"B99A75");
                m.Turn(at,top,new(.93f,.90f),new(.96f,.94f),new(.96f,1.03f),new(.90f,1.06f),new(0,1.06f));
                for(int seat=0;seat<3;seat++)
                {
                    float angle=seat*120f+22f;
                    Chair(at+Quaternion.Euler(0,angle,0)*Vector3.forward*1.18f,angle,cloth);
                }
                SmallPlant(at+Vector3.up*1.06f,.49f);
                m.Turn(at+V(.32f,1.06f,-.14f),LightStrip("F3CCA5"),new(.082f,0),new(.087f,.14f),new(0,.14f));
                FloorWash(at+V(0,1.067f,0),1.67f,1.67f,false);
            }
        }
        private void Karaoke()
        {
            float back=depth-.28f,span=Mathf.Min(7.9f,width*.54f);
            float stageX=LeisureRoomLayout.StageX(place),seatingX=tier==1?-width*.21f:width*.19f;
            float seatingZ=depth*(tier==0?.61f:.63f);
            m.Cushion(V(stageX,.16f,back-1.3f),span+3,.20f,2.8f,.39f,
                tier==3?LightStrip("A9DDD7"):tier==2?LightStrip("CC9B6F"):dark);
            m.Cushion(V(stageX,.25f,back-1.3f),span+2.91f,.045f,2.71f,.37f,
                tier==1?timber:Finish("venueHonedStone",tier switch {0=>"AF939F",2=>"B7998C",_=>"C9BFC0"}));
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
                FloorWash(stand+V(0,.006f,0),1.12f,.88f,true);
                m.Turn(stand,metal,new(.30f,0),new(.27f,.06f),new(.036f,.12f),new(.030f,1.14f));
                m.Rod(stand+V(0,1.13f,0),stand+V(-.21f,1.38f,-.1f),.065f,dark);
                m.Parts.Lobe(stand+V(-.22f,1.39f,-.10f),V(.066f,.074f,.06f),metal,2);
                var couch=PropForms.Group(room,"点歌卡座",V(seatingX+(s<0?-1.10f:2.07f),.09f,seatingZ+(s<0?-2.10f:.52f)));
                couch.localRotation=Quaternion.Euler(0,s<0?180:90,0);
                float length=s<0?4.85f:4.02f;
                var c=new VenueMesh();var frame=Finish("officeSlate","6F6372");
                var seat=cloth;
                c.Cushion(V(0,.16f,0),length-.11f,.18f,1.53f,.15f,frame);
                c.Cushion(V(0,.36f,0),length,.35f,1.64f,.17f,seat);
                c.Cushion(V(0,.86f,.60f),length,.99f,.47f,.17f,seat);
                for(int j=-1;j<=1;j++)
                {
                    c.Cushion(V(j*(length-.46f)/3,.56f,-.12f),(length-.48f)/3-.035f,.22f,1.02f,.13f,seat);
                    var pillow=PropForms.Group(couch,"软靠垫",V(j*(length-.53f)/3,.94f,.26f));
                    pillow.localRotation=Quaternion.Euler(-13,0,j*3);
                    var pad=new VenueMesh();
                    pad.Cushion(Vector3.zero,(length-.53f)/3-.09f,.70f,.36f,.15f,cloth);
                    pad.Build(pillow,"弧面靠包");
                }
                foreach(int end in new[]{-1,1})c.Cushion(V(end*(length*.5f-.12f),.64f,-.03f),.23f,.34f,1.38f,.10f,seat);
                c.Build(couch,"软包底座、分缝座垫与靠包");
            }
            var corner=V(seatingX+2.07f,.09f,seatingZ-2.10f);
            m.Cushion(corner+Vector3.up*.34f,1.50f,.53f,1.44f,.14f,cloth);
            m.Cushion(corner+Vector3.up*.57f,1.31f,.21f,1.18f,.13f,cloth);
            m.Cushion(corner+V(0,.83f,-.53f),1.52f,.75f,.36f,.11f,cloth);
            var center=V(seatingX-.69f,.10f,seatingZ+.12f);
            m.Cushion(center,5.26f,.035f,4.82f,.17f,Finish("venueUpholstery",tier==3?"8A807D":"7C6F80"));
            m.Cushion(center+Vector3.up*.48f,2.20f,.13f,1.24f,.20f,Finish("officeSlate","786D70"));
            m.Box(center+Vector3.up*.25f,1.62f,.36f,.75f,dark);
            m.Turn(center+V(.62f,.55f,0),cream,new(.09f,0),new(.105f,.11f),new(.07f,.21f),new(.05f,.20f));
            SmallPlant(center+V(-.52f,.55f,0),tier==3?.69f:.44f);
            for(int i=0;i<2;i++)
            {
                var grip=center+V(.04f+i*.24f,.57f,-.24f);
                m.Rod(grip,grip+V(.08f,.03f,.34f),.064f,metal);
                m.Parts.Lobe(grip+V(.08f,.034f,.36f),Vector3.one*.065f,dark,i);
            }
        }
    }
}
