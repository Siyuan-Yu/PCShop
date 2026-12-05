"""PCShop 游戏内配乐批量生成。

输出 11 首循环配乐，曲名与 GameController.Music.cs 一致。
使用 --extras 时另外生成原有的提示音乐和宣传片配乐。

主菜单和经营配乐沿用 G 大调的「小店动机」（D-G-B），其他场景保留原有主题和节奏。
循环曲使用 bgm_mix.py 和 FluidR3_GM.sf2。需要 NumPy、SciPy、soundfile、tinysoundfont。
提示音乐和宣传片仍使用 demo_pieces.py 的合成音色，宣传片 MP3 需要 lameenc。
合规与交接说明见 docs/audio/音乐来源与合规规范.md、docs/audio/给Codex的指令-游戏音乐替换.md。

运行：python tools/audio/render_game_music.py --soundfont <FluidR3_GM.sf2>
"""
import argparse
from functools import partial
from pathlib import Path
import numpy as np
import soundfile as sf

import demo_pieces as dp
from bgm_mix import BgmMix, SampleBank
from demo_pieces import (RATE, shift, kick, brush, hat, nylon, ep, glock, bass, clean_gtr, brass2,
                         CH_A1, CH_A2, CH_B, CH_RET, MEL_A1, MEL_A2, MEL_B, MEL_RET,
                         guitar_arp, bass_line, drums_pop, melody_ep)

try:
    import lameenc
except ImportError:  # pragma: no cover
    lameenc = None

ROOT = Path(__file__).resolve().parents[2]
LOOPS = ROOT / "Assets/Resources/ShopMusic"
STINGERS = LOOPS / "Stingers"
TRAILER = ROOT / "docs/audio/宣传片"
STINGER_NAMES = {"07-提示-夺冠": "Stinger_Champion", "08-提示-股市大涨": "Stinger_StockUp",
                 "09-提示-股市大跌": "Stinger_StockDown", "10-提示-开张": "Stinger_ShopOpen"}
MARKETING_NAMES = {"01-主题曲-从这间小店开始": "主题曲-从这间小店开始", "02-宣传片-从这间小店开始-1分30": "宣传片-从这间小店开始-1分30"}


def write_ogg(path, pcm):
    path.parent.mkdir(parents=True, exist_ok=True)
    data = pcm.astype("float32") / 32768
    # 一次写入整段会让 libsndfile 的 Vorbis 编码器栈溢出，所以分块写
    try:
        out = sf.SoundFile(str(path), "w", RATE, 2, format="OGG", subtype="VORBIS", compression_level=.3)
    except TypeError:
        out = sf.SoundFile(str(path), "w", RATE, 2, format="OGG", subtype="VORBIS")
    with out:
        for i in range(0, data.shape[0], 4096):
            out.write(data[i:i + 4096])


def write_mp3(path, pcm):
    path.parent.mkdir(parents=True, exist_ok=True)
    e = lameenc.Encoder()
    e.set_bit_rate(192)
    e.set_in_sample_rate(RATE)
    e.set_channels(2)
    e.set_quality(2)
    path.write_bytes(e.encode(pcm.tobytes()) + e.flush())


def route_save(name, pcm, *, loop_dir):
    seconds = pcm.shape[0] / RATE
    if name in STINGER_NAMES:
        loud = np.nonzero(np.abs(pcm).max(axis=1) > 30)[0]  # 去掉尾部静音
        pcm = pcm[:min(pcm.shape[0], loud[-1] + int(.15 * RATE))]
        seconds = pcm.shape[0] / RATE
        write_ogg(STINGERS / (STINGER_NAMES[name] + ".ogg"), pcm)
        name = STINGER_NAMES[name]
    elif name in MARKETING_NAMES:
        write_mp3(TRAILER / (MARKETING_NAMES[name] + ".mp3"), pcm)
        name = MARKETING_NAMES[name]
    else:
        write_ogg(loop_dir / (name + ".ogg"), pcm)
    print(f"{name}: {seconds:.1f} 秒")


PHRASES = [(CH_A1, MEL_A1), (CH_A2, MEL_A2), (CH_B, MEL_B), (CH_RET, MEL_RET)]  # 每段 16 拍 = 4 小节


