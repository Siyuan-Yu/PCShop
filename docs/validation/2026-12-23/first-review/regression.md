# 本轮回归未通过条目

以下为 Unity EditMode 的原始断言。涉及同一问题的不同参数各占一项。用例预期可能已经过时，应先复现再判断玩家影响。

[回到试玩报告](README.md)

## BankTests.BankLoan_AvailableAtNightOnWeekends

~~~text
Expected: True
  But was:  False
at PCShopSell.Tests.BankTests.GoToBank (PCShopSell.Core.Session.GameSession s) [0x00023] in Assets\Tests\EditMode\BankTests.cs:38

at PCShopSell.Tests.BankTests.BankLoan_AvailableAtNightOnWeekends () [0x0001d] in Assets\Tests\EditMode\BankTests.cs:294
~~~

## BankTests.ReminderWithoutPhoneRoutesToBankAndShowsTodaysPayoffOnArrival

~~~text
Expected: True
  But was:  False
at PCShopSell.Tests.BankTests.ReminderWithoutPhoneRoutesToBankAndShowsTodaysPayoffOnArrival () [0x001c5] in Assets\Tests\EditMode\BankTests.cs:254
~~~

## CityActivityTests.AllAuthoredWorkersRespectClosedVenuesOnInitializationAndDailyTicks

~~~text
market-owner:stall_cpu working in closed stall_cpu at 第1年1月6日 10:00
  Expected: True
  But was:  False
at PCShopSell.Tests.CityActivityTests+<>c__DisplayClass2_0.<AllAuthoredWorkersRespectClosedVenuesOnInitializationAndDailyTicks>g__Check|0 () [0x00116] in Assets\Tests\EditMode\CityActivityTests.cs:95

at PCShopSell.Tests.CityActivityTests.AllAuthoredWorkersRespectClosedVenuesOnInitializationAndDailyTicks () [0x00016] in Assets\Tests\EditMode\CityActivityTests.cs:98
~~~

## CityClothingTests.ClothingCatalogHasDistinctAffordableWarmAndLuxuryCoolChoices

~~~text
Expected: 280
  But was:  266
at PCShopSell.Tests.CityClothingTests.ClothingCatalogHasDistinctAffordableWarmAndLuxuryCoolChoices () [0x00066] in Assets\Tests\EditMode\CityClothingTests.cs:19
~~~

## CityRetailTests.CompetitionExpiresAndDoesNotDirectlyModifyCash

~~~text
Expected: less than 1.0d
  But was:  1.0d
at PCShopSell.Tests.CityRetailTests.CompetitionExpiresAndDoesNotDirectlyModifyCash () [0x0008b] in Assets\Tests\EditMode\CityRetailTests.cs:142
~~~

## CityRetailTests.ModelsUseTheRealGoodsStockAndDistinctSeriesShelves

~~~text
Expected: 12
  But was:  16
at PCShopSell.Tests.CityRetailTests.ModelsUseTheRealGoodsStockAndDistinctSeriesShelves () [0x0007c] in Assets\Tests\EditMode\CityRetailTests.cs:128
~~~

## EnergyPayrollTests.FatigueInterruptsRealWorkTravelAndAnActiveExclusiveActivityOnlyOnce

~~~text
Expected: not null
  But was:  null
at PCShopSell.Tests.EnergyPayrollTests.FatigueInterruptsRealWorkTravelAndAnActiveExclusiveActivityOnlyOnce () [0x0006d] in Assets\Tests\EditMode\EnergyPayrollTests.cs:144
~~~

## FigureMotionTests.ClothesFollowTorso_AndRecolorBothLegSegments

~~~text
Expected: not null
  But was:  null
at PCShopSell.Tests.FigureMotionTests.ClothesFollowTorso_AndRecolorBothLegSegments () [0x00018] in Assets\Tests\EditMode\FigureMotionTests.cs:117
~~~

## FigureMotionTests.PausingFreezesPose_AndResumingContinuesMovement

~~~text
Expected: greater than 2.0f
  But was:  0.0f
at PCShopSell.Tests.FigureMotionTests.PausingFreezesPose_AndResumingContinuesMovement () [0x00060] in Assets\Tests\EditMode\FigureMotionTests.cs:77
~~~

## FigureMotionTests.Walking_AlternatesFeetAndArms_AndKeepsSupportFootOnFloor

