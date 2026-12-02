using System;
using System.Collections.Generic;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private static RectTransform BuyerScroll(Transform parent)
        {
            var list=Ui.Scroll(parent);
            var area=(RectTransform)list.parent.parent;
            var layout=Ui.Size(area).GetComponent<LayoutElement>();
            layout.minHeight=100; layout.flexibleHeight=1;
            return list;
        }

        public void OpenShopBuyers()
        {
            if(!S.InPlayerShop)return;
            OpenShopBuyers(S.CurrentShop);
        }
        public void OpenShopBuyers(OwnedShop shop)
        {
            if(shop?.Rented!=true || !S.InPlayerShop&&!S.CanUseHomeWorkbench)return;
            OpenWindow(GameText.Format("进货员 · {0}",S.ShopTitle(shop,GameText.Render)),960,800,w=>
            {
                if(!shop.Rented){w.Close();return;}
                var buyers=S.Employees.Where(x=>x.Shop==shop&&x.Role==EmployeeRole.Buyer).ToArray();
                Line(w.Content,GameText.Format("{0} 名进货员 · 送达本店后仓",buyers.Length),20,Ui.Accent);
                var list=BuyerScroll(w.Content);
                list.parent.parent.name="ShopBuyersList";
                if(buyers.Length==0)
                {
                    Line(list,GameText.Translate("本店还没有进货员"),22);
                    Ui.Size(Ui.Button(list,GameText.Translate(S.InPlayerShop?"招聘进货员":"管理员工"),()=>{if(S.InPlayerShop){w.Close();OpenDock();SelectTab(ShopTab.Staff);}else OpenEmployeesPanel();},18),-1,42);
                }
                foreach(var assignment in buyers)
                {
                    var person=assignment.Person;
                    var plan=person.PurchasePlan??new EmployeePurchasePlan();
                    PersonSummary(list,S.PersonIdOf(person),GameText.Translate(person.Name),GameText.Translate(S.EmployeeStatus(assignment)));
                    string frequency=plan.Daily?plan.FrequencyText:"定期采购未启用 / 已暂停";
                    Line(list,GameText.Translate(frequency)+" · "+GameText.Translate(plan.InventoryThreshold?"库存阈值补货":"固定数量清单"),17);
                    if(plan.Daily)Line(list,GameText.Dialogue(S.EmployeePurchaseNextText(person.Id)),15,Ui.Dim);
                    var items=plan.Items??Array.Empty<PurchaseLine>();
                    if(items.Length==0)Line(list,GameText.Translate("还没有选择要进的货"),17,Ui.Dim);
                    foreach(var line in items.Take(5))
                    {
                        var offer=S.EmployeePurchaseOffer(line,plan.SourceId);
                        Para(list,GameText.Translate(GameSession.PurchaseItemName(line))+" ×"+line.Count+" · "+GameText.Translate(offer?.Source.Name??"货源不可用"),17);
                    }
                    if(items.Length>5)Line(list,GameText.Format("另有 {0} 种商品",items.Length-5),16,Ui.Dim);
                    if(items.Length>0||plan.InventoryThreshold)
                    {
                        var quote=S.EstimateEmployeePurchase(person.Id);
                        Line(list,GameText.Translate(GameSession.PurchaseTransportName(plan.Transport))
                            +(quote.Error==null?" · "+GameText.Format("计划每次预计 {0}",quote.Total):""),16,Ui.Dim);
                    }
                    var recent=S.EmployeePurchaseRecords(shop.Place.Id,person.Id).FirstOrDefault();
                    if(recent!=null)
                    {
                        Line(list,GameText.Format("最近一趟 · {0}",GameText.Translate(S.EmployeePurchaseTripStatus(recent))),18,Ui.Good);
                        Para(list,PurchaseSources(recent)+"\n"+PurchaseTripTiming(recent),16,Ui.Dim);
                    }
                    else Line(list,GameText.Translate("暂无进货记录"),17,Ui.Dim);
                    if(person.LastPurchaseNote?.StartsWith("今日自动进货未出发")==true)Para(list,GameText.Dialogue(person.LastPurchaseNote),16,Ui.Warn);
                    var actions=Ui.Row(list,42);
                    Ui.Size(Ui.Button(actions,GameText.Translate("进货记录"),()=>OpenBuyerHistory(shop,person.Id,person.Name),18),-1,-1,1);
                    Ui.Size(Ui.Button(actions,GameText.Translate(items.Length==0?"设置进货":"调整进货"),()=>OpenEmployeePurchase(person.Id,w),18,Ui.ButtonHot),-1,-1,1);
                    var divider = Ui.Size(Ui.Panel(list, "Divider", Ui.Edge), -1, 1);
                    divider.raycastTarget = false;
                }
                var footer=Ui.Row(w.Content,44);
                footer.name="ShopBuyersActions";
                Ui.Size(Ui.Button(footer,GameText.Translate("管理员工"),()=>ManageBuyerEmployees(w),18),-1,-1,1);
                Ui.Size(Ui.Button(footer,GameText.Translate("本店进货记录"),()=>OpenBuyerHistory(shop),18),-1,-1,1).name="ShopBuyerHistory";
            },scrollContent:false);
        }

        private void ManageBuyerEmployees(Window parent)
        {
            OpenEmployeesPanel();
            _windows.Last().OnClosed+=()=>{parent.Rebuild();RebuildDock();};
        }

        private EmployeePurchaseReceiptLine[] PurchaseReceiptLines(EmployeePurchaseTrip trip) =>
            trip.ReceiptLines??(trip.Items??Array.Empty<PurchaseLine>()).Select(item=>new EmployeePurchaseReceiptLine
            {
                SourceId=item.SourceId, SourceName=S.City.HasPlace(item.SourceId)?S.City.GetPlace(item.SourceId).Name:"原货源",
                ProductName=GameSession.PurchaseItemName(item),Count=item.Count
            }).ToArray();

        private Place ReceiptPurchaseDestination(string sourceId) => S.City.HasPlace(sourceId)
            ? S.PurchaseDestination(S.City.GetPlace(sourceId)) : null;

        private string PurchaseSources(EmployeePurchaseTrip trip) => string.Join(" → ", PurchaseReceiptLines(trip)
            .Select(r => GameText.Translate(ReceiptPurchaseDestination(r.SourceId)?.Name ?? r.SourceName)).Distinct());
        private static string PurchaseTime(long minute) => GameText.Render(null,$"{new GameTimestamp(Math.Max(0,minute))}");
        private string PurchaseTripTiming(EmployeePurchaseTrip trip)
        {
            if(trip.DepartAt<=0&&!trip.CostsRecorded)return GameText.Format("旧采购：未记录出发时间 · {0}",trip.Delivered
                ? GameText.Translate("已送达") : GameText.Format("预计送达 {0}",PurchaseTime(trip.DeliveryAt)));
            long elapsed=Math.Max(0,Math.Min(S.Clock.Now.TotalMinutes,Math.Max(trip.ReturnAt,trip.DeliveryAt))-trip.DepartAt);
            var departure = new GameTimestamp(Math.Max(0, trip.DepartAt));
            long total = Math.Max(trip.ReturnAt,trip.DeliveryAt)-trip.DepartAt;
            var departed = GameText.Format("出发 {0}（{1}）",PurchaseTime(trip.DepartAt),GameText.Translate(Ui.WeekdayName(departure.Date.Weekday)));
            var delivered = GameText.Format(trip.Delivered?"已送达 {0}":"预计送达 {0}",PurchaseTime(trip.DeliveryAt));
            var duration = trip.Returned&&trip.Delivered?GameText.Format("全程 {0} 分钟（游戏时间）",total)
                :GameText.Format("已用 {0} 分钟 · 预计全程 {1} 分钟（游戏时间）",elapsed,total);
            return departed+"\n"+delivered+" · "+duration;
        }

        private void OpenBuyerHistory(OwnedShop shop,string employeeId=null,string employeeName=null)
        {
            var expanded=new HashSet<int>{0};
            OpenWindow(GameText.Format("进货记录 · {0}",employeeName==null?S.ShopTitle(shop,GameText.Render):GameText.Translate(employeeName)),1000,820,w=>
            {
                var records=S.EmployeePurchaseRecords(shop.Place.Id,employeeId);
                Line(w.Content,GameText.Translate("实际采购记录 · 按出发时间倒序 · 时间均为游戏时间"),18,Ui.Accent);
                var list=BuyerScroll(w.Content);
                list.parent.parent.name="BuyerHistoryList";
                if(records.Length==0)Para(list,GameText.Translate("暂无进货记录。首次出发后会记录采购地点、商品、耗时与费用。"),19,Ui.Dim);
                for(int i=0;i<records.Length;i++)
                {
                    int index=i;var trip=records[i];
                    Line(list,GameText.Translate(trip.EmployeeName)+" · "+GameText.Translate(S.EmployeePurchaseTripStatus(trip)),21,Ui.Accent);
                    Para(list,PurchaseSources(trip),18);
                    Para(list,PurchaseTripTiming(trip),17);
                    Line(list,GameText.Format(trip.Returned?"员工已返店 {0}":"员工预计返店 {0}",PurchaseTime(trip.ReturnAt)),16,Ui.Dim);
                    Ui.Size(Ui.Button(list,GameText.Translate(expanded.Contains(i)?"收起采购明细":"展开采购明细"),()=>{if(!expanded.Add(index))expanded.Remove(index);w.Rebuild();},17),-1,36);
                    if(expanded.Contains(i))BuildBuyerReceipt(list,trip);
                    Line(list,"────────────────────────",16,Ui.Dim);
                }
                Ui.Size(Ui.Button(w.Content,GameText.Translate("返回进货员"),w.Close,18,Ui.ButtonHot),-1,44).name="BuyerHistoryBack";
            },scrollContent:false);
        }

        private void BuildBuyerReceipt(Transform parent,EmployeePurchaseTrip trip)
        {
            var legs=trip.TravelLegs??Array.Empty<CityRoute>();
            foreach(var source in PurchaseReceiptLines(trip).GroupBy(r => legs.Any(l => l.TargetPlaceId == r.SourceId)
                ? r.SourceId : ReceiptPurchaseDestination(r.SourceId)?.Id ?? r.SourceId))
            {
                string name = ReceiptPurchaseDestination(source.Key)?.Name ?? source.First().SourceName;
                Line(parent,name,18,Ui.Accent);
                var leg=legs.FirstOrDefault(r=>r.TargetPlaceId==source.Key);
                if(leg!=null)
                {
                    var next=legs.FirstOrDefault(r=>r.DepartMinute>=leg.ArriveMinute&&r!=leg);
                    long complete=next?.DepartMinute??trip.BoughtAt;
                    Para(parent,(S.Clock.Now.TotalMinutes>=leg.ArriveMinute?"到店 ":"预计到店 ")+PurchaseTime(leg.ArriveMinute)+"\n"
                        +(S.Clock.Now.TotalMinutes>=complete?"采购完成 ":"预计采购完成 ")+PurchaseTime(complete)
                        +" · 店内采购 "+Math.Max(0,complete-leg.ArriveMinute)+" 分钟",16,Ui.Dim);
                }
                else Line(parent,"旧采购未保存该货源的到店时间",16,Ui.Dim);
                foreach(var item in source)
                    Para(parent,item.ProductName+" ×"+item.Count+(trip.CostsRecorded?" · 单价 "+Money.FromCents(item.UnitCents):"")
                        +(item.SourceName != name ? " · " + item.SourceName : ""),18);
            }
            Line(parent,GameSession.PurchaseTransportName(trip.Transport),17,Ui.Dim);
            if(trip.CostsRecorded)
                Para(parent,"本趟已付：货款 "+Money.FromCents(trip.GoodsCents)+" + 车费 "+Money.FromCents(trip.TravelCents)
                    +" + 运费 "+Money.FromCents(trip.FreightCents)+" = "+Money.FromCents(trip.GoodsCents+trip.TravelCents+trip.FreightCents),18,Ui.Good);
            else Line(parent,"旧采购未保存费用明细",17,Ui.Dim);
            if(!string.IsNullOrEmpty(trip.SkippedNote))Para(parent,"部分未购："+trip.SkippedNote,17,Ui.Warn);
            Line(parent,trip.Delivered?"本次货物已进入本店后仓。":"货物尚未入库。",17,trip.Delivered?Ui.Good:Ui.Dim);
        }
    }
}
