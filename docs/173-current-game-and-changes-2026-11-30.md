# 青湾市现有玩法与本轮全量修改

2026 年 11 月 30 日，开发分支 `art/experiment`。本轮工作区基线为 `de7af743`。下面先按玩家入口索引现有内容，再列出基线之后的实现、交付画面和逐文件变更。

## 当前游戏内容索引

青湾市按旧塔、桥东、林荫里、云庭四个片区逐步开放。点球去旧塔点球场，篮球和五人制足球去桥东运动场，高尔夫去云庭高尔夫练习场。店名和场馆名以[正式地图配置](../Assets/Resources/Data/city_layout.json)为准。

| 从哪里开始 | 能做什么 | 详细规则与记录 |
| --- | --- | --- |
| 出租屋、街道、中介 | 按四阶段主线开放片区，步行或乘车前往地点，租购房产、布置家具、饮食、休息。室温与睡眠质量计入角色状态。 | [主线与四区晋升](story-and-district-progression.md)、[住宅与家具](172-workspace-changes-2026-11-30.md) |
| 自营店、批发市场、居家工作台 | 租铺、采购、补货、陈列、定价、装机、收银、招聘排班、安排配送与远程经营。电脑、二手、模型、餐馆及宠物用品与代养分别有专属工位或服务。 | [门店与现有玩法](145-current-game-and-store-management-2026-11-19.md)、[员工](155-employee-wellbeing-2026-11-27.md)、[配件库存与工位](172-workspace-changes-2026-11-30.md) |
| 手机、银行、企业服务中心、展会 | 查看股票行情和交易记录，办理借款，管理公司部门、股权、董事会与上市，经营品牌、代言、直播和展位。 | [证券与工作台](171-art-experiment-handoff-2026-11-30.md)、[股权与接管](156-company-equity-and-control-2026-11-27.md)、[部门与上市](152-company-departments-and-enterprise-center-2026-11-23.md) |
| 我的、通讯录、日程、场所接待 | 结识居民、查看关系与回忆、送礼、约见和参加活动。恋爱线有赴约演出与回看，场所支持同行、赞助及结算。 | [人物故事](relationship-stories.md)、[场所与赞助](153-current-gameplay-sponsorship-and-relationships-2026-11-23.md)、[续约与回看](171-art-experiment-handoff-2026-11-30.md) |
| 娱乐场所、体育场、车行与赛场 | 钓鱼、划船、唱歌、看电影、牌室、弹珠店及游乐园项目，桥东投篮、旧塔点球、桥东五人制、云庭高尔夫与分区赛车。 | [场所活动与配送](148-current-gameplay-and-handoff-2026-11-21.md)、[四区室内](art-direction/implemented/四区休闲场所室内-20261130/README.md)、本页下方的运动与赛车操作 |
| 城市日常、事件与剧情 | 经历居民作息、经营与生活事件、街区解锁、巡逻和场景配乐。 | [事件目录](98-random-event-index.md)、[近期试玩改动](170-playtest-followup-2026-11-29.md)、[演出、美术与音乐交接](171-art-experiment-handoff-2026-11-30.md) |

## 地图、通讯录与亲疏圈

顶栏和手机可打开「青湾地图」，键盘 `M` 打开地图，`U` 打开「我的」。地图使用当前城区的场景和地点数据。可以缩放、点建筑查看真实名称、找回玩家位置、预览通行路线和前往选中地点。购物和娱乐场所有分类图标，屋顶标签根据屏幕空间收放，避免遮住相邻建筑。品牌入口移到赛车之后，桥东开放后可用。

通讯录按姓名或身份检索，联系人按工作与身份归入圈子。人物详情集中展示交情、适用的经营优惠、熟人介绍、相处记录及联系操作。人际关系页以玩家为中心，把联系人排进对应的亲疏圈带，支持平移、缩放、全景和点选。人物称号采用「挚友」等中性用语。[地图实现](../Assets/Scripts/Game/UI/GameUi.LakeMap.cs) · [通讯录](../Assets/Scripts/Game/UI/GameUi.Relations.cs) · [亲疏圈](../Assets/Scripts/Game/UI/GameUi.FriendshipOrbit.cs)

