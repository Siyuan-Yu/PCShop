using System.Linq;
using NUnit.Framework;
using PCShopSell.Core.Common;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;

namespace PCShopSell.Tests
{
    /// <summary>新手任务：从在家做饭到租铺开店，每一步按实际状态判断。</summary>
    public class QuestTests
    {
        private static GameSession Make(bool startWithShop, long cash = 30000, bool startWithCookingTutorial = false)
        {
            CityLayoutData data = GameSessionTests.Layout();
            data.places = data.places.Concat(new[]
            {
                new LayoutPlaceData { id = "phone", name = "手机店", kind = "shop", node = "dl", size = "small", business = GameSession.PhoneBusiness },
            }).ToArray();
            return new GameSession(CityLayout.FromData(data), 7, Money.FromYuan(cash), GameTimestamp.From(new GameDate(0), 8 * 60), true, true, startWithShop, startWithCookingTutorial);
        }

        [Test]
        public void Quests_AreInOrder_AndHaveText()
        {
            CollectionAssert.AreEqual(new[] { "first_meal", "rent", "mall", "place", "shelf", "stock", "sale", "hire", "phone", "qr" }, Quests.All.Take(10).Select(q => q.Id).ToArray());
            CollectionAssert.AreEqual(new[] { "scooter", "bank_securities", GameSession.BarStockInviteKind, "second_shop", "venue_sponsorship", "third_shop", "racing_enrollment" },
                Quests.All.Skip(10).Take(7).Select(q => q.Id).ToArray());
            Assert.AreEqual(Quests.All.Count, Quests.All.Select(q => q.Id).Distinct().Count());
            foreach (QuestDef q in Quests.All)
            {
                Assert.IsFalse(string.IsNullOrEmpty(q.Title) || string.IsNullOrEmpty(q.Short) || string.IsNullOrEmpty(q.Hint), q.Id);
                Assert.That(q.Chapter, Is.InRange(0, Quests.Chapters.Length - 1));
            }
        }

        [Test]
        public void SponsorGuideCanStayInJournalWithoutHoldingUpExpansion()
        {
            using var world = DistrictProgressionTests.Make();
            using var s = new GameSession(world.City, 7, Money.FromYuan(50_000), world.Clock.Now);
            foreach (var q in Quests.All.TakeWhile(x => x.Id != "venue_sponsorship"))
                s.Flags.Add("tutorial:" + q.Id);
            Assert.AreEqual("venue_sponsorship", s.CurrentQuest()?.Id);
            s.SetSocialGuideAside("venue_sponsorship", true);
            Assert.AreEqual("third_shop", s.CurrentQuest()?.Id);
            Assert.False(s.QuestCompleted("venue_sponsorship"));
            Assert.False(s.VenueSponsorGuidePaused);
            Assert.True(s.OtherIssuedQuests("third_shop", null).Any(q => q.Id == "venue_sponsorship"));
            s.SetSocialGuideAside("venue_sponsorship", false);
            Assert.AreEqual("venue_sponsorship", s.CurrentQuest()?.Id);
        }

        [Test]
        public void LegacySponsorshipGuideWaitsForSecondShopAndPrecedesTheThird()
        {
            using var world = DistrictProgressionTests.Make();
            using var s = new GameSession(world.City, 7, Money.FromYuan(50_000), world.Clock.Now);
            foreach (var quest in Quests.All.TakeWhile(quest => quest.Id != "second_shop"))
                s.Flags.Add("tutorial:" + quest.Id);
            s.Flags.Add("tutorial:issued:second_shop");
            s.Flags.Add("tutorial:issued:venue_sponsorship");
            s.Flags.Add("tutorial:venue-sponsorship:talked");

            Assert.AreEqual("second_shop", s.CurrentQuest()?.Id);
            Assert.AreEqual(SponsorGuideStep.Inactive, s.VenueSponsorGuideStep);
            Assert.False(s.VenueSponsorSideQuestAvailable);

            s.Flags.Add("tutorial:second_shop");
            Assert.AreEqual("venue_sponsorship", s.CurrentQuest()?.Id);
            Assert.AreEqual(SponsorGuideStep.Activities, s.VenueSponsorGuideStep);
            Assert.False(s.OtherIssuedQuests("venue_sponsorship", null).Any(q => q.Id == "third_shop"));

            s.Flags.Add("tutorial:venue_sponsorship");
            Assert.AreEqual("third_shop", s.CurrentQuest()?.Id);
            Assert.AreEqual(SponsorGuideStep.Inactive, s.VenueSponsorGuideStep);
        }

