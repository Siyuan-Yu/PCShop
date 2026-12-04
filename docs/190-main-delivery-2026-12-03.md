# 2026 年 12 月 3 日主分支交付 · 经营、事件与界面

本轮接续 `7c2a607f`，汇总经营试玩反馈后的实际修改。四区主线、证券和前序验收存档继续见 [上一轮主分支交付](189-main-delivery-2026-12-03.md)。

家具筛选与酒吧邀约的现行规则见 [2026 年 12 月 4 日交付](194-main-delivery-2026-12-04.md)。

## 商店采购和房产中介

- 房产中介使用「商铺」「住宅」「我的房产」三个页签。房源列表和地图共享选择，支持定位中介、放大所选房源和查看持有状态。办理区显示租金或房款、费用、实付和办理后现金，现金不足时显示具体差额。 [中介改版方案及参考](art-direction/房产中介窗口-改版方案.md)
- 家具城按「适用」和「用途」筛货。「家里」包括床、窗帘、收纳和冷暖设备，冰箱可按适用场所找到。「开店必备」按店型列出缺项，红色数字表示缺件数。睡眠、客流、顾客耐心和容量筛选按各自效果排序。
- 配件批发按配件类目、档次或接口筛选。选 CPU 或主板时可按接口缩小范围，购物车或库存中有互补零件时优先选兼容接口。服装店按品质、气温与场合筛选，商品说明显示魅力加成。两家现有服装店各售 12 件，均提供搜索和适用筛选。
- 批发与农贸按品类和货源提供适售、可购筛选，同时核对当日可供量与起订量。服装批发在一排放季节和货源范围。大型货单支持搜索商品名称和说明，小型货单按数量收起筛选。筛选采用原有标签样式，选择按商店记忆。 [商店筛选要求及参考](art-direction/商店筛选-需求与改版方案.md)

## 柜台、员工与经营事件

- 柜台直接展开结账队列，每位顾客有对应商品、金额和操作。经营报表放在队列后方。员工集中放在「员工」页，逐位显示岗位、排班、日薪和实际岗位效果。岗位说明用红色强调「必须」。购买意愿等相关数字使用 `%` 显示，计算继续按各自参数执行。
- 选发传单后，推广期间在店门口可看到临时派发人员和动作。人员没有互动入口，站位和门前进货员错开。 [派发人员和站位](../Assets/Scripts/Game/Runtime/GameController.ShopEvents.cs)
- 会员启用前显示过去 7 天内的真实成交和可识别回购人数。开通一次收 ¥600，顾客实付累计满 ¥100 积 1 分，满 10 分可在之后单笔满 ¥100 时自动抵 ¥20。柜台底部有「会员积分」，可看规则、余额及最近抵扣，等待结账的会员可见积分或抵扣提示。 [积分规则](110-shop-finance-events-91-100.md)
- 「朋友圈推广」有三个选项。免费降价对一款在售商品打九折，从开启起覆盖 24 游戏小时内的每笔符合条件的成交。付费推广一次收 ¥1,000，单店有效知名度与口碑各增加 20%，同样持续 24 游戏小时。「忽视这次推广」关闭邀约。经营待办显示到期时刻，旧档中已开启的限量活动按存档约定结算。
- 「后仓的货对不上」可立即清场盘点，也可留到打烊后亲自盘点，两者都要在店累计 60 分钟。立即盘点可查清，延后盘点查清率 50%。全天营业或已打烊时，延后选择最早一小时后可办。结算窗口显示实际获得的见识和前后值，查清后附库存、排队和成交记录，未查清时说明原因。 [盘点及其他经营事件](109-shop-events-81-90.md)
- 刮刮乐只展示可能获得的奖金，买下时扣票款，开奖按实际奖金结算。老友到店可简短寒暄、约见或留待以后再聊。匆忙寒暄会即时结算对方反应和实际好感变化。

## 随机事件、活动与剧情

