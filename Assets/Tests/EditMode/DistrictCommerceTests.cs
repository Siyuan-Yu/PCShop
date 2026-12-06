using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using PCShopSell.Core.Session;
using PCShopSell.Core.Home;
using PCShopSell.Core.Time;

namespace PCShopSell.Tests
{
    public sealed class DistrictCommerceTests
    {
        private static void Set(GameSession s,string field,object value)=>typeof(GameSession).GetField(field,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(s,value);
        private static void Invoke(GameSession s,string name,params object[] args)=>typeof(GameSession).GetMethod(name,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(s,args);
        private static string Product=>ClothingProducts.All.First().Id;
        private static GameSession Make(int chapter)
        {
            var s=DistrictProgressionTests.Make();s.DebugPrepareDistrictPrerequisites(1);s.DebugAddCash(1000000);
            var shop=s.MyShops.First();shop.RetailKind="clothing";shop.Sim.Stock.ForceAddGoods(Product,200);
            Set(s,"_brands",new BrandBusinessState{Brands=new[]{new BrandRecord{Id="b",Name="主线衣坊",Kind="clothing",Position="quality",Influence=chapter==3?100:0,ShopIds=new[]{shop.Place.Id}}}});
            Set(s,"_district",new DistrictProgress{UnlockedTier=chapter-1,Chapter=chapter,CommerceBrandId="b",NodeId=chapter==2?"expo.invitation":"capital.invitation"});return s;
        }
        private static void At(GameSession s,string id)=>typeof(GameSession).GetProperty("CurrentPlace").SetValue(s,s.City.GetPlace(id));
        private static void Time(GameSession s,long minute)=>s.Clock.Restore(new GameDate((int)(minute/1440)),(int)(minute%1440));
        private static void Meet(GameSession s)
        {
            string id=s.CurrentDistrictNode.Id;
            DistrictProgressionTests.Meet(s);
            Assert.True(s.ActDistrictNode(id));
        }
        private static void Deliver(GameSession s,BrandOrder order)
        {
            Assert.True(s.FulfilBrandOrder(order.Id));s.RefreshDistrictNarrative();
            var sent=s.BrandBusiness.Orders.Single(o=>o.Id==order.Id);Time(s,sent.Arrival);Invoke(s,"TickBrandDeliveries",sent.Arrival);s.RefreshDistrictNarrative();
        }
        [Test] public void ExpoMainlineUsesRealRegistrationReceptionDeliveryAndFinalMeeting()
        {
            using(var s=Make(2))
            {
                Meet(s);Assert.AreEqual("expo.prepare",s.CurrentDistrictNode.Id);Assert.False(s.BeginDistrictMeeting("expo.prepare"));
                s.Meet("momo",0);Assert.True(McnSigningTest.Sign(s,"b","momo"));Assert.True(s.RegisterBrandExpo("b",s.MyShops.First().Place.Id,Product,"design"));s.RefreshDistrictNarrative();Assert.AreEqual("expo.reception",s.CurrentDistrictNode.Id);
                var e=s.BrandBusiness.Exhibits.Single();Time(s,e.Day*1440L+540);At(s,"life_expo");
                var host=s.CityPersonState("momo");host.Route=null;host.LocationPlaceId="life_expo";host.ActivityId=null;host.VisitId=null;
                s.Player.Energy=s.Player.MaxEnergy;Assert.True(s.StartQuarterlyExpo(e.Id));
                for(int i=0;i<24;i++){var m=s.CurrentExpoMoment(e.Id);Assert.True(s.ChooseExpoAction(e.Id,Array.IndexOf(m.Scores,m.Scores.Max())));}
                s.RefreshDistrictNarrative();Assert.AreEqual("expo.delivery",s.CurrentDistrictNode.Id);Assert.AreEqual(1,s.DistrictAccessTier);
                Deliver(s,s.BrandBusiness.Orders.Single(o=>o.Source=="expo"));Assert.AreEqual("expo.review",s.CurrentDistrictNode.Id);Assert.AreEqual(1,s.DistrictAccessTier);
                Assert.False(s.ActDistrictNode("expo.review"));Meet(s);Assert.AreEqual(2,s.DistrictAccessTier);Assert.IsNull(s.CurrentDistrictNode);
                Assert.GreaterOrEqual(s.Relation("life_creator"), 20);
                Assert.AreEqual(1, s.CityStory("romance").Stage);
                Assert.IsNull(s.RomanceId);
            }
        }
        private static void ChangeHolding(GameSession s, CityEquityDefinition stock, long shares, bool buy)
        {
            Invoke(s, "MoveShares", s.GovernanceOf(stock.Id),
                buy ? GameSession.PublicShareholderId : GameSession.PlayerShareholderId,
                buy ? GameSession.PlayerShareholderId : GameSession.PublicShareholderId, shares);
        }

        [Test] public void FourCurrentHoldingsAndInPersonReviewUnlockTheGarden()
        {
            using var s = Make(3);
            Meet(s);
            Assert.AreEqual("capital.holdings", s.CurrentDistrictNode.Id);
            var companies = CityInvestments.All.Take(4).ToArray();
            var first = companies[0];
            long beforeThreshold = first.TotalShares * 1999 / 10000;
            ChangeHolding(s, first, beforeThreshold, true);
            Assert.Zero(s.CapitalStakeCount);
            ChangeHolding(s, first, first.TotalShares / 5 - beforeThreshold, true);
            Assert.AreEqual(1, s.CapitalStakeCount);
            foreach (var company in companies.Skip(1))
                ChangeHolding(s, company, company.TotalShares / 5, true);
            Assert.AreEqual(4, s.CapitalStakeCount);
            Assert.AreEqual("capital.review", s.CurrentDistrictNode.Id);
            Assert.True(s.DistrictNodeCompleted("capital.holdings"));
            Assert.AreEqual(2, s.DistrictAccessTier);

            DistrictProgressionTests.Meet(s);
            ChangeHolding(s, first, 1, false);
            StringAssert.Contains("现有 3/4 家，还差 1 家", s.DistrictMeetingBlocker);
            Assert.False(s.ActDistrictNode("capital.review"));
            Assert.AreEqual(2, s.DistrictAccessTier);
            Assert.True(s.ReleaseCapitalReviewAppointment());
            Assert.False(s.BeginDistrictMeeting("capital.review"));
            ChangeHolding(s, first, 1, true);
            Meet(s);
            Assert.AreEqual(3, s.DistrictAccessTier);
            Assert.True(s.SignBrandResource("b", "media", "talent"));
        }

        [Test] public void CapitalAchievementCountsOnlyCityListingsAndUnlocksBeforeReview()
        {
            using var s = DistrictProgressionTests.Make();
            var own = new CompanyRecord { BrandId = "self-owned", ListedDay = 0 };
            var companies = (System.Collections.Generic.List<CompanyRecord>)typeof(GameSession)
                .GetField("_companies", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(s);
            companies.Add(own);
            Assert.Greater(s.ShareholderRatio(s.GovernanceOf(s.CompanyTicker(own)), GameSession.PlayerShareholderId), .20);
            Assert.False(s.IsCapitalStakeCompany(s.CompanyTicker(own)));
            Assert.AreEqual(11, s.CapitalStakeProgress().Length);
            Assert.Zero(s.CapitalStakeCount);
            foreach (var company in CityInvestments.All.Take(3))
                ChangeHolding(s, company, company.TotalShares / 5, true);
            Assert.False(s.HasAchievement("ACH_FOUR_STAKES"));
            var fourth = CityInvestments.All[3];
            ChangeHolding(s, fourth, fourth.TotalShares / 5, true);
            Assert.True(s.HasAchievement("ACH_FOUR_STAKES"));
            Assert.Less(s.DistrictAccessTier, 3);
            ChangeHolding(s, fourth, 1, false);
            Assert.True(s.HasAchievement("ACH_FOUR_STAKES"));
        }

        [Test] public void OtherBrandReceiptsCannotCompleteSelectedBrandAndSelectionLocks()
        {
            using(var s=Make(2))
            {
                Meet(s);Assert.False(s.SelectDistrictCommerceBrand("other"));var b=s.BrandBusiness;
                b.Brands=b.Brands.Concat(new[]{new BrandRecord{Id="other",Name="其他品牌",Kind="models",Influence=100}}).ToArray();
                b.Exhibits=new[]{new BrandExhibit{Id="other:expo:75",BrandId="other",Finished=true}};
                b.Orders=new[]{new BrandOrder{Id="other:expo:75:lead",BrandId="other",Source="expo",Done=true}};Set(s,"_brands",b);
                s.RefreshDistrictNarrative();Assert.AreEqual("expo.prepare",s.CurrentDistrictNode.Id);Assert.AreEqual(1,s.DistrictAccessTier);
            }
        }
        [Test] public void MilestonesAndSelectedBrandSurviveSaveWithoutFreeProgress()
        {
            using(var s=Make(2))
            {
                Meet(s);s.Meet("momo",0);Assert.True(McnSigningTest.Sign(s,"b","momo"));Assert.True(s.RegisterBrandExpo("b",s.MyShops.First().Place.Id,Product,"buyers"));s.RefreshDistrictNarrative();
                using(var loaded=GameSession.Load(s.City,JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave()))))
                {Assert.AreEqual("b",loaded.DistrictStoryState.CommerceBrandId);Assert.AreEqual("expo.reception",loaded.CurrentDistrictNode.Id);loaded.RefreshDistrictNarrative();Assert.AreEqual(1,loaded.DistrictAccessTier);Assert.NotNull(loaded.DistrictCommerceBlocker);}
            }
        }

        [Test] public void HistoricalQualifiedExpoCountsBeforeAcceptanceAndSurvivesLaterWorseResults()
        {
            using(var s=Make(2))
            {
                var b=s.BrandBusiness;b.Brands[0].Influence=20;
                b.Exhibits=new[]{
                    new BrandExhibit{Id="past",BrandId="b",Finished=true,Score=240,Day=10,InfluenceAfter=120},
                    new BrandExhibit{Id="new",BrandId="b",Finished=true,Score=300,Day=100},
                    new BrandExhibit{Id="future",BrandId="b",Day=190}};
                b.Orders=new[]{new BrandOrder{Id="past:lead",BrandId="b",Source="expo",Done=true}};Set(s,"_brands",b);
                // Discovery runs while still on the invitation, without advancing acceptance itself.
                s.RefreshDistrictNarrative();Assert.AreEqual("expo.invitation",s.CurrentDistrictNode.Id);
                Assert.True(s.BrandBusiness.Exhibits.Single(e=>e.Id=="past").MainlineQualified);
                var d=s.DistrictStoryState;d.NodeId="expo.prepare";Set(s,"_district",d);
                s.RefreshDistrictNarrative();Assert.AreEqual("expo.review",s.CurrentDistrictNode.Id);
                Assert.AreEqual(1,s.DistrictAccessTier);StringAssert.Contains("历史最高评分 300",s.DistrictCommerceStatus);
                StringAssert.Contains("历史成绩已达标",s.DistrictCommerceStatus);
                using(var loaded=GameSession.Load(s.City,JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(s.CreateSave()))))
                {Assert.AreEqual("expo.review",loaded.CurrentDistrictNode.Id);Assert.IsNull(loaded.DistrictCommerceBlocker);}
            }
        }
        [Test] public void HighScoreAloneDoesNotInventHistoricalDelivery()
        {
            using(var s=Make(2))
            {
                var b=s.BrandBusiness;b.Brands[0].Influence=120;
                b.Exhibits=new[]{new BrandExhibit{Id="past",BrandId="b",Finished=true,Score=240,Day=10,InfluenceAfter=120}};
                b.Orders=new[]{new BrandOrder{Id="past:lead",BrandId="b",Source="expo",Shipped=true}};Set(s,"_brands",b);
                var d=s.DistrictStoryState;d.NodeId="expo.prepare";Set(s,"_district",d);s.RefreshDistrictNarrative();
                Assert.AreEqual("expo.delivery",s.CurrentDistrictNode.Id);Assert.False(s.BrandBusiness.Exhibits[0].MainlineQualified);
                Assert.NotNull(s.DistrictCommerceBlocker);Assert.AreEqual(1,s.DistrictAccessTier);
            }
        }
        [Test] public void FailedHistoryDoesNotHideNextRegisteredExpo()
        {
            using(var s=Make(2))
            {
                var b=s.BrandBusiness;b.Exhibits=new[]{
                    new BrandExhibit{Id="past",BrandId="b",Finished=true,Score=50,Day=10},
                    new BrandExhibit{Id="next",BrandId="b",Day=100}};Set(s,"_brands",b);
                var d=s.DistrictStoryState;d.NodeId="expo.prepare";Set(s,"_district",d);s.RefreshDistrictNarrative();
                Assert.AreEqual("expo.reception",s.CurrentDistrictNode.Id);
                StringAssert.Contains("历史最高评分 50",s.DistrictCommerceStatus);
                Assert.NotNull(s.DistrictCommerceBlocker);
            }
        }

    }
}
