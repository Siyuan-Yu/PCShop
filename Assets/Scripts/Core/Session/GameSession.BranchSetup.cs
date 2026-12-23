using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.World;
using PCShopSell.Core.Shop;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        public sealed class BranchSetup
        {
            public OwnedShop Target, Source;
            public readonly List<PlacedFurniture> Layout = new();
            public Money Due;
            public string Error;
            public int ToBuy;
            public bool Copy;
        }

        private bool EmptyBranch(OwnedShop shop) => shop?.Rented == true && shop != MainShop && !IsGameOver
            && !IsDedicatedVenue(shop.Place) && string.IsNullOrEmpty(shop.WorkshopKind)
            && PendingShopKindPlaceId == null && PlayerManagesShop(shop) && CompanyOfShop(shop) == null
            && !shop.Layout.Any(p => FurnitureCatalog.Get(p.Id)?.IsFixture == true);

        public bool CanPrepareBranch => InPlayerShop && MyShopCount > 1 && EmptyBranch(CurrentShop)
            && !ShopFitted && !_layoutHistoryActive;

        public bool PreparingBranch(OwnedShop shop) => EmptyBranch(shop) && shop.Sim.NotFitted;

        private IEnumerable<OwnedShop> SisterStores() => MyShops.Where(s => s != CurrentShop && s.RetailKind == RetailKind
            && string.IsNullOrEmpty(s.WorkshopKind) && !IsDedicatedVenue(s.Place) && PlayerManagesShop(s)
            && CompanyOfShop(s) == null && !s.Sim.NotFitted);

        // Always quote against a scratch layout. Opening and cancelling the dialog cannot renovate, move or spend anything.
        public BranchSetup QuoteBranch(string sourceId = null)
        {
            var q = new BranchSetup { Target = CurrentShop };
            if (!CanPrepareBranch) { q.Error = "只可筹备还没摆放经营设施的自营分店。"; return q; }
            if (LifeQuietBlock(PlayerShopPlace.Id)) { q.Error = "请在 07:00–22:00 施工。"; return q; }
            var from = SisterStores().FirstOrDefault(s => s.Place.Id == sourceId);
            if (sourceId != null && from == null) { q.Error = "原店已经发生变化，请重新选择。"; return q; }
            q.Source = from;
            var placed = _shopLayout.Select(x => x.Clone()).ToList();
            var room = ShopRoom;
            var standard = OpeningFurniture(RetailKind).ToList();
            if (RetailKind == "computer") { standard.Add(FurnitureCatalog.Shelf); standard.Add(FurnitureCatalog.ShopBench); }
            if (RetailKind is "clothing" or "models") { standard.Add(FurnitureCatalog.Shelf); standard.Add(FurnitureCatalog.ShopDisplay); }
            var kinds = RetailKind == "computer" ? FurnitureCatalog.ShelfCategories.Select(c => ShelfKinds.ForCategory(c).Id).ToArray()
                : RetailKind == "secondhand" ? new[] { "secondhand" }
                : ShelfKinds.GoodsKinds.Where(k => k.GiftIds.Any(id => RetailShopTypes.Sells(RetailKind,id))).Select(k => k.Id).ToArray();
            int shelf = 0, tables = 0;
            var templates = from == null ? standard.Select(id => new PlacedFurniture { Id = id })
                : from.Layout.Where(p => FurnitureCatalog.Purchasable(true).Any(d => d.Id == p.Id)
                    && p.Id != FurnitureCatalog.ShopBox && p.Id != FurnitureCatalog.AirConditioner && !PetShopCatalog.IsToyFixture(p.Id));
            foreach (var piece in templates)
            {
                var item = piece.Clone();
                item.ClimateId = null;
                if (PetShopCatalog.HouseCapacity(item.Id) > 0) item.Id = PetShopCatalog.SmallHouse;
                var def = FurnitureCatalog.Get(item.Id);
                if (def == null || item.Id == HomeWorkbenchId || def.Honor) continue;
                if (item.Id == "restaurant_table" && ++tables > RestaurantTableLimit(PlayerShop.Size)) continue;
                if (def.Fixture == FixtureKind.Shelf)
                {
                    if (shelf >= ShopShelfLimit) continue;
                    if (kinds.Length > 0 && string.IsNullOrEmpty(item.Item)) item.Item = kinds[shelf % kinds.Length];
                    shelf++;
                }
                if (def.Fixture == FixtureKind.Display && from == null && kinds.Length > 0) item.Item = kinds[0];
                bool Fits(PlacedFurniture p) => RoomPlanner.Check(room, placed, def, p, -1, null) == null;
                if (from == null || !Fits(item))
                {
                    PlacedFurniture fit = null;
                    // Fill the back wall and sides first. Leave the door and the central aisle open.
                    for (int turn = 0; turn < 4 && fit == null; turn++)
                    for (double z = room.Depth; z >= 0 && fit == null; z -= .4)
                    for (double x = 0; x <= room.Width; x += .4)
                    {
                        var trial = RoomPlanner.Snap(room, def, x, z, (item.Rot + turn) % 4);
                        if (!Fits(trial)) continue;
                        fit = trial;
                        break;
                    }
                    if (fit == null) { q.Error = $"{def.Name}放不下，请选择基础方案或手动摆放。"; return q; }
                    item.X = fit.X; item.Z = fit.Z; item.Rot = fit.Rot;
                }
                placed.Add(item);
                q.Layout.Add(item);
            }
            if (OpeningFurniture(RetailKind).Any(id => !placed.Any(p => MatchesOpeningFurniture(id, FurnitureCatalog.Get(p.Id)))))
                q.Error = "这套布局缺少开业设施，请选基础方案。";
            foreach (var group in q.Layout.GroupBy(x => x.Id))
            {
                int buy = Math.Max(0, group.Count() - FurnitureToPlace(true, group.Key));
                q.ToBuy += buy;
                q.Due += FurnitureCatalog.Get(group.Key).Price * buy;
            }
            q.Copy = from != null;
            return q;
        }

        public IEnumerable<OwnedShop> BranchTemplates() => SisterStores();
        public bool PrepareBranch(BranchSetup previous)
        {
            if (previous == null || previous.Target != CurrentShop || previous.Error != null) return false;
            var q = QuoteBranch(previous.Source?.Place.Id);
            if (q.Error != null) return Fail(q.Error);
            if (q.Due != previous.Due || q.Source != previous.Source || !q.Layout.Select(x => (x.Id,x.X,x.Z,x.Item,x.Rot,x.DisplayLimit))
                .SequenceEqual(previous.Layout.Select(x => (x.Id,x.X,x.Z,x.Item,x.Rot,x.DisplayLimit)))) return Fail("布局或费用变化，请重新确认。");
            if (q.Due.IsPositive && !Ledger.TryDebit(Clock.Today, "家具", q.Due, ShopTitle(CurrentShop) + " · 筹备",
                LedgerAttribution.ForShop(CurrentShop.Place.Id))) return Fail("资金不足，尚未施工。");
            BeginRenovation();
            foreach (var p in q.Layout)
            {
                ConsumePlacementFurniture(true, p.Id);
                _shopLayout.Add(p);
            }
            if (q.Source != null)
            {
                var source = q.Source.Sim;
                PlayerShop.SetHours(source.OpenMinute, source.CloseMinute);
                PlayerShop.Markup = source.Markup;
                PlayerShop.RestorePartMarkups(source.PartMarkups);
                foreach (var price in source.FixedSalePrices) PlayerShop.RestoreFixedSalePrice(price.Key, price.Value);
            }
            TrackTempClocks();
            RecordLifeNoise(PlayerShopPlace.Id);
            ApplyUpgrades();
            RefreshQuestProgress();
            Say($"{ShopTitle(CurrentShop)}已布置好，明天可营业。库存和员工可从原店调配。");
            return true;
        }

        // Stock committed to builds, pending customer orders and minimum safety stock stays in the source shop.
        public sealed class BranchShipment
        {
            public OwnedShop From, To;
            public readonly List<CourierItem> Items = new();
            public int Minutes;
            public Money Fee;
        }
        public IEnumerable<BranchShipment> BranchSupplies()
        {
            if (!InPlayerShop || IsGameOver || MyShopCount < 2 || !PlayerManagesShop(CurrentShop) || CompanyOfShop(CurrentShop) != null
                || IsDedicatedVenue(CurrentShop.Place) || IsSpecialBusiness(CurrentShop) || _layoutHistoryActive) yield break;
            var shop = CurrentShop;
            var shelves = OpeningStockShelves(shop);
            if (shelves.Length == 0) yield break;

            foreach (var from in SisterStores())
            {
                var stock = from.Sim.Stock;
                double room = shop.Sim.Stock.FreeSpace - IncomingShopSpace;
                var path = Pathfinder.FindPath(City.Map,from.Place.NodeId,shop.Place.NodeId);
                if (!path.Found) continue;
                var (fee, minutes) = CourierQuoteForDistance(path.Distance);
                var load = new BranchShipment { From = from, To = shop, Fee = fee, Minutes = minutes };
                double kg = CourierCapacityKg;
                foreach (var id in stock.Lines().Select(x => x.Part.Id).Concat(stock.GoodsLines().Select(x => x.Key)))
                {
                    var part = PartCatalog.Exists(id) ? PartCatalog.Get(id) : null;
                    if (part == null && (Gifts.Get(id) == null || Gifts.Get(id).ShelfDays > 0 || stock.GoodsExpiry(id) >= 0)) continue;
                    if (!shelves.Any(k => part == null ? k.GiftIds.Contains(id) : k.Category == part.Category)) continue;
                    var kind = part == null ? PurchaseGoodsKind.Gift : PurchaseGoodsKind.Part;
                    var there = ProcurementCoverageFor(from.Place.Id, kind, id);
                    var here = ProcurementCoverageFor(shop.Place.Id, kind, id);
                    int pledged = _cityReferrals.Where(o => o.ShopId == from.Place.Id && (o.ProductId == id || o.PairProductId == id) && !o.Settled && o.ContractId != null).Sum(o => o.Count)
                        + _eventReferrals.Where(v => v.ShopId == from.Place.Id && v.Product?.Id == id).Sum(v => Math.Max(0,v.Remaining - v.Reserved));
                    int spare = there.FreeStock - Math.Max(1, there.Lower) - pledged;
                    int quantity = Math.Min(spare, Math.Max(2, here.Target) + here.ContractMissing - here.Effective);
                    var item = new CourierItem { Id = id, Count = 1, ExpireDay = -1,
                        Kind = part == null ? CourierItemKind.Goods : CourierItemKind.Part };
                    double unit = CourierItemKg(item);
                    double Space(int n) => part == null ? Stock.GoodsSpace(id,n) : Stock.SpaceOf(part,n);
                    while (quantity > 0 && (Space(quantity) > room || unit * quantity > kg)) quantity--;
                    if (quantity <= 0) continue;
                    room -= Space(quantity);
                    kg -= unit * quantity;
                    item.Count = quantity;
                    load.Items.Add(item);
                }
                if (load.Items.Count > 0) yield return load;
            }
        }

        public bool SendBranchShipment(BranchShipment draft)
        {
            if (draft == null) return false;
            var q = BranchSupplies().FirstOrDefault(x => x.From == draft.From && x.To == draft.To && x.Fee == draft.Fee
                && x.Items.Select(i => (i.Id,i.Count)).SequenceEqual(draft.Items.Select(i => (i.Id,i.Count))));
            if (q == null) return Fail("库存或预留发生变化，请重新核对。");
            if (!Ledger.TryDebit(Clock.Today,"运费",q.Fee,"调货 · " + ShopTitle(q.From),LedgerAttribution.ForShop(q.To.Place.Id)))
                return Fail("余额不足以支付运费。");
            long now = Clock.Now.TotalMinutes;
            var run = new CourierRun { FromId = q.From.Place.Id, FromName = ShopTitle(q.From), ToShop = true, ShopId = q.To.Place.Id,
                DispatchMinute = now, EstimatedArrivalMinute = now + q.Minutes, DueMinute = now + q.Minutes };
            foreach (var item in q.Items)
            {
                var stock = q.From.Sim.Stock;
                if (item.Kind == CourierItemKind.Part ? stock.TryRemove(PartCatalog.Get(item.Id),item.Count)
                    : stock.TryRemoveGoods(item.Id,item.Count)) run.Items.Add(item);
            }
            _couriers.Add(run);
            Say($"{run.FromName}已发车，{run.Items.Sum(i => i.Count)} 件货预计 {q.Minutes} 分钟后送到。");
            return true;
        }
    }
}
