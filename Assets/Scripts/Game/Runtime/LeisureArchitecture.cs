using PCShopSell.Core.World;
using UnityEngine;
using static PCShopSell.Game.Runtime.VenueMesh;

namespace PCShopSell.Game.Runtime
{
    internal static class LeisureArchitecture
    {
        private static Material arcadePaint;
        internal static bool IsHall(string business) => business is "venue_ktv" or "venue_restaurant" or "venue_bar"
            or "venue_billiards" or "venue_cinema";

        internal static Material Roof(Place p,float w,float d)
        {
            string tile=p.Tier switch {0=>"venueBitumen",1=>"venueSlateCourse",2=>"venueStoneCourse",_=>DistrictFinishes.Roof(p.Tier)};
            Color tint=p.Tier switch {
                0=>p.Business=="venue_ktv"?new Color(1.10f,.90f,1.10f):p.Business=="venue_restaurant"?ArtDirection.Hex("F0BA94"):ArtDirection.Hex("C9D1D8"),
                1=>p.Business=="venue_billiards"?new Color(1.09f,1.06f,1.15f):new Color(.96f,.95f,1.06f),
                2=>new Color(1.025f,.96f,.94f),_=>Color.white};
            return DistrictFinishes.Tile(tile,new Vector2(w/4,d/4),tint);
        }

        internal static void DiningRoof(Transform root,Place p,float w,float d,float h)
        {
            int district=p.Tier;
            if(district==0||district==1)
            {
                CityArchitecture.Roof(root,V(0,h+.22f,d*.56f),w*.73f,d*.67f,1.18f,
                    ArtDirection.Hex(district==0?"AC6946":"797C8A"));
                return;
            }
            var m=new VenueMesh();
            float span=w*.49f,length=d*.57f,y=h+(district==3?1.01f:.29f),z=d*.54f;
            var deck=district==3?Finish("venueDeck","FFFFFF",.18f):Finish("venueStone","FFF5EE",.28f);
            int courses=district==3?27:9;
            var mortar=Finish(district==3?"venueTimber":"venueStone",district==3?"C3A388":"CFC4BC");
            m.Box(V(0,y,z),span,.08f,length,mortar);
            for(int i=0;i<courses;i++)
                m.Box(V(0,y+.065f,z+((i+.5f)/courses-.5f)*length),span-.05f,.06f,length/courses-.025f,deck);
            m.Build(root,"餐厅屋心平台与板缝");
        }

        internal static void UpperWindow(Transform face,Vector3 at,int tier)
        {
            float w=tier==3?1.74f:1.53f;
            var trim=DistrictFinishes.Tile(tier>=2?"venueStone":"wornLimewash",Vector2.one);
            var dark=DistrictFinishes.Tile(tier==3?"brushedAlloy":"venueTimber",Vector2.one,ArtDirection.Hex("B9B7A9"));
            Prims.Box(face,"窗洞石套",at,V(w+.24f,1.91f,.18f),trim);
            Prims.Box(face,"内退窗框",at+V(0,0,-.10f),V(w,1.69f,.075f),dark);
            OldTownSurfaces.Panel(face,tier==3?"venueGardenPane":"venueCommunityPane",at+V(0,0,-.15f),new Vector2(w-.10f,1.56f));
            Prims.Box(face,"窗芯",at+V(0,0,-.18f),V(.049f,1.59f,.044f),dark);
            Prims.Box(face,"窗挺",at+V(0,.18f,-.18f),V(w-.083f,.059f,.044f),dark);
            Prims.Box(face,"滴水窗台",at+V(0,-.89f,-.074f),V(w+.31f,.12f,.34f),trim);
        }

