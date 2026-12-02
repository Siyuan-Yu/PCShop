"""宣传片（v71，98.7 秒）情绪配乐：按画面分段作曲，每段单独定速，让重拍落在转场上。

用法：python tools/audio/render_trailer_score.py [输出wav路径]
  输出同目录会生成 mp3（需要 lameenc）。合成引擎沿用 demo_pieces.py（NumPy / SciPy，无采样音色）。

时间轴（秒，对应成片镜头）：
   0.00- 4.97  失业通知、空宿舍        安静、略带惆怅，G 大调柔和铺底
   4.97-17.10  找店、开张               希望，G 大调动机，吉他分解和弦渐进
  17.10-26.00  字幕「第一家店，攒出了第二家」到股市前  钟琴字幕、扩张、鼓点升温
  26.00-28.73  股价暴涨、众人欢呼       上行琶音，弦乐渐强
  28.73-32.30  暴跌、众人崩溃           受挫但温暖：Am7 到 Fmaj7，不用不协和音
  32.30-40.90  重整旗鼓                 稳步的律动，动机回归
  40.90-42.10  字幕「送完这单，去跑一圈」  引擎轰鸣渐强
  42.10-50.07  赛车                     摇滚（D 小调）
  50.07-58.60  足球、夺冠               摇滚（G 大调），夺冠镜头 55.63 秒上重击
  58.60-60.10  黑场换气
  60.10-71.50  恋爱                     长笛主旋律、弦乐、大提琴
  71.50-84.13  餐厅、办公室、社交        暖色律动，向终章铺垫
  84.13-95.00  湖心航拍终章              全乐队、四踩底鼓
  95.00-98.70  标题「等我解套，就请你吃饭」  G 大调长音收束，最后渐弱
"""
import sys
from pathlib import Path

import numpy as np
import soundfile as sf

sys.path.insert(0, str(Path(__file__).resolve().parent))
import demo_pieces as dp
from demo_pieces import (Mix, RATE, ep, nylon, glock, bass, strings, cello, flute, kick2, snare2, hat2, crash2,
                         tom2, brass2, dist_lead, supersaw, engine_rev, power, riser, shift, human_mix,
                         CH_A1, CH_A2, CH_B, CH_RET, MEL_A1, MEL_A2, MEL_B, MEL_RET,
                         guitar_arp, pad, bass_line, drums_pop, melody_ep, fill)

try:
    import lameenc
except ImportError:  # pragma: no cover
    lameenc = None

TOTAL = 98.7
OUT = np.zeros((int((TOTAL + 5) * RATE), 2))
LOG = []

# 混响送量降到 6 成，避免长尾堆成低频「啸声」
_orig_put = Mix.put


def _put(self, sig, at_beat, level=1.0, pan=0.0, send=.22, delay_ms=0):
    return _orig_put(self, sig, at_beat, level, pan, send * .6, delay_ms)


Mix.put = _put


def section(start, length, beats, tail=2.5, human=False):
    """一段配乐：总长刚好 length 秒、beats 拍，所以 bpm = 60 * beats / length。"""
    m = Mix(60 * beats / length, beats / 4, tail=tail)
    if human:
        human_mix(m)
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


# 1 失业：安静、略带惆怅，但是温暖（不用小调、不用低音长鸣）
def s1():
    m = section(0, 4.97, 8)
    for i, p in enumerate((55, 62, 66, 69)):  # G6/9 柔和铺底：钢琴和弦自然衰减，不用持续的合成弦乐
        m.note(ep, p, i * .06, 5, .045, -.2 + .13 * i, .4, bright=.35)
    m.note(ep, 67, .3, 2, .11, -.1, .35, bright=.6)
    m.note(ep, 71, 1.5, 2, .11, .0, .35, bright=.6)
    m.note(ep, 74, 3, 3, .12, .1, .4, bright=.6)
    m.note(nylon, 55, 0, 1, .09, -.3, .3)
    for i, p in enumerate((59, 62, 67, 62)):
        m.note(nylon, p, 4 + i * .5, .6, .07, -.2 + .1 * i, .3)
    m.note(glock, 86, 6, 1.5, .05, .3, .45)
    m.note(ep, 79, 6.5, 1.5, .10, 0, .4, bright=.7)
    m.note(ep, 83, 7, 1.5, .10, 0, .4, bright=.7)
    place(m, .055, "失业")


