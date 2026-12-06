using System;
using System.Linq;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Game.UI
{
    public sealed partial class GameUi
    {
        private bool AtLifeEventPlace(string id) => S.CurrentPlace?.Id == id && S.Trip == null;

        private void GoToLifeEventPlace(string id)
        {
            if (string.IsNullOrEmpty(id) || !S.City.HasPlace(id)) return;
            CloseAllWindows();
            _ctrl.GoToPlace(S.City.GetPlace(id));
        }

        private void OpenLifeEventAt(string id, Action open)
        {
            if (AtLifeEventPlace(id)) open();
            else GoToLifeEventPlace(id);
        }

        private static void LifeEventAction(Transform parent, string info, string label, Action run,
            bool enabled = true, string portrait = null, bool primary = false)
        {
            var row = Ui.Row(parent, 44, 8);
            if (portrait != null) ItemPortrait(row, portrait, 36);
            Ui.Size(Ui.Label(row, GameText.Dialogue(info), 17), 0, 42, 1);
            Ui.Size(Ui.Button(row, GameText.Translate(label), run, 17, primary ? Ui.ButtonHot : Ui.ButtonBg, enabled), 174, 42);
        }

        private static string LifeTaskTitle(string kind) => kind switch
        {
            "donation" => "募书登记",
            "disinfect" => "到店消毒",
            "rest" => "在家休息",
            "chat" => "电话聊天",
            "neighbor" => "和邻居谈噪音",
            "read" => "阅读",
            "gym" => "健身训练",
            "adopt" => "收养登记",
            "dog-walk" => "遛狗",
            "book-feedback" => "募书反馈",
            "blood-check" => "献血检查",
            "blood-donate" => "献血",
            "blood-observe" => "献血留观",
            "child-handoff" => "孩子交接",
            "child-reunion" => "家人确认",
            "leak-repair" => "屋顶维修",
            "leak-bucket" => "放接水桶",
            "lantern-craft" => "制作花灯",
            "lantern-riddle" => "观察灯谜",
            "lantern-browse" => "逛花灯会",
            _ => "活动详情"
        };

        private void ResumeLifeEvent()
        {
            CloseModalWindows();
            S.Time.SetPaused(false);
            RebuildDock();
        }

        private void StartLifeEventTask(string id)
        {
            if (S.StartLifeTask(id)) ResumeLifeEvent();
        }

        private string LifeTaskActionLabel(LifeEventTask task)
        {
            if (!string.IsNullOrEmpty(task.Activity)) return "查看预约";
            if (task.Kind == "book-feedback") return null;
            if (task.Started) return "暂停";
            if (!string.IsNullOrEmpty(task.Place) && !AtLifeEventPlace(task.Place)) return "前往";
            string label = task.Kind switch
            {
                "disinfect" => "开始消毒",
                "chat" => "拨打电话",
                "rest" => "开始休息",
                "read" => "阅读",
                "donation" => "登记捐款",
                "dog-walk" => "遛狗",
                _ => "开始"
            };
            return task.Fee > 0 ? GameText.Translate(label) + " · " + Money.FromYuan(task.Fee) : label;
        }

        private void RunTrackedLifeTask(string id)
        {
            var task = S.LifeTasks.FirstOrDefault(entry => entry.Id == id);
            if (task == null) return;
            if (!string.IsNullOrEmpty(task.Activity)) OpenCityActivityDetail(task.Activity);
            else if (task.Started)
            {
                S.PauseLifeTask(id);
                UpdateQuestTracker();
                RebuildDock();
            }
            else if (!string.IsNullOrEmpty(task.Place) && !AtLifeEventPlace(task.Place)) GoToLifeEventPlace(task.Place);
            else if (task.Kind == "chat") OpenLifeTaskCall(id, task.Person);
            else StartLifeEventTask(id);
        }

        private void BuildLifeTaskControls(Window w, LifeEventTask task)
        {
            bool hasSite = !string.IsNullOrEmpty(task.Place) && S.City.HasPlace(task.Place);
            bool here = !hasSite || AtLifeEventPlace(task.Place);
            if (hasSite) Line(w.Content, LocalizedPlaceTitle(task.Place), 19, Ui.Accent);
            if (!string.IsNullOrEmpty(task.Message)) Para(w.Content, GameText.Dialogue(task.Message), 17);
            if (task.Kind == "book-feedback")
            {
                Line(w.Content, GameText.Render(null, $"{new GameTimestamp(task.At)}"), 17);
                return;
            }

            string time = GameText.Format("还需{0}分钟", task.Remaining);
            if (task.Kind == "dog-walk") time += " · " + GameText.Translate("需在街上实际走动20米以上");
            Line(w.Content, time, 17);
            if (!here)
                LifeEventAction(w.Content, LocalizedPlaceTitle(task.Place), "前往", () => GoToLifeEventPlace(task.Place), primary: true);
            if (task.Kind == "leak-repair") return;
            if (task.Started)
            {
                var row = Ui.Row(w.Content, 42, 8);
                if (here) Ui.Size(Ui.Button(row, GameText.Translate("继续"), ResumeLifeEvent, 17, Ui.ButtonHot), 0, 42, 1);
                Ui.Size(Ui.Button(row, GameText.Translate("暂停"), () => { S.PauseLifeTask(task.Id); w.Rebuild(); }, 17), 0, 42, 1);
                return;
            }
            if (!here) return;
            if (task.Kind == "chat")
            {
                string name = GameText.Translate(S.CityPerson(task.Person)?.Name ?? "老朋友");
                LifeEventAction(w.Content, GameText.Format("打给{0}", name), "拨打电话",
                    () => OpenLifeTaskCall(task.Id, task.Person), S.HasSmartphone, primary: true);
                return;
            }
            string start = GameText.Translate("开始");
            if (task.Fee > 0) start += " · " + Money.FromYuan(task.Fee);
            Ui.Size(Ui.Button(w.Content, start, () => StartLifeEventTask(task.Id), 18, Ui.ButtonHot), -1, 44);
        }

        public void OpenLifeDog()
        {
            if (S.LifeDog is not { Stage: not "rescued" }) return;
            OpenWindow("小狗", 690, 540, w =>
            {
                var dog = S.LifeDog;
                if (dog == null || dog.Stage == "rescued") { w.Close(); return; }
                bool adopting = dog.Stage == "adopting";
                string site = dog.Stage == "adopted" ? S.Home.Id : adopting ? GameSession.LifeServicePlace : dog.Place;
                string status = dog.Stage == "adopted" ? "已收养" : adopting ? "登记安置中" : "等待救助";
                Line(w.Content, GameText.Format("小狗 · {0} · 饱食度{1} · 亲近{2}", GameText.Translate(status), dog.Hunger, dog.Bond), 18, Ui.Accent);
                var tasks = S.LifeTasks;
                var pending = tasks.FirstOrDefault(t => t.Kind is "adopt" or "dog-walk" or "dog-rescue");
                if (pending != null)
                {
                    if (!string.IsNullOrEmpty(pending.Activity))
                        LifeEventAction(w.Content, "与救助者现场交接", "查看预约", () => OpenCityActivityDetail(pending.Activity));
                    else BuildLifeTaskControls(w, pending);
                }
                else if (!S.LifeDogHere)
                    LifeEventAction(w.Content, LocalizedPlaceTitle(site), "前往", () => GoToLifeEventPlace(site), primary: true);
                else if (dog.Stage == "stray")
                {
                    LifeEventAction(w.Content, "基础用品与登记¥800，之后到服务站办理", "收养", () => { if (S.AdoptLifeDog()) w.Rebuild(); });
                    LifeEventAction(w.Content, "与救助者现场交接", "联系救助", () => { if (S.RescueLifeDog()) w.Rebuild(); });
                }
                else if (dog.Stage == "adopted")
                    LifeEventAction(w.Content, "从家里带出门，实际步行10分钟", "遛狗", () =>
                    {
                        if (S.WalkLifeDog()) StartLifeEventTask(S.LifeTasks.First(t => t.Kind == "dog-walk").Id);
                    }, dog.WalkDay != S.Clock.Today.TotalDays);

                if (S.LifeDogHere)
                    LifeEventAction(w.Content, "消耗一份实际犬粮，每天一次", "喂食", () => { if (S.FeedLifeDog()) w.Rebuild(); },
                        dog.FeedDay != S.Clock.Today.TotalDays && S.Backpack.GiftCount(LifeEventGoods.DogFood.Id) > 0);
                if (!AtLifeEventPlace(GameSession.LifeServicePlace) && dog.Stage == "adopted")
                    LifeEventAction(w.Content, "服务站购买，¥40/份", "前往服务站", () => GoToLifeEventPlace(GameSession.LifeServicePlace));
            }, fitContent: true);
        }

        private void OpenLifeLibrary() => OpenWindow("桥东图书角", 740, 565, w =>
        {
            if (S.Flags.Contains("life:library-invited"))
            {
                var stock = S.LifeBookStock;
                bool first = !S.Flags.Contains("life:first-book");
                for (int book = 0; book < LifeEventGoods.Books.Length; book++)
                {
                    int index = book;
                    var item = LifeEventGoods.Books[index];
                    string trade = LifeEventGoods.Books.FirstOrDefault(other => other.Id != item.Id && S.Backpack.GiftCount(other.Id) > 0)?.Id;
                    string info = GameText.Format("{0} · 架上{1}本", GameText.Translate(item.Name), stock[index]);
                    if (!first && trade != null) info += " · " + GameText.Format("交出{0}", GameText.Translate(Gifts.Get(trade).Name));
                    LifeEventAction(w.Content, info, first ? "首次领一本" : "用随身书交换", () =>
                    {
                        if (!S.BorrowLifeBook(index, trade)) Toast(GameText.Translate("请到服务站与叶书见面，并带书交换。"));
                        w.Rebuild();
                    }, stock[index] > 0 && (first || trade != null), portrait: item.Id);
                }
            }
            if (S.LifeDonationTotal > 0)
                Line(w.Content, GameText.Format("募书累计登记{0} · 购书余款{1}",
                    Money.FromYuan(S.LifeDonationTotal), Money.FromYuan(S.LifeLibraryUnspent)), 17);
            foreach (var task in S.LifeTasks.Where(entry => entry.Kind == "donation"))
                LifeEventAction(w.Content, LifeTaskTitle(task.Kind), LifeTaskActionLabel(task), () =>
                {
                    RunTrackedLifeTask(task.Id);
                    w.RequestRebuild();
                });
            foreach (var feedback in S.LifeTasks.Where(entry => entry.Kind == "book-feedback"))
                Line(w.Content, GameText.Translate("募书反馈") + " · " + EventQuestTime(feedback.At), 17, Ui.Dim);
        }, fitContent: true);

        private void OpenLifeSchool() => OpenWindow("桥东夜校 · 19:00晚课", 760, 540, w =>
        {
            var course = S.LifeCourse;
            if (course == null || course.Lessons >= 4)
            {
                var names = new[] { "经营记账", "采购实务", "沟通练习" };
                bool finished = true;
                for (int i = 0; i < names.Length; i++)
                {
                    int index = i;
                    if (S.Flags.Contains("life:course-completed:" + index)) continue;
                    finished = false;
                    LifeEventAction(w.Content, GameText.Format("{0} · 四节¥1,000", GameText.Translate(names[index])), "报名",
                        () => { S.EnrollLifeCourse(index, false); w.Rebuild(); });
                    if (S.IsMet("life_ning"))
                        LifeEventAction(w.Content, "与顾宁一起上这门课", "同行报名", () => { S.EnrollLifeCourse(index, true); w.Rebuild(); });
                }
                if (finished) Line(w.Content, GameText.Translate("已完成"), 18, Ui.Good);
                return;
            }

            Line(w.Content, GameText.Format("已上{0}/4节 · 正确练习{1}次", course.Lessons, course.Score), 18, Ui.Accent);
            bool booked = S.CityActivities.Any(a => a.Id == course.Activity && a.Active);
            if (booked)
                LifeEventAction(w.Content, "到场后可作答并结算本节课", "查看课堂", () => OpenCityActivityDetail(course.Activity));
            else
                LifeEventAction(w.Content, "约下节或补未完成的课，不再交学费", "预约下一节", () => { S.BookLifeLesson(); w.Rebuild(); });
        }, fitContent: true);

        private void OpenLifeFairStall() => OpenWindow("周末禾田集市", 820, 645, BuildLifeFairStall, fitContent: true);

        private void BuildLifeFairStall(Window w)
        {
            var stall = S.LifeStall;
            if (stall is { Done: false })
            {
                Line(w.Content, GameText.Format("{0} · 余{1}件 · 已售{2}件 · 单价{3}", GameText.Translate(stall.Name),
                    stall.Remaining, stall.Sold, Money.FromCents(stall.Price)), 18, Ui.Accent);
                if (!string.IsNullOrEmpty(stall.Message)) Line(w.Content, GameText.Dialogue(stall.Message), 17);
                LifeEventAction(w.Content, "四小时租期，到场领回未售物品", stall.Ended ? "领回未售" : "收摊",
                    () => { S.EndLifeFair(); w.Rebuild(); });
                return;
            }
            var items = S.EventIdleItems.ToArray();
            if (items.Length == 0) { Line(w.Content, GameText.Translate("请带上可寄售的闲置物品。"), 17, Ui.Dim); return; }
            foreach (var item in items)
            {
                var original = item.Furniture ? FurnitureCatalog.Get(item.Id).Price : Gifts.Get(item.Id).Price;
                ItemLabel(w.Content, item.Id, GameText.Format("{0} ×{1} · 寄售1件，摊位费¥200", GameText.Translate(item.Name), item.Count), 18);
                var prices = Ui.Row(w.Content, 44, 6);
                void Sell(int count, int price)
                {
                    if (S.StartLifeFair(item.Id, item.Furniture, count, price)) ResumeLifeEvent();
                    else Toast(GameText.Translate("请在周末17点前到禾田集市，并留足摊位费。"));
                }
                foreach (int rate in new[] { 100, 90, 70 })
                    Ui.Size(Ui.Button(prices, GameText.Format("单价 {0}（原价{1}%）", original.Scale(rate / 100.0), rate),
                        () => Sell(1, rate), 17), 0, 42, 1);
                if (item.Count > 1)
                    LifeEventAction(w.Content, GameText.Format("全部{0}件，原价九折", item.Count), "全部寄售", () => Sell(item.Count, 90));
            }
        }

        private void BuildLifeServiceStation(Window w, Place place)
        {
            if (S.Flags.Contains("life:library-invited") || S.LifeDonationTotal > 0 ||
                S.LifeTasks.Any(t => t.Kind is "donation" or "book-feedback"))
                Ui.Size(Ui.Button(w.Content, GameText.Translate("桥东图书角"), OpenLifeLibrary, 18), -1, 42);
            if (S.Flags.Contains("life:school-invited"))
                Ui.Size(Ui.Button(w.Content, GameText.Translate("桥东夜校 · 19:00晚课"), OpenLifeSchool, 18), -1, 42);
            if (S.BloodDonation is { Stage: not "done" })
                Ui.Size(Ui.Button(w.Content, GameText.Translate("献血车"), OpenBloodDonation, 18), -1, 42);
            if (S.LanternFestival is { Active: true })
                Ui.Size(Ui.Button(w.Content, GameText.Translate("花灯会"), OpenLanternFestival, 18), -1, 42);
            if (S.LostChild is { Stage: "following" } || S.LostChild is { Stage: "handoff", Place: GameSession.LifeServicePlace })
                Ui.Size(Ui.Button(w.Content, GameText.Translate("帮孩子找家人"), OpenLostChild, 18), -1, 42);
            if (S.LifeDog is { Stage: "adopting" })
                Ui.Size(Ui.Button(w.Content, GameText.Translate("收养登记"), OpenLifeDog, 18), -1, 42);
            if (S.LifeDog is { Stage: "adopted" or "adopting" })
                LifeEventAction(w.Content, "服务站购买，¥40/份", "买3份犬粮", () =>
                {
                    if (!S.BuyLifeDogFood(3)) Toast(GameText.Translate("请到营业中的桥东服务站购买，并留够现金和载重。"));
                    w.Rebuild();
                }, portrait: LifeEventGoods.DogFood.Id);
        }

        private void BuildLifeGymTraining(Window w)
        {
            Line(w.Content, GameText.Format("健身场 · 已完成{0}/3轮", S.LifeGymRounds), 20, Ui.Accent);
            if (S.LifeTasks.FirstOrDefault(t => t.Kind == "gym") is LifeEventTask pending)
            {
                BuildLifeTaskControls(w, pending);
                return;
            }
            var rounds = new[] { "快走10分钟", "器械10分钟", "拉伸10分钟", "休息5分钟" };
            for (int i = 0; i < rounds.Length; i++)
            {
                int mode = i;
                Ui.Size(Ui.Button(w.Content, GameText.Translate(rounds[i]), () =>
                {
                    if (S.LifeGymRound(mode)) StartLifeEventTask(S.LifeTasks.First(t => t.Kind == "gym").Id);
                }, 18, Ui.ButtonBg), -1, 40);
            }
        }

        private void BuildFluCare(Window w, Transform parent)
        {
            var row = Ui.Row(parent, 44, 8);
            Ui.Size(Ui.Label(row, GameText.Translate("流感症状"), 18, color: Ui.Warn), 0, 42, 1);
            Ui.Size(Ui.Button(row, GameText.Translate("吃药") + " · " + Money.FromYuan(20),
                () => { if (S.TakeLifeFluMedicine()) w.Rebuild(); }, 17), 145, 42)
                .Tip(GameText.Format("对症药 {0} · 每天一次 · 健康 −{1}", Money.FromYuan(20), GameSession.IllnessMedicineHealthLoss));
            if (S.NearbyHospital() is Place hospital)
                Ui.Size(Ui.Button(row, GameText.Translate("前往医院"), () =>
                {
                    if (S.BeginOutpatientVisit(hospital)) CloseModalWindows();
                }, 17, Ui.ButtonHot), 145, 42).Tip(GameText.Format("到院看诊付 {0}", GameSession.OutpatientFee));
        }

        private void BuildLifeItemAction(Window w, Transform parent, string key)
        {
            if (key == "gift:" + NeighborhoodGoods.Nutrition.Id)
                Ui.Size(Ui.Button(parent, GameText.Translate("食用一份"), () => { S.EatNeighborhoodNutrition(); w.Rebuild(); }, 17, Ui.ButtonHot), 150);
            else if (key.StartsWith("gift:") && LifeEventGoods.Books.Any(book => book.Id == key.Substring(5)))
                Ui.Size(Ui.Button(parent, GameText.Translate("阅读"), () =>
                {
                    string book = key.Substring(5);
                    var pending = S.LifeTasks.FirstOrDefault(task => task.Kind == "read");
                    if (pending == null && S.ReadLifeBook(book)) pending = S.LifeTasks.First(task => task.Kind == "read");
                    if (pending == null) return;
                    if (pending.Item == book && !pending.Started) RunTrackedLifeTask(pending.Id);
                    else Toast(GameText.Translate("请在任务中查看当前阅读进度。"));
                }, 17, Ui.ButtonHot), 150);
        }

        private void OpenLifeTaskCall(string taskId, string personId)
        {
            var session = S;
            var friend = session.CityPerson(personId);
            if (friend == null || !session.StartLifeTask(taskId)) return;
            OpenDialogue(personId, friend.Name, GameText.Format("{0} · 电话", GameText.Translate(session.CityPersonRole(personId))), "", null, remote: true,
                onClosed: () =>
                {
                    if (S == session) ResumeLifeEvent();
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
