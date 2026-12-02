# 2026 年 12 月 2 日当前工程与 Windows 构建

游戏构建基线为 `main` 的 `a70287b5a0789d06dfb58b3cdf3934e2d03c7bf6`。本文汇总这个版本的玩法、交付和验证状态，记录其后工作区中可见的 17 项资源与工具变更。后续模型和宣传片素材目前保存在本机。

## 主分支游戏内容

| 内容 | 当前状态与查阅入口 |
| --- | --- |
| 四区、人物和开场 | 青湾市分旧塔、桥东、林荫里和云庭。开场 CG 后进入角色创建。角色可换预览视角，家中衣柜可换装和重新捏脸。地铁有进度转场，回家睡觉的导航会继续到床边。[四区主线与全量玩法](176-current-content-and-delivery-2026-12-01.md) · [角色与通勤修订](180-main-delivery-2026-12-02.md#角色住处和通勤) |
| 门店、地图和经营 | 包含电脑店、服装店、模型手办店、宠物用品店、二手旧物店和餐馆。房源地图、中介延期交房提示、商品详情、采购购物车、岗位必需与可选标记、货架陈列和字体层级已有交付记录。[经营界面](180-main-delivery-2026-12-02.md#经营地图和界面) · [地图与物件修订](179-complete-delivery-2026-12-01.md) |
| 金融、直播和休闲 | 证券走势图可以同屏看多股曲线并查看单股 K 线，直播间有六档礼物。休闲内容包括钓鱼、划船、弹珠机、德州扑克、台球、赛车、五人制足球、点球和篮球等。赛事以实际结果结算。[全量玩法索引](176-current-content-and-delivery-2026-12-01.md#当前全量玩法索引) · [直播、证券和赛事](180-main-delivery-2026-12-02.md#直播证券和赛事) |
| 美术和字体 | 195 件物件的概念与实拍可逐件对应，上轮另修订了镜子、货架商品和一批网格、法线。正文和签名字体各自有来源及许可证记录。[全物件图册与实拍](art-direction/implemented/全物件建模实机-20261130/README.md) · [字体与许可](asset-log.md#2026-12-01-游戏字体与商用授权) |
| Steam 成就 | 首发 100 项，容易 36 项、进阶 36 项、稀有 28 项。游戏内进度、存档、200 张徽章和简中、英文导入资料已入库。正式 Steam App ID 配置仍为 `0`，后台导入、发布及实际账号解锁待联调。[100 项成就清单](steam-achievements/首发成就明细.md) · [Steam 配置说明](steam-achievements/README.md) |
| 音乐和音效 | 11 首循环曲、4 段提示音乐、95 个短音效、6 条循环环境声已接入。编辑器里的「作弊 → 试听游戏音效」可分类试听。实机混音和循环接缝仍待确认。[音效逐项触发位置](audio/音效清单.md) · [配乐与音效来源](audio/音乐来源台账.md) |

游戏基线相对上一版的 385 条文件路径已经逐项归档。[主分支完整交付与逐文件清单](180-main-delivery-2026-12-02.md#逐文件清单)

## 本地 Windows x64 构建

| 项目 | 记录 |
| --- | --- |
| 构建完成 | 2026 年 12 月 2 日 09:55，中国标准时间 |
| 工具与入口 | Unity `2022.3.6f1` · `WindowsPlayerBuild.Run` · `StandaloneWindows64` |
| 游戏入口 | `D:/UnityProjects/PCShop/PCShop/Builds/Windows-x64-main-a70287b5-20261202-095011/PCShopSell.exe` |
| 大小 | Unity 构建报告为 640,494,894 字节，入口程序为 666,624 字节 |
| 入口程序 SHA-256 | `AFAEBFC54B8E3B45D46F007C9A68BB06A28D53C96E100F2630298385281049FA` |
| 验证 | Unity 返回成功，静态核对了 x64 程序头、Unity 播放器、游戏数据、Core 与 Game 程序集。包内 Steam 库与仓库版本的 SHA-256 相同。 |
| 交付方式 | 完整游戏文件夹保存在本地。保留 exe 和同目录的数据文件，直接运行 exe。 |

这次构建使用已提交的游戏版本。下列 8 件模型在打包后修改，仍需后续构建才会进入 Windows 包。此次交接记录依据构建日志和静态文件检查，实机启动与 Unity 用例仍待执行。

## 工作区模型与制作工具

晨湾航行改用统一的船壳放样与栏杆结构，并调整甲板、窗舱、救生圈、灯具及展示朝向。雨巷守望修订了人物轮廓、帽子、雨具、展示姿态与钟楼工坊结构。两组在生成阶段加入暖色旧漆与织物纹理。下表的三角面数来自模型文件头。[图册原编号与商品名称](art-direction/implemented/全物件建模实机-20261130/README.md)

| 编号与商品 | 工作区修改的模型 | 三角面数 |
| --- | --- | ---: |
| 098 晨湾·邮差小艇 | `Assets/Resources/SceneProps/model_harbor_skiff.pcmodel` | 3,200 → 4,440 |
| 099 晨湾·雾灯巡航船 | `Assets/Resources/SceneProps/model_harbor_beacon.pcmodel` | 3,200 → 6,000 |
| 100 晨湾·潮汐渡轮 | `Assets/Resources/SceneProps/model_harbor_tide.pcmodel` | 3,200 → 9,000 |
| 101 雨巷·纸伞邮差 | `Assets/Resources/SceneProps/model_rainbot_courier.pcmodel` | 5,624 → 5,904 |
| 102 雨巷·钟表修理员 | `Assets/Resources/SceneProps/model_rainbot_repairer.pcmodel` | 7,840 → 7,840 |
| 103 雨巷·夜巡灯手 | `Assets/Resources/SceneProps/model_rainbot_nightwatch.pcmodel` | 3,200 → 3,816 |
| 110 晨湾·远航旗舰 | `Assets/Resources/SceneProps/model_harbor_flagship.pcmodel` | 3,200 → 20,852 |
| 111 雨巷·钟楼工坊 | `Assets/Resources/SceneProps/model_rainbot_workshop.pcmodel` | 3,200 → 16,040 |

| 状态 | 本机制作工具 | 对应改动 |
| --- | --- | --- |
| 修改 | `tools/art/build-prop-details.py` | 接入两组模型生成逻辑及磨损漆面，保留商品编号。 |
| 修改 | `tools/art/refine_catalogue_surfaces.py` | 调整目录表面加工范围，使本轮船模和重建模型保留生成的材质。 |
| 新增 | `tools/art/harbor_miniatures.py` | 晨湾四款船模的放样、各部件及摆放姿态。 |
| 新增 | `tools/art/rain_alley_miniatures.py` | 雨巷夜巡灯手和钟楼工坊的几何、材质及部件。 |

已核对模型文件头和生成脚本的商品编号。高面数模型在大量陈列时的表现、摆放和视觉效果仍待实机复核。

## 工作区宣传片与实拍素材

v59 成片为 3840 × 2160、30 帧每秒，共 2,818 帧，约 1 分 33.9 秒。剪辑表有 55 段，最后一段连续航拍 225 帧。成片配乐使用游戏曲目 Expansion 的剪辑版。v58 的剪辑时间线为 3,522 帧，约 1 分 57.4 秒。两版素材包保留实拍原帧、分镜、音轨和剪辑表。

| 工作区状态 | 文件 | 用途与大小 |
| --- | --- | --- |
| 新增 | `output/steam-trailer-preview/PETSHOP-从这间小店开始-v59-4K.mp4` | v59 4K 成片，516,639,448 字节。 |
| 新增 | `output/steam-trailer-sources/v58-4K-实拍与剪辑素材.zip` | v58 剪辑工程素材，共 3,124 个文件，5,706,921,948 字节。 |
| 新增 | `output/steam-trailer-sources/v59-4K-实拍与剪辑素材.zip` | v59 剪辑工程素材，共 3,071 个文件，5,517,892,624 字节，含实拍记录和时间线。 |
| 新增 | `output/steam-trailer-sources/v59-手办与船模实机对照.jpg` | 1,720 × 1,240 的实机对照图，362,400 字节。 |
| 本地移除 | `output/steam-trailer-preview/PETSHOP-从这间小店开始-v57.mp4` | 仓库基线里的 v57 仍可查看。[主分支基线中的 v57](../output/steam-trailer-preview/PETSHOP-从这间小店开始-v57.mp4) |

成片尺寸与时长来自 MP4 容器，分镜数来自素材包内的剪辑表。素材包目录已核对。当前记录覆盖 8 件模型、4 份制作脚本、4 份新增宣传素材和 1 项本地删除，共 17 项工作区变更。
