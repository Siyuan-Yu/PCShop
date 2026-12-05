"""PCShop 音效库生成。

输出：
  Assets/Resources/Sfx/<枚举名>.wav              单声道 44.1 kHz，文件名与 Sfx 枚举名一致
  Assets/Resources/Sfx/Ambience/<名字>.wav        6 条可循环的环境声床
  Assets/Scripts/Game/Runtime/SoundFx.Catalog.g.cs  Sfx 枚举与每个音效的音量、冷却（自动生成，勿手改）
  docs/audio/音效清单.md                            每个音效的用途、触发位置、是否已接线（自动生成，勿手改）

全部由代码合成（加法合成、滤波噪声、扫频），没有采样，没有生成式音频模型。
风格：圆润、温暖、偏短，高频柔和；和主旋律「小店动机」D-G-B 同一调性（G 大调）。

运行：python tools/audio/render_sfx.py   需要 NumPy、SciPy
仅更新清单与代码：python tools/audio/render_sfx.py --catalog-only
仅重新渲染环境声：python tools/audio/render_sfx.py --ambience-only
"""
from pathlib import Path
import argparse
import json
import wave
import zlib
import numpy as np
from scipy.signal import butter, sosfilt, resample_poly

SR = 44100
ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Resources/Sfx"
AMB = OUT / "Ambience"
CATALOG_CS = ROOT / "Assets/Scripts/Game/Runtime/SoundFx.Catalog.g.cs"
CATALOG_MD = ROOT / "docs/audio/音效清单.md"

rng = np.random.default_rng(1)


# ---------------- 基础积木 ----------------
def T(d):
    return np.arange(int(d * SR)) / SR


def canvas(d):
    return np.zeros(int(d * SR))


def place(buf, sig, at=0.0, g=1.0):
    s = int(at * SR)
    if s >= len(buf):
        return
    e = min(len(buf), s + len(sig))
    buf[s:e] += g * sig[:e - s]


def _sos(kind, f, order):
    if kind == "band":
        lo, hi = f
        return butter(order, [lo / (SR / 2), min(hi, SR * .49) / (SR / 2)], "band", output="sos")
    return butter(order, min(f, SR * .49) / (SR / 2), kind, output="sos")


def lp(x, fc, order=2):
    return sosfilt(_sos("low", fc, order), x)


def hp(x, fc, order=2):
    return sosfilt(_sos("high", fc, order), x)


def bp(x, lo, hi, order=2):
    return sosfilt(_sos("band", (lo, hi), order), x)


def noise(d):
    return rng.normal(0, 1, int(d * SR))


def burst(d, lo, hi, k, a=.001, order=2):
    t = T(d)
    return bp(noise(d), lo, hi, order) * np.minimum(1, t / a) * np.exp(-k * t)


def bell(f, d=.6, k=5.0, bright=1.0):
    t = T(d)
    x = np.zeros_like(t)
    for r, a, m in ((1, 1, 1), (2.0, .5, 1.3), (2.76, .45, 1.7), (5.4, .2, 2.4), (8.93, .1, 3.5)):
        if f * r < 14000:
            x += a * (bright if r > 1 else 1) * np.sin(2 * np.pi * f * r * t) * np.exp(-k * m * t)
    return x * np.minimum(1, t / .0015)


def mallet(f, d=.18, k=18.0):
    t = T(d)
    x = np.zeros_like(t)
    for r, a, m in ((1, 1, 1), (3.93, .3, 2.2), (9.0, .08, 4)):
        x += a * np.sin(2 * np.pi * f * r * t) * np.exp(-k * m * t)
    return x * np.minimum(1, t / .001)


def pluck(f, d=.5, k=6.0):
    t = T(d)
    x = np.zeros_like(t)
    for h in range(1, 9):
        if f * h < 9000:
            x += (1 / h) * np.sin(2 * np.pi * f * h * t) * np.exp(-k * (1 + .3 * h) * t)
    return x * np.minimum(1, t / .002)


def tone(f, d, a=.01, r=.03, vib=0.0):
    t = T(d)
    ph = 2 * np.pi * f * t + (vib * np.sin(2 * np.pi * 5.5 * t) if vib else 0)
    return np.sin(ph) * np.minimum(1, t / a) * np.minimum(1, np.maximum(0, d - t) / r)


def sweep(f0, f1, d, k=0.0, shape=1.0):
    t = T(d)
    f = f0 * (f1 / f0) ** ((t / d) ** shape)
    ph = 2 * np.pi * np.cumsum(f) / SR
    return np.sin(ph) * np.exp(-k * t)


def thump(f0=120, f1=50, d=.22, k=14.0):
    return sweep(f0, f1, d, k) * np.minimum(1, T(d) / .002)


def whoosh(d, lo, hi, peak=.5):
    t = T(d)
    n = noise(d)
    mix = t / d
    x = bp(n, lo, lo * 2.2) * (1 - mix) + bp(n, hi, hi * 2.2) * mix
    return x * np.sin(np.pi * np.clip(t / d, 0, 1)) ** 2 * (1 / peak) * .6


def glide_bp(x, f0, f1, width=1.4, steps=10):
    n = len(x)
    out = np.zeros(n)
    centers = f0 * (f1 / f0) ** (np.linspace(0, 1, steps))
    pos = np.linspace(0, 1, n)
    for i, c in enumerate(centers):
        w = np.clip(1 - np.abs(pos - i / (steps - 1)) * (steps - 1), 0, 1)
        out += bp(x, c / width, c * width) * w
    return out


def room(x, wet=.18, rt=.35, seed=7):
    r = np.random.default_rng(seed)
    n = int(rt * 2 * SR)
    t = np.arange(n) / SR
    ir = lp(r.normal(0, 1, n), 5000) * np.exp(-t / (rt / 3.2))
    ir[:int(.012 * SR)] = 0
    ir /= np.sqrt((ir ** 2).sum())
    from scipy.signal import fftconvolve
    w = fftconvolve(x, ir)[:len(x) + int(rt * SR)]
    out = np.zeros(len(w))
    out[:len(x)] += x
    return out + wet * 3.0 * w


def chirp(f0, f1, d, k=12.0):
    t = T(d)
    f = f0 + (f1 - f0) * (t / d)
    f = f + 120 * np.sin(2 * np.pi * 30 * t)
    ph = 2 * np.pi * np.cumsum(f) / SR
    return np.sin(ph) * np.minimum(1, t / .004) * np.exp(-k * t) * np.minimum(1, (d - t) / .01)


def seq(notes, d, step, fn, g=1.0):
    c = canvas(d)
    for i, n in enumerate(notes):
        place(c, fn(n), i * step, g)
    return c


def ev(f):
    return f * 1.0


def midi(m):
    return 440 * 2 ** ((m - 69) / 12)


class Sig(np.ndarray):
    """长度不同的信号相加时自动补零对齐，方便把短噪声和长音色叠在一起。"""

    def __add__(self, other):
        o = np.asarray(other)
        if o.ndim and o.shape != self.shape:
            n = max(len(self), len(o))
            out = np.zeros(n)
            out[:len(self)] += np.asarray(self)
            out[:len(o)] += o
            return out.view(Sig)
        return np.ndarray.__add__(self, other)

    __radd__ = __add__


def _as_sig(fn):
    def wrapped(*a, **k):
        return np.asarray(fn(*a, **k)).view(Sig)
    wrapped.__name__ = fn.__name__
    return wrapped


