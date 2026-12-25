using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private static KeyValuePair<string, int>[] SaveRetailCounts(PCShopSell.Core.Shop.ShopSimulation shop) =>
            shop.Stock.GoodsLines().ToArray();
        private static GoodsLot[] SaveRetailLots(PCShopSell.Core.Shop.ShopSimulation shop) =>
            shop.Stock.GoodsLots.Select(l => l.Copy()).ToArray();
        public string PendingRetailKind { get; private set; } = RetailShopTypes.Default;
        public string RetailKind => _focus.RetailKind;
        public string RetailTypeBlocker(string kind) => WorkshopContent.IsCustom(kind)
            ? Workshop.Shop(kind) != null && Workshop.Usable(kind) ? null : "请启用对应的工坊作品"
            : RetailShopTypes.All.Contains(kind) ? null : "请选择店铺类型";
        public bool SignRetailLease(string placeId, bool newShop, string kind)
        {
            if(City.HasPlace(placeId)&&IsDedicatedVenue(City.GetPlace(placeId)))return SignLease(placeId,newShop);
            string why = RetailTypeBlocker(kind);
            if (why != null) return Fail(why);
            if (HasShop && !newShop && kind != RetailKind) return Fail("搬店会保留原来的经营类型。");
            return SignLease(placeId, newShop, kind);
        }
        public bool SetRetailKind(string kind) => SetShopMainCategory(kind);
        public bool SetShopMainCategory(string kind)
        {
            if(IsDedicatedVenue(PlayerShopPlace))return Fail("专用场馆只能延续原有服务，不能改为零售店。");
            if(!InPlayerShop || !RetailShopTypes.All.Contains(kind))return Fail("请在自己的店里选择主售品类。");
            if(kind!=PetShopCatalog.ShopKind && PetsStaying(_focus))return Fail("还有宠物在店代养，请先交接结算再转型。");
            if (kind != RetailKind && _cityReferrals.Any(offer => offer.ShopId == PlayerShopPlace.Id && offer.ContractId != null && !offer.Settled))
                return Fail("这家店还有已接下的转介绍订单，请先交付再转型。");
            if (kind != RetailKind && ModelCommissionsBusy(_focus)) return Fail("还有客带模型在店，请先交付或归还再转型。");
            Flags.Add("shop:main-category:"+_focus.Place.Id);
            if(IsSpecialBusiness(_focus)&&SpecialBusinessBusy(_focus))return Fail("请先完成或清理餐馆订单、二手库存及卖家，再转型。");
            if((kind=="restaurant"||kind=="secondhand"||kind==PetShopCatalog.ShopKind)&&(PlayerShop.Orders.Count>0||PlayerShop.Queue.Count>0))return Fail("请先完成装机订单和排队结账，再转型。");
            if (kind != RetailKind && _modelCommissions.TryGetValue(_focus.Place.Id, out var commissionBook))
                commissionBook.Orders.RemoveAll(order => order.Stage == ModelCommissionStage.Offered);
            _focus.RetailKind=kind;PlayerShop.RetailKind=kind;
            _focus.WorkshopKind = null;
            NormalizeRestaurantIngredientStorage(_focus);
            MoveIncompatibleWorkshopStaffToStandby(_focus, notify: true);
            if(kind!=PetShopCatalog.ShopKind)_petBoarding.Remove(_focus.Place.Id);
            PlayerShop.TradingEnabled=kind!="restaurant";
            if(IsSpecialBusiness(_focus))PlayerShop.ClearCustomers();
            UpdateShopFit();
            RefreshCityCompetitionDay(Clock.Today.TotalDays);
            Say("本店主售已改为"+RetailShopTypes.Name(kind)+"，顾客将按此品类进店选购。");return true;
        }
        private void MigrateStoreMainCategories()
        {
            foreach(var shop in _shops.Where(s=>s.Rented))
            {
                if(IsDedicatedVenue(shop.Place))continue;
                if(Flags.Contains("shop:main-category:"+shop.Place.Id)) {shop.Sim.RetailKind=shop.RetailKind;continue;}
                if(shop.RetailKind!="computer"){shop.Sim.RetailKind=shop.RetailKind;continue;}
                var kinds=shop.Layout.Where(p=>FurnitureCatalog.Get(p.Id)?.Fixture==FixtureKind.Shelf)
                    .Select(p=>ShelfKinds.Get(p.Item)).Where(k=>k!=null).ToArray();
                if(kinds.Length==0 || kinds.Any(k=>k.IsParts))continue;
                var candidates=RetailShopTypes.All.Where(type=>type!="computer" && kinds.All(k=>k.GiftIds.All(id=>RetailShopTypes.Sells(type,id)))).ToArray();
                if(candidates.Length!=1)continue;
                string inferred=candidates[0];
                if(shop.Sim.Stock.GoodsLines().Where(line=>RetailShopTypes.Sells(inferred,line.Key)).Sum(line=>line.Value)<=0)continue;
                shop.Sim.ClearCustomers();shop.RetailKind=inferred;shop.Sim.RetailKind=inferred;
                Flags.Add("shop:main-category:"+shop.Place.Id);
            }
            foreach (var competition in _cityCompetitions.Where(e => !e.Ended && !CompetitionMatchesShop(e)))
            {
                competition.Cancelled = competition.Scheduled;
                competition.Ended = true;
            }
            ApplyCityRetailDemand();
        }
        private int RetailCount(Backpack bag, GiftDef def) => def == null ? 0 : def.IngredientId != null ? bag.Food.Ingredient.Where(b => b.Id == def.IngredientId).Sum(b => b.Count)
            : def.MealId != null ? bag.Food.Packed.Where(b => b.Id == def.Id).Sum(b => b.Count)
            : def.Id == "produce:rice" ? (int)Math.Floor(bag.Food.RiceKg / 0.5 + 1e-9) : bag.GiftCount(def.Id);
        private void AddRetailToBag(Backpack bag, GiftDef def, int count, int expiry, bool chilled = false, bool marketFish = true)
        {
            if (def.Id == "produce:rice") { bag.Food.RiceKg += count * 0.5; return; }
            if (!RetailProducts.IsFood(def)) { bag.AddGift(def.Id, count); return; }
            var meal = FastFoodCatalog.Packed(def.Id);
            var batch = new FoodBatch { Id = def.IngredientId ?? def.Id, Name = def.Name, Count = count,
                ExpireDay = def.IngredientId != null ? FoodBatch.NoExpiry : expiry >= 0 ? expiry : Clock.Today.TotalDays + def.ShelfDays,
                Hunger = meal?.Hunger ?? 0, Chilled = chilled, ChilledDays = chilled ? 7 : 0,
                MarketFish = marketFish && FishingCatalog.Get(def.IngredientId) != null };
            (def.IngredientId != null ? bag.Food.Ingredient : bag.Food.Packed).Add(batch);
        }
        private FoodBatch TakeRetailFromBag(Backpack bag, GiftDef def)
        {
            if (def.IngredientId != null) return Pantry.TakeBowl(bag.Food.Ingredient, def.IngredientId);
            if (def.MealId != null) return Pantry.TakeBowl(bag.Food.Packed, def.Id);
            if (def.Id == "produce:rice")
            {
                if (bag.Food.RiceKg < .5 - 1e-9) return null;
                bag.Food.RiceKg = Math.Max(0, bag.Food.RiceKg - .5);
            }
            else if (!bag.TakeGift(def.Id)) return null;
            return new FoodBatch { Id = def.Id, Count = 1, ExpireDay = -1 };
        }
        public bool HasRetailWholesale(Place source) => source != null && source.Kind == PlaceKind.Shop && !IsMyShop(source)
            && !IsVacant(source) && VentureAt(source.Id) == null && Gifts.All.Any(g => CityRetailGoodsAvailable(source, g));
        public bool BuyRetailWholesale(string sourceId, string id, int count, bool toBag, string shopId)
        {
            if (!Workshop.Usable(id)) return Fail("请先启用商品所属的工坊作品。");
            if (IsGameOver || IsWorking || !City.HasPlace(sourceId)) return false;
            var source = City.GetPlace(sourceId); var def = Gifts.Get(id);
            if (CurrentPlace != source || !HasRetailWholesale(source) || !IsPlaceOpen(source) || !IsRetailWholesaleProduct(source, def) || count < 1 || count > 100)
                return Fail("请到对应货源营业时采购，单项数量为 1–100。");
            if (!_retailCartBatch && count < CitySupplierMinimum(source.Id,id)) return Fail(def.Name+" · "+WholesaleMinimumText(source.Id,id)+"。");
            if (count > CitySupplierRemaining(source.Id, id)) return Fail(def.Name + " · " + WholesaleRemainingText(source.Id, id) + "。");
            Money cost = CityRetailWholesalePrice(source, def) * count;
            int expiry = def.ShelfDays > 0 ? Clock.Today.TotalDays + def.ShelfDays : -1;
            if (toBag)
            {
                if (!CanCarry(def.WeightKg * count)) return false;
                // 自提和货车用同一收货店。个人采买或品类不符时，不把开销记在默认电脑店。
                var store = shopId == null ? null : ShopAt(shopId);
                bool forShop = store?.Rented == true && CompanyOfShop(store) == null && PlayerManagesShop(store)
                    && store.RetailKind != "computer" && (RestaurantIngredientsOnly(store)
                        ? IsRawIngredientProduct(id) || RetailProducts.IsDrink(id)
                        : RetailShopTypes.Sells(store.RetailKind, id));
                if (!Ledger.TryDebit(Clock.Today, "进货", cost, source.Name + "批发 " + def.Name + "×" + count,
                    LedgerAttribution.ForShop(forShop ? shopId : null, transactionKind: "采购").Product(id, count, cost.Cents / count))) return Fail("现金不足。");
                AddRetailToBag(Backpack, def, count, expiry); ApplyCargoLimit();
                RecordCitySupplierPurchase(source.Id, id, count);
                CompetitionPurchaseFamiliarity(source);
                Say(def.Name + "×" + count + "已放入背包。"); return true;
            }
            var dest = ShopAt(shopId);
            if (dest == null && !_retailCartBatch && (source.Business != FarmBusiness || shopId != null))
                return Fail("请选择收货店铺。");
            double free = double.PositiveInfinity;
            if(dest!=null)WithShop(dest, () => free = Math.Max(0, PlayerShop.Stock.FreeSpace - IncomingShopSpace));
            if (Stock.GoodsSpace(id, count) > free + 1e-9) return Fail("收货店的仓储空间不足，请减少数量。");
            bool sent = Ship(dest, "进货", cost, source.Name + "批发 " + def.Name + "×" + count,
                new CourierItem { Kind = CourierItemKind.Goods, Id = id, Count = count, ExpireDay = expiry }, "买了");
            if (sent)
            {
                RecordCitySupplierPurchase(source.Id, id, count);
                CompetitionPurchaseFamiliarity(source);
            }
            return sent;
        }
        public string GoodsExpiryText(string id)
        {
            int expiry = PlayerShop.Stock.GoodsExpiry(id);
            if (expiry < 0) return "无期限";
            long minutes = Math.Max(0, FoodBatch.ExpiryMinute(expiry) - Clock.Now.TotalMinutes);
            return new GameDate(expiry) + $"（还剩 {minutes / 1440} 天 {minutes % 1440 / 60} 小时）";
        }
        private void SpoilRetailGoods(int today)
        {
            foreach (var shop in _shops)
            {
                var lost = shop.Sim.Stock.SpoilGoods(today);
                if (lost.Count > 0) Say(ShopTitle(shop) + "清理过期商品：" + string.Join("、", lost));
            }
        }
    }
}
