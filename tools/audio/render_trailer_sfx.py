"""宣传片（v71，98.7 秒）音效轨：用游戏自带音效（Assets/Resources/Sfx）按画面时间点铺设，另合成几个游戏里没有的
（摔桌子、车辆驶过、电扇）。由 render_trailer_score.py 调用，返回与配乐等长的立体声数组。

时间点来自逐帧看片：转场、字幕、界面弹窗、人物动作。要调某个音效，只改下面 build() 里的那一行。
"""
from pathlib import Path

import numpy as np
import soundfile as sf
from scipy.signal import butter, lfilter

RATE = 44100
ROOT = Path(__file__).resolve().parents[2]
SFX = ROOT / "Assets/Resources/Sfx"
_CACHE = {}


def lib(name):
    if name not in _CACHE:
        d, r = sf.read(str(SFX / (name + ".wav")))
        if d.ndim > 1:
            d = d.mean(1)
        assert r == RATE, (name, r)
        _CACHE[name] = d
    return _CACHE[name]


def _bp(x, lo, hi, order=2):
    b, a = butter(order, [lo / (RATE / 2), hi / (RATE / 2)], btype="band")
    return lfilter(b, a, x)


def _hp(x, fc, order=2):
    b, a = butter(order, fc / (RATE / 2), btype="high")
    return lfilter(b, a, x)


def _lp(x, fc, order=2):
    b, a = butter(order, fc / (RATE / 2), btype="low")
    return lfilter(b, a, x)


class Track:
    def __init__(self, seconds):
        self.n = int(seconds * RATE)
        self.buf = np.zeros((self.n, 2))
        self.rng = np.random.default_rng(71)

    def add(self, sig, t, g=.5, pan=0.0):
        s = int(t * RATE)
        if s < 0 or s >= self.n:
            return
        e = min(self.n, s + sig.size)
        sig = sig[:e - s]
        self.buf[s:e, 0] += sig * g * (1 - max(0, pan))
        self.buf[s:e, 1] += sig * g * (1 + min(0, pan))

    def sfx(self, name, t, g=.5, pan=0.0):
        self.add(lib(name), t, g, pan)

    def ambience(self, sig, t0, t1, rms=.03, fade_in=.5, fade_out=.6):
        n = int((t1 - t0) * RATE)
        reps = int(np.ceil(n / sig.size))
        x = np.tile(sig, reps)[:n].copy()
        x *= rms / max(np.sqrt((x ** 2).mean()), 1e-6)
        fi, fo = int(fade_in * RATE), int(fade_out * RATE)
        x[:fi] *= np.linspace(0, 1, fi)
        x[-fo:] *= np.linspace(1, 0, fo)
        self.add(x, t0, 1.0)

    def amb(self, name, t0, t1, rms=.03, **kw):
        d, r = sf.read(str(SFX / "Ambience" / (name + ".wav")))
        if d.ndim > 1:
            d = d.mean(1)
        self.ambience(d, t0, t1, rms, **kw)


# ---------------- 游戏里没有的几个音效 ----------------
def table_slam(rng):
    """被裁员：一拳砸在桌上，纸张抖动，笔杯跳一下。"""
    n = int(1.4 * RATE)
    t = np.arange(n) / RATE
    thump = np.sin(2 * np.pi * (110 * t - 55 * (1 - np.exp(-t * 9)) / 9)) * np.exp(-t * 16)
    body = _bp(rng.uniform(-1, 1, n), 160, 1400) * np.exp(-t * 38)
    crack = _hp(rng.uniform(-1, 1, n), 2500) * np.exp(-t * 90) * .5
    x = thump * .9 + body * .8 + crack
    # 纸张和桌上小物件被震得抖：两三下很轻的碰撞
    for at, lv in ((.09, .30), (.17, .20), (.26, .12), (.42, .08)):
        k = int(at * RATE)
        m = min(n - k, int(.05 * RATE))
        x[k:k + m] += _bp(rng.uniform(-1, 1, m), 900, 4200) * np.exp(-np.arange(m) / RATE * 70) * lv
    # 纸张沙沙声
    rustle = _bp(rng.uniform(-1, 1, n), 2500, 7000) * np.exp(-t * 4.5) * np.minimum(1, t / .05)
    rustle *= .5 + .5 * np.sin(2 * np.pi * 17 * t) ** 2
    x += rustle * .12
    return x / np.abs(x).max()


