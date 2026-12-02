"""开场 CG（OpeningCg.mp4，32.5 秒）配乐：按画面分段作曲，结尾落在 G 大调「小店动机」，
接上角色创建界面播放的主菜单曲 Opening.ogg（G 大调，100 BPM）和之后的 Business / Evening。

用法：python tools/audio/render_opening_cg_score.py [输出wav路径]
  同目录生成 mp3。合成引擎沿用 demo_pieces.py；音效取自 Assets/Resources/Sfx。
  把 wav 合到视频：见 docs/audio/开场CG配乐说明.md。

时间轴（秒，对应影片镜头）：
   0.00- 3.00  深夜办公室、双屏代码       安静，E 小调柔和琶音（钢琴）
   3.00- 8.00  「客户续约」未续约、交付停止   Am9 到 Cmaj7，缓慢，不用不协和音
   8.00-14.00  空办公室、HR 出现            Em 到 Am7，动机碎片，留白
  14.00-19.00  岗位撤销通知、纸箱和手机       Fmaj7 下行，17 秒纸箱处转暖，尼龙吉他进入
  19.00-25.00  公交车窗外的城市              转入 G 大调，动机第一次完整出现，加低音和刷子鼓
  25.00-29.00  钱包、钥匙、通知单            回顾，钟琴点出钥匙，动机放慢
  29.00-32.50  出租屋                        动机 D-G-B 落到 G6/9 长音，接 Opening.ogg
"""
import sys
from pathlib import Path

import numpy as np
import soundfile as sf

sys.path.insert(0, str(Path(__file__).resolve().parent))
import demo_pieces as dp
from demo_pieces import (Mix, RATE, ep, nylon, glock, bass, flute, shift,
                         CH_A1, MEL_A1, guitar_arp, bass_line, drums_pop, melody_ep)

try:
    import lameenc
except ImportError:  # pragma: no cover
    lameenc = None

TOTAL = 32.5
OUT = np.zeros((int((TOTAL + 5) * RATE), 2))
LOG = []

_orig_put = Mix.put


def _put(self, sig, at_beat, level=1.0, pan=0.0, send=.22, delay_ms=0):
    return _orig_put(self, sig, at_beat, level, pan, send * .6, delay_ms)


Mix.put = _put


def section(start, length, beats, tail=2.5):
    m = Mix(60 * beats / length, beats / 4, tail=tail)
    m._start, m._len = start, length
    return m


def place(m, rms, name=""):
    pcm = m.render(fade=0, target_rms=.1).astype(np.float64) / 32768
    n = int(m._len * RATE)
    cur = np.sqrt((pcm[:n] ** 2).mean())
    pcm *= rms / max(cur, 1e-6)
    s = int(m._start * RATE)
    OUT[s:s + pcm.shape[0]] += pcm[:OUT.shape[0] - s]
    LOG.append((m._start, m._len, rms, name))


def trim(items, limit):
    """只留起拍早于 limit 的音，并把超出的时值截短。"""
    out = []
    for it in items:
        if it[0] < limit:
            out.append((it[0], min(it[1], limit - it[0])) + tuple(it[2:]))
    return out


# 1 深夜办公室：E 小调琶音，轻
def s1():
    m = section(0, 3.0, 4)
    for i, p in enumerate((52, 59, 64, 67, 71)):
        m.note(ep, p, i * .55, 3.2, .10, -.2 + .1 * i, .4, bright=.4)
    m.note(nylon, 40, 0, 1.5, .08, -.3, .3)
    place(m, .040, "深夜办公室")


