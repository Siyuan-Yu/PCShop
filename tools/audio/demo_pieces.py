"""PCShop 配乐试听样曲（主题曲、宣传片 1:30、赛车、球场、夜晚、湖畔、提示音乐）。

重要：旋律和编曲由 AI 写成，音色由代码合成（吉他、电吉他、弦乐、铜管、大提琴、长笛、鼓等的简化模拟）。
只用来试听、定方向、给作曲人和 AI 工具做参考，不是成品，也不能直接当版权基础。
真人作曲和合规流程见 docs/audio/音乐来源与合规规范.md。

规避的套路：赛车和球场没有用「跺脚拍手」节奏、七国军队式 riff、冠军联赛式管弦合唱、洛奇式铜管、
福克斯式号角、奥运号角、贝多芬命运式 3 短 1 长动机。和弦进行是通用进行，不构成保护对象，旋律是原创的。

运行：python tools/audio/demo_pieces.py   需要 NumPy、SciPy，lameenc（可选，用于输出 mp3）
输出：docs/audio/试听样曲/
"""
from pathlib import Path
import wave
import numpy as np
from scipy.signal import butter, lfilter, fftconvolve

try:
    import lameenc
except ImportError:  # pragma: no cover
    lameenc = None

DEST = Path(__file__).resolve().parents[2] / "docs/audio/试听样曲"
RATE = 44100
RNG = np.random.default_rng(2026)


def mtof(m):
    return 440.0 * 2 ** ((m - 69) / 12)


_filters = {}


def lowpass(x, fc, order=2):
    key = (fc, order)
    if key not in _filters:
        _filters[key] = butter(order, min(.99, fc / (RATE / 2)), btype="low")
    b, a = _filters[key]
    return lfilter(b, a, x)


def tt(dur):
    return np.arange(int(dur * RATE)) / RATE


def release_env(t, dur_s, rel):
    return np.exp(-np.maximum(0, t - dur_s) / rel * 3)


# ---------------- 乐器 ----------------
def ep(f, d, bright=1.0):
    t = tt(d + .7)
    idx = 1.6 * bright * np.exp(-3.2 * t) + .25
    x = np.sin(2 * np.pi * f * t + idx * np.sin(2 * np.pi * f * t)) + .22 * np.sin(8 * np.pi * f * t) * np.exp(-9 * t)
    return x * np.minimum(1, t / .006) * np.exp(-1.5 * t) * release_env(t, d, .12)


def nylon(f, d):
    t = tt(d + .6)
    x = np.zeros_like(t)
    for k in range(1, 13):
        if f * k > 9000:
            break
        x += (1 / k ** 1.15) * np.sin(2 * np.pi * f * k * t * (1 + .0002 * k * k)) * np.exp(-(2.4 + .85 * k) * t)
    click = RNG.uniform(-1, 1, t.size) * np.exp(-t * 450) * .25
    return (x + lowpass(click, 3000)) * np.minimum(1, t / .002) * release_env(t, d, .1)


def clean_gtr(f, d):
    return nylon(f, d) * 1.2


def glock(f, d):
    t = tt(d + .8)
    x = np.sin(2 * np.pi * f * t) + .5 * np.sin(2 * np.pi * f * 2.76 * t) * np.exp(-6 * t) + .25 * np.sin(2 * np.pi * f * 5.4 * t) * np.exp(-10 * t)
    return x * np.exp(-3.3 * t) * np.minimum(1, t / .002)


def bass(f, d, drive=.0):
    t = tt(d + .3)
    x = np.sin(2 * np.pi * f * t) + .35 * np.sin(4 * np.pi * f * t) * np.exp(-4 * t) + .1 * np.sin(6 * np.pi * f * t)
    if drive:
        x = np.tanh(x * (1 + drive)) / np.tanh(1 + drive)
    return x * np.minimum(1, t / .008) * np.exp(-2.0 * t) * release_env(t, d, .08)


def saw(f, t, nh=14, detune=0.0):
    x = np.zeros_like(t)
    for k in range(1, nh + 1):
        if f * k > 12000:
            break
        x += np.sin(2 * np.pi * f * (1 + detune) * k * t) / k
    return x


def strings(f, d, attack=.3, lp=2600, tremolo=False):
    t = tt(d + .7)
    vib = 1 + .0015 * np.sin(2 * np.pi * 5.2 * t) * np.minimum(1, t / .6)
    x = saw(f, t * vib, 8, 0) * .62 + saw(f, t * vib, 8, .0012) * .38
    x = lowpass(x, lp)
    e = np.minimum(1, t / attack) * release_env(t, d, .4)
    if tremolo:
        e *= .7 + .3 * np.sin(2 * np.pi * 14 * t)
    return x * e


def cello(f, d):
    t = tt(d + .8)
    vib = 1 + .005 * np.sin(2 * np.pi * 5.6 * t) * np.minimum(1, np.maximum(0, t - .2) / .5)
    x = lowpass(saw(f, t * vib, 12), 1500) * 1.4
    return x * np.minimum(1, t / .14) * release_env(t, d, .3) * (.85 + .15 * np.exp(-t))


def flute(f, d):
    t = tt(d + .5)
    vib = 1 + .004 * np.sin(2 * np.pi * 5.0 * t) * np.minimum(1, t / .4)
    x = np.sin(2 * np.pi * f * t * vib) + .1 * np.sin(4 * np.pi * f * t * vib) + .25 * lowpass(RNG.uniform(-1, 1, t.size), 4500) * .08
    return x * np.minimum(1, t / .07) * release_env(t, d, .12)


def brass(f, d, stab=False):
    t = tt(d + .3)
    x = lowpass(saw(f, t, 16) + saw(f, t, 16, .003), 2600) * .8
    att = .02 if stab else .07
    e = np.minimum(1, t / att) * release_env(t, d, .06) * (1 if not stab else np.exp(-2.5 * t))
    return x * e


def lead(f, d):
    t = tt(d + .2)
    x = lowpass(saw(f, t, 12) * .7 + saw(f, t, 12, .006) * .5, 3600)
    return x * np.minimum(1, t / .01) * release_env(t, d, .06) * (.8 + .2 * np.exp(-6 * t))


def dist_gtr(f, d, mute=False):
    t = tt(d + .25)
    x = saw(f, t, 16)
    x = np.tanh(3.2 * x)
    x = lowpass(x, 1800 if mute else 4200)
    e = np.minimum(1, t / .004) * (np.exp(-13 * t) if mute else np.exp(-1.1 * t)) * release_env(t, d, .05)
    return x * e


