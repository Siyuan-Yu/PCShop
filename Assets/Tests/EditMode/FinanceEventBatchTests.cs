using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Common;
using PCShopSell.Core.Home;
using PCShopSell.Core.Inventory;
using PCShopSell.Core.Session;
using PCShopSell.Core.Shop;
using PCShopSell.Core.Time;
using PCShopSell.Core.Trade;

namespace PCShopSell.Tests
{
    public sealed class FinanceEventBatchTests
    {
        private static GameSession Make()
        {
            using var f = DistrictProgressionTests.Make();
            var s = new GameSession(f.City, 921, Money.FromYuan(500000), GameTimestamp.From(new GameDate(42), 660), false, true, true);
            s.EventsEnabled = false; s.Tick(0); At(s, s.MainShop.Place.Id);
            s.MainShop.Sim.NotFitted = false; s.MainShop.Sim.ForcedClosed = false; s.MainShop.Sim.PlayerPresent = true; s.MainShop.Sim.Settings.BaseCustomersPerHour = 0; s.MainShop.Sim.SetHours(0, 1440);
            s.Player.Health = s.Player.Hunger = s.Player.Energy = 100; return s;
        }
        private static void At(GameSession s, string id)
        { s.StopTrip(); typeof(GameSession).GetProperty("CurrentPlace").SetValue(s, id == null ? null : s.City.GetPlace(id)); if (id != null) typeof(GameSession).GetProperty("PlayerNodeId").SetValue(s, s.City.GetPlace(id).NodeId); }
        private static GameSession Reload(GameSession s) => GameSession.Load(s.City, JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave())));
        private static void Resolve(GameSession s, string id, int index)
        { s.RaiseEvent(id); Assert.NotNull(s.PendingEvent, id); Assert.IsTrue(s.ResolveEvent(index)); }
        private static void Time(GameSession s, long at)
        { s.Clock.Restore(new GameDate((int)(at / 1440)), (int)(at % 1440)); s.Player.Health = s.Player.Hunger = s.Player.Energy = 100; }
        private static void Stock(GameSession s)
        {
            s.MainShop.Sim.Stock.ForceAdd(PartCatalog.Get("ram0"), 20);
            s.MainShop.Sim.SetShelfCapacity(new System.Collections.Generic.Dictionary<string, double> { { "memory", 100 } });
        }
        private static void Sale(GameSession s, long cents, string person = "zhou")
        {
            var sim = s.MainShop.Sim; sim.CheckoutClock = () => double.NaN; sim.Accepted = PaymentMethods.Cash;
            int id = 100 + sim.TodayCustomers + (int)sim.TodaySales.Yuan;
            sim.RestoreCityCustomers(new CitySavedShopVisits { shopId = s.MainShop.Place.Id, nextCustomerId = id + 1, queue = new[] { id }, customers = new[] {
                new CitySavedCustomer { id = id, personId = person, intent = (int)CustomerIntent.Retail, state = (int)CustomerState.WaitingCheckout, itemId = "ram0", cash = true,
                    arrived = s.Clock.Now.TotalMinutes - 5, ready = s.Clock.Now.TotalMinutes - 2, waiting = s.Clock.Now.TotalMinutes - 1, spendCents = cents, goodsExpiry = -1 } } });
            Assert.GreaterOrEqual(sim.Checkout(id), 0);
        }
        [Test] public void MembershipChargesOnceAndLaterPurchaseRedeemsUsingActualNetPaid()
        {
            using var s = Make();
            Sale(s, 10000);
            Sale(s, 20000);
            Sale(s, 30000, null);
            var start = s.Ledger.Balance;
            s.RaiseEvent("shop_loyalty_card");
            var offer = s.PendingEvent;
            Assert.That(offer.Body, Does.Contain("近 7 天有 1 位顾客"));
            Assert.That(offer.Choices[1].Details, Does.Contain("成交 3 笔，其中能识别 1 位顾客"));
            Assert.IsFalse(s.ResolveEvent(1), "查看规则不会开通会员");
            Assert.AreSame(offer, s.PendingEvent);
            Assert.AreEqual(start, s.Ledger.Balance);
            Assert.IsTrue(s.ResolveEvent(0));
            Assert.IsEmpty(s.EventMembers, "开通前的订单不会补积会员积分");
            Assert.AreEqual(start - Money.FromYuan(600), s.Ledger.Balance); s.RaiseEvent("shop_loyalty_card"); Assert.IsNull(s.PendingEvent);
            Sale(s, 100000);
            Assert.AreEqual(10, s.EventMembers.Single().Points);
            using var loaded = Reload(s);
            var cash = loaded.Ledger.Balance;
            Sale(loaded, 9000);
            Assert.AreEqual(10, loaded.EventMembers.Single().Points, "未满 ¥100 的订单不使用积分");
            Assert.IsEmpty(loaded.RecentMemberRedemptions(loaded.MainShop));
            Sale(loaded, 18000);
            Assert.AreEqual(cash + Money.FromYuan(250), loaded.Ledger.Balance);
            Assert.AreEqual(2, loaded.EventMembers.Single().Points);
            Assert.AreEqual(125000, loaded.EventMembers.Single().NetPaid);
            using var afterRedemption = Reload(loaded);
            var redemption = afterRedemption.RecentMemberRedemptions(afterRedemption.MainShop).Single();
            Assert.AreEqual(2000, redemption.MemberDiscountCents);
            Assert.AreEqual(16000, redemption.PaidCents);
        }
        [Test] public void AnonymousAndAnotherPersonDoNotSpendSomeoneElsesPoints()
        {
            using var s = Make(); Resolve(s, "shop_loyalty_card", 0); Sale(s, 500000); Sale(s, 30000, null); Sale(s, 30000, "jie");
            Assert.AreEqual(50, s.EventMembers.Single(m => m.PersonId == "zhou").Points); Assert.AreEqual(3, s.EventMembers.Single(m => m.PersonId == "jie").Points);
            Assert.AreEqual(2, s.EventMembers.Length);
        }
        [Test] public void UnsupportedSpecialBusinessCannotPayForAnInoperativeMembership()
        {
            using var s = Make(); s.MainShop.RetailKind = "restaurant"; s.PlayerShop.RetailKind = "restaurant"; var cash = s.Ledger.Balance;
            s.RaiseEvent("shop_loyalty_card"); Assert.IsNull(s.PendingEvent); Assert.AreEqual(cash, s.Ledger.Balance);
        }
        [Test] public void CompensationReversesPointsAndMemberPaymentIsNotASecondReward()
        {
            using var s = Make(); Resolve(s, "shop_loyalty_card", 0); Sale(s, 500000); var cash = s.Ledger.Balance;
            Resolve(s, "shop_complaint_online", 1); Assert.AreEqual(cash - Money.FromYuan(10000), s.Ledger.Balance, "按实付双倍赔偿：实付 ¥5,000 → ¥10,000"); Assert.AreEqual(0, s.EventMembers.Single().Points, "被赔偿的这单积分整单回收（50 → 0），赔偿金本身不再抵扣别的积分");
        }
        [Test] public void CouponAppliesOnlyToActualStoreProcurementAndCancellationRefundsNet()
        {
            using var s = Make(); Resolve(s, "money_found_coupon", 0); var cash = s.Ledger.Balance;
            var part = PartCatalog.Get("gpu1"); int count = (int)Math.Ceiling(5000.0 / s.OnlinePrice(Online1788.Shopping, part).Yuan);
            var gross = s.OnlinePrice(Online1788.Shopping, part) * count + Online1788.ShippingFee;
            Assert.IsTrue(s.PlaceOnlineOrder(Online1788.Shopping.Id, new[] { (part, count) }, false));
            Assert.AreEqual(gross - Money.FromYuan(500), Money.FromCents(s.Online.Pending.Single().TotalCents)); Assert.IsTrue(s.EventCoupon.Used);
            using var loaded = Reload(s); Assert.IsTrue(loaded.CancelOnlineProcurementOrder(loaded.Online.Pending.Single().Id));
            Assert.AreEqual(cash, loaded.Ledger.Balance); Assert.IsTrue(loaded.EventCoupon.Used); Assert.IsFalse(loaded.CancelOnlineProcurementOrder(1));
        }
        [TestCase(true)] [TestCase(false)]
        public void CouponDoesNotDiscountPersonalOrBelowThresholdPurchases(bool home)
        {
            using var s = Make(); Resolve(s, "money_found_coupon", 0);
            var part = PartCatalog.Get(home ? "gpu1" : "ram0"); int count = home ? 10 : 1;
            var gross = s.OnlinePrice(Online1788.Shopping, part) * count + Online1788.ShippingFee;
            Assert.IsTrue(s.PlaceOnlineOrder(Online1788.Shopping.Id, new[] { (part, count) }, home));
            Assert.AreEqual(gross.Cents, s.Online.Pending.Single().TotalCents); Assert.IsFalse(s.EventCoupon.Used);
        }
        [Test] public void CouponFullyCoveringACheapFirstLineDoesNotThrow()
        {
            using var s = Make(); Resolve(s, "money_found_coupon", 0);
            var cheap = PartCatalog.Get("ram0"); var gpu = PartCatalog.Get("gpu1");
            Assert.LessOrEqual(s.OnlinePrice(Online1788.Shopping, cheap).Yuan, 500, "夹具前提：第一行商品价不超过券额");
            int count = (int)Math.Ceiling(5000.0 / s.OnlinePrice(Online1788.Shopping, gpu).Yuan);
            Assert.DoesNotThrow(() => Assert.IsTrue(s.PlaceOnlineOrder(Online1788.Shopping.Id, new[] { (cheap, 1), (gpu, count) }, false)));
            Assert.IsTrue(s.EventCoupon.Used);
        }
        [Test] public void CouponExpiresAtFourteenDaysWithoutCreatingCash()
        {
            using var s = Make(); var cash = s.Ledger.Balance; Resolve(s, "money_found_coupon", 0); Assert.AreEqual(cash, s.Ledger.Balance);
            Time(s, s.EventCoupon.Until); Assert.AreEqual(Money.Zero, s.EventProcurementCouponQuote(Money.FromYuan(8000), false));
        }
        [Test] public void UnaffordableOrderDoesNotConsumeCouponOrCreateDelivery()
        {
            using var s = Make(); Resolve(s, "money_found_coupon", 0); s.Ledger.ForceDebit(s.Clock.Today, "test", s.Ledger.Balance - Money.FromYuan(1), "fixture"); var cash = s.Ledger.Balance;
            Assert.IsFalse(s.PlaceOnlineOrder(Online1788.Shopping.Id, new[] { (PartCatalog.Get("gpu1"), 10) }, false));
            Assert.IsFalse(s.EventCoupon.Used); Assert.IsEmpty(s.Online.Pending); Assert.AreEqual(cash, s.Ledger.Balance);
        }
        [Test] public void RumorMakesAnActualPaidOrderWithoutAnyGuaranteedProfit()
        {
            using var s = Make(); var cash = s.Ledger.Balance; var count = s.MainShop.Sim.Stock.CountAll(PartCatalog.Get("gpu1"));
            Resolve(s, "shop_hot_item_rumor", 0); Assert.AreEqual(1, s.Online.Pending.Count); Assert.Less(s.Ledger.Balance.Cents, cash.Cents);
            Assert.AreEqual(count, s.MainShop.Sim.Stock.CountAll(PartCatalog.Get("gpu1")));
        }
        [Test] public void RumorCustomQuantityChargesOnlyOnConfirmationAndShipsToTheEventShop()
        {
            using var s = Make();
            s.RaiseEvent("shop_hot_item_rumor");
            var pending = s.PendingEvent;
            Assert.NotNull(pending);
            var cash = s.Ledger.Balance;
            Assert.IsFalse(s.ResolveEvent(2));
            Assert.IsFalse(s.ResolveEvent(2, GameSession.OnlinePartOrderLimit + 1));
            Assert.AreSame(pending, s.PendingEvent);
            Assert.AreEqual(cash, s.Ledger.Balance);
            Assert.IsEmpty(s.Online.Pending);

            var quote = s.QuoteOnlinePartOrder(PartCatalog.Get("gpu1"), 2, s.MainShop);
            Assert.IsNull(quote.Blocker);
            Assert.IsTrue(s.ResolveEvent(2, 2));
            Assert.IsNull(s.PendingEvent);
            var order = s.Online.Pending.Single();
            Assert.AreEqual(s.MainShop.Place.Id, order.ShopId);
            Assert.AreEqual("gpu1", order.Lines.Single().PartId);
            Assert.AreEqual(2, order.Lines.Single().Count);
            Assert.AreEqual(quote.Total.Cents, order.TotalCents);
            Assert.AreEqual(cash - quote.Total, s.Ledger.Balance);
            Assert.IsFalse(s.ResolveEvent(2, 2));
        }
        [Test]
        public void FlashSaleIsActualProductPricingWithNoInstantIncomeAndExpires()
        {
            using var s = Make(); Stock(s);
            s.PlayerShop.RestoreFixedSalePrice("p:ram0", 500);
            var normal = s.PlayerShop.PriceOf(PartCatalog.Get("ram0")); var cash = s.Ledger.Balance;
            long until = s.Clock.Now.TotalMinutes + GameTimestamp.MinutesPerDay;
            Resolve(s, "shop_flash_sale", 0); Assert.AreEqual(normal.Scale(.9), s.PlayerShop.PriceOf(PartCatalog.Get("ram0")));
            Assert.AreEqual(cash, s.Ledger.Balance);
            Assert.AreEqual(0, s.PlayerShop.PaidPromotionUntil);
            using var loaded = Reload(s);
            Assert.AreEqual(until, loaded.EventFlashSales.Single().Until);
            Time(loaded, until - 1); Assert.AreEqual(normal.Scale(.9), loaded.PlayerShop.PriceOf(PartCatalog.Get("ram0")));
            Time(loaded, until); Assert.AreEqual(normal, loaded.PlayerShop.PriceOf(PartCatalog.Get("ram0")));
        }
        [Test] public void PaidPromotionBoostsOnlyShopStandingForTwentyFourHoursAcrossSave()
        {
            using var s = Make();
            Stock(s);
            s.PlayerShop.Reputation = 25;
            var part = PartCatalog.Get("ram0");
            var price = s.PlayerShop.PriceOf(part);
            var cash = s.Ledger.Balance;
            double awareness = s.PlayerShop.Awareness;
            double reputation = s.PlayerShop.ShopReputation;
            var expires = s.Clock.Now.TotalMinutes + GameTimestamp.MinutesPerDay;
            Resolve(s, "shop_flash_sale", 1);

            Assert.AreEqual(cash - Money.FromYuan(1000), s.Ledger.Balance);
            Assert.AreEqual(price, s.PlayerShop.PriceOf(part));
            Assert.IsEmpty(s.EventFlashSales);
            Assert.AreEqual(awareness, s.PlayerShop.Awareness);
            Assert.AreEqual(reputation, s.PlayerShop.ShopReputation);
            Assert.AreEqual(expires, s.PlayerShop.PaidPromotionUntil);

            using var loaded = Reload(s);
            At(loaded, null);
            Time(loaded, expires - 1);
            Assert.AreEqual(awareness * 1.2, loaded.PlayerShop.EffectiveShopAwareness, 1e-9);
            Assert.AreEqual(reputation * 1.2, loaded.PlayerShop.EffectiveShopReputation, 1e-9);
            Time(loaded, expires);
            Assert.AreEqual(0, loaded.PlayerShop.PaidPromotionUntil);
            Assert.AreEqual(awareness, loaded.PlayerShop.EffectiveShopAwareness, 1e-9);
            Assert.AreEqual(reputation, loaded.PlayerShop.EffectiveShopReputation, 1e-9);
        }
        [Test] public void FollowupRequiresRealPreviousInspectionAndDoesNotSettleTwice()
        {
            using var s = Make(); s.RaiseEvent("shop_inspection_followup"); Assert.IsNull(s.PendingEvent);
            var save = s.CreateSave(); save.inspectionShops = new[] { s.MainShop.Place.Id }; save.inspectionDays = new[] { 45 };
            using var loaded = GameSession.Load(s.City, save); var cash = loaded.Ledger.Balance; var rep = loaded.PlayerShop.ShopReputation;
            loaded.RaiseEvent("shop_inspection_followup");
            var pending = loaded.PendingEvent;
            Assert.NotNull(pending);
            Assert.IsNotEmpty(pending.Choices[0].Details);
            Assert.IsFalse(loaded.ResolveEvent(0));
            Assert.AreSame(pending, loaded.PendingEvent);
            Assert.IsTrue(loaded.ResolveEvent(1));
            Assert.AreEqual(cash, loaded.Ledger.Balance); Assert.AreEqual(rep, loaded.PlayerShop.ShopReputation);
            Assert.AreEqual(45, loaded.CreateSave().inspectionDays.Single());
        }
        [TestCase(false)] [TestCase(true)]
        public void ShopSaleQuotesSurviveSaveAndOnlyLegacySalesUseAQuota(bool legacy)
        {
            using var s = Make(); Stock(s); s.PlayerShop.Markup = .5; s.PlayerShop.Accepted = PaymentMethods.Cash;
            var normal = s.PlayerShop.PriceOf(PartCatalog.Get("ram0"));
            Resolve(s, "shop_flash_sale", 0);
            var save = s.CreateSave();
            if (legacy)
            {
                var sale = save.eventFlashSales.Single();
                sale.UnlimitedSales = false;
                sale.Remaining = 5;
                sale.Until = s.Clock.Now.TotalMinutes + 120;
            }
            using var saleSession = GameSession.Load(s.City, save);
            At(saleSession, saleSession.MainShop.Place.Id);
            var arrive = typeof(ShopSimulation).GetMethod("ArriveReferral", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var args = arrive.GetParameters().Select(p => p.DefaultValue).ToArray();
            args[0] = PartCatalog.Get("ram0");
            args[1] = null;
            args[2] = 10000000L;
            args[3] = false;
            for (int i = 0; i < 12; i++) arrive.Invoke(saleSession.PlayerShop, args);
            saleSession.AdvanceClock(4);
            Assert.GreaterOrEqual(saleSession.PlayerShop.Queue.Count, 6);
            Assert.AreEqual(legacy ? 5 : saleSession.PlayerShop.Queue.Count, saleSession.PlayerShop.Queue.Count(c => c.Spend == normal.Scale(.9)));
            using var loaded = Reload(saleSession); loaded.PlayerShop.CheckoutClock = () => double.NaN; var cash = loaded.Ledger.Balance;
            var queued = loaded.PlayerShop.Queue.ToArray(); var quoted = queued.Aggregate(Money.Zero, (sum, c) => sum + c.Spend);
            foreach (var c in queued) Assert.GreaterOrEqual(loaded.PlayerShop.Checkout(c.Id), 0);
            Assert.AreEqual(cash + quoted, loaded.Ledger.Balance);
            Assert.AreEqual(legacy ? normal : normal.Scale(.9), loaded.PlayerShop.PriceOf(PartCatalog.Get("ram0")));
        }
        [Test]
        public void IntroductionReflectsLiveStockAndPriceWithoutChangingTheDeal()
        {
            using var s = Make();
            s.Meet(Npcs.Li, 30);
            var data = s.CreateSave();
            long now = s.Clock.Now.TotalMinutes;
            var part = PartCatalog.Get("ram0");
            long sticker = s.PlayerShop.PriceOf(part).Yuan;
            var budget = Money.FromCents(sticker * 100 - 1);
            data.eventReferrals = new[] { new GameSession.EventReferral {
                ShopId = s.MainShop.Place.Id, RetailKind = s.MainShop.RetailKind, FriendId = Npcs.Li,
                SourceActivityId = "activity_1", Remaining = 1, Earliest = now + 10, Expires = now + 600,
                Product = new GameSession.EventStock { Id = part.Id, Count = 1 }, BudgetCents = budget.Cents
            } };
            using var store = GameSession.Load(s.City, data);
            At(store, store.MainShop.Place.Id);
            store.PlayerShop.Stock.Clear();
            Assert.IsNull(store.UpcomingFriend("other_shop"));
            Assert.IsNull(store.UpcomingFriend(person: "someone_else"));
            Assert.AreEqual(0, store.UpcomingFriend().OnShelf);
            Stock(store);
            var lead = store.UpcomingFriend(person: Npcs.Li);
            Assert.Greater(lead.OnShelf, 0);
            Assert.True(lead.OverBudget);
            Assert.AreEqual(budget, store.FriendBudgetFor(store.MainShop, part.Id));
            store.ConfirmPartSalePrice(part, sticker - 1);
            Assert.True(store.UpcomingFriend().Ready);
            using var again = Reload(store);
            var restored = again.UpcomingFriend();
            Assert.AreEqual("activity_1", restored.SourceActivityId);
            Assert.AreEqual(budget, restored.Budget);
            Assert.AreEqual(sticker - 1, restored.Price.Yuan);
            Assert.AreEqual(1, again.CreateSave().eventReferrals.Length);
            Time(again, now + 600);
            Assert.IsNull(again.UpcomingFriend());
            Assert.IsNull(again.FriendBudgetFor(again.MainShop, part.Id));
        }

        [TestCase(0, "ram0", true)]
        [TestCase(0, "gpu0", false)]
        [TestCase(180, "ram0", false)]
        public void IntroductionWaitsOnlyForTheMatchingMorningDelivery(int late, string shipment, bool wait)
        {
            using var s = Make();
            s.Meet(Npcs.Li, 10);
            long now = s.Clock.Now.TotalMinutes;
            var data = s.CreateSave();
            data.eventReferrals = new[] { new GameSession.EventReferral {
                ShopId = s.MainShop.Place.Id, RetailKind = s.MainShop.RetailKind, FriendId = Npcs.Li,
                Remaining = 1, Earliest = now - late, Expires = now + 600,
                Product = new GameSession.EventStock { Id = "ram0", Count = 1 }, BudgetCents = 10000000L
            } };
            data.employeeTrips = new[] { new EmployeePurchaseTrip {
                ShopId = s.MainShop.Place.Id, EmployeeId = "courier", EmployeeName = "采购员", Returned = true,
                DepartAt = now - 12, BoughtAt = now - 10, ReturnAt = now - 5, DeliveryAt = now + 30,
                Items = new[] { new PurchaseLine { Kind = PurchaseGoodsKind.Part, PartId = shipment, Count = 1 } }
            } };
            using var store = GameSession.Load(s.City, data);
            At(store, store.MainShop.Place.Id);
            var sim = store.MainShop.Sim;
            sim.NotFitted = sim.ForcedClosed = false;
            sim.PlayerPresent = true;
            sim.Stock.Clear();
            sim.SetHours(0, 1440);
            store.AdvanceClock(12);
            Assert.AreEqual(wait, store.FriendShopLead(store.MainShop) != null);
            Assert.AreEqual(wait, store.UpcomingFriend()?.Pending == true);
            if (!wait) return;
            Stock(store);
            store.AdvanceClock(2);
            Assert.IsNull(store.FriendShopLead(store.MainShop), "有现货后不再等车");
        }

        [TestCase(29, false, false)]
        [TestCase(30, false, true)]
        [TestCase(30, true, false)]
        public void ATrustedFriendCanBringBackOneMissedBuyer(int relation, bool secondVisit, bool retry)
        {
            using var s = Make();
            s.Meet(Npcs.Li, relation);
            var save = s.CreateSave();
            long now = s.Clock.Now.TotalMinutes;
            save.eventReferrals = new[] { new GameSession.EventReferral {
                ShopId = s.MainShop.Place.Id, RetailKind = s.MainShop.RetailKind, FriendId = Npcs.Li,
                Remaining = 1, FriendReturn = secondVisit, Earliest = now, Expires = now + 600,
                Product = new GameSession.EventStock { Id = "ram0", Count = 1 }, BudgetCents = 10000000L
            } };
            using var store = GameSession.Load(s.City, save);
            At(store, store.MainShop.Place.Id);
            var sim = store.MainShop.Sim;
            sim.NotFitted = sim.ForcedClosed = false;
            sim.PlayerPresent = true;
            sim.Stock.Clear();
            sim.SetHours(0, 1440);
            store.AdvanceClock(12);
            var upcoming = store.CreateSave().eventReferrals.Where(v => v.FriendId == Npcs.Li).ToArray();
            Assert.AreEqual(retry ? 1 : 0, upcoming.Length);
            StringAssert.Contains("没找到", store.FriendVisit(Npcs.Li));
            if (!retry) return;
            Assert.True(upcoming[0].FriendReturn);
            Assert.AreEqual((s.Clock.Today.TotalDays + 1L) * 1440 + 540, upcoming[0].Earliest);
            using var again = Reload(store);
            StringAssert.Contains("再来", again.FriendShopLead(again.MainShop));
            Assert.True(again.UpcomingFriend().Returning);
            Assert.IsTrue(string.IsNullOrEmpty(again.UpcomingFriend().SourceActivityId));
            again.FriendShelfStatus(again.MainShop, out bool ready);
            Assert.False(ready);
            Stock(again);
            again.FriendShelfStatus(again.MainShop, out ready);
            Assert.True(ready);
        }

        [Test] public void IgnoringShopPromotionClosesTheOfferWithoutLaunchingACampaign()
        {
            using var s = Make(); Stock(s);
            var cash = s.Ledger.Balance;
            Resolve(s, "shop_flash_sale", 2);
            Assert.IsNull(s.PendingEvent);
            Assert.AreEqual(cash, s.Ledger.Balance);
            Assert.IsEmpty(s.EventFlashSales);
            Assert.IsEmpty(s.CreateSave().flyerCampaigns);
            Assert.AreEqual(0, s.PlayerShop.PaidPromotionUntil);
        }
        [Test] public void SubsidyRequiresThirtyDaysAndSalesThenPaysOnlyAfterThreeDaysOnce()
        {
            using var s = Make(); s.RaiseEvent("money_tax_refund"); Assert.IsNull(s.PendingEvent); Sale(s, 10000);
            Time(s, (s.MainShop.Lease.SignedDay + 30) * 1440L + 660); Resolve(s, "money_tax_refund", 0);
            var task = s.ShopEventTasks.Single(t => t.Kind == "subsidy"); Assert.IsFalse(s.Ledger.Entries.Any(e => e.Category == "经营补贴"));
            using var loaded = Reload(s); Time(loaded, task.At - 1); loaded.AdvanceClock(1);
            Assert.AreEqual(300000, loaded.Ledger.Entries.Single(e => e.Category == "经营补贴").Amount.Cents); loaded.AdvanceClock(1);
            loaded.RaiseEvent("money_tax_refund"); Assert.IsNull(loaded.PendingEvent);
            var donation = loaded.ShopEventTasks.Single(t => t.Kind == "subsidy-donation"); var cash = loaded.Ledger.Balance;
            Assert.IsTrue(loaded.DonateEventSubsidy(donation.Id)); Assert.AreEqual(cash - Money.FromYuan(1500), loaded.Ledger.Balance); Assert.IsFalse(loaded.DonateEventSubsidy(donation.Id));
        }
        [Test] public void ScamTransferActuallyLosesFiveThousand()
        { using var s = Make(); var cash = s.Ledger.Balance; Resolve(s, "money_phone_scam", 2); Assert.AreEqual(cash - Money.FromYuan(5000), s.Ledger.Balance); }
        [Test] public void ChangedBusinessCannotReceiveTheOldSubsidy()
        {
            using var s = Make(); Sale(s, 10000); Time(s, (s.MainShop.Lease.SignedDay + 30) * 1440L + 660); Resolve(s, "money_tax_refund", 0);
            var task = s.ShopEventTasks.Single(t => t.Kind == "subsidy"); s.MainShop.RetailKind = "clothing"; s.PlayerShop.RetailKind = "clothing";
            Time(s, task.At - 1); s.AdvanceClock(1); Assert.IsFalse(s.Ledger.Entries.Any(e => e.Category == "经营补贴"));
        }
        [Test] public void BankAdviceRequiresOpenOnsiteTimeAndGivesOneIntelligenceOnlyOnce()
        {
            using var s = Make(); At(s, GameSession.BankPlaceId); Assert.IsTrue(s.BankDepositMoney(1000)); int iq = s.Player.Intelligence;
            Resolve(s, "money_bank_manager", 0); var t = s.ShopEventTasks.Single(x => x.Kind == "bank"); At(s, s.MainShop.Place.Id); Assert.IsFalse(s.StartBankEventTask(t.Id));
            At(s, GameSession.BankPlaceId); Assert.IsTrue(s.StartBankEventTask(t.Id)); s.AdvanceClock(10); At(s, null); s.AdvanceClock(5);
            Assert.AreEqual(20, s.ShopEventTasks.Single(x => x.Id == t.Id).Remaining); using var loaded = Reload(s); At(loaded, GameSession.BankPlaceId); loaded.AdvanceClock(20);
            Assert.AreEqual(iq + 1, loaded.Player.Intelligence); Assert.AreEqual(Money.FromYuan(1000), loaded.BankDeposit); Assert.IsFalse(loaded.StartBankEventTask(t.Id));
        }
        [Test] public void RiderRequiresKnownPersonAndSchedulesTwentyMinuteRealVisit()
        {
            using var s = Make(); s.RaiseEvent("shop_delivery_boy"); Assert.IsNull(s.PendingEvent); s.Meet("res_rider", 30); int relation = s.Relation("res_rider");
            Resolve(s, "shop_delivery_boy", 1); var a = s.CityActivities.Single(x => x.Active && x.DefinitionId == "social_93");
            Assert.AreEqual(relation, s.Relation("res_rider")); Assert.AreEqual(s.MainShop.Place.Id, a.VenueId);
            Time(s, a.ScheduledStart); At(s, a.VenueId); s.PrepareVenueCompanions(s.CurrentPlace); s.AdvanceClock(3); s.AdvanceClock(21);
            Assert.AreEqual(CityActivityPhase.Completed, a.State, a.EndReason); Assert.GreaterOrEqual(s.Relation("res_rider"), relation + 4);
        }
        [Test] public void ReturnCustomerRequiresARealIdentifiedSaleAndDoesNotPayAtInvitation()
        {
            using var s = Make(); Stock(s); s.RaiseEvent("shop_old_customer_return"); Assert.IsNull(s.PendingEvent); Sale(s, 40000); var cash = s.Ledger.Balance;
            var person = s.CityPersonState("zhou"); person.Route = null; person.ActivityId = null; person.VisitId = null; person.Task = CityPersonTask.Leisure;
            Resolve(s, "shop_old_customer_return", 0); Assert.AreEqual(cash, s.Ledger.Balance); var t = s.ShopEventTasks.Single(x => x.Kind == "return-customer");
            using var loaded = Reload(s); Assert.AreEqual(t.Id, loaded.CityPersonState("zhou").VisitId);
            Time(loaded, t.At - 1); loaded.AdvanceClock(1); Assert.IsTrue(loaded.MainShop.Sim.ActiveCustomers.Any(c => c.PersonId == "zhou"));
        }
    }
}
