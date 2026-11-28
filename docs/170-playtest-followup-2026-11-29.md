# 试玩反馈 · 顶栏、门店与场所活动

本轮基于 `7ed72345`，交付分支为 `art/experiment`。此前的赛车、车库、NPC 与对话、旧物市场、员工满意度和 Windows x64 构建记录见[上一轮试玩交接](169-playtest-ui-racing-and-windows-2026-11-29.md)。

## 街道、配送与休息

- 顶栏启用确认过的图文小格。饱腹、健康、压力在上排，精力和名望在下排。精力卡显示当前值、上限和横条，耗尽后显示清醒倒计时。窄窗切为两排顶栏，通知、地点和功能入口随布局调整。[顶栏实现](../Assets/Scripts/Game/UI/GameUi.HudSlim.cs) · [设计稿](art-direction/ui-hud-stats-options-20261129.png)
- 街道右键拖动视角可调至 −6°。低于 10° 时切入透视，接近水平时镜头靠近角色，并尽量避开带碰撞的建筑。室内和装修使用各自的相机范围。[相机实现](../Assets/Scripts/Game/Runtime/WorldViews.cs)
- 货车到货通知加入货车在街边送货的 CG。同批交付仍显示实际收货地址、货物去向和临时存放期限。[到货处理](../Assets/Scripts/Core/Session/GameSession.Courier.cs) · [货车到货插画](../Assets/Resources/EventCg/event_courier_arrival.png)
- 底栏住宅快捷位使用「回家睡觉」，教学提示同步文案。全屏休息遮罩上的卡片、标题和进度条居中显示。[快捷入口](../Assets/Scripts/Game/UI/GameUi.CityNavigation.cs) · [休息进度](../Assets/Scripts/Game/UI/GameUi.SleepBanner.cs)

## 门店

- 开门、关门和不限时控件移到柜台「今日经营」右侧。打烊或跨午夜营业时，柜台显示相应状态。经营页的营业时间编辑使用同一套控件。[柜台实现](../Assets/Scripts/Game/UI/GameUi.Shop.cs) · [经营页](../Assets/Scripts/Game/UI/GameUi.ShopManagement.cs)
- 同一柜台页签刷新时保留像素滚动位置。结账后队列缩短时暂时滚到当前底部，内容恢复后回到原来的位置。[柜台刷新](../Assets/Scripts/Game/UI/GameUi.Shop.cs)
- 二手收购鉴定台在报价下方直接显示卖家嫌报价低、现金不足、库存已满等反馈。玩家能继续改价或拒收当前物件。[鉴定台](../Assets/Scripts/Game/UI/GameUi.Resale.cs) · [报价规则](../Assets/Scripts/Core/Session/GameSession.SpecialBusinesses.cs)
- 服装柜台读取实际库存和货架分配，显示应季在架款数，符合温度区间的在架款另标数量。应季款只有后仓现货、已有顾客拿去结账或确实缺货时，显示对应状态。室外气温对款式偏好的影响沿用实际选货规则。[服装柜台](../Assets/Scripts/Game/UI/GameUi.SpecialBusinesses.cs) · [选货规则](../Assets/Scripts/Core/Shop/ShopSimulation.cs)
- 招聘告示生效后，应聘者在次日 09:00 开始可面试，「员工」页签用红点提示。查看名单会消除本次游戏会话中的招聘提醒，未查看时提醒在应聘者 18:00 离开后消失。悬停页签可查看提醒原因。[招聘信息](150-current-gameplay-and-neighborhood-ui-2026-11-23.md#开场签约与招聘) · [页签提示](../Assets/Scripts/Game/UI/GameUi.Shop.cs)

## 场所活动与赞助

- 餐厅菜单使用用餐画面里的菜品图，吧台用对应饮品图。唱歌、划船、钓鱼、球类、游乐园项目、影院及淘旧物入口有对应图标，邀请与选择同行者时也可见。[场所选项](../Assets/Scripts/Game/UI/GameUi.VenueServices.cs) · [活动图标图集](../Assets/Resources/UiArt/VenueActivities.png)
- 第一次「认识街坊活动」在街坊餐厅、杜建川值班且满足教学条件时暂停并高亮步骤，查看赞助方案即完成。三家不同门店各完成一场赞助的目标是可选支线。[教学与支线](153-current-gameplay-sponsorship-and-relationships-2026-11-23.md#新手教学)
- 赞助和公开活动可从「接下来的安排」或日程查看，列表显示实际活动名，从详情点「前往赴约」。已移除临近开场时自动暂停的独立赴约弹窗。[日程入口](../Assets/Scripts/Game/UI/GameUi.UpcomingSchedule.cs) · [赞助流程](153-current-gameplay-sponsorship-and-relationships-2026-11-23.md#场所活动和赞助)
- 结算弹出、日程回看和场所「近期活动」共用普通活动的结算窗口和数值动效。餐厅等场次使用对应场景插画，台球、影院和点球场次使用活动图标。报告显示实际到场、特卖收入和退回、柜台知名度与口碑。参加过的项目按实际记录显示好感、履约信任、个人状态及成绩，门店数据在结算时保存，旧档可继续查看已记录的增量。[结算界面](../Assets/Scripts/Game/UI/GameUi.VenueSettlement.cs) · [普通活动结算](../Assets/Scripts/Game/UI/GameUi.CityLifePanels.cs)
- 地图上的赞助机会提示及其出现频率处于设计讨论阶段。设计目标是让玩家在店外参与的活动能为实际经营的门店带来收益。

## 验证

Editor 和 Windows 目标的 C# 源码已使用现有 Unity 项目引用做编译检查。新增用例覆盖柜台滚动位置、低温时的应季在架状态、招聘红点、首个赞助教学和赞助记录。Unity 用例及实机界面待验证。本轮交付源码、资源和文档，Windows 构建版本见[上一轮构建记录](169-playtest-ui-racing-and-windows-2026-11-29.md#windows-x64-与验证范围)。