~~~text
left shoe must not penetrate the floor
  Expected: greater than or equal to -0.00200000009f
  But was:  -0.0102300514f
at PCShopSell.Tests.FigureMotionTests.Walking_AlternatesFeetAndArms_AndKeepsSupportFootOnFloor () [0x00094] in Assets\Tests\EditMode\FigureMotionTests.cs:45
~~~

## FigureMotionTests.WorkActionsMoveTheArmsAndToolWhileStandingStill(Cook,"CookingSpatula")

~~~text
System.NullReferenceException : Object reference not set to an instance of an object
at PCShopSell.Tests.FigureMotionTests.WorkActionsMoveTheArmsAndToolWhileStandingStill (PCShopSell.Game.Runtime.FigureWorkAction action, System.String toolName) [0x0002a] in Assets\Tests\EditMode\FigureMotionTests.cs:146

~~~

## FigureMotionTests.WorkActionsMoveTheArmsAndToolWhileStandingStill(Assemble,"AssemblyScrewdriver")

~~~text
System.NullReferenceException : Object reference not set to an instance of an object
at PCShopSell.Tests.FigureMotionTests.WorkActionsMoveTheArmsAndToolWhileStandingStill (PCShopSell.Game.Runtime.FigureWorkAction action, System.String toolName) [0x0002a] in Assets\Tests\EditMode\FigureMotionTests.cs:146

~~~

## GameplayJourneyTests.FamiliarFriendHasPersonalMomentAtActualVenueAndKeepsChoiceAcrossSave("life_coach","court")

~~~text
Expected: True
  But was:  False
at PCShopSell.Tests.GameplayJourneyTests.FamiliarFriendHasPersonalMomentAtActualVenueAndKeepsChoiceAcrossSave (System.String person, System.String definitionId) [0x00038] in Assets\Tests\EditMode\GameplayJourneyTests.cs:145
~~~

## GameplayJourneyTests.RealSharePurchasesLeadToControlHandoverAndOfficeVisit

~~~text
Expected: True
  But was:  False
at PCShopSell.Tests.GameplayJourneyTests.RealSharePurchasesLeadToControlHandoverAndOfficeVisit () [0x000f8] in Assets\Tests\EditMode\GameplayJourneyTests.cs:256
~~~

## MultiShopTests.LastRentedShopCanBeClosedFromCounterOrAgencyAndRentedAgainAfterSaving(False)

~~~text
Expected: ¥192,650
  But was:  ¥192,850
at PCShopSell.Tests.MultiShopTests.LastRentedShopCanBeClosedFromCounterOrAgencyAndRentedAgainAfterSaving (System.Boolean fromAgency) [0x0039d] in Assets\Tests\EditMode\MultiShopTests.cs:253
~~~

## MultiShopTests.LastRentedShopCanBeClosedFromCounterOrAgencyAndRentedAgainAfterSaving(True)

~~~text
System.Reflection.TargetParameterCountException : Number of parameters specified does not match the expected number.
  at PCShopSell.Tests.MultiShopTests.LastRentedShopCanBeClosedFromCounterOrAgencyAndRentedAgainAfterSaving (System.Boolean fromAgency) [0x0021d] in Assets\Tests\EditMode\MultiShopTests.cs:240

~~~

## OldMarketTests.CompanionTipAppliesOnceToTheSuggestedFinalSearch(601,601,True,2)

~~~text
Expected: True
  But was:  False
at PCShopSell.Tests.OldMarketTests.CompanionTipAppliesOnceToTheSuggestedFinalSearch (System.Int32 firstRoll, System.Int32 finalRoll, System.Boolean followTip, System.Int32 finalGrade) [0x000c1] in Assets\Tests\EditMode\OldMarketTests.cs:161
~~~

## OldMarketTests.CompanionTipAppliesOnceToTheSuggestedFinalSearch(601,600,True,3)

~~~text
Expected: True
  But was:  False
at PCShopSell.Tests.OldMarketTests.CompanionTipAppliesOnceToTheSuggestedFinalSearch (System.Int32 firstRoll, System.Int32 finalRoll, System.Boolean followTip, System.Int32 finalGrade) [0x000c1] in Assets\Tests\EditMode\OldMarketTests.cs:161
~~~

## OldMarketTests.CompanionTipAppliesOnceToTheSuggestedFinalSearch(601,999,True,4)

~~~text
Expected: True
  But was:  False
