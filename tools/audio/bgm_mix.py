"""离线渲染游戏循环配乐。SoundFont 只供制作，不随游戏分发。"""
from functools import lru_cache

import numpy as np
from scipy.signal import butter, sosfilt
from tinysoundfont import Synth

import demo_pieces as dp


# GM 音色、基准力度、音量校准和最长按键时间（秒）。
VOICES = {
    dp.ep: (4, 76, .28, 1.7),
    dp.nylon: (24, 77, .30, 1.2),
    dp.clean_gtr: (27, 78, .27, 1.1),
    dp.glock: (11, 72, .16, .72),
    dp.bass: (33, 82, .28, 1.23),
    dp.brass2: (59, 82, .23, .55),
    dp.dist_lead: (29, 90, .33, .8),
    dp.dist2: (29, 89, .34, .55),
}

# 鼓组程序、键位、采样截尾时间和基准音量。
DRUMS = {
    dp.kick: (0, 36, .27, .23),
    dp.snare: (0, 38, .22, .25),
    dp.brush: (40, 38, .19, .22),
    dp.hat: (32, 42, .12, .23),
    dp.crash: (0, 49, .38, .14),
    dp.kick2: (8, 36, .27, .29),
    dp.snare2: (8, 38, .23, .28),
    dp.hat2: (8, 42, .12, .23),
    dp.crash2: (8, 49, .42, .18),
    dp.shaker: (0, 70, .12, .18),
    dp.tom2: (8, 48, .29, .26),
}


class SampleBank:
    def __init__(self, soundfont):
        self.synth = Synth(samplerate=dp.RATE)
        self.font = self.synth.sfload(str(soundfont))
        self.note = lru_cache(maxsize=512)(self._render_note)

    def _render_note(self, program, midi, hold_ms, velocity, drums):
        self.synth.sounds_off(0)
        self.synth.program_select(0, self.font, 0, program, is_drums=drums)
        if not self.synth.noteon(0, midi, velocity):
            raise ValueError(f"音源缺少音符: program={program}, note={midi}")

        frames = round(hold_ms * dp.RATE / 1000)
        signal = self._samples(frames)
        if not drums:
            self.synth.noteoff(0, midi)
            signal = np.concatenate((signal, self._samples(round(.23 * dp.RATE))))

        # 压短录音尾巴，鼓镲保留起音，避免连续叠出风声。
        tail = min(len(signal), round((.08 if drums else .05) * dp.RATE))
        signal[-tail:] *= np.linspace(1.0, 0.0, tail, dtype=np.float32)
        attack = signal[: min(len(signal), round(.12 * dp.RATE))]
        rms = np.sqrt(np.mean(attack ** 2))
        if rms < 1e-5:
            raise ValueError(f"音源输出静音: program={program}, note={midi}")
        return signal / rms

    def _samples(self, frames):
        stereo = np.frombuffer(self.synth.generate_simple(frames), np.float32).reshape(-1, 2)
        return stereo.mean(axis=1)


class BgmMix(dp.Mix):
    def __init__(self, bank, bpm, bars_total, tail=3, beats_per_bar=4):
        super().__init__(bpm, bars_total, tail, beats_per_bar)
        self.bank = bank
        self.performance = np.random.default_rng(7541)
        self.human = True

    def _performance(self, at_beat, level):
        # 保持重拍清楚，只给起音和力度留少量变化。
        accent = 1.06 if at_beat % 1 < .04 else .93
        jitter = self.performance.uniform(-.004, .006)
        return max(0, at_beat + jitter / self.beat), level * accent * self.performance.uniform(.94, 1.06)

    def note(self, inst, midi, at, dur, level=.15, pan=0.0, send=.22, *, delay_ms=None, **kw):
        program, velocity, calibration, limit = VOICES[inst]
        if inst is dp.dist2:
            program = 28 if kw.get("mute") else (30 if pan > 0 else 29)
        if inst is dp.bass and kw.get("drive", 0) > 1.4:
            program = 34
        if inst is dp.ep and kw.get("bright", 1) >= 1.15:
            program = 0
        hold_ms = round(min(limit, dur * self.beat) * 1000)
        velocity += int(self.performance.integers(-6, 7))
        signal = self.bank.note(program, midi, hold_ms, velocity, False)
        self.put(signal, at, level * calibration, pan, send, delay_ms or 0)

    def hit(self, inst, at, strength, pan=0, send=.12, **kw):
        program, midi, length, calibration = DRUMS[inst]
        if kw.get("open_"):
            midi, length = 46, .18
        if inst is dp.tom2:
            midi = min((41, 43, 45, 47, 48, 50), key=lambda key: abs(135 + (key - 41) * 10 - kw["pitch"]))
        velocity = round(np.clip(65 + 48 * strength + self.performance.integers(-6, 7), 1, 120))
        signal = self.bank.note(program, midi, round(length * 1000), velocity, True)
        self.put(signal, at, strength * calibration, pan, send)

    def render(self, fade=0.0, target_rms=.105, loop=True):
        # 短反射替代合成的噪声混响。把跨过小节末端的尾巴折回循环开头。
        out = np.stack((self.L, self.R), axis=1)
        room = np.stack((self.SR, self.SL), axis=1)
        for milliseconds, gain in ((17, .23), (31, .15), (47, .10), (73, .065)):
            frames = round(milliseconds * dp.RATE / 1000)
            out[frames:] += room[:-frames] * gain
        tone = butter(2, (48, 14500), btype="bandpass", fs=dp.RATE, output="sos")
        low_mid = butter(2, (110, 320), btype="bandpass", fs=dp.RATE, output="sos")
        out = sosfilt(tone, out, axis=0)
        out -= .30 * sosfilt(low_mid, out, axis=0)
        tail = out[self.loop_n:]
        out[:len(tail)] += tail
        out = out[:self.loop_n]
        rms = np.sqrt(np.mean(out ** 2))
        if rms <= 0:
            raise ValueError("循环配乐没有音频内容")
        out *= target_rms / rms
        # 只软化少数尖峰，避免个别鼓点把整首曲子的音量压低。
        knee, ceiling = .58, .84
        excess = np.maximum(np.abs(out) - knee, 0.0)
        span = ceiling - knee
        out -= np.sign(out) * (excess - span * np.tanh(excess / span))
        return np.rint(out * 32767).astype("<i2")
