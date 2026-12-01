"""PCShop 主旋律候选（试听用）。Python 3 + NumPy + SciPy。

重要：这些旋律由 AI 写成，只用来试听和挑选方向，不是成品，也不能直接当版权基础。
真正进游戏的主题曲必须由真人创作或实质性修改（见 docs/audio/音乐来源与合规规范.md）。

输出：docs/audio/旋律候选/<id>.mid 和 <id>-试听.wav
"""
from pathlib import Path
import struct
import wave
import numpy as np
from scipy.signal import fftconvolve

DEST = Path(__file__).resolve().parents[2] / "docs/audio/旋律候选"
RATE = 44100
NAMES = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"]


def mtof(m):
    return 440.0 * 2 ** ((m - 69) / 12)


# 每个候选：和弦 (起拍, 拍数, 低音, 和声音符)，旋律 (起拍, 拍数, 音高)，8 小节、4/4。
CANDIDATES = {
    "A-开张日": dict(
        bpm=100, key="G 大调", style="bounce",
        mood="明亮、暖、会哼。第一小节的 D-G-B 上行是记忆点（4 度加 3 度，节奏 1-1-1.5-0.5），后面所有变奏都从它长出来。",
        chords=[(0, 4, 43, [59, 62, 67]), (4, 4, 42, [57, 62, 66]), (8, 4, 40, [55, 59, 62, 64]), (12, 4, 48, [55, 59, 64]),
                (16, 4, 43, [59, 62, 67]), (20, 4, 45, [55, 60, 64]), (24, 4, 48, [55, 59, 64]), (28, 4, 50, [57, 60, 66])],
        melody=[(0, 1, 74), (1, 1, 79), (2, 1.5, 83), (3.5, .5, 81), (4, 1.5, 78), (5.5, .5, 76), (6, 2, 74),
                (8, 1, 76), (9, 1, 79), (10, 1.5, 83), (11.5, .5, 79), (12, 1, 76), (13, 1, 79), (14, 2, 83),
                (16, .5, 79), (16.5, .5, 81), (17, 1, 83), (18, 1.5, 86), (19.5, .5, 83), (20, 1, 84), (21, 1, 81), (22, 2, 76),
                (24, 1, 79), (25, 1, 83), (26, 1.5, 86), (27.5, .5, 84), (28, 1, 81), (29, 1, 78), (30, 2, 74)]),
    "B-街角小店": dict(
        bpm=88, key="F 大调", style="lofi",
        mood="松弛的都市流行（city-pop / lo-fi）质感，切分音节奏，适合白天经营和宣传片的轻松段落。",
        chords=[(0, 4, 41, [57, 60, 64]), (4, 2, 40, [55, 59, 62]), (6, 2, 45, [55, 61, 64]), (8, 4, 38, [57, 60, 65]),
                (12, 2, 43, [58, 62, 65]), (14, 2, 48, [58, 64, 67]),
                (16, 4, 41, [57, 60, 64]), (20, 2, 40, [55, 59, 62]), (22, 2, 45, [55, 61, 64]), (24, 4, 38, [57, 60, 65]),
                (28, 2, 43, [58, 62, 65]), (30, 2, 48, [58, 64, 67])],
        melody=[(0, .5, 72), (.5, .5, 74), (1, 1.5, 77), (2.5, .5, 76), (3, 1, 72),
                (4, 1, 71), (5, 1, 67), (6, 1, 73), (7, 1, 76),
                (8, .5, 74), (8.5, .5, 77), (9, 1.5, 81), (10.5, .5, 79), (11, 1, 77),
                (12, 1, 74), (13, 1, 70), (14, 1, 67), (15, 1, 72),
                (16, .5, 72), (16.5, .5, 74), (17, 1.5, 77), (18.5, .5, 79), (19, 1, 81),
                (20, 1, 79), (21, 1, 76), (22, 1, 81), (23, 1, 76),
                (24, 1, 77), (25, .5, 76), (25.5, .5, 74), (26, 2, 72),
                (28, 1, 70), (29, 1, 74), (30, 1, 76), (31, 1, 72)]),
    "C-湖畔午后": dict(
        bpm=72, key="A 小调", style="arp",
        mood="怀旧、安静的五声音阶长音，竖琴式分解和弦。适合湖畔、公园、钓鱼和划船。",
        chords=[(0, 4, 45, [57, 60, 64, 69]), (4, 4, 41, [53, 57, 60, 64]), (8, 4, 48, [55, 60, 64, 67]), (12, 4, 47, [55, 59, 62, 67]),
                (16, 4, 45, [57, 60, 64, 69]), (20, 4, 41, [53, 57, 60, 64]), (24, 4, 38, [57, 60, 62, 65]), (28, 4, 40, [56, 59, 62, 64])],
        melody=[(0, 1.5, 76), (1.5, .5, 79), (2, 2, 81),
                (4, 1.5, 77), (5.5, .5, 76), (6, 2, 72),
                (8, 1, 72), (9, 1, 76), (10, 2, 79),
                (12, 1.5, 79), (13.5, .5, 81), (14, 2, 83),
                (16, 1.5, 84), (17.5, .5, 83), (18, 2, 81),
                (20, 1.5, 81), (21.5, .5, 79), (22, 2, 77),
                (24, 1, 77), (25, 1, 81), (26, 2, 84),
                (28, 1.5, 83), (29.5, .5, 80), (30, 2, 76)]),
    "D-夜班收银": dict(
        bpm=76, key="D 多利亚 / 小调", style="night",
        mood="夜晚、安静、略带叹息的感觉。旋律稀疏，留白多，适合晚上经营和夜间场景。",
        chords=[(0, 4, 38, [57, 60, 64, 65]), (4, 4, 46, [62, 65, 69]), (8, 4, 43, [58, 62, 65]), (12, 4, 45, [55, 61, 64]),
                (16, 4, 38, [57, 60, 64, 65]), (20, 4, 46, [62, 65, 69]), (24, 4, 43, [58, 62, 65]), (28, 4, 45, [55, 61, 64])],
        melody=[(0, 1, 69), (1, 1, 74), (2, 2, 77),
                (4, 1.5, 77), (5.5, .5, 74), (6, 2, 70),
                (8, 1, 70), (9, 1, 74), (10, 2, 79),
                (12, 1.5, 76), (13.5, .5, 73), (14, 2, 69),
                (16, 1, 69), (17, 1, 74), (18, 1, 77), (19, 1, 81),
                (20, 1.5, 81), (21.5, .5, 77), (22, 2, 74),
                (24, 1, 74), (25, 1, 70), (26, 2, 67),
                (28, 1, 73), (29, 1, 76), (30, 2, 81)]),
}


