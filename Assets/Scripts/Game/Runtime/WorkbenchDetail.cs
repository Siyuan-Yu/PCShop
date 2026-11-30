using UnityEngine;
using static PCShopSell.Game.Runtime.VenueMesh;

namespace PCShopSell.Game.Runtime
{
    internal static class WorkbenchDetail
    {
        static Material Metal => PropForms.Pigment("777B73");
        static Material Dark => PropForms.Pigment("3E413C");
        static Material Brass => PropForms.Pigment("AD9162");

        internal static void Assembly(Transform root, float w, float d)
        {
            var m=new VenueMesh();
            float caseX=-.31f*w, screenX=.26f*w;
            // Open chassis, with the fan and circuit board set behind the front lip.
            m.Box(V(caseX,1.14f,.166f),.283f,.362f,.012f,Dark);
            m.Box(V(caseX+.067f,1.16f,-.036f),.098f,.25f,.012f,PropForms.Pigment("58654D"));
            for(int i=0;i<3;i++)
                m.Box(V(caseX+.045f+i*.019f,1.16f,-.048f),.011f,.091f,.014f,Metal);
            Vector3 hub=V(caseX-.061f,1.219f,-.058f);
            m.Arc(hub,Vector3.right*.062f,Vector3.up*.062f,0,360,20,.009f,Metal);
            for(int i=0;i<7;i++)
            {
                Quaternion a=Quaternion.Euler(0,0,i*360f/7);
                var tip=hub+a*V(.052f,.003f,0);var edge=hub+a*V(.036f,.034f,0);
                m.Triangle(Metal,hub,tip,edge);m.Triangle(Metal,hub,edge,tip);
                m.Box(V(caseX-.095f+i*.023f,1.362f,.067f),.012f,.004f,.108f,Dark);
            }
            m.Box(hub+V(0,0,-.004f),.020f,.020f,.008f,Dark);
            m.Box(V(caseX+.058f,1.255f,-.052f),.053f,.052f,.014f,Metal);
            for(int i=0;i<6;i++)
            {
                m.Box(V(caseX+.027f,1.079f+i*.019f,-.051f),.028f,.006f,.009f,Brass);
                m.Box(V(caseX+.088f,1.23f+i*.016f,-.052f),.008f,.010f,.012f,Metal);
            }
            m.Box(V(caseX-.063f,1.018f,.018f),.141f,.070f,.174f,Dark);
            m.Box(V(screenX,1.211f,.092f),.397f,.293f,.003f,PropForms.Pigment("384C41"));
            m.Box(V(screenX,1.013f,.125f),.044f,.158f,.037f,Dark);
            m.Cushion(V(screenX,.947f,.106f),.187f,.022f,.107f,.013f,Dark);
            float front=.088f;
            var phosphor=PropForms.Pigment("B0BE97");
            for(int i=0;i<4;i++)
            {
                m.Box(V(screenX-.087f,1.127f+i*.019f,front),.119f-i*.01f,.006f,.003f,phosphor);
                m.Box(V(screenX+.126f+i*.015f,1.116f+i*.009f,front),.008f,.019f+i*.014f,.003f,phosphor);
            }
            Vector3 last=V(screenX-.174f,1.256f,front);
            float[] wave={0,.009f,-.026f,.041f,-.008f,0,.002f};
            for(int i=0;i<wave.Length;i++)
            {
                var next=V(screenX-.15f+i*.023f,1.256f+wave[i],front);
                m.Rod(last,next,.006f,phosphor);last=next;
            }
            foreach(float s in new[]{-1f,1f})
            {
                m.Box(V(s*(w*.5f-.014f),.938f,0),.024f,.025f,d,Metal);
                m.Box(V(s*(w*.5f-.052f),.874f,-d*.5f),.083f,.072f,.018f,Metal);
            }
            m.Rod(V(-.19f,.965f,-.188f),V(-.065f,.965f,-.207f),.032f,Dark);
            m.Rod(V(-.065f,.965f,-.207f),V(.028f,.965f,-.223f),.01f,Metal);
            m.Cushion(V(.09f,.948f,-.046f),.186f,.012f,.096f,.008f,Dark);
            foreach(float z in new[]{-.09f,.0f})m.Box(V(.09f,.957f,z),.186f,.022f,.007f,Metal);
            for(int i=0;i<=3;i++)m.Box(V(i*.06f,.957f,-.046f),.005f,.019f,.089f,Metal);
            for(int i=0;i<9;i++)
                m.Box(V(.015f+.059f*(i%3)+.007f*(i/3),.957f,-.02f-.022f*(i/3)),.014f,.008f,.009f,Brass);
            m.Build(root,"装机工具和机箱内构");
        }

