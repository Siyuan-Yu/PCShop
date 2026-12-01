# 2026 年 12 月 2 日主分支交付

本次以主分支 `7d674325` 为基线，汇总主工程工作区中的源码、Unity 资源和导入设置、测试代码、制作工具、预览与宣传片素材，以及相应的文档更新。上轮房源地图、四区和全物件修订仍可查阅 [12 月 1 日交付记录](179-complete-delivery-2026-12-01.md)。

## 角色、住处和通勤

- 创建角色使用定稿背景。暖色墙面、绿色墙裙、地砖、窗帘和矮凳铺满取景，实时角色保持可旋转、可切面部近景，脚下有接触阴影。[背景定稿](art-direction/concept/characters-3d/creator-dressing-room-approved.png)
- 家中衣柜可换衣服，也可打开「重新捏脸」。编辑时用当前服装预览，保存发型、眉眼、脸型、肤色及发色。角色姓名和已购买服装保留，取消时放弃编辑草稿。
- 「回家睡觉」保留目标住处直到抵达，进门继续走到床边并自动睡八小时。外出、已在回家路上和已到家共用同一入口。存读档会恢复有效的回家睡觉请求，手动接管或改目的地会取消该请求。上床、躺下和起床时，裙装使用适配卧姿的显示处理。
- 地铁从车站选站后，先播放黑底转场。进度卡沿用休息界面的视觉，地铁图标随进度从左向右移动，到站后再显露场景。票价、运营时间、目的站和片区通行条件在出发前检查。
- 街景地点名称和招租牌允许右键拖动镜头。角色交谈可利用城区与店内人物的位置显示场景反馈。

## 经营、地图和界面

