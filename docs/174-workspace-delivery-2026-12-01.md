# 弹珠机、地下牌庄与本次工作区交付

2026 年 12 月 1 日，分支 `art/experiment`，上次提交 `ffc24a14`。本次清单共 49 个文件，其中新增 37 个、修改 12 个。游戏此前的内容可查阅[现有玩法与上次交接](173-current-game-and-changes-2026-11-30.md)。

## 两个游玩入口

- **弹珠店**　营业期间在机柜前购珠并开始游玩。选铜、银、金或紫晶珠，以 A/D 或左右方向键瞄准，按住空格或发射按钮连续发射。三号机左侧导轨通向窄槽，右上扇形钉阵分流，三组导板随时间移动。四个槽从左至右分别返还 5、1、2、2 颗同档弹珠。
- **地下牌庄**　晚间营业时换筹码入桌，每次随机 4～8 人，含玩家。桌上可见各座筹码、庄位、当前行动和底池。常用操作包括过牌或跟注、加注、弃牌及打完本手离桌。继续下一手会保留同一桌人员。

## 实机验收

从营业时段的换珠、换筹码入口进入，在独立工程副本的 Unity Play Mode 中完成同机位复拍。按项目既有的 RGB 对照方法，整图相似度分别为 **96.55%** 和 **96.40%**，均达到 95% 的画面对照目标。另有四人桌实拍，便于检查人数较少时的布局。此次验收未运行自动化测试，弹珠长期返珠率未作统计。[定稿、实拍与计量方法](art-direction/implemented/休闲玩法-20261201/README.md)

## 同批宠物与宣传内容

随行和代养中的猫狗共用脚掌动作，按移动距离推进步态。代养区调整了行走、停步、转身和嗅闻等行为。本次同时归档股市涨跌与行情群像 4 张，以及《从这间小店开始》v29 至 v37 的全部 9 个 MP4。视频清单列出各文件实测时长与大小。 当前交付目录仅保留[主片 v57](../output/steam-trailer-preview/PETSHOP-从这间小店开始-v57.mp4)，旧版主片链接指向归档提交。

## 游戏脚本与 Unity 元数据（15 个文件）

| 状态 | 文件 | 内容 |
| --- | --- | --- |
| 修改 | [CityLife.Leisure.cs](../Assets/Scripts/Core/Session/CityLife.Leisure.cs) | 更新牌庄的入桌人数说明。 |
| 修改 | [GameSession.LeisureGames.cs](../Assets/Scripts/Core/Session/GameSession.LeisureGames.cs) | 换筹码后开桌，传入同行人的身份与姓名。 |
| 修改 | [LeisureMachines.cs](../Assets/Scripts/Core/Session/LeisureMachines.cs) | 为三号机定义分流轨、扇形钉阵、活动导板和返珠槽，球按同一套几何数据碰撞。 |
| 修改 | [LeisurePoker.cs](../Assets/Scripts/Core/Session/LeisurePoker.cs) | 开桌时随机选取 4～8 个座位，设定初始筹码和同行者，续手沿用原桌。 |
| 新增 | [LeisurePlayStage.cs](../Assets/Scripts/Game/Runtime/LeisurePlayStage.cs) | 建立玩法特写相机，投影座位与牌面，绘制发射口、活动导板和飞行中的弹珠。 |
| 新增 | [LeisurePlayStage.cs.meta](../Assets/Scripts/Game/Runtime/LeisurePlayStage.cs.meta) | Unity 为 LeisurePlayStage.cs 保存的资源标识。 |
| 新增 | [LeisureRoomArt.Play.cs](../Assets/Scripts/Game/Runtime/LeisureRoomArt.Play.cs) | 用项目已有的角色、服装、坐姿和场所材质构建机柜及牌桌特写。 |
| 新增 | [LeisureRoomArt.Play.cs.meta](../Assets/Scripts/Game/Runtime/LeisureRoomArt.Play.cs.meta) | Unity 为 LeisureRoomArt.Play.cs 保存的资源标识。 |
| 修改 | [LeisureRoomArt.cs](../Assets/Scripts/Game/Runtime/LeisureRoomArt.cs) | 牌桌特写单独控制桌底接触阴影。 |
| 修改 | [LeisureRoomEquipment.cs](../Assets/Scripts/Game/Runtime/LeisureRoomEquipment.cs) | 抽出可复用的机柜构造方法，供场所和玩法特写使用。 |
| 修改 | [PetCompanionMotion.cs](../Assets/Scripts/Game/Runtime/PetCompanionMotion.cs) | 以实际位移推进步态，猫狗跟随时调用统一的脚掌姿态计算。 |
| 修改 | [PetSceneModels.Animals.cs](../Assets/Scripts/Game/Runtime/PetSceneModels.Animals.cs) | 调整腿部和脚掌的层级与落脚姿态，协调支撑、抬脚及挥爪动作。 |
| 修改 | [ShopInteriorView.Pets.cs](../Assets/Scripts/Game/Runtime/ShopInteriorView.Pets.cs) | 调整代养区的巡游路径、转向与加减速，加入嗅闻、梳理和好奇张望时的头部与前爪动作。 |
| 修改 | [GameUi.LeisureGames.cs](../Assets/Scripts/Game/UI/GameUi.LeisureGames.cs) | 重做选珠、方向、发射和牌桌操作区，使筹码、庄位、手牌与行动状态跟随实际座位。 |
| 修改 | [LeisureBoardGraphic.cs](../Assets/Scripts/Game/UI/LeisureBoardGraphic.cs) | 移除旧版二维弹珠盘绘制，保留台球画面。 |

