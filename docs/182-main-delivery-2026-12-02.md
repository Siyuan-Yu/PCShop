# 2026 年 12 月 2 日主分支交付

本轮以 `main` 的 `b18773e6` 为基线，纳入 70 项工程变更，涵盖酒吧、通用对话、正式封面、户外色调、商品模型和宠物寄养场景。本文收录已有验证结果、14 张评审截图及本轮逐文件清单。此前的玩法、UI、Steam 成就、字体和音频见[主分支完整交付](180-main-delivery-2026-12-02.md)和[玩法总览及本地 Windows 构建](181-current-main-and-windows-2026-12-02.md)。

## 酒吧社交

- 四家酒吧常规入场后进入 3D 室内模式，右侧酒单与左下在场居民同时可见。酒保、玩家和居民各有吧台位置。居民从现有人物日程入座，界面呈现最多四位在场居民及预计离开时间。场景补充夜间暖灯，镜头给酒单留出空间，任务提示随酒吧状态栏下移。
- 酒单接入 8 款含酒精饮品、6 款无酒精饮品，每杯 60 分钟。使用场所价档，现金不足时提示。点单后可看剩余时间及进度、续杯或结算。自营酒吧自用免费，实际在场居民的消费按到访记账一次。预约和现场剧情活动继续使用各自入口。
- 点击 3D 名牌或在场人物卡可打开人物操作浮层，选择聊天或「请喝一杯」。请客 ¥28、熟悉度 +3，每位居民每晚限一次，夜晚按游戏时间 18:00 划分。首次请客可建立认识状态。饮酒后的微醺持续 3 或 4.5 游戏小时，期间限制小电驴、三轮车和汽车。微醺截止时间与当晚请客记录写入存档。

设计依据与实拍：[定稿及交互规范](art-direction/concept/酒吧社交-20261202/给Codex的指令.md) · [3D 吧台及酒单](art-direction/implemented/main-delivery-20261202/bar-menu.png) · [点人物的快捷操作](art-direction/implemented/main-delivery-20261202/bar-patron-actions.png) · [饮用进度](art-direction/implemented/main-delivery-20261202/bar-drink.png)

## 通用对话框

- 酒吧聊天、日常 NPC 与主线多步对话接入底部布局。1920 × 1080 下参考宽 1420、高 298、底部留 60，窄窗按可用宽度重排。场景使用全屏轻暗化和底部渐变，面板左侧为角色半身像，右侧放姓名、身份、熟悉度、正文与触发上下文支持的离开时间。
- 对话选项在底部按文字宽度排布，空间不足时换行。长正文可滚动，继续和离开留在操作区。支持数字键选项和键盘继续。已有反馈徽标、人物档案链接和世界内气泡继续呈现，带独立插画的对话走原有布局。

设计依据与实拍：[定稿及布局规范](art-direction/concept/聊天对话框改版-20261202/给Codex的指令.md) · [酒吧聊天](art-direction/implemented/main-delivery-20261202/bar-dialogue.png) · [对话选项](art-direction/implemented/main-delivery-20261202/dialogue-replies.png)

## 正式封面与主菜单

- 接入两张定稿背景，左侧留给标题和菜单。每次打开主菜单读取设备本地时间，06:00–17:59 显示金色黄昏，18:00–次日 05:59 显示暗调黄昏。删除旧封面图片及其 Unity 元数据，替换标题区原先的条纹雨棚。
- 中文使用霞鹜文楷两行标题「等我解套，就请你吃饭」与小字「（还没解）」，配深描边和投影。英文、日文均使用单行 `PETSHOP`。试玩标记放在标题与存档卡之间。存档卡、继续游戏、新游戏、读档、设置及退出沿用原交互。
- 满屏背景等比铺放。已有实拍覆盖 16:9、16:10、21:9、有无存档、回到主菜单及英文、日文。21:9 构图下保留小店、赛道及摩天轮外圈，轮脚部分被裁切。WebGL 试玩标记位置尚未独立实拍。

设计依据与实拍：[封面定稿及接入规范](art-direction/concept/cover/正式封面-20261202/给Codex的指令.md) · [金色黄昏](art-direction/implemented/main-delivery-20261202/menu-dusk.png) · [暗调黄昏](art-direction/implemented/main-delivery-20261202/menu-night.png) · [21:9](art-direction/implemented/main-delivery-20261202/menu-night-ultrawide.png)

## 户外全景与场景资源

以下为本次历史交付的画面。当前版本的城郊已随四季更新切换到全城共用的户外光照。[当前四季方案及复拍](183-four-seasons-scenes.md)