for _name in ("bell", "mallet", "pluck", "tone", "sweep", "thump", "whoosh", "burst", "glide_bp", "chirp"):
    globals()[_name] = _as_sig(globals()[_name])


# ---------------- 音效 ----------------
def s_click():
    return mallet(1500, .05, 60) * .7 + burst(.02, 2500, 6500, 160) * .25


def s_coin():
    c = canvas(.45)
    place(c, bell(1319, .45, 9, 1.2), 0)
    place(c, bell(1760, .4, 10, 1.2), .06, .85)
    place(c, burst(.012, 5000, 9000, 250), 0, .3)
    return c


def s_bell():
    c = canvas(1.0)
    place(c, bell(880, 1.0, 3.2), 0)
    place(c, bell(659, 1.0, 3.6), .13, .85)
    return room(c, .1, .3)


def s_error():
    c = canvas(.3)
    place(c, mallet(233, .26, 11) + .4 * lp(noise(.26), 700) * np.exp(-14 * T(.26)), 0)
    place(c, mallet(175, .26, 11), .1, .9)
    return c


def s_success():
    c = canvas(.7)
    for i, p in enumerate((72, 76, 79, 84)):
        place(c, bell(midi(p), .55, 7), i * .07)
    return room(c, .12, .3)


def s_purchase():
    c = canvas(.5)
    place(c, burst(.03, 1500, 5000, 90), 0, .5)
    place(c, bell(1568, .45, 8, 1.1), .03)
    place(c, bell(2093, .4, 9, 1.1), .09, .8)
    return c


def s_arrival():
    c = canvas(.6)
    place(c, bell(784, .5, 6), 0)
    place(c, bell(587, .5, 6), .13, .9)
    return room(c, .1, .25)


def s_notification():
    c = canvas(.45)
    place(c, bell(988, .35, 9), 0)
    place(c, bell(1319, .4, 9), .09, .9)
    return c


def s_phonering():
    c = canvas(1.1)
    for start in (0, .5):
        ring = canvas(.4)
        t = T(.4)
        gate = (np.sin(2 * np.pi * 20 * t) > 0).astype(float)
        gate = lp(gate, 200) * np.minimum(1, t / .01) * np.minimum(1, (.38 - t) / .02)
        sig = (np.sin(2 * np.pi * 1180 * t) + np.sin(2 * np.pi * 940 * t)) * gate * (.7 + .3 * np.sin(2 * np.pi * 3 * t))
        place(c, sig * .5, start)
    return c


def s_guestleaves():
    c = canvas(.6)
    place(c, bell(587, .5, 7), 0)
    place(c, bell(440, .5, 7), .1, .8)
    place(c, thump(140, 70, .2, 18), .1, .5)
    return room(c, .08, .25)


def s_cooking():
    d = .95
    t = T(d)
    base = hp(noise(d), 2500) * (.7 + .3 * np.sin(2 * np.pi * 9 * t))
    base *= np.minimum(1, t / .05) * np.minimum(1, (d - t) / .2)
    pops = canvas(d)
    r = np.random.default_rng(3)
    for _ in range(20):
        place(pops, burst(.012, 1500, 6000, 220), r.uniform(0, d - .05), r.uniform(.2, .6))
    return base * .35 + pops


def s_dining():
    c = canvas(.7)
    place(c, bell(2200, .3, 14, .8), 0, .6)
    place(c, bell(2800, .25, 18, .8), .1, .45)
    place(c, mallet(520, .1, 30), .22, .7)
    place(c, mallet(430, .1, 30), .4, .6)
    return c


def s_catmeow():
    d = .8
    t = T(d)
    f0 = 380 + 260 * np.sin(np.pi * np.clip(t / d, 0, 1) ** .8) - 60 * (t / d)
    ph = 2 * np.pi * np.cumsum(f0) / SR
    src = sum(np.sin(h * ph) / h ** 1.1 for h in range(1, 14))
    voiced = glide_bp(src, 900, 2100, 1.5, 8) + .4 * glide_bp(src, 2400, 3000, 1.4, 4)
    env = np.sin(np.pi * np.clip(t / d, 0, 1)) ** .9
    return voiced * env


def s_dogbark():
    def bark(d=.2):
        t = T(d)
        f0 = 290 - 130 * (t / d)
        ph = 2 * np.pi * np.cumsum(f0) / SR
        src = sum(np.sin(h * ph) / h for h in range(1, 12)) + .6 * noise(d) * .3
        x = bp(src, 450, 900) + .7 * bp(src, 1200, 1900)
        return x * np.minimum(1, t / .004) * np.exp(-12 * t)
    c = canvas(.6)
    place(c, bark(), 0)
    place(c, bark(), .27, .75)
    return c


def s_partlatch():
    c = canvas(.18)
    place(c, burst(.03, 1500, 5500, 90), 0, .8)
    place(c, mallet(1250, .1, 30), .005)
    place(c, mallet(640, .08, 40), 0, .6)
    return c


def s_boxopen():
    c = canvas(.6)
    place(c, burst(.28, 600, 5000, 8, .02) * (.6 + .4 * np.sin(2 * np.pi * 55 * T(.28))), 0, .6)
    place(c, thump(130, 70, .2, 20), .24, .6)
    place(c, burst(.15, 900, 3500, 20), .3, .4)
    return c


def s_stockthud():
    c = canvas(.28)
    place(c, thump(110, 55, .24, 17), 0)
    place(c, burst(.04, 300, 1800, 70), 0, .5)
    return c


def s_floatsplash():
    c = canvas(.4)
    place(c, sweep(280, 900, .12, 18) , 0, .8)
    place(c, burst(.25, 500, 4500, 14, .004), 0, .55)
    place(c, bell(560, .2, 22), .06, .3)
    return c


def s_fishbite():
    c = canvas(.3)
    place(c, mallet(720, .1, 38), 0)
    place(c, mallet(870, .1, 38), .09, .9)
    place(c, burst(.04, 400, 2000, 60), 0, .3)
    return c


def s_reel():
    c = canvas(.32)
    for i in range(8):
        place(c, burst(.02, 1800, 6000, 150) + mallet(1300, .03, 80) * .4, i * .036, .65 + .05 * (i % 2))
    return c


def s_paddle():
    d = .55
    c = canvas(d)
    place(c, whoosh(.4, 500, 2500, .5), .03, .55)
    place(c, thump(150, 70, .25, 15), .0, .6)
    place(c, burst(.2, 200, 1200, 12, .02), .3, .35)
    return c


def s_kick():
    c = canvas(.3)
    place(c, thump(130, 55, .25, 16), 0)
    place(c, burst(.04, 700, 3000, 80), 0, .55)
    return c


def s_tyrescrub():
    d = .3
    t = T(d)
    sq = sweep(720, 930, d) * .5 + bp(noise(d), 1500, 3200) * .5
    return sq * np.sin(np.pi * t / d) * (.7 + .3 * np.sin(2 * np.pi * 38 * t))


# --- 新增：界面 ---
def s_windowopen():
    c = canvas(.3)
    place(c, whoosh(.22, 700, 2800, .5), 0, .6)
    place(c, mallet(660, .2, 14), .12, .35)
    return c


def s_windowclose():
    c = canvas(.26)
    place(c, whoosh(.18, 2400, 600, .5), 0, .55)
    place(c, mallet(440, .14, 22), 0, .4)
    return c


