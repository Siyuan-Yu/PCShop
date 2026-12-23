using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Home;
using PCShopSell.Core.Shop;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    /// <summary>货架与展示台的陈列、售价和店内取放。</summary>
    public sealed partial class GameUi
    {
        private static Color ShelfRailColor => Ui.WoodBoard;

        private static void ShelfBoard(Transform parent, float height = 15)
        {
            var board = Ui.Size(Ui.WoodPanel(parent, "ShelfRail", ShelfRailColor), -1, height).rectTransform;
            Ui.Trim(board, "ShelfBevel", Ui.WoodBack, 0, top: true);
            Ui.Trim(board, "ShelfEdge", Ui.ShelfChannel, 0);
        }

        private static void ShelfBacking(RectTransform row)
        {
            var back = Ui.WoodPanel(row, "ShelfBack", Ui.WoodBack);
            back.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            back.rectTransform.Fill();
            back.transform.SetAsFirstSibling();
            Ui.Trim(back.rectTransform, "ShelfRecess", Ui.WoodBoard, 0, top: true);
        }

        private static string ShelfMarketMovement(double? change)
        {
            string movement = change.HasValue ? PriceMovement(change.Value) : "—";
            string text = change.HasValue && movement == "—" ? GameText.Translate("行情持平") : GameText.Format("行情 {0}", movement);
            Color color = change.HasValue ? PriceMovementColor(change.Value) : Ui.Dim;
            return $"<size=15><color=#{ColorUtility.ToHtmlStringRGB(color)}> · {text}</color></size>";
        }

        private static Sprite _circle;

        private static Sprite CircleSprite()
        {
            if (_circle != null) return _circle;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(n / 2f - d)));
            }
            tex.Apply();
            _circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _circle;
        }

        // ---------- 货架 ----------

        /// <summary>走到货架前按 F，可查看陈列商品、调价或更换品类。</summary>
        public void OpenShelfWindow(int layoutIndex)
        {
            int page = 0;
            string previousKind = null;
            OpenCompactWindow("货架", 1240, w =>
            {
                if (layoutIndex < 0 || layoutIndex >= S.ShopLayout.Count) { w.Close(); return; }
                ShopSimulation shop = S.PlayerShop;
                ShelfKind kind = S.ShelfKindAt(layoutIndex);
                if (previousKind != kind?.Id) { previousKind = kind?.Id; page = 0; }
                void ChangePage(int value) { page = value; w.Rebuild(); }

                RectTransform head = Ui.Row(w.Content, 44, 8);
                FurnitureDef shelf = FurnitureCatalog.Get(S.ShopLayout[layoutIndex].Id);
                var fill = kind == null ? null : shop.ShelfFillAt(layoutIndex, kind) ?? new ShelfFill(kind, shelf.ShelfKg, shelf.ShelfItems);
                string market = kind == null || kind.Id == "secondhand" ? ""
                    : kind.IsParts ? ShelfMarketMovement(PartShelfMarketChange(kind.Category)) : "  |  " + GameText.Translate("行情较昨日");
                string title = kind == null
                    ? "<b>" + GameText.Translate("这个货架还空着") + "</b>\n<size=15>" + GameText.Format("最多 {0} 件 · {1:0} 千克", shelf.ShelfItems, shelf.ShelfKg) + "</size>"
                    : "<b>" + GameText.Translate(kind.Name) + "</b>\n<size=15>" + GameText.Format("本架 {0:0.##}/{1:0} 千克 · {2}/{3} 件", fill.UsedKg, fill.CapacityKg, fill.Total, fill.CapacityItems) + (fill.Full ? " · " + GameText.Translate("已满") : "") + "</size>" + market;
                Ui.Size(Ui.Label(head, title, 19, TextAnchor.MiddleLeft), 0, -1, 1);
                if (kind != null && kind.Id != "secondhand")
                    Ui.Size(HelpLink(head, "调价说明", "长按加减号可加速。调价时可预览购买意愿，确认后生效。"), 152, 36);
                Ui.Size(Ui.Button(head, GameText.Translate(kind == null ? "选择摆什么" : "换品类"), () => OpenShelfKindChooser(layoutIndex, w), 17, kind == null ? Ui.ButtonHot : Ui.ButtonBg), 138, 36);
                if (kind == null)
                {
                    Line(w.Content, GameText.Translate("选好品类后，从后仓自动上架。"), 17, Ui.Dim);
                    return;
                }

                if (kind.Id == "secondhand")
                {
                    BuildUsedStock(w.Content, w, true, displayed: fill.Resale.Select(o => o.Id).ToArray(), shelfPage: page, changeShelfPage: ChangePage);
                    return;
                }
                if (kind.IsParts) BuildPartShelfBody(w, kind, fill);
                else BuildGoodsShelfBody(w, kind, fill, page, ChangePage);
            });
        }

        private void OpenCompactWindow(string title, float width, System.Action<Window> build)
        {
            OpenWindow(title, width, 690, w =>
            {
                build(w);
                if (w.Closed) return;
                LayoutRebuilder.ForceRebuildLayoutImmediate(w.Content);
                var panel = (RectTransform)w.Content.parent;
                panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                    Mathf.Max(185, Mathf.Ceil(LayoutUtility.GetPreferredHeight(w.Content) + 54)));
                w.Fitter.Fit();
            }, scrollContent: false);
        }

        private static void BuildCompactPageControls(Transform parent, int page, int pages, System.Action<int> change)
        {
            if (pages <= 1) return;
            var row = Ui.Row(parent, 34, 8);
            Ui.Size(Ui.Button(row, GameText.Translate("上一页"), () => change(page - 1), 16, interactable: page > 0), 106);
            Ui.Size(Ui.Label(row, $"{page + 1} / {pages}", 16, TextAnchor.MiddleCenter), 0, -1, 1);
            Ui.Size(Ui.Button(row, GameText.Translate("下一页"), () => change(page + 1), 16, interactable: page + 1 < pages), 106);
        }

        /// <summary>选这个货架摆哪一类货：一个小窗口，点哪类就是哪类。owner 是从货架窗口打开的就一起刷新。</summary>
        public void OpenShelfKindChooser(int layoutIndex, Window owner = null)
        {
            bool guided = owner == null && S.OpeningShelfTutorialPaused && S.OpeningShelfStockVisited;
            var guidedKind = guided ? S.OpeningShelfTutorialKind() : null;
            bool drinks = S.RetailKind == "restaurant" && S.ShelvesOfKind("drink") == 0 && S.ShelfKindAt(layoutIndex) == null;
            var (configured, total, hasShopCategory) = guided ? S.OpeningShelfProgress() : default;
            bool requireShopCategory = guided && !hasShopCategory && configured >= total - 1;
            string group=guidedKind?.BrowseGroup??S.ShelfKindAt(layoutIndex)?.BrowseGroup??(S.RetailKind=="computer"?"电脑配件":S.RetailKind=="clothing"?"服装":S.RetailKind=="models"?"模型手办":S.RetailKind==PetShopCatalog.ShopKind?"宠物用品":"零售商品");
            OpenCompactWindow("这个货架摆什么", 1000, w =>
            {
                if (guided)
                {
                    _openingShelfChooser = w;
                    _openingShelfKindOption = null;
                }
                var shop=S.PlayerShop;var current=S.ShelfKindAt(layoutIndex);
                int displaced = current == null ? 0 : shop.ShelfFillAt(layoutIndex, current)?.Total ?? 0;
                string help = requireShopCategory ? GameText.Translate("至少一架要陈列本店主营商品，请从可用品类中选择。")
                    : GameText.Translate("先选大类，再选具体品类；所有店都能混合陈列，后仓现货会自动摆上来。");
                if (!guided && displaced > 0)
                    Line(w.Content, $"换品类将撤下本架 {current.Name} ×{displaced}，未重新上架的货会留在后仓。", 16, Ui.Warn);
                else Line(w.Content, drinks ? "饮料上架后，堂食客人可以加购。" : help, 15, Ui.Dim);
                var groups=Ui.Row(w.Content,38,6);
                Button firstGroup = null;
                foreach(string name in drinks ? new[]{"全部"} : new[]{"全部","服装","电脑配件","模型手办","宠物用品","零售商品"})
                {
                    string choice=name;
                    var button=Ui.Size(Ui.Button(groups,GameText.Translate(choice),()=>{drinks=false;group=choice;w.Rebuild();},16,Ui.SelectedButton(group==choice)),-1,38,1);
                    button.name="ShelfGroup_"+choice;
                    firstGroup ??= button;
                }
                void Pick(string id)
                {
                    if(!S.SetShelfKind(layoutIndex,id))return;
                    w.Close();owner?.Rebuild();RebuildDock();
                    if (guided) RefreshOpeningTutorialHandoff();
                }
                foreach(var section in ShelfKinds.Available.Where(k=>drinks ? k.Id=="drink" : group=="全部" || k.BrowseGroup==group).GroupBy(k=>k.BrowseGroup))
                {
                    const int columns = 5;
                    Line(w.Content, GameText.Translate(section.Key), 16, Ui.Accent);
                    RectTransform row=null;int n=0;
                    foreach(var kind in section)
                    {
                        var option=kind;
                        if(n++ % columns == 0)row=Ui.Row(w.Content, 56, 6);
                        int count=kind.Id=="secondhand"?S.SpecialBusiness(S.CurrentShop.Place.Id).Used.Count(i=>i.Owned&&!i.Sold):kind.IsParts?PartCatalog.InCategory(kind.Category).Sum(p=>shop.Stock.CountAll(p)):kind.GiftIds.Sum(id=>shop.Stock.GoodsCount(id));
                        int shelves=S.ShelvesOfKind(kind.Id);
                        string info=GameText.Format("在库 {0} 件 · {1}", count, shelves == 0 ? GameText.Translate("尚未陈列") : GameText.Format("{0} 个货架", shelves));
                        if (count == 0 && displaced > 0 && kind.Id != current.Id) info = "无库存 · 换后空架";
                        bool available = !requireShopCategory || S.OpeningShelfMatchesShop(kind);
                        bool highlighted = guidedKind?.Id == kind.Id;
                        string name = GameText.Translate(kind.Name) + (current?.Id == kind.Id ? " ✓" : "");
                        var button=Ui.Size(Ui.Button(row,$"<b>{name}</b>\n{Ui.SecondaryText(info)}",()=>Pick(option.Id),17,
                            Ui.SelectedButton(drinks || (guided ? highlighted : current?.Id == kind.Id)), available),0,-1,1);
                        button.name="ShelfKind_"+kind.Id;
                        if (guided && available && (highlighted || _openingShelfKindOption == null))
                            _openingShelfKindOption = button;
                    }
                    for (int i = n % columns; i > 0 && i < columns; i++)
                        Ui.Size(Ui.Rect(row, "Pad"), 0, -1, 1);
                }
                var actions=Ui.Row(w.Content,46,8);
                Ui.Size(Ui.Button(actions,GameText.Translate("清空这个货架"),()=>Pick(null),17,Ui.ButtonSecondary,current!=null && !guided),-1,46,1);
                Ui.Size(Ui.Button(actions,"取消",w.Close,17, Ui.ButtonSecondary),160,46);
                if (guided) _openingShelfKindOption ??= firstGroup;
            });
        }

        private double? PartShelfMarketChange(PartCategory category)
        {
            var today = S.CurrentMarketPriceSnapshot;
            var yesterday = S.PriceDays.FirstOrDefault(day => day.Day == today.Day - 1);
            int group = System.Array.IndexOf(PartCatalog.Categories, category);
            return group >= 0 ? ComparePrice(today, yesterday, group) : null;
        }

        private void BuildPartShelfBody(Window w, ShelfKind kind, ShelfFill fill)
        {
            ShopSimulation shop = S.PlayerShop;
            var parts = PartCatalog.InCategory(kind.Category).OrderBy(p => p.Tier).ToArray();
            var frame = Ui.FlatPanel(w.Content, "PartShelf", Ui.WoodBoard, Ui.FlatWellEdge);
            Ui.VList(frame.rectTransform, 0, 5);
            var slots = parts.Select(part => (part, count: fill.PartCount(part))).ToArray();
            bool hasStock = slots.Any(slot => slot.count > 0);
            var display = Ui.Row(frame.transform, hasStock ? 120 : 56, 3);
            ShelfBacking(display);
            if (hasStock)
            {
                foreach (var slot in slots)
                    BuildPartShelfDisplay(display, slot.part, slot.count);
            }
            else
                Ui.Size(Ui.Label(display, GameText.Translate("暂无陈列"), 16, TextAnchor.MiddleCenter, Ui.Dim), 0, -1, 1);

            ShelfBoard(frame.transform);
            if (!hasStock) return;

            var tags = Ui.Row(frame.transform, 115, 8);
            var channel = tags.gameObject.AddComponent<Image>();
            channel.color = Ui.ShelfChannel;
            channel.raycastTarget = false;
            tags.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(5, 5, 4, 5);
            Ui.Trim(tags, "PriceChannelTop", Ui.WoodBack, 1, top: true);
            Ui.Trim(tags, "PriceChannelLip", Ui.WoodBack, 1);
            foreach (var slot in slots)
                BuildPartShelfPrice(w, tags, slot.part, shop, slot.count);
        }

        private static void BuildPartShelfDisplay(Transform parent, PartDef part, int count)
        {
            var slot = Ui.Size(Ui.Rect(parent, "PartShelfSlot"), 0, -1, 1);
            var separator = Ui.WoodPanel(slot, "ShelfPartition", Ui.WoodBoard);
            separator.rectTransform.Anchor(1, 0, 1, 1, -3, 0, 0, 0);
            if (count == 0) return;

            FillItemPortrait(slot, part.Id).Anchor(.5f, 0, .5f, 0, -50, 0, -50, -100);

            var quantity = Ui.FlatPanel(slot, "ShelfQuantity", Ui.ButtonBg, Ui.FlatButtonEdge);
            quantity.rectTransform.Anchor(1, 1, 1, 1, -73, -32, 12, 6);
            Ui.Label(quantity.transform, $"×{count}", 15, TextAnchor.MiddleCenter, Ui.Accent).rectTransform.Fill(2);
        }

        private void BuildPartShelfPrice(Window w, Transform parent, PartDef part, ShopSimulation shop, int count)
        {
            if (count == 0)
            {
                Ui.Size(Ui.Rect(parent, "EmptyShelfTag"), 0, -1, 1);
                return;
            }

            var tag = Ui.Size(Ui.PaperPanel(parent, "ShelfLabel"), 0, -1, 1).rectTransform;
            var name = Ui.Label(tag, GameText.Translate(part.Name), 17, TextAnchor.MiddleLeft);
            name.fontStyle = FontStyle.Bold;
            name.rectTransform.Anchor(0, 1, 1, 1, 10, -25, 10, 3);
            Ui.Label(tag, GameText.Format("{0} · 每件 {1:0.##} 千克", GameText.Translate(PartCatalog.TierName(part.Tier)), PartUnitKg(part)), 14,
                TextAnchor.MiddleLeft, Ui.Dim).rectTransform.Anchor(0, 1, 1, 1, 10, -44, 10, 24);
            ShelfSaleTag(w, tag, part.Id, shop.PriceOf(part).Yuan,
                shop.PartPriceRange(part), value => shop.PartPurchaseIntentAtPrice(part, value),
                value => shop.SetPartSalePrice(part, value)).Anchor(0, 0, 1, 1, 6, 5, 6, 45);
        }
        // ---------- 整机展示台 ----------

        /// <summary>展示台上的整机：三台开着的整机并排，屏幕上是档次和成交价，台面下的牌子写配置、配件齐不齐。</summary>
        public void OpenDisplayWindow()
        {
            int selected=S.DisplayIndexes().Count>0?S.DisplayIndexes()[0]:-1;
            OpenCompactWindow("展示台", 980, w =>
            {
                var indexes=S.DisplayIndexes();
                if(indexes.Count==0){Para(w.Content,GameText.Translate("先购买并摆放一张展示台，再选择展示品类。"),19);return;}
                if(!indexes.Contains(selected))selected=indexes[0];
                if (indexes.Count > 1)
                {
                    var selector=Ui.Row(w.Content,40,6);
                    int current = indexes.ToList().IndexOf(selected);
                    string name = GameText.Translate(S.IsComputerDisplay(selected) ? "电脑整机" : ShelfKinds.NameOf(S.ShopLayout[selected].Item));
                    void Select(int index) { selected = indexes[index]; w.Rebuild(); }
                    Ui.Size(Ui.Button(selector, GameText.Translate("上一张"), () => Select(current - 1), 16, interactable: current > 0), 106);
                    Ui.Size(Ui.Label(selector, GameText.Format("展示台 {0}/{1} · {2}", current + 1, indexes.Count, name), 17, TextAnchor.MiddleCenter), 0, -1, 1);
                    Ui.Size(Ui.Button(selector, GameText.Translate("下一张"), () => Select(current + 1), 16, interactable: current + 1 < indexes.Count), 106);
                }
                Ui.Size(Ui.Button(w.Content,GameText.Translate("更换这张展示台的品类"),()=>OpenDisplayKindPicker(selected,w),18,Ui.ButtonSecondary),-1,42);
                if(!S.IsComputerDisplay(selected)){BuildGoodsDisplay(w,selected);return;}
                ShopSimulation shop = S.PlayerShop;
                int shown = shop.DisplayPcs.Count;
                Para(w.Content, GameText.Format("用库存配件装机并摆上展示台，顾客可直接购买。摆得越多，感兴趣的顾客越多。展台没有合适的整机且订单未满时，顾客可下单，需在 {0} 天内交付。", shop.Settings.BuildOrderDueDays), 15, Ui.Dim);
                Para(w.Content, GameText.Format("展示机售价比装机订单高 {0}%。装机订单价为配件分卖总价 × 1.20，再加手工费。", ShopSimulation.DisplayPremiumPercent), 15, Ui.Accent);
                Line(w.Content, GameText.Format("展台上 <b>{0}/{1}</b> 台 · 想买整机的顾客占 <b>{2:P0}</b>（展台空着时 {3:P0}）", shown, shop.DisplaySlots, shop.BuildChance, shop.Settings.BuildOrderChance), 17);

                Image table = Ui.FlatPanel(w.Content, "Table", Ui.FlatBand);
                Ui.Size(table, -1, 470);
                RectTransform row = Ui.Row(table.transform, 470, 10);
                row.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(10, 10, 10, 10);
                row.Fill();
                for (int tier = 0; tier < 3; tier++) BuildDisplayStand(row, tier, shop);

                RectTransform acts = Ui.Row(w.Content, 46, 10);
                acts.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(10, 10, 0, 0);
                for (int tier = 0; tier < 3; tier++)
                {
                    int t = tier;
                    bool ready = PartCatalog.BuildList(t).All(p => shop.Stock.CountAll(p) > 0);
                    bool canAdd = ready && shown < shop.DisplaySlots;
                    Ui.Size(Ui.Button(acts, GameText.Translate("装一台摆上去"), () =>
                    {
                        if (S.AssembleDisplayPc(t)) Toast(GameText.Format("{0}整机已摆上展示台", GameText.Translate(PartCatalog.TierName(t))));
                        RebuildWindows();
                    }, 17, Ui.ButtonHot, canAdd), 196);
                    bool has = shop.DisplayCount(t) > 0;
                    Ui.Size(Ui.Button(acts, GameText.Translate("拆回配件"), () =>
                    {
                        S.DisassembleDisplayPc(t);
                        RebuildWindows();
                    }, 15, Ui.ButtonSecondary, has), 92);
                }

                int orders = shop.Orders.Count;
                Line(w.Content, orders > 0 ? GameText.Format("有 {0} 个订单待处理。", orders) : GameText.Translate("现在没有订单。"), 17, orders > 0 ? Ui.Warn : Ui.Dim);
                RectTransform bar = Ui.Row(w.Content, 46);
                if (orders > 0)
                    Ui.Size(Ui.Button(bar, GameText.Translate("去处理订单"), () =>
                    {
                        w.Close();
                        OpenDock();
                        SelectTab(ShopTab.Orders);
                    }, 19, Ui.ButtonSecondary), 300);
                Ui.Size(Ui.Button(bar, GameText.Translate("关闭"), w.Close, 19, Ui.ButtonSecondary), 200);
            });
        }

        private void OpenDisplayKindPicker(int layoutIndex,Window parent)
        {
            OpenCompactWindow("选择展示品类", 940, w =>
            {
                void Option(Transform row, string id, string name)
                {
                    Ui.Size(Ui.Button(row, GameText.Translate(name), () =>
                    {
                        if (!S.SetDisplayKind(layoutIndex, id)) return;
                        w.Close();
                        parent.Rebuild();
                        RebuildDock();
                    }, 17), 0, 42, 1);
                }
                var options = new[] { (Id: "computer", Name: "电脑整机") }
                    .Concat(ShelfKinds.Available.Select(kind => (kind.Id, kind.Name))).ToArray();
                const int columns = 4;
                for (int start = 0; start < options.Length; start += columns)
                {
                    var row = Ui.Row(w.Content, 42, 6);
                    for (int i = start; i < start + columns; i++)
                        if (i < options.Length) Option(row, options[i].Id, options[i].Name);
                        else Ui.Size(Ui.Rect(row, "Pad"), 0, -1, 1);
                }
            });
        }
        private void BuildGoodsDisplay(Window w,int index)
        {
            var kind=S.ShelfKindAt(index);if(kind==null){Para(w.Content,GameText.Translate("请选择展示品类。"),18);return;}
            int limit=S.DisplayLimitAt(index);
            Para(w.Content, GameText.Format("从后仓自动补货。本展示台售出的商品加价 {0}%。", ShopSimulation.DisplayPremiumPercent), 17, Ui.Dim);
            var quantity=Ui.Row(w.Content,44,8);
            Ui.Size(Ui.Label(quantity,GameText.Translate("这张展示台摆放数量"),18),230);
            QuantityStepper(w,quantity,"display_"+index,limit,1,6,1,
                value=>S.SetDisplayLimit(index,(int)value),unit:GameText.Translate("件"));
            var fill=S.DisplayFill(index);
            Line(w.Content,GameText.Format("{0} · 可陈列 {1}/{2} 件", GameText.Translate(kind.Name), fill.Total, limit),21,Ui.Accent);
            Transform list = w.Content;
            if (fill.Total == 0)
                Para(list, GameText.Translate(kind.Id == "secondhand" ? "暂无可陈列的二手商品。" : "后仓暂时没有这一品类的商品，可先批发进货，再到“库存”中上架。"), 18, Ui.Dim);
            foreach(var item in fill.Goods)
            {
                var product=Gifts.Get(item.Key);if(product==null)continue;
                var row=Ui.Row(list,52,10);
                ItemPortrait(row, product.Id, 44);
                Ui.Size(ProductText(row,ProductLabel(product.Name,product.WeightKg,GameText.Format("陈列 {0} 件", item.Value)),18),-1,-1,1);
                Ui.Size(Ui.Label(row, ShopSimulation.DisplaySalePrice(S.PlayerShop.GoodsPriceOf(item.Key)).ToString(), 20, TextAnchor.MiddleLeft, Ui.Good), 120);
            }
            foreach(var line in fill.Parts)
            {
                var row=Ui.Row(list,52,10);
                ItemPortrait(row, line.Part.Id, 44);
                Ui.Size(ProductText(row,ProductLabel(line.Part.Name,PartUnitKg(line.Part),GameText.Format("陈列 {0} 件", line.Count)),18),-1,-1,1);
                Ui.Size(Ui.Label(row, ShopSimulation.DisplaySalePrice(S.PlayerShop.PriceOf(line.Part)).ToString(), 20, TextAnchor.MiddleLeft, Ui.Good), 120);
            }
            foreach (var offer in fill.Resale)
            {
                var row = Ui.Row(list, 52, 10);
                ItemPortrait(row, offer.Portrait, 44);
                Ui.Size(ProductText(row, ProductLabel(offer.Name, offer.Kg), 18), -1, -1, 1);
                Ui.Size(Ui.Label(row, ShopSimulation.DisplaySalePrice(Money.FromYuan(offer.Price)).ToString(), 20, TextAnchor.MiddleLeft, Ui.Good), 120);
            }
            if (kind.Id != "secondhand")
                Ui.Size(Ui.Button(w.Content, GameText.Translate("从背包或后仓上架商品"), OpenRetailListing, 18), -1, 42);
            else if (S.RetailKind == "secondhand")
                Ui.Size(Ui.Button(w.Content, GameText.Translate("打开收购鉴定台"), OpenUsedDesk, 18), -1, 42);
        }

        private void BuildDisplayStand(Transform row, int tier, ShopSimulation shop)
        {
            var parts = PartCatalog.BuildList(tier);
            var missing = parts.Where(p => shop.Stock.CountAll(p) == 0).ToList();
            bool ready = missing.Count == 0;
            Image col = Ui.FlatPanel(row, "Stand", Ui.PanelBg);
            Ui.Size(col, 294, 450);
            RectTransform rt = col.rectTransform;

            Image screen = Ui.FlatPanel(rt, "Screen", Ui.FlatWell, Ui.FlatWellEdge);
            screen.rectTransform.Anchor(.04f, .48f, .96f, .98f);
            Text sn = Ui.Label(screen.transform, "<b>" + GameText.Format("{0}整机", GameText.Translate(PartCatalog.TierName(tier))) + "</b>", 23, TextAnchor.MiddleCenter);
            FillItemPortrait(screen.transform, "pcbuild:" + tier).Anchor(.04f, .25f, .45f, .92f);
            sn.rectTransform.Anchor(.46f, .55f, 1, 1);
            Money displayPrice = ShopSimulation.DisplaySalePrice(shop.BuildPrice(tier));
            Text sp = Ui.Label(screen.transform, $"<b>{displayPrice}</b>", 25, TextAnchor.MiddleCenter, Ui.Accent);
            sp.rectTransform.Anchor(.46f, .25f, 1, .58f);
            int onShow = shop.DisplayCount(tier);
            string status = (onShow > 0 ? GameText.Format("展台上 {0} 台", onShow) : GameText.Translate("展台上没有"))
                + " · " + (ready ? GameText.Translate("配件齐") : GameText.Format("缺 {0} 样", missing.Count));
            Text ss = Ui.Label(screen.transform, status, 16,
                TextAnchor.MiddleCenter, ready ? Ui.Good : Ui.Warn);
            ss.rectTransform.Anchor(0, 0, 1, 0.26f);
            Ui.Panel(rt, "ShelfRail", ShelfRailColor).rectTransform.Anchor(.04f, .46f, .96f, .466f);
            Image card = Ui.FlatPanel(rt, "Card", Ui.PanelBg2);
            card.rectTransform.Anchor(.04f, .02f, .96f, .445f);
            Money cost = Money.Zero;
            foreach (PartDef p in parts) cost += S.Market.PriceOf(p);
            var sb = new System.Text.StringBuilder();
            foreach (PartDef p in parts)
            {
                int have = shop.Stock.CountAll(p);
                string mark = $"<color=#{ColorUtility.ToHtmlStringRGB(have > 0 ? Ui.Good : Ui.Warn)}>{GameText.Translate(have > 0 ? "有" : "缺")}</color>";
                string pn = MenuLocalization.Current == GameLanguage.Chinese
                    ? p.Name.Replace("电源机箱套装", "").Trim() : GameText.Translate(p.Name);
                sb.Append($"{mark} <b>{GameText.Translate(PartCatalog.CategoryName(p.Category))}</b> {pn}  ×{have}\n");
            }
            Money retail = shop.BuildPartsRetailValue(tier);
            sb.Append($"<size=15><color=#{ColorUtility.ToHtmlStringRGB(Ui.Dim)}>"
                + GameText.Format("配件市价参考 {0}\n配件分卖合计 {1}\n展示机比配件分卖多收 {2}", cost, retail, displayPrice - retail) + "</color></size>");
            Text ct = Ui.Label(card.transform, sb.ToString(), 14, TextAnchor.MiddleLeft);
            ct.rectTransform.Fill(8);
        }
    }
}