# 2 找店、开张：希望
def s2():
    m = section(4.97, 12.13, 20)
    guitar_arp(m, CH_A1, 0, .10)
    bass_line(m, CH_A1[1:], 0, .14)
    melody_ep(m, MEL_A1, 0, .14, 0, .7)
    for s, d, p in MEL_A1:
        if s >= 8:
            m.note(flute, p, s, d * .96, .06, .15, .3)
    drums_pop(m, 4, 1, kick_beats=(0,), snare_beats=(), hats=True, level=.4, brushes=True)
    drums_pop(m, 8, 2, kick_beats=(0, 2.5), snare_beats=(1, 3), hats=True, level=.6, brushes=True)
    # 第 5 小节：不用长音，用跳动的琶音和鼓点把情绪推向字幕
    for i in range(8):
        m.note(nylon, (62, 66, 69, 74)[i % 4] + (12 if i > 3 else 0), 16 + i * .5, .5, .08, -.2 + .08 * i, .3)
    m.note(ep, 81, 16, 2.5, .11, 0, .4, bright=.7)
    m.note(bass, 38, 16, 1.8, .17, 0, .05)
    m.note(bass, 38, 18, 1.8, .15, 0, .05)
    drums_pop(m, 16, 1, kick_beats=(0, 2), snare_beats=(1, 3), hats=True, level=.7, brushes=True)
    for i in range(4):
        m.put(snare2(.12 + .2 * i / 4), 19 + i * .25, 1, .05, .1)
    place(m, .075, "找店")


# 3 字幕与扩张：升温
def s3():
    m = section(17.10, 8.90, 16)
    for i, p in enumerate((55, 62, 66, 69)):
        m.note(ep, p, i * .05, 4, .04, -.2 + .13 * i, .4, bright=.4)
    for t, p in ((.6, 79), (2.0, 83), (3.2, 86)):
        m.note(glock, p, t, 1.4, .09, .2, .45)
    chords = shift(CH_A2[:3], 4)
    guitar_arp(m, chords, 0, .11)
    bass_line(m, chords, 0, .16)
    mel = [(s + 4, d, p) for s, d, p in MEL_A2 if s < 12]
    melody_ep(m, mel, 0, .15)
    for s, d, p in mel:
        m.note(nylon, p, s, d * .9, .05, .3, .2)
    drums_pop(m, 4, 1, kick_beats=(0, 2.5), snare_beats=(1, 3), level=.5, brushes=True)
    drums_pop(m, 8, 1, kick_beats=(0, 2), snare_beats=(1, 3), level=.7, brushes=True)
    drums_pop(m, 12, 0 + 1, kick_beats=(0, 1, 2, 3), snare_beats=(), hats=False, level=.65)
    for i in range(16):
        m.put(snare2(.08 + .3 * i / 16), 12 + i * .25, 1, .05, .1)
    for i in range(8):  # 短促的八分音符和弦，推向股市
        for p in (62, 67, 71, 74):
            m.note(ep, p, 12 + i * .5, .3, .018 + .012 * i / 7, -.2 + .13 * (p % 4), .3, bright=.9)
    place(m, .082, "扩张")


# 4 暴涨：欢呼
def s4():
    m = section(26.0, 2.73, 4, tail=2.0)
    ladder = [67, 71, 74, 79, 83, 86, 91, 95]
    for i, p in enumerate(ladder):
        lv = .07 + .05 * i / 7
        m.note(glock, p, i * .5, .6, lv, -.4 + .1 * i, .4)
        m.note(supersaw, p - 12, i * .5, .45, lv * .5, .2, .3)
    for k in range(4):
        m.put(kick2(.5), k, 1, 0, .05)
    for i in range(8):
        m.put(snare2(.12 + .28 * i / 8), 2 + i * .25, 1, .05, .15)
    m.put(crash2(.2), 0, 1, .1, .3)
    place(m, .10, "暴涨")


