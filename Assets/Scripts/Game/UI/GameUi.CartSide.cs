using System;
using PCShopSell.Game.Runtime;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Session;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    /// <summary>
    /// 买东西的统一版式：左边商品、右边固定宽度的购物车侧栏。
    /// 侧栏高度固定，里面“装进背包 / 叫车送”两块各自滚动，选多少东西都不会挤占商品列表。
    /// </summary>
    public sealed partial class GameUi
    {
        internal const float StoreWindowWidth = 1620;
        private const float StoreRosterWidth = 224;
        private const float CartSideWidth = 520;

        /// <summary>左右两栏：left 放商品，right 放购物车。</summary>
        private static void BuildStoreSplit(Transform host, out RectTransform left, out RectTransform right)
        {
            var split = Ui.Row(host, 100, 12);
            split.name = "StoreSplit";
            var splitSize = split.GetComponent<LayoutElement>();
            splitSize.flexibleHeight = 1; splitSize.minHeight = 300;
            var splitLayout = split.GetComponent<HorizontalLayoutGroup>();
            splitLayout.childForceExpandHeight = true;

            left = Ui.Rect(split, "StoreGoods");
            Ui.VList(left, 6, 0);
            var leftSize = Ui.Size(left, 0, -1, 1).GetComponent<LayoutElement>();
            leftSize.minWidth = 0;

            var side = Ui.FlatPanel(split, "CartSide", Ui.FlatBand).rectTransform;
            Ui.VList(side, 8, 12);
            var sideSize = Ui.Size(side, CartSideWidth, -1, 0).GetComponent<LayoutElement>();
            sideSize.minWidth = CartSideWidth; sideSize.flexibleWidth = 0;
            right = side;
        }

        private static void CompactProduct(Transform row, string itemKey, string name, double kg, string detail, bool registered,
            string head = null, Action inspect = null, string hoverText = null, bool separateDescription = false)
        {
            Transform product = row;
            Button inspectButton = null;
            if (inspect != null)
            {
                var cell = Ui.Row(row, row.GetComponent<LayoutElement>().preferredHeight, 10);
                cell.name = "InspectProduct_" + itemKey;
                var sizing = Ui.Size(cell, 0, -1, 1).GetComponent<LayoutElement>();
                sizing.minWidth = 0;
                var surface = cell.gameObject.AddComponent<Image>();
                surface.color = new Color(.74f, .53f, .19f, .26f);
                Ui.Round(surface);
                inspectButton = cell.gameObject.AddComponent<Button>();
                inspectButton.targetGraphic = surface;
                var colors = inspectButton.colors;
                colors.normalColor = new Color(1f, 1f, 1f, .01f);
                colors.highlightedColor = colors.selectedColor = Color.white;
                colors.pressedColor = new Color(1f, 1f, 1f, .75f);
                colors.fadeDuration = .08f;
                inspectButton.colors = colors;
                inspectButton.onClick.AddListener(() => inspect());
                product = cell;
            }
            ItemPortrait(product, itemKey);
            string weight = registered ? "" : GameText.Format("每件 {0:0.###} 千克", kg);
            string sub = head ?? (registered ? detail : weight);
            if (!string.IsNullOrEmpty(detail) && (!registered || head != null)) sub += " · " + detail;
            if (string.IsNullOrEmpty(sub) && registered) sub = GameText.Translate("登记为已购资产，不占背包或货车空间");
            Text label;
            if (separateDescription)
            {
                var caption = Ui.Size(Ui.Rect(product, "ProductCaption"), 0, -1, 1);
                string title = string.IsNullOrEmpty(weight) ? name : name + "　" + Ui.SecondaryText(weight);
                var heading = Ui.Label(caption, title, Ui.BodyTextSize);
                heading.rectTransform.Anchor(0, 1, 1, 1, 0, -29, 6, 3);
                heading.verticalOverflow = VerticalWrapMode.Truncate;
                label = Ui.Label(caption, string.IsNullOrWhiteSpace(detail) && registered ? sub : detail,
                    Ui.SecondaryTextSize, TextAnchor.UpperLeft, Ui.Dim);
                label.rectTransform.Anchor(0, 0, 1, 1, 0, 3, 6, 29);
            }
            else
            {
                label = Ui.Label(product, name + "\n" + Ui.SecondaryText(sub), Ui.BodyTextSize, TextAnchor.MiddleLeft);
                label.lineSpacing = 1f;
                var sizing = Ui.Size(label, 0, -1, 1).GetComponent<LayoutElement>();
                sizing.minWidth = 0;
            }
            label.verticalOverflow = VerticalWrapMode.Truncate;
            string tip = hoverText ?? (name + "\n" + sub);
            if (inspectButton == null) label.Tip(tip);
            else inspectButton.Tip(tip + "\n" + GameText.Translate("左键查看商品详情"));
        }

        private void OpenProductDetails(string key, string name, double kg, string price, string detail,
            int minimumOrder = 1, string warning = null)
        {
            int colon = key.IndexOf(':');
            string kind = colon < 0 ? "" : key.Substring(0, colon);
            string id = colon < 0 ? key : key.Substring(colon + 1);
            var facts = new List<string>();
            string use = detail;

            if (kind == "furn" && FurnitureCatalog.Get(id) is FurnitureDef furniture)
            {
                use = GameText.Translate(furniture.Description);
                if (id == FurnitureCatalog.HomeWorkbench) facts.Add(GameText.Translate("配送至所选住宅"));
                else if (furniture.IsHeavy) facts.Add(GameText.Translate("需用货车运送"));

                facts.Add(furniture.Slot == FurnitureSlot.Wall
                    ? GameText.Format("墙面摆放 · 宽 {0:0.##} 米", furniture.Width)
                    : GameText.Format("地面摆放 · 宽 {0:0.##} × 深 {1:0.##} 米", furniture.Width, furniture.Depth));
                var shops = FurnitureShops.For(furniture);
                if (shops.Length > 0)
                    facts.Add(GameText.Format("适用店型　{0}", shops.Length == FurnitureShops.AllKinds.Length
                        ? GameText.Translate("所有店型") : string.Join(GameText.Translate("、"), shops.Select(GameText.Translate))));

                if (furniture.Appeal > 0 && !furniture.Description.Contains("客流") && !furniture.Description.Contains("睡眠"))
                    facts.Add(GameText.Translate(furniture.ForShop ? "摆放后可提升门店客流" : "摆在住处可略微提高睡眠质量"));
            }
            else if ((kind == "part" || kind == "") && PartCatalog.Exists(id))
            {
                var part = PartCatalog.Get(id);
                use = GameText.Translate(part.Category switch
                {
                    PartCategory.Cpu => "用于装机，需选用同接口的主板。",
                    PartCategory.Motherboard => "用于连接整机配件，需选用同接口的 CPU。",
                    PartCategory.Memory => "整机装配需要一件内存。",
                    PartCategory.Gpu => "整机装配需要一张显卡。选电源时要计入显卡和 CPU 的功耗。",
                    PartCategory.Storage => "整机装配需要一块硬盘，用于存放系统和数据。",
                    _ => "为整机供电。额定功率至少应覆盖 CPU 与显卡功耗之和，再留出 100 瓦。"
                });
                facts.Add(GameText.Translate(PartCatalog.CategoryName(part.Category)) + " · " + GameText.Translate(PartCatalog.TierName(part.Tier)));
                if (!string.IsNullOrEmpty(part.Socket)) facts.Add(GameText.Format("接口 {0}", part.Socket));
                if (part.Watts > 0)
                    facts.Add(GameText.Format(part.Category == PartCategory.PowerCase ? "额定功率 {0} 瓦" : "功耗 {0} 瓦", part.Watts));
            }
            else if (kind == "outfit" && Outfits.Get(id) is OutfitDef outfit)
            {
                use = GameText.Translate(outfit.Description) + "\n" + GameText.Translate("购买后在个人衣柜中换穿。");
                facts.Add(GameText.Format("适温 {0:0.#}—{1:0.#}℃ · 魅力 +{2}", outfit.ComfortMinC, outfit.ComfortMaxC, outfit.CharmBonus));
            }
            else if ((kind is "gift" or "wholesale" or "expo" || key == "rice")
                && Gifts.Get(key == "rice" ? "produce:rice" : id) is GiftDef goods)
            {
                use = GameText.Translate(goods.Description);
                var ingredient = Ingredients.GetRiceCookerRecipe(goods.IngredientId);
                if (ingredient != null) facts.Add(GameText.Format("电饭锅食谱　{0}", GameText.Translate(ingredient.DishName)));
                if (goods.ShelfDays > 0) facts.Add(GameText.Format("保鲜 {0} 天", goods.ShelfDays));
                if (ShelfKinds.ForGift(goods.Id) is ShelfKind shelf) facts.Add(GameText.Format("货架品类　{0}", GameText.Translate(shelf.Name)));
                if (kind == "expo") facts.Add(GameText.Translate("本届每款限购 5 件"));
            }

            string summary = GameText.Format("单价 {0}", price);
            if (kg > 0) summary += " · " + GameText.Format("每件 {0:0.###} 千克", kg);
            if (minimumOrder > 1) summary += " · " + GameText.Format("{0} 件起订", minimumOrder);

            OpenWindow("商品详情", 570, 340, w =>
            {
                var header = Ui.Row(w.Content, 84, 12);
                ItemPortrait(header, key, 76);
                var caption = Ui.Rect(header, "ProductCaption");
                Ui.Size(caption, 0, -1, 1);
                Ui.VList(caption, 4, 0).childAlignment = TextAnchor.MiddleLeft;
                Para(caption, GameText.Translate(name), 25).fontStyle = FontStyle.Bold;
                Para(caption, summary, 17, Ui.Good);
                if (!string.IsNullOrWhiteSpace(use)) Para(w.Content, use, 20);
                if (facts.Count > 0) Para(w.Content, string.Join("\n", facts), 17, Ui.Dim);
                if (!string.IsNullOrEmpty(warning)) Para(w.Content, GameText.Translate(warning), 17, Ui.Warn);
            }, allowDuringOpeningMeal: true, fitContent: true, animateOpen: false);
        }

        private RectTransform CartGroup(Transform parent, string name, string title, string info, Color edge, float? fill, bool over, out RectTransform list)
        {
            var box = Ui.FlatPanel(parent, name, Ui.PanelBg).rectTransform;
            Ui.VList(box, 4, 6);
            var boxSize = Ui.Size(box, -1, -1).GetComponent<LayoutElement>();
            boxSize.flexibleHeight = 1; boxSize.minHeight = 110;
            var head = Ui.Row(box, 28, 8);
            Ui.Size(Ui.Label(head, "<b>" + title + "</b>", 18, TextAnchor.MiddleLeft, edge == Ui.FlatHotEdge ? Ui.Accent : Ui.Good), -1, 28);
            if (fill.HasValue) Ui.Bar(head, fill.Value, over ? Ui.Warn : Ui.Good, 110, 10);
            Ui.Size(Ui.Label(head, info, 15, TextAnchor.MiddleRight, over ? Ui.Warn : Ui.Dim), -1, 28, 1);
            list = GoodsList(box, 60);
            return box;
        }

        private void CartSideLine(Window w, RectTransform list, CartLine line, double amount, double kg, string moveText, double moveMax, Func<double, bool> move, Func<double, bool> remove)
        {
            var row = Ui.Row(list, 54, 6);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            row.name = "CartLine_" + line.Key + (moveText == "改叫车" ? "_bag" : "_truck");
            ItemPortrait(row, line.Key, 42);
            string amountText = line.ByWeight ? $"{amount:0.##} 千克" : line.Key.StartsWith("ing:") ? $"{kg:0.##} 千克" : $"×{amount:0}";
            string price = line.UnitPrice != null ? " · " + line.UnitPrice().Scale(amount) : "";
            var label = Ui.Label(row, $"{line.Name} <color=#80551F>{amountText}</color>\n" + Ui.SecondaryText($"{kg:0.###} 千克{price}"),
                Ui.BodyTextSize, TextAnchor.MiddleLeft);
            label.verticalOverflow = VerticalWrapMode.Truncate;
            Ui.Size(label, -1, -1, 1); { var le = label.GetComponent<LayoutElement>(); le.minWidth = 0; le.preferredWidth = 0; }
            if (!line.HomeDeliveryOnly)
                HoldButton(w, row, moveText, Ui.ButtonBg, moveMax, line.ByWeight ? "千克" : "件", move, 78, refreshQuantity: true);
            Ui.Size(Ui.Button(row, GameText.Translate("移除"), () =>
            {
                if (remove(amount)) w.RequestQuantityRebuild(false);
            }, 15, Ui.ButtonSecondary), 58, 34);
        }

        // Suggestions only fill an empty cart. The player can adjust quantities and freight before paying.
        private void OpeningCartSuggestions(Window w, RectTransform side)
        {
            if (S.AtMall && (!S.QuestCompleted("mall")
                || S.MyShopCount == 2 && S.CurrentShop == S.MyShops[1] && S.EarlyBranchGuide(null)?.Target == QuestTarget.Mall))
            {
                var missing = S.MissingOpeningFurniture();
                if (missing.Length == 0) return;
                var items = missing.Select(FurnitureCatalog.Get).ToArray();
                if (items.Any(item => item == null || item.Starter || item.Honor)) return;
                Line(side, "开店还缺这几样", 20, Ui.Accent);
                foreach (var item in items)
                {
                    var row = Ui.Row(side, 56, 8);
                    ItemPortrait(row, "furn:" + item.Id, 50);
                    Ui.Size(Ui.Label(row, item.Name + "    " + item.Price, 18), -1, 54, 1);
                }
                var total = Money.FromCents(items.Sum(i => i.Price.Cents));
                Ui.Size(Ui.Button(side, "把缺的加入购物车   ·   " + total, () =>
                {
                    if (S.Cart.Count != 0) return;
                    foreach (var id in missing) S.CartAddFurniture(id, S.RetailKind);
                    w.RequestQuantityRebuild(false);
                }, 18, Ui.ButtonHot), -1, 52).name = "PrepareFixtures";
                Para(side, "数量和配送可以再改，结账时才扣款。", 16, Ui.Dim);
                return;
            }

            if (S.CurrentPlace?.Kind != PCShopSell.Core.World.PlaceKind.Wholesaler || !S.IsWholesalerOpen ||
                S.OpeningPartFilter is not string category) return;
            var market = S.PurchaseDestination(S.CurrentPlace);
            var part = PartCatalog.All.Where(p => PartCatalog.CategoryName(p.Category) == category
                    && S.StallSells(market, p) && S.StallRemaining(market, p) > 0)
                .OrderBy(p => S.StallPrice(market, p).Cents).FirstOrDefault();
            if (part == null) return;
            Money cost = S.StallPrice(market, part), price = S.PlayerShop.PriceOf(part);
            Line(side, "第一批" + category + "，进多少？", 21, Ui.Accent);
            var itemRow = Ui.Row(side, 86, 10);
            ItemPortrait(itemRow, GameSession.StallCartKey(part), 78);
            Ui.Size(Ui.Label(itemRow, part.Name + "\n进价 " + cost + "  /  店内标价 " + price, 18), -1, 84, 1);
            Line(side, "每卖一件，差价 " + (price - cost) + "（未计运费）", 16, Ui.Good);
            int left = S.StallRemaining(market, part);
            Batch(1, "试试水", "少占用现金，卖完再补。");
            if (left > 1) Batch(Math.Min(4, left), "多备几件", "多留几件给后来的顾客，没卖完会压货。");
            Para(side, "也可以从左侧自由挑型号。加入后还能调整数量和配送。", 16, Ui.Dim);

            void Batch(int count, string title, string hint)
            {
                Ui.Size(Ui.Button(side, $"{title}    ×{count}    ·    {cost * count}", () =>
                {
                    if (S.Cart.Count == 0 && S.CartAddStall(market, part, count))
                        w.RequestQuantityRebuild(false);
                }, 19, Ui.ButtonBg), -1, 50).name = "PrepareBatch_" + count;
                Line(side, hint, 16, Ui.Dim);
            }
        }

        private void CartSidebar(Window w, RectTransform side, bool defaultToShop)
        {
            var head = Ui.Row(side, 34, 8);
            int kinds = S.Cart.Count;
            Ui.Size(Ui.Label(head, kinds == 0 ? "<b>购物车</b>　还是空的"
                : $"<b>购物车</b>　{kinds} 样 · {S.CartKg:0.##} 千克", 20, TextAnchor.MiddleLeft, Ui.Accent), -1, -1, 1);
            if (kinds > 0) Ui.Size(Ui.Button(head, GameText.Translate("清空"), () => { S.ClearCart(); RefreshCart(); }, 15, Ui.ButtonSecondary), 64, 30);

            bool physical = S.Cart.Any(l => !l.Registered);
            double truckKg = S.CartTruckKg;
            var quote = S.QuoteCart(defaultToShop);
            if (kinds == 0)
            {
                if (S.StreetOpening && S.HasShop) OpeningCartSuggestions(w, side);
                Ui.Rect(side, "CartEmptySpace").gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            }
            else
            {
                var registered = S.Cart.Where(l => l.Registered).ToArray();
                if (registered.Length > 0)
                {
                    CartGroup(side, "CartAssets", "登记为资产", "不占背包或货车", Ui.FlatCardEdge, null, false, out var assetList);
                    foreach (var item in registered)
                    {
                        var line = item; var row = Ui.Row(assetList, 50, 6);
                        row.name = "CartLine_" + line.Key + "_asset";
                        ItemPortrait(row, line.Key, 40);
                        var label = Ui.Label(row, $"{line.Name} <color=#80551F>×{line.Amount:0.##}</color>\n" + Ui.SecondaryText(line.Price.ToString()),
                            Ui.BodyTextSize, TextAnchor.MiddleLeft);
                        label.verticalOverflow = VerticalWrapMode.Truncate;
                        Ui.Size(label, -1, -1, 1); { var le = label.GetComponent<LayoutElement>(); le.minWidth = 0; le.preferredWidth = 0; }
                        Ui.Size(Ui.Button(row, GameText.Translate("移除"), () =>
                        {
                            if (S.RemoveFromCart(line.Key, line.Amount)) RefreshCart();
                        }, 15, Ui.ButtonSecondary), 58, 34);
                    }
                }
                if (physical)
                {
                    double bagKg = S.CartBagKg, free = S.FreeKg;
                    bool over = bagKg > free + 1e-9;
                    var bag = CartGroup(side, "CartBag", S.Cart.Any(l => l.InBag > 0 && l.Key.StartsWith("part:")) ? "随身 · 到店需入库" : "装进背包", $"{bagKg:0.##} / {free:0.##} 千克", Ui.FlatCardEdge,
                        free <= 0 ? (bagKg > 0 ? 1 : 0) : (float)(bagKg / free), over, out var bagList);
                    int cars = quote.cars;
                    var truck = CartGroup(side, "CartTruck", "叫车送",
                        truckKg > 1e-9 ? $"{truckKg:0.##} 千克 → {(cars < 0 ? "一车装不下" : cars == 0 ? "装上刚叫的车" : cars + " 辆面包车")}" : "（没有）",
                        Ui.FlatHotEdge, null, false, out var truckList);
                    foreach (var l in S.Cart.Where(x => !x.Registered).ToList())
                    {
                        var line = l;
                        if (line.InBag > 1e-9)
                            CartSideLine(w, bagList, line, line.InBag, line.BagKg, "改叫车", line.InBag, n => S.CartToTruck(line.Key, n), n => S.CartToTruck(line.Key, n) && S.RemoveFromCart(line.Key, n));
                        if (line.ByTruck > 1e-9)
                            CartSideLine(w, truckList, line, line.ByTruck, line.TruckKg, "放背包", line.ByTruck, n => S.CartToBag(line.Key, n), n => S.RemoveFromCart(line.Key, n));
                    }
                    if (bagKg <= 1e-9) Para(bagList, "新购商品默认优先放背包。", 14, Ui.Dim);
                    var destRow = Ui.Row(side, 34, 8);
                    if (truckKg > 1e-9)
                    {
                        Ui.Size(Ui.Label(destRow, GameText.Translate("送到"), 16, TextAnchor.MiddleLeft, Ui.Dim), 40);
                        Ui.Size(CourierDestinationButton(destRow, w, quote.destination, 15, quote.residence, RefreshCart), -1, 32, 1);
                        Ui.Size(Ui.Label(destRow, $"约 {quote.minutes} 分钟", 14, TextAnchor.MiddleRight, Ui.Dim), 80);
                    }
                    else Ui.Size(Ui.Label(destRow, "全部自己背走，不叫车。", 15, TextAnchor.MiddleLeft, Ui.Dim), -1, -1, 1);
                    var quick = Ui.Row(side, 32, 8);
                    AddDeliveryAction("CartPackWhatFits", "背得动的放背包", S.CartFillBag);
                    AddDeliveryAction("CartShipAll", "全部叫车", S.CartAllToTruck);

                    void AddDeliveryAction(string name, string caption, Action action)
                    {
                        var button = Ui.Button(quick, caption, () => { action(); RefreshCart(); }, 15, Ui.PendingSurface);
                        button.name = name;
                        Ui.UseCaptionInk(button, Ui.Accent);
                        Ui.FlatBorder(button.image, Ui.FlatHotEdge);
                        Ui.Size(button, -1, 32, 1);
                    }
                }
            }

            Money goods = quote.goods;
            Money freight = quote.cars > 0 ? quote.fee * quote.cars : Money.Zero;
            string freightText = !physical || truckKg <= 1e-9 ? "运费 ¥0"
                : quote.cars > 0 ? $"运费 {freight}（{quote.cars} 辆 × {quote.fee}）"
                : quote.cars == 0 ? "运费 ¥0（装上刚叫的车）" : "运费：有一件一车装不下";
            var bill = Ui.Row(side, 40, 8);
            bill.name = "CartBill";
            Ui.Size(Ui.Label(bill, $"货款 {goods}　{freightText}", 15, TextAnchor.MiddleLeft, Ui.Dim), -1, 40, 1);
            Ui.Size(Ui.Label(bill, $"<b>{goods + freight}</b>", 28, TextAnchor.MiddleRight, Ui.Accent), 190, 40);

            string why = quote.blocker;
            var checkout = Ui.Button(side, why ?? $"结账 · {goods + freight}", () => CheckoutCart(w, defaultToShop),
                why == null ? 22 : 15, Ui.ButtonHot, why == null);

            checkout.name = "CartCheckout";
            Ui.Size(checkout, -1, 54);

            void RefreshCart() => w.RequestQuantityRebuild(false);
        }
    }
}