- 中介为延期交房的房源显示独立醒目的提示卡。选房结算、签约和已签待交房状态均明确展示交房时间、计租起点和可进店时间。
- 统一 HUD、常用按钮、页签、卡片、下拉选项以及列表文字的字号、字重、层级和对比度。仍沿用现有 Noto 字体及签名字体体系。这次更新了部分字体的 Unity 导入元数据与通用界面规范。[界面与字体规范](art-direction/STYLE_GUIDE.md) · [字体许可与来源](asset-log.md#2026-12-01-游戏字体与商用授权)
- 家具城、零售、批发、网购和员工采购清单的商品图标与名称可左键查看详情。详情随商品类型展示用途、价格、重量、起订量和适用条件。数量与购物车采用局部更新，保留滚动位置，减少反复操作时的闪动。
- 修整数量栏、定期采购、购物车和货架选择按钮。「最大」「按日买满」「移出」与选中状态各自留有显示空间。货架品类的名称、库存和陈列状态同列展示。应用商店以统一列宽对齐最后一行的「打开」按钮。
- 各店型在「本店岗位」和开店任务里使用同一份岗位数据，逐行标注必需或可选并说明职责。服装店的收银员、进货员为必需，销售员为可选。餐厅缺冰箱、冰箱无货和缺指定食材使用各自的提示。

## 直播、证券和赛事

- 直播间的礼物区使用六档卡片，价格依次为 ¥10、¥50、¥100、¥500、¥1,000、¥5,000。每档使用对应图标。送礼成功时同步更新主播反馈、弹幕、动画和音效，特效强度随档位变化。[礼物参考与资源](art-direction/concept/直播间送礼物-20261202/)
- 证券「走势图」同屏叠加个股曲线和图例。支持价格、涨跌幅、今日、近 7 日和近 30 日，以及全部或仅持仓筛选。单股可切换 K 线，鼠标悬停显示同一时刻各股的报价和变化。股市大涨与大跌的游戏插图和宣传片原图同步更新。
- 五人制足球增加随速度变化的步态和夺冠集合、举臂动作。冠军片包含足球奖杯台和赛车车轮运动。采样、碰撞和赛果反馈接入对应玩法状态。

## Steam 成就

- 首发 100 项，分为容易 36 项、进阶 36 项、稀有 28 项。项目包含解锁规则、旧档补认、存档记录、游戏内页面以及 Steam Windows x64 同步逻辑。
- 随工程交付 200 张彩色及灰度徽章、徽章总览、简中和英文导入表，以及可根据同一套运行时定义重导出的脚本。[完整成就与达成条件](steam-achievements/首发成就明细.md) · [徽章、导入与客户端配置](steam-achievements/README.md)
- 游戏内成就可独立使用。正式 Steam App ID 目前为 `0`，Steamworks 后台导入、发布和实际账号解锁仍待正式 App ID 联调。

## 音乐和音效

- 11 首场景循环曲和 4 段提示音乐已接入。经营与扩张两首曲目按相同的采样位置切换。开张、夺冠和显著的股市涨跌触发提示音乐，循环配乐在 0.3 秒内降到原音量的 35%，并在提示结束后用 1.2 秒恢复。
- 95 个短音效用于界面、交易、家具、休闲、比赛、钓鱼、直播礼物等操作和状态。按钮动作优先播放一条对应反馈。街道、店内、湖边、公园和夜间选用不同环境底声，下雨叠加雨声，室内雨声为室外的 40%。
- Unity 编辑器播放模式的「作弊 → 试听游戏音效」可逐项试听，循环环境声可一键停止。音效触发、分类、冷却和文件名可追溯至清单和生成脚本。[音效清单](audio/音效清单.md) · [音乐和音效来源](audio/音乐来源台账.md)
- 音乐与音效的原始文件分别已在主分支的 `c601f600` 和 `7d674325` 入库。本次提交补充调用、混音、环境声控制、试听和文档。

## 宣传片和项目文件

- [宣传片 v57](../output/steam-trailer-preview/PETSHOP-从这间小店开始-v57.mp4)作为当前预览。v48、v49 和 v50 从当前目录清单移除，旧版本继续可从既有提交查询。
- 两个 v28 ZIP 移到 `output/steam-trailer-sources/`。其中为剪辑用视频、音轨和数据表。相应的说明及项目首页已更新链接。[v28 宣传片素材](steam-trailer-v28.md)
- Windows 游戏包保存在本地。GitHub 主分支接收工程、插件依赖、宣传片素材、文档及相关资源。

## 验证情况

- 音频接入后的 Core、Game 及 EditMode 测试程序集在编辑器编译条件下通过编译，Core 和 Game 也通过播放器编译条件的检查。
- 静态核对了 15 个 Ogg 文件、95 个短音效和 6 条环境声的名称、格式和导入元数据。经营与扩张曲均为 3,681,391 个采样。短音效编目与运行时调用逐项对应。
- Steam 插件签名和 SHA-256 已复核。两份宣传片 ZIP 已检查目录条目。提交前核对文件清单、Git 差异及发布包范围。
- Unity 用例随工程交付。实机混音、循环接缝、Steam 后台解锁及本次界面改动的游戏内表现仍待验证。

## 逐文件清单

清单以 `7d674325` 为基线。移动文件同时列出原路径的移除和新路径的新增。

共 385 个路径，新增 263 项，修改 117 项，移除 5 项。

### 编辑器（1 项）

| 状态 | 路径 |
| --- | --- |
| 修改 | `Assets/Editor/CityMainPlaySmoke.cs` |

### Steam 插件（3 项）

| 状态 | 路径 |
| --- | --- |
| 新增 | `Assets/Plugins/Steam.meta` |
| 新增 | `Assets/Plugins/Steam/steam_api64.dll` |
| 新增 | `Assets/Plugins/Steam/steam_api64.dll.meta` |

### Unity 资源和导入设置（22 项）

| 状态 | 路径 |
| --- | --- |
| 新增 | `Assets/Resources/Characters/CreatorDressingRoom.png` |
| 新增 | `Assets/Resources/Characters/CreatorDressingRoom.png.meta` |
| 修改 | `Assets/Resources/EventCg/event_stock_crash.jpg` |
| 修改 | `Assets/Resources/EventCg/event_stock_surge.jpg` |
| 修改 | `Assets/Resources/Fonts/NotoSansCJKjp-Regular.otf.meta` |
| 修改 | `Assets/Resources/Fonts/NotoSansCJKsc-Regular.otf.meta` |
| 修改 | `Assets/Resources/Fonts/NotoSansSymbols2-Regular.ttf.meta` |
| 新增 | `Assets/Resources/KolStudio/Gifts.meta` |
| 新增 | `Assets/Resources/KolStudio/Gifts/kol_gift_1_cheer.png` |
| 新增 | `Assets/Resources/KolStudio/Gifts/kol_gift_1_cheer.png.meta` |
| 新增 | `Assets/Resources/KolStudio/Gifts/kol_gift_2_tea.png` |
| 新增 | `Assets/Resources/KolStudio/Gifts/kol_gift_2_tea.png.meta` |
| 新增 | `Assets/Resources/KolStudio/Gifts/kol_gift_3_light.png` |
| 新增 | `Assets/Resources/KolStudio/Gifts/kol_gift_3_light.png.meta` |
| 新增 | `Assets/Resources/KolStudio/Gifts/kol_gift_4_bouquet.png` |
| 新增 | `Assets/Resources/KolStudio/Gifts/kol_gift_4_bouquet.png.meta` |
| 新增 | `Assets/Resources/KolStudio/Gifts/kol_gift_5_box.png` |
| 新增 | `Assets/Resources/KolStudio/Gifts/kol_gift_5_box.png.meta` |
| 新增 | `Assets/Resources/KolStudio/Gifts/kol_gift_6_firework.png` |
| 新增 | `Assets/Resources/KolStudio/Gifts/kol_gift_6_firework.png.meta` |
| 新增 | `Assets/Resources/SteamAchievementsAppId.txt` |
| 新增 | `Assets/Resources/SteamAchievementsAppId.txt.meta` |

### 核心玩法代码（31 项）

| 状态 | 路径 |
| --- | --- |
| 修改 | `Assets/Scripts/Core/Finance/Ledger.cs` |
| 新增 | `Assets/Scripts/Core/Session/AchievementCatalog.cs` |
| 新增 | `Assets/Scripts/Core/Session/AchievementCatalog.cs.meta` |
| 新增 | `Assets/Scripts/Core/Session/GameSession.Achievements.cs` |
| 新增 | `Assets/Scripts/Core/Session/GameSession.Achievements.cs.meta` |
| 新增 | `Assets/Scripts/Core/Session/GameSession.Audio.cs` |
| 新增 | `Assets/Scripts/Core/Session/GameSession.Audio.cs.meta` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Cheats.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityActivities.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.EmployeeAssignments.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Home.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.KolStreaming.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.LeisureGames.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Life.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.OldMarketHunt.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.PetBoarding.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Realty.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Romance.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Save.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Shop.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Shops.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.StockMarket.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Travel.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Workforce.cs` |
| 新增 | `Assets/Scripts/Core/Session/KolGiftCatalog.cs` |
| 新增 | `Assets/Scripts/Core/Session/KolGiftCatalog.cs.meta` |
| 修改 | `Assets/Scripts/Core/Session/LeisureBilliards.cs` |
| 修改 | `Assets/Scripts/Core/Session/LeisureMachines.cs` |
| 修改 | `Assets/Scripts/Core/Session/PlayerIdentity.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.Opening.cs` |
| 修改 | `Assets/Scripts/Core/Session/SaveData.CityLife.cs` |

### 场景与运行时代码（27 项）

| 状态 | 路径 |
| --- | --- |
| 修改 | `Assets/Scripts/Game/Runtime/AvatarPreview.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/ChampionshipFilm.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/FigureMotion.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/FiveAsidePitch.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/GameController.Ambience.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/GameController.Ambience.cs.meta` |
| 新增 | `Assets/Scripts/Game/Runtime/GameController.Audio.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/GameController.Audio.cs.meta` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.CityLife.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.FiveAside.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.Music.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/GameController.MusicStinger.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/GameController.MusicStinger.cs.meta` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.OnsitePlay.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.Placement.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.Racing.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/HomeRoomView.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/PlayerCharacterModel.Creator.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/PlayerCharacterModel.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/ShopInteriorView.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/ShopInteriorView.Interactions.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/ShopInteriorView.RestaurantWork.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/SoundFx.Catalog.g.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/SoundFx.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/SteamAchievementSync.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/SteamAchievementSync.cs.meta` |

### 游戏界面代码（68 项）

| 状态 | 路径 |
| --- | --- |
| 修改 | `Assets/Scripts/Game/UI/ActivityProgress.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.Achievements.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.Achievements.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Agency.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.AgencyMap.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Ambient.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Amusement.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.AudioPreview.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.AudioPreview.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Business.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Cart.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CartSide.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CharacterCreator.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Cheats.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityClothing.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityLifePanels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityNavigation.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Employees.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Fishing.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.FiveAside.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.FurnitureBuyback.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Home.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HomeWorkbench.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HomeWorkbenchKit.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HudSlim.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.KolGiftFx.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.KolGiftFx.cs.meta` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.KolGifts.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.KolGifts.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.KolViewer.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.LeisureGames.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Loans.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.MainMenu.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.MonthCalendar.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Motion.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Npc.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.OnlineParcels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.OnsitePlay.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Panels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Phone.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ProductLabels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.PropertyContract.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.PropertyRentals.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Quantities.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Quests.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Racing.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Retail.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Shop.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ShopShelf.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.SleepBanner.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.SpecialBusinesses.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.SportSeasons.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.StockCharts.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.StockCharts.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.StockPhone.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Tip.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Wholesale.cs` |
| 新增 | `Assets/Scripts/Game/UI/KolGiftParticles.cs` |
| 新增 | `Assets/Scripts/Game/UI/KolGiftParticles.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/ScratchTicketGraphic.cs` |
| 修改 | `Assets/Scripts/Game/UI/StockPriceGraphic.cs` |
| 新增 | `Assets/Scripts/Game/UI/StockPriceGraphic.Market.cs` |
| 新增 | `Assets/Scripts/Game/UI/StockPriceGraphic.Market.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/Ui.cs` |
| 修改 | `Assets/Scripts/Game/UI/Ui.FlatSkin.cs` |
| 修改 | `Assets/Scripts/Game/UI/Ui.IndustrialArt.cs` |
| 修改 | `Assets/Scripts/Game/UI/UiFx.cs` |

### 测试代码（4 项）

| 状态 | 路径 |
| --- | --- |
| 修改 | `Assets/Tests/EditMode/HomeSleepNavigationTests.cs` |
| 新增 | `Assets/Tests/EditMode/MusicResourceTests.cs` |
| 新增 | `Assets/Tests/EditMode/MusicResourceTests.cs.meta` |
| 修改 | `Assets/Tests/EditMode/UiCleanupTests.cs` |

### 美术规范、定稿与评审资源（4 项）

| 状态 | 路径 |
| --- | --- |
| 新增 | `docs/art-direction/concept/characters-3d/creator-dressing-room-approved.png` |
| 修改 | `docs/art-direction/implemented/股市涨跌宣传片CG/大涨.png` |
| 修改 | `docs/art-direction/implemented/股市涨跌宣传片CG/大跌.png` |
| 修改 | `docs/art-direction/STYLE_GUIDE.md` |

### 音频文档（1 项）

| 状态 | 路径 |
| --- | --- |
| 修改 | `docs/audio/音效清单.md` |

### Steam 成就文档、导入表和徽章（205 项）

| 状态 | 路径 |
| --- | --- |
| 新增 | `docs/steam-achievements/achievements-definitions.csv` |
| 新增 | `docs/steam-achievements/achievements-localization.csv` |
| 新增 | `docs/steam-achievements/icons/ACH_BANK_INTEREST_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_BANK_INTEREST_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_BRAND_LEVEL_2_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_BRAND_LEVEL_2_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_BRAND_LEVEL_3_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_BRAND_LEVEL_3_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_CAT_AND_DOG_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_CAT_AND_DOG_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_COMMUNITY_DISTRICT_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_COMMUNITY_DISTRICT_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_DEBT_CLEARED_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_DEBT_CLEARED_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_DIRECT_SUPPLY_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_DIRECT_SUPPLY_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_DUAL_CHAMPION_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_DUAL_CHAMPION_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_E_BIKE_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_E_BIKE_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_ENTERPRISE_CONTRACT_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_ENTERPRISE_CONTRACT_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_EXPO_ORDERS_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_EXPO_ORDERS_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_AMBASSADOR_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_AMBASSADOR_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_BRAND_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_BRAND_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_CAR_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_CAR_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_COUNTER_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_COUNTER_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_DEPOSIT_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_DEPOSIT_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_DIVIDEND_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_DIVIDEND_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_EQUITY_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_EQUITY_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_EXPO_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_EXPO_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_FISH_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_FISH_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_FOLLOW_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_FOLLOW_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_HIRE_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_HIRE_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_IPO_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_IPO_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_LEASE_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_LEASE_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_MEAL_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_MEAL_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_METRO_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_METRO_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_MODEL_JOB_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_MODEL_JOB_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_OUTING_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_OUTING_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_PACHINKO_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_PACHINKO_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_PC_ORDER_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_PC_ORDER_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_PET_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_PET_SETTLEMENT_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_PET_SETTLEMENT_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_PET_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_PRICE_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_PRICE_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_RESTAURANT_ORDER_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_RESTAURANT_ORDER_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_SALE_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_SALE_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_STOCK_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_STOCK_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_STREAM_GIFT_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_STREAM_GIFT_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_WAGE_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIRST_WAGE_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FISH_100_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FISH_100_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FISH_25_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FISH_25_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FISH_SALE_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FISH_SALE_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIVE_SHOPS_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FIVE_SHOPS_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FOOTBALL_CHAMPION_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FOOTBALL_CHAMPION_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FOOTBALL_HAT_TRICK_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FOOTBALL_HAT_TRICK_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FOOTBALL_TEAM_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FOOTBALL_TEAM_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FOOTBALL_WIN_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FOOTBALL_WIN_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FULL_NIGHT_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_FULL_NIGHT_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_GARAGE_FIVE_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_GARAGE_FIVE_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_GARDEN_DISTRICT_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_GARDEN_DISTRICT_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_HOME_OWNER_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_HOME_OWNER_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_HOME_WORKBENCH_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_HOME_WORKBENCH_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_INDUSTRIAL_PARK_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_INDUSTRIAL_PARK_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_MANAGED_BRANCH_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_MANAGED_BRANCH_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_MEAL_DELIVERY_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_MEAL_DELIVERY_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_MODEL_JOBS_25_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_MODEL_JOBS_25_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_MONTH_OF_LIFE_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_MONTH_OF_LIFE_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_NET_WORTH_2M_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_NET_WORTH_2M_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_NEW_LOOK_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_NEW_LOOK_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_OLD_GOODS_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_OLD_GOODS_INSPECT_5_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_OLD_GOODS_INSPECT_5_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_OLD_GOODS_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_OLD_MARKET_HUNT_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_OLD_MARKET_HUNT_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_OPENING_TEAM_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_OPENING_TEAM_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_OUTFITS_15_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_OUTFITS_15_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_OUTFITS_5_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_OUTFITS_5_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PACHINKO_20_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PACHINKO_20_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PARK_DISTRICT_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PARK_DISTRICT_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PC_ORDERS_20_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PC_ORDERS_20_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PERFECT_PET_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PERFECT_PET_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PET_FOUR_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PET_FOUR_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PET_HOUSE_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PET_HOUSE_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PET_PLAY_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PET_PLAY_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PET_REVENUE_50K_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PET_REVENUE_50K_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PET_SETTLEMENTS_20_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PET_SETTLEMENTS_20_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PET_SHOP_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_PET_SHOP_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_POKER_10_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_POKER_10_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_QR_PAYMENT_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_QR_PAYMENT_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RACE_CHAMPION_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RACE_CHAMPION_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RACE_FIRST_WIN_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RACE_FIRST_WIN_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RACE_FIVE_WINS_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RACE_FIVE_WINS_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RACE_LICENSE_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RACE_LICENSE_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RACING_UPGRADE_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RACING_UPGRADE_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RELATIONSHIP_STORY_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RELATIONSHIP_STORY_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RESTAURANT_100_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RESTAURANT_100_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RESTAURANT_TIPS_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RESTAURANT_TIPS_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RETAIL_500_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RETAIL_500_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RETAIL_50_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_RETAIL_50_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_REVENUE_100K_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_REVENUE_100K_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_REVENUE_1M_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_REVENUE_1M_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_SALES_DAY_10K_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_SALES_DAY_10K_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_SECOND_SHOP_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_SECOND_SHOP_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_SECONDHAND_SALES_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_SECONDHAND_SALES_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_SHORT_PROFIT_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_SHORT_PROFIT_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_STOCK_REALIZED_50K_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_STOCK_REALIZED_50K_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_STORE_REPUTATION_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_STORE_REPUTATION_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_SUPPLY_TENDER_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_SUPPLY_TENDER_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_TEN_OUTINGS_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_TEN_OUTINGS_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_THIRD_SHOP_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_THIRD_SHOP_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_THREE_SPECIALS_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_THREE_SPECIALS_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_THREE_TRADES_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_THREE_TRADES_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_TWO_HOMES_ACHIEVED.png` |
| 新增 | `docs/steam-achievements/icons/ACH_TWO_HOMES_UNACHIEVED.png` |
| 新增 | `docs/steam-achievements/README.md` |
| 新增 | `docs/steam-achievements/徽章总览.png` |
| 新增 | `docs/steam-achievements/首发成就明细.md` |

### 宣传片成片和剪辑素材（8 项）

| 状态 | 路径 |
| --- | --- |
| 移除 | `output/steam-trailer-preview/PETSHOP-从这间小店开始-v48.mp4` |
| 移除 | `output/steam-trailer-preview/PETSHOP-从这间小店开始-v49.mp4` |
| 移除 | `output/steam-trailer-preview/PETSHOP-从这间小店开始-v50.mp4` |
| 新增 | `output/steam-trailer-preview/PETSHOP-从这间小店开始-v57.mp4` |
| 移除 | `output/steam-trailer-preview/v28-城市生活与航拍.zip` |
| 移除 | `output/steam-trailer-preview/v28-门店经营与剪辑.zip` |
| 新增 | `output/steam-trailer-sources/v28-城市生活与航拍.zip` |
| 新增 | `output/steam-trailer-sources/v28-门店经营与剪辑.zip` |

### 制作工具（2 项）

| 状态 | 路径 |
| --- | --- |
| 修改 | `tools/audio/render_sfx.py` |
| 新增 | `tools/export_steam_achievements.py` |

### 项目说明与交付记录（9 项）

| 状态 | 路径 |
| --- | --- |
| 修改 | `docs/01-roadmap.md` |
| 修改 | `docs/171-art-experiment-handoff-2026-11-30.md` |
| 修改 | `docs/172-workspace-changes-2026-11-30.md` |
| 修改 | `docs/174-workspace-delivery-2026-12-01.md` |
| 修改 | `docs/176-current-content-and-delivery-2026-12-01.md` |
| 修改 | `docs/179-complete-delivery-2026-12-01.md` |
| 新增 | `docs/180-main-delivery-2026-12-02.md` |
| 修改 | `docs/steam-trailer-v28.md` |
| 修改 | `README.md` |
