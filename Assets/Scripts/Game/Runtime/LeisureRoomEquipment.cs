using UnityEngine;
using PCShopSell.Core.World;
using static PCShopSell.Game.Runtime.VenueMesh;

namespace PCShopSell.Game.Runtime
{
    internal sealed partial class LeisureRoomArt
    {
        internal const float CellarFront=3.75f;
        private void Pachinko()
        {
            Reception();
            for(int i=0;i<LeisureVenueEntrance.PachinkoCabinetCount;i++)
                BuildPachinkoCabinet(i, depth-2f);
        }

        private void BuildPachinkoCabinet(int i, float z, bool playfield = false)
        {
            float x=(i-1)*2.6f;
            // Preserve the cabinet's original transform and physical envelope for aisle navigation.
            var enamel=Finish("roomLimewash","A9A48B");
            Prims.Box(room,LeisureVenueEntrance.CabinetName(i),V(x,1.35f,z),V(2.2f,2.7f,.82f),enamel);
            m.Cushion(V(x,2.74f,z),2.31f,.14f,1.01f,.14f,metal);
            m.Cushion(V(x,2.85f,z-.06f),2.23f,.36f,1.02f,.14f,Finish("brushedAlloy","C39F70"));
            m.Box(V(x,2.85f,z-.58f),.72f,.27f,.065f,LightStrip("E9CC87"));
            LightAt(V(x,2.90f,z-.91f),2.9f,3.8f);
            FloorWash(V(x,.098f,z-.29f),3.2f,2.8f,true);
            m.Box(V(x,1.78f,z-.45f),1.96f,1.55f,.105f,metal);
            m.Box(V(x,1.78f,z-.51f),1.82f,1.40f,.045f,Finish("venueHonedStone","B5A786"));
            m.Box(V(x,2.48f,z-.56f),1.85f,.078f,.10f,cream);
            m.Arc(V(x,1.86f,z-.57f),Vector3.right*.73f,Vector3.up*.56f,0,360,32,.040f,metal);
            m.Arc(V(x,1.80f,z-.573f),Vector3.right*.79f,Vector3.up*.61f,9,172,22,.061f,cream);
            for(int side=-1;side<=1;side+=2)
                m.Box(V(x+side*1.02f,1.45f,z-.45f),.09f,2.48f,.09f,Finish("brushedAlloy","D5BD8E"));
            for(int s=-1;s<=1;s+=2)m.Box(V(x+s*.94f,1.72f,z-.55f),.057f,1.49f,.07f,cream);
            if (!playfield)
            {
                for(int row=0;row<5;row++)for(int col=0;col<7;col++)
                {
                    var peg=V(x+(col-3)*.18f+(row%2)*.073f,1.43f+row*.17f,z-.56f);
                    m.Parts.Lobe(peg,V(.029f,.029f,.035f),cream,col+11*row);
                }
            }
            m.Cushion(V(x,.89f,z-.57f),1.94f,.12f,.35f,.06f,metal);
            for(int b=0;b<9;b++)m.Parts.Lobe(V(x-.70f+b*.11f,.98f,z-.63f),V(.048f,.048f,.048f),cream,3+b);
            m.Box(V(x-.17f,.53f,z-.43f),1.24f,.39f,.055f,timber);
            m.Parts.Lobe(V(x+.73f,.65f,z-.52f),V(.12f,.12f,.14f),metal,4);
        }
        private void Claw()
        {
            Reception();var enamel=Finish("roomLimewash","A6B68F");
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*1.65f,z=depth-2;
                m.Cushion(V(x,.47f,z),2.65f,.85f,1.64f,.12f,enamel);
                m.Cushion(V(x,2.83f,z),2.77f,.29f,1.75f,.13f,enamel);
                m.Cushion(V(x,2.995f,z),2.64f,.13f,1.65f,.12f,enamel);
                m.Box(V(x,2.72f,z-.87f),2.56f,.06f,.057f,LightStrip("EBD5A4"));
                FloorWash(V(x,.098f,z-.22f),3.8f,3.1f,true);
                m.Box(V(x,1.8f,z+.74f),2.54f,1.90f,.10f,metal);
                m.Box(V(x,1.0f,z-.05f),2.44f,.11f,1.49f,cream);
                for(int s=-1;s<=1;s+=2) for(int end=-1;end<=1;end+=2)
                    m.Box(V(x+s*1.25f,1.86f,z+end*.75f),.07f,1.9f,.07f,metal);
                Prims.Shape(PrimitiveType.Quad,room,"礼品机前玻璃",V(x,1.86f,z-.758f),V(2.44f,1.73f,1),DistrictFinishes.VillaPane(balustrade:true));
                m.Box(V(x,2.62f,z-.52f),2.32f,.066f,.16f,Mats.Glow(ArtDirection.Hex("FFF0BF"),new Color(1,.79f,.39f),false));
                LightAt(V(x,2.42f,z-.35f),2.25f,3);
                m.Box(V(x,2.56f,z),2.33f,.08f,.10f,metal);
                m.Rod(V(x+.23f,2.55f,z),V(x+.23f,2.1f,z),.035f,dark);
                for(int k=0;k<3;k++)
                {
                    float a=k*Mathf.PI*2/3;var origin=V(x+.23f,2.14f,z);
                    var knee=origin+V(Mathf.Cos(a)*.16f,-.15f,Mathf.Sin(a)*.16f);
                    m.Rod(origin,knee,.041f,metal);m.Rod(knee,origin+V(Mathf.Cos(a)*.09f,-.23f,Mathf.Sin(a)*.09f),.035f,metal);
                }
                for(int i=0;i<11;i++)
                {
                    var at=V(x-.85f+(i%4)*.54f+(i/4%2)*.09f,1.18f+(i/8)*.27f,z-.42f+(i/4%2)*.60f);
                    var fur=Finish("venueUpholstery",(i%4) switch {0=>"E7D7B4",1=>"CC9B7E",2=>"9EA998",_=>"CEB3B2"});
                    m.Parts.Lobe(at,V(.22f,.25f,.15f),fur,i);
                    m.Parts.Lobe(at+V(0,.26f,0),V(.20f,.19f,.16f),fur,i+2);
                    for(int s=-1;s<=1;s+=2)
                    {
                        m.Parts.Lobe(at+V(s*.12f,.43f,0),V(.073f,i%2==0?.135f:.078f,.06f),fur,i);
                        m.Parts.Lobe(at+V(s*.075f,.28f,-.145f),Vector3.one*.024f,dark,i);
                    }
                }
                m.Cushion(V(x,.89f,z-.87f),2.35f,.13f,.39f,.09f,enamel);
                m.Rod(V(x-.45f,.94f,z-.9f),V(x-.45f,1.11f,z-.94f),.043f,metal);
                m.Parts.Lobe(V(x-.45f,1.13f,z-.94f),Vector3.one*.082f,cloth,3);
                m.Box(V(x+.40f,.52f,z-.84f),.60f,.29f,.05f,dark);
            }
        }
        private void Billiards()
        {
            Reception();float z=depth-5;
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*3.2f;
                DistrictRoomArt.ContactShadow(room,V(x,.099f,z),5.10f,2.90f);
                for(int sx=-1;sx<=1;sx+=2)for(int sz=-1;sz<=1;sz+=2)
                    m.Turn(V(x+sx*1.69f,.09f,z+sz*.86f),timber,new(.18f,0),new(.17f,.12f),new(.12f,.46f),new(.22f,.69f),new(.23f,.86f));
                m.Cushion(V(x,1f,z),4.92f,.28f,2.70f,.19f,timber);
                m.Cushion(V(x,1.15f,z),4.58f,.06f,2.37f,.09f,felt);
                for(int s=-1;s<=1;s+=2)
                {
                    for(int j=-1;j<=1;j++)
                        m.Turn(V(x+j*2.18f,1.19f,z+s*1.10f),dark,new(.132f,0),new(.132f,.013f),new(0,.013f));
                    for(int j=-1;j<=1;j+=2)m.Cushion(V(x+j*1.10f,1.22f,z+s*1.18f),1.90f,.12f,.13f,.06f,felt);
                    m.Cushion(V(x+s*2.27f,1.22f,z),.13f,.12f,1.89f,.06f,felt);
                }
                for(int j=0;j<7;j++)
                    m.Parts.Lobe(V(x+(j%3)*.18f-.58f,1.255f,z+(j/3)*.18f-.28f),Vector3.one*.074f,j%3==0?cream:j%3==1?cloth:metal,j);
                m.Parts.Lobe(V(x+1.28f,1.255f,z+.16f),Vector3.one*.074f,cream,10);
                for(int k=-1;k<=1;k+=2)m.Rod(V(x+k*1.19f,4.32f,z),V(x+k*1.19f,2.99f,z),.029f,dark);
                m.Cushion(V(x,2.95f,z),2.94f,.12f,.29f,.07f,dark);
                m.Box(V(x,2.879f,z),2.76f,.029f,.23f,LightStrip("FAEAC4"));
                LightAt(V(x,2.74f,z),4.25f,2.2f);
            }
            m.Box(V(0,1.74f,depth-.23f),2.45f,.14f,.23f,timber);
            m.Box(V(0,.36f,depth-.30f),2.45f,.15f,.40f,timber);
            for(int i=0;i<7;i++)m.Rod(V((i-3)*.29f,.41f,depth-.31f),V((i-3)*.28f,2.35f,depth-.28f),.049f,timber);
            m.Box(V(3.12f,2.20f,depth-.23f),1.63f,.78f,.13f,dark);
            for(int i=0;i<2;i++)m.Box(V(2.79f+i*.67f,2.20f,depth-.31f),.42f,.19f,.025f,LightStrip(i==0?"BD775D":"86B0A9"));
        }
        private void Cinema()
        {
            Reception(true);
            float back=depth-.22f;
            float cx=-1.7f;
            m.Box(V(cx,2.40f,back),8.3f,3.26f,.19f,dark);
            m.Box(V(cx,2.38f,back-.12f),7.86f,2.90f,.065f,cream);
            if(tier==1)OldTownSurfaces.Panel(room,"venueFilmScreen",V(cx,2.38f,back-.164f),new Vector2(7.75f,2.81f));
            var velvet=Finish("venueCanvas","8C5961");
            float sideA=-width*.44f,sideB=width*.148f,front=depth*.39f;
            // The ticket lobby is on the other side of the auditorium wall. The cutaway
            // drops in front of the seats and steps up where the screen meets the wall.
            for(int s=-1;s<=1;s+=2)
            {
                float x=s<0?sideA:sideB;
                m.Box(V(x,.64f,(front+depth)*.5f),.19f,1.10f,depth-front,velvet);
                m.Box(V(x,2.03f,depth-1.55f),.20f,2.15f,3.1f,velvet);
                m.Box(V(x,1.24f,(front+depth)*.5f),.24f,.088f,depth-front,metal);
                float section=(sideB-sideA-2.10f)*.5f;
                m.Box(V(cx+s*(section+2.10f)*.5f,.54f,front),section,1.0f,.20f,timber);
            }
            m.Cushion(V(width*.25f,1.95f,3.8f+.64f),3.67f,1.33f,.087f,.038f,Finish("civicGlazing"));
            m.Cushion(V(width*.25f,2.68f,3.90f),3.97f,.17f,1.70f,.17f,timber);
            for(int s=-1;s<=1;s+=2)m.Box(V(width*.25f+s*1.78f,1.98f,3.29f),.075f,1.32f,.09f,metal);
            for(int side=-1;side<=1;side+=2)
                for(int i=0;i<6;i++)m.Cushion(V(cx+side*(4.23f+i*.19f),2.19f,back-.04f-(i%2)*.08f),.25f,3.45f,.28f,.09f,velvet);
            int rows=tier==1?4:3;
            for(int row=0;row<rows;row++)
            {
                float z=depth-4-(rows-1-row)*1.50f,level=(rows-1-row)*.16f;
                m.Box(V(-1.56f,level*.5f+.10f,z),8.36f,level+.08f,1.49f,dark);
                for(int side=-1;side<=1;side+=2)
                    m.Box(V(-1.56f+side*4.08f,level+.147f,z),.075f,.025f,.38f,LightStrip("E1A65B"));
                for(int col=0;col<6;col++)
                {
                    var at=V(-4.9f+col*1.33f,level+.12f,z);
                    m.Box(at+V(0,.28f,0),.48f,.56f,.45f,metal);
                    m.Cushion(at+V(0,.53f,0),.91f,.19f,.75f,.14f,cloth);
                    m.Cushion(at+V(0,.89f,-.35f),1.01f,.88f,.29f,.14f,cloth);
                    m.Cushion(at+V(0,1.06f,-.53f),.84f,.44f,.11f,.08f,cloth);
                    for(int s=-1;s<=1;s+=2)m.Cushion(at+V(s*.49f,.72f,-.02f),.10f,.12f,.60f,.045f,timber);
                }
            }
        }
        private void Poker()
        {
            // The lobby retains the exchange desk and staff anchor. The room and the descending
            // flight are beneath the original plot, viewed through a real cut in the ground mesh.
            Reception();
            const float level=-2.68f;
            float z=(CellarFront+depth)*.5f,len=depth-CellarFront;
            var stone=Finish("suburbCement","C8B399");
            var walk=PropForms.Group(room,"牌室台阶和楼板",Vector3.zero);
            void Slab(Vector3 center,float w,float h,float d)
            {
                m.Box(center,w,h,d,stone);
                var collider=walk.gameObject.AddComponent<BoxCollider>();
                collider.center=center;collider.size=V(w,h,d);
            }
            walk.gameObject.AddComponent<PlaceMarker>().PlaceId=place.Id;
            Slab(V(0,level-.10f,z),width,.20f,len);
            foreach(int s in new[]{-1,1}) m.Box(V(s*(width*.5f-.11f),level*.5f,z),.22f,-level,len,wall);
            m.Box(V(0,level*.5f,depth-.1f),width,-level,.20f,wall);
            m.Box(V(0,level+.54f,depth-.22f),width-.4f,1.06f,.068f,Finish("roomLimewash","8F997D"));
            m.Box(V(0,level*.5f,CellarFront+.05f),width,-level,.12f,stone);
            float stairX=-width*.5f+1.18f, run=len-.68f;
            Slab(V(width*.5f-1.60f,.02f,CellarFront+.54f),3.20f,.15f,1.19f);
            // Upper gallery connects the reception to the original rear door and stair head.
            Slab(V(-width*.5f+.40f,.02f,z),.78f,.15f,len);
            Slab(V(-width*.21f,.035f,depth-.45f),width*.58f,.17f,.93f);
            m.Box(V(0,1.19f,depth-.25f),1.48f,2.31f,.14f,timber);
            m.Box(V(0,2.40f,depth-.32f),1.73f,.10f,.19f,metal);
            m.Parts.Lobe(V(.46f,1.18f,depth-.34f),Vector3.one*.069f,metal,2);
            for(int i=0;i<14;i++)
            {
                float tread=run/14,top=level*(i+1)/14;
                Slab(V(stairX,top-.12f,depth-.86f-(i+.5f)*tread),1.67f,.24f,tread+.015f);
            }
            var table=V(.72f,level,LeisureRoomLayout.CardTableZ(place));
            Table(table,2.22f,1.67f,false);
            m.Cushion(table+Vector3.up*1.043f,2.04f,.045f,1.50f,.085f,Finish("venueUpholstery","657048"));
            Chair(table+V(0,0,1.28f),0,timber);Chair(table+V(0,0,-1.28f),180,timber);
            Chair(table+V(1.50f,0,0),90,timber);Chair(table+V(-1.50f,0,0),-90,timber);
            var railA=V(stairX+.79f,1.0f,depth-.89f);
            var railB=V(stairX+.79f,level+1.0f,depth-.86f-run);
            m.Rod(railA,railB,.051f,metal);
            for(int n=0;n<4;n++){var at=Vector3.Lerp(railA,railB,n/3f);m.Rod(at-Vector3.up*.97f,at,.041f,metal);}
            m.Rod(V(1.2f,-.47f,depth-.21f),V(1.2f,-.39f,depth-.79f),.06f,metal);
            m.Turn(V(1.2f,-.68f,depth-.79f),metal,new(.26f,0),new(.25f,.05f),new(.07f,.26f));
            m.Parts.Lobe(V(1.2f,-.70f,depth-.79f),V(.14f,.068f,.14f),Mats.Glow(ArtDirection.Hex("F0CB87"),new Color(1,.67f,.31f),false),4);
            m.Rod(table+V(0,3.73f,0),table+V(0,2.65f,0),.039f,metal);
            m.Turn(table+V(0,2.52f,0),metal,new(.39f,0),new(.40f,.05f),new(.11f,.28f));
            LightAt(table+V(0,2.43f,0),3.4f,2.6f);
        }
    }
}
