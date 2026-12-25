using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using UnityEngine;

namespace PCShopSell.Game.Runtime
{
    public sealed partial class ShopInteriorView
    {
        public bool NearSpecialFurniture {get;private set;}
        public bool NearUsedBuyDesk {get;private set;}
        public bool NearUsedRepairBench {get;private set;}
        public Vector3 UsedRepairBenchWorld {get;private set;}
        public Vector3 UsedBuyDeskWorld {get;private set;}
        public Vector3 SpecialFurnitureWorld {get;private set;}
        public string SpecialFurnitureName {get;private set;}
        private PlacedFurniture _usedBuyDesk;
        private readonly List<Vector3> _usedSellerStands = new List<Vector3>();
        private readonly Dictionary<int, UsedSellerFigure> _usedSellers = new Dictionary<int, UsedSellerFigure>();
        private readonly List<int> _departedUsedSellers = new List<int>();
        private string _usedSellerShopId;

        private sealed class UsedSellerFigure
        {
            public GameObject Figure;
            public readonly NpcRoute Route = new NpcRoute();
            public bool Waiting;
        }

        private static Vector3 UsedDeskCenter(PlacedFurniture desk) => new Vector3((float)desk.X, 0, (float)desk.Z);

        private static Vector3 UsedDeskStand(PlacedFurniture desk, bool seller)
        {
            var front = Quaternion.Euler(0, 90f * desk.Rot, 0) * Vector3.back;
            float distance = (float)FurnitureCatalog.Get(desk.Id).Depth * .5f + .45f;
            return UsedDeskCenter(desk) + front * (seller ? distance : -distance);
        }

        private static void FaceUsedDesk(Transform person, PlacedFurniture desk)
        {
            var direction = UsedDeskCenter(desk) - person.localPosition;
            direction.y = 0;
            if (direction.sqrMagnitude > .01f) person.localRotation = Quaternion.LookRotation(direction);
        }

        private void RebuildUsedSellerStands()
        {
            _usedSellerStands.Clear();
            if (_usedBuyDesk == null) return;

            Vector3 front = UsedDeskStand(_usedBuyDesk, seller: true);
            Vector3 direction = (front - UsedDeskCenter(_usedBuyDesk)).normalized;
            var occupied = new List<Vector3>
            {
                UsedDeskStand(_usedBuyDesk, seller: false),
                new Vector3(_doorX, 0, .7f),
            };
            Vector3 preferred = front;
            for (int slot = 0; slot < GameSession.UsedSellerQueueLimit; slot++)
            {
                if (!TryFindIndoorStand(preferred, occupied, BodyRadius, out Vector3 stand)) break;
                _usedSellerStands.Add(stand);
                occupied.Add(stand);
                preferred = stand + direction * .95f;
                if (slot == 0 && _hasCounter)
                {
                    occupied.Add(QueueSpot(0) - Origin);
                    occupied.Add(QueueSpot(1) - Origin);
                }
            }
        }

