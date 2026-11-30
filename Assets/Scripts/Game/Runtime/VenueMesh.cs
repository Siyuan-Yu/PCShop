using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    // Fittings are modelled in room metres. Each material shares one draw mesh per assembly.
    internal sealed class VenueMesh
    {
        internal readonly MiniatureDetailMesh Parts = new() { ProjectBoxTexturesInMetres=true };
        internal static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);
        internal static Material Finish(string tile,string tint="FFFFFF",float repeat=.42f) =>
            DistrictFinishes.Tile(tile,Vector2.one*repeat,ArtDirection.Hex(tint));
        internal void Box(Vector3 p,float w,float h,float d, Material m) => Parts.Box(p,V(w,h,d),m);
        internal void Rod(Vector3 a,Vector3 b,float width,Material m,float thickness=0)
        {
            var axis=b-a;
            Parts.Box((a+b)*.5f,V(width,thickness>0?thickness:width,axis.magnitude),m,Quaternion.LookRotation(axis,
                Mathf.Abs(axis.normalized.y)>.98f?Vector3.forward:Vector3.up));
        }
        internal void Face(Material mat,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
        {
            var part=Parts.Part(mat); int n=part.V.Count;
            part.V.Add(a);part.V.Add(b);part.V.Add(c);part.V.Add(d);
            part.T.Add(n);part.T.Add(n+1);part.T.Add(n+2);part.T.Add(n);part.T.Add(n+2);part.T.Add(n+3);
        }
        // Rounded plan with a bevel at both rims. Closed profiles keep the turned or upholstered
        // silhouette under oblique light and from the back of the cutaway.
        internal void Cushion(Vector3 p, float w,float h,float d,float radius,Material mat)
        {
            float r=Mathf.Min(radius,Mathf.Min(w,d)*.49f), bevel=Mathf.Min(h*.22f,r*.48f);
            Vector3 Point(int i,float y,float inset)
            {
                int corner=i/5;
                float a=(corner+i%5*.25f)*Mathf.PI*.5f;
                float cx=(corner==0||corner==3?1:-1)*(w*.5f-r);
                float cz=(corner<2?1:-1)*(d*.5f-r);
                return p+V(cx+(r-inset)*Mathf.Cos(a),y,cz+(r-inset)*Mathf.Sin(a));
            }
            for(int i=0;i<20;i++)
            {
                int j=(i+1)%20;
                var a=Point(i,-h*.5f,bevel);var b=Point(i,-h*.5f+bevel,0);
                var c=Point(i,h*.5f-bevel,0);var e=Point(i,h*.5f,bevel);
                var f=Point(j,-h*.5f,bevel);var g=Point(j,-h*.5f+bevel,0);
                var k=Point(j,h*.5f-bevel,0);var l=Point(j,h*.5f,bevel);
                Face(mat,a,b,g,f); Face(mat,b,c,k,g); Face(mat,c,e,l,k);
                Triangle(mat,p+Vector3.up*h*.5f,l,e);
                Triangle(mat,p-Vector3.up*h*.5f,a,f);
            }
        }
        internal void Triangle(Material mat,Vector3 a,Vector3 b,Vector3 c)
        {
            var part=Parts.Part(mat);int n=part.V.Count;
            part.V.Add(a);part.V.Add(b);part.V.Add(c);part.T.Add(n);part.T.Add(n+1);part.T.Add(n+2);
        }
        internal void Turn(Vector3 p,Material mat,params Vector2[] profile)
        {
            const int sides=16;
            Vector3 Point(int side,Vector2 s)
            {
                float a=side*2*Mathf.PI/sides;
                return p+V(s.x*Mathf.Cos(a),s.y,s.x*Mathf.Sin(a));
            }
            for(int j=1;j<profile.Length;j++)
                for(int i=0;i<sides;i++)
                {
                    var a=Point(i,profile[j-1]);var b=Point(i,profile[j]);
                    var c=Point(i+1,profile[j]);var d=Point(i+1,profile[j-1]);
                    if(profile[j].x==0)Triangle(mat,a,b,d);
                    else if(profile[j-1].x==0)Triangle(mat,a,b,c);
                    else Face(mat,a,b,c,d);
                }
        }
        internal void Arc(Vector3 center,Vector3 u,Vector3 v,float start,float end,int segments,float stroke,Material mat)
        {
            Vector3 Point(int i)
            {
                float a=Mathf.Lerp(start,end,i/(float)segments)*Mathf.Deg2Rad;
                return center+Mathf.Cos(a)*u+Mathf.Sin(a)*v;
            }
            for(int i=0;i<segments;i++) Rod(Point(i),Point(i+1),stroke,mat);
        }
        internal void Build(Transform root,string name) => Parts.Build(root,name);
    }
}
