using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using PCShopSell.Core.Catalog;
using PCShopSell.Core.Home;
using PCShopSell.Core.Session;
using PCShopSell.Core.Time;
using PCShopSell.Core.World;
using PCShopSell.Core.Common;
using PCShopSell.Game;
using PCShopSell.Game.UI;

namespace PCShopSell.Tests
{
    internal static class ExpoTestFlow
    {
        // Navigation is covered separately against the real scene. These fixtures put the
        // actor at a specific area to isolate the core clock and business rules.
        internal static void AtZone(GameSession s, string id)
        {
            var state = (BrandBusinessState)typeof(GameSession).GetField("_brands",
                BindingFlags.NonPublic | BindingFlags.Instance).GetValue(s);
            var zone = QuarterlyExpoRules.Zone(id);
            state.ExpoX = zone.X;
            state.ExpoZ = zone.Z;
            state.ExpoFloorDay = s.Clock.Today.TotalDays;
        }

        internal static void ReadyRound(GameSession s, string id)
        {
            var entry = s.ActiveBrandExpo;
            Assert.AreEqual(id, entry?.Id);
            Assert.Less(entry.Decision, QuarterlyExpoRules.Rounds);
            AtZone(s, GameSession.ExpoRoundZone(entry));
            if (!s.ExpoMomentIsOpen(entry)) s.WaitForExpoMoment();
            Assert.IsNull(s.ExpoActionBlocker(id));
        }

        internal static void Choose(GameSession s, string id, Func<ExpoMoment, int> choose)
        {
            ReadyRound(s, id);
            Assert.True(s.ChooseExpoAction(id, choose(s.CurrentExpoMoment(id))));
        }

        internal static void AdvanceDayIfDone(GameSession s)
        {
            var entry = s.ActiveBrandExpo;
            if (entry == null || entry.Decision == 0 || entry.Decision % QuarterlyExpoRules.RoundsPerDay != 0) return;
            s.WaitForExpoMoment();
            if (s.BrandExpoExclusive) Assert.True(s.ContinueExpoTomorrow());
        }

        internal static int Best(ExpoMoment m) => Array.IndexOf(m.Scores, m.Scores.Max());
        internal static int Loud(ExpoMoment m) => Array.IndexOf(m.Scores, m.Scores.Min());
    }

