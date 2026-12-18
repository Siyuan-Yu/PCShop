# 五人制操作、场景人物与全员头模交付

2026 年 12 月 18 日 · main · Unity 2022.3.6f1 · Blender 4.5.5 · 上一版 49d91df7

[四人实拍对照](art-direction/concept/characters-3d/cast-eyes-20261218/compare.png) · [全员本地浏览](art-direction/concept/characters-3d/cast-eyes-20261218/index.html) · [每人模型和五张实拍的路径](art-direction/concept/characters-3d/cast-eyes-20261218/清单.tsv) · [逐文件清单](205-workspace-file-list-2026-12-18.tsv)

## 游戏里有什么变化

| 范围 | 当前状态 |
| --- | --- |
| 五人制比赛 | 更新领球、预输入、接应、争抢、镜头和门将决策。两套键位均支持门将出击。 |
| 陈志衡、温音 | 更新场景模型、服装、脸部材质和待机站姿。两人使用原游戏骨架，脸部着色器已有眨眼效果。 |
| 温音独立眼球与全员头模 | 作为高精度造型评审归档在 docs 下。Unity 播放模式临时装配，未批量替换正式模型。此版没有眨眼、注视和动态头发。 |
| 立绘与经营玩法 | 延续[上一轮立绘](204-main-delivery-2026-12-16.md)及[经营、社交与居民故事](203-main-delivery-2026-12-15.md)。 |

## 五人制操作

| 动作 | 方向键移动 | F2 切换为 WASD 移动后 |
| --- | --- | --- |
| 射门、短传、直塞、长传 | D、S、W、A | L、K、I、J |
| 对方进攻时让门将出击 | 按住 W，松开回位 | 按住 I，松开回位 |
| 切换球员、冲刺 | Q 或 Tab、E | Q 或 Tab、E |

- **接球。** 球还在路上时可按方向领球，也可提前输入传射。瞄准从预计接球点计算。过早输入会过期，切人、被截断或取消操作会清除相应的预输入。接球提示和镜头提前照顾接球队员，减少镜头跟着每次触球来回摆动。
- **跑位与防守。** 短传时队友会回接，直塞和长传更多地在跑动中迎球。球已越过预定接球位置后重新争夺。站立抢断会考虑护球朝向和触球距离。扑空或勉强够到的球仍可争抢。
- **门将出击。** 只接受防守时新按下的指令，进攻时按住直塞键丢球不会把门将带出来。控制权仍在场上队员。门将向带球路线或来球落点靠近，限制前压距离。射门飞行、已经抱球、停赛和一对一对决不接受这条指令。暂停、失焦、退出和切换键位会清理输入。
- **扑救。** 结合出脚后的反应时间、视线遮挡、球速、高度、身体覆盖范围和伸手方向判定。正面较轻的球可抱住，重射有机会被挡到侧面。连续补射时尚未恢复的门将仍能用身体挡球。雷达、高亮和按键提示反映门将状态，补充八种语言的领球、出击和回位提示。

[比赛逻辑](../Assets/Scripts/Game/Runtime/FiveAsideMatch.cs) · [输入](../Assets/Scripts/Game/Runtime/GameController.FiveAside.cs) · [球场与镜头](../Assets/Scripts/Game/Runtime/FiveAsidePitch.cs) · [界面](../Assets/Scripts/Game/UI/GameUi.FiveAside.cs) · [多语言](../Assets/Resources/Localization/gameplay.json)

新增[控制用例](../Assets/Tests/EditMode/FiveAsideControlTests.cs)和[门将用例](../Assets/Tests/EditMode/FiveAsideKeeperTests.cs)，覆盖三种阵型、预输入取消、接球与拦截、上下半场、出击回位、视线遮挡和快速补射。通过[编辑器程序集设置](../Assets/Scripts/Game/AssemblyInfo.cs)访问内部比赛状态。本次整理上传未重新运行测试，也未打包。

## 两位场景角色

[五人概念与参考](art-direction/concept/characters-3d/qingwan-portraits-20261218/README.md) · [简化造型与试拍](art-direction/concept/characters-3d/qingwan-cel-20261218/README.md) · [首次换装](art-direction/concept/characters-3d/real-bench/portrait-duo-20261218/README.md) · [眉眼](art-direction/concept/characters-3d/real-bench/portrait-faces-20261218/README.md) · [面部体积](art-direction/concept/characters-3d/real-bench/portrait-form-20261218/README.md) · [头身和站姿](art-direction/concept/characters-3d/real-bench/portrait-style-20261218/README.md)

陈志衡保留细框眼镜、偏分、锈红夹克和卷边长裤，站立时转肩，一手靠近斜袋。温音保留双马尾、酒红上衣和深色裙装，待机时双手搭在身前。两人的头骨纵向缩放分别调至 0.985 和 1.028。移动时淡出待机动作，工作、坐姿与交互沿用各自动作。