## 界面设计过程（13 个文件）

| 状态 | 文件 | 内容 |
| --- | --- | --- |
| 新增 | [01-弹珠机-概念.png](art-direction/concept/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95%E7%95%8C%E9%9D%A2-20261201/01-%E5%BC%B9%E7%8F%A0%E6%9C%BA-%E6%A6%82%E5%BF%B5.png) | 弹珠机-概念，1672 × 941。 |
| 新增 | [02-德扑-概念.png](art-direction/concept/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95%E7%95%8C%E9%9D%A2-20261201/02-%E5%BE%B7%E6%89%91-%E6%A6%82%E5%BF%B5.png) | 德扑-概念，1672 × 941。 |
| 新增 | [03-弹珠机-实机风格修订.png](art-direction/concept/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95%E7%95%8C%E9%9D%A2-20261201/03-%E5%BC%B9%E7%8F%A0%E6%9C%BA-%E5%AE%9E%E6%9C%BA%E9%A3%8E%E6%A0%BC%E4%BF%AE%E8%AE%A2.png) | 弹珠机-实机风格修订，1672 × 941。 |
| 新增 | [04-德扑-实机风格修订.png](art-direction/concept/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95%E7%95%8C%E9%9D%A2-20261201/04-%E5%BE%B7%E6%89%91-%E5%AE%9E%E6%9C%BA%E9%A3%8E%E6%A0%BC%E4%BF%AE%E8%AE%A2.png) | 德扑-实机风格修订，1672 × 941。 |
| 新增 | [05-弹珠机-材质与图标.png](art-direction/concept/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95%E7%95%8C%E9%9D%A2-20261201/05-%E5%BC%B9%E7%8F%A0%E6%9C%BA-%E6%9D%90%E8%B4%A8%E4%B8%8E%E5%9B%BE%E6%A0%87.png) | 弹珠机-材质与图标，1672 × 941。 |
| 新增 | [06-德扑-材质与图标.png](art-direction/concept/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95%E7%95%8C%E9%9D%A2-20261201/06-%E5%BE%B7%E6%89%91-%E6%9D%90%E8%B4%A8%E4%B8%8E%E5%9B%BE%E6%A0%87.png) | 德扑-材质与图标，1671 × 941。 |
| 新增 | [07-弹珠机-柜台实拍对照版.png](art-direction/concept/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95%E7%95%8C%E9%9D%A2-20261201/07-%E5%BC%B9%E7%8F%A0%E6%9C%BA-%E6%9F%9C%E5%8F%B0%E5%AE%9E%E6%8B%8D%E5%AF%B9%E7%85%A7%E7%89%88.png) | 弹珠机-柜台实拍对照版，1672 × 941。 |
| 新增 | [08-德扑-柜台实拍对照版.png](art-direction/concept/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95%E7%95%8C%E9%9D%A2-20261201/08-%E5%BE%B7%E6%89%91-%E6%9F%9C%E5%8F%B0%E5%AE%9E%E6%8B%8D%E5%AF%B9%E7%85%A7%E7%89%88.png) | 德扑-柜台实拍对照版，1672 × 941。 |
| 新增 | [09-弹珠机-进阶窄槽盘.png](art-direction/concept/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95%E7%95%8C%E9%9D%A2-20261201/09-%E5%BC%B9%E7%8F%A0%E6%9C%BA-%E8%BF%9B%E9%98%B6%E7%AA%84%E6%A7%BD%E7%9B%98.png) | 弹珠机-进阶窄槽盘，1672 × 941。 |
| 新增 | [10-德扑-八人桌.png](art-direction/concept/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95%E7%95%8C%E9%9D%A2-20261201/10-%E5%BE%B7%E6%89%91-%E5%85%AB%E4%BA%BA%E6%A1%8C.png) | 德扑-八人桌，1671 × 941。 |
| 新增 | [制作记录.json](art-direction/concept/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95%E7%95%8C%E9%9D%A2-20261201/%E5%88%B6%E4%BD%9C%E8%AE%B0%E5%BD%95.json) | 原始制作记录。 |
| 新增 | [实机风格修订记录.json](art-direction/concept/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95%E7%95%8C%E9%9D%A2-20261201/%E5%AE%9E%E6%9C%BA%E9%A3%8E%E6%A0%BC%E4%BF%AE%E8%AE%A2%E8%AE%B0%E5%BD%95.json) | 原始制作记录。 |
| 新增 | [材质与图标修订记录.json](art-direction/concept/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95%E7%95%8C%E9%9D%A2-20261201/%E6%9D%90%E8%B4%A8%E4%B8%8E%E5%9B%BE%E6%A0%87%E4%BF%AE%E8%AE%A2%E8%AE%B0%E5%BD%95.json) | 原始制作记录。 |

