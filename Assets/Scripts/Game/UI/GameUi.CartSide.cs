using System;
using System.Linq;
using PCShopSell.Core.Common;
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

        private static Text CompactProduct(Transform row, string itemKey, string name, double kg, string detail, bool registered, string head = null)
        {
            ItemPortrait(row, itemKey);
            string sub = head ?? (registered ? detail : "每件 " + kg.ToString("0.###") + " 千克");
            if (!string.IsNullOrEmpty(detail) && (!registered || head != null)) sub += " · " + detail;
            if (string.IsNullOrEmpty(sub) && registered) sub = "登记为已购资产，不占背包或货车空间";
            var label = Ui.Label(row, name + "\n<size=15><color=#655E52>" + sub + "</color></size>", 18, TextAnchor.MiddleLeft);
            label.lineSpacing = 1f;
            label.Tip(name + "\n" + sub);
            label.verticalOverflow = VerticalWrapMode.Truncate;
            Ui.Size(label, -1, -1, 1); { var le = label.GetComponent<LayoutElement>(); le.minWidth = 0; le.preferredWidth = 0; }
            return label;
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
            var label = Ui.Label(row, $"{line.Name} <color=#80551F>{amountText}</color>\n<size=15><color=#655E52>{kg:0.###} 千克{price}</color></size>", 17, TextAnchor.MiddleLeft);
            label.verticalOverflow = VerticalWrapMode.Truncate;
            Ui.Size(label, -1, -1, 1); { var le = label.GetComponent<LayoutElement>(); le.minWidth = 0; le.preferredWidth = 0; }
            if (!line.HomeDeliveryOnly)
                HoldButton(w, row, moveText, Ui.ButtonBg, moveMax, line.ByWeight ? "千克" : "件", move, 78);
            Ui.Size(Ui.Button(row, "移除", () => { remove(amount); w.Rebuild(); }, 15, Ui.ButtonSecondary), 58, 34);
        }

        private void CartSidebar(Window w, RectTransform side, bool defaultToShop)
        {
            var head = Ui.Row(side, 34, 8);
            int kinds = S.Cart.Count;
            Ui.Size(Ui.Label(head, kinds == 0 ? "<b>购物车</b>　还是空的"
                : $"<b>购物车</b>　{kinds} 样 · {S.CartKg:0.##} 千克", 20, TextAnchor.MiddleLeft, Ui.Accent), -1, -1, 1);
            if (kinds > 0) Ui.Size(Ui.Button(head, "清空", () => { S.ClearCart(); w.Rebuild(); }, 15, Ui.ButtonSecondary), 64, 30);

            bool physical = S.Cart.Any(l => !l.Registered);
            double truckKg = S.CartTruckKg;
            var quote = S.QuoteCart(defaultToShop);
            if (kinds == 0)
            {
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
                        var line = item; var row = Ui.Row(assetList, 46, 6);
                        row.name = "CartLine_" + line.Key + "_asset";
                        ItemPortrait(row, line.Key, 40);
                        var label = Ui.Label(row, $"{line.Name} <color=#80551F>×{line.Amount:0.##}</color>\n<size=15><color=#655E52>{line.Price}</color></size>", 17, TextAnchor.MiddleLeft);
                        label.verticalOverflow = VerticalWrapMode.Truncate;
                        Ui.Size(label, -1, -1, 1); { var le = label.GetComponent<LayoutElement>(); le.minWidth = 0; le.preferredWidth = 0; }
                        Ui.Size(Ui.Button(row, "移除", () => { S.RemoveFromCart(line.Key, line.Amount); w.Rebuild(); }, 15, Ui.ButtonSecondary), 58, 34);
                    }
                }
                if (physical)
                {
                    double bagKg = S.CartBagKg, free = S.FreeKg;
                    bool over = bagKg > free + 1e-9;
                    var bag = CartGroup(side, "CartBag", "装进背包", $"{bagKg:0.##} / {free:0.##} 千克", Ui.FlatCardEdge,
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
                        Ui.Size(Ui.Label(destRow, "送到", 16, TextAnchor.MiddleLeft, Ui.Dim), 40);
                        Ui.Size(CourierDestinationButton(destRow, w, quote.destination, 15, quote.residence), -1, 32, 1);
                        Ui.Size(Ui.Label(destRow, $"约 {quote.minutes} 分钟", 14, TextAnchor.MiddleRight, Ui.Dim), 80);
                    }
                    else Ui.Size(Ui.Label(destRow, "全部自己背走，不叫车。", 15, TextAnchor.MiddleLeft, Ui.Dim), -1, -1, 1);
                    var quick = Ui.Row(side, 32, 8);
                    AddDeliveryAction("CartPackWhatFits", "背得动的放背包", S.CartFillBag);
                    AddDeliveryAction("CartShipAll", "全部叫车", S.CartAllToTruck);

                    void AddDeliveryAction(string name, string caption, Action action)
                    {
                        var button = Ui.Button(quick, caption, () => { action(); w.Rebuild(); }, 15, Ui.PendingSurface);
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
        }
    }
}