def passby(rng, dur=1.6, f0=420, f1=260, noise=.35):
    """车辆从旁边驶过：音调随多普勒下滑，响度先升后降。只留中高频，不要低频轰鸣。"""
    n = int(dur * RATE)
    t = np.arange(n) / RATE
    freq = f0 + (f1 - f0) / (1 + np.exp(-(t / dur - .5) * 9))
    ph = 2 * np.pi * np.cumsum(freq) / RATE
    raw = np.sin(ph) + .55 * np.sin(2 * ph) + .35 * np.sin(3 * ph) + .2 * np.sin(5 * ph)
    x = _hp(_lp(np.tanh(2.2 * raw), 3200), 180)
    x += _bp(rng.uniform(-1, 1, n), 600, 3200) * noise
    env = np.sin(np.pi * t / dur) ** 2
    return x * env / max(np.abs(x * env).max(), 1e-6)


def engine(rng, dur, rpm_fn, cyl=6, doppler=None, intake=.25, edge=1.6):
    """发动机：按点火频率（转速 / 60 × 缸数 / 2）逐拍打出排气脉冲，每个脉冲过一个排气管共鸣，
    再加进气的嘶声和轻微饱和。比锯齿波叠加得更像真发动机，低频不堆，听起来是清亮的「呜——」。
    rpm_fn(t) 返回每个采样点的转速；doppler(t) 返回音调倍率（驶过时用）。"""
    n = int(dur * RATE)
    t = np.arange(n) / RATE
    rpm = rpm_fn(t) * (1 + .008 * np.sin(2 * np.pi * 6.3 * t) + .004 * np.sin(2 * np.pi * 2.1 * t + 1))
    shift = doppler(t) if doppler is not None else 1.0
    fire = rpm / 60 * cyl / 2 * shift
    ph = np.cumsum(fire) / RATE
    idx = np.nonzero(np.diff(np.floor(ph)) > 0)[0] + 1
    imp = np.zeros(n)
    amp = 1 + rng.normal(0, .10, idx.size)
    amp[1::2] *= .82  # 两排气缸不完全一样，带一点起伏的颗粒感
    imp[idx] = amp
    ir_t = np.arange(int(.04 * RATE)) / RATE
    ir = (1.3 * np.sin(2 * np.pi * 125 * ir_t) * np.exp(-ir_t * 85)
          + .9 * np.sin(2 * np.pi * 245 * ir_t) * np.exp(-ir_t * 110)
          + .4 * edge * np.sin(2 * np.pi * 490 * ir_t) * np.exp(-ir_t * 150)
          + .2 * edge * np.sin(2 * np.pi * 980 * ir_t) * np.exp(-ir_t * 200))
    from scipy.signal import fftconvolve
    x = fftconvolve(imp, ir)[:n]
    load = np.clip((rpm - 2500) / 5000, 0, 1)
    x += _bp(rng.uniform(-1, 1, n), 700, 3200) * (.04 + .22 * load) * intake * 4
    x = _hp(_lp(np.tanh(1.5 * x / max(np.abs(x).max(), 1e-6)), 3600), 110)
    return x / max(np.abs(x).max(), 1e-6)


def rpm_curve(points):
    """points: [(秒, 转速), ...]，线性插值；换挡处写两个很近的点表示转速骤降。"""
    ts, rs = zip(*points)
    return lambda t: np.interp(t, ts, rs)


def passby_engine(rng, dur, rpm0, rpm1, cyl=6, intake=.25):
    """车辆驶过：多普勒让音调先高后低，音量先升后降。"""
    def dop(t):
        x = t / dur
        return 1.07 - .14 / (1 + np.exp(-(x - .5) * 11))
    env = lambda n: np.sin(np.pi * np.arange(n) / n) ** 1.6
    x = engine(rng, dur, rpm_curve([(0, rpm0), (dur, rpm1)]), cyl, dop, intake)
    return x * env(x.size)


