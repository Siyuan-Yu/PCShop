# 当前开发与美术交接 · 2026-11-30

本次归档分支为 `art/experiment`。以下索引涵盖游戏中已接入的功能、可在仓库打开的演出和美术资料，以及仍待确认的设计。更早的门店、员工、公司、赛事和主线进度可从[上一轮试玩记录](170-playtest-followup-2026-11-29.md)、[赛车与 Windows 交接](169-playtest-ui-racing-and-windows-2026-11-29.md)和[完整玩法索引](153-current-gameplay-sponsorship-and-relationships-2026-11-23.md)继续查阅。

## 证券、银行与居家工作台

手机证券、银行证券和居家工作台投资页共用 1672 × 941 的暖炭色全屏布局。三个主页签均为 144 × 45，左侧个股详情为 645 × 706，右侧行情表为 991 × 706，底栏集中显示待成交订单、费用和现金净变动。Unity 同尺寸复拍核对了手机和工作台两处入口的 12 个区域，两者的坐标和尺寸一致。工作台沿用自己的时间设置，× 和 Esc 返回先前的工作台页面。[定稿、精确尺寸与两张实机截图](art-direction/concept/证券交互-2026-11-29/README.md) · [早期按钮配色稿](art-direction/concept/证券交互-2026-11-29/按钮配色评审)

点股票行看走势，在原行用加减键调整股数，底栏一次成交。表头可切换步长，「…」可指定股数。折线和 K 线保留历史买卖标记，「成交明细」可查交易记录。公司资料放在个股详情顶部，股权与治理在林荫里阶段开放。首次买股提示按当前可交易股票的一股含费价格判断，资金足够才提供购买引导，玩家可随时离开。银行借款教学由问号按钮打开。[交易界面](../Assets/Scripts/Game/UI/GameUi.StockPhone.cs) · [买入条件](../Assets/Scripts/Core/Session/GameSession.StockMarket.cs) · [银行说明入口](../Assets/Scripts/Game/UI/GameUi.Bank.cs)

## 恋爱、赴约与回看

四个地区的人物关系包括结识、邀约、确认交往、原有专属片段，以及交往后随活动触发的短演出。摩天轮、用餐、看电影、划船、散步、合唱各有到场与完成条件。每位人物对应的地点、剧情名、两个续章和回看入口见[人物与活动对照表](relationship-stories.md)。

25 位恋人各有两段连续专属约会，共 50 段，每段有两个回答。在已交往、取得原人物插画且实际一对一赴约后触发。第一段记住先前的回答，第二段承接第一段；同一人物在后续游戏日才能进入下一章。活动正常结算后才保存本次回忆，次日闲聊可以提起，联系人资料可回看。唐晓芸的选布与林远航的持物保留各自分支。[续约判定与存档](../Assets/Scripts/Core/Session/GameSession.PartnerDates.cs) · [剧情目录](../Assets/Scripts/Core/Session/PartnerDateCatalog.cs)

角色用分层绘画驱动眨眼、呼吸、肩肘和随手移动的道具。等待回答时角色继续呼吸和眨眼，失焦时暂停。仓库收录了 54 段分章与分支视频、4 段等待回答的长镜头，以及温音最初的分层样片。审阅视频与运行时部件分开保存，按人物可直接查看。[逐人视频目录](art-direction/implemented/恋爱续约-20261129/README.md) · [分层制作记录](art-direction/concept/恋爱动作-2026-11-29/README.md)

## 店铺、巡逻与声音

| 玩家遇到的情形 | 当前行为 |
| --- | --- |
| 顾客取展示台上的货 | 依实际取货来源加价 10%。普通货架上的同款商品按原价出售。员工在鉴定、修复或喷漆工位作业时面朝台面，按家具朝向寻找站位。[交易定价](../Assets/Scripts/Core/Shop/ShopSimulation.Pricing.cs) · [员工工位](../Assets/Scripts/Game/Runtime/ShopInteriorView.cs) |
| 查看店铺柜台、员工或市场 | 柜台用带正负号的百分数显示客流和购买意愿。员工列表按人物取头像，显示岗位、班次与采购待办。批发市场单列每周鱼货限额和余量。赛场根据实际接待状态显示原因与自助入口。[门店界面](../Assets/Scripts/Game/UI/GameUi.Shop.cs) · [批发市场](../Assets/Scripts/Game/UI/GameUi.SupplyBrief.cs) · [赛场接待](../Assets/Scripts/Game/UI/GameUi.Racing.cs) |
| 在家休息 | 休息进度随模拟处理推进，使用每帧的处理时间预算，独立于玩家选择的游戏倍速。[时间推进](../Assets/Scripts/Game/Runtime/GameController.cs) · [休息进度条](../Assets/Scripts/Game/UI/GameUi.SleepBanner.cs) |
| 夜间经过湖边与夜市 | 旧塔湖畔、夜市增加巡逻路线。警员沿道路节点间可达路径移动，每天从可用人员里分配通常两至三人值班。手电装在人物手上，光束随朝向移动；平时和警戒时用不同颜色。[路线与值班](../Assets/Scripts/Core/Session/Police.cs) · [光束表现](../Assets/Scripts/Game/Runtime/WorldViews.cs) |
| 切换场景或参与活动 | 11 首循环配乐与 4 段提示音乐共用「小店动机」。经营与扩张曲切换保持播放采样位置。赛车、球赛夺冠、新店首次开业和股市显著涨跌会播放提示音乐。提示期间循环配乐在 0.3 秒内降至原音量的 35%，结束后用 1.2 秒恢复。音乐音量单独设置，歌房、开场与带旋律的约会接管音乐。[场景选曲](../Assets/Scripts/Game/Runtime/GameController.Music.cs) · [提示音乐](../Assets/Scripts/Game/Runtime/GameController.MusicStinger.cs) · [音乐制作工具](../tools/audio/render_game_music.py) |
| 操作、经营结算和环境声 | 95 个短音效覆盖界面、交易、存档、家具、运动、休闲、钓鱼和直播送礼。同一个按钮动作优先播放专属反馈。街道、店内、湖边、公园和夜间择一作为环境底声，下雨时再叠一层，室内雨声使用室外音量的 40%。场景底声切换先淡出、再淡入，共 1.5 秒。环境声随音效音量与静音设置。编辑器播放模式从「作弊 → 试听游戏音效」分类试听。[音效清单](audio/音效清单.md) · [环境声实现](../Assets/Scripts/Game/Runtime/GameController.Ambience.cs) |

