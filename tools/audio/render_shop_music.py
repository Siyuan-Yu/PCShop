"""Render the PCShop score. Run with Python 3 and NumPy. No sampled instruments."""
from pathlib import Path
import wave
import numpy as np

DEST = Path(__file__).resolve().parents[2] / "Assets/Resources/ShopMusic"
RATE = 22050
# Original eight-bar harmony, with a second phrase over the same changes.
CHORDS = [(50, 57, 61, 66), (47, 54, 57, 62), (43, 54, 59, 62), (45, 55, 59, 64),
          (50, 54, 59, 64), (42, 52, 57, 61), (43, 54, 57, 62), (45, 52, 57, 61)]
MOTIF = [(0, 66, .46), (.75, 69, .34), (1.75, 73, 1.12), (3.25, 71, .55)]

ACTIVITIES = {
    "Circuit": (136, 4), "Arcade": (118, 4), "CardRoom": (82, 4),
    "Fairground": (112, 3), "Lakeside": (68, 4), "Court": (104, 4),
}


def activity_bar(name, bar, at, chord, note):
    root, fifth, middle, high = chord
    if name == "Circuit":
        for i, pitch in enumerate((root, root, fifth, root, root, middle, fifth, high)):
            note(at + i / 2, pitch - 12, .32, .19, "drive")
        for off in (0, 1.5, 2):
            note(at + off, 36, .25, .23, "kick")
        for off in (1, 3):
            note(at + off, 60, .23, .16, "brush")
        if bar % 4 == 2:
            for i, pitch in enumerate((middle, high, middle, fifth)):
                note(at + 2 + i / 2, pitch + 12, .35, .12, "drive")
    elif name == "Arcade":
        for i, pitch in enumerate((root, middle, fifth, high, middle)):
            note(at + (0, .75, 1.5, 2.5, 3.25)[i], pitch + 12, .24, .11, "mallet")
        for off, pitch in ((0, root), (2.5, fifth)):
            note(at + off, pitch - 12, .56, .21, "bass")
    elif name == "CardRoom":
        for off, pitch in ((0, root), (2.67, fifth)):
            note(at + off, pitch - 12, .88, .22, "bass")
        for pitch in (middle, high, fifth + 12):
            note(at + (1.67 if bar % 2 else .67), pitch, 1.24, .074, "keys")
        note(at + 3, 60, .3, .047, "brush")
    elif name == "Fairground":
        note(at, root - 12, .7, .18, "bass")
        for off in (1, 2):
            for pitch in (middle, high):
                note(at + off, pitch, .47, .11, "reed")
        if bar % 2:
            note(at + 2.5, high + 12, .35, .12, "mallet")
    elif name == "Lakeside":
        for i, pitch in enumerate((root, fifth, high)):
            note(at + i * .82, pitch, 2.25, .11, "air")
        if bar % 4 == 2:
            note(at + 2.5, high + 12, .55, .085, "mallet")
    elif name == "Court":
        for off in (0, 1.75, 2.5):
            note(at + off, 36, .24, .21, "kick")
        for off, pitch in ((.5, root), (1.5, fifth), (2.75, root), (3.5, middle)):
            note(at + off, pitch, .27, .15, "pluck")
        for off in (1, 3):
            note(at + off, 60, .16, .13, "brush")

    if bar % 8 in (0, 4):
        voice = {"Circuit": "drive", "Arcade": "mallet", "CardRoom": "keys",
                 "Fairground": "reed", "Lakeside": "air", "Court": "pluck"}[name]
        scale = ACTIVITIES[name][1] / 4
        for offset, pitch, length in MOTIF:
            shift = (-12 if name == "CardRoom" else 0) - (5 if bar % 8 == 4 else 0)
            note(at + offset * scale, pitch + shift, length * scale, .18, voice)