[地图前版实拍 · 药房路线](art-direction/implemented/地图社交赛车与场地运动-20261130/湖城地图-药房路线实机.png) · [通讯录-游戏实机](art-direction/implemented/地图社交赛车与场地运动-20261130/通讯录-游戏实机.png) · [亲疏圈-游戏实机](art-direction/implemented/地图社交赛车与场地运动-20261130/亲疏圈-游戏实机.png)

## 赛车与四轮车型

桥东赛道、林荫里竞速场和云庭赛道使用新的闭合路线，场地规模依次递增。路线使用圆弧衔接、直道采样和弯道标记。四轮比赛加入车头追撞、侧面接触、分离和速度反馈，调整转向、抓地、制动及对手驾驶。三条赛道各自有固定改装领跑车，原厂车价不再决定对手上限。整备页能预览部件升级，赛中界面更新名次、计时、仪表和碰撞反馈。[赛道、车辆与改装参数](../Assets/Scripts/Core/Session/RacingCatalog.cs) · [碰撞处理](../Assets/Scripts/Core/Session/RaceSimulation.Contacts.cs)

| 新四轮车型 | 目录价 |
| --- | ---: |
| 众禾·街锋 GT | ¥106,000 |
| 丰野·卡罗 68 | ¥160,000 |
| 本町·思跃 R | ¥285,000 |
| 宝玛 M27 | ¥428,000 |
| 奥笛 R6 | ¥780,000 |
| 奔仕 E62 | ¥990,000 |

六款车同时更新运行时外形、车行目录和车辆头像。赛车专项补入追尾速度传递、静止侧碰分离两项用例。本次归档未运行测试，原厂与改装的争冠差距仍需同车手试跑评估。[桥东赛道前版实拍](art-direction/implemented/地图社交赛车与场地运动-20261130/湖城赛车-社区技术环线赛中实拍.png) · [桥东赛道实景对照](art-direction/implemented/地图社交赛车与场地运动-20261130/湖城赛车-社区技术环线实景对照.png) · [六款四轮车前版实拍](art-direction/implemented/地图社交赛车与场地运动-20261130/湖城赛车-六款虚构品牌四轮样车.png) · [28 米实景改线对照](art-direction/implemented/地图社交赛车与场地运动-20261130/湖城赛车-28米实景改线对照.png)

## 场地运动

| 地点与项目 | 入场后能做什么 |
| --- | --- |
| 桥东运动场 · 自由投篮 | 实景购票与选场次，进入篮球镜头后瞄准、蓄力投篮，可提前结算。 |
| 旧塔点球场 · 足球点球 | 选择五球练习，鼠标或左右方向瞄准，按住蓄力再松开射门。玩家、门将、球网和结果同场显示。 |
| 云庭高尔夫练习场 | 选杆、调整方向与蓄力，在打席看目标旗和距离板，球飞出后镜头跟到落点。 |
| 游乐园 · 投圈 | 从接待处进摊位，在实景中投圈，按剩余次数和命中结果结算。 |
| 桥东运动场 · 五人制足球 | 到场选「五人制足球 → 上场比赛」。免费友谊赛，40 × 22 米，每队四名场上球员与一名门将。每半场两分钟，中场交换方向，完整比赛计入 30 游戏分钟。 |

五人制使用 `WASD` 或方向键移动，`Shift` 冲刺，`Tab` 切人。进攻时 `J` 短传、`K` 直塞、空格蓄力松开射门。防守时 `J` 伸脚抢断、`K` 铲球、按住空格侧身跟防。冲刺会把球趟远，断下的球可继续争抢。比赛处理球门柱和横梁反弹、门将扑救、进球、任意球、边线球、角球与球门球。记分牌显示半场、方向与剩余时间，雷达标出球员和足球。暂停可继续或提前结束，终场展示比分、射门、扑救与计入时间。[比赛逻辑](../Assets/Scripts/Game/Runtime/FiveAsideMatch.cs) · [球场与镜头](../Assets/Scripts/Game/Runtime/FiveAsidePitch.cs)

