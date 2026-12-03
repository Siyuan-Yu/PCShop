using System.Linq;
using NUnit.Framework;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using PCShopSell.Core.Finance;
using PCShopSell.Game.Runtime;
using UnityEngine;

namespace PCShopSell.Tests
{
    public class WorkshopRegressionTests
    {
        private static GameSession Make()
        {
            var s = new GameSession(CityLayout.FromData(GameSessionTests.Layout()), 91, Money.FromYuan(50000),
                GameTimestamp.From(new GameDate(GameSession.BuildOrdersStartDay), 9 * 60), false);
            s.EventsEnabled = false;
            s.PlayerShop.Settings.BaseCustomersPerHour = 0;
            GameSessionTests.Teleport(s, "pc");
            return s;
        }
        private static BuildOrder Order(GameSession s, int dueMinutes = 600)
        {
            var order = new BuildOrder(1, 0, Money.FromYuan(3000), s.Clock.Now, s.Clock.Now.AddMinutes(dueMinutes));
            s.PlayerShop.RestoreOrders(new[] { order }, 2);
            foreach (var part in PartCatalog.BuildList(0)) s.PlayerShop.Stock.ForceAdd(part, 1);
            return order;
        }
        [Test]
        public void ReservationPreservesWealth_AndSurvivesSaveLoad()
        {
            using (var s = Make())
            {
                var order = Order(s);
                var worth = s.NetWorth();
                Assert.IsTrue(s.PlayerShop.ReserveBuild(order.Id));
                Assert.AreEqual(worth, s.NetWorth());
                Assert.IsTrue(s.PlayerShop.Stock.IsEmpty);
                using (var loaded = GameSession.Load(s.City, s.CreateSave()))
                {
                    Assert.IsTrue(loaded.PlayerShop.Orders[0].PartsReserved);
                    Assert.AreEqual(worth, loaded.NetWorth());
                    Assert.IsTrue(loaded.PlayerShop.CancelBuild(order.Id));
                    Assert.AreEqual(worth, loaded.NetWorth());
                    Assert.AreEqual(6, loaded.PlayerShop.Stock.Lines().Sum(x => x.Count));
                }
            }
        }
        [Test]
        public void LateOrderCannotBePaidBeforeAssemblyTime()
        {
            using (var s = Make())
            {
                var order = Order(s, 10);
                var balance = s.Ledger.Balance;
                Assert.IsFalse(s.CompleteBuild(order.Id, 0));
                Assert.AreEqual(balance, s.Ledger.Balance);
                Assert.True(order.PartsReserved, "未到交付时限仍保留本订单的六件预留配件");
                Assert.AreEqual(6, order.ReservedParts.Count());
            }
        }
        [Test]
        public void CompletedAssemblyPaysAfterElapsedTime_AndConsumesOnlyOnce()
        {
            using (var s = Make())
            {
                var order = Order(s);
                long start = s.Clock.Now.TotalMinutes;
                var balance = s.Ledger.Balance;
                Assert.IsTrue(s.CompleteBuild(order.Id, 0));
                Assert.Greater(s.Clock.Now.TotalMinutes, start);
                Assert.True(s.QuestCompleted("build"));
                Assert.AreEqual(balance + order.Price + Quests.CompletionCashReward, s.Ledger.Balance);
                Assert.IsFalse(s.CompleteBuild(order.Id, 0));
            }
        }
        [Test]
        public void DisplayAssemblyDoesNotEraseAssetValue()
        {
            using (var s = Make())
            {
                var order = Order(s);
                Assert.True(s.PlayerShop.CancelBuild(order.Id));
                var worth = s.NetWorth();
                Assert.IsTrue(s.PlayerShop.AssembleForDisplay(0));
                Assert.AreEqual(worth, s.NetWorth());
            }
        }
        [Test]
        public void CashFlowIncludesDepositRefundWithoutInflatingRevenue()
        {
            var ledger = new Ledger(Money.Zero);
            var date = new GameDate(0);
            ledger.Credit(date, "押金", Money.FromYuan(1500));
            ledger.Credit(date, "零售", Money.FromYuan(200));
            ledger.ForceDebit(date, "进货", Money.FromYuan(100));
            var report = FinanceReport.Daily(ledger, date, 1)[0];
            Assert.AreEqual(Money.FromYuan(200), report.Revenue);
            Assert.AreEqual(Money.FromYuan(1600), report.CashChange);
        }
        [Test]
        public void LegacyCashierAssemblyReleasesOrderForManualWorkAfterLoad()
        {
            using (var s = Make())
            {
                var order = Order(s);
                Assert.True(s.PlayerShop.ReserveBuild(order.Id));
                order.EmployeeMinutesLeft = 20;
                var save = s.CreateSave();
                save.hasEmployee = true;
                save.employee = new SaveEmployee { name = "小王", wage = 120, checkoutMinutes = 3 };
                save.flags = save.flags.Concat(new[] { "employee:trained", "employee:auto-build" }).ToArray();
                using (var staffed = GameSession.Load(s.City, save))
                {
                    staffed.EventsEnabled = false;
                    staffed.PlayerShop.Settings.BaseCustomersPerHour = 0;
                    staffed.AdvanceClock(1);
                    var restored = staffed.PlayerShop.Orders.Single();
                    Assert.AreEqual(0, restored.EmployeeMinutesLeft);
                    Assert.True(restored.PartsReserved);
                    Assert.True(staffed.CompleteBuild(restored.Id, 0));
                }
            }
        }
        [Test]
        public void BudgetLimitedRestockPurchasesAffordableSubset()
        {
            using (var s = Make())
            {
                s.RestockReserveDays = 0;
                s.RestockDailyBudgetYuan = 2000;
                s.SetRestockTarget("ram0", 30);
                s.RunAutoRestock();
                Assert.AreEqual(1, s.Online.Pending.Count);
                Assert.LessOrEqual(s.Online.Pending[0].TotalCents, 200000);
                Assert.Greater(s.Online.Pending[0].Lines.Sum(x => x.Count), 0);
                Assert.Less(s.Online.Pending[0].Lines.Sum(x => x.Count), 30);
            }
        }
        [Test]
        public void LayoutUndoRedoRestoresDisplayPartsAndFurnitureWithoutDuplication()
        {
            using (var s = Make())
            {
                s.PlayerShop.RestoreDisplay(new[] { 0 });
                Assert.IsTrue(s.BeginRenovation());
                s.Time.Hold(); s.BeginLayoutHistory(true);
                int desk = s.ShopLayout.ToList().FindIndex(p => p.Id == PCShopSell.Core.Home.FurnitureCatalog.ShopDisplay);
                int parts = s.PlayerShop.Stock.Lines().Sum(l => l.Count);
                int furniture = s.FurnitureStored(PCShopSell.Core.Home.FurnitureCatalog.ShopDisplay);
                Assert.IsTrue(s.StoreFurniture(true, desk));
                Assert.AreEqual(0, s.PlayerShop.DisplayPcs.Count);
                Assert.IsTrue(s.UndoLayout());
                Assert.AreEqual(1, s.PlayerShop.DisplayPcs.Count);
                Assert.AreEqual(parts, s.PlayerShop.Stock.Lines().Sum(l => l.Count));
                Assert.AreEqual(furniture, s.FurnitureStored(PCShopSell.Core.Home.FurnitureCatalog.ShopDisplay));
                Assert.IsTrue(s.RedoLayout());
                Assert.AreEqual(0, s.PlayerShop.DisplayPcs.Count);
                Assert.AreEqual(parts + 6, s.PlayerShop.Stock.Lines().Sum(l => l.Count));
                Assert.AreEqual(furniture + 1, s.FurnitureStored(PCShopSell.Core.Home.FurnitureCatalog.ShopDisplay));
                s.EndLayoutHistory(); s.Time.Release();
                Assert.IsFalse(s.UndoLayout());
            }
        }
        [Test]
        public void AssemblerRespectsShiftAndKeepsExperienceAcrossSave()
        {
            using (var s = Make())
            {
                var data = s.CreateSave();
                data.hasAssembler = true; data.assembler = new SaveEmployee { name = "装机员", wage = 180, checkoutMinutes = 3, shiftStart = 10 * 60, shiftEnd = 17 * 60, buildsCompleted = 4 };
                using (var staffed = GameSession.Load(s.City, data))
                {
                    if (!staffed.AutoBuildEnabled) staffed.ToggleAutoBuild(); staffed.EventsEnabled = false;
                    staffed.PlayerShop.Settings.BaseCustomersPerHour = 0;
                    var order = Order(staffed);
                    staffed.AdvanceClock(59);
                    Assert.AreEqual(0, order.EmployeeMinutesLeft);
                    CityTestPeople.AtAssignedWork(staffed, staffed.Assembler);
                    staffed.AdvanceClock(5);
                    Assert.Greater(order.EmployeeMinutesLeft, 0);
                    using (var loaded = GameSession.Load(s.City, staffed.CreateSave()))
                    {
                        Assert.AreEqual(600, loaded.Assembler.ShiftStart);
                        Assert.AreEqual(1020, loaded.Assembler.ShiftEnd);
                        loaded.EventsEnabled = false; loaded.PlayerShop.Settings.BaseCustomersPerHour = 0;
                        loaded.AdvanceClock(90);
                        Assert.AreEqual(0, loaded.PlayerShop.Orders.Count);
                        Assert.AreEqual(5, loaded.Assembler.BuildsCompleted);
                    }
                }
            }
        }
        [Test]
        public void FiringCashierDoesNotResetDedicatedAssembly()
        {
            using (var s = Make())
            {
                var data = s.CreateSave(); data.hasEmployee = true;
                data.employee = new SaveEmployee { name = "收银", wage = 120, checkoutMinutes = 2 };
                data.hasAssembler = true; data.assembler = new SaveEmployee { name = "装机", wage = 180, checkoutMinutes = 3 };
                using (var staffed = GameSession.Load(s.City, data))
                {
                    if (!staffed.AutoBuildEnabled) staffed.ToggleAutoBuild(); staffed.EventsEnabled = false;
                    staffed.PlayerShop.Settings.BaseCustomersPerHour = 0;
                    CityTestPeople.AtAssignedWork(staffed, staffed.Assembler);
                    var order = Order(staffed); staffed.AdvanceClock(10);
                    int left = order.EmployeeMinutesLeft;
                    Assert.Greater(left, 0); staffed.Fire();
                    Assert.AreEqual(left, order.EmployeeMinutesLeft);
                    Assert.IsTrue(staffed.IsEmployeeOnDuty(staffed.Clock.Now));
                }
            }
        }
        [Test]
        public void OnlyTheEmployeeWorkingOnAnOrderAnimatesAtTheAssemblyBench()
        {
            using var s = Make();
            var shop = s.CurrentShop;
            var first = new Employee { Name = "装机员甲", DailyWageYuan = 180 };
            var second = new Employee { Name = "装机员乙", DailyWageYuan = 180 };
            shop.Assembler = first;
            shop.AdditionalEmployees.Add(new AdditionalShopEmployee { Role = EmployeeRole.Assembler, Person = second });
            CityTestPeople.AtAssignedWork(s, first);
            CityTestPeople.AtAssignedWork(s, second);
            if (!s.AutoBuildEnabled) s.ToggleAutoBuild();
            s.PlayerShop.Settings.BuildOrdersStartDay = 0;
            var order = Order(s);
            s.AdvanceClock(1);
            Assert.That(order.EmployeeMinutesLeft, Is.GreaterThan(0));
            var root = new GameObject("AssemblyWorkers");
            try
            {
                var view = new ShopInteriorView(root.transform, s.PlayerShop.Size);
                view.Update(s, 0, 0);
                var figures = root.GetComponentsInChildren<FigureMotion>();
                var firstFigure = figures.Single(f => f.name == "ShopEmployee_" + first.Id);
                var secondFigure = figures.Single(f => f.name == "ShopEmployee_" + second.Id);
                Assert.That(firstFigure.WorkAction, Is.EqualTo(FigureWorkAction.Assemble));
                Assert.That(secondFigure.WorkAction, Is.EqualTo(FigureWorkAction.None));
                s.ToggleAutoBuild();
                view.Update(s, 0, 0);
                Assert.That(firstFigure.WorkAction, Is.EqualTo(FigureWorkAction.None));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
        [Test]
        public void JsonRoundTripDoesNotInventUnhiredAssembler()
        {
            using (var s = Make())
            {
                var data = UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(s.CreateSave()));
                using (var loaded = GameSession.Load(s.City, data))
                {
                    Assert.IsNull(loaded.Assembler);
                    loaded.EventsEnabled = false;
                    loaded.Clock.Restore(loaded.Clock.Today, 23 * 60 + 59);
                    Assert.DoesNotThrow(() => loaded.AdvanceClock(2));
                }
            }
        }
        [Test]
        public void OptInMealDeliveryPaysOnlyWhenNoPackedLunchIsAvailable()
        {
            using (var s = Make())
            {
                s.SetSmartphone(true); s.Backpack.Food.Packed.Clear(); s.Player.Hunger = 30;
                s.ToggleMealDelivery();
                s.Clock.Restore(s.Clock.Today, 11 * 60 + 59);
                var before = s.Ledger.Balance;
                s.AdvanceClock(2);
                Assert.AreEqual(before - Money.FromYuan(25), s.Ledger.Balance);
                Assert.Greater(s.Player.Hunger, 70);
                Assert.That(s.Player.MaxHealth, Is.EqualTo(95));
                using (var loaded = GameSession.Load(s.City, s.CreateSave())) Assert.IsTrue(loaded.MealDeliveryEnabled);
            }
        }

        [Test]
        public void DeliveryDamageSurvivesSleepAndReloadUntilHospitalization()
        {
            using var s = HomeTests.Make();
            s.EventsEnabled = false;
            s.SetSmartphone(true);
            s.Player.Hunger = 40;
            Assert.True(s.OrderDeliveryMeal(0), s.OrderDeliveryMealBlocker(0));
            Assert.That(s.Player.Health, Is.EqualTo(95));
            Assert.That(s.Player.MaxHealth, Is.EqualTo(95));
            Assert.True(s.SleepEightHours());
            Assert.That(s.Player.Health, Is.EqualTo(95));

            var save = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave()));
            using var loaded = GameSession.Load(s.City, save);
            loaded.EventsEnabled = false;
            Assert.That(loaded.Player.MaxHealth, Is.EqualTo(95));
            loaded.Player.Health = 19;
            loaded.Player.Hunger = 40;
            Money cash = loaded.Ledger.Balance;
            Assert.True(loaded.OrderDeliveryMeal(0), loaded.OrderDeliveryMealBlocker(0));
            Assert.That(loaded.Player.MaxHealth, Is.EqualTo(100));
            Assert.That(loaded.Player.Health, Is.EqualTo(80));
            Assert.That(loaded.Ledger.Entries.Count(entry =>
                entry.Category == "医疗" && entry.Amount == -GameSession.HospitalPerDay), Is.EqualTo(1));
            Assert.That(loaded.Ledger.Balance, Is.LessThan(cash));
        }

