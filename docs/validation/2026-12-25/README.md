# 青湾市经营、出游和企业界面实拍

[交付说明](../../207-main-delivery-2026-12-25.md) · [25 位居民](../../207-resident-outings-2026-12-25.md) · [经营与财务页面](../../207-business-ui-2026-12-25.md)

看当前界面可以先打开[企业管理与财务](company-ui/README.md)、[经营与小镇](town-ui/README.md)和[练习场、餐桌与酒吧](range-graphics/README.md)。要看第一家店交给员工后发生了什么，从[八天经营观察](natural-days/README.md)和[两店联动](linked-town/README.md)开始。

## 按开发顺序查阅

18 组图册共引用 569 次截图，共用路径后有 565 个 PNG 文件，其中 6 张改前画面在其他组中也有副本，按图片内容去重为 559 张，另有 5 段视频。组名链接可在仓库里直接查看图注和原图。「网页」用于下载后在本地打开，保留目录相对位置可正常加载前后对照。早期图册保留了当时的问题与方案。

| 顺序 | 内容 | 图数 | 观察重点 |
| --- | --- | ---: | --- |
| 01 | [开局诊断](fresh-1224/README.md) · [网页](fresh-1224/index.html) | 48 | 餐馆跨日漏记、重复补货时间、邀约与读档。保留修复前的现象 |
| 02 | [首店复验](town-1224/README.md) · [网页](town-1224/index.html) | 22 | 淘件、调价、次日来客，鱼餐预订、预租与周报 |
| 03 | [单桌经营与公园](friends-next/README.md) · [网页](friends-next/index.html) | 28 | 一桌餐馆的等位、不同搭档、聊天与中途离开 |
| 04 | [连续四次散步](return-walks/README.md) · [网页](return-walks/index.html) | 30 | 许明、温音的连续出游和 25 人步道记录 |
| 05 | [重复到店](return-venues/README.md) · [网页](return-venues/index.html) | 34 | 餐桌、杯垫、夹娃娃、淘货、歌房和钓鱼 |
| 06 | [开店八天](natural-days/README.md) · [网页](natural-days/index.html) | 52 | 不指定邀约目标的一次经营观察，附账目 |
| 07 | [生意串联](linked-town/README.md) · [网页](linked-town/index.html) | 30 | 电脑店和二手店、老街机与歌房相识 |
| 08 | [吃饭与筹备](neighbors-week/README.md) · [网页](neighbors-week/index.html) | 30 | 同一位居民的两种决定、甜品店与第二家店 |
| 09 | [相识三个月](town-seasons/README.md) · [网页](town-seasons/index.html) | 24 | 居民近况、饭点打包与满座缺货 |
| 10 | [久别重逢](resident-days/README.md) · [网页](resident-days/index.html) | 24 | 七位居民的步道、餐桌与日常去处 |
| 11 | [第二至第四年](resident-years/README.md) · [网页](resident-years/index.html) | 30 | 铁皮鸭、纸城灯光与后续故事，含分支取景 |
| 12 | [专属活动进场馆](resident-venues/README.md) · [网页](resident-venues/index.html) | 26 | 从同一邀约进入七类场地，核对完成条件 |
| 13 | [旧物市场](market-atelier/README.md) · [网页](market-atelier/index.html) | 28 | 九位居民的修整动作、查看摊价和回到桌面 |
| 14 | [七处同行](town-outings/README.md) · [网页](town-outings/index.html) | 38 | 步道、酒吧、餐桌、歌房、水边与球场，含三段视频 |
| 15 | [高尔夫第一轮](range-hud/README.md) · [网页](range-hud/index.html) | 9 | 保留调整过程，可与下一组对比 |
| 16 | [球场与桌边图形](range-graphics/README.md) · [网页](range-graphics/index.html) | 26 | 选杆、瞄准、落点、火锅和推杯垫 |
| 17 | [日常与经营界面](town-ui/README.md) · [网页](town-ui/index.html) | 42 | 门店、装机、持股、人际、行程和出游的前后对照 |
| 18 | [企业与报表界面](company-ui/README.md) · [网页](company-ui/index.html) | 48 | 预算、股权、收支、合同、直供、托管和工作室的前后对照 |

## 动态效果

[发条鸭走动](market-atelier/windup.mp4) · [湖边取景](town-outings/bird.mp4) · [戏扇展开](town-outings/fan.mp4) · [结伴练球](town-outings/golf.mp4) · [高尔夫图形界面](range-graphics/golf.mp4)

## 当时的运行记录

截图和视频来自 Unity 编辑器。各组使用独立存档、脚本输入、暂停或推进时钟。后期场景还预设交情、年份、片区、股权等条件。具体范围见各页说明。不同分支的现金、时间和经营数据不可直接连成一局。

下表摘自留存的 EditMode 结果。各轮筛选范围不同，包含重复用例。归档时没有再运行测试。

| 阶段 | 原始报告 | 通过 / 合计 | 失败 |
| --- | --- | ---: | ---: |
| 首店复验 | [beforeext.xml](town-1224/beforeext.xml) | 154 / 220 | 66 |
| 首店复验 | [final.xml](town-1224/final.xml) | 214 / 222 | 8 |
| 单桌经营与公园 | [final.xml](friends-next/final.xml) | 230 / 230 | 0 |
| 单桌经营与公园 | [verified.xml](friends-next/verified.xml) | 230 / 230 | 0 |
| 生意串联 | [verify.xml](linked-town/verify.xml) | 168 / 168 | 0 |
| 吃饭与筹备 | [verify.xml](neighbors-week/verify.xml) | 299 / 299 | 0 |
| 相识三个月 | [verify.xml](town-seasons/verify.xml) | 327 / 327 | 0 |
| 久别重逢 | [verify.xml](resident-days/verify.xml) | 352 / 352 | 0 |
| 第二至第四年 | [verify.xml](resident-years/verify.xml) | 377 / 377 | 0 |
| 专属活动进场馆 | [verify.xml](resident-venues/verify.xml) | 372 / 373 | 1 |
| 专属活动进场馆 | [friend-final.xml](resident-venues/friend-final.xml) | 186 / 186 | 0 |

- 开局复验最后一轮有八项未通过，详见[当时情况](town-1224/复验记录.md)与[后续逐项复查](friends-next/review.md)。之后两轮各通过 230 项。
- 场馆一轮中，陶川的后期出游在片区未开放时没有返回预期的高尔夫话题。后续的居民专项报告包含这条用例、片区限制和到场判断，186 项均通过。两次报告覆盖范围不同。
- 后续的旧物市场、球场和业务界面主要保留了实拍。上述结果不足以证明最后版本全量回归通过，也未覆盖独立包、所有分辨率、手动操作手感和长期平衡。
