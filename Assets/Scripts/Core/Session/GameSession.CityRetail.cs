using System;
using System.Linq;
using System.Collections.Generic;
using PCShopSell.Core.Home;
using PCShopSell.Core.Common;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Finance;
using PCShopSell.Core.World;
using PCShopSell.Core.Time;

namespace PCShopSell.Core.Session
{
    public sealed partial class GameSession
    {
        private readonly List<CityCompetition> _cityCompetitions = new List<CityCompetition>();
        private readonly Dictionary<string, int> _citySupplierPurchases = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _cityExpoModels = new Dictionary<string, int>();
        private readonly HashSet<(string shop, string kind, string product)> _matchedPromotions = new HashSet<(string, string, string)>();
        private int _cityRetailTickDay = -1;
        public IReadOnlyList<CityCompetition> CityCompetitions => _cityCompetitions;
        private bool IsCompetingRetailShop(OwnedShop shop,bool requireOpen=true)=>shop!=null && shop.Rented
            && RetailShopTypes.All.Contains(shop.RetailKind) && !IsSpecialBusiness(shop) && !(shop.Place.Business??"").StartsWith("venue_",StringComparison.Ordinal)
            && (!requireOpen || shop.Sim.IsOpen);
        internal CityCompetition EventPromotion(int? district = null) => ActiveCityCompetition("promotion")
            .FirstOrDefault(e => !e.Scheduled && e.RivalPlaceId != null && e.ProductId != null && e.Response == null
                && PromotionRivalStillTrading(e) && ShopAt(e.ShopId) is OwnedShop shop && shop.Sim.IsOpen
                && (!district.HasValue || LocalEventPlace(shop.Place, district.Value)));

        private bool PromotionRivalStillTrading(CityCompetition promotion)
        {
            if (!City.HasPlace(promotion.RivalPlaceId)) return false;
            var place = City.GetPlace(promotion.RivalPlaceId);
            if (promotion.Kind == "opening")
                return !IsMyShop(place) && !IsPendingShop(place) && VentureAt(place.Id) == null && PropertyAt(place.Id) == null
                    && (promotion.StartApplied ? _competitionOpenings.Contains(place.Id) : IsVacant(place));
            return !IsVacant(place) && ShopAt(place) == null && VentureAt(place.Id) == null && !IsPlayerPropertyOccupied(place.Id);
        }

        private Place LocalPromotionRival(OwnedShop shop) => City.Places.Where(place => place.Id != shop.Place.Id
            && place.Kind == PlaceKind.Shop && !IsVacant(place) && ShopAt(place) == null && VentureAt(place.Id) == null && !IsPlayerPropertyOccupied(place.Id)
            && DistanceCity(StandOf(shop.Place), StandOf(place)) <= ShopCompetitionRadiusWorld
            && (shop.RetailKind == "computer" && place.Business == "电脑"
                || shop.RetailKind == "clothing" && place.Business == "服装" && place.Id != "clothing_wholesale"
                || shop.RetailKind == "models" && (place.Business == "模型手办" || place.Business == "潮玩模型")
                || shop.RetailKind == PetShopCatalog.ShopKind && place.Business == "宠物用品"
                || _competitionOpenings.Contains(place.Id) && _cityCompetitions.Any(e => e.Kind == "opening" && e.StartApplied
                    && e.RivalPlaceId == place.Id && e.RetailKind == shop.RetailKind)))
            .OrderBy(place => DistanceCity(StandOf(shop.Place), StandOf(place))).FirstOrDefault();

        private double EventPriceFactor(OwnedShop shop, string productId) =>
            (_matchedPromotions.Contains((shop.Place.Id, shop.RetailKind, productId)) ? .9 : 1) * FinanceFlashFactor(shop, productId);
        public const int PromotionServiceWageRaise = 20;

