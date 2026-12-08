# 桥东五人制足球与门店现场动作交付

2026 年 12 月 8 日 · 主分支 · Unity 2022.3.6f1

本文汇总从 `1642f01d` 开始的三轮本地改动。[年度股东大会交付](199-main-delivery-2026-12-08.md) · [经营周报与试玩交接](198-main-delivery-2026-12-08.md)

## 桥东运动场

- 桥东开放后可在运动场直接进入五人制报名，现场可开免费友谊赛、查看在场人物、赛历与积分，以及近期活动和赞助。闭场前须留出 30 个游戏分钟。场地预约、场馆营业和活动剩余时间会影响是否可以上场。
- 地图和目的地搜索使用「五人制足球」「足球」「5v5」「联赛」等相关标签。街景模型采用草地、足球场线、两端球门、球网和足球，按旧地块尺寸适配。地图烘焙数据版本从 25 升到 26，旧缓存会失效。
- 桥东的自由投篮、篮球套票、篮球指导、篮球包场和三段篮球邀约（54–56）从可玩入口移除。删除对应的篮球场 CG 及导入配置。其他现场邀请继续按事件编号定位，酒吧 51–53、高尔夫 57–58、模型展摄影 76 保留各自的地点和受邀人物。
- 郑禾的职务、董宇的球门网话题、球场值班、人物兴趣、约会与关系片段同步更新。约会和日常足球交互可使用旧塔的一对一足球服务。
- 赞助项目改为「街坊五人制足球赛」，从赞助页可以直接进入同一套五人制比赛。街坊活动免费参加，实际比赛后登记参与、比分和相应的游戏时间。

### 旧档恢复

场馆继续用 `life_court_mid`。旧存档里仍有效的桥东篮球预约会取消，在打的旧篮球活动会中断。读档时会释放同行者和相关路线，对已付报名费按原金额入账退款。状态保存后再次读档时，该活动已结束，不会重复退款。旧投篮的局内状态不再恢复。尚未结算的桥东旧赞助记录改用五人制标题，并结算旧报名记录。

## 五人制比赛

| 项目 | 当前表现 |
| --- | --- |
| 场地 | 比赛场从 40 × 22 米扩大到 60 × 33 米，长宽各为原来的 1.5 倍。球门仍采用原尺寸，站位、门将覆盖范围、跟球镜头和雷达同步调整。旧塔一对一场地仍为 24 × 14 米。 |
| 带球 | 控球方向与球速分别平滑变化。正常转向时球沿脚边滚动，急转时会减速，冲刺时趟球距离更长。抢断和球真正离开控制范围仍会丢失球权。 |
| 传球 | 短传、直塞和长传按瞄准扇区挑选接应者，充力时保持预选，可改变方向换目标。扇区里没有合适队友时按瞄准方向出球。直塞给跑动队友提前量，长传采用高球飞行。 |
| 球员反馈 | 场上球员头顶显示参赛名单对应的姓名，当前球员和预选接应者分别高亮。蓄力期间在球旁显示力度条，地面箭头预览出球方向，雷达显示队员、选中者和球。 |
| 门将 | 门将根据球路调整站位。在自家禁区内可用手接到合适的对手来球，表现为双手接球、持球和抛球。可按短抛、向前抛或长抛分球，电脑门将会自行分球。 |
| 死球 | 中圈开球、任意球、球门球、角球、边线开球分别设置发球点和发球方。停球期间比赛计时暂停，发球后恢复。判罚提示显示发球方，哨声提示重新布置。五人制中圈必须短传给队友，球门球由门将手抛。 |
| 结算 | 友谊赛、联赛及街坊赞助赛共用比赛场景。联赛保留实际比分、进球者与比赛结算。 |

### 键位

| 操作 | 默认键位 | 按 F2 切换后 |
| --- | --- | --- |
| 移动／瞄准 | 方向键 | WASD 或方向键 |
| 冲刺／切人 | E／Tab | E／Tab |
| 射门／抢断 | D | L |
| 短传／协防 | S | K |
| 直塞 | W | I |
| 长传／铲球 | A | J |