at PCShopSell.Tests.OldMarketTests.CompanionTipAppliesOnceToTheSuggestedFinalSearch (System.Int32 firstRoll, System.Int32 finalRoll, System.Boolean followTip, System.Int32 finalGrade) [0x000c1] in Assets\Tests\EditMode\OldMarketTests.cs:161
~~~

## OldMarketTests.CompanionTipAppliesOnceToTheSuggestedFinalSearch(601,601,False,1)

~~~text
Expected: True
  But was:  False
at PCShopSell.Tests.OldMarketTests.CompanionTipAppliesOnceToTheSuggestedFinalSearch (System.Int32 firstRoll, System.Int32 finalRoll, System.Boolean followTip, System.Int32 finalGrade) [0x000c1] in Assets\Tests\EditMode\OldMarketTests.cs:161
~~~

## OldMarketTests.CompanionTipAppliesOnceToTheSuggestedFinalSearch(800,601,True,1)

~~~text
请先完成市场里的查看或维修。
  Expected: True
  But was:  False
at PCShopSell.Tests.OldMarketTests.CompanionTipAppliesOnceToTheSuggestedFinalSearch (System.Int32 firstRoll, System.Int32 finalRoll, System.Boolean followTip, System.Int32 finalGrade) [0x00158] in Assets\Tests\EditMode\OldMarketTests.cs:171
~~~

## PurchasePlanTests.EmployeePurchaseWindowReopensAtTheLastBrowsedSource

~~~text
System.InvalidOperationException : Sequence contains no matching element
  at PCShopSell.Tests.PurchasePlanTests.<EmployeePurchaseWindowReopensAtTheLastBrowsedSource>g__Button|6_0 (System.String caption, PCShopSell.Tests.PurchasePlanTests+<>c__DisplayClass6_1& ) [0x0000d] in Assets\Tests\EditMode\PurchasePlanTests.cs:163

  at PCShopSell.Tests.PurchasePlanTests.EmployeePurchaseWindowReopensAtTheLastBrowsedSource () [0x001c7] in Assets\Tests\EditMode\PurchasePlanTests.cs:228

~~~

## ResidentialAgencyTests.RentingThenBuyingExistingHomeDoesNotChargeMovingFeeTwice

~~~text
Expected: 100330000
  But was:  100422000
at PCShopSell.Tests.ResidentialAgencyTests.RentingThenBuyingExistingHomeDoesNotChargeMovingFeeTwice () [0x00026] in Assets\Tests\EditMode\ResidentialAgencyTests.cs:55
~~~

## ShopCoreGameplayTests.RestaurantWorkCanCancelAndSurvivesLoadWithoutInstantActions

~~~text
任务应沿真实路线完成，而不是永久等待
  Expected: True
  But was:  False