## 定稿、实拍与验收（6 个文件）

| 状态 | 文件 | 内容 |
| --- | --- | --- |
| 新增 | [README.md](art-direction/implemented/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95-20261201/README.md) | 拍摄入口、对照原图、指标与验证边界。 |
| 新增 | [三号弹珠机-定稿.png](art-direction/implemented/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95-20261201/%E4%B8%89%E5%8F%B7%E5%BC%B9%E7%8F%A0%E6%9C%BA-%E5%AE%9A%E7%A8%BF.png) | 三号弹珠机-定稿，1440 × 800。 |
| 新增 | [八人德州扑克-定稿.png](art-direction/implemented/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95-20261201/%E5%85%AB%E4%BA%BA%E5%BE%B7%E5%B7%9E%E6%89%91%E5%85%8B-%E5%AE%9A%E7%A8%BF.png) | 八人德州扑克-定稿，1440 × 800。 |
| 新增 | [地下牌庄-八人桌.png](art-direction/implemented/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95-20261201/%E5%9C%B0%E4%B8%8B%E7%89%8C%E5%BA%84-%E5%85%AB%E4%BA%BA%E6%A1%8C.png) | 地下牌庄-八人桌，1440 × 800。 |
| 新增 | [地下牌庄-四人桌.png](art-direction/implemented/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95-20261201/%E5%9C%B0%E4%B8%8B%E7%89%8C%E5%BA%84-%E5%9B%9B%E4%BA%BA%E6%A1%8C.png) | 地下牌庄-四人桌，1440 × 800。 |
| 新增 | [弹珠机-三号窄槽盘.png](art-direction/implemented/%E4%BC%91%E9%97%B2%E7%8E%A9%E6%B3%95-20261201/%E5%BC%B9%E7%8F%A0%E6%9C%BA-%E4%B8%89%E5%8F%B7%E7%AA%84%E6%A7%BD%E7%9B%98.png) | 弹珠机-三号窄槽盘，1440 × 800。 |

## 宣传片美术（4 个文件）