# 5 暴跌：受挫（温暖的小调，不用不协和音）
def s5():
    m = section(28.73, 3.57, 6, tail=2.5)
    m.put(kick2(.45), 0, 1, 0, .05)
    m.put(tom2(95, .35), 0, 1, -.1, .15)
    for i, p in enumerate((57, 60, 64, 67)):  # Am7：钢琴和弦
        m.note(ep, p, i * .05, 3.2, .06, -.2 + .13 * i, .4, bright=.45)
    m.note(bass, 33, 0, 3.5, .17, 0, .05)
    for t, p in ((.5, 79), (1.6, 76), (2.7, 72)):
        m.note(ep, p, t, 1.6, .12, .1, .4, bright=.55)
    for i, p in enumerate((53, 57, 60, 64)):  # Fmaj7，缓缓回到暖色
        m.note(ep, p, 3.2 + i * .05, 3, .055, -.2 + .13 * i, .4, bright=.45)
    for t, p in ((4.2, 67), (4.9, 72), (5.5, 76)):
        m.note(ep, p, t, 1.4, .11, -.1, .4, bright=.6)
    place(m, .075, "暴跌")


# 6 重整旗鼓：笃定
def s6():
    m = section(32.30, 8.60, 16)
    guitar_arp(m, CH_A1, 0, .09)
    bass_line(m, CH_A1[1:], 0, .14)
    melody_ep(m, MEL_RET, 0, .13, 0, .8)
    drums_pop(m, 4, 1, kick_beats=(0, 2), snare_beats=(), hats=True, level=.45, brushes=True)
    drums_pop(m, 8, 2, kick_beats=(0, 2, 3.5), snare_beats=(1, 3), hats=True, level=.65, brushes=True)
    for s, d, p in MEL_RET:
        if s >= 8:
            m.note(nylon, p, s, d * .9, .07, -.2, .3)
            m.note(glock, p + 12, s, d, .035, .3, .4)
    place(m, .085, "重整")


# 7 字幕：引擎轰鸣
def s7():
    m = section(40.90, 1.20, 2, tail=1.2)
    m.note(nylon, 67, 0, 1, .09, -.2, .3)
    m.note(nylon, 74, .5, 1, .08, .2, .3)
    for i in range(6):
        m.put(snare2(.08 + .22 * i / 6), 1 + i * .167, 1, .05, .1)
    place(m, .05, "引擎")


PROG_D = [(38, [50, 57, 62]), (34, [46, 53, 58]), (41, [53, 60, 65]), (36, [48, 55, 60])]
MEL_RACE = [(0, .5, 74), (.5, .5, 74), (1, .5, 77), (1.5, .5, 74), (2, 1, 81), (3, .5, 79), (3.5, .5, 77),
            (4, .5, 77), (4.5, .5, 77), (5, .5, 79), (5.5, .5, 77), (6, 1, 74), (7, 1, 70),
            (8, .5, 72), (8.5, .5, 72), (9, .5, 77), (9.5, .5, 72), (10, 1, 81), (11, 1, 77),
            (12, .5, 76), (12.5, .5, 79), (13, .5, 76), (13.5, .5, 72), (14, 2, 79)]


# 8a 赛车：摇滚
def s8a():
    m = section(42.10, 7.97, 20, human=True)
    gallop = [0, .5, .75, 1.5, 2, 2.5, 2.75, 3.5]
    for b in range(5):
        root, ch = PROG_D[b % 4]
        at = b * 4
        for g in gallop:
            power(m, ch, at + g, .24, .035, mute=True, gain=5.5)
        for i in range(8):
            m.note(bass, root + (12 if i in (3, 7) else 0), at + i * .5, .45, .23, 0, .03, drive=2.5)
        for k in (0, .75, 2.5, 3.25):
            m.put(kick2(.55), at + k, 1, 0, .05)
        for s in (1, 3):
            m.put(snare2(.55), at + s, 1, .05, .16)
        for i in range(8):
            m.put(hat2(.05 if i % 2 == 0 else .032), at + i * .5, 1, .25 if i % 2 else -.25, .05)
    m.put(crash2(.32), 0, 1, .1, .3)
    for s, d, p in MEL_RACE:
        m.note(dist_lead, p, 4 + s, d * .96, .10, 0, .22)
    for i in range(8):
        m.put(snare2(.15 + .3 * i / 8), 18 + i * .25, 1, .05, .15)
    place(m, .12, "赛车")


# 8b 足球、夺冠：G 大调摇滚，55.63 秒（第 13 拍）重击
PROG_G = [(43, [55, 62, 67]), (38, [50, 57, 62]), (40, [52, 59, 64]), (36, [48, 55, 60])]


