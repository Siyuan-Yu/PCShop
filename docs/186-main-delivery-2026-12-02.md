# 2026 年 12 月 2 日主分支交付

本次归档 `main` 在 `5bb910b0` 之后的工作区改动。四季场景、城郊打光、应用图标和此前已入库的宣传片发布记录沿用上一轮归档。[前一轮主分支交付](184-main-delivery-2026-12-02.md)

## 游戏本地化和简中文案

- 「设置 → 语言」提供简体中文、繁體中文、英语、日语、韩语、西班牙语、巴西葡萄牙语和法语。已接入 129 条菜单文案和 708 条游戏内文案，涵盖开场、煮饭和开店指引、任务卡、常用栏位、地图、25 条自我介绍、100 项游戏内成就，以及部分事件和预约界面。设置会刷新已接入的界面。任务、人物、地点和成就标识沿用原值。[本地化实施记录和完整文案表](185-game-localization-2026-12-02.md)
- 精简简中任务、介绍和操作提示，涉及旧塔入场与桥东引荐、看展与三期履约、开店招工与餐厅上菜、装机顺序、借贷与证券、手机应用、公司管店、直播和场馆活动。关键天数、件数、金额和操作条件保留在对应提示中。
- 四区后续剧情、人物对话分支、随机事件正文和结算、部分经营页面、动态通知、地点及商品数据、含字贴图仍有文案待接入。Steam 后台成就文案继续沿用现有导入表，八语变更应用于游戏内显示。[Steam 成就资料](steam-achievements/README.md)

## 地图和窗口焦点

- 湖区地图用加粗白字、蓝色标签和描边圆点突出「我的位置」。标签按文字长度伸缩，靠近视口边缘会让位，周围地点标签避开定位标记。已实拍查看法语和韩语地图的标签、图例和按钮。
- 桌面版「设置 → 显示」中可选择切换到其他窗口时暂停，或允许游戏继续运行。缺省为暂停，选项保存在本机。失焦会清除移动与长按输入，暂停当前赛车或五人制比赛，取消未完成的射门操作。macOS 构建脚本移除强制启用后台运行的设置。

## 创意工坊

- 主菜单和游戏内系统菜单提供创意工坊入口。首版衔接 Steam 订阅和本地作品目录，支持用样板导入、启用、预览和编辑店型、商品、居民及汽车。青湾灯塔模型社样板包含清单、预览图和 GLB 模型部件。[样板、制作规格与玩家操作](184-workshop-first-pass-2026-12-02.md)
- 作品连接原有签约、店型、货架、采购、库存、车辆、居民和普通俱乐部赛事流程。更换启用作品前创建独立存档备份。存档记录作品编号与已启用清单，缺少作品时保留关联数据并暂停相应功能。
- 正式 Steam App ID、工坊发布和订阅、两台设备的云存档、缺失作品恢复，以及完整版经营和赛事需再验收。仓库归档的是创意工坊代码和样板。

## 资源清理

- 删去 18 个已跟踪的素材文件，共 163.49 MiB。包括两套正式封面的文档副本、四季专题八张重复基准帧、酒吧目录三张通用聊天重复稿、赛事宣传目录两张重复原稿和城郊旧图档的三个 ZIP 包。现行 Unity 封面、原始实拍链接、通用对话定稿和体育联赛概念图保存在原有位置。[四季基准原帧入口](183-four-seasons-scenes.md) · [赛事定稿入口](174-workspace-delivery-2026-12-01.md) · [城郊图档索引](art-direction/old-quarter/图档索引.md)
- 本地历史 macOS 构建 `output/macOS-20261118-195623` 已清理，构建文档保留当时的记录。旧的本地构建镜像与缓存属于工作区清理。仓库清单记录 Git 管理的新增、修改和删除。[macOS 历史构建](135-macos-build-and-loading-camera-2026-11-18.md)

## 宣传片音轨

