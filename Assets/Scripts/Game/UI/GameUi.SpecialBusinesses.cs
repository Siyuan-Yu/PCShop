using PCShopSell.Game.Runtime;
using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        public void OpenSpecialBusinessPanel(){if(S.IsSpecialBusiness(S.CurrentShop)){OpenDock();SelectTab(ShopTab.Counter);}}
        private void OpenIndustryNews() => OpenMarketView(1);
        private void BuildIndustryBrief(Transform parent)
        {
            int day=S.Clock.Today.TotalDays;
            if (S.RetailKind is "models" or "computer")
                BuildDailySupplyMovers(parent, S.RetailKind == "models", refreshWithCounter: true);
            else if(S.RetailKind=="clothing")
            {
                BuildClothingSeasonBrief(parent);
                var news = IndustryCycles.CommodityEventOn(day, S.Market.CommoditySeed);
                if (news.Key == ClothingProducts.Business) Para(parent, GameText.Translate(news.Headline), 15, Ui.Warn);
            }
        }

        private void BuildClothingSeasonBrief(Transform parent)
        {
            var shop = S.PlayerShop;
            var racks = ShelfKinds.GoodsKinds.Where(kind => kind.Id.StartsWith("clothing_", StringComparison.Ordinal)).ToArray();
            Color edge = Color.Lerp(Ui.SuccessSurface, Ui.Good, .25f);
            var card = Ui.Size(Ui.FlatPanel(parent, "ClothingSeasonBrief", Ui.SuccessSurface, edge), -1, 68);
            card.raycastTarget = false;
            var rail = Ui.Panel(card.transform, "SeasonRail", Ui.StatusGreen);
            rail.rectTransform.Anchor(0, 0, 0, 1, 0, 3, -4, 3);
            rail.raycastTarget = false;

            var weather = Ui.Label(card.transform, "", 19, color: Ui.Good);
            weather.rectTransform.Anchor(0, .5f, .5f, 1, 16, 0, 6, 4);
            var demand = Ui.Label(card.transform,
                GameText.Format("约 {0:0%} 的顾客只选应季款", ClothingProducts.SeasonalCustomerShare),
                15, TextAnchor.MiddleRight, Ui.Good);
            demand.rectTransform.Anchor(.5f, .5f, 1, 1, 6, 0, 14, 4);
            var recommendation = Ui.Label(card.transform, "", 16);
            recommendation.rectTransform.Anchor(0, 0, .56f, .5f, 16, 5, 6, 1);

            var badge = Ui.FlatPanel(card.transform, "ClothingTemperatureMatch", Ui.FlatWell, edge);
            badge.raycastTarget = false;
            var match = Ui.Label(badge.transform, "", 15, TextAnchor.MiddleCenter, Ui.Good);
            match.rectTransform.Anchor(0, 0, 1, 1, 7, 0, 7, 0);
            void Refresh()
            {
                long minute = S.Clock.Now.TotalMinutes;
                string season = CityWeather.Season(minute);
                double temperature = S.CityAirTemperature;
                var (category, examples) = season switch
                {
                    "夏" => ("夏装", "短袖、短裤、轻薄套装"),
                    "冬" => ("冬装", "厚外套、保暖长裤"),
                    _ => ("春秋装", "夹克、长袖、衬衫")
                };
                weather.text = GameText.Format("<b>{0}季</b>  <size=15>{1:0}°C</size>", GameText.Translate(season), temperature);
                recommendation.text = GameText.Format("<b>主推{0}</b>  {1}", GameText.Translate(category), GameText.Translate(examples));

                var onShelf = racks.SelectMany(rack => shop.ShelfFillOf(rack).Goods)
                    .Where(line => line.Value > 0 && ClothingProducts.IsInSeason(line.Key, minute)).ToArray();
                string availability;
                if (onShelf.Length > 0)
                {
                    int preferred = onShelf.Count(line => ClothingProducts.Outfit(line.Key) is OutfitDef outfit
                        && OutfitFitsTemperature(outfit, temperature));
                    availability = GameText.Format("应季在架 {0} 款", onShelf.Length)
                        + (preferred > 0 ? " · " + GameText.Format("适温 {0} 款", preferred) : "");
                }
                else if (racks.SelectMany(rack => rack.GiftIds)
                    .Any(id => shop.Stock.GoodsCount(id) > 0 && ClothingProducts.IsInSeason(id, minute)))
                    availability = GameText.Translate("应季货在后仓");
                else if (shop.Queue.Any(customer => ClothingProducts.IsInSeason(customer.GoodsId, minute)))
                    availability = GameText.Translate("应季款结账中");
                else availability = GameText.Translate("暂无应季库存");

                if (match.text == availability) return;
                match.text = availability;
                match.color = onShelf.Length > 0 ? Ui.Good : Ui.Dim;
                float badgeWidth = Mathf.Ceil(match.preferredWidth) + 14;
                badge.rectTransform.Anchor(1, 0, 1, 0, -14 - badgeWidth, 7, 14, -30);
            }

            Refresh();
            _counterRefresh.Add(Refresh);
        }

        private string SpecialCounterStructure()
        {
            var state = S.SpecialBusiness(S.CurrentShop.Place.Id);
            if (S.RetailKind == "secondhand")
                return string.Join(",", state.Used.Select(i => $"{i.Id}:{i.Owned}:{i.Inspected}:{i.Listed}:{i.Sold}:{i.Price}:{i.SalePrice}:{i.RepairAttempted}:{i.RepairWorkRemaining>0}"));

            if (_tab == ShopTab.Counter)
                return $"{RestaurantCounterSlots(state)}:{S.CanOpenFridge}";

            string orders = string.Join(",", state.Orders.Select(o => $"{o.Id}:{o.Table}:{o.Recipe}:{o.FishId}:{o.Price}:{o.Stage}:{o.TableCleared}"));

            long now = S.Clock.Now.TotalMinutes;
            string ready = string.Join(",", state.Orders.Where(o => o.Stage == DiningStage.Cooking && now >= o.ReadyAt).Select(o => o.Id));
            string workers = string.Join(",", state.Workers.Where(w => w.Busy)
                .Select(w => $"{w.ActorId}:{w.OrderId}:{w.Job}:{w.Station}:{w.Carrying}:{w.OperateUntil < 0}"));
            return $"{orders}|{ready}|{workers}";
        }

        private void BuildSpecialCounter()
        {
            var shop=S.CurrentShop;var state=S.SpecialBusiness(shop.Place.Id);
            if (shop.RetailKind == "restaurant") BuildRestaurantCounter(state);
            else BuildUsedCounter(state);
        }
        private void OpenRestaurantHelp() =>
            OpenWorkspace("help", GameText.Translate("餐馆经营"), GameText.Translate("餐馆经营"), 720, 580, w =>
                Para(w.Content, GameText.Translate("厨房只从冰箱取用大米、配菜和鱼。后仓食材可在「管理食材」里移入冰箱。灶台下锅后，8分钟熟，38分钟焦糊。出锅后直接上菜。服务员可上菜、收桌并收款，你也可以到餐桌旁按 F 或在柜台面板收桌。店里需要摆放收银台才能收款。"), 18));

        private void BuildRestaurantStorageNotice(OwnedShop shop, SpecialBusinessState state)
        {
            var panel = Ui.Size(Ui.FlatPanel(C, "RestaurantStorageNotice"), -1, 62);
            var row = Ui.Row(panel.transform, 62, 8).Fill(6);
            var messages = Ui.Size(Ui.Rect(row, "RestaurantStorageDetails"), 0, -1, 1);
            Ui.VList(messages, 0, 0);
            var title = Ui.Size(Ui.Label(messages, "", Ui.BodyTextSize), -1, 26);
            title.name = "RestaurantStorageHeadline";
            title.fontStyle = FontStyle.Bold;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = Ui.CompactButtonTextSize;
            title.resizeTextMaxSize = Ui.BodyTextSize;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            var detail = Ui.Size(Ui.Label(messages, "", Ui.SecondaryTextSize, color: Ui.Dim), -1, 24);
            detail.verticalOverflow = VerticalWrapMode.Truncate;
            panel.Tip(() => title.text + "\n" + detail.text);
            string pick = null;
            string market = null;
            var action = Ui.Size(Ui.Button(row, "", () =>
            {
                if (market != null) { CloseAllWindows(); _ctrl.GoToPlace(S.City.GetPlace(market)); }
                else OpenKitchenStorage(pick);
            }, 16), 132).GetComponentInChildren<Text>();

            void Refresh()
            {
                bool hasFridge = S.CanOpenFridge;
                double weight = shop.Fridge.WeightKg;
                var missing = hasFridge ? S.RestaurantMissingIngredients(shop, state, diningOnly: true) : Array.Empty<(string Name, bool InWarehouse)>();

                int ricePortions = (int)Math.Floor(S.KitchenRice(shop) * 4 + 1e-9);
                bool lowRice = hasFridge && state.RecipeMask != 0 && ricePortions is > 0 and <= 3 && missing.Count == 0;
                bool riceStored = shop.Locker.Food.RiceKg >= .25;
                pick = null;
                market = null;
                if (lowRice && !S.RequiredTutorialPaused)
                {
                    if (riceStored || S.Backpack.Food.RiceKg >= .25) pick = "rice";
                    else market = S.ShopSupplyMarketId("restaurant");
                }
                if (missing.Count > 0 && !S.RequiredTutorialPaused)
                {
                    foreach (var entry in missing)
                    {
                        string ingredient = GameSession.RecipeIngredients.FirstOrDefault(id => Ingredients.Get(id).Name == entry.Name);
                        bool rice = entry.Name == "大米";
                        if (!rice && ingredient == null) continue;
                        if (entry.InWarehouse || (rice ? S.Backpack.Food.RiceKg >= .25 : S.Backpack.Food.IngredientCount(ingredient) > 0))
                        { pick = rice ? "rice" : "ing:" + ingredient; break; }
                    }
                    if (pick == null && !S.HasKitchenStockToChill) market = S.ShopSupplyMarketId("restaurant");
                }
                action.text = GameText.Translate(market != null ? "去农贸市场" : pick != null ? "存入冰箱…" : "管理食材");
                bool empty = weight <= 1e-9;
                bool warning = !hasFridge || empty || lowRice || (missing.Count > 0 && !S.HasDiningDish(shop));
                Color surface = warning ? Ui.WarningSurface : Ui.PanelBg2;
                if (panel.color != surface)
                {
                    panel.color = surface;
                    Ui.FlatBorder(panel, warning ? Ui.Warn : Ui.FlatCardEdge);
                }
                string missingNames = string.Join(GameText.Translate("、"), missing.Select(item => GameText.Translate(item.Name)));
                string warehouseNames = string.Join(GameText.Translate("、"), missing.Where(item => item.InWarehouse).Select(item => GameText.Translate(item.Name)));
                title.text = GameText.Translate(!hasFridge ? "尚未摆放冰箱"
                    : empty ? (missing.Count > 0 ? GameText.Format("冰箱空了 · 缺 {0}", missingNames) : "冰箱空了")
                    : missing.Count > 0 ? GameText.Format("冰箱缺料 · {0}", missingNames)
                    : lowRice ? GameText.Format("大米只够 {0} 份炒饭", ricePortions) : "冰箱库存");
                detail.text = GameText.Translate(!hasFridge ? "摆好冰箱后，可从后仓移入食材。"
                    : lowRice && riceStored ? "后仓有大米，可直接移入冰箱。"
                    : lowRice && pick == null ? "农贸市场一袋米能做两份炒饭。"
                    : warehouseNames.Length > 0 ? GameText.Format("后仓有{0}，可直接移入冰箱。", warehouseNames)
                    : pick != null ? "背包里有食材，放入冰箱就能用。"
                    : missing.Count > 0 ? "缺料菜停售，补进冰箱后恢复供应。"
                    : FridgeLoadText(weight, S.CurrentFridgeLimitKg));
            }

            Refresh();
            _counterRefresh.Add(Refresh);
        }

        private void BuildRestaurantDrinkNotice(OwnedShop shop)
        {
            var kind = ShelfKinds.Get("drink");
            var notice = Line(C, "", 15, Ui.Dim);
            void Refresh()
            {
                bool displayed = shop.Sim.ShelfFillOf(kind).Goods.Any(line => line.Value > 0 && RetailProducts.IsDrink(line.Key));
                bool stocked = kind.GiftIds.Any(id => shop.Sim.Stock.GoodsCount(id) > 0);
                notice.text = GameText.Translate(displayed ? "饮料已上架 · 堂食顾客可加购"
                    : stocked ? "饮料有库存 · 暂未陈列到货架" : "饮料缺货 · 暂停堂食加购");
                notice.color = displayed ? Ui.Dim : Ui.Accent;
            }
            Refresh();
            _counterRefresh.Add(Refresh);
        }

        private void BuildRestaurantCounter(SpecialBusinessState state)
        {
            var shop = S.CurrentShop;
            BuildRestaurantStorageNotice(shop, state);
            BuildRestaurantDrinkNotice(shop);

            var fish = Ui.Size(Ui.Button(C, "", () => SelectTab(ShopTab.Orders), 16), -1, 36).GetComponentInChildren<Text>();
            var tablesHeader = Ui.Row(C, 25);
            var label = Ui.Size(Ui.Label(tablesHeader, GameText.Translate("餐桌"), 17), 0, 25, 1);
            label.fontStyle = FontStyle.Bold;
            var tableSummary = Ui.Size(Ui.Label(tablesHeader, "", 15, TextAnchor.MiddleRight, Ui.Dim), 240, 25);
            int tableCount = RestaurantCounterSlots(state);
            var orders = new DiningOrder[tableCount];
            var workers = new Dictionary<int, RestaurantWorker>();
            var refreshTables = new Action<DiningOrder, RestaurantWorker, bool, long>[tableCount];
            for (int table = 0; table < tableCount; table++)
                refreshTables[table] = BuildRestaurantTableSlot(state, table, RefreshTables);
            if (tableCount == 0) Line(C, GameText.Translate("暂无餐桌"), 16, Ui.Dim);
            RefreshTables();
            _refreshOpeningRestaurantTables = RefreshTables;
            _counterRefresh.Add(RefreshTables);

            void RefreshTables()
            {
                Array.Clear(orders, 0, orders.Length);
                int fishOrders = 0;
                foreach (var order in state.Orders)
                {
                    if (order.IsFishOrder) fishOrders++;
                    else if (!order.TableCleared && order.Table >= 0 && order.Table < orders.Length)
                        orders[order.Table] ??= order;
                }
                var next = state.Orders.Where(o => o.IsFishOrder && o.Stage == DiningStage.Waiting && o.DueAt > S.Clock.Now.TotalMinutes)
                    .OrderBy(o => o.DueAt).FirstOrDefault();
                string due = "";
                if (next != null)
                {
                    long minutes = next.DueAt - S.Clock.Now.TotalMinutes;
                    due = minutes > 1440 ? $" · {minutes / 1440} 天后交付" : minutes >= 60 ? $" · 还剩 {minutes / 60} 小时" : $" · 还剩 {minutes} 分钟";
                    if (minutes <= 1440 && S.RestaurantIngredientBlocker(shop, next) != null) due += " · 缺料";
                }
                var targets = MissingOrderFish(shop, state).Select(o => GameText.Translate(o.Fish.Name)).Distinct().ToArray();
                fish.text = targets.Length == 0 ? GameText.Format("查看鱼餐预订 · {0} 单", fishOrders) + due
                    : GameText.Format("鱼餐缺{0}", string.Join("、", targets)) + due.Replace(" · 缺料", "");
                tableSummary.text = GameText.Format("{0} / {1} 桌有订单", orders.Count(order => order != null), tableCount);
                var waiting = state.Orders.FirstOrDefault(o => o.WaitingForSeat || o.Takeaway);
                int awaitingPayment = S.RestaurantTablesAwaitingPayment(shop);
                if (waiting?.Takeaway == true)
                    tableSummary.text = GameText.Format("打包 · {0} · {1}", waiting.DishName,
                        waiting.Stage == DiningStage.Ready ? "待取餐" : waiting.Stage == DiningStage.Cooking ? "在锅里" : "已点餐");
                else if (waiting != null)
                    tableSummary.text = GameText.Format("等位 1 人 · {0}", waiting.Stage == DiningStage.Ready ? "已出锅" :
                        waiting.Stage == DiningStage.Cooking ? "正在做菜" : "已点餐");
                else if (awaitingPayment > 0) tableSummary.text += " · " + GameText.Format("{0} 桌待收款", awaitingPayment);
                workers.Clear();
                bool playerBusy = false;
                foreach (var worker in state.Workers)
                {
                    if (!worker.Busy) continue;
                    playerBusy |= worker.ActorId == GameSession.RestaurantPlayer;
                    if (!workers.ContainsKey(worker.OrderId)) workers.Add(worker.OrderId, worker);
                }
                long now = S.Clock.Now.TotalMinutes;
                for (int table = 0; table < orders.Length; table++)
                {
                    var order = orders[table];
                    RestaurantWorker assigned = null;
                    if (order != null) workers.TryGetValue(order.Id, out assigned);
                    refreshTables[table](order, assigned, playerBusy, now);
                }
            }
        }

        private int RestaurantCounterSlots(SpecialBusinessState state)
        {
            var shop = S.CurrentShop;
            int limit = GameSession.RestaurantTableLimit(shop.Sim.Size);
            int count = Math.Min(limit, GameSession.RestaurantTablesPlaced(shop));
            // Retain table orders that still need clearing after a layout change.
            foreach (var order in state.Orders)
                if (!order.IsFishOrder && !order.TableCleared && order.Table >= count && order.Table < limit)
                    count = order.Table + 1;
            return count;
        }

        private Action<DiningOrder, RestaurantWorker, bool, long> BuildRestaurantTableSlot(
            SpecialBusinessState state, int table, Action refresh)
        {
            // Keep each physical table's space reserved, including when it has no guest or action.
            var slot = Ui.Row(C, 70, 8);
            slot.name = "RestaurantTable_" + table;
            var layout = slot.GetComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(8, 8, 5, 5);
            layout.childForceExpandHeight = false;
            var surface = slot.gameObject.AddComponent<Image>();
            surface.color = Ui.PanelBg2;
            surface.raycastTarget = false;
            Ui.Round(surface);
            Ui.FlatBorder(surface, Ui.Edge);

            var icon = Ui.Size(Ui.Rect(slot, "DishPortrait"), 44, 44);
            var details = Ui.Size(Ui.Rect(slot, "TableDetails"), 0, 52, 1);
            Ui.VList(details, 1, 0);
            var title = Ui.Size(Ui.Label(details, "", 17), -1, 25);
            title.fontStyle = FontStyle.Bold;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            var status = Ui.Size(Ui.Label(details, "", 14), -1, 24);
            status.resizeTextForBestFit = true;
            status.resizeTextMinSize = 15;
            status.resizeTextMaxSize = 15;
            status.verticalOverflow = VerticalWrapMode.Truncate;
            var bar = Ui.Size(Ui.Rect(slot, "TableAction"), 148, 38);
            string tableName = GameText.Format("{0}号桌", table + 1);
            int recipe = -1;
            DiningOrder displayed = null;
            RestaurantJob job = RestaurantJob.None;
            bool cancel = false;
            string ingredientBlocker = null;
            var action = Ui.Button(bar, "", () =>
            {
                if (displayed == null) return;
                if (cancel)
                {
                    if (state.Workers.Any(w => w.Busy && w.ActorId == GameSession.RestaurantPlayer && w.OrderId == displayed.Id))
                        S.CancelPlayerRestaurantWork();
                }
                else if (job != RestaurantJob.None)
                {
                    bool guided = S.OpeningCounterTutorialPaused;
                    var requested = (displayed.Id, job);
                    bool started = _ctrl.RequestRestaurantWork(displayed.Id, job);
                    if (guided)
                    {
                        S.FocusOpeningCounterTutorial(false);
                        if (started)
                        {
                            _openingCounterPendingAction = requested;
                            S.Time.SetPaused(false);
                        }
                        else _openingCounterRejectedAction = requested;
                    }
                }
                refresh();
            }, 15, Ui.ButtonHot);
            _openingCounterButtons[table] = action;
            action.image.rectTransform.Fill();
            action.Tip(() => ingredientBlocker);
            var caption = action.GetComponentInChildren<Text>();

            return (order, assigned, playerBusy, now) =>
            {
                displayed = order;
                int currentRecipe = order?.Recipe ?? -1;
                if (currentRecipe != recipe)
                {
                    recipe = currentRecipe;
                    Ui.Clear(icon);
                    if (recipe >= 0) FillItemPortrait(icon, "recipe:" + recipe).Fill();
                }
                title.text = order == null ? tableName : tableName + " · " + RestaurantDishName(order) + " · " + GameText.Format("¥{0:N0}", order.Price);
                title.color = order == null ? Ui.Dim : Ui.TextColor;
                ingredientBlocker = order?.Stage == DiningStage.Waiting && assigned == null
                    ? S.RestaurantOrderIngredients(S.CurrentShop, order, GameText.Render).Blocker : null;
                status.text = ingredientBlocker == null ? RestaurantTableStatus(order, assigned, now) : GameText.Translate("等食材");
                status.color = ingredientBlocker != null ? Ui.Warn
                    : order == null || order.Stage == DiningStage.Eating ? Ui.Dim
                    : order.Stage == DiningStage.Burnt ? Ui.Warn
                    : order.Stage == DiningStage.Waiting ? Ui.Accent : Ui.Good;
                cancel = assigned?.ActorId == GameSession.RestaurantPlayer;
                var (nextJob, label) = order?.Stage switch
                {
                    DiningStage.Waiting => (RestaurantJob.Cook, "备料投锅"),
                    DiningStage.Cooking => (RestaurantJob.Serve, "出锅上菜"),
                    DiningStage.Ready => (RestaurantJob.Serve, "上菜"),
                    DiningStage.Burnt => (RestaurantJob.Clear, "倒掉重做"),
                    DiningStage.Checkout => (RestaurantJob.Clear, "收桌并收款"),
                    DiningStage.Completed or DiningStage.Left => (RestaurantJob.Clear, "收桌"),
                    _ => (RestaurantJob.None, "")
                };
                job = nextJob;
                caption.text = GameText.Translate(cancel ? "取消本次操作" : ingredientBlocker != null ? "备料不足" : label);
                bool ready = order?.Stage != DiningStage.Cooking || (now >= order.ReadyAt && now < order.BurnAt);
                bool available = cancel || (job != RestaurantJob.None && assigned == null && !playerBusy && ready && ingredientBlocker == null);
                Ui.SetButtonFill(action, cancel ? Ui.ButtonDanger : Ui.ButtonHot);

                action.interactable = available;
                action.gameObject.SetActive(cancel || job != RestaurantJob.None && assigned == null && ingredientBlocker == null);
            };
        }

        private string RestaurantTableStatus(DiningOrder order, RestaurantWorker assigned, long now)
        {
            if (order == null) return GameText.Translate("空桌");
            if (assigned != null)
            {
                string who = assigned.ActorId == GameSession.RestaurantPlayer ? GameText.Translate("你") : GameText.Translate(S.FindEmployee(assigned.ActorId)?.Person.Name ?? "员工");
                if (assigned.Carrying) return GameText.Format("{0} · 正在送往餐桌", who);
                string target = GameText.Translate(FurnitureCatalog.Get(assigned.Station)?.Name ?? "操作位置");
                return assigned.OperateUntil < 0
                    ? GameText.Format("{0} · 前往{1}", who, target)
                    : GameText.Format("{0} · 正在{1}", who, GameText.Translate(GameSession.RestaurantJobName(assigned.Job)));
            }
            return GameText.Translate(order.Stage switch
            {
                DiningStage.Waiting => "等待烹饪",
                DiningStage.Cooking => now < order.ReadyAt ? GameText.Format("烹饪中 · 还有{0}分钟熟", order.ReadyAt - now)
                    : GameText.Format("可出锅 · 距焦糊{0}分钟", Math.Max(0, order.BurnAt - now)),
                DiningStage.Ready => "已出锅 · 待上菜",
                DiningStage.Eating => "正在用餐",
                DiningStage.Checkout => "用餐完毕 · 待收桌收款",
                DiningStage.Completed => "已付款 · 待收桌",
                DiningStage.Burnt => "焦糊，需重做",
                _ => "顾客已离开"
            });
        }
        private static string RestaurantDishName(DiningOrder order)
        {
            string recipe = GameText.Translate(GameSession.RecipeNames[order.Recipe]);
            return order.Fish == null ? recipe : recipe + " + " + GameText.Translate(order.Fish.Name);
        }

        private void BuildSpecialPricing()
        {
            var state=S.SpecialBusiness(S.CurrentShop.Place.Id);
            if(S.RetailKind=="secondhand") { BuildUsedStock(C,pricingOnly:true); return; }
            _pricingShop = S.PlayerShop;
            Line(C,GameText.Translate("菜单与饮料定价"),20,Ui.Accent);
            var recipes = new Button[GameSession.RecipeNames.Length];
            for (int recipe = 0; recipe < recipes.Length; recipe++)
            {
                int selected = recipe;
                recipes[recipe] = Ui.Size(Ui.Button(C, "", () =>
                {
                    state.RecipeMask ^= 1 << selected;
                    RefreshRecipes();
                }, 16), -1, 40);
                ItemButtonPortrait(recipes[recipe], "recipe:" + recipe, 32);
            }
            void RefreshRecipes()
            {
                for (int recipe = 0; recipe < recipes.Length; recipe++)
                {
                    bool enabled = (state.RecipeMask & (1 << recipe)) != 0;
                    var button = recipes[recipe];
                    bool soldOut = enabled && (S.KitchenRice(S.CurrentShop) < .25 - 1e-9 ||
                        S.KitchenIngredientCount(S.CurrentShop, GameSession.RecipeIngredients[recipe]) == 0);
                    button.GetComponentInChildren<Text>().text = GameText.Format(soldOut ? "缺料停售 {0} · ¥{1:N0}" :
                        enabled ? "✓ 供应 {0} · ¥{1:N0}" : "暂停 {0} · ¥{1:N0}",
                        GameText.Translate(GameSession.RecipeNames[recipe]), Math.Round(GameSession.RecipePrices[recipe] * state.MenuMarkup));
                    Ui.SetButtonFill(button, Ui.SelectedButton(enabled && !soldOut));
                }
            }

            var refreshMenu = BuildMenuMarkupEditor(state, RefreshRecipes);
            var refreshDrinks = BuildRestaurantDrinkPricing();
            _refreshPricing = () => { RefreshRecipes(); refreshMenu(); refreshDrinks(); };
            _refreshPricing();
        }

        private Action BuildMenuMarkupEditor(SpecialBusinessState state, Action refreshRecipes)
        {
            string key = "menu:" + S.CurrentShop.Place.Id;
            var shop = S.PlayerShop;
            double Draft() => _multiplierDrafts.TryGetValue(key, out var previous) ? previous : state.MenuMarkup;
            double draft = Draft();
            var label = Line(C, "", 17, Ui.Good);
            Button save = null;
            void Preview()
            {
                label.text = GameText.Format("菜单售价 {0:0.0}× · 购买意愿 {1:0}%", draft, shop.MarkupPurchaseIntent(draft) * 100);
                if (save != null) save.interactable = Math.Abs(draft - state.MenuMarkup) > .001;
            }
            var slider = Ui.Slider(C, .8f, (float)PCShopSell.Core.Shop.ShopSettings.MaxMarkup, (float)draft, value =>
            {
                draft = Math.Round(value * 10) / 10;
                _multiplierDrafts[key] = draft;
                Preview();
            });
            slider.name = "MenuMarkupSlider";
            save = Ui.Size(Ui.Button(C, GameText.Translate("确认菜单售价"), () =>
            {
                state.MenuMarkup = draft;
                _multiplierDrafts.Remove(key);
                slider.SetValueWithoutNotify((float)draft);
                refreshRecipes();
                Preview();
            }, 17, Ui.ButtonHot, false), -1, 36);
            save.name = "SaveMenuMarkup";
            Line(C,GameText.Translate("供应开关即时生效，调整价格后请确认。"),14,Ui.Dim);
            return () =>
            {
                draft = Draft();
                slider.SetValueWithoutNotify((float)draft);
                Preview();
            };
        }
        private void BuildSpecialOrders()
        {
            var state=S.SpecialBusiness(S.CurrentShop.Place.Id);
            if(S.RetailKind=="secondhand")
            {
                CounterText(() => GameText.Format("累计成交 {0} 单 · 营业收入 {1}", state.Paid, state.RevenueAmount), 19, Ui.Accent);
                Line(C,GameText.Translate("收购与售出记录"),18,Ui.Accent);
                foreach (var item in state.Used.Where(i => i.Owned).Reverse())
                {
                    if (item.Sold) BuildUsedSale(C, item);
                    else Line(C, GameText.Format("{0} · {1} · 收购成本 ¥{2:N0}", UsedItemTitle(item), GameText.Translate(item.Listed ? "待售" : "处理中"), item.Cost), 16);
                }
                if(!state.Used.Any(i=>i.Owned))Line(C,GameText.Translate("暂无收购记录。"),16,Ui.Dim);
                return;
            }
            var fishOrders = state.Orders.Where(o => o.IsFishOrder).OrderBy(o => o.DueAt).ThenBy(o => o.Id).ToArray();
            Line(C, GameText.Format("鱼餐预订 {0} / {1}", fishOrders.Length, GameSession.RestaurantFishOrderLimit), 19, Ui.Accent);
            if (fishOrders.Length == 0) Line(C, GameText.Translate("当前没有鱼餐预订。"), 16, Ui.Dim);
            else Para(C, GameText.Translate("厨师会优先处理备料齐全、交期最早的预订。在岗员工会交付并收款。"), 15, Ui.Dim);
            foreach (var order in fishOrders) BuildFishOrder(state, order);
            if (fishOrders.Length == 0) return;
            var venue = S.City.HasPlace(GameSession.FishingVenueId) ? S.City.GetPlace(GameSession.FishingVenueId) : null;
            string stored = null;
            var source = Ui.Size(Ui.Button(C, "", () =>
            {
                if (stored != null) OpenKitchenStorage("ing:" + stored);
                else if (venue != null) { CloseAllWindows(); _ctrl.GoToPlace(venue); }
            }, 17, Ui.ButtonHot), -1, 40);
            var sourceLabel = source.GetComponentInChildren<Text>();
            void RefreshFishSource()
            {
                var missing = MissingOrderFish(S.CurrentShop, state).ToArray();
                stored = missing.FirstOrDefault(o => S.Backpack.Food.IngredientCount(o.FishId) > 0
                    || S.CurrentShop.Locker.Food.IngredientCount(o.FishId) > 0)?.FishId;
                sourceLabel.text = GameText.Translate(stored != null ? "打开冰箱" : "去钓鱼");
                source.gameObject.SetActive(missing.Length > 0 && (stored != null || venue != null));
            }
            RefreshFishSource();
            _counterRefresh.Add(RefreshFishSource);
        }

        private IEnumerable<DiningOrder> MissingOrderFish(OwnedShop shop, SpecialBusinessState state) =>
            state.Orders.Where(o => o.IsFishOrder && o.Fish != null && o.Stage == DiningStage.Waiting
                && o.DueAt > S.Clock.Now.TotalMinutes && S.RestaurantOrderIngredients(shop, o).MissingFish).OrderBy(o => o.DueAt);

        private void BuildFishOrder(SpecialBusinessState state, DiningOrder order)
        {
            var fish = order.Fish;
            ItemLabel(C, fish?.Id ?? "meal:fish", GameText.Format("{0} · ¥{1:N0} · 交付名望 +{2:0.##}", RestaurantDishName(order), order.Price, order.ReputationReward), 18, color: Ui.Accent);
            CounterText(() => order.DueAt - S.Clock.Now.TotalMinutes > 1440
                ? GameText.Format("{0} 前交付", new GameTimestamp(order.DueAt))
                : LocalizedOrderDeadline(order.DueAt, countdown: true), 15, Ui.Dim);
            var worker = state.Workers.FirstOrDefault(w => w.Busy && w.OrderId == order.Id);
            bool canWork = !state.Workers.Any(w => w.Busy && w.ActorId == GameSession.RestaurantPlayer);
            if (worker != null)
            {
                string who = worker.ActorId == GameSession.RestaurantPlayer ? GameText.Translate("你") : GameText.Translate(S.FindEmployee(worker.ActorId)?.Person.Name ?? "厨师");
                string progress = worker.OperateUntil < 0 ? GameText.Format("{0} · 正前往灶台", who)
                    : GameText.Format("{0} · 正在{1}", who, GameText.Translate(GameSession.RestaurantJobName(worker.Job)));
                Line(C, progress, 16, Ui.Good);
                return;
            }

            var row = Ui.Row(C, 36, 5);
            void Request(RestaurantJob job) { _ctrl.RequestRestaurantWork(order.Id, job); RebuildDock(); }
            var now = S.Clock.Now.TotalMinutes;
            switch (order.Stage)
            {
                case DiningStage.Waiting:
                    var cook = Ui.Size(Ui.Button(row, GameText.Translate("备料投锅"), () => Request(RestaurantJob.Cook), 16, Ui.ButtonBg), -1, 36, 1);
                    var marketId = S.ShopSupplyMarketId("restaurant");
                    Ui.Size(Ui.Button(row, GameText.Translate("拒绝预订"), () => { S.DeclineRestaurantFishOrder(order.Id); RebuildDock(); }, 16), -1, 36, 1);
                    var stock = Para(C, "", 15, Ui.Dim);
                    stock.transform.SetSiblingIndex(row.GetSiblingIndex());
                    void RefreshIngredients()
                    {
                        var (missing, missingFish) = S.RestaurantOrderIngredients(S.CurrentShop, order, GameText.Render);
                        bool packed = missingFish && S.Backpack.Food.IngredientCount(fish.Id) > 0;
                        bool inStore = missingFish && S.CurrentShop.Locker.Food.IngredientCount(fish.Id) > 0;
                        bool supplied = missingFish && marketId != null && S.CitySupplierRemaining(marketId, "produce:" + fish.Id) > 0;
                        stock.text = missing == null ? GameText.Translate("备料齐全")
                            : missing + (packed ? " 背包有货" : inStore ? " 后仓有货" : supplied ? " 农贸市场有售" : "");
                        stock.color = missing == null ? Ui.Good : Ui.Warn;
                        cook.gameObject.SetActive(missing == null);
                        cook.interactable = canWork && missing == null;
                    }
                    RefreshIngredients();
                    _counterRefresh.Add(RefreshIngredients);
                    break;
                case DiningStage.Cooking:
                    Ui.Size(Ui.Button(row, GameText.Translate(now < order.ReadyAt ? "烹饪中" : "出锅"), () => Request(RestaurantJob.Plate),
                        16, Ui.ButtonBg, canWork && now >= order.ReadyAt), -1, 36, 1);
                    break;
                case DiningStage.Ready:
                    var handIn = Ui.Size(Ui.Button(row, GameText.Translate("交付并收款"), () => { S.HandInRestaurantFishOrder(order.Id); RebuildDock(); },
                        16, Ui.ButtonHot), -1, 36, 1);

                    break;
                case DiningStage.Burnt:
                    Ui.Size(Ui.Button(row, GameText.Translate("焦糊 · 倒掉重做"), () => Request(RestaurantJob.Clear), 16, Ui.ButtonDanger, canWork), -1, 36, 1);
                    break;
            }
        }
    }
}