        private EventDef BindPriceWar(EventDef template, int? district = null)
        {
            var promotion = EventPromotion(district);
            if (promotion == null) return null;
            var shop = ShopAt(promotion.ShopId);
            string product = new EventStock { Id = promotion.ProductId }.Name;
            EventCgResult Respond(string response)
            {
                if (!PromotionRivalStillTrading(promotion) || !IsCompetingRetailShop(shop))
                    return VisualResult("促销门店或经营状态已变化，本次没有调整售价。", "rival");
                double awarenessBefore = shop.Sim.Awareness;
                if (!RespondCityCompetition(promotion.Id, response))
                    return VisualResult("这轮促销已处理，或门店已无法采取这个方案。", "rival");
                if (response == "match")
                    return FormattedVisualResult($"{product}临时九折，促销结束后恢复原价。",
                        $"{product} · 临时九折", "rival", EventCgProp.Sale);
                if (response == "position")
                    return FormattedVisualResult($"已加强服务，员工基础日薪每人增加 ¥{PromotionServiceWageRaise}。本轮预计保留 {promotion.RetainedDemand:P0} 客流。",
                        $"加强服务 · 预计保留 {promotion.RetainedDemand:P0} 客流", "rival", EventCgProp.Banknotes);
                double lostAwareness = awarenessBefore - shop.Sim.Awareness;
                return FormattedVisualResult($"维持原价，门店人气减少 {lostAwareness:0.##}。促销结束后解除临时客流影响。",
                    $"维持原价 · 人气 −{lostAwareness:0.##}", "rival");
            }
            FormattableString copy = $"{promotion.RivalName}正在给{product}做九折促销，持续至 {new GameDate(promotion.EndDay)} 00:00。\n受影响门店：{ShopTitle(shop)}。";
            var scene = ShopIllustratedEvent(template, shop, copy.ToString(),
                new EventCgFrame("rival", EventCgProp.Sale, caption: promotion.RivalName),
                ChooseFormattedCg($"只对{product}限时跟价", _ => Respond("match")),
                ChooseFormattedCg($"加强服务 · 基础日薪每人 +¥{PromotionServiceWageRaise}", _ => Respond("position"),
                    s => s.Employees.Any(e => e.Shop == shop), "这家店目前没有员工"),
                ChooseCg("维持原价 · 门店人气 −1", _ => Respond("maintain")));
            scene.BodyTemplate = copy;
            return scene;
        }
        private bool CompetitionMatchesShop(CityCompetition competition)
        {
            var shop=ShopAt(competition.ShopId);
            return competition.Scheduled ? IsScheduledCompetitionRelevant(competition) : IsCompetingRetailShop(shop,false) && shop.RetailKind==competition.RetailKind;
        }
        public bool CityComicExpoOpen => CurrentPlace?.Id == "life_expo" && Clock.Today.Day >= 22 && Clock.Today.Day <= 24 && IsPlaceOpen(CurrentPlace);
        public const int FarmFishWeeklyLimit = 10;

        private static bool IsRetailWholesaleProduct(Place source, GiftDef product) => source != null && product != null && !product.LimitedEdition
            && WorkshopContent.Active.Usable(product.Id)
            && (product.IsSoldAt(source.Business) || source.Business == FarmBusiness && RetailProducts.IsDrink(product.Id))
            && (!ClothingProducts.IsClothing(product.Id) || source.Id == "clothing_wholesale");

        public bool CityRetailGoodsAvailable(Place source, GiftDef product) => IsRetailWholesaleProduct(source, product)
            && (!IsFarmFishWholesale(source, product.Id) || FarmFishInRotation(product.Id, Clock.Today.TotalDays));

        public IReadOnlyList<FishDefinition> FarmFishThisWeek => FishingCatalog.MarketFishForWeek(Clock.Today.TotalDays / GameDate.DaysPerWeek);

