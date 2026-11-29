using PCShopSell.Core.Session;
using UnityEngine;
using static PCShopSell.Game.Runtime.VenueMesh;

namespace PCShopSell.Game.Runtime
{
    internal static class LeisureGrounds
    {
        internal static void Court(Transform root,float w,float d,int tier)
        {
            var steel=Finish("steel","718185");var rim=Finish("suburbEnamel","CB7845");
            var white=Mats.Lit(ArtDirection.Hex("FCF4E2"));var net=Finish("venueCanvas");
            var slab=DistrictFinishes.Tile(tier==0?"venueCourtOld":"venueCourtCivic",new Vector2(w/4,d/4),
                ArtDirection.Hex(tier==1?"CEDAD4":"FFFFFF"));
            Prims.Box(root,"CourtPlayingSurface",V(0,.11f,d*.5f),V(w-1.05f,.035f,d-.36f),slab);
            var paint=new VenueMesh();const float y=.153f, thickness=.088f;
            float half=w*.5f-.80f,baseZ=d-.50f,mid=d*.46f,keyW=Mathf.Min(2.0f,w*.145f),free=d-4.75f;
            void Stripe(float x,float z,float xx,float zz) => paint.Rod(V(x,y,z),V(xx,y,zz),thickness,white,.012f);
            for(int s=-1;s<=1;s+=2)
            {
                Stripe(s*half,.47f,s*half,baseZ);Stripe(s*keyW,free,s*keyW,baseZ);
                for(int j=1;j<=3;j++)Stripe(s*keyW,baseZ-j*.88f,s*(keyW+.20f),baseZ-j*.88f);
            }
            Stripe(-half,baseZ,half,baseZ);Stripe(-half,.47f,half,.47f);
            Stripe(-half,mid,half,mid);Stripe(-keyW,free,keyW,free);
            paint.Arc(V(0,y,mid),Vector3.right*1.5f,Vector3.forward*1.5f,0,360,60,thickness,white);
            paint.Arc(V(0,y,free),Vector3.right*keyW,Vector3.forward*keyW,180,360,32,thickness,white);
            if(tier==1)paint.Arc(V(0,y,baseZ-.22f),Vector3.right*(half*.76f),Vector3.forward*(d*.36f),180,360,60,thickness,white);
            var pole=V(0,0,d-.78f);
            Prims.Box(root,"HoopPost",pole+Vector3.up*1.76f,V(.15f,3.50f,.15f),steel);
            paint.Box(pole+Vector3.up*.14f,.43f,.22f,.43f,steel);
            paint.Rod(pole+Vector3.up*2.15f,V(0,3.16f,d-1.16f),.105f,steel);
            Prims.Box(root,"Backboard",V(0,3.26f,d-1.12f),V(1.82f,1.07f,.10f),white);
            float boardZ=d-1.18f;
            foreach(float x in new[]{-.31f,.31f})paint.Rod(V(x,2.96f,boardZ),V(x,3.39f,boardZ),.033f,steel);
            foreach(float h in new[]{2.96f,3.39f})paint.Rod(V(-.31f,h,boardZ),V(.31f,h,boardZ),.033f,steel);
            var hoop=V(0,2.98f,d-1.55f);
            paint.Arc(hoop,Vector3.right*.33f,Vector3.forward*.33f,0,360,32,.047f,rim);
            for(int i=0;i<12;i++)
            {
                Vector3 Knot(float angle,float radius,float down)=>hoop+V(Mathf.Cos(angle)*radius,-down,Mathf.Sin(angle)*radius);
                float a=i*Mathf.PI/6;
                foreach(int s in new[]{-1,1})
                {
                    var b=Knot(a+s*Mathf.PI/12,.27f,.20f);
                    paint.Rod(Knot(a,.32f,0),b,.014f,net);paint.Rod(b,Knot(a+s*Mathf.PI/6,.21f,.39f),.014f,net);
                }
            }
            // Penalty practice already switches this group off with the hoop and loose ball.
            paint.Build(root,"Court markings and open hoop net");
            var fence=new VenueMesh();
            for(float x=-w*.5f-1.7f;x<w*.5f;x+=.33f)
                for(int s=-1;s<=1;s+=2)
                {
                    float start=Mathf.Max(x,-w*.5f),end=Mathf.Min(x+1.65f,w*.5f);
                    if(end<=start)continue;
                    float Y(float xx)=>s==1?.18f+(xx-x)*.87f:1.62f-(xx-x)*.87f;
                    fence.Rod(V(start,Y(start),d-.02f),V(end,Y(end),d-.02f),.021f,steel);
                }
            fence.Build(root,"后场菱形编织围网");
            var ball=Prims.Shape(PrimitiveType.Sphere,root,"Basketball",V(-.48f,.40f,mid+.14f),Vector3.one*.48f,Finish("canvas","D78441"));
            var seams=new VenueMesh();
            foreach(var u in new[]{Vector3.right,Vector3.forward})seams.Arc(Vector3.zero,u*.502f,Vector3.up*.502f,0,360,36,.018f,steel);
            seams.Build(ball.transform,"篮球压线");
        }
        internal static void Market(Transform root,float w,float d)
        {
            var wood=Finish("venueTimber");var dark=Finish("venueCanvas","817767");
            var cream=Finish("venueCanvas","EAD6AD");var paint=Finish("venueCanvas","C29C76");
            string[] colors={"C4AD8F","B67965","7D889B","C2AA83"};
            for(int i=0;i<4;i++)
            {
                var at=V((i%2==0?-.29f:.29f)*w,0,(i<2?.75f:.28f)*d);
                var stall=PropForms.Group(root,"OldMarketStall_"+i,at);var m=new VenueMesh();
                stall.localScale=new Vector3(1.23f,1.14f,1.12f);
                DistrictRoomArt.ContactShadow(stall,V(0,.094f,0),4.97f,2.17f);
                var cloth=Finish("venueCanvas",colors[i]);
                for(int s=-1;s<=1;s+=2)for(int end=-1;end<=1;end+=2)
                {
                    m.Box(V(s*2.42f,1.66f,end*1.04f),.105f,3.17f,.105f,dark);
                    m.Rod(V(s*2.42f,2.63f,end*1.04f),V(s*1.93f,3.20f,end*1.04f),.065f,dark);
                    m.Box(V(s*1.95f,.58f,end*.72f),.13f,1.04f,.13f,wood);
                }
                m.Cushion(V(0,1.14f,0),4.64f,.17f,1.83f,.11f,wood);
                m.Box(V(0,.39f,0),4.32f,.12f,1.54f,wood);
                m.Box(V(0,1.55f,.52f),4.42f,.12f,.55f,wood);
                for(int j=0;j<6;j++)
                {
                    var item=V((j-2.5f)*.67f,1.61f,.51f);
                    if(i==0||i==1)
                    {
                        m.Cushion(item+Vector3.up*.29f,.56f,.57f,.28f,.10f,j%2==0?wood:dark);
                        if(i==0)m.Arc(item+V(0,.29f,-.15f),Vector3.right*.20f,Vector3.up*.20f,0,360,24,.053f,cream);
                        else m.Box(item+V(0,.35f,-.15f),.38f,.15f,.018f,cream);
                    }
                    else for(int k=0;k<5;k++)
                        m.Parts.Box(item+V(k*.059f,.25f,k*.042f),V(.53f,.53f,.048f),j%2==0?paint:wood,Quaternion.Euler(-9,0,0));
                }
                for(int panel=0;panel<8;panel++)
                {
                    float x=(panel-3.5f)*.65f;
                    var color=i==1&&panel%2==0?cream:i==2&&panel==2?Finish("venueCanvas","ACA99E"):cloth;
                    m.Parts.Box(V(x,3.24f,0),V(.65f,.064f,2.70f),color,Quaternion.Euler(-6,0,0));
                    m.Cushion(V(x,3.03f,-1.345f),.65f,.20f,.055f,.027f,color);
                }
                for(int j=0;j<5;j++)
                {
                    float x=(j-2)*.83f;var pos=V(x,1.23f,-.42f+(j%2-.5f)*.32f);
                    if(i==0)
                    {
                        m.Cushion(pos+V(0,.32f,0),.67f,.65f,.31f,.10f,wood);
                        var dial=pos+V(0,.36f,-.164f);
                        for(int n=0;n<20;n++)
                        {
                            float a=n*Mathf.PI*.10f,b=(n+1)*Mathf.PI*.10f;
                            m.Triangle(cream,dial,dial+V(Mathf.Sin(a)*.24f,Mathf.Cos(a)*.24f,0),
                                dial+V(Mathf.Sin(b)*.24f,Mathf.Cos(b)*.24f,0));
                        }
                        dial.z-=.017f;
                        m.Arc(dial,Vector3.right*.24f,Vector3.up*.24f,0,360,24,.039f,dark);
                        m.Rod(dial,dial+V(.14f,.07f,0),.028f,dark);m.Rod(dial,dial+V(-.046f,.18f,0),.022f,dark);
                    }
                    else if(i==1)
                    {
                        m.Cushion(pos+Vector3.up*.24f,.71f,.46f,.35f,.082f,paint);
                        for(int slat=0;slat<6;slat++)m.Box(pos+V(-.19f,.12f+slat*.042f,-.185f),.24f,.025f,.025f,dark);
                        m.Box(pos+V(.12f,.31f,-.186f),.20f,.085f,.022f,cream);
                    }
                    else if(i==2)
                    {
                        if(j==3) continue;
                        if(j==4)
                        {
                            var deck=pos+V(-.22f,0,0);
                            m.Cushion(deck+Vector3.up*.14f,1.19f,.28f,.91f,.075f,wood);
                            m.Parts.Box(deck+V(0,.58f,.38f),V(1.14f,.82f,.09f),wood,Quaternion.Euler(-9,0,0));
                            m.Box(deck+V(0,.57f,.30f),.95f,.55f,.032f,paint);
                            m.Turn(deck+V(-.12f,.29f,0),dark,new(.35f,0),new(.35f,.04f),new(0,.04f));
                            m.Turn(deck+V(-.12f,.33f,0),cream,new(.09f,0),new(.09f,.012f),new(0,.012f));
                            m.Rod(deck+V(.42f,.36f,.29f),deck+V(.13f,.38f,-.18f),.043f,cream);
                            continue;
                        }
                        m.Turn(pos,dark,new(.34f,0),new(.35f,.055f),new(0,.055f));
                        m.Turn(pos+Vector3.up*.056f,paint,new(.11f,0),new(.11f,.008f),new(0,.008f));
                    }
                    else for(int b=0;b<2+j%3;b++)
                    {
                        m.Box(pos+V(b*.014f,.042f+b*.095f,0),.50f,.075f,.68f,cream);
                        m.Box(pos+V(b*.014f,.084f+b*.095f,0),.53f,.022f,.71f,b%2==0?paint:wood);
                    }
                }
                Prims.SignText(stall,OldMarketCatalog.Stalls[i],V(0,2.94f,-1.4f),3.6f,.22f,ArtDirection.Cream);
                m.Build(stall,"折棚、摊架和旧货陈列");
            }
            var work=new VenueMesh();var bench=PropForms.Group(root,"OldMarketWorkbench",V(0,0,d-1.5f));
            work.Box(V(0,1.01f,0),4.0f,.22f,1.37f,wood);
            for(int s=-1;s<=1;s+=2)work.Box(V(s*1.6f,.53f,0),.18f,.96f,1.05f,dark);
            work.Box(V(0,1.86f,.50f),3.5f,1.39f,.11f,wood);
            work.Cushion(V(-1.37f,1.47f,-.06f),.84f,.67f,.57f,.095f,Finish("venueCanvas","93A186"));
            work.Cushion(V(1.17f,1.45f,0),.63f,.63f,.50f,.07f,dark);
            work.Box(V(1.17f,1.5f,-.26f),.42f,.23f,.03f,cream);
            for(int j=0;j<5;j++)work.Rod(V(-1.1f+j*.5f,1.55f,.40f),V(-1.02f+j*.5f,2.04f,.40f),.065f,dark);
            work.Build(bench,"修理台和挂具");
        }
        internal static void Range(Transform root,float w,float d)
        {
            var m=new VenueMesh();var metal=Finish("brushedAlloy","BCC8C4");var wood=Finish("walnut","E3C19A");
            var turf=Finish("venueFairway");var lip=Finish("venueFairway","A6B788");
            var sand=Finish("venueSand");var mat=Finish("venueCanvas","538772");var rubber=Finish("slate","BBC3BB");
            void Patch(Vector3 p,float rx,float rz,float rotation,Material surface,Material border)
            {
                Vector3 Point(int j,float scale,float y)
                {
                    float a=j*2*Mathf.PI/60f;
                    float k=scale*(1+.064f*Mathf.Cos(3*a+.54f)+.037f*Mathf.Sin(2*a));
                    return p+Quaternion.Euler(0,rotation,0)*V(rx*k*Mathf.Cos(a),y,rz*k*Mathf.Sin(a));
                }
                for(int j=0;j<60;j++)
                {
                    m.Face(border,Point(j,1,0),Point(j,.92f,.025f),Point(j+1,.92f,.025f),Point(j+1,1,0));
                    m.Triangle(surface,p+Vector3.up*.055f,Point(j+1,.92f,.025f),Point(j,.92f,.025f));
                    if(surface!=sand)continue;
                    // A rake follows the contour of the sand, inside the raised grass edge.
                    for(int r=1;r<=9;r++)
                    {
                        float radius=.085f*r;
                        float elevation=.061f-radius*.030f;
                        m.Rod(Point(j,radius,elevation),Point(j+1,radius,elevation),.022f,Finish("venueSand","D7C5AB"),.008f);
                    }
                }
            }
            Patch(V(w*.14f,.15f,d*.60f),w*.205f,d*.167f,-9,turf,lip);
            Patch(V(-w*.12f,.15f,d*.54f),w*.066f,d*.070f,-19,sand,lip);
            Patch(V(w*.40f,.15f,d*.64f),w*.062f,d*.075f,19,sand,lip);
            var drift=new StreetPlanting(maintained:true);
            for(int j=0;j<24;j++)
            {
                float x=Mathf.Lerp(-w*.47f,w*.47f,j/23f),z=d-.50f-.43f*Mathf.Sin(j*2.37f);
                drift.Add(j%7==0?PlantSpecies.Hydrangea:j%3==0?PlantSpecies.Spirea:PlantSpecies.Broadleaf,V(x,.13f,z),1.0f+(j%3)*.25f,.5f+j%4*.12f,182+j);
            }
            drift.Build(root,"练习场后沿花带");
            foreach(int side in new[]{-1,1})for(int i=0;i<3;i++)
                m.Box(V(side*7.1f,.115f,-2.65f+i*.70f),2.05f,.07f,.43f,Finish("venueStone"));
            for(int s=-1;s<=1;s+=2) for(int end=-1;end<=1;end+=2)m.Box(V(s*5.12f,1.69f,1.66f+end*1.24f),.15f,3.22f,.15f,metal);
            foreach(float z in new[]{.42f,2.90f})m.Box(V(0,3.30f,z),10.55f,.18f,.16f,wood);
            for(int j=-9;j<=9;j++)m.Box(V(j*.57f,3.40f,1.66f),.14f,.14f,3.04f,wood);
            for(int i=-1;i<=1;i++)
            {
                var p=V(i*3,.18f,1.65f);
                m.Box(p-Vector3.up*.060f,2.75f,.08f,3.12f,Finish("venueStone"));
                m.Cushion(p,2.46f,.12f,2.70f,.12f,rubber);m.Cushion(p+Vector3.up*.074f,2.29f,.052f,2.50f,.085f,mat);
                m.Box(p+V(.73f,.108f,0),.39f,.034f,2.35f,turf);
                m.Parts.Lobe(p+V(.73f,.187f,.27f),Vector3.one*.072f,Finish("ivoryPlaster"),i+4);
                m.Rod(p+V(-1.15f,.07f,-.57f),p+V(-1.23f,1.20f,-.48f),.04f,metal);
                for(int e=-1;e<=1;e+=2)m.Rod(p+V(-1.30f,0,e*1.20f),p+V(-1.30f,.91f,e*1.20f),.055f,metal);
                m.Rod(p+V(-1.30f,.91f,-1.20f),p+V(-1.30f,.91f,1.20f),.045f,metal);
                for(int j=1;j<10;j++)m.Rod(p+V(-1.30f,.1f,-1.2f+j*.24f),p+V(-1.30f,.9f,-1.2f+j*.24f),.016f,metal);
            }
            var pole=V(w*.20f,.18f,d*.57f);m.Rod(pole,pole+Vector3.up*2.30f,.055f,metal);
            var flag=Finish("canvas","C27557");
            var a=pole+Vector3.up*2.28f;var b=a+V(.77f,-.12f,.08f);var c=a+V(.49f,-.41f,.02f);var hem=a+Vector3.down*.39f;
            m.Face(flag,a,b,c,hem);m.Face(flag,hem,c,b,a);m.Build(root,"发球席、沙坑切边及果岭");
        }
    }
}
