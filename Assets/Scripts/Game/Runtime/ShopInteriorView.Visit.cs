using System.Collections.Generic;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.World;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    public sealed partial class ShopInteriorView
    {
        private string _visitedAddress;
        private bool _visitedVacant;
        // Occupied public shops display stock as scenic models. A vacant property is delivered empty.
        internal void Visit(Place place, bool vacant, float dt, float minute)
        {
            if (_visitedAddress != place.Id || _visitedVacant != vacant)
            {
                Hook(null);
                HookShopInteractions(null);
                ReleaseStagedPayer();
                if (_selfCheckoutTerminal != null) _selfCheckoutTerminal.SetActive(false);
                _visitedAddress = place.Id;
                _visitedVacant = vacant;
                var room = RoomSpec.ForShop(Size);
                var layout = vacant ? new List<PlacedFurniture>() : VisitLayout(place.Business, room);
                _decor.Sync(layout, room);
                RebuildFixtures();
                foreach(var shelf in _shelves)
                {
                    if(shelf.EmptyMark!=null)shelf.EmptyMark.SetActive(false);
                    foreach(var item in shelf.GoodsItems)item.SetActive(true);
                    foreach(var item in shelf.BoxedItems)item.SetActive(true);
                }
                StandAtDoor();
            }
            NearCounter = NearCounterAt(_owner.transform.localPosition);
            UpdateStreet(dt,minute);
            // Property tours use the normal powered shop lights while leaving the business closed.
            UpdateOpenLook(true,dt);
            if(vacant) { _doorHang.SetActive(false); _signOpen.SetActive(false); _signClosed.SetActive(false); }
        }

        private List<PlacedFurniture> VisitLayout(string business, RoomSpec room)
        {
            if (business == GameSession.PhoneBusiness)
            {
                double width = room.Width, depth = room.Depth;
                var layout = new List<PlacedFurniture>
                {
                    new PlacedFurniture { Id = FurnitureCatalog.ShopCounter, X = 1.8, Z = depth - 1.5 },
                    new PlacedFurniture { Id = FurnitureCatalog.Shelf, Item = ShopFixtures.PhoneStoreStock, X = width * .5, Z = depth - .25 },
                    new PlacedFurniture { Id = FurnitureCatalog.Shelf, Item = ShopFixtures.PhoneStoreStock, X = width * .78, Z = depth - .25 },
                    new PlacedFurniture { Id = FurnitureCatalog.ShopDisplay, Item = ShopFixtures.PhoneStoreStock, X = width * .34, Z = depth * .47 },
                };
                if (Size != ShopSize.Small)
                    layout.Add(new PlacedFurniture { Id = FurnitureCatalog.ShopDisplay, Item = ShopFixtures.PhoneStoreStock, X = width * .68, Z = depth * .47 });
                return layout;
            }

            var standard = FurnitureCatalog.DefaultShopFixtures(Size, "computer");
            if (business == Gifts.TobaccoBusiness)
                foreach (var item in standard)
                    if (FurnitureCatalog.Get(item.Id)?.Fixture == FixtureKind.Shelf) item.Item = "smoke";
            return standard;
        }
    }
}