        [Test]
        public void ManualMealDeliveryRequiresCashAndIsAvailableOnOlderSmartphoneSaves()
        {
            using var original = Make();
            original.SetSmartphone(true);
            original.Player.Hunger = 40;
            var save = original.CreateSave();
            save.apps = save.apps.Where(id => id != PhoneApps.FoodDelivery).ToArray();
            using var session = GameSession.Load(original.City, save);
            Assert.True(session.HasApp(PhoneApps.FoodDelivery));

            session.SetSmartphone(false);
            var cash = session.Ledger.Balance;
            Assert.False(session.OrderDeliveryMeal(0));
            Assert.AreEqual(cash, session.Ledger.Balance);
            Assert.AreEqual(40, session.Player.Hunger);

            session.SetSmartphone(true);
            session.Ledger.ForceDebit(session.Clock.Today, "测试", cash - Money.FromYuan(24));
            Assert.False(session.OrderDeliveryMeal(0));
            Assert.AreEqual(Money.FromYuan(24), session.Ledger.Balance);
            Assert.AreEqual(40, session.Player.Hunger);
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator ShopHoursDropdown_SurvivesLiveRefreshAndCommitsSelection()
        {
            yield return new UnityEngine.TestTools.EnterPlayMode();
            using(var s=Make())
            {
                s.PlayerShop.SetHours(9*60,21*60);
                var root=new UnityEngine.GameObject("ShopHoursDropdownRegression");
                root.SetActive(false);
                var controller=root.AddComponent<PCShopSell.Game.GameController>();
                typeof(PCShopSell.Game.GameController).GetProperty("Session").SetValue(controller,s);
                typeof(PCShopSell.Game.GameController).GetProperty("City").SetValue(controller,s.City);
                var existingEventSystem=UnityEngine.EventSystems.EventSystem.current;
                var ui=new PCShopSell.Game.UI.GameUi(controller);
                var refresh=typeof(PCShopSell.Game.UI.GameUi).GetMethod("RefreshDock",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                try
                {
                    ui.OpenDock();
                    yield return null; // Let Unity initialize the newly created dropdown components.
                    foreach(string name in new[]{"ShopOpeningTime","ShopClosingTime"})
                    {
                        var choice=ui.Canvases.SelectMany(c=>c.GetComponentsInChildren<PCShopSell.Game.UI.ChoiceDropdown>()).Single(d=>d.name==name);
                        int next=choice.value+1;
                        string caption=choice.options[next].text;
                        choice.OnPointerClick(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
                        Assert.IsTrue(choice.IsChoiceOpen,"点击后必须展开");
                        var list=choice.transform.Find("Dropdown List");
                        var scroll=list.GetComponent<UnityEngine.UI.ScrollRect>();
                        Assert.NotNull(scroll.verticalScrollbar?.handleRect, "展开的长列表需要可拖动的滚动条");
                        var handle = scroll.verticalScrollbar.handleRect;
                        Assert.AreEqual(UnityEngine.Vector2.zero, handle.offsetMin, "滑块不得超出轨道左下边界");
                        Assert.AreEqual(UnityEngine.Vector2.zero, handle.offsetMax, "滑块不得超出轨道右上边界");
                        scroll.verticalScrollbar.value=.3f;
                        Assert.AreEqual(.3f,scroll.verticalNormalizedPosition,.01f,"滚动条应同步移动选项列表");
                        for(int tick=0;tick<4;tick++)
                        {
                            yield return new UnityEngine.WaitForSecondsRealtime(.45f);
                            s.Clock.Advance(1);
                            refresh.Invoke(ui,null);
                            Assert.IsTrue(choice!=null && choice.IsChoiceOpen,"柜台定时刷新不能销毁正在操作的下拉框");
                            Assert.AreSame(list,choice.transform.Find("Dropdown List"));
                            Assert.AreEqual(.3f,scroll.verticalNormalizedPosition,.01f,"刷新不能重置滚动位置");
                        }
                        var selected=list.GetComponentsInChildren<UnityEngine.UI.Toggle>().Single(t=>t.GetComponentInChildren<UnityEngine.UI.Text>().text==caption);
                        selected.isOn=true;
                        yield return null;
                        var updated=ui.Canvases.SelectMany(c=>c.GetComponentsInChildren<PCShopSell.Game.UI.ChoiceDropdown>()).Single(d=>d.name==name);
                        Assert.AreEqual(caption,updated.captionText.text,"选中时间后应立即更新并保存");
                        var time = System.Text.RegularExpressions.Regex.Match(caption, @"(\d+):(\d+)");
                        Assert.True(time.Success, caption);
                        int selectedMinute = int.Parse(time.Groups[1].Value) * 60 + int.Parse(time.Groups[2].Value);
                        Assert.AreEqual(selectedMinute,name=="ShopOpeningTime"?s.PlayerShop.OpenMinute:s.PlayerShop.CloseMinute);
                    }
                    var closing=ui.Canvases.SelectMany(c=>c.GetComponentsInChildren<PCShopSell.Game.UI.ChoiceDropdown>()).Single(d=>d.name=="ShopClosingTime");
                    closing.Show();
                    Assert.IsTrue(ui.CloseTopWindow(),"Esc应先收起下拉列表");
                    yield return new UnityEngine.WaitForSecondsRealtime(.3f);
                    Assert.IsFalse(closing.IsChoiceOpen);
                    refresh.Invoke(ui,null);
                    yield return null;
                    var refreshed=ui.Canvases.SelectMany(c=>c.GetComponentsInChildren<PCShopSell.Game.UI.ChoiceDropdown>()).Single(d=>d.name=="ShopClosingTime");
                    Assert.False(refreshed.IsChoiceOpen,"刷新后的控件应保持收起，不能重新展开");
                    Assert.True(refreshed.interactable,"刷新后仍可再次调整营业时间");
                }
                finally
                {
                    ui.CloseAllWindows();
                    foreach(var canvas in ui.Canvases)UnityEngine.Object.DestroyImmediate(canvas.gameObject);
                    UnityEngine.Object.DestroyImmediate(root);
                    if(existingEventSystem==null && UnityEngine.EventSystems.EventSystem.current!=null)
                        UnityEngine.Object.DestroyImmediate(UnityEngine.EventSystems.EventSystem.current.gameObject);
                }
            }
            yield return new UnityEngine.TestTools.ExitPlayMode();
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        public void ShopTab_RespectsPauseResumeAndSpeed(int tab)
        {
            using (var s = Make())
            {
                var root = new UnityEngine.GameObject("PauseRegression");
                root.SetActive(false);
                var controller = root.AddComponent<PCShopSell.Game.GameController>();
                typeof(PCShopSell.Game.GameController).GetProperty("Session").SetValue(controller, s);
                typeof(PCShopSell.Game.GameController).GetProperty("City").SetValue(controller, s.City);
                var existingEventSystem = UnityEngine.GameObject.Find("EventSystem");
                var ui = new PCShopSell.Game.UI.GameUi(controller);
                try
                {
                    ui.OpenDock();
                    s.Time.SetPaused(true);
                    ui.DebugSelectTab(tab);
                    long before = s.Clock.Now.TotalMinutes;
                    s.Tick(.25);
                    Assert.AreEqual(before, s.Clock.Now.TotalMinutes, "换页不能解除玩家暂停");
                    Assert.IsFalse(s.Time.IsHeld, "店铺页签不能强制锁住时间");

                    s.Time.TogglePause();
                    s.Tick(.25);
                    Assert.Greater(s.Clock.Now.TotalMinutes, before, "本页点继续即可推进经营");

                    s.Time.SetPaused(true);
                    s.Time.SetSpeed(2);
                    before = s.Clock.Now.TotalMinutes;
                    s.Tick(.25);
                    Assert.Greater(s.Clock.Now.TotalMinutes, before, "本页选择倍速也能恢复经营");

                    s.Time.Hold();
                    ui.DebugSelectTab(0);
                    ui.CloseDock();
                    Assert.IsTrue(s.Time.IsHeld, "切换或关闭侧栏不能释放其他窗口的暂停锁");
                    s.Time.Release();
                }
                finally
                {
                    ui.CloseAllWindows();
                    foreach (var canvas in ui.Canvases) UnityEngine.Object.DestroyImmediate(canvas.gameObject);
                    UnityEngine.Object.DestroyImmediate(root);
                    if (existingEventSystem == null)
                    {
                        var createdEventSystem = UnityEngine.GameObject.Find("EventSystem");
                        if (createdEventSystem != null) UnityEngine.Object.DestroyImmediate(createdEventSystem);
                    }
                }
            }
        }
    }
}
