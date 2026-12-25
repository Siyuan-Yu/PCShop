# 美术/音频资源登记（AI 生成必填）

## 2026-12-25 旧物工作台和结伴出游

新增 7 张场景和道具图，位于 [Assets/Resources/EventCg](../Assets/Resources/EventCg)，每张附 Unity 导入文件。实拍与视频在 [docs/validation](validation/2026-12-25/README.md) 单独归档。美术与代码叠加方式见[风格规范](art-direction/STYLE_GUIDE.md)。

| 文件 | 尺寸 | 场景和使用方式 |
| --- | --- | --- |
| [market_worktop.png](../Assets/Resources/EventCg/market_worktop.png) | 1672 × 941 | 旧物市场灯下的桌面底图 |
| [market_materials.png](../Assets/Resources/EventCg/market_materials.png) | 1672 × 941 | 清灰与维修台的材料层 |
| [market_trinkets.png](../Assets/Resources/EventCg/market_trinkets.png) | 1448 × 1086 | 旧物和可转动、拼合的部件图集 |
| [outing_bar.png](../Assets/Resources/EventCg/outing_bar.png) | 1672 × 941 | 酒吧推杯垫的台面 |
| [outing_meal.png](../Assets/Resources/EventCg/outing_meal.png) | 1536 × 1024 | 餐桌、火锅、杯垫与器皿图集 |
| [outing_park.png](../Assets/Resources/EventCg/outing_park.png) | 1536 × 1024 | 步道互动前景道具 |
| [outing_trail.png](../Assets/Resources/EventCg/outing_trail.png) | 1536 × 1024 | 湖边步道的野餐场景层 |

图集裁切与定位见 [MarketArtLayer](../Assets/Scripts/Game/UI/MarketArtLayer.cs)、[维修台](../Assets/Scripts/Game/UI/WalkPlayGraphic.Workbench.cs)、[步道](../Assets/Scripts/Game/UI/WalkPlayGraphic.Trail.cs)及[餐桌](../Assets/Scripts/Game/UI/TablePlayGraphic.cs)。改图集尺寸或部件位置时需一起检查代码内的采样矩形和操作目标。高尔夫的杆头、瞄准和力度反馈由 [GolfGraphic](../Assets/Scripts/Game/UI/GolfGraphic.cs) 绘制。

## 2026-12-16 青湾居民头像、对话立绘与三维造型研究

以项目内原有角色、剧情图和实拍为依据，使用内置 imagegen 重绘 251 张 3∶4 居民立绘。195 张基础造型、25 张私服、25 张剧情表情、6 张额外表情均沿用原路径、扩展名和 Unity GUID。每人的各套造型统一使用水粉干笔或钢笔淡彩。详见[交付说明](204-main-delivery-2026-12-16.md)、[文件及哈希清单](art-direction/portraits-20261216/manifest.json)、[造型提示词](art-direction/portraits-20261216/prompts.json)与[发型提示词](art-direction/portraits-20261216/hair-prompts.json)。

三维研究的前三张设定图由内置 imagegen 绘制。其余对照图和图鉴来自原有网格及其副本的离线静态渲染。三维方案、二维试画、前后对照和提示词仅归档于文档目录。[三维图鉴与制作说明](art-direction/concept/characters-3d/qingwan-20261216/README.md) · [五人试画记录](art-direction/concept/portrait-study-20261216/prompts.md) · [日常对话稿](art-direction/concept/portrait-study-20261216/dialogue/prompts.md) · [发型对照](art-direction/concept/portrait-study-20261216/hair/prompts.md)

## 2026-12-01 游戏字体与商用授权

核对项目随包字体、运行时 UI、世界文字和签名。简体中文和英文正文使用 Noto Sans CJK SC，日文正文使用 Noto Sans CJK JP。两套正文字体都引用 Noto Sans Symbols 2 补足折叠箭头、勾叉和星号。创建角色与房产合同共用签名样式。拉丁与西里尔字母优先使用 Caveat，中文签名使用霞鹜文楷轻便版，日文界面优先以 Klee One 显示可覆盖的姓名。签名字体缺字时，选择能覆盖整段姓名的另一款随包字体，最后回退到界面正文。

