# 2026 年 12 月 2 日晚间未入库改动盘点

盘点时间：2026-12-02 22:30。基线是 `87ecb471`（开店选型页设计标准）。本文记录当时工作区里还没提交的全部改动，并和这些改动一起入库。

## 结论

| 项目 | 状态 |
| --- | --- |
| 游戏图标、宣传片配乐、开店选型页设计标准 | 已入库（`5bb910b0`、`6ca7cc08`、`87ecb471`），没有遗留 |
| 八语本地化第二批（`GameText` 接入更多文案表和格式化模板） | **仍在进行**。文件到 22:30 仍在被修改，只是阶段性快照，尚未验收 |
| `tools/qa/LocalizationRuntimeCapture.cs` 与 `run-visual.ps1` | 本地化截图用的 QA 抓取工具，随上一项一起入库 |

## 本批改动内容（八语本地化第二批）

- `GameText` 从只读 `gameplay.json` 改成依次读取 `gameplay`、`district`、`events`、`conversation`、`shop`、`world` 六张表；多行文本找不到整段译文时，逐行再查一次；新增 `Render`，把带参数的字符串模板（`FormattableString`）按语言渲染。
- 新增五张文案表：`district.json`（338 条）、`events.json`（902 条）、`conversation.json`（389 条）、`shop.json`（500 条）、`world.json`（297 条）。已有 `gameplay.json`（708 条）、`menu.json`（129 条）。每条含 `key`、简中原文和另外七种语言。
- 约 95 个源码文件把写死的简中字符串改为 `GameText.Format` / `GameText.Translate`：会话逻辑（`Core/Session`，38 个文件）、界面（`Game/UI`，54 个文件）、`GameController`、`GameText`。里程碑 `Campaign.cs` 把目标和进度改成可本地化的模板（`GoalCopy`、`ProgressCopy`）。
- 简中显示不变；其他语言缺少译文时回退为简中原文。

## 已核对

- 7 张文案表都能解析；其中后六张表的简中原文互不重复（`GameText` 加载时用 `Add`，重复会抛异常）。每张表都有 `zh`、`zhTW`、`en`、`ja`、`ko`、`es`、`ptBR`、`fr` 八个字段。

## 尚未验证（不要当成已完成）

- 这一批没有在 Unity 里重新编译，也没有跑游戏截图和测试套件。入库时 `shop.json`、`events.json` 和部分界面文件仍在被写入，之后可能还有变化。
- 四区后续剧情、人物对话分支、事件正文和结算等文案是否全部接入，以及各语言的排版（长文本换行、字体）都需要再验收。
- 做完后应更新 [游戏本地化实施记录](185-game-localization-2026-12-02.md) 里的条数和“已验证与待完成”。

## 逐文件清单

<!-- delivery-manifest -->

共 106 项（不含本文）。路径相对于仓库根目录。

| 状态 | 路径 |
| --- | --- |
| 修改 | `Assets/Scripts/Core/Session/Campaign.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Campaign.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityActivities.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityPeople.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityRetail.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityStories.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CommunitySearch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Conversations.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.DistrictCommerce.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Districts.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventCustomerBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventDeals.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventExhibitionBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventFinanceBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventFishingInvitations.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventLifeBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventMoneyBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventOutdoorBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventRacing.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventRacingBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventShopBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EventSocialBatch.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Events.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Home.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.KolStreaming.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Loans.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Neighborhood.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Npcs.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.OldMarket.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.OnsitePlay.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Payroll.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.RegionalGarages.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.RelationshipStories.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Shops.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Trade.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Visits.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.Growth.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameText.cs` |
| 修改 | `Assets/Scripts/Game/UI/AssetTrendGraphic.cs` |
| 修改 | `Assets/Scripts/Game/UI/CompanyDepartmentGlyph.cs` |
| 修改 | `Assets/Scripts/Game/UI/FriendshipOrbitView.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.AssetProperties.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Assets.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.BrandOverview.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Brands.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Business.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CartSide.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Cheats.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityLifePanels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityNavigation.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityProcurement.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityRetail.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Companies.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CompanyOffice.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.DialogueLayout.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.DistrictCommerce.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Districts.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.EmployeeWellbeing.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Employees.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.EventCg.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ExpoOverview.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.FoodExpiry.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.FriendshipOrbit.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Goals.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Home.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HudSlim.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.InformationHub.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Interactions.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.KolStreaming.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.LifeEvents.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.MainMenu.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.MoneyEvents.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.MonthCalendar.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.MotorCards.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Navigation.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Npc.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.OnlineParcels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Phone.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ProcurementShops.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ProductLabels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Quests.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Racing.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.RegionalGarages.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Relations.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.RelationshipStories.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ShelfPricing.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Shop.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ShopEventBatch.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ShopManagement.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.SportSeasons.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Tip.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.cs` |
| 修改 | `tools/qa/run-visual.ps1` |
| 新增 | `Assets/Resources/Localization/conversation.json` |
| 新增 | `Assets/Resources/Localization/conversation.json.meta` |
| 新增 | `Assets/Resources/Localization/district.json` |
| 新增 | `Assets/Resources/Localization/district.json.meta` |
| 新增 | `Assets/Resources/Localization/events.json` |
| 新增 | `Assets/Resources/Localization/events.json.meta` |
| 新增 | `Assets/Resources/Localization/shop.json` |
| 新增 | `Assets/Resources/Localization/shop.json.meta` |
| 新增 | `Assets/Resources/Localization/world.json` |
| 新增 | `Assets/Resources/Localization/world.json.meta` |
| 新增 | `tools/qa/LocalizationRuntimeCapture.cs` |

