# 2026 年 12 月 3 日主分支交付

本轮交付涵盖证券教学和股市、酒吧社交、健康、开店与采购界面、存档和活动修复。合入远端 `e3d77300` 的改版方案和 `343b396d` 的八语本地化，并核对两边同时修改的代码。 [上一轮交付](188-main-delivery-2026-12-02.md)

## 证券教学和酒吧

- 智能手机自带「证券」，可查看行情并进行普通买卖。工作日、可用现金、可成交数量及实际持仓继续参与交易核对。做空按历史可用现金达到 ¥1,000,000 开放。旧塔支行仍提供证券教学和柜台入口。
- 玩家在旧塔支行打开证券并完成教学后，排入下一次工作日报价。游戏内报价时间为 10:00、13:00 和 16:00。届时旧同事转来云帆技术服务公司核心项目验收延期的公告，通知中显示实际报价变化，可以直接查看云帆行情。
- 尚未完成证券教学的旧档，若存了待发的开场公告，会按新时机重新排期。旧档已发布的价格和新闻记录继续保留。已学完证券且还未收到公告的旧档会安排下一次有效报价。
- 学完证券且首店已安排收银员时，办理证券的柜员会发来具名邀约，请玩家到街坊酒吧找夏澄聊云帆。玩家答应后，邀约才进入日程。约定日 19:00–22:00 可赴约，过时自动结束。旧档里自动排入且尚未结束的邀约会补发确认消息。到场后找吧台人物「交流物价」，可听到云帆线索并查看行情。 [证券计算](../Assets/Scripts/Core/Session/GameSession.StockMarket.cs) · [酒吧邀约](../Assets/Scripts/Core/Session/GameSession.Bar.cs)

## 门店销量和股市波段

- 每个交易日开盘按行业归集近 30 个完整游戏日的已结算门店销售额。至少有 7 天成交，且销售额超过本地同业月销基准的 25%，估值才开始受到影响。销量达到整月基准时，行业受益公司的估值参考最多上调 16%，直接竞争公司的估值参考最多下调 20%。交易报价仍会受公司消息、市场情绪和涨跌限制影响。
- 模型店的销售带动星桥文创的需求预期，并给纸风车潮玩带来竞争压力。服装、餐饮、电脑、宠物和其他零售店按各自行业关联股票。达到可披露幅度时，证券新闻和公司资料会说明销售额与估值影响。账本记录成交当时的店型，旧档优先按可核对的销售账户匹配。小费单独入账。
- 玩家自家公司上市后，以近 30 日经营净额、可用于经营的现金、供应商债务和实际总股本计算每股估值参考。报价向估值参考逐步调整，公司资料和周报显示对应的经营数字。 [销售归属](../Assets/Scripts/Core/Finance/LedgerAttribution.cs) · [公司估值](../Assets/Scripts/Core/Session/GameSession.Companies.cs)
- 上一次预警满 90 个游戏日，可以根据一组样本股两次连续同向收盘的趋势触发下一轮预警，约第 120 日有兜底。预警后的波段持续 5–10 个交易日，周末暂停计数。模拟以 70% 的概率让波段偏向预警方向，结算时用实际样本报价判断预警是否兑现。
- 预警在证券新闻展示涨跌 CG，合适的游玩状态下同步出现简短屏幕边缘特效和音效。存档保留波段阶段及提醒状态。第一章试玩版的证券仍可交易，长期市场波段用于正式模式。 [行情状态和存档](../Assets/Scripts/Core/Session/StockMarketState.cs) · [证券界面](../Assets/Scripts/Game/UI/GameUi.StockPhone.cs)

## 健康、开店和日常交互

- ¥25 的便宜外卖每餐降低 5 点健康和 5 点健康上限。手动点餐、手机自动点餐和居家工作台托管共用结算规则。睡眠和门诊可在剩余上限内恢复当前健康。健康低于 15 时触发住院，住院结束将上限恢复至 100、当前健康恢复到 80。外卖、个人、工作台及医院界面展示健康上限或损失提示。 [健康和医疗](../Assets/Scripts/Core/Session/GameSession.Life.cs)
- 固定开店选型窗口的高度和底部详情区。详情、营业时间、设施清单和确认按钮都放在同一窗口内，切换店型时更新对应内容。宜居家具城商品行在名称和重量下方展示简介，悬停及点击可继续看完整商品资料。 [开店选型](../Assets/Scripts/Game/UI/GameUi.Agency.cs) · [家具城商品列表](../Assets/Scripts/Game/UI/GameUi.Retail.cs)
- 「归还钱包」在站内使用强调区域。暂停时可点「继续等候」恢复时间。交接条件满足时，优先强调「还给失主」。失主没到时可按任务条件选择服务台。 [站内任务](../Assets/Scripts/Game/UI/GameUi.Panels.cs)

## 存档、活动和验收