五人制的早期实拍在林荫里健身场录制。当时脚本驱动打完两半场，青队 4–1 橙队，也走通了暂停、继续、提前结束及回到报名场地。当前入口在桥东运动场。连续实机动图长 15 秒。键盘操控的主观手感待真人试玩。[场内互动-四项实机流程](art-direction/implemented/地图社交赛车与场地运动-20261130/场内互动-四项实机流程.jpg) · [五人制前版报名入口](art-direction/implemented/地图社交赛车与场地运动-20261130/公园五人足球-报名入口.jpg) · [五人制前版比赛实拍](art-direction/implemented/地图社交赛车与场地运动-20261130/公园五人足球-比赛实机.jpg) · [五人制前版终场结算](art-direction/implemented/地图社交赛车与场地运动-20261130/公园五人足球-终场结算.jpg) · [五人制前版连续实拍](art-direction/implemented/地图社交赛车与场地运动-20261130/公园五人足球-连续实机.webp)

场地与动作设计稿见 [五人制足球-传抢铲射动作设计](art-direction/implemented/地图社交赛车与场地运动-20261130/五人制足球-传抢铲射动作设计.jpg) · [五人制早期场地与比赛视角](art-direction/implemented/地图社交赛车与场地运动-20261130/五人制足球-公园赛场与比赛视角.jpg) · [运动场实景概念-篮球](art-direction/implemented/地图社交赛车与场地运动-20261130/运动场实景概念-篮球.png) · [运动场实景概念-足球点球](art-direction/implemented/地图社交赛车与场地运动-20261130/运动场实景概念-足球点球.png) · [运动场实景概念-高尔夫](art-direction/implemented/地图社交赛车与场地运动-20261130/运动场实景概念-高尔夫.png) · [运动场实景概念-投圈](art-direction/implemented/地图社交赛车与场地运动-20261130/运动场实景概念-投圈.png)

## 餐馆、家具、商品与制作工具

餐馆把炒锅、备料台面和集烟罩合成一件炒灶，移除独立加工台与传菜台及其图标目录项。灶台占地、厨师寻路、操作面站位、锅铲握姿与炒菜动作一起更新。载入旧布局时重新检查灶台占地，无法重新摆放时收回家具并处理关联订单。[餐馆工位逻辑](../Assets/Scripts/Core/Session/GameSession.RestaurantWork.cs) · [炒灶定稿](art-direction/concept/餐馆一体炒灶-20261130/设计说明.md)

模型更新覆盖床、桌凳、窗帘、大小冰箱、空调、沙发与绿植，也覆盖熟食、生鲜鱼肉蔬菜、宠物用品、模型套件、二手商品和旧物。同步调整模型导入、物件实际摆放、货架展示、图标裁切配置和角色锅铲握持资源。制作工具包含家具结构、商品细节、一体灶网格及握铲手形生成脚本。[正式物件图册与编号](art-direction/implemented/全物件建模实机-20261130/README.md) · [美术规范](art-direction/STYLE_GUIDE.md) · [模型制作脚本](../tools/art)

归档时从工程移出四批阶段性物件复核，共 96 张 JPG、2 个 GIF 和 3 个仅服务于这些图片的 HTML 对照页。初版 195 项物件图册保留原编号；其中 001、012 已撤下，当前灶台以本页的定稿和运行时资源为准。

## 宣传片与验证范围

v28 主片、短片、航拍及两个素材分包可从[宣传片交接](steam-trailer-v28.md)打开。已按文件名和解压后内容的 SHA-256 核对，本地总包内的 44 个条目与仓库两个分包的合集完全相同。本次交付为工程源码、正式资产、定稿与文档。既有测试和构建记录保留各自的日期，本次文档整理没有生成新安装包。

## 本轮逐文件清单

相对基线共 165 个文件变更，其中新增 68、修改 93、移除 4。路径均以工程根目录为起点。

### Assets