def fan_hum(rng, dur):
    n = int(dur * RATE)
    t = np.arange(n) / RATE
    x = _bp(rng.uniform(-1, 1, n), 350, 2400) * (.8 + .2 * np.sin(2 * np.pi * 4.7 * t))
    return x


def build(total):
    T = Track(total + 5)
    rng = T.rng

    # ---- 0 到 5 秒：被裁员、空宿舍、「明天起，给自己打工」
    T.add(table_slam(rng), .42, .95)
    # ---- 5 到 17 秒：签合同、开张、顾客进店、收银雨
    T.sfx("WindowOpen", 4.97, .5)
    T.sfx("TabSwitch", 6.25, .3)
    T.sfx("TabSwitch", 6.5, .3)
    T.sfx("StockThud", 7.05, .5)
    T.sfx("Confirm", 7.28, .5)
    T.sfx("DoorOpen", 7.62, .5)
    T.amb("Amb_Shop", 7.6, 17.1, .028)
    T.sfx("Bell", 8.45, .35, -.3)
    T.sfx("Bell", 8.95, .3, .3)
    T.sfx("CatMeow", 9.6, .3, -.5)
    T.sfx("Bell", 11.25, .35)
    T.sfx("DogBark", 12.7, .28, -.4)
    T.sfx("CatMeow", 13.05, .25, -.5)
    T.sfx("Bell", 13.55, .35)
    T.sfx("Arrival", 14.0, .3)
    ts = np.sort(14.4 + 2.7 * rng.uniform(0, 1, 36) ** 1.35)
    for i, t in enumerate(ts):
        T.sfx(("Coin", "MoneyIn", "Coin")[i % 3], t, rng.uniform(.22, .38), rng.uniform(-.6, .6))
    T.sfx("CashRegister", 15.2, .45)
    T.sfx("CashRegister", 16.3, .45)

    # ---- 17 到 26 秒：「第一家店，攒出了第二家」、扩张
    T.sfx("ExpandShop", 18.85, .6)
    T.amb("Amb_Shop", 18.9, 24.6, .025)
    T.sfx("Bell", 19.8, .35, -.3)
    T.sfx("Hire", 20.7, .45)
    T.sfx("Bell", 21.55, .35, .3)
    T.sfx("Coin", 22.0, .35)
    T.sfx("Coin", 22.25, .3, .3)
    T.sfx("CashRegister", 22.55, .4)
    T.sfx("Bell", 23.7, .35)
    for t in (24.0, 24.2, 24.55):
        T.sfx("Coin", t, .33, rng.uniform(-.4, .4))

    # ---- 26 到 41 秒：股市暴涨、欢呼、暴跌、崩溃、重整
    T.sfx("StockTrade", 26.02, .55)
    T.sfx("MoneyIn", 26.6, .25, -.3)
    T.sfx("MoneyIn", 27.0, .25, .3)
    T.sfx("GoalCheer", 27.25, .6)
    T.sfx("Error", 28.74, .35)
    T.sfx("CrowdGroan", 28.78, .55)
    T.amb("Amb_Rain", 30.07, 31.85, .03, fade_in=.3, fade_out=.3)
    T.sfx("CrowdGroan", 30.3, .4, .3)
    T.sfx("NewDay", 31.85, .5)
    T.sfx("Bell", 32.45, .35)
    T.amb("Amb_Street", 31.85, 40.9, .018, fade_in=.6, fade_out=.5)
    T.sfx("TabSwitch", 32.8, .3)
    T.sfx("TabSwitch", 33.55, .3)
    T.sfx("Notification", 35.1, .4)
    T.sfx("Error", 36.55, .25)
    T.sfx("Notification", 38.05, .35)
    T.sfx("Error", 39.55, .25)

    # ---- 42 到 58.6 秒：街道、赛车、足球、夺冠
    T.amb("Amb_Street", 42.1, 44.5, .03, fade_in=.2, fade_out=.3)
    # 街道俯拍：电动车、货车、小轿车依次远远驶过（音量小）
    T.add(passby_engine(rng, 1.8, 5200, 4800, 2, .1), 41.9, .16, -.3)
    T.add(passby_engine(rng, 1.8, 3300, 3000, 4, .15), 43.0, .2, .3)
    T.add(passby_engine(rng, 1.6, 4200, 3700, 4, .2), 43.6, .22, -.2)
    # 赛道追尾镜头：青色赛车与白色赛车并排，持续的发动机声，中途换挡
    T.add(engine(rng, 3.75, rpm_curve([(0, 5200), (1.2, 7000), (1.28, 5100), (2.6, 7100), (2.68, 5300), (3.75, 6200)]), 6), 44.5, .33, -.25)
    T.add(engine(rng, 3.75, rpm_curve([(0, 4800), (1.5, 6900), (1.58, 4900), (3.0, 7000), (3.75, 6400)]), 6, edge=1.2), 44.5, .27, .3)
    T.sfx("TyreScrub", 45.7, .35, .2)
    T.sfx("TyreScrub", 46.9, .35, -.2)
    T.sfx("RaceLap", 47.7, .4)
    T.amb("Amb_Park", 48.23, 50.07, .02, fade_in=.2, fade_out=.3)
    T.sfx("WhistleShort", 48.3, .5)
    T.sfx("Kick", 48.9, .5, .2)
    T.sfx("Kick", 49.5, .45, -.2)
    T.sfx("WindowOpen", 50.15, .4)
    T.sfx("TabSwitch", 51.2, .35)
    T.sfx("TabSwitch", 52.2, .35)
    T.sfx("TabSwitch", 53.4, .35)
    T.sfx("Confirm", 53.95, .4)
    T.add(engine(rng, 1.4, rpm_curve([(0, 5600), (.9, 6700), (1.4, 3600)]), 6), 54.2, .3, -.1)
    T.sfx("RaceFinish", 54.25, .5)
    T.sfx("GoalCheer", 55.65, .6)
    T.sfx("Success", 55.7, .4)
    T.sfx("WhistleLong", 57.65, .5)
    T.sfx("GoalCheer", 57.95, .4)

    # ---- 58.6 到 71.5 秒：「打烊了。今晚有空吗？」、湖边约会、电影院、好感度、直播送礼
    T.sfx("MessageOut", 59.1, .4)
    T.sfx("MessageIn", 59.78, .4)
    T.amb("Amb_Lake", 60.1, 62.63, .03, fade_in=.3, fade_out=.4)
    T.sfx("Heart", 60.9, .45)
    T.sfx("Heart", 61.85, .35)
    T.sfx("DoorOpen", 62.66, .35)
    T.sfx("Heart", 65.3, .4)
    T.sfx("LevelUp", 66.0, .4)
    T.sfx("WindowOpen", 67.1, .4)
    T.sfx("TabSwitch", 68.0, .3)
    T.sfx("TabSwitch", 68.6, .3)
    T.sfx("Gift6", 69.0, .6)
    T.sfx("GoalCheer", 69.9, .4)
    T.sfx("Notification", 70.4, .35)
    for t in (70.8, 71.0, 71.2):
        T.sfx("MoneyIn", t, .3, rng.uniform(-.3, .3))

    # ---- 71.5 到 84 秒：餐厅、酒吧、住所升级、办公室
    T.amb("Amb_Park", 71.5, 74.9, .02, fade_in=.3, fade_out=.3)
    T.sfx("Dining", 72.1, .45, -.2)
    T.sfx("Dining", 73.2, .4, .2)
    T.sfx("Cooking", 74.0, .35)
    T.sfx("Dining", 75.3, .4)
    T.sfx("DoorOpen", 76.3, .4)
    for t in (77.7, 78.93, 80.2, 81.63):
        T.sfx("FurniturePlace", t, .45, rng.uniform(-.3, .3))
    T.sfx("LevelUp", 82.9, .4)
    T.sfx("Hire", 83.2, .45)

    # ---- 84 秒以后：湖心航拍、标题、入夜
    T.sfx("Arrival", 84.2, .3)
    T.amb("Amb_Lake", 86.0, 95.0, .028, fade_in=.8, fade_out=.8)
    T.sfx("LevelUp", 95.1, .5)
    T.sfx("Success", 95.2, .3)
    return T.buf[:int(total * RATE)]