def s_tabswitch():
    return mallet(1180, .07, 45) * .7 + burst(.015, 2500, 6000, 200) * .2


def s_toggleon():
    c = canvas(.16)
    place(c, mallet(880, .08, 40), 0)
    place(c, mallet(1320, .1, 38), .05, .9)
    return c


def s_toggleoff():
    c = canvas(.16)
    place(c, mallet(1100, .08, 40), 0)
    place(c, mallet(740, .1, 38), .05, .9)
    return c


def s_slidertick():
    return mallet(1700, .03, 90) * .5


def s_confirm():
    c = canvas(.5)
    place(c, bell(784, .4, 9), 0)
    place(c, bell(1175, .45, 9), .06, .85)
    return c


def s_cancel():
    c = canvas(.25)
    place(c, mallet(520, .12, 26), 0)
    place(c, mallet(390, .14, 26), .06, .85)
    return c


def s_popupalert():
    c = canvas(.7)
    for i, f in enumerate((587, 784, 988)):
        place(c, bell(f, .5, 7), i * .09)
    return room(c, .12, .3)


def s_ambulance_siren():
    duration = 2.35
    t = T(duration)
    two_tone = np.tanh(3.8 * np.cos(2 * np.pi * 1.95 * t))
    approach = 1.0 - .055 * np.tanh((t - 1.27) / .26)
    frequency = (748 + 156 * two_tone) * approach
    phase = 2 * np.pi * np.cumsum(frequency) / SR
    attack = np.sin(np.pi / 2 * np.clip(t / .25, 0, 1)) ** 2
    release = np.sin(np.pi / 2 * np.clip((duration - t) / .55, 0, 1)) ** 2
    return attack * release * (np.sin(phase) + .24 * np.sin(2 * phase) + .08 * np.sin(3 * phase))


def s_daysettle():
    c = canvas(1.2)
    for i, f in enumerate((587, 784, 988, 1175)):
        place(c, bell(f, .8, 4.5), i * .13)
    place(c, pluck(196, .9, 3.5), 0, .35)
    return room(c, .15, .4)


# --- 新增：经济 ---
def s_moneyin():
    c = canvas(.5)
    for i, f in enumerate((1568, 1976, 2349)):
        place(c, bell(f, .3, 14, 1.2), i * .05, .8 - .1 * i)
    return c


def s_moneyout():
    c = canvas(.4)
    place(c, bell(1175, .3, 14), 0, .8)
    place(c, whoosh(.2, 2500, 700, .5), .02, .3)
    return c


def s_cashregister():
    c = canvas(.9)
    place(c, burst(.04, 800, 4000, 70), 0, .6)
    place(c, mallet(300, .08, 40), 0, .5)
    place(c, bell(2093, .8, 3.8, 1.1), .08)
    place(c, bell(2637, .6, 5, 1.1), .1, .5)
    return c


def s_payday():
    r = np.random.default_rng(5)
    c = canvas(1.0)
    for i in range(10):
        place(c, bell(r.choice([1568, 1760, 1976, 2349]), .25, 16, 1.2), .05 + i * .04, r.uniform(.4, .8))
    place(c, bell(784, .8, 5), .45, .6)
    place(c, bell(1175, .8, 5), .52, .55)
    return room(c, .1, .3)


def s_stocktrade():
    c = canvas(.5)
    for i in range(3):
        place(c, burst(.012, 2000, 6000, 220), i * .045, .45)
    place(c, bell(1319, .35, 11), .16, .7)
    return c


def s_loanapproved():
    c = canvas(.8)
    place(c, thump(110, 65, .2, 22), 0, .9)
    place(c, burst(.03, 500, 2500, 80), 0, .4)
    place(c, bell(659, .6, 6), .15)
    place(c, bell(988, .6, 6), .24, .85)
    return room(c, .1, .3)


def s_hire():
    c = canvas(.8)
    for i, p in enumerate((67, 71, 74, 79)):
        place(c, mallet(midi(p), .35, 9), i * .09)
    place(c, bell(midi(86), .6, 6), .36, .5)
    return room(c, .12, .3)


def s_expandshop():
    c = canvas(1.6)
    for i, p in enumerate((55, 62, 67, 71, 74, 79)):
        place(c, bell(midi(p), 1.0, 3.5), i * .1, .8)
    place(c, bell(midi(86), 1.2, 3), .65, .5)
    for i in range(6):
        place(c, bell(midi(98 - i), .3, 14), .7 + i * .05, .25)
    return room(c, .18, .5)


def s_orderplaced():
    c = canvas(.3)
    place(c, mallet(2200, .03, 120), 0, .5)
    place(c, burst(.14, 1500, 6000, 25, .01), .05, .35)
    place(c, mallet(900, .1, 28), .12, .5)
    return c


def s_orderdone():
    c = canvas(.6)
    place(c, bell(1319, .5, 7), 0)
    place(c, bell(1760, .5, 7), .1, .85)
    place(c, bell(2093, .5, 8), .2, .7)
    return c


def s_orderexpired():
    c = canvas(.5)
    place(c, mallet(262, .4, 7), 0)
    place(c, mallet(208, .4, 7), .16, .85)
    return c


# --- 新增：时间 / 存档 ---
def s_newday():
    c = canvas(1.6)
    for i, p in enumerate((74, 79, 83, 86)):
        place(c, bell(midi(p), 1.0, 3.8), .1 + i * .16)
    place(c, chirp(3400, 4300, .12, 10), .02, .22)
    place(c, chirp(3600, 4700, .1, 12), .86, .18)
    return room(c, .16, .5)


def s_nightfall():
    c = canvas(1.4)
    place(c, bell(midi(79), 1.1, 3.5), 0, .85)
    place(c, bell(midi(74), 1.2, 3.5), .28, .85)
    place(c, bell(midi(67), 1.3, 3.2), .56, .8)
    return room(c, .2, .6)


def s_wakeup():
    c = canvas(1.0)
    for i in range(2):
        place(c, bell(1047, .4, 8), i * .32)
        place(c, bell(1319, .4, 8), i * .32 + .08, .8)
    return room(c, .1, .3)


def s_autosave():
    return mallet(1560, .09, 36) * .6


def s_savedone():
    c = canvas(.3)
    place(c, mallet(1175, .1, 30), 0, .8)
    place(c, mallet(1568, .12, 30), .07)
    return c


# --- 新增：家 / 世界 ---
def s_furnitureplace():
    c = canvas(.3)
    place(c, thump(190, 90, .2, 22), 0)
    place(c, burst(.05, 500, 2500, 60), 0, .5)
    place(c, mallet(380, .12, 30), 0, .35)
    return c


def s_furniturerotate():
    c = canvas(.3)
    place(c, whoosh(.14, 900, 2200, .5), 0, .35)
    place(c, mallet(900, .08, 40), .12, .6)
    return c


def s_furnitureremove():
    c = canvas(.35)
    place(c, sweep(700, 220, .16, 12), 0, .5)
    place(c, burst(.18, 800, 4000, 20), .02, .4)
    return c


def s_dooropen():
    c = canvas(.5)
    place(c, mallet(330, .06, 55), 0, .8)
    place(c, burst(.05, 600, 3000, 60), 0, .5)
    place(c, glide_bp(noise(.35) * np.minimum(1, T(.35) / .03) * np.exp(-6 * T(.35)), 300, 700, 1.3, 6) * .55, .06)
    return c


