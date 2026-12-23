using System.Linq;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void OpenBranchSetup()
        {
            var shops = S.BranchTemplates().ToArray();
            int selected = shops.Length > 0 ? 1 : 0;
            OpenWindow("筹备分店", 680, 520, w =>
            {
                var q = S.QuoteBranch(selected == 0 ? null : shops[selected-1].Place.Id);
                if (shops.Length > 0) Ui.Size(Ui.Choice(w.Content, new[] { "基础开业方案" }.Concat(shops.Select(x => "沿用 " + S.ShopTitle(x))).Select(GameText.Translate),
                    selected, i => { selected = i; w.Rebuild(); }), -1, 44);
                if (q.Error != null) { Para(w.Content, GameText.Translate(q.Error), 18); return; }
                Para(w.Content,string.Join("　", q.Layout.GroupBy(x => x.Id).Select(g => GameText.Translate(FurnitureCatalog.Get(g.Key).Name) + " ×" + g.Count())),18);
                Line(w.Content,GameText.Translate($"需添购 {q.ToBuy} 件 · {q.Due}　余款 {S.Ledger.Balance-q.Due}"),19,Ui.Accent);
                var bills = S.GetCityCashReserve(3);
                var expected = bills.KnownMandatory + bills.EstimatedDaily;
                if (S.Ledger.Balance - q.Due < expected && S.Ledger.Balance >= q.Due)
                    Line(w.Content, GameText.Format("余款不够付未来三天的账单，预计需 {0}，另备进货款。", expected), 16, Ui.Warn);
                Para(w.Content, GameText.Translate((q.Copy ? "沿用陈列、售价和营业时间。" : "") +
                    "今天施工，明天可营业。开业前记得调货、排班。"),17,Ui.Dim);
                Ui.Size(Ui.Button(w.Content, GameText.Translate(S.Ledger.Balance >= q.Due ? $"确认施工 · {q.Due}" : "现金不足"),
                    () => { if (S.PrepareBranch(q)) { w.Close(); RebuildDock(); SelectTab(ShopTab.Stock); } else w.Rebuild(); },
                    18, Ui.ButtonHot, S.Ledger.Balance >= q.Due),-1,46);
            },fitContent:true);
        }

        private void OpenBranchDelivery()
        {
            int selected = 0;
            OpenWindow("分店调货",680,480,w =>
            {
                var loads = S.BranchSupplies().ToArray();
                if (loads.Length == 0) { Para(w.Content,GameText.Translate("暂无可调拨的余货。"),17); return; }
                if (selected >= loads.Length) selected = 0;
                if (loads.Length > 1) Ui.Size(Ui.Choice(w.Content,loads.Select(x => GameText.Translate(S.ShopTitle(x.From))),
                    selected, i => { selected = i; w.Rebuild(); }),-1,42);
                var load = loads[selected];
                Line(w.Content,GameText.Translate($"{S.ShopTitle(load.From)} → {S.ShopTitle(load.To)}"),18,Ui.Accent);
                Para(w.Content,string.Join("　",load.Items.Select(x => GameText.Translate(GameSession.WeeklyProductName(x.Id)) + " ×" + x.Count)),17);
                Para(w.Content,GameText.Translate($"原店保留最低库存和订单用货。预计 {load.Minutes} 分钟送达，夜间顺延。"),16,Ui.Dim);
                Ui.Size(Ui.Button(w.Content,GameText.Translate($"发车 · {load.Fee}"),
                    () => { if (S.SendBranchShipment(load)) { w.Close(); RebuildDock(); } else w.Rebuild(); },
                    18,Ui.ButtonHot,S.Ledger.Balance >= load.Fee),-1,44);
            },fitContent:true);
        }
    }
}
