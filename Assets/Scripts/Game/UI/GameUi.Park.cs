using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private int _parkSlot, _parkMoveFrom=-1;
        private void BuildPark(Window w)
        {
            if(!S.HasPark)
            {
                var candidates = S.Listings.Where(l => l.Size == ShopSize.Large && S.City.HasPlace(l.PlaceId)
                    && GameSession.IsCommercialPremises(S.ListingPlace(l)) && S.DistrictAccessBlocker(S.ListingPlace(l)) == null).ToArray();
                var local = S.InAgency ? candidates.Where(l => S.AgencyServes(S.CurrentPlace, S.ListingPlace(l))).ToArray() : candidates;
                var target = local.FirstOrDefault(l => S.ParkPurchaseBlocker(l) == null) ?? local.FirstOrDefault()
                    ?? candidates.FirstOrDefault(l => S.ParkPurchaseBlocker(l) == null) ?? candidates.FirstOrDefault();
                if (target != null) AgencyLink(w, S.ListingPlace(target));
                Para(w.Content,GameText.Translate("将一处大型空置物业改造成电脑乐园：买下产权，另付 ¥50,000 公共区改造费，7 天后开放 2×3 铺位。不同业态上下左右相邻时各提供 8% 导流，上限 24%；同业不会重复导流。"),17);
                foreach(var listing in local)
                {
                    var l=listing;var c=BusinessCard(w.Content,GameText.Translate(S.City.GetPlace(l.PlaceId).Name)+" · "+GameText.Translate("园区候选地"));
                    Line(c,GameText.Format("物业价格 {0} + 公共区改造 ¥50,000",S.ParkLandPrice(l)),17);
                    string why=S.ParkPurchaseBlocker(l);if(why!=null)Para(c,GameText.Translate(why),16,Ui.Dim);
                    Ui.Size(Ui.Button(c, GameText.Translate("购入并开始改造…"), () =>
                    {
                        Money price = S.ParkLandPrice(l);
                        Money renovation = Money.FromYuan(50000);
                        OpenPropertyContract("园区购置合同", LocalizedUnitName(S.ListingPlace(l)), GameText.Translate("大型物业 · 电脑乐园"), price + renovation,
                            fees =>
                            {
                                AgencyFeeLine(fees, "物业售价", price.ToString());
                                AgencyFeeLine(fees, "公共区改造费", renovation.ToString());
                            }, GameText.Format("签约后开始改造，<b>7 天后可招商</b>。园区每月维护费 {0}，各铺位另需装修及周转金。",price.Scale(.001)),
                            true, () =>
                            {
                                var live = S.Listings.FirstOrDefault(a => a.PlaceId == l.PlaceId);
                                if (live != null && S.ParkLandPrice(live) == price) return S.BuyPark(l.PlaceId);
                                Toast("房源或费用有变化，请重新核对。");
                                return false;
                            }, w.Rebuild, "ParkConfirmPurchase", S.ParkPurchaseBlocker(l));
                    }, 18, Ui.ButtonHot, S.InAgency && why == null), -1, 42).name = "ParkPurchase_" + l.PlaceId;
                }
                if (local.Length == 0) Para(w.Content, GameText.Translate(S.InAgency ? "本片区当前没有大型铺面挂牌。" : "当前开放片区没有大型铺面挂牌。"), 17, Ui.Dim);
                return;
            }
            bool ready=S.Clock.Today.TotalDays>=S.ParkReadyDay;
            Line(w.Content,GameText.Translate("电脑乐园")+" · "+GameText.Translate(S.City.GetPlace(S.ParkPlaceId).Name)+" · "+(ready ? GameText.Translate("已开放") : GameText.Format("还有 {0} 天完工",S.ParkReadyDay-S.Clock.Today.TotalDays)),20,Ui.Accent);
            Para(w.Content,GameText.Translate("点击铺位选择。相邻的不同营业业态各导流 8%，最多 24%；停业不再导流。经营数据与现金在“分店经营”管理，整体物业在“物业与住处”管理。"),16,Ui.Dim);
            for(int r=0;r<2;r++)
            {
                var row=Ui.Row(w.Content,165,10);
                for(int col=0;col<3;col++)
                {
                    int slot=r*3+col;var v=S.ParkUnit(slot);
                    var card=BusinessCard(row,GameText.Format("{0} 号铺",slot+1)+(_parkSlot==slot ? " · "+GameText.Translate("已选择") : ""));Ui.Size(card,342,-1);
                    Line(card,v==null ? GameText.Translate("空铺位") : GameText.Translate(Ventures.Get(v.Kind).Name)+(v.Paused ? " · "+GameText.Translate("停业") : ""),17);
                    Line(card,v==null ? GameText.Translate("等待招商") : GameText.Format("邻铺导流 +{0:0}%",(S.ParkTrafficBonus(v)-1)*100),15,Ui.Good);
                    Ui.Size(Ui.Button(card,GameText.Translate("选择铺位"),()=>{_parkSlot=slot;w.Rebuild();},16,Ui.SelectedButton(slot==_parkSlot)),-1,32);
                }
            }
            var selected=S.ParkUnit(_parkSlot);
            if(_parkMoveFrom>=0)
            {
                var row=Ui.Row(w.Content,40);
                BusinessAction(row,GameText.Format("将 {0} 号铺搬到 {1} 号铺 / 互换 · ¥1,000",_parkMoveFrom+1,_parkSlot+1),()=>{bool ok=S.MoveParkUnit(_parkMoveFrom,_parkSlot);if(ok)_parkMoveFrom=-1;return ok;},w,ready && _parkMoveFrom!=_parkSlot && S.Ledger.Balance>=Money.FromYuan(1000));
                Ui.Size(Ui.Button(row,GameText.Translate("取消搬迁"),()=>{_parkMoveFrom=-1;w.Rebuild();},17, Ui.ButtonSecondary),180);
            }
            else if(selected!=null)
            {
                var row=Ui.Row(w.Content,40);
                Ui.Size(Ui.Button(row,GameText.Translate("调整布局：选择搬迁目的地"),()=>{_parkMoveFrom=_parkSlot;w.Rebuild();},17),-1,-1,1);
                Ui.Size(Ui.Button(row,GameText.Translate("管理门店收支"),()=>{_businessTab=3;w.Rebuild();},17,Ui.ButtonHot),-1,-1,1);
            }
            else
            {
                var d=Ventures.All[_ventureKind];var row=Ui.Row(w.Content,40);
                Ui.Size(Ui.Button(row,GameText.Translate("上一业态"),()=>{_ventureKind=(_ventureKind+Ventures.All.Length-1)%Ventures.All.Length;w.Rebuild();},17),160);
                Ui.Size(Ui.Label(row,GameText.Translate(d.Name),20,TextAnchor.MiddleCenter,Ui.Accent),600);
                Ui.Size(Ui.Button(row,GameText.Translate("下一业态"),()=>{_ventureKind=(_ventureKind+1)%Ventures.All.Length;w.Rebuild();},17),160);
                Para(w.Content,GameText.Translate(d.Description)+" "+GameText.Format("入驻现金 {0}（含 ¥5,000 周转金），无需另付店租。",Money.FromYuan(d.Capital+5000)),16);
                string why=S.ParkUnitBlocker(_parkSlot,d.Id,GameText.Render);if(why!=null)Line(w.Content,GameText.Translate(why),16,Ui.Dim);
                int target=_parkSlot;
                Ui.Size(Ui.Button(w.Content,GameText.Format("让{0}入驻 {1} 号铺…",GameText.Translate(d.Name),target+1),()=>ConfirmBusiness("园区招商",GameText.Format("支付 {0}。",Money.FromYuan(d.Capital+5000))+" "+(d.HardwareCount>0 ? GameText.Format("另调拨 {0} 套硬件。",d.HardwareCount)+" " : "")+GameText.Translate("店长从次日开始结算。"),()=>{S.OpenParkUnit(target,d.Id);w.Rebuild();}),17,Ui.ButtonHot,why==null),-1,40).name = "ParkOpenUnit";
            }
        }
    }
}