| 状态 | 文件 | 内容 |
| --- | --- | --- |
| 新增 | [大涨.png](art-direction/implemented/%E8%82%A1%E5%B8%82%E6%B6%A8%E8%B7%8C%E5%AE%A3%E4%BC%A0%E7%89%87CG/%E5%A4%A7%E6%B6%A8.png) | 股市涨跌宣传片CG，大涨画面，1672 × 941。 |
| 新增 | [大跌.png](art-direction/implemented/%E8%82%A1%E5%B8%82%E6%B6%A8%E8%B7%8C%E5%AE%A3%E4%BC%A0%E7%89%87CG/%E5%A4%A7%E8%B7%8C.png) | 股市涨跌宣传片CG，大跌画面，1672 × 941。 |
| 新增 | [回落.png](art-direction/implemented/%E8%A1%8C%E6%83%85%E7%BE%A4%E5%83%8F-v34/%E5%9B%9E%E8%90%BD.png) | 行情群像-v34，回落画面，1672 × 941。 |
| 新增 | [报喜.png](art-direction/implemented/%E8%A1%8C%E6%83%85%E7%BE%A4%E5%83%8F-v34/%E6%8A%A5%E5%96%9C.png) | 行情群像-v34，报喜画面，1672 × 941。 |

## 宣传片视频（9 个文件）