def check_harmony(name, data):
    """强拍或 >=1 拍的旋律音若不在和弦音里，打印出来给人复核（经过音和 9 度/13 度不算错）。"""
    out = []
    for start, dur, pitch in data["melody"]:
        chord = next(c for c in data["chords"] if c[0] <= start < c[0] + c[1])
        pcs = {n % 12 for n in chord[3]} | {chord[2] % 12}
        if (start % 2 == 0 or dur >= 1) and pitch % 12 not in pcs:
            out.append(f"  小节 {int(start // 4) + 1} 拍 {start % 4:g}: {NAMES[pitch % 12]} 不在和弦音内")
    print(name, "和声检查：", "全部在和弦音内" if not out else "")
    for line in out:
        print(line)


# ---------------- 合成 ----------------
def env_note(t, dur_s, attack=.006, decay=2.4, rel=.12):
    e = np.minimum(1, t / attack) * np.exp(-decay * t)
    e *= np.exp(-np.maximum(0, t - dur_s) / rel * 3)
    return e


def voice_ep(freq, dur_s, level, bright=1.0):
    n = int((dur_s + .6) * RATE)
    t = np.arange(n) / RATE
    idx = (1.6 * bright) * np.exp(-3.2 * t) + .25
    tone = np.sin(2 * np.pi * freq * t + idx * np.sin(2 * np.pi * freq * t))
    tone += .22 * np.sin(2 * np.pi * freq * 4 * t) * np.exp(-9 * t)
    return level * tone * env_note(t, dur_s, decay=1.5)


def voice_pluck(freq, dur_s, level):
    n = int((dur_s + .4) * RATE)
    t = np.arange(n) / RATE
    tone = np.sin(2 * np.pi * freq * t) + .35 * np.sin(4 * np.pi * freq * t) * np.exp(-6 * t) + .12 * np.sin(6 * np.pi * freq * t) * np.exp(-12 * t)
    return level * tone * env_note(t, dur_s, decay=3.2)