        private static void Awning(VenueMesh m,float x,float y,float z,float w,float d,Material cloth,Material rim)
        {
            float drop=d*.20f;
            var front=V(x,y-drop,z-d);
            m.Parts.Box(V(x,y-drop*.5f,z-d*.5f),V(w,.095f,d*1.02f),cloth,Quaternion.Euler(-11.3f,0,0));
            m.Box(front,w,.13f,.08f,rim);
            for(int side=-1;side<=1;side+=2)
            {
                var anchor=V(x+side*(w*.5f-.14f),y-.65f,z);
                m.Rod(anchor,V(anchor.x,front.y-.08f,front.z+.1f),.065f,rim);
            }
        }
        private static void Lamp(VenueMesh m,float x,float y,float z,Material mount)
        {
            m.Box(V(x,y,z),.22f,.52f,.22f,mount);
            m.Cushion(V(x,y,z-.12f),.19f,.37f,.17f,.04f, Mats.Glow(ArtDirection.Hex("EACD96"),new Color(.91f,.64f,.28f)));
            m.Box(V(x,y+.21f,z-.1f),.31f,.055f,.28f,mount);
        }
        internal static void ArcadeFront(Transform root,Place p,float w,float depth)
        {
            if(p.Business is not ("venue_pachinko" or "venue_claw" or "venue_poker")) return;
            var model=root.Find("Shopfront");
            if(model!=null)
            {
                if(!arcadePaint)
                {
                    arcadePaint=new Material(Resources.Load<Material>("OldQuarter/AtlasPaint")) {name="老城 / 街坊娱乐门面"};
                    arcadePaint.SetTexture("_BaseMap",Resources.Load<Texture2D>("OldTown/Surfaces/venueArcadeAtlas"));
                    arcadePaint.SetFloat("_Ink",1);
                }
                foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>())renderer.sharedMaterial=arcadePaint;
            }
            var m=new VenueMesh();
            var trim=Finish("venueTimber");var edge=Finish("venueCanvas","A99068");
            var paint=Finish("venueCanvas",p.Business=="venue_claw"?"A2B391":"BFA284");
            float span=w*(p.Business=="venue_pachinko"?.36f:.28f);
            Awning(m,0,2.94f,-.31f,span,1.34f,paint,edge);
            OldTownSurfaces.Panel(root,"venueAmberDisplay",V(0,1.35f,-.34f),new Vector2(span-.30f,2.17f));
            for(int j=-2;j<=2;j++)m.Box(V(j*(span-.28f)/4,1.37f,-.39f),.077f,2.25f,.083f,trim);
            m.Box(V(0,2.02f,-.40f),span,.075f,.092f,trim);
            if(p.Business=="venue_poker")
            {
                m.Box(V(0,1.20f,-.45f),1.42f,2.37f,.12f,trim);
                for(int r=0;r<2;r++)for(int c=-1;c<=1;c+=2)
                {
                    var leaf=V(c*.31f,.70f+1.02f*r,-.53f);
                    m.Box(leaf,.51f,.84f,.065f,Finish("venueTimber","AC8D6F"));
                    m.Box(leaf+V(0,0,-.048f),.43f,.76f,.045f,trim);
                }
                m.Parts.Lobe(V(.53f,1.18f,-.58f),V(.057f,.063f,.061f),edge,7);
            }
            m.Box(V(0,3.20f,-.36f),span*.82f,.51f,.20f,trim);
            Prims.SignText(root,p.Name,V(0,3.20f,-.48f),span*.64f,.32f,ArtDirection.Hex("E8D5AD"));
            if(p.Business=="venue_pachinko")
            {
                var hub=V(0,3.68f,-.43f);
                m.Arc(hub,Vector3.right*.39f,Vector3.up*.39f,0,180,20,.075f,edge);
                m.Parts.Lobe(hub,V(.22f,.22f,.16f),edge,2);
                for(int s=-1;s<=1;s+=2) m.Box(hub+V(s*.85f,-.10f,0),.91f,.078f,.1f,edge);
            }
            else if(p.Business=="venue_claw")
            {
                var hub=V(0,3.78f,-.47f);
                m.Rod(hub+Vector3.up*.22f,hub,.072f,edge);
                foreach(int s in new[]{-1,1})
                {
                    var elbow=hub+V(s*.22f,-.18f,0);
                    m.Rod(hub,elbow,.068f,edge);m.Rod(elbow,elbow+V(-s*.10f,-.13f,0),.060f,edge);
                }
            }
            // Map the sheet once across the lot, with separate raised laps between courses.
            Prims.Box(root,"整幅旧油毡",V(0,5.278f,depth*.5f),V(w-.05f,.025f,depth-.05f),
                DistrictFinishes.Tile("venueRoofSheet",Vector2.one));
            for(int i=1;i<3;i++)
            {
                var tar=Finish("venueBitumen","C1B7A8");
                m.Box(V((i/3f-.5f)*w,5.296f,depth*.5f),.041f,.015f,depth-.09f,tar);
                m.Box(V(0,5.296f,i*depth/3f),w-.09f,.015f,.038f,tar);
            }
            foreach(int side in new[]{-1,1})
            {
                m.Box(V(side*span*.34f,1.17f,-.19f),.095f,2.32f,.11f,trim);
                Lamp(m,side*(span*.5f+.18f),2.2f,-.2f,edge);
            }
            m.Build(root,"旧铺门楣、挑篷与壁灯");
        }
        internal static void Front(Transform root,Place p,float w,float d,float h)
        {
            int t=p.Tier;
            bool cinema=p.Business=="venue_cinema", song=p.Business=="venue_ktv", food=p.Business=="venue_restaurant";
            bool billiards=p.Business=="venue_billiards";
            string accent=song?(t==1?"826653":"82677F"):food?(t==0?"B77150":t==1?"537F80":"A48C6C"):
                cinema&&t==2?"86768B":t==0?"586F64":"476D6B";
            var m=new VenueMesh();var fascia=Finish("venueCanvas",accent);
            var stone=Finish(t==0?"wornLimewash":t==1?"buffBrick":t==2?"cutStone":"pearlCeramic");
            var wood=Finish("venueTimber");var metal=Finish("venueCanvas",t==3?"C8BC9E":"B8A17F");
            var dark=Finish("slate","806C5A");
            var pane=Finish("venueCanvas",t==0?"678183":"588784");
            float lintel=3.56f;
            float band=cinema&&t==1?6.9f:w-.7f;
            float bandHeight=t==0?1.05f:.79f;
            m.Box(V(0,lintel,-.23f),band,bandHeight,.23f,fascia);
            m.Box(V(0,lintel+bandHeight*.53f,-.26f),band+.10f,.075f,.28f,metal);
            m.Box(V(0,1.38f,-.14f),2.50f,2.75f,.12f,pane);
            for(int j=-1;j<=1;j++)m.Box(V(j*1.22f,1.42f,-.24f),.095f,2.8f,.13f,metal);
            m.Box(V(0,2.38f,-.24f),2.54f,.08f,.14f,metal);
            for(int side=-1;side<=1;side+=2)
            {
                m.Box(V(side*.15f,1.22f,-.34f),.045f,.46f,.055f,metal);
                Lamp(m,side*2.06f,2.18f,-.3f,metal);
                float x=side*w*.294f,span=w*(cinema?.129f:.258f),y=cinema?1.78f:t==3?1.62f:1.47f;
                float glassH=t==3?2.46f:1.69f;
                m.Box(V(x,y,-.24f),span+.40f,glassH+.49f,.28f,stone);
                m.Box(V(x,y,-.41f),span,glassH+.19f,.11f,dark);
                if(cinema)
                {
                    // Stepped picture frame, a free-standing reel above the ticket window.
                    OldTownSurfaces.Panel(root,"venueFilmPoster",V(x,y,-.49f),new Vector2(span*.72f,1.82f));
                    m.Box(V(x,.69f,-.45f),span+.29f,.15f,.49f,stone);
                }
                else
                {
                    OldTownSurfaces.Panel(root,"venueAmberDisplay",V(x,y,-.49f),new Vector2(span-.12f,glassH));
                    for(int j=-1;j<=1;j++)m.Box(V(x+j*span*.29f,y,-.565f),.071f,glassH+.11f,.10f,metal);
                    m.Box(V(x,y+.50f,-.57f),span,.07f,.1f,metal);
                    m.Parts.FlowerBed(V(x,.09f,-.84f),span*.83f,.55f,11+side);
                    if(t==3)
                    {
                        var border=new StreetPlanting(maintained:true);
                        for(int j=0;j<12;j++)border.Add(j%3==0?PlantSpecies.Hydrangea:PlantSpecies.Spirea,
                            V(x+((j+.5f)/12-.5f)*span*.92f,.29f,-.85f),.83f,.49f+j%3*.082f,52+j+side);
                        border.Build(root,"橱窗前绣球与绣线菊");
                    }
                }
            }
            float aw=food&&t==1?w*.71f:cinema?6.0f:song||billiards?4.2f:4.8f;
            Awning(m,0,3.12f,-.33f,aw,t==3?1.45f:1.18f,t==3||cinema&&t==2?stone:t==1?Finish("venueCanvas","57868C"):fascia,metal);
            if(t==0&&food) for(int side=-1;side<=1;side+=2)
                Awning(m,side*w*.294f,2.70f,-.30f,w*.26f,1.05f,Finish("canvas","CE996E"),wood);
            if(cinema||billiards)
            {
                var center=V(0,4.46f,-.58f);
                float r=cinema?.70f:.43f;
                if(cinema)
                {
                    m.Arc(center,Vector3.right*1.68f,Vector3.up*1.34f,0,180,48,.20f,stone);
                    for(int rib=-15;rib<=15;rib++)
                    {
                        float x=rib*.099f,up=1.25f*Mathf.Sqrt(Mathf.Max(0,1-x*x/2.56f));
                        m.Box(V(x,4.01f+up*.5f,-.40f),.105f,.84f+up,.17f,fascia);
                    }
                }
                m.Arc(center,Vector3.right*r,Vector3.up*r,0,360,32,.13f,Mats.Lit(ArtDirection.Hex("F1D9A5")));
                if(cinema) for(int i=0;i<5;i++)
                {
                    float a=i*2*Mathf.PI/5;
                    m.Arc(center+V(Mathf.Cos(a)*.34f,Mathf.Sin(a)*.34f,0),Vector3.right*.14f,Vector3.up*.14f,0,360,12,.09f,Mats.Lit(ArtDirection.Hex("F1D9A5")));
                }
            }
            if(song&&t<=1)
            {
                if(t==1)for(int i=-15;i<=15;i++)m.Box(V(i*.20f,5.08f,-.29f),.12f,2.35f,.19f,wood);
                var a=V(-.29f,4.85f,-.45f);var b=V(.19f,5.43f,-.45f);
                m.Rod(a,b,.14f,metal);m.Arc(b,Vector3.right*.20f,Vector3.up*.24f,0,360,20,.13f,metal);
            }
            if(song && t>=2) for(int side=-1;side<=1;side+=2)
                for(int j=0;j<7;j++)m.Box(V(side*(1.70f+j*.13f),1.58f,-.28f),.076f,2.9f,.24f,t==2?stone:metal);
            if(t==3 || t==2&&song)
            {
                var flowers=new StreetPlanting(maintained:true);
                for(int side=-1;side<=1;side+=2)
                    for(int floor=0;floor<(t==3&&song?2:1);floor++)
                    {
                        float y=4.42f+floor*2.82f;
                        float x=side*w*.28f,span=w*.284f;
                        if(t==3)m.Box(V(x,y+.75f,-.31f),span,1.68f,.16f,Finish("civicGlazing","EBEFDB"));
                        for(int j=0;j<=4;j++)m.Box(V(x+(j/4f-.5f)*span,y+.75f,-.44f),.07f,1.72f,.15f,metal);
                        m.Cushion(V(x,y-.07f,-.62f),span+.36f,.26f,1.10f,.17f,stone);
                        m.Box(V(x,y+.20f,-1.10f),span+.15f,.34f,.14f,t==3?stone:metal);
                        if(t==2)continue;
                        for(int j=0;j<9;j++)
                            flowers.Add(j%3==0?PlantSpecies.Hydrangea:PlantSpecies.Broadleaf,V(x+(j/8f-.5f)*(span-.4f),y+.16f,-.82f),.61f,.46f,91+j*13+side);
                    }
                flowers.Build(root,"窗前花槽与夹层栏板");
            }
            if(t==2)
            {
                var joint=Finish("venueStone","AEA397");
                float top=h+.253f;
                for(float x=-w*.5f+1.52f;x<w*.5f;x+=1.52f)m.Box(V(x,top,d*.5f),.025f,.012f,d-.16f,joint);
                for(float z=1.16f;z<d;z+=1.16f)m.Box(V(0,top,z),w-.16f,.012f,.028f,joint);
            }
            if(t==0)
            {
                var soil=Finish("cultivatedSoil");var foliage=new StreetPlanting(maintained:true);
                for(int side=-1;side<=1;side+=2)
                {
                    float x=side*w*.33f;
                    m.Box(V(x,h+.40f,d*.48f),w*.18f,.32f,d*.50f,stone);
                    m.Box(V(x,h+.57f,d*.48f),w*.18f-.16f,.035f,d*.50f-.16f,soil);
                    m.Box(V(x,h+.60f,d*.48f),w*.18f-.16f,.035f,d*.50f-.16f,Finish("venueFairway","B5A373"));
                    if(p.Business!="venue_bar") for(int row=0;row<6;row++) for(int col=0;col<3;col++)
                        foliage.Add((row+col)%4==0?PlantSpecies.Spirea:PlantSpecies.Grass,V(x+(col-1)*w*.049f,h+.62f,d*(.28f+row*.077f)),1.09f,.22f,39+row*7+col+side);
                    // Exposed brick follows the damp base at the gable ends.
                    for(int patch=0;patch<3;patch++)
                        for(int row=0;row<5;row++)for(int brick=0;brick<5-row;brick++)
                        {
                            float z=d*(.14f+patch*.34f)+brick*.33f+(row%2)*.16f;
                            m.Box(V(side*(w*.5f+.016f),.15f+row*.14f,z),.028f,.12f,.31f,Finish("quarterClay","B6947F"));
                        }
                }
                foliage.Build(root,"旧塔屋面花槽");
            }
            if(song) foreach(int side in new[]{-1,1})
                m.Box(V(side*w*.35f,h+.80f,d*.75f),w*.18f,1.17f,d*.3f,Roof(p,4,3));
            Prims.SignText(root,p.Name,V(0,lintel,-.375f),Mathf.Min(band-.3f,7),.52f,ArtDirection.Hex("F3E6C9"));
            m.Build(root,"沿街门窗、雨篷及营业标识");
        }
    }
}