## 城市场景、物件与地图提案

- **已建场所。** 四区 23 处休闲场所中，旧塔 8 处、社区 6 处、公园 5 处、花园 4 处。另核对 19 处公共服务设施，其中 18 处补概念和场景外观，旧塔站沿用既有模型。设施目录可逐点查看概念、同机位实拍、反向镜头和转镜；两批整体观感的 95% 美术验收仍待确认。[休闲场所逐处复核](art-direction/concept/休闲场所-2026-11-29/实机建模复核/逐处目录.md) · [公共服务设施](art-direction/concept/公共服务设施-2026-11-29/README.md)
- **物件与工作台提案。** 195 张单件图、29 张分组图、3 张总览覆盖家具、零售商品、电脑配件、整机、收购品与旧物。索引按游戏标识关联图片，并记录适用物件的占地尺寸。另有居家办公、装机、收购鉴定、二手修复、模型喷漆五种工作台的实机与提案对照。[物件图册](art-direction/concept/全物件逐项概念图-20261129/物件图册.html) · [物件索引](art-direction/concept/全物件逐项概念图-20261129/图件索引.tsv) · [工作台实机与提案](art-direction/concept/工作台实机提案-20261129/五张工作台-实机与提案.jpg)
- **地图交互提案。** 顶栏与手机拟共用区域地图入口，可切换四区、优先查看娱乐地点，也可浏览全部地点。后续方案直接点实景中的建筑，选中后单独放大。品牌移至赛车后并在桥东阶段开放是同轮提出的导航要求。本次归档收录地图原型和演示图，品牌排序及解锁要求保留为待落实项。[地图点选餐厅动效](art-direction/concept/地图交互-20261129/点选餐厅动效.webp) · [地图评审目录](art-direction/concept/地图交互-20261129/README.md)
- **Steam 宣传片 v28。** [从这间小店开始](https://github.com/Siyuan-Yu/PCShop/blob/97fdc5e60738283ed10775a092b9d54deddfd3e9/output/steam-trailer-preview/PETSHOP-从这间小店开始-v28.mp4) · [门店实拍](https://github.com/Siyuan-Yu/PCShop/blob/f2464068b470731f57943361aeaf49baa3788dfb/output/steam-trailer-preview/PETSHOP-%E9%97%A8%E5%BA%97%E5%AE%9E%E6%8B%8D-v28.mp4) · [门店经营与剪辑](https://github.com/Siyuan-Yu/PCShop/blob/cc5d84c7442289049c5c9d93f41096718ed9586c/output/steam-trailer-sources/v28-%E9%97%A8%E5%BA%97%E7%BB%8F%E8%90%A5%E4%B8%8E%E5%89%AA%E8%BE%91.zip) · [城市生活与航拍](https://github.com/Siyuan-Yu/PCShop/blob/cc5d84c7442289049c5c9d93f41096718ed9586c/output/steam-trailer-sources/v28-%E5%9F%8E%E5%B8%82%E7%94%9F%E6%B4%BB%E4%B8%8E%E8%88%AA%E6%8B%8D.zip) · [旧塔至公园连续航拍](https://github.com/Siyuan-Yu/PCShop/blob/f2464068b470731f57943361aeaf49baa3788dfb/output/steam-trailer-preview/%E5%9F%8E%E9%83%8A%E5%88%B0%E5%85%AC%E5%9B%AD-%E8%BF%9E%E7%BB%AD%E8%88%AA%E6%8B%8D-v28.mp4) · [定稿说明与镜头时间](steam-trailer-v28.md)

## 验证记录

证券有 Unity 编译及双入口实机复拍记录。恋爱专项合并两次既有回归中每个用例的最新结果，97 个唯一用例全部通过，范围涵盖分支、回看、存档与回答布局。逐人手动完整赴约和全项目回归属于不同的验收范围。本次文档归档核对仓库文件、引用和远端提交，沿用此前的玩法与画面验证记录。[恋爱专项逐项结果](art-direction/concept/恋爱动作-2026-11-29/专项测试结果.json) · [证券实机截图](art-direction/implemented/证券交易所-20261129)
