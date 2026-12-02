# 2026 年 12 月 2 日主分支交付

本轮在 `main` 的 `cc5d84c7` 上合入开场声音、季节画面、开店教学、经济报表和主菜单改动。八语本地化第二批已随此前的 `6aed3a23` 入库，本轮补齐这些界面和提示的相关文案。 [上次本地化交接](187-uncommitted-snapshot-2026-12-02.md)

## 主菜单、开场和季节

- 创意工坊放在主菜单左下角，与帮助、关于、退出游戏共用一排辅助入口。工坊入口沿用菜单面板和工作台图标，游戏内暂停菜单与工坊窗口标题也用同一图标和八语名称。 [主菜单实拍](art-direction/implemented/main-delivery-20261202/menu-workshop.png)
- 主菜单每次打开时读取设备本地时间。06:00 至 17:59 显示金色黄昏，18:00 至次日 05:59 显示暗调黄昏。
- `47d67beb` 为开场 CG 更换了音轨，视频流保留原样。新游戏进入 CG 时停止原有游戏背景曲，CG 结束后在初次角色创建期间继续保持背景音乐静音。完成角色创建后，按进入的游戏场景和时段淡入背景曲。 [开场 CG 配乐说明](audio/开场CG配乐说明.md)
- 户外环境直接按游戏日历显示当前季节。换季当天切换对应外观，室内继续使用室内灯光。

## 开店与首次教学

- 开店选型采用定稿布局。默认六种店型以三列两行展示，工坊店型走相同的格子入口。七至十二种使用四列，更多选项按类别分页签。标题、底部详情与确认按钮位置固定，切换只更新详情和图标强调。二手车行由中介的委托经营入口办理。 [开店选型设计标准](art-direction/开店选型页-设计标准.md)
- 首次设置货架时，库存页突出提示待设置的货架并显示进度。所有已摆货架都需选好品类，且至少一架对应主营商品，然后才进入下一步。餐馆对应饮料架，二手店对应二手转售品架。只对尚未完成首单、且确有货架未配置的适用旧档补回引导，已领取的任务奖励沿用原入账记录。
- 左下任务卡和底栏的「回家睡觉」共用导航流程。角色进门后继续走到床边，再打开睡眠窗口。玩家可睡 8 小时、小睡 2 小时或自行选择起床时间，确认后才开始结算。

## 物价、现金与经营报表

- 快餐均价采用菜单价，烟酒饮料与礼品采用零售参考价，农贸和服装采用标准批发报价。历史报表只用准确日期的样本，口径变更前的报价缺少可比数据时显示「—」。
- 经济简报和现金流水按玩家钱包归集，公司账户流水不参与钱包余额倒算。借款和还款列作融资现金流，内部调拨单列。工作台的玩家收入纳入店长工资、物业租金与已入账分红，退款、借款本金、资产买卖与调拨可在现金流水中核查。
- 自营门店工作台按同一门店范围计算总览、分组和流水明细。店外有销售的日子也会生成营业小结，二手车成交计入销售。
- 托管门店的营业收入、进货成本、工资和店租继续按日保存，关店后仍可查旧简报。旧档已清除的日账无法补回，能识别的缺口显示「记录不全」。

## 核对记录

| 范围 | 结果 |
| --- | --- |
| 存档和账本排查 | 对过 8 份本地存档中的 5,725 条账目与 1,392 条留存顾客付款记录，抽查记录余额一致。公司独立账户和关店历史的问题通过代码追踪确认。 |
| 编译和布局 | 报表及开店改动通过核心、游戏和测试程序集编译。两批代码合并时解决四处冲突。创意工坊改动通过游戏程序集编译，并完成 1920 × 1080 主菜单截图复核。 |
| Windows 包 | `6aed3a23` 加当时本地改动的 Windows x64 包于 23:09 完成，核对了程序头、游戏数据和随包依赖，共 660,329,671 字节。该包早于创意工坊新布局和 `47d67beb` 的新音轨。 |
| 验证范围 | 本轮归档使用编译、存档核对和截图记录。游戏长流程、开场实际听感和回归用例仍待运行验收。 |

## 媒体归档

