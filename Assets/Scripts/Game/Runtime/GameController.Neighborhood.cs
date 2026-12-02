using System.Collections.Generic;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game
{
    public sealed partial class GameController
    {
        private readonly Dictionary<string,GameObject> _neighborhoodViews=new Dictionary<string,GameObject>();
        private Material _communityPaperLight,_communityGoldLight;
        private GameObject NeighborhoodView(string id,Transform parent)
        {
            if(!_neighborhoodViews.TryGetValue(id,out var go)||go==null){go=new GameObject(id);_neighborhoodViews[id]=go;}
            go.transform.SetParent(parent,false);go.SetActive(true);return go;
        }
        private void HideNeighborhood(string id){if(_neighborhoodViews.TryGetValue(id,out var go)&&go!=null)go.SetActive(false);}
        private void NeighborhoodFigure(string id,string label,Transform parent,Vector3 position,bool child=false)
        {
            var go=NeighborhoodView(id,parent);go.transform.localPosition=position;
            if(go.transform.childCount>0)return;
            float scale = child ? .79f : 1f;
            Prims.FigureForPerson(go.transform, "Character", child ? ArtDirection.Clay : ArtDirection.Blue,
                ArtDirection.Cream, scale, id);
            Prims.SignText(go.transform,label,new Vector3(0,child ? 1.25f : 1.9f,0),2,.25f,ArtDirection.Cream);
        }
        private void NeighborhoodWorkerView(string id,NeighborhoodWorker worker,bool show)
        {
            if(!show||worker==null){HideNeighborhood(id);return;}
            Transform parent=World.Root.transform;Vector3 pos=StreetWorldBuilder.ToWorld(new PCShopSell.Core.World.MapPoint(worker.X,worker.Y));
            if(worker.Route==null&&Session.CurrentPlace?.Id==worker.Place)
            {
                if(InInterior){parent=Interior.Root;pos=new Vector3(1.8f,0,2);}
                else if(World.Places.TryGetValue(worker.Place,out var at)){parent=at.Root.transform;pos=new Vector3(2,0,-2.4f);}
            }
            NeighborhoodFigure(id,worker.Name,parent,pos);
        }
        private void SyncTailorGarden()
        {
            const string key="TailorGardenNeighbors";
            if(InRoom || Session.CityIsRaining || Session.Clock.MinuteOfDay<510 || Session.Clock.MinuteOfDay>=1065 ||
                !World.Places.TryGetValue("expansion_shop_s_market_03",out var shop) ||
                (FocusPoint()-shop.Entrance).sqrMagnitude>110*110)
            {
                HideNeighborhood(key);
                return;
            }
            if(_neighborhoodViews.TryGetValue(key,out var existing) && existing!=null && existing.transform.parent==World.Root.transform)
            {
                if(!existing.activeSelf) existing.SetActive(true);
                return;
            }
            // Use the existing bench nearest to the shop. Read the courtyard dimensions
            // so moving a plaza keeps the locals on its seats through both baked and procedural loads.
            var closest=StreetWorldBuilder.TailorBenchPlot(City,out float side);
            if(closest==null) return;
            var group=NeighborhoodView(key,World.Root.transform).transform;
            group.rotation=Quaternion.Euler(0,(float)closest.heading,0);
            float scale=City.LakeSceneScale;
            var anchor=new Vector3((float)closest.x,0,(float)closest.y);
            group.position=anchor+group.rotation*new Vector3(side*(float)closest.width*.25f,.46f*scale,(float)closest.depth*.22f);
            group.Rotate(0,180,0,Space.Self);
            if(group.childCount>0)return;
            for(int seat=-1;seat<=1;seat++)
            {
                var jacket=ArtDirection.Hex(seat<0?"8F6972":seat==0?"4E6D80":"8B8770");
                var visitor=Prims.FigureForPerson(group,"街坊",jacket,ArtDirection.Cream,1,"tailor_garden_"+(seat+1));
                visitor.transform.localPosition=new Vector3(seat*.62f*scale,0,.035f);
                visitor.transform.localRotation=Quaternion.Euler(0,seat*-7,0);
                visitor.GetComponent<FigureMotion>().SetFurnitureSeatPose(.492f*scale,1f);
            }
        }

        private void SyncNeighborhoodViews()
        {
            if(Session==null||World==null)return;
            SyncTailorGarden();
            SyncDaytimeStreetLife();
            var blood=Session.BloodDonation;
            bool bloodVisible=blood!=null&&blood.Stage!="done"&&(Session.Clock.MinuteOfDay>=540&&Session.Clock.MinuteOfDay<1020||blood.Stage is "donating" or "observing");
            if(bloodVisible&&World.Places.TryGetValue(GameSession.LifeServicePlace,out var service))
            {
                var van=NeighborhoodView("CommunityBloodVan",service.Root.transform);van.transform.localPosition=new Vector3(-4,0,-4.5f);
                if(van.transform.childCount==0)
                {
                    var cream=Mats.Lit(ArtDirection.Cream);var red=Mats.Lit(ArtDirection.Clay);
                    Prims.Box(van.transform,"Van",new Vector3(0,1,0),new Vector3(3.5f,1.8f,1.6f),cream);
                    Prims.Box(van.transform,"CrossVertical",new Vector3(0,1,-.83f),new Vector3(.2f,.8f,.04f),red);
                    Prims.Box(van.transform,"CrossHorizontal",new Vector3(0,1,-.84f),new Vector3(.8f,.2f,.04f),red);
                    foreach(float x in new[]{-1.1f,1.1f})foreach(float z in new[]{-.7f,.7f})Prims.Shape(PrimitiveType.Sphere,van.transform,"Wheel",new Vector3(x,.3f,z),new Vector3(.55f,.55f,.2f),Mats.Lit(ArtDirection.Ink));
                    Prims.SignText(van.transform,"献血登记 · 社区生活／街坊",new Vector3(0,2.4f,0),4,.3f,ArtDirection.Cream);
                }
                NeighborhoodFigure("CommunityBloodNurse","献血工作人员",service.Root.transform,new Vector3(-1.8f,0,-4));
            }
            else {HideNeighborhood("CommunityBloodVan");HideNeighborhood("CommunityBloodNurse");}
            var child=Session.LostChild;
            if(child!=null&&child.Stage!="done")
            {
                Transform parent=World.Root.transform;Vector3 pos;
                if(child.Stage=="following")
                {parent=InHome?HomeRoom.Root:InInterior?Interior.Root:World.Root.transform;pos=parent.InverseTransformPoint(_avatar.Position+new Vector3(-.7f,0,.6f));}
                else if(World.Places.TryGetValue(child.Place,out var at)){parent=at.Root.transform;pos=new Vector3(-1.5f,0,-2.5f);}
                else pos=StreetWorldBuilder.ToWorld(Session.PlayerPosition);
                NeighborhoodFigure("CommunityLostChild","等家人的孩子",parent,pos,true);
            }
            else HideNeighborhood("CommunityLostChild");
            NeighborhoodWorkerView("CommunityChildHelper",child?.Helper,child!=null&&child.Stage!="done");
            var leak=Session.RoofLeak;
            NeighborhoodWorkerView("CommunityRoofWorker",leak?.Worker,leak!=null&&!leak.Fixed);
            if(leak!=null&&!leak.Fixed&&InInterior&&Session.CurrentPlace?.Id==leak.Shop)
            {
                var puddle=NeighborhoodView("CommunityRoofLeak",Interior.Root);puddle.transform.localPosition=new Vector3(1.5f,0,1.5f);
                if(puddle.transform.childCount==0)
                {
                    Prims.Shape(PrimitiveType.Cylinder,puddle.transform,"Water",new Vector3(0,.025f,0),new Vector3(1,.025f,1),Mats.Lit(ArtDirection.Blue));
                    Prims.Shape(PrimitiveType.Cylinder,puddle.transform,"Bucket",new Vector3(0,.23f,0),new Vector3(.55f,.24f,.55f),Mats.Lit(ArtDirection.Sage));
                    Prims.Shape(PrimitiveType.Sphere,puddle.transform,"Drip",new Vector3(0,2.5f,0),Vector3.one*.12f,Mats.Lit(ArtDirection.Blue));
                    Prims.SignText(puddle.transform,"漏水 · 社区生活／街坊",new Vector3(0,3,0),3,.3f,ArtDirection.Cream);
                }
                var water=puddle.transform.Find("Water");water.gameObject.SetActive(leak.Water>0);water.localScale=new Vector3(.5f+leak.Water*.3f,.025f,.5f+leak.Water*.3f);
                puddle.transform.Find("Bucket").gameObject.SetActive(leak.Bucket);
                var drip=puddle.transform.Find("Drip");drip.gameObject.SetActive(Session.CityIsRaining);drip.localPosition=new Vector3(0,.5f+2*(1-(_worldVisualTime%1)),0);
            }
            else HideNeighborhood("CommunityRoofLeak");
            var festival=Session.LanternFestival;
            if(Session.FestivalOpen&&World.Places.TryGetValue(GameSession.LifeServicePlace,out var venue))
            {
                var view=NeighborhoodView("CommunityLanternFestival",venue.Root.transform);view.transform.localPosition=new Vector3(1.8f,0,-5);
                if(view.transform.childCount==0)
                {
                    _communityPaperLight=Mats.Glow(ArtDirection.Clay,new Color(1,.5f,.1f));
                    _communityGoldLight=Mats.Glow(ArtDirection.Brass,new Color(1,.8f,.3f));
                    Prims.Box(view.transform,"Rail",new Vector3(0,2.5f,0),new Vector3(5,.1f,.1f),Mats.Lit(ArtDirection.Brass));
                    foreach(float x in new[]{-2.5f,2.5f})Prims.Box(view.transform,"Post",new Vector3(x,1.2f,0),new Vector3(.12f,2.6f,.12f),Mats.Lit(ArtDirection.Sage));
                    for(int i=0;i<3;i++)
                    {
                        Prims.Shape(PrimitiveType.Sphere,view.transform,"Lamp"+i,new Vector3(-1.7f+i*1.7f,2,0),Vector3.one*.65f,Mats.Glow(ArtDirection.Clay,new Color(1,.5f,.1f)));
                        Prims.Box(view.transform,"SquareLamp"+i,new Vector3(-1.7f+i*1.7f,2,0),new Vector3(.55f,.85f,.55f),_communityPaperLight);
                        int slot = i + 1;
                        Prims.SignText(view.transform,() => GameText.Format("挂灯位 {0}", slot),new Vector3(-1.7f+i*1.7f,.7f,0),1.5f,.22f,ArtDirection.Cream);
                    }
                    Prims.Box(view.transform,"CraftTable",new Vector3(0,.5f,1.3f),new Vector3(2,.9f,.6f),Mats.Lit(ArtDirection.Sage));
                    for(int i=0;i<4;i++)
                    {
                        Prims.Shape(PrimitiveType.Sphere,view.transform,"FestivalDecoration"+i,new Vector3(-3+i*2,3.4f,1.8f),Vector3.one*.4f,Mats.Glow(ArtDirection.Clay,new Color(1,.55f,.1f)));
                        int riddle = i % 3 + 1;
                        Prims.SignText(view.transform,() => GameText.Format("灯谜 {0}", riddle),new Vector3(-3+i*2,2.9f,1.8f),1,.2f,ArtDirection.Cream);
                    }
                    Prims.SignText(view.transform,"花灯会 · 猜谜／做灯／逛摊",new Vector3(0,3.1f,0),5,.35f,ArtDirection.Cream);
                }
                for(int i=0;i<3;i++)
                {
                    int hung=festival.Hung[i];var lamp=view.transform.Find("Lamp"+i);var square=view.transform.Find("SquareLamp"+i);
                    lamp.gameObject.SetActive(hung>=0&&hung%3!=2);square.gameObject.SetActive(hung>=0&&hung%3==2);
                    if(hung>=0)
                    {
                        lamp.localScale=hung%3==0?Vector3.one*.65f:new Vector3(.85f,.4f,.85f);
                        lamp.GetComponent<Renderer>().sharedMaterial=square.GetComponent<Renderer>().sharedMaterial=hung>=3?_communityGoldLight:_communityPaperLight;
                    }
                }
                NeighborhoodFigure("CommunityLanternHost","灯谜与挂灯摊主",venue.Root.transform,new Vector3(4,0,-4.5f));
            }
            else {HideNeighborhood("CommunityLanternFestival");HideNeighborhood("CommunityLanternHost");}
        }

        private void SyncDaytimeStreetLife()
        {
            bool outside=!InRoom && !Session.CityIsRaining && Session.Clock.MinuteOfDay>=495 && Session.Clock.MinuteOfDay<1065;
            var focus=FocusPoint();
            // These people belong to their public street or landing. Place them off the doorway centre.
            Transform StreetGroup(string key,string placeId)
            {
                if(!outside || !World.Places.TryGetValue(placeId,out var place) ||
                    (focus-place.Entrance).sqrMagnitude>110*110)
                {
                    HideNeighborhood(key);return null;
                }
                if(_neighborhoodViews.TryGetValue(key,out var current) && current!=null && current.transform.parent==place.Root.transform)
                {
                    if(!current.activeSelf) current.SetActive(true);
                    return null;
                }
                return NeighborhoodView(key,place.Root.transform).transform;
            }
            void Person(Transform group,string name,Vector3 at,float heading,string coat)
            {
                var figure=Prims.FigureForPerson(group,"街坊",ArtDirection.Hex(coat),ArtDirection.Cream,1,name).transform;
                figure.localPosition=at;figure.localRotation=Quaternion.Euler(0,heading,0);
            }
            var neighbors=StreetGroup("旧居晨间街坊","home");
            if(neighbors!=null)
            {
                Person(neighbors,"quarter_entry_neighbor",new Vector3(-1.70f,.07f,-1.08f),51,"617675");
                Person(neighbors,"quarter_entry_visitor",new Vector3(-.95f,.07f,-1.55f),-44,"B19178");
            }
            var shop=StreetGroup("旧街店前住户","expansion_shop_s_oldhomes_02");
            if(shop!=null)Person(shop,"quarter_shop_customer",new Vector3(2.08f,.07f,-1.50f),-27,"566D78");
            var stop=StreetGroup("旧塔站候车街坊","metro_a");
            if(stop!=null)
            {
                float side=(float)World.Places["metro_a"].Place.Width*.50f;
                Person(stop,"quarter_stop_commuter",new Vector3(side-.34f,.083f,-2.90f),-42,"726F55");
            }
            var walkers=StreetGroup("河岸公园晨游","life_park");
            if(walkers!=null)
            {
                var plot=World.Places["life_park"].Place;
                var pond=new PCShopSell.Core.World.ParkPondWalk(plot.Width,plot.Depth);
                for(int i=0;i<2;i++)
                {
                    float angle=.24f+i*.12f;
                    var edge=pond.Edge(angle,pond.WidthAt(angle)-.31f);
                    Person(walkers,"pond_walk_"+i,new Vector3((float)edge.X,PCShopSell.Core.World.ParkPondWalk.Top,(float)edge.Y),
                        -97+i*19,i==0?"BEAA8A":"806A65");
                }
            }
        }
    }
}