# ---------------- 店铺系列：主菜单 / 日间 / 扩张 / 展会 ----------------
def shop_loop(make_mix, name, bpm, kind, rms=.105):
    m = make_mix(bpm, 32)
    for k in range(2):
        for p, (ch, mel) in enumerate(PHRASES):
            off = (k * 4 + p) * 16
            first = (k == 0 and p == 0)
            if kind == "opening":
                guitar_arp(m, ch, off, .11)
                if not first:
                    bass_line(m, ch, off, .17)
                melody_ep(m, mel, off, .17, bright=1.2)
                if p == 2:
                    for s, d, n in mel:
                        if s % 2 == 0:
                            m.note(clean_gtr, n, off + s + .06, d * .8, .06, .22, .13)
                if k == 0 and p >= 1:
                    drums_pop(m, off, 4, (0, 2), (1, 3), True, .8, True)
                if k == 1:
                    drums_pop(m, off, 4, (0, 2), (1, 3), True, .72, False, crash_first=(p == 0))
                    for s, d, n in mel:
                        if s % 4 == 2:
                            m.note(glock, n, off + s, d, .066, .25, .16)
            elif kind == "business":
                guitar_arp(m, ch, off, .10)
                if not first:
                    bass_line(m, ch, off, .15)
                melody_ep(m, mel, off, .15)
                if k == 0 and p >= 1 or k == 1:
                    drums_pop(m, off, 4, (0,), (1, 3), True, .55, True)
                if k == 1 and p in (1, 3):
                    for s, d, n in mel:
                        if s % 4 == 2:
                            m.note(clean_gtr, n, off + s + .07, d * .8, .075, .22, .16)
                if k == 1 and p == 3:
                    for s, d, n in mel:
                        if s % 4 == 0:
                            m.note(glock, n + 12, off + s, d, .04, .25, .15)
            elif kind == "expansion":
                guitar_arp(m, ch, off, .11)
                bass_line(m, ch, off, .18, "eighth")
                melody_ep(m, mel, off, .16)
                for s, d, n in mel:
                    if s % 4 == 2:
                        m.note(clean_gtr, n, off + s + .06, d * .75, .084, .3, .13)
                drums_pop(m, off, 4, (0, 2), (1, 3), True, .77, False, crash_first=(k == 1 and p == 0))
                if k == 1:
                    for s, d, n in mel:
                        if s % 4 == 0:
                            m.note(glock, n + 12, off + s, d, .049, .25, .15)
            elif kind == "expo":
                guitar_arp(m, ch, off, .11)
                bass_line(m, ch, off, .19, "eighth")
                melody_ep(m, mel, off, .16)
                for s, d, n in mel:
                    m.note(glock, n + 12, off + s, d, .05, .3, .35)
                drums_pop(m, off, 4, (0, 1, 2, 3), (1, 3), True, .85, False, crash_first=(p in (0, 2)))
                if k == 1:
                    for start, length, bassn, v in ch:
                        for n in v:
                            for hit in (0, 2.5):
                                m.note(brass2, n, off + start + hit, .35, .03, .1, .15, stab=True)
    dp.save(name, m.render(fade=0, target_rms=rms, loop=True))


# ---------------- 街机：钢珠 / 抓娃娃 ----------------
def arcade(make_mix):
    m = make_mix(120, 32)
    for k in range(2):
        for p, (ch, mel) in enumerate(PHRASES):
            off = (k * 4 + p) * 16
            for start, length, bassn, v in ch:
                at = off + start
                for i, s in enumerate((0, .75, 1.5, 2, 2.75, 3.25)):
                    m.note(bass, bassn + (12 if i % 3 == 2 else 0), at + s, .4, .2, 0, .04, drive=.8)
                for i in range(16):
                    n = v[[0, 1, 2, 1][i % 4]]
                    if i % 4 != 3:
                        m.note(nylon, n + 12, at + i * .25, .2, .056 if i % 4 == 0 else .041,
                               -.3 + .04 * (i % 4), .13)
            melody_ep(m, mel, off, .12, 0, 1.2)
            for s, d, n in mel:
                if s % 2 == 0:
                    m.note(glock, n + 12, off + s, d, .072, .25, .16)
            drums_pop(m, off, 4, (0, 1.5, 2.5), (1, 3), True, .85, False, crash_first=(p == 0 and k == 1))
            if k == 1:
                for start, length, bassn, v in ch:
                    for i in (1, 3, 6):
                        m.note(clean_gtr, v[i % 3] + 12, off + start + i * .5, .22, .045, .23, .13)
    dp.save("Arcade", m.render(fade=0, target_rms=.115, loop=True))


