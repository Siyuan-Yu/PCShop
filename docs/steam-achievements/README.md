# Steam 成就

首发做 100 个成就，按 10 条玩法线组织。容易档覆盖第一次成功操作，进阶档覆盖稳定经营和专门玩法，稀有档覆盖多门店规模、品牌履约、赛季总冠军等长期目标。当前为 36 个容易、36 个进阶、28 个稀有。Steam 显示的稀有标记来自实际解锁率。未通过限额审核的游戏初始上限为 100 个。 [Steamworks 成就指南](https://partner.steamgames.com/doc/features/achievements/ach_guide)

- [首发成就明细](首发成就明细.md)记录全部 100 个中文名称、难度、达成条件和 Steam API 名。每个名称链接到对应徽章。
- [徽章总览](徽章总览.png)和 `icons/` 中的 200 张 PNG 使用现有的功能图标、商品图集和场馆图集。深棕边框和暖纸色沿用游戏面板。彩色版的 1、2、3 枚菱形分别代表容易、进阶和稀有，锁定图为同构图灰度版。源图来自游戏当前资源，导出的 Steam 徽章位于发布资源目录外。
- [定义 CSV](achievements-definitions.csv)和[八语文案 CSV](achievements-localization.csv)与运行时 API 名一致。文案采用游戏内的简中、繁中、英语、日语、韩语、西班牙语、巴西葡语和法语。

## 游戏内解锁

「我的 → 个人资料 → 查看成就」显示本存档的进度。普通版从真实成交、任务、营业状态、比赛结果等数据判断成就。离线游玩正常完成游戏内解锁，并随存档记录。旧存档会补认有账目、赛季记录或持久状态可查证的条件。地铁抵达、在家睡满八小时、捏脸确认、宠物互动和弹珠机或德扑结算等依赖动作结果的项目，从本次更新起记录。试玩版和独立验收档不会推进正式成就。通过作弊工具改动进度的存档暂停成就解锁和 Steam 补传。

不同存档各自计算达成条件。Steam 收到的解锁按 Steam 账号累计。加载其他存档时不会重置 Steam 成就。已知解锁先在游戏中记录，Steam 连接建立后批量提交，收到成功回调后确认。暂时提交失败时会重试。 [Steamworks 成就 API](https://partner.steamgames.com/doc/api/ISteamUserStats)

## Steam 后台配置

1. 在 Steamworks 该游戏的成就管理中启用 CSV 中的八种语言。将定义 CSV、文案 CSV 和 `icons/` 下的 PNG 一起导入 Base Game 成就，检查待保存预览，再发布应用设置。各成就由客户端按 API 名解锁。 [Steamworks 批量导入格式](https://partner.steamgames.com/doc/features/achievements/ach_guide#bulk-import-export)
2. 在 `Assets/Resources/SteamAchievementsAppId.txt` 填写该游戏的正式 Steam App ID。仓库初始值为 `0`，此时只启用游戏内成就。Windows 64 位版本会校验 Steam 客户端返回的 App ID。通过 Steam 启动时由客户端提供启动上下文。本地联调所需的 `steam_appid.txt` 只放在本地播放器旁。 [Steam API 初始化](https://partner.steamgames.com/doc/api/steam_api)
3. 拥有该 App ID 授权的 Steam 账号可在测试分支验证实际解锁、覆盖层通知和离线恢复。发布前核对后台显示的名称、图标和数量。Steam 管理后台状态与玩家实际解锁率仍待正式 App ID 联调。

## 重新导出

更新 `AchievementCatalog.cs` 或成就文案目录后，在项目根目录运行 `py tools/export_steam_achievements.py`。脚本依赖 Pillow，会根据同一份运行时定义与本地化目录重导出总表、两个 CSV 和图标。

Windows 插件使用 Valve 签名的 Steamworks SDK 1.65 可再分发库。已核对 Authenticode 签名和 SHA-256 `E6D9BAFB9A41E42FBA7B21553DB49F8719027AF3F0DEB23FF86CFC44D60E776D`。文件来自 Steamworks.NET 标签 `2025.165.0` 所指提交 `ea51b029a5dbcb47a99d3c1fac930b811672ed32`。 [Valve SDK 说明](https://partner.steamgames.com/doc/sdk) · [固定版本分发文件](https://github.com/rlabrecque/Steamworks.NET/tree/ea51b029a5dbcb47a99d3c1fac930b811672ed32/com.rlabrecque.steamworks.net/Plugins)