        [Test]
        public void OpeningMeal_MustEatThenPackAll_AndResumeAfterSave()
        {
            using var s = Make(false, startWithCookingTutorial: true);
            Assert.AreEqual("first_meal", s.CurrentQuest().Id);
            Assert.AreEqual(25, s.Player.Hunger); Assert.Zero(s.Backpack.Lunchboxes);
            Assert.IsFalse(s.GoTo(s.City.GetPlace("agency")));
            Assert.IsTrue(s.CookRice(0.5, null));
            Assert.AreEqual(1, s.OpeningMealStep);
            s.AdvanceClock(Pantry.CookMinutes);
            Assert.AreEqual(2, s.OpeningMealStep);
            int bowls = s.Pantry.CookedBowls;
            Assert.False(s.PackLunch(bowls), "不能用直接打包绕过吃饭");
            double hunger = s.Player.Hunger;
            Assert.True(s.EatBowlAtHome()); Assert.Greater(s.Player.Hunger, hunger);
            Assert.AreEqual(3, s.OpeningMealStep); Assert.NotNull(s.LeaveBlocker);
            Assert.False(s.EatBowlAtHome(), "教学只吃一碗，余下打包");
            using var loaded = Reload(s);
            Assert.AreEqual(3, loaded.OpeningMealStep); Assert.True(loaded.OpeningMealEaten);
            Assert.AreEqual(bowls - 1, loaded.Pantry.CookedBowls);
            Assert.True(loaded.PackLunch(1)); Assert.True(loaded.OpeningMealTutorialPending, "部分打包不算完成");
            var beforeReward = loaded.Ledger.Balance;
            Assert.True(loaded.PackLunch(loaded.Pantry.CookedBowls));
            Assert.AreEqual(beforeReward + Money.FromYuan(50), loaded.Ledger.Balance);
            Assert.AreEqual(bowls - 1, loaded.Backpack.Lunchboxes); Assert.Zero(loaded.Pantry.CookedBowls);
            Assert.AreEqual(-1, loaded.OpeningMealStep); Assert.Null(loaded.LeaveBlocker);
            Assert.AreEqual("rent", loaded.CurrentQuest().Id);
            Assert.AreEqual("first_meal", loaded.PendingQuestCompletion()?.Id);
            using var again = Reload(loaded);
            Assert.False(again.OpeningMealTutorialPending); Assert.AreEqual(bowls - 1, again.Backpack.Lunchboxes);
            again.RefreshQuestProgress();
            Assert.AreEqual(loaded.Ledger.Balance, again.Ledger.Balance);
            again.Leave(); Assert.Null(again.CurrentPlace);
        }

