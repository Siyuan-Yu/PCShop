using PCShopSell.Game.Runtime;
using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using UnityEngine;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private BrandOrder[] ExpoResultOrders(string id) => S.BrandBusiness.Orders.Where(o => o.Source == "expo" && o.Id == id + ":lead").ToArray();

        private void OpenExpoOrders(string id)
        {
            OpenWindow("本届展会 · 采购订单", 880, 690, w =>
            {
                var list = w.Content;
                var orders = ExpoResultOrders(id);
                if (orders.Length == 0) Para(list, GameText.Translate("本届没有采购订单。现场销售已在展会结算中记录。"), 19);
                foreach (var order in orders)
                {
                    var card = BrandCard(list, GameText.Translate(S.BrandProductName(order.ProductId)) + " ×" + order.Count);
                    Line(card, GameText.Format("货款 {0}",Money.FromCents(order.UnitCents*order.Count))
                        + (order.Done || order.Failed ? "" : $" · {BrandOrderDeadline(order)}"), 19);
                    Line(card, GameText.Format("供货门店：{0}",LocalizedPlaceTitle(order.ShopId)), 17);
                    Line(card, GameText.Format("现货 {0} 件 · 运费¥30 · 到货后结算货款",S.BrandProductCount(order.ShopId,order.ProductId)), 16, Ui.Dim);
                    if (order.Done || order.Failed) Line(card, GameText.Translate(order.Done ? "已交付并结算" : "订单已逾期"), 18, order.Done ? Ui.Good : Ui.Warn);
                    else if (order.Shipped) Line(card, GameText.Render(null,$"运输中 · 预计{new GameTimestamp(order.Arrival)}到货"), 18, Ui.Good);
                    else
                    {
                        string orderId = order.Id;
                        bool enough = S.BrandProductCount(order.ShopId, order.ProductId) >= order.Count;
                        Ui.Size(Ui.Button(card, GameText.Translate(enough ? "安排发货 · ¥30运费" : "现货不足，请先补货"), () =>
                        { S.FulfilBrandOrder(orderId); w.Rebuild(); }, 18, Ui.ButtonHot, enough), -1, 42);
                    }
                }
                Ui.Size(Ui.Button(w.Content, GameText.Translate("返回本届结算"), () => { w.Close(); OpenExpoSettlement(id); }, 18, Ui.ButtonSecondary), -1, 42);
            }, fitContent: true);
        }
    }
}