at PCShopSell.Tests.ShopCoreGameplayTests.Until (PCShopSell.Core.Session.GameSession s, System.Func`1[TResult] done, System.Int32 minutes) [0x0001b] in Assets\Tests\EditMode\ShopCoreGameplayTests.cs:789

at PCShopSell.Tests.ShopCoreGameplayTests.RestaurantWorkCanCancelAndSurvivesLoadWithoutInstantActions () [0x00114] in Assets\Tests\EditMode\ShopCoreGameplayTests.cs:841
~~~

## ShopCoreGameplayTests.SpecialCounterBuildsActualControlsAndSpecialFurnitureHasVisibleModels("restaurant",False)

~~~text
Expected: greater than 1
  But was:  1
at PCShopSell.Tests.ShopCoreGameplayTests.SpecialCounterBuildsActualControlsAndSpecialFurnitureHasVisibleModels (System.String kind, System.Boolean renovating) [0x00132] in Assets\Tests\EditMode\ShopCoreGameplayTests.cs:1087
~~~

## ShopCoreGameplayTests.SpecialCounterBuildsActualControlsAndSpecialFurnitureHasVisibleModels("restaurant",True)

~~~text
Expected: greater than 1
  But was:  1
at PCShopSell.Tests.ShopCoreGameplayTests.SpecialCounterBuildsActualControlsAndSpecialFurnitureHasVisibleModels (System.String kind, System.Boolean renovating) [0x00132] in Assets\Tests\EditMode\ShopCoreGameplayTests.cs:1087
~~~

## ShopCoreGameplayTests.TwoChefsUseSeparateStandsAndFaceTheirOwnStovesWhenCooking

~~~text
Expected: greater than 0.98999999999999999d
  But was:  0.882717371f
at PCShopSell.Tests.ShopCoreGameplayTests.TwoChefsUseSeparateStandsAndFaceTheirOwnStovesWhenCooking () [0x00490] in Assets\Tests\EditMode\ShopCoreGameplayTests.cs:973
~~~

## ShopCoreGameplayTests.UsedBuyerVisiblyWalksFromStreetToShelfThenHoldsGoodsAtCheckout

~~~text
二手货架显示旧物模型
  Expected: True
  But was:  False
at PCShopSell.Tests.ShopCoreGameplayTests.UsedBuyerVisiblyWalksFromStreetToShelfThenHoldsGoodsAtCheckout () [0x0004d] in Assets\Tests\EditMode\ShopCoreGameplayTests.cs:641
~~~

## ShopDockInteractionTests.CounterKeepsControlsAliveWhileUpdatingNumbersAndRebuildsChangedHours

~~~text
System.InvalidOperationException : Sequence contains more than one matching element
  at PCShopSell.Tests.ShopDockInteractionTests.<CounterKeepsControlsAliveWhileUpdatingNumbersAndRebuildsChangedHours>g__SalesTotal|3_3 (PCShopSell.Tests.ShopDockInteractionTests+<>c__DisplayClass3_0& ) [0x00000] in Assets\Tests\EditMode\ShopDockInteractionTests.cs:54

  at PCShopSell.Tests.ShopDockInteractionTests+<>c.<CounterKeepsControlsAliveWhileUpdatingNumbersAndRebuildsChangedHours>b__3_0 (PCShopSell.Core.Session.GameSession s, PCShopSell.Game.UI.GameUi ui) [0x00055] in Assets\Tests\EditMode\ShopDockInteractionTests.cs:55

  at PCShopSell.Tests.ShopDockInteractionTests.WithUi (System.Action`2[T1,T2] action) [0x00080] in Assets\Tests\EditMode\ShopDockInteractionTests.cs:34

  at PCShopSell.Tests.ShopDockInteractionTests.CounterKeepsControlsAliveWhileUpdatingNumbersAndRebuildsChangedHours () [0x00000] in Assets\Tests\EditMode\ShopDockInteractionTests.cs:48

~~~

## ShopDockInteractionTests.EmployeeTabShowsLocalWorkersAndStandbyAndUsesTheSharedNpcDialogue

~~~text
员工页保留每日招聘区
  Expected: True
  But was:  False
at PCShopSell.Tests.ShopDockInteractionTests+<>c.<EmployeeTabShowsLocalWorkersAndStandbyAndUsesTheSharedNpcDialogue>b__9_0 (PCShopSell.Core.Session.GameSession s, PCShopSell.Game.UI.GameUi ui) [0x00651] in Assets\Tests\EditMode\ShopDockInteractionTests.cs:308

