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
        private const int BrandOverviewTab = 0, BrandExpoTab = 1, BrandTenderTab = 2, BrandKolTab = 3;
        private int _brandTab;
        private string _brandId, _brandShop, _brandProduct;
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
            bool kolAvailable = S.KolAmbassadorAccessBlocker == null;
            if (!kolAvailable && _brandTab == BrandKolTab) _brandTab = BrandOverviewTab;
            var tabs=Ui.Row(w.Content,40,6);string[] names={"品牌总览","展会","企业竞标","代言人（KOL）"};
            for (int i = 0; i < names.Length; i++)
            {
                if (i == BrandKolTab && !kolAvailable) continue;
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
            if (_brandTab == BrandKolTab) { BuildKolBrandPage(body, w, state.Brands); return; }
            if (state.Brands.Length == 0)
            {
                Para(body, GameText.Translate("请到青湾企业服务中心登记公司。"), 19);
                CompanyCenterLink(body);
                return;
            }
            if(!state.Brands.Any(b=>b.Id==_brandId))_brandId=state.Brands[0].Id;
            var brands=Ui.Row(body,38,5);
            foreach(var item in state.Brands){string id=item.Id;Ui.Size(Ui.Button(brands,item.Name,()=>{_brandId=id;_expoPage="overview";_brandShop=null;_brandProduct=null;w.Rebuild();},18,Ui.SelectedButton(id==_brandId)),-1,38,1);}
            var brand=state.Brands.First(b=>b.Id==_brandId);
            Line(body,GameText.Format("{0} · 知名度 {1} · 口碑 {2}",brand.Name,brand.Influence,brand.Reputation),21,Ui.Accent);
            if(_brandTab==BrandExpoTab)BuildQuarterlyExpo(body,w,brand,state);
            else
            {
                Para(body,GameText.Translate("年度采购席位：调查、试单与真实交付决定评审。"),18);
                BuildBrandStockChoice(body,w,brand);
                BrandButton(body,GameText.Translate("报名年度竞标 · ¥1,000"),()=>S.EnterBrandTender(brand.Id,_brandShop,_brandProduct),w,_brandProduct!=null);
                foreach(var t in state.Tenders.Where(t=>t.BrandId==brand.Id).Reverse().Take(5))
                {
                    Line(body,GameText.Format("企业采购 · 截止 {0} · 原供应商：{1}",LocalizedDate(new GameDate(t.Deadline)),GameText.Translate(S.BrandRivalName(brand.Kind))),19,Ui.Accent);
                    if(t.Result!=null)Para(body,GameText.Dialogue(t.Result),17);
                    if(t.Stage<2)
                    {
                        var info=Ui.Row(body,38,5);
                        Ui.Size(Ui.Button(info,GameText.Translate((t.Intel&1)!=0?"✓ 采购重视交付":"联系沈远 · 核实需求"),()=>OpenBrandContact("life_enterprise"),17,Ui.ButtonBg,(t.Intel&1)==0),-1,38,1);
                        Ui.Size(Ui.Button(info,GameText.Translate((t.Intel&2)!=0?"✓ 同行将降价应对":"联系袁岚 · 调查对手"),()=>OpenBrandContact("life_tenant"),17,Ui.ButtonBg,(t.Intel&2)==0),-1,38,1);
                    }
                    if(t.Stage==0)
                    {
                        Para(body,GameText.Translate("报价按报名商品现价锁定：低价75%／均衡90%／服务100%；联合履约另付¥1,000。"),16);
                        var offers=Ui.Row(body,38,5);
                        BrandButton(offers,GameText.Translate("低价方案"),()=>S.SubmitBrandTender(t.Id,"cheap",false),w);
                        BrandButton(offers,GameText.Translate("均衡方案"),()=>S.SubmitBrandTender(t.Id,"balanced",false),w);
                        BrandButton(offers,GameText.Translate("服务＋联合履约"),()=>S.SubmitBrandTender(t.Id,"service",true),w);
                    }
                    if(t.Stage==1)
                    {
                        Para(body,GameText.Format("当前评分 {0} / 对手 {1} · 需求10 + 情报10 + 联合15 + 方案 + 试单20",S.BrandTenderScore(t),t.RivalScore),17);
                        if(!t.Partner)BrandButton(body,GameText.Translate("回应对手 · 追加联合履约 ¥1,000"),()=>S.ReviseBrandTender(t.Id),w);
                        BrandButton(body,GameText.Translate("完成试单后 · 提交评审"),()=>S.EvaluateBrandTender(t.Id),w);
                    }
                    if(t.Stage==2)Para(body,GameText.Format("供应席位履约中 · 第{0}/3期；每期30件，30天内交付。",t.LastRound+1),17,Ui.Good);
                }
            }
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
        private void OpenBrandContact(string person)=>OpenPersonDialogue(person,remote:!S.CitySamePlace(person)&&S.RemoteConversationBlocker(person)==null);
        private void BuildBrandStockChoice(Transform body,Window w,BrandRecord b)
        {
            var shops=S.MyShops.Where(s=>b.ShopIds.Contains(s.Place.Id)&&s.RetailKind==b.Kind).ToArray();
            if(!shops.Any(s=>s.Place.Id==_brandShop)){_brandShop=shops.FirstOrDefault()?.Place.Id;_brandProduct=null;}
            var row=Ui.Row(body,36,4);foreach(var s in shops){string id=s.Place.Id;Ui.Size(Ui.Button(row,S.ShopTitle(s,GameText.Render),()=>{_brandShop=id;_brandProduct=null;w.Rebuild();},16,Ui.SelectedButton(id==_brandShop)),-1,36,1);}
            var products=S.BrandProducts(_brandShop).ToArray();if(!products.Contains(_brandProduct))_brandProduct=products.FirstOrDefault();
            Line(body,GameText.Translate("参选商品 · 仅本店同业现货"),17,Ui.Dim);
            if(products.Length==0){Para(body,GameText.Translate("这家店暂无同业现货，请先采购。"),18);return;}
            var list=Ui.Scroll(body,Math.Min(110,products.Length*38));foreach(string product in products){string p=product;Ui.Size(Ui.Button(list,GameText.Translate(S.BrandProductName(p))+(_brandProduct==p?" ✓":""),()=>{_brandProduct=p;w.Rebuild();},17),-1,32);}
        }
    }
}
