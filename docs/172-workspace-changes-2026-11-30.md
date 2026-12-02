# 工作区全量变更与交付记录

2026 年 11 月 30 日

本批归档基于 `art/experiment` 的 `1a30fcf6`，包含工作区 512 个文件变更，另新增本记录。GitHub Desktop 截图中的 505 项均在下列清单内，归档期间补入了休闲场所室内美术、配套设备脚本及相关 Unity 元数据。

## 场景物件、工作台与配件经营

- **195 项场景物件**覆盖家具、零售商品、电脑配件、旧物和动态整机。新增 175 个 `.pcmodel` 和对应的 Unity 元数据，其余 20 项使用运行时建模。导入器从资源读取网格、UV 和贴图，家具和货架通过游戏内入口载入。普通家具、二手商品、旧物市场摊位、整机展示和顾客手持使用对应品项的模型。[195 项图文交付与实拍](art-direction/implemented/全物件建模实机-20261130/README.md)
- **货架与宠物代养设施**采用二稿。货架按实际库存逐型号展示商品，显卡可辨认单、双、三风扇。代养区保留三档 4、8、12 个睡位，用横木栏、弯木罩、软窝、喂食与饮水位置区分设施。桌面用工具和设备刻画装机、鉴定、二手修复、喷漆和居家办公五种用途。
- **配件去掉盒装与散件状态**。库存、容量、售价、货架件数、顾客取放、结账、配送、仓储、补货、退货、装机预留及相关订单均以型号为单位。普通配件每件 2 千克，显卡和电源机箱每件 4 千克。旧存档通过累计同型号数量迁移，旧固定价按型号归并。已存订单继续使用原有报价。
- **玩法入口同步**覆盖店内库存与货架、居家工作台远程调价、批发与采购、开店任务与事件、展会、供货合同、经营统计和仓储。更新了现场搭建工具与 35 个回归和辅助文件，新加入旧存档中两种同型号堆叠合并的回归用例。

## 住宅温度、睡眠与提示

- 当前住宅用天气、已摆放的空调或可用风扇估算体感，涵盖可居住的第二住处。空调把体感限制在 20 至 26°C，可用风扇在炎热天气下降低体感。
- 睡眠以 6 小时为结算起点，每 15 分钟采样。持续 2 小时偏冷或偏热会影响压力与心情，硬板床和睡地板会增加不适。持续 4 小时极冷或极热会扣健康。舒适睡眠可降低压力并提升心情，弹簧床和乳胶床垫累积 0.1 和 0.2 点体能进度。体能进度进入存档，居住影响按醒来日防止重复结算。
- 居家面板显示估算室温、体感、设备状态、睡眠影响、精力恢复和体能成长。指标浮层列出原因，支持跟随侧栏定位、箭头与悬停高亮。[住宅结算](../Assets/Scripts/Core/Session/GameSession.CityClimate.cs) · [居家面板](../Assets/Scripts/Game/UI/GameUi.Home.cs)

## 休闲场所、角色站位和预告片

本批之后，四区 18 处室内完成细化，逐处补齐了同机位全景和实际活动中的人物近景。源文件、复拍方法及尚待验收的差异见[室内建模交付记录](art-direction/implemented/四区休闲场所室内-20261130/README.md)。