    public sealed class QuarterlyExpoTests
    {
        private static GameSession Make()=>GameSession.CreateCityLifePreset(CityLayout.FromData(JsonUtility.FromJson<CityLayoutData>(Resources.Load<TextAsset>("Data/city_layout").text)),"quarter_expo");
        private static BrandRecord Brand(GameSession s)=>((BrandBusinessState)typeof(GameSession).GetField("_brands",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(s)).Brands.Single();
        private static void At(GameSession s,string id)=>typeof(GameSession).GetProperty("CurrentPlace").SetValue(s,s.City.GetPlace(id));
        private static void Day(GameSession s,int day,int minute=540)=>s.Clock.Restore(new GameDate(day),minute);

        private static GameSession Reload(GameSession s)=>GameSession.Load(s.City,JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave())));
        private static string[] Kols(GameSession s,int n)
        {
            if(n>3)Assert.True(s.UpgradeKolBrand("acceptance-expo"));if(n>7)Assert.True(s.UpgradeKolBrand("acceptance-expo"));
            var ids=KolMarket.All.Take(n).Select(k=>k.Id).ToArray();foreach(string id in ids)Assert.True(McnSigningTest.Sign(s,"acceptance-expo",id));return ids;
        }
        private static BrandExhibit Book(GameSession s,int size=0)
        {
            string[] ids=Kols(s,GameSession.ExpoMinKols(size));var products=PartCatalog.All.Take(GameSession.ExpoMinProducts(size)).Select(p=>p.Id).ToArray();
            Assert.True(s.BookQuarterlyExpo("acceptance-expo",s.MainShop.Place.Id,size,products,ids));return s.BrandBusiness.Exhibits.Single();
        }
        private static void PrepareStart(GameSession s,BrandExhibit e)
        {
            Day(s,e.Day);At(s,"life_expo");s.Player.Energy=s.Player.MaxEnergy;s.Player.Health=100;
            ExpoTestFlow.AtZone(s, "reception");
            foreach(string person in e.KolIds)
            {
                var p=s.CityPersonState(person);p.LocationPlaceId="life_expo";p.Route=null;p.ActivityId=null;p.VisitId=null;
            }
        }
        [Test] public void VenueCannotBeLeasedBoughtOrOpenedAsABusinessEvenFromAnInjectedListing()
        {
            using(var s=Make())
            {
                Assert.False(s.City.GetPlace("life_expo").IsTradable);Assert.False(s.CityCommercialProperties.Any(p=>p.Id=="life_expo"));
                var l=s.DebugAddListing("life_expo",68,90,Money.FromYuan(100));Assert.NotNull(s.LeaseBlocker(l,true));
                Assert.NotNull(s.CityPropertyPurchaseBlocker("life_expo",false));Assert.NotNull(s.VentureBlocker("life_expo","stay"));
                using(var loaded=Reload(s))Assert.False(loaded.Listings.Any(x=>x.PlaceId=="life_expo"));
            }
        }
        [Test] public void QuarterlyScheduleSpansFourDaysAndAdvancesByNinetyDays()
        {
            using(var s=Make())
            {
                Assert.AreEqual(75,s.NextBrandExpoDay);Day(s,75);Assert.True(s.CityExpoOpen(false));
                Day(s,78);Assert.True(s.CityExpoOpen(false));Day(s,79);Assert.False(s.CityExpoOpen(false));Assert.AreEqual(165,s.NextBrandExpoDay);
                Day(s,165);Assert.True(s.CityExpoOpen(false));
            }
        }
        [Test] public void BookingUsesOneHundredOfEachProductAndOnlySignedKolsAndIsAtomic()
        {
            using(var s=Make())
            {
                string p=PartCatalog.All.First().Id;long cash=s.Ledger.Balance.Cents;int stock=s.MainShop.Sim.Stock.Count(PartCatalog.Get(p));
                Assert.False(s.BookQuarterlyExpo("acceptance-expo",s.MainShop.Place.Id,0,new[]{p},new[]{"momo"}));
                Assert.AreEqual(cash,s.Ledger.Balance.Cents);Assert.AreEqual(stock,s.MainShop.Sim.Stock.Count(PartCatalog.Get(p)));
                var ids=Kols(s,1);cash=s.Ledger.Balance.Cents;
                Assert.False(s.BookQuarterlyExpo("acceptance-expo",s.MainShop.Place.Id,0,new[]{p,p},ids));
                Assert.True(s.BookQuarterlyExpo("acceptance-expo",s.MainShop.Place.Id,0,new[]{p},ids));
                Assert.AreEqual(cash-2_500_000,s.Ledger.Balance.Cents);Assert.AreEqual(stock-100,s.MainShop.Sim.Stock.Count(PartCatalog.Get(p)));
                cash=s.Ledger.Balance.Cents;Assert.False(s.BookQuarterlyExpo("acceptance-expo",s.MainShop.Place.Id,0,new[]{p},ids));Assert.AreEqual(cash,s.Ledger.Balance.Cents);
                var snapshot=s.BrandBusiness;snapshot.Exhibits[0].Products[0].Sold=99;snapshot.Exhibits[0].KolIds[0]="bad";
                Assert.Zero(s.BrandBusiness.Exhibits[0].Products[0].Sold);Assert.AreEqual("momo",s.BrandBusiness.Exhibits[0].KolIds[0]);
            }
        }
        [TestCase(1,4,5,100_000)] [TestCase(2,6,8,300_000)]
        public void LargerBoothsRequireMoreProductsSignedTalentAndAnActualPosterCommission(int size,int products,int kols,int fee)
        {
            using(var s=Make())
            {
                Assert.AreEqual(products,GameSession.ExpoMinProducts(size));Assert.AreEqual(kols,GameSession.ExpoMinKols(size));
                var e=Book(s,size);Assert.False(s.CommissionExpoPoster(e.Id,"life_ming"));
                Assert.AreEqual(Money.FromYuan(fee), s.GetExpoFinance(e.Id).BoothPaid);
                CollectionAssert.AreEqual(e.KolIds.Select(s.ExpoKolDayQuote), e.KolDayQuotes);
                Assert.IsTrue(e.KolDayQuotes.All(quote => quote <= QuarterlyExpoRules.KolDayFeeCap));
                long cash=s.Ledger.Balance.Cents;Assert.True(s.CommissionExpoPoster(e.Id,"life_designer"));
                Assert.AreEqual(cash-GameSession.ExpoPosterFee(size)*100,s.Ledger.Balance.Cents);Assert.False(s.CommissionExpoPoster(e.Id,"life_designer"));
                e=s.BrandBusiness.Exhibits.Single();Assert.AreEqual(s.Clock.Now.TotalMinutes+1440,e.PosterReadyAt);
                PrepareStart(s,e);Assert.IsNull(s.ExpoStartBlocker(e.Id));Assert.True(s.StartQuarterlyExpo(e.Id));
            }
        }
        [Test]
        public void BookingConfirmationChargesThePosterWithTheBoothAndPreservesStockOnFailure()
        {
            using var s = Make();
            const int medium = 1;
            const string designer = "life_designer";
            var kols = Kols(s, GameSession.ExpoMinKols(medium));
            var products = PartCatalog.All.Take(GameSession.ExpoMinProducts(medium)).ToArray();
            var shop = s.MainShop;
            var stock = products.Select(shop.Sim.Stock.Count).ToArray();
            var boothFee = Money.FromYuan(GameSession.ExpoBoothFee(medium));
            var posterFee = Money.FromYuan(GameSession.ExpoPosterFee(medium));
            s.Ledger.ForceDebit(s.Clock.Today, "QA", s.Ledger.Balance - boothFee);
            Assert.False(s.BookQuarterlyExpoWithPoster("acceptance-expo", shop.Place.Id, medium,
                products.Select(p => p.Id).ToArray(), kols, designer));
            Assert.AreEqual(boothFee, s.Ledger.Balance);
            CollectionAssert.AreEqual(stock, products.Select(shop.Sim.Stock.Count));
            Assert.IsEmpty(s.BrandBusiness.Exhibits);

            s.DebugAddCash(posterFee.Yuan);
            Assert.True(s.BookQuarterlyExpoWithPoster("acceptance-expo", shop.Place.Id, medium,
                products.Select(p => p.Id).ToArray(), kols, designer));
            var result = s.BrandBusiness.Exhibits.Single();
            Assert.AreEqual(designer, result.DesignerId);
            Assert.AreEqual(s.Clock.Now.TotalMinutes + 1440, result.PosterReadyAt);
            Assert.AreEqual(Money.Zero, s.Ledger.Balance);
            CollectionAssert.AreEqual(stock.Select(count => count - QuarterlyExpoRules.ReservePerProduct),
                products.Select(shop.Sim.Stock.Count));
        }

