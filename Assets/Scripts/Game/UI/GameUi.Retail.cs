using System.Linq;
using System;
using System.Collections.Generic;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Shop;
using UnityEngine.UI;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void BuildRetailLinks(Transform parent)
        {
            Ui.Size(Line(parent,GameText.Format("经营类型：{0}",GameText.Translate(RetailShopTypes.Name(S.RetailKind))), 17, Ui.Accent), -1, 28);
            if(S.RetailKind=="restaurant")Line(parent,GameText.Translate("堂食可加购已上架饮料 · 购买意愿 +20%"),15,Ui.Dim);
            var row = Ui.Row(parent, 40, 8);
            Ui.Size(Ui.Button(row,GameText.Format("进货员 · {0} 人",S.Employees.Count(x=>x.Shop==S.CurrentShop&&x.Role==EmployeeRole.Buyer)), OpenShopBuyers, 17, Ui.ButtonBg), -1, -1, 1).name="ShopBuyersEntry";
            Ui.Size(Ui.Button(row, GameText.Translate("商品入库"), OpenRetailListing, 17), 0, 40, 1).name="RetailStockIntake";
            if (S.MyFootballClub != null && S.FootballMerchandiseShops.Contains(S.CurrentShop))
                Ui.Size(Ui.Button(row, GameText.Translate("足球周边"), () => ShowFootballClubManagement(2), 17), 0, 40, 1);
            if (S.IsPetShop(S.CurrentShop) && S.City.HasPlace(PetShopCatalog.SupplierId))
                Ui.Size(Ui.Button(row, "前往暖爪批发市场", () => S.BeginCityTravel(PetShopCatalog.SupplierId), 17), 0, 40, 1)
                    .Tip(S.City.GetPlace(PetShopCatalog.SupplierId).Name);
        }
        private void OpenRetailListing()
        {
            OpenWorkspace("retail-storage","retail-storage","商品入库", 820, 700, w =>
            {
                if (!S.InPlayerShop) { w.Close(); return; }
                Para(w.Content, S.RetailKind == "restaurant"
                    ? "食材优先存入冰箱，未摆冰箱或装不下时放进门店后仓。饮料等商品按货架品类和容量自动陈列。"
                    : "将手边商品转入经营库存；货架按所选品类和容量自动陈列，余货留在后仓。", 18);
                var items = Gifts.Available.Where(g => S.GoodsAvailableToList(g.Id) > 0).ToArray();
                var list = Ui.Scroll(w.Content, 510);
                if (S.CarriedPartCount > 0)
                {
                    int count = S.CarriedPartCount;
                    foreach (var cargo in S.Cargo.Lines())
                        ItemLabel(list, "part:" + cargo.Part.Id, cargo.Part.Name + $"　× {cargo.Count}", 19, 50, Ui.Accent);
                    Ui.Size(Ui.Button(list, $"把 {count} 件配件入库，按货架陈列", () =>
                    {
                        w.Close();
                        PutPartsAway();
                    }, 18, Ui.ButtonHot), -1, 46).name = "StoreCarriedParts";
                }
                else if (items.Length == 0) Para(list, "手边暂无可入库商品。可先采购，或直接送货到本店后仓。", 18, Ui.Dim);
                if (S.RetailKind == "restaurant")
                {
                    var foods = items.Where(g => g.Id == "produce:rice" || g.IngredientId != null).ToArray();
                    if (foods.Length > 1)
                        Ui.Size(Ui.Button(list, $"食材一起入库 · {foods.Length} 种", () =>
                        {
                            int stored = 0;
                            foreach (var food in foods)
                            {
                                int count = S.GoodsAvailableToList(food.Id);
                                if (count > 0 && S.ListGoods(food.Id, count, notify: false)) stored++;
                            }
                            if (stored > 0)
                            {
                                _ctrl.Interior?.PlayStockBox(foods[0].Id);
                                Toast($"已入库 {stored} 种食材 · 冰箱放不下的留在后仓");
                            }
                            w.Rebuild();
                            RebuildDock();
                        }, 18, Ui.ButtonHot), -1, 46).name = "StoreKitchenBatch";
                }
                foreach (var product in items)
                {
                    string id = product.Id;
                    int have = S.GoodsAvailableToList(id);
                    ItemLabel(list, id, product.Name + $" · 手边 {have} 件 · 每件 {product.WeightKg:0.##} 千克", 18, color: Ui.Accent);
                    var row = Ui.Row(list, 38);
                    Ui.Size(Ui.Button(row, "入库 1 件", () => { StoreRetailGoods(id,1); w.Rebuild(); RebuildDock(); }, 17), -1, -1, 1);
                    Ui.Size(Ui.Button(row, "全部入库", () => { StoreRetailGoods(id,have); w.Rebuild(); RebuildDock(); }, 17, Ui.ButtonBg), -1, -1, 1);
                }
            });
        }
        private void StoreRetailGoods(string id,int count)
        {
            int before=S.PlayerShop.Stock.GoodsCount(id);
            if(!S.ListGoods(id,count))return;
            _ctrl.Interior?.PlayStockBox(id);
            if (S.RetailKind == "restaurant" && id == "produce:rice") return;
            int stock=S.PlayerShop.Stock.GoodsCount(id),shown=S.PlayerShop.OnShelfGoods(id);
            Toast($"已入库 {stock-before} 件 · 本品陈列 {shown} 件 · 后仓 {Math.Max(0,stock-shown)} 件");
        }
        private void OpenRetailTypeChooser()
        {
            OpenWindow("本店主售品类", 1140, 640, w =>
            {
                Para(w.Content, "主售影响客流与选购偏好，不限制陈列：顾客更倾向买主售商品，也会购买其他已陈列商品。", 17, Ui.Dim);
                var kinds = RetailShopTypes.All.ToArray();
                for (int i = 0; i < kinds.Length; i += 2)
                {
                    const int cardHeight = 154;
                    var row = Ui.Row(w.Content, cardHeight, 8);
                    foreach (string kind in kinds.Skip(i).Take(2))
                    {
                        bool current = kind == S.RetailKind;
                        var card = Ui.Size(Ui.FlatPanel(row, "RetailType_" + kind, Ui.FlatWell), 0, cardHeight, 1).rectTransform;
                        Ui.VList(card, 4, 0).padding = new RectOffset(16, 16, 9, 9);
                        Line(card, RetailShopTypes.Name(kind) + (current ? " · 当前主售" : ""), 18, current ? Ui.Good : Ui.TextColor);
                        Para(card, RetailShopTypes.Description(kind), 16, Ui.Dim);
                        Ui.Size(Ui.Button(card, current ? "已选定" : "主售" + RetailShopTypes.Name(kind), () =>
                        {
                            if (S.SetShopMainCategory(kind)) { w.Close(); RebuildDock(); RebuildWindows(); }
                        }, 17, Ui.SelectedButton(current), !current), -1, 40);
                    }
                    if (i + 1 == kinds.Length) Ui.Size(Ui.Rect(row, "Empty"), 0, cardHeight, 1);
                }
            });
        }
        private void OpenRetailWholesale(Place source)
        {
            CloseStoreWindows();
            OpenPlaceWindow(source,BuildRetailWholesale,StoreWindowWidth,960);
        }
        private void BuildRetailWholesale(Window w,Place source) => BuildCarryCatalog(w,source,"wholesale");
        private sealed class CarryOffer
        {
            public string Key,Name,Group,Detail,Season;
            public FurnitureDef Furniture;
            public PartDef Part;
            public OutfitDef Outfit;
            public string WholesaleId, ModelSeries;
            public bool AvailableNow;
            public readonly HashSet<string> Tags = new HashSet<string>();
            public readonly Dictionary<string, (double Primary, double Secondary)> Rank = new Dictionary<string, (double, double)>();
            public double Kg;
            public int MinimumOrder;
            public Money Price;
            public Func<bool> Add;
            public Func<int, bool> AddCount;
            public Func<double> Remaining;
            public Func<string> Blocker;
            public Action Preview;
        }
        private bool IsCarryStore(Place source) => source!=null && !S.IsMyShop(source) && !S.IsVacant(source)
            && S.VentureAt(source.Id)==null && !S.IsPlayerPropertyOccupied(source.Id)
            && (source.Kind==PlaceKind.Wholesaler || source.Kind==PlaceKind.Dealer || S.HasRetailWholesale(source)
                || S.IsCityClothingRetail(source) || source.Business==GameSession.MallBusiness || source.Business==GameSession.PhoneBusiness
                || source.Business==GameSession.FastFoodBusiness || source.Business==GameSession.FarmBusiness || source.Business==Gifts.TobaccoBusiness);
        private void CloseStoreWindows()
        {
            foreach(var window in _windows.ToArray())CloseWindowSilently(window);
        }
        private void BuildCarryStore(Window w,Place source)
        {
            bool wholesale=S.HasRetailWholesale(source) && !S.IsCityClothingRetail(source)
                && source.Business!=Gifts.TobaccoBusiness
                && source.Business!=GameSession.FastFoodBusiness && source.Business!=GameSession.MallBusiness && source.Business!=GameSession.PhoneBusiness;
            BuildCarryCatalog(w,source,wholesale?"wholesale":"retail");
        }
        private void BuildCarryCatalog(Window w,Place source,string mode="retail")
        {
            ShowAvailableCash(w);
            var host=w.Content;
            BuildStoreSplit(host,out var goodsColumn,out var cartColumn);
            w.Content=goodsColumn;
            try{BuildCarryCatalogBody(w,source,mode,cartColumn);}
            finally{w.Content=host;}
        }
        private void BuildCarryCatalogBody(Window w,Place source,string mode,RectTransform cartColumn)
        {
            bool wholesale=mode=="wholesale",expo=mode=="expo",mall=source.Business==GameSession.MallBusiness;
            bool farm = source.Business == GameSession.FarmBusiness;
            string furnitureShopKind = null;
            var offers=new List<CarryOffer>();
            void Offer(string key,string name,string group,double kg,Money price,string detail,Func<bool> add,Func<double> remaining=null,Action preview=null,string season=null,FurnitureDef furniture=null,Func<string> blocker=null,Func<int,bool> addCount=null,int minimumOrder=1)
                =>offers.Add(new CarryOffer {Key=key,Name=name,Group=group,Kg=kg,Price=price,Detail=detail,Add=add,AddCount=addCount,Remaining=remaining,Preview=preview,Season=season,Furniture=furniture,Blocker=blocker,MinimumOrder=minimumOrder});
            if(expo)
            {
                foreach(var item in ModelProducts.Limited)
                {
                    var product=item;
                    Offer("expo:"+product.Id,product.Name,ModelProducts.SeriesName(product.ModelSeries),product.WeightKg,S.CityRetailWholesalePrice(source, product),
                        product.Description+" · 本届每款限5件",()=>S.CartAddExpoModel(product.Id),()=>S.CityExpoModelRemaining(product.Id)-S.CartAmount("expo:"+product.Id));
                    offers.Last().ModelSeries = product.ModelSeries;
                }
            }
            else if(wholesale)
            {
                var products = Gifts.Available.Where(g => S.CityRetailGoodsAvailable(source, g));
                if (farm) products = products.OrderBy(g => RetailProducts.IsDrink(g.Id) ? 0 : GameSession.IsFarmFishWholesale(source, g.Id) ? 2 : 1);
                foreach (var product in products)
                {
                    var item=product;string key="wholesale:"+item.Id;
                    int minimum = S.CitySupplierMinimum(source.Id, item.Id);
                    int available = Math.Min(100, S.CitySupplierRemaining(source.Id, item.Id));
                    string group = farm && FishingCatalog.Get(item.IngredientId) != null
                        ? "鱼类" : ShelfKinds.ForGift(item.Id)?.Name ?? "商品";
                    Offer(key,item.Name,group,item.WeightKg,S.CityRetailWholesalePrice(source,item),
                        (farm ? "" : "零售参考价 " + item.Price.Scale(IndustryCycles.GoodsFactor(item,S.Clock.Today.TotalDays,S.Market.CommoditySeed)) + " · ")
                        + S.WholesaleMinimumText(source.Id,item.Id) + " · " + S.WholesaleRemainingText(source.Id,item.Id)
                        + (item.ShelfDays > 0 ? " · 保鲜 " + item.ShelfDays + " 天" : ""),
                        null, () => (available < minimum ? 0 : available) - S.CartAmount(key),
                        season:ClothingProducts.SeasonGroup(item.Id),
                        addCount: count => S.CartAddRetailWholesale(source, item.Id,
                            S.CartAmount(key) == 0 ? Math.Max(minimum, count) : count),
                        minimumOrder: minimum);
                    var offer = offers.Last();
                    offer.WholesaleId = item.Id;
                    offer.ModelSeries = item.ModelSeries;
                    offer.AvailableNow = available >= minimum;
                    if (ClothingProducts.Outfit(item.Id) is OutfitDef outfit) offer.Group = outfit.TierName;
                }
            }
            else if(source.Kind==PlaceKind.Wholesaler)
            {
                var market = S.PurchaseDestination(source);
                foreach (var part in PartCatalog.All.Where(part => S.StallSells(market, part)))
                {
                    string key = GameSession.StallCartKey(part);
                    Offer(key, part.Name, PartCatalog.CategoryName(part.Category), PartUnitKg(part), S.StallPrice(market, part),
                        $"今日可购 {S.StallRemaining(market, part)}/{S.SupplierCapacity(market.Id, part.Id)} · 市价 {S.Market.PriceOf(part)}",
                        null, () => S.StallRemaining(market, part) - S.CartAmount(key),
                        addCount: count => S.CartAddStall(market, part, count));
                    offers.Last().Part = part;
                }
            }
            else if(S.IsCityClothingRetail(source))
            {
                foreach(var outfit in S.CityClothingSelection(source))
                {
                    var item=outfit;
                    string detail = GameText.Format("适温 {0}—{1}℃ · 购后加入个人衣柜 · 魅力 +{2}",
                        item.ComfortMinC, item.ComfortMaxC, item.CharmBonus);
                    Offer("outfit:"+item.Id,item.Name,item.TierName,item.WeightKg,item.Price,detail,
                        ()=>S.CartAddOutfit(source,item.Id),()=>S.OwnedOutfits.Contains(item.Id)?0:Math.Max(0,1-S.CartAmount("outfit:"+item.Id)),
                        ()=>{_cityClothingPreview=item.Id;OpenWindow("试穿 · "+item.Name,900,500,CityClothingMirror);});
                    offers.Last().Outfit = item;
                }
            }
            else if(source.Kind==PlaceKind.Dealer)
            {
                foreach(var vehicle in Vehicles.All.Where(v=>v.Purchasable))
                {
                    var item=vehicle;
                    Offer("vehicle:"+item.Kind,item.Name,"车辆",0,item.Price,"载具，不装背包 · "+S.VehicleUsage(item.Kind)
                        +" · 载货 "+(item.CargoCapacity*Backpack.KgPerSpace)+" 千克"+(item.Illegal?" · 城里禁止上路，交警会追":""),()=>S.CartAddVehicle(item.Kind),()=>Math.Max(0,20-S.CartAmount("vehicle:"+item.Kind)));
                }
            }
            else if(source.Business==GameSession.MallBusiness)
            {
                foreach(var item in FurnitureCatalog.Purchasable(false).Concat(FurnitureCatalog.Purchasable(true)).GroupBy(f=>f.Id).Select(g=>g.First()))
                {
                    var product=item;
                    Offer("furn:"+product.Id,GameText.Translate(product.Name),null,product.WeightKg,product.Price,GameText.Translate(product.Description),
                        ()=>S.CartAddFurniture(product.Id, furnitureShopKind),furniture:product);
                }
            }
            else if(source.Business==GameSession.FastFoodBusiness)
            {
                foreach(var food in GameSession.FastFoodMenu)
                {
                    var item=food;
                    Offer("fast:"+item.Id,item.Name,item.Drink?"饮料":"食物",item.WeightKg,item.Price,item.Effects+" · 保鲜 "+item.ShelfDays+" 天 · 买后带走，稍后吃喝",
                        ()=>S.CartAddFastFood(item.Id),()=>100-S.CartAmount("fast:"+item.Id));
                }
            }
            else if(source.Business==GameSession.PhoneBusiness)
            {
                Offer("phone","智能手机","手机",0,GameSession.PhonePrice,"随身设备，不计背包负重；可安装日历、网购等应用。",S.CartAddSmartphone,
                    ()=>S.HasSmartphone?0:Math.Max(0,1-S.CartAmount("phone")));
                var workbench = FurnitureCatalog.Get(GameSession.HomeWorkbenchId);
                string key = "furn:" + workbench.Id;
                Offer(key, workbench.Name, "居家设备", workbench.WeightKg, workbench.Price, "货车配送至所选住宅 · " + workbench.Description,
                    () => S.CartAddFurniture(workbench.Id), () => S.OwnsHomeWorkbench ? 0 : 1 - S.CartAmount(key),
                    blocker: () => S.HomeWorkbenchPurchaseBlocker);
            }
            else
            {
                foreach(var product in Gifts.SoldAtBusiness(source.Business).Where(g=>!g.LimitedEdition))
                {
                    var item=product;
                    Offer("gift:"+item.Id,item.Name,ShelfKinds.ForGift(item.Id)?.Name??"商品",item.WeightKg,S.CityGoodsRetailPrice(item),item.Description,()=>S.CartAddGift(item.Id));
                }
            }
            if(!wholesale && !expo)
                foreach(var upgrade in ShopUpgrades.SoldBy(source.Business))
                {
                    var item=upgrade;
                    Offer("upgrade:"+item.Id,item.Name,source.Business==GameSession.MallBusiness?"电器":"店铺设备",0,item.Price,item.Description+" · 购后安装到门店，不占货运空间",()=>S.CartAddUpgrade(item.Id),
                        ()=>S.HasUpgrade(item.Id)?0:Math.Max(0,1-S.CartAmount("upgrade:"+item.Id)), blocker: () => S.UpgradeBlocker(item));
                }
            bool storeOpen = S.IsPlaceOpen(source);
            string purchaseLimit = mall ? $" · 每款每单限购 {GameSession.MallFurniturePurchaseLimit} 件" : "";
            Line(w.Content,(farm ? "批发采购 · " : "商品购买 · ")+(storeOpen?"营业中 · ":"已打烊 · ")+S.OpeningHoursText(source)+purchaseLimit,19,Ui.Accent);
            if (source.Kind == PlaceKind.Wholesaler)
                Line(w.Content, "按配件分类选货。同型号统一报价，每日库存由全市场共用。", Ui.SecondaryTextSize, Ui.Dim);
            var links=Ui.Row(w.Content,36,6);
            if (source.Kind == PlaceKind.Wholesaler || source.Business == GameSession.PhoneBusiness)
                StreetStoreButton(links, source, source.Kind == PlaceKind.Wholesaler);
            if (wholesale && source.Business == Gifts.TobaccoBusiness)
                Ui.Size(Ui.Button(links,"切回零售",()=>{CloseStoreWindows();OpenPlaceWindow(source,BuildCarryStore,StoreWindowWidth,960);},16),120,36);
            if(S.IsCityClothingRetail(source))Ui.Size(Ui.Button(links,"我的衣柜",OpenCityWardrobe,16),120,36);
            if(source.Kind==PlaceKind.Dealer)Ui.Size(Ui.Button(links,"已购车辆 / 赎回",OpenCarryVehicleManagement,16),180,36);
            if (mall)
                Ui.Size(Ui.Button(links, "家具回收", () => OpenFurnitureBuyback(w, source), 16, Ui.ButtonBg, storeOpen), 150, 36)
                    .name = "OpenFurnitureBuyback";
            if(source.Business==GameSession.MallBusiness && S.MallStashCount>0)
                Ui.Size(Ui.Button(links,"取寄存的货",()=>OpenWindow("家具城寄存",1000,760,detail=>BuildMallStash(detail,detail.Content)),16),150,36);
            var filters = StoreFilters(offers, mall, wholesale);
            string searchKey = source.Id + ":" + mode;
            InputField search = null;
            if (offers.Count >= filters.SearchThreshold)
            {
                search = Ui.Size(Ui.TextInput(links, _storeSearch.TryGetValue(searchKey, out var query) ? query : "",
                    GameText.Translate(mall ? "搜索家具名字" : "搜索商品"), null), 290, 36);
                search.name = "StoreProductSearch";
            }
            if (wholesale && offers.Any(offer => offer.Season != null)) BuildClothingPurchaseBrief(links);
            if(links.childCount==0)links.gameObject.SetActive(false);
            var selectedOffers = FilterStoreOffers(w, source, offers, filters, out string primary);
            if (mall) furnitureShopKind = FurnitureShopKind(primary);
            if (source.Business == GameSession.PhoneBusiness)
                selectedOffers = selectedOffers.OrderBy(offer => offer.Price.Cents).ToList();
            BuildPurchaseSupplyBrief(w.Content, source);
            Action<List<CarryOffer>> showPriceTalk = null;
            if (source.Kind == PlaceKind.Wholesaler || wholesale || expo)
            {
                var brief = Ui.Size(Ui.Label(w.Content, "", 16, color: Ui.Accent), -1, 26);
                brief.name = "HeardSupplyPrices";
                showPriceTalk = rows =>
                {
                    var tips = new List<string>();
                    foreach (var part in rows.Where(o => o.Part != null).Select(o => o.Part.Category).Distinct())
                        if (S.HeardPartPrice(part) is string hint)
                            tips.Add(PartCatalog.CategoryName(part) + " · " + hint);
                    if (rows.Count > 0 && S.HeardSupplyPrice(source.Business) is string supplier)
                        tips.Add("进货价 · " + supplier);
                    foreach (string series in rows.Select(o => o.ModelSeries)
                        .Where(key => !string.IsNullOrEmpty(key)).Distinct())
                        if (S.HeardModelPrice(series) is string model)
                            tips.Add(ModelProducts.SeriesName(series) + " · " + model);
                    brief.gameObject.SetActive(tips.Count > 0);
                    if (tips.Count == 0) return;
                    brief.text = string.Join("     ", tips.Take(2));
                    FitText(brief, 14, 16);
                    brief.Tip(string.Join("\n", tips));
                };
            }
            const int rowGap = 10;
            const int maximumCellWidth = 72;
            if (farm)
            {
                var columnLabels = Ui.Row(w.Content, 27, rowGap);
                columnLabels.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(6, 20, 0, 0);
                var strip = columnLabels.gameObject.AddComponent<Image>();
                strip.color = Ui.PanelBg2;
                strip.raycastTarget = false;
                Ui.Round(strip);
                Ui.Size(Ui.Label(columnLabels, GameText.Translate("商品"), Ui.SecondaryTextSize, color: Ui.Dim), 0, -1, 1);
                Ui.Size(Ui.Label(columnLabels, "批发单价", Ui.SecondaryTextSize, color: Ui.Dim), 120);
                Ui.Size(Ui.Label(columnLabels, "订购数量", Ui.SecondaryTextSize, TextAnchor.MiddleCenter, Ui.Dim),
                    PurchaseTrackWidth + TrackedQuantityControlsWidth + rowGap + maximumCellWidth);
            }
            var list=GoodsList(w.Content);
            bool supportsMaximum = wholesale || expo || source.Kind == PlaceKind.Wholesaler;
            var syncQuantities = new List<Action>();
            void BuildRows(string query)
            {
                var visible = selectedOffers.Where(offer => MatchesStoreSearch(offer, query)).ToList();
                showPriceTalk?.Invoke(visible);
                if (visible.Count == 0)
                    Para(list, GameText.Translate(offers.Count == 0 ? "这里暂时没有可购买的商品。" : "当前筛选下没有商品，可点「全部」。"), 18, Ui.Dim);
                foreach(var product in visible)
                {
                    var item=product;double remaining=item.Remaining?.Invoke()??double.PositiveInfinity;
                    double amount = S.CartAmount(item.Key);
                    bool limited = !double.IsInfinity(remaining);
                    string blocker = storeOpen && remaining > 0 ? item.Blocker?.Invoke() : null;
                    double max = limited ? amount + Math.Max(0, remaining)
                        : mall && item.Furniture != null ? GameSession.MallFurniturePurchaseLimit : 1000;
                    bool canAdd = storeOpen && max > 0 && blocker == null;
                    var row = Ui.Row(list, mall || source.Business == GameSession.PhoneBusiness ? 78 : 68, rowGap);
                    row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                    var highlight = row.gameObject.AddComponent<Image>();
                    Button maximum = null;
                    Text limitStatus = null;
                    void UpdateRow(double value)
                    {
                        Ui.StylePaperRow(highlight, value > 0);
                        if (maximum != null) maximum.interactable = canAdd && value < max;
                        if (limitStatus != null) limitStatus.text = value < max ? "" : value > 0 ? "已选满" : "已拥有";
                    }
                    string detail=item.Season==null?item.Detail:item.Season+" · "+item.Detail;
                    if (blocker != null) detail = "<color=#9C4634>" + blocker + "</color> · " + detail;
                    string price = item.Price.ToString();
                    if (farm) price += item.Key switch
                    {
                        "wholesale:produce:rice" => "/袋",
                        "wholesale:" + Gifts.Soda or "wholesale:" + Gifts.Beer => "/瓶",
                        _ when item.Group == "鱼类" => "/条",
                        _ => "/份"
                    };
                    CompactProduct(row, item.Key, item.Name, item.Kg, detail, item.Kg <= 0,
                        inspect: () => OpenProductDetails(item.Key, item.Name, item.Kg, price, item.Detail, item.MinimumOrder, blocker),
                        separateDescription: mall);
                    Ui.Size(Ui.Label(row,price,Ui.BodyTextSize,TextAnchor.MiddleLeft,Ui.Good),farm || item.Price.Yuan >= 1000000 ? 120 : 96);
                    if(item.Preview!=null)Ui.Size(Ui.Button(row,GameText.Translate("试穿"),item.Preview,16),68,38);
                    var setAmount = ShopQuantity(w, row, item.Key, item.Add, canAdd, max, item.AddCount, UpdateRow,
                        item.MinimumOrder, syncQuantities.Add);
                    if (supportsMaximum && limited)
                    {
                        maximum = Ui.Size(Ui.Button(row, "最大", () => setAmount(max), 17), maximumCellWidth, QuantityControlHeight);
                        maximum.GetComponent<LayoutElement>().minWidth = maximumCellWidth;
                        maximum.GetComponentInChildren<Text>().horizontalOverflow = HorizontalWrapMode.Overflow;
                        maximum.name = "QuantityMax_" + item.Key;
                        maximum.Tip(() => max <= 0 ? "今日无可购库存" : S.CartAmount(item.Key) >= max ? "已选满" : null);
                    }
                    else if (limited)
                    {
                        limitStatus = Ui.Size(Ui.Label(row, "", Ui.SecondaryTextSize, TextAnchor.MiddleCenter, Ui.Dim), maximumCellWidth);
                    }
                    UpdateRow(amount);
                }
            }
            BuildRows(search?.text);
            if (search != null) search.onValueChanged.AddListener(query =>
            {
                _storeSearch[searchKey] = query;
                Ui.Clear(list);
                syncQuantities.Clear();
                BuildRows(query);
                list.anchoredPosition = Vector2.zero;
                list.GetComponentInParent<ScrollRect>().StopMovement();
            });
            bool defaultToShop = wholesale || expo || source.Kind == PlaceKind.Wholesaler;
            CartSidebar(w, cartColumn, defaultToShop);
            w.RefreshQuantityContent = () =>
            {
                foreach (var sync in syncQuantities) sync();
                var scroll = cartColumn.GetComponentsInChildren<ScrollRect>()
                    .ToDictionary(view => view.transform.parent.name, view => view.content.anchoredPosition);
                Ui.Clear(cartColumn);
                CartSidebar(w, cartColumn, defaultToShop);
                if (scroll.Count == 0) return;
                LayoutRebuilder.ForceRebuildLayoutImmediate(cartColumn);
                foreach (var view in cartColumn.GetComponentsInChildren<ScrollRect>())
                {
                    if (scroll.TryGetValue(view.transform.parent.name, out var position)) view.content.anchoredPosition = position;
                }
            };
        }
        private void OpenCarryVehicleManagement()
        {
            OpenWindow("已购车辆与赎回",760,650,w=>
            {
                ShowAvailableCash(w);
                foreach(var vehicle in Vehicles.All.Where(v=>v.Purchasable && S.Owns(v.Kind)))
                {
                    var item=vehicle;
                    Line(w.Content,item.Name+" · "+S.VehicleUsage(item.Kind),19);
                    Ui.Size(Ui.Button(w.Content,"出售一台（购价六折）",()=>ConfirmBusiness("出售载具",item.Name+"按购价六折回收。",()=>{S.SellVehicle(item.Kind);w.Rebuild();}, danger:true),17,Ui.ButtonDanger),-1,40);
                }
                foreach (var vehicle in Vehicles.All)
                {
                    var kind = vehicle.Kind;
                    if (S.VehicleReturnHint(kind) is not string hint) continue;
                    Para(w.Content, hint, 17, Ui.Accent);
                    Ui.Size(Ui.Button(w.Content, $"交 {PoliceSystem.RedeemFee} 赎回{vehicle.Name}",
                        () => { S.RedeemVehicle(kind); w.Rebuild(); }, 17), -1, 40);
                }
            });
        }
    }
}