        internal static void Appraisal(Transform root,float d)
        {
            var m=new VenueMesh();
            var a=V(-.40f,.793f,.182f);var b=V(-.348f,1.124f,.171f);var c=V(-.172f,1.019f,.012f);
            m.Cushion(a,.126f,.039f,.109f,.013f,Brass);
            foreach(float x in new[]{-.013f,.013f}){m.Rod(a+V(x,0,0),b+V(x,0,0),.014f,Dark);m.Rod(b+V(x,0,0),c+V(x,0,0),.014f,Brass);}
            var lens=c+V(.065f,0,-.034f);
            m.Arc(lens,Vector3.right*.086f,Vector3.forward*.072f,0,360,30,.017f,Brass);
            m.Turn(lens,PropForms.Pigment("ADC1AD"),new(.059f,-.003f),new(.060f,.003f),new(0,.005f));
            var watch=V(-.08f,.80f,-.071f);
            m.Rod(watch+V(-.116f,0,-.031f),watch+V(.116f,0,.031f),.035f,PropForms.Wood("805436"),.012f);
            m.Turn(watch,Brass,new(.044f,0),new(.044f,.011f),new(0,.012f));
            m.Turn(watch+Vector3.up*.012f,PropForms.Cream,new(.035f,0),new(0,.002f));
            m.Rod(watch+V(0,.017f,0),watch+V(.016f,.017f,.015f),.004f,Dark);
            m.Box(V(0,.694f,-.018f),.69f,.095f,d-.042f,PropForms.Wood("806446"));
            m.Box(V(0,.694f,-d*.5f),.127f,.026f,.015f,Brass);
            m.Box(V(.412f,.845f,-.164f),.034f,.023f,.011f,PropForms.Cream);
            for(int row=0;row<2;row++)
            for(int col=0;col<3;col++)
                m.Box(V(.36f+col*.025f,.842f+row*.011f,-.163f-row*.010f),.017f,.009f,.011f,Dark);
            m.Turn(lens,Brass,new(.079f,.006f),new(.088f,.012f),new(.086f,.020f),new(.072f,.024f));
            m.Rod(a+V(-.035f,.019f,0),b+V(-.016f,0,0),.009f,Brass);
            m.Rod(b+V(-.016f,0,0),c+V(-.016f,0,0),.009f,Dark);
            foreach (var joint in new[]{b,c})m.Box(joint,.043f,.031f,.034f,Metal);
            m.Build(root,"鉴定灯、腕表与量具");
        }

        internal static void Repair(Transform root,float w,float d)
        {
            var m=new VenueMesh();float z=d*.425f-.081f;
            foreach(float s in new[]{-1f,1f})
            {
                float x=s*w*.407f;
                m.Box(V(x,1.055f,z+.095f),.042f,.522f,.042f,Metal);
                m.Cushion(V(x,.797f,z+.078f),.078f,.022f,.109f,.009f,Dark);
            }
            float lx=-w*.22f,rx=w*.22f;
            foreach(float s in new[]{-1f,1f})
            {
                m.Rod(V(lx,1.134f,z),V(lx+s*.033f,1.177f,z),.016f,Metal);
                m.Rod(V(lx,1.134f,z),V(lx+s*.036f,.999f,z),.023f,PropForms.Pigment("965B47"));
                m.Rod(V(rx,1.153f,z),V(rx+s*.029f,1.179f,z),.015f,Metal);
                m.Rod(V(rx,1.018f,z),V(rx+s*.025f,.996f,z),.015f,Metal);
            }
            m.Rod(V(rx,1.149f,z),V(rx,1.019f,z),.018f,Metal);
            float vx=w*.34f;
            m.Cushion(V(vx,.798f,-.219f),.17f,.029f,.195f,.014f,Dark);
            m.Box(V(vx,.849f,-.252f),.126f,.08f,.043f,Metal);
            m.Rod(V(vx,.85f,-.221f),V(vx,.85f,-.301f),.025f,Dark);
            m.Rod(V(vx-.055f,.85f,-.295f),V(vx+.055f,.85f,-.295f),.012f,Metal);
            foreach(float s in new[]{-1f,1f})
            {
                m.Rod(V(s*(w*.5f-.071f),.543f,-d*.5f+.078f),V(s*(w*.5f-.205f),.717f,-d*.5f+.078f),.033f,Metal);
                m.Rod(V(s*(w*.5f-.071f),.543f,-d*.5f+.078f),V(s*(w*.5f-.071f),.717f,-d*.5f+.217f),.033f,Metal);
            }
            m.Build(root,"台钳、扳手与钳子");
        }