        private UsedItem UpdateUsedSellerQueue(SpecialBusinessState state, float dt)
        {
            if (_usedSellerShopId != state.ShopId) ClearUsedSellerFigures();
            foreach (var actor in _usedSellers.Values) actor.Waiting = false;
            UsedItem atDesk = null;
            int slot = 0;
            foreach (var seller in state.Used)
            {
                if (!seller.WaitingForPurchase) continue;
                if (slot >= _usedSellerStands.Count) break;
                Vector3 stand = _root.TransformPoint(_usedSellerStands[slot]);
                if (!_usedSellers.TryGetValue(seller.Id, out var actor))
                {
                    var color = CrowdView.PersonClothing("used-seller-" + seller.SellerId);
                    var figure = Prims.Figure(_root, "SpecialCustomer_seller:" + seller.Id, color, new Color(.95f, .8f, .65f), .95f);
                    figure.transform.position = _usedSellerShopId != null ? _door : stand;
                    actor = new UsedSellerFigure { Figure = figure };
                    _usedSellers.Add(seller.Id, actor);
                }
                actor.Waiting = true;
                Transform person = actor.Figure.transform;
                if (MoveNpc(person, actor.Route, stand, dt * 3f, indoorGoal: true))
                    FaceUsedDesk(person, _usedBuyDesk);
                if (slot == 0 && (person.position - stand).sqrMagnitude < .1f)
                {
                    atDesk = seller;
                    _emotes.Add(new EmoteInfo { Pos = person.position + Vector3.up * 2.05f, Text = "等候收购",
                        Color = new Color(.12f, .13f, .16f), Size = 18, Bubble = true });
                }
                slot++;
            }
            _usedSellerShopId = state.ShopId;

            _departedUsedSellers.Clear();
            foreach (var entry in _usedSellers)
            {
                var actor = entry.Value;
                if (!actor.Waiting && MoveNpc(actor.Figure.transform, actor.Route, _door, dt * 3f, indoorGoal: false))
                {
                    Kill.It(actor.Figure);
                    _departedUsedSellers.Add(entry.Key);
                }
            }
            foreach (int id in _departedUsedSellers) _usedSellers.Remove(id);
            return atDesk;
        }

        private void ClearUsedSellerFigures()
        {
            foreach (var actor in _usedSellers.Values) Kill.It(actor.Figure);
            _usedSellers.Clear();
            _usedSellerShopId = null;
        }

        // 等位和打包共用柜台前的一个位置。落座时沿用同一个人。
        private NpcRoute _waitingRoute;
        private Vector3 _waitingStand;
        private readonly Dictionary<int, FigureMotion> _diningGuests = new Dictionary<int, FigureMotion>();
        private readonly Dictionary<string,GameObject> _specialGoods=new Dictionary<string,GameObject>();

        private void ClearSpecialBusinessVisuals()
        {
            foreach (var guest in _diningGuests.Values) Kill.It(guest.gameObject);
            _diningGuests.Clear();
            _waitingRoute = null;
            foreach (var model in _specialGoods.Values) Kill.It(model);
            _specialGoods.Clear();
        }

