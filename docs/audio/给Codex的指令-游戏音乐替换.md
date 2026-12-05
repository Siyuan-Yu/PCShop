# 给 Codex：游戏音乐替换与提示音乐接入

以下为 2026-12-02 的接入记录。当前循环配乐使用采样音源，重渲染方式见 [音乐来源台账](音乐来源台账.md#重渲染循环配乐)。

## 现状（已完成，不用再做）

- 新配乐已经放进仓库，**文件名沿用旧的曲名**，所以 `GameController.Music.cs` 的选曲逻辑不改也能直接播新曲：
  `Assets/Resources/ShopMusic/{Opening, Business, Expansion, Expo, Evening, Circuit, Arcade, CardRoom, Fairground, Lakeside, Court}.ogg`
- 旧的 11 个 `.wav`（22.05 kHz 单声道）和 `tools/audio/render_shop_music.py` 已删除。新文件是 **44.1 kHz 立体声 Ogg Vorbis**，`.meta` 已写好（CompressedInMemory、Vorbis、不强制单声道）。
- 4 个一次性提示音乐放在 `Assets/Resources/ShopMusic/Stingers/`，**还没有任何代码播放它们**，这是你要做的主要工作。
- 所有曲子共用一条主旋律（G 大调，D-G-B 三音起手，节奏 1-1-1.5-0.5 拍），各场景只换乐器、速度、和声和节奏。不要改旋律，不要手改音频。
- 生成脚本：`tools/audio/render_game_music.py`（合成引擎在 `demo_pieces.py`）。来源与合规见 `docs/audio/音乐来源与合规规范.md`、`docs/audio/音乐来源台账.md`。

## 曲目与触发（和现有 `UpdateMusic` 一致）

| 曲名 | 触发 | 速度 | 时长 | 说明 |
|---|---|---|---|---|
| Opening | 主菜单、无 Session | 100 | 76.8 秒 | 主题曲 |
| Business | 白天（07:00 到 20:00）、只有 1 家店 | 92 | 83.5 秒 | 轻快 |
| Expansion | 白天、多家店 | 92 | 83.5 秒 | 与 Business **长度、和声完全相同**，现有按 `timeSamples` 切换的代码继续有效 |
| Expo | `BrandExpoExclusive` | 112 | 68.6 秒 | 四踩底鼓、铜管点缀 |
| Evening | 20:00 到 07:00 | 76 | 50.5 秒 | 安静 |
| Circuit | `Session.Racing` | 150 | 51.2 秒 | 摇滚，响度比其他曲高一档 |
| Court | 篮球、足球点球 | 126 | 61.0 秒 | 摇滚加铜管 |
| Arcade | 钢珠、抓娃娃 | 120 | 64.0 秒 | 俏皮 |
| CardRoom | 扑克、台球 | 84 | 68.6 秒 | 爵士 |
| Fairground | 游乐场 | 126（3/4 拍） | 68.6 秒 | 圆舞曲 |
| Lakeside | 钓鱼、划船 | 72 | 53.3 秒 | 舒缓 |

所有循环曲首尾已经无缝折叠（混响尾巴叠回开头），Ogg 本身无间隙，所以**不要**在代码里给循环加淡出或空隙。

## 任务 1：确认导入和循环正常

1. 在 Unity 里确认 15 个 `.ogg` 都导入成功、没有警告，`Resources.Load<AudioClip>("ShopMusic/Opening")` 等都能取到。
2. 确认 `_music.loop = true` 的循环在接缝处没有咔哒声（`NewMusicSource` 已经是 loop）。
3. 确认 Business ↔ Expansion 切换时 `next.timeSamples = _music.timeSamples % clip.samples` 仍然合理（两首都是 83.5 秒、相同采样数）。
4. 内存：每首 CompressedInMemory，约 1.1 到 2 MB 压缩体积，不用特别处理。如果发现主菜单首帧卡顿，把 `Opening.ogg.meta` 的 `loadInBackground` 改为 1。
5. 默认音乐音量 `MusicVolume = .52`。新曲整体比旧曲响约 15%，赛车和球场约响 1.5 倍（刻意更激情）。如果实机听着盖过音效，**调 `MusicVolume` 默认值或在 `UpdateMusic` 里按曲名乘一个增益**（比如 Circuit、Court 乘 0.8），不要重新渲染音频。

## 任务 2：接入提示音乐（Stingers）

新增一个小类（建议 `GameController.MusicStinger.cs`，partial 到 `GameController`，或独立的 `MusicStingers` 静态类，风格跟 `SoundFx` 一致）：

- `PlayStinger(string name)`：`Resources.Load<AudioClip>("ShopMusic/Stingers/" + name)`，用**独立的 AudioSource**（不要用 `_music` 和 `_outgoingMusic`），`loop = false`，音量 = `MusicVolume`（音乐音量设置为 0 时不播）。
- **闪避**：播放时把循环配乐压到原来的 35%，0.3 秒压下去，提示结束后 1.2 秒恢复。实现方式：在 `UpdateMusic` 里的 `gain` 再乘一个 `_stingerDuck`（1 → .35 → 1）。
- **不打断**：`SceneControlsMusic`（歌房、开场、约会旋律）期间、游戏结束、`MusicVolume <= 0` 时不播。
- **冷却**：同一个提示 20 秒内不重复；有提示在播时，新触发的低优先级提示丢弃（优先级：Champion > ShopOpen > StockDown = StockUp）。
- 自动测试（批处理）下不出声，跟 `SoundFx.Play` 一样用 `Application.isBatchMode` 判断。

| 提示 | 文件 | 时长 | 建议触发（请在代码里找对应的事件，找不到就停下来问我） |
|---|---|---|---|
| `Stinger_Champion` | Stingers/Stinger_Champion | 约 7 秒 | 赛车夺冠、足球点球赛或篮球挑战的夺冠结算 |
| `Stinger_ShopOpen` | Stingers/Stinger_ShopOpen | 约 5.5 秒 | 新店开张（首家店和后续每家店） |
| `Stinger_StockUp` | Stingers/Stinger_StockUp | 约 5 秒 | 股市出现大涨（看 `GameSession.StockMarket.cs`，只在全局大盘或持仓大涨触发，不要每次涨都响） |
| `Stinger_StockDown` | Stingers/Stinger_StockDown | 约 10 秒 | 股市大跌，同上，且仅在玩家有持仓时触发 |

不要把提示音乐放进 `SoundFx` 的 `Sfx` 枚举：它们是预渲染文件，不是程序合成。

## 任务 3：测试

只加一个轻量 EditMode 测试类（不要跑完整套 EditMode）：

1. 断言 `GameController.Music.cs` 和 `GameUi.LeisureGames.cs` 里用到的每个曲名（Opening、Business、Expansion、Expo、Evening、Circuit、Arcade、CardRoom、Fairground、Lakeside、Court）都能 `Resources.Load` 到，且 `clip.channels == 2`、`clip.frequency == 44100`、`clip.length` 在 45 到 90 秒之间。
2. 4 个提示音乐都存在，长度在 3 到 12 秒之间。
3. Business 和 Expansion 的 `samples` 相等。
4. 只跑这个测试类，确认编译通过即可。

## 任务 4：文档

- 在 `docs/171-art-experiment-handoff-2026-11-30.md` 里「配乐」那一行补上：「11 首循环配乐加 4 个提示音乐，共用同一条主旋律；音乐制作工具改为 `tools/audio/render_game_music.py`」。（我已经把工具链接改好，你补文字和提示音乐接入后的行为描述。）
- 提示音乐接入后，在同一文档的音频小节记一句触发条件和闪避规则。

## 宣传片配乐（不进游戏，给宣传片剪辑用）

文件在 `docs/audio/宣传片/`：

- `宣传片-从这间小店开始-1分30.mp3`，96 BPM，每小节 2.5 秒。提示点：

| 时间 | 段落 | 画面建议 |
|---|---|---|
| 0:00 到 0:10 | 引子（电钢琴主旋律 + 吉他分解） | 小店外景、清晨、开门 |
| 0:10 到 0:20 | 主歌（加入贝斯、刷子鼓） | 日常经营、顾客进店 |
| 0:20 到 0:30 | 桥段（长笛接旋律，鼓减弱） | 特色玩法、钓鱼、湖边等安静场景 |
| 0:30 到 0:40 | 抬升（旋律回到主题） | 扩张、多家店、员工 |
| 0:40 到 0:50 | 律动（八分贝斯、鼓加密） | 股市、直播间等快节奏 |
| 0:50 到 1:00 | 铺垫（弦乐颤弓、军鼓滚奏、上升音效） | 赛车、足球、高潮预告 |
| 1:00 到 1:20 | 副歌（全编制、镲） | 标题、最燃的镜头 |
| 1:20 到 1:30 | 收束，1:27.5 落最后一个和弦 | Logo 和发售信息 |

- `主题曲-从这间小店开始.mp3`：41.9 秒，主题曲完整版，可做商店页视频、片头。

## 不要做的事

- 不要用 AI 工具再生成或改写音频文件；要改音乐，改 `tools/audio/` 里的乐谱再跑脚本，并在 `docs/audio/音乐来源台账.md` 登记。重跑会让输出有细微差异（鼓和镲的噪声部分），改动前先确认。
- 不要把旋律候选的 `.wav` 或试听 `.mp3` 提交进仓库。
- 不要引入别的音乐资源（素材站、AI 平台下载）而不经过台账登记。
- 不要跑完整套 EditMode，只确保编译，加的测试类单独跑。