# ---------------- 牌室 / 台球：爵士 ----------------
def cardroom(make_mix):
    chords = [(43, [55, 59, 62, 66]), (40, [55, 59, 62, 64]), (45, [55, 60, 64, 67]), (38, [54, 57, 60, 64]),
              (47, [57, 62, 66, 69]), (40, [56, 59, 62, 66]), (45, [55, 60, 64, 67]), (38, [54, 57, 60, 64])]
    mel = [(0, 1, 74), (1, 1, 79), (2, 1.5, 83), (3.5, .5, 81),
           (4, 1, 79), (5, 1, 76), (6, 2, 74),
           (8, 1, 72), (9, 1, 76), (10, 1.5, 79), (11.5, .5, 76),
           (12, 1, 78), (13, 1, 74), (14, 2, 69),
           (16, 1, 74), (17, 1, 78), (18, 1.5, 81), (19.5, .5, 78),
           (20, 1, 80), (21, 1, 76), (22, 2, 74),
           (24, 1, 72), (25, 1, 76), (26, 1.5, 79), (27.5, .5, 81),
           (28, 2, 78), (30, 2, 74)]
    m = make_mix(84, 24)
    for k in range(3):
        base = k * 32
        for i, (bassn, v) in enumerate(chords):
            at = base + i * 4
            nxt = chords[(i + 1) % 8][0]
            t1 = (v[0] - bassn) % 12 + bassn
            t2 = (v[1] - bassn) % 12 + bassn
            for j, n in enumerate((bassn, t2, t1, nxt - 1)):
                m.note(bass, n, at + j, .9, .2, 0, .04)
            for hit, dur in ((0, 1.1), (2.67, .9)):
                for q, n in enumerate(v):
                    m.note(ep, n, at + hit + .02 * q, dur, .042, -.2 + .13 * q, .3, bright=.5)
            for j in range(4):
                m.hit(hat, at + j, .022, .2, .06)
                m.hit(hat, at + j + .67, .016, -.2, .06)
            m.hit(kick, at, .12, 0, .04)
            m.hit(brush, at + 1, .09, .05, .15)
            m.hit(brush, at + 3, .09, .05, .15)
        if k == 1:
            for s, d, n in mel:
                m.note(clean_gtr, n, base + s, d * .95, .12, .1, .3)
        if k == 2:
            for s, d, n in mel:
                m.note(glock, n, base + s, d * .9, .15, .08, .15)
                if s % 4 == 2:
                    m.note(clean_gtr, n - 12, base + s + .05, d * .7, .05, -.22, .12)
    dp.save("CardRoom", m.render(fade=0, target_rms=.11, loop=True))


# ---------------- 游乐场：圆舞曲 ----------------
def fairground(make_mix):
    bars = [(43, [55, 59, 62]), (40, [55, 59, 64]), (48, [55, 60, 64]), (50, [54, 57, 60]),
            (43, [55, 59, 62]), (47, [54, 57, 63]), (45, [55, 60, 64]), (50, [54, 57, 60])]
    mel = [(0, 1, 74), (1, 1, 79), (2, 1, 83),
           (3, 1, 79), (4, 1, 76), (5, 1, 79),
           (6, 1, 76), (7, 1, 79), (8, 1, 84),
           (9, 1, 81), (10, 1, 78), (11, 1, 74),
           (12, 1, 74), (13, 1, 79), (14, 1, 83),
           (15, 1.5, 83), (16.5, .5, 81), (17, 1, 78),
           (18, 1, 81), (19, 1, 76), (20, 1, 72),
           (21, 2, 78), (23, 1, 74)]
    voices = (glock, ep, clean_gtr, ep, glock, clean_gtr)
    m = make_mix(126, 48, beats_per_bar=3)
    for k in range(6):
        base = k * 24
        for i, (bassn, v) in enumerate(bars):
            at = base + i * 3
            m.note(bass, bassn, at, 1.2, .2, 0, .04)
            for hit in (1, 2):
                for q, n in enumerate(v):
                    m.note(nylon, n, at + hit + q * .018, .54, .062, -.25 + .25 * q, .14)
            m.hit(kick, at, .2, 0, .04)
            m.hit(brush, at + 1, .08, .05, .12)
            m.hit(brush, at + 2, .08, .05, .12)
            if k >= 2:
                m.hit(hat, at + .5, .02, .2, .05)
                m.hit(hat, at + 1.5, .02, -.2, .05)
                m.hit(hat, at + 2.5, .02, .2, .05)
        for s, d, n in mel:
            m.note(voices[k], n, base + s, d * .9, .18 if voices[k] is glock else .135, .08, .17)
            if k == 5 and s % 3 == 0:
                m.note(glock, n + 12, base + s, d * .7, .048, .25, .15)
    dp.save("Fairground", m.render(fade=0, target_rms=.106, loop=True))


