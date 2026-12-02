using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    /// <summary>
    /// 网购的家具 / 店里摆设 / 衣服 / 礼品 / 大米：和配件一样，左边挑东西、右边是待下单侧栏，
    /// 点一次“下单”把侧栏里的东西一起买下。
    /// </summary>
    public sealed partial class GameUi
    {
        private readonly Dictionary<string, int> _parcelCart = new Dictionary<string, int>();

        private sealed class ParcelEntry
        {
            public string Key, Id, Name, Detail, Have, Blocked;
            public ParcelKind Kind;
            public double Kg;
            public Money Price;
            public bool Single;
        }

        private ParcelEntry[] OnlineParcelEntries(int tab)
        {
            switch (tab)
            {
                case 0:
                case 1:
                    return FurnitureShops.GroupPurchaseVariants(FurnitureCatalog.Purchasable(tab == 1), f => f).Select(f => new ParcelEntry
                    {
                        Key = "furn:" + f.Id, Id = f.Id, Kind = ParcelKind.Furniture, Name = GameText.Translate(f.Name), Detail = GameText.Translate(f.Description), Kg = f.WeightKg,
                        Price = S.OnlinePrice(ParcelKind.Furniture, f.Id), Have = S.FurnitureInStock(f.Id) > 0 ? GameText.Format("背包 ×{0}", S.FurnitureInStock(f.Id)) : "",
                    }).ToArray();
                case 2:
                    return Outfits.All.Where(x => !x.StarterOnly).Select(o => new ParcelEntry
                    {
                        Key = "outfit:" + o.Id, Id = o.Id, Kind = ParcelKind.Outfit, Name = GameText.Translate(o.Name), Single = true,
                        Detail = GameText.Format("魅力 +{0} · {1}", o.CharmBonus, GameText.Translate(o.Description)), Price = S.OnlinePrice(ParcelKind.Outfit, o.Id),
                        Blocked = S.OwnedOutfits.Contains(o.Id) ? GameText.Translate("已有") : S.Parcels.Any(p => p.Kind == ParcelKind.Outfit && p.Id == o.Id) ? GameText.Translate("在路上") : null,
                    }).ToArray();
                case 3:
                    return Gifts.All.Where(g => !RetailProducts.IsFood(g) && !g.LimitedEdition && !ClothingProducts.IsClothing(g.Id)).Select(g => new ParcelEntry
                    {
                        Key = "gift:" + g.Id, Id = g.Id, Kind = ParcelKind.Gift, Name = GameText.Translate(g.Name), Detail = GameText.Translate(g.Description), Kg = g.WeightKg,
                        Price = S.OnlinePrice(ParcelKind.Gift, g.Id), Have = S.Backpack.GiftCount(g.Id) > 0 ? GameText.Format("背包 ×{0}", S.Backpack.GiftCount(g.Id)) : "",
                    }).ToArray();
                default:
                    return new[]
                    {
                        new ParcelEntry
                        {
                            Key = "rice", Id = "rice", Kind = ParcelKind.Rice, Name = GameText.Translate("大米"), Kg = GameSession.RiceBagKg,
                            Detail = GameText.Translate("农贸市场也可批发大米，每袋 0.5 千克，5 袋起订。"), Price = S.OnlinePrice(ParcelKind.Rice, "rice"),
                        },
                    };
            }
        }

        private void BuildOnlineParcels(Window w, OwnedShop destination)
        {
            var entries = OnlineParcelEntries(_onlineTab);
            // 已经有了 / 在路上的衣服不能再买：把它们从待下单里清掉。
            foreach (var blocked in entries.Where(e => e.Blocked != null)) _parcelCart.Remove(blocked.Key);
            BuildStoreSplit(w.Content, out var goods, out var side);
            var splitSize = goods.parent.GetComponent<LayoutElement>();
            splitSize.flexibleHeight = 0; splitSize.minHeight = splitSize.preferredHeight = 640;

            Ui.Size(Ui.Label(goods, GameText.Translate("家具和礼品享门店价 85 折")
                + (_onlineTab == 3 ? "　" + GameText.Translate(destination == null ? "送到家里的礼品会放进背包" : "礼品送达后放进所选门店后仓") : ""), 15, TextAnchor.MiddleLeft, Ui.Dim), -1, 24);
            var list = GoodsList(goods, 200);
            int NumberOf(ParcelEntry e) => _parcelCart.TryGetValue(e.Key, out int n) ? n : 0;
            foreach (var entry in entries)
            {
                var e = entry;
                int n = NumberOf(e);
                var row = Ui.Row(list, e.Kind == ParcelKind.Furniture ? 130 : 80, 10);
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                if (n > 0) Ui.StylePaperRow(row.gameObject.AddComponent<Image>());
                CompactProduct(row, e.Key, e.Name, e.Kg, e.Detail, false, e.Single ? GameText.Translate("穿戴物品，不计背包负重") : null,
                    inspect: () => OpenProductDetails(e.Key, e.Name, e.Kg, e.Price.ToString(), e.Detail, warning: e.Blocked));
                Ui.Size(Ui.Label(row, e.Price.ToString(), 18, TextAnchor.MiddleLeft, Ui.Good), 100);
                if (e.Single)
                {
                    if (e.Blocked != null) Ui.Size(Ui.Label(row, e.Blocked, 16, TextAnchor.MiddleCenter, Ui.Dim), 184);
                    else Ui.Size(Ui.Button(row, GameText.Translate(n > 0 ? "已选 ✓" : "加入待下单"), () =>
                    {
                        if (n > 0) _parcelCart.Remove(e.Key); else _parcelCart[e.Key] = 1;
                        w.Rebuild();
                    }, 16, Ui.SelectedButton(n > 0)), 184, 34);
                }
                else
                {
                    Ui.Size(Ui.Label(row, e.Have ?? "", 14, TextAnchor.MiddleLeft, Ui.Dim), 76);
                    PurchaseQuantity(w, row, "parcel_" + e.Key, n, 0, 100, value => { if (value <= 0) _parcelCart.Remove(e.Key); else _parcelCart[e.Key] = (int)value; });
                }
            }

            var picked = entries.Where(e => NumberOf(e) > 0).ToArray();
            Money total = Money.Zero;
            foreach (var e in picked) total += e.Price * NumberOf(e);
            var head = Ui.Row(side, 34, 8);
            Ui.Size(Ui.Label(head, picked.Length == 0 ? GameText.Translate("<b>待下单</b>　还是空的")
                : GameText.Format("<b>待下单</b>　{0} 样", picked.Length), 20, TextAnchor.MiddleLeft, Ui.Accent), -1, -1, 1);
            if (picked.Length > 0) Ui.Size(Ui.Button(head, GameText.Translate("清空"), () => { foreach (var e in entries) _parcelCart.Remove(e.Key); w.Rebuild(); }, 15, Ui.ButtonSecondary), 64, 30);
            var picks = GoodsList(side, 120);
            if (picked.Length == 0) Para(picks, GameText.Translate("拖动滑杆或输入数量。\n下单后几天送到所选地点。"), 16, Ui.Dim);
            foreach (var item in picked)
            {
                var e = item; int count = NumberOf(e);
                var row = Ui.Row(picks, 46, 6);
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                ItemPortrait(row, e.Key, 42);
                var label = Ui.Label(row, $"{e.Name} <color=#80551F>×{count}</color>\n<size=15><color=#655E52>{e.Price * count}</color></size>", 17, TextAnchor.MiddleLeft);
                label.verticalOverflow = VerticalWrapMode.Truncate;
                Ui.Size(label, -1, -1, 1);
                Ui.Size(Ui.Button(row, GameText.Translate("移除"), () => { _parcelCart.Remove(e.Key); w.Rebuild(); }, 15, Ui.ButtonSecondary), 58, 34);
            }
            Ui.Size(Ui.Label(side, GameText.Format("送到 {0} · {1} 天后送达", OnlineDeliveryName(destination), GameSession.DeliveryDays), 15, TextAnchor.MiddleLeft, Ui.Dim), -1, 28);
            Ui.Size(Ui.Label(side, GameText.Format("合计 <b><color=#80551F>{0}</color></b>", total), 28, TextAnchor.MiddleRight), -1, 40);
            var order = Ui.Button(side, GameText.Translate("下单"), () =>
            {
                foreach (var e in entries.Where(e => NumberOf(e) > 0))
                {
                    if (!S.OrderOnline(e.Kind, e.Id, e.Single ? 1 : NumberOf(e), destination)) break;
                    _parcelCart.Remove(e.Key);
                }
                if (picked.Length > 0 && picked.All(e => NumberOf(e) == 0)) SoundFx.Play(Sfx.Purchase);
                w.Rebuild();
            }, 22, Ui.ButtonHot, picked.Length > 0);
            order.name = "OnlineOrder";
            Ui.Size(order, -1, 54);

            if (S.Parcels.Count > 0)
                Line(w.Content, "在路上：" + string.Join("、", S.Parcels.Select(p => $"{ParcelName(p)}（{Mathf.Max(0, p.DueDay - S.Clock.Today.TotalDays)} 天 · {S.ParcelDestinationName(p)}）")), 15, Ui.Dim);
        }
    }
}