def render(name, bpm, bars):
    beat = 60 / bpm
    beats_per_bar = ACTIVITIES.get(name, (bpm, 4))[1]
    samples = np.zeros(round(bars * beats_per_bar * beat * RATE))
    rng = np.random.default_rng(419)

    def note(at, pitch, duration, level, voice):
        t = np.arange(round((duration * beat + .13) * RATE)) / RATE
        phase = 2 * np.pi * 440 * 2 ** ((pitch - 69) / 12) * t
        release = np.exp(-38 * np.maximum(0, t - duration * beat))
        if voice == "brush":
            tone = rng.uniform(-1, 1, t.size) * np.exp(-50 * t)
        elif voice == "bass":
            tone = (np.sin(phase) + .23 * np.sin(2 * phase)) * np.exp(-2.6 * t)
        elif voice == "drive":
            tone = np.tanh(1.5 * (np.sin(phase) + .38 * np.sin(phase * 3))) * np.exp(-2.8 * t)
        elif voice == "mallet":
            tone = np.sin(phase) * np.exp(-5*t) + .49 * np.sin(2.76*phase) * np.exp(-15*t)
        elif voice == "reed":
            tone = (.75*np.sin(phase) + .22*np.sin(3*phase) + .10*np.sin(5*phase)) * np.exp(-1.6*t)
        elif voice == "air":
            tone = np.sin(phase + .09*np.sin(2*np.pi*4.7*t)) * np.minimum(1, t/.13) * np.exp(-1.1*t)
        elif voice == "kick":
            tone = np.sin(2*np.pi*(53*t + 2*(1-np.exp(-30*t)))) * np.exp(-17*t)
        else:
            harmonics = .34 if voice == "pluck" else .16
            tone = (np.sin(phase) + harmonics * np.sin(2 * phase)
                    + .13 * np.sin(3.004 * phase) * np.exp(-8*t))
            tone *= np.exp((-4.4 if voice == "pluck" else -1.65) * t)
        sound = level * tone * release * np.minimum(1, t / .012)
        start = round(at * beat * RATE)
        np.add.at(samples, (start + np.arange(t.size)) % samples.size, sound)

    for bar in range(bars):
        chord = CHORDS[bar % 8]
        at = bar * beats_per_bar
        if name in ACTIVITIES:
            activity_bar(name, bar, at, chord, note)
            continue
        for i, pitch in enumerate(chord[1:]):
            note(at + .055 * i, pitch, 2.65, .082, "keys")
        note(at, chord[0] - 12, 1.55, .19, "bass")
        if name in ("Business", "Expansion", "Expo"):
            note(at + 2.45, chord[2], .58, .105, "pluck")
        if name in ("Expansion", "Expo"):
            note(at + 2, chord[0] - 5, .75, .14, "bass")
            for off in (1, 3):
                note(at + off, 60, .2, .075, "brush")
        if name == "Expo":
            for off in (.5, 1.5, 2.5, 3.5):
                note(at + off, chord[3] + 12, .22, .058, "pluck")
        if bar % 8 in (0, 4):
            for i, (offset, pitch, length) in enumerate(MOTIF):
                shift = (-12 if name == "Evening" else 0) + (-5 if bar % 8 == 4 else 0)
                note(at + offset, pitch + shift, length, .21,
                     "pluck" if name in ("Expansion", "Expo") and i >= 2 else "keys")
        elif bar % 4 == 2:
            for offset, pitch in [(1, chord[2]+12), (2.5, chord[1]+12)]:
                note(at + offset, pitch, .8, .11, "keys")
        elif bar >= 8 and bar % 4 == 1:
            note(at + 3, chord[3] + 12, .65, .12, "pluck")
    with wave.open(str(DEST / (name + ".wav")), "wb") as output:
        output.setparams((1, 2, RATE, 0, "NONE", ""))
        output.writeframes((np.tanh(samples) * 32767).astype("<i2").tobytes())


if __name__ == "__main__":
    DEST.mkdir(parents=True, exist_ok=True)
    for track, tempo, bars in [("Opening", 86, 8), ("Business", 96, 16), ("Expansion", 96, 16),
                               ("Expo", 112, 16), ("Evening", 72, 16)]:
        render(track, tempo, bars)
    for track, (tempo, _) in ACTIVITIES.items():
        render(track, tempo, 16)
