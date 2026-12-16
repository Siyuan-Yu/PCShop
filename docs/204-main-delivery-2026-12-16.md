# 青湾居民立绘与头像取景交付

2026 年 12 月 16 日 · `main` · Unity 2022.3.6f1 · 上一版 `f54effe7`

本轮将 251 张二维立绘写入游戏，并调整 4 个界面脚本。三维部分保留 210 套登记外观的离线对照，游戏里的模型、骨骼和着色器沿用原版。经营、邀约与居民故事沿用[上一轮玩法交付](203-main-delivery-2026-12-15.md)。

[25 人改发型前](art-direction/portraits-20261216/before-hair.png) · [改发型后](art-direction/portraits-20261216/contacts-156.png) · [48 像素预览](art-direction/portraits-20261216/contacts-48.png) · [故事居民索引](#故事居民索引) · [文件清单](#文件清单)

## 怎样查看

在本地仓库打开[居民画册](art-direction/portraits-20261216/index.html)，可搜索姓名或资源 ID、筛选笔触、切换通讯录方形与关系图圆形取景。点人物可并排查看同一人的基础造型、私服和剧情表情。画册的“25 人发型前后对照”固定人物顺序，比较第一轮重绘和发型定稿。查看更早的游戏原图可打开[五人试画](art-direction/concept/portrait-study-20261216/index.html)。在线阅读可直接查看下面的 PNG。

![25 位故事居民的私服头像](art-direction/portraits-20261216/contacts-156.png)

## 从试画到定稿

1. **确定画风。** 比较五位街坊的旧稿、干刷试画与剧情风格后，选用[日常对话稿](art-direction/concept/portrait-study-20261216/dialogue/everyday.png)的造型与用色。画幅统一为 3∶4 头肩近景，采用茶褐色线条、暖米白底和薄水粉。普通对话重视自然目光和面部辨识，剧情图保留情绪、地点和道具。
2. **按角色处理发质。** [三种笔触试画](art-direction/concept/portrait-study-20261216/hair/index.html)保留作对照。定稿减少均匀细丝、成圈飞线和锯齿状亮带。B 水粉干笔让柔软长发、自然卷和白发的暗部连成片，共 121 套基础外观、含变体 156 张。C 钢笔淡彩用疏密不同的线条强调短发方向、编发和动势，共 74 套基础外观、含变体 95 张。各套服装和表情按人物统一笔触。
3. **保留识别点。** 第一组直接从五人试画取图。温音、周国良、李秀兰采用 B，陈志衡和许星澜采用 C。对照小头像后，另外调整杜建川、董宇、高博、江宁、邱峰、曲原、郑凯和招聘外观 13 的发际线、分缝、发色或刘海，降低同类短发的重复感。[八套短发调整前](art-direction/portraits-20261216/short-before.png) · [调整后](art-direction/portraits-20261216/short-after.png)

## 界面接入

| 脚本 | 取景和兼容处理 |
| --- | --- |
| [GameUi.Npc.cs](../Assets/Scripts/Game/UI/GameUi.Npc.cs) | 记录从内置资源加载的近景纹理，清缓存时同步清理。正方形显示全宽和上方 75%，宽框优先保留头部。按纹理来源区分工坊半身图，避免仅凭宽高比误判。 |
| [FriendshipOrbitView.cs](../Assets/Scripts/Game/UI/FriendshipOrbitView.cs) | 关系图中的居民圆形头像沿用正方形的近景区域。玩家头像与其他来源保留各自的原取景。 |
| [GameUi.DialogueLayout.cs](../Assets/Scripts/Game/UI/GameUi.DialogueLayout.cs) | 根据对话窗的实际可用宽高调整取景。剧情表情和额外表情显式使用近景规则，其他来源保留原有裁切。 |
| [GameUi.CompanyMeetingStage.cs](../Assets/Scripts/Game/UI/GameUi.CompanyMeetingStage.cs) | 股东大会发言区按头像框比例取景。切换到其他类型图片时还原完整纹理区域，缺图仍显示占位。 |

一般人物头像优先查找工坊自定义图片。内置资源按招聘外观或人物 ID 查找，依次尝试私服、基础造型和通用备用头像。剧情对话按上下文优先读取指定表情，再回退到专用抠图或常规立绘。没有改动角色 ID、存档结构、玩家外观、整幅事件 CG 或专用约会动画图集。

## 故事居民索引

下列 25 人各有基础造型、私服和剧情表情，另有 6 人带额外表情。人物剧情见[两条故事路线](203-main-delivery-2026-12-15.md#居民故事表)。

| 姓名 | 资源 ID | 发型画法 | 额外表情 |
| --- | --- | --- | --- |
| 陈志衡 | `res_coder` | C 勾线 | — |
| 温音 | `life_singer` | B 干笔 | 有 |
| 许星澜 | `racer_0` | C 勾线 | 有 |
| 柯承安 | `ake` | C 勾线 | — |
| 陈启明 | `keeper_agent` | B 干笔 | — |
| 唐晓芸 | `keeper_phone` | B 干笔 | 有 |
| 郑禾 | `life_coach` | C 勾线 | — |
| 陆栀 | `life_creator` | B 干笔 | — |
| 任帆 | `life_curator` | B 干笔 | — |
| 温岚 | `life_designer` | B 干笔 | 有 |
| 陶川 | `life_golfer` | B 干笔 | 有 |
| 许明 | `life_ming` | C 勾线 | — |
| 顾宁 | `life_ning` | B 干笔 | — |
| 林远航 | `lin` | B 干笔 | — |
| 莫文宁 | `momo` | B 干笔 | — |
| 乔雨桐 | `qiao` | B 干笔 | — |
| 顾若宁 | `racer_3` | C 勾线 | — |
| 陆宇 | `res_student` | B 干笔 | — |
| 白明 | `resident_baiming` | C 勾线 | — |
| 邓悦 | `resident_dengyue` | B 干笔 | — |
| 季云 | `resident_jiyun` | C 勾线 | — |
| 罗雅 | `resident_luoya` | B 干笔 | 有 |
| 宁汐 | `resident_ningxi` | C 勾线 | — |
| 曾玉 | `resident_zengyu` | B 干笔 | — |
| 赵予 | `resident_zhaoyu` | C 勾线 | — |

## 三维外观研究

[三维制作记录](art-direction/concept/characters-3d/qingwan-20261216/README.md)和[离线图鉴](art-direction/concept/characters-3d/qingwan-20261216/index.html)覆盖 194 份固定登记外观与 16 份招募外观，共 840 个静态视图。三维登记包含场景角色及调试伙伴，与二维立绘的统计范围不同。

街景距离优先看发顶、肩线、衣服色块和背面轮廓，近景再看眉眼、领口和职业配件。194 份固定外观里有 139 份共用同款长裤，后续可先拉开裤型和鞋型差异。新发束和挂件在网格副本上试做，尚未进行动作绑定、穿插修正或 Unity 实机性能验证。[游戏俯角对照](art-direction/concept/characters-3d/qingwan-20261216/06-game-angle.png) · [全员总览](art-direction/concept/characters-3d/qingwan-20261216/07-roster.png)

## 文件清单

共 309 个文件，含 251 张游戏资源、上表 4 个界面脚本、50 个新增画册与研究文件，以及仓库首页、资源登记、风格规范和本页。

| 路径 | 数量 | 内容 |
| --- | ---: | --- |
| [PortraitsAnime](../Assets/Resources/PortraitsAnime) | 195 | 178 位固定人物、16 套招聘外观、1 张备用图 |
| [RelationshipPortraits/Private](../Assets/Resources/RelationshipPortraits/Private) | 25 | 私服 |
| [RelationshipPortraits/Reaction](../Assets/Resources/RelationshipPortraits/Reaction) | 25 | 剧情表情 |
| [RelationshipPortraits/Alternate](../Assets/Resources/RelationshipPortraits/Alternate) | 6 | 额外表情 |
| [居民画册与制作说明](art-direction/portraits-20261216/README.md) | 10 | 本地画册、制作说明、两轮提示词、资源清单及五张对照图 |
| [五人试画目录](art-direction/concept/portrait-study-20261216) | 30 | 原稿、干刷和剧情风格对照，通讯录与日常对话提案，三种发型画法、网页和提示词 |
| [三维造型目录](art-direction/concept/characters-3d/qingwan-20261216) | 10 | 三张设定图、四张渲染对照、离线图鉴、制作说明和提示词 |

[逐图清单](art-direction/portraits-20261216/manifest.json)记录文件路径、GUID、SHA-256、图集、格号、裁切坐标和画法。[造型提示词](art-direction/portraits-20261216/prompts.json)与[发型提示词](art-direction/portraits-20261216/hair-prompts.json)记录两轮制作顺序。交付入口见[首页](../README.md)，后续绘制参照[美术风格规范第 34 节](art-direction/STYLE_GUIDE.md)及[美术资源登记](asset-log.md)。

## 核对范围

静态核对了全部 251 个文件的宽高比、内容唯一性、人物对应和原有 Unity GUID，按组检查了裁切与人物造型，并对照 25 人的 48 像素私服预览。沿用 221 个 PNG 和 30 个 JPG 的原路径及格式。发型重绘也带来少量五官线条和服饰细节变化。

本轮未运行 Unity、自动化测试或打包。画册和离线图鉴仅供静态评审。动态场景抠图、对白长短变化、工坊图片切换、股东发言人切换和专用动画衔接仍待实机确认。
