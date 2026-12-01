# 2026 年 12 月 1 日全量交付

本次从 `main` 的 `781f25e5` 汇总工作区修改。范围包含工程源码、Unity 资源及元数据、字体许可证、制作工具、评审图、宣传片和新 Windows x64 正式包。

## 玩家体验

- **青湾地图和中介**。共用近俯视视角和「强」调色。商铺地图按建筑主体投影房源轮廓，现租用青绿实线，之后可租用橙色虚线，已租和已购用屋顶徽标。保留街道人流、拖动、缩放、定位、点选以及结算入口。青湾地图、中介商铺和住宅地图都隐藏交警及其巡逻视野。地图仍由实际街景渲染。[设计交接与实现记录](178-agency-map-readability-2026-12-01.md)
- **开场与捏脸**。先播开场 CG，播放结束或长按 Esc 跳过后进入角色创建。全身取景范围约为原来的两倍，切换面部近景和全身时平滑变焦。修整发际线、两侧贴合与发束根部，发型会随脸型变形调整。开场出租屋 CG 合上行李箱并移除地上的鞋。[36 款发型网格对照](art-direction/implemented/角色创建发型贴合-20261201/36款发型网格对照.jpg)
- **开局任务奖励**。从第一顿饭到银行教学，实际发放现金时加入待确认队列。租铺、家具购买、布置、货架设置及首次进货等任务即使先完成后刷新任务卡，也能显示奖励。结算或合同页面关闭后再提示，确认和读档沿用到账、待确认记录。补充了租铺、进货存读档与银行教学交接的回归用例。
- **睡觉黑屏**。睡眠过场独立控制遮罩，并在提前退出时释放窗口和输入。分帧结算异常时退出睡眠遮罩，让原有错误信息可见。补充了启用动效时遮罩独立控制及失败清理的回归用例。
- **春季环境特效**。缩小落叶并收敛颜色，街上落叶只在符合条件的秋季出现。冬季室外飘雪和室内细尘走各自的效果。环境特效检查脚本对应改用秋季晴天。
- **字体与签名**。简中和英文正文使用 Noto Sans CJK SC，日文使用 Noto Sans CJK JP，符号缺字由 Noto Sans Symbols 2 补足。签名按可覆盖字符使用 Caveat、霞鹜文楷轻便版或 Klee One，缺字时回退到正文。街景烘焙保存随包字体，运行时按语言更新。字体来源、版本及 SIL OFL 1.1 授权已登记，声明随包交付。[字体与授权登记](asset-log.md#2026-12-01-游戏字体与商用授权) · [许可证原文](../Assets/StreamingAssets/FontLicenses)
- **全身镜与场景物件**。按 021 号定稿重建镜板、木框、转轴和 A 字支架。共核对 195 个图册编号，31 件重建几何，33 件修整网格与法线，其中 18 种鱼调整上架朝向。模型、贴图制作工具和六张对照图一并归档。[64 件修订清单及对照图](art-direction/implemented/场景物件结构修订-20261201/README.md)
- **收银与排队**。付款演出期间由正在付款的顾客占住收银位，后面顾客延后一格。排队角色近身时限制向前步幅，到位时朝向收银台。已付款顾客优先绕出柜台前方，再走向出口。
- **餐厅与酒吧**。统一吧台高度、座椅和杯子位置，补上拿杯、饮用及放回动作。餐厅桌面补充餐碗与配菜，吃饭时对齐食物位置；餐厅和酒吧用餐镜头隐藏头顶姓名。吧台接待识别「吧台」和「调酒」岗位。
- **足球射手榜**。联赛记录真实比赛进球球员，并为模拟场次记录进球。射手榜显示球员、俱乐部与进球数，同分并列。旧档里没有球员进球数据的历史场次不补算。
- **车辆车轮**。玩家赛车、对手赛车、汽车通勤和出租车的车轮按实际行驶距离旋转。复位、停止移动或换车时重置距离采样，车轮定位到各自的轮轴。

## 视频与发布文件

- [宣传片 v49](../output/steam-trailer-preview/PETSHOP-从这间小店开始-v49.mp4) 更新寄养区、股市六连涨跌、房产购入、赛事榜单和餐厅酒吧镜头。
- [宣传片 v50](../output/steam-trailer-preview/PETSHOP-从这间小店开始-v50.mp4) 在 v49 基础上更新约 00:03 的出租屋 CG。游戏开场引导使用同张图。[当前游戏内容与素材总览](176-current-content-and-delivery-2026-12-01.md)
- Windows x64 正式包使用 Unity 2022.3.6f1 和 `WindowsPlayerBuild.Run`，从交付提交 `937f20f7` 构建。游戏文件夹保存在本地，解包版直接运行 `PCShopSell.exe`。GitHub 发行页保留构建来源与校验记录，已撤下游戏 ZIP。[构建记录](https://github.com/Siyuan-Yu/PCShop/releases/tag/windows-20261201-delivery)

## 验证记录

工程源码与构建输入逐文件对照。游戏内昼夜地图、不同缩放下的房源点击、睡眠和收银动线尚未在这次包里实机复验。Unity 测试用例已随工程交付。

## 逐文件清单

下表相对 `781f25e5` 列出本轮交付的全部项目文件。Windows 游戏文件、工作副本、Unity 缓存与本机构建日志保存在本机。

### 物件模型（64 项）

| 状态 | 路径 |
| --- | --- |
| 修改 | `Assets/Resources/SceneProps/baijiu.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/drink.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/fast_cola.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/fast_combo.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/fast_fries.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/fitting_mirror.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/flower_pot.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/flower_rose.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/flower_sun.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/fruit.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/junk.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_garden_conservatory.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_garden_mushroom.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_garden_sprout.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_harbor_beacon.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_harbor_flagship.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_harbor_skiff.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_harbor_tide.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_rainbot_nightwatch.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_rainbot_workshop.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_starlight_company.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_starlight_lamp.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_starlight_observatory.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/oldmarket_book.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/oldmarket_cassette.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/oldmarket_clock.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/oldmarket_folk.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/oldmarket_pen.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/oldmarket_pocket.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/oldmarket_radio.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/oldmarket_record.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/oldmarket_watch.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/pet_high_bed.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/pet_leash.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/pet_litter.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/poster.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_bass.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_bighead_carp.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_bitterling.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_black_carp.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_carp.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_catfish.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_crucian.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_culter.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_farmed_sturgeon.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_grass_carp.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_loach.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_mandarin.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_snakehead.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_swamp_eel.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_topmouth_gudgeon.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_white_stripe.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_yellow_catfish.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/produce_fish_yellowtail.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/rug.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/shop_dispenser.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/shop_plant.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/soda.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/used_0.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/used_2.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/used_3.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/used_7.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/visit_hamper.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/wine.pcmodel` |

### 工程代码与 Unity 资源（65 项）

| 状态 | 路径 |
| --- | --- |
| 修改 | `Assets/Editor/CityMapBaker.cs` |
| 修改 | `Assets/Editor/GameSceneBuilder.AmbientFxAudit.cs` |
| 修改 | `Assets/Resources/Characters/PlayerHairstyles.bytes` |
| 修改 | `Assets/Resources/EventCg/opening_arrival_v2.png` |
| 新增 | `Assets/Resources/Fonts/Caveat-Regular.ttf` |
| 新增 | `Assets/Resources/Fonts/Caveat-Regular.ttf.meta` |
| 新增 | `Assets/Resources/Fonts/KleeOne-Regular.ttf` |
| 新增 | `Assets/Resources/Fonts/KleeOne-Regular.ttf.meta` |
| 新增 | `Assets/Resources/Fonts/LXGWWenKaiLite-Regular.ttf` |
| 新增 | `Assets/Resources/Fonts/LXGWWenKaiLite-Regular.ttf.meta` |
| 新增 | `Assets/Resources/Fonts/NotoSansCJKjp-Regular.otf` |
| 新增 | `Assets/Resources/Fonts/NotoSansCJKjp-Regular.otf.meta` |
| 修改 | `Assets/Resources/Fonts/NotoSansCJKsc-Regular.otf.meta` |
| 新增 | `Assets/Resources/Fonts/NotoSansSymbols2-Regular.ttf` |
| 新增 | `Assets/Resources/Fonts/NotoSansSymbols2-Regular.ttf.meta` |
| 新增 | `Assets/Resources/Shaders/MapGrade.shader` |
| 新增 | `Assets/Resources/Shaders/MapGrade.shader.meta` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.FiveAside.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.SportSeasons.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.VenueServices.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.Growth.cs` |
| 修改 | `Assets/Scripts/Core/Session/SportSeason.cs` |
| 修改 | `Assets/Scripts/Core/World/LeisureRoomLayout.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/AmbientFx.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/AvatarPreview.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/BakedCityMap.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/CityVenueView.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/CrowdView.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/FigureMotion.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/FiveAsideMatch.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.FiveAside.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/LeisureRoomArt.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/PlayerCharacterModel.Creator.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/PlayerCharacterModel.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/RaceTrackView.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/ShopInteriorView.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/VehiclePropArt.Passenger.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/VehiclePropArt.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/WorldViews.cs` |
| 修改 | `Assets/Scripts/Game/UI/AgencyBuildingGlow.cs` |
| 修改 | `Assets/Scripts/Game/UI/AgencyStreetMap.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.AgencyMap.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CharacterCreator.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Home.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.OpeningCinematic.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Quests.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ResidentialAgency.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.SportSeasons.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.StockPhone.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.cs` |
| 修改 | `Assets/Scripts/Game/UI/Ui.cs` |
| 新增 | `Assets/StreamingAssets/FontLicenses.meta` |
| 新增 | `Assets/StreamingAssets/FontLicenses/Caveat-OFL.txt` |
| 新增 | `Assets/StreamingAssets/FontLicenses/Caveat-OFL.txt.meta` |
| 新增 | `Assets/StreamingAssets/FontLicenses/KleeOne-OFL.txt` |
| 新增 | `Assets/StreamingAssets/FontLicenses/KleeOne-OFL.txt.meta` |
| 新增 | `Assets/StreamingAssets/FontLicenses/LXGWWenKaiLite-OFL.txt` |
| 新增 | `Assets/StreamingAssets/FontLicenses/LXGWWenKaiLite-OFL.txt.meta` |
| 新增 | `Assets/StreamingAssets/FontLicenses/NotoSansCJK-OFL.txt` |
| 新增 | `Assets/StreamingAssets/FontLicenses/NotoSansCJK-OFL.txt.meta` |
| 新增 | `Assets/StreamingAssets/FontLicenses/NotoSansSymbols2-OFL.txt` |
| 新增 | `Assets/StreamingAssets/FontLicenses/NotoSansSymbols2-OFL.txt.meta` |
| 修改 | `Assets/Tests/EditMode/QuestTests.cs` |
| 修改 | `Assets/Tests/EditMode/UiCleanupTests.cs` |

### 说明与美术评审（12 项）

| 状态 | 路径 |
| --- | --- |
| 修改 | `docs/176-current-content-and-delivery-2026-12-01.md` |
| 新增 | `docs/178-agency-map-readability-2026-12-01.md` |
| 新增 | `docs/179-complete-delivery-2026-12-01.md` |
| 新增 | `docs/art-direction/implemented/场景物件结构修订-20261201/README.md` |
| 新增 | `docs/art-direction/implemented/场景物件结构修订-20261201/全身镜定稿与模型对照.jpg` |
| 新增 | `docs/art-direction/implemented/场景物件结构修订-20261201/物件检查-1.jpg` |
| 新增 | `docs/art-direction/implemented/场景物件结构修订-20261201/物件检查-2.jpg` |
| 新增 | `docs/art-direction/implemented/场景物件结构修订-20261201/物件检查-3.jpg` |
| 新增 | `docs/art-direction/implemented/场景物件结构修订-20261201/物件检查-4.jpg` |
| 新增 | `docs/art-direction/implemented/场景物件结构修订-20261201/物件检查-5.jpg` |
| 新增 | `docs/art-direction/implemented/角色创建发型贴合-20261201/36款发型网格对照.jpg` |
| 修改 | `docs/asset-log.md` |

### 宣传片（2 项）

| 状态 | 路径 |
| --- | --- |
| 新增 | `output/steam-trailer-preview/PETSHOP-从这间小店开始-v49.mp4` |
| 新增 | `output/steam-trailer-preview/PETSHOP-从这间小店开始-v50.mp4` |

### 制作工具（4 项）

| 状态 | 路径 |
| --- | --- |
| 修改 | `tools/art/build-prop-details.py` |
| 新增 | `tools/art/catalogue_structure.py` |
| 新增 | `tools/art/refine_catalogue_surfaces.py` |
| 修改 | `tools/bake_creator_hair.py` |