def s8b():
    m = section(50.07, 8.53, 20, human=True)
    for b in range(5):
        root, ch = PROG_G[b % 4]
        at = b * 4
        for off, dur in ((0, 1.4), (1.5, 1.4), (3, 1)):
            power(m, ch, at + off, dur, .034, mute=False, gain=4.6)
        for i in range(8):
            m.note(bass, root + (12 if i % 2 else 0), at + i * .5, .45, .22, 0, .03, drive=2.5)
        notes = [ch[0] + 24, ch[1] + 24, ch[2] + 24, ch[1] + 24]
        for i in range(16):
            m.note(supersaw, notes[i % 4], at + i * .25, .22, .045 * (.6 if i % 4 == 0 else 1), -.3 + (i % 3) * .3, .25)
        for k in (0, 1, 2, 3):
            m.put(kick2(.55), at + k, 1, 0, .05)
        for s in (1, 3):
            m.put(snare2(.6), at + s, 1, .05, .18)
        for i in range(16):
            m.put(hat2(.045 if i % 2 == 0 else .03), at + i * .25, 1, .25 if i % 2 else -.25, .05)
    for s, d, p in MEL_A1:
        m.note(dist_lead, p, s, d * .96, .10, 0, .22)
        m.note(dist_lead, p + 7, s, d * .96, .055, .3, .22)
    m.put(crash2(.3), 0, 1, .1, .3)
    m.put(crash2(.38), 13, 1, 0, .3)
    for p in (67, 71, 74, 79):
        m.note(brass2, p, 13, .5, .04, 0, .2, stab=True)
    m.note(bass, 31, 13, 1.2, .26, 0, .03, drive=2.5)
    for i in range(8):
        m.put(snare2(.15 + .3 * i / 8), 18 + i * .25, 1, .05, .15)
    place(m, .125, "足球")


# 9 黑场换气
def s9():
    m = section(58.60, 1.50, 2, tail=2.5)
    for i, p in enumerate((55, 62, 67, 71)):
        m.note(ep, p, i * .05, 2.5, .04, -.2 + .13 * i, .45, bright=.35)
    m.note(ep, 79, .3, 1.8, .07, .1, .45, bright=.4)
    place(m, .035, "换气")


# 10 恋爱：温柔
def s10():
    m = section(60.10, 11.40, 16, tail=3)
    guitar_arp(m, CH_B, 0, .10, -.15)
    for start, length, bassn, voicing in CH_B:
        m.note(bass, bassn, start, 1.8, .15, 0, .05)
        m.note(bass, bassn, start + 2, 1.6, .13, 0, .05)
    melody_ep(m, MEL_B, 0, .16, 0, .9)
    for s, d, p in MEL_B:
        m.note(nylon, p, s, d * .9, .05, .3, .2)
        if s >= 8:
            m.note(flute, p, s, d * .96, .05, .1, .3)
        if s >= 12:
            m.note(glock, p + 12, s, d, .045, .3, .4)
    drums_pop(m, 4, 1, kick_beats=(0,), snare_beats=(), hats=True, level=.35, brushes=True)
    drums_pop(m, 8, 2, kick_beats=(0, 2.5), snare_beats=(1, 3), hats=True, level=.55, brushes=True)
    place(m, .08, "恋爱")


# 11 暖色律动：向终章铺垫
def s11():
    m = section(71.50, 12.63, 20)
    guitar_arp(m, CH_A2, 0, .11)
    bass_line(m, CH_A2, 0, .17)
    melody_ep(m, MEL_A2, 0, .15)
    for s, d, p in MEL_A2:
        m.note(nylon, p, s, d * .9, .06, .3, .2)
        if s >= 8:
            m.note(flute, p, s, d * .96, .07, .1, .3)
    drums_pop(m, 0, 4, kick_beats=(0, 2.5), snare_beats=(1, 3), level=.65, brushes=True)
    for i in range(8):  # 短促的八分音符和弦，推向终章
        for p in (62, 67, 71, 74):
            m.note(ep, p, 16 + i * .5, .3, .02 + .012 * i / 7, -.2 + .13 * (p % 4), .3, bright=.9)
    for i in range(16):
        m.put(snare2(.08 + .3 * i / 16), 16 + i * .25, 1, .05, .12)
    place(m, .095, "社交")