def s_doorbell():
    c = canvas(1.2)
    place(c, bell(659, 1.0, 3.5), 0)
    place(c, bell(523, 1.1, 3.2), .4, .9)
    return room(c, .12, .35)


def s_parceldrop():
    c = canvas(.5)
    place(c, thump(120, 60, .25, 18), 0)
    place(c, burst(.25, 400, 3000, 15), .01, .4)
    place(c, mallet(300, .1, 40), .12, .3)
    return c


def s_camerashutter():
    c = canvas(.3)
    place(c, mallet(2400, .03, 120) + burst(.015, 2500, 8000, 200), 0, .7)
    place(c, mallet(1700, .04, 100) + burst(.02, 1500, 6000, 180), .07, .65)
    return c


# --- 新增：赛车 / 球类 ---
def s_racebeep():
    return tone(880, .2, .006, .03) * .8


def s_racego():
    c = canvas(.75)
    place(c, tone(1320, .5, .006, .08) * .7)
    place(c, tone(880, .5, .006, .08) * .5)
    place(c, tone(1760, .5, .006, .08) * .25)
    return c


def s_racefinish():
    c = canvas(1.8)
    for i, p in enumerate((72, 76, 79, 84, 88)):
        place(c, bell(midi(p), 1.0, 3.5), i * .08)
    place(c, burst(1.3, 4000, 9000, 2.6, .003), .35, .35)
    return room(c, .15, .5)


def s_racecrash():
    c = canvas(.9)
    place(c, burst(.5, 100, 4000, 7), 0, .8)
    place(c, thump(160, 40, .5, 7), 0, 1.0)
    place(c, bell(1900, .5, 12, .5), .02, .2)
    place(c, burst(.2, 2000, 7000, 22), .15, .3)
    return c


def s_racelap():
    c = canvas(.5)
    place(c, bell(1047, .4, 8), 0)
    place(c, bell(1568, .45, 8), .1, .85)
    return c


def whistle(d, trill=True):
    t = T(d)
    f = 2850 + (70 * np.sin(2 * np.pi * 26 * t) if trill else 0)
    ph = 2 * np.pi * np.cumsum(f) / SR
    x = np.sin(ph) * .6 + .2 * np.sin(2 * ph) + .35 * bp(noise(d), 2500, 5200)
    return x * np.minimum(1, t / .015) * np.minimum(1, np.maximum(0, d - t) / .05)


def s_whistleshort():
    return whistle(.28) * .8


def s_whistlelong():
    c = canvas(1.0)
    place(c, whistle(.9), 0)
    return c


def crowd(d, swell, bright=1.0, r=np.random.default_rng(9)):
    t = T(d)
    n = noise(d)
    x = bp(n, 350, 3200) * .8 + 1.3 * bp(n, 650, 1100) + .6 * bp(n, 1700, 2400)
    env = np.clip(t / swell, 0, 1) ** 1.5 * np.exp(-np.maximum(0, t - swell) * 2.2)
    return x * env * bright


def s_goalcheer():
    d = 1.8
    c = crowd(d, .35)
    r = np.random.default_rng(11)
    for _ in range(22):
        at = r.uniform(.1, 1.4)
        place(c, burst(.02, 1500, 5500, 150) * r.uniform(.5, 1.0), at, .35)
    place(c, bell(1047, .8, 4), .02, .25)
    return c * .8


def s_crowdgroan():
    d = 1.4
    n = noise(d)
    t = T(d)
    x = glide_bp(n, 900, 420, 1.5, 10) * 1.6 + glide_bp(n, 1800, 900, 1.5, 8) * .6
    env = np.clip(t / .2, 0, 1) * np.exp(-np.maximum(0, t - .3) * 2.4)
    return x * env * .9


def s_basketbounce():
    c = canvas(.3)
    place(c, thump(170, 95, .22, 20), 0)
    place(c, burst(.03, 800, 3500, 100), 0, .35)
    return c


def s_basketswish():
    d = .45
    t = T(d)
    x = hp(noise(d), 2200) * np.sin(np.pi * np.clip(t / d, 0, 1)) ** 1.5
    return x * .6


def s_basketrim():
    c = canvas(.8)
    place(c, bell(740, .7, 5, .5), 0, .5)
    place(c, bell(1340, .5, 8, .5), 0, .3)
    place(c, thump(150, 70, .15, 30), 0, .5)
    place(c, burst(.05, 1500, 6000, 60), 0, .4)
    return c


def s_golfhit():
    c = canvas(.5)
    place(c, mallet(1900, .08, 60) + burst(.02, 2500, 8000, 180), 0, .8)
    place(c, thump(150, 80, .15, 28), 0, .4)
    place(c, bell(3200, .4, 14, .4), 0, .25)
    return c


# --- 新增：休闲娱乐 ---
def s_pachinkolaunch():
    c = canvas(.5)
    place(c, mallet(300, .08, 45) + burst(.03, 1200, 5000, 100), 0, .7)
    place(c, sweep(500, 1800, .3, 4), .03, .25)
    return c


def s_pachinkopin():
    return (mallet(2900, .05, 90) + .5 * mallet(4100, .04, 120)) * .45


def s_pachinkowin():
    r = np.random.default_rng(13)
    c = canvas(2.0)
    for i, p in enumerate((72, 76, 79, 84, 88, 91)):
        place(c, bell(midi(p), 1.0, 4), i * .09)
    for i in range(24):
        place(c, bell(r.choice([2093, 2349, 2637, 3136]), .25, 18, 1.2), .5 + i * .05, r.uniform(.2, .5))
    return room(c, .15, .5)


def s_clawmove():
    d = .5
    t = T(d)
    x = sweep(110, 160, d) * .4 + bp(noise(d), 300, 1100) * .3
    x *= (.8 + .2 * np.sin(2 * np.pi * 22 * t))
    return x * np.minimum(1, t / .04) * np.minimum(1, (d - t) / .06)


def s_clawgrab():
    c = canvas(.3)
    place(c, mallet(240, .12, 35) + burst(.03, 800, 3500, 80), 0, .8)
    place(c, mallet(700, .1, 40), .08, .6)
    return c


def s_clawwin():
    c = canvas(1.0)
    for i, p in enumerate((72, 76, 79, 84)):
        place(c, mallet(midi(p), .4, 8), i * .08)
    place(c, bell(midi(91), .7, 5), .35, .6)
    place(c, thump(120, 60, .2, 20), .55, .5)
    return room(c, .12, .3)


def s_carddeal():
    d = .14
    t = T(d)
    x = hp(noise(d), 3000) * np.exp(-26 * t) * np.minimum(1, t / .004)
    return x * .9


def s_chipdrop():
    c = canvas(.22)
    place(c, mallet(2100, .06, 80) + burst(.015, 3000, 8000, 200), 0, .8)
    place(c, mallet(1700, .06, 80), .05, .6)
    return c


def s_billiardhit():
    c = canvas(.2)
    place(c, mallet(2300, .08, 70) + burst(.012, 3000, 8000, 250), 0, .8)
    place(c, thump(180, 100, .1, 40), 0, .3)
    return c


def s_billiardpocket():
    c = canvas(.8)
    for i in range(6):
        place(c, burst(.06, 300, 1500, 40), i * .05, .4)
    place(c, thump(150, 70, .2, 18), .3, .7)
    place(c, mallet(520, .12, 30), .3, .3)
    return c


