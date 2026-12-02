# 正式封面：主菜单背景与标题替换（给 Codex 的实现指令）

游戏正式名定为《等我解套，就请你吃饭》。本次替换主菜单（`GameUi.MainMenu.cs` 的 `BuildMainMenu`）的背景图和标题外观，**菜单按钮的布局、功能和样式不动**。

## 一、定稿文件与游戏资源

| 文件 | 用途 |
| --- | --- |
| `定稿A-金色黄昏-效果图.jpg` | 定稿效果图 A（默认封面） |
| `定稿B-暗调黄昏-效果图.jpg` | 定稿效果图 B（夜间封面） |
| [MenuCover_Dusk.jpg](../../../../../Assets/Resources/Menu/MenuCover_Dusk.jpg) | A 的游戏用背景，3840×2160（4K），左侧压暗已烘焙 |
| [MenuCover_Night.jpg](../../../../../Assets/Resources/Menu/MenuCover_Night.jpg) | B 的游戏用背景，3840×2160（4K），左侧压暗已烘焙 |
| `底图/*-无压暗.jpg` | 同上两张的无压暗版本，只作存档，不进游戏 |
| `合成效果图.py` | 生成效果图的 PIL 脚本，标题坐标、字号、颜色以它为准 |

> 效果图里的存档卡和按钮是脚本画的示意，**按钮以游戏现有实现为准**。只看背景、标题和整体留白。

## 二、已经定下来的决定（不要改方向）

1. 画面右侧约 60% 是主体（小店、足球场、赛道、摩天轮、半透明股市浮窗），左侧约 40% 留给菜单。两张背景构图相同，只是时段不同。
2. **两张都用**：本地时间 6:00–17:59 显示 `MenuCover_Dusk`，18:00–次日 5:59 显示 `MenuCover_Night`。每次打开主菜单时按 `DateTime.Now` 判断，不需要中途切换。
3. 去掉顶部条纹遮阳篷 `MenuAwning`（效果图里没有，它属于旧名 PETSHOP 的视觉）。
4. 标题改成两行手写体文字，不用 Logo 图片。`Menu/PetShopLogo` 资源本来就不存在，删掉 `_mainMenuLogo` 的加载和分支，直接走文字标题。
5. 主菜单里不再显示 `tagline`（标题第二行字号大，会和它撞在一起）；改为在标题第一行右侧放一个小字“（还没解）”。`tagline` 的本地化键保留，别处如有引用不动。

## 三、资源接入

1. 两张图统一存放在 `Assets/Resources/Menu/`。导入设置：Texture Type `Default`，不生成 Mipmap，Wrap `Clamp`，Max Size `4096`（**不要用 2048**，会把 4K 图压回 2K 以下），压缩选高质量。同一时间只加载其中一张。
2. `BuildMainMenu` 里把 `Resources.Load<Texture2D>("Menu/PetShopMenuCover")` 换成按时间选择的两张之一。缓存字段按名字分别缓存，或每次打开时重新判断后加载。`RectMask2D` + `RawImage` + `AspectRatioFitter.EnvelopeParent` 的铺满方式保持不变。
3. 确认没有其他引用后，删除 `Assets/Resources/Menu/PetShopMenuCover.png` 及其 `.meta`（目前只有 `GameUi.MainMenu.cs` 引用；`GameSceneBuilder.UiAlignCapture.cs` 只是截图入口名，不加载这张图）。

## 四、标题（1920×1080 参考像素，对照效果图）

- 字体：`Assets/Resources/Fonts/LXGWWenKaiLite-Regular.ttf`（霞鹜文楷），只用于这组标题，按钮仍用 `Ui.Font`。
- 第一行：`等我解套，`，字号 92，左边 x = 64（等于 `MenuLeft` × 1920 ≈ 65，用 `MenuLeft` 即可），字形顶端距屏幕顶约 64。
- 第二行：`就请你吃饭`，字号 150，左对齐同第一行，顶端距屏幕顶约 168。
- 小字：`（还没解）`，字号 38，颜色 `#E2CEA8`，描边 `#3D2E24` 约 3px，紧跟第一行文字右侧 8px，和第一行底边对齐。
- 主标题颜色：填充 `#F6ECD4`，描边 `#3D2E24` 约 9px，外加一层投影（偏移约 (4, −7)，`#0F0C0A`，不透明度约 60%）。Legacy `Text` 可用多层 `Outline`（例如 effectDistance 3 和 6 各一层）加一层 `Shadow` 近似，**描边必须够厚**：A 图左侧较亮，没有深色描边会看不清。
- 本地化：
  - `menu.json` 的 `game_title` 中文改为 `等我解套，就请你吃饭`（关于页等处也会跟着变，这是期望的）。英文和日文名还没定，**`en`/`ja` 暂不改**。
  - 标题的两行拆分不要硬编码在 `game_title` 里：新增 `menu_title_line1`（`等我解套，`）、`menu_title_line2`（`就请你吃饭`）、`menu_title_aside`（`（还没解）`）三个键，中文填上述文字；`en`/`ja` 的 line1、aside 留空，line2 填现有 `PETSHOP`。某个键为空就不显示那一行。
- 现有存档卡 `MenuSaveSummary`（.618–.678）、按钮位置都不动，和效果图基本对齐。试玩版标签 `trial_edition`（.652–.684）如和存档卡重叠，挪到第二行标题与存档卡之间的空隙，不要压在标题上。

## 五、验收

在主项目 `main` 工作树里进 Play 模式检查，**不需要打包**：

1. 1920×1080 下，两张背景各看一次（可临时改系统时间或加一个仅编辑器生效的切换），对照效果图：标题位置、描边厚度、小字位置一致；按钮、存档卡清晰可读。
2. 有存档 / 无存档 / 从游戏中按 Esc 回主菜单三种状态，菜单项和标题都不重叠。
3. 16:10（1920×1200）和 21:9（2560×1080）下，`EnvelopeParent` 裁切后右侧的小店、赛道、摩天轮仍在画面内，左侧菜单区仍落在压暗区域里。
4. 切换到英文/日文后，标题显示 `PETSHOP` 一行，不出现空行或“（还没解）”。
