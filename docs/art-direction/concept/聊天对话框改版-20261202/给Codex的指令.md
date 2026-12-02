# 聊天对话框改版：底部横条 + 半身像 + 平铺按钮（给 Codex 的实现指令）

示意图（同目录，**以这 3 张为定稿**）：

- `01-默认.jpg`：普通聊天。底部横向对话框，左边半身像，右边名字/关系/文字，下面一行平铺按钮。
- `02-对方给选项.jpg`：对方抛出选项时，回应选项放在对话框**里面、文字下方**，对话框向上长高。
- `03-请喝一杯后进入聊天.jpg`：酒吧里"请喝一杯"之后进入聊天的样子（名字旁多一枚绿色小标签）。这是 `badge` 参数的用法，酒吧功能本身见 `../酒吧社交-20261202/给Codex的指令.md`。

> 示意图的场景底图是 AI 重绘的酒吧，人物是低模占位；**只看对话框的布局**。所有尺寸以 **1920×1080 参考分辨率**（`Ui.cs` 的 `CanvasScaler.referenceResolution`）为准，和示意图一致。

## 一、要解决的问题

现有对话框（`GameUi.Npc.cs` 的 `OpenDialogue`，约 368 行起）是一个居中的 930×520 弹窗：

- 左边是 184px 宽的"头像卡"（148px 头像 + 名字/职业/熟悉度数字），右边一大块几乎空着的文字框，下面是 5 列 40px 的小按钮格，右下角是红色大按钮"结束对话"。
- 十来个选项平铺成一个密集的小按钮网格，没有主次；对方抛选项时选项挤进底部按钮区。
- 窗口居中盖在世界上，不像"在和某个人说话"。

## 二、已经定下来的决定（不要改方向）

1. **底部横向对话框**，不再居中弹窗；世界只压暗一点，3D 里的人仍然可见。
2. **不要大立绘、不要全屏头像**。人物是对话框左侧的一块**半身像，完整放在框里，不超出对话框边缘**。
3. **按钮全部平铺在一行（放不下才换第二行），没有下拉、没有"话题"子菜单**。
4. 选项只有这些：`聊一聊`（主色）、`交流物价`、`谈论别人`、`送礼`、`＋ 邀请活动`、`结束对话`（灰色，不再是红色，放最右）。**不要加"聊聊兴趣"**（旧稿里出现过，游戏里没有这个选项）。
5. **普通聊天里不出现"请喝一杯"**。酒吧里的请喝一杯在点人的小气泡里，不在对话选项里。
6. 对方抛出的回应选项放在对话框**内部、文字下方**（不要浮在对话框上方）。

## 三、尺寸与布局（1920×1080 参考像素）

### 3.1 对话框外形

- 宽 **1420**（屏幕宽度不够时取 `屏幕宽 − 80`），默认高 **298**；水平居中，**底边距屏幕底 60**。
- 圆角 20，底色 `PanelBg #EFECE6`（不透明度约 98%），描边 `PaperBorder #A99E8E` 2.5px，加一层柔和投影。
- 背景遮罩：用较轻的暗化（约 25% 黑）加**底部渐变**（从屏幕 55% 高度起，到底部约 60% 黑），**不要**用现有 `Ui.WorldShade` 的重遮罩。遮罩层仍然挡住点击（对话期间世界不可操作）。

### 3.2 左侧半身像（容器名 `DialogueBust`）