def s_scratchrub():
    d = .22
    t = T(d)
    x = bp(noise(d), 1500, 6000) * (.6 + .4 * np.sin(2 * np.pi * 45 * t))
    return x * np.minimum(1, t / .02) * np.minimum(1, (d - t) / .05) * .6


def s_scratchwin():
    c = canvas(1.0)
    for i, p in enumerate((79, 83, 86, 91)):
        place(c, bell(midi(p), .6, 6), i * .07)
    for i in range(8):
        place(c, bell(2400 + 180 * i, .2, 20), .3 + i * .04, .3)
    return room(c, .12, .3)


def s_amusementbell():
    c = canvas(1.4)
    for i in range(3):
        place(c, bell(1319, .5, 7), i * .28)
        place(c, bell(1760, .5, 8), i * .28 + .14, .6)
    return room(c, .12, .35)


# --- 新增：钓鱼 ---
def s_fishingcast():
    c = canvas(.7)
    place(c, whoosh(.3, 800, 3500, .5), 0, .6)
    place(c, sweep(300, 900, .1, 20), .32, .6)
    place(c, burst(.2, 600, 4000, 15), .32, .4)
    return c


def s_fishcatch():
    c = canvas(1.3)
    place(c, burst(.35, 500, 5000, 9), 0, .6)
    place(c, sweep(250, 800, .15, 14), 0, .5)
    for i, p in enumerate((72, 76, 79, 84)):
        place(c, bell(midi(p), .6, 6), .25 + i * .08)
    return room(c, .12, .3)


def s_fishescape():
    c = canvas(.6)
    place(c, mallet(1800, .1, 60) + burst(.02, 3000, 8000, 150), 0, .5)
    place(c, sweep(900, 240, .4, 6, .8), .02, .5)
    return c


# --- 新增：直播间礼物 6 档 ---
def s_gift(tier):
    def f():
        c = canvas([.9, 1.0, 1.2, 1.6, 2.0, 3.2][tier - 1])
        if tier == 1:
            place(c, bell(midi(86), .7, 6), 0)
        elif tier == 2:
            place(c, bell(midi(79), .7, 5), 0)
            place(c, bell(midi(86), .8, 5), .1, .85)
        elif tier == 3:
            for i, p in enumerate((79, 83, 86)):
                place(c, bell(midi(p), .8, 5), i * .09)
            place(c, burst(.5, 5000, 10000, 5), .1, .12)
        elif tier == 4:
            for i, p in enumerate((72, 76, 79, 83, 88)):
                place(c, bell(midi(p), 1.0, 4), i * .08)
            for i in range(10):
                place(c, bell(2200 + 220 * i, .3, 16), .35 + i * .05, .25)
        elif tier == 5:
            for i, p in enumerate((67, 71, 74, 79, 83, 86, 91)):
                place(c, bell(midi(p), 1.2, 3.8), i * .08, .8)
            r = np.random.default_rng(17)
            for i in range(18):
                place(c, bell(r.choice([2349, 2637, 3136, 3520]), .3, 15), .45 + i * .055, r.uniform(.15, .35))
        else:
            c2 = canvas(3.2)
            place(c2, sweep(500, 2600, .7, 0, 1.4) * np.minimum(1, T(.7) / .1) * .5 + whoosh(.7, 600, 5000, .5) * .35, 0)
            place(c2, thump(80, 28, .9, 5), .72, 1.0)
            place(c2, burst(.7, 100, 3000, 4), .72, .6)
            r = np.random.default_rng(19)
            for i in range(70):
                at = .78 + r.exponential(.6)
                if at < 2.9:
                    place(c2, burst(.03, 3000, 9000, 120) * r.uniform(.4, 1), at, .35)
            for i, p in enumerate((79, 83, 86, 91, 95)):
                place(c2, bell(midi(p), 1.3, 3.2), .85 + i * .1, .5)
            c = c2
        return room(c, .15, .5)
    return f


# --- 新增：社交 / 其他 ---
def s_messagein():
    c = canvas(.4)
    place(c, mallet(1568, .1, 38), 0)
    place(c, mallet(2093, .14, 30), .08, .85)
    return c


def s_messageout():
    c = canvas(.25)
    place(c, whoosh(.18, 700, 3000, .5), 0, .35)
    place(c, mallet(1760, .1, 40), .1, .6)
    return c


def s_heart():
    c = canvas(.9)
    place(c, bell(midi(79), .6, 6), 0)
    place(c, bell(midi(83), .7, 5), .12, .85)
    for i in range(5):
        place(c, bell(2600 + 260 * i, .3, 17), .25 + i * .05, .2)
    return room(c, .15, .4)


def s_levelup():
    c = canvas(1.6)
    for i, p in enumerate((67, 71, 74, 79, 83, 86)):
        place(c, bell(midi(p), 1.0, 4), i * .085)
    place(c, bell(midi(91), 1.2, 3.5), .55, .7)
    place(c, burst(.9, 4500, 10000, 4), .5, .12)
    return room(c, .15, .5)


# ---------------- 环境声（循环） ----------------
def loopify(x, d, xf=2.0):
    L = int(d * SR)
    n = int(xf * SR)
    out = x[:L].copy()
    fade = np.linspace(0, 1, n)
    out[:n] = x[:n] * fade + x[L:L + n] * (1 - fade)
    return out


def amb_base(d, fn, xf=2.0):
    x = fn(d + xf)
    return loopify(x, d, xf)


def slow_mod(d, rate, depth, seed):
    r = np.random.default_rng(seed)
    n = int(d * SR)
    ctrl = lp(r.normal(0, 1, n), rate, 1)
    ctrl /= max(abs(ctrl).max(), 1e-9)
    return 1 + depth * ctrl


def a_rain(d):
    t = T(d)
    drops = canvas(d)
    r = np.random.default_rng(21)
    for _ in range(int(d * 90)):
        place(drops, burst(.012, 3000, 9000, 260), r.uniform(0, d - .02), r.uniform(.1, .35))
    return lp((hp(noise(d), 2500) * .22 + bp(noise(d), 500, 1800) * .16) * slow_mod(d, 1.2, .18, 22) + drops * .5, 9000)


def a_street(d):
    r = np.random.default_rng(23)
    x = bp(noise(d), 500, 1800) * .014
    for _ in range(int(d / 6)):
        at = r.uniform(0, d - 3)
        dur = r.uniform(1.4, 2.6)
        tt = T(dur)
        car = bp(noise(dur), 490, 1800) * np.sin(np.pi * tt / dur) ** 2
        place(x, car, at, r.uniform(.04, .075))
    return x


def a_shop(d):
    x = bp(noise(d), 650, 2500) * .014
    r = np.random.default_rng(27)
    for _ in range(int(d / 5)):
        place(x, burst(.02, 800, 3000, 120), r.uniform(0, d - .05), r.uniform(.04, .1))
    return x


def a_lake(d):
    r = np.random.default_rng(29)
    x = canvas(d)
    for at in np.arange(.6, d - 1, 1.45):
        length = r.uniform(.4, .75)
        splash = bp(noise(length), 610, 2800) * np.sin(np.pi * T(length) / length) ** 2
        place(x, splash, at + r.uniform(0, .4), r.uniform(.07, .13))
    for _ in range(int(d / 5)):
        at = r.uniform(0, d - 1)
        place(x, chirp(r.uniform(2800, 3600), r.uniform(3800, 5200), .09, 14), at, .06)
        place(x, chirp(r.uniform(3000, 3700), r.uniform(3700, 5000), .08, 14), at + .13, .05)
    return x