角色配色、造型索引及网格在 [Characters](../Assets/Resources/Characters/)，脸部笔触和眨眼在 [PortraitFace.hlsl](../Assets/Resources/Characters/PortraitFace.hlsl)，由 [PlayerPainted.shader](../Assets/Resources/Characters/PlayerPainted.shader) 使用。[模型装配](../Assets/Scripts/Game/Runtime/PlayerCharacterModel.cs)和[姿态](../Assets/Scripts/Game/Runtime/FigureMotion.cs)按头模区分。生成工具包括[角色目录](../tools/build_npc_art_catalog.py)、[双人造型](../tools/sculpt_portrait_duo.py)、[基础样角](../tools/sculpt_character_samples.py)和[居民网格](../tools/sculpt_npc_population.py)。

## 温音母版的取舍

| 阶段 | 记录 |
| --- | --- |
| 建模 | [Blender 初稿](art-direction/concept/characters-3d/wenyin-blender-20261218/README.md) → [发束和五官精修](art-direction/concept/characters-3d/wenyin-refined-20261218/README.md) → [脸型](art-direction/concept/characters-3d/wenyin-face-20261218/README.md) |
| 比例 | [拉长眼睛至下巴的距离](art-direction/concept/characters-3d/wenyin-face-length-20261218/README.md) → [试收窄 20%](art-direction/concept/characters-3d/wenyin-face-width-20261218/README.md) → [降低发顶、减少马尾体积](art-direction/concept/characters-3d/wenyin-light-hair-20261218/README.md) |
| 保留方案 | [恢复脸宽并保留发量调整](art-direction/concept/characters-3d/wenyin-restored-face-20261218/README.md) → [侧脸和耳廓](art-direction/concept/characters-3d/wenyin-profile-20261218/README.md) → [独立眼球和眼睑](art-direction/concept/characters-3d/wenyin-eyes-20261218/README.md) |

以[最终温音母版](art-direction/concept/characters-3d/wenyin-eyes-20261218/WenYin.blend)为基础。每侧眼球使用封闭曲面，虹膜随眼球转动，上下眼睑包住眼球。眼睑在侧面自然遮住部分眼白，保留了上一版的正面脸宽和虹膜中心位置。Unity 材质根据虹膜局部坐标生成瞳孔和高光。Blender 默认视口主要用于检查几何和底色。

## 全员模型与实拍

![陈志衡、许星澜、周国良与李秀兰的五栏对照](art-direction/concept/characters-3d/cast-eyes-20261218/compare.png)

- NPC 外观目录 194 人中，温音单列。其余 178 名居民和 15 位场景人物，加上 16 个招聘外观、9 个行人样本、1 个玩家捏脸样本，共 219 套。玩家样本仅用于核对装配，保留原有捏脸设定。
- 角色共用温音的基础拓扑，按[造型表](../tools/character-art-capture/cast-eyes/造型表.tsv)调整眼形、眉弓、脸型、发束、配色和饰品。复拍期间修正了玩家颈部缺失、镜框位置、旧刘海残影、长辈额纹伸出脸部和眼角暗斑。许星澜强调侧编发和耳环，周国良使用银发、笑眼和笑纹。
- 每套在 Unity 播放模式下用原有身体和骨架拍摄原版正面、新版正面、45°、65° 和 90°，共 1,095 张 448 × 504 实拍。重新读取 219 个 Blender 文件，检查了 438 个闭合眼球、虹膜父子关系、独立上睑与下睑，并与 Unity 记录核对三角面数。整批按缩略图查看，重点角色放大比较。
- 每个高精度头模有 83,940 至 124,388 个三角面。尚有部分近似发型和脸型，头部与原有身体存在明暗、细节差异。正式大规模使用前需要减面、分级显示，检查换装、动态穿插和街景性能。当前静态实拍不能证明动画表现或同屏帧率。

[整批说明](art-direction/concept/characters-3d/cast-eyes-20261218/README.md) · [模型目录](art-direction/concept/characters-3d/cast-eyes-20261218/models/) · [实拍目录](art-direction/concept/characters-3d/cast-eyes-20261218/shots/) · [温音源工具](../tools/character-art-capture/wenyin-blender/) · [生成与复拍步骤](../tools/character-art-capture/cast-eyes/README.md)

## 归档

[逐文件清单](205-workspace-file-list-2026-12-18.tsv)列出相对上一版的新增、修改文件及用途，包含清单自身。概念、每一阶段的独立评审、模型、网页、实拍和工具均保留在项目内。用于复拍的临时编辑器脚本、临时网格和缓存不进入正式资源。
