using System.Collections.Generic;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    // Cut only the three overlapping ground skins under the room. Existing street colliders
    // and the lawn's registered UV3 paint stay in their original coordinate systems.
    internal static class CellarExcavation
    {
        internal static void Open(Transform city,PlaceVisual venue)
        {
            var room=venue.Root.transform;
            float half=(float)venue.Place.Width*.5f-.075f,back=(float)venue.Place.Depth-.07f;
            float front=LeisureRoomArt.CellarFront+.045f;
            var hole=new[]{new Vector2(-half,front),new Vector2(half,front),new Vector2(half,back),new Vector2(-half,back)};
            foreach(string layer in new[]{"Ground","Old quarter lawn","LakeCityLandscape/ForestedMountainTerrain"})
            {
                var ground=city.Find(layer);
                if(ground!=null)Cut(ground.GetComponent<MeshFilter>(),room,hole);
            }
            if(venue.Exterior!=null) Prims.Box(venue.Exterior.transform,"地下室顶板",new Vector3(0,.035f,(front+back)*.5f),
                new Vector3(half*2,.085f,back-front),VenueMesh.Finish("suburbCement"),true).AddComponent<PlaceMarker>().PlaceId=venue.Place.Id;
        }
        private static void Cut(MeshFilter filter,Transform room,Vector2[] hole)
        {
            if(!filter||!filter.sharedMesh)return;
            var src=filter.sharedMesh;var vertices=new List<Vector3>(src.vertices);
            var normals=new List<Vector3>(src.normals);var uv=new List<Vector2>(src.uv);
            var paint=new List<Vector2>(src.uv3);bool hasPaint=paint.Count>0;
            var matrix=room.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            var pos=vertices.ConvertAll(v=>{var p=matrix.MultiplyPoint3x4(v);return new Vector2(p.x,p.z);});
            var input=src.triangles;var faces=new List<int>(input.Length+64);
            bool changed=false;
            for(int i=0;i<input.Length;i+=3)
            {
                int a=input[i],b=input[i+1],c=input[i+2];var pa=pos[a];var pb=pos[b];var pc=pos[c];
                var min=Vector2.Min(Vector2.Min(pa,pb),pc);var max=Vector2.Max(Vector2.Max(pa,pb),pc);
                if(min.x>=hole[2].x||max.x<=hole[0].x||min.y>=hole[2].y||max.y<=hole[0].y)
                {faces.Add(a);faces.Add(b);faces.Add(c);continue;}
                var tri=new[]{pa,pb,pc};float det=Cross(pb-pa,pc-pa);
                if(Mathf.Abs(det)<.00001f || RoadSurfaceGeometry.Area(RoadSurfaceGeometry.Intersect(tri,hole))<.0001f)
                {faces.Add(a);faces.Add(b);faces.Add(c);continue;}
                changed=true;
                foreach(var polygon in RoadSurfaceGeometry.Subtract(tri,hole))
                {
                    int start=vertices.Count;
                    foreach(var p in polygon)
                    {
                        float v=Cross(p-pa,pc-pa)/det,w=Cross(pb-pa,p-pa)/det,u=1-v-w;
                        vertices.Add(vertices[a]*u+vertices[b]*v+vertices[c]*w);
                        uv.Add(uv[a]*u+uv[b]*v+uv[c]*w);
                        normals.Add((normals[a]*u+normals[b]*v+normals[c]*w).normalized);
                        if(hasPaint)paint.Add(paint[a]*u+paint[b]*v+paint[c]*w);
                    }
                    for(int j=1;j+1<polygon.Length;j++){faces.Add(start);faces.Add(start+j);faces.Add(start+j+1);}
                }
            }
            if(!changed)return;
            var mesh=new Mesh{name=src.name+" / 牌室开挖",indexFormat=src.indexFormat};
            mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);if(hasPaint)mesh.SetUVs(2,paint);
            mesh.SetTriangles(faces,0);mesh.RecalculateTangents();mesh.RecalculateBounds();filter.sharedMesh=mesh;
            if(filter.TryGetComponent<MeshCollider>(out var meshCollider))meshCollider.sharedMesh=mesh;
            else if(filter.TryGetComponent<BoxCollider>(out var original)&&original.enabled)
            {
                original.enabled=false;
                filter.gameObject.AddComponent<MeshCollider>().sharedMesh=mesh;
            }
            var owner=filter.GetComponent<CityLandscapeResources>()??filter.gameObject.AddComponent<CityLandscapeResources>();
            owner.Owned.Add(mesh);
        }
        private static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
    }
}
