# NPC「交流物价」改版：只有开口的人才会说，活动结算对话是主要入口（设计方案，给 Codex）

状态：**只有设计，代码未改**。数值和文案是占位，实现后按试玩调。
范围：普通 NPC 的「交流物价」、活动结算（告别）对话、竞争活动「找老板谈」的触发位置。酒吧线人、开场酒吧任务、档口线人的递烟 / 交心不动。

用户要求（2026-12-05）：
1. 现在和任何人聊物价都太容易，信息来得太轻松。希望平时聊天只显示「他知道哪方面的信息」，不直接说；不熟时括号里提示「在某种情况下他才愿意说」；交情到 60 以上不用任何条件也愿意说。这样固定约人去酒吧、出去玩才有意义。
2. 玩家邀请别人做完一件事后，每个参与的人都会在**结算（告别）对话**里说一段话。物价就放在这里：在这段对话里，玩家可以选择「聊物价」。
3. 如果这个人是**老板**，并且他有竞争活动可以谈，那么在**结算动画结束之后**，玩家还可以再选择要不要和他聊竞争活动的事。

## 0. 结论一览

| 项 | 结论 |
| --- | --- |
| 总规则 | 引入一个统一的**「他愿意开口」**判断：交情 ≥ 60，或**今天和你一起完成过一次活动**，或**今晚在酒吧被你请过一杯**，三者满足任一就愿意说物价。 |
| 平时聊天 | 「交流物价」按钮保留，但按钮旁边写**他知道什么**（如「他熟悉：硬件批发」）。不满足开口条件时按钮灰掉，提示怎么才能让他开口。 |
| 主要入口 | **活动结算（告别）对话**里，每个参与者一个「向 ×× 打听物价」选项，每人每次活动一次。 |
| 老板 | 老板和普通人是**同一个入口**：结算对话里同样有「打听物价」。老板多一个**「谈 ×× 的事」**选项，进入现有的竞争活动谈判窗口。两个选项**互不占用**。 |
| 竞争活动谈事 | 触发位置从「结算**之前**弹窗」改成「结算动画结束后，在告别对话里主动选」。只能在活动之后谈，不放到电话和平时聊天里（影响大，要和约会成本绑定）。 |
| 电话 | 电话里只有交情 ≥ 60 才能打听物价。「今天一起玩过」只对当面有效。 |
| 不改 | 档口线人（`IsTipster`）的物价、开场酒吧任务的 `HearBarStockLead`、`AskForTip`、`AskInsider`，以及竞争谈判的概率公式。 |

## 1. 现状（改之前）

- `GameUi.Npc.cs` 约 763 行，「交流物价」按钮**没有任何门槛**，调 `S.ExchangeMarketTalk(personId, remote, ...)`，当天同一人再问返回同一条结果。
- 活动结束时 `GameSession.ActivityFarewells.cs` 的 `RecordActivityFarewells` 给每个在场参与者记一句 `FarewellLine`；`GameUi.CityLifePanels.cs` 的 `OpenActivityFarewell` 把这些话合在一个对话里展示，只有「记下线索」一个按钮（有社区线索时）。
- 竞争活动「找老板谈」：`OpenCityActivitySettlement`（约 674 行）一上来就 `OpenCompetitionOuting(activity)`，**先弹谈判窗口，关掉后才进入结算**。窗口里「跟他谈谈 / 先交个朋友 / 下次再说」，成功率来自 `CompetitionProspects`（老板偏好、喜欢的活动加成、请客加成）。
- `CompetitionOutingTopics` 的条件：活动已完成、已付费、本次没谈过（`CompetitionTalkRead`）、人在活动场地、有未处理的竞争活动、老板有 `FarewellLine`。

## 2. 「他愿意开口」规则

`MarketTalkBlocker(personId, remote)` 返回 `null` 表示愿意说，否则返回灰字提示。

| 条件 | 当面 | 电话 |
| --- | --- | --- |
| 交情 ≥ `MarketTalkOpenRelation`（60） | 愿意 | 愿意 |
| 今天已和他完成过一次活动（`_marketTalkOpenDay[personId] == 今天`） | 愿意 | **不行** |
| 今晚在酒吧请他喝过一杯（`TreatBarPatron` 成功） | 愿意（当晚） | 不行 |
| 以上都不满足 | 提示不熟，不说 | 提示「电话里不好说」 |

