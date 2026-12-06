using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        public void OpenDistrictCapitalGameplay()
        {
            OpenWorkspace("district-capital", "district-capital", "云庭 · 大股东进度", 1040, 735, w =>
            {
                CapitalStake[] stakes = S.CapitalStakeProgress();
                int count = System.Array.FindAll(stakes, stake => stake.Reached).Length;
                Line(w.Content, GameText.Format("已达成 {0}/{1} 家", count, DistrictNarrativeCatalog.CapitalCompanyCount),
                    29, count >= DistrictNarrativeCatalog.CapitalCompanyCount ? Ui.Good : Ui.Accent);
                Para(w.Content, GameText.Format("在 {0} 家城市上市公司各持股至少 {1:P0}，并在见面当天仍持有。每日成交量有限，需要持续买入。",
                    DistrictNarrativeCatalog.CapitalCompanyCount, DistrictNarrativeCatalog.CapitalStakeThreshold), 17);
                var header = Ui.Row(w.Content, 24, 8);
                Ui.Size(Ui.Label(header, GameText.Translate("公司"), 15, color: Ui.Dim), 160);
                Ui.Size(Ui.Label(header, GameText.Format("当前持股 · {0:P0} 云庭入场线", DistrictNarrativeCatalog.CapitalStakeThreshold),
                    15, color: Ui.Dim), 0, -1, 1);
                Ui.Size(Ui.Label(header, GameText.Translate("距达标"), 15, color: Ui.Dim), 260);
                Ui.Size(Ui.Rect(header, "CapitalActionSpace"), 114);
                foreach (CapitalStake stake in stakes)
                {
                    var ticker = stake.Company.Id;
                    var row = Ui.Row(w.Content, 36, 8);
                    row.name = "CapitalStake_" + ticker;
                    var name = (stake.Reached ? "✓ " : "") + GameText.Translate(stake.Company.Name);
                    Ui.Size(Ui.Label(row, name, 16, color: stake.Reached ? Ui.Good : Ui.TextColor), 160);
                    var holding = Ui.Row(row, 32, 6);
                    Ui.Size(holding, 0, 32, 1);
                    var holdingLayout = holding.GetComponent<HorizontalLayoutGroup>();
                    holdingLayout.childForceExpandHeight = false;
                    holdingLayout.childAlignment = TextAnchor.MiddleLeft;
                    Ui.Size(Ui.Label(holding, CapitalRatioText(stake), 16), 76);
                    var rail = Ui.Size(Ui.Panel(holding, "CapitalHoldingTrack", Ui.PanelBg2), 0, 12, 1).rectTransform;
                    var fill = Ui.Panel(rail, "CapitalHoldingFill", stake.Reached ? Ui.Good : Ui.Accent);
                    fill.rectTransform.Anchor(0, 0, Mathf.Clamp01((float)stake.Ratio), 1);
                    var line = Ui.Panel(rail, "CapitalEntryLine", Ui.TextColor);
                    float marker = (float)DistrictNarrativeCatalog.CapitalStakeThreshold;
                    line.rectTransform.anchorMin = line.rectTransform.anchorMax = new Vector2(marker, .5f);
                    line.rectTransform.sizeDelta = new Vector2(2, 18);
                    Ui.Size(Ui.Label(row, stake.Reached ? GameText.Translate("已达成") :
                        GameText.Format("还差 {0:N0} 股 · 约 {1}", stake.MissingShares, stake.Estimate),
                        16, color: stake.Reached ? Ui.Good : Ui.TextColor), 260);
                    var view = Ui.Button(row, GameText.Translate("查看股票"), () => { w.Close(); OpenCityInvestments(ticker); }, 16);
                    Ui.Size(view, 114, 34).name = "CapitalViewStock_" + ticker;
                }
                if (S.CurrentDistrictNode?.Id is "capital.invitation" or "capital.review")
                    Ui.Size(Ui.Button(w.Content, GameText.Translate("查看会面安排"), () => { w.Close(); OpenDistrictStory(); },
                        17, Ui.ButtonHot), -1, 39);
            }, scrollContent: false);
        }

        private static string CapitalRatioText(CapitalStake stake) =>
            !stake.Reached && DistrictNarrativeCatalog.CapitalStakeThreshold - stake.Ratio < .00005
                ? GameText.Format("低于 {0:P0}", DistrictNarrativeCatalog.CapitalStakeThreshold) : stake.Ratio.ToString("P2");

        private void OpenCapitalStockComparison()
        {
            OpenWindow("城市上市公司 · 投资参考", 990, 690, w =>
            {
                Line(w.Content, GameText.Translate("公司　　基准每日成交量　　当前可交易公众股　　最近一期股息率"), 17, Ui.Dim);
                foreach (var item in S.CapitalStakeProgress())
                {
                    string ticker = item.Company.Id;
                    var g = S.GovernanceOf(ticker);
                    var quote = S.CityInvestmentPrice(ticker);
                    string dividend = g.LastDividendDay < 0 || !quote.IsPositive ? GameText.Translate("暂无分红记录") :
                        (g.LastDividendPerShare / (double)quote.Cents).ToString("P2");
                    Line(w.Content, GameText.Format("{0}　　{1:N0} 股　　{2:N0} 股　　{3}", GameText.Translate(item.Company.Name),
                        item.Company.Liquidity, S.StockPublicShares(ticker), dividend), 17);
                }
            });
        }
    }
}
