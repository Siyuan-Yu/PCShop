using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace PCShopSell.Game.Runtime
{
    internal static class PaintedWoodland
    {
        private static readonly Dictionary<(int height,int species,int aspect,bool detailed,bool boughs,bool grove),Mesh> Trees=new();
        private static Material _paint;

        internal static Mesh Template(int height,int species,int aspect,bool detailed=false,bool boughs=false,bool grove=false)
        {
            var key=(height,species,aspect,detailed,boughs,grove);
            if(Trees.TryGetValue(key,out var mesh) && mesh!=null)return mesh;
            var positions=new List<Vector3>();var uv=new List<Vector2>();var colors=new List<Color32>();
            var normals=new List<Vector3>();var indices=new List<int>();
            var up=Vector3.up;
            // Store one cultivar per tree, including in the combined forest mesh.
            byte cultivar = (byte)(species == 1 ? 38 : species == 2 ? (aspect == 1 || aspect == 4 ? 100 : 94) : species == 3 || aspect == 5 ? 240 : aspect == 2 && boughs ? 100 : (boughs && (aspect == 0 || aspect == 3) || grove && aspect == 2) ? 96 : 120 + aspect * 19);
            // The forest atlas is resolved once per date. Keep the tile on the vertex
            // so the 34k batched tree placements need just one texture lookup per pass.
            byte seasonTile=cultivar switch { 38=>0,94=>1,100=>2,120=>3,139=>4,240=>5,96=>6,_=>7 };
            int Vertex(Vector3 pos,Vector3 normal,Vector2 tex,float shade)
            {
                int index=positions.Count;positions.Add(pos*height);normals.Add(normal.normalized);uv.Add(tex);
                byte light=(byte)(255*Mathf.Clamp01(shade));colors.Add(new Color32(light,(byte)(species==2 && aspect==3?255:0),cultivar,seasonTile));return index;
            }
            Vector2 Leaf(int slot,float x,float y)=>new Vector2((slot%2)*.5f+.009f+x*.482f,(1-slot/2)*.5f+.104f+y*.382f);
            void Quad(int a,int b,int c,int d){indices.Add(a);indices.Add(b);indices.Add(c);indices.Add(a);indices.Add(c);indices.Add(d);}
            void Limb(Vector3 from,Vector3 to,float footRadius,float tipRadius)
            {
                var axis=(to-from).normalized;
                var n=Vector3.Cross(axis,Vector3.forward).normalized;var b=Vector3.Cross(axis,n);
                int first=positions.Count;
                int sides=grove && !detailed ? 3 : 5;
                for(int i=0;i<=sides;i++)
                {
                    float a=i*(2*Mathf.PI/sides);
                    var radial=n*Mathf.Cos(a)+b*Mathf.Sin(a);
                    float x=.04f+i*.082f;
                    Vertex(from+radial*footRadius,radial,new Vector2(x,.013f),.78f);
                    Vertex(to+radial*tipRadius,radial,new Vector2(x,.083f),.95f);
                    if(i>0){int j=first+i*2;Quad(j-2,j-1,j+1,j);}
                }
            }
            float turn=aspect*.87f;bool willow=species==1;
            float breadth=(willow?1.01f:1.06f)*(.92f+(aspect%4)*.043f);
            var cardOffsets=new List<Vector2>();
            var tangents=new List<Vector4>();
            // Fixed 3D trunks and branches carry several independent clumps. Each clump turns about
            // its own world-space centre, so the lower and upper crowns retain parallax on a camera orbit.
            void Clump(Vector3 center,float width,float length,bool flip,float brightness,int slot)
            {
                int start=positions.Count;
                for(int row=0;row<2;row++)for(int col=0;col<2;col++)
                {
                    // Broader, overlapping fans fill the crown between branch tips. Preserve the
                    // original trunk clearance and keep crowns in the far woodland compact.
                    float x=(col-.5f)*width*(boughs?1.18f:1f);
                    float y=(row-.5f)*length*(boughs?1.47f:species==2?1.14f:1f);
                    Vertex(center+new Vector3(x,y,0),up,Leaf(slot,flip?1-col:col,row),brightness);
                    cardOffsets.Add(new Vector2(x*height,y*height));
                }
                Quad(start,start+2,start+3,start+1);
            }
            void CompleteBarkOffsets()
            {
                while(cardOffsets.Count<positions.Count) cardOffsets.Add(Vector2.zero);
            }
            if(boughs)
            {
                Vector3 Radial(float angle)=>new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Vector3 lean=Radial(turn);
                Vector3 fork=up*(.32f+aspect%3*.028f)+lean*.038f;
                Vector3 leader=fork+up*.21f-lean*.053f;
                Vector3 top=up*(.851f+(aspect%3)*.028f)-lean*.075f;
                // Single tapering trunk with buttresses flowing into the ground and a slight lean.
                const int sides=9;
                for(int ring=0;ring<4;ring++)
                {
                    Vector3 axis=ring==0 ? Vector3.zero : ring==1 ? up*.068f+lean*.003f : ring==2 ? fork*.51f-lean*.013f : fork;
                    for(int side=0;side<=sides;side++)
                    {
                        float azimuth=side*Mathf.PI*2/sides;
                        var radial=Radial(azimuth+turn);
                        float flare=.5f+.5f*Mathf.Cos(azimuth*3+.35f);
                        float radius=ring==0 ? .042f+.031f*flare : ring==1 ? .039f+.004f*flare : ring==2 ? .031f : .026f;
                        int vertex=Vertex(axis+radial*radius,radial,new Vector2(.028f+side*.049f,.013f+ring*.023f),.81f+ring*.045f);
                        if(ring>0 && side>0) Quad(vertex-sides-2,vertex-1,vertex,vertex-sides-1);
                    }
                }
                Limb(fork,leader,.029f,.020f);
                Limb(leader,top,.020f,.005f);

                var tips=new Vector3[5];
                for(int branch=0;branch<tips.Length;branch++)
                {
                    Vector3 outward=Radial(turn+branch*2.40f);
                    Vector3 basePoint=Vector3.Lerp(fork,leader,branch*.20f);
                    Vector3 elbow=basePoint+outward*(.11f*breadth)+up*(.104f+branch*.010f);
                    tips[branch]=outward*((.32f+(branch%3)*.034f)*breadth)+up*(.563f+branch*.048f);
                    Limb(basePoint,elbow,.020f-branch*.0015f,.012f);
                    Limb(elbow,tips[branch],.012f,.004f);
                    Vector3 offshoot=Vector3.Lerp(elbow,tips[branch],.70f)+up*.075f
                        +Vector3.Cross(up,outward)*.058f;
                    Limb(elbow,offshoot,.008f,.002f);
                }
                CompleteBarkOffsets();
                for(int branch=0;branch<tips.Length;branch++)
                    Clump(tips[branch],breadth*(.49f+branch%2*.065f),.28f+branch%3*.024f,
                        (branch+aspect)%2==0,.80f+branch*.033f,(branch+aspect)%4);
                Clump(top-lean*.045f-up*.072f,breadth*.75f,.45f,false,1f,aspect%2);
            }
            else
            {
                var joint=new Vector3(.028f*Mathf.Cos(turn),.31f,.028f*Mathf.Sin(turn));
                var leader=joint+new Vector3(-.033f,.29f,.014f);
                Limb(Vector3.zero,joint,.035f,.024f);Limb(joint,leader,.024f,.009f);
                for(int branch=0;branch<(grove && !detailed?2:3);branch++)
                {
                    float a=turn+branch*2.4f;
                    var tip=new Vector3(Mathf.Cos(a)*.20f,.49f+branch*.047f,Mathf.Sin(a)*.20f);
                    Limb(joint+up*(branch*.025f),tip,.015f,.0055f);
                }
                CompleteBarkOffsets();
                if(grove)
                {
                    // 树冠中心也使用带透明叶缘的叶簇；旧实心壳采样图集底部的
                    // 纯绿条，正常俯视时会穿出叶片，形成大片绿色多边形。
                    // 两层保持不同三维中心，转镜头仍有体积，不改树位或外围轮廓。
                    Clump(new Vector3(-.065f,.61f,.055f),breadth*.80f,.58f,aspect%2==0,.79f,0);
                    Clump(new Vector3(.085f,.72f,-.06f),breadth*.74f,.52f,aspect%2!=0,.87f,species==3?3:0);
                    int limbs=detailed?5:2;
                    float spread=.26f+aspect%3*.033f;
                    for(int j=0;j<limbs;j++)
                    {
                        float azimuth=turn+j*2.39996f;
                        var radial=new Vector3(Mathf.Cos(azimuth),0,Mathf.Sin(azimuth));
                        var center=radial*spread+up*(.57f+.052f*j);
                        Clump(center,breadth*(.53f+.065f*(j%2)),.35f+.045f*(j%2),
                            (j+aspect)%2==0,.83f+j*.033f,(j+species+aspect)%3==0?3:0);
                    }
                    Clump(new Vector3(.037f,.814f+.021f*(aspect%3),.038f),breadth*.67f,.48f,aspect%2==0,1f,species);
                }
                else Clump(new Vector3(0,.672f,0),breadth,.70f,false,1f,species);
                if(detailed && !grove)
                {
                    for(int j=0;j<3;j++)
                    {
                        float a=turn+j*2.39996f;
                        var center=new Vector3(Mathf.Cos(a)*breadth*.23f,.58f+.045f*j,Mathf.Sin(a)*breadth*.23f);
                        Clump(center,breadth*.51f,willow?.48f:.39f,j%2==0,.87f+j*.04f,species);
                    }
                }
            }
            for(int j=0;j<positions.Count;j++) tangents.Add(new Vector4(1,0,0,1));

            mesh=new Mesh{name="树冠 "+height+"/"+species+"/"+aspect};
            mesh.SetVertices(positions);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetNormals(normals);
            mesh.SetUVs(2,cardOffsets);mesh.SetTangents(tangents);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();
            var bounds=mesh.bounds;bounds.Expand(new Vector3(0,height*.20f,height*1.10f));mesh.bounds=bounds;Trees[key]=mesh;return mesh;
        }


        private static Material _summer,_forest;
        private static readonly Material[] StreetBoughs=new Material[4];
        private static Material CanopyPaint(bool summer=true,int crownDistrict=0)
        {
            bool boughs=crownDistrict>0;
            var material=boughs ? StreetBoughs[crownDistrict] : summer ? _summer : _paint;
            if (material != null) return material;
            material=new Material(Resources.Load<Shader>("OldTown/Crown"))
            {
                name=boughs ? "庭荫阔叶 / "+crownDistrict : summer ? "夏日香樟、垂柳与花树" : "远山杂树林", enableInstancing=true
            };
            string atlas=boughs ? "streetBoughs" : summer ? "summerCanopies" : "townCanopies";
            material.SetTexture("_BaseMap",Resources.Load<Texture2D>("OldTown/Surfaces/"+atlas));
            material.SetFloat("_Cutoff",boughs ? .43f : .32f);
            material.SetFloat("_SummerPetals",summer && !boughs ? 1 : 0);
            if(boughs)
            {
                var tint=crownDistrict==3 ? new Vector4(.77f,.92f,1.14f,1) :
                    crownDistrict==2 ? new Vector4(.83f,1f,1.06f,1) : new Vector4(1f,.98f,.86f,1);
                material.SetVector("_LeafTone",tint);
                material.SetFloat("_PaintedBough",1);
                StreetBoughs[crownDistrict]=material;
            }
            else if(summer)_summer=material;else _paint=material;
            return material;
        }

        internal static MeshRenderer Plant(Transform parent,Vector3 foot,int height,int species,int seed,bool summer=true,int district=0)
        {
            var go=new GameObject("庭荫树",typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);go.transform.localPosition=foot;
            if (district==3 && species==0 && (seed&3)!=0) species=2;
            bool boughs=district>0 && summer && (species==0 || species==3);
            go.GetComponent<MeshFilter>().sharedMesh=Template(height,species,(seed & 0x7fffffff)%6,true,boughs);
            ForestFloorShade.Footprint(parent,foot+Vector3.up*.055f,height*(boughs?.88f:1.28f),height*(boughs?.78f:1.12f));
            var renderer=go.GetComponent<MeshRenderer>();renderer.sharedMaterial=CanopyPaint(summer,boughs ? district : 0);
            return renderer;
        }

        // At flight height a tree occupies just a few pixels. Keep the same
        // pigment tile and silhouette, with two crown masses and one short trunk.
        private static Mesh DistantTree(Mesh source)
        {
            var uv=source.uv;
            int firstLeaf=System.Array.FindIndex(uv,tex=>tex.y>.097f);
            var cultivar=source.colors32[0];
            var bounds=source.bounds;
            float height=bounds.max.y/1.10f, width=bounds.size.x;
            var positions=new List<Vector3>();
            var texcoords=new List<Vector2>();
            var offsets=new List<Vector2>();
            var colors=new List<Color32>();
            var indices=new List<int>();
            void Card(float y,float w,float h,int sourceStart,byte shade)
            {
                int first=positions.Count;
                for(int row=0;row<2;row++)
                for(int col=0;col<2;col++)
                {
                    var offset=new Vector2((col-.5f)*w,(row-.5f)*h);
                    positions.Add(new Vector3(offset.x,y+offset.y,0));
                    offsets.Add(offset);
                    texcoords.Add(uv[sourceStart+row*2+col]);
                    colors.Add(new Color32(shade,cultivar.g,cultivar.b,cultivar.a));
                }
                indices.AddRange(new[]{first,first+2,first+3,first,first+3,first+1});
            }
            Card(height*.61f,width*.96f,height*.55f,firstLeaf,206);
            Card(height*.78f,width*.78f,height*.45f,uv.Length-4,249);
            int foot=positions.Count;
            for(int side=0;side<3;side++)
            {
                float angle=side*2*Mathf.PI/3;
                positions.Add(new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*(height*.034f));
                texcoords.Add(new Vector2(.05f+side*.10f,.016f)); offsets.Add(Vector2.zero);colors.Add(cultivar);
            }
            positions.Add(Vector3.up*height*.69f);texcoords.Add(new Vector2(.17f,.083f));
            offsets.Add(Vector2.zero);colors.Add(cultivar);
            indices.AddRange(new[]{foot,foot+1,foot+3,foot+1,foot+2,foot+3,foot+2,foot,foot+3});
            var mesh=new Mesh{name="远景树冠"};
            mesh.SetVertices(positions);mesh.SetUVs(0,texcoords);mesh.SetUVs(2,offsets);mesh.SetColors(colors);
            mesh.normals=Enumerable.Repeat(Vector3.up,positions.Count).ToArray();
            mesh.tangents=Enumerable.Repeat(new Vector4(1,0,0,1),positions.Count).ToArray();
            mesh.SetTriangles(indices,0);mesh.bounds=bounds;
            return mesh;
        }

        internal static void Build(Transform root,BakedCityMap.ForestChunk chunk,CityLandscapeResources owner,
            Dictionary<Mesh,Mesh> distantTrees)
        {
            var mesh=new Mesh{name=chunk.Name,indexFormat=IndexFormat.UInt32};
            mesh.CombineMeshes(chunk.Parts.Select(p=>new CombineInstance{mesh=p.Mesh,transform=Matrix4x4.Translate(p.Position)}).ToArray());
            var go=new GameObject(chunk.Name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(root,false);go.GetComponent<MeshFilter>().sharedMesh=mesh;
            if(_forest==null)
            {
                _forest=new Material(CanopyPaint()){name="湖岸山林树冠",enableInstancing=true};
                _forest.SetTexture("_BaseMap",Resources.Load<Texture2D>("OldTown/Surfaces/summerGroves"));
                _forest.SetFloat("_ForestPigment",1);
            }
            var near=go.GetComponent<MeshRenderer>();near.sharedMaterial=_forest;owner.Owned.Add(mesh);
            var farParts=new CombineInstance[chunk.Parts.Count];
            for(int i=0;i<farParts.Length;i++)
            {
                var part=chunk.Parts[i];
                if (!distantTrees.TryGetValue(part.Mesh,out var template))
                {
                    template=DistantTree(part.Mesh);
                    distantTrees.Add(part.Mesh,template);
                    owner.Owned.Add(template);
                }
                farParts[i]=new CombineInstance{mesh=template,transform=Matrix4x4.Translate(part.Position)};
            }
            var farMesh=new Mesh{name=chunk.Name+" 远景",indexFormat=IndexFormat.UInt32};
            farMesh.CombineMeshes(farParts);
            farMesh.bounds=mesh.bounds;
            owner.Owned.Add(farMesh);
            var far=new GameObject("远林",typeof(MeshFilter),typeof(MeshRenderer));
            far.transform.SetParent(go.transform,false);
            far.GetComponent<MeshFilter>().sharedMesh=farMesh;
            var farRenderer=far.GetComponent<MeshRenderer>();farRenderer.sharedMaterial=_forest;
            var lod=go.AddComponent<LODGroup>();
            lod.SetLODs(new[]{new LOD(.49f,new Renderer[]{near}),new LOD(0,new Renderer[]{farRenderer})});
            lod.localReferencePoint=mesh.bounds.center;
            lod.size=Mathf.Max(148,mesh.bounds.size.x,mesh.bounds.size.y,mesh.bounds.size.z);
            ForestFloorShade.Build(root,chunk,owner);
        }
    }
}
