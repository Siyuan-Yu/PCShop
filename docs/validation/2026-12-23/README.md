# 从开店到合伙的历次试玩

[回到交付说明](../../206-main-delivery-2026-12-23.md) · [最终 34 张实拍](replay-fixes/README.md) · [最终回归对照](replay-fixes/comparison.md)

建议先看最后一组，再根据问题回看旧版。表内的「诊断」保留当时的问题和提案，部分内容已经被后续版本替换。网页图册下载到本地后打开，各组目录保持相邻，便于载入跨目录引用的用餐画面。

| 阶段 | 记录与图片 | 当轮关注点 |
| --- | --- | --- |
| 12 月 21 日 | [长裙、沙发与矮凳](../../art-direction/concept/characters-3d/skirt-motion-20261221/README.md) | 宋青跑步、落座、半途起身、蹲下和迈步 |
| 12 月 22 日 · 诊断 | [从第一锅饭到第二次周末](first-review/README.md) | 15 天经营观察、周末断货、反馈时机和早期异常 |
| 12 月 22 日 · 复测 | [小游戏和经营](minigames/README.md) | 19 张大图，覆盖钓鱼、酒吧、球场、采购与经营 |
| 12 月 22 日 · 新档 | [第一次扩店](living-town/试玩记录.md) | 酒吧、第一笔介绍、持股、调货和促销 |
| 12 月 23 日 · 来客 | [从酒吧到收银台](friend-visit/README.md) · [图册](friend-visit/index.html) | 超预算、调价、接班、出门和读档 |
| 信息负担诊断 | [开局与门店](clarity-pass/README.md) · [图册](clarity-pass/index.html) | 来回跳页、推荐目的地和重复通知 |
| 首轮收减 | [电脑店与餐馆](clear-play/README.md) · [图册](clear-play/index.html) | 新档招人、交班、开二店与持股 |
| 用餐场景 | [餐桌与来客](dining-seat/README.md) | 周国良专用场景及其他单人赴约实拍 |
| 第二轮信息负担诊断 | [交班后还要盯什么](ui-replay/README.md) · [图册](ui-replay/index.html) | 价格、邀请、多个门店和股东联系 |
| 第二轮收减 | [从第一单到第二家店](clearer/README.md) · [图册](clearer/index.html) | 陈列建议、行情、回店操作与门店报表 |
| 人物故事 | [钓鱼和磁带](town-visit/README.md) · [图册](town-visit/index.html) | 同一个人物的两种回答、同行介绍和留店选择 |
| 结伴玩法 | [换个搭档](town-play/README.md) · [图册](town-play/index.html) | 清灰、试唱、约球和合伙意向 |
| 收尾前诊断 | [两家店的断点](new-audit/README.md) · [图册](new-audit/index.html) | 餐馆占桌、负现金、错过首单、半途离场、选人和树冠 |
| 收尾后复验 | [两家店的开局复玩](replay-fixes/README.md) · [图册](replay-fixes/index.html) | 保留现金压力与顾客流失，修正阻断和状态反馈 |

## 怎样读这些结果

各组的随机事件、开店位置和物价可能不同。只有明确标明的读档对照适合比较。角色动作片段来自播放模式。经营与小游戏有编辑器脚本辅助，部分操作直接选取目的地、摆放家具或推进游戏时钟。图片保留各轮拍摄时的界面和画质设置。

| 当时的回归集合 | 通过 / 总计 | 范围 |
| --- | ---: | --- |
| [小游戏与经营](minigames/checked.xml) | 157 / 157 | 选定的小游戏、周报与经营联动，另有[早期未通过项](minigames/earlier-checks.txt) |
| [生活与经营](living-town/review.xml) | 311 / 324 | 覆盖早期版本的居民章节、钓鱼、分店和成套商品 |
| [熟人来客](friend-visit/final.xml) | 268 / 282 | 介绍、报价、库存和其他相关功能 |
| [最后一轮修改前](replay-fixes/baseline.xml) | 179 / 252 | 收尾修订前的工作区 |
| [最后一轮修改后](replay-fixes/verified.xml) | 181 / 254 | 新增两项，原有用例状态逐项一致 |

不同集合运行时间、测试内容和工程状态有差异，不能相加作为覆盖率。归档 XML 保留用例、断言与结果，略去本机环境、运行输出和属性节点，调用栈移除了本机工程根路径。详细对照见[用例列表](replay-fixes/cases.tsv)。原始个人存档、开发机缓存和临时录制入口不随工程提交。