- 宽 **290**，高度 = 对话框全高（贴左、上、下三边，左侧圆角跟随对话框），底色 `PanelBg2 #E2DED5`，右边一条 2px 竖线 `#C7BFAE`（上下各留 14）分隔。
- 图片用 `PortraitsAnime/<id>.png`（864×1152，目前背景是纯灰，**不需要抠图**，用 `PanelBg2` 底色盖不住灰的话，见下方"头像底色"）。用 `RawImage` + `uvRect` 裁出**头顶到胸口以下**：宽取源图的约 **81%**（起点 x≈9.5%），高度按 290:H 的比例从顶部往下取（H=298 时约取源图高度的 62%）。**必须保持纵横比，不要拉伸。**
- 头像底色：现有立绘背景是均匀灰，改版后需要和 `PanelBg2` 协调。**首选做法**：在资源导入时给这批头像生成透明底版本（沿用 `Assets/Resources/PortraitsAnime` 同名、放到 `PortraitsAnimeCut/<id>.png`，边缘去灰），找不到透明版再回退到原图；回退时底色直接用原图灰色铺满，不要出现两种灰并排。**不要因为这一点拖慢主改动**，先用原图跑通，透明底可以后补。
- 其他来源（`RelationshipPortraits/Reaction`、`/Alternate`、`SetPortraitTexture`）沿用现有加载逻辑，只是显示容器换成 `DialogueBust`；纵横比不同的图用"填满宽度、顶部对齐"的方式裁。
- 点半身像打开人物资料（沿用 `OpenCityPersonProfile(speakerId, fromConversation: true)`，Tooltip `查看人物资料`）。
- 带事件插画的对话（`ctx.Illustration != null`）**保持现有大图版式，不动**；本次改版只覆盖没有插画的普通对话。

### 3.3 右侧内容区（左起点 = 半身像右边 + 36，右边距 36）

自上而下：

1. **标题行**（容器名 `DialogueIdentity`，顶部内边距 22，高约 44）：
   - 左：名字（粗体 32，`Ui.TextColor`，沿用 `PersonNameWithKolBadge`）+ 关系标签小胶囊 + 职业（18，`Dim`）。
   - 关系标签：`新面孔`（灰蓝 `#D4DEE8` 底 `#3A5068` 字）、`熟人`（浅绿 `#CFE0CF` 底 `#2E5A3A` 字）、`常客`（金 `#E8C46A` 底 `#5A3B12` 字）。**阈值占位**：未打过招呼（`!HasGreeted`）= 新面孔；`Relation` 小于 40 = 熟人；≥ 40 = 常客。先查一下 `Relation` 的实际取值范围，再把 40 改成合理值；常量放一处。
   - 紧跟名字区域的**反馈小标签**（`badge`，见 3.6）：绿色胶囊 `#DCE8D6` 底、`Good #3F5F47` 字，18 号。
   - 右侧靠右：①（仅当对方此刻在场且有"约几点离开"时）橙色胶囊 `约 22:30 离开`（`#F1D9B5` 底，`#7A4A12` 字，16 号），数据取 `CityPersonState.LeisureNextMove`；其它场景（电话、店员等）不显示。②`熟悉度` 文字（17，`Dim`）+ 宽 150、高 12 的进度条（底 `#D5CEBF`，填充 `Good`）+ 数字（22 粗体，`Good`）。进度条满格值占位 60，**写成常量**，之后按 `Relation` 实际范围调。电话（`remote`）场景进度条照常显示。
   - 标题行下面一条 1.5px 分隔线 `#CFC8BB`。
2. **对话文字**（`DialogueReplyText`，容器 `DialogueTextScroll`，名字都保持不变）：28 号，行距 1.2，`Ui.EmphasizeReading`；最多 3 行，超出沿用现有的滚动。
3. **按钮区**（`DialogueFooter`）：见 3.4。

### 3.4 按钮行（`DialogueFooter`，**保持这个名字**）

- 单行平铺，按钮高 **54**，间距 **12**，字号 21（主按钮 22 粗体）；宽度 = 文字宽 + 44，最小 120。
- 顺序：`聊一聊`（`ButtonHot` 主色）→ 其他平铺选项（`ButtonBg`）→ 靠右 `结束对话`（`DialogueEnd`，灰 `#7A7268` 底，白字，宽 170）。
- 其他已有的条件选项（表白、聊聊心事、谈品牌代言与直播、谈 MCN 合作、邀请活动、邀约线索、关系剧情、区域对话等）**仍按现有条件出现**，排进同一行；放不下**自动折到第二行**（行距 12）。**不要缩小字号、不要换成下拉**。
- 点不了的（有 `Blocker`）：灰色按钮；原因用 12 号灰字写在按钮底部（按钮高度保持 54，文字改成上下两行：上 20 号、下 12 号），取自现有 `TalkOpt.Blocker`。不再把原因直接塞在按钮文字里。
- `邀请活动`：保持 `Id = DialogueInviteActivity`，**仍然放在 `DialogueFooter` 里面**（`BrandStoryUiTests` 断言它的父节点叫 `DialogueFooter`）；前缀 `＋ ` 沿用。
- **主线选项**（`TalkOpt.Mainline`）：容器 `DialogueMainline` 保持，放在按钮行**上方**，金色主色，前面小字 `主线`；数量多时两列排列（沿用 `BuildDialogueMainline` 的两列做法），高度算进对话框总高。
- `结束对话` 的文字仍由 `ctx.ExitLabel ?? "结束对话"` 决定（公园步道等场景会改成"回到步道"）；有 `ctx.Replies` 或 `AwaitingDecision` 时**不显示** `DialogueEnd`（现有测试有这条断言）。

