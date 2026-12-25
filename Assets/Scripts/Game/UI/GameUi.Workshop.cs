using System.Linq;
using PCShopSell.Core.Catalog;
using PCShopSell.Game.Runtime;
using System;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using UnityEngine;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private string BuildOrderReputationText(BuildOrder order)
        {
            if (order.ReputationReward > 0) return $"按时交付 · 名望 +{order.ReputationReward:0.#}";
            double reward = S.EnterpriseReputationReward(S.EnterpriseContracts.FirstOrDefault(c => c.Id == order.ContractId));
            return reward > 0 ? $"整份合同按时交齐 · 名望 +{reward:0.#}" : "本单名望 +0";
        }

        private void OrderActions(Transform parent, BuildOrder order, Action refresh, Action assemble)
        {
            var parts = PartCatalog.BuildList(order.Tier).ToArray();
            for (int i = 0; i < parts.Length; i += 2)
            {
                var pair = Ui.Row(parent, 54, 6);
                foreach (var part in parts.Skip(i).Take(2))
                {
                    bool reserved = order.HasReservedPart(part);
                    var tile = Ui.Size(Ui.FlatPanel(pair,"OrderPart",reserved ? Ui.FlatBand : Ui.PanelBg),0,54,1).rectTransform;
                    FillItemPortrait(tile,part.Id).Anchor(0,.5f,0,.5f,6,-21,-48,-21);
                    var name = Ui.Label(tile, GameText.Translate(part.Name), 16);
                    name.rectTransform.Anchor(0,.47f,1,1,54,0,5,0);
                    FitText(name,14,16);
                    string status = Ui.Emphasize(GameText.Translate(reserved ? "已预留" : "缺货"),reserved ? Ui.Good : Ui.Warn);
                    Ui.Label(tile, GameText.Translate(PartCatalog.CategoryName(part.Category)) + " · " + status,15, color:Ui.Dim)
                        .rectTransform.Anchor(0,0,1,.50f,54,2,4,0);
                }
                if (i + 1 == parts.Length) Ui.Size(Ui.Rect(pair, "Empty"), 0, 54, 1);
            }
            Line(parent, BuildOrderReputationText(order), 15, Ui.Good);
            Line(parent, $"补货参考成本 {S.BuildReplacementCost(order)} · 报价差额 {order.Price - S.BuildReplacementCost(order)}（未扣运费与工资）", 14, Ui.Dim);
            if (order.EmployeeMinutesLeft > 0)
            {
                string Remaining() => $"装机剩余 {order.EmployeeMinutesLeft} 个工作分钟";
                if (parent == C) CounterText(Remaining, 15, Ui.Accent);
                else Line(parent, Remaining(), 15, Ui.Accent);
            }
            var row = Ui.Row(parent, 44, 6);
            var shop = S.PlayerShop;
            int need = S.MissingParts(order).Count;
            if (need > 0)
                Ui.Size(WithArt(Ui.Button(row, GameText.Format("缺件采购清单 · {0} 样未齐",need),
                    () => OpenOrderShopping(order), 17, Ui.ButtonHot), UiIcon.Procurement), 0, 44, 1);
            else
                Ui.Size(WithArt(Ui.Button(row, order.EmployeeMinutesLeft > 0 ? "店员装机中" : "开始装机",
                    assemble, 17, Ui.ButtonHot, order.EmployeeMinutesLeft == 0), UiIcon.Assembly), 0, 44, 1);
            Ui.Size(Ui.Button(row, "取消订单…", () => OpenWindow("取消订单", 520, 250, w =>
            {
                string consequence = order.ContractId == null
                    ? $"门店口碑最多降低 {ShopSimulation.CustomerBuildCancellationReputationLoss:0.#}。"
                    : "这台整机计入合同的未交付数量。";
                Para(w.Content, "取消后会释放预留配件。" + consequence);
                Ui.Size(Ui.Button(w.Content, "确认取消", () => { shop.CancelBuild(order.Id); w.Close(); refresh(); }, 17, Ui.ButtonDanger), -1, 40);
            }), 15, Ui.ButtonSecondary), 140);
        }

        private void OpenOrderShopping(BuildOrder order)
        {
            var shop = S.CurrentShop;
            var missing = S.UncoveredBuildProcurement(shop, order);
            OpenWindow("订单采购清单", 760, 550, w =>
            {
                Line(w.Content, $"订单 #{order.Id} · {S.Clock.OrderDeadlineText(order.DueAt.TotalMinutes)}", 18);
                foreach (var p in missing) ItemLabel(w.Content, p.Id, $"{p.Name} ×1");
                if (missing.Count == 0)
                {
                    Line(w.Content, order.PartsReserved ? "配件已备齐，可以开始装机。" : "缺件已有采购安排。", 18, Ui.Good);
                    return;
                }
                var ways = Ui.Row(w.Content, 124, 10);
                RectTransform Method(string name)
                {
                    var method = Ui.Size(Ui.FlatPanel(ways, name, Ui.FlatWell), 0, 124, 1).rectTransform;
                    Ui.VList(method, 6, 8);
                    return method;
                }
                var buyer = Method("OrderBuyer");
                Ui.Size(WithArt(Ui.Button(buyer, "加入采购员定期清单", () => ChooseOrderBuyer(order, shop, w), 18),
                    UiIcon.Employees), -1, 46);
                Para(buyer, "保存后次日起按原频率采购\n急单可到档口现买", 16, Ui.Dim);
                var online = Method("OrderOnline");
                Ui.Size(WithArt(Ui.Button(online, "放入网购购物车", () =>
                {
                    string block = S.AppBlocker(PhoneApps.Shop);
                    if (block != null) { Toast(block); return; }
                    foreach (var p in missing) if (S.PendingOnlineCount(p.Id) == 0) _cart[p.Id] = System.Math.Max(1, _cart.TryGetValue(p.Id, out int n) ? n : 0);
                    _onlineTab = 5;
                    w.Close(); OpenOnlinePanel(shop);
                }, 18), UiIcon.OnlineShopping), -1, 46);
                Para(online, "次日 10:00 送达，需留装机时间\n加入购物车不扣款，结算前请核对", 16, Ui.Dim);
            }, fitContent: true);
        }

        private void ChooseOrderBuyer(BuildOrder order, OwnedShop shop, Window shopping)
        {
            if (S.CurrentShop != shop) { Toast("请回到订单所属的门店再安排采购。"); return; }
            var buyers = S.Employees.Where(row => row.Shop == shop && row.Role == EmployeeRole.Buyer
                && S.PlannedEmployeeRole(row) == EmployeeRole.Buyer
                && (string.IsNullOrEmpty(row.Person.TransferShopId) || row.Person.TransferShopId == shop.Place.Id)).ToArray();
            if (buyers.Length == 1) { AddOrderToBuyerDraft(order, shop, buyers[0].Person.Id, shopping); return; }
            OpenWindow("选择本店采购员", 640, 460, picker =>
            {
                if (buyers.Length == 0)
                {
                    Para(picker.Content, "这家店还没有可负责采购的员工。先到员工管理安排进货岗位；跨店或换岗次日生效。", 18);
                    Ui.Size(Ui.Button(picker.Content, "打开员工管理", () => { picker.Close(); OpenEmployeesPanel(); }, 18, Ui.ButtonHot), -1, 44);
                    return;
                }
                Para(picker.Content, "选择负责本店的采购员，下一步核对他的完整采购清单。", 18);
                foreach (var row in buyers)
                {
                    var buyer = row.Person;
                    Ui.Size(Ui.Button(picker.Content, buyer.Name + " · " + buyer.PurchasePlan.FrequencyText, () =>
                    { picker.Close(); AddOrderToBuyerDraft(order, shop, buyer.Id, shopping); }, 18), -1, 46);
                }
            });
        }

        private void AddOrderToBuyerDraft(BuildOrder order, OwnedShop shop, string employeeId, Window shopping)
        {
            var worker = S.FindEmployee(employeeId);
            if (worker == null || worker.Role != EmployeeRole.Buyer || worker.Shop != shop || S.CurrentShop != shop
                || !shop.Sim.Orders.Contains(order))
            { Toast("订单或员工安排已变化，请重新选择。"); return; }
            var missing = shop.Sim.MissingParts(order);
            if (missing.Count == 0) { Toast("这笔订单的配件已齐，不需要加入采购。"); return; }
            var draft = (_purchaseDrafts.TryGetValue(employeeId, out var previous) ? previous : worker.Person.PurchasePlan).Copy();
            S.PrepareEmployeePurchaseDraft(draft);
            var lines = draft.Items.ToList(); var catalog = S.EmployeePurchaseCatalog();
            foreach (var part in missing)
            {
                // Merge the outstanding deadline-ordered requirement, not one new line on each click.
                int needed = S.UncoveredBuildPartCount(shop, order, part.Id);
                var existing = lines.FirstOrDefault(line => line.Kind == PurchaseGoodsKind.Part && line.PartId == part.Id);
                if (existing != null) { existing.Count = Math.Max(existing.Count, needed); continue; }
                var offer = catalog.Where(item => item.Kind == PurchaseGoodsKind.Part && item.Id == part.Id)
                    .OrderBy(item => item.Price.Cents).FirstOrDefault();
                if (offer == null) { Toast("找不到“" + part.Name + "”的采购货源，请先自行补货。"); return; }
                lines.Add(offer.Line(needed));
            }
            draft.Items = lines.ToArray(); _purchaseDrafts[employeeId] = draft;
            shopping.Close(); OpenEmployeePurchase(employeeId, importedOrderId: order.Id);
        }
    }
}