        [Test] public void ContactOrFriendshipCannotSubstituteForAContractAndExpiryMustCoverClosing()
        {
            using(var s=Make())
            {
                var ids=Kols(s,1);var c=s.KolStreaming.Contracts.Single();Assert.True(s.EndKolLive(c.Id));
                Assert.False(s.ExpoAvailableKols("acceptance-expo",75).Contains(ids[0]));
                Day(s,150);Assert.True(McnSigningTest.Sign(s,"acceptance-expo","momo"));
                Assert.False(s.ExpoAvailableKols("acceptance-expo",250).Contains("momo"));
            }
        }
        [Test] public void PosterContactAndDeadlineAndProductCapacityAreValidatedBeforePayment()
        {
            using(var s=Make())
            {
                var e=Book(s,1);Day(s,e.Day-1,600);long cash=s.Ledger.Balance.Cents;
                Assert.False(s.CommissionExpoPoster(e.Id,"life_designer"));Assert.AreEqual(cash,s.Ledger.Balance.Cents);
                PrepareStart(s,e);Assert.NotNull(s.ExpoStartBlocker(e.Id));
            }
        }
        [Test] public void InvalidatedContractRequiresReplacementAndActiveExhibitLocksTermination()
        {
            using(var s=Make())
            {
                var e=Book(s);string old=e.KolIds.Single();Assert.True(s.EndKolLive(s.KolStreaming.Contracts.Single().Id));
                Assert.True(McnSigningTest.Sign(s,e.BrandId,"ake"));Assert.True(s.ReplaceExpoKol(e.Id,old,"ake"));
                e=s.BrandBusiness.Exhibits.Single();PrepareStart(s,e);Assert.True(s.StartQuarterlyExpo(e.Id));
                Assert.False(s.EndKolLive(s.KolStreaming.Contracts.Last().Id));Assert.False(s.ReplaceExpoKol(e.Id,"ake","qiao"));
                Assert.False(s.BeginCityTravel(s.Home.Id));Assert.False(s.Enter(s.Home));s.Leave();Assert.AreEqual("life_expo",s.CurrentPlace.Id);
                long time=s.Clock.Now.TotalMinutes;s.AdvanceClock(180);Assert.AreEqual(time,s.Clock.Now.TotalMinutes);
                Assert.False(s.StartPlayerWork());Assert.False(s.ActBrandExpo(e.Id,"buyers"));
            }
        }
        [Test] public void FullFourDaysNeedTwelveChoicesPayFourAttendanceDaysAndReturnActualUnsoldStock()
        {
            using(var s=Make())
            {
                // An unfitted source shop isolates reserved goods from ordinary store sales.
                s.MainShop.Layout.Clear();typeof(GameSession).GetMethod("ApplyUpgrades",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(s,null);
                var e=Book(s);PrepareStart(s,e);Assert.True(s.StartQuarterlyExpo(e.Id));Assert.False(s.StartQuarterlyExpo(e.Id));
                for (int i = 0; i < QuarterlyExpoRules.Rounds; i++)
                {
                    ExpoTestFlow.Choose(s, e.Id, ExpoTestFlow.Best);
                    Assert.AreEqual(i + 1, s.BrandBusiness.Exhibits.Single().Decision);
                    ExpoTestFlow.AdvanceDayIfDone(s);
                }
                e=s.BrandBusiness.Exhibits.Single();Assert.True(e.Finished&&e.StockReturned);Assert.False(s.BrandExpoExclusive);
                Assert.AreEqual(78,s.Clock.Today.TotalDays);Assert.AreEqual(1020,s.Clock.MinuteOfDay);Assert.AreEqual(4,e.AttendanceDays);
                Assert.AreEqual(QuarterlyExpoRules.MaxScore, e.Score);
                Assert.AreEqual(QuarterlyExpoRules.Rounds, e.Journal.Count(line => line.StartsWith("第")));
                Assert.True(e.TierRecorded && e.HypeApplied);
                Assert.Greater(e.RevenueCents,0);Assert.Greater(Brand(s).Influence,320);
                Assert.AreEqual(e.KolDayQuotes.Sum() * 4 * 100, e.ExpoWagesCents);
                Assert.AreEqual(4, s.Ledger.Entries.Count(x => x.Category == "展会KOL站台"));
                Assert.AreEqual(150-e.Products.Single().Sold,s.MainShop.Sim.Stock.Count(PartCatalog.Get(e.ProductId)));
                Assert.AreEqual(e.RevenueCents,s.Ledger.Entries.Where(x=>x.Category=="展会零售").Sum(x=>x.Amount.Cents));
                Assert.AreEqual(1,s.BrandBusiness.Orders.Length);long cash=s.Ledger.Balance.Cents;Assert.False(s.ChooseExpoAction(e.Id,0));Assert.AreEqual(cash,s.Ledger.Balance.Cents);
                Assert.GreaterOrEqual(s.Player.Health,30);Assert.GreaterOrEqual(s.Player.Energy,1);
            }
        }
        [Test] public void SaveDuringTheShowKeepsCurrentDecisionMoneyStockWagesAndDoesNotReplay()
        {
            using(var s=Make())
            {
                var e=Book(s);PrepareStart(s,e);Assert.True(s.StartQuarterlyExpo(e.Id));
                for(int i=0;i<7;i++)
                {
                    ExpoTestFlow.Choose(s, e.Id, _ => 0);
                    ExpoTestFlow.AdvanceDayIfDone(s);
                }
                e=s.BrandBusiness.Exhibits.Single();long cash=s.Ledger.Balance.Cents;
                using(var loaded=Reload(s))
                {
                    Assert.True(loaded.BrandExpoExclusive);Assert.AreEqual(7,loaded.ActiveBrandExpo.Decision);Assert.AreEqual(cash,loaded.Ledger.Balance.Cents);
                    Assert.AreEqual(e.ExpoWagesCents,loaded.ActiveBrandExpo.ExpoWagesCents);Assert.AreEqual(e.RevenueCents,loaded.ActiveBrandExpo.RevenueCents);
                    ExpoTestFlow.Choose(loaded, e.Id, _ => 1);
                    Assert.AreEqual(8,loaded.ActiveBrandExpo.Decision);
                }
            }
        }
        [Test] public void PoorDecisionsProduceLessTrustAndNoGuaranteedProcurementOrder()
        {
            using(var s=Make())
            {
                var e=Book(s);PrepareStart(s,e);Assert.True(s.StartQuarterlyExpo(e.Id));
                for (int i = 0; i < QuarterlyExpoRules.Rounds; i++)
                {
                    ExpoTestFlow.Choose(s, e.Id, ExpoTestFlow.Loud);
                    ExpoTestFlow.AdvanceDayIfDone(s);
                }
                e=s.BrandBusiness.Exhibits.Single();Assert.True(e.Finished);Assert.Less(e.Trust,30);Assert.IsEmpty(s.BrandBusiness.Orders);Assert.LessOrEqual(e.Products.Single().Sold,100);
            }
        }
        [Test]
        public void OutOfAreaBlocksManualChoiceAndAutoplayWaitsUntilDeadlineWithoutPresenceBonus()
        {
            using var s = Make();
            var e = Book(s);
            PrepareStart(s, e);
            Assert.True(s.StartQuarterlyExpo(e.Id));
            ExpoTestFlow.Choose(s, e.Id, ExpoTestFlow.Best);
            int startingScore = s.ActiveBrandExpo.Score;
            ExpoTestFlow.AtZone(s, "rest");
            s.WaitForExpoMoment();
            Assert.AreEqual(QuarterlyExpoRules.StageTime, s.Clock.MinuteOfDay);
            Assert.NotNull(s.ExpoActionBlocker(e.Id));
            Assert.False(s.ChooseExpoAction(e.Id, 0));

            // Preserve an unplayed stage to compare the manual timeout with steady autoplay.
            using var automatic = Reload(s);
            automatic.SetExpoApproach(ExpoApproach.Steady);
            Assert.AreEqual(1, automatic.ActiveBrandExpo.Decision);
            automatic.WaitForExpoMoment();
            Assert.AreEqual(QuarterlyExpoRules.StageTime + QuarterlyExpoRules.ResponseMinutes, automatic.Clock.MinuteOfDay);
            Assert.AreEqual(2, automatic.ActiveBrandExpo.Decision);
            Assert.AreEqual(startingScore + QuarterlyExpoRules.MomentScoreMaximum - QuarterlyExpoRules.OnsiteScore,
                automatic.ActiveBrandExpo.Score);
            Assert.AreEqual(1, s.ActiveBrandExpo.Decision);
            int heat = s.ActiveBrandExpo.Heat;
            int trust = s.ActiveBrandExpo.Trust;
            s.Player.Energy = 80;
            double energy = s.Player.Energy;
            for (int n = 0; n <= QuarterlyExpoRules.ResponseMinutes * 10; n++)
            {
                var p = s.ExpoFloorPosition;
                s.StepExpoFloor(p.X, p.Z, .1);
            }
            Assert.AreEqual(2, s.ActiveBrandExpo.Decision);
            Assert.AreEqual(startingScore - QuarterlyExpoRules.StageMiss, s.ActiveBrandExpo.Score);
            Assert.AreEqual(heat, s.ActiveBrandExpo.Heat);
            Assert.AreEqual(trust, s.ActiveBrandExpo.Trust);
            Assert.Greater(s.Player.Energy, energy);
        }

        [Test]
        public void SteadyAutoplayCanFinishAllFourDaysWithoutMovingToDecisionAreas()
        {
            using var s = Make();
            var e = Book(s);
            PrepareStart(s, e);
            Assert.True(s.StartQuarterlyExpo(e.Id));
            s.SetExpoApproach(ExpoApproach.Steady);
            for (int round = 0; round < QuarterlyExpoRules.Rounds; round++)
            {
                Assert.AreEqual(round, s.ActiveBrandExpo.Decision);
                s.WaitForExpoMoment();
                Assert.AreEqual(round, s.ActiveBrandExpo.Decision);
                s.WaitForExpoMoment();
                Assert.AreEqual(round + 1, s.ActiveBrandExpo.Decision);
                ExpoTestFlow.AdvanceDayIfDone(s);
            }
            var result = s.BrandBusiness.Exhibits.Single();
            Assert.True(result.Finished);
            Assert.AreEqual(QuarterlyExpoRules.Days, result.AttendanceDays);
            Assert.AreEqual(QuarterlyExpoRules.Rounds * (QuarterlyExpoRules.MomentScoreMaximum - QuarterlyExpoRules.OnsiteScore),
                result.Score);
            Assert.AreEqual(ExpoRating.Hit, result.Tier);
            Assert.AreEqual(3, result.FameGain);
        }

        [Test]
        public void VolumeAutoplayBuildsHeatThenProtectsTrustAndScore()
        {
            var moment = ExpoMoments.WalkableAt(75, 0);
            int loud = ExpoTestFlow.Loud(moment);
            int best = ExpoTestFlow.Best(moment);
            Assert.AreEqual(loud, QuarterlyExpoRules.AutoChoice(moment, ExpoApproach.Volume, 0, 50));
            Assert.AreEqual(best, QuarterlyExpoRules.AutoChoice(moment, ExpoApproach.Volume, 0, 49));
            Assert.AreEqual(best, QuarterlyExpoRules.AutoChoice(moment, ExpoApproach.Volume, 65, 80));
        }

        [Test]
        public void AVolumeChoiceTradesTrustAndScoreForImmediateSales()
        {
            using var steady = Make();
            var e = Book(steady);
            PrepareStart(steady, e);
            Assert.True(steady.StartQuarterlyExpo(e.Id));
            ExpoTestFlow.ReadyRound(steady, e.Id);
            using var volume = Reload(steady);
            ExpoTestFlow.Choose(steady, e.Id, ExpoTestFlow.Best);
            ExpoTestFlow.Choose(volume, e.Id, ExpoTestFlow.Loud);
            Assert.Greater(volume.ActiveBrandExpo.Products.Single().Sold, steady.ActiveBrandExpo.Products.Single().Sold);
            Assert.Less(volume.ActiveBrandExpo.Trust, steady.ActiveBrandExpo.Trust);
            Assert.Less(volume.ActiveBrandExpo.Score, steady.ActiveBrandExpo.Score);
        }

        [Test]
        public void AssignedEndorserIncreasesSalesAndHeatForThePromotedProduct()
        {
            using var s = Make();
            var e = Book(s);
            PrepareStart(s, e);
            Assert.True(s.StartQuarterlyExpo(e.Id));
            ExpoTestFlow.ReadyRound(s, e.Id);
            var zone = GameSession.ExpoRoundZone(s.ActiveBrandExpo);
            var person = e.KolIds.Single();
            Assert.True(s.ExpoPersonArrived(person));
            using var baseline = Reload(s);
            Assert.True(s.DispatchExpoKol(e.Id, person, zone, e.ProductId));
            Assert.False(s.DispatchExpoKol(e.Id, person, "stage", e.ProductId));
            Assert.AreEqual(zone, s.ExpoKolZone(s.ActiveBrandExpo, person));
            ExpoTestFlow.Choose(s, e.Id, ExpoTestFlow.Best);
            ExpoTestFlow.Choose(baseline, e.Id, ExpoTestFlow.Best);
            Assert.Greater(s.ActiveBrandExpo.Heat, baseline.ActiveBrandExpo.Heat);
            Assert.Greater(s.ActiveBrandExpo.Products.Single().Sold, baseline.ActiveBrandExpo.Products.Single().Sold);
        }

        [Test]
        public void AnAlreadyActiveLegacySaveCanStillCompleteItsOriginalRounds()
        {
            using var s = Make();
            var e = Book(s);
            PrepareStart(s, e);
            Assert.True(s.StartQuarterlyExpo(e.Id));
            var save = s.CreateSave();
            save.brandBusiness.Exhibits.Single().FlowVersion = 0;
            using var legacy = GameSession.Load(s.City, save);
            Assert.AreEqual(24, GameSession.ExpoRoundCount(legacy.ActiveBrandExpo));
            for (int n = 0; n < 24; n++)
            {
                var moment = legacy.CurrentExpoMoment(e.Id);
                Assert.True(legacy.ChooseExpoAction(e.Id, ExpoTestFlow.Best(moment)));
            }
            var result = legacy.BrandBusiness.Exhibits.Single();
            Assert.True(result.Finished);
            Assert.False(result.TierRecorded);
            Assert.AreEqual(4, result.AttendanceDays);
            Assert.AreEqual(1, legacy.BrandBusiness.Orders.Length);
        }

        [Test]
        public void ProductPublicityUsesRealGoodsPricesSurvivesReloadAndNeverStacksRepeatExposure()
        {
            using var s = Make();
            var brand = Brand(s);
            var apply = typeof(GameSession).GetMethod("ApplyExpoImpact", BindingFlags.NonPublic | BindingFlags.Instance);
            var model = ModelProducts.All.First();
            var goods = Gifts.Get(model.Id);
            var unpromoted = ModelProducts.All.First(p => p.Id != model.Id).Id;
            var retailer = s.City.GetPlace("model_market");
            var firstDay = s.Clock.Today.TotalDays;

            BrandExhibit Exhibit(string suffix, int day) => new BrandExhibit
            {
                Id = "qa-expo:" + suffix, Day = day - 3, ShopId = s.MainShop.Place.Id,
                Score = QuarterlyExpoRules.MaxScore, Trust = 100,
                Products = new[]
                {
                    new ExpoProduct { ProductId = model.Id, Sold = 100, Showcases = 4, EventPoints = 8 },
                    new ExpoProduct { ProductId = unpromoted, Sold = 0 }
                }
            };

            var e = Exhibit("first", firstDay);
            var first = e.Products[0];
            apply.Invoke(s, new object[] { e, brand });
            Assert.Greater(first.PerformanceScore, e.Products[1].PerformanceScore);
            Assert.Zero(e.Products[1].RetailLift);
            Assert.Greater(first.RetailLift, first.WholesaleLift);
            Assert.That(first.LiftStarts - firstDay, Is.InRange(1, 3));
            Assert.Zero(s.ExpoProductIntent(model.Id));
            apply.Invoke(s, new object[] { e, brand });
            Assert.AreEqual(1, s.BrandBusiness.ExpoPrices.Length);

            var without = s.CreateSave();
            without.brandBusiness.ExpoPrices = Array.Empty<ExpoPriceLift>();
            using var baseline = GameSession.Load(s.City, without);
            Day(s, first.LiftStarts);
            Day(baseline, first.LiftStarts);
            var actualRetail = s.MainShop.Sim.GoodsReferencePrice(model.Id);
            var actualWholesale = s.CityRetailWholesalePrice(retailer, goods);
            Assert.Greater(actualRetail, baseline.MainShop.Sim.GoodsReferencePrice(model.Id));
            Assert.Greater(actualWholesale.Cents, baseline.CityRetailWholesalePrice(retailer, goods).Cents);
            long comparablePrice = (long)Math.Ceiling(actualRetail);
            Assert.Greater(s.MainShop.Sim.GoodsPurchaseIntentAtPrice(model.Id, comparablePrice),
                baseline.MainShop.Sim.GoodsPurchaseIntentAtPrice(model.Id, comparablePrice));
            using (var restored = Reload(s))
            {
                Assert.AreEqual(actualRetail, restored.MainShop.Sim.GoodsReferencePrice(model.Id), .001);
                Assert.AreEqual(actualWholesale, restored.CityRetailWholesalePrice(retailer, goods));
            }

            int secondDay = first.LiftStarts + 2;
            Day(s, secondDay);
            var repeat = Exhibit("repeat", secondDay);
            apply.Invoke(s, new object[] { repeat, brand });
            var second = repeat.Products[0];
            Assert.AreEqual(first.RetailLift * QuarterlyExpoRules.RepeatFactor, second.RetailLift, .0001);
            int overlap = second.LiftStarts;
            var active = s.BrandBusiness.ExpoPrices.Select(p => p.Retail * p.Remaining(overlap)).ToArray();
            Assert.AreEqual(1 + active.Max(), s.ExpoGoodsRetailFactor(model.Id, overlap), .0001);
            int expired = second.LiftStarts + second.LiftDuration;
            Assert.AreEqual(1, s.ExpoGoodsRetailFactor(model.Id, expired), .0001);
        }

        [Test] public void MissingTheOpeningReturnsStockOnceButDoesNotRefundTheBooth()
        {
            using(var s=Make())
            {
                var e=Book(s);long cash=s.Ledger.Balance.Cents;Day(s,e.Day+1);
                var tick=typeof(GameSession).GetMethod("SettleQuarterlyExpoAbsence",BindingFlags.NonPublic|BindingFlags.Instance);
                tick.Invoke(s,new object[]{e.Day+1});tick.Invoke(s,new object[]{e.Day+1});
                Assert.True(s.BrandBusiness.Exhibits.Single().Missed);Assert.AreEqual(150,s.MainShop.Sim.Stock.Count(PartCatalog.Get(e.ProductId)));Assert.AreEqual(cash,s.Ledger.Balance.Cents);
            }
        }
        [Test] public void FloorHudShowsThreeChoicesWhenPresentAndLeavesTheClockUnheld()
        {
            using(var s=Make())
            {
                var e=Book(s);PrepareStart(s,e);Assert.True(s.StartQuarterlyExpo(e.Id));
                ExpoTestFlow.ReadyRound(s, e.Id);
                var previous=UnityEngine.EventSystems.EventSystem.current;var root=new GameObject("QuarterExpoUiTest");root.SetActive(false);var ctrl=root.AddComponent<GameController>();
                typeof(GameController).GetProperty("Session").SetValue(ctrl,s);typeof(GameController).GetProperty("City").SetValue(ctrl,s.City);var ui=new GameUi(ctrl);
                try
                {
                    ui.OpenQuarterlyExpo(e.Id);Assert.False(s.Time.IsHeld);
                    var buttons=ui.Canvases.SelectMany(c=>c.GetComponentsInChildren<Button>()).Where(b=>b.name.StartsWith("ExpoChoice_")).ToArray();Assert.AreEqual(3,buttons.Length);
                    buttons[0].onClick.Invoke();Assert.AreEqual(1,s.ActiveBrandExpo.Decision);Assert.False(s.Time.IsHeld);
                    var windows=(System.Collections.Generic.List<Window>)typeof(GameUi).GetField("_windows",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(ui);Assert.False(windows.Single().Closable);
                }
                finally{ui.CloseAllWindows();foreach(var canvas in ui.Canvases)UnityEngine.Object.DestroyImmediate(canvas.gameObject);UnityEngine.Object.DestroyImmediate(root);if(previous==null&&UnityEngine.EventSystems.EventSystem.current!=null)UnityEngine.Object.DestroyImmediate(UnityEngine.EventSystems.EventSystem.current.gameObject);}
            }
        }
    }
}
