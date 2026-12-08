# 年度股东大会演出交付

2026 年 12 月 8 日

本轮交付年度大会的二维舞台。保留原来的大会入口、指标、评议、发言卡、股东提案和结算流程。舞台读取当局的公司、股东、年度数据和证券报价。会议核心规则、存档结构和结算公式沿用原实现。三维演出仍列为 P1。[设计方案](art-direction/年度大会-演出方案.md) · [可点击交互稿](art-direction/concept/年度大会演出-20261208/index.html) · [前序主分支交付](198-main-delivery-2026-12-08.md)

## 玩家能看到的变化

| 步骤 | 舞台与面板 |
| --- | --- |
| 年度报告 | 横幅落下、木槌开场，五张铭牌依次出现。纸色投影依次播放营收、利润、分红、信任变化、股价和同行排名，数字滚动与下方指标同步，董事按利润和分红情况短暂表态。 |
| 董事会评议 | 三个董事席依次聚光、举牌和盖章。投影和下方面板使用相同的三个判定项，最后展示好评、一般或低迷。董事可提出或撤回异议，提出时舞台显示提示。 |
| 发言 | 选择卡片后，投影从股东诉求切换到发言预览。正式发言复用 NPC 底部对话框，逐字显示正文，随后显示判定、会场气氛、座位反应、NPC 回应和认可结果。回应顺序为董事长、另一位董事、侧席股东，实际人数受在场股东数量限制。 |
| 结果 | 投影换成证券页配色的深色股价图，用已有报价画历史线，并延伸到大会结束后的预期股价。股价读数与下方百分比同步。结果卡加入股东态度，横幅显示大会结束，通栏「完成」提交原有结算。 |

舞台包括董事会长桌、五个席位、玩家讲台和公众席。最高持股的在场股东居中，其他席位根据持股和名单排定。铭牌显示姓名、角色、持股比例和分红或留现金的倾向。股东不足五位时用公众席补足，缺头像时用剪影。讲台只显示「你」，玩家对话使用中性头像占位。

发言反应依据发言类型、认可结果和每位股东的倾向组合成欢呼、点头或皱眉。相关台词、标签、投影和横幅已加入中英文文本表。木槌、翻牌、观众和涨跌提示复用项目音效。窗口沿用周报缩放规则，舞台高 370 个逻辑单位，下方面板统一收紧行高和间距，让四个步骤在两档分辨率下都能一屏显示。

## 跳过与读档

- 大会打开后暂停游戏，窗口没有关闭按钮，Esc 不会关闭大会。
- 「点一下跳过演出」把当前步骤直接推进到终态。演出中的「继续」第一下结束动画，第二下进入下一步。
- 发言演出期间锁定选项。底部对话的「跳过」结束当前发言演出。选择界面的「跳过」则直接进入结果，股东显示中性态度，玩家不支付发言体能。
- 读档恢复到保存步骤的静态画面。强制大会继续使用现有 `SaveCompanyMeetingCheckpoint()`。结果窗口的「完成」在演出到点或被跳过后解锁，提交一次结算。

## 验收结果

在 Unity 2022.3.6f1 的独立项目副本中进入主场景，加载已有验收档并准备两组会议状态。批处理验收只在测试副本里启用 UI 动画，截图分别使用 1920×1080 和 1366×768 的渲染目标。最终记录为 `code=0 errors=0 layout=True`。此记录覆盖主场景中的 UI 和结算，音效听感及 Windows 发布包属于单独验收范围。[最终验收输出](validation/2026-12-08-annual-meeting/验收输出.txt)

| 检查项 | 结果 |
| --- | --- |
| 四步舞台与界面 | 两档输出共 21 张，四步均保留操作空间，内容和按钮无越界，会议内容区无滚动条。 |
| 举牌与评议 | 第一位先举牌，跳过时三牌全部出现，投影和面板的评议数据来自同一会议状态。 |
| 完整发言 | 1920×1080 用五位有头像的股东验证发言获得认可，自然播完董事长、董事和侧席股东三次回应，收起对话并盖章后开放结果。 |
| 失败与占位 | 1366×768 用两位股东验证发言未获认可，公众席补满五个座位，无头像走剪影，发言演出可一键跳到结果入口。 |
| 涨跌与结算 | 成功路径显示 +1.8%，失败路径显示 −1.6%，走势图终点与实际证券结算价一致。两条发言路径均只扣一次 15 点体能，跳过发言不扣体能。 |
| 跳过和存读档 | 核对「继续」两次点击、董事举牌跳过、发言跳过、结果按钮解锁和 Esc 拦截。四个步骤经存档序列化与加载后均以静态画面重开。 |
| 本地化与源代码 | 中英文文本、格式参数和目录键已核对。Core 与 Game 源码编译通过。 |