豁免（保持现状，不加门槛）：`Npcs.Get(id)?.IsTipster`（档口线人）、`HasBarStockConversation`（开场酒吧任务，否则会卡新手链路）。

开口之后：
- 去掉「我听说……可能有变动，有人看涨有人说下跌，我还没弄清」这一类含糊回答（`ExchangeMarketTalk` 里 5%～19% 概率的那一支）。愿意说就给一条具体的。
- 准确度：交情 ≥ 60 时在 `reliability` 上加 0.04（最高 0.95），让「熟」有回报；当天活动开口和酒吧开口不加。
- 当天同一人再问仍返回同一条（现有行为，不要改）。因此**不需要**再加天数冷却。

## 3. 平时聊天的显示

`GameUi.Npc.cs` 的「交流物价」按钮：

- 按钮文案不变，Blocker 不再只有「对方已离开」，新增 `MarketTalkBlocker`。
- 按钮下方（或灰字提示）显示 `他熟悉：{行业}`。行业取 `ConversationMarketIndustry` 的结果，转成玩家看得懂的词：硬件→硬件批发、餐饮→餐饮食材、地产→房产挂牌、金融→股票与理财、汽车→车市、文创→模型与潮玩、零售→烟酒与日用、服装→服装批发、宠物→宠物用品、物流→货运；返回 `null` 时显示「他知道一些街上的传闻」。
- 不满足条件时的灰字（占位，文案可改）：
  - 当面：`他和你还不够熟。一起出去玩一趟，或请他喝一杯，他会愿意说。（交情 60 以上就不用了）`
  - 电话：`这种事电话里不好说，当面聊或者再熟一点。`
- 满足条件时按钮可点，行为和现在一样。

## 4. 活动结算（告别）对话的新结构

### 4.1 流程

1. 活动结束 → 结算窗口（动画、数值、记忆）→ 点「继续游戏」或「听他们说几句」。
2. 进入告别对话 `OpenActivityFarewell`。
3. 告别对话里：上面是各人告别的话，下面是**选项区**。

```
对话（一个或多个人的告别话）
-------------------------------
[向 小周 打听物价]      <- 每个有 FarewellLine 的参与者一项，用过就消失
[向 老陈 打听物价]
[谈 “东街开业酬宾”]    <- 仅当该参与者是老板且 CompetitionOutingTopics 有内容
[记下线索]              <- 仅有社区线索时，Hot，点后关闭对话
[结束]
```

规则：

- 点「向 ×× 打听物价」：调用 `ExchangeMarketTalk(personId)`，把回答显示在对话里，对话**不关闭**，该选项消失；同时写入 `_marketTalkOpenDay[personId] = 今天`（这样当天再当面聊也能再看到同一条）。
- 只有活动 `State == Completed` 才显示物价选项；`Interrupted`（中途结束）只有告别话，没有物价选项。
- 每人每次活动只能问一次：参与者上新增 `PriceTalked` 标记。
- 点「谈 ××」：打开现有的 `OpenCompetitionOuting` 窗口（窗口里的内容、概率、三个按钮都不改），谈完回到告别对话；谈判窗口关闭后**不再重新打开结算窗口**（现在 `onClosed` 里会 `OpenCityActivitySettlement`，要去掉）。
- 关闭对话时如果竞争活动还没谈过：等同「下次再说」，即 `FinishCompetitionOuting(activity, topic, false)`。
- 「记下线索」保持原行为（点后关闭整个对话）；列表里放在最后，避免玩家先点掉它错过物价选项。

### 4.2 老板与普通人的关系

同一个对话、同一套选项；老板只是多了「谈事」一项。玩家带老板出去一趟，可以：只打听物价、只谈事、两个都做，三种都合理，互不影响。喜欢的活动、请客仍然只影响竞争谈判成功率，**不影响**物价（让玩家不必为了物价先摸清爱好）。

### 4.3 为什么竞争谈事要放到结算之后

- 现在是先弹谈判窗口再看结算，玩家还没看清这次活动收获了什么就被问；改成先结算、再主动选，节奏顺。
- 和物价共用同一个对话，玩家只要记住一个地方：「活动结束 → 听他说几句 → 选想聊的」。

## 5. 酒吧

`GameSession.Bar.cs` 的 `TreatBarPatron` 成功时，写 `_marketTalkOpenDay[personId] = 今天`，并记录「请他喝了一杯」，所以当晚当面聊「交流物价」可以直接说。这是用户原先说的「微醺状态下他愿意说」的落点：**微醺指对方，不是玩家自己**；玩家自己的微醺（`BarBuzzed`）保持现状，只影响骑车。