### 3.5 对方抛出选项（`ctx.Replies != null` 或 `ctx.AwaitingDecision`，见图 02）

- 回应选项在**对话文字下方、对话框内部**竖排，每个选项一整行：宽 = 内容区宽度，高 **50**，行距 10，圆角 12，字号 22。
- 每行左侧一个 32px 圆形数字徽标（1、2、3…），第一个选项默认金色高亮（`#F6E6BC` 底、`Hot` 描边 2.5、字粗体），其余为 `ButtonBg`。
- **对话框高度随选项数向上增长**：底边位置不变；3 个选项时约 **404** 高。高度 = 标题行 + 文字区 + 选项区 + 底部提示行，沿用现有 `BuildDialogueReplies` 的"测量后取 clamp(…, 默认高, 屏幕最大高)，超出再滚动"逻辑。
- 这时**不显示**普通按钮行；右下角只留一行快捷键提示：`1–3 选择`、`空格 继续`（小号键帽样式：圆角 7、`#E7E1D3` 底、`#B7AE9D` 描边、15 号字）。
- "继续"类对话（`ctx.Continue`，按钮 `Id = DialogueContinue`）：不显示普通按钮行，对话框右下角显示一个 `继续 ▼` 按钮（保持名字 `DialogueContinue`，测试要用），旁边同样的 `空格` 键帽。
- **键盘**：数字键 1–9 选择对应的回应选项；空格或回车触发 `DialogueContinue`（当存在时）。**先检查 `GameController` 的全局输入**，确保对话（模态窗口）打开时这些键不会同时触发别的功能（暂停/选中等）；必要时在模态打开时屏蔽。

### 3.6 反馈标签（`badge`）

- 新增 `OpenPersonDialogue(..., string badge = null)` 可选参数，传入后显示在标题行名字旁的绿色胶囊里（用于酒吧"请喝一杯"后的 `请喝一杯 −¥28 · 熟悉度 +3 ↑`，见图 03）。
- **熟悉度变化标签**：对话期间，每次操作后若 `S.Relation(personId)` 变大，就在同一个位置显示 `熟悉度 +N ↑`（N = 最近一次操作带来的增量），并替换掉 `badge`；之后一次没有变化的操作清除它。在 `TalkCtx` 里记录 `LastRelation`、`Delta`，在每次 `Rebuild`/`Reply` 时比较，不要另开定时器。
- 标签只是反馈，**不要**改动任何已有的关系数值计算。

### 3.7 窗口承载

- `OpenWindow`（`GameUi.cs` 1222 行）现在是居中面板。新增一个可选参数（例如 `dock: DialogDock.Center | Bottom`，默认 `Center`，**其他窗口不受影响**）：`Bottom` 时面板 `anchorMin = anchorMax = (0.5, 0)`、`pivot = (0.5, 0)`、`anchoredPosition = (0, 60)`，宽度按 3.1 取，遮罩用 3.1 的轻遮罩。
- `WindowFit`（`WindowFit.cs`）会按屏幕可用空间重排和缩放窗口，先读一遍它的 `Fit()`，确保 `Bottom` 停靠的窗口不会被它重新居中；增高时只向上长。
- 动画：沿用现有的窗口打开动画即可，不需要新做。

## 四、必须保持不变的东西（有测试在断言）