| 状态 | 文件 | 内容 |
| --- | --- | --- |
| 新增 | [PETSHOP-从这间小店开始-v29.mp4](https://github.com/Siyuan-Yu/PCShop/blob/97fdc5e60738283ed10775a092b9d54deddfd3e9/output/steam-trailer-preview/PETSHOP-%E4%BB%8E%E8%BF%99%E9%97%B4%E5%B0%8F%E5%BA%97%E5%BC%80%E5%A7%8B-v29.mp4) | 51.37 秒，24.81 MiB。 |
| 新增 | [PETSHOP-从这间小店开始-v30.mp4](https://github.com/Siyuan-Yu/PCShop/blob/97fdc5e60738283ed10775a092b9d54deddfd3e9/output/steam-trailer-preview/PETSHOP-%E4%BB%8E%E8%BF%99%E9%97%B4%E5%B0%8F%E5%BA%97%E5%BC%80%E5%A7%8B-v30.mp4) | 66.67 秒，20.59 MiB。 |
| 新增 | [PETSHOP-从这间小店开始-v31.mp4](https://github.com/Siyuan-Yu/PCShop/blob/97fdc5e60738283ed10775a092b9d54deddfd3e9/output/steam-trailer-preview/PETSHOP-%E4%BB%8E%E8%BF%99%E9%97%B4%E5%B0%8F%E5%BA%97%E5%BC%80%E5%A7%8B-v31.mp4) | 73.70 秒，20.32 MiB。 |
| 新增 | [PETSHOP-从这间小店开始-v32.mp4](https://github.com/Siyuan-Yu/PCShop/blob/97fdc5e60738283ed10775a092b9d54deddfd3e9/output/steam-trailer-preview/PETSHOP-%E4%BB%8E%E8%BF%99%E9%97%B4%E5%B0%8F%E5%BA%97%E5%BC%80%E5%A7%8B-v32.mp4) | 78.80 秒，21.19 MiB。 |
| 新增 | [PETSHOP-从这间小店开始-v33.mp4](https://github.com/Siyuan-Yu/PCShop/blob/97fdc5e60738283ed10775a092b9d54deddfd3e9/output/steam-trailer-preview/PETSHOP-%E4%BB%8E%E8%BF%99%E9%97%B4%E5%B0%8F%E5%BA%97%E5%BC%80%E5%A7%8B-v33.mp4) | 82.83 秒，22.28 MiB。 |
| 新增 | [PETSHOP-从这间小店开始-v34.mp4](https://github.com/Siyuan-Yu/PCShop/blob/97fdc5e60738283ed10775a092b9d54deddfd3e9/output/steam-trailer-preview/PETSHOP-%E4%BB%8E%E8%BF%99%E9%97%B4%E5%B0%8F%E5%BA%97%E5%BC%80%E5%A7%8B-v34.mp4) | 82.83 秒，22.53 MiB。 |
| 新增 | [PETSHOP-从这间小店开始-v35.mp4](https://github.com/Siyuan-Yu/PCShop/blob/97fdc5e60738283ed10775a092b9d54deddfd3e9/output/steam-trailer-preview/PETSHOP-%E4%BB%8E%E8%BF%99%E9%97%B4%E5%B0%8F%E5%BA%97%E5%BC%80%E5%A7%8B-v35.mp4) | 86.77 秒，23.23 MiB。 |
| 新增 | [PETSHOP-从这间小店开始-v36.mp4](https://github.com/Siyuan-Yu/PCShop/blob/97fdc5e60738283ed10775a092b9d54deddfd3e9/output/steam-trailer-preview/PETSHOP-%E4%BB%8E%E8%BF%99%E9%97%B4%E5%B0%8F%E5%BA%97%E5%BC%80%E5%A7%8B-v36.mp4) | 86.77 秒，22.99 MiB。 |
| 新增 | [PETSHOP-从这间小店开始-v37.mp4](https://github.com/Siyuan-Yu/PCShop/blob/97fdc5e60738283ed10775a092b9d54deddfd3e9/output/steam-trailer-preview/PETSHOP-%E4%BB%8E%E8%BF%99%E9%97%B4%E5%B0%8F%E5%BA%97%E5%BC%80%E5%A7%8B-v37.mp4) | 86.77 秒，23.20 MiB。 |

### v38 旧塔首店签约镜头

约 00:08.13–00:11.07 展示安居房产·旧塔店的「街尾空铺」。镜头按游戏签约单的标的、费用、条款和签名顺序重排。新档报价为小店 48㎡，首周租金 ¥2,000、押金 ¥2,000、中介费 ¥1,000，本次实付 ¥5,000，付款后余额 ¥10,000。原片中的「小林」签名和签约章按原节奏出现。全片共 2,603 帧，逐帧核对了合同镜头前后的画面，并校验了原片的 AAC 音轨。

### v39 货架与宠物寄养区复拍

00:14.40–00:20.33 的旧塔首店保留逐件上货，从过道斜拍，货架与收银台同时入镜。桥东宠物用品、林荫里旧物、云庭电脑配件三镜的正交相机尺寸由 0.94 调到 1.88，取景宽度加倍。

00:25.20–00:27.77 在小型寄养区使用游戏里的三只猫狗模型复拍。小狗走几步后嗅闻、抬头摆尾，灰猫停步抬爪，橘猫错开节奏走动回望。这段使用为宣传片编排的动作。按实拍机位逐帧取蒙皮网格，检查三只动物的屏幕轮廓、平面包围盒，以及与围栏、睡垫、食盆和猫砂盆的距离。77 帧内，相邻动物轮廓的最小水平间隔为 45 像素（1280×720）。成片维持 2,603 帧，AAC 音轨数据已与 v38 校验一致。

### v40 宠物造型与步态

寄养区与随行猫狗共用新版造型和落脚逻辑。肩胸通过前倾的颈部接到头部，前肢承重、后腿经跗关节连到脚掌。迈步按四足依次离地，肩胛随步幅移动，承重爪在世界坐标保留落点。灰猫和橘猫共用腿部结构，以毛色和背纹区分。

宣传片在 00:25.20–00:27.77 使用新版模型复拍了三只住客。离线拍摄每帧施加姿势后，使用 Unity 的 SkinnedMeshRenderer.BakeMesh 单独取得每只宠物当帧的网格再拍摄，避免在同一编辑器帧内反复渲染时沿用上一姿势。另录 96 帧固定侧面慢走，在同一地砖上比较改动前后的颈肩轮廓、抬脚和落脚。主片维持 2,603 帧，寄养镜头前后的画面与 v39 逐帧核对，音轨相同。[造型概念](art-direction/implemented/宠物造型与步态-20261201/造型概念.png) · [固定侧面步态对照](art-direction/implemented/宠物造型与步态-20261201/固定侧面步态对照.mp4) · [寄养区实机](art-direction/implemented/宠物造型与步态-20261201/寄养区实机.mp4)

### v41 座驾升级、赛车锦标赛与五人制足球

主片长 1 分 37.70 秒，共 2,931 帧，1280 × 720，30 fps。座驾升级的跑车在 00:43.70 切入真实赛道，保留追车视角、名次、计时、速度表和小地图。00:47.43 展示赛车总览右侧的车队积分榜，00:49.77 切到游戏里的赛车夺冠演出。

00:56.27 进入五人制比赛，保留比分、比赛时间和雷达。原来的禁区远景长 123 帧，本版取中场争球与推进的连续 62 帧，约 2.07 秒。00:58.33 展示足球赛历与积分，01:00.67 转到球队举杯，01:03.07 接回电影院。

比赛镜头以独立拍摄会话运行游戏的比赛模拟。两张积分榜沿用「青湾市运动界面·队徽版」的原始概念稿，画面从整页略推向右侧榜单，保留稿内的排名和数据。举杯画面取自游戏年度夺冠演出。赛事段分别使用游戏内 Circuit 和 Court 配乐。

[赛车总览原稿](art-direction/implemented/宣传片赛事段-20261201/06-赛车总览.png) · [足球赛历与积分原稿](art-direction/implemented/宣传片赛事段-20261201/02-足球赛历与积分.png) · [赛事段预览](art-direction/implemented/宣传片赛事段-20261201/座驾升级与赛事.mp4)

### v42 赛车超车实拍

00:43.70–00:47.43 替换为 112 帧连续的追车实机。拍摄车使用游戏内三级动力、电池、轮胎与转向改装，在正常竞速模拟中从第 3 名升到第 1 名。入镜速度为 167 km/h，出镜速度为 249 km/h，段内峰值 250 km/h。以 30 fps 原速剪入，逐帧核对名次、碰撞计数和赛中 HUD。主片其他 2,819 帧以及音轨与 v41 一致。[赛车镜头](art-direction/implemented/宣传片赛事段-20261201/赛车超车实拍.mp4)

### v43 开局造型与新版剧情 CG

主片长 1 分 39.90 秒。00:02.90 开始使用角色创建界面的两张游戏内试穿实拍，先看七分袖造型，再切回主角棕夹克。00:05.10 接新版起步出租屋插画 opening_arrival_v2。赛车与足球保留实机举杯的开头，各在 00:52.97、01:03.87 接游戏内 championship_racing、championship_football 冠军纪念 CG。赛车的连续超车取自 v42 原镜头。

### v44 裁员后的出租屋

开场裁员通知与字幕后，00:02.90 直接切到旧塔出租屋。移除角色创建与试穿的 66 帧，恢复对应时长的原混音。主片共 2,931 帧，长 1 分 37.70 秒。[主片 v44 历史版本](https://github.com/Siyuan-Yu/PCShop/blob/cba2767eec5ec5ee876ad6c362bb68676b643f22/output/steam-trailer-preview/PETSHOP-从这间小店开始-v44.mp4)

### v45 寄养区全景

00:22.50–00:25.20 的宠物店全景使用与当前游戏代码一致的猫狗模型及四足步态重新拍摄。三只住客错开迈步、嗅闻与抬爪的时机，每帧更新蒙皮姿势，再接此前定稿的近景。[寄养区连续片段](art-direction/implemented/宠物造型与步态-20261201/寄养区全景与近景.mp4)

### v46 货架展示顺序

开店准备保留第一组货架的上货过程。第一笔生意、顾客排队和现金连续入账之后，00:28.70–00:31.70 接三组不同门店的货架，再进入门店扩展。镜头与对应音轨同步调序，主片长 1 分 37.70 秒。

### v47 投资、赛事与社交

全片 1 分 44.60 秒。连续入账后先出开分店字幕，再看各店货架。投资段依次展示股票、住宅、显卡与手办店。座驾升级后接赛事字幕、赛车超车、五人制比赛、两项积分榜，以及赛车与足球的三维举杯演出。其后进入结伴看电影、打牌与酒吧的社交段。

### v48 投资镜头

全片 1 分 49.50 秒。宣传演示行情以各股前收为基准，四股先同步涨超 50%，次日同步跌超 50%。房产镜头使用城郊中介实拍与街区鸟瞰，逐项叠加多套住宅与商铺的示意成交。显卡沿用货架实拍，手办使用 Unity 商品模型复拍三组货架。两段浮层分别显示显卡和手办的示意市场报价。

## 项目文档（2 个文件）

| 状态 | 文件 | 内容 |
| --- | --- | --- |
| 修改 | [10-current-content.md](10-current-content.md) | 从项目内容总览链接到本次交付。 |
| 新增 | [174-workspace-delivery-2026-12-01.md](174-workspace-delivery-2026-12-01.md) | 本次交付说明、核对范围和逐文件索引。 |