def voice_bass(freq, dur_s, level):
    n = int((dur_s + .3) * RATE)
    t = np.arange(n) / RATE
    tone = np.sin(2 * np.pi * freq * t) + .3 * np.sin(4 * np.pi * freq * t) * np.exp(-4 * t)
    return level * tone * env_note(t, dur_s, attack=.01, decay=2.2, rel=.08)


def voice_pad(freq, dur_s, level):
    n = int((dur_s + .8) * RATE)
    t = np.arange(n) / RATE
    tone = sum(np.sin(2 * np.pi * freq * (1 + d) * t) for d in (-.003, 0, .003)) / 3
    tone += .3 * np.sin(2 * np.pi * freq * 2 * t)
    e = np.minimum(1, t / .5) * np.exp(-np.maximum(0, t - dur_s) / .35 * 3)
    return level * tone * e


def kick(level):
    t = np.arange(int(.3 * RATE)) / RATE
    return level * np.sin(2 * np.pi * (48 * t + 9 * (1 - np.exp(-28 * t)))) * np.exp(-14 * t)


def hat(level, rng, open_=False):
    t = np.arange(int((.16 if open_ else .05) * RATE)) / RATE
    noise = rng.uniform(-1, 1, t.size)
    noise = np.diff(noise, prepend=0)
    return level * noise * np.exp(-(24 if open_ else 70) * t)


def brush(level, rng):
    t = np.arange(int(.18 * RATE)) / RATE
    noise = rng.uniform(-1, 1, t.size)
    noise = noise - np.convolve(noise, np.ones(6) / 6, mode="same")
    return level * noise * np.exp(-22 * t) * np.minimum(1, t / .004)


def render(name, data):
    rng = np.random.default_rng(11)
    bpm, beat = data["bpm"], 60 / data["bpm"]
    loops, bars = 2, 8
    total = loops * bars * 4 * beat + 3
    n = int(total * RATE)
    left, right = np.zeros(n), np.zeros(n)

    def add(sig, at_beat, pan=0.0, delay_ms=0):
        s = int(at_beat * beat * RATE)
        l = (1 - max(0, pan)) * sig
        r = (1 + min(0, pan)) * sig
        end = min(n, s + sig.size)
        left[s:end] += l[:end - s]
        sr = s + int(delay_ms / 1000 * RATE)
        end2 = min(n, sr + sig.size)
        if sr < n:
            right[sr:end2] += r[:end2 - sr]

    style = data["style"]
    for loop in range(loops):
        off = loop * bars * 4
        for start, length, bass, voicing in data["chords"]:
            b0 = off + start
            if style == "arp":
                notes = voicing * 2
                for i, p in enumerate(notes[:8]):
                    add(voice_pluck(mtof(p), .5 * beat, .09), b0 + i * .5, pan=-.25 + .07 * i)
                add(voice_bass(mtof(bass), length * beat * .95, .22), b0)
                add(voice_pad(mtof(voicing[0]), length * beat, .035), b0, pan=.15, delay_ms=12)
            elif style == "night":
                for i, p in enumerate(voicing):
                    add(voice_ep(mtof(p), (length - .1) * beat, .075, .6), b0 + i * .06, pan=-.2 + .13 * i, delay_ms=9)
                add(voice_bass(mtof(bass), length * beat * .9, .22), b0)
                add(voice_pad(mtof(voicing[0]), length * beat, .05), b0, pan=.2, delay_ms=15)
            elif style == "bounce":
                hits = [(0, .75), (1.5, .45), (2.5, .45)]
                for hb, hl in hits:
                    if hb < length:
                        for i, p in enumerate(voicing):
                            add(voice_ep(mtof(p), hl * beat, .075, .8), b0 + hb + i * .01, pan=-.15 + .1 * i, delay_ms=8)
                add(voice_bass(mtof(bass), .85 * beat, .24), b0)
                if length >= 2:
                    add(voice_bass(mtof(bass), .85 * beat, .2), b0 + 2)
            else:  # lofi
                hits = [(0, 1.2), (1.5, .6), (3, .8)] if length >= 4 else [(0, 1.2), (1.5, .5)]
                for hb, hl in hits:
                    if hb < length:
                        for i, p in enumerate(voicing):
                            add(voice_ep(mtof(p), hl * beat, .08, .55), b0 + hb + i * .03, pan=-.15 + .1 * i, delay_ms=10)
                add(voice_bass(mtof(bass), 1.4 * beat, .25), b0)
                if length >= 4:
                    add(voice_bass(mtof(bass), .7 * beat, .2), b0 + 2.5)
        # 鼓点
        if style in ("bounce", "lofi"):
            for bar in range(bars):
                b = off + bar * 4
                if style == "bounce":
                    for hb in (0, 2):
                        add(kick(.30), b + hb)
                    for hb in (1, 3):
                        add(brush(.12, rng), b + hb)
                    for i in range(8):
                        add(hat(.04 if i % 2 == 0 else .025, rng), b + i * .5)
                else:
                    for hb in (0, 2.5):
                        add(kick(.26), b + hb)
                    for hb in (1, 3):
                        add(brush(.11, rng), b + hb)
                    for i in range(8):
                        if i % 2 == 1:
                            add(hat(.035, rng), b + i * .5 + .04)
        # 旋律
        for start, length, pitch in data["melody"]:
            level = .17 if style != "night" else .15
            add(voice_ep(mtof(pitch), length * beat * .96, level, 1.0), off + start)
    # 混响
    ir_len = int(1.9 * RATE)
    t = np.arange(ir_len) / RATE
    irl = rng.normal(0, 1, ir_len) * np.exp(-t / .55)
    irr = rng.normal(0, 1, ir_len) * np.exp(-t / .55)
    wet = .24
    left_w = fftconvolve(left, irl)[:n] / 60
    right_w = fftconvolve(right, irr)[:n] / 60
    left = left + wet * left_w
    right = right + wet * right_w
    stereo = np.stack([left, right], axis=1)
    peak = np.max(np.abs(stereo))
    stereo = np.tanh(stereo / peak * 1.1) * .72
    return (stereo * 32767).astype("<i2")


