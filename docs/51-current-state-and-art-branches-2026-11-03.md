# 当前完整内容与美术分支归档（2026-11-03）

> 最新状态见[第52篇：现有玩法、可执行主线与验收](52-current-gameplay-and-main-quests-2026-11-03.md)。三段18节点现已可推进，20条关键人物支线仍属配置；下文保留此前快照及详细底座，旧实现状态不替代最新归档。


本篇是当前源码的统一索引和版本说明。记录实际内容、设计配置、验证边界及美术分支；不把概念图或尚未接入的剧情写成已完成玩法。本次归档不生成新的Windows包。

## 1. 当前游戏内容

| 内容 | 当前范围 | 详细记录 |
| --- | --- | --- |
| 城市与交通 | 青湾市四片区、四家中介、住宅与商业、环湖景观路、暂不开放的跨湖道路；玩家步行与载具、目的地导航和室内移动 | [完整内容目录](10-current-content.md)、[完整快照](40-current-snapshot-2026-11-02.md) |
| 开局与经营 | 首店店型选择、按店型教学与奖励、多店管理、营业时间、真实货架/后仓、采购配送与现金结账 | [第46篇源码归档](46-snapshot-and-story-plan-2026-11-03.md)、[第36篇店型核心](36-shop-core-gameplay-and-supplier-stock.md) |
| 商品与店型 | 电脑配件与装机、服装、模型、普通零售、二手收购鉴定转售、餐馆备料烹饪传菜收桌；不同店型使用相应商品和经营流程 | [当前内容](10-current-content.md)、[店型核心](36-shop-core-gameplay-and-supplier-stock.md) |
| 员工与采购 | 岗位与班次、同岗多人、工资、真实在岗人物、进货员清单、供应商/型号/星期共享配额、部分采购与费用反馈 | [第38篇](38-supplier-model-allocation-and-weekdays.md)、[当前内容](10-current-content.md) |
| 库存与售价 | 件数和重量双容量、同品类自动陈列、实际陈列商品调价、后仓分区、最高售价3倍、销售员及服装镜子效果 | [第42篇](42-markup-up-to-three.md)、[第44篇](44-shelf-item-capacity.md)、[当前内容](10-current-content.md) |
| 商圈 | 中介每日经过人数、按位置和面积报价、已签租约保价、40米同类自营店客流分流 | [第43篇](43-agency-daily-footfall.md)、[第45篇](45-local-shop-competition.md) |
| 生活 | 住宅、家具、冰箱与具名食品、饥饿精力健康、衣柜与天气换装、自动吃饭、床边睡眠导航、打工与家庭经营工作台 | [第35篇](35-permanent-fridge-storage.md)、[第37篇](37-home-workbench.md)、[当前内容](10-current-content.md) |
| 人物与活动 | 正式居民与匿名人流、统一面对面/手机聊天、关系发现、谈论别人、人物经历、邀约/日程导航、独自或同行服务与结算 | [第49篇](49-narrative-content-implementation.md)、[当前内容](10-current-content.md) |
| 财务与资产 | 总账本、采购预算、投资、物业、合同合作、行业行情与物价记录；实际门店和财务范围分别显示 | [第40篇](40-current-snapshot-2026-11-02.md)、[第50篇UI整理](50-ui-cleanup-excluding-employees.md) |
| UI与存档 | 经营/采购/物业统一入口、人物与日程主窗口复用、特殊店型页签分离、上下文导航、确认草稿、保存读取与旧档兼容 | [第50篇](50-ui-cleanup-excluding-employees.md)、[当前内容](10-current-content.md) |

上述是当前实现范围的导航，不表示每个功能本次均重新通关。旧专题中的包号、测试数量和规则调整按各篇日期理解；最新专项记录优先于历史说明。

## 2. 人物与剧情的实际完成度

- 120名正式固定身份NPC，包括20名关键人物、43名既有配角与57名新增居民；验收人物小游另算。
- 人物身份、住处、工作/活动时段、兴趣目标、三段个人经历和关系网已配置并接入既有作息/聊天。玩家通过交情与对话逐步发现信息，未将整个人物目录直接公开。
- 18个主线节点、20条关键人物支线及四区晋升条件已经编为内容配置。普通人物经历可听取；这些新主线和支线尚未成为完整可执行任务链。
- 自有品牌上市、对应发行人股价、行业终章、修复交付与花园项目合同等新机制仍需正式接入，不能用已有投资面板或只读配置入口代替完成凭据。
- 已确认叙事依据见[剧情总纲](story-and-district-progression.md)；实际配置见[人物档案](47-city-npc-dossiers.md)、[节点与支线](48-district-narrative-nodes.md)、[接入范围与限制](49-narrative-content-implementation.md)。

