using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private void BuildMcnHeader(Window w)
        {
            var c=BusinessCard(w.Content,GameText.Format("创作工作室 · 地位 {0}/100", S.BusinessStanding));
            if(!S.HasMcn)
            {
                var startup=Ui.Row(c,77,8);
                Reading(startup,UiIcon.Brand,"设立费用","¥50,000",Ui.Accent);
                Reading(startup,UiIcon.Employees,"基础日薪","¥60",Ui.Accent);
                Reading(startup,UiIcon.Profile,"每位创作者","另加 ¥30 / 天",Ui.Accent);
                Reading(startup,UiIcon.Cash,"广告收入分成","20%",Ui.Good);
                Line(c,"林荫里开放后可创办 · 需门店和名望 25 · 签约 90 天",17,Ui.Dim);
                string why=S.McnFoundBlocker;if(why!=null)Para(c,GameText.Translate(why),16,Ui.Dim);
                BusinessAction(c,"成立MCN公司 · ¥50,000",S.FoundMcn,w,why==null);
            }
            else
            {
                Line(c,GameText.Format("工作室运营中 · 当前人员日薪 {0}", Money.FromYuan(S.McnDailyWages)),17);
                Para(c,GameText.Translate("广告收入受粉丝、资源与商务关系影响，分成进入总部账本；每日消耗资源 1。分成不是利润，还要扣人员、签约与赞助支出。"),15,Ui.Dim);
                Ui.Size(Ui.Button(c,GameText.Translate("关闭工作室…"),()=>ConfirmBusiness("关闭工作室","先结束所有创作者合约；设立费用不退。关闭后停止人员费用。",()=>{S.CloseMcn();w.Rebuild();}, danger:true),16,Ui.ButtonDanger),-1,36);
            }
        }
        private void OpenCreatorRelations(string id,Window parent)
        {
            OpenWindow(GameText.Format("{0} · MCN合作", GameText.Translate(Creators.Get(id).Name)),760,450,w=>
            {
                var c=S.Creator(id);var d=Creators.Get(id);
                Line(w.Content,GameText.Translate(d.Style),21,Ui.Accent);
                Line(w.Content,GameText.Format("商务交情 {0}/100 · 抱负 {1}/100", c.Relationship, c.Ambition),18);
                var contract=BusinessCard(w.Content,GameText.Translate("MCN 合作"));
                if(c.McnUntilDay>S.Clock.Today.TotalDays)
                {
                    Line(contract,GameText.Format("剩余 {0} 天 · 本期分成 {1}", c.McnUntilDay-S.Clock.Today.TotalDays, Money.FromCents(c.McnIncomeCents)),17);
                    Ui.Size(Ui.Button(contract,GameText.Format("提前解约… 补偿 {0}", S.CreatorFee(c)),()=>ConfirmBusiness("提前解约","支付所示解约补偿，商务交情 −5。",()=>{S.EndMcnContract(id);w.Rebuild();parent.Rebuild();}, danger:true),17,Ui.ButtonDanger),-1,40);
                }
                else
                {
                    string why=S.McnContractBlocker(c);if(why!=null)Para(contract,GameText.Translate(why),16,Ui.Dim);
                    BusinessAction(contract,GameText.Format("签约 90 天 · {0}", S.CreatorFee(c) * 5),()=>{bool ok=S.SignMcnCreator(id);parent.Rebuild();return ok;},w,why==null);
                }
                Ui.Size(Ui.Button(w.Content, GameText.Translate("返回交谈"), w.Close, 17), -1, 40);
            });
        }
    }
}