def a_park(d):
    r = np.random.default_rng(31)
    x = canvas(d)
    for _ in range(int(d * .9)):
        at = r.uniform(0, d - 1)
        base = r.uniform(2400, 4200)
        for j in range(r.integers(2, 6)):
            place(x, chirp(base, base * r.uniform(1.1, 1.45), r.uniform(.05, .1), 12), at + j * r.uniform(.09, .16), r.uniform(.04, .1))
    return x


def a_night(d):
    r = np.random.default_rng(37)
    x = canvas(d)
    for k in range(3):
        base = 4300 + 150 * k
        starts = np.cumsum(r.uniform(.5, .9, int(d / .5)))
        for s0 in starts:
            if s0 > d - .6:
                break
            for j in range(3):
                pt = T(.035)
                place(x, np.sin(2 * np.pi * base * pt) * np.sin(np.pi * pt / .035) * .05, s0 + j * .055, .55 - .12 * k)
    return x


# ---------------- 目录 ----------------
# (枚举名, 分类, 增益, 冷却秒, 构造函数, 用途, 建议触发位置, 已接线)
CATALOG = [
    # 旧音效（重做，枚举名不变，已接线）
    ("Click", "界面", .26, .065, s_click, "按钮点击", "Ui.FlatSkin.cs 按钮点击", True),
    ("Coin", "经济", .62, .28, s_coin, "顾客付款、拼装小游戏得分", "GameController.cs 顾客付款事件；BuildMinigame.cs", True),
    ("Bell", "场景", .45, .8, s_bell, "顾客进店门铃", "GameController.cs ShopGuestEvent.Entered", True),
    ("Error", "界面", .54, .25, s_error, "操作失败、条件不满足", "GameController.OnFailed 等", True),
    ("Success", "界面", .5, .2, s_success, "任务完成、一般成功", "GameUi.Quests.cs；GameController.cs", True),
    ("Purchase", "经济", .6, .2, s_purchase, "下单、批发、购物车结算", "GameUi.Cart.cs / Wholesale / OnlineParcels", True),
    ("Arrival", "场景", .5, .35, s_arrival, "到达目的地、顾客到店", "GameController.OnTripArrived；露天地点到达", True),
    ("Notification", "界面", .48, .3, s_notification, "一般通知", "GameController.OnEventCgNotice 普通带图通知", True),
    ("ShopGuestLeaves", "场景", .44, .85, s_guestleaves, "顾客离店", "GameController.cs ShopGuestEvent.Left", True),
    ("Cooking", "场景", .36, 1.7, s_cooking, "餐厅出餐煎炒", "ShopInteriorView.RestaurantWork.cs", True),
    ("Dining", "场景", .3, 3.2, s_dining, "餐厅用餐碰杯", "ShopInteriorView.RestaurantWork.cs", True),
    ("CatMeow", "场景", .46, 4, s_catmeow, "猫叫", "ShopInteriorView.Pets.cs", True),
    ("DogBark", "场景", .4, 4, s_dogbark, "狗叫", "ShopInteriorView.Pets.cs", True),
    ("PhoneRing", "场景", .5, .85, s_phonering, "来电", "GameUi.Districts.cs", True),
    ("PartLatch", "场景", .55, .08, s_partlatch, "装机配件扣合", "BuildMinigame.cs", True),
    ("BoxOpen", "场景", .46, .23, s_boxopen, "拆箱", "GameUi.Home 打开住所纸箱储物", True),
    ("StockThud", "场景", .48, .22, s_stockthud, "放货上架", "ShopInteriorView.Interactions.cs", True),
    ("FloatSplash", "钓鱼", .46, .25, s_floatsplash, "鱼漂入水", "GameUi.Fishing.cs FishingPhase.Waiting", True),
    ("FishBite", "钓鱼", .5, .35, s_fishbite, "鱼咬钩", "GameUi.Fishing.cs FishingPhase.Bite", True),
    ("Reel", "钓鱼", .43, .22, s_reel, "收线", "GameUi.Fishing.cs FishingPhase.Fighting", True),
    ("Paddle", "场景", .37, .26, s_paddle, "划桨", "GameUi.ParkRowing.cs", True),
    ("Kick", "运动", .54, .16, s_kick, "踢球", "GameController.FiveAside.cs、GameUi.OnsitePlay.cs", True),
    ("TyreScrub", "运动", .24, .24, s_tyrescrub, "赛车轮胎摩擦", "RaceTrackView.cs", True),
    # 新增：界面
    ("WindowOpen", "界面", .3, .12, s_windowopen, "窗口弹出", "GameUi.OpenWindow 首次打开普通窗口", True),
    ("WindowClose", "界面", .28, .12, s_windowclose, "窗口关闭", "GameUi.CloseWindow 手动关闭窗口", True),
    ("TabSwitch", "界面", .26, .08, s_tabswitch, "页签切换", "Ui.FlatSkin 页签按钮", True),
    ("ToggleOn", "界面", .28, .08, s_toggleon, "开关打开、勾选", "GameUi.AgencyMap 启用街道人流图层", True),
    ("ToggleOff", "界面", .28, .08, s_toggleoff, "开关关闭、取消勾选", "GameUi.AgencyMap 关闭街道人流图层", True),
    ("SliderTick", "界面", .2, .05, s_slidertick, "滑条或数量步进一格", "GameUi.Quantities 调整数量；MainMenu 音量每跨 5%", True),
    ("Confirm", "界面", .42, .2, s_confirm, "重要确认：签约、结算", "GameUi 确认操作或签约，无更具体操作音时", True),
    ("Cancel", "界面", .3, .15, s_cancel, "取消、返回", "GameUi 取消确认、签约或借款申请", True),
    ("PopupAlert", "界面", .46, .4, s_popupalert, "重要弹窗：事件、通知卡", "GameUi.OpenPopup、ShowEvent，无专属提示音时", True),
    ("DaySettle", "界面", .5, 1.0, s_daysettle, "日结报表弹出", "GameSession.Shops 当前店铺日结", True),
    # 新增：经济
    ("MoneyIn", "经济", .5, .25, s_moneyin, "收到钱：租金、分红、卖出", "GameController.OnLedgerAudio 租金、分红等入账", True),
    ("MoneyOut", "经济", .42, .25, s_moneyout, "付出钱：房租、罚款、还款", "GameController.OnLedgerAudio 房租、罚款和还款扣款", True),
    ("CashRegister", "经济", .5, .3, s_cashregister, "批量成交、收银", "GameSession.Shops 当前店铺批量成交", True),
    ("Payday", "经济", .5, 1.0, s_payday, "发工资、月结", "GameController.OnLedgerAudio 发薪或打工工资到账", True),
    ("StockTrade", "经济", .46, .3, s_stocktrade, "证券买入、卖出成交", "GameController.OnLedgerAudio 证券或指数成交、做空结算", True),
    ("LoanApproved", "经济", .5, .5, s_loanapproved, "贷款批准", "GameController.OnLedgerAudio 贷款到账", True),
    ("Hire", "经济", .48, .5, s_hire, "招到员工", "GameSession 员工录用或首次排班成功", True),
    ("ExpandShop", "经济", .55, 1.0, s_expandshop, "店铺扩建", "GameController.OnShopExpanded 店铺扩建成功", True),
    ("OrderPlaced", "经济", .36, .3, s_orderplaced, "客户下单", "GameSession.Shops 客户订单生成", True),
    ("OrderDone", "经济", .48, .4, s_orderdone, "订单交付", "GameSession.Shops 客户订单交付", True),
    ("OrderExpired", "经济", .4, .4, s_orderexpired, "订单过期或取消", "GameSession.Shops 订单过期或取消", True),
    # 新增：时间与存档
    ("NewDay", "时间", .5, 2.0, s_newday, "新的一天", "GameController.OnNewDayAudio 清醒跨日", True),
    ("NightFall", "时间", .45, 2.0, s_nightfall, "到 20:00 进入夜晚", "GameController.UpdateClockAudio 跨过 20:00", True),
    ("WakeUp", "时间", .42, 1.5, s_wakeup, "睡醒、休息结束", "GameUi.Home 结束睡眠并进入起床画面", True),
    ("Autosave", "时间", .2, 1.0, s_autosave, "自动存档指示", "GameController 自动存档成功", True),
    ("SaveDone", "时间", .34, .6, s_savedone, "手动存档完成", "GameController 手动存档成功", True),
    # 新增：家与世界
    ("FurniturePlace", "家居", .5, .15, s_furnitureplace, "摆放家具、货架", "GameController.Placement 摆放成功", True),
    ("FurnitureRotate", "家居", .32, .1, s_furniturerotate, "旋转", "GameController.Placement 旋转摆放预览", True),
    ("FurnitureRemove", "家居", .4, .15, s_furnitureremove, "收起或出售家具", "GameController.Placement 收起；GameUi.FurnitureBuyback 发出回收", True),
    ("DoorOpen", "场景", .4, .5, s_dooropen, "开门进入室内", "GameController.ShowEnteredPlace 进入室内", True),
    ("Doorbell", "场景", .46, 2.0, s_doorbell, "快递员按门铃", "GameSession.Home 包裹送达且玩家在收件地点", True),
    ("ParcelDrop", "场景", .5, .4, s_parceldrop, "包裹到货放下", "GameSession.Home 包裹送达且玩家不在收件地点", True),
    ("CameraShutter", "场景", .46, .3, s_camerashutter, "拍照", "GameController.OnsitePlay 保存照片成功", True),
    # 新增：赛车与球类
    ("RaceBeep", "运动", .5, .5, s_racebeep, "起跑倒计时 3、2、1", "GameController.Racing 起跑灯 3、2、1", True),
    ("RaceGo", "运动", .56, .8, s_racego, "起跑 GO", "GameController.Racing 起跑灯归零", True),
    ("RaceFinish", "运动", .55, 2.0, s_racefinish, "冲线、完赛", "GameController.Racing 有效完赛", True),
    ("RaceCrash", "运动", .6, .6, s_racecrash, "碰撞", "GameController.Racing 碰撞计数增加", True),
    ("RaceLap", "运动", .42, .8, s_racelap, "完成一圈", "GameController.Racing 完成非末圈", True),
    ("WhistleShort", "运动", .46, .5, s_whistleshort, "开球短哨", "GameController.FiveAside 开球", True),
    ("WhistleLong", "运动", .5, 1.5, s_whistlelong, "终场哨", "GameController.FiveAside、GameUi.OnsitePlay 球赛结束", True),
    ("GoalCheer", "运动", .55, 2.0, s_goalcheer, "进球欢呼", "GameController.FiveAside 玩家进球；GameUi.OnsitePlay 点球命中", True),
    ("CrowdGroan", "运动", .5, 2.0, s_crowdgroan, "没进的叹息", "球赛对方进球、点球落空或篮球偏出", True),
    ("BasketBounce", "运动", .5, .2, s_basketbounce, "篮球落地", "GameUi.OnsitePlay 篮球运球练习或投篮被封盖", True),
    ("BasketSwish", "运动", .42, .5, s_basketswish, "空心入网", "GameUi.OnsitePlay 投篮命中", True),
    ("BasketRim", "运动", .48, .5, s_basketrim, "打铁", "GameUi.OnsitePlay 投篮擦筐未中", True),
    ("GolfHit", "运动", .5, .3, s_golfhit, "高尔夫击球", "GameUi.OnsitePlay 第 57、58 项高尔夫活动出杆", True),
    # 新增：休闲娱乐
    ("PachinkoLaunch", "休闲", .42, .12, s_pachinkolaunch, "弹珠发射", "GameUi.LeisureGames 实际发射钢珠", True),
    ("PachinkoPin", "休闲", .26, .04, s_pachinkopin, "弹珠撞钉", "GameUi.LeisureGames 实际撞击钉柱", True),
    ("PachinkoWin", "休闲", .56, 1.5, s_pachinkowin, "钢珠返奖", "GameUi.LeisureGames 返奖珠结算", True),
    ("ClawMove", "休闲", .3, .6, s_clawmove, "夹娃娃机移动", "GameUi.LeisureGames 夹爪位置变化", True),
    ("ClawGrab", "休闲", .42, .3, s_clawgrab, "抓取", "GameUi.LeisureGames 夹爪开始下降", True),
    ("ClawWin", "休闲", .5, 1.0, s_clawwin, "抓到娃娃", "GameUi.LeisureGames 抓取到奖品", True),
    ("CardDeal", "休闲", .4, .1, s_carddeal, "发牌", "GameUi.LeisureGames 开局、新一手及翻公共牌", True),
    ("ChipDrop", "休闲", .4, .1, s_chipdrop, "下注筹码", "GameUi.LeisureGames 下注或跟注实际投入筹码", True),
    ("BilliardHit", "休闲", .46, .15, s_billiardhit, "台球击球、碰球", "GameUi.LeisureGames 出杆或球与球有效碰撞", True),
    ("BilliardPocket", "休闲", .46, .3, s_billiardpocket, "台球进袋", "GameUi.LeisureGames 球落袋", True),
    ("ScratchRub", "休闲", .3, .15, s_scratchrub, "刮刮乐刮擦", "ScratchTicketGraphic 刮开新位置", True),
    ("ScratchWin", "休闲", .5, .8, s_scratchwin, "刮中奖", "GameController.OnLedgerAudio 中奖金额到账", True),
    ("AmusementBell", "休闲", .44, 1.5, s_amusementbell, "游乐场项目开始", "GameUi.Amusement 进入项目镜头", True),
    # 新增：钓鱼
    ("FishingCast", "钓鱼", .44, .5, s_fishingcast, "抛竿", "GameUi.Fishing 进入抛竿阶段", True),
    ("FishCatch", "钓鱼", .52, 1.0, s_fishcatch, "钓到鱼", "GameUi.Fishing 成功收竿", True),
    ("FishEscape", "钓鱼", .44, .6, s_fishescape, "鱼脱钩、断线", "GameUi.Fishing 鱼脱钩或断线", True),
    # 新增：直播间礼物 6 档，与 docs/art-direction/concept/直播间送礼物-20261202 的六档一一对应
    ("Gift1", "直播", .36, .15, s_gift(1), "礼物 1：加油牌（10 元）", "GameUi.KolGifts.PlayKolGiftFx 送礼成功，按档播放", True),
    ("Gift2", "直播", .4, .15, s_gift(2), "礼物 2：热奶茶（50 元）", "GameUi.KolGifts.PlayKolGiftFx 送礼成功，按档播放", True),
    ("Gift3", "直播", .44, .15, s_gift(3), "礼物 3：应援灯（100 元）", "GameUi.KolGifts.PlayKolGiftFx 送礼成功，按档播放", True),
    ("Gift4", "直播", .5, .15, s_gift(4), "礼物 4：鲜花束（500 元）", "GameUi.KolGifts.PlayKolGiftFx 送礼成功，按档播放", True),
    ("Gift5", "直播", .54, .15, s_gift(5), "礼物 5：星光礼盒（1,000 元）", "GameUi.KolGifts.PlayKolGiftFx 送礼成功，按档播放", True),
    ("Gift6", "直播", .6, .15, s_gift(6), "礼物 6：夜空烟花（5,000 元）", "GameUi.KolGifts.PlayKolGiftFx 送礼成功，按档播放", True),
    # 新增：社交与其他
    ("MessageIn", "社交", .36, .3, s_messagein, "手机收到消息", "带手机消息插图的随机事件或通知", True),
    ("MessageOut", "社交", .3, .2, s_messageout, "手机发出消息", "GameUi.CityLifePanels 成功发送邀约", True),
    ("Heart", "社交", .46, .6, s_heart, "好感度上升、约会心动", "GameSession.Romance 关键关系进展成功", True),
    ("LevelUp", "社交", .55, 2.0, s_levelup, "里程碑、阶段解锁", "GameController.CityLife 新片区解锁", True),
    ("AmbulanceSiren", "场景", .42, 3.0, s_ambulance_siren, "病倒入院时的救护车警笛", "GameUi.SleepBanner.ShowHospitalAdmission", True),
]

