using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    public sealed class ExpoProductMarker:MonoBehaviour {public string ProductId;}
    public static class ExpoProductVisual
    {
        // Use the same miniature materials and geometry as the city. Product identity comes
        // from the reserved inventory, never from a separately authored exhibition catalogue.
        public static GameObject Build(Transform parent,string id)
        {
            var root=new GameObject("ExpoProduct_"+id);root.transform.SetParent(parent,false);root.AddComponent<ExpoProductMarker>().ProductId=id;
            var dark=Mats.Lit(ArtDirection.Ink,.4f);var board=Mats.Lit(ArtDirection.Sage);var gold=Mats.Lit(ArtDirection.Brass);
            void Box(string name,Vector3 at,Vector3 size,Material mat)=>Prims.Box(root.transform,name,at,size,mat);
            if(PartCatalog.Exists(id))
            {
                var category=PartCatalog.Get(id).Category;
                if(category==PartCategory.PowerCase)
                {
                    Box("Case",new Vector3(0,.68f,0),new Vector3(.65f,1.36f,.8f),dark);
                    Box("GlassPanel",new Vector3(0,.68f,-.41f),new Vector3(.5f,1.1f,.03f),Mats.Lit(ArtDirection.Blue));
                    for(int n=0;n<3;n++)Prims.Shape(PrimitiveType.Cylinder,root.transform,"CaseFan",new Vector3(0,.35f+n*.3f,-.44f),new Vector3(.22f,.025f,.22f),gold).transform.localRotation=Quaternion.Euler(90,0,0);
                }
                else if(category==PartCategory.Gpu)
                {
                    Box("GraphicsCard",new Vector3(0,.15f,0),new Vector3(1.3f,.22f,.62f),dark);
                    for(int n=-1;n<=1;n++)Prims.Shape(PrimitiveType.Cylinder,root.transform,"GpuFan",new Vector3(n*.39f,.29f,0),new Vector3(.32f,.035f,.32f),gold);
                    Box("Connector",new Vector3(0,.10f,.34f),new Vector3(.75f,.08f,.08f),gold);
                }
                else
                {
                    var mesh=new VenueMesh();
                    var silver=Mats.Lit(ArtDirection.Hex("C9CDCB"),.52f,.35f);
                    var pcb=Mats.Lit(ArtDirection.Hex("536C65"));
                    var plate=Mats.Lit(ArtDirection.Hex("536987"),.36f,.22f);
                    void Chip(float x,float z,float w,float d) =>
                        mesh.Cushion(new Vector3(x,.089f,z),w,.074f,d,.018f,dark);
                    if(category==PartCategory.Cpu)
                    {
                        mesh.Cushion(new Vector3(0,.043f,0),.71f,.086f,.71f,.036f,pcb);
                        mesh.Cushion(new Vector3(0,.112f,0),.57f,.064f,.57f,.048f,silver);
                        mesh.Cushion(new Vector3(0,.16f,0),.50f,.047f,.50f,.032f,plate);
                        for(int i=0;i<6;i++) mesh.Box(new Vector3(i*.084f-.21f,.087f,-.313f),.043f,.008f,.048f,gold);
                    }
                    else if(category==PartCategory.Motherboard)
                    {
                        mesh.Cushion(new Vector3(0,.035f,0),1.12f,.07f,1.22f,.04f,pcb);
                        mesh.Box(new Vector3(-.22f,.104f,.23f),.35f,.072f,.40f,silver);
                        mesh.Box(new Vector3(-.22f,.158f,.23f),.255f,.036f,.28f,plate);
                        for(int i=0;i<3;i++) mesh.Box(new Vector3(.15f+i*.11f,.108f,.23f),.055f,.09f,.58f,dark);
                        for(int i=0;i<2;i++) mesh.Box(new Vector3(-.09f,.107f,-.19f-i*.14f),.65f,.074f,.053f,silver);
                        for(int i=0;i<4;i++) mesh.Box(new Vector3(-.49f,.16f,.39f-i*.21f),.16f,.18f,.16f,silver);
                        Chip(.32f,-.36f,.28f,.27f);
                    }
                    else
                    {
                        bool ram=category==PartCategory.Memory;
                        float w=ram?1.13f:.81f,d=ram?.32f:.51f;
                        mesh.Cushion(new Vector3(0,.032f,0),w,.064f,d,.022f,pcb);
                        for(int i=0;i<(ram?4:2);i++) Chip((i-(ram?1.5f:.5f))*.24f,.015f,.18f,ram?.17f:.31f);
                        for(int i=0;i<12;i++) mesh.Box(new Vector3((i-5.5f)*w/14,.065f,-d*.43f),w/25,.01f,.045f,gold);
                    }
                    mesh.Build(root.transform,"ExhibitionSample");
                }
            }
            else if(ClothingProducts.IsClothing(id))
            {
                var fabric=Mats.Lit(CrowdView.PersonClothing(id));
                Box("MannequinFoot",Vector3.up*.05f,new Vector3(.75f,.1f,.5f),dark);
                Box("MannequinStand",Vector3.up*.6f,new Vector3(.07f,1.2f,.07f),gold);
                Box("Garment",Vector3.up*1.13f,new Vector3(.65f,.85f,.22f),fabric);
                Box("Sleeves",Vector3.up*1.42f,new Vector3(1.05f,.27f,.25f),fabric);
                Prims.Shape(PrimitiveType.Sphere,root.transform,"MannequinHead",Vector3.up*1.8f,Vector3.one*.28f,Mats.Lit(ArtDirection.Cream));
            }
            else
            {
                Prims.Shape(PrimitiveType.Cylinder,root.transform,"ModelPlinth",Vector3.up*.06f,new Vector3(.9f,.06f,.9f),gold);
                if(id.Contains("rover")||id.Contains("tram"))
                {var car=Prims.ParkedCar(root.transform,new Vector3(0,.13f,0),ArtDirection.Blue);car.transform.localScale=Vector3.one*.32f;}
                else if(id.Contains("tower")||id.Contains("greenhouse"))
                {for(int n=0;n<3;n++)Box("ModelArchitecture",new Vector3(0,.23f+n*.25f,0),new Vector3(.7f-n*.12f,.22f,.65f-n*.1f),n%2==0?board:gold);}
                else{var figure=Prims.Figure(root.transform,"CollectibleFigure",CrowdView.PersonClothing(id),ArtDirection.Cream,.6f);figure.transform.localPosition=Vector3.up*.13f;figure.GetComponent<FigureMotion>().LocomotionEnabled=false;}
            }
            return root;
        }
    }
}