传球和射门按住蓄力，松开出球。按键提示会随进攻、防守、门将发球和比赛停球状态切换。辅助方向及操作反馈参考 [EA SPORTS FC 操控设置](https://www.ea.com/games/ea-sports-fc/fc-26/accessibility?isLocalized=true)、[eFootball 操作手册](https://www.konami.com/efootball/en/page/mobile_controller)与 [FIFA 五人制规则](https://fto.tickets.fifa.com/en/news/a-crash-course-in-futsal-rules)。

## 门店现场动作

| 任务 | 进行中的表现 |
| --- | --- |
| 到店消毒 | 主角沿室内路径靠近可达的柜台、工作台、展示桌或货架，拿喷瓶喷洒，再用布擦拭。喷雾复用室内粒子系统。 |
| 亲自盘点 | 开始或从任务窗口继续时回到店内视角。主角走到货架、展示桌或存货设施，手指扫过货物，低头用夹板和铅笔登记。 |

途中可用方向键或 WASD 接管。店内布局变化会重新寻找可达位置，找不到合适设施时在当前位置演示。控制交给玩家、任务暂停、离店或结束时清理道具和动作。重新进店可根据任务当前状态继续表现。委托盘点按原流程完成。消毒费用、任务所需时间、防护效果、盘点期间的停业规则及结算沿用原有数值。

## 验证记录

- 三轮都完成 Unity 2022.3.6f1 批处理编译，最终合并状态的日志包含 `Tundra build success` 和 `Exiting batchmode successfully now!`。Git 空白差异检查通过。
- 八语文本目录检查了源文案重复项及新增足球格式参数的一致性。桥东场地相关的 EditMode 和编辑器验收源码已随新入口更新。
- 实际带球、传球、守门及不同门店布局下的动作观感待游戏内复核。本轮交付源码、资源和文档。

## 逐文件清单

下表是相对 `1642f01d` 的全部文件。目录路径与文件名分列。

| 目录 | 文件 |
| --- | --- |
| `Assets/Editor` | `GameSceneBuilder.CityAssets.cs`、`GameSceneBuilder.OnsitePlay.cs` |
| `Assets/Resources/EventCg` | 删除 `event_basketball_court.jpg`、`event_basketball_court.jpg.meta` |
| `Assets/Resources/Localization` | `conversation.json`、`events.json`、`gameplay.json`、`world.json` |
| `Assets/Scripts/Core/Session` | `CityLife.Leisure.cs`、`CityLife.NarrativePeople.cs`、`CityLife.OnsiteServices.cs`、`CityLife.PremiumServices.cs`、`CityLife.cs`、`EventCatalog.cs`、`GameSession.Conversations.cs`、`GameSession.EventLocations.cs`、`GameSession.EventShopBatch.cs`、`GameSession.Events.cs`、`GameSession.FiveAside.cs`、`GameSession.OnsitePlay.cs`、`GameSession.Romance.cs`、`GameSession.VenueCommunityActivities.cs`、`PartnerDateCatalog.cs`、`RelationshipMoments.cs`、`SaveData.CityLife.cs` |
| `Assets/Scripts/Game/Runtime` | `AmbientFx.cs`、`BakedCityMap.cs`、`CityVenueView.cs`、`FigureMotion.cs`、`FiveAsideMatch.cs`、`FiveAsidePitch.cs`、`FootballPitchArt.cs`、`GameController.FiveAside.cs`、`GameController.cs`、`LeisureGrounds.cs`、`ShopInteriorView.Interactions.cs`、`ShopInteriorView.cs` |
| `Assets/Scripts/Game/UI` | `GameUi.CityLifePanels.cs`、`GameUi.CustomDestination.cs`、`GameUi.FiveAside.cs`、`GameUi.LakeMap.cs`、`GameUi.ShopEventBatch.cs`、`GameUi.SportTicket.cs`、`GameUi.VenueServices.cs`、`GameUi.VenueSettlement.cs`、`GameUi.VenueSponsorship.cs` |
| `Assets/Tests/EditMode` | `OnsitePlayTests.cs`、`SocialTests.cs`、`UiCleanupTests.cs`、`VenueBusinessTests.cs` |
| 交接文档 | `README.md`、`docs/200-main-delivery-2026-12-08.md` |