## 3. 三个相关分支

| 分支 | 内容与用途 |
| --- | --- |
| `main` | 持续开发主线。本次把原工作区的工业风美术、人物剧情内容与文档正式提交，保留已经提交的UI整理。 |
| `art/industrial-reference` | 工业风参考快照，固定在`97b0697`。它保存像素版开始前的工业美术与当时玩法基线，也包含当时人物配置；不包含后来main的完整UI整理。 |
| `art/pixel-town` | 独立像素风实验版，`9c50b61`基于工业快照制作。未合并main后来的UI整理；不应把它当作main全部最新内容的替代品。 |

两个美术方案使用相同基线地图和玩法。像素分支只调整表现；本次同步文档不会将像素美术合入main，也不移动两个美术分支的历史位置。

### main／工业版

- 蓝灰、砖棕、黄铜和暖纸色；建筑屋面、檐口、窗框、管线、通风设备等工业细节。
- 金属、木材、砖石等程序材质；住宅、别墅、店铺、家具、植被与湖水配色统一。
- 日间、黄昏、夜间的环境光、补光、阴影与水面表现；深色经营面板、图标与浅色人物对白区。
- 人物立绘保持比例；美术附加构件不增加碰撞或地点标记，不更改地图道路和玩法。

实际游戏截图：[街景](https://github.com/Siyuan-Yu/PCShop/blob/0a781dd81d9bf4d831cd0f991ff8b345b50ea270/docs/previews/art-variants/industrial-street.png)、[店内](https://github.com/Siyuan-Yu/PCShop/blob/0a781dd81d9bf4d831cd0f991ff8b345b50ea270/docs/previews/art-variants/industrial-shop.png)、[对话](https://github.com/Siyuan-Yu/PCShop/blob/0a781dd81d9bf4d831cd0f991ff8b345b50ea270/docs/previews/art-variants/industrial-dialogue.png)。这些由实际场景构建器与游戏UI渲染，不是生成的效果图。

### 像素版

- 橙红屋顶、蓝灰窗框、奶油色建筑、明亮绿植与粉色花树。
- 世界画面使用固定像素网格、色阶与边缘处理；树冠使用分段光照和叶片色块。
- 原人物立绘增加像素采样，保留人物身份；UI采用深蓝、金黄、暖白配色与阶梯边框，文字保持清晰。
- 使用3D场景与像素化渲染，尚不能等同于参考板中逐像素绘制的全部细节。没有为追求概念图密度增加道路、建筑地点或游戏功能。

实际游戏截图：[街景](https://github.com/Siyuan-Yu/PCShop/blob/0a781dd81d9bf4d831cd0f991ff8b345b50ea270/docs/previews/art-variants/pixel-street.png)、[店内](https://github.com/Siyuan-Yu/PCShop/blob/0a781dd81d9bf4d831cd0f991ff8b345b50ea270/docs/previews/art-variants/pixel-shop.png)、[对话](https://github.com/Siyuan-Yu/PCShop/blob/0a781dd81d9bf4d831cd0f991ff8b345b50ea270/docs/previews/art-variants/pixel-dialogue.png)。

## 4. 概念探索资料

十种风格的提示词仍在原目录。Y2K 与 PS1 两张弃用概念留在[当时的试稿目录](https://github.com/Siyuan-Yu/PCShop/tree/0a781dd81d9bf4d831cd0f991ff8b345b50ea270/output/art-concepts/2026-11-03-ten-styles)。目录名不代表十张图已全部生成，也不代表这些风格已进入游戏。当前实际游戏美术版本为工业版与独立像素版。

## 5. 验证与发行边界

- UI整理原联合回归201/201、最终专项22/22；重叠数量不相加。既有配送测试失败与基线对照见[第50篇](50-ui-cleanup-excluding-employees.md)。
- 人物内容最终专项8/8；相关回归45通过、8项既有失败，已同基线复现。完整失败列表见[第49篇](49-narrative-content-implementation.md)。
- 工业美术原针对性检查17/17；宽范围布局检查有3项旧断言不符合当前布局版本/住宅数量，未修改地图来迎合旧断言。
- 像素版针对性检查22/22，含渲染资源、装饰碰撞隔离、建筑范围和店铺面板交互；Core与地图数据相对工业快照无差异。像素版报告归档于[验证文件](validation/51-pixel-art-tests.xml)。
- 本次main合并工作区后的检查结果见[当前源码检查记录](validation/51-current-archive-results.md)。以上历史检查不能当作整个仓库全部测试通过。
- 目前最新已记录的Windows包仍是`Windows-Optimized-20261102-223752`。它不包含本篇全部后续源码，发行包不入库。本次仅保存源码、文档、验证与截图，按用户要求不重新打包。