        [Test]
        public void OpeningMeal_ClockStandsStillExceptWhileCooking()
        {
            using var s = Make(false, startWithCookingTutorial: true);
            var before = s.Clock.Now.TotalMinutes;
            for (int i = 0; i < 400; i++) s.Tick(0.25);
            Assert.AreEqual(before, s.Clock.Now.TotalMinutes, "做饭教学里没动手时，时间不走");
            Assert.IsTrue(s.CookRice(0.5, null));
            Assert.IsFalse(s.OpeningClockFrozen);
            for (int i = 0; i < 400 && s.OpeningMealStep == 1; i++) s.Tick(0.25);
            Assert.AreEqual(2, s.OpeningMealStep, "焖饭时时间照走，饭能焖好");
            Assert.IsTrue(s.OpeningClockFrozen);
        }
        [Test]
        public void Standing_IsOneScaleForEveryone_AndStableForNpcs()
        {
            Assert.AreEqual(PersonStanding.ForNpc("a", "电脑店老板", 40, false, false), PersonStanding.ForNpc("a", "电脑店老板", 40, false, false));
            Assert.Greater(PersonStanding.ForNpc("x", "电脑城董事长", 55, true, false), PersonStanding.ForNpc("y", "档口店员", 22, false, false));
            Assert.AreEqual("默默无闻", PersonStanding.Label(3)); Assert.AreEqual("街坊熟知", PersonStanding.Label(8));
            Assert.AreEqual("小有名气", PersonStanding.Label(25)); Assert.AreEqual("圈内知名", PersonStanding.Label(60));
            using var s = Make(false);
            Assert.Greater(s.PersonStandingOf(Npcs.Zhang), 0);
            Assert.AreEqual(s.PersonStandingOf(Npcs.Zhang), s.PersonStandingOf(Npcs.Zhang));
            Assert.AreEqual(0, s.PersonStandingOf(null));
        }
        [Test]
        public void RentReward_ThenMallQuest_ThenPlaceFixtures()
        {
            GameSession s = Make(false);
            GameSessionTests.Teleport(s, "agency");
            Assert.IsTrue(s.SignRetailLease("pc", false, "computer"));
            Assert.Zero(s.FurnitureStored(FurnitureCatalog.Shelf));
            Assert.Zero(s.FurnitureStored(FurnitureCatalog.ShopCounter));
            Assert.AreEqual("mall", s.CurrentQuest().Id);
            s.Flags.Add(GameSession.MallBoughtFlag);
            Assert.AreEqual("mall", s.CurrentQuest().Id);
            foreach (string id in GameSession.OpeningFurniture(s.RetailKind)) s.DebugGiveFurniture(id, 1);
            Assert.AreEqual("place", s.CurrentQuest().Id);
            Assert.AreEqual(1, s.PlayerShop.Stock.CountAll(PartCatalog.Get("gpu0")), "家具城任务奖励显卡");
            Assert.AreEqual("已摆 0/2 项", s.CurrentQuest().Progress(s));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SecondhandOpeningRequiresAResaleShelfEvenAfterLoadingOldProgress(bool legacySave)
        {
            using var s = Make(false);
            GameSessionTests.Teleport(s, "agency");
            Assert.True(s.SignRetailLease("pc", false, "secondhand"));
            GameSessionTests.Teleport(s, "pc");
            foreach (string id in GameSession.OpeningFurniture("secondhand"))
                s.CurrentShop.Layout.Add(new PlacedFurniture { Id = id == FurnitureCatalog.Shelf ? FurnitureCatalog.RackHeavy : id });

            var save = s.CreateSave();
            if (legacySave)
                save.flags = save.flags.Where(flag => flag != "tutorial:opening-secondhand-shelf-checked")
                    .Append("tutorial:shelf").ToArray();
            using var loaded = GameSession.Load(s.City, save);
            Assert.AreEqual("shelf", loaded.CurrentQuest().Id);
            StringAssert.Contains("二手转售品", loaded.CurrentQuest().Short);
            Assert.False(loaded.QuestCompleted("shelf"));

            int shelf = loaded.ShelfIndexes().Single();
            Assert.True(loaded.SetShelfKind(shelf, ShelfKinds.ForCategory(PartCategory.Cpu).Id));
            Assert.AreEqual("shelf", loaded.CurrentQuest().Id);
            Assert.True(loaded.SetShelfKind(shelf, "secondhand"));
            Assert.AreEqual("sale", loaded.CurrentQuest().Id);
            using var reloaded = Reload(loaded);
            Assert.True(reloaded.QuestCompleted("shelf"));
        }

        [TestCase("computer")]
        [TestCase("restaurant")]
        [TestCase("clothing")]
        [TestCase("models")]
        [TestCase("secondhand")]
        [TestCase(PetShopCatalog.ShopKind)]
        public void FirstShopRewardsMatchSelectedBusinessAndOnlyPayOnce(string kind)
        {
            using(var s=Make(false))
            {
                GameSessionTests.Teleport(s,"agency");Assert.IsNull(s.RetailTypeBlocker(kind));
                Assert.True(s.SignRetailLease("pc",false,kind));Assert.AreEqual(kind,s.RetailKind);
                foreach(string id in GameSession.OpeningFurniture(kind))Assert.Zero(s.FurnitureStored(id),id);
                if(kind=="restaurant")Assert.Zero(s.FurnitureStored(FurnitureCatalog.Shelf));
                foreach(string id in GameSession.OpeningFurniture(kind))s.DebugGiveFurniture(id,1);
                s.RefreshQuestProgress();
                int stock=PartCatalog.All.Sum(p=>s.PlayerShop.Stock.CountAll(p));
                if(kind=="computer")Assert.AreEqual(2,stock);else Assert.Zero(stock);
                if(kind=="restaurant")
                {
                    Assert.AreEqual(2,s.CurrentShop.Fridge.Food.RiceKg+s.CurrentShop.Locker.Food.RiceKg);
                    foreach(string id in GameSession.RecipeIngredients)
                        Assert.AreEqual(4,s.CurrentShop.Fridge.Food.IngredientCount(id)+s.CurrentShop.Locker.Food.IngredientCount(id));
                }
                if(kind=="secondhand")Assert.AreEqual(2,s.SpecialBusiness(s.CurrentShop.Place.Id).Used.Count(i=>i.Owned&&i.Inspected&&!i.Sold));
                if(kind=="clothing"||kind=="models")
                {
                    Assert.AreEqual(6,s.PlayerShop.Stock.GoodsLines().Sum(l=>l.Value));
                    Assert.True(s.PlayerShop.Stock.GoodsLines().All(l=>RetailShopTypes.Sells(kind,l.Key)));
                }
                string reward=Quests.Get("rent").RewardText(s);
                s.RefreshQuestProgress();
                using(var loaded=Reload(s))
                {
                    loaded.RefreshQuestProgress();
                    foreach(string id in GameSession.OpeningFurniture(kind))Assert.AreEqual(1,loaded.FurnitureStored(id));
                    Assert.AreEqual(reward,Quests.Get("rent").RewardText(loaded));
                    if(kind=="restaurant")Assert.AreEqual(2,loaded.CurrentShop.Fridge.Food.RiceKg+loaded.CurrentShop.Locker.Food.RiceKg);
                    if(kind=="secondhand")loaded.SpecialBusiness(loaded.CurrentShop.Place.Id).Used.Clear();
                    GameSessionTests.Teleport(loaded,"pc");Assert.True(loaded.SetShopMainCategory("computer"));
                    loaded.RefreshQuestProgress();Assert.AreEqual(reward,Quests.Get("rent").RewardText(loaded),"转型不改写已领礼包，也不重发");
                }
            }
        }
        [Test]
        public void RentalThenBusinessConfirmationSurvivesLoadWithoutEarlyRewardsOrDoubleCharge()
        {
            using(var s=Make(false))
            {
                s.SetSmartphone(false);
                GameSessionTests.Teleport(s,"agency");Assert.True(s.SignLeaseThenChooseKind("pc",false));
                var paid=s.Ledger.Balance;Assert.True(s.HasShop);Assert.AreEqual("pc",s.PendingShopKindPlaceId);
                s.RefreshQuestProgress();Assert.False(s.QuestCompleted("rent"));Assert.Zero(s.FurnitureStored(FurnitureCatalog.Shelf));
                using(var loaded=Reload(s))
                {
                    Assert.AreEqual("pc",loaded.PendingShopKindPlaceId);Assert.AreEqual(paid,loaded.Ledger.Balance);
                    Assert.False(loaded.ConfirmOpeningKind("pc","unknown"));Assert.False(loaded.QuestCompleted("rent"));
                    Assert.True(loaded.ConfirmOpeningKind("pc","restaurant"));Assert.IsNull(loaded.PendingShopKindPlaceId);
                    Assert.AreEqual("restaurant",loaded.RetailKind);
                    Assert.AreEqual(paid + Money.FromYuan(1_000), loaded.Ledger.Balance);
                    Assert.AreEqual("rent", loaded.PendingQuestCompletion()?.Id);
                    loaded.ConfirmQuestCompletion("rent");
                    loaded.RefreshQuestProgress();
                    Assert.IsNull(loaded.PendingQuestCompletion());
                    Assert.AreEqual(paid + Money.FromYuan(1_000), loaded.Ledger.Balance);
                    Assert.True(loaded.QuestCompleted("rent"));Assert.Zero(loaded.FurnitureStored("restaurant_stove"));
                    Assert.Zero(loaded.FurnitureStored(FurnitureCatalog.Shelf));Assert.False(loaded.ConfirmOpeningKind("pc","computer"));
                }
            }
        }
        [Test]
        public void FirstDayBranchCanOpenAsPetShop()
        {
            using (var s = Make(true))
            {
                s.PlayerShop.Reputation = 80;
                GameSessionTests.Teleport(s, "agency");
                s.DebugAddListing("tea", 0, 60, Money.FromYuan(3000));
                Assert.True(s.SignLeaseThenChooseKind("tea", true));
                Assert.AreEqual(PetShopCatalog.ShopKind, s.ShopAt("tea").RetailKind);
                Assert.True(s.ConfirmOpeningKind("tea", PetShopCatalog.ShopKind));
                Assert.AreEqual(PetShopCatalog.ShopKind, s.ShopAt("tea").RetailKind);
                Assert.AreEqual("computer", s.MainShop.RetailKind);
            }
        }
        [Test]
        public void OpeningChoiceDefaultsToPetShopAndHoldsTimeUntilConfirmed()
        {
            using(var s=Make(false))
            {
                GameSessionTests.Teleport(s,"agency");Assert.True(s.SignLeaseThenChooseKind("pc",false));
                var cash=s.Ledger.Balance;
                var root=new UnityEngine.GameObject("OpeningChoiceUiRegression");root.SetActive(false);
                var controller=root.AddComponent<PCShopSell.Game.GameController>();
                typeof(PCShopSell.Game.GameController).GetProperty("Session").SetValue(controller,s);
                typeof(PCShopSell.Game.GameController).GetProperty("City").SetValue(controller,s.City);
                var previousEventSystem=UnityEngine.EventSystems.EventSystem.current;
                var ui=new PCShopSell.Game.UI.GameUi(controller);
                try
                {
                    typeof(PCShopSell.Game.UI.GameUi).GetMethod("RefreshOpeningKindChoice",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(ui,null);
                    UnityEngine.UI.Button Button(string name)=>ui.Canvases.SelectMany(c=>c.GetComponentsInChildren<UnityEngine.UI.Button>()).Single(b=>b.name==name);
                    Assert.True(ui.AnyModalOpen);Assert.True(s.Time.IsHeld);
                    Assert.True(Button("ConfirmOpeningKind").interactable);
                    StringAssert.Contains("宠物用品店",Button("ConfirmOpeningKind").GetComponentInChildren<UnityEngine.UI.Text>().text);
                    Button("OpeningKind_restaurant").onClick.Invoke();
                    Assert.False(s.QuestCompleted("rent"),"点选类型本身不领取礼包");
                    Assert.True(Button("ConfirmOpeningKind").interactable);Button("ConfirmOpeningKind").onClick.Invoke();
                    Assert.False(ui.AnyModalOpen);Assert.False(s.Time.IsHeld);Assert.AreEqual(cash,s.Ledger.Balance);
                    Assert.AreEqual("restaurant",s.RetailKind);Assert.Zero(s.FurnitureStored("restaurant_stove"));
                }
                finally
                {
                    ui.CloseAllWindows();foreach(var canvas in ui.Canvases)UnityEngine.Object.DestroyImmediate(canvas.gameObject);
                    UnityEngine.Object.DestroyImmediate(root);
                    if(previousEventSystem==null&&UnityEngine.EventSystems.EventSystem.current!=null)UnityEngine.Object.DestroyImmediate(UnityEngine.EventSystems.EventSystem.current.gameObject);
                }
            }
        }
        [Test]
        public void AdvanceLeaseKeepsRestaurantChoiceUntilHandover()
        {
            using(var s=Make(false))
            {
                s.EventsEnabled=false;GameSessionTests.Teleport(s,"agency");s.DebugAddListing("pc",2,20);
                Assert.True(s.SignLeaseThenChooseKind("pc",false));Assert.False(s.HasShop);
                Assert.True(s.ConfirmOpeningKind("pc","restaurant"));
                Assert.False(s.QuestCompleted("rent"));Assert.Zero(s.FurnitureStored("restaurant_stove"));
                using(var loaded=Reload(s))
                {
                    loaded.Clock.Restore(new GameDate(1),1439);loaded.Clock.Advance(1);
                    Assert.True(loaded.HasShop);Assert.AreEqual("restaurant",loaded.RetailKind);
                    Assert.Zero(loaded.FurnitureStored("restaurant_stove"));Assert.Zero(loaded.FurnitureStored(FurnitureCatalog.Shelf));
                    Assert.AreEqual("mall",loaded.CurrentQuest().Id);
                }
            }
        }
        [Test]
        public void RestaurantOpeningRewardOnlyGrantsStockOnce()
        {
            using(var s=Make(true))
            {
                GameSessionTests.Teleport(s,"pc");Assert.True(s.SetShopMainCategory("restaurant"));
                s.Flags.RemoveWhere(f=>f.StartsWith("tutorial:reward:"));
                int oldParts=PartCatalog.All.Sum(p=>s.PlayerShop.Stock.CountAll(p));
                s.CurrentShop.Layout.Add(new PlacedFurniture{Id="restaurant_stove",X=1,Z=1});
                foreach(string id in s.MissingOpeningFurniture())s.DebugGiveFurniture(id,1);
                s.RefreshQuestProgress();
                Assert.Zero(s.FurnitureStored("restaurant_stove"),"已有灶台不再重复补发");
                Assert.AreEqual(1,s.FurnitureStored("restaurant_table"));Assert.AreEqual(2,s.CurrentShop.Fridge.Food.RiceKg+s.CurrentShop.Locker.Food.RiceKg);
                s.RefreshQuestProgress();Assert.AreEqual(1,s.FurnitureStored("restaurant_table"));Assert.AreEqual(2,s.CurrentShop.Fridge.Food.RiceKg+s.CurrentShop.Locker.Food.RiceKg);
                Assert.AreEqual(oldParts,PartCatalog.All.Sum(p=>s.PlayerShop.Stock.CountAll(p)));
            }
        }
        [Test]
        public void FittedShop_SkipsToShelvesStockAndFirstSale()
        {
            using var s = Make(true);
            GameSessionTests.Teleport(s, "pc");
            Assert.AreEqual("sale", s.CurrentQuest().Id, "开局送的店设施齐全、货架设置好、有货，下一步是卖出第一单");
            Assert.AreEqual(OpeningStaffLesson.None, s.OpeningStaffStep, "首单还没结账时，员工教学不能打断营业");
            s.Ledger.Credit(s.Clock.Today, ShopSimulation.SalesCategory, Money.FromYuan(100), "测试");
            Assert.AreEqual("hire", s.CurrentQuest().Id);
            Assert.True(s.OpeningSaleCompletionPending);
            Assert.AreEqual(OpeningStaffLesson.None, s.OpeningStaffStep, "玩家确认首单完成前，员工教学必须等待");
            s.ConfirmOpeningSaleCompletion();
            Assert.AreEqual(OpeningStaffLesson.StaffTab, s.OpeningStaffStep, "确认首单完成后才高亮员工页");
        }

        [Test]
        public void CompletedTutorial_DoesNotRegressAfterRearrangingOrSaving()
        {
            GameSession s = Make(true);
            Assert.AreEqual("sale", s.CurrentQuest().Id);
            GameSessionTests.Teleport(s, "pc");
            Assert.IsTrue(s.SetShelfKind(s.ShelfIndexes()[0], null));
            s.PlayerShop.Stock.Clear();
            Assert.AreEqual("sale", s.CurrentQuest().Id);
            var loaded = GameSession.Load(s.City, s.CreateSave());
            Assert.AreEqual("sale", loaded.CurrentQuest().Id);
        }

        [Test]
        public void EmptyBackroom_NeedsAFirstBatchOfStock()
        {
            GameSession s = Make(true);
            foreach (var p in PCShopSell.Core.Catalog.PartCatalog.All)
                s.PlayerShop.Stock.TryRemove(p, s.PlayerShop.Stock.CountAll(p));
            Assert.AreEqual("stock", s.CurrentQuest().Id);
            s.PlayerShop.Stock.ForceAdd(PCShopSell.Core.Catalog.PartCatalog.Get("ram0"), 10);
            Assert.AreEqual("sale", s.CurrentQuest().Id, "先经营一个品类即可开业");
            s.PlayerShop.Stock.ForceAdd(PCShopSell.Core.Catalog.PartCatalog.Get("ssd0"), 1);
            s.PlayerShop.Stock.ForceAdd(PCShopSell.Core.Catalog.PartCatalog.Get("cpu0"), 1);
            Assert.AreEqual("sale", s.CurrentQuest().Id);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void PetShopStarterGiftDoesNotSkipFirstWholesalePurchase(bool toBag)
        {
            var layout = GameSessionTests.Layout();
            layout.places = layout.places.Append(new LayoutPlaceData
            {
                id = PetShopCatalog.SupplierId, name = "宠物用品批发市场", kind = "shop",
                node = "dl", size = "small", business = PetShopCatalog.SupplierBusiness, explicitEntrance = true,
            }).ToArray();
            var city = CityLayout.FromData(layout);
            using var s = new GameSession(city, 7, Money.FromYuan(30000), GameTimestamp.From(new GameDate(0), 10 * 60),
                startWithShop: false);
            GameSessionTests.Teleport(s, "agency");
            Assert.True(s.SignRetailLease("pc", false, PetShopCatalog.ShopKind));
            foreach (string id in GameSession.OpeningFurniture(s.RetailKind)) s.DebugGiveFurniture(id, 1);
            Assert.AreEqual("place", s.CurrentQuest().Id);
            Assert.Greater(s.PlayerShop.Stock.GoodsCount(PetShopCatalog.CatFood), 0);
            GameSessionTests.Teleport(s, "pc");
            foreach (string id in GameSession.OpeningFurniture(s.RetailKind)) s.CurrentShop.Layout.Add(new PlacedFurniture { Id = id });
            Assert.AreEqual("shelf", s.CurrentQuest().Id);
            Assert.True(s.SetShelfKind(s.ShelfIndexes()[0], ShelfKinds.ForGift(PetShopCatalog.CatFood).Id));
            Assert.AreEqual("stock", s.CurrentQuest().Id);

            s.Flags.Remove("tutorial:opening-stock-purchase-checked");
            s.Flags.Add("tutorial:stock"); // A save from before purchases were required.
            using var loaded = Reload(s);
            Assert.AreEqual("stock", loaded.CurrentQuest().Id);
            GameSessionTests.Teleport(loaded, PetShopCatalog.SupplierId);
            var market = city.GetPlace(PetShopCatalog.SupplierId);
            Assert.True(loaded.CartAddRetailWholesale(market, PetShopCatalog.CatFood), "营业中的宠物批发市场可以加购");
            Assert.AreEqual("stock", loaded.CurrentQuest().Id);
            foreach (string id in new[] { "rent", "mall", "place", "shelf" }) loaded.ConfirmQuestCompletion(id);
            // Checkout can complete the milestone before the HUD has issued it.
            loaded.Flags.Remove("tutorial:issued:stock");
            Assert.True(toBag ? loaded.Checkout(true)
                : loaded.BuyRetailWholesale(market.Id, PetShopCatalog.CatFood, 1, toBag: false, shopId: "pc"));
            Assert.AreEqual("sale", loaded.CurrentQuest().Id);
            using var afterPurchase = Reload(loaded);
            Assert.AreEqual("sale", afterPurchase.CurrentQuest().Id);
            Assert.AreEqual("stock", afterPurchase.PendingQuestCompletion()?.Id);
            afterPurchase.ConfirmQuestCompletion("stock");
            using var afterConfirmation = Reload(afterPurchase);
            Assert.IsNull(afterConfirmation.PendingQuestCompletion());
            Assert.AreEqual(afterPurchase.Ledger.Balance, afterConfirmation.Ledger.Balance);
        }

        [Test]
        public void PhoneAndQr_ContinueIntoGrowthGuide()
        {
            GameSession s = Make(true);
            FinishBefore(s, "phone");
            Assert.AreEqual("qr", s.CurrentQuest().Id, "雇了人、有手机，只差收款码");
            s.SetSmartphone(false);
            Assert.AreEqual("qr", s.CurrentQuest().Id, "已完成手机教学不会倒退");
            s.SetSmartphone(true);
            Assert.AreEqual("qr", s.CurrentQuest().Id);
            GameSessionTests.Teleport(s, "pc");
            Assert.IsFalse(s.BuyUpgrade(ShopUpgrades.Qr), "店里不能直接买收款码");
            GameSessionTests.Teleport(s, "phone");
            Assert.IsTrue(s.BuyUpgrade(ShopUpgrades.Qr));
            s.Clock.Restore(s.Clock.Today.AddDays(1), 10 * 60);
            Assert.AreNotEqual("scooter", s.CurrentQuest()?.Id);
            Assert.True(s.OtherIssuedQuests(null, null).Any(q => q.Id == "scooter"));
            if (s.BankPlace != null) Assert.AreEqual("bank_securities", s.CurrentQuest()?.Id);
        }

        private static GameSession Reload(GameSession s) => GameSession.Load(s.City,
            UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(s.CreateSave())));

        [Test]
        public void OpeningPurchaseTasksWaitForTheNextDayAndEnoughCash()
        {
            using var s = Make(true, cash: 600);
            s.SetSmartphone(false);
            FinishBefore(s, "hire");
            Assert.True(s.DebugCompleteQuest());
            Assert.AreEqual(Money.FromYuan(1_600), s.Ledger.Balance);
            Assert.IsNull(s.CurrentQuest(), "现金够了也要等招聘完成后的次日");

            using var loaded = Reload(s);
            Assert.IsNull(loaded.CurrentQuest(), "当天读档仍需等待");
            var oneYuan = Money.FromYuan(1);
            Assert.True(loaded.Ledger.TryDebit(loaded.Clock.Today, "测试", oneYuan));
            loaded.Clock.Restore(loaded.Clock.Today.AddDays(1), 10 * 60);
            Assert.IsNull(loaded.CurrentQuest(), "次日现金不足两倍，手机任务仍未派发");
            loaded.Ledger.Credit(loaded.Clock.Today, "测试", oneYuan, "补足手机任务门槛");
            Assert.AreEqual("phone", loaded.CurrentQuest()?.Id);

            GameSessionTests.Teleport(loaded, "phone");
            Assert.True(loaded.BuySmartphone());
            Assert.True(loaded.BuyUpgrade(ShopUpgrades.Qr));
            var scooterThreshold = 2 * Money.FromYuan(MotorCatalog.Legacy(VehicleKind.EBike).Price);
            loaded.Ledger.Credit(loaded.Clock.Today, "测试", scooterThreshold - loaded.Ledger.Balance, "补足小电驴任务门槛");
            Assert.IsNull(loaded.CurrentQuest(), "买手机当天现金够了也先不派发小电驴任务");

            using var again = Reload(loaded);
            Assert.IsNull(again.CurrentQuest());
            Assert.True(again.Ledger.TryDebit(again.Clock.Today, "测试", oneYuan));
            again.Clock.Restore(again.Clock.Today.AddDays(1), 10 * 60);
            var active = again.CurrentQuest()?.Id;
            Assert.AreNotEqual("scooter", active);
            Assert.False(again.OtherIssuedQuests(active, null).Any(q => q.Id == "scooter"));
            again.Ledger.Credit(again.Clock.Today, "测试", oneYuan, "补足小电驴任务门槛");
            Assert.AreEqual(active, again.CurrentQuest()?.Id);
            Assert.True(again.OtherIssuedQuests(active, null).Any(q => q.Id == "scooter"));
        }

        // A returning player's completed teaching history; live business conditions remain unchanged.
        private static void FinishBefore(GameSession s, string id)
        {
            foreach (var q in Quests.All.TakeWhile(q => q.Id != id)) s.Flags.Add("tutorial:" + q.Id);
        }

        [Test]
        public void PricingGuideCompletesWhenAChangedPriceIsSaved()
        {
            using (var s = Make(true))
            {
                FinishBefore(s, "pricing");
                GameSessionTests.Teleport(s, "pc");
                var cash = s.Ledger.Balance;
                s.VisitQuestTarget(QuestTarget.Pricing);
                s.SetMarkup(s.PlayerShop.Markup);
                Assert.False(s.QuestCompleted("pricing"));
                Assert.False(s.CompleteQuestLesson("pricing"));
                s.SetMarkup(s.PlayerShop.Markup + .05);
                Assert.True(s.QuestCompleted("pricing"));
                Assert.AreEqual(cash + Money.FromYuan(50), s.Ledger.Balance);
                Assert.False(s.CompleteQuestLesson("enterprise"), "不能用阅读确认冒充实际履约");
                using (var loaded = Reload(s))
                {
                    loaded.RefreshQuestProgress();
                    Assert.True(loaded.QuestCompleted("pricing"));
                    Assert.AreEqual(s.Ledger.Balance, loaded.Ledger.Balance);
                    Assert.AreEqual("现金 ¥50", Quests.Get("pricing").RewardText(loaded, completed: true));
                }
            }
        }

        [Test]
        public void LegacyManualTrackingCannotSkipOpeningPrerequisites()
        {
            using (var s = Make(false))
            {
                s.Flags.Add("tutorial:track:shelf");
                s.Flags.Add("tutorial:defer:rent");
                Assert.AreEqual("rent", s.CurrentQuest().Id, "没有铺子时不能因为旧版手动选择去设置货架");
                Assert.False(s.Flags.Contains("tutorial:track:shelf"));
                Assert.False(s.Flags.Contains("tutorial:defer:rent"));
                using (var loaded = Reload(s))
                {
                    Assert.AreEqual("rent", loaded.CurrentQuest().Id);
                    Assert.False(loaded.Flags.Contains("tutorial:issued:park"));
                }
            }
        }

        [Test]
        public void LaterAchievementsAreRememberedWhileEarlierTasksRemain()
        {
            using (var s = Make(true))
            {
                s.SetRestockTarget("cpu0", 2);
                s.RestockDailyBudgetYuan = 2000;
                Assert.AreEqual("sale", s.CurrentQuest().Id);
                Assert.True(s.QuestCompleted("restock"));
                s.SetRestockTarget("cpu0", 0);
                s.RestockDailyBudgetYuan = 0;
                using (var loaded = Reload(s)) Assert.True(loaded.QuestCompleted("restock"));
            }
        }

        [Test]
        public void RestockGuideRequiresWorkingAppBudgetAndOperatingReserve()
        {
            using (var s = Make(true))
            {
                var q = Quests.Get("restock");
                s.SetRestockTarget("cpu0", 2);
                Assert.False(q.Done(s));
                s.RestockDailyBudgetYuan = 2000;
                s.RestockReserveDays = 0;
                Assert.False(q.Done(s));
                s.RestockReserveDays = 7;
                Assert.True(q.Done(s));
                s.SetSmartphone(false);
                Assert.False(q.Done(s));
            }
        }

        [Test]
        public void FirstBuildRequiresDelivery_NotJustStockOrAnAcceptedOrder()
        {
            using (var s = Make(true))
            {
                s.EventsEnabled = false;
                var order = s.PlayerShop.AddContractOrder(null, 0, Money.FromYuan(3000), s.Clock.Now.AddMinutes(2880));
                foreach (var p in PartCatalog.BuildList(0)) s.PlayerShop.Stock.ForceAdd(p, 1);
                s.RefreshQuestProgress();
                Assert.False(s.QuestCompleted("build"));
                Assert.True(s.PlayerShop.ReserveBuild(order.Id));
                Assert.True(s.PlayerShop.CompleteBuild(order.Id));
                Assert.True(s.QuestCompleted("build"), "成功交付时即时记录，包括不在跟踪中的步骤");
                using (var loaded = Reload(s)) Assert.True(loaded.QuestCompleted("build"));
            }
        }

        [Test]
        public void EnterpriseGuideNeedsFullDelivery_AndCancelledContractDoesNotPass()
        {
            using (var s = Make(true, 1000000))
            {
                s.PlayerShop.Reputation = 10;
                s.RefreshEnterpriseOffer();
                var contract = s.EnterpriseContracts.First();
                Assert.True(s.AcceptEnterprise(contract.Id));
                s.RefreshQuestProgress();
                Assert.False(s.QuestCompleted("enterprise"));
                Assert.True(s.CancelEnterprise(contract.Id));
                s.RefreshQuestProgress();
                Assert.False(s.QuestCompleted("enterprise"));
            }
        }

        [Test]
        public void DirectSupplyTutorialAcceptsFullPayment_WithoutForcingDebt()
        {
            using (var s = Make(true, 1000000))
            {
                s.PlayerShop.Reputation = 12; s.Meet(Npcs.Zhou, 50);
                Assert.True(s.SignDirectAgreement());
                s.RefreshQuestProgress(); Assert.False(s.QuestCompleted("direct"));
                Assert.True(s.OrderDirect("ram0", 3, false));
                Assert.True(s.QuestCompleted("direct"));
                Assert.Zero(s.SupplierDebts.Count);
                using (var loaded = Reload(s)) Assert.True(loaded.QuestCompleted("direct"));
            }
        }

        [Test]
        public void BranchReviewWaitsForActualSettlement_ThenExplicitReview()
        {
            using (var s = Make(true, 1000000))
            {
                FinishBefore(s, "branch_review");
                s.PlayerShop.Reputation = 20;
                GameSessionTests.Teleport(s, "agency");
                s.DebugAddListing("tea", 0, 100, Money.FromYuan(1000));
                Assert.True(s.OpenVenture("tea", "branch"));
                Assert.True(s.QuestCompleted("branch"));
                s.VisitQuestTarget(QuestTarget.Ventures);
                Assert.False(s.CompleteQuestLesson("branch_review"));
                s.Clock.Restore(new GameDate(0), 1439); s.Clock.Advance(1);
                s.RefreshQuestProgress();
                Assert.False(s.QuestCompleted("branch_review"));
                Assert.AreEqual("branch_review", s.CurrentQuest().Id);
                s.VisitQuestTarget(QuestTarget.Ventures);
                Assert.True(s.CompleteQuestLesson("branch_review"));
                Assert.True(s.CloseVenture("tea"));
                using (var loaded = Reload(s))
                {
                    Assert.True(loaded.QuestCompleted("branch"));
                    Assert.True(loaded.QuestCompleted("branch_review"));
                }
            }
        }

        [Test]
        public void OpeningAidIsBoundedAndKeepsTheLeaseBuffer()
        {
            var ids = new[] { "first_meal", "rent", "mall", "place", "shelf", "stock", "sale", "hire" };
            Assert.AreEqual(Money.FromYuan(2250).Cents, ids.Sum(id => Quests.CashFor(id).Cents));
            Assert.AreEqual(Money.FromYuan(1000), Quests.CashFor("rent"));
            Assert.AreEqual(Money.FromYuan(200), Quests.CashFor("sale"));
            Assert.AreEqual(Money.FromYuan(1000), Quests.CashFor("second_shop"));
        }

        [Test]
        public void OldSaleGrantKeepsOriginalAmountOnReload()
        {
            using var s = Make(true);
            s.Flags.Add("tutorial:sale");
            s.Ledger.Credit(s.Clock.Today, "任务奖励", Money.FromYuan(1000), "旧版补助",
                new LedgerAttribution(LedgerBusinessKind.Personal, sourceEventId: "quest-reward:sale"));
            using var loaded = Reload(s);
            loaded.RefreshQuestProgress();
            Assert.AreEqual("现金 ¥1,000", Quests.Get("sale").RewardText(loaded, completed: true));
            Assert.AreEqual(1, loaded.Ledger.Entries.Count(e => e.SourceEventId == "quest-reward:sale"));
        }

        [Test]
        public void EveryGuidePageCanDescribeNewAndDevelopedSavesWithoutMutatingMoney()
        {
            foreach (bool fitted in new[] { false, true }) using (var s = Make(fitted))
            {
                var cash = s.Ledger.Balance;
                foreach (var q in Quests.All)
                {
                    Assert.DoesNotThrow(() => q.Progress?.Invoke(s), q.Id);
                    Assert.That(q.RewardText(s), Does.StartWith($"现金 {Quests.CashFor(q.Id)}"));
                }
                Assert.AreEqual(cash, s.Ledger.Balance);
            }
        }

        [Test]
        public void BetweenStages_NoTaskUntilReputationReachesActualBusinessThreshold()
        {
            using (var s = Make(true, 1000))
            {
                FinishBefore(s, "enterprise");
                s.PlayerShop.Reputation = 7;
                Assert.IsNull(s.CurrentQuest());
                Assert.AreEqual(Quests.All.Count, s.QuestIndex());
                Assert.False(s.HasPark); Assert.Zero(s.SupplierDebts.Count);
                s.PlayerShop.Reputation = 8;
                Assert.AreEqual("enterprise", s.CurrentQuest().Id);
                using (var loaded = Reload(s)) Assert.AreEqual("enterprise", loaded.CurrentQuest().Id);
            }
        }

        [Test]
        public void FreshGameCannotAcknowledgeFutureLessonsByOpeningTheirPages()
        {
            using (var s = Make(false))
            {
                foreach (var q in Quests.All.Where(x => x.Lesson))
                {
                    s.VisitQuestTarget(q.Target);
                    Assert.False(s.CompleteQuestLesson(q.Id), q.Id);
                    Assert.False(s.Flags.Contains("tutorial:visited:" + q.Id), q.Id);
                }
                Assert.AreEqual("rent", s.CurrentQuest().Id);
            }
        }

        [Test]
        public void FirstBuildDeliveryUnlocksRestocking_WithoutRequiringFutureBusinesses()
        {
            using (var s = Make(true))
            {
                FinishBefore(s, "build");
                Assert.AreEqual("build", s.CurrentQuest().Id);
                var order = s.PlayerShop.AddContractOrder(null, 0, Money.FromYuan(3000), s.Clock.Now.AddMinutes(2880));
                foreach (var p in PartCatalog.BuildList(0)) s.PlayerShop.Stock.ForceAdd(p, 1);
                Assert.True(s.PlayerShop.CompleteBuild(order.Id));
                Assert.AreEqual("restock", s.CurrentQuest().Id);
                Assert.False(s.Flags.Contains("tutorial:issued:enterprise"));
                Assert.False(s.Flags.Contains("tutorial:issued:park_plan"));
            }
        }

        [Test]
        public void DirectGuideWaitsForRealRelationshipThreshold()
        {
            using (var s = Make(true, 0))
            {
                FinishBefore(s, "direct");
                s.PlayerShop.Reputation = 10;
                s.Meet(Npcs.Zhou, 39);
                Assert.IsNull(s.CurrentQuest());
                s.AddRelation(Npcs.Zhou, 1);
                Assert.AreEqual("direct", s.CurrentQuest().Id);
                s.AddRelation(Npcs.Zhou, -1);
                using (var loaded = Reload(s)) Assert.AreEqual("direct", loaded.CurrentQuest().Id, "任务已发出后短期波动不会让任务闪现消失");
            }
        }

        [Test]
        public void AllFinished_NoTaskAndNoReplayAcknowledgement()
        {
            using (var s = Make(true))
            {
                foreach (var q in Quests.All) s.Flags.Add("tutorial:" + q.Id);
                Assert.IsNull(s.CurrentQuest());
                s.VisitQuestTarget(QuestTarget.Pricing);
                Assert.False(s.CompleteQuestLesson("pricing"));
                using (var loaded = Reload(s)) Assert.IsNull(loaded.CurrentQuest());
            }
        }

        [Test]
        public void ParkGuideWaitsForRealLandAndConstructionBudget()
        {
            using (var s = Make(true, 349999))
            {
                FinishBefore(s, "park_plan");
                s.Flags.Add("tutorial:creator"); s.Flags.Add("tutorial:property_lesson");
                s.PlayerShop.Reputation = 35;
                s.DebugAddListing("tea", 0, 100, Money.FromYuan(1000));
                Assert.IsNull(s.CurrentQuest(), "没到买地改造预算，不提前布置园区任务");
                s.Ledger.Credit(s.Clock.Today, "测试", Money.FromYuan(1));
                Assert.AreEqual("park_plan", s.CurrentQuest().Id);
                Assert.False(s.HasPark, "派任务本身不买地");
            }
        }

        [Test]
        public void BranchGuideWaitsUntilAnyRealVentureCanBeOpened()
        {
            using (var s = Make(true, 0))
            {
                FinishBefore(s, "branch");
                s.PlayerShop.Reputation = 8;
                s.DebugAddListing("tea", 0, 100, Money.FromYuan(1000));
                var price = s.VentureOpeningCost(s.Listings.Single(l => l.PlaceId == "tea"), Ventures.Get("flowers"));
                s.Ledger.Credit(s.Clock.Today, "测试", price - Money.FromYuan(1));
                Assert.AreNotEqual("branch", s.CurrentQuest()?.Id);
                s.Ledger.Credit(s.Clock.Today, "测试", Money.FromYuan(1));
                Assert.AreEqual("branch", s.CurrentQuest().Id);
            }
        }
    }
}