| 随包字体 | 上游版本与来源 |
| --- | --- |
| Noto Sans CJK SC / JP Regular | 2.004。[原始字体](https://github.com/notofonts/noto-cjk/tree/Sans2.004/Sans/OTF) · [授权](https://github.com/notofonts/noto-cjk/blob/main/Sans/LICENSE) |
| Noto Sans Symbols 2 Regular | 2.008。[原始字体与授权](https://github.com/google/fonts/tree/main/ofl/notosanssymbols2) |
| Caveat Regular | 2.000。[原始字体](https://github.com/googlefonts/caveat/blob/main/fonts/ttf/Caveat-Regular.ttf) · [授权](https://github.com/googlefonts/caveat/blob/main/OFL.txt) |
| 霞鹜文楷轻便版 Regular | 1.530。[原始字体](https://github.com/lxgw/LxgwWenKai-Lite/releases/tag/v1.530) · [授权](https://github.com/lxgw/LxgwWenKai-Lite/blob/main/OFL.txt) |
| Klee One Regular | 1.100。[原始字体与授权](https://github.com/google/fonts/tree/main/ofl/kleeone) |

以上六个原版字体文件为 SIL Open Font License 1.1，可随商用游戏分发。版权声明和许可证全文位于 [StreamingAssets/FontLicenses](../Assets/StreamingAssets/FontLicenses)。旧桌面流程在本机调用微软雅黑、Yu Gothic UI、Arial、楷体等系统字体，项目未收录这些字体文件。旧版评审脚本仍有微软字体调用，用于独立的评审图片制作。已核查中日英菜单、运行时资源数据与常见签名样例的字体字符表。玩家自填的罕见字及其他文字体系的覆盖取决于随包字体。既有图片和视频中的文字若已固化为画面像素，其原始字体授权需查对应制作来源。[OFL 官方说明](https://openfontlicense.org/ofl-faq/) · [微软字体再分发说明](https://learn.microsoft.com/en-us/typography/fonts/font-faq)

## 2026-11-28 素材清理与交接

清理 11 张仍在 Unity `Resources` 的过程图和 129 张退役复古头像的工程副本。感情线 24 张 CG、私服头像与表情资源随当前版本交付。[清理范围、字节统计和原图历史](165-current-handoff-and-resource-cleanup-2026-11-28.md#过程图清理)

## 2026-11-14 — 全体NPC的03动漫头像

- 内置 image_gen 制作125张独立头像：124位固定NPC与1张动态备用图。5张沿用本轮03风格样张，其余120张分别生成，保留性别、年龄和人物气质。
- 位置：`Assets/Resources/PortraitsAnime/`；512导入上限、无mipmap与CPU读写，压缩保留。原始高分辨率PNG保持生成像素，旧头像独立保留。
- [全体提示词、来源和哈希](art/npc-anime-portraits.json) · [风格与接入记录](art/anime-npc-portraits.md)。

## 2026-11-06 — 现有场景的主播与商品透明图层

- 使用内置 image_gen：15 张主播透明半身图和 3 张商品透明图集（6 类电脑配件、12 款模型、8 类服装外形）。参考现有正式 NPC 头像与 `KolStudio/*_demo.png` 的低多边形风格；未改动原三套直播背景。
- 位置：`Assets/Resources/KolStudio/Hosts/` 与 `Products/`。全部 PNG 保留生成源像素，`.meta` 保留透明，角色最大 1024、图集最大 2048，关闭 mipmap/CPU 可读。衣物运行时按商品颜色着色，图集以 UV 选择单件。
- [完整提示词及来源](art/kol-scene-layers-prompts.json)、[运行时接入与验证](75-existing-scenes-and-replaceable-showcase-art.md)。主播和商品已接入原直播间、展台正面及舞台屏幕。
- 同日此前生成的 9 张独立复古漫画场景未被采用，已按用户要求从工程删除，连同 Unity 元数据与空目录一并清理；仅保留[文字生成记录](art/brand-expo-live-prompts.json)，不再展示废弃图片。

## 2026-11-05 — 街坊直播品类布景

- 资源目录为 Unity 的 `Assets/Resources/KolStudio`。`computer`、`clothing`、`models` 各有 `studio` 和 `demo` 两张布景，合计六张 PNG。
- 这是11月5日的历史实现。当前直播沿用三张直播台背景，替换为上文的独立主播及商品图层；三张旧演示图保留作为风格参考，当前运行时不再用它们替代实际主播。
- `OfflinePortrait.shader` 用于直播大厅的离线头像。资源及目录的 Unity `.meta` 一并入库。

## 2026-11-04 — 复古生活漫画NPC头像

- `Assets/Art/PortraitsRetro/`（原 Resources/PortraitsRetro，已移出 Resources 不进游戏包）：120位正式NPC独立头像及1张default，均为内置image_gen生成；初版包含3张已选样本，其余逐人生成。用户后续要求提高颜值，6位已重画，其中5位成年女性仅莫文宁保留眼镜。没有把同一张图复用为多位正式人物。
- 源PNG为1086×1448，复制入项目时未改像素；Unity最大512压缩导入、关闭mipmap和CPU可读。原Unity引用GUID保留，运行时共用按需加载缓存，旧头像资源仍保留兼容。
- 提示词、外观及SHA-256：[清单](art/npc-retro-portraits.json)、[初版提示](art/npc-retro-style-prompt.txt)、[6位修订提示及来源](art/npc-retro-beauty-revision.json)。修订中的去眼镜通过内置图像工具编辑完成，无手工像素加工。
- [图册、实际界面与验收范围](art/retro-npc-portraits.md)。图册是原捕获时版本，最终6位外观以游戏同名资源为准。第三方字体许可和既有资源登记保持原记录。

| 文件 | 来源工具/套餐 | 生成日期 | 提示词/参考 | 人工修改 | 备注 |
|---|---|---|---|---|---|


## 2026-10-30 — 暖色微缩街区

本轮新增美术为项目内程序化制作：`ArtDirection.cs` 中的配色与倒角网格，`Mats.cs` 中的人物/停放车辆/招牌字，`Ui.cs` 中的九宫格圆角卡片，装机配件的 UI 图形。未下载参考游戏资源；既有立绘与字体来源不变。参考方向见 `06-art-and-rendering.md`。

同日追加：`FigureMotion.cs` 的程序关节动作、`AgencyStreetMap.cs` 的现有街景鸟瞰、`PlacementOutline.cs` 与自编 URP Shader 的装修轮廓。均由项目代码产生，没有新增 AI 位图或第三方模型、纹理、动画资源。`docs/previews/` 中的相关图片为 Unity 实际运行截图。


## 2026-11-01 — WebGL 字体与程序化资源归档

- `Assets/Resources/Fonts/NotoSansCJKsc-Regular.otf`：Noto CJK 项目的 Noto Sans CJK SC Regular；来自 `https://github.com/notofonts/noto-cjk/blob/main/Sans/OTF/SimplifiedChinese/NotoSansCJKsc-Regular.otf`，用于 WebGL 中文显示。SIL Open Font License 1.1 全文随 `Assets/ThirdPartyNotices/NotoSansCJK-LICENSE.txt` 保存。不是 AI 生成资源。
- `Assets/Resources/RuntimeMaterials/`：项目自有 URP Lit/Unlit 引用材质，保留运行时需要的透明/发光变体；无新增第三方纹理或模型。
- `RiceCookerVisual.cs`：灯光、锅盖和蒸汽程序动画；`AgencyBuildingGlow.cs`：uGUI 建筑凸包高亮；`ShopFixtures.cs`：花束/盆栽、餐盒程序模型。均为本项目代码生成，没有复制参考游戏美术或新增 AI 位图。
- `Assets/Plugins/WebGL/PCShopStorage.jslib`：浏览器文件系统同步桥接代码。
- 此轮不生成新验收截图、不运行图形冒烟，也未重打最新 WebGL 包。历史 `docs/previews/` 文件继续作为原版本资料。