验收期间修正了长姓名挤压正文、座位高光挡住头像、投影标题与图表坐标接近，以及缺头像时结果条显示不一致的问题。

### 截图索引

| 画面 | 1920×1080 | 1366×768 |
| --- | --- | --- |
| 年度报告 | [报告](validation/2026-12-08-annual-meeting/1920x1080-01-report.png) | [报告](validation/2026-12-08-annual-meeting/1366x768-01-report.png) |
| 董事评议 | [首次举牌](validation/2026-12-08-annual-meeting/1920x1080-02-review-first-vote.png) · [评议终态](validation/2026-12-08-annual-meeting/1920x1080-03-review-terminal.png) | [首次举牌](validation/2026-12-08-annual-meeting/1366x768-02-review-first-vote.png) · [评议终态](validation/2026-12-08-annual-meeting/1366x768-03-review-terminal.png) |
| 发言选择 | [选卡与提案](validation/2026-12-08-annual-meeting/1920x1080-04-speech-choice.png) | [选卡与股东席](validation/2026-12-08-annual-meeting/1366x768-04-speech-choice.png) |
| 发言演出 | [玩家](validation/2026-12-08-annual-meeting/1920x1080-05-player-dialogue.png) · [董事长](validation/2026-12-08-annual-meeting/1920x1080-06-response.png) · [董事](validation/2026-12-08-annual-meeting/1920x1080-06b-director-response.png) · [股东](validation/2026-12-08-annual-meeting/1920x1080-06c-shareholder-response.png) · [认可盖章](validation/2026-12-08-annual-meeting/1920x1080-06d-speech-stamp.png) | [玩家](validation/2026-12-08-annual-meeting/1366x768-05-player-dialogue.png) · [股东回应](validation/2026-12-08-annual-meeting/1366x768-06-response.png) |
| 大会结果 | [折线绘制](validation/2026-12-08-annual-meeting/1920x1080-07-result-transition.png) · [上涨](validation/2026-12-08-annual-meeting/1920x1080-08-result-terminal.png) · [跳过发言](validation/2026-12-08-annual-meeting/1920x1080-09-without-speech.png) | [折线绘制](validation/2026-12-08-annual-meeting/1366x768-07-result-transition.png) · [下跌](validation/2026-12-08-annual-meeting/1366x768-08-result-terminal.png) · [跳过发言](validation/2026-12-08-annual-meeting/1366x768-09-without-speech.png) |

## 源码入口

| 内容 | 文件 |
| --- | --- |
| 四步窗口、操作锁、跳过和结算衔接 | [GameUi.CompanyMeetings.cs](../Assets/Scripts/Game/UI/GameUi.CompanyMeetings.cs) |
| 舞台、投影、座位、话术与表现时间线 | [GameUi.CompanyMeetingStage.cs](../Assets/Scripts/Game/UI/GameUi.CompanyMeetingStage.cs) |
| 共用人物对话框和半身裁切 | [GameUi.DialogueLayout.cs](../Assets/Scripts/Game/UI/GameUi.DialogueLayout.cs) · [GameUi.Npc.cs](../Assets/Scripts/Game/UI/GameUi.Npc.cs) |
| 动画跳过、弹跳、逐字动画 | [GameUi.Motion.cs](../Assets/Scripts/Game/UI/GameUi.Motion.cs) |
| 证券图表配色和投影折线 | [StockPriceGraphic.Market.cs](../Assets/Scripts/Game/UI/StockPriceGraphic.Market.cs) · [StockPriceGraphic.cs](../Assets/Scripts/Game/UI/StockPriceGraphic.cs) |
| 年度大会中英文文案 | [company.json](../Assets/Resources/Localization/company.json) |
