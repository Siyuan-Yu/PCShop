# 开场 CG 配乐说明

## 为什么重做

- 开场 CG（`Assets/StreamingAssets/Opening/OpeningCg.mp4`，32.5 秒）原来的音轨是影片自带的、很轻的环境声和零散音高（RMS 约 0.016，主要音高落在 D、A、C），和游戏内配乐没有关系。
- 点“新游戏”后：主菜单曲 `Opening` 静音，CG 播放自带音轨，CG 结束后进入角色创建，这时 `GameController.Music.cs` 的选曲规则是“没有 Session 就放 `Opening`”，之后才是 `Business` / `Evening`。所以 CG 结尾和随后进来的 G 大调、100 BPM 主菜单曲直接对不上，而且 CG 的响度比游戏配乐小一大截。

## 新配乐

- 生成脚本：`tools/audio/render_opening_cg_score.py`（合成引擎沿用 `demo_pieces.py`，音效取自 `Assets/Resources/Sfx`）。
- 做法与宣传片配乐一致：按镜头分段，每段按“总长 = 镜头长度”反推速度，让重拍落在镜头转场上。
- 全程使用游戏的“小店动机”（D-G-B），情绪从冷到暖：

| 时间 | 画面 | 音乐 |
| --- | --- | --- |
| 0–3 秒 | 深夜办公室、双屏代码 | E 小调柔和琶音（钢琴），敲键盘声 |
| 3–8 秒 | 客户续约失败、交付停止 | Am9 到 Cmaj7，缓慢；提示音、错误提示音 |
| 8–14 秒 | 空办公室、HR 出现 | Em 到 Am7，动机只出现碎片，留白 |
| 14–19 秒 | 岗位撤销通知、纸箱与手机 | Fmaj7 下行；17 秒纸箱处转暖，尼龙吉他进入；纸张滑动、纸箱落地声 |
| 19–25 秒 | 公交车窗外的城市 | 转入 G 大调，动机第一次完整出现，低音和刷子鼓进入 |
| 25–29 秒 | 钱包、钥匙、通知单 | 回顾，钟琴点出钥匙，硬币声 |
| 29–32.5 秒 | 出租屋 | 动机 D-G-B 落到 G6/9 长音，开门声，之后渐弱，衔接 `Opening.ogg` |

- 约束沿用之前的听感反馈：不用不协和音、不用持续的合成弦乐和低频长鸣、不用氛围型环境声。
- 响度按游戏内配乐对齐：影片音轨按“音效音量”播放，主菜单曲按“音乐音量”（默认 0.52）播放，所以影片 RMS 取约 0.08（游戏内曲子文件 RMS 约 0.108）。

## 复现

```
python tools/audio/render_opening_cg_score.py <输出目录>/cg_score.wav
ffmpeg -i <原视频>.mp4 -i cg_score.wav -map 0:v -map 1:a -c:v copy -c:a aac -b:a 160k -ar 44100 -shortest OpeningCg.mp4
```

视频画面不重编码（`-c:v copy`），只替换音轨。原版视频保存在 git 历史里，需要时 `git checkout <旧提交> -- Assets/StreamingAssets/Opening/OpeningCg.mp4` 即可取回。

## 局限

- 全部是代码合成，没有真人演奏和采样音色；本地只做了频谱和响度检查，听感需要人耳验收。
- 角色创建界面仍然是 `Opening.ogg` 从头淡入（1.3 秒），两者靠同调、同动机、相近速度（CG 结尾约 103 BPM，主菜单曲 100 BPM）衔接，没有做节拍级的无缝对齐。
