using UnityEngine;
using static PCShopSell.Game.Runtime.VenueMesh;

namespace PCShopSell.Game.Runtime
{
    internal sealed partial class LeisureRoomArt
    {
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
                SmallPlant(V(s*width*.27f,2.25f,depth-.68f),.75f);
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
            if(tier==3)m.Box(V(0,.22f,z-.66f),width*.72f,.047f,.05f,LightStrip("92CFCA"));
        }

        private void BarFittings()
        {
            float z=depth-2.5f;
            var strip=LightStrip(tier==3?"B7DDD2":"F8BE78");
            m.Box(V(0,1.23f,z-.64f),width*.75f,.061f,.075f,strip);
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
                m.Box(cold,width*.11f,2.70f,.78f,dark);
                for(int i=0;i<3;i++)m.Box(cold+V(0,(i-1)*.71f,-.41f),width*.10f,.045f,.045f,strip);
                for(int i=0;i<2;i++)
                    m.Box(cold+V((i-.5f)*width*.05f,0,-.45f),width*.047f,2.52f,.035f,Finish("civicGlazing","9E8A68"));
            }
            for(int i=0;i<4;i++)
            {
                var at=V((i-1.5f)*.26f,1.42f,z+.05f);
                m.Turn(at,metal,new(.068f,0),new(.085f,.023f),new(.107f,.23f),new(.096f,.26f));
            }
        }

        private void WallLights()
        {
            bool karaoke=place.Business=="venue_ktv", cinema=place.Business=="venue_cinema";
            Color color=ArtDirection.Hex(karaoke && tier<2?"DFC2EE":karaoke && tier==3?"EBE9DA":"FFCD8E");
            int count=tier==3?7:tier==2?6:4;
            float h=cinema?4.14f:3.08f;
            for(int i=0;i<count;i++)
            {
                float x=((i+.5f)/count-.5f)*width;
                Vector3 at=V(x,h-.06f,depth-.60f);
                m.Box(at+V(0,.03f,.11f),.23f,.075f,.38f,metal);
                m.Turn(at-Vector3.up*.09f,cream,new(.095f,0),new(.111f,.024f),new(.09f,.09f));
                var lamp=PropForms.Group(room,"背墙射灯",at-Vector3.up*.09f).gameObject.AddComponent<Light>();
                lamp.type=LightType.Spot;lamp.transform.localRotation=Quaternion.Euler(60,0,0);
                lamp.color=color;lamp.intensity=4.3f;lamp.range=4.1f;lamp.spotAngle=78;lamp.innerSpotAngle=33;
                lamp.shadows=LightShadows.None;
            }
        }
    }
}