清理 `output/` 中已移除的开场 CG 样片、旧宣传片预览、v28 剪辑素材和城郊对照副本等十个文件。原始文件可按父提交查阅，引用这些路径的历史文档现指向原提交。正式宣传片仍从原有发布页下载。

- [正式宣传片 v71 发布页](https://github.com/Siyuan-Yu/PCShop/releases/tag/trailer-v71)
- [清理前的输出目录](https://github.com/Siyuan-Yu/PCShop/tree/cc5d84c7442289049c5c9d93f41096718ed9586c/output)

## 逐文件清单

<!-- delivery-manifest -->

本次提交涉及 67 个文件。路径相对于仓库根目录。

| 状态 | 路径 |
| --- | --- |
| 修改 | `Assets/Resources/Localization/gameplay.json` |
| 修改 | `Assets/Resources/Localization/menu.json` |
| 修改 | `Assets/Resources/Localization/shop.json` |
| 修改 | `Assets/Resources/Localization/world.json` |
| 修改 | `Assets/Scripts/Core/Finance/FinanceReport.cs` |
| 修改 | `Assets/Scripts/Core/Finance/Ledger.cs` |
| 修改 | `Assets/Scripts/Core/Finance/LedgerAttribution.cs` |
| 修改 | `Assets/Scripts/Core/Session/BusinessState.cs` |
| 修改 | `Assets/Scripts/Core/Session/CityClimate.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.AssetReports.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Bar.cs.meta` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.BusinessLife.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CompanyControl.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Goods.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.HomeWorkbench.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.PriceReport.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Ventures.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.Growth.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.Opening.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.cs` |
| 修改 | `Assets/Scripts/Core/Shop/ShopSimulation.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/DayNightLighting.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.Music.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Agency.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Assets.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.BarRoom.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CharacterCreator.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityNavigation.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CreativeWorkshop.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.DialogueLayout.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Home.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HomeWorkbenchBusiness.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HomeWorkbenchPages.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.MainMenu.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.OpeningMeal.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Panels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.PriceReport.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ReportDashboard.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Shop.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ShopShelf.cs` |
| 修改 | `Assets/Scripts/Game/UI/Ui.FlatSkin.cs` |
| 修改 | `Assets/Scripts/Game/UI/Ui.IndustrialArt.cs` |
| 修改 | `Assets/Tests/EditMode/BarRoomTests.cs.meta` |
| 修改 | `Assets/Tests/EditMode/CityFinanceTests.cs` |
| 修改 | `Assets/Tests/EditMode/HomeSleepNavigationTests.cs` |
| 修改 | `Assets/Tests/EditMode/UiCleanupTests.cs` |
| 修改 | `docs/00-overview.md` |
| 修改 | `docs/150-current-gameplay-and-neighborhood-ui-2026-11-23.md` |
| 修改 | `docs/171-art-experiment-handoff-2026-11-30.md` |
| 修改 | `docs/172-workspace-changes-2026-11-30.md` |
| 修改 | `docs/184-main-delivery-2026-12-02.md` |
| 修改 | `docs/186-main-delivery-2026-12-02.md` |
| 新增 | `docs/188-main-delivery-2026-12-02.md` |
| 新增 | `docs/art-direction/implemented/main-delivery-20261202/menu-workshop.png` |
| 修改 | `docs/audio/开场CG配乐说明.md` |
| 修改 | `docs/steam-trailer-v28.md` |
| 移除 | `output/art-concepts/2026-11-03-ten-styles/prompts.json` |
| 移除 | `output/opening-cg-preview/opening-cg-v01.mp4` |
| 移除 | `output/opening-cg-preview/opening-cg-v02.mp4` |
| 移除 | `output/restaurant-counter-preview/session-path.txt` |
| 移除 | `output/steam-trailer-preview/PETSHOP-v71-情绪配乐版-2560x1440.mp4` |
| 移除 | `output/steam-trailer-sources/v28-城市生活与航拍.zip` |
| 移除 | `output/steam-trailer-sources/v28-门店经营与剪辑.zip` |
| 移除 | `output/城郊草色实机对照/城郊各地同机位.jpg` |
| 移除 | `output/城郊草色实机对照/日光与草色分项对照.jpg` |
| 移除 | `output/城郊草色实机对照/旧居街同机位.jpg` |