at PCShopSell.Tests.ShopDockInteractionTests.WithUi (System.Action`2[T1,T2] action) [0x00080] in Assets\Tests\EditMode\ShopDockInteractionTests.cs:34

at PCShopSell.Tests.ShopDockInteractionTests.EmployeeTabShowsLocalWorkersAndStandbyAndUsesTheSharedNpcDialogue () [0x00000] in Assets\Tests\EditMode\ShopDockInteractionTests.cs:260
~~~

## ShopFootfallTests.ListingQuoteSigningAndJsonReloadAgree

~~~text
Expected: 775000
  But was:  665000
at PCShopSell.Tests.ShopFootfallTests.ListingQuoteSigningAndJsonReloadAgree () [0x000bd] in Assets\Tests\EditMode\ShopFootfallTests.cs:144
~~~

## ShopManageTests.StockAndPricingUseActualGoodsForTheCurrentBusiness("computer")

~~~text
定价复用面板整页滚动，不再嵌套固定高度的商品列表
  Expected: 1
  But was:  2
at PCShopSell.Tests.ShopManageTests.StockAndPricingUseActualGoodsForTheCurrentBusiness (System.String kind) [0x00347] in Assets\Tests\EditMode\ShopManageTests.cs:63
~~~

## ShopManageTests.StockAndPricingUseActualGoodsForTheCurrentBusiness("clothing")

~~~text
定价复用面板整页滚动，不再嵌套固定高度的商品列表
  Expected: 1
  But was:  2
at PCShopSell.Tests.ShopManageTests.StockAndPricingUseActualGoodsForTheCurrentBusiness (System.String kind) [0x00347] in Assets\Tests\EditMode\ShopManageTests.cs:63
~~~

## ShopManageTests.StockAndPricingUseActualGoodsForTheCurrentBusiness("models")

~~~text
定价复用面板整页滚动，不再嵌套固定高度的商品列表
  Expected: 1
  But was:  2
at PCShopSell.Tests.ShopManageTests.StockAndPricingUseActualGoodsForTheCurrentBusiness (System.String kind) [0x00347] in Assets\Tests\EditMode\ShopManageTests.cs:63
~~~

## ShopManageTests.StockAndPricingUseActualGoodsForTheCurrentBusiness("flowers")

~~~text
定价复用面板整页滚动，不再嵌套固定高度的商品列表
  Expected: 1
  But was:  2
at PCShopSell.Tests.ShopManageTests.StockAndPricingUseActualGoodsForTheCurrentBusiness (System.String kind) [0x00347] in Assets\Tests\EditMode\ShopManageTests.cs:63
~~~

## ShopManageTests.StockAndPricingUseActualGoodsForTheCurrentBusiness("produce")

~~~text
定价复用面板整页滚动，不再嵌套固定高度的商品列表
  Expected: 1
  But was:  2
at PCShopSell.Tests.ShopManageTests.StockAndPricingUseActualGoodsForTheCurrentBusiness (System.String kind) [0x00347] in Assets\Tests\EditMode\ShopManageTests.cs:63
~~~

## ShopManageTests.StockAndPricingUseActualGoodsForTheCurrentBusiness("food")

~~~text
定价复用面板整页滚动，不再嵌套固定高度的商品列表
  Expected: 1
  But was:  2
at PCShopSell.Tests.ShopManageTests.StockAndPricingUseActualGoodsForTheCurrentBusiness (System.String kind) [0x00347] in Assets\Tests\EditMode\ShopManageTests.cs:63
~~~

## SocialTests.Appointment_BecomesRealTravelAndOnlyCompletedOutingGrantsRelation

~~~text
| minute=20177 start=8340 activity=Gathering li phase=Waiting selected=Taxi place=life_restaurant task=Waiting activityId=activity_1 route= arrival= mode=
  Expected: Running
  But was:  Gathering
at PCShopSell.Tests.SocialTests.Appointment_BecomesRealTravelAndOnlyCompletedOutingGrantsRelation () [0x0016e] in Assets\Tests\EditMode\SocialTests.cs:205
~~~

## SocialTests.Roster_ExtraStaffShareTheTier

~~~text
System.NullReferenceException : Object reference not set to an instance of an object
at PCShopSell.Tests.SocialTests.Roster_ExtraStaffShareTheTier () [0x00000] in Assets\Tests\EditMode\SocialTests.cs:619

~~~

## SocialTests.SmallTalk_OncePerDay_GainsRelation_AndTakesTenMinutes

~~~text
Expected: 10
  But was:  0
at PCShopSell.Tests.SocialTests.SmallTalk_OncePerDay_GainsRelation_AndTakesTenMinutes () [0x00078] in Assets\Tests\EditMode\SocialTests.cs:392
~~~

## SocialTests.StartingContactsAndFirstConversationDetermineWhoCanSendInvitations

~~~text
Expected: equivalent to < "res_coder", "lin", "jie", "landlady", "res_cook", "res_grandpa" >
  But was:  < "landlady", "jie", "lin", "res_cook", "res_grandpa", "res_coder", "life_chef", "life_cousin" >
at PCShopSell.Tests.SocialTests.StartingContactsAndFirstConversationDetermineWhoCanSendInvitations () [0x0000c] in Assets\Tests\EditMode\SocialTests.cs:73
~~~

## VenueBusinessTests.LeasePreservesPurposeAndCannotBeChangedToRetailOrOrdinaryInterior

~~~text
System.ArgumentException : The actual value must be an IEnumerable
Parameter name: actual
  at PCShopSell.Tests.VenueBusinessTests.LeasePreservesPurposeAndCannotBeChangedToRetailOrOrdinaryInterior () [0x001c1] in Assets\Tests\EditMode\VenueBusinessTests.cs:55

~~~