        public static bool IsFarmFishWholesale(Place source, string productId) => source?.Business == FarmBusiness
            && productId?.StartsWith("produce:fish_", StringComparison.Ordinal) == true
            && FishingCatalog.Get(productId.Substring("produce:".Length)) != null;

        private static bool FarmFishInRotation(string productId, int day)
        {
            string fishId = productId.Substring("produce:".Length);
            return FishingCatalog.MarketFishForWeek(day / GameDate.DaysPerWeek).Any(fish => fish.Id == fishId);
        }
        public Money CityRetailWholesalePrice(Place source, GiftDef product)
        {
            if (product == null) return Money.Zero;
            bool small = ActiveCityCompetition("terms").Any(e => !e.Scheduled && e.SupplierId == source?.Id && e.Response == "small");
            return product.WholesalePrice.Scale(IndustryCycles.GoodsFactor(product, Clock.Today.TotalDays, Market.CommoditySeed) * (small ? 1.08 : 1) * CompetitionSupplyPrice(source?.Id, product.Id) * ExpoGoodsWholesaleFactor(product.Id, Clock.Today.TotalDays));
        }
        public Money CityGoodsRetailPrice(GiftDef product) => product.Price.Scale(
            (ModelProducts.IsModel(product.Id) ? IndustryCycles.GoodsFactor(product, Clock.Today.TotalDays, Market.CommoditySeed) : 1)
            * ExpoGoodsRetailFactor(product.Id, Clock.Today.TotalDays));
        private IEnumerable<CityCompetition> ActiveCityCompetition(string kind = null) =>
            _cityCompetitions.Where(e => !e.Scheduled && (kind == null || e.Kind == kind) && CompetitionActive(e) && CompetitionMatchesShop(e));
        private string FishWeekCounterPrefix => "week:" + Clock.Today.TotalDays / GameDate.DaysPerWeek + "|";
        private bool IsFarmFishWholesale(string sourceId, string productId) => City.HasPlace(sourceId)
            && IsFarmFishWholesale(City.GetPlace(sourceId), productId);
        private string SupplierCounterKey(string sourceId, string productId)
        {
            return IsFarmFishWholesale(sourceId, productId)
                ? FishWeekCounterPrefix + productId
                : Clock.Today.TotalDays + "|" + sourceId + "|" + productId;
        }
        public int CitySupplierRemaining(string sourceId, string productId)
        {
            bool weeklyFish = IsFarmFishWholesale(sourceId, productId);
            if (weeklyFish && !FarmFishInRotation(productId, Clock.Today.TotalDays)) return 0;
            int limit = weeklyFish ? FarmFishWeeklyLimit
                : ActiveCityCompetition("quota").Any(e => !e.Scheduled && e.SupplierId == sourceId && e.ProductId == productId) ? 4
                : CompetitionSupplyLimit(sourceId, productId, SupplierCapacity(sourceId, productId));
            _citySupplierPurchases.TryGetValue(SupplierCounterKey(sourceId, productId), out int used);
            if(productId=="produce:rice")return Math.Max(0,limit-(used+1)/2);
            return Math.Max(0, limit - used);
        }
        public int CitySupplierMinimum(string sourceId) => ActiveCityCompetition("terms").Any(e => !e.Scheduled && e.SupplierId == sourceId && e.Response != "small") ? 3 : 1;
        private static bool UsesWholesalePackMinimum(Place source) => source!=null&&source.Kind==PlaceKind.Shop
            && (source.Business==FarmBusiness||source.Business==Gifts.TobaccoBusiness||source.Business==FastFoodBusiness);
        public int CitySupplierMinimum(string sourceId,string productId)
        {
            if (IsFarmFishWholesale(sourceId, productId)) return 1;
            int minimum = Math.Max(CitySupplierMinimum(sourceId), CompetitionSupplyMinimum(sourceId, productId));
            if(!City.HasPlace(sourceId)||!UsesWholesalePackMinimum(City.GetPlace(sourceId)))return minimum;
            // Wholesale rice is packed in half-kilogram bags.
            int regular=productId=="produce:rice"?5:10;
            return minimum*regular;
        }
        public int PurchaseMinimum(PurchaseOffer offer)=>offer.Kind==PurchaseGoodsKind.Gift
            ?CitySupplierMinimum(offer.Source.Id,offer.Id):Math.Max(CitySupplierMinimum(offer.Source.Id), CompetitionSupplyMinimum(offer.Source.Id, offer.Id));
        public string WholesaleMinimumText(string sourceId,string productId)
        {
            int minimum=CitySupplierMinimum(sourceId,productId);
            if (IsFarmFishWholesale(sourceId, productId)) return "1 条起购";
            return productId=="produce:rice"?"起订 "+minimum+" 袋（"+(minimum*.5).ToString("0.##")+" 千克）":"起订 "+minimum+" 件";
        }
        public string WholesaleRemainingText(string sourceId, string productId) => IsFarmFishWholesale(sourceId, productId)
            ? FarmFishInRotation(productId, Clock.Today.TotalDays) ? $"本周剩 {CitySupplierRemaining(sourceId, productId)} 条" : "本周未到货"
            : $"今日可购 {CitySupplierRemaining(sourceId, productId)}";
        public void RecordCitySupplierPurchase(string sourceId, string productId, int count)
        {
            if (count <= 0) return;
            string key = SupplierCounterKey(sourceId, productId);
            _citySupplierPurchases.TryGetValue(key, out int old); _citySupplierPurchases[key] = old + (productId=="produce:rice"?count*2:count);
        }
        public string CityCompetitionTitle(CityCompetition e) => e.Scheduled ? CityCompetitionRules.Get(e.Kind).Title : e.Kind == "promotion" ? RetailShopTypes.Name(e.RetailKind)+"同行促销" : e.Kind == "quota" ? "同行业货源配额紧张" : "同行业供应商调整合作条件";
        public string CityCompetitionTerms(CityCompetition e)
        {
            if (e.Kind == "promotion") return $"{e.RivalName ?? "同商圈同行"}促销至 {new GameDate(e.EndDay)} 00:00。"
                + (e.Response == "match" ? $"已对{new EventStock { Id = e.ProductId }.Name}临时跟价，其余售价不变。"
                    : e.Response == "position" ? $"已加强服务，预计保留 {(e.RetainedDemand > 0 ? e.RetainedDemand : .95):P0} 客流。"
                    : e.Response == "maintain" ? "已维持原价，促销期间保留 85% 客流。"
                    : "暂时保留 85% 客流，可选择应对方式。");
            if (e.Kind == "quota") return $"{(City.HasPlace(e.SupplierId) ? City.GetPlace(e.SupplierId).Name : e.SupplierId)} 的 {Gifts.Get(e.ProductId)?.Name ?? (PartCatalog.Exists(e.ProductId) ? PartCatalog.Get(e.ProductId).Name : e.ProductId)} 每日最多供应4件。可选其他来源。";
            return (City.HasPlace(e.SupplierId)?City.GetPlace(e.SupplierId).Name:"对应供应商")+"这轮将常规起订量提高到3倍。可选择小批次合作：恢复常规起订量、批发价提高8%。兼营零售的店铺仍须满足零售数量10倍的批发门槛。仅影响本货源和事件期间的后续订单。";
        }
        public bool RespondCityCompetition(string id, string response)
        {
            var e = ActiveCityCompetition().FirstOrDefault(x => x.Id == id);
            if (e == null || e.Scheduled) return Fail("这项市场变化已经结束。 ");
            if (e.Kind == "promotion" && response != "position" && response != "maintain" && response != "match") return false;
            if (e.Kind == "terms" && response != "small" && response != "batch") return false;
            if (e.Kind == "quota" && response != "alternative") return false;
            if (e.Kind == "promotion")
            {
                var shop = ShopAt(e.ShopId);
                if (e.Response != null || !PromotionRivalStillTrading(e) || !IsCompetingRetailShop(shop))
                    return Fail("这轮促销已处理或已结束。");
                if (response == "position")
                {
                    var staff = Employees.Where(row => row.Shop == shop).Select(row => row.Person).Distinct().ToArray();
                    if (staff.Length == 0) return Fail("这家店目前没有员工可以加强服务。");
                    foreach (var employee in staff) employee.DailyWageYuan += PromotionServiceWageRaise;
                    double advice = shop.RetailKind == "computer" && Relation(Npcs.Jie) >= NpcPerks.JiePriceWarAdvice ? .025 : 0;
                    e.RetainedDemand = Math.Min(1, .90 + ShopSalesBonus(shop) * .3 + Math.Max(0, shop.Sim.ShopReputation - 50) * .001 + advice);
                }
                else if (response == "maintain") shop.Sim.AdjustShopAwareness(-1);
            }
            e.Response = response;
            ApplyCityRetailDemand();
            Say("已确认应对方案。"); return true;
        }
        private void ApplyCityRetailDemand()
        {
            _matchedPromotions.Clear();
            if (_activeMarketCompetition is { Kind: "promotion" } match && CompetitionPlan(match, "match") != null)
                _matchedPromotions.Add((match.ShopId, match.RetailKind, match.ProductId));
            foreach (var promotion in ActiveCityCompetition("promotion"))
                if (promotion.Response == "match")
                    _matchedPromotions.Add((promotion.ShopId, promotion.RetailKind, promotion.ProductId));
            foreach (var shop in _shops)
            {
                var active = _activeMarketCompetition?.ShopId == shop.Place.Id ? _activeMarketCompetition : null;
                double demand = 1;
                if (active != null && active.Kind is "promotion" or "opening" or "road")
                {
                    double severity = CityCompetitionRules.Get(active.Kind).Strength;
                    if (active.Kind == "promotion") severity *= 1 + (active.EndDay - active.StartDay - 7) * .025;
                    demand -= severity * (1 - CompetitionMitigation(active));
                }
                shop.Sim.CityRetailDemandMultiplier = demand * ActiveCityCompetition("promotion")
                    .Where(e => !e.Scheduled && e.ShopId == shop.Place.Id)
                    .Aggregate(1.0, (f, e) => f * (e.Response == "match" ? 1 : e.Response == "position"
                        ? (e.RetainedDemand > 0 ? e.RetainedDemand : .95) : .85));
                shop.Sim.CompetitionClosingMinutes = active == null ? 0 : (CompetitionPlan(active, "hours")?.Investment ?? 0) * 60;
                shop.Sim.CompetitionUnfeaturedProduct = active != null && CompetitionPlan(active, "feature") != null ? active.ProductId : null;
            }
        }