| 变更 | 文件 |
| --- | --- |
| 修改 | `Assets/Editor/GameSceneBuilder.cs` |
| 修改 | `Assets/Editor/ScenePropImporter.cs` |
| 新增 | `Assets/Resources/Characters/PlayerB-SpatulaHand.bytes` |
| 新增 | `Assets/Resources/Characters/PlayerB-SpatulaHand.bytes.meta` |
| 修改 | `Assets/Resources/ItemPortraits/catalog.json` |
| 修改 | `Assets/Resources/SceneProps/aircon_large.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/bed_board.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/bed_good.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/bed_spring.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/curtain.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/desk.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/fast_burger.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/fast_chicken.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/fast_rice.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/flower_lily.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/fridge.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/fridge_small.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_garden_greenhouse.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_rainbot_courier.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_rainbot_repairer.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_starlight_rover.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_starlight_tower.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/oldmarket_camera.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/oldmarket_jazz.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/oldmarket_speaker.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/pet_ball.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/pet_mid_bowl.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/pet_mid_brush.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/pet_treat.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/pet_wand.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/plant.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_bream.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_silver_carp.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_pork.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_veg.pcmodel` |
| 移除 | `Assets/Resources/SceneProps/restaurant_pass.pcmodel` |
| 移除 | `Assets/Resources/SceneProps/restaurant_pass.pcmodel.meta` |
| 移除 | `Assets/Resources/SceneProps/restaurant_prep.pcmodel` |
| 移除 | `Assets/Resources/SceneProps/restaurant_prep.pcmodel.meta` |
| 修改 | `Assets/Resources/SceneProps/restaurant_stove.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/shop_poster.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/shop_sofa.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/sofa.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/stool.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/table_cooker.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/used_4.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/used_5.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/used_6.pcmodel` |
| 新增 | `Assets/Resources/VehiclePortraits/c_68.png` |
| 新增 | `Assets/Resources/VehiclePortraits/c_68.png.meta` |
| 新增 | `Assets/Resources/VehiclePortraits/c_gt62.png` |
| 新增 | `Assets/Resources/VehiclePortraits/c_gt62.png.meta` |
| 新增 | `Assets/Resources/VehiclePortraits/c_k27.png` |
| 新增 | `Assets/Resources/VehiclePortraits/c_k27.png.meta` |
| 新增 | `Assets/Resources/VehiclePortraits/c_r6.png` |
| 新增 | `Assets/Resources/VehiclePortraits/c_r6.png.meta` |
| 新增 | `Assets/Resources/VehiclePortraits/c_redr.png` |
| 新增 | `Assets/Resources/VehiclePortraits/c_redr.png.meta` |
| 新增 | `Assets/Resources/VehiclePortraits/c_streetgt.png` |
| 新增 | `Assets/Resources/VehiclePortraits/c_streetgt.png.meta` |
| 修改 | `Assets/Scripts/Core/Home/Furniture.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Conversations.cs` |
| 新增 | `Assets/Scripts/Core/Session/GameSession.FiveAside.cs` |
| 新增 | `Assets/Scripts/Core/Session/GameSession.FiveAside.cs.meta` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.KolStreaming.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Racing.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.RacingMeetups.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.RestaurantWork.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Save.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.SpecialBusinesses.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Travel.cs` |
| 修改 | `Assets/Scripts/Core/Session/Npcs.cs` |
| 修改 | `Assets/Scripts/Core/Session/PhoneApps.cs` |
| 新增 | `Assets/Scripts/Core/Session/RaceSimulation.Contacts.cs` |
| 新增 | `Assets/Scripts/Core/Session/RaceSimulation.Contacts.cs.meta` |
| 修改 | `Assets/Scripts/Core/Session/RaceSimulation.cs` |
| 修改 | `Assets/Scripts/Core/Session/RacingCatalog.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/AmusementParkView.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/BakedCityMap.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/FigureMotion.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/FiveAsideMatch.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/FiveAsideMatch.cs.meta` |
| 新增 | `Assets/Scripts/Game/Runtime/FiveAsidePitch.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/FiveAsidePitch.cs.meta` |
| 修改 | `Assets/Scripts/Game/Runtime/FootballPenaltyView.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/FurnitureVisuals.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/GameController.FiveAside.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/GameController.FiveAside.cs.meta` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.OnsitePlay.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.Racing.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/GameController.SportGrounds.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/GameController.SportGrounds.cs.meta` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/LeisureGrounds.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/PlayerCharacterModel.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/RaceTrackView.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/SceneProductArt.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/ShopInteriorView.RestaurantWork.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/ShopInteriorView.SpecialBusinesses.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/SoundFx.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/VehiclePropArt.Passenger.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/VehiclePropArt.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/WorldViews.cs` |
| 修改 | `Assets/Scripts/Game/UI/AgencyStreetMap.cs` |
| 新增 | `Assets/Scripts/Game/UI/FriendshipOrbitView.cs` |
| 新增 | `Assets/Scripts/Game/UI/FriendshipOrbitView.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Amusement.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.FiveAside.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.FiveAside.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.FootballPenalty.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.FriendshipOrbit.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.FriendshipOrbit.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Home.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HudSlim.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.LakeMap.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.LakeMap.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.OnsitePlay.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Phone.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Racing.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Relations.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.SportPractice.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.SportPractice.cs.meta` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.SportTicket.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.SportTicket.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.VenueServices.cs` |
| 新增 | `Assets/Scripts/Game/UI/RaceInstrumentGraphic.cs` |
| 新增 | `Assets/Scripts/Game/UI/RaceInstrumentGraphic.cs.meta` |
| 新增 | `Assets/Scripts/Game/UI/RaceTimingPlate.cs` |
| 新增 | `Assets/Scripts/Game/UI/RaceTimingPlate.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/Ui.IndustrialArt.cs` |
| 修改 | `Assets/Tests/EditMode/RacingTests.cs` |