        internal static void SprayPanels(Transform root,float width,Material enamel)
        {
            var m=new VenueMesh();
            foreach(float sign in new[]{-1f,1f})
            {
                float x=sign*width*.365f;
                Vector2[] profile={new(-.11f,.787f),new(-.086f,.845f),new(.006f,1.042f),new(.053f,1.344f),new(.326f,1.344f),new(.326f,.787f)};
                Vector3 Point(int i,float off)=>V(x+off,profile[i].y,profile[i].x);
                for(int i=0;i<profile.Length;i++)
                {
                    int j=(i+1)%profile.Length;
                    m.Face(enamel,Point(i,-.022f),Point(j,-.022f),Point(j,.022f),Point(i,.022f));
                    if(i>0 && i<profile.Length-1)
                    {
                        m.Triangle(enamel,Point(0,.022f),Point(i,.022f),Point(i+1,.022f));
                        m.Triangle(enamel,Point(0,-.022f),Point(i+1,-.022f),Point(i,-.022f));
                    }
                }
                m.Cushion(V(x,.788f,-.062f),.072f,.027f,.113f,.012f,Metal);
            }
            m.Build(root,"折边集气罩");
        }

        internal static void Paint(Transform root)
        {
            var m=new VenueMesh();var timber=PropForms.Wood("B69061");
            // Hull gunwales and transverse thwarts sit on the rotating paint stand.
            var center=V(0,.867f,-.017f);
            for(int i=0;i<16;i++)
            {
                float a=i*Mathf.PI/8f,b=(i+1)*Mathf.PI/8f;
                Vector3 Rim(float t)=>center+V(Mathf.Cos(t)*.064f,.035f,Mathf.Sin(t)*.132f);
                var p=Rim(a);var q=Rim(b);
                var keel=center+V(0,-.011f,0);
                m.Rod(p,q,.011f,timber);m.Triangle(timber,p,q,keel);m.Triangle(timber,q,p,keel);
            }
            for(int j=-1;j<=1;j++)m.Box(center+V(0,.029f,j*.053f),.106f,.009f,.012f,timber);
            var nozzle=V(.285f,.841f,-.163f);
            m.Rod(nozzle+V(-.088f,0,.004f),nozzle+V(.097f,0,0),.014f,Metal);
            m.Rod(nozzle,nozzle+V(.018f,-.05f,0),.018f,Dark);
            m.Turn(nozzle,Metal,new(.007f,.007f),new(.023f,.035f),new(.023f,.041f),new(.018f,.040f));
            m.Arc(V(.435f,.789f,-.17f),Vector3.right*.117f,Vector3.forward*.066f,140,399,14,.009f,Dark);
            m.Build(root,"漆件、喷笔和气管");
        }

        internal static void Keyboard(Transform root,Vector3 center,float width,float depth)
        {
            var m=new VenueMesh();
            for(int row=0;row<5;row++)
                for(int col=0;col<16;col++)
                {
                    if(row==0 && col>3 && col<9)continue;
                    float key=width/16f;
                    bool space=row==0&&col==3;
                    m.Box(center+V((col-7.5f+(space?2.5f:0))*key,0,(row-2)*depth/5),key*(space?5.8f:.79f),.006f,depth*.145f,Metal);
                }
            m.Build(root,"键帽");
        }
    }
}
