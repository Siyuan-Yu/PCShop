using System;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Core.Home;
using PCShopSell.Core.Common;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private const int BrandOverviewTab = 0, BrandExpoTab = 1, BrandKolTab = 2;
        private int _brandTab;
        private string _brandId;
        private void OpenBrandOverview()
        {
            _brandTab = BrandOverviewTab;
            OpenBrandBusiness();
        }

        private bool ExpoBookingView => _brandTab == BrandExpoTab && _expoPage == "booking";

        public void OpenBrandBusiness()
        {
            if (!S.BrandManagementUnlocked) return;
            OpenWorkspace("brands", "brands", "品牌", ExpoBookingView ? 1230 : 1160, S.BrandBusiness.Brands.Length == 0 ? 310 : ExpoBookingView ? 880 : 840,
                BuildBrandBusiness, scrollContent: false);
        }
        private void BrandButton(Transform parent,string label,Func<bool> action,Window w,bool enabled=true)
        { Ui.Size(Ui.Button(parent,label,()=>{action();S.RefreshDistrictNarrative();w.Rebuild();},17,Ui.ButtonBg,enabled),-1,38,1); }
        private void BuildBrandBusiness(Window w)
        {
            var state=S.BrandBusiness;
            var tabs=Ui.Row(w.Content,40,6);string[] names={"品牌总览","展会","代言人（KOL）"};
            for (int i = 0; i < names.Length; i++)
            {
                int tab = i;
                Ui.Tab(tabs, GameText.Translate(names[i]), () =>
                {
                    _brandTab = tab;
                    _expoPage = "overview";
                    w.ResetScrollOnRebuild = true;
                    w.Rebuild();
                }, tab == _brandTab, tab == BrandKolTab ? 192 : 140).name = "BrandPage_" + tab;
            }
            if(S.DistrictCommerceActive && !ExpoBookingView)Ui.Size(Ui.Button(w.Content,GameText.Format("主线 · {0}", GameText.Translate(S.CurrentDistrictNode.Title)),OpenDistrictStory,17,Ui.ButtonBg),-1,36);
            var body = ExpoBookingView || state.Brands.Length == 0 && _brandTab == BrandOverviewTab
                ? w.Content : PhoneFlexibleScroll(w.Content, "BrandBusinessList");
            if (_brandTab == BrandOverviewTab) { BuildBrandOverview(body, w, state); return; }
            if (_brandTab == BrandKolTab)
            {
                if (S.KolAmbassadorAccessBlocker is string blocker) Para(body, GameText.Translate(blocker), 19);
                else BuildKolBrandPage(body, w, state.Brands);
                return;
            }
            if (state.Brands.Length == 0)
            {
                Para(body, GameText.Translate("请到青湾企业服务中心登记公司。"), 19);
                CompanyCenterLink(body);
                return;
            }
            if(!state.Brands.Any(b=>b.Id==_brandId))_brandId=state.Brands[0].Id;
            var brands=Ui.Row(body,38,5);
            foreach(var item in state.Brands){string id=item.Id;Ui.Size(Ui.Button(brands,item.Name,()=>{_brandId=id;_expoPage="overview";w.Rebuild();},18,Ui.SelectedButton(id==_brandId)),-1,38,1);}
            var brand=state.Brands.First(b=>b.Id==_brandId);
            Line(body,GameText.Format("{0} · 知名度 {1} · 口碑 {2}",brand.Name,brand.Influence,brand.Reputation),21,Ui.Accent);
            BuildQuarterlyExpo(body,w,brand,state);
            if (ExpoBookingView) return;
            Line(body,GameText.Translate("待交付订单"),22,Ui.Accent);
            foreach(var o in state.Orders.Where(o=>o.BrandId==brand.Id&&!o.Done&&!o.Failed))
            {
                Line(body, $"{GameText.Translate(S.BrandProductName(o.ProductId))} ×{o.Count} · {BrandOrderDeadline(o)}", 18);
                Para(body,GameText.Format("从 {0} 发货 · 货款 {1} · 运费¥30",LocalizedPlaceTitle(o.ShopId),Money.FromCents(o.UnitCents*o.Count)),16);
                if(o.Shipped)Para(body,GameText.Format("运输中 · 剩余约 {0} 分钟，到货后结算",Math.Max(0,o.Arrival-S.Clock.Now.TotalMinutes)),17,Ui.Good);
                else BrandButton(body,GameText.Translate("从指定门店发货 · 到货后结算"),()=>S.FulfilBrandOrder(o.Id),w);
            }
            Para(body,GameText.Format("已交付 {0} 单 · 逾期 {1} 单",state.Orders.Count(o=>o.BrandId==brand.Id&&o.Done),
                state.Orders.Count(o=>o.BrandId==brand.Id&&o.Failed)),16,Ui.Dim);
        }
        private string BrandOrderDeadline(BrandOrder order)
        {
            if (order.Done) return GameText.Translate("已交付");
            return order.Failed ? GameText.Translate("已过交期") : LocalizedOrderDeadline((order.Due + 1L) * GameClock.MinutesPerDay);
        }

        private string LocalizedOrderDeadline(long deadline, bool countdown = false)
        {
            if (deadline < S.Clock.Now.TotalMinutes) return GameText.Translate("已过交期");
            if (deadline == S.Clock.Now.TotalMinutes) return GameText.Translate("已到交期");
            if (MenuLocalization.Current == GameLanguage.Chinese) return S.Clock.OrderDeadlineText(deadline);
            if (!countdown) return GameText.Render(null, $"交付截止 {new GameTimestamp(deadline)}");

            long left = deadline - S.Clock.Now.TotalMinutes;
            long days = left / GameClock.MinutesPerDay;
            long remainder = left % GameClock.MinutesPerDay;
            string duration = days > 0 ? GameText.Format("{0} 天", days) : "";
            if (remainder > 0) duration = (duration + " " + SleepDurationText(remainder)).TrimStart();
            return GameText.Format("剩余 {0}", duration);
        }

        private static string LocalizedDate(GameDate date) => GameText.Format("第{0}年{1}月{2}日",date.Year,date.Month,date.Day);

        private string LocalizedPlaceTitle(string id) =>
            S.City.HasPlace(id) ? LocalizedPlaceTitle(S.City.GetPlace(id)) : id;

        private string LocalizedPlaceTitle(Place place)
        {
            if (S.ShopAt(place) is OwnedShop shop) return S.ShopTitle(shop, GameText.Render);
            string title = S.PlaceTitle(place);
            return title == place.Name ? LocalizedCityPlaceName(place) : GameText.Translate(title);
        }

        private string LocalizedCityPlaceName(Place place) => place.Kind == PlaceKind.Home && place.DoorNumber > 0
            ? GameText.Format("{0} · {1}号住宅", GameText.Translate(S.City.StreetName(place.StreetId)), place.DoorNumber)
            : GameText.Translate(place.Name);

        private static string BrandFocusLabel(string f)=>f=="buyers"?"采购洽谈":f=="media"?"媒体接待":"设计展示";
    }
}