- 城郊保留暖黄，进入社区及后续区域逐步过渡到较中性的色调。同屏显示多个区段时，树冠、草地、铺地和水面按其世界坐标分别着色。街区边界采用 65 到 160 米的渐变区间，玩家移动时镜头的全局色调保持稳定。
- 全景这一组包含材质着色器、日间光照和后处理参数调整。地形、建筑、道路和植被的网格与摆位沿用原场景。下列商品模型和宠物动作属于本轮另外的资源改动。
- 晨湾航行四件船模调整了船壳、栏杆、甲板、窗舱、灯具和展示朝向。雨巷守望四件调整了帽子、雨具、角色姿势和钟楼工坊结构。制作脚本与磨损纹理生成一并入库，既有商品编号和 `.pcmodel` 路径保留。[商品编号及新旧三角面数](181-current-main-and-windows-2026-12-02.md#工作区模型与制作工具) · [v59 模型评审实拍](art-direction/implemented/main-delivery-20261202/miniatures-v59-review.jpg)
- 宠物寄养区的动物重新生成时，从各自巡游路径的当前位置开始，并面向移动方向。动物模型沿用资源库中已有版本。

全景实拍：[城郊](art-direction/implemented/main-delivery-20261202/panorama-outskirts.jpg) · [社区](art-direction/implemented/main-delivery-20261202/panorama-community.jpg) · [花园](art-direction/implemented/main-delivery-20261202/panorama-garden.jpg) · [公园](art-direction/implemented/main-delivery-20261202/panorama-park.jpg) · [城镇航拍](art-direction/implemented/main-delivery-20261202/panorama-city-flight.jpg)

## 已有验证与发布状态

| 项目 | 记录 |
| --- | --- |
| 酒吧和对话 | 本轮开发时的专项 EditMode 最终结果为 10/10 通过。PlayMode 留下进场、酒单、人物浮层、聊天和点单进度的实拍。较早的扩展回归结果为 16/20，两条对话用例调整后通过了最终专项。住宅入户名单显示与作弊入口远程约见两项当时失败，最终专项未覆盖。 |
| 主菜单 | 两张游戏背景与定稿原文件的 SHA-256 均一致。PlayMode 评审保存 10 张实拍，本文收录两种定稿背景和暗调超宽屏的三张代表图。 |
| 场景美术 | 全景留有最终实拍。八件模型的文件头、编号和工具对应关系已核对，大批商品同时陈列时的性能、摆位及视觉终验待补。 |
| Windows | 已有本地 x64 包对应 `a70287b5`，早于本轮提交。此次操作复用现有验证记录。Windows 包仍保存在本机。 |
| 宣传片 | v70 4K 成片通过 GitHub Release 交付，远端下载项的 SHA-256 与本地成片一致。历史剪辑素材保存在本地。 |

[Windows 包本地记录](181-current-main-and-windows-2026-12-02.md#本地-windows-x64-构建) · [v70 4K 正式宣传片](https://github.com/Siyuan-Yu/PCShop/releases/tag/trailer-v70)

### 宣传片工作区文件

| 工作区文件 | 大小（字节） | 归档位置 |
| --- | ---: | --- |
| `output/steam-trailer-preview/完整版/等我解套，就请你吃饭-v70-4K.mp4` | 671,463,331 | GitHub Release `trailer-v70`，本地保留副本 |
| `output/steam-trailer-sources/v58-4K-实拍与剪辑素材.zip` | 5,706,921,948 | 本地历史剪辑素材 |
| `output/steam-trailer-sources/v59-4K-实拍与剪辑素材.zip` | 5,517,892,624 | 本地历史剪辑素材 |
| `output/steam-trailer-sources/v59-手办与船模实机对照.jpg` | 362,400 | 本轮评审截图目录，原文件保留本机 |
| `output/steam-trailer-sources/v60-4K-剪辑与实拍素材.zip` | 5,521,645,992 | 本地历史剪辑素材 |
| `output/steam-trailer-sources/v61-4K-定稿素材.zip` | 5,586,941,029 | 本地历史剪辑素材 |

## 逐文件清单

以下列出本次提交中除本文之外的全部路径。资产替换按旧路径删除、新路径新增分别计数。

| 状态 | 路径 |
| --- | --- |
| 修改 | `Assets/Editor/CityArtReview.cs` |
| 修改 | `Assets/Resources/Localization/menu.json` |
| 新增 | `Assets/Resources/Menu/MenuCover_Dusk.jpg` |
| 新增 | `Assets/Resources/Menu/MenuCover_Dusk.jpg.meta` |
| 新增 | `Assets/Resources/Menu/MenuCover_Night.jpg` |
| 新增 | `Assets/Resources/Menu/MenuCover_Night.jpg.meta` |
| 删除 | `Assets/Resources/Menu/PetShopMenuCover.png` |
| 删除 | `Assets/Resources/Menu/PetShopMenuCover.png.meta` |
| 修改 | `Assets/Resources/OldTown/Crown.shader` |
| 修改 | `Assets/Resources/OldTown/Meadow.shader` |
| 修改 | `Assets/Resources/OldTown/PavedSurface.shader` |
| 修改 | `Assets/Resources/SceneProps/model_harbor_beacon.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_harbor_flagship.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_harbor_skiff.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_harbor_tide.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_rainbot_courier.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_rainbot_nightwatch.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_rainbot_repairer.pcmodel` |
| 修改 | `Assets/Resources/SceneProps/model_rainbot_workshop.pcmodel` |
| 修改 | `Assets/Resources/Shaders/LakeWater.shader` |
| 新增 | `Assets/Resources/Shaders/OutdoorDistrict.hlsl` |
| 新增 | `Assets/Resources/Shaders/OutdoorDistrict.hlsl.meta` |
| 修改 | `Assets/Scripts/Core/Session/CityLife.NarrativePeople.cs` |
| 修改 | `Assets/Scripts/Core/Session/CityLife.PremiumServices.cs` |
| 修改 | `Assets/Scripts/Core/Session/CityLife.cs` |
| 新增 | `Assets/Scripts/Core/Session/GameSession.Bar.cs` |
| 新增 | `Assets/Scripts/Core/Session/GameSession.Bar.cs.meta` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityActivities.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.CityPeople.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.OnsitePlay.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.Travel.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.VenueBusiness.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.VenueServices.cs` |
| 修改 | `Assets/Scripts/Core/Session/GameSession.cs` |
| 修改 | `Assets/Scripts/Core/Session/SaveData.CityLife.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/CityVenueView.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/CrowdView.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/DayNightLighting.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.CityCamera.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/LeisureRoomArt.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/ShopInteriorView.Pets.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/StreetWorldBuilder.OldQuarter.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.BarRoom.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.BarRoom.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.CityLifePanels.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.DialogueLayout.cs` |
| 新增 | `Assets/Scripts/Game/UI/GameUi.DialogueLayout.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.HudSlim.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.MainMenu.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Npc.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Panels.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.Quests.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.VenueBusiness.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.VenueLeisure.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.VenueSponsorship.cs` |
| 修改 | `Assets/Scripts/Game/UI/GameUi.cs` |
| 新增 | `Assets/Scripts/Game/UI/MenuTitleStroke.cs` |
| 新增 | `Assets/Scripts/Game/UI/MenuTitleStroke.cs.meta` |
| 修改 | `Assets/Scripts/Game/UI/Ui.FlatSkin.cs` |
| 修改 | `Assets/Scripts/Game/UI/WindowFit.cs` |
| 新增 | `Assets/Tests/EditMode/BarRoomTests.cs` |
| 新增 | `Assets/Tests/EditMode/BarRoomTests.cs.meta` |
| 修改 | `Assets/Tests/EditMode/BrandStoryUiTests.cs` |
| 修改 | `Assets/Tests/EditMode/DistrictUiTests.cs` |
| 修改 | `README.md` |
| 修改 | `docs/art-direction/STYLE_GUIDE.md` |
| 新增 | `docs/art-direction/implemented/main-delivery-20261202/bar-dialogue.png` |
| 新增 | `docs/art-direction/implemented/main-delivery-20261202/bar-drink.png` |
| 新增 | `docs/art-direction/implemented/main-delivery-20261202/bar-menu.png` |
| 新增 | `docs/art-direction/implemented/main-delivery-20261202/bar-patron-actions.png` |
| 新增 | `docs/art-direction/implemented/main-delivery-20261202/dialogue-replies.png` |
| 新增 | `docs/art-direction/implemented/main-delivery-20261202/menu-dusk.png` |
| 新增 | `docs/art-direction/implemented/main-delivery-20261202/menu-night-ultrawide.png` |
| 新增 | `docs/art-direction/implemented/main-delivery-20261202/menu-night.png` |
| 新增 | `docs/art-direction/implemented/main-delivery-20261202/miniatures-v59-review.jpg` |
| 新增 | `docs/art-direction/implemented/main-delivery-20261202/panorama-city-flight.jpg` |
| 新增 | `docs/art-direction/implemented/main-delivery-20261202/panorama-community.jpg` |
| 新增 | `docs/art-direction/implemented/main-delivery-20261202/panorama-garden.jpg` |
| 新增 | `docs/art-direction/implemented/main-delivery-20261202/panorama-outskirts.jpg` |
| 新增 | `docs/art-direction/implemented/main-delivery-20261202/panorama-park.jpg` |
| 修改 | `tools/art/build-prop-details.py` |
| 新增 | `tools/art/harbor_miniatures.py` |
| 新增 | `tools/art/rain_alley_miniatures.py` |
| 修改 | `tools/art/refine_catalogue_surfaces.py` |