- 保存时只记录已有状态。教学任务按实际玩法完成，保存操作不会再触发任务奖励。经营回归中的直供、装机与企业履约断言计入实际结算的一次性奖励。
- 篮球课、高尔夫课等指定主持人服务在对方已到场且正在等候本次预约时可通行并开课。自动导航、门口和入场用同一套条件，普通顾客继续按场所值班和营业规则入场。
- 桥东赛道的岛岸纵深从 172.5 米增至 180 米，恢复路侧余量。路线、道路宽度和圈长沿用原规格。更新赛车场地、赛道修订及自助入口相关断言。
- 实机巡检脚本沿用当前管理窗口、工作台返回按钮和公司治理入口。此前测试快照运行了 2,001 项广回归，最新专项 287 项通过。实际 UI 巡检 65 项通过，留存 21 张截图。详细失败口径、仍待复核的开店步骤和两小时体验建议见原报告。 [首两小时体验与回归报告](first-two-hours-playtest-2026-12-03.md)

### 主线验收存档

两份存档使用独立验收角色「小禾」，原始导出日志记录了档位和当前节点。入库副本与原始导出的 SHA-256 一致。

| 存档 | 当前节点 | 已开放片区 | 下载 |
| --- | --- | --- | --- |
| 验收一 · 旧塔到桥东 | `community.intro`，第一章引荐 | 旧塔 | [存档 JSON](validation/2026-12-03-main-story/old-tower-to-eastbridge.json) |
| 验收二 · 桥东到林荫里 | `expo.invitation`，第二章展会邀约 | 旧塔、桥东 | [存档 JSON](validation/2026-12-03-main-story/eastbridge-to-shaded-lanes.json) |

Windows 正式版可将下载的文件复制到 `%USERPROFILE%\AppData\LocalLow\KnifeStudio\PCShopSell`，用空档位对应的 `saveN.json` 命名，`N` 为 1 至 20。进入「加载存档」，选择标题为「验收一」或「验收二」的存档。 [档位读取规则](../Assets/Scripts/Game/Runtime/SaveStore.cs)

## 远端交付和验证范围

- 八语本地化覆盖开场字幕、剧情、人物、事件、经营界面、场所玩法、Steam 成就等既有内容。六处文件冲突已同时保留玩法规则和现有翻译入口。本轮新增的部分剧情和提示文案仍待逐语验收。 [本地化的覆盖与实机记录](185-game-localization-2026-12-02.md)
- 居家工作台和经营门店统一改版的方案及概念图已随远端提交入库。本轮实际界面改动见上文。 [居家工作台方案](art-direction/居家工作台-评估与改版方案.md) · [经营门店方案](art-direction/经营门店-需求与改版方案.md)
- 合并后核心、游戏、编辑器和 EditMode 测试程序集均编译通过，并核对了文档链接、存档哈希以及 Git 差异。本轮上传未重新运行 Unity 测试或生成发布包。实机体验和回归数字对应各自的原始运行快照。

## 逐文件清单

<!-- delivery-manifest -->

本次本地提交涉及 55 个文件。路径相对于仓库根目录。

| 状态 | 路径 |
| --- | --- |
| 修改 | `Assets/Scripts/Core/Finance/Ledger.cs` |
| 修改 | `Assets/Scripts/Core/Finance/LedgerAttribution.cs` |
| 修改 | `Assets/Scripts/Core/Session/CityAssets.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Bar.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityActivities.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityAssets.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityFinance.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Companies.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Events.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Home.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.HomeWorkbench.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Life.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.MarketTalk.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Save.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Steer.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.StockMarket.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.VenueBusiness.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Visits.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.Growth.cs` |
| 修改 | `Assets/Scripts/Core/Session/RacingCatalog.cs` |
| 修改 | `Assets/Scripts/Core/Session/SaveData.CityFinance.cs` |
| 修改 | `Assets/Scripts/Core/Session/SaveData.CityLife.cs` |
| 修改 | `Assets/Scripts/Core/Session/SaveData.cs` |
| 修改 | `Assets/Scripts/Core/Session/StockMarketState.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Agency.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CartSide.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Food.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Home.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HomeWorkbench.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HomeWorkbenchBusiness.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.MonthCalendar.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Npc.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Panels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Retail.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.StockPhone.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.UpcomingSchedule.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.cs` |
| 修改 | `Assets/Tests/EditMode/BankTests.cs` |
| 修改 | `Assets/Tests/EditMode/BusinessRegressionTests.cs` |
| 修改 | `Assets/Tests/EditMode/CityAssetIntegrationTests.cs` |
| 修改 | `Assets/Tests/EditMode/CityFinanceTests.cs` |
| 修改 | `Assets/Tests/EditMode/CityServiceTests.cs` |
| 修改 | `Assets/Tests/EditMode/CompanyWellbeingRegressionTests.cs` |
| 修改 | `Assets/Tests/EditMode/OnsitePlayTests.cs` |
| 修改 | `Assets/Tests/EditMode/RacingTests.cs` |
| 修改 | `Assets/Tests/EditMode/WorkshopRegressionTests.cs` |
| 修改 | `README.md` |
| 修改 | `docs/00-overview.md` |
| 新增 | `docs/189-main-delivery-2026-12-03.md` |
| 新增 | `docs/first-two-hours-playtest-2026-12-03.md` |
| 新增 | `docs/validation/2026-12-03-main-story/eastbridge-to-shaded-lanes.json` |
| 新增 | `docs/validation/2026-12-03-main-story/old-tower-to-eastbridge.json` |
| 修改 | `tools/qa/QaRuntimeCapture.cs` |