AMBIENCE = [
    ("Amb_Street", a_street, 24, "街道：远处车辆经过", "户外城区道路", .25),
    ("Amb_Shop", a_shop, 20, "店内：轻微声响", "进入自己或他人店铺室内", .16),
    ("Amb_Lake", a_lake, 28, "湖边：水波轻拍、远处鸟鸣", "旧塔湖畔、钓鱼、划船", .25),
    ("Amb_Park", a_park, 28, "公园：鸟鸣", "公园", .20),
    ("Amb_Night", a_night, 24, "夜晚：虫鸣", "20:00 到 05:00 户外", .17),
    ("Amb_Rain", a_rain, 24, "雨：雨点和雨幕", "CityClimate 下雨", .5),
]


# ---------------- 输出 ----------------
def seed_for(name):
    global rng
    rng = np.random.default_rng(zlib.crc32(name.encode()))


def finalize(x, peak=.7, fade_out=.006):
    x = np.nan_to_num(x)
    x = x - np.mean(x[:200]) * 0
    n = int(.001 * SR)
    x[:n] *= np.linspace(0, 1, n)
    m = int(fade_out * SR)
    x[-m:] *= np.linspace(1, 0, m)
    # 去掉尾部几乎静音的部分
    loud = np.nonzero(np.abs(x) > .002 * np.abs(x).max())[0]
    if len(loud):
        x = x[:min(len(x), loud[-1] + int(.05 * SR))]
        x[-m:] *= np.linspace(1, 0, min(m, len(x)))
    return x / max(np.abs(x).max(), 1e-9) * peak