- **休闲场所**的活动逻辑和场景共用室内坐标。餐厅按桌椅落座，酒吧定位到吧凳，歌房区分麦克风和沙发座位，影院和牌庄使用各自席位。玩家和 NPC 使用对应的朝向与高度，座位动画跟随家具。室内美术还更新了墙地面材质、软装配色、点唱设备、服务台和吧台陈设。[共享室内布局](../Assets/Scripts/Core/World/LeisureRoomLayout.cs) · [场所美术](../Assets/Scripts/Game/Runtime/LeisureRoomArt.cs)
- **美术证据**包含四区 18 个休闲地点的室内概念、两张汇总对照、概念图索引和 7 张街坊歌房、餐厅、酒吧实拍。概念目录包含各地点的底图与活动 CG 对照。[四区场所概念图](art-direction/concept/休闲场所室内概念-2026-11-30/README.md) · [三处场内活动实拍](art-direction/implemented/场内活动复拍-20261130/三处场内对照.jpg)
- **Steam 宣传片 v28。** [从这间小店开始](https://github.com/Siyuan-Yu/PCShop/blob/97fdc5e60738283ed10775a092b9d54deddfd3e9/output/steam-trailer-preview/PETSHOP-从这间小店开始-v28.mp4) · [门店实拍](https://github.com/Siyuan-Yu/PCShop/blob/f2464068b470731f57943361aeaf49baa3788dfb/output/steam-trailer-preview/PETSHOP-%E9%97%A8%E5%BA%97%E5%AE%9E%E6%8B%8D-v28.mp4) · [门店经营与剪辑](https://github.com/Siyuan-Yu/PCShop/blob/cc5d84c7442289049c5c9d93f41096718ed9586c/output/steam-trailer-sources/v28-%E9%97%A8%E5%BA%97%E7%BB%8F%E8%90%A5%E4%B8%8E%E5%89%AA%E8%BE%91.zip) · [城市生活与航拍](https://github.com/Siyuan-Yu/PCShop/blob/cc5d84c7442289049c5c9d93f41096718ed9586c/output/steam-trailer-sources/v28-%E5%9F%8E%E5%B8%82%E7%94%9F%E6%B4%BB%E4%B8%8E%E8%88%AA%E6%8B%8D.zip) · [旧塔至公园连续航拍](https://github.com/Siyuan-Yu/PCShop/blob/f2464068b470731f57943361aeaf49baa3788dfb/output/steam-trailer-preview/%E5%9F%8E%E9%83%8A%E5%88%B0%E5%85%AC%E5%9B%AD-%E8%BF%9E%E7%BB%AD%E8%88%AA%E6%8B%8D-v28.mp4) · [定稿说明与镜头时间](steam-trailer-v28.md)

## 验证状态

物件交付已有 Unity Play Mode 的 195 项单件照片与 5 张店内照片，95% 相似度仍待逐项视觉验收。本次核对 Git 文件清单、模型与 Unity 元数据是否成对、文档目标是否存在和视频文件大小。当前归档未运行自动化测试。

## 完整文件清单

| 范围 | 文件数 |
| --- | --- |
| Unity 编辑器与取景入口 | 6 |
| Unity 模型与元数据 | 353 |
| 核心玩法与存档 | 45 |
| 运行时场景与角色 | 25 |
| 游戏界面 | 10 |
| 回归用例与辅助代码 | 35 |
| 设计与验收文档 | 7 |
| 四区娱乐场所概念图 | 21 |
| 场内活动复拍 | 7 |
| 预告片预览 | 2 |
| 取景工具 | 1 |
| 合计 | 512 |

### Unity 编辑器与取景入口

| 文件 | 变更 |
| --- | --- |
| [`Assets/Editor/GameSceneBuilder.CityAssets.cs`](../Assets/Editor/GameSceneBuilder.CityAssets.cs) | 修改 |
| [`Assets/Editor/GameSceneBuilder.InteractionRevision.cs`](../Assets/Editor/GameSceneBuilder.InteractionRevision.cs) | 修改 |
| [`Assets/Editor/GameSceneBuilder.ProductWeights.cs`](../Assets/Editor/GameSceneBuilder.ProductWeights.cs) | 修改 |
| [`Assets/Editor/GameSceneBuilder.cs`](../Assets/Editor/GameSceneBuilder.cs) | 修改 |
| [`Assets/Editor/ScenePropImporter.cs`](../Assets/Editor/ScenePropImporter.cs) | 新增 |
| [`Assets/Editor/ScenePropImporter.cs.meta`](../Assets/Editor/ScenePropImporter.cs.meta) | 新增 |

### Unity 模型与元数据

| 文件 | 变更 |
| --- | --- |
| [`Assets/Resources/OldTown/Surfaces/venueGardenScreen.png`](../Assets/Resources/OldTown/Surfaces/venueGardenScreen.png) | 修改 |
| [`Assets/Resources/OldTown/Surfaces/venueSingingScreen.png`](../Assets/Resources/OldTown/Surfaces/venueSingingScreen.png) | 修改 |
| [`Assets/Resources/SceneProps.meta`](../Assets/Resources/SceneProps.meta) | 新增 |
| [`Assets/Resources/SceneProps/aircon.pcmodel`](../Assets/Resources/SceneProps/aircon.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/aircon.pcmodel.meta`](../Assets/Resources/SceneProps/aircon.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/aircon_large.pcmodel`](../Assets/Resources/SceneProps/aircon_large.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/aircon_large.pcmodel.meta`](../Assets/Resources/SceneProps/aircon_large.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/baijiu.pcmodel`](../Assets/Resources/SceneProps/baijiu.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/baijiu.pcmodel.meta`](../Assets/Resources/SceneProps/baijiu.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/bed_board.pcmodel`](../Assets/Resources/SceneProps/bed_board.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/bed_board.pcmodel.meta`](../Assets/Resources/SceneProps/bed_board.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/bed_good.pcmodel`](../Assets/Resources/SceneProps/bed_good.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/bed_good.pcmodel.meta`](../Assets/Resources/SceneProps/bed_good.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/bed_spring.pcmodel`](../Assets/Resources/SceneProps/bed_spring.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/bed_spring.pcmodel.meta`](../Assets/Resources/SceneProps/bed_spring.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/box.pcmodel`](../Assets/Resources/SceneProps/box.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/box.pcmodel.meta`](../Assets/Resources/SceneProps/box.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/cig.pcmodel`](../Assets/Resources/SceneProps/cig.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/cig.pcmodel.meta`](../Assets/Resources/SceneProps/cig.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/cig_hi.pcmodel`](../Assets/Resources/SceneProps/cig_hi.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/cig_hi.pcmodel.meta`](../Assets/Resources/SceneProps/cig_hi.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_coat_quality.pcmodel`](../Assets/Resources/SceneProps/clothing_coat_quality.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_coat_quality.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_coat_quality.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_company_basic.pcmodel`](../Assets/Resources/SceneProps/clothing_company_basic.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_company_basic.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_company_basic.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_cotton_short.pcmodel`](../Assets/Resources/SceneProps/clothing_cotton_short.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_cotton_short.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_cotton_short.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_formal_quality.pcmodel`](../Assets/Resources/SceneProps/clothing_formal_quality.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_formal_quality.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_formal_quality.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_jacket.pcmodel`](../Assets/Resources/SceneProps/clothing_jacket.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_jacket.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_jacket.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_knit_basic.pcmodel`](../Assets/Resources/SceneProps/clothing_knit_basic.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_knit_basic.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_knit_basic.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_linen_day.pcmodel`](../Assets/Resources/SceneProps/clothing_linen_day.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_linen_day.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_linen_day.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_lux_formal.pcmodel`](../Assets/Resources/SceneProps/clothing_lux_formal.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_lux_formal.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_lux_formal.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_lux_jacket.pcmodel`](../Assets/Resources/SceneProps/clothing_lux_jacket.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_lux_jacket.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_lux_jacket.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_lux_shirt.pcmodel`](../Assets/Resources/SceneProps/clothing_lux_shirt.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_lux_shirt.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_lux_shirt.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_lux_short.pcmodel`](../Assets/Resources/SceneProps/clothing_lux_short.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_lux_short.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_lux_short.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_lux_sport.pcmodel`](../Assets/Resources/SceneProps/clothing_lux_sport.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_lux_sport.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_lux_sport.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_lux_winter.pcmodel`](../Assets/Resources/SceneProps/clothing_lux_winter.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_lux_winter.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_lux_winter.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_shirt.pcmodel`](../Assets/Resources/SceneProps/clothing_shirt.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_shirt.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_shirt.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_shirt_quality.pcmodel`](../Assets/Resources/SceneProps/clothing_shirt_quality.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_shirt_quality.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_shirt_quality.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_sport_basic.pcmodel`](../Assets/Resources/SceneProps/clothing_sport_basic.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_sport_basic.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_sport_basic.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_studio_formal.pcmodel`](../Assets/Resources/SceneProps/clothing_studio_formal.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_studio_formal.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_studio_formal.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_studio_jacket.pcmodel`](../Assets/Resources/SceneProps/clothing_studio_jacket.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_studio_jacket.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_studio_jacket.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_studio_short.pcmodel`](../Assets/Resources/SceneProps/clothing_studio_short.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_studio_short.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_studio_short.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_studio_sport.pcmodel`](../Assets/Resources/SceneProps/clothing_studio_sport.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_studio_sport.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_studio_sport.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_studio_winter.pcmodel`](../Assets/Resources/SceneProps/clothing_studio_winter.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_studio_winter.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_studio_winter.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_suit.pcmodel`](../Assets/Resources/SceneProps/clothing_suit.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_suit.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_suit.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_trail_light.pcmodel`](../Assets/Resources/SceneProps/clothing_trail_light.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_trail_light.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_trail_light.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_winter_active.pcmodel`](../Assets/Resources/SceneProps/clothing_winter_active.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_winter_active.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_winter_active.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/clothing_winter_basic.pcmodel`](../Assets/Resources/SceneProps/clothing_winter_basic.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/clothing_winter_basic.pcmodel.meta`](../Assets/Resources/SceneProps/clothing_winter_basic.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/cpu0.pcmodel`](../Assets/Resources/SceneProps/cpu0.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/cpu0.pcmodel.meta`](../Assets/Resources/SceneProps/cpu0.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/cpu1.pcmodel`](../Assets/Resources/SceneProps/cpu1.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/cpu1.pcmodel.meta`](../Assets/Resources/SceneProps/cpu1.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/cpu2.pcmodel`](../Assets/Resources/SceneProps/cpu2.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/cpu2.pcmodel.meta`](../Assets/Resources/SceneProps/cpu2.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/curtain.pcmodel`](../Assets/Resources/SceneProps/curtain.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/curtain.pcmodel.meta`](../Assets/Resources/SceneProps/curtain.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/desk.pcmodel`](../Assets/Resources/SceneProps/desk.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/desk.pcmodel.meta`](../Assets/Resources/SceneProps/desk.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/drink.pcmodel`](../Assets/Resources/SceneProps/drink.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/drink.pcmodel.meta`](../Assets/Resources/SceneProps/drink.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/fast_burger.pcmodel`](../Assets/Resources/SceneProps/fast_burger.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/fast_burger.pcmodel.meta`](../Assets/Resources/SceneProps/fast_burger.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/fast_chicken.pcmodel`](../Assets/Resources/SceneProps/fast_chicken.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/fast_chicken.pcmodel.meta`](../Assets/Resources/SceneProps/fast_chicken.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/fast_cola.pcmodel`](../Assets/Resources/SceneProps/fast_cola.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/fast_cola.pcmodel.meta`](../Assets/Resources/SceneProps/fast_cola.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/fast_combo.pcmodel`](../Assets/Resources/SceneProps/fast_combo.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/fast_combo.pcmodel.meta`](../Assets/Resources/SceneProps/fast_combo.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/fast_fries.pcmodel`](../Assets/Resources/SceneProps/fast_fries.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/fast_fries.pcmodel.meta`](../Assets/Resources/SceneProps/fast_fries.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/fast_rice.pcmodel`](../Assets/Resources/SceneProps/fast_rice.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/fast_rice.pcmodel.meta`](../Assets/Resources/SceneProps/fast_rice.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/fitting_mirror.pcmodel`](../Assets/Resources/SceneProps/fitting_mirror.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/fitting_mirror.pcmodel.meta`](../Assets/Resources/SceneProps/fitting_mirror.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/flower_lily.pcmodel`](../Assets/Resources/SceneProps/flower_lily.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/flower_lily.pcmodel.meta`](../Assets/Resources/SceneProps/flower_lily.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/flower_pot.pcmodel`](../Assets/Resources/SceneProps/flower_pot.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/flower_pot.pcmodel.meta`](../Assets/Resources/SceneProps/flower_pot.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/flower_rose.pcmodel`](../Assets/Resources/SceneProps/flower_rose.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/flower_rose.pcmodel.meta`](../Assets/Resources/SceneProps/flower_rose.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/flower_sun.pcmodel`](../Assets/Resources/SceneProps/flower_sun.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/flower_sun.pcmodel.meta`](../Assets/Resources/SceneProps/flower_sun.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/fridge.pcmodel`](../Assets/Resources/SceneProps/fridge.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/fridge.pcmodel.meta`](../Assets/Resources/SceneProps/fridge.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/fridge_small.pcmodel`](../Assets/Resources/SceneProps/fridge_small.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/fridge_small.pcmodel.meta`](../Assets/Resources/SceneProps/fridge_small.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/fruit.pcmodel`](../Assets/Resources/SceneProps/fruit.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/fruit.pcmodel.meta`](../Assets/Resources/SceneProps/fruit.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/gpu0.pcmodel`](../Assets/Resources/SceneProps/gpu0.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/gpu0.pcmodel.meta`](../Assets/Resources/SceneProps/gpu0.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/gpu1.pcmodel`](../Assets/Resources/SceneProps/gpu1.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/gpu1.pcmodel.meta`](../Assets/Resources/SceneProps/gpu1.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/gpu2.pcmodel`](../Assets/Resources/SceneProps/gpu2.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/gpu2.pcmodel.meta`](../Assets/Resources/SceneProps/gpu2.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/junk.pcmodel`](../Assets/Resources/SceneProps/junk.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/junk.pcmodel.meta`](../Assets/Resources/SceneProps/junk.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/mb0.pcmodel`](../Assets/Resources/SceneProps/mb0.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/mb0.pcmodel.meta`](../Assets/Resources/SceneProps/mb0.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/mb1.pcmodel`](../Assets/Resources/SceneProps/mb1.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/mb1.pcmodel.meta`](../Assets/Resources/SceneProps/mb1.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/mb2.pcmodel`](../Assets/Resources/SceneProps/mb2.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/mb2.pcmodel.meta`](../Assets/Resources/SceneProps/mb2.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_garden_conservatory.pcmodel`](../Assets/Resources/SceneProps/model_garden_conservatory.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_garden_conservatory.pcmodel.meta`](../Assets/Resources/SceneProps/model_garden_conservatory.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_garden_greenhouse.pcmodel`](../Assets/Resources/SceneProps/model_garden_greenhouse.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_garden_greenhouse.pcmodel.meta`](../Assets/Resources/SceneProps/model_garden_greenhouse.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_garden_mushroom.pcmodel`](../Assets/Resources/SceneProps/model_garden_mushroom.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_garden_mushroom.pcmodel.meta`](../Assets/Resources/SceneProps/model_garden_mushroom.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_garden_sprout.pcmodel`](../Assets/Resources/SceneProps/model_garden_sprout.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_garden_sprout.pcmodel.meta`](../Assets/Resources/SceneProps/model_garden_sprout.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_harbor_beacon.pcmodel`](../Assets/Resources/SceneProps/model_harbor_beacon.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_harbor_beacon.pcmodel.meta`](../Assets/Resources/SceneProps/model_harbor_beacon.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_harbor_flagship.pcmodel`](../Assets/Resources/SceneProps/model_harbor_flagship.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_harbor_flagship.pcmodel.meta`](../Assets/Resources/SceneProps/model_harbor_flagship.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_harbor_skiff.pcmodel`](../Assets/Resources/SceneProps/model_harbor_skiff.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_harbor_skiff.pcmodel.meta`](../Assets/Resources/SceneProps/model_harbor_skiff.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_harbor_tide.pcmodel`](../Assets/Resources/SceneProps/model_harbor_tide.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_harbor_tide.pcmodel.meta`](../Assets/Resources/SceneProps/model_harbor_tide.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_rainbot_courier.pcmodel`](../Assets/Resources/SceneProps/model_rainbot_courier.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_rainbot_courier.pcmodel.meta`](../Assets/Resources/SceneProps/model_rainbot_courier.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_rainbot_nightwatch.pcmodel`](../Assets/Resources/SceneProps/model_rainbot_nightwatch.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_rainbot_nightwatch.pcmodel.meta`](../Assets/Resources/SceneProps/model_rainbot_nightwatch.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_rainbot_repairer.pcmodel`](../Assets/Resources/SceneProps/model_rainbot_repairer.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_rainbot_repairer.pcmodel.meta`](../Assets/Resources/SceneProps/model_rainbot_repairer.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_rainbot_workshop.pcmodel`](../Assets/Resources/SceneProps/model_rainbot_workshop.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_rainbot_workshop.pcmodel.meta`](../Assets/Resources/SceneProps/model_rainbot_workshop.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_starlight_company.pcmodel`](../Assets/Resources/SceneProps/model_starlight_company.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_starlight_company.pcmodel.meta`](../Assets/Resources/SceneProps/model_starlight_company.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_starlight_lamp.pcmodel`](../Assets/Resources/SceneProps/model_starlight_lamp.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_starlight_lamp.pcmodel.meta`](../Assets/Resources/SceneProps/model_starlight_lamp.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_starlight_observatory.pcmodel`](../Assets/Resources/SceneProps/model_starlight_observatory.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_starlight_observatory.pcmodel.meta`](../Assets/Resources/SceneProps/model_starlight_observatory.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_starlight_rover.pcmodel`](../Assets/Resources/SceneProps/model_starlight_rover.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_starlight_rover.pcmodel.meta`](../Assets/Resources/SceneProps/model_starlight_rover.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/model_starlight_tower.pcmodel`](../Assets/Resources/SceneProps/model_starlight_tower.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/model_starlight_tower.pcmodel.meta`](../Assets/Resources/SceneProps/model_starlight_tower.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_book.pcmodel`](../Assets/Resources/SceneProps/oldmarket_book.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_book.pcmodel.meta`](../Assets/Resources/SceneProps/oldmarket_book.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_camera.pcmodel`](../Assets/Resources/SceneProps/oldmarket_camera.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_camera.pcmodel.meta`](../Assets/Resources/SceneProps/oldmarket_camera.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_cassette.pcmodel`](../Assets/Resources/SceneProps/oldmarket_cassette.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_cassette.pcmodel.meta`](../Assets/Resources/SceneProps/oldmarket_cassette.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_clock.pcmodel`](../Assets/Resources/SceneProps/oldmarket_clock.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_clock.pcmodel.meta`](../Assets/Resources/SceneProps/oldmarket_clock.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_folk.pcmodel`](../Assets/Resources/SceneProps/oldmarket_folk.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_folk.pcmodel.meta`](../Assets/Resources/SceneProps/oldmarket_folk.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_jazz.pcmodel`](../Assets/Resources/SceneProps/oldmarket_jazz.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_jazz.pcmodel.meta`](../Assets/Resources/SceneProps/oldmarket_jazz.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_pen.pcmodel`](../Assets/Resources/SceneProps/oldmarket_pen.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_pen.pcmodel.meta`](../Assets/Resources/SceneProps/oldmarket_pen.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_pocket.pcmodel`](../Assets/Resources/SceneProps/oldmarket_pocket.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_pocket.pcmodel.meta`](../Assets/Resources/SceneProps/oldmarket_pocket.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_radio.pcmodel`](../Assets/Resources/SceneProps/oldmarket_radio.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_radio.pcmodel.meta`](../Assets/Resources/SceneProps/oldmarket_radio.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_record.pcmodel`](../Assets/Resources/SceneProps/oldmarket_record.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_record.pcmodel.meta`](../Assets/Resources/SceneProps/oldmarket_record.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_speaker.pcmodel`](../Assets/Resources/SceneProps/oldmarket_speaker.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_speaker.pcmodel.meta`](../Assets/Resources/SceneProps/oldmarket_speaker.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_watch.pcmodel`](../Assets/Resources/SceneProps/oldmarket_watch.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/oldmarket_watch.pcmodel.meta`](../Assets/Resources/SceneProps/oldmarket_watch.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_ball.pcmodel`](../Assets/Resources/SceneProps/pet_ball.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_ball.pcmodel.meta`](../Assets/Resources/SceneProps/pet_ball.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_ball_fixture.pcmodel`](../Assets/Resources/SceneProps/pet_ball_fixture.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_ball_fixture.pcmodel.meta`](../Assets/Resources/SceneProps/pet_ball_fixture.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_ball_fixture_high.pcmodel`](../Assets/Resources/SceneProps/pet_ball_fixture_high.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_ball_fixture_high.pcmodel.meta`](../Assets/Resources/SceneProps/pet_ball_fixture_high.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_ball_fixture_mid.pcmodel`](../Assets/Resources/SceneProps/pet_ball_fixture_mid.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_ball_fixture_mid.pcmodel.meta`](../Assets/Resources/SceneProps/pet_ball_fixture_mid.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_catfood.pcmodel`](../Assets/Resources/SceneProps/pet_catfood.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_catfood.pcmodel.meta`](../Assets/Resources/SceneProps/pet_catfood.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_dogfood.pcmodel`](../Assets/Resources/SceneProps/pet_dogfood.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_dogfood.pcmodel.meta`](../Assets/Resources/SceneProps/pet_dogfood.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_high_bed.pcmodel`](../Assets/Resources/SceneProps/pet_high_bed.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_high_bed.pcmodel.meta`](../Assets/Resources/SceneProps/pet_high_bed.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_high_carrier.pcmodel`](../Assets/Resources/SceneProps/pet_high_carrier.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_high_carrier.pcmodel.meta`](../Assets/Resources/SceneProps/pet_high_carrier.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_high_catfood.pcmodel`](../Assets/Resources/SceneProps/pet_high_catfood.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_high_catfood.pcmodel.meta`](../Assets/Resources/SceneProps/pet_high_catfood.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_high_dogfood.pcmodel`](../Assets/Resources/SceneProps/pet_high_dogfood.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_high_dogfood.pcmodel.meta`](../Assets/Resources/SceneProps/pet_high_dogfood.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_high_litter.pcmodel`](../Assets/Resources/SceneProps/pet_high_litter.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_high_litter.pcmodel.meta`](../Assets/Resources/SceneProps/pet_high_litter.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_leash.pcmodel`](../Assets/Resources/SceneProps/pet_leash.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_leash.pcmodel.meta`](../Assets/Resources/SceneProps/pet_leash.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_litter.pcmodel`](../Assets/Resources/SceneProps/pet_litter.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_litter.pcmodel.meta`](../Assets/Resources/SceneProps/pet_litter.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_mid_bowl.pcmodel`](../Assets/Resources/SceneProps/pet_mid_bowl.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_mid_bowl.pcmodel.meta`](../Assets/Resources/SceneProps/pet_mid_bowl.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_mid_brush.pcmodel`](../Assets/Resources/SceneProps/pet_mid_brush.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_mid_brush.pcmodel.meta`](../Assets/Resources/SceneProps/pet_mid_brush.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_mid_catfood.pcmodel`](../Assets/Resources/SceneProps/pet_mid_catfood.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_mid_catfood.pcmodel.meta`](../Assets/Resources/SceneProps/pet_mid_catfood.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_mid_dogfood.pcmodel`](../Assets/Resources/SceneProps/pet_mid_dogfood.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_mid_dogfood.pcmodel.meta`](../Assets/Resources/SceneProps/pet_mid_dogfood.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_mid_litter.pcmodel`](../Assets/Resources/SceneProps/pet_mid_litter.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_mid_litter.pcmodel.meta`](../Assets/Resources/SceneProps/pet_mid_litter.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_treat.pcmodel`](../Assets/Resources/SceneProps/pet_treat.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_treat.pcmodel.meta`](../Assets/Resources/SceneProps/pet_treat.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_wand.pcmodel`](../Assets/Resources/SceneProps/pet_wand.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_wand.pcmodel.meta`](../Assets/Resources/SceneProps/pet_wand.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_wand_fixture.pcmodel`](../Assets/Resources/SceneProps/pet_wand_fixture.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_wand_fixture.pcmodel.meta`](../Assets/Resources/SceneProps/pet_wand_fixture.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_wand_fixture_high.pcmodel`](../Assets/Resources/SceneProps/pet_wand_fixture_high.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_wand_fixture_high.pcmodel.meta`](../Assets/Resources/SceneProps/pet_wand_fixture_high.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/pet_wand_fixture_mid.pcmodel`](../Assets/Resources/SceneProps/pet_wand_fixture_mid.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/pet_wand_fixture_mid.pcmodel.meta`](../Assets/Resources/SceneProps/pet_wand_fixture_mid.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/plant.pcmodel`](../Assets/Resources/SceneProps/plant.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/plant.pcmodel.meta`](../Assets/Resources/SceneProps/plant.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/poster.pcmodel`](../Assets/Resources/SceneProps/poster.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/poster.pcmodel.meta`](../Assets/Resources/SceneProps/poster.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_egg.pcmodel`](../Assets/Resources/SceneProps/produce_egg.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_egg.pcmodel.meta`](../Assets/Resources/SceneProps/produce_egg.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_bass.pcmodel`](../Assets/Resources/SceneProps/produce_fish_bass.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_bass.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_bass.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_bighead_carp.pcmodel`](../Assets/Resources/SceneProps/produce_fish_bighead_carp.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_bighead_carp.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_bighead_carp.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_bitterling.pcmodel`](../Assets/Resources/SceneProps/produce_fish_bitterling.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_bitterling.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_bitterling.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_black_carp.pcmodel`](../Assets/Resources/SceneProps/produce_fish_black_carp.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_black_carp.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_black_carp.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_bream.pcmodel`](../Assets/Resources/SceneProps/produce_fish_bream.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_bream.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_bream.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_carp.pcmodel`](../Assets/Resources/SceneProps/produce_fish_carp.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_carp.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_carp.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_catfish.pcmodel`](../Assets/Resources/SceneProps/produce_fish_catfish.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_catfish.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_catfish.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_crucian.pcmodel`](../Assets/Resources/SceneProps/produce_fish_crucian.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_crucian.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_crucian.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_culter.pcmodel`](../Assets/Resources/SceneProps/produce_fish_culter.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_culter.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_culter.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_farmed_sturgeon.pcmodel`](../Assets/Resources/SceneProps/produce_fish_farmed_sturgeon.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_farmed_sturgeon.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_farmed_sturgeon.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_grass_carp.pcmodel`](../Assets/Resources/SceneProps/produce_fish_grass_carp.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_grass_carp.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_grass_carp.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_loach.pcmodel`](../Assets/Resources/SceneProps/produce_fish_loach.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_loach.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_loach.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_mandarin.pcmodel`](../Assets/Resources/SceneProps/produce_fish_mandarin.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_mandarin.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_mandarin.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_silver_carp.pcmodel`](../Assets/Resources/SceneProps/produce_fish_silver_carp.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_silver_carp.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_silver_carp.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_snakehead.pcmodel`](../Assets/Resources/SceneProps/produce_fish_snakehead.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_snakehead.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_snakehead.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_swamp_eel.pcmodel`](../Assets/Resources/SceneProps/produce_fish_swamp_eel.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_swamp_eel.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_swamp_eel.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_topmouth_gudgeon.pcmodel`](../Assets/Resources/SceneProps/produce_fish_topmouth_gudgeon.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_topmouth_gudgeon.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_topmouth_gudgeon.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_white_stripe.pcmodel`](../Assets/Resources/SceneProps/produce_fish_white_stripe.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_white_stripe.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_white_stripe.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_yellow_catfish.pcmodel`](../Assets/Resources/SceneProps/produce_fish_yellow_catfish.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_yellow_catfish.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_yellow_catfish.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_yellowtail.pcmodel`](../Assets/Resources/SceneProps/produce_fish_yellowtail.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_fish_yellowtail.pcmodel.meta`](../Assets/Resources/SceneProps/produce_fish_yellowtail.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_pork.pcmodel`](../Assets/Resources/SceneProps/produce_pork.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_pork.pcmodel.meta`](../Assets/Resources/SceneProps/produce_pork.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_rice.pcmodel`](../Assets/Resources/SceneProps/produce_rice.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_rice.pcmodel.meta`](../Assets/Resources/SceneProps/produce_rice.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_tofu.pcmodel`](../Assets/Resources/SceneProps/produce_tofu.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_tofu.pcmodel.meta`](../Assets/Resources/SceneProps/produce_tofu.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/produce_veg.pcmodel`](../Assets/Resources/SceneProps/produce_veg.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/produce_veg.pcmodel.meta`](../Assets/Resources/SceneProps/produce_veg.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/psu0.pcmodel`](../Assets/Resources/SceneProps/psu0.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/psu0.pcmodel.meta`](../Assets/Resources/SceneProps/psu0.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/psu1.pcmodel`](../Assets/Resources/SceneProps/psu1.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/psu1.pcmodel.meta`](../Assets/Resources/SceneProps/psu1.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/psu2.pcmodel`](../Assets/Resources/SceneProps/psu2.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/psu2.pcmodel.meta`](../Assets/Resources/SceneProps/psu2.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/ram0.pcmodel`](../Assets/Resources/SceneProps/ram0.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/ram0.pcmodel.meta`](../Assets/Resources/SceneProps/ram0.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/ram1.pcmodel`](../Assets/Resources/SceneProps/ram1.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/ram1.pcmodel.meta`](../Assets/Resources/SceneProps/ram1.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/ram2.pcmodel`](../Assets/Resources/SceneProps/ram2.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/ram2.pcmodel.meta`](../Assets/Resources/SceneProps/ram2.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/restaurant_pass.pcmodel`](../Assets/Resources/SceneProps/restaurant_pass.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/restaurant_pass.pcmodel.meta`](../Assets/Resources/SceneProps/restaurant_pass.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/restaurant_prep.pcmodel`](../Assets/Resources/SceneProps/restaurant_prep.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/restaurant_prep.pcmodel.meta`](../Assets/Resources/SceneProps/restaurant_prep.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/restaurant_stove.pcmodel`](../Assets/Resources/SceneProps/restaurant_stove.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/restaurant_stove.pcmodel.meta`](../Assets/Resources/SceneProps/restaurant_stove.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/rug.pcmodel`](../Assets/Resources/SceneProps/rug.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/rug.pcmodel.meta`](../Assets/Resources/SceneProps/rug.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/shop_box.pcmodel`](../Assets/Resources/SceneProps/shop_box.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/shop_box.pcmodel.meta`](../Assets/Resources/SceneProps/shop_box.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/shop_dispenser.pcmodel`](../Assets/Resources/SceneProps/shop_dispenser.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/shop_dispenser.pcmodel.meta`](../Assets/Resources/SceneProps/shop_dispenser.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/shop_plant.pcmodel`](../Assets/Resources/SceneProps/shop_plant.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/shop_plant.pcmodel.meta`](../Assets/Resources/SceneProps/shop_plant.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/shop_poster.pcmodel`](../Assets/Resources/SceneProps/shop_poster.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/shop_poster.pcmodel.meta`](../Assets/Resources/SceneProps/shop_poster.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/shop_sofa.pcmodel`](../Assets/Resources/SceneProps/shop_sofa.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/shop_sofa.pcmodel.meta`](../Assets/Resources/SceneProps/shop_sofa.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/snack.pcmodel`](../Assets/Resources/SceneProps/snack.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/snack.pcmodel.meta`](../Assets/Resources/SceneProps/snack.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/soda.pcmodel`](../Assets/Resources/SceneProps/soda.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/soda.pcmodel.meta`](../Assets/Resources/SceneProps/soda.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/sofa.pcmodel`](../Assets/Resources/SceneProps/sofa.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/sofa.pcmodel.meta`](../Assets/Resources/SceneProps/sofa.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/ssd0.pcmodel`](../Assets/Resources/SceneProps/ssd0.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/ssd0.pcmodel.meta`](../Assets/Resources/SceneProps/ssd0.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/ssd1.pcmodel`](../Assets/Resources/SceneProps/ssd1.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/ssd1.pcmodel.meta`](../Assets/Resources/SceneProps/ssd1.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/ssd2.pcmodel`](../Assets/Resources/SceneProps/ssd2.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/ssd2.pcmodel.meta`](../Assets/Resources/SceneProps/ssd2.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/stool.pcmodel`](../Assets/Resources/SceneProps/stool.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/stool.pcmodel.meta`](../Assets/Resources/SceneProps/stool.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/table_cooker.pcmodel`](../Assets/Resources/SceneProps/table_cooker.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/table_cooker.pcmodel.meta`](../Assets/Resources/SceneProps/table_cooker.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/used_0.pcmodel`](../Assets/Resources/SceneProps/used_0.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/used_0.pcmodel.meta`](../Assets/Resources/SceneProps/used_0.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/used_1.pcmodel`](../Assets/Resources/SceneProps/used_1.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/used_1.pcmodel.meta`](../Assets/Resources/SceneProps/used_1.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/used_2.pcmodel`](../Assets/Resources/SceneProps/used_2.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/used_2.pcmodel.meta`](../Assets/Resources/SceneProps/used_2.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/used_3.pcmodel`](../Assets/Resources/SceneProps/used_3.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/used_3.pcmodel.meta`](../Assets/Resources/SceneProps/used_3.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/used_4.pcmodel`](../Assets/Resources/SceneProps/used_4.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/used_4.pcmodel.meta`](../Assets/Resources/SceneProps/used_4.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/used_5.pcmodel`](../Assets/Resources/SceneProps/used_5.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/used_5.pcmodel.meta`](../Assets/Resources/SceneProps/used_5.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/used_6.pcmodel`](../Assets/Resources/SceneProps/used_6.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/used_6.pcmodel.meta`](../Assets/Resources/SceneProps/used_6.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/used_7.pcmodel`](../Assets/Resources/SceneProps/used_7.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/used_7.pcmodel.meta`](../Assets/Resources/SceneProps/used_7.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/visit_hamper.pcmodel`](../Assets/Resources/SceneProps/visit_hamper.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/visit_hamper.pcmodel.meta`](../Assets/Resources/SceneProps/visit_hamper.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/wardrobe_cloth.pcmodel`](../Assets/Resources/SceneProps/wardrobe_cloth.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/wardrobe_cloth.pcmodel.meta`](../Assets/Resources/SceneProps/wardrobe_cloth.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/wardrobe_wood.pcmodel`](../Assets/Resources/SceneProps/wardrobe_wood.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/wardrobe_wood.pcmodel.meta`](../Assets/Resources/SceneProps/wardrobe_wood.pcmodel.meta) | 新增 |
| [`Assets/Resources/SceneProps/wine.pcmodel`](../Assets/Resources/SceneProps/wine.pcmodel) | 新增 |
| [`Assets/Resources/SceneProps/wine.pcmodel.meta`](../Assets/Resources/SceneProps/wine.pcmodel.meta) | 新增 |

### 核心玩法与存档

| 文件 | 变更 |
| --- | --- |
| [`Assets/Scripts/Core/Inventory/ShelfPlanner.cs`](../Assets/Scripts/Core/Inventory/ShelfPlanner.cs) | 修改 |
| [`Assets/Scripts/Core/Inventory/Stock.cs`](../Assets/Scripts/Core/Inventory/Stock.cs) | 修改 |
| [`Assets/Scripts/Core/Session/EventCatalog.cs`](../Assets/Scripts/Core/Session/EventCatalog.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Brands.cs`](../Assets/Scripts/Core/Session/GameSession.Brands.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Cart.cs`](../Assets/Scripts/Core/Session/GameSession.Cart.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Cheats.cs`](../Assets/Scripts/Core/Session/GameSession.Cheats.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.CityActivities.cs`](../Assets/Scripts/Core/Session/GameSession.CityActivities.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.CityClimate.cs`](../Assets/Scripts/Core/Session/GameSession.CityClimate.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.CityProcurement.cs`](../Assets/Scripts/Core/Session/GameSession.CityProcurement.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Courier.cs`](../Assets/Scripts/Core/Session/GameSession.Courier.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Districts.cs`](../Assets/Scripts/Core/Session/GameSession.Districts.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.EventDeals.cs`](../Assets/Scripts/Core/Session/GameSession.EventDeals.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.EventFinanceBatch.cs`](../Assets/Scripts/Core/Session/GameSession.EventFinanceBatch.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.EventShopBatch.cs`](../Assets/Scripts/Core/Session/GameSession.EventShopBatch.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Events.cs`](../Assets/Scripts/Core/Session/GameSession.Events.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.ExpoAcceptance.cs`](../Assets/Scripts/Core/Session/GameSession.ExpoAcceptance.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Home.cs`](../Assets/Scripts/Core/Session/GameSession.Home.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.HomeWorkbench.cs`](../Assets/Scripts/Core/Session/GameSession.HomeWorkbench.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.LayoutHistory.cs`](../Assets/Scripts/Core/Session/GameSession.LayoutHistory.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Life.cs`](../Assets/Scripts/Core/Session/GameSession.Life.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.OutdoorPurchases.cs`](../Assets/Scripts/Core/Session/GameSession.OutdoorPurchases.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Pack.cs`](../Assets/Scripts/Core/Session/GameSession.Pack.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.PurchaseCatalog.cs`](../Assets/Scripts/Core/Session/GameSession.PurchaseCatalog.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.QuarterlyExpo.cs`](../Assets/Scripts/Core/Session/GameSession.QuarterlyExpo.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Realty.cs`](../Assets/Scripts/Core/Session/GameSession.Realty.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.ResidentialProperties.cs`](../Assets/Scripts/Core/Session/GameSession.ResidentialProperties.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Restock.cs`](../Assets/Scripts/Core/Session/GameSession.Restock.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Save.cs`](../Assets/Scripts/Core/Session/GameSession.Save.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Shop.cs`](../Assets/Scripts/Core/Session/GameSession.Shop.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Shops.cs`](../Assets/Scripts/Core/Session/GameSession.Shops.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.SupplyContracts.cs`](../Assets/Scripts/Core/Session/GameSession.SupplyContracts.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Trade.cs`](../Assets/Scripts/Core/Session/GameSession.Trade.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Ventures.cs`](../Assets/Scripts/Core/Session/GameSession.Ventures.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.VenueSponsorship.cs`](../Assets/Scripts/Core/Session/GameSession.VenueSponsorship.cs) | 修改 |
| [`Assets/Scripts/Core/Session/GameSession.Warehouses.cs`](../Assets/Scripts/Core/Session/GameSession.Warehouses.cs) | 修改 |
| [`Assets/Scripts/Core/Session/Quests.Opening.cs`](../Assets/Scripts/Core/Session/Quests.Opening.cs) | 修改 |
| [`Assets/Scripts/Core/Session/Residents.cs`](../Assets/Scripts/Core/Session/Residents.cs) | 修改 |
| [`Assets/Scripts/Core/Session/SaveData.CityClimate.cs`](../Assets/Scripts/Core/Session/SaveData.CityClimate.cs) | 修改 |
| [`Assets/Scripts/Core/Session/SaveData.cs`](../Assets/Scripts/Core/Session/SaveData.cs) | 修改 |
| [`Assets/Scripts/Core/Shop/ShopSimulation.CitySave.cs`](../Assets/Scripts/Core/Shop/ShopSimulation.CitySave.cs) | 修改 |
| [`Assets/Scripts/Core/Shop/ShopSimulation.Pricing.cs`](../Assets/Scripts/Core/Shop/ShopSimulation.Pricing.cs) | 修改 |
| [`Assets/Scripts/Core/Shop/ShopSimulation.cs`](../Assets/Scripts/Core/Shop/ShopSimulation.cs) | 修改 |
| [`Assets/Scripts/Core/Trade/Online1788.cs`](../Assets/Scripts/Core/Trade/Online1788.cs) | 修改 |
| [`Assets/Scripts/Core/World/LeisureRoomLayout.cs`](../Assets/Scripts/Core/World/LeisureRoomLayout.cs) | 新增 |
| [`Assets/Scripts/Core/World/LeisureRoomLayout.cs.meta`](../Assets/Scripts/Core/World/LeisureRoomLayout.cs.meta) | 新增 |

### 运行时场景与角色

| 文件 | 变更 |
| --- | --- |
| [`Assets/Scripts/Game/Runtime/CityVenueView.cs`](../Assets/Scripts/Game/Runtime/CityVenueView.cs) | 修改 |
| [`Assets/Scripts/Game/Runtime/CrowdView.cs`](../Assets/Scripts/Game/Runtime/CrowdView.cs) | 修改 |
| [`Assets/Scripts/Game/Runtime/FigureMotion.cs`](../Assets/Scripts/Game/Runtime/FigureMotion.cs) | 修改 |
| [`Assets/Scripts/Game/Runtime/FurnitureVisuals.cs`](../Assets/Scripts/Game/Runtime/FurnitureVisuals.cs) | 修改 |
| [`Assets/Scripts/Game/Runtime/LeisureGrounds.cs`](../Assets/Scripts/Game/Runtime/LeisureGrounds.cs) | 修改 |
| [`Assets/Scripts/Game/Runtime/LeisureRoomArt.cs`](../Assets/Scripts/Game/Runtime/LeisureRoomArt.cs) | 修改 |
| [`Assets/Scripts/Game/Runtime/LeisureRoomEquipment.cs`](../Assets/Scripts/Game/Runtime/LeisureRoomEquipment.cs) | 修改 |
| [`Assets/Scripts/Game/Runtime/LeisureRoomFittings.cs`](../Assets/Scripts/Game/Runtime/LeisureRoomFittings.cs) | 新增 |
| [`Assets/Scripts/Game/Runtime/LeisureRoomFittings.cs.meta`](../Assets/Scripts/Game/Runtime/LeisureRoomFittings.cs.meta) | 新增 |
| [`Assets/Scripts/Game/Runtime/PetSceneModels.Boarding.cs`](../Assets/Scripts/Game/Runtime/PetSceneModels.Boarding.cs) | 新增 |
| [`Assets/Scripts/Game/Runtime/PetSceneModels.Boarding.cs.meta`](../Assets/Scripts/Game/Runtime/PetSceneModels.Boarding.cs.meta) | 新增 |
| [`Assets/Scripts/Game/Runtime/PetSceneModels.cs`](../Assets/Scripts/Game/Runtime/PetSceneModels.cs) | 修改 |
| [`Assets/Scripts/Game/Runtime/ProductPropArt.cs`](../Assets/Scripts/Game/Runtime/ProductPropArt.cs) | 修改 |
| [`Assets/Scripts/Game/Runtime/SceneProductArt.cs`](../Assets/Scripts/Game/Runtime/SceneProductArt.cs) | 新增 |
| [`Assets/Scripts/Game/Runtime/SceneProductArt.cs.meta`](../Assets/Scripts/Game/Runtime/SceneProductArt.cs.meta) | 新增 |
| [`Assets/Scripts/Game/Runtime/ShopFixtures.Art.cs`](../Assets/Scripts/Game/Runtime/ShopFixtures.Art.cs) | 修改 |
| [`Assets/Scripts/Game/Runtime/ShopFixtures.cs`](../Assets/Scripts/Game/Runtime/ShopFixtures.cs) | 修改 |
| [`Assets/Scripts/Game/Runtime/ShopInteriorView.ShelfModels.cs`](../Assets/Scripts/Game/Runtime/ShopInteriorView.ShelfModels.cs) | 新增 |
| [`Assets/Scripts/Game/Runtime/ShopInteriorView.ShelfModels.cs.meta`](../Assets/Scripts/Game/Runtime/ShopInteriorView.ShelfModels.cs.meta) | 新增 |
| [`Assets/Scripts/Game/Runtime/ShopInteriorView.SpecialBusinesses.cs`](../Assets/Scripts/Game/Runtime/ShopInteriorView.SpecialBusinesses.cs) | 修改 |
| [`Assets/Scripts/Game/Runtime/ShopInteriorView.Visit.cs`](../Assets/Scripts/Game/Runtime/ShopInteriorView.Visit.cs) | 修改 |
| [`Assets/Scripts/Game/Runtime/ShopInteriorView.cs`](../Assets/Scripts/Game/Runtime/ShopInteriorView.cs) | 修改 |
| [`Assets/Scripts/Game/Runtime/WorkbenchDetail.cs`](../Assets/Scripts/Game/Runtime/WorkbenchDetail.cs) | 新增 |
| [`Assets/Scripts/Game/Runtime/WorkbenchDetail.cs.meta`](../Assets/Scripts/Game/Runtime/WorkbenchDetail.cs.meta) | 新增 |
| [`Assets/Scripts/Game/Runtime/WorldViews.cs`](../Assets/Scripts/Game/Runtime/WorldViews.cs) | 修改 |

### 游戏界面

| 文件 | 变更 |
| --- | --- |
| [`Assets/Scripts/Game/UI/GameUi.Business.cs`](../Assets/Scripts/Game/UI/GameUi.Business.cs) | 修改 |
| [`Assets/Scripts/Game/UI/GameUi.Home.cs`](../Assets/Scripts/Game/UI/GameUi.Home.cs) | 修改 |
| [`Assets/Scripts/Game/UI/GameUi.HomeWorkbench.cs`](../Assets/Scripts/Game/UI/GameUi.HomeWorkbench.cs) | 修改 |
| [`Assets/Scripts/Game/UI/GameUi.HomeWorkbenchPages.cs`](../Assets/Scripts/Game/UI/GameUi.HomeWorkbenchPages.cs) | 修改 |
| [`Assets/Scripts/Game/UI/GameUi.ProductLabels.cs`](../Assets/Scripts/Game/UI/GameUi.ProductLabels.cs) | 修改 |
| [`Assets/Scripts/Game/UI/GameUi.Shop.cs`](../Assets/Scripts/Game/UI/GameUi.Shop.cs) | 修改 |
| [`Assets/Scripts/Game/UI/GameUi.ShopShelf.cs`](../Assets/Scripts/Game/UI/GameUi.ShopShelf.cs) | 修改 |
| [`Assets/Scripts/Game/UI/GameUi.Tip.cs`](../Assets/Scripts/Game/UI/GameUi.Tip.cs) | 修改 |
| [`Assets/Scripts/Game/UI/GameUi.Wholesale.cs`](../Assets/Scripts/Game/UI/GameUi.Wholesale.cs) | 修改 |
| [`Assets/Scripts/Game/UI/TipTarget.cs`](../Assets/Scripts/Game/UI/TipTarget.cs) | 修改 |

### 回归用例与辅助代码

| 文件 | 变更 |
| --- | --- |
| [`Assets/Tests/EditMode/BrandShowcaseArtTests.cs`](../Assets/Tests/EditMode/BrandShowcaseArtTests.cs) | 修改 |
| [`Assets/Tests/EditMode/BusinessRegressionTests.cs`](../Assets/Tests/EditMode/BusinessRegressionTests.cs) | 修改 |
| [`Assets/Tests/EditMode/CampaignTests.cs`](../Assets/Tests/EditMode/CampaignTests.cs) | 修改 |
| [`Assets/Tests/EditMode/CheckoutPatienceTests.cs`](../Assets/Tests/EditMode/CheckoutPatienceTests.cs) | 修改 |
| [`Assets/Tests/EditMode/CityProcurementTests.cs`](../Assets/Tests/EditMode/CityProcurementTests.cs) | 修改 |
| [`Assets/Tests/EditMode/CityRetailTests.cs`](../Assets/Tests/EditMode/CityRetailTests.cs) | 修改 |
| [`Assets/Tests/EditMode/CityServiceTests.cs`](../Assets/Tests/EditMode/CityServiceTests.cs) | 修改 |
| [`Assets/Tests/EditMode/CompetitionContextTests.cs`](../Assets/Tests/EditMode/CompetitionContextTests.cs) | 修改 |
| [`Assets/Tests/EditMode/EconomyBot.cs`](../Assets/Tests/EditMode/EconomyBot.cs) | 修改 |
| [`Assets/Tests/EditMode/EmployeeAssignmentTests.cs`](../Assets/Tests/EditMode/EmployeeAssignmentTests.cs) | 修改 |
| [`Assets/Tests/EditMode/EnergyPayrollTests.cs`](../Assets/Tests/EditMode/EnergyPayrollTests.cs) | 修改 |
| [`Assets/Tests/EditMode/ExpoAcceptanceTests.cs`](../Assets/Tests/EditMode/ExpoAcceptanceTests.cs) | 修改 |
| [`Assets/Tests/EditMode/FinanceEventBatchTests.cs`](../Assets/Tests/EditMode/FinanceEventBatchTests.cs) | 修改 |
| [`Assets/Tests/EditMode/GoodsTests.cs`](../Assets/Tests/EditMode/GoodsTests.cs) | 修改 |
| [`Assets/Tests/EditMode/GrowthTests.cs`](../Assets/Tests/EditMode/GrowthTests.cs) | 修改 |
| [`Assets/Tests/EditMode/HomeWorkbenchTests.cs`](../Assets/Tests/EditMode/HomeWorkbenchTests.cs) | 修改 |
| [`Assets/Tests/EditMode/InteractionRevisionTests.cs`](../Assets/Tests/EditMode/InteractionRevisionTests.cs) | 修改 |
| [`Assets/Tests/EditMode/MarkupRangeTests.cs`](../Assets/Tests/EditMode/MarkupRangeTests.cs) | 修改 |
| [`Assets/Tests/EditMode/MultiShopTests.cs`](../Assets/Tests/EditMode/MultiShopTests.cs) | 修改 |
| [`Assets/Tests/EditMode/OutdoorBatchTests.cs`](../Assets/Tests/EditMode/OutdoorBatchTests.cs) | 修改 |
| [`Assets/Tests/EditMode/PackTests.cs`](../Assets/Tests/EditMode/PackTests.cs) | 修改 |
| [`Assets/Tests/EditMode/QuarterlyExpoTests.cs`](../Assets/Tests/EditMode/QuarterlyExpoTests.cs) | 修改 |
| [`Assets/Tests/EditMode/QuestTests.cs`](../Assets/Tests/EditMode/QuestTests.cs) | 修改 |
| [`Assets/Tests/EditMode/SessionTests.cs`](../Assets/Tests/EditMode/SessionTests.cs) | 修改 |
| [`Assets/Tests/EditMode/ShelfItemCapacityTests.cs`](../Assets/Tests/EditMode/ShelfItemCapacityTests.cs) | 修改 |
| [`Assets/Tests/EditMode/ShelfTests.cs`](../Assets/Tests/EditMode/ShelfTests.cs) | 修改 |
| [`Assets/Tests/EditMode/ShopCoreGameplayTests.cs`](../Assets/Tests/EditMode/ShopCoreGameplayTests.cs) | 修改 |
| [`Assets/Tests/EditMode/ShopDockInteractionTests.cs`](../Assets/Tests/EditMode/ShopDockInteractionTests.cs) | 修改 |
| [`Assets/Tests/EditMode/ShopManageTests.cs`](../Assets/Tests/EditMode/ShopManageTests.cs) | 修改 |
| [`Assets/Tests/EditMode/ShopTests.cs`](../Assets/Tests/EditMode/ShopTests.cs) | 修改 |
| [`Assets/Tests/EditMode/UiCleanupTests.cs`](../Assets/Tests/EditMode/UiCleanupTests.cs) | 修改 |
| [`Assets/Tests/EditMode/VenueSponsorshipAndStoryTests.cs`](../Assets/Tests/EditMode/VenueSponsorshipAndStoryTests.cs) | 修改 |
| [`Assets/Tests/EditMode/WarehouseBoxInteractionTests.cs`](../Assets/Tests/EditMode/WarehouseBoxInteractionTests.cs) | 修改 |
| [`Assets/Tests/EditMode/WarehouseCapacityTests.cs`](../Assets/Tests/EditMode/WarehouseCapacityTests.cs) | 修改 |
| [`Assets/Tests/EditMode/WorkshopRegressionTests.cs`](../Assets/Tests/EditMode/WorkshopRegressionTests.cs) | 修改 |

### 设计与验收文档

| 文件 | 变更 |
| --- | --- |
| [`docs/01-roadmap.md`](01-roadmap.md) | 修改 |
| [`docs/02-design.md`](02-design.md) | 修改 |
| [`docs/03-decisions.md`](03-decisions.md) | 修改 |
| [`docs/04-3c-and-world.md`](04-3c-and-world.md) | 修改 |
| [`docs/07-vs1-acceptance.md`](07-vs1-acceptance.md) | 修改 |
| [`docs/08-current-status.md`](08-current-status.md) | 修改 |
| [`docs/145-current-game-and-store-management-2026-11-19.md`](145-current-game-and-store-management-2026-11-19.md) | 修改 |

### 四区娱乐场所概念图

| 文件 | 变更 |
| --- | --- |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/01-弹珠店.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/01-%E5%BC%B9%E7%8F%A0%E5%BA%97.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/02-抓娃娃小铺.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/02-%E6%8A%93%E5%A8%83%E5%A8%83%E5%B0%8F%E9%93%BA.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/03-地下牌庄.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/03-%E5%9C%B0%E4%B8%8B%E7%89%8C%E5%BA%84.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/04-街坊歌房.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/04-%E8%A1%97%E5%9D%8A%E6%AD%8C%E6%88%BF.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/05-街坊餐厅.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/05-%E8%A1%97%E5%9D%8A%E9%A4%90%E5%8E%85.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/06-街坊酒吧.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/06-%E8%A1%97%E5%9D%8A%E9%85%92%E5%90%A7.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/09-社区台球厅.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/09-%E7%A4%BE%E5%8C%BA%E5%8F%B0%E7%90%83%E5%8E%85.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/10-社区电影院.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/10-%E7%A4%BE%E5%8C%BA%E7%94%B5%E5%BD%B1%E9%99%A2.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/11-邻里歌房.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/11-%E9%82%BB%E9%87%8C%E6%AD%8C%E6%88%BF.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/12-邻里餐厅.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/12-%E9%82%BB%E9%87%8C%E9%A4%90%E5%8E%85.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/13-邻里酒吧.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/13-%E9%82%BB%E9%87%8C%E9%85%92%E5%90%A7.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/15-公园电影院.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/15-%E5%85%AC%E5%9B%AD%E7%94%B5%E5%BD%B1%E9%99%A2.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/16-云庭歌房.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/16-%E4%BA%91%E5%BA%AD%E6%AD%8C%E6%88%BF.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/17-云庭餐厅.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/17-%E4%BA%91%E5%BA%AD%E9%A4%90%E5%8E%85.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/18-云庭酒吧.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/18-%E4%BA%91%E5%BA%AD%E9%85%92%E5%90%A7.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/20-星苑歌房.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/20-%E6%98%9F%E8%8B%91%E6%AD%8C%E6%88%BF.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/21-星苑餐厅.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/21-%E6%98%9F%E8%8B%91%E9%A4%90%E5%8E%85.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/22-星苑酒吧.png`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/22-%E6%98%9F%E8%8B%91%E9%85%92%E5%90%A7.png) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/README.md`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/README.md) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/四区全览.jpg`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/%E5%9B%9B%E5%8C%BA%E5%85%A8%E8%A7%88.jpg) | 新增 |
| [`docs/art-direction/concept/休闲场所室内概念-2026-11-30/歌房与酒吧对照.jpg`](art-direction/concept/%E4%BC%91%E9%97%B2%E5%9C%BA%E6%89%80%E5%AE%A4%E5%86%85%E6%A6%82%E5%BF%B5-2026-11-30/%E6%AD%8C%E6%88%BF%E4%B8%8E%E9%85%92%E5%90%A7%E5%AF%B9%E7%85%A7.jpg) | 新增 |