酒吧里的酒保线人、`HearBarStockLead` 不变。

## 6. 代码落点

| 位置 | 改动 |
| --- | --- |
| `GameSession.MarketTalk.cs` | 新增 `MarketTalkBlocker(personId, remote)`、`MarketTalkTopic(personId)`（行业词）、`MarketTalkOpenRelation = 60`、`_marketTalkOpenDay` 字典；`ExchangeMarketTalk` 按「开口」去掉含糊分支、对 ≥60 加 0.04 准确度。 |
| `GameSession.Bar.cs` | `TreatBarPatron` 成功后写 `_marketTalkOpenDay`。 |
| `GameSession.ActivityFarewells.cs` | 新增 `OpenMarketTalkFromActivity(activity, personId)`：检查 `Completed`、参与者未问过，调用 `ExchangeMarketTalk`，写开口日和 `PriceTalked`。 |
| `CityLife.cs` | `CityActivityParticipant` 加 `public bool PriceTalked;`（`Copy()` 是 `MemberwiseClone`，自动带上）。 |
| `GameUi.Npc.cs`（约 763） | 「交流物价」按钮加 `MarketTalkBlocker` 和「他熟悉：××」提示；豁免线人和开场任务。 |
| `GameUi.CityLifePanels.cs`（`OpenActivityFarewell`，约 949） | 把对话改成**由状态生成选项**（和 `GameUi.Npc.cs` 里按状态构造 `options` 的写法一致）：物价选项、竞争谈事选项、记下线索、结束；点选项后更新状态并重新 `ctx.Show(text, options)`。 |
| `GameUi.CityLifePanels.cs`（`OpenCityActivitySettlement`，约 674） | 去掉开头的 `if (OpenCompetitionOuting(activity)) return;`；`HasActivityFarewell` 为真时，结算窗口脚部给一个显眼的「听他们说几句」按钮（现有第二个按钮就是这个，注意文案和 Hot 样式，别被「继续游戏」盖住）。 |
| `GameUi.CityRetail.cs`（`OpenCompetitionOuting`，约 282） | 窗口内容不变；`onClosed` 去掉 `OpenCityActivitySettlement`；改由告别对话在关闭时处理「下次再说」。 |
| `GameUi.SportTicket.cs`（约 56～68） | 这里也调用 `OpenActivityFarewell`，自动带上新选项，逻辑检查一遍即可。 |

## 7. 存档

- `CityActivityParticipant.PriceTalked`（默认 false，老存档没有则为 false，不需迁移）。
- `_marketTalkOpenDay`：`Dictionary<string,int>`，存档读写加一项；老存档为空表。
- 老存档里已经 `FarewellRead=true` 或 `CompetitionTalkRead=true` 的活动保持原样，不补发选项。

## 8. 实现顺序

1. `MarketTalkBlocker`、`MarketTalkTopic`、开口日字典、存档字段、`ExchangeMarketTalk` 的改动。
2. 平时聊天按钮的提示和灰字。
3. 酒吧请客写开口日。
4. 告别对话改成按状态生成选项：先只做物价选项。
5. 竞争谈事挪进告别对话，去掉结算前的弹窗。
6. 单元测试：开口条件（交情 60、同日活动、酒吧、电话）、豁免、`PriceTalked`、中断活动没有物价选项、同日再问同一条、老存档加载、谈事和物价互不占用。
7. 试玩：看玩家是不是「约一次就有两样好处」而不是被信息淹没；看「交情 60」是不是门槛合适。

## 9. 验收

- 平时和不熟的人聊，按钮灰着，写明「他熟悉 ××」和怎么才能让他开口；交情 ≥ 60 的人可以直接问。
- 一起完成活动后，结算对话里每个人都有「向 ×× 打听物价」，各问一次；老板同样有这一项。
- 老板有未处理的竞争活动时，结算对话里多出「谈 ××」，点开是原来的谈判窗口，可以不选，也可以先物价后谈事。
- 竞争谈事不再在结算前弹出，也不出现在电话或平时聊天里。
- 中途结束的活动没有物价选项；酒吧请客当晚当面可以问；电话要交情 ≥ 60。
- 档口线人、开场酒吧任务不受影响；老存档加载正常。