# 12 终章：全乐队
def s12():
    m = section(84.13, 10.87, 16, tail=3)
    guitar_arp(m, CH_A1, 0, .12)
    bass_line(m, CH_A1, 0, .22, "eighth")
    melody_ep(m, MEL_RET, 0, .17)
    for s, d, p in MEL_RET:
        m.note(glock, p + 12, s, d, .055, .3, .35)
        m.note(nylon, p, s, d * .9, .07, .3, .25)
        m.note(flute, p, s, d * .96, .06, .1, .3)
    # 过载电吉他：G–D–Em–C 的开放和弦（每小节三下）加十六分闷音，终章的底
    for b in range(4):
        root, ch = PROG_G[b]
        for off, dur in ((0, 1.4), (1.5, 1.4), (3, 1)):
            power(m, ch, b * 4 + off, dur, .03, mute=False, gain=4.2)
        for i in range(8):
            power(m, ch, b * 4 + i * .5, .22, .022, mute=True, gain=5)
    drums_pop(m, 0, 3, kick_beats=(0, 1, 2, 3), snare_beats=(1, 3), level=1.1, crash_first=True)
    for i in range(16):
        m.put(snare2(.12 + .32 * i / 16), 12 + i * .25, 1, .05, .15)
    m.put(crash2(.3), 0, 1, .1, .3)
    place(m, .15, "终章")


# 13 标题：收束
def s13():
    m = section(95.00, 3.70, 8, tail=3.5)
    for i, p in enumerate((55, 59, 62, 67, 71)):  # 钢琴和弦自然衰减收尾，不用持续的合成弦乐和铜管
        m.note(ep, p, i * .05, 6, .075, -.3 + .15 * i, .4, bright=.5)
    for i, p in enumerate((67, 71, 74, 79)):
        m.note(nylon, p, i * .25, .8, .07, -.3 + .2 * i, .3)
    m.note(ep, 83, 0, 3, .17, 0, .4)
    m.note(ep, 79, 2, 6, .14, 0, .4)
    m.note(glock, 91, 0, 3, .06, .3, .4)
    m.note(bass, 43, 0, 2.5, .22, 0, .05)
    m.put(crash2(.3), 0, 1, 0, .35)
    m.put(kick2(.55), 0, 1, 0, .04)
    place(m, .14, "收束")


def main():
    out_wav = Path(sys.argv[1]) if len(sys.argv) > 1 else Path("trailer_score.wav")
    for f in (s1, s2, s3, s4, s5, s6, s7, s8a, s8b, s9, s10, s11, s12, s13):
        f()
    music = OUT[:int(TOTAL * RATE)].copy()
    from scipy.signal import butter, lfilter
    hb, ha = butter(2, 60 / (RATE / 2), btype="high")  # 去掉 60 Hz 以下的隆隆声
    for ch in (0, 1):
        music[:, ch] = lfilter(hb, ha, music[:, ch])
    fade = int(1.8 * RATE)
    music[-fade:] *= np.linspace(1, 0, fade)[:, None] ** 1.5
    music = np.tanh(music)
    music *= .93 / np.abs(music).max()

    import render_trailer_sfx
    sfx = render_trailer_sfx.build(TOTAL)
    full = np.tanh(music * .8 + sfx)
    full *= .93 / np.abs(full).max()

    def to_pcm(x):
        return (x * 32767).astype("<i2")

    def write_mp3(path, pcm):
        if lameenc is None:
            return
        e = lameenc.Encoder()
        e.set_bit_rate(256)
        e.set_in_sample_rate(RATE)
        e.set_channels(2)
        e.set_quality(2)
        path.write_bytes(e.encode(pcm.tobytes()) + e.flush())

    music_wav = out_wav.with_name(out_wav.stem + "_music.wav")
    sf.write(str(music_wav), to_pcm(music), RATE, subtype="PCM_16")
    sf.write(str(out_wav), to_pcm(full), RATE, subtype="PCM_16")
    write_mp3(music_wav.with_suffix(".mp3"), to_pcm(music))
    write_mp3(out_wav.with_suffix(".mp3"), to_pcm(full))
    for start, length, rms, name in LOG:
        print(f"{start:6.2f}s {length:5.2f}s  rms={rms:.3f}  {name}")
    print("总长", full.shape[0] / RATE, "峰值", np.abs(full).max(), "配乐 RMS", np.sqrt((music ** 2).mean()),
          "含音效 RMS", np.sqrt((full ** 2).mean()))


if __name__ == "__main__":
    main()