# 鼓
def kick(level=1.0):
    t = tt(.32)
    return level * np.sin(2 * np.pi * (50 * t + 10 * (1 - np.exp(-30 * t)))) * np.exp(-13 * t)


def snare(level=1.0):
    t = tt(.25)
    n = RNG.uniform(-1, 1, t.size)
    n = n - lowpass(n, 1500)
    return level * (n * np.exp(-17 * t) * .8 + np.sin(2 * np.pi * 190 * t) * np.exp(-24 * t) * .5)


def brush(level=1.0):
    t = tt(.2)
    n = RNG.uniform(-1, 1, t.size)
    n = n - lowpass(n, 1200)
    return level * n * np.exp(-20 * t) * np.minimum(1, t / .005) * .8


def hat(level=1.0, open_=False):
    t = tt(.18 if open_ else .05)
    n = np.diff(RNG.uniform(-1, 1, t.size), prepend=0)
    return level * n * np.exp(-(22 if open_ else 75) * t)


def tom(pitch, level=1.0):
    t = tt(.4)
    return level * np.sin(2 * np.pi * (pitch + 30 * np.exp(-18 * t)) * t) * np.exp(-9 * t)


def crash(level=1.0):
    t = tt(2.2)
    n = np.diff(RNG.uniform(-1, 1, t.size), prepend=0)
    return level * n * np.exp(-2.2 * t) * np.minimum(1, t / .003)


def riser(dur, level=1.0):
    t = tt(dur)
    n = RNG.uniform(-1, 1, t.size)
    sweep = np.zeros_like(t)
    for fc, w in ((600, 1), (1800, 1), (4500, 1)):
        sweep += lowpass(n, fc) * np.clip((t / dur - (fc / 6000) * .6) * 2.2, 0, 1)
    return level * sweep * (t / dur) ** 1.8 * .6


# ---------------- 混音器 ----------------
class Mix:
    def __init__(self, bpm, bars_total, tail=3.5, beats_per_bar=4):
        self.beat = 60 / bpm
        self.loop_n = int(bars_total * beats_per_bar * self.beat * RATE)
        self.n = int((bars_total * beats_per_bar * self.beat + tail) * RATE)
        self.L = np.zeros(self.n)
        self.R = np.zeros(self.n)
        self.SL = np.zeros(self.n)
        self.SR = np.zeros(self.n)

    human = False

    def _performance(self, at_beat, level):
        if self.human:
            at_beat = max(0.0, at_beat + RNG.normal(0, .004) / self.beat)
            level = level * (1 + RNG.normal(0, .06))
        return at_beat, level

    def put(self, sig, at_beat, level=1.0, pan=0.0, send=.22, delay_ms=0):
        at_beat, level = self._performance(at_beat, level)
        s = int(at_beat * self.beat * RATE)
        if s >= self.n:
            return
        sig = sig * level
        l = sig * (1 - max(0, pan))
        r = sig * (1 + min(0, pan))
        e = min(self.n, s + sig.size)
        self.L[s:e] += l[:e - s]
        sr = s + int(delay_ms / 1000 * RATE)
        if sr < self.n:
            e2 = min(self.n, sr + sig.size)
            self.R[sr:e2] += r[:e2 - sr]
        e3 = min(self.n, s + sig.size)
        self.SL[s:e3] += l[:e3 - s] * send
        if sr < self.n:
            self.SR[sr:e2] += r[:e2 - sr] * send

    def hit(self, inst, at, strength, pan=0, send=.12, **kw):
        self.put(inst(level=strength, **kw), at, 1, pan, send)

    def note(self, inst, midi, at, dur, level=.15, pan=0.0, send=.22, *, delay_ms=None, **kw):
        sig = inst(mtof(midi), dur * self.beat, **kw)
        if delay_ms is None:
            delay_ms = 8 if abs(pan) > .05 else 0
        self.put(sig, at, level, pan, send, delay_ms=delay_ms)

    def render(self, fade=0.0, target_rms=.115, loop=False):
        ir_n = int(1.8 * RATE)
        t = np.arange(ir_n) / RATE

        def make_ir():
            bright = lowpass(RNG.normal(0, 1, ir_n), 3800) * np.exp(-t / .22)
            warm = lowpass(RNG.normal(0, 1, ir_n), 1200) * np.exp(-t / .5) * .8
            ir = (bright + warm) * np.minimum(1, t / .012)
            ir = np.concatenate([np.zeros(int(.018 * RATE)), ir])[:ir_n]
            return ir / np.sqrt((ir ** 2).sum())

        wl = fftconvolve(self.SL, make_ir())[:self.n] * 3.2
        wr = fftconvolve(self.SR, make_ir())[:self.n] * 3.2
        out = np.stack([self.L + wl, self.R + wr], axis=1)
        hp_b, hp_a = butter(2, 45 / (RATE / 2), btype="high")
        lp_b, lp_a = butter(2, 14000 / (RATE / 2), btype="low")
        for ch in (0, 1):
            out[:, ch] = lfilter(lp_b, lp_a, lfilter(hp_b, hp_a, out[:, ch]))
        if loop:
            # 把尾巴（混响和延音）叠回开头，首尾无缝
            ln = self.loop_n
            k = min(out.shape[0] - ln, ln)
            out[:k] += out[ln:ln + k]
            out = out[:ln].copy()
        if fade:
            f = int(fade * RATE)
            out[-f:] *= np.linspace(1, 0, f)[:, None]
        rms = np.sqrt((out ** 2).mean())
        out *= target_rms / max(rms, 1e-6)
        out = np.tanh(out * 1.05) * .95
        return (out * 32767).astype("<i2")