# 2 客户续约失败：Am9 → Cmaj7，缓慢
def s2():
    m = section(3.0, 5.0, 8)
    for i, p in enumerate((45, 57, 60, 64, 67)):
        m.note(ep, p, i * .12, 4, .09, -.2 + .1 * i, .4, bright=.4)
    for i, p in enumerate((48, 55, 59, 64, 67)):
        m.note(ep, p, 4 + i * .12, 4, .09, -.2 + .1 * i, .4, bright=.4)
    for s, d, p in ((1.0, 1.0, 76), (2.0, 1.5, 74), (3.5, .5, 72), (5.0, 1.0, 71), (6.0, 1.5, 69), (7.5, .5, 67)):
        m.note(ep, p, s, d, .11, .1, .35, bright=.6)
    place(m, .048, "续约失败")


# 3 空办公室、HR：Em → Am7，动机碎片（D-G 之后不落到 B，留白）
def s3():
    m = section(8.0, 6.0, 8)
    chords = [(0, 4, 40, [55, 59, 64]), (4, 4, 45, [57, 60, 64, 67])]
    guitar_arp(m, chords, 0, .07, -.25)
    for s, d, p in ((.5, 1, 74), (1.5, 1.5, 79), (3, 1, 76), (4.5, 1, 72), (5.5, 1, 76), (6.5, 1.5, 74)):
        m.note(ep, p, s, d * .96, .12, .05, .35, bright=.55)
    m.note(bass, 40, 0, 3.6, .09, 0, .05)
    m.note(bass, 45, 4, 3.6, .09, 0, .05)
    place(m, .046, "空办公室")


# 4 岗位撤销通知（0 到 3 秒）→ 纸箱、手机（3 秒后转暖）
def s4():
    m = section(14.0, 5.0, 8)
    for i, p in enumerate((41, 53, 57, 60, 64)):  # Fmaj7
        m.note(ep, p, i * .1, 3.8, .09, -.2 + .1 * i, .4, bright=.4)
    for s, d, p in ((.5, 1, 84), (1.5, 1, 81), (2.5, 1.5, 79)):
        m.note(ep, p, s, d, .10, .1, .35, bright=.5)
    chords = [(4, 2, 40, [55, 60, 64]), (6, 2, 43, [55, 59, 62, 67])]  # C/E → G
    guitar_arp(m, chords, 0, .085, -.25)
    for s, d, p in ((4.5, 1, 74), (5.5, 1, 76), (6.5, 1.5, 79)):
        m.note(ep, p, s, d, .11, .05, .35, bright=.6)
    place(m, .050, "撤销通知、纸箱")


# 5 公交：动机第一次完整出现（G 大调，100 BPM）
def s5():
    m = section(19.0, 6.0, 10)
    chords = trim(CH_A1, 10)
    guitar_arp(m, chords, 0, .105)
    bass_line(m, chords, 0, .13)
    melody_ep(m, trim(MEL_A1, 10), 0, .15)
    drums_pop(m, 0, 2, (0, 2), (1, 3), True, .35, True)
    place(m, .070, "公交")


# 6 钱包、钥匙：回顾，钟琴点出钥匙
def s6():
    m = section(25.0, 4.0, 6)
    chords = [(0, 3, 40, [55, 59, 62, 64]), (3, 3, 47, [57, 62, 66])]  # Em7 → D/F#（接动机里的和声）
    guitar_arp(m, chords, 0, .08, -.25)
    m.note(glock, 91, .4, 1.5, .07, .3, .4)
    m.note(glock, 86, 1.0, 1.5, .06, .3, .4)
    for s, d, p in ((0, 1.5, 83), (1.5, .5, 81), (2, 2, 79), (4, 1.5, 78), (5.5, .5, 79)):
        m.note(ep, p, s, d * .96, .12, .05, .35, bright=.6)
    m.note(bass, 40, 0, 2.8, .10, 0, .05)
    m.note(bass, 47, 3, 2.8, .10, 0, .05)
    place(m, .060, "钱包钥匙")


