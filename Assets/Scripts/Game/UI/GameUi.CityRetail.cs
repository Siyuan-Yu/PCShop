using System.Linq;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        public void OpenCityRetailPanel() => OpenMarketView(2);
        private void BuildCompetitionMarket(Window w)
        {
                Line(w.Content, GameText.Translate("本店与附近竞争动态"), 19, Ui.Accent);
                foreach (var e in S.CityCompetitions.OrderByDescending(e => e.StartDay).Take(9))
                {
                    var item = e;
                    bool active = !item.Ended && S.Clock.Today.TotalDays >= item.StartDay && S.Clock.Today.TotalDays < item.EndDay;
                    Line(w.Content, S.CityCompetitionTitle(item) + (active ? " · 进行中" : " · 已结束"), 20, active ? Ui.Warn : Ui.Dim);
                    Line(w.Content, $"{new GameDate(item.StartDay)} — {new GameDate(item.EndDay - 1)} · 目标：{(S.ShopAt(item.ShopId) != null ? S.ShopTitle(S.ShopAt(item.ShopId)) : item.ShopId)}", 16);
                    Para(w.Content, S.CityCompetitionTerms(item), 17);
                    if (active && (item.Kind != "promotion" || item.Response == null))
                    {
                        var actions = Ui.Row(w.Content, 42, 8);
                        void Choose(string title, string response) => Ui.Size(Ui.Button(actions, title + (item.Response == response ? " ✓" : ""), () => { S.RespondCityCompetition(item.Id, response); w.Rebuild(); }, 17), -1, 42, 1);
                        if (item.Kind == "promotion")
                        {
                            Choose("受影响商品限时九折", "match");
                            Choose($"加强服务 · 日薪每人 +¥{GameSession.PromotionServiceWageRaise}", "position");
                            Choose("维持原价 · 人气 −1", "maintain");
                        }
                        else if (item.Kind == "terms") { Choose("接受新起订量", "batch"); Choose("小批量进货 · 批发价 +8%", "small"); }
                        else Choose("改看其他已知货源", "alternative");
                    }
                }
                if (S.CityCompetitions.Count == 0) Para(w.Content, GameText.Translate("暂时没有同行促销或供货变动的消息。"), 17, Ui.Dim);

        }

        private string _modelSeries;
        public void OpenCityModelCatalog() => OpenMarketView(3);
        private void BuildModelCatalog(Window w)
        {
            var filters=Ui.Row(w.Content,36,5);
            Ui.Size(Ui.Button(filters,"全部系列",()=>{_modelSeries=null;w.Rebuild();},16,Ui.SelectedButton(_modelSeries==null)),-1,36,1);
            foreach(string value in ModelProducts.SeriesIds)
            {
                string series=value;Ui.Size(Ui.Button(filters,ModelProducts.SeriesName(series),()=>{_modelSeries=series;w.Rebuild();},16,Ui.SelectedButton(_modelSeries==series)),-1,36,1);
            }
            var list = PhoneFlexibleScroll(w.Content, "ModelCatalogItems");
            var items = ModelProducts.All.Where(p => _modelSeries == null || p.ModelSeries == _modelSeries).ToArray();
            for (int i = 0; i < items.Length; i += 2)
            {
                var row = Ui.Row(list, 58, 8);
                foreach (var item in items.Skip(i).Take(2))
                {
                    var card = Ui.Size(Ui.FlatPanel(row, "ModelCatalogItem_" + item.Id, Ui.ButtonBg), 0, 58, 1);
                    var content = Ui.Row(card.transform, 42, 8).Anchor(0, 0, 1, 1, 16, 9, 12, 7);
                    Ui.Size(Ui.Label(content, $"<b>{item.Name}</b>\n<size=15>零售参考价 {S.CityGoodsRetailPrice(item)} · {item.WeightKg:0.##} 千克{(item.LimitedEdition ? " · 限定" : "")}</size>", 17), 0, 42, 1);
                    Ui.Size(Ui.Button(content, GameText.Translate("详情"), () => OpenWorkspace("product-info", item.Id, item.Name, 720, 540, detail =>
                    {
                        Para(detail.Content, item.Description, 18);
                        foreach (var place in S.City.Places.Where(p => p.Business == ModelProducts.Business && !S.IsMyShop(p)))
                            Ui.Size(Ui.Button(detail.Content, "前往货源：" + place.Name, () => { CloseAllWindows(); _ctrl.GoToPlace(place); }, 17), -1, 40);
                    }), 17), 82, 40);
                }
                if (i + 1 == items.Length) Ui.Size(Ui.Rect(row, "Empty"), 0, 58, 1);
            }
            Ui.Size(Ui.Button(w.Content, "漫展限定采购（需到场）", OpenCityModelExpo, 17), -1, 44);
        }

        public void OpenCityModelExpo()
        {
            if(!S.CityComicExpoOpen){Toast("请在漫展开放时到会展中心现场选购。");return;}
            var place=S.CurrentPlace;
            CloseStoreWindows();
            OpenPlaceWindow(place,(w,p)=>BuildCarryCatalog(w,p,"expo"),StoreWindowWidth,960,holds:true,leaveOnClose:false);
        }
    }
}
