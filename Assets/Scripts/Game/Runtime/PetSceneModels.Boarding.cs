using UnityEngine;
using static PCShopSell.Game.Runtime.VenueMesh;

namespace PCShopSell.Game.Runtime
{
    internal static partial class PetSceneModels
    {
        private static void BoardingRoom(Transform root, float width, float depth, int count, bool pick)
        {
            var oak = PropForms.Wood("C6A477");
            var sage = PropForms.Pigment("889077");
            var canvas = PropForms.Pigment("DDC9AD");
            var clay = PropForms.Pigment("C18262");
            var assembly = new VenueMesh();
            assembly.Cushion(V(0,.033f,0), width,.066f,depth,.06f,PropForms.Pigment("959A7C"));
            assembly.Cushion(V(0,.072f,-.5f*depth+.025f),.86f,.012f,.055f,.006f,PropForms.Pigment("B9A07C"));
            var floor = PropForms.Group(root,"CareMat");
            if (pick)
            {
                var surface = floor.gameObject.AddComponent<BoxCollider>();
                surface.center = Vector3.up*.033f;
                surface.size = V(width,.066f,depth);
            }
            float front = -.5f*depth+.05f, back = -front, right = width*.5f-.05f;
            Rail(V(-right,0,back), V(right,0,back));
            foreach (float side in new[]{-1f,1f})
            {
                Rail(V(right*side,0,front),V(right*side,0,back));
                Rail(V(right*side,0,front),V(side*.47f,0,front));
            }
            void Rail(Vector3 a, Vector3 b)
            {
                bool alongX = Mathf.Abs(a.x-b.x)>.01f;
                float length = Vector3.Distance(a,b);
                var center = (a+b)*.5f;
                Vector3 span(float h,float thickness) => alongX ? V(length,h,thickness) : V(thickness,h,length);
                assembly.Parts.Box(center+Vector3.up*.108f,span(.088f,.060f),sage);
                foreach(float height in new[]{.196f,.324f,.465f})
                {
                    var board=span(height>.46f?.077f:.074f,height>.46f?.076f:.040f);
                    assembly.Cushion(center+Vector3.up*height,board.x,board.y,board.z,.010f,oak);
                }
                int sections=Mathf.CeilToInt(length/1.4f);
                for(int i=0;i<=sections;i++)
                {
                    var p=Vector3.Lerp(a,b,i/(float)sections);
                    assembly.Cushion(p+Vector3.up*.274f,.082f,.491f,.082f,.010f,oak);
                }
                if(pick)
                {
                    var rail=PropForms.Group(root,"Rail",center+Vector3.up*.28f);
                    rail.gameObject.AddComponent<BoxCollider>().size=span(.51f,.10f);
                }
            }
            int rearCount=count==4?4:count==8?5:6;
            for (int i=0;i<count;i++)
            {
                bool rear=i<rearCount;
                int sideIndex=i-rearCount;
                int leftCount=count==12?3:0;
                float side=sideIndex<leftCount?-1f:1f;
                float x=rear?Mathf.Lerp(-right+.35f,right-.35f,i/(rearCount-1f)):side*(right-.34f);
                int row=sideIndex<leftCount?sideIndex:sideIndex-leftCount;
                float z=rear?back-.36f:back-1.02f-row*.54f;
                var bed=PropForms.Group(root,"SleepingPlace"+i,V(x,.066f,z));
                if(!rear)bed.localRotation=Quaternion.Euler(0,-side*90f,0);
                bool covered=rear?(i==2 || i==3):(count==12 && side>0 && row==0);
                var fabric=i%2==1?clay:canvas;
                if(covered) PropForms.Mesh(bed,"BentPlywood","boarding-hood-v2",oak,BuildPlywoodHood);
                PropForms.Mesh(bed,"TuftedBed","boarding-bed-tufted",fabric,BuildBoardingBed);
                PropForms.Revolve(bed,"Piping",covered?canvas:clay,"boarding-welt",Vector3.zero,V(.30f,1,.24f),
                    new Vector2(.986f,.054f),new Vector2(1.006f,.059f),new Vector2(1.004f,.066f),new Vector2(.989f,.070f));
            }
            float bowlZ=front+.29f, bowlX=count==4?.45f:-right+.82f;
            assembly.Cushion(V(bowlX+.16f,.101f,bowlZ),.67f,.07f,.32f,.06f,oak);
            assembly.Build(root,"BoardingJoinery");
            Bowl("CatFood",bowlX,.134f,bowlZ,canvas,false);
            Bowl("DogFood",bowlX+.32f,.134f,bowlZ,canvas,false);
            Bowl("Water",bowlX+.62f,.068f,bowlZ+.075f,PropForms.Pigment("849FA0"),true);
            void Bowl(string name,float x,float y,float z,Material shell,bool water)
            {
                var group=PropForms.Group(root,name,V(x,y,z));
                PropForms.Revolve(group,"GlazedBowl",shell,"boarding-dish",Vector3.zero,Vector3.one,
                    new Vector2(0,0),new Vector2(.114f,.004f),new Vector2(.14f,.084f),new Vector2(.139f,.099f),
                    new Vector2(.122f,.099f),new Vector2(.10f,.032f),new Vector2(0,.025f));
                var fill=PropForms.Group(group,"Fill");
                var mat=PropForms.Pigment(water?"7DADBA":"86603F");
                PropForms.Revolve(fill,"Surface",mat,"boarding-bowl-fill",Vector3.zero,Vector3.one,
                    new Vector2(0,.053f),new Vector2(.119f,.063f),new Vector2(0,.068f));
                if(!water)
                {
                    var food=new VenueMesh();
                    for (int i=0;i<17;i++)
                    {
                        float a=i*2.4f, rad=.104f*Mathf.Sqrt(i/17f);
                        food.Turn(V(rad*Mathf.Cos(a),.065f,rad*Mathf.Sin(a)),mat,
                            new Vector2(.012f,0),new Vector2(.015f,.006f),new Vector2(.009f,.013f),new Vector2(0,.014f));
                    }
                    food.Build(fill,"Kibble");
                }
            }
            var tray=PropForms.Group(root,"Litter",V(count==4?right-.32f:-right+.33f,.07f,front+(count==4?.79f:.47f)));
            var litterMesh=new VenueMesh();
            litterMesh.Cushion(Vector3.up*.023f,.48f,.046f,.38f,.052f,canvas);
            foreach(float s in new[]{-1f,1f})
            {
                litterMesh.Cushion(V(s*.225f,.064f,0),.035f,.11f,.35f,.013f,canvas);
                litterMesh.Cushion(V(0,.064f,s*.174f),.46f,.11f,.034f,.013f,canvas);
            }
            litterMesh.Cushion(Vector3.up*.047f,.425f,.045f,.31f,.036f,PropForms.Pigment("AD9F85"));
            litterMesh.Build(tray,"Tray");
            var used=PropForms.Group(tray,"Used");
            Prims.Shape(PrimitiveType.Sphere,used,"Clump",V(.066f,.073f,.034f),V(.066f,.021f,.048f),PropForms.Pigment("867766"));
            used.gameObject.SetActive(false);
        }

