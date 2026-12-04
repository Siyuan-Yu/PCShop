# 2026 年 12 月 4 日主分支交付 · 酒吧主线、家具与界面

本轮接续 `6fbd35d6`，汇总当前主项目工作树的全部改动。四区玩法入口、前序性能记录和主线验收存档见 [项目交接总览](193-current-project-handoff-2026-12-03.md)及[验收存档](189-main-delivery-2026-12-03.md#主线验收存档)。

## 证券教学后的酒吧主线

1. 在旧塔支行完成「了解借款和证券」后，次日 08:00 发出「酒吧邀约」主线任务。事件开关、邀约免打扰和店员值班不影响发放。银行提供证券教学，购买智能手机后可使用手机证券查看行情和交易。
2. 任务提供「答应，加入日程」。接受后可在任务或日程前往街坊酒吧。约定时段为 19:00–22:00，当晚 22:00 后未完成交谈的场次会在日历标为「已错过」。主线任务保留「重新预约」，玩家可安排下一可用晚间时段。
3. 在约定时段到吧台点击「交流物价」可听取云帆线索，也可从对话打开云帆行情。聊完才完成酒吧任务，随后按既有条件派发「开第二家店」。酒吧邀约、已接受日期与错过记录均随存档保存。

旧版已接受且仍在流程中的邀约可以继续。已完成第二家店、已处理过旧邀约，或地图缺少酒吧的存档可沿现有进度继续。

[任务顺序](../Assets/Scripts/Core/Session/Quests.cs) · [酒吧与存档](../Assets/Scripts/Core/Session/GameSession.Bar.cs) · [任务界面](../Assets/Scripts/Game/UI/GameUi.Quests.cs)

## 已确认邀约与任务记录

- 朋友邀约、剧情活动和赛车邀约只在初次回复时提供相应选择。双方确认后，日程、活动详情、在途提醒及赛车页面用赴约或赛场入口承接。到时缺席按各活动原有宽限和结算规则处理，普通赛事预约到期后退出待办列表。
- 活动开始后仍可提前离开并按实际进度结算。玩家自行办理的个人预约，以及没有已确认同行邀约的普通赛车报名，仍有各自的取消操作。
- 任务页的「已完成」页签、任务行和详情采用灰色，选中的记录以较深灰底和描边标识。完成目标、结果和已领取奖励可点开查看。

[活动状态与结算](../Assets/Scripts/Core/Session/GameSession.CityActivities.cs) · [赛车安排](../Assets/Scripts/Core/Session/GameSession.RacingMeetups.cs) · [月历](../Assets/Scripts/Game/UI/GameUi.MonthCalendar.cs)

## 家具、客流和购买意愿

| 家具 | 实际效果 |
| --- | --- |
| 空调 | 家具城与网购共用一种空调，门店价 ¥1,200。家里和店里均可安装。店里安装后客流 +20%，每店计一次。住宅可调节室温，初始住处固定水电增加 ¥40/月。 |
| 等候沙发 | 门店购买意愿 +6%，每店按一种家具计一次。 |
| 饮水机 | 门店购买意愿 +3%，可与等候沙发同时生效。 |

家具城把「耐心」换为「购买意愿」，按加成排序。空调同时归入「客流」和「冷暖」，落地扇作为独立商品销售。家具说明、采购事件和定价预览统一用 `%`。沙发和饮水机直接增加顾客购买意愿，在成交模拟和预估中使用同一效果。结账排队仍有离队时间。

旧大店空调型号会归并到统一商品，已购或已安装的旧款继续按统一规则生效。已安装的旧门店升级保留空调效果。旧包裹、采购单和家具库存可识别归并后的型号。 [家具目录](../Assets/Scripts/Core/Home/Furniture.cs) · [用途筛选](../Assets/Scripts/Game/UI/GameUi.StoreFilter.cs) · [定价与成交](../Assets/Scripts/Core/Shop/ShopSimulation.Pricing.cs)

## 大额现金、角色创建和四季树冠

- 现金从 ¥10,000,000 起按当前语言简写。简体中文使用万、亿、兆、京，日文与繁体中文使用对应字形，韩文使用 만、억、조、경，英文使用 M、B、T、Qa。西班牙语、巴西葡萄牙语和法语也使用各自的数字分隔符和单位。顶部现金、余额卡、证券、银行、账本、经营界面和存档摘要已接入。缩写显示保留原金额的悬停提示，账务与交易按整数分计算。 [金额格式](../Assets/Scripts/Game/Runtime/GameText.cs)
- 角色创建和外观编辑的近景切换并入右侧面板标题栏，返回、随机外观和确认等操作集中到面板底部。命名、发色和外观页共用这套位置，按钮文字可随可用宽度调整。 [角色创建界面](../Assets/Scripts/Game/UI/GameUi.CharacterCreator.cs)
- 旧塔树冠和共用四季树冠着色器用连续坐标计算纹理采样梯度，再选季节图集中的对应格。降低树冠和花树在图集接缝处出现细线或边缘闪纹的风险。 [旧塔树冠](../Assets/Resources/OldQuarter/QuarterCanopy.shader) · [四季采样](../Assets/Resources/Shaders/CitySeasons.hlsl)

## 验证范围

- 本轮 C# 编译核对覆盖核心、游戏、编辑器和 EditMode 测试程序集。新增或更新了同款家具叠加上限、八语现金显示、酒吧跨日及存档、确认邀约到期的回归用例。
- 实机交互、树冠显示和 Unity 测试运行结果待验收。本次交付为源码、资源和文档，Windows 构建按此前的交付记录查阅。

## 逐文件清单

<!-- delivery-manifest -->

本次提交涉及 77 个文件。路径相对于仓库根目录。

| 状态 | 路径 |
| --- | --- |
| 修改 | `Assets/Resources/Localization/events.json` |
| 修改 | `Assets/Resources/Localization/shop.json` |
| 修改 | `Assets/Resources/Localization/world.json` |
| 修改 | `Assets/Resources/OldQuarter/QuarterCanopy.shader` |
| 修改 | `Assets/Resources/Shaders/CitySeasons.hlsl` |
| 修改 | `Assets/Scripts/Core/Home/Furniture.cs` |
| 修改 | `Assets/Scripts/Core/Home/FurnitureFunctions.cs` |
| 修改 | `Assets/Scripts/Core/Home/FurnitureShops.cs` |
| 修改 | `Assets/Scripts/Core/Session/CityClimate.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Bar.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Cart.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityActivities.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityClimate.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityPreset.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventRacingBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Events.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventShopBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventSocialBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Growth.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Home.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.PurchaseCatalog.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.RacingMeetups.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Shops.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.Growth.cs` |
| 修改 | `Assets/Scripts/Core/Session/SaveData.CityLife.cs` |
| 修改 | `Assets/Scripts/Core/Shop/ShopSimulation.cs` |
| 修改 | `Assets/Scripts/Core/Shop/ShopSimulation.Pricing.cs` |
| 修改 | `Assets/Scripts/Core/Shop/ShopUpgrades.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/FurnitureVisuals.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameText.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/ShopInteriorView.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Bank.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CharacterCreator.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityAssets.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityLifePanels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityStories.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.EventQuests.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HomeWorkbench.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HomeWorkbenchBusiness.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HomeWorkbenchPages.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HudSlim.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.KolGifts.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.LeisureGames.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Loans.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.MainMenu.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.MonthCalendar.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Motion.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Npc.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Panels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Quests.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Racing.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.SaveSlots.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ShelfPricing.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Shop.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ShopEventBatch.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.StockPhone.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.StoreFilter.cs` |
| 修改 | `Assets/Scripts/Game/UI/Ui.cs` |
| 修改 | `Assets/Tests/EditMode/CityClimateTests.cs` |
| 修改 | `Assets/Tests/EditMode/CityStoryTests.cs` |
| 修改 | `Assets/Tests/EditMode/ClassmateDinnerTests.cs` |
| 修改 | `Assets/Tests/EditMode/EconomyBot.cs` |
| 修改 | `Assets/Tests/EditMode/EventScriptTests.cs` |
| 修改 | `Assets/Tests/EditMode/GrowthTests.cs` |
| 修改 | `Assets/Tests/EditMode/QuestTests.cs` |
| 修改 | `Assets/Tests/EditMode/RacingEventBatchTests.cs` |
| 修改 | `Assets/Tests/EditMode/SocialEventBatchTests.cs` |
| 修改 | `Assets/Tests/EditMode/SocialTests.cs` |
| 修改 | `Assets/Tests/EditMode/UiCleanupTests.cs` |
| 修改 | `docs/103-social-events-41-50.md` |
| 修改 | `docs/190-main-delivery-2026-12-03.md` |
| 修改 | `docs/193-current-project-handoff-2026-12-03.md` |
| 新增 | `docs/194-main-delivery-2026-12-04.md` |
| 修改 | `README.md` |