### docs

| 变更 | 文件 |
| --- | --- |
| 修改 | `docs/10-current-content.md` |
| 新增 | `docs/173-current-game-and-changes-2026-11-30.md` |
| 修改 | `docs/art-direction/STYLE_GUIDE.md` |
| 新增 | `docs/art-direction/concept/餐馆一体炒灶-20261130/一体式炒灶概念.png` |
| 新增 | `docs/art-direction/concept/餐馆一体炒灶-20261130/设计说明.md` |
| 修改 | `docs/art-direction/implemented/全物件建模实机-20261130/README.md` |
| 修改 | `docs/art-direction/implemented/全物件建模实机-20261130/实机对照.html` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/五人制足球-传抢铲射动作设计.jpg` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/五人制足球-公园赛场与比赛视角.jpg` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/亲疏圈-游戏实机.png` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/公园五人足球-报名入口.jpg` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/公园五人足球-比赛实机.jpg` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/公园五人足球-终场结算.jpg` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/公园五人足球-连续实机.webp` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/场内互动-四项实机流程.jpg` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/湖城地图-药房路线实机.png` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/湖城赛车-28米实景改线对照.png` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/湖城赛车-六款虚构品牌四轮样车.png` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/湖城赛车-社区技术环线实景对照.png` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/湖城赛车-社区技术环线赛中实拍.png` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/运动场实景概念-投圈.png` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/运动场实景概念-篮球.png` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/运动场实景概念-足球点球.png` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/运动场实景概念-高尔夫.png` |
| 新增 | `docs/art-direction/implemented/地图社交赛车与场地运动-20261130/通讯录-游戏实机.png` |

### tools

| 变更 | 文件 |
| --- | --- |
| 新增 | `tools/art/build-furniture-structure.py` |
| 新增 | `tools/art/build-prop-details.py` |
| 新增 | `tools/art/kitchen_catalog_models.py` |
| 新增 | `tools/art/scene_prop_mesh.py` |
| 新增 | `tools/art/sculpt_spatula_hand.py` |
| 修改 | `tools/district-art-capture/props/ScenePropReviewOnce.cs` |
| 修改 | `tools/pet-item-art-capture/图标裁切范围.tsv` |

### 工程设置与入口

| 变更 | 文件 |
| --- | --- |
| 修改 | `.gitignore` |
| 修改 | `README.md` |
