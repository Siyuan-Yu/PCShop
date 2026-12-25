using PCShopSell.Core.Catalog;
using PCShopSell.Core.Shop;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    /// <summary>装机台：走到店里左后角的装机台按 F，列出所有装机单，配件齐了就能开始装机。</summary>
    public sealed partial class GameUi
    {
        public void OpenBenchWindow()
        {
            bool empty = S.PlayerShop.Orders.Count == 0;
            OpenWindow("装机台", 900, 680, w =>
            {
                ShopSimulation shop = S.PlayerShop;
                Line(w.Content, $"散客装机单有 {shop.Settings.BuildOrderDueDays} 天交期。逾期影响本店口碑。", 17, Ui.Dim);

                if (shop.Orders.Count == 0)
                {
                    var empty = Ui.FlatPanel(w.Content, "Desk", Ui.FlatBand).rectTransform;
                    Ui.VList(empty, 0, 14);
                    Para(empty, "台面上空空的，暂时没有装机单。\n部分顾客想装整机：他们会在展示桌看中一台，离店后下装机单。", 20, Ui.Dim);
                    return;
                }

                Image desk = Ui.FlatPanel(w.Content, "Desk", Ui.FlatBand);
                Ui.Size(desk, -1, 0).GetComponent<LayoutElement>().flexibleHeight = 1;
                RectTransform list = Ui.Scroll(desk.transform);
                list.parent.parent.GetComponent<RectTransform>().Fill();

                foreach (BuildOrder o in shop.Orders)
                {
                    BuildOrder order = o;
                    long left = S.Clock.Now.MinutesUntil(order.DueAt);
                    Image card = Ui.Panel(list, "Order", Ui.PanelBg2);
                    Ui.VList(card.rectTransform, 2, 10);
                    Color ink = Ui.TextColor;
                    string urgent = left < 12 * 60 ? "<color=#B33A2A>（快到期了！）</color>" : "";
                    Text head = Ui.Label(card.transform, $"<b>装机单 #{order.Id}　{PartCatalog.TierName(order.Tier)}整机</b>　报价 <b>{order.Price}</b>　{S.Clock.OrderDeadlineText(order.DueAt.TotalMinutes)} {urgent}", 18, TextAnchor.MiddleLeft, ink);
                    Ui.Size(head, -1, 30);
                    OrderActions(card.transform, order, w.Rebuild, () =>
                    {
                        w.Close();
                        OpenBuildMinigame(order);
                    });
                }

            }, scrollContent: false, fitContent: empty);
        }
    }
}
