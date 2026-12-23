# 最后一轮修订的回归对照

[图册](README.md) · [修改前报告](baseline.xml) · [修改后报告](verified.xml) · [全部 254 个用例的逐项对照](cases.tsv)

本组使用同一组 9 个 EditMode 测试类。修改前是最后一次修订开始时的工作区，已包含前几轮功能。它和 12 月 21 日的 Git 提交不是同一个版本。本表整理已有结果，归档时未重跑测试。

| 版本 | 总计 | 通过 | 失败 | 跳过 |
| --- | ---: | ---: | ---: | ---: |
| 修订前 | 252 | 179 | 73 | 0 |
| 修订后 | 254 | 181 | 73 | 0 |

按完整用例名含参数对齐，252 个同名用例的通过与失败状态相同。原有四小时等待用例补齐了一份食材，继续检验有料、无人开锅的超时行为。新增的两项分别覆盖缺菜时的点餐与扣料时机，以及已接单后的换菜与离桌。

这些失败中包含多次参数化断言，不能直接等同于 73 个玩家可见问题。居民章节有 50 个参数组合卡在首次短途活动后的提示预期。银行、场馆、旧物市场、仓储、角色朝向与模型等还需分开排查。

| 测试类 | 通过 | 失败 |
| --- | ---: | ---: |
| BankTests | 16 | 2 |
| CityActivityTests | 15 | 1 |
| FriendChapterTests | 3 | 51 |
| OldMarketTests | 16 | 5 |
| PurchasePlanTests | 16 | 0 |
| RestaurantDrinkTests | 9 | 0 |
| ShopCoreGameplayTests | 66 | 4 |
| SocialEventBatchTests | 29 | 8 |
| WarehouseCapacityTests | 11 | 2 |

## 失败断言索引

同一方法的多个参数只列一次。完整输入、期望与调用栈见上方报告。

| 方法 | 失败参数数 |
| --- | ---: |
| BankTests.BankLoan_AvailableAtNightOnWeekends | 1 |
| BankTests.ReminderWithoutPhoneRoutesToBankAndShowsTodaysPayoffOnArrival | 1 |
| CityActivityTests.AllAuthoredWorkersRespectClosedVenuesOnInitializationAndDailyTicks | 1 |
| FriendChapterTests.ASharedOutingUnlocksBothPathsAndOnlyTheChosenTripSettles | 50 |
| FriendChapterTests.EstablishedFriendsCanPassAndReconsiderWithoutBookingOrPaying | 1 |
| OldMarketTests.CompanionTipAppliesOnceToTheSuggestedFinalSearch | 5 |
| ShopCoreGameplayTests.SpecialCounterBuildsActualControlsAndSpecialFurnitureHasVisibleModels | 2 |
| ShopCoreGameplayTests.TwoChefsUseSeparateStandsAndFaceTheirOwnStovesWhenCooking | 1 |
| ShopCoreGameplayTests.UsedBuyerVisiblyWalksFromStreetToShelfThenHoldsGoodsAtCheckout | 1 |
| SocialEventBatchTests.ConfirmedAppointmentStartsFromPausedReceptionAndChargesOnlyOnce | 4 |
| SocialEventBatchTests.EveryOrdinaryActivityGetsTwiceTheConsumptionChoicesWithHigherTiers | 1 |
| SocialEventBatchTests.FamilyGiftIsARealItemAndMissingTheAppointmentDoesNotConsumeIt | 1 |
| SocialEventBatchTests.KaraokeVenuesAreOpenAllDayAndAcceptAnAppointmentAcrossMidnight | 1 |
| SocialEventBatchTests.WenYinCanBookAndFinishKaraokeInTheMorningBeforeHerShift | 1 |
| WarehouseCapacityTests.MultipleAssemblersWorkOnDifferentOrdersWithoutDoubleCountingProgress | 1 |
| WarehouseCapacityTests.WarehouseUiUsesOneTilePerStackAndOpensWithBackpack | 1 |
