using System;
using System.Linq;
using PCShopSell.Core.Session;
using PCShopSell.Game.Runtime;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private int _lanternTier,_lanternStyle;
        private enum NeighborhoodEvent { BloodDonation, LostChild, RoofLeak, LanternFestival }

        internal void OpenBloodDonation() => OpenWindow("献血车", 680, 480,
            w => BuildNeighborhoodEvent(w, NeighborhoodEvent.BloodDonation), fitContent: true);
        internal void OpenLostChild() => OpenWindow("帮孩子找家人", 700, 555,
            w => BuildNeighborhoodEvent(w, NeighborhoodEvent.LostChild), fitContent: true);
        private void OpenRoofLeak() => OpenWindow("漏水维修", 690, 510,
            w => BuildNeighborhoodEvent(w, NeighborhoodEvent.RoofLeak), fitContent: true);
        internal void OpenLanternFestival() => OpenWindow("桥东花灯会", 860, 740,
            w => BuildNeighborhoodEvent(w, NeighborhoodEvent.LanternFestival), fitContent: true);

        private void BuildNeighborhoodEvent(Window w, NeighborhoodEvent kind)
        {
            void Action(string info,string label,Action run,bool enabled=true)
                => LifeEventAction(w.Content, info, label, run, enabled);
            void Start(string taskKind)
            {
                var task = S.LifeTasks.FirstOrDefault(x => x.Kind == taskKind);
                if (task != null && S.StartLifeTask(task.Id)) ResumeLifeEvent();
                else w.Rebuild();
            }
            var blood=S.BloodDonation;
            if(kind==NeighborhoodEvent.BloodDonation&&blood!=null)
            {
                Para(w.Content, GameText.Dialogue(blood.Message), 18);
                if (blood.Stage == "done") return;
                if (!AtLifeEventPlace(GameSession.LifeServicePlace))
                {
                    Action("桥东服务站前", "前往献血车", () => GoToLifeEventPlace(GameSession.LifeServicePlace));
                    return;
                }
                var task = S.LifeTasks.FirstOrDefault(t => t.Kind.StartsWith("blood-", StringComparison.Ordinal));
                if (task != null) BuildLifeTaskControls(w, task);
                else if (blood.Stage is "invited" or "retry")
                    Action("09:00–17:00 · 检查10分钟", "登记检查", () => { if (S.BeginBloodCheck()) Start("blood-check"); });
            }
            var child=S.LostChild;
            if(kind==NeighborhoodEvent.LostChild&&child?.Stage=="done")Line(w.Content,GameText.Dialogue(child.Message),18);
            if(kind==NeighborhoodEvent.LostChild&&child!=null&&child.Stage!="done")
            {
                Para(w.Content, GameText.Dialogue(child.Message), 18);
                var task = S.LifeTasks.FirstOrDefault(t => t.Kind is "child-handoff" or "child-reunion");
                if (task != null)
                {
                    if (child.Helper?.Route != null)
                        Para(w.Content, GameText.Translate("工作人员正在路上"), 17, Ui.Dim);
                    BuildLifeTaskControls(w, task);
                    return;
                }
                if (child.Stage != "following" && !AtLifeEventPlace(child.Place))
                {
                    Action(GameText.Format("孩子在{0}", LocalizedPlaceTitle(child.Place)), "前往", () => GoToLifeEventPlace(child.Place));
                    return;
                }
                if (!child.Asked) Action("到孩子身边问清线索", "询问孩子", () =>
                {
                    if (!S.AskLostChild()) { Toast("请先到孩子身边。"); return; }
                    string place = S.City.GetPlace(child.CluePlace).Name;
                    w.Rebuild();
                    OpenDialogue("lost_child", "走散的孩子", "", "", null, start: ctx => ctx.Finish(
                        GameText.Format("我刚才跟家人走散了。我们说过，要是找不到对方，就去{0}附近等。你能陪我过去吗？",GameText.Translate(place)),
                        "记下线索"));
                });
                if(child.Asked&&child.Helper==null)
                {
                    if (!AtLifeEventPlace(child.CluePlace))
                        Action(GameText.Format("陪孩子去{0}", LocalizedPlaceTitle(child.CluePlace)), "按线索找家人",
                            () => { if (S.EscortLostChild()) GoToLifeEventPlace(child.CluePlace); });
                    else Action("当面确认后交接5分钟", "与家人确认", () =>
                    {
                        if (!S.ReuniteLostChild()) { Toast("需先询问，并陪孩子到实际家人身边。"); w.Rebuild(); return; }
                        OpenActivityReply(child.Parent, "对，是我们家孩子。我刚才一直在这儿等，谢谢你陪孩子过来。", "继续交接",
                            () => { if (!w.Closed) Start("child-reunion"); });
                    });
                }
                if(child.Helper==null)
                {
                    if (!AtLifeEventPlace(GameSession.LifeServicePlace))
                        Action("陪孩子前往服务站", "去服务站", () => { if (S.EscortLostChild()) GoToLifeEventPlace(GameSession.LifeServicePlace); });
                    if (child.Stage != "following" || AtLifeEventPlace(GameSession.LifeServicePlace))
                        Action("工作人员实际赶到孩子身边", "联系工作人员", () => { S.ContactChildHelper(); w.Rebuild(); });
                }
            }
            var leak=S.RoofLeak;
            if(kind==NeighborhoodEvent.RoofLeak&&leak?.Fixed==true)Line(w.Content,GameText.Dialogue(leak.Message),18);
            if(kind==NeighborhoodEvent.RoofLeak&&leak!=null&&!leak.Fixed)
            {
                Line(w.Content,GameText.Format("{0} · 漏水",LocalizedPlaceTitle(leak.Shop)),20,Ui.Accent);
                Para(w.Content,GameText.Dialogue(leak.Message)+(leak.Water>=3?" "+GameText.Translate("积水使到店客流减少20%。"):""),17);
                if (!AtLifeEventPlace(leak.Shop))
                    Action("到原门店处理", "前往", () => GoToLifeEventPlace(leak.Shop));
                else if (S.LifeTasks.FirstOrDefault(t => t.Kind == "leak-bucket") is LifeEventTask bucket)
                    BuildLifeTaskControls(w, bucket);
                else if (!leak.Bucket)
                    Action("5分钟放桶，临时接水", "放接水桶", () => { if (S.PlaceLeakBucket()) Start("leak-bucket"); });
                if(leak.Worker==null)Action("¥2,000 · 师傅到店后修60分钟","请师傅维修",()=>{S.RequestLeakRepair();w.Rebuild();});
                else if (leak.Worker.Route == null && S.LifeTasks.FirstOrDefault(t => t.Kind == "leak-repair") is LifeEventTask repair)
                    Line(w.Content, GameText.Format("还需{0}分钟", repair.Remaining), 17);
            }
            var festival=S.LanternFestival;
            if(kind==NeighborhoodEvent.LanternFestival&&festival!=null)
            {
                Para(w.Content, GameText.Dialogue(festival.Message), 18);
                if(festival.Active)
                {
                    bool here = AtLifeEventPlace(GameSession.LifeServicePlace);
                    if (!here)
                        Action(S.FestivalOpen ? "正在举办" : "尚未开场，时间到后再来", "前往花灯会",
                            () => GoToLifeEventPlace(GameSession.LifeServicePlace));
                    if (here && S.LifeTasks.FirstOrDefault(t => t.Kind.StartsWith("lantern-", StringComparison.Ordinal)) is LifeEventTask work)
                        BuildLifeTaskControls(w, work);
                    else if (here && S.FestivalOpen)
                    {
                    var row=Ui.Row(w.Content,40,6);
                    for(int tier=0;tier<2;tier++){int n=tier;Ui.Size(Ui.Button(row,GameText.Translate(tier==0?"纸艺 ¥300":"精制 ¥1,000"),()=>{_lanternTier=n;w.Rebuild();},17,Ui.SelectedButton(_lanternTier==tier)),-1,38,1);}
                    var shapes=Ui.Row(w.Content,40,6);
                    for(int i=0;i<3;i++)
                    {
                        int style=i;
                        var button=Ui.Size(Ui.Button(shapes,GameText.Translate(new[]{"圆月","莲花","宫灯"}[i]),()=>{_lanternStyle=style;w.Rebuild();},17,Ui.SelectedButton(_lanternStyle==i)),-1,38,1);
                        ItemButtonPortrait(button,NeighborhoodGoods.Lanterns[_lanternTier*3+i].Id,30);
                    }
                    Action("现场制作10分钟，开始时付款","开始做灯",()=>{if(S.BeginLanternCraft(_lanternTier,_lanternStyle))Start("lantern-craft");else Toast("请在花灯会开放时到现场，先完成已有制作。");});
                    foreach(var light in NeighborhoodGoods.Lanterns.Where(x=>S.Backpack.GiftCount(x.Id)>0))
                    {
                        var item=light;var slots=Ui.Row(w.Content,40,6);
                        ItemPortrait(slots,item.Id,34);
                        Ui.Size(Ui.Label(slots,GameText.Translate(item.Name)+" ×"+S.Backpack.GiftCount(item.Id),17),0,38,1);
                        for(int i=0;i<3;i++){int slot=i;Ui.Size(Ui.Button(slots,GameText.Format("挂到{0}号位",i+1),()=>{S.HangFestivalLantern(item.Id,slot);w.Rebuild();},16,Ui.ButtonBg,festival.Hung[i]<0),154,38);}
                    }
                    if(festival.PendingRiddle>=0)
                    {
                        int i=festival.PendingRiddle;Line(w.Content,GameText.Dialogue(GameSession.FestivalRiddles[i]),18,Ui.Accent);
                        for(int j=0;j<3;j++){int answer=j;Action(GameSession.FestivalAnswers[i][j],"选这个",()=>{S.AnswerFestivalRiddle(answer);w.Rebuild();});}
                    }
                    else for(int i=0;i<3;i++){int index=i;if((festival.RiddleMask&(1<<i))==0)Action(GameText.Format("第{0}盏灯谜 · 观察5分钟",i+1),"看看灯谜",()=>{if(S.BeginFestivalRiddle(index))Start("lantern-riddle");else Toast("请在花灯会现场，完成当前灯谜后再选。");});}
                    Action("沿小摊逛10分钟，可选购挂灯制作","逛逛小摊",()=>{if(S.BrowseFestivalStall())Start("lantern-browse");else Toast("请在开放时到场，本次同行或独自游览只结算一次。");});
                    }
                    foreach(var p in S.CityPeople.Where(p=>S.IsMet(p.PersonId)).OrderByDescending(p=>S.Relation(p.PersonId)).Take(5))
                    {string person=p.PersonId;Action(GameText.Format("约{0}一起逛60分钟",GameText.Translate(S.CityPerson(person)?.Name)),"邀请同行",()=>{if(!S.InviteFestivalFriend(person))Toast("已有邀约、本次已一起逛过或暂无共同空闲晚间。");w.Rebuild();});}
                }
            }
        }
    }
}
