using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game
{
    public sealed partial class GameController
    {
        private GameObject _lifeDogView,_lifeLibraryView,_lifeStallView;
        private readonly GameObject[] _lifeBookViews=new GameObject[3];

        private bool TryGetLifeDogInteraction(out Vector3 spot)
        {
            spot = Vector3.zero;
            if (_lifeDogView == null || !_lifeDogView.activeInHierarchy || Session.Trip != null
                || _office != null || InVisit || VisitingShop || InBarRoom || InPachinkoRoom
                || Session.OpeningMealTutorialPending || !Session.LifeDogHere) return false;
            var position = _lifeDogView.transform.position;
            if ((_avatar.Position - position).sqrMagnitude > 4f) return false;
            spot = position + Vector3.up * 1.2f;
            return true;
        }

        private void SyncLifeEventViews()
        {
            if(Session==null||World==null)return;
            var dog=Session.LifeDog;
            if(dog==null||dog.Stage=="rescued")
            {if(_lifeDogView!=null)Kill.It(_lifeDogView);_lifeDogView=null;}
            else
            {
                if(_lifeDogView==null)
                {
                    _lifeDogView=PetSceneModels.BuildAnimal(null,true,ArtDirection.Hex("A66E3B"),false,out var head,out var tail,out var legs);
                    _lifeDogView.name="LifeCompanionDog";
                    _lifeDogView.AddComponent<PetCompanionMotion>().Bind(true,head,tail,legs);
                }
                bool home=dog.Stage=="adopted"&&!Session.LifeDogFollowing;
                Transform parent=null;
                if(home)parent=HomeRoom?.Root;
                else if(Session.LifeDogFollowing)parent=InHome?HomeRoom.Root:InInterior?Interior.Root:World.Root.transform;
                else if(InHome&&dog.Place==Session.Home.Id)parent=HomeRoom.Root;
                else if(InInterior&&dog.Place==Session.CurrentPlace?.Id)parent=Interior.Root;
                else if(World.Places.TryGetValue(dog.Place,out var place))parent=place.Root.transform;
                _lifeDogView.SetActive(parent!=null);
                _lifeDogView.GetComponent<PetCompanionMotion>().Playing=Session.Time.IsRunning;
                if(parent!=null)
                {
                    // 同一父级不重复重置局部朝向；换场景时清掉旧位置的步态差值。
                    if(_lifeDogView.transform.parent!=parent)
                    {_lifeDogView.transform.SetParent(parent,false);_lifeDogView.GetComponent<PetCompanionMotion>().ResetTravel();}
                    if(Session.LifeDogFollowing)_lifeDogView.transform.position=_avatar.Position+new Vector3(.8f,0,.6f);
                    else _lifeDogView.transform.localPosition=new Vector3(1.3f,0,home?1.2f:-2.5f);
                }
            }
            if(World.Places.TryGetValue(GameSession.LifeServicePlace,out var service))
            {
                if(_lifeLibraryView==null)
                {
                    _lifeLibraryView=new GameObject("CommunityLibraryShelf");
                    var fittings=_lifeLibraryView.transform;
                    fittings.SetParent(service.Root.transform,false);
                    float noticeX=-(float)service.Place.Width*.32f;
                    var timber=DistrictFinishes.Tile("walnut",Vector2.one);
                    Prims.Box(fittings,"借阅架底板",new Vector3(noticeX,.24f,-.34f),new Vector3(1.43f,.09f,.42f),timber);
                    for(int side=-1;side<=1;side+=2)
                        Prims.Box(fittings,"木书挡",new Vector3(noticeX+side*.69f,.40f,-.33f),new Vector3(.05f,.32f,.40f),timber);
                    for(int i=0;i<3;i++)
                        _lifeBookViews[i]=Prims.Box(fittings,"CommunityBook"+i,new Vector3(noticeX-.42f+i*.38f,.42f,-.34f),
                            new Vector3(.11f,.29f,.21f),Mats.Lit(i==0?ArtDirection.Blue:i==1?ArtDirection.Cream:ArtDirection.Sage));
                    Prims.SignText(fittings,"桥东图书角",new Vector3(noticeX,.58f,-.30f),1.16f,.19f,ArtDirection.Cream);
                    Prims.SignText(fittings,"夜校 · 19:00",new Vector3(noticeX,2.13f,-.24f),1.30f,.19f,ArtDirection.Ink);
                    float guitarX=(float)service.Place.Width*.46f;
                    var body=Prims.Shape(PrimitiveType.Sphere,fittings,"街坊吉他",new Vector3(guitarX,.39f,-.32f),new Vector3(.37f,.47f,.14f),timber);
                    Prims.Shape(PrimitiveType.Sphere,fittings,"共鸣孔",body.transform.localPosition+new Vector3(0,.055f,-.069f),new Vector3(.081f,.087f,.018f),Mats.Lit(ArtDirection.Ink));
                    Prims.Box(fittings,"琴颈",body.transform.localPosition+new Vector3(0,.41f,0),new Vector3(.067f,.49f,.083f),timber);
                }
                var stock=Session.LifeBookStock;for(int i=0;i<3;i++)_lifeBookViews[i].SetActive(stock[i]>0);
            }
            var stall=Session.LifeStall;
            if(stall==null||stall.Done){if(_lifeStallView!=null)Kill.It(_lifeStallView);_lifeStallView=null;}
            else if(_lifeStallView==null&&World.Places.TryGetValue(GameSession.LifeFairPlace,out var market))
            {
                _lifeStallView=new GameObject("PlayerCommunityStall");_lifeStallView.transform.SetParent(market.Root.transform,false);_lifeStallView.transform.localPosition=new Vector3(1.5f,0,-2);
                Prims.Box(_lifeStallView.transform,"StallCounter",new Vector3(0,.5f,0),new Vector3(2,.9f,.8f),Mats.Lit(ArtDirection.Sage));
                Prims.Box(_lifeStallView.transform,"ConsignedGoods",new Vector3(0,1.1f,0),new Vector3(.8f,.3f,.5f),Mats.Lit(ArtDirection.Cream));
                Prims.SignText(_lifeStallView.transform,"周末小摊 · "+stall.Name,new Vector3(0,1.9f,0),3,.3f,ArtDirection.Cream);
            }
        }
    }
}