def write_midi(path, data):
    tpq = 480

    def vlq(v):
        out = [v & 0x7F]
        v >>= 7
        while v:
            out.append((v & 0x7F) | 0x80)
            v >>= 7
        return bytes(reversed(out))

    def track(events, channel, program):
        events = sorted(events)
        body = vlq(0) + bytes([0xC0 | channel, program])
        last = 0
        for tick, kind, pitch, vel in events:
            body += vlq(tick - last) + bytes([(0x90 if kind == 1 else 0x80) | channel, pitch, vel if kind == 1 else 0])
            last = tick
        body += vlq(0) + b"\xFF\x2F\x00"
        return b"MTrk" + struct.pack(">I", len(body)) + body

    mel, chd, bas = [], [], []
    for s, d, p in data["melody"]:
        mel += [(int(s * tpq), 1, p, 96), (int((s + d) * tpq) - 4, 0, p, 0)]
    for s, d, bass, voicing in data["chords"]:
        for p in voicing:
            chd += [(int(s * tpq), 1, p, 62), (int((s + d) * tpq) - 4, 0, p, 0)]
        bas += [(int(s * tpq), 1, bass, 84), (int((s + d) * tpq) - 4, 0, bass, 0)]
    tempo = int(60_000_000 / data["bpm"])
    meta = vlq(0) + b"\xFF\x51\x03" + tempo.to_bytes(3, "big") + vlq(0) + b"\xFF\x58\x04\x04\x02\x18\x08" + vlq(0) + b"\xFF\x2F\x00"
    tempo_track = b"MTrk" + struct.pack(">I", len(meta)) + meta
    blob = b"MThd" + struct.pack(">IHHH", 6, 1, 4, tpq) + tempo_track
    blob += track(mel, 0, 4) + track(chd, 1, 0) + track(bas, 2, 33)
    path.write_bytes(blob)


if __name__ == "__main__":
    DEST.mkdir(parents=True, exist_ok=True)
    for name, data in CANDIDATES.items():
        check_harmony(name, data)
        write_midi(DEST / (name + ".mid"), data)
        pcm = render(name, data)
        with wave.open(str(DEST / (name + "-试听.wav")), "wb") as w:
            w.setnchannels(2)
            w.setsampwidth(2)
            w.setframerate(RATE)
            w.writeframes(pcm.tobytes())
        print("已输出", name)
