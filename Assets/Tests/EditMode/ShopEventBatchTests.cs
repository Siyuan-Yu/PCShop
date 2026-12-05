using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Finance;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.Trade;
using PCShopSell.Game;
using PCShopSell.Game.UI;
using UnityEngine.UI;

namespace PCShopSell.Tests
{
    public sealed class ShopEventBatchTests
    {
        private static GameSession Make()
        {
            using var f = DistrictProgressionTests.Make();
            var s = new GameSession(f.City, 821, Money.FromYuan(500000), GameTimestamp.From(new GameDate(42), 660), starterStock:false, smartphone:false, startWithShop:true);
            s.EventsEnabled = false; s.Tick(0); At(s, s.MainShop.Place.Id);
            s.MainShop.Sim.Settings.BaseCustomersPerHour = 0; s.MainShop.Sim.NotFitted = false; s.MainShop.Sim.ForcedClosed = false; s.MainShop.Sim.SetHours(0, 1440);
            s.Player.Health = s.Player.Hunger = s.Player.Energy = 100; return s;
        }
        private static void At(GameSession s, string place)
        { s.StopTrip(); typeof(GameSession).GetProperty("CurrentPlace").SetValue(s, place == null ? null : s.City.GetPlace(place)); if (place != null) typeof(GameSession).GetProperty("PlayerNodeId").SetValue(s, s.City.GetPlace(place).NodeId); }
        private static GameSession Reload(GameSession s) => GameSession.Load(s.City, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave())));
        private static void AtTime(GameSession s, long at) { s.Clock.Restore(new GameDate((int)(at / 1440)), (int)(at % 1440)); s.Player.Health = s.Player.Hunger = s.Player.Energy = 100; }
        private static void Resolve(GameSession s, string id, int choice) { s.RaiseEvent(id); Assert.NotNull(s.PendingEvent, id); Assert.IsTrue(s.ResolveEvent(choice)); }
        private static void AddPaidOrder(GameSession s)
        { s.SetSmartphone(true); Assert.IsTrue(s.PlaceOnlineOrder(Online1788.Shopping.Id, new[] { (PartCatalog.Get("ram0"), 1) }, false)); }
        [Test] public void LeafletUsesTheSameRealCompetitionAndCannotBeAppliedAgainThroughTheOldEvent()
        {
            var data = GameSessionTests.Layout();
            data.places = data.places.Append(new PCShopSell.Core.World.LayoutPlaceData { id = "rival_shop", name = "邻街同行", kind = "shop", node = "s1", size = "small", explicitEntrance = true, entranceY = 8, business = "服装" }).ToArray();
            using var s = new GameSession(PCShopSell.Core.World.CityLayout.FromData(data), 71, Money.FromYuan(300000), GameTimestamp.From(new GameDate(0), 660), false);
            s.EventsEnabled = false; GameSessionTests.Teleport(s, s.MainShop.Place.Id); Assert.IsTrue(s.SetShopMainCategory("clothing"));
            s.PlayerShop.SetHours(0, 1440); s.PlayerShop.ForcedClosed = false; s.PlayerShop.NotFitted = false;
            s.PlayerShop.Stock.ForceAddGoods("clothing:jacket", 2); s.PlayerShop.SetShelfCapacity(new System.Collections.Generic.Dictionary<string, double> { { ShelfKinds.ForGift("clothing:jacket").Id, 60 } });
            s.Clock.Restore(new GameDate(14), 660); s.TickCityRetail(); var price = s.PlayerShop.GoodsPriceOf("clothing:jacket"); var cash = s.Ledger.Balance;
            Resolve(s, "shop_price_war_leaflet", 0); Assert.AreEqual(price.Scale(.9), s.PlayerShop.GoodsPriceOf("clothing:jacket")); Assert.AreEqual(cash, s.Ledger.Balance);
            s.RaiseEvent("rival"); Assert.IsNull(s.PendingEvent); s.Clock.Restore(new GameDate(17), 660); s.TickCityRetail(); Assert.AreEqual(price, s.PlayerShop.GoodsPriceOf("clothing:jacket"));
        }
        [Test] public void DeliveryExceptionRequiresAnActualPendingPaidOrder()
        { using var s = Make(); s.RaiseEvent("shop_lost_delivery"); Assert.IsNull(s.PendingEvent); }
        [TestCase(0, 2880)] [TestCase(1, 180)]
        public void DeliverySearchChangesTheRealDueTimeAndDeliversOnlyOnce(int choice, int minutes)
        {
            using var s = Make(); AddPaidOrder(s); var order = s.Online.Pending.Single(); long original = order.DeliverAtMinute; int count = s.MainShop.Sim.Stock.CountAll(PartCatalog.Get("ram0"));
            Resolve(s, "shop_lost_delivery", choice); Assert.AreEqual(original + minutes, order.DeliverAtMinute);
            using var loaded = Reload(s); var pending = loaded.Online.Pending.Single(); Assert.AreEqual(order.DeliverAtMinute, pending.DeliverAtMinute);
            AtTime(loaded, pending.DeliverAtMinute - 1); loaded.AdvanceClock(1);
            Assert.AreEqual(count + 1, loaded.MainShop.Sim.Stock.CountAll(PartCatalog.Get("ram0"))); loaded.AdvanceClock(1);
            Assert.AreEqual(count + 1, loaded.MainShop.Sim.Stock.CountAll(PartCatalog.Get("ram0")));
        }
        [Test] public void ClaimCancelsGoodsAndRefundsActualPaidAmountOnlyAtTheDeadlineAcrossSave()
        {
            using var s = Make(); AddPaidOrder(s); var order = s.Online.Pending.Single(); long paid = order.TotalCents;
            Resolve(s, "shop_lost_delivery", 2); Assert.IsEmpty(s.Online.Pending); Assert.IsFalse(s.CancelOnlineProcurementOrder(order.Id));
            using var loaded = Reload(s); var task = loaded.ShopEventTasks.Single(t => t.Kind == "claim");
            AtTime(loaded, task.At - 2); loaded.AdvanceClock(1); Assert.IsFalse(loaded.Ledger.Entries.Any(e => e.Category == "物流赔付"));
            loaded.AdvanceClock(1); Assert.AreEqual(paid, loaded.Ledger.Entries.Single(e => e.Category == "物流赔付").Amount.Cents);
            loaded.AdvanceClock(2); Assert.AreEqual(1, loaded.Ledger.Entries.Count(e => e.Category == "物流赔付"));
            Assert.AreEqual(0, loaded.MainShop.Sim.Stock.CountAll(PartCatalog.Get("ram0")));
        }
        [TestCase(0, 5, 60, ShopCatResponse.Water)]
        [TestCase(1, 0, 20, ShopCatResponse.GuideAway)]
        [TestCase(2, 0, 40, ShopCatResponse.Observe)]
        public void CatWaitsOutsideAndTheResponseSurvivesSave(int choice, int spent, int remaining, ShopCatResponse response)
        {
            using var s = Make();
            s.RaiseEvent("shop_cat_visitor");
            Assert.IsTrue(s.ShopCatAwaitingChoice);
            Assert.IsNull(s.PendingEvent);
            Assert.IsFalse(s.OpenShopCatVisit(), "需要出门才能互动");

            using var atShop = Reload(s);
            atShop.Leave();
            double mood = atShop.Player.Mood;
            long start = atShop.Clock.Now.TotalMinutes;
            Assert.IsTrue(atShop.OpenShopCatVisit());
            Assert.That(atShop.PendingEvent.Choices.All(option => option.OutcomePreview != null), Is.True);
            Assert.IsTrue(atShop.ResolveEvent(choice));
            Assert.AreEqual(start + spent, atShop.Clock.Now.TotalMinutes);
            Assert.AreEqual(start + spent + remaining, atShop.EventCat.Until);
            Assert.AreEqual(mood + (choice == 0 ? 3 : 0), atShop.Player.Mood);
            Assert.IsFalse(atShop.OpenShopCatVisit());

            using var loaded = Reload(atShop);
            Assert.AreEqual(response, loaded.EventCat.Response);
            Assert.AreEqual(choice == 0, loaded.EventCat.Water);
            AtTime(loaded, loaded.EventCat.Until - 1);
            loaded.AdvanceClock(1);
            Assert.IsNull(loaded.EventCat);
        }
        [TestCase(false)] [TestCase(true)]
        public void SampleIsALoanUntilActualBuyoutAndMayOnlyBeReturnedOrPurchasedOnce(bool buy)
        {
            using var s = Make(); s.Meet("zhou", 40); int before = s.MainShop.Sim.Stock.CountAll(PartCatalog.Get("gpu1"));
            Resolve(s, "shop_supplier_gift", 0); var t = s.ShopEventTasks.Single(x => x.Kind == "sample");
            Assert.IsFalse(s.FinishSupplierSample(t.Id, buy)); AtTime(s, t.At - 1); s.AdvanceClock(1); t = s.ShopEventTasks.Single(x => x.Id == t.Id);
            Assert.AreEqual("已到店", t.Status); Assert.AreEqual(before, s.MainShop.Sim.Stock.CountAll(PartCatalog.Get("gpu1")));
            Assert.IsTrue(s.StartShopEventTask(t.Id)); s.AdvanceClock(10); Assert.AreEqual("已试用", s.ShopEventTasks.Single(x => x.Id == t.Id).Status);
            using var loaded = Reload(s); At(loaded, loaded.MainShop.Place.Id); var cash = loaded.Ledger.Balance;
            Assert.IsTrue(loaded.FinishSupplierSample(t.Id, buy)); Assert.IsFalse(loaded.FinishSupplierSample(t.Id, buy));
            Assert.AreEqual(before + (buy ? 1 : 0), loaded.MainShop.Sim.Stock.CountAll(PartCatalog.Get("gpu1")));
            Assert.AreEqual(cash.Cents - (buy ? t.Paid : 0), loaded.Ledger.Balance.Cents);
        }
        [Test] public void SampleRequiresAnOpenedComputerShopAndKnownSupplier()
        {
            using var s = Make(); s.RaiseEvent("shop_supplier_gift"); Assert.IsNull(s.PendingEvent);
            s.Meet("zhou", 40); s.MainShop.RetailKind = "clothing"; s.MainShop.Sim.RetailKind = "clothing";
            s.RaiseEvent("shop_supplier_gift"); Assert.IsNull(s.PendingEvent);
        }
        [Test] public void SignHelpRequiresHandsOnWorkAndSettlesThirtyMinutes()
        {
            using var s = Make(); s.Meet("jie", 40); int relation = s.Relation("jie"); Resolve(s, "shop_neighbor_help", 0);
            var a = s.CityActivities.Single(x => x.Active && x.DefinitionId == GameSession.SignHelpActivityId);
            Assert.AreEqual(relation, s.Relation("jie"));
            Assert.IsFalse(s.StartSignHelp());
            AtTime(s, a.ScheduledStart); At(s, a.VenueId); s.PrepareVenueCompanions(s.CurrentPlace); s.AdvanceClock(3);
            Assert.AreEqual(CityActivityPhase.Gathering, a.State, a.EndReason);
            Assert.IsTrue(s.StartSignHelp(), a.EndReason);
            Assert.AreEqual(0, a.EntryCostCents);
            s.AdvanceClock(30);
            Assert.AreEqual(CityActivityPhase.Running, a.State, a.EndReason);
            Assert.AreEqual(a.ActualStart, s.Clock.Now.TotalMinutes);
            Assert.AreEqual(relation, s.Relation("jie"));
            Assert.IsFalse(s.FinishManualCityActivity(a.Id));
            Assert.IsFalse(s.FinishSignHelp(a.Id));
            Assert.IsTrue(s.RemoveSignHelpFastener(a.Id, false));
            Assert.IsFalse(s.RemoveSignHelpFastener(a.Id, false));
            Assert.IsFalse(s.SecureSignHelp(a.Id));
            Assert.IsTrue(s.RemoveSignHelpFastener(a.Id, true));
            Assert.IsFalse(s.SecureSignHelp(a.Id));
            Assert.IsTrue(s.AdjustSignHelpTilt(a.Id, true));
            Assert.IsTrue(s.AdjustSignHelpTilt(a.Id, true));
            Assert.IsTrue(s.SecureSignHelp(a.Id));
            Assert.IsTrue(s.FinishSignHelp(a.Id));
            Assert.AreEqual(CityActivityPhase.Completed, a.State, a.EndReason); Assert.GreaterOrEqual(s.Relation("jie"), relation + 4);
            Assert.AreEqual(30, a.ActualEnd - a.ActualStart);
            Assert.IsFalse(s.FinishSignHelp(a.Id));
        }

        [Test]
        public void SignHelpArrivalOpensTheTaskBeforeShoppingAndStartsWithoutPurchasing()
        {
            using var s = Make();
            s.Meet("jie", 40);
            Resolve(s, "shop_neighbor_help", 0);
            var activity = s.CityActivities.Single(x => x.Active && x.DefinitionId == GameSession.SignHelpActivityId);
            var place = s.City.GetPlace(activity.VenueId);
            var root = new GameObject("SignHelpArrivalTest");
            root.SetActive(false);
            var controller = root.AddComponent<GameController>();
            typeof(GameController).GetProperty("Session").SetValue(controller, s);
            typeof(GameController).GetProperty("City").SetValue(controller, s.City);
            var previous = UnityEngine.EventSystems.EventSystem.current;
            var ui = new GameUi(controller);
            s.CityPlaceEntered += ui.OnEnteredPlace;
            Text[] Labels() => ui.Canvases.SelectMany(canvas => canvas.GetComponentsInChildren<Text>()).ToArray();
            Button FindButton(string name) => ui.Canvases.SelectMany(canvas => canvas.GetComponentsInChildren<Button>())
                .SingleOrDefault(button => button.name == name);
            Button StartButton() => FindButton("StartSignHelp");
            try
            {
                AtTime(s, activity.ScheduledStart - 90);
                At(s, place.Id);
                ui.OnEnteredPlace(place);
                Assert.That(StartButton(), Is.Null);
                Assert.That(Labels().Any(label => label.text.Contains("购物车")), Is.True);
                ui.CloseAllWindows();

                At(s, null);
                s.ArriveAtNode(place.NodeId);
                Assert.That(s.BeginCityTravel(place.Id, activity.Id), Is.True);
                GameSessionTests.RunTrip(s);
                s.AdvanceClock(1);
                Assert.That(s.CurrentPlace, Is.SameAs(place));
                Assert.That(StartButton()?.interactable, Is.False);
                Assert.That(s.Time.IsHeld, Is.False);
                Assert.That(Labels().Any(label => label.text.Contains("购物车")), Is.False);
                Assert.That(Labels().Any(label => label.text.Contains("还没到约定时段")), Is.True);

                AtTime(s, activity.ScheduledStart - 1);
                s.AdvanceClock(1);
                ui.RebuildWindows();
                Assert.That(StartButton()?.interactable, Is.True);
                var cash = s.Ledger.Balance;
                StartButton().onClick.Invoke();
                Assert.That(s.RunningCityActivity, Is.SameAs(activity));
                Assert.That(s.ManualActivityClockPaused, Is.True);
                Assert.That(ui.Canvases.SelectMany(canvas => canvas.GetComponentsInChildren<RawImage>())
                    .Any(image => image.texture?.name == "event_sign_help"), Is.True);
                Assert.That(s.Ledger.Balance, Is.EqualTo(cash));
                Assert.That(s.Cart, Is.Empty);

                FindButton("RemoveLeftFastener").onClick.Invoke();
                FindButton("RemoveRightFastener").onClick.Invoke();
                Assert.That(FindButton("SecureSignHelp").interactable, Is.False);
                FindButton("RaiseSignLeft").onClick.Invoke();
                FindButton("RaiseSignLeft").onClick.Invoke();
                Assert.That(FindButton("SecureSignHelp").interactable, Is.True);
                FindButton("SecureSignHelp").onClick.Invoke();
                FindButton("FinishSignHelp").onClick.Invoke();
                Assert.That(activity.State, Is.EqualTo(CityActivityPhase.Completed));
                ui.CloseAllWindows();
                ui.OnEnteredPlace(place);
                Assert.That(Labels().Any(label => label.text.Contains("购物车")), Is.True);
            }
            finally
            {
                s.CityPlaceEntered -= ui.OnEnteredPlace;
                ui.CloseAllWindows();
                foreach (var canvas in ui.Canvases) UnityEngine.Object.DestroyImmediate(canvas.gameObject);
                UnityEngine.Object.DestroyImmediate(root);
                if (previous == null && UnityEngine.EventSystems.EventSystem.current != null)
                    UnityEngine.Object.DestroyImmediate(UnityEngine.EventSystems.EventSystem.current.gameObject);
            }
        }

        private static void Sale(GameSession s, long cents)
        {
            var shop = s.MainShop; shop.Sim.CheckoutClock = () => double.NaN; shop.Sim.Accepted = PaymentMethods.Cash;
            shop.Sim.RestoreCityCustomers(new CitySavedShopVisits { shopId = shop.Place.Id, nextCustomerId = 8, queue = new[] { 7 }, customers = new[] {
                new CitySavedCustomer { id = 7, intent = (int)CustomerIntent.Goods, state = (int)CustomerState.WaitingCheckout, goodsId = "model:harbor:skiff", cash = true,
                    arrived = s.Clock.Now.TotalMinutes - 5, ready = s.Clock.Now.TotalMinutes - 2, waiting = s.Clock.Now.TotalMinutes - 1, spendCents = cents, goodsExpiry = -1 } } });
            Assert.GreaterOrEqual(shop.Sim.Checkout(7), 0);
        }
        [TestCase(50025, 100050)] [TestCase(1000000, 2000000)]
        public void ComplaintNeedsARealReceiptAndPaysTwiceTheActualSpend(long paid, long expected)
        {
            using var s = Make(); s.RaiseEvent("shop_complaint_online"); Assert.IsNull(s.PendingEvent); Sale(s, paid); var cash = s.Ledger.Balance;
            s.RaiseEvent("shop_complaint_online");
            Assert.NotNull(s.PendingEvent);
            Assert.That(s.PendingEvent.Choices[1].Text, Does.Contain(Money.FromCents(expected).ToString()));
            Assert.IsTrue(s.ResolveEvent(1)); Assert.AreEqual(cash.Cents - expected, s.Ledger.Balance.Cents);
            using var loaded = Reload(s); loaded.RaiseEvent("shop_complaint_online"); Assert.IsNull(loaded.PendingEvent);
            var t = loaded.ShopEventTasks.Single(x => x.Kind == "complaint"); AtTime(loaded, t.At - 1); loaded.AdvanceClock(1);
            Assert.IsFalse(loaded.ShopEventTasks.Any(x => x.Kind == "complaint")); Assert.AreEqual(1, loaded.Ledger.Entries.Count(e => e.Category == "顾客补偿"));
        }

        [Test]
        public void ComplaintVerificationWaitsThreeHoursAndReturnsOnceAfterReload()
        {
            using var s = Make();
            Sale(s, 25_000);
            Resolve(s, "shop_complaint_online", 0);
            var save = s.CreateSave();
            var waiting = save.shopEventTasks.Single(t => t.Kind == "complaint");
            waiting.ComplaintCase = 0;
            using var reply = GameSession.Load(s.City, save);
            AtTime(reply, waiting.At - 1);
            reply.AdvanceClock(1);
            Assert.AreEqual(waiting.Id, reply.TakeCustomerFeedback()?.ComplaintTaskId);
            Assert.False(reply.PendingComplaint(waiting.Id).ComplaintInvestigated);

            long start = reply.Clock.Now.TotalMinutes;
            StringAssert.Contains("3 个游戏小时", reply.ResolveComplaint(waiting.Id, "investigate"));
            Assert.True(reply.IsComplaintVerificationPending(waiting.Id));
            Assert.IsEmpty(reply.ComplaintChoices(waiting.Id));
            Assert.AreEqual(start + 180, reply.ShopEventTasks.Single(t => t.Id == waiting.Id).At);

            using var loaded = Reload(reply);
            AtTime(loaded, start + 178);
            loaded.AdvanceClock(1);
            Assert.IsNull(loaded.TakeCustomerFeedback());
            loaded.AdvanceClock(1);
            Assert.AreEqual(waiting.Id, loaded.TakeCustomerFeedback()?.ComplaintTaskId);
            Assert.True(loaded.PendingComplaint(waiting.Id).ComplaintVerified);
            Assert.AreEqual("event_complaint_verification", loaded.ComplaintFeedbackFrame(loaded.PendingComplaint(waiting.Id)).Background);
            loaded.AdvanceClock(1);
            Assert.IsNull(loaded.TakeCustomerFeedback());
            StringAssert.Contains("顾客保留了差评", loaded.ResolveComplaint(waiting.Id, "evidence"));
            Assert.IsNull(loaded.PendingComplaint(waiting.Id));
        }

        [TestCase("meal:8:drink")]
        [TestCase("meal:{shop}:61130:8:drink")]
        public void RestaurantComplaintIncludesTheDrinkFromTheSavedTableOrder(string drinkSource)
        {
            using var s = Make();
            var shop = s.MainShop;
            shop.RetailKind = shop.Sim.RetailKind = "restaurant";
            string shopId = shop.Place.Id;
            int signedDay = shop.Lease?.SignedDay ?? -1;
            int day = s.Clock.Today.TotalDays;
            var meal = Money.FromYuan(44);
            var drink = Money.FromCents(550);
            s.Ledger.Credit(s.Clock.Today, "餐饮", meal);
            s.Ledger.Credit(s.Clock.Today, "零售", drink, attribution: LedgerAttribution.ForShop(shopId, drinkSource.Replace("{shop}", shopId), "销售"));
            s.Ledger.Credit(s.Clock.Today, "零售", drink, attribution: LedgerAttribution.ForShop(shopId, "meal:18:drink", "销售"));
            var save = s.CreateSave();
            save.eventPaidReceipts = new[] { new EventPaidReceipt
            {
                Key = $"{shopId}:{signedDay}:restaurant:{day}:meal:8", ShopId = shopId, SignedDay = signedDay,
                RetailKind = "restaurant", Day = day, Product = "鸡蛋炒饭", PaidCents = meal.Cents
            } };

            using var loaded = GameSession.Load(s.City, save);
            var balance = loaded.Ledger.Balance;
            Resolve(loaded, "shop_complaint_online", 1);
            Assert.AreEqual(balance - (meal + drink) * 2, loaded.Ledger.Balance);
        }

        [TestCase(0, 1, 9500)] [TestCase(1, 3, 9000)] [TestCase(2, 1, 10000)]
        public void StudentOrderUsesRealPriceAndInventoryAndPaysOnlyAfterDelivery(int choice, int count, int bps)
        {
            using var s = Make(); var shop = s.MainShop; shop.RetailKind = "models"; shop.Sim.RetailKind = "models"; const string id = "model:harbor:skiff";
            shop.Sim.Stock.ForceAddGoods(id, 3); var cash = s.Ledger.Balance; Resolve(s, "shop_student_discount", choice);
            var offer = s.CityReferrals.Single(o => o.Client == "学生团购"); Assert.AreEqual(count, offer.Count); Assert.AreEqual((shop.Sim.GoodsPriceOf(id) * count).Scale(bps / 10000.0), offer.Total);
            Assert.AreEqual(cash, s.Ledger.Balance); Assert.IsTrue(s.AcceptCityReferral(offer.Id)); Assert.IsTrue(s.DeliverIndustryReferral(offer.Id));
            Assert.AreEqual(cash + offer.Total, s.Ledger.Balance); Assert.AreEqual(3 - count, shop.Sim.Stock.GoodsCount(id)); Assert.IsFalse(s.DeliverIndustryReferral(offer.Id));
        }
        private static void Decoration(GameSession s)
        {
            for (double z = .5; z < s.ShopRoom.Depth - .5; z += .5) for (double x = .5; x < s.ShopRoom.Width - 1; x += .5)
            {
                var p = new PlacedFurniture { Id = "shop_plant", X = x, Z = z };
                if (s.PlacementError(true, FurnitureCatalog.Get(p.Id), p, -1) == null) { s.MainShop.Layout.Add(p); return; }
            }
            Assert.Fail("Fixture needs a safe decoration position");
        }
        [Test] public void DesignerActuallyChangesLayoutAfter30MinutesOrRefundsIfNoSafePosition()
        {
            using var s = Make(); Decoration(s); Resolve(s, "shop_window_dressing", 1); var t = s.ShopEventTasks.Single(x => x.Kind == "design");
            var before = JsonUtility.ToJson(s.CreateSave()); Assert.IsTrue(s.StartShopEventTask(t.Id)); Assert.IsTrue(s.IsRenovating);
            Assert.AreEqual(1, s.Ledger.Entries.Count(e => e.Category == "陈列设计")); s.AdvanceClock(29); Assert.IsTrue(s.ShopEventTasks.Any(x => x.Id == t.Id));
            using var loaded = Reload(s); At(loaded, loaded.MainShop.Place.Id); loaded.AdvanceClock(1);
            Assert.IsFalse(loaded.ShopEventTasks.Any(x => x.Id == t.Id));
            Assert.IsTrue(loaded.CreateSave().flyerCampaigns.Any() || loaded.Ledger.Entries.Any(e => e.Category == "设计退款"));
        }
        [Test] public void ImmediateAuditClosesShopUntilSixtyOnsiteMinutesAndQueuesSettlement()
        {
            using var s = Make(); int iq = s.Player.Intelligence; Resolve(s, "shop_inventory_audit", 0); var t = s.ShopEventTasks.Single(x => x.Kind == "audit");
            Assert.IsTrue(t.Started); Assert.IsTrue(s.MainShop.Sim.ForcedClosed); Assert.AreEqual(60, t.Remaining);
            s.AdvanceClock(12); At(s, null); s.AdvanceClock(5); Assert.AreEqual(48, s.ShopEventTasks.Single(x => x.Id == t.Id).Remaining);
            using var loaded = Reload(s); At(loaded, loaded.MainShop.Place.Id); loaded.AdvanceClock(48);
            Assert.AreEqual(iq + 1, loaded.Player.Intelligence); Assert.IsFalse(loaded.MainShop.Sim.ForcedClosed);
            Assert.IsFalse(loaded.Ledger.Entries.Any(e => e.Category == "账目差额"));
            var finished = loaded.CompletedShopEventTasks.Single(x => x.Id == t.Id);
            Assert.IsTrue(finished.AuditReportReady); Assert.AreEqual(1, finished.AuditInsightGain);
            using var settled = Reload(loaded);
            Assert.AreEqual(t.Id, settled.TakeCustomerFeedback()?.AuditTaskId);
        }
        [TestCase(false)] [TestCase(true)]
        public void DeferredAuditWaitsUntilClosingAndSettlesTheSavedOutcome(bool fails)
        {
            using var s = Make();
            s.MainShop.Sim.SetHours(480, 780);
            var cash = s.Ledger.Balance;
            int insight = s.Player.Intelligence;
            Resolve(s, "shop_inventory_audit", 1);
            var task = s.ShopEventTasks.Single(x => x.Kind == "audit");
            Assert.AreEqual(cash, s.Ledger.Balance);
            Assert.AreEqual(s.Clock.Today.TotalDays * 1440L + 780, task.At);
            Assert.IsTrue(task.AuditDeferred);
            Assert.IsFalse(s.MainShop.Sim.ForcedClosed);
            Assert.IsFalse(s.StartShopEventTask(task.Id));

            var save = s.CreateSave();
            save.shopEventTasks.Single(x => x.Id == task.Id).AuditWillFail = fails;
            using var loaded = GameSession.Load(s.City, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save)));
            AtTime(loaded, task.At);
            At(loaded, loaded.MainShop.Place.Id);
            Assert.IsTrue(loaded.StartShopEventTask(task.Id));
            loaded.AdvanceClock(60);
            Assert.IsFalse(loaded.MainShop.Sim.ForcedClosed);
            var finished = loaded.CompletedShopEventTasks.Single(x => x.Id == task.Id);
            Assert.AreEqual(fails ? "未查清" : "已完成", finished.Status);
            Assert.AreEqual(!fails, finished.AuditReportReady);
            Assert.AreEqual(fails ? 0 : 1, finished.AuditInsightGain);
            Assert.AreEqual(insight + (fails ? 0 : 1), loaded.Player.Intelligence);
            Assert.AreEqual(task.Id, loaded.TakeCustomerFeedback()?.AuditTaskId);
        }
        [Test] public void HeatRequiresRealHotWeatherAndExistingAirconDoesNotChargeAgain()
        {
            using var s = Make(); AtTime(s, 0); s.RaiseEvent("shop_summer_heat"); Assert.IsNull(s.PendingEvent);
            long hot = Enumerable.Range(50, 150).Select(day => day * 1440L + 780).First(at => s.CityOutdoorTemperature(at) >= 30);
            AtTime(s, hot); s.MainShop.Layout.Add(new PlacedFurniture { Id = "aircon", X = .5, Z = .1 }); var cash = s.Ledger.Balance;
            Resolve(s, "shop_summer_heat", 0); Assert.AreEqual(cash, s.Ledger.Balance); Assert.IsTrue(s.HasSeasonalAircon(s.MainShop.Place.Id));
        }
        [Test] public void EveningAdvertisingCannotChargeAStoreWithoutEveningHours()
        {
            using var s = Make(); s.MainShop.Sim.SetHours(480, 1080);
            long hot = Enumerable.Range(50, 150).Select(day => day * 1440L + 780).First(at => s.CityOutdoorTemperature(at) >= 30);
            AtTime(s, hot); var cash = s.Ledger.Balance; s.RaiseEvent("shop_summer_heat"); Assert.NotNull(s.PendingEvent);
            var pending = s.PendingEvent;
            Assert.IsNotEmpty(pending.Choices[0].Details);
            Assert.IsFalse(s.ResolveEvent(0));
            Assert.AreSame(pending, s.PendingEvent);
            Assert.IsFalse(s.Flags.Contains("shop-event:aircon:" + s.MainShop.Place.Id));
            Assert.IsFalse(s.IsChoiceEnabled(pending.Choices[2]));
            Assert.IsFalse(s.ResolveEvent(2));
            Assert.AreEqual(cash, s.Ledger.Balance);
            Assert.IsTrue(s.ResolveEvent(3));
        }
    }
}