        private static Mesh BuildBoardingBed()
        {
            const int sides=48;
            Vector2[] profile={new(.01f,.006f),new(.88f,.008f),new(.98f,.035f),new(1,.072f),
                new(.985f,.108f),new(.934f,.14f),new(.868f,.153f),new(.80f,.145f),new(.735f,.12f)};
            const int rings=22;
            var vertices=new Vector3[(profile.Length+rings)*sides+1];
            var uv=new Vector2[vertices.Length];
            var indices=new System.Collections.Generic.List<int>();
            for(int j=0;j<profile.Length+rings;j++)
            for(int k=0;k<sides;k++)
            {
                float r=j<profile.Length?profile[j].x:.735f*(1f-(j-profile.Length+1f)/(rings+1));
                float a=k*2f*Mathf.PI/sides, x=.30f*r*Mathf.Cos(a), z=.24f*r*Mathf.Sin(a);
                float y;
                if(j<profile.Length)y=profile[j].y+.0025f*r*Mathf.Cos(7*a);
                else
                {
                    y=.119f+.019f*(1-r*r/.54f);
                    float dx=Mathf.Abs(x)-.088f, dz=Mathf.Abs(z)-.061f;
                    y-=.026f*Mathf.Exp(-(dx*dx+dz*dz)/.00060f);
                }
                int i=j*sides+k;
                vertices[i]=V(x,y,z);uv[i]=new Vector2(.5f+x,.5f+z);
                if(j==0)continue;
                int next=j*sides+(k+1)%sides;
                indices.Add(i-sides);indices.Add(i);indices.Add(next);
                indices.Add(i-sides);indices.Add(next);indices.Add(next-sides);
            }
            int middle=vertices.Length-1;
            vertices[middle]=V(0,.138f,0);uv[middle]=new(.5f,.5f);
            for(int k=0;k<sides;k++)
            {
                indices.Add(middle-sides+k);indices.Add(middle);indices.Add(middle-sides+(k+1)%sides);
            }
            var mesh=new Mesh{vertices=vertices,uv=uv,triangles=indices.ToArray()};
            mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }

        private static Mesh BuildPlywoodHood()
        {
            var faces=new PropForms.Faces();
            const int segments=19;
            Vector3 Point(int i,float r,float z)
            {
                if(i==0)return V(r,0,z);
                if(i==segments+2)return V(-r,0,z);
                bool left=i>10;
                int step=left?i-11:i-1;
                float a=(left?Mathf.PI*.5f:0)+step*Mathf.PI/18;
                float curve=r-.165f;
                return V((left?-.165f:.165f)+Mathf.Cos(a)*curve,.31f+Mathf.Sin(a)*curve,z);
            }
            for(int i=0;i<segments+2;i++)
            {
                int j=i+1;
                const float radius=.32f, inner=.300f, near=-.245f, far=.245f;
                faces.Face(Point(i,radius,near),Point(j,radius,near),Point(j,radius,far),Point(i,radius,far));
                faces.Face(Point(i,inner,far),Point(j,inner,far),Point(j,inner,near),Point(i,inner,near));
                faces.Face(Point(i,inner,near),Point(j,inner,near),Point(j,radius,near),Point(i,radius,near));
                faces.Face(Point(i,radius,far),Point(j,radius,far),Point(j,inner,far),Point(i,inner,far));
                faces.Face(V(0,.13f,far-.012f),Point(j,inner,far-.012f),Point(i,inner,far-.012f));
            }
            return faces.Build();
        }
    }
}
