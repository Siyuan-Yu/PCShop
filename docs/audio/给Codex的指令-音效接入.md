# 给 Codex：音效重做与新增音效接入

配套文档：[音效清单.md](音效清单.md)（自动生成，列出每个音效的用途、建议触发位置、是否已接线），音乐部分见 [给Codex的指令-游戏音乐替换.md](给Codex的指令-游戏音乐替换.md)。

## 现状（已完成，不用再做）

1. **重做了全部 23 个旧音效**，枚举名不变，所有现有调用点（点击、付款、门铃、钓鱼、划桨、踢球、猫狗叫等）不用改，下次进游戏就是新声音。
2. **新增 72 个音效**和 **6 条环境声循环**，这些目前**没有任何代码播放**，是你要接线的内容。
3. 机制改动（已编译，两个相关测试已通过）：
   - `Assets/Scripts/Game/Runtime/SoundFx.cs`：优先读 `Resources/Sfx/<枚举名>.wav`；旧 23 个在文件缺失时退回原来的程序合成；新增的缺文件时静默。
   - `Assets/Scripts/Game/Runtime/SoundFx.Catalog.g.cs`：**自动生成**，含 `Sfx` 枚举和每个音效的增益、冷却。不要手改。
   - `Assets/Resources/Sfx/*.wav`（单声道 44.1 kHz，导入为 Vorbis，DecompressOnLoad）和 `Sfx/Ambience/*.wav`（单声道 22.05 kHz，CompressedInMemory）。
   - 测试：`PerformanceRegressionTests` 里原有的预热测试改成不销毁磁盘资源，并新增 `EverySoundEffectAndAmbienceLoopHasAnAudioFile`。
4. 生成脚本：`tools/audio/render_sfx.py`。要改音效或增益，改脚本里的 `CATALOG` 再重跑，会同时刷新 `.wav`、`SoundFx.Catalog.g.cs` 和 `音效清单.md`。输出是确定性的（每个音效按名字固定随机种子），重跑不会产生无意义的二进制改动。
5. 风格：圆润、温暖、偏短，高频柔和；叮咚类音效用 G 大调音高，和配乐的「小店动机」同调。

## 任务 1：音效试听面板（先做，方便人工验收）

我没法听音频，所以所有音效都需要人耳验收。请在作弊菜单（`GameUi.Cheats.cs`）里加一个「音效试听」窗口：

- 按分类（界面、经济、时间、家居、场景、运动、休闲、钓鱼、直播、社交）分组，列出每个 `Sfx`，点按钮播放一次，按钮上显示枚举名和用途。
- 再列出 6 条环境声，点击循环播放、再点停止。
- 播放时绕过冷却（可以直接创建一次性 `AudioSource` 播放 `Resources.Load` 的 clip），不改变玩家的音量和静音设置。
- 分类和用途的数据源只能有一份：建议在 `render_sfx.py` 的 `write_catalog` 里让生成的 `SoundFx.Catalog.g.cs` 多输出一张「枚举名到分类和用途」的表，试听面板读它；不要手写第二份，也不要手改 `.g.cs`。

## 任务 2：按优先级接线

规则：

- 一律走 `SoundFx.Play(Sfx.X)`；冷却已在目录里，调用点不用再自己限频。
- 不要在加载遮罩、读档过程、批处理（自动测试）里播放。`SoundFx.Play` 已经处理了批处理。
- 同一个动作只放一个音效，不要「按钮点击 + 窗口弹出 + 成功」三连。规则：**有专属音效就不再叠 `Click`**。`Click` 现在由 `Ui.FlatSkin.cs` 对所有按钮统一播放；需要静音点击的专属按钮（比如确认按钮），请为按钮增加一个「跳过默认点击」的标记再播专属音。
- 找不到「建议触发位置」里写的位置，或者发现位置不对，以代码为准，并在 `render_sfx.py` 的 `CATALOG` 里改正 `hook` 文字。