        public bool NearModelPaintBench { get; private set; }
        public Vector3 ModelPaintBenchWorld { get; private set; }
        public int NearbyDiningTable { get; private set; } = -1;
        private void UpdateSpecialBusinessVisuals(GameSession session, float dt)
        {
            var shop=session.CurrentShop;
            NearModelPaintBench = false;
            if (shop.RetailKind == "models")
            {
                var player = _owner.transform.localPosition;
                foreach (var bench in shop.Layout)
                {
                    if (bench.Id != FurnitureCatalog.ModelPaintBench) continue;
                    var bounds = RoomPlanner.Footprint(session.ShopRoom, FurnitureCatalog.Get(bench.Id), bench);
                    var edge = new Vector2(Mathf.Clamp(player.x, (float)bounds.MinX, (float)bounds.MaxX),
                        Mathf.Clamp(player.z, (float)bounds.MinZ, (float)bounds.MaxZ));
                    if (Vector2.Distance(edge, new Vector2(player.x, player.z)) >= 1.15f) continue;
                    NearModelPaintBench = true;
                    ModelPaintBenchWorld = _root.TransformPoint(UsedDeskCenter(bench) + Vector3.up * 1.35f);
                    break;
                }
            }
            NearSpecialFurniture=false;
            NearUsedBuyDesk=false;
            NearUsedRepairBench=false;
            NearbyDiningTable = -1;
            if (shop.RetailKind != "secondhand" || _usedBuyDesk == null) ClearUsedSellerFigures();
            if(!session.IsSpecialBusiness(shop)&&_diningGuests.Count==0&&_specialGoods.Count==0)return;
            if(session.IsSpecialBusiness(shop))
            {
                var owner=_owner.transform.localPosition;
                var nearest=shop.Layout.Where(p=>p.Id=="restaurant_stove"||p.Id=="restaurant_table"||p.Id.StartsWith("used_"))
                    .OrderBy(p=>Vector3.Distance(owner,new Vector3((float)p.X,0,(float)p.Z))).FirstOrDefault();
                if(nearest!=null)
                {
                    var position=new Vector3((float)nearest.X,0,(float)nearest.Z);
                    NearSpecialFurniture=Vector3.Distance(owner,position)<1.6f;
                    if (NearSpecialFurniture && nearest.Id == "restaurant_table")
                        NearbyDiningTable = shop.Layout.TakeWhile(p => p != nearest).Count(p => p.Id == "restaurant_table");
                    SpecialFurnitureWorld=_root.TransformPoint(position+Vector3.up);
                    SpecialFurnitureName=PCShopSell.Core.Home.FurnitureCatalog.Get(nearest.Id).Name;
                }
            }
            var seatedGuests = new HashSet<int>();
            var goods=new HashSet<string>();
            FigureMotion DiningGuest(DiningOrder order)
            {
                seatedGuests.Add(order.Id);
                if (!_diningGuests.TryGetValue(order.Id, out var guest))
                {
                    var figure = Prims.Figure(_root, "SpecialCustomer_dining:" + order.Id,
                        new Color(.36f, .62f, .72f), new Color(.95f, .8f, .65f), .95f);
                    guest = figure.GetComponent<FigureMotion>();
                    _diningGuests.Add(order.Id, guest);
                }
                return guest;
            }
            void WaitAtCounter(DiningOrder order)
            {
                bool arrived = !_diningGuests.ContainsKey(order.Id);
                var guest = DiningGuest(order);
                if (arrived || _waitingRoute == null || _waitingRoute.LayoutVersion != _decor.Version)
                {
                    _waitingRoute = new NpcRoute();
                    Vector3 front = _hasCounter ? QueueSpot(0) - Origin : new Vector3(_doorX - 1f, 0, 1.2f);
                    var keepFree = new List<Vector3> { new Vector3(_doorX, 0, .7f), _owner.transform.localPosition };
                    if (!TryFindIndoorStand(front, keepFree, BodyRadius, out _waitingStand)) _waitingStand = front;
                    guest.transform.position = order.Arrived < session.Clock.Now.TotalMinutes ? _root.TransformPoint(_waitingStand) : _door;
                }
                if (!MoveNpc(guest.transform, _waitingRoute, _root.TransformPoint(_waitingStand), dt * 3f, indoorGoal: true)) return;
                guest.transform.localRotation = _hasCounter ? Quaternion.LookRotation(QueueFacing(0)) : Quaternion.identity;
                _emotes.Add(new EmoteInfo { Pos = guest.transform.position + Vector3.up * 2.05f,
                    Text = order.Takeaway ? "等打包" : "等位", Color = new Color(.12f, .13f, .16f), Size = 18, Bubble = true });
            }
            void SeatGuest(DiningOrder order, Vector3 tableCenter, Quaternion facing)
            {
                var guest = DiningGuest(order);
                guest.LocomotionEnabled = false;
                guest.transform.localPosition = tableCenter + facing * FurnitureVisuals.DiningSeatPosition;
                guest.transform.localRotation = facing;
                Vector3? food = order.Stage == DiningStage.Eating
                    ? FurnitureVisuals.DiningMealPosition - FurnitureVisuals.DiningSeatPosition : (Vector3?)null;
                guest.SetDiningSeatPose(FurnitureVisuals.DiningSeatHeight, food, order.Id);
            }
            void Good(string key,Vector3 target,Color color, bool platedMeal = false)
            {
                goods.Add(key);
                if(!_specialGoods.TryGetValue(key,out var model))
                {
                    model = platedMeal
                        ? Prims.Shape(PrimitiveType.Sphere, _root, "SpecialGoods_" + key, target, new Vector3(.21f, .062f, .21f), Mats.Lit(color))
                        : Prims.Box(_root, "SpecialGoods_" + key, target, new Vector3(.18f, .12f, .18f), Mats.Lit(color));
                    _specialGoods[key] = model;
                }
                model.SetActive(true);model.transform.localPosition=target;
                var renderer=model.GetComponent<Renderer>();if(renderer!=null)renderer.sharedMaterial=Mats.Lit(color);
            }
            Vector3 OnStove(PlacedFurniture stove, Vector3 local) =>
                new Vector3((float)stove.X, 0, (float)stove.Z) + Quaternion.Euler(0, 90f * stove.Rot, 0) * local;
            void ShowUsed(string key, UsedItem item, PlacedFurniture surface, Vector3 offset)
            {
                goods.Add(key);
                var facing=Quaternion.Euler(0,90f*surface.Rot,0);
                var at=UsedDeskCenter(surface)+facing*offset;
                if(!_specialGoods.TryGetValue(key,out var model))
                {
                    string id=ResaleModel(GameSession.UsedItemPortrait(item),item.Product);
                    var slot=SceneProductArt.Slot(_root,at,new Vector3(.35f,.23f,.22f),id);
                    model=slot.gameObject;
                    model.name="SpecialGoods_"+key;
                    _specialGoods.Add(key,model);
                }
                model.transform.localPosition=at;
                model.transform.localRotation=facing;
            }
            if(session.IsSpecialBusiness(shop))
            {
                var state=session.SpecialBusiness(shop.Place.Id);
                if(shop.RetailKind=="restaurant")
                {
                    if (dt > 0) UpdateRestaurantSounds(state);
                    var waiting = state.Orders.FirstOrDefault(o => o.Takeaway || o.WaitingForSeat);
                    if (waiting != null) WaitAtCounter(waiting);
                    else _waitingRoute = null;
                    var tables=shop.Layout.Where(p=>p.Id=="restaurant_table").ToArray();
                    foreach (var order in state.Orders)
                    {
                        if (order.IsFishOrder || order.TableCleared || order.Table < 0 || order.Table >= tables.Length) continue;
                        var table = tables[order.Table];
                        var position = new Vector3((float)table.X, 0, (float)table.Z);
                        var facing = Quaternion.Euler(0, 90f * table.Rot, 0);
                        if (order.Stage != DiningStage.Completed && order.Stage != DiningStage.Left)
                            SeatGuest(order, position, facing);
                        if (order.Stage is DiningStage.Eating or DiningStage.Checkout or DiningStage.Completed
                            || (order.Stage == DiningStage.Left && order.EatUntil > 0))
                            Good("meal:" + order.Id, position + facing * FurnitureVisuals.DiningMealPosition,
                                new Color(.9f, .7f, .25f), platedMeal: true);
                    }
                    var stoves=shop.Layout.Where(p=>p.Id=="restaurant_stove").ToArray();
                    if (stoves.Length > 0)
                    {
                        var readyStoves = state.Orders
                            .Where(o => o.Stage == DiningStage.Ready && !state.Workers.Any(w => w.OrderId == o.Id && w.Carrying))
                            .Select(o => o.Stove >= 0 && o.Stove < stoves.Length ? o.Stove : 0)
                            .Distinct();
                        foreach (int index in readyStoves)
                        {
                            var stove = stoves[index];
                            Good("ready-stove:" + index, OnStove(stove, new Vector3(.30f,.95f,-.17f)), new Color(.9f,.7f,.25f), platedMeal: true);
                        }
                    }
                    foreach(var order in state.Orders.Where(o=>o.Stage==DiningStage.Cooking||o.Stage==DiningStage.Burnt))
                    {
                        if(order.Stove<0||order.Stove>=stoves.Length)continue;
                        var stove=stoves[order.Stove];
                        Color color=order.Stage==DiningStage.Burnt?Color.black:session.Clock.Now.TotalMinutes>=order.ReadyAt?new Color(.3f,.8f,.25f):new Color(.95f,.6f,.2f);
                        Good("fire:"+order.Id,OnStove(stove, new Vector3(-.37f,1.005f,-.04f)),color, platedMeal: true);
                        if(dt>0)
                        {
                            var pan=_root.TransformPoint(OnStove(stove, new Vector3(-.37f,1.12f,-.04f)));
                            if(order.Stage==DiningStage.Burnt)AmbientFx.Smoke(pan,10f);
                            else AmbientFx.Steam(pan,session.Clock.Now.TotalMinutes>=order.ReadyAt?3f:7f);
                        }
                    }
                }
                else
                {
                    var desk = _usedBuyDesk;
                    if(desk!=null)
                    {
                        var bounds = RoomPlanner.Footprint(session.ShopRoom,FurnitureCatalog.Get(desk.Id),desk);
                        Vector3 player = _owner.transform.localPosition;
                        var edge = new Vector2(Mathf.Clamp(player.x,(float)bounds.MinX,(float)bounds.MaxX),
                            Mathf.Clamp(player.z,(float)bounds.MinZ,(float)bounds.MaxZ));
                        NearUsedBuyDesk = Vector2.Distance(edge,new Vector2(player.x,player.z))<1.15f;
                        var center = UsedDeskCenter(desk);
                        UsedBuyDeskWorld = _root.TransformPoint(center + Vector3.up * 1.35f);
                        var seller = UpdateUsedSellerQueue(state, dt);
                        if (seller != null)
                            ShowUsed("offer:"+seller.Id,seller,desk,new Vector3(-.07f,.814f,-.04f));
                    }
                    var repairBenches=shop.Layout.Where(p=>p.Id=="used_repairbench").ToArray();
                    var repairs=state.Used.Where(i=>i.Owned&&!i.Sold&&i.RepairWorkRemaining>0).ToArray();
                    for(int index=0;index<repairBenches.Length;index++)
                    {
                        var bench=repairBenches[index];
                        var bounds=RoomPlanner.Footprint(session.ShopRoom,FurnitureCatalog.Get(bench.Id),bench);
                        var player=_owner.transform.localPosition;
                        var edge=new Vector2(Mathf.Clamp(player.x,(float)bounds.MinX,(float)bounds.MaxX),Mathf.Clamp(player.z,(float)bounds.MinZ,(float)bounds.MaxZ));
                        if(Vector2.Distance(edge,new Vector2(player.x,player.z))<1.15f)
                        {NearUsedRepairBench=true;UsedRepairBenchWorld=_root.TransformPoint(UsedDeskCenter(bench)+Vector3.up*1.35f);}
                        if(index<repairs.Length)ShowUsed("repair:"+repairs[index].Id,repairs[index],bench,new Vector3(-.12f,.804f,-.04f));
                    }
                    var displays=shop.Layout.Where(p=>p.Id=="used_display").ToArray();int slot=0;
                    foreach(var item in state.Used.Where(i=>i.Owned&&!i.Listed&&!i.Sold&&i.RepairWorkRemaining<=0))
                    {
                        if(slot/4>=displays.Length)break;var display=displays[slot/4];int offset=slot++%4;
                        ShowUsed("used:"+item.Id,item,display,new Vector3(offset%2==0?-.22f:.22f,.863f,offset<2?-.14f:.14f));
                    }
                }
            }
            foreach (int id in _diningGuests.Keys.Where(id => !seatedGuests.Contains(id)).ToArray())
            {
                Kill.It(_diningGuests[id].gameObject);
                _diningGuests.Remove(id);
            }
            foreach(var key in _specialGoods.Keys.Where(k=>!goods.Contains(k)).ToArray()){if(Application.isPlaying)Object.Destroy(_specialGoods[key]);else Object.DestroyImmediate(_specialGoods[key]);_specialGoods.Remove(key);}
        }
    }
}