### 场内活动复拍

| 文件 | 变更 |
| --- | --- |
| [`docs/art-direction/implemented/场内活动复拍-20261130/bar-person.jpg`](art-direction/implemented/%E5%9C%BA%E5%86%85%E6%B4%BB%E5%8A%A8%E5%A4%8D%E6%8B%8D-20261130/bar-person.jpg) | 新增 |
| [`docs/art-direction/implemented/场内活动复拍-20261130/bar-room.jpg`](art-direction/implemented/%E5%9C%BA%E5%86%85%E6%B4%BB%E5%8A%A8%E5%A4%8D%E6%8B%8D-20261130/bar-room.jpg) | 新增 |
| [`docs/art-direction/implemented/场内活动复拍-20261130/dinner-person.jpg`](art-direction/implemented/%E5%9C%BA%E5%86%85%E6%B4%BB%E5%8A%A8%E5%A4%8D%E6%8B%8D-20261130/dinner-person.jpg) | 新增 |
| [`docs/art-direction/implemented/场内活动复拍-20261130/dinner-room.jpg`](art-direction/implemented/%E5%9C%BA%E5%86%85%E6%B4%BB%E5%8A%A8%E5%A4%8D%E6%8B%8D-20261130/dinner-room.jpg) | 新增 |
| [`docs/art-direction/implemented/场内活动复拍-20261130/ktv-person.jpg`](art-direction/implemented/%E5%9C%BA%E5%86%85%E6%B4%BB%E5%8A%A8%E5%A4%8D%E6%8B%8D-20261130/ktv-person.jpg) | 新增 |
| [`docs/art-direction/implemented/场内活动复拍-20261130/ktv-room.jpg`](art-direction/implemented/%E5%9C%BA%E5%86%85%E6%B4%BB%E5%8A%A8%E5%A4%8D%E6%8B%8D-20261130/ktv-room.jpg) | 新增 |
| [`docs/art-direction/implemented/场内活动复拍-20261130/三处场内对照.jpg`](art-direction/implemented/%E5%9C%BA%E5%86%85%E6%B4%BB%E5%8A%A8%E5%A4%8D%E6%8B%8D-20261130/%E4%B8%89%E5%A4%84%E5%9C%BA%E5%86%85%E5%AF%B9%E7%85%A7.jpg) | 新增 |

### 预告片预览

| 文件 | 变更 |
| --- | --- |
| [`output/steam-trailer-preview/PETSHOP-从这间小店开始-v13.mp4`](https://github.com/Siyuan-Yu/PCShop/blob/2354896a9b02a530ac326e84749d63fcfee0596d/output/steam-trailer-preview/PETSHOP-%E4%BB%8E%E8%BF%99%E9%97%B4%E5%B0%8F%E5%BA%97%E5%BC%80%E5%A7%8B-v13.mp4) | 新增 |
| [`output/steam-trailer-preview/PETSHOP-门店实拍-v13.mp4`](https://github.com/Siyuan-Yu/PCShop/blob/2354896a9b02a530ac326e84749d63fcfee0596d/output/steam-trailer-preview/PETSHOP-%E9%97%A8%E5%BA%97%E5%AE%9E%E6%8B%8D-v13.mp4) | 新增 |

### 取景工具

| 文件 | 变更 |
| --- | --- |
| [`tools/district-art-capture/props/ScenePropReviewOnce.cs`](../tools/district-art-capture/props/ScenePropReviewOnce.cs) | 新增 |