        private void ClearExpiredSupplierPurchases(int day)
        {
            string dayPrefix = day + "|";
            string weekPrefix = FishWeekCounterPrefix;
            foreach (string key in _citySupplierPurchases.Keys.Where(key => !key.StartsWith(dayPrefix, StringComparison.Ordinal)
                && !key.StartsWith(weekPrefix, StringComparison.Ordinal)).ToArray())
                _citySupplierPurchases.Remove(key);
        }

        public void TickCityRetail()
        {
            int day = Clock.Today.TotalDays;
            if (_cityRetailTickDay != day) RefreshCityCompetitionDay(day);
            else if (_activeMarketCompetition != null && !IsScheduledCompetitionRelevant(_activeMarketCompetition))
                RefreshCityCompetitionDay(day);
            else if (_competitionPlanningMonth != day / GameDate.DaysPerMonth && HasShop)
                PlanCityCompetitions(day);
        }

        private void RefreshCityCompetitionDay(int day)
        {
            bool newDay = _cityRetailTickDay != day;
            _cityRetailTickDay = day;
            if (newDay) ClearExpiredSupplierPurchases(day);
            foreach (var e in _cityCompetitions.Where(e => !e.Ended))
            {
                if (e.Scheduled && e.StartDay > day && !IsScheduledCompetitionRelevant(e))
                {
                    if (e.Kind == "opening") _competitionPreparingOpenings.Remove(e.RivalPlaceId);
                    e.Cancelled = true;
                    e.Ended = true;
                    continue;
                }
                if (e.Scheduled && e.Kind == "poach" && e.StartDay < day && !e.StartApplied && IsScheduledCompetitionRelevant(e))
                    SettleCompetitionStart(e);
                if (day < e.EndDay && CompetitionMatchesShop(e) && (e.RivalPlaceId == null || PromotionRivalStillTrading(e))) continue;
                e.Cancelled = e.Scheduled && day < e.EndDay && !(e.Kind == "poach" && e.StartApplied);
                if (e.Kind == "opening") _competitionPreparingOpenings.Remove(e.RivalPlaceId);
                e.Ended = true;
            }
            PlanCityCompetitions(day);
            _activeMarketCompetition = _cityCompetitions.FirstOrDefault(e => e.Scheduled && CompetitionActive(e));
            if (_activeMarketCompetition is CityCompetition active)
            {
                ApplyCompetitionOpening(active);
                if (active.StartDay == day && CompetitionOwner(active) is CompetitionBoss boss
                    && CompetitionPlan(active, "boss") == null && Relation(boss.Id) >= CityCompetitionRules.FriendlyRelation)
                    active.FriendlyMitigation = true;
                if (newDay && active.Kind == "reviews")
                    ShopAt(active.ShopId).Sim.AdjustShopReputation(-CityCompetitionRules.Get(active.Kind).Strength * (1 - CompetitionMitigation(active)));
            }
            ApplyCityRetailDemand();
        }