def save(name, pcm):
    DEST.mkdir(parents=True, exist_ok=True)
    seconds = pcm.shape[0] / RATE
    with wave.open(str(DEST / (name + ".wav")), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(pcm.tobytes())
    if lameenc is not None:
        e = lameenc.Encoder()
        e.set_bit_rate(192)
        e.set_in_sample_rate(RATE)
        e.set_channels(2)
        e.set_quality(2)
        (DEST / (name + ".mp3")).write_bytes(e.encode(pcm.tobytes()) + e.flush())
    print(f"{name}: {seconds:.1f} 秒")


def shift(items, beat):
    return [(a + beat,) + tuple(rest) for a, *rest in items]


# ---------------- 主题曲材料（G 大调，100 BPM 基准）----------------
# 和弦 (起拍, 拍数, 低音, 和声音符)
CH_A1 = [(0, 4, 43, [59, 62, 67]), (4, 4, 42, [57, 62, 66]), (8, 4, 40, [55, 59, 62, 64]), (12, 4, 48, [55, 59, 64])]
CH_A2 = [(0, 4, 43, [59, 62, 67]), (4, 4, 45, [55, 60, 64]), (8, 4, 48, [55, 59, 64]), (12, 4, 50, [57, 60, 66])]
CH_B = [(0, 4, 40, [55, 59, 62, 64]), (4, 4, 47, [57, 62, 66]), (8, 4, 48, [55, 59, 64]), (12, 4, 50, [57, 62, 66])]
CH_RET = [(0, 4, 43, [59, 62, 67]), (4, 4, 42, [57, 62, 66]), (8, 4, 48, [55, 59, 64]), (12, 4, 43, [59, 62, 67])]
# 旋律 (起拍, 拍数, 音高)
MEL_A1 = [(0, 1, 74), (1, 1, 79), (2, 1.5, 83), (3.5, .5, 81), (4, 1.5, 78), (5.5, .5, 76), (6, 2, 74),
          (8, 1, 76), (9, 1, 79), (10, 1.5, 83), (11.5, .5, 79), (12, 1, 76), (13, 1, 79), (14, 2, 83)]
MEL_A2 = [(0, .5, 79), (.5, .5, 81), (1, 1, 83), (2, 1.5, 86), (3.5, .5, 83), (4, 1, 84), (5, 1, 81), (6, 2, 76),
          (8, 1, 79), (9, 1, 83), (10, 1.5, 86), (11.5, .5, 84), (12, 1, 81), (13, 1, 78), (14, 2, 74)]
MEL_B = [(0, 1.5, 83), (1.5, .5, 81), (2, 2, 79), (4, 1.5, 78), (5.5, .5, 79), (6, 2, 81),
         (8, 1, 83), (9, 1, 81), (10, 2, 79), (12, 1, 78), (13, 1, 81), (14, 2, 78)]
MEL_RET = [(0, 1, 74), (1, 1, 79), (2, 1.5, 83), (3.5, .5, 81), (4, 1.5, 78), (5.5, .5, 76), (6, 2, 74),
           (8, 1, 79), (9, 1, 83), (10, 1.5, 86), (11.5, .5, 84), (12, 2, 83), (14, 2, 79)]


def guitar_arp(m, chords, at, level=.11, pan=-.2):
    for start, length, bassn, voicing in chords:
        notes = [bassn + 12] + voicing
        for i in range(int(length * 2)):
            m.note(nylon, notes[[0, 2, 3 % len(notes), 2, 1, 2, 3 % len(notes), 2][i % 8] % len(notes)], at + start + i * .5, .5, level, pan)


def pad(m, chords, at, level=.045, lp=2300):
    for start, length, bassn, voicing in chords:
        for p in voicing:
            m.note(strings, p, at + start, length, level, 0, .35, lp=lp)


def bass_line(m, chords, at, level=.2, style="half"):
    for start, length, bassn, voicing in chords:
        if style == "half":
            m.note(bass, bassn, at + start, 1.8, level, 0, .05)
            m.note(bass, bassn, at + start + 2, 1.8, level * .9, 0, .05)
        elif style == "eighth":
            for i in range(int(length * 2)):
                m.note(bass, bassn + (12 if i % 4 == 3 else 0), at + start + i * .5, .45, level, 0, .04)
        else:
            m.note(bass, bassn, at + start, length * .95, level, 0, .05)


def drums_pop(m, at, bars, kick_beats=(0, 2), snare_beats=(1, 3), hats=True, level=1.0, brushes=False, crash_first=False):
    for b in range(bars):
        base = at + b * 4
        for k in kick_beats:
            m.hit(kick, base + k, .34 * level, 0, .04)
        for s in snare_beats:
            m.hit(brush if brushes else snare, base + s, (.14 if brushes else .24) * level, .05, .12)
        if hats:
            for i in range(8):
                m.hit(hat, base + i * .5, (.03 if i % 2 == 0 else .018) * level, .2 if i % 2 else -.2, .06)
    if crash_first:
        m.hit(crash, at, .18 * level, .1, .25)


def melody_ep(m, mel, at, level=.17, octave=0, bright=1.0, pan=0.0):
    for s, d, p in mel:
        m.note(ep, p + octave, at + s, d * .96, level, pan, .26, bright=bright)


# ---------------- 各曲 ----------------
def piece_theme():
    m = Mix(100, 16)
    chords = CH_A1 + shift(CH_A2, 16) + shift(CH_B, 32) + shift(CH_RET, 48)
    mel = MEL_A1 + shift(MEL_A2, 16) + shift(MEL_B, 32) + shift(MEL_RET, 48)
    guitar_arp(m, chords, 0)
    bass_line(m, chords[2:], 0, .17)  # 从第 3 小节起加入低音
    melody_ep(m, mel, 0)
    melody_ep([m][0], [(a, b, c) for a, b, c in shift(MEL_RET, 48)], 0, .06, 12, .5)
    for s, d, p in shift(MEL_RET, 48):
        m.note(glock, p + 12, s, d, .05, .25, .35)
    drums_pop(m, 16, 8, kick_beats=(0, 2), snare_beats=(1, 3), brushes=True)
    drums_pop(m, 48, 3, kick_beats=(0, 2), snare_beats=(1, 3), crash_first=True)
    save("01-主题曲-从这间小店开始", m.render(fade=0))


def piece_trailer():
    m = Mix(96, 36, tail=4)
    # 1-4 引子
    melody_ep(m, MEL_A1[:7], 0, .15, 0, .7)
    for start, length, bassn, voicing in CH_A1[:2]:
        for p in voicing:
            m.note(ep, p, start, length, .045, 0, .3, bright=.5)
    melody_ep(m, MEL_A1[7:], 0, .15, 0, .7)
    for start, length, bassn, voicing in CH_A1[2:]:
        for p in voicing:
            m.note(ep, p, start, length, .045, 0, .3, bright=.5)
    guitar_arp(m, CH_A1[2:], 0, .1)
    # 5-8 主歌
    guitar_arp(m, CH_A2, 16, .11)
    bass_line(m, CH_A2, 16, .16)
    melody_ep(m, MEL_A2, 16, .16)
    drums_pop(m, 16, 4, kick_beats=(0, 2.5), snare_beats=(1, 3), brushes=True, level=.7)
    # 9-12 桥段
    guitar_arp(m, CH_B, 32, .11)
    bass_line(m, CH_B, 32, .17)
    for s, d, p in MEL_B:
        m.note(flute, p, 32 + s, d * .96, .13, 0, .3)
    drums_pop(m, 32, 4, kick_beats=(0,), snare_beats=(), brushes=True, level=.55)
    # 13-16 抬升
    guitar_arp(m, CH_RET, 48, .11)
    bass_line(m, CH_RET, 48, .18)
    melody_ep(m, MEL_RET, 48, .17)
    drums_pop(m, 48, 4, kick_beats=(0, 2), snare_beats=(1, 3), level=.85)
    # 17-20 律动
    guitar_arp(m, CH_A1, 64, .12)
    bass_line(m, CH_A1, 64, .19, "eighth")
    melody_ep(m, MEL_A1, 64, .17)
    for s, d, p in MEL_A1:
        m.note(nylon, p, 64 + s, d * .9, .08, .3)
    drums_pop(m, 64, 4, kick_beats=(0, 1.5, 2.5), snare_beats=(1, 3), level=.95, crash_first=True)
    # 21-24 铺垫
    pre = [(0, 4, 40, [55, 59, 62, 64]), (4, 4, 48, [55, 59, 64]), (8, 4, 45, [55, 60, 64]), (12, 4, 50, [57, 60, 66])]
    pre_mel = [(0, 1, 76), (1, 1, 79), (2, 2, 83), (4, 1, 79), (5, 1, 83), (6, 2, 84), (8, 1, 81), (9, 1, 84), (10, 2, 86), (12, 1, 81), (13, 1, 86)]
    guitar_arp(m, pre, 80, .11)
    bass_line(m, pre, 80, .19, "eighth")
    for start, length, bassn, voicing in pre:
        for p in voicing[-2:]:
            for i in range(int(length * 4)):
                m.note(strings, p + 12, 80 + start + i * .25, .22, .02 + .028 * ((start + i * .25) / 16), 0, .3, attack=.02, lp=3200, tremolo=False)
    for s, d, p in pre_mel:
        m.note(ep, p, 80 + s, d * .96, .17, 0, .3)
    drums_pop(m, 80, 2, kick_beats=(0, 2), snare_beats=(1, 3), level=.9)
    # 鼓点升温：第 23-24 小节军鼓加密
    for i in range(16):
        m.put(snare(.1 + .17 * i / 16), 88 + i * .5, 1, .05, .1)
    for i in range(16):
        m.put(snare(.12 + .25 * i / 16), 92 + i * .25 if i < 8 else 94 + (i - 8) * .25, 1, .05, .1)
    m.put(riser(5.0, .3), 88 - 0.0, 1, 0, .2)
    # 25-32 副歌
    ch_c = CH_A1 + shift(CH_A2, 16)
    mel_c = MEL_A1 + shift(MEL_A2, 16)
    guitar_arp(m, ch_c, 96, .12)
    bass_line(m, ch_c, 96, .22, "eighth")
    pad(m, ch_c, 96, .04, 2800)
    melody_ep(m, mel_c, 96, .18)
    for s, d, p in mel_c:
        m.note(glock, p + 12, 96 + s, d, .055, .3, .35)
        m.note(strings, p, 96 + s, d, .045, -.25, .3, attack=.06, lp=3200)
    drums_pop(m, 96, 8, kick_beats=(0, 1, 2, 3), snare_beats=(1, 3), level=1.1)
    m.put(crash(.3), 96, 1, .1, .3)
    m.put(crash(.22), 112, 1, -.1, .3)
    # 33-36 收束
    guitar_arp(m, CH_RET[:3], 128, .11)
    bass_line(m, CH_RET[:3], 128, .2)
    pad(m, CH_RET, 128, .04)
    melody_ep(m, MEL_RET[:-2], 128, .18)
    for s, d, p in MEL_RET[:-2]:
        m.note(glock, p + 12, 128 + s, d, .05, .3, .35)
    drums_pop(m, 128, 2, kick_beats=(0, 2), snare_beats=(1, 3), level=.9)
    drums_pop(m, 136, 1, kick_beats=(0,), snare_beats=(), hats=False, level=.8)
    # 最后一小节：长音落在 G
    for p in (55, 59, 62, 67, 71):
        m.note(strings, p, 140, 4, .06, 0, .4, attack=.15)
    m.note(ep, 83, 140, 4, .17, 0, .4)
    m.note(ep, 79, 142, 2, .14, 0, .4)
    m.note(bass, 43, 140, 4, .22, 0, .05)
    m.put(crash(.3), 140, 1, 0, .35)
    m.put(kick(.4), 140, 1, 0, .04)
    save("02-宣传片-从这间小店开始-1分30", m.render(fade=0))


# ---------------- 赛车 / 球场：更激情的重写（用新的吉他、鼓、铜管音色）----------------
def cab(x):
    """简化的音箱箱体：切低频、压高频，去掉合成感的嘶嘶声。"""
    hb, ha = butter(2, 85 / (RATE / 2), btype="high")
    x = lfilter(hb, ha, x)
    x = lowpass(x, 3600, 3)
    bb, ba = butter(2, [1400 / (RATE / 2), 2400 / (RATE / 2)], btype="band")
    return x + .35 * lfilter(bb, ba, x)


def dist2(f, d, mute=False, gain=5.0, detune=0.0):
    t = tt(d + .3)
    raw = saw(f * (1 + detune), t, 20) * .7 + saw(f * (1 + detune) * 2.0, t, 10) * .12
    x = np.tanh(gain * raw + .18) - np.tanh(.18)
    x = cab(x)
    e = np.minimum(1, t / .003) * (np.exp(-18 * t) if mute else np.exp(-.9 * t)) * release_env(t, d, .05)
    return x * e


def dist_lead(f, d, bend=True):
    t = tt(d + .35)
    vib = 1 + .006 * np.sin(2 * np.pi * 5.8 * t) * np.minimum(1, np.maximum(0, t - .12) / .3)
    if bend:
        vib = vib * (1 - .028 * np.exp(-t / .045))
    raw = saw(f, t * vib, 18) + .6 * saw(f * 1.003, t * vib, 18)
    x = cab(np.tanh(4.2 * raw / 1.6) * 1.1)
    return x * np.minimum(1, t / .008) * np.exp(-.45 * t) * release_env(t, d, .1)


def supersaw(f, d):
    t = tt(d + .25)
    x = sum(saw(f * (1 + dt), t, 12) for dt in (-.008, -.003, 0, .003, .008)) / 5
    return lowpass(x, 5200) * np.minimum(1, t / .004) * np.exp(-2.4 * t) * release_env(t, d, .05)


def brass2(f, d, stab=False):
    t = tt(d + .3)
    raw = saw(f, t, 22) + .7 * saw(f * 1.004, t, 22) + .7 * saw(f * .996, t, 22)
    dark, bright = lowpass(raw, 1300, 2), lowpass(raw, 5200, 2)
    w = np.exp(-t / .11) if stab else 1 - np.exp(-t / .05)
    x = dark * (1 - w) + bright * w
    e = np.minimum(1, t / (.012 if stab else .03)) * release_env(t, d, .05) * (np.exp(-3.4 * t) if stab else (1 - .3 * np.exp(-t / .4)))
    return x * e * .5


def kick2(level=1.0):
    t = tt(.35)
    body = np.sin(2 * np.pi * (46 * t + 6 * (1 - np.exp(-26 * t)))) * np.exp(-11 * t)
    click = np.diff(RNG.uniform(-1, 1, t.size), prepend=0) * np.exp(-t * 600) * .35
    return level * np.tanh(1.8 * (body + click))


def snare2(level=1.0):
    t = tt(.35)
    n = RNG.uniform(-1, 1, t.size)
    bb, ba = butter(2, [1800 / (RATE / 2), 7500 / (RATE / 2)], btype="band")
    n = lfilter(bb, ba, n)
    tone = np.sin(2 * np.pi * 185 * t) * np.exp(-26 * t) + .5 * np.sin(2 * np.pi * 310 * t) * np.exp(-32 * t)
    return level * np.tanh(1.4 * (n * 1.8 * np.exp(-14 * t) + tone * .9))


def hat2(level=1.0, open_=False):
    t = tt(.28 if open_ else .06)
    bb, ba = butter(2, [6500 / (RATE / 2), 14000 / (RATE / 2)], btype="band")
    n = lfilter(bb, ba, RNG.uniform(-1, 1, t.size))
    return level * n * np.exp(-(10 if open_ else 55) * t) * 2.2


def shaker(level=1.0):
    t = tt(.07)
    bb, ba = butter(2, [4500 / (RATE / 2), 9000 / (RATE / 2)], btype="band")
    n = lfilter(bb, ba, RNG.uniform(-1, 1, t.size))
    return level * n * np.exp(-45 * t) * 2


def tom2(pitch, level=1.0):
    t = tt(.5)
    body = np.sin(2 * np.pi * (pitch * t + 5 * (1 - np.exp(-16 * t)))) * np.exp(-8 * t)
    knock = lowpass(RNG.uniform(-1, 1, t.size), 3000) * np.exp(-t * 90) * .3
    return level * np.tanh(1.5 * (body + knock))


def crash2(level=1.0):
    t = tt(2.8)
    hb, ha = butter(2, 3500 / (RATE / 2), btype="high")
    n = lfilter(hb, ha, RNG.uniform(-1, 1, t.size))
    return level * n * np.exp(-1.6 * t) * np.minimum(1, t / .004)


def engine_rev(d=1.7, f0=48, f1=380, level=1.0):
    t = tt(d)
    freq = f0 * (f1 / f0) ** ((t / d) ** 1.3)
    phase = 2 * np.pi * np.cumsum(freq) / RATE
    raw = np.sin(phase) + .6 * np.sin(2 * phase) + .35 * np.sin(3 * phase) + .2 * np.sin(5 * phase)
    x = lowpass(np.tanh(3 * raw), 3200)
    rumble = lowpass(RNG.uniform(-1, 1, t.size), 500) * .25
    e = np.minimum(1, t / .05) * (.4 + .6 * (t / d)) * np.exp(-np.maximum(0, t - (d - .15)) * 14)
    return level * (x + rumble) * e


def human_mix(m):
    m.human = True
    return m


def power(m, chord, at, dur, level=.035, mute=False, gain=5.0):
    for pan, det in ((-.55, -.0006), (.55, .0006)):
        for p in chord:
            m.note(dist2, p, at, dur, level, pan, .12, mute=mute, gain=gain, detune=det,
                   delay_ms=7 if pan > 0 else 0)


def fill(m, at, pitches=(230, 195, 165, 135), level=.4, step=.25):
    for i, pit in enumerate(pitches):
        m.hit(tom2, at + i * step, level, -.35 + .25 * i, .12, pitch=pit)


def piece_racing(loop=False, make_mix=Mix):
    m = human_mix(make_mix(150, 32, tail=3))
    prog = [(38, [50, 57, 62]), (34, [46, 53, 58]), (41, [53, 60, 65]), (36, [48, 55, 60])]
    mel1 = [(0, .5, 74), (.5, .5, 74), (1, .5, 77), (1.5, .5, 74), (2, 1, 81), (3, .5, 79), (3.5, .5, 77),
            (4, .5, 77), (4.5, .5, 77), (5, .5, 79), (5.5, .5, 77), (6, 1, 74), (7, 1, 70),
            (8, .5, 72), (8.5, .5, 72), (9, .5, 77), (9.5, .5, 72), (10, 1, 81), (11, 1, 77),
            (12, .5, 76), (12.5, .5, 79), (13, .5, 76), (13.5, .5, 72), (14, 2, 79)]
    mel2 = [(0, 1, 81), (1, .5, 79), (1.5, .5, 77), (2, 1, 74), (3, 1, 77), (4, 1, 79), (5, .5, 77), (5.5, .5, 74), (6, 2, 70),
            (8, 1, 77), (9, .5, 79), (9.5, .5, 81), (10, 2, 84), (12, 1, 83), (13, 1, 79), (14, 2, 76)]
    gallop = [0, .5, .75, 1.5, 2, 2.5, 2.75, 3.5]

    def bar_chord(b):
        return prog[(b - 1) % 4]

    def riff(b, level=.035):
        root, ch = bar_chord(b)
        at = (b - 1) * 4
        for g in gallop:
            power(m, ch, at + g, .24, level, mute=True, gain=5.5)
        m.note(bass, root, at, .45, .24, 0, .03, drive=2.5)
        for i in range(1, 8):
            m.note(bass, root + (12 if i in (3, 7) else 0), at + i * .5, .45, .22, 0, .03, drive=2.5)

    def chorus_guitar(b, level=.036):
        root, ch = bar_chord(b)
        at = (b - 1) * 4
        for off, dur in ((0, 1.4), (1.5, 1.4), (3, 1)):
            power(m, ch, at + off, dur, level, mute=False, gain=4.6)
        power(m, ch, at + 2.5, .24, level * .8, mute=True)
        m.note(bass, root, at, 1.4, .26, 0, .03, drive=2.5)
        for i in range(1, 8):
            m.note(bass, root + (12 if i % 2 else 0), at + i * .5, .45, .22, 0, .03, drive=2.5)

    def lead_melody(mel, at, level=.10, harmony=False, octave=0):
        for s, d, p in mel:
            m.note(dist_lead, p + octave, at + s, d * .96, level, 0, .22)
            if harmony:
                m.note(dist_lead, p + octave + 7, at + s, d * .96, level * .55, .3, .22)
                m.note(dist_lead, p + octave - 12, at + s, d * .96, level * .4, -.3, .2)

    def arp(b, level=.05):
        root, ch = bar_chord(b)
        at = (b - 1) * 4
        notes = [ch[0] + 24, ch[1] + 24, ch[2] + 24, ch[1] + 24]
        for i in range(16):
            lvl = level * (.6 if i % 4 == 0 else 1)
            m.note(clean_gtr if loop else supersaw, notes[i % 4], at + i * .25, .22,
                   lvl, -.3 + (i % 3) * .3, .25)

    def drums(b, kind, last_fill=False):
        base = (b - 1) * 4
        if kind == "verse":
            for k in (0, .75, 2.5, 3.25):
                m.hit(kick2, base + k, .5, 0, .05)
            for s in (1, 3):
                m.hit(snare2, base + s, .5, .05, .16)
            for i in range(8):
                m.hit(hat2, base + i * .5, .05 if i % 2 == 0 else .032, .25 if i % 2 else -.25, .05)
        elif kind == "chorus":
            for k in (0, 1, 2, 3):
                m.hit(kick2, base + k, .55, 0, .05)
            m.hit(kick2, base + 2.75, .4, 0, .05)
            for s in (1, 3):
                m.hit(snare2, base + s, .6, .05, .18)
            for i in range(16):
                m.hit(hat2, base + i * .25, .045 if i % 2 == 0 else .03, .25 if i % 2 else -.25, .05, open_=(i == 14))
            if (b - 11) % 2 == 0:
                m.hit(crash2, base, .3, .12, .3)
        else:  # break
            m.hit(kick2, base, .5, 0, .05)
            m.hit(snare2, base + 2, .55, .05, .2)
            for i in range(4):
                m.hit(hat2, base + i, .05, .2, .06)
        if last_fill:
            fill(m, base + 3)

    if loop:
        for b in range(1, 9):
            riff(b)
            drums(b, "verse", last_fill=(b % 4 == 0))
        lead_melody(mel1, 16, .10)
        for b in range(9, 17):
            chorus_guitar(b)
            drums(b, "chorus", last_fill=(b % 4 == 0))
        lead_melody(mel2, 32, .10, True)
        lead_melody(mel1, 48, .10, True)
        m.hit(crash2, 32, .4, .1, .3)
        for b in range(17, 21):
            riff(b, .033)
            drums(b, "break")
        for i in range(16):
            m.hit(snare2, 76 + i * .25, .1 + .3 * i / 16, .05, .2)
        for b in range(21, 29):
            chorus_guitar(b, .038)
            drums(b, "chorus", last_fill=(b % 4 == 0))
            arp(b)
        lead_melody(mel2, 80, .11, True)
        lead_melody(mel1, 96, .11, True)
        m.hit(crash2, 80, .45, .1, .3)
        for b in range(29, 33):
            riff(b, .034)
            drums(b, "verse", last_fill=(b == 32))
        m.hit(crash2, 0, .35, .1, .3)
        save("Circuit", m.render(fade=0, target_rms=.12, loop=True))
        return
    # 1-2 小节：引擎轰鸣加鼓点引入
    m.put(engine_rev(1.9, 48, 360, .55), 0, 1, 0, .15)
    m.put(engine_rev(1.1, 180, 460, .35), 5, 1, 0, .15)
    fill(m, 6, (240, 215, 190, 165, 140, 120, 100, 85)[:4], .45, .25)
    fill(m, 7, (240, 210, 180, 150), .5, .25)
    m.hit(crash2, 8, .35, .1, .3)
    # 3-10 主歌
    for b in range(3, 11):
        riff(b)
        drums(b, "verse", last_fill=(b % 4 == 2))
    lead_melody(mel1, 24, .10)
    # 11-18 副歌
    for b in range(11, 19):
        chorus_guitar(b)
        drums(b, "chorus", last_fill=(b % 4 == 2))
    lead_melody(mel2, 40, .10, True)
    lead_melody(mel1, 56, .10, True, 0)
    m.hit(crash2, 40, .4, .1, .3)
    # 19-22 转折
    for b in range(19, 23):
        riff(b, .033)
        drums(b, "break")
    for i in range(24):
        m.hit(snare2, 80 + i * .5 if i < 8 else 84 + (i - 8) * .25, .1 + .32 * i / 24, .05, .2)
    m.put(riser(5.0, .35), 75.5, 1, 0, .2)
    # 23-30 最终副歌
    for b in range(23, 31):
        chorus_guitar(b, .038)
        drums(b, "chorus", last_fill=(b % 4 == 2))
        arp(b)
    lead_melody(mel2, 88, .11, True, 12)
    lead_melody(mel1, 104, .11, True, 12)
    m.hit(crash2, 88, .45, .1, .3)
    # 31-32 收尾
    root, ch = prog[0]
    for off, dur in ((0, .9), (1.5, .9), (3, 1.4)):
        power(m, ch, 120 + off, dur, .042, False, 4.6)
        m.hit(kick2, 120 + off, .7, 0, .05)
        m.hit(snare2, 120 + off, .5, .05, .2)
    power(m, ch, 124, 4.0, .045, False, 4.6)
    m.note(bass, root, 124, 4, .3, 0, .03, drive=2)
    m.hit(kick2, 124, .8, 0, .05)
    m.hit(crash2, 124, .55, 0, .35)
    save("03-赛车-激情", m.render(fade=0, target_rms=.14))


def piece_football(loop=False, make_mix=Mix):
    m = human_mix(make_mix(126, 32, tail=3))
    prog = [(45, [45, 52, 57], [69, 73, 76]), (42, [42, 49, 54], [66, 69, 73]),
            (38, [38, 45, 50], [62, 66, 69]), (40, [40, 47, 52], [64, 68, 71])]
    mel1 = [(0, .5, 73), (.5, .5, 76), (1, 1, 81), (2, .5, 80), (2.5, .5, 78), (3, 1, 76),
            (4, .5, 73), (4.5, .5, 78), (5, 1, 81), (6, .5, 78), (6.5, .5, 76), (7, 1, 73),
            (8, .5, 74), (8.5, .5, 78), (9, 1, 81), (10, .5, 78), (10.5, .5, 74), (11, 1, 78),
            (12, .5, 76), (12.5, .5, 80), (13, 1, 83), (14, 2, 80)]
    mel2 = [(0, .5, 81), (.5, .5, 81), (1, .5, 83), (1.5, .5, 81), (2, 1, 78), (3, 1, 76),
            (4, .5, 78), (4.5, .5, 81), (5, 1, 85), (6, .5, 81), (6.5, .5, 78), (7, 1, 73),
            (8, 1, 74), (9, .5, 78), (9.5, .5, 81), (10, 1, 86), (11, 1, 81),
            (12, 1, 83), (13, .5, 80), (13.5, .5, 76), (14, 2, 76)]

    def chord_of(b):
        return prog[(b - 1) % 4]

    def guitar(b, kind, level=.034):
        root, ch, br = chord_of(b)
        at = (b - 1) * 4
        if kind == "mute":
            for i in range(8):
                power(m, ch, at + i * .5, .3, level * (1.15 if i % 4 == 0 else 1), mute=True, gain=4.5)
        else:
            for off, dur in ((0, 1.3), (1.5, .45), (2, 1.3), (3.5, .45)):
                power(m, ch, at + off, dur, level, False, 4.2)
        for i in range(8):
            m.note(bass, root, at + i * .5, .45, .23, 0, .03, drive=1.6)

    def brass_hits(b, kind):
        root, ch, br = chord_of(b)
        at = (b - 1) * 4
        pats = {"verse": [(1.5, .3), (3.5, .3)], "chorus": [(0, .4), (.75, .25), (1.5, .3), (2.5, .3), (3.5, .3)],
                "final": [(0, .4), (.75, .25), (1.5, .3), (2, .4), (2.75, .25), (3.5, .3)]}[kind]
        for off, dur in pats:
            for p in br:
                m.note(brass2, p, at + off, dur, .05, .0, .18, stab=True)
                m.note(brass2, p - 12, at + off, dur, .035, .0, .18, stab=True)

    def lead(mel, at, voice, level=.11, octave=0, stack=False):
        for s, d, p in mel:
            if voice == "gtr":
                m.note(dist_lead, p + octave, at + s, d * .96, level, 0, .22)
            elif loop:
                m.note(brass2, p + octave, at + s, d * .8, level, .15, .12)
            else:
                for interval, lv in ((0, 1), (-4, .6), (-9, .5)):
                    m.note(brass2, p + octave + interval, at + s, d * .96, level * lv * .55, 0, .22)

    def drums(b, kind, last_fill=False):
        base = (b - 1) * 4
        for k in (0, 1.5, 2.5):
            m.hit(kick2, base + k, .55, 0, .05)
        for s in (1, 3):
            m.hit(snare2, base + s, .62, .05, .2)
        for i in range(8):
            m.hit(hat2, base + i * .5, .05 if i % 2 == 0 else .032, .25 if i % 2 else -.25, .05, open_=(i == 7 and kind != "verse"))
        for i in range(16):
            m.hit(shaker, base + i * .25, .022 if i % 2 else .014, -.3 if i % 2 else .3, .05)
        if kind != "verse" and (b % 2 == 1):
            m.hit(crash2, base, .3, .12, .3)
        if last_fill:
            fill(m, base + 3, (230, 195, 165, 135), .45)

    if loop:
        for b in range(1, 9):
            guitar(b, "mute")
            brass_hits(b, "verse")
            drums(b, "verse", last_fill=(b % 4 == 0))
        lead(mel1, 16, "gtr", .10)
        for b in range(9, 17):
            guitar(b, "open")
            brass_hits(b, "chorus")
            drums(b, "chorus", last_fill=(b % 4 == 0))
        lead(mel2, 32, "brass", .12)
        lead(mel1, 48, "brass", .12)
        m.hit(crash2, 32, .45, .1, .3)
        for b in range(17, 21):
            guitar(b, "mute", .032)
            base = (b - 1) * 4
            m.hit(kick2, base, .5, 0, .05)
            m.hit(snare2, base + 2, .55, .05, .2)
            for i in range(4):
                m.hit(hat2, base + i, .05, .2, .06)
        for i in range(16):
            m.hit(snare2, 76 + i * .25, .1 + .3 * i / 16, .05, .2)
        for b in range(19, 21):
            root, ch, br = chord_of(b)
            for p in br:
                m.note(brass2, p, (b - 1) * 4, .55, .05, 0, .14, stab=True)
        for b in range(21, 29):
            guitar(b, "open", .036)
            brass_hits(b, "final")
            drums(b, "final", last_fill=(b % 4 == 0))
        lead(mel2, 80, "gtr", .12)
        lead(mel1, 96, "brass", .13)
        m.hit(crash2, 80, .5, .1, .3)
        for b in range(29, 33):
            guitar(b, "mute", .034)
            brass_hits(b, "verse")
            drums(b, "verse", last_fill=(b == 32))
        m.hit(crash2, 0, .35, .1, .3)
        save("Court", m.render(fade=0, target_rms=.12, loop=True))
        return
    # 1-2 小节：定音鼓式的鼓点引入
    for i, pit in enumerate((130, 150, 170, 190, 160, 180, 205, 230)):
        m.hit(tom2, i * .5, .5, -.3 + .08 * i, .12, pitch=pit)
    fill(m, 6, (230, 200, 170, 140), .5)
    fill(m, 7, (250, 220, 190, 160), .55, .25)
    m.hit(crash2, 8, .4, .1, .3)
    # 3-10 主歌
    for b in range(3, 11):
        guitar(b, "mute")
        brass_hits(b, "verse")
        drums(b, "verse", last_fill=(b % 4 == 2))
    lead(mel1, 24, "gtr", .10)
    lead(mel1, 40, "gtr", .10, 12)
    # 11-18 副歌
    for b in range(11, 19):
        guitar(b, "open")
        brass_hits(b, "chorus")
        drums(b, "chorus", last_fill=(b % 4 == 2))
    lead(mel2, 40, "brass", .12)
    lead(mel1, 56, "brass", .12)
    m.hit(crash2, 40, .45, .1, .3)
    # 19-22 转折
    for b in range(19, 23):
        guitar(b, "mute", .032)
        base = (b - 1) * 4
        m.hit(kick2, base, .5, 0, .05)
        m.hit(snare2, base + 2, .55, .05, .2)
        for i in range(4):
            m.hit(hat2, base + i, .05, .2, .06)
    for i in range(24):
        m.hit(snare2, 80 + i * .5 if i < 8 else 84 + (i - 8) * .25, .1 + .32 * i / 24, .05, .2)
    m.put(riser(5.0, .35), 75.5, 1, 0, .2)
    for b in range(21, 23):
        root, ch, br = chord_of(b)
        for p in br:
            m.note(brass2, p, (b - 1) * 4, 4, .05, 0, .2)
    # 23-30 最终副歌
    for b in range(23, 31):
        guitar(b, "open", .036)
        brass_hits(b, "final")
        drums(b, "final", last_fill=(b % 4 == 2))
    lead(mel2, 88, "brass", .13, 12)
    lead(mel2, 88, "gtr", .07)
    lead(mel1, 104, "brass", .13, 12)
    lead(mel1, 104, "gtr", .07)
    m.hit(crash2, 88, .5, .1, .3)
    # 31-32 收尾
    root, ch, br = prog[0]
    for off, dur in ((0, .9), (1.5, .9), (3, 1.4)):
        power(m, ch, 120 + off, dur, .042, False, 4.2)
        for p in br:
            m.note(brass2, p, 120 + off, dur, .06, 0, .2, stab=True)
        m.hit(kick2, 120 + off, .7, 0, .05)
        m.hit(snare2, 120 + off, .5, .05, .2)
    power(m, ch, 124, 4.0, .045, False, 4.2)
    for p in br:
        m.note(brass2, p, 124, 4, .06, 0, .25)
    m.note(bass, root, 124, 4, .3, 0, .03, drive=1.5)
    m.hit(kick2, 124, .8, 0, .05)
    m.hit(crash2, 124, .55, 0, .35)
    save("04-球场-激情", m.render(fade=0, target_rms=.14))


def stinger_champion():
    m = Mix(120, 3, tail=3.5)
    # 上行琶音加长音和弦，避开 3 短 1 长动机与常见号角
    arp = [(0, .5, 55), (.5, .5, 62), (1, .5, 67), (1.5, .5, 71), (2, 1.0, 74), (3, 1.0, 79)]
    for s, d, p in arp:
        m.note(brass, p, s, d, .1, 0, .25)
        m.note(strings, p, s, d + 1, .04, .1, .35, attack=.03)
    for p in (55, 59, 62, 67, 71, 74):
        m.note(brass, p, 4, 6, .075, 0, .3)
        m.note(strings, p, 4, 6, .05, 0, .4, attack=.1)
    for i in range(8):
        m.put(tom(120, .15 + .04 * i), i * .25, 1, 0, .1)
    m.put(crash(.35), 4, 1, 0, .35)
    m.put(kick(.5), 4, 1, 0, .04)
    save("07-提示-夺冠", m.render(fade=0))


def stinger_surge():
    m = Mix(110, 3, tail=3)
    run = [60, 64, 67, 72, 76, 79, 84, 88]
    for i, p in enumerate(run):
        m.note(nylon, p, i * .25, .5, .13, -.3 + i * .08, .3)
        m.note(glock, p + 12, i * .25 + .125, .5, .06, .3, .3)
    for p in (60, 64, 67, 72, 76):
        m.note(strings, p, 1.5, 4, .06, 0, .4, attack=.2)
    m.note(glock, 96, 2.5, 3, .08, .2, .4)
    m.note(bass, 36, 2, 4, .22, 0, .05)
    save("08-提示-股市大涨", m.render(fade=0))


def stinger_crash():
    m = Mix(60, 4, tail=3.5)
    line = [(0, 2, 69), (2, 1.5, 67), (3.5, 1, 65), (4.5, 3, 62)]
    for s, d, p in line:
        m.note(cello, p - 12, s, d, .2, 0, .4)
    for p in (50, 53, 57):
        m.note(strings, p, 0, 8, .04, 0, .45, attack=.5, lp=1500)
    m.note(ep, 38, 0, 6, .09, 0, .4, bright=.4)
    m.note(ep, 45, 4.5, 4, .07, 0, .4, bright=.4)
    save("09-提示-股市大跌", m.render(fade=0))


def stinger_open():
    m = Mix(110, 3, tail=3)
    for i, p in enumerate((59, 62, 67, 71)):
        m.note(nylon, p, i * .12, 1.5, .14, -.2 + i * .1, .3)
    for i, p in enumerate((74, 79, 83, 86)):
        m.note(glock, p, .8 + i * .3, 1.5, .1, .25, .4)
    for p in (55, 59, 62, 67):
        m.note(strings, p, 2, 4, .05, 0, .4, attack=.25)
    m.note(bass, 43, 2, 4, .2, 0, .05)
    m.put(brush(.2), 2, 1, .1, .2)
    save("10-提示-开张", m.render(fade=0))


def check_voicings():
    lists = {"CH_A1": CH_A1, "CH_A2": CH_A2, "CH_B": CH_B, "CH_RET": CH_RET}
    for name, chords in lists.items():
        for start, length, bassn, v in chords:
            notes = sorted([bassn] + v)
            for a, b in zip(notes, notes[1:]):
                if b - a == 1:
                    print("警告：", name, "和弦", notes, "里有小二度")


if __name__ == "__main__":
    check_voicings()
    piece_theme()
    piece_trailer()
    piece_racing()
    piece_football()
    stinger_champion()
    stinger_surge()
    stinger_crash()
    stinger_open()