- 更新约 98.7 秒的 v71 纯配乐、含音效版音轨和 2560×1440 预览。配乐减少持续铺底，使用钢琴、尼龙吉他、鼓点和失真电吉他推进情绪。赛车镜头补充排气脉冲、换挡、驶过和轮胎声。更新两份渲染脚本及时间轴说明。[音轨制作、时间轴和复现入口](audio/给Codex的指令-宣传片配乐.md) · [仓库 2K 预览](https://github.com/Siyuan-Yu/PCShop/blob/cc5d84c7442289049c5c9d93f41096718ed9586c/output/steam-trailer-preview/PETSHOP-v71-%E6%83%85%E7%BB%AA%E9%85%8D%E4%B9%90%E7%89%88-2560x1440.mp4)
- 此次交付归档仓库里的试听素材。GitHub Release 中既有 4K 正式成片沿用原发布记录。配乐来源和后续发行事项见项目音频文档。[配乐来源台账](audio/音乐来源台账.md) · [既有 v71 发布记录](https://github.com/Siyuan-Yu/PCShop/releases/tag/trailer-v71)

## 核对范围

- 87 项改动中的 Unity 源码、编辑器代码、文案资源及相关测试源码，与已成功编译并完成界面预览的隔离副本逐字节一致。已有验证覆盖繁中开场和设置、法语和韩语地图、法语成就、后台设置界面。此次没有运行测试套件，也没有生成新发行包。
- 已检查两份音频渲染脚本的语法及媒体流。两份 MP3 为 44.1 kHz 立体声。2K 预览为 H.264、2560×1440、30 fps，AAC 音轨为 44.1 kHz 立体声。预览的新旧视频轨数据一致。

## 逐文件清单

<!-- delivery-manifest -->

共 136 项。新增 37 项，修改 81 项，删除 18 项。路径相对于仓库根目录。

| 状态 | 路径 |
| --- | --- |
| 修改 | `Assets/Editor/MacPlayerBuild.cs` |
| 新增 | `Assets/Resources/Localization/gameplay.json` |
| 新增 | `Assets/Resources/Localization/gameplay.json.meta` |
| 修改 | `Assets/Resources/Localization/menu.json` |
| 新增 | `Assets/Resources/WorkshopExample.meta` |
| 新增 | `Assets/Resources/WorkshopExample/beacon.glb.bytes` |
| 新增 | `Assets/Resources/WorkshopExample/beacon.glb.bytes.meta` |
| 新增 | `Assets/Resources/WorkshopExample/club_gt.glb.bytes` |
| 新增 | `Assets/Resources/WorkshopExample/club_gt.glb.bytes.meta` |
| 新增 | `Assets/Resources/WorkshopExample/club_wheel.glb.bytes` |
| 新增 | `Assets/Resources/WorkshopExample/club_wheel.glb.bytes.meta` |
| 新增 | `Assets/Resources/WorkshopExample/head.glb.bytes` |
| 新增 | `Assets/Resources/WorkshopExample/head.glb.bytes.meta` |
| 新增 | `Assets/Resources/WorkshopExample/jacket.glb.bytes` |
| 新增 | `Assets/Resources/WorkshopExample/jacket.glb.bytes.meta` |
| 新增 | `Assets/Resources/WorkshopExample/manifest.json.bytes` |
| 新增 | `Assets/Resources/WorkshopExample/manifest.json.bytes.meta` |
| 新增 | `Assets/Resources/WorkshopExample/preview.png.bytes` |
| 新增 | `Assets/Resources/WorkshopExample/preview.png.bytes.meta` |
| 修改 | `Assets/Scripts/Core/Home/Backpack.cs` |
| 修改 | `Assets/Scripts/Core/Inventory/ShelfPlanner.cs` |
| 修改 | `Assets/Scripts/Core/Session/DistrictNarrativeCatalog.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityPeople.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityRetail.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Districts.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Fixtures.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.PurchaseCatalog.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Racing.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.RacingMeetups.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Realty.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.RegionalGarages.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Retail.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Save.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Shops.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Social.cs` |
| 修改 | `Assets/Scripts/Core/Session/OwnedShop.cs` |
| 修改 | `Assets/Scripts/Core/Session/PhoneApps.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.Growth.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.Opening.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.VenueSponsorship.cs` |
| 修改 | `Assets/Scripts/Core/Session/Quests.cs` |
| 修改 | `Assets/Scripts/Core/Session/RacingCatalog.cs` |
| 修改 | `Assets/Scripts/Core/Session/SaveData.CityLife.cs` |
| 修改 | `Assets/Scripts/Core/Session/SaveData.cs` |
| 新增 | `Assets/Scripts/Core/Session/WorkshopContent.cs` |
| 新增 | `Assets/Scripts/Core/Session/WorkshopContent.cs.meta` |
| 修改 | `Assets/Scripts/Core/Shop/ShopSimulation.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/CrowdView.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/GameController.Workshop.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/GameController.Workshop.cs.meta` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameDisplaySettings.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/GameText.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/GameText.cs.meta` |
| 修改 | `Assets/Scripts/Game/Runtime/Mats.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/MenuLocalization.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/MotorPortraitArt.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/PlayerCharacterModel.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/SaveStore.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/SceneProductArt.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/SteamAchievementSync.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/SteamWorkshop.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/SteamWorkshop.cs.meta` |
| 修改 | `Assets/Scripts/Game/Runtime/VehiclePropArt.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/WorkshopLibrary.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/WorkshopLibrary.cs.meta` |
| 新增 | `Assets/Scripts/Game/Runtime/WorkshopMesh.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/WorkshopMesh.cs.meta` |
| 新增 | `Assets/Scripts/Game/Runtime/WorkshopModelPreview.cs` |
| 新增 | `Assets/Scripts/Game/Runtime/WorkshopModelPreview.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/BuildMinigame.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Achievements.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Agency.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Bank.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityNavigation.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CompanyGovernance.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.CreativeWorkshop.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.CreativeWorkshop.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.DialogueLayout.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.DisplaySettings.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Home.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HudSlim.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ItemPortraits.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.KolViewer.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.LakeMap.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.MainMenu.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Npc.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.OnsitePlay.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.OpeningMeal.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Panels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Quests.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Racing.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Retail.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Shop.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.ShopShelf.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.StockPhone.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Tip.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.VenueSponsorGuide.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.VenueSponsorship.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.cs` |
| 修改 | `Assets/Scripts/Game/UI/Ui.cs` |
| 修改 | `Assets/Tests/EditMode/MenuLocalizationTests.cs` |
| 修改 | `README.md` |
| 修改 | `docs/135-macos-build-and-loading-camera-2026-11-18.md` |
| 修改 | `docs/174-workspace-delivery-2026-12-01.md` |
| 修改 | `docs/183-four-seasons-scenes.md` |
| 新增 | `docs/184-workshop-first-pass-2026-12-02.md` |
| 新增 | `docs/185-game-localization-2026-12-02.md` |
| 新增 | `docs/186-main-delivery-2026-12-02.md` |
| 删除 | `docs/art-direction/concept/cover/正式封面-20261202/游戏用背景/MenuCover_Dusk.jpg` |
| 删除 | `docs/art-direction/concept/cover/正式封面-20261202/游戏用背景/MenuCover_Night.jpg` |
| 修改 | `docs/art-direction/concept/cover/正式封面-20261202/给Codex的指令.md` |
| 删除 | `docs/art-direction/concept/四季概念-20261202/01老城街巷/00-实机原帧.png` |
| 删除 | `docs/art-direction/concept/四季概念-20261202/02社区街区/00-实机原帧.png` |
| 删除 | `docs/art-direction/concept/四季概念-20261202/03公园湖景/00-实机原帧.png` |
| 删除 | `docs/art-direction/concept/四季概念-20261202/04花园别墅/00-实机原帧.png` |
| 删除 | `docs/art-direction/concept/四季概念-20261202/05摩天轮湖岸/00-实机原帧.png` |
| 删除 | `docs/art-direction/concept/四季概念-20261202/06老城钓鱼塘/00-实机原帧.png` |
| 删除 | `docs/art-direction/concept/四季概念-20261202/07湖心赛道/00-实机原帧.png` |
| 删除 | `docs/art-direction/concept/四季概念-20261202/08全城航拍/00-实机原帧.jpg` |
| 删除 | `docs/art-direction/concept/酒吧社交-20261202/20-新聊天v2-默认.jpg` |
| 删除 | `docs/art-direction/concept/酒吧社交-20261202/21-新聊天v2-对方给选项.jpg` |
| 删除 | `docs/art-direction/concept/酒吧社交-20261202/23-请喝一杯后进入聊天.jpg` |
| 修改 | `docs/art-direction/concept/酒吧社交-20261202/给Codex的指令.md` |
| 删除 | `docs/art-direction/implemented/宣传片赛事段-20261201/02-足球赛历与积分.png` |
| 删除 | `docs/art-direction/implemented/宣传片赛事段-20261201/06-赛车总览.png` |
| 删除 | `docs/art-direction/old-quarter/交付图档/城郊旧居立面与草地原画.zip` |
| 删除 | `docs/art-direction/old-quarter/交付图档/城郊旧居街_概念与实机原图.zip` |
| 删除 | `docs/art-direction/old-quarter/交付图档/城郊概念_多角度原图.zip` |
| 修改 | `docs/art-direction/old-quarter/图档索引.md` |
| 修改 | `docs/audio/宣传片/宣传片-情绪配乐-v71-98秒-含音效.mp3` |
| 修改 | `docs/audio/宣传片/宣传片-情绪配乐-v71-98秒.mp3` |
| 新增 | `docs/audio/给Codex的指令-宣传片配乐.md` |
| 修改 | `output/steam-trailer-preview/PETSHOP-v71-情绪配乐版-2560x1440.mp4` |
| 修改 | `tools/audio/render_trailer_score.py` |
| 修改 | `tools/audio/render_trailer_sfx.py` |