        private string CityExpoCounterKey(string productId) => (Clock.Today.TotalDays / 30) + "|" + productId;
        public int CityExpoModelRemaining(string productId) => Math.Max(0, 5 - (_cityExpoModels.TryGetValue(CityExpoCounterKey(productId), out int n) ? n : 0));
        public bool BuyCityExpoModel(string productId, int count, string shopId = null, bool toBag = true)
        {
            if (IsGameOver || IsWorking || !CityComicExpoOpen) return Fail("请在每月22—24日的漫展开放时间到会展中心现场采购。 ");
            var product = Gifts.Get(productId);
            if (product?.LimitedEdition != true || count < 1 || count > CityExpoModelRemaining(productId)) return Fail("本届该限定款每人限5件，请检查剩余数量。 ");
            Money unitPrice = CityRetailWholesalePrice(CurrentPlace, product);
            Money price = unitPrice * count;
            if (toBag)
            {
                if (!CanCarry(product.WeightKg * count)) return false;
                if (!Ledger.TryDebit(Clock.Today, "进货", price, "漫展限定现货 " + product.Name + "×" + count,
                    LedgerAttribution.ForShop(null, transactionKind: "采购").Product(productId, count, unitPrice.Cents))) return Fail("现金不足。 ");
                Backpack.AddGift(productId, count); ApplyCargoLimit();
            }
            else
            {
                var dest = ShopAt(shopId);
                if (dest == null && !_retailCartBatch) return Fail("请选择有效收货店铺。 ");
                double free = double.PositiveInfinity; if(dest!=null)WithShop(dest, () => free = PlayerShop.Stock.FreeSpace - IncomingShopSpace);
                if (Stock.GoodsSpace(productId, count) > free + 1e-9) return Fail("收货店的仓储空间不足。 ");
                if (!Ship(dest, "进货", price, "漫展限定现货 " + product.Name + "×" + count,
                    new CourierItem { Kind = CourierItemKind.Goods, Id = productId, Count = count, ExpireDay = -1 }, "采购了")) return false;
            }
            string key = CityExpoCounterKey(productId); _cityExpoModels.TryGetValue(key, out int old); _cityExpoModels[key] = old + count;
            Say("购入" + product.Name + "×" + count + "，本届剩余可采购 " + CityExpoModelRemaining(productId) + " 件。"); return true;
        }
        public void SaveCityRetail(SaveData d)
        {
            d.cityRetailVersion = 2; d.cityCompetitionPlanningMonth = _competitionPlanningMonth;
            d.cityCompetitions = _cityCompetitions.Select(x => x.Copy()).ToArray();
            d.citySupplierPurchases = _citySupplierPurchases.Select(x => new CityRetailCounter { key = x.Key, count = x.Value }).ToArray();
            d.cityExpoModelPurchases = _cityExpoModels.Select(x => new CityRetailCounter { key = x.Key, count = x.Value }).ToArray();
        }
        public void LoadCityRetail(SaveData d)
        {
            _cityCompetitions.Clear();
            foreach (var e in d.cityCompetitions ?? Array.Empty<CityCompetition>())
                if (e != null && !string.IsNullOrEmpty(e.Id) && e.EndDay > e.StartDay && (e.Scheduled ? CityCompetitionRules.Get(e.Kind) != null : e.Kind is "promotion" or "quota" or "terms") && !_cityCompetitions.Any(x => x.Id == e.Id))
                {
                    var copy = e.Copy();
                    copy.ObjectId = string.IsNullOrEmpty(copy.ObjectId) ? null : copy.ObjectId;
                    copy.RivalPlaceId = string.IsNullOrEmpty(copy.RivalPlaceId) ? null : copy.RivalPlaceId;
                    copy.RivalName = string.IsNullOrEmpty(copy.RivalName) ? null : copy.RivalName;
                    copy.SupplierId = string.IsNullOrEmpty(copy.SupplierId) ? null : copy.SupplierId;
                    copy.ProductId = string.IsNullOrEmpty(copy.ProductId) ? null : copy.ProductId;
                    copy.Response = string.IsNullOrEmpty(copy.Response) ? null : copy.Response;
                    if(string.IsNullOrEmpty(copy.RetailKind))copy.RetailKind=!string.IsNullOrEmpty(copy.ProductId)&&PartCatalog.Exists(copy.ProductId)?"computer":RetailShopTypes.GoodsKind(copy.ProductId);
                    if (copy.EndDay <= Clock.Today.TotalDays) copy.Ended = true;
                    _cityCompetitions.Add(copy);
                }
            _competitionOpenings.Clear();
            _competitionPreparingOpenings.Clear();
            foreach (var e in _cityCompetitions.Where(e => e.Scheduled && e.Kind == "opening"))
            {
                if (e.StartApplied) _competitionOpenings.Add(e.RivalPlaceId);
                else if (!e.Ended) _competitionPreparingOpenings.Add(e.RivalPlaceId);
            }
            _competitionPlanningMonth = d.cityRetailVersion >= 2 ? d.cityCompetitionPlanningMonth : -1;
            _activeMarketCompetition = _cityCompetitions.FirstOrDefault(e => e.Scheduled && CompetitionActive(e));
            EnsureCompetitionOwners();
            _citySupplierPurchases.Clear(); _cityExpoModels.Clear();
            foreach (var c in d.citySupplierPurchases ?? Array.Empty<CityRetailCounter>()) if (c != null && c.key != null && c.count > 0) _citySupplierPurchases[c.key] = c.count;
            foreach (var c in d.cityExpoModelPurchases ?? Array.Empty<CityRetailCounter>()) if (c != null && c.key != null && c.count > 0) _cityExpoModels[c.key] = c.count;
            _cityRetailTickDay = Clock.Today.TotalDays;
            ApplyCityRetailDemand();
        }
    }
}
