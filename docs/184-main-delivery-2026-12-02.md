# 2026 年 12 月 2 日主分支内容归档

本轮以 `main` 的 `148e31d3` 为基线，共归档 165 条文件路径，涵盖青湾市四季场景、城郊统一打光、应用图标、酒吧补充方案及宣传片素材。青湾市的四区主线、经营、证券、关系、休闲和赛事可从[当前玩法全量索引](176-current-content-and-delivery-2026-12-01.md#当前全量玩法索引)查看。近期的角色与通勤修订、Steam 成就和游戏音频，以及酒吧、通用对话、正式主菜单和商品模型分别见[第 180 篇](180-main-delivery-2026-12-02.md)和[第 182 篇](182-main-delivery-2026-12-02.md)。

## 四季场景与城郊打光

- 游戏年为 360 天，四季各 90 天。每季第 1 天权重为 10%，第 5 天为 50%，第 10 天为 100%。游戏日期驱动树冠、花境、草地、水面、日光与窗灯。湖心赛道沿用可玩路线。冬季保留液态池水和屋顶本色，树枝、常绿树、枯草与薄霜共同表现冬景。
- 全城户外共用一套日光、天光和曝光。城郊水泥屋面与柏油路去掉偏黄，季节、时段与实际天气继续影响全城。夏季同机位水泥屋面的 RGB 中位数由 (204, 180, 144) 变为 (181, 184, 182)。[打光前后对照](art-direction/implemented/four-seasons-20261202/城郊统一打光前后.jpg) · [四季转镜](art-direction/implemented/four-seasons-20261202/老城四季同步转镜.webp)
- Unity 2022.3.6f1 Play Mode 使用重新生成的正式地图 v25 复拍。八个机位各拍四季，加上雨夜和换季过程，共 52 张原始实机图。四次换季及第 359 天到第 360 天的跨年权重均已核对。固定材料采样色调平均 95.07/100，32 组中 18 组达到 95；整帧色差参考分 90.27/100，95% 画风终验待目审。两组交替计时里航拍快约 0.4 毫秒，社区近景慢约 0.1 毫秒。[原方案与概念](183-four-seasons-scenes.md) · [四季复拍、取样及逐轮耗时](art-direction/implemented/four-seasons-20261202/README.md) · [全套原始截图](art-direction/implemented/four-seasons-20261202/实机原帧.zip)
- 季节权重在 `CityClimate.cs` 和 `DayNightLighting.cs`，资源着色与冠层合成在 `CitySeasons.hlsl`、`Crown.shader`、`Meadow.shader`、`LakeWater.shader` 和 `SeasonForestAtlas.shader` 等。三套透明图集与生成提示均已归档。正式地图为再生资源，更新项目后可由 Unity 的 `CityMapBaker.RunBakeOnly` 重建。[制作与复拍入口](art-direction/implemented/four-seasons-20261202/README.md#资源与复拍入口)

## 应用图标

Unity Player Settings 的默认图标槽（128 × 128）引用项目中的 1024 × 1024 图标纹理。最终导出包含 ICO、多尺寸 PNG、透明版、全套压缩包和透明化脚本，并保留两轮构图素材。图标引用的 GUID 已与 Unity 元数据核对。已有 Windows 包沿用其历史构建记录，系统实际图标以重新构建后的播放器为准。[Unity 图标](../Assets/Art/GameIcon/game_icon.png) · [图标完整导出](art-direction/concept/游戏图标-20261202/最终导出/game_icon_全套.zip)

## 酒吧补充方案

补录六张现有设计稿，从三维酒吧和头像列表方案，到把进门点单、在场人物和饮用状态拆开的版式。实现记录仍按四家酒吧、在场居民、聊天与请客的现有游戏流程查看。[酒吧定稿和实现指令](art-direction/concept/酒吧社交-20261202/给Codex的指令.md) · [游戏实拍](182-main-delivery-2026-12-02.md#酒吧社交)

- [08-简化版-3D酒吧加头像列表](art-direction/concept/酒吧社交-20261202/08-简化版-3D酒吧加头像列表.jpg)
- [10-简化版-喝酒时旁边有人坐下](art-direction/concept/酒吧社交-20261202/10-简化版-喝酒时旁边有人坐下.jpg)
- [11-3D加完整UI-进门点单与在场的人](art-direction/concept/酒吧社交-20261202/11-3D加完整UI-进门点单与在场的人.jpg)
- [12-3D加完整UI-喝酒中旁边有人坐下](art-direction/concept/酒吧社交-20261202/12-3D加完整UI-喝酒中旁边有人坐下.jpg)
- [13-点单与在场的人分开-进门](art-direction/concept/酒吧社交-20261202/13-点单与在场的人分开-进门.jpg)
- [14-点单与在场的人分开-喝酒中](art-direction/concept/酒吧社交-20261202/14-点单与在场的人分开-喝酒中.jpg)

## 宣传片、音轨与文案

- 已有正式成片挂在 GitHub 的 `trailer-v71` 发布页。本轮归档工作区中 2560 × 1440 的 v71 情绪配乐预览，文件大小为 61,118,154 字节。[既有正式发布](https://github.com/Siyuan-Yu/PCShop/releases/tag/trailer-v71) · [仓库预览视频](https://github.com/Siyuan-Yu/PCShop/blob/cc5d84c7442289049c5c9d93f41096718ed9586c/output/steam-trailer-preview/PETSHOP-v71-%E6%83%85%E7%BB%AA%E9%85%8D%E4%B9%90%E7%89%88-2560x1440.mp4)
- 约 98.7 秒的纯配乐与含音效版分别保留。按镜头设计的段落、重拍与转场时间由配乐脚本记录，游戏音效和新合成的效果音由音效脚本叠加。[纯配乐](audio/宣传片/宣传片-情绪配乐-v71-98秒.mp3) · [含音效版](audio/宣传片/宣传片-情绪配乐-v71-98秒-含音效.mp3) · [配乐脚本](../tools/audio/render_trailer_score.py) · [音效脚本](../tools/audio/render_trailer_sfx.py) · [音乐来源台账](audio/音乐来源台账.md)
- 《等我解套，就请你吃饭》的正式名称、英语候选、宣传语、商店页文案、预告片字幕和胶囊图字样均有原文。商标和平台检索状态沿用文案中的记录。[命名与宣传文案](marketing/命名与宣传文案.md)

## 验证与版本记录

四季画面、天气和换季的证据见实机记录。应用图标核对了工程引用和导出文件。本次归档沿用既有 Windows 包及 GitHub 正式宣传片发布记录。[Windows x64 构建基线](181-current-main-and-windows-2026-12-02.md#本地-windows-x64-构建)

Unity 的缓存、生成地图、玩家存档、本地构建和旧宣传片素材由原有仓库忽略规则管理。现有游戏源码、可入库资源、文档及本轮媒体的逐路径记录如下。

## 逐文件清单

新增 114 项，修改 51 项，删除 0 项。路径相对于仓库根目录。

| 状态 | 路径 |
| --- | --- |
| 新增 | `Assets/Art/GameIcon.meta` |
| 新增 | `Assets/Art/GameIcon/game_icon.png` |
| 新增 | `Assets/Art/GameIcon/game_icon.png.meta` |
| 修改 | `Assets/Art/OldTownStreetStudy/Foliage.mat` |
| 修改 | `Assets/Art/OldTownStreetStudy/StreetPaint.shader` |
| 修改 | `Assets/Editor/CityArtReview.cs` |
| 修改 | `Assets/Resources/Characters/PlayerSoftClay.shader` |
| 修改 | `Assets/Resources/OldQuarter/CanopyPaint.mat` |
| 修改 | `Assets/Resources/OldQuarter/GroveLeavesPaint.mat` |
| 修改 | `Assets/Resources/OldQuarter/QuarterCanopy.shader` |
| 修改 | `Assets/Resources/OldQuarter/QuarterPaint.shader` |
| 修改 | `Assets/Resources/OldQuarter/Verge.shader` |
| 修改 | `Assets/Resources/OldTown/CanopyShade.shader` |
| 修改 | `Assets/Resources/OldTown/Crown.shader` |
| 修改 | `Assets/Resources/OldTown/Meadow.shader` |
| 修改 | `Assets/Resources/OldTown/PavedSurface.shader` |
| 修改 | `Assets/Resources/OldTown/ShoreReflection.shader` |
| 新增 | `Assets/Resources/OldTown/Surfaces/seasonCrowns.png` |
| 新增 | `Assets/Resources/OldTown/Surfaces/seasonCrowns.png.meta` |
| 新增 | `Assets/Resources/OldTown/Surfaces/seasonPlanting.png` |
| 新增 | `Assets/Resources/OldTown/Surfaces/seasonPlanting.png.meta` |
| 新增 | `Assets/Resources/OldTown/Surfaces/winterBoughs.png` |
| 新增 | `Assets/Resources/OldTown/Surfaces/winterBoughs.png.meta` |
| 修改 | `Assets/Resources/OldTown/Verge.shader` |
| 修改 | `Assets/Resources/OldTown/VillaInterior.shader` |
| 新增 | `Assets/Resources/Shaders/CitySeasons.hlsl` |
| 新增 | `Assets/Resources/Shaders/CitySeasons.hlsl.meta` |
| 修改 | `Assets/Resources/Shaders/LakeWater.shader` |
| 修改 | `Assets/Resources/Shaders/OutdoorDistrict.hlsl` |
| 新增 | `Assets/Resources/Shaders/SeasonForestAtlas.shader` |
| 新增 | `Assets/Resources/Shaders/SeasonForestAtlas.shader.meta` |
| 修改 | `Assets/Scripts/Core/Session/CityClimate.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/AmbientFx.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/AmusementParkView.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/BakedCityMap.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/CityArchitecture.ModernVilla.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/CityVegetation.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/CityVenueView.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/DayNightLighting.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/DistrictFinishes.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/FiveAsidePitch.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/GameController.OnsitePlay.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/IndustrialMaterials.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/Mats.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/MiniatureDetailMesh.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/PaintedWoodland.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/RaceTrackView.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/StreetPlanting.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/StreetWorldBuilder.Baking.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/StreetWorldBuilder.Courtyards.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/StreetWorldBuilder.DistrictArchitecture.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/StreetWorldBuilder.Lake.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/StreetWorldBuilder.OldQuarter.cs` |
| 修改 | `Assets/Scripts/Game/Runtime/StreetWorldBuilder.ReferenceArchitecture.cs` |
| 修改 | `docs/01-roadmap.md` |
| 修改 | `docs/182-main-delivery-2026-12-02.md` |
| 新增 | `docs/183-four-seasons-scenes.md` |
| 新增 | `docs/184-main-delivery-2026-12-02.md` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/00-全场景四季总表.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/01老城街巷/00-实机原帧.png` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/01老城街巷/00-对比.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/01老城街巷/01-春.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/01老城街巷/02-夏.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/01老城街巷/03-秋.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/01老城街巷/04-冬.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/02社区街区/00-实机原帧.png` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/02社区街区/00-对比.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/02社区街区/01-春.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/02社区街区/02-夏.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/02社区街区/03-秋.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/02社区街区/04-冬.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/03公园湖景/00-实机原帧.png` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/03公园湖景/00-对比.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/03公园湖景/01-春.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/03公园湖景/02-夏.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/03公园湖景/03-秋.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/03公园湖景/04-冬.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/04花园别墅/00-实机原帧.png` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/04花园别墅/00-对比.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/04花园别墅/01-春.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/04花园别墅/02-夏.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/04花园别墅/03-秋.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/04花园别墅/04-冬.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/05摩天轮湖岸/00-实机原帧.png` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/05摩天轮湖岸/00-对比.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/05摩天轮湖岸/01-春.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/05摩天轮湖岸/02-夏.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/05摩天轮湖岸/03-秋.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/05摩天轮湖岸/04-冬.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/06老城钓鱼塘/00-实机原帧.png` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/06老城钓鱼塘/00-对比.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/06老城钓鱼塘/01-春.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/06老城钓鱼塘/02-夏.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/06老城钓鱼塘/03-秋.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/06老城钓鱼塘/04-冬.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/07湖心赛道/00-实机原帧.png` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/07湖心赛道/00-对比.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/07湖心赛道/01-春.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/07湖心赛道/02-夏.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/07湖心赛道/03-秋.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/07湖心赛道/04-冬.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/08全城航拍/00-实机原帧.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/08全城航拍/00-对比.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/08全城航拍/01-春.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/08全城航拍/02-夏.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/08全城航拍/03-秋.jpg` |
| 新增 | `docs/art-direction/concept/四季概念-20261202/08全城航拍/04-冬.jpg` |
| 新增 | `docs/art-direction/concept/游戏图标-20261202/最终导出/game_icon.ico` |
| 新增 | `docs/art-direction/concept/游戏图标-20261202/最终导出/game_icon_1024.png` |
| 新增 | `docs/art-direction/concept/游戏图标-20261202/最终导出/game_icon_128.png` |
| 新增 | `docs/art-direction/concept/游戏图标-20261202/最终导出/game_icon_16.png` |
| 新增 | `docs/art-direction/concept/游戏图标-20261202/最终导出/game_icon_24.png` |
| 新增 | `docs/art-direction/concept/游戏图标-20261202/最终导出/game_icon_256.png` |
| 新增 | `docs/art-direction/concept/游戏图标-20261202/最终导出/game_icon_32.png` |
| 新增 | `docs/art-direction/concept/游戏图标-20261202/最终导出/game_icon_48.png` |
| 新增 | `docs/art-direction/concept/游戏图标-20261202/最终导出/game_icon_512.png` |
| 新增 | `docs/art-direction/concept/游戏图标-20261202/最终导出/game_icon_64.png` |
| 新增 | `docs/art-direction/concept/游戏图标-20261202/最终导出/game_icon_transparent_1024.png` |
| 新增 | `docs/art-direction/concept/游戏图标-20261202/最终导出/game_icon_全套.zip` |
| 新增 | `docs/art-direction/concept/游戏图标-20261202/最终导出/gen_transparent.ps1` |
| 新增 | `docs/art-direction/concept/游戏图标-20261202/第二十三轮-K线更高半透明/C-透明度50.png` |
| 新增 | `docs/art-direction/concept/游戏图标-20261202/第十九轮-房子加大K线压低/_houses_sprite.png` |
| 新增 | `docs/art-direction/concept/酒吧社交-20261202/08-简化版-3D酒吧加头像列表.jpg` |
| 新增 | `docs/art-direction/concept/酒吧社交-20261202/10-简化版-喝酒时旁边有人坐下.jpg` |
| 新增 | `docs/art-direction/concept/酒吧社交-20261202/11-3D加完整UI-进门点单与在场的人.jpg` |
| 新增 | `docs/art-direction/concept/酒吧社交-20261202/12-3D加完整UI-喝酒中旁边有人坐下.jpg` |
| 新增 | `docs/art-direction/concept/酒吧社交-20261202/13-点单与在场的人分开-进门.jpg` |
| 新增 | `docs/art-direction/concept/酒吧社交-20261202/14-点单与在场的人分开-喝酒中.jpg` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/01-老城街巷-概念与实机.jpg` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/02-社区街区-概念与实机.jpg` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/03-公园湖景-概念与实机.jpg` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/04-花园别墅-概念与实机.jpg` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/05-摩天轮湖岸-概念与实机.jpg` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/06-老城钓鱼塘-概念与实机.jpg` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/07-湖心赛道-概念与实机.jpg` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/08-全城航拍-概念与实机.jpg` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/README.md` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/各轮绘制耗时.tsv` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/四季实机总览.jpg` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/四季雨天与夜景.jpg` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/城郊统一打光前后.jpg` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/实机原帧.zip` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/换季第1天第5天第10天.jpg` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/改前渲染耗时.tsv` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/改后渲染耗时.tsv` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/日期与天气.tsv` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/材料取样明细.tsv` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/老城四季同步转镜.webp` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/贴图生成提示.txt` |
| 新增 | `docs/art-direction/implemented/four-seasons-20261202/逐景核对.tsv` |
| 修改 | `docs/art-direction/STYLE_GUIDE.md` |
| 新增 | `docs/audio/宣传片/宣传片-情绪配乐-v71-98秒-含音效.mp3` |
| 新增 | `docs/audio/宣传片/宣传片-情绪配乐-v71-98秒.mp3` |
| 修改 | `docs/audio/音乐来源台账.md` |
| 新增 | `docs/marketing/命名与宣传文案.md` |
| 新增 | `output/steam-trailer-preview/PETSHOP-v71-情绪配乐版-2560x1440.mp4` |
| 修改 | `ProjectSettings/ProjectSettings.asset` |
| 修改 | `README.md` |
| 新增 | `tools/audio/render_trailer_score.py` |
| 新增 | `tools/audio/render_trailer_sfx.py` |
| 修改 | `tools/character-art-capture/CharacterArtCapture.cs` |
| 修改 | `tools/character-art-capture/NpcPopulationCapture.cs` |
| 新增 | `tools/district-art-capture/SeasonReview.cs` |
| 修改 | `tools/district-art-capture/TownMatchCamera.cs` |