| 优先级 | 范围 | 音效 |
|---|---|---|
| P0 | 界面基础 | `WindowOpen`、`WindowClose`、`TabSwitch`、`ToggleOn`、`ToggleOff`、`SliderTick`、`Confirm`、`Cancel`、`PopupAlert`、`DaySettle` |
| P0 | 时间与存档 | `NewDay`、`NightFall`、`WakeUp`、`Autosave`、`SaveDone` |
| P0 | 经济反馈 | `MoneyIn`、`MoneyOut`、`CashRegister`、`Payday`、`StockTrade`、`LoanApproved`、`Hire`、`ExpandShop`、`OrderPlaced`、`OrderDone`、`OrderExpired` |
| P1 | 运动 | `RaceBeep`、`RaceGo`、`RaceLap`、`RaceFinish`、`RaceCrash`、`WhistleShort`、`WhistleLong`、`GoalCheer`、`CrowdGroan`、`BasketBounce`、`BasketSwish`、`BasketRim`、`GolfHit` |
| P1 | 钓鱼 | `FishingCast`、`FishCatch`、`FishEscape` |
| P2 | 休闲 | `PachinkoLaunch`、`PachinkoPin`、`PachinkoWin`、`ClawMove`、`ClawGrab`、`ClawWin`、`CardDeal`、`ChipDrop`、`BilliardHit`、`BilliardPocket`、`ScratchRub`、`ScratchWin`、`AmusementBell` |
| P2 | 家与世界 | `FurniturePlace`、`FurnitureRotate`、`FurnitureRemove`、`DoorOpen`、`Doorbell`、`ParcelDrop`、`CameraShutter`、`BoxOpen`（旧音效，目前没有调用点） |
| P3 | 直播间礼物 | `Gift1` 到 `Gift6`，在 `GameUi.KolViewer.cs` 的 `OpenKolGift` 送出、`PlayKolGiftFx`（见 `docs/art-direction/concept/直播间送礼物-20261202/给Codex的指令.md`）时按档位播放，和视觉特效同一帧 |
| P3 | 社交 | `MessageIn`、`MessageOut`、`Heart`、`LevelUp` |

特别注意：

- `StockUp` 和 `StockDown` 不在这里，它们是音乐提示（`Stinger_*`），见音乐接入文档。
- `PachinkoPin`、`CardDeal`、`ChipDrop`、`ScratchRub`、`SliderTick` 会被高频触发，冷却已经很短；如果听起来机械，给 `SoundFx` 加一个带随机音高的重载 `Play(Sfx sfx, float pitchJitter)`（用第二个 `AudioSource`，`pitch` 在 `1 ± jitter` 内取随机值），再让这几个调用。不要为此改文件。
- `RaceBeep` 的 3、2、1 每个数字响一次，`RaceGo` 在 GO 那一帧响，别重复。
- `GoalCheer` 约 1.8 秒，别和 `WhistleLong` 同帧；进球时先 `GoalCheer`，终场才 `WhistleLong`。
- `NewDay` 只在玩家醒着（不在睡觉过场里）时播；睡觉过场里用 `WakeUp`。

## 任务 3：环境声系统（新功能）

6 条循环，已无缝处理（首尾交叉淡化），在 `Assets/Resources/Sfx/Ambience/`：

| 文件 | 场景 |
|---|---|
| `Amb_Street` | 户外城区道路 |
| `Amb_Shop` | 进入自己或他人店铺室内 |
| `Amb_Lake` | 旧塔湖畔、钓鱼、划船 |
| `Amb_Park` | 公园 |
| `Amb_Night` | 20:00 到 05:00 的户外（盖在上面任一户外场景上，替换其中的鸟鸣） |
| `Amb_Rain` | `CityClimate` 下雨时叠加在户外场景上；室内降低 60% 音量 |

实现要求：

- 新增 `GameController.Ambience.cs`（partial），结构参照 `GameController.Music.cs`：每 .5 秒检查一次场景，两个 `AudioSource` 做 1.5 秒淡入淡出，`loop = true`。
- 最多同时 2 层：一条场景床（Street、Shop、Lake、Park、Night 之一）加可选的 Rain。
- 音量：最终增益 = `SoundFx.Volume` × 0.35（环境声只是背景，不要盖过音乐和音效）；`SoundFx.Muted` 时静音。需要的话在设置里加「环境声」滑条，默认 0.35。
- 和音乐相同的静音条件：`_enteringWorld`、`Ui.SceneControlsMusic`、游戏结束时暂停环境声。
- 室内外判断：用现有的室内视图状态（`ShopInteriorView` 是否激活）；找不到统一判断时先停下来问我。

## 任务 4：测试与文档

- 只跑 `PerformanceRegressionTests` 里的两个声音相关测试，确保编译通过和它们通过。不要跑完整套 EditMode。
- 接线完成后，在 `render_sfx.py` 的 `CATALOG` 里把对应条目最后一列改成 `True`，重跑 `python tools/audio/render_sfx.py`，让 `音效清单.md` 里的状态更新。
- 在 `docs/171-art-experiment-handoff-2026-11-30.md` 里补一行「音效」：触发条件、环境声层级、试听面板入口。

## 不要做的事

- 不要手改 `SoundFx.Catalog.g.cs` 或 `Resources/Sfx` 下的音频；改脚本重跑。
- 不要把新音频放进别的目录或引入素材站资源；来源登记见 `音乐来源台账.md` 末尾的「音效」一节。
- 不要为了「更响」去改 `peak` 常数；调整单个音效的响度改 `CATALOG` 里的增益列。
