# 2026 年 12 月 7 日主分支逐文件清单

[本轮玩法、界面与验证证据](197-main-delivery-2026-12-07.md)

以 `1f16dffe` 为基线，本次提交共 125 个文件，新增 25 个、修改 96 个、删除 2 个、改名 2 个。

## 源码、Unity 资源与测试源码

| 状态 | 仓库路径 |
| --- | --- |
| 修改 | `Assets/Editor/GameSceneBuilder.Brands.cs` |
| 修改 | `Assets/Editor/GameSceneBuilder.DistrictCommerce.cs` |
| 修改 | `Assets/Editor/GameSceneBuilder.DistrictDetails.cs` |
| 修改 | `Assets/Editor/GameSceneBuilder.LifeBatch.cs` |
| 修改 | `Assets/Editor/GameSceneBuilder.Neighborhood.cs` |
| 修改 | `Assets/Editor/NarrativeContentExport.cs` |
| 修改 | `Assets/Resources/Localization/conversation.json` |
| 修改 | `Assets/Resources/Localization/district.json` |
| 修改 | `Assets/Resources/Localization/events.json` |
| 修改 | `Assets/Resources/Localization/gameplay.json` |
| 修改 | `Assets/Resources/Localization/maprides.json` |
| 修改 | `Assets/Resources/Localization/shop.json` |
| 修改 | `Assets/Scripts/Core/Session/AchievementCatalog.cs` |
| 修改 | `Assets/Scripts/Core/Session/BrandBusinessState.cs` |
| 修改 | `Assets/Scripts/Core/Session/CityLife.cs` |
| 修改 | `Assets/Scripts/Core/Session/CityLife.Leisure.cs` |
| 修改 | `Assets/Scripts/Core/Session/DistrictNarrativeCatalog.cs` |
| 修改 | `Assets/Scripts/Core/Session/EventCatalog.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Achievements.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.ActivityFarewells.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Amusement.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Bar.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Brands.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityActivities.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CompanyGovernance.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CompanyOperations.cs` |
| 新增 | `Assets/Scripts/Core/Session/GameSession.DistrictCapital.cs` |
| 新增 | `Assets/Scripts/Core/Session/GameSession.DistrictCapital.cs.meta` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.DistrictCommerce.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Districts.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventLifeBatch.cs` |
| 新增 | `Assets/Scripts/Core/Session/GameSession.LegacyMainlineMigration.cs` |
| 新增 | `Assets/Scripts/Core/Session/GameSession.LegacyMainlineMigration.cs.meta` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.MarketTalk.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Neighborhood.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.OnsitePlay.cs` |
| 新增 | `Assets/Scripts/Core/Session/GameSession.RingToss.cs` |
| 新增 | `Assets/Scripts/Core/Session/GameSession.RingToss.cs.meta` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.VenueServices.cs` |
| 修改 | `Assets/Scripts/Core/Session/SaveData.CityLife.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/AmusementParkView.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/AmusementRideCamera.Seating.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/FigureMotion.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.LifeEvents.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.Neighborhood.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.SportGrounds.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/RingTossStage.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/RingTossStage.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/AgencyStreetMap.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Amusement.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.BrandOverview.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Brands.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Business.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityLifePanels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityRetail.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Companies.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CompanyDepartmentPopover.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CompanyEquity.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CompanyOperations.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.DialogueLayout.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.DistrictCapital.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.DistrictCapital.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.DistrictCommerce.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Districts.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.EventQuests.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ExpoAcceptance.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Home.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HomeWorkbenchBusiness.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HomeWorkbenchPages.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.LakeMap.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.LakeMapSearch.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.LakeMapSearch.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.LifeEvents.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.MainMenu.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Neighborhood.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Npc.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Panels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Quests.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.RingToss.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.RingToss.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Shop.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ShopEventBatch.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.SportTicket.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.StockPhone.cs` |
| 修改 | `Assets/Tests/EditMode/BrandBusinessTests.cs` |
| 修改 | `Assets/Tests/EditMode/CityActivityTests.cs` |
| 修改 | `Assets/Tests/EditMode/CompanyOperationsTests.cs` |
| 修改 | `Assets/Tests/EditMode/DistrictCommerceTests.cs` |
| 修改 | `Assets/Tests/EditMode/DistrictDetailTests.cs` |
| 修改 | `Assets/Tests/EditMode/DistrictUiTests.cs` |
| 新增 | `Assets/Tests/EditMode/LegacyMainlineMigrationTests.cs` |
| 新增 | `Assets/Tests/EditMode/LegacyMainlineMigrationTests.cs.meta` |
| 修改 | `Assets/Tests/EditMode/NarrativeContentTests.cs` |

## 编辑和验证工具

| 状态 | 仓库路径 |
| --- | --- |
| 修改 | `ExternalTools/EventEditor/npcs.json` |
| 修改 | `tools/qa/LocalizationRuntimeCapture.cs` |

## 文档、实机与成就资源

| 状态 | 仓库路径 |
| --- | --- |
| 修改 | `docs/00-overview.md` |
| 修改 | `docs/01-roadmap.md` |
| 修改 | `docs/08-current-status.md` |
| 修改 | `docs/113-community-life-events-111-120.md` |
| 修改 | `docs/114-neighborhood-events-121-124.md` |
| 新增 | `docs/197-main-delivery-2026-12-07.md` |
| 新增 | `docs/197-workspace-file-list-2026-12-07.md` |
| 修改 | `docs/48-district-narrative-nodes.md` |
| 修改 | `docs/54-brand-expo-tender-playable.md` |
| 修改 | `docs/58-mainline-exhibition-and-tender.md` |
| 新增 | `docs/art-direction/implemented/投圈与地图筛选-20261206/01-全图筛选与搜索.jpg` |
| 新增 | `docs/art-direction/implemented/投圈与地图筛选-20261206/02-投圈教学.jpg` |
| 新增 | `docs/art-direction/implemented/投圈与地图筛选-20261206/03-正背面地面瞄准.jpg` |
| 修改 | `docs/art-direction/NPC交流物价-改版方案.md` |
| 修改 | `docs/art-direction/待实现清单-20261205.md` |
| 新增 | `docs/previews/district-commerce/brand-tabs.png` |
| 新增 | `docs/previews/district-commerce/capital-holdings.png` |
| 新增 | `docs/previews/district-commerce/capital-review.png` |
| 新增 | `docs/previews/district-commerce/capital-stock.png` |
| 删除 | `docs/previews/district-commerce/tender-contract.png` |
| 删除 | `docs/previews/district-commerce/tender-investigation.png` |
| 修改 | `docs/steam-achievements/achievements-definitions.csv` |
| 修改 | `docs/steam-achievements/achievements-localization.csv` |
| 改名 | `docs/steam-achievements/icons/ACH_SUPPLY_TENDER_ACHIEVED.png` → `docs/steam-achievements/icons/ACH_FOUR_STAKES_ACHIEVED.png` |
| 改名 | `docs/steam-achievements/icons/ACH_SUPPLY_TENDER_UNACHIEVED.png` → `docs/steam-achievements/icons/ACH_FOUR_STAKES_UNACHIEVED.png` |
| 修改 | `docs/steam-achievements/首发成就明细.md` |
| 修改 | `docs/story-and-district-progression.md` |
| 修改 | `README.md` |