# 7 出租屋：D-G-B 落到 G6/9 长音，温暖收束
def s7():
    m = section(29.0, 3.5, 6, tail=3.0)
    for s, d, p in ((0, 1, 74), (1, 1, 79), (2, 2.4, 83)):
        m.note(ep, p, s, d, .15, .05, .35, bright=.65)
    guitar_arp(m, [(0, 4, 43, [59, 62, 67])], 0, .09, -.25)
    for i, p in enumerate((55, 62, 67, 71, 74)):  # G6/9
        m.note(ep, p, 4 + i * .08, 6, .09, -.2 + .1 * i, .4, bright=.55)
    m.note(glock, 86, 4.0, 2, .06, .3, .45)
    m.note(glock, 91, 4.5, 2, .05, .3, .45)
    m.note(bass, 43, 0, 3.8, .12, 0, .05)
    m.note(bass, 43, 4, 4, .12, 0, .05)
    place(m, .075, "出租屋")


# ---------- 音效：游戏自带音效，克制地点缀 ----------
def sfx_track():
    import render_trailer_sfx as ts
    T = ts.Track(TOTAL + 5)
    rng = T.rng
    t = .35
    while t < 2.9:  # 敲键盘
        T.sfx("Click", t, rng.uniform(.06, .12), rng.uniform(-.3, .3))
        t += rng.uniform(.12, .32)
    T.sfx("Notification", 3.0, .30)
    T.sfx("Error", 5.1, .22)
    T.sfx("PopupAlert", 6.2, .20)
    paper = ts._bp(rng.standard_normal(int(.55 * RATE)), 1500, 7000)
    paper *= np.hanning(paper.size) * .35
    T.add(paper, 14.1, .5)  # 通知单滑到桌面
    T.sfx("ParcelDrop", 17.1, .30)
    T.sfx("Coin", 26.0, .22)
    T.sfx("DoorOpen", 29.1, .30)
    return T.buf[:int(TOTAL * RATE)]


def main():
    out_wav = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("opening_cg_score.wav")
    for f in (s1, s2, s3, s4, s5, s6, s7):
        f()
    music = OUT[:int(TOTAL * RATE)].copy()
    from scipy.signal import butter, lfilter
    hb, ha = butter(2, 60 / (RATE / 2), btype="high")
    for ch in (0, 1):
        music[:, ch] = lfilter(hb, ha, music[:, ch])
    fade_in = int(.25 * RATE)
    music[:fade_in] *= np.linspace(0, 1, fade_in)[:, None]
    fade = int(1.2 * RATE)
    music[-fade:] *= np.linspace(1, 0, fade)[:, None] ** 1.5
    music = np.tanh(music)
    music *= .85 / np.abs(music).max()
    full = np.tanh(music * .85 + sfx_track())
    # 响度对齐游戏内配乐：影片音轨按音效音量播放，主菜单曲按音乐音量（默认 .52）播放，所以影片取 RMS≈.08
    scale = .08 / np.sqrt((full ** 2).mean())
    full *= scale
    music *= scale
    assert np.abs(full).max() < .95

    def to_pcm(x):
        return (x * 32767).astype("<i2")

    sf.write(str(out_wav), to_pcm(full), RATE, subtype="PCM_16")
    music_wav = out_wav.with_name(out_wav.stem + "_music.wav")
    sf.write(str(music_wav), to_pcm(music), RATE, subtype="PCM_16")
    if lameenc is not None:
        for p, x in ((out_wav.with_suffix(".mp3"), full), (music_wav.with_suffix(".mp3"), music)):
            e = lameenc.Encoder()
            e.set_bit_rate(192)
            e.set_in_sample_rate(RATE)
            e.set_channels(2)
            e.set_quality(2)
            p.write_bytes(e.encode(to_pcm(x).tobytes()) + e.flush())
    for start, length, rms, name in LOG:
        print(f"{start:6.2f}s {length:5.2f}s  rms={rms:.3f}  {name}")
    print("总长", full.shape[0] / RATE, "峰值", np.abs(full).max(), "RMS", np.sqrt((full ** 2).mean()))


if __name__ == "__main__":
    main()
