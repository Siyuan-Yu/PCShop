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
        private void OpenExpoSettlement(string id)
        {
            var e = S.BrandBusiness.Exhibits.FirstOrDefault(item => item.Id == id);
            if (e == null) return;
            if (ExpoHudOpen) _quarterlyExpoWindow.Close();
            bool impact = false;
            OpenWindow("本届展会结算", 1130, 850, window =>
            {
                var body = window.Content;
                var state = S.BrandBusiness;
                var peers = state.Exhibits.Where(item => item.Format == 2 && item.Day == e.Day && (item.Finished || item.Missed)).ToArray();
                var title = Ui.Row(body, 39, 8);
                Ui.Size(Ui.Label(title, $"{state.Brands.FirstOrDefault(brand => brand.Id == e.BrandId)?.Name ?? "品牌"} · {new GameDate(e.Day)}—{new GameDate(e.Day + 3)}", 22),
                    0, 39, 1);
                if (peers.Length > 1)
                    Ui.Size(Ui.Choice(title, peers.Select(peer => state.Brands.FirstOrDefault(brand => brand.Id == peer.BrandId)?.Name ?? "品牌"),
                        Math.Max(0, Array.FindIndex(peers, candidate => candidate.Id == id)), option =>
                        { window.Close(); OpenExpoSettlement(peers[option].Id); }), 220, 38).name = "ExpoSettlementBrandPicker";
                var tabs = Ui.Row(body, 40);
                Ui.Tab(tabs, "现场成绩", () => { impact = false; window.Rebuild(); }, !impact, 148).name = "ExpoResultsTab";
                Ui.Tab(tabs, "展后影响", () => { impact = true; window.Rebuild(); }, impact, 148).name = "ExpoImpactTab";
                if (impact) BuildExpoImpactPage(body, e);
                else BuildExpoResultsPage(body, e);
                var actions = Ui.Row(body, 43, 8);
                if (ExpoResultOrders(id).Length > 0)
                    Ui.Size(Ui.Button(actions, "查看采购订单", () => { window.Close(); OpenExpoOrders(id); }, 17, Ui.ButtonHot), 170, 42);
                Ui.Size(Ui.Rect(actions, "ExpoSettlementSpacer"), 0, 42, 1);
                Ui.Size(Ui.Button(actions, "关闭结算", window.Close, 17), 120, 42);
                if (S.CurrentPlace?.Id == "life_expo")
                    Ui.Size(Ui.Button(actions, "离开展馆", () => { window.Close(); _ctrl.LeaveCurrentPlace(); }, 17), 120, 42);
            }, scrollContent: false);
        }

        private void BuildExpoResultsPage(Transform body, BrandExhibit e)
        {
            if (e.Missed) ReportText(body, e.LastFeedback ?? "本届未完成参展。", 16, Ui.Warn);
            var money = S.GetExpoFinance(e.Id);
            var totals = Ui.Row(body, 88, 8);
            ExpoSummaryMetric(totals, "现场销售收入", Money.FromCents(e.RevenueCents).ToString(), Ui.Good);
            ExpoSummaryMetric(totals, "售出 / 备货", $"{e.Products.Sum(p => p.Sold)} / {e.Products.Sum(p => p.Reserved)}");
            ExpoSummaryMetric(totals, "退回来源门店", e.Products.Sum(p => p.Reserved - p.Sold) + " 件");

            int orderLine = GameSession.ExpoOrderLine(e);
            var score = Ui.Row(body, 30, 12);
            Ui.Size(Ui.Label(score, $"现场评分 {e.Score}  ·  订单线 {orderLine}", 17), 0, 30, 1);
            var order = ExpoResultOrders(e.Id).FirstOrDefault();
            if (order != null) Ui.Size(Ui.Label(score, $"{S.BrandProductName(order.ProductId)} ×{order.Count} · {BrandOrderDeadline(order)}",
                16, TextAnchor.MiddleRight, Ui.Good), 380, 30);
            ExpoProgressBar(body, e.Score / (double)GameSession.ExpoScoreMaximum(e), e.Score >= orderLine ? Ui.Good : Ui.ButtonHot);

            const int height = 386;
            var columns = Ui.Row(body, height, 10);
            var sales = ReportPanel(columns, "ExpoSettlementProducts", height, 1.27f);
            var balance = ReportPanel(columns, "ExpoSettlementCosts", height);
            ReportText(sales, "商品明细", 21);
            var header = Ui.Row(sales, 28);
            Ui.Size(Ui.Label(header, "展品", 16, color: Ui.Dim), 0, 28, 1);
            ReportCell(header, "售出 / 备货", 96, Ui.Dim);
            ReportCell(header, "退回", 52, Ui.Dim);
            ReportCell(header, "收入", 110, Ui.Dim);
            foreach (var p in e.Products)
            {
                var line = Ui.Row(sales, 30, 3);
                Ui.Trim(line, "ExpoSaleDivider", Ui.FlatCardEdge, 0);
                Ui.Size(Ui.Label(line, S.BrandProductName(p.ProductId), 16), 0, 30, 1);
                ReportCell(line, $"{p.Sold} / {p.Reserved}", 96);
                ReportCell(line, (p.Reserved - p.Sold).ToString(), 52);
                ReportCell(line, money.ProductSales.TryGetValue(p.ProductId, out var income) ? income.ToString() : p.Sold > 0 ? "—" : "¥0", 110);
            }
            if (e.Journal.Length > 0)
                Ui.Size(Ui.Button(sales, "查看关键决策记录", () => OpenWindow("本届决策记录", 840, 680, journal =>
                {
                    foreach (string item in e.Journal) Para(journal.Content, LocalizedExpoJournalEntry(item), 17);
                }), 16), -1, 38);

            ReportText(balance, "费用与收支", 21);
            Cost("展位费", money.BoothPaid);
            Cost("海报费", money.PosterPaid);
            Cost($"站台费（{e.AttendanceDays} 天）", money.WagesPaid);
            bool includeCost = e.FlowVersion > 0 && e.Products.Where(p => p.Sold > 0).All(p => p.UnitCostCents > 0);
            var stockCost = Money.FromCents(e.Products.Sum(p => p.UnitCostCents * p.Sold));
            if (includeCost) Cost(e.Products.Any(p => p.CostEstimated && p.Sold > 0) ? "已售展品进货成本（估算）" : "已售展品进货成本", stockCost);
            var net = money.CashNet - (includeCost ? stockCost : Money.Zero);
            if (money.FeesRecorded)
            {
                ReportText(balance, includeCost ? "展会净收益" : "现场收支", 18);
                ReportText(balance, net.ToString(), 27, Ui.ChangeColor(net.Cents), 37);
            }
            else ReportText(balance, "历史费用记录不完整", 16, Ui.Dim);
            if (e.ResultRecorded)
            {
                ReportText(balance, $"品牌知名度 {e.InfluenceBefore} → {e.InfluenceAfter}", 16, Ui.Good);
                ReportText(balance, $"品牌口碑 {e.ReputationBefore} → {e.ReputationAfter}", 16,
                    Ui.ChangeColor(e.ReputationAfter - e.ReputationBefore));
            }

            void Cost(string label, Money cost)
            {
                var row = Ui.Row(balance, 31);
                Ui.Size(Ui.Label(row, label, 16), 0, 31, 1);
                ReportCell(row, cost.ToString(), 115, cost.IsPositive ? Ui.Warn : Ui.Dim);
            }
        }

        private void BuildExpoImpactPage(Transform body, BrandExhibit e)
        {
            if (!e.TierRecorded)
            {
                ReportText(body, e.Missed ? "本届未完成参展" : "本届只有现场结算记录", 25);
                ReportText(body, "可在「现场成绩」查看已记录的结果。", 18, Ui.Dim);
                return;
            }
            string review = e.Tier switch
            {
                ExpoRating.Phenomenon => "观众持续回流，现场演示和采购意愿都很强。",
                ExpoRating.Hit => "现场反响热烈，展品和品牌都被更多顾客记住。",
                ExpoRating.Recognized => "一批认真体验过的顾客记住了这次展出。",
                _ => "展品获得了一些曝光，整体反响平稳。"
            };
            ReportText(body, QuarterlyExpoRules.RatingName(e.Tier), 36, e.Tier == ExpoRating.Quiet ? Ui.TextColor : Ui.Good, 52);
            ReportText(body, review, 18, Ui.Dim, 32);

            var cards = Ui.Row(body, 110, 8);
            ExpoSummaryMetric(cards, "玩家名望", e.FameGain > 0 ? $"+{e.FameGain:0.##}" : "—", e.FameGain > 0 ? Ui.Good : Ui.Dim);
            ExpoSummaryMetric(cards, "品牌知名度 / 口碑", $"{e.InfluenceAfter - e.InfluenceBefore:+0;-0;0} / {e.ReputationAfter - e.ReputationBefore:+0;-0;0}", Ui.TextColor);
            ExpoSummaryMetric(cards, "来源门店 · 接下来 14 天",
                e.LocalTrafficBoost > 0 ? $"知名度 +{e.StoreAwarenessGain:0.#} · 客流 ↑" : "客流平稳",
                e.LocalTrafficBoost > 0 ? Ui.Good : Ui.Dim);
            if (e.BrandInfluenceBonus > 0) ReportText(body, $"本次另有 +{e.BrandInfluenceBonus} 品牌知名度", 16, Ui.Good);
            var quotes = ReportPanel(Ui.Row(body, 365), "ExpoMarketImpact", 365);
            ReportText(quotes, "展品价格", 21);
            var keys = Ui.Row(quotes, 24, 6);
            Ui.Size(Ui.Label(keys, "展品", 16, color: Ui.Dim), 0, 24, 1);
            ReportCell(keys, "表现分", 100, Ui.Dim);
            ReportCell(keys, "零售", 130, Ui.Dim);
            ReportCell(keys, "批发", 130, Ui.Dim);
            ReportCell(keys, "开始日期", 160, Ui.Dim);
            foreach (var product in e.Products)
            {
                var row = Ui.Row(quotes, 31, 6);
                Ui.Trim(row, "ExpoPriceDivider", Ui.FlatCardEdge, 0);
                Ui.Size(Ui.Label(row, S.BrandProductName(product.ProductId), 17), 0, 31, 1);
                ReportCell(row, product.PerformanceScore.ToString(), 100);
                ReportCell(row, QuarterlyExpoRules.RiseLabel(product.RetailLift), 130, product.RetailLift > 0 ? Ui.Good : Ui.Dim);
                ReportCell(row, QuarterlyExpoRules.RiseLabel(product.WholesaleLift), 130, product.WholesaleLift > 0 ? Ui.Good : Ui.Dim);
                ReportCell(row, product.RetailLift > 0 ? new GameDate(product.LiftStarts).ToString() : "—", 160);
            }
            ReportText(body, "宣传带来的价格变化生效后会逐日回落。", 16, Ui.Dim);
        }

        private static void ExpoSummaryMetric(Transform row, string title, string result, Color? color = null)
        {
            var card = ReportPanel(row, "ExpoSummaryMetric", 88);
            ReportText(card, title, 17, Ui.Dim, 24);
            ReportText(card, result, 25, color ?? Ui.TextColor, 38).fontStyle = FontStyle.Bold;
        }
    }
}
