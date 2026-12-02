using PCShopSell.Game.Runtime;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.World;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        public void OpenVenueManagement(Place place)
        {
            if(!S.IsOwnedVenue(place))return;
            var shop=S.ShopAt(place);
            OpenWindow(GameText.Format("{0} · 场馆管理", S.ShopTitle(shop, GameText.Render)),1000,820,w=>
            {
                var state=S.VenueOperation(place.Id);
                bool bar = place.Business == "venue_bar";
                var patrons = bar ? S.BarPatrons(place) : null;
                int occupants = patrons?.Count ?? state.CustomersHere.Length;
                Line(w.Content,GameText.Format("专用场地 · {0}", GameText.Translate(S.VenueBusinessName(place)))+" · "+GameText.Translate(S.VenueOpen(place)?"营业中":state.Accepting?"等待营业时间或值守到岗":"暂停接客"),22,Ui.Accent);
                Line(w.Content,GameText.Format("今日顾客 {0} 人 · 收入 {1} · 累计收入 {2}",state.Customers, Money.FromCents(state.RevenueCents),Money.FromCents(state.TotalRevenueCents)),20,Ui.Good);
                BuildShopStanding(w.Content, shop.Sim);
                Line(w.Content,GameText.Format("{0} {1} / {2} 人 · 周租 {3} · 维护 ¥{4}/天", GameText.Translate(bar ? "吧台顾客" : "场地占用（含预约）"),
                    occupants, bar ? 4 : S.VenueCapacity(place), shop.Lease.Rent, S.VenueMaintenanceYuan(place)),18);
                var hours=Ui.Row(w.Content,42,8);
                Ui.Size(Ui.Label(hours,GameText.Translate("营业时间"),18),100);
                var options=Enumerable.Range(0,24).Select(h=>h.ToString("00")+":00").ToArray();
                Ui.Size(Ui.Choice(hours,options,state.Open/60,i=>{S.ConfigureVenue(place.Id,state.Accepting,i*60,state.Close,state.PriceCents);w.Rebuild();}),150,42).name="VenueOpeningTime";
                Ui.Size(Ui.Choice(hours,options.Concat(new[]{"24:00"}),state.Close/60,i=>{S.ConfigureVenue(place.Id,state.Accepting,state.Open,i*60,state.PriceCents);w.Rebuild();}),150,42).name="VenueClosingTime";
                Ui.Size(Ui.Button(hours,GameText.Translate(state.Accepting?"暂停接客":"开启接客"),()=>{S.ConfigureVenue(place.Id,!state.Accepting,state.Open,state.Close,state.PriceCents);w.Rebuild();},18,Ui.SelectedButton(state.Accepting)),215,42).name="VenueToggleOpen";
                var prices=Ui.Row(w.Content,42,8);
                Ui.Size(Ui.Label(prices,GameText.Translate("单次价格（按当前价预约）"),18),250);
                Ui.Size(Ui.Button(prices,"− ¥5",()=>{S.ConfigureVenue(place.Id,state.Accepting,state.Open,state.Close,System.Math.Max(100,state.PriceCents-500));w.Rebuild();},18),90,42);
                Ui.Size(Ui.Label(prices,GameText.Format("{0}/次",Money.FromCents(state.PriceCents)),21),150);
                Ui.Size(Ui.Button(prices,"+ ¥5",()=>{S.ConfigureVenue(place.Id,state.Accepting,state.Open,state.Close,System.Math.Min(100000,state.PriceCents+500));w.Rebuild();},18),90,42);
                if (place.Id == CityLifeCatalog.PachinkoVenue) BuildPachinkoMachineSettings(w.Content, w, state);
                if (!S.VenueHasAttendant(shop)) Ui.Notice(w.Content, GameText.Translate("当前无人值守 · 暂停接待"));
                if(shop.Employee!=null)
                {
                    PersonSummary(w.Content, S.PersonIdOf(shop.Employee), GameText.Translate(shop.Employee.Name), GameText.Format("值守员 · 日薪 {0}",shop.Employee.DailyWage));
                    Ui.Size(Ui.Button(w.Content,GameText.Translate("调整值守班次"),()=>OpenEmployeeShift(shop.Employee.Id,w),18),-1,42);
                    Ui.Size(Ui.Button(w.Content,GameText.Translate("员工与排班"),OpenEmployeesPanel,18),-1,42);
                }
                if(S.StaffCommitted(shop)<GameSession.StaffLimit(shop.Place.Size))
                {
                    Line(w.Content, S.Candidates.Count == 0 ? GameText.Translate("值守招聘") : GameText.Format("值守招聘 · 今日剩 {0} 位应聘者", S.Candidates.Count), 17, Ui.Accent);
                    BuildRecruitmentNotice(w.Content, w.Rebuild);
                    foreach(var candidate in S.Candidates.Select((person,index)=>new{person,index}).ToArray())
                    {
                        var c=candidate;
                        var row = PersonSummary(w.Content, S.PersonIdOf(c.person), GameText.Translate(c.person.Name), GameText.Format("日薪 {0}",c.person.DailyWage), 46);
                        Ui.Size(Ui.Button(row,GameText.Translate("雇佣值守员"),()=>{S.Hire(c.index);w.Rebuild();},17,Ui.ButtonBg,S.CandidateAvailable(c.person)),135,36);
                    }
                }
                Line(w.Content,GameText.Translate(bar ? "吧台顾客" : "在场顾客 / 预约"),18,Ui.Accent);
                var customers=GoodsList(w.Content,120);
                if (bar)
                {
                    foreach (var patron in patrons)
                        PersonSummary(customers, patron.PersonId, BarName(patron.PersonId), GameText.Format("约 {0} 离开", BarClock(patron.Leaves)), 46);
                }
                else
                {
                    foreach (var customer in state.CustomersHere)
                        PersonSummary(customers, customer.PersonId, GameText.Translate(S.CityPerson(customer.PersonId)?.Name ?? customer.PersonId),
                            (customer.Started < 0 ? GameText.Translate("尚未到场") : GameText.Format("使用中 · 剩余 {0} 分钟", System.Math.Max(0, customer.Until - S.Clock.Now.TotalMinutes))) + " · " + Money.FromCents(customer.PriceCents), 46);
                }
                if(occupants==0)Line(customers,GameText.Translate("暂无顾客"),17,Ui.Dim);
                var actions=Ui.Row(w.Content,44,8);
                Ui.Size(Ui.Button(actions,GameText.Translate("自己使用场地（免费）"),()=>{w.Close();OpenCityVenue(place);},17,Ui.ButtonHot),-1,44,1).name="VenueOwnerUse";
                Ui.Size(Ui.Button(actions,GameText.Translate("原有物品 / 搬运"),()=>OpenVenueLegacyAssets(shop),17),-1,44,1).name="VenueLegacyAssets";
                Ui.Size(Ui.Button(actions,GameText.Translate("退租 / 结束自营"),()=>ConfirmCloseShop(shop),17,Ui.ButtonDanger),-1,44,1);
                Ui.Size(Ui.Button(w.Content,GameText.Translate("返回场地"),w.Close,18, Ui.ButtonSecondary),-1,42);
                Ui.Size(Ui.Button(w.Content,GameText.Translate("返回街上"),()=>{CloseAllWindows();_ctrl.LeaveCurrentPlace();},18, Ui.ButtonDanger),-1,42);
            });
        }
        private void OpenVenueLegacyAssets(OwnedShop shop)
        {
            OpenWindow("原有物品 · 保留并可转出",850,650,w=>
            {
                Para(w.Content,GameText.Translate("以前放入的库存、后仓、家具和展示整机继续保留；它们不会在场馆内零售，也不会自动被覆盖。货物可用货车转出。"),18);
                Line(w.Content,GameText.Format("原库存占用 {0:0.#} 格 · 原装修 {1} 件", shop.Sim.Stock.UsedSpace, shop.Layout.Count),18,Ui.Accent);
                Ui.Size(Ui.Button(w.Content,GameText.Translate("查看后仓与临时存放"),OpenShopLockerWindow,18),-1,42);
                Ui.Size(Ui.Button(w.Content,GameText.Translate("叫货车转移物品"),OpenTruckWindow,18),-1,42);
                foreach(var tier in shop.Sim.DisplayPcs.ToArray())
                {
                    int value=tier;
                    Ui.Size(Ui.Button(w.Content,GameText.Format("拆回原展示整机（档位 {0}）", GameText.Translate(PartCatalog.TierName(tier))),()=>{shop.Sim.DisassembleDisplay(value);w.Rebuild();},17),-1,40);
                }
                foreach(var furniture in shop.Layout.Select((item,index)=>new{item,index}).ToArray())
                {
                    var f=furniture;
                    Ui.Size(Ui.Button(w.Content,GameText.Format("收回旧家具：{0}", GameText.Translate(FurnitureCatalog.Get(f.item.Id)?.Name??f.item.Id)),()=>{S.RecoverVenueFurniture(shop.Place.Id,f.index);w.Rebuild();},17),-1,40);
                }
            });
        }
    }
}