# ---------------- 湖畔：钓鱼 / 划船 ----------------
def lakeside(make_mix):
    prog = [(0, 4, 45, [57, 60, 64, 69]), (4, 4, 41, [53, 57, 60, 64]), (8, 4, 48, [55, 60, 64, 67]), (12, 4, 47, [55, 59, 62, 67]),
            (16, 4, 45, [57, 60, 64, 69]), (20, 4, 41, [53, 57, 60, 64]), (24, 4, 38, [57, 60, 62, 65]), (28, 4, 40, [56, 59, 62, 64])]
    chords = prog + shift(prog, 32)
    mel = [(0, 1.5, 76), (1.5, .5, 79), (2, 2, 81), (4, 1.5, 77), (5.5, .5, 76), (6, 2, 72), (8, 1, 72), (9, 1, 76), (10, 2, 79),
           (12, 1.5, 79), (13.5, .5, 81), (14, 2, 83), (16, 1.5, 84), (17.5, .5, 83), (18, 2, 81), (20, 1.5, 81), (21.5, .5, 79), (22, 2, 77),
           (24, 1, 77), (25, 1, 81), (26, 2, 84), (28, 1.5, 83), (29.5, .5, 80), (30, 2, 76)]
    m = make_mix(72, 16)
    for start, length, root, v in chords:
        notes = v * 2
        for i in range(8):
            m.note(nylon, notes[i], start + i * .5, .5, .1, -.25 + .07 * i, .3)
        m.note(bass, root, start, 1.2, .114, 0, .03)
        if start >= 32:
            m.note(bass, root + 12, start + 2.5, .75, .062, 0, .03)
    for s, d, n in mel:
        m.note(ep, n, s, d * .92, .14, .09, .13, bright=1.2)
    for s, d, n in shift(mel, 32):
        m.note(clean_gtr, n, s, d * .86, .14, .1, .14)
        if s % 4 == 2:
            m.note(glock, n, s, d * .7, .065, .25, .14)
    dp.save("Lakeside", m.render(fade=0, target_rms=.092, loop=True))


# ---------------- 夜晚 ----------------
def evening(make_mix):
    prog = [(0, 4, 38, [53, 60, 64, 69]), (4, 4, 46, [62, 65, 69]), (8, 4, 43, [58, 62, 65]), (12, 4, 45, [55, 61, 64])]
    mel = [(0, 1, 69), (1, 1, 74), (2, 2, 77), (4, 1.5, 77), (5.5, .5, 74), (6, 2, 70), (8, 1, 70), (9, 1, 74), (10, 2, 79),
           (12, 1.5, 76), (13.5, .5, 73), (14, 2, 69)]
    mel_b = [(0, 1, 69), (1, 1, 74), (2, 1, 77), (3, 1, 81), (4, 1.5, 81), (5.5, .5, 77), (6, 2, 74), (8, 1, 74), (9, 1, 70), (10, 2, 67),
             (12, 1, 73), (13, 1, 76), (14, 2, 81)]
    m = make_mix(76, 16)
    for k in range(4):
        base = k * 16
        for start, length, root, v in prog:
            for i, n in enumerate(v):
                m.note(ep, n, base + start + i * .08, 1.5, .074, -.2 + .13 * i, .14, bright=.6)
            m.note(bass, root, base + start, 1.2, .125, 0, .03)
        part = mel if k % 2 == 0 else mel_b
        for s, d, n in part:
            m.note(clean_gtr, n, base + s, d * .95, .12, .1, .35)
            if k == 3:
                m.note(ep, n + 12, base + s, d * .9, .045, .3, .35, bright=.4)
        if k >= 1:
            for b in range(4):
                bb = base + b * 4
                m.hit(kick, bb, .18, 0, .05)
                m.hit(brush, bb + 1, .1, .05, .2)
                m.hit(brush, bb + 3, .1, .05, .2)
                for i in range(4):
                    m.hit(hat, bb + i + .5, .025, .2, .08)
    dp.save("Evening", m.render(fade=0, target_rms=.088, loop=True))


def main():
    parser = argparse.ArgumentParser(description="渲染游戏循环配乐")
    parser.add_argument("--soundfont", required=True, type=Path, help="FluidR3_GM.sf2 路径")
    parser.add_argument("--output", default=LOOPS, type=Path, help="循环曲输出目录")
    parser.add_argument("--extras", action="store_true", help="同时重渲染旧版提示音乐和宣传音轨")
    args = parser.parse_args()
    if args.extras and lameenc is None:
        parser.error("--extras 需要安装 lameenc")

    make_mix = partial(BgmMix, SampleBank(args.soundfont))
    dp.save = partial(route_save, loop_dir=args.output)
    dp.check_voicings()
    shop_loop(make_mix, "Opening", 100, "opening")
    shop_loop(make_mix, "Business", 92, "business")
    shop_loop(make_mix, "Expansion", 92, "expansion", .108)
    shop_loop(make_mix, "Expo", 112, "expo", .11)
    for arrange in (evening, arcade, cardroom, fairground, lakeside):
        arrange(make_mix)
    dp.piece_racing(loop=True, make_mix=make_mix)
    dp.piece_football(loop=True, make_mix=make_mix)
    if args.extras:
        dp.stinger_champion()
        dp.stinger_surge()
        dp.stinger_crash()
        dp.stinger_open()
        dp.piece_theme()
        dp.piece_trailer()


if __name__ == "__main__":
    main()