def write_wav(path, x, rate=SR):
    path.parent.mkdir(parents=True, exist_ok=True)
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(pcm.tobytes())


def write_catalog():
    names = [c[0] for c in CATALOG]
    lines = ["// <auto-generated>", "// 由 tools/audio/render_sfx.py 生成，请勿手改；要改音效或增益请改脚本并重跑。", "// </auto-generated>",
             "namespace PCShopSell.Game.Runtime", "{", "    public enum Sfx", "    {"]
    lines += [f"        {n}," for n in names]
    lines += ["    }", "", "    public static partial class SoundFx", "    {",
              "        /// <summary>每个音效的播放增益与冷却秒数。</summary>",
              "        private static (float gain, float cooldown) Tuning(Sfx sfx) => sfx switch", "        {"]
    for n, _, g, cd, *_ in CATALOG:
        lines.append(f"            Sfx.{n} => ({g:.2f}f, {cd:.3f}f),")
    lines += ["            _ => (0.60f, 0.20f)", "        };", "", "#if UNITY_EDITOR",
              "        internal static readonly (Sfx Cue, string Category, string Description)[] PreviewCatalog =",
              "        {"]
    for n, cat, _, _, _, desc, _, _ in CATALOG:
        lines.append(f"            (Sfx.{n}, {json.dumps(cat, ensure_ascii=False)}, {json.dumps(desc, ensure_ascii=False)}),")
    lines += ["        };", "",
              "        internal static readonly (string Name, string Description)[] AmbiencePreviewCatalog =",
              "        {"]
    for n, _, _, desc, _, _ in AMBIENCE:
        lines.append(f"            ({json.dumps(n)}, {json.dumps(desc, ensure_ascii=False)}),")
    lines += ["        };", "#endif", "    }", "}", ""]
    CATALOG_CS.write_text("\n".join(lines), encoding="utf-8")


def write_markdown():
    wired = sum(1 for c in CATALOG if c[7])
    lines = ["# 音效清单", "",
             "> 由 `tools/audio/render_sfx.py` 自动生成，请勿手改。要改请改脚本并重跑。", "",
             f"共 {len(CATALOG)} 个短音效（已接线 {wired}，待接线 {len(CATALOG) - wired}）和 {len(AMBIENCE)} 条环境声。",
             "文件在 `Assets/Resources/Sfx/<枚举名>.wav`，环境声在 `Assets/Resources/Sfx/Ambience/`。", "",
             "## 短音效", "", "| 枚举名 | 分类 | 用途 | 触发位置 | 状态 |", "|---|---|---|---|---|"]
    for n, cat, g, cd, _, desc, hook, w in CATALOG:
        lines.append(f"| `{n}` | {cat} | {desc} | {hook} | {'已接线' if w else '待接线'} |")
    lines += ["", "## 环境声（循环）", "", "| 文件 | 内容 | 使用场景 | 状态 |", "|---|---|---|---|"]
    for n, _, d, desc, use, _ in AMBIENCE:
        lines.append(f"| `Ambience/{n}.wav`（{d} 秒） | {desc} | {use} | 已接线 |")
    CATALOG_MD.write_text("\n".join(lines) + "\n", encoding="utf-8")


def render_effects():
    for name, cat, g, cd, fn, desc, hook, w in CATALOG:
        seed_for(name)
        x = finalize(fn(), .7)
        write_wav(OUT / (name + ".wav"), x)
        print(f"{name}: {len(x) / SR:.2f} 秒")


def render_ambience():
    for name, fn, d, _, _, peak in AMBIENCE:
        seed_for(name)
        x = amb_base(d, fn)
        x = x / max(np.abs(x).max(), 1e-9) * peak
        write_wav(AMB / (name + ".wav"), resample_poly(x, 1, 2), SR // 2)
        print(f"{name}: {d} 秒（环境声）")
if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    scope = parser.add_mutually_exclusive_group()
    scope.add_argument("--catalog-only", action="store_true", help="只更新清单和 C#，保留现有音频文件。")
    scope.add_argument("--ambience-only", action="store_true", help="只生成循环环境声，同时更新清单。")
    args = parser.parse_args()
    if not args.catalog_only:
        if not args.ambience_only:
            render_effects()
        render_ambience()
    write_catalog()
    write_markdown()
