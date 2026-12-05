using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Game.Runtime;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private int _lifeEventTab;
        public void OpenLifeEventPanel(int tab){_lifeEventTab=tab;OpenLifeEventPanel();}
        public void OpenLifeEventPanel() => OpenWindow("社区生活", 900, 780, BuildLifeEventTasks);

        private bool HasLifeEventFollowUps() => S.LifeTasks.Length > 0
            || S.LifeDonationTotal > 0 || S.LifeDog is { Stage: not "rescued" }
            || S.FluIllUntil > S.Clock.Now.TotalMinutes || S.FluProtectionUntil > S.Clock.Now.TotalMinutes
            || S.LifeGymReady || S.BloodDonation != null || S.LostChild != null
            || S.RoofLeak != null || S.LanternFestival != null
            || S.Backpack.GiftCount(NeighborhoodGoods.Nutrition.Id) > 0
            || S.Flags.Contains("life:library-invited") || S.Flags.Contains("life:school-invited")
            || S.Flags.Contains("life:fair-invited")
            || LifeEventGoods.Books.Any(book => S.Backpack.GiftCount(book.Id) > 0);

        private void BuildLifeEventTasks(Window w)
        {
            var tabs=Ui.Row(w.Content,40,6);
            for(int i=0;i<7;i++){int tab=i;Ui.Size(Ui.Button(tabs,GameText.Translate(new[]{"待办","小狗","图书","夜校","集市","健身","街坊"}[i]),()=>{_lifeEventTab=tab;w.Rebuild();},17,Ui.SelectedButton(_lifeEventTab==i)),-1,38,1);}
            if(_lifeEventTab==6)DrawNeighborhood(w);
            void Action(string info,string label,System.Action run,bool enabled=true,string portrait=null,bool primary=false)
            {
                var row = Ui.Row(w.Content, 42, 8);
                if (portrait != null) ItemPortrait(row, portrait, 36);
                Ui.Size(Ui.Label(row, GameText.Dialogue(info), 17), 0, 42, 1);
                Ui.Size(Ui.Button(row, GameText.Translate(label), run, 17, primary ? Ui.ButtonHot : Ui.ButtonBg, enabled), 208, 42);
            }
            foreach(var task in S.LifeTasks.Where(t=>_lifeEventTab==0))
            {
                var t=task;string name=t.Kind switch{"blood-check"=>"献血检查","blood-donate"=>"献血","blood-observe"=>"献血留观","child-handoff"=>"孩子交接","child-reunion"=>"家人确认","leak-repair"=>"屋顶维修","leak-bucket"=>"放接水桶","lantern-craft"=>"制作花灯","lantern-riddle"=>"观察灯谜","lantern-browse"=>"逛花灯会","festival-visit"=>"花灯会同行","donation"=>"募书登记","disinfect"=>"到店消毒","rest"=>"在家休息","read"=>"阅读","chat"=>"电话聊天","gym"=>"健身训练","adopt"=>"收养登记","dog-walk"=>"遛狗","book-feedback"=>"募书反馈","lesson"=>"夜校课堂",_=>"朋友邀约"};
                string place=t.Place!=null&&S.City.HasPlace(t.Place)?LocalizedPlaceTitle(t.Place):"随身进行";
                string status = t.Activity!=null ? GameText.Translate("见活动日程")
                    : t.Kind=="book-feedback" ? GameText.Render(null,$"{new GameTimestamp(t.At)}")
                    : GameText.Format("还需{0}分钟",t.Remaining);
                Line(w.Content,GameText.Translate(name)+" · "+GameText.Translate(place)+" · "+status,18,Ui.Accent);
                if(t.Place!=null&&S.City.HasPlace(t.Place)&&S.CurrentPlace?.Id!=t.Place)
                    Action("到场后继续","前往",()=>{CloseAllWindows();_ctrl.GoToPlace(S.City.GetPlace(t.Place));}, primary:true);
                if(t.Activity!=null)Action("需与人物实际同场","查看预约",()=>OpenCityActivityDetail(t.Activity));
                else if(t.Kind=="leak-repair")Line(w.Content,GameText.Translate("师傅到场后自动施工，可离店；无需按开始。"),17);
                else if (t.Kind == "chat" && !t.Started)
                    Action(GameText.Format("打给{0}",GameText.Translate(S.CityPerson(t.Person)?.Name ?? "老朋友")), "拨打电话", () => OpenLifeTaskCall(w, t.Id, t.Person));
                else if(t.Kind!="book-feedback")
                    Action(t.Fee>0?GameText.Format("开始时支付{0}",Money.FromYuan(t.Fee)):t.Kind=="dog-walk"?"需在街上实际走动20米以上":"实际时间推进，离开暂停",t.Started?"暂停":"开始",()=>
                    {if(t.Started){S.PauseLifeTask(t.Id);w.Rebuild();}else if(S.StartLifeTask(t.Id)){CloseWindowSilently(w);S.Time.SetPaused(false);}});
        }
        if(_lifeEventTab==0&&S.LifeDonationTotal>0)Line(w.Content,GameText.Format("募书累计登记{0} · 购书余款{1}",
            Money.FromYuan(S.LifeDonationTotal),Money.FromYuan(S.LifeLibraryUnspent)),17);
        if(_lifeEventTab==0&&S.FluIllUntil>S.Clock.Now.TotalMinutes)
        {
            Action(GameText.Format("对症药 {0} · 每天一次 · 健康 −{1}", Money.FromYuan(20), GameSession.IllnessMedicineHealthLoss),
                "吃药", () => { S.TakeLifeFluMedicine(); w.Rebuild(); });
            if (S.NearbyHospital() is { } hospital)
                Action(GameText.Format("到院看诊付 {0}", GameSession.OutpatientFee), "前往医院", () =>
                {
                    if (S.BeginOutpatientVisit(hospital)) CloseWindowSilently(w);
                });
        }
        if(_lifeEventTab==0&&S.FluProtectionUntil>S.Clock.Now.TotalMinutes)Line(w.Content,GameText.Render(null,$"店内防护至 {new GameTimestamp(S.FluProtectionUntil)}"),17);
        var dog=S.LifeDog;
        if(_lifeEventTab==1&&dog!=null&&dog.Stage!="rescued")
        {
            Line(w.Content,GameText.Format("小狗 · {0} · 饱食度{1} · 亲近{2}",
                GameText.Translate(dog.Stage=="adopted"?"已收养":dog.Stage=="adopting"?"登记安置中":"等待救助"),dog.Hunger,dog.Bond),20,Ui.Accent);
            string site=dog.Stage=="stray"?dog.Place:dog.Stage=="adopting"?GameSession.LifeServicePlace:S.Home.Id;
            if(S.City.HasPlace(site))Action(LocalizedPlaceTitle(site),"前往",()=>{CloseAllWindows();_ctrl.GoToPlace(S.City.GetPlace(site));});
            Action("消耗一份实际犬粮，每天一次","喂食",()=>{if(!S.FeedLifeDog())Toast(GameText.Translate("需在狗旁、带犬粮，今天尚未喂过。"));w.Rebuild();});
            if(dog.Stage=="adopting")
            {var task=S.LifeTasks.FirstOrDefault(t=>t.Kind=="adopt");if(task!=null)Action("到服务站完成收养登记","办理安置",()=>{if(S.StartLifeTask(task.Id)){CloseWindowSilently(w);S.Time.SetPaused(false);}});}
            if(dog.Stage=="stray")
            {Action("基础用品与登记¥800，之后到服务站办理","收养",()=>{S.AdoptLifeDog();w.Rebuild();});Action("与救助者现场交接","联系救助",()=>{S.RescueLifeDog();w.Rebuild();});}
            if(dog.Stage=="adopted")Action("从家里带出门，实际步行10分钟","遛狗",()=>{if(S.WalkLifeDog()){var task=S.LifeTasks.First(t=>t.Kind=="dog-walk");if(S.StartLifeTask(task.Id)){CloseWindowSilently(w);S.Time.SetPaused(false);}}});
            Action("服务站购买，¥40/份","买3份犬粮",()=>{if(!S.BuyLifeDogFood(3))Toast(GameText.Translate("请到营业中的桥东服务站购买，并留够现金和载重。"));w.Rebuild();},portrait:LifeEventGoods.DogFood.Id);
        }
        if(_lifeEventTab==5&&S.LifeGymReady)
        {
            Line(w.Content,GameText.Format("健身场 · 已完成{0}/3轮",S.LifeGymRounds),20,Ui.Accent);
            foreach(var mode in new[]{0,1,2,3}){int m=mode;Action(new[]{"快走10分钟","器械10分钟","拉伸10分钟","休息5分钟"}[m],"选择",()=>{if(S.LifeGymRound(m)){var task=S.LifeTasks.First(t=>t.Kind=="gym");if(S.StartLifeTask(task.Id)){CloseWindowSilently(w);S.Time.SetPaused(false);}}});}
            Action("林荫里健身场","前往",()=>{CloseAllWindows();_ctrl.GoToPlace(S.City.GetPlace(GameSession.LifeFitnessPlace));});
        }
        if(_lifeEventTab==2&&S.Flags.Contains("life:library-invited"))
        {
            Line(w.Content,GameText.Translate("桥东图书角"),20,Ui.Accent);
            for(int b=0;b<3;b++)
            {
                int n=b;var book=LifeEventGoods.Books[b];string old=LifeEventGoods.Books.FirstOrDefault(x=>x.Id!=book.Id&&S.Backpack.GiftCount(x.Id)>0)?.Id;
                string status = GameText.Format("{0} · 架上{1}本",GameText.Translate(book.Name),S.LifeBookStock[b]);
                if (old != null) status += " · " + GameText.Format("交出{0}",GameText.Translate(PCShopSell.Core.Home.Gifts.Get(old).Name));
                Action(status,S.Flags.Contains("life:first-book")?"用随身书交换":"首次领一本",()=>{if(!S.BorrowLifeBook(n,old))Toast(GameText.Translate("请到服务站与叶书见面，并带书交换。"));w.Rebuild();},portrait:book.Id);
            }
        }
        foreach(var book in LifeEventGoods.Books.Where(b=>_lifeEventTab==2&&S.Backpack.GiftCount(b.Id)>0))
        {string id=book.Id;Action(GameText.Format("{0} · 在家阅读30分钟",GameText.Translate(book.Name)),"阅读",()=>{if(S.ReadLifeBook(id)&&S.CurrentPlace==S.Home){var task=S.LifeTasks.First(t=>t.Kind=="read");if(S.StartLifeTask(task.Id)){CloseWindowSilently(w);S.Time.SetPaused(false);return;}}_lifeEventTab=0;w.Rebuild();},portrait:id);}
        if(_lifeEventTab==3&&S.Flags.Contains("life:school-invited"))
        {
            Line(w.Content,GameText.Translate("桥东夜校 · 19:00晚课"),20,Ui.Accent);var c=S.LifeCourse;
            if(c==null||c.Lessons>=4)
                for(int n=0;n<3;n++){int course=n;Action(GameText.Format("{0} · 四节¥1,000",GameText.Translate(new[]{"经营记账","采购实务","沟通练习"}[n])),"报名",()=>{S.EnrollLifeCourse(course,false);w.Rebuild();});
                    if(S.IsMet("life_ning"))Action("与顾宁一起上这门课","同行报名",()=>{S.EnrollLifeCourse(course,true);w.Rebuild();});}
            else
            {
                Line(w.Content,GameText.Format("已上{0}/4节 · 正确练习{1}次",c.Lessons,c.Score),18);
                bool active=S.CityActivities.Any(a=>a.Id==c.Activity&&a.Active);
                Action(active?"本节已预约，完成后可约下节":"约下节或补未完成的课，不再交学费","预约下一节",()=>{S.BookLifeLesson();w.Rebuild();},!active);
                if(c.Activity!=null)
                {
                    Action("到场后可作答并结算本节课","查看课堂",()=>OpenCityActivityDetail(c.Activity));
                }
            }
        }
        var music=S.LifeTasks.FirstOrDefault(t=>t.Kind=="music"&&!t.Done);
        if(_lifeEventTab==0&&music!=null)
            Action("到场可以合唱或打赏","查看街头听歌",()=>OpenCityActivityDetail(music.Activity));
        if(_lifeEventTab==4&&S.Flags.Contains("life:fair-invited"))
        {
            Line(w.Content,GameText.Translate("周末禾田集市"),20,Ui.Accent);var stall=S.LifeStall;
            if(stall!=null&&!stall.Done)
            {Line(w.Content,GameText.Format("{0} · 余{1}件 · 已售{2}件 · 单价{3}",GameText.Translate(stall.Name),stall.Remaining,stall.Sold,Money.FromCents(stall.Price)),18);
                Line(w.Content,GameText.Dialogue(stall.Message??"等待顾客"),17);Action("四小时租期，到场领回未售物品",stall.Ended?"领回未售":"收摊",()=>{S.EndLifeFair();w.Rebuild();});}
            else foreach(var item in S.EventIdleItems)
            {
                var i=item;var original=i.Furniture?PCShopSell.Core.Home.FurnitureCatalog.Get(i.Id).Price:PCShopSell.Core.Home.Gifts.Get(i.Id).Price;
                ItemLabel(w.Content,i.Id,GameText.Format("{0} ×{1} · 寄售1件，摊位费¥200",GameText.Translate(i.Name),i.Count),18);
                foreach(int p in new[]{100,90,70}){int price=p;Action(GameText.Format("单价 {0}（原价{1}%）",original.Scale(price/100.0),p),"摆摊1件",()=>{if(S.StartLifeFair(i.Id,i.Furniture,1,price)){CloseWindowSilently(w);S.Time.SetPaused(false);}else Toast(GameText.Translate("请在周末17点前到禾田集市，并留足摊位费。"));});}
                if(i.Count>1)Action(GameText.Format("全部{0}件，原价九折",i.Count),"全部寄售",()=>{if(S.StartLifeFair(i.Id,i.Furniture,i.Count,90)){CloseWindowSilently(w);S.Time.SetPaused(false);}});
            }
            Action("禾田集市","前往",()=>{CloseAllWindows();_ctrl.GoToPlace(S.City.GetPlace(GameSession.LifeFairPlace));});
        }
        if (S.ManualActivityClockPaused && S.RunningCityActivity is CityActivity activity)
            Action("完成现场操作后结算时间", "继续活动", () => OpenCityActivityDetail(activity.Id));
        else if(S.RunningCityActivity!=null||S.LifeTasks.Any(t=>t.Started))Action("时间随实际世界推进","收起，继续",()=>{CloseWindowSilently(w);S.Time.SetPaused(false);});
        Action("服务站有图书角、晚课与主粮","前往服务站",()=>{CloseAllWindows();_ctrl.GoToPlace(S.City.GetPlace(GameSession.LifeServicePlace));});
        }

        private void OpenLifeTaskCall(Window parent, string taskId, string personId)
        {
            var session = S;
            var friend = session.CityPerson(personId);
            if (friend == null || !session.StartLifeTask(taskId)) return;
            OpenDialogue(personId, friend.Name, GameText.Format("{0} · 电话", GameText.Translate(session.CityPersonRole(personId))), "", null, remote: true,
                onClosed: () =>
                {
                    if (S != session) return;
                    if (!parent.Closed) CloseWindowSilently(parent);
                    session.Time.SetPaused(false);
                }, start: ctx => ctx.Show("喂，是我。好久没听到你声音了。你最近忙吗？",
                    new TalkOpt { Label = "最近在忙店里的事", Act = () => ctx.Finish("开店总有忙不完的事吧。你想说说的话，我正好有空听。", "挂断电话") },
                    new TalkOpt { Label = "你最近怎么样？", Act = () => ctx.Finish("前几天路过常去的那条街，还想起咱们上次在那儿碰见。等都有空了，再出来坐坐吧。", "挂断电话") }));
        }

        private void BuildLifeActivityInteraction(Window w, CityActivity activity)
        {
            if (activity.DefinitionId == GameSession.NightSchoolActivityId)
            {
                var lesson = S.LifeTasks.FirstOrDefault(t => t.Activity == activity.Id && t.Kind == "lesson");
                if (lesson == null) return;
                Line(w.Content, GameText.Dialogue(S.LifeLessonQuestion), 19, Ui.Accent);
                if (lesson.Mode >= 0)
                {
                    Line(w.Content, GameText.Translate("本节已作答，可以结算。"), 17, Ui.Good);
                    return;
                }
                var answers = S.LifeLessonAnswers;
                for (int i = 0; i < answers.Length; i++)
                {
                    int choice = i;
                    Ui.Size(Ui.Button(w.Content, GameText.Translate(answers[i]), () =>
                    {
                        if (!S.AnswerLifeLesson(choice, out var reply)) return;
                        w.RequestRebuild();
                        OpenActivityReply("life_teacher", reply, "回到课堂");
                    }, 18), -1, 40);
                }
            }
            else if (activity.DefinitionId == GameSession.StreetMusicActivityId)
            {
                var music = S.LifeTasks.FirstOrDefault(t => t.Activity == activity.Id && t.Kind == "music");
                if (music == null) return;
                var row = Ui.Row(w.Content, 42, 6);
                Ui.Size(Ui.Button(row, GameText.Format("参与合唱 · 魅力判定（{0:0.#}）",S.EffectiveCharm),
                    () => { S.SingLifeMusic(); w.RequestRebuild(); }, 17, Ui.ButtonBg, music.Count == 0), -1, 42, 1);
                foreach (var amount in new[] { 200, 1000 })
                    Ui.Size(Ui.Button(row, GameText.Format("打赏 {0}",Money.FromYuan(amount)), () => { S.TipLifeMusic(amount); w.RequestRebuild(); }, 17, Ui.ButtonBg, music.Mode == 0), -1, 42, 1);
                if (music.Message != null) Para(w.Content, GameText.Dialogue(music.Message), 17);
            }
        }
    }
}