- 事件按玩家当前片区、具体地点和状态筛选。钱包交接、邻里委托、赛车邀约、医疗和店铺事件使用相应片区内的可用地点。装修等独占操作期间推迟事件界面，结束后在合适时机再接入。能即时提高玩家属性的随机事件在结果中列出实际增幅。 [随机事件详情](100-random-event-details.md) · [地点限制](../Assets/Scripts/Core/Session/GameSession.EventLocations.cs)
- 证券柜员通过消息提出酒吧邀约。接受后写入约定日的 19:00–22:00 时段，过时结束。在酒吧吧台选择「交流物价」可听云帆线索，并转到对应行情。之前自动排入旧档的邀请有补发确认流程。
- 同行邀请的列表区与翻页按钮使用固定位置，页内内容变化时保留点击区域。试吃、场馆和运动等活动从赴约入口进入现场，完成后打开结算，关闭结果后回到当前场景。结算可在日程回看。玩家出资的场合明确标明赞助归属，个人体验和门店经营报告各按实际情况记录。
- 「帮唐俊杰换招牌」加入现场图与交互。玩家从界面卸两侧螺丝、调平并固定新招牌、检查稳固情况，完成才结算。CG 只画唐俊杰和现场道具。美术规范同步收录玩家角色不出镜的要求。 [CG 原则](art-direction/STYLE_GUIDE.md#32-cg-全部换为新画风2026-12-01) · [换招牌流程](109-shop-events-81-90.md)
- 人物闲聊直接显示回复，真实剧情选择仍以选项呈现。补齐首章引荐、三页商铺图及相关人物对白。场馆、赞助、运动票务、钓鱼和交通日程使用相应情境的文案与状态。

## 任务、窗口和健康

- 任务窗口可以查看当前进行中和已完成的记录。主线、已发支线及可继续办理的事件都有对应详情和行动入口。归还钱包、找走失孩子家人、漏水维修、安置走失小狗以及库存盘点等可以在任务界面跟进。采购指导按实际缺少的设施列出要求，便于从家具商城直接查找。
- 主线依序推进第二家店、认识街坊活动、第三家店。街坊活动指导要求对话并看过近期活动和赞助方案，出资赞助作为独立可选玩法。已完成或已跳过的教学状态随档记录。 [任务主线](../Assets/Scripts/Core/Session/Quests.cs) · [事件任务](../Assets/Scripts/Game/UI/GameUi.EventQuests.cs)
- 顶栏固定布局并整体缩放，窄窗口保留同一排版。底栏「回家睡觉」将动作和门牌分行展示，快捷入口按本地化文案留宽。部分面板的选中态、图标对齐和短标签使用统一组件。
- 触发住院时暂停，通过黑屏确认窗交代导致病倒的状态与住院条件。疲劳晕倒则直接黑屏结算恢复时间，随后从住处的床或地铺醒来并起身，最后展示原因提示。休息过程中按实际经过的游戏分钟显示进度。 [睡眠与健康](10-current-content.md) · [身体状态结算](../Assets/Scripts/Core/Session/GameSession.Life.cs)

## 八语文案、地图资源与操作资料

- 本轮新增或调整的商店筛选、事件结算、店铺和中介界面、剧情任务、时间及醒来提示覆盖简体中文、繁体中文、英语、日语、韩语、西班牙语、巴西葡萄牙语和法语。使用各语言对应的占位符和数值格式。 [本地化总览](185-game-localization-2026-12-02.md)
- 地图预生成保留可序列化的本地化招牌组件。建筑名、部分门牌和画面内的站牌在运行时按当前语言显示。地图烘焙校验招牌数量和引用，普通动态招牌继续由运行时处理。 [地图预生成](地图预生成与加载.md) · [地图烘焙入口](../Assets/Editor/CityMapBaker.cs)
- 两组方案、原始参考图和概念出图工具随本轮交付。实际拍摄、概念出图和 Unity 预生成的入口见各自方案。

## 核对记录

| 范围 | 核对和截图 |
| --- | --- |
| 房产中介 | [商铺办理与现金差额](validation/2026-12-03-ui-followup/agency-funds-1366.png) · [住宅办理](validation/2026-12-03-ui-followup/agency-residential-1366.png) |
| 商店筛选 | 在 Unity 中查看家具城、配件、服装及农贸入口，按 1366×768 与 1920×1080 核对常用布局。家具城另外测量了八语标签的行数与截断情况。 [开店必备](validation/2026-12-03-ui-followup/furniture-opening-1366.png) · [家里睡眠](validation/2026-12-03-ui-followup/furniture-sleep-1920.png) |
| 疲劳休息 | 在 Unity 中按时间顺序核对 [黑屏恢复](validation/2026-12-03-ui-followup/fatigue-recovery-1366.png)、[床上醒来](validation/2026-12-03-ui-followup/fatigue-bed-1366.png) 和 [起身后说明](validation/2026-12-03-ui-followup/fatigue-result-1366.png)。 |

本轮验证覆盖合并后的 Unity 编译、交付文档和资源链接，以及新增文案的格式占位符。历史报告里的自动化测试结果仍对应原来的构建快照。

## 逐文件清单

<!-- delivery-manifest -->

本次提交包含 157 个文件，路径相对于仓库根目录。

| 状态 | 路径 |
| --- | --- |
| 修改 | `AGENTS.md` |
| 修改 | `Assets/Editor/CityMapBaker.cs` |
| 修改 | `Assets/Editor/GameSceneBuilder.Districts.cs` |
| 新增 | `Assets/Resources/EventCg/event_sign_help.png` |
| 新增 | `Assets/Resources/EventCg/event_sign_help.png.meta` |
| 修改 | `Assets/Resources/Localization/conversation.json` |
| 修改 | `Assets/Resources/Localization/events.json` |
| 修改 | `Assets/Resources/Localization/gameplay.json` |
| 修改 | `Assets/Resources/Localization/shop.json` |
| 修改 | `Assets/Resources/Localization/world.json` |
| 修改 | `Assets/Scripts/Core/Home/Furniture.cs` |
| 新增 | `Assets/Scripts/Core/Home/FurnitureFunctions.cs` |
| 新增 | `Assets/Scripts/Core/Home/FurnitureFunctions.cs.meta` |
| 修改 | `Assets/Scripts/Core/Session/CityLife.OutdoorServices.cs` |
| 修改 | `Assets/Scripts/Core/Session/CityLife.cs` |
| 修改 | `Assets/Scripts/Core/Session/EventCatalog.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Bar.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityActivities.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityCustomers.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityRetail.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Conversations.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EmployeeAssignments.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventCustomerBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventDeals.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventFinanceBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventFishingInvitations.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventLifeBatch.cs` |
| 新增 | `Assets/Scripts/Core/Session/GameSession.EventLocations.cs` |
| 新增 | `Assets/Scripts/Core/Session/GameSession.EventLocations.cs.meta` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventMoneyBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventOutdoorBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventRacing.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventRacingBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventShopBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Events.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Footfall.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Growth.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Life.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Neighborhood.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.OnsitePlay.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.RelationshipStories.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Save.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Shops.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.Growth.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.Opening.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.VenueSponsorship.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.cs` |
| 修改 | `Assets/Scripts/Core/Session/SaveData.CityLife.cs` |
| 修改 | `Assets/Scripts/Core/Session/SaveData.cs` |
| 修改 | `Assets/Scripts/Core/Shop/ShopSimulation.Pricing.cs` |
| 修改 | `Assets/Scripts/Core/Shop/ShopSimulation.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/FigureMotion.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.Placement.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.ShopEvents.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/LocalizedSign.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/LocalizedSign.cs.meta` |
| 修改 | `Assets/Scripts/Game/Runtime/Mats.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/ShopFixtures.Art.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/ShopFixtures.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/ShopInteriorView.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/StreetWorldBuilder.DistrictArchitecture.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/StreetWorldBuilder.Lake.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/StreetWorldBuilder.Planned.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/StreetWorldBuilder.Services.cs` |
| 修改 | `Assets/Scripts/Game/UI/AgencyBuildingGlow.cs` |
| 修改 | `Assets/Scripts/Game/UI/AgencyStreetMap.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Agency.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.AgencyMap.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityLifePanels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityNavigation.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.DialogueLayout.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Districts.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.EventQuests.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.EventQuests.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Fishing.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Home.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HudSlim.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Interactions.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.KolStreaming.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.MonthCalendar.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Npc.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.OnsitePlay.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.OutdoorBatch.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Panels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.PropertyContract.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.PropertyRentals.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Quests.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ResidentialAgency.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.RestaurantDrinks.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Retail.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ShelfPricing.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Shop.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ShopEventBatch.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.SignHelp.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.SignHelp.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.SleepBanner.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.SportTicket.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.StoreFilter.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.StoreFilter.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.UpcomingSchedule.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.VenueServices.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.VenueSettlement.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.VenueSponsorship.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.VenueWalkIn.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.cs` |
| 修改 | `Assets/Scripts/Game/UI/Ui.FlatSkin.cs` |
| 修改 | `Assets/Scripts/Game/UI/Ui.IndustrialArt.cs` |
| 修改 | `Assets/Tests/EditMode/BrandStoryUiTests.cs` |
| 修改 | `Assets/Tests/EditMode/DistrictUiTests.cs` |
| 修改 | `Assets/Tests/EditMode/EnergyPayrollTests.cs` |
| 修改 | `Assets/Tests/EditMode/EventScriptTests.cs` |
| 修改 | `Assets/Tests/EditMode/FinanceEventBatchTests.cs` |
| 修改 | `Assets/Tests/EditMode/HomeSleepNavigationTests.cs` |
| 修改 | `Assets/Tests/EditMode/LifeEventBatchTests.cs` |
| 修改 | `Assets/Tests/EditMode/MoneyEventBatchTests.cs` |
| 修改 | `Assets/Tests/EditMode/MultiShopTests.cs` |
| 修改 | `Assets/Tests/EditMode/QuestTests.cs` |
| 修改 | `Assets/Tests/EditMode/ShopDockInteractionTests.cs` |
| 修改 | `Assets/Tests/EditMode/ShopEventBatchTests.cs` |
| 修改 | `Assets/Tests/EditMode/SleepPerformanceTests.cs` |
| 修改 | `Assets/Tests/EditMode/UiCleanupTests.cs` |
| 修改 | `README.md` |
| 修改 | `docs/00-overview.md` |
| 修改 | `docs/10-current-content.md` |
| 修改 | `docs/100-random-event-details.md` |
| 修改 | `docs/109-shop-events-81-90.md` |
| 修改 | `docs/110-shop-finance-events-91-100.md` |
| 修改 | `docs/113-community-life-events-111-120.md` |
| 修改 | `docs/175-cg-restyle-2026-12-01.md` |
| 修改 | `docs/189-main-delivery-2026-12-03.md` |
| 新增 | `docs/190-main-delivery-2026-12-03.md` |
| 修改 | `docs/98-random-event-index.md` |
| 修改 | `docs/art-direction/STYLE_GUIDE.md` |
| 新增 | `docs/art-direction/concept/商店筛选重设计-20261203/参考图/家具城-家里睡眠.png` |
| 新增 | `docs/art-direction/concept/商店筛选重设计-20261203/参考图/家具城-开店必备.png` |
| 新增 | `docs/art-direction/concept/商店筛选重设计-20261203/参考图/对比.png` |
| 新增 | `docs/art-direction/concept/商店筛选重设计-20261203/实机原图/家具城-全部.png` |
| 新增 | `docs/art-direction/concept/商店筛选重设计-20261203/实机原图/家具城-宠物用品店.png` |
| 新增 | `docs/art-direction/concept/房产中介重设计-20261203/1-中介窗口-现金不足.png` |
| 新增 | `docs/art-direction/concept/房产中介重设计-20261203/2-中介窗口-现金充足.png` |
| 新增 | `docs/art-direction/concept/房产中介重设计-20261203/3-页签与列表选中态对照.png` |
| 新增 | `docs/art-direction/concept/房产中介重设计-20261203/4-地图选中态对照.png` |
| 新增 | `docs/art-direction/商店筛选-需求与改版方案.md` |
| 新增 | `docs/art-direction/房产中介窗口-改版方案.md` |
| 新增 | `docs/validation/2026-12-03-ui-followup/agency-funds-1366.png` |
| 新增 | `docs/validation/2026-12-03-ui-followup/agency-residential-1366.png` |
| 新增 | `docs/validation/2026-12-03-ui-followup/fatigue-bed-1366.png` |
| 新增 | `docs/validation/2026-12-03-ui-followup/fatigue-recovery-1366.png` |
| 新增 | `docs/validation/2026-12-03-ui-followup/fatigue-result-1366.png` |
| 新增 | `docs/validation/2026-12-03-ui-followup/furniture-opening-1366.png` |
| 新增 | `docs/validation/2026-12-03-ui-followup/furniture-sleep-1920.png` |
| 新增 | `tools/ui-mockup/capture/MallShot.cs` |
| 新增 | `tools/ui-mockup/render_agency_mockup.py` |
| 新增 | `tools/ui-mockup/render_store_overlay.py` |
| 新增 | `tools/ui-mockup/render_store_simple.py` |