控件**名字**（`BrandStoryUiTests`、`UiCleanupTests`、`DistrictUiTests` 里按名字查找）：
`DialogueReplyText`、`DialogueTextScroll`、`DialogueEnd`、`DialogueContinue`、`DialogueInviteActivity`、`DialogueFooter`、`DialogueOptions`、`DialogueOptionRow`、`DialogueMainline`、`DialogueIdentity`、`DialogueReadingPanel`、`DialogueSpeech`。

- 保持所有 `TalkOpt.Id`（`DialogueInviteActivity`、`SponsorGuideChatControl`、`DialogueContinue` 等）。
- `ConversationViewKey` 实时刷新、`LiveConversation`、`_sceneConversation` 气泡、`OpenPersonDialogue` 的所有参数和现有调用点的行为不变。
- 带插画的对话（`Illustration`）、`OpenCityPersonProfile`、`OpenPersonGiftGrid`（送礼窗口）本次**不动**。
- 部分测试里有**几何断言**会因为新版式失效：`Area("DialogueSpeech").rect.width > 3 * Area("DialogueIdentity").rect.width`（新版 `DialogueIdentity` 是标题行，要改成比较文字区和半身像 `DialogueBust` 的宽度）、`AssertFixedDialogueLayout`（`DialogueReadingPanel` 高度固定）。请**按新版式改这些断言，保持检查意图**（文字区够宽、布局固定不抖动、`邀请活动` 在 `DialogueFooter` 内），**不要为了过测试而删断言**。其余按名字查控件的测试不应受影响。

## 五、实现顺序建议

1. `OpenWindow` 加 `dock` 参数 + 轻遮罩 + 底部停靠（先让现有对话框原样出现在底部也行）。
2. 重写 `OpenDialogue` 的非插画分支：半身像容器、标题行、文字区、`DialogueFooter` 平铺按钮；`BuildDialogueFooter` 改成按文字宽度排的流式布局，`BuildTalkOption` 支持"两行文字（标题 + 原因）"。
3. `BuildDialogueReplies` 改成对话框内竖排选项 + 数字徽标 + 增高；`DialogueContinue` 样式；键盘 1–9 / 空格。
4. 关系标签、熟悉度进度条、`约 HH:mm 离开`、`badge` 参数与熟悉度变化标签。
5. 改相关 EditMode 测试的几何断言；**只跑和对话框相关的测试**（`UiCleanupTests` 的对话相关、`DistrictUiTests`、`BrandStoryUiTests`），不要跑整个 EditMode 套件。
6. 进游戏逐个看：普通聊天、带 `Blocker` 的按钮、对方抛选项（如创作者故事、关系剧情）、"继续"类、电话聊天（`remote`）、店员/老板对话、带插画的对话（确认没变）。

## 六、验收

1. 任何普通聊天都是屏幕底部居中的横向对话框，左边是完整的半身像（不超出框），右边顶部是名字 + 关系标签 + 职业，右上角是熟悉度进度条（在场外出的居民多一个"约几点离开"）。
2. 按钮是一行平铺：`聊一聊`（金色）、`交流物价`、`谈论别人`、`送礼`、`＋ 邀请活动`、最右灰色`结束对话`；没有下拉、没有"聊聊兴趣"、普通聊天里没有"请喝一杯"。
3. 点不了的按钮是灰的，原因写在按钮下方的小字里。
4. 对方抛出选项时，选项在对话框内、文字下方竖排，带 1/2/3 数字，对话框向上变高；按 1/2/3 能选，空格能继续；这时不显示 `结束对话` 和普通按钮行。
5. 聊完一次熟悉度增加后，名字旁出现绿色 `熟悉度 +N ↑`。
6. 带事件插画的对话看起来和以前一样。
7. 相关 EditMode 测试通过，编译无新增警告。

## 七、不要做的事

- 不要做全屏立绘、大头像或头像超出对话框的版式。
- 不要加下拉、"话题"子菜单、聊天页签。
- 不要加"聊聊兴趣"，不要在普通聊天里加"请喝一杯"。
- 不要把回应选项放到对话框上方。
- 不要改关系数值、对话内容、`TalkOpt` 的业务逻辑；这次只改界面。
