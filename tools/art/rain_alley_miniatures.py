"""雨巷的黄铜自动人偶、透明雨披与钟楼微缩场景。"""

import math

import numpy as np
from PIL import Image, ImageDraw
from harbor_miniatures import lantern, pose, ring_on_side
from scene_prop_mesh import ring


def clock(m, x, y, z, r):
    # Recess a printed dial inside a solid brass bezel; the same dial is readable at shelf distance.
    if "clock dial" not in m.decals:
        tile = Image.new("RGB", (256, 256), "#e8d7a7")
        d = ImageDraw.Draw(tile)
        for i in range(60):
            a = i * math.tau / 60

            def tick(rad):
                return (128 + rad * math.sin(a), 128 - rad * math.cos(a))

            d.line(
                [tick(110 if i % 5 else 91), tick(118)],
                fill="#493d30",
                width=3 if i % 5 else 7,
            )
        d.line([(80, 91), (128, 128), (174, 62)], fill="#3a3228", width=10)
        d.ellipse((120, 120, 136, 136), fill="#8b693f")
        m.decals["clock dial"] = tile
    m.rod((x, y, z + 0.015), (x, y, z), r * 1.09, "brass", 28)
    for j in range(32):
        angles = [math.tau * (j + 1) / 32, math.tau * j / 32]
        pts = [(x, y, z - 0.001)] + [
            (x + r * math.cos(a), y + r * math.sin(a), z - 0.001) for a in angles
        ]
        uv = [(0.5, 0.5)] + [
            (0.5 + 0.49 * math.cos(a), 0.5 + 0.49 * math.sin(a)) for a in angles
        ]
        m.face(pts, "clock dial", (0, 0, -1), uv)
    ring_on_side(m, x, y, z - 0.003, r * 1.025, 0.025 * r, "bronze")


def nightwatch(m):
    for x in [-0.089, 0.083]:
        m.box((x, 0.050, -0.016), (0.143, 0.10, 0.186), "coalwood", 0.026, 0.013)
        m.rod((x, 0.084, 0), (x, 0.206, 0), 0.043, "brass", 14)
    levels = []
    for y, w, d in [
        (0.144, 0.397, 0.236),
        (0.169, 0.391, 0.228),
        (0.386, 0.279, 0.184),
        (0.424, 0.218, 0.160),
    ]:
        outline = ring(w, d, 0.030, 4)
        levels.append(np.array([(x, y, z) for x, z in outline]))
    m.loft(levels, "gunmetal")
    for side in [-1, 1]:
        m.skin(
            [
                (side * 0.022, 0.407, -0.088),
                (side * 0.068, 0.408, -0.088),
                (side * 0.115, 0.152, -0.118),
                (side * 0.043, 0.152, -0.122),
            ],
            "canvassail",
            (0, 0, -1),
        )
    for a, b, c in [
        ((-0.14, 0.377, 0), (-0.205, 0.313, -0.032), (-0.278, 0.337, -0.108)),
        ((0.14, 0.377, 0), (0.187, 0.281, -0.012), (0.212, 0.214, -0.041)),
    ]:
        m.rod(a, b, 0.061, "gunmetal", 14, 0.051)
        m.blob(b, (0.053, 0.048, 0.049), "bronze", 14, 7)
        m.rod(b, c, 0.046, "gunmetal", 14, 0.037)
        m.blob(c, (0.045, 0.044, 0.046), "bronze", 12, 7)
    m.box((0.197, 0.25, -0.026), (0.080, 0.022, 0.08), "stackred", 0.012)
    m.box((-0.087, 0.219, -0.126), (0.153, 0.132, 0.054), "oak", 0.012)
    m.path(
        [(0.119, 0.412, -0.080), (-0.003, 0.325, -0.110), (-0.14, 0.225, -0.132)],
        0.013,
        "leather",
        8,
    )
    m.rod((0, 0.406, 0), (0, 0.459, 0), 0.062, "brass", 16)
    m.box((0, 0.548, 0.002), (0.333, 0.258, 0.239), "shell", 0.041, 0.018)
    m.box((0, 0.546, -0.124), (0.266, 0.175, 0.018), "bronze", 0.028, 0.008)
    m.box((0, 0.544, -0.136), (0.229, 0.144, 0.011), "rubber", 0.023, 0.005)
    for x in [-0.062, 0.062]:
        m.box((x, 0.542, -0.144), (0.032, 0.066, 0.008), "amber", 0.009, 0.003)
    # Open, faceted rain hood. The brow and cheek edges leave the face uncovered.
    rings = []
    count = 12
    for y, rx, rz, cz in [
        (0.423, 0.231, 0.172, 0.017),
        (0.552, 0.246, 0.184, 0.002),
        (0.662, 0.192, 0.145, 0.010),
        (0.722, 0.108, 0.075, 0.019),
        (0.746, 0.019, 0.017, 0.011),
    ]:
        rings.append(
            [
                np.array(
                    [
                        rx * math.cos(a),
                        y + 0.016 * math.cos(3 * a),
                        cz + rz * math.sin(a),
                    ]
                )
                for a in np.linspace(0, math.tau, count, endpoint=False)
            ]
        )
    for k, (low, high) in enumerate(zip(rings, rings[1:])):
        for j in range(count):
            jj = (j + 1) % count
            if k < 2 and 7 <= j <= 10:
                continue
            normal = (
                math.cos(math.tau * (j + 0.5) / count),
                0.5,
                math.sin(math.tau * (j + 0.5) / count),
            )
            m.face([low[j], high[j], high[jj]], "glass", normal)
            m.face([low[j], high[jj], low[jj]], "glass", normal)
        for j in [2, 5, 7, 11]:
            m.rod(low[j], high[j], 0.0035, "cream", 6)
    for j in range(7, 11):
        m.rod(rings[2][j], rings[2][j + 1], 0.004, "deckcream", 6)
    for j in range(count):
        if not 7 <= j <= 10:
            m.rod(rings[0][j], rings[0][(j + 1) % count], 0.003, "deckcream", 6)
    x, z = -0.286, -0.113
    m.path(
        [
            (x - 0.035, 0.237, z),
            (x - 0.030, 0.305, z),
            (x, 0.333, z),
            (x + 0.035, 0.304, z),
            (x + 0.04, 0.237, z),
        ],
        0.006,
        "brass",
        8,
    )
    lantern(m, x, 0.163, z, 0.136)
    m.revolve(x, z, [(0.229, 0.060), (0.254, 0.037), (0.272, 0.016)], "bronze", 12)
    pose(m, -20)


def workshop(m, mechanic):
    m.box((0, 0.026, 0), (0.96, 0.052, 0.59), "stone", 0.025, 0.007)
    for x in np.linspace(-0.43, 0.43, 12):
        m.box((x, 0.030, -0.297), (0.002, 0.034, 0.003), "walnut", 0.0004, 0.0002)
    # Set the watchmaker's complete bench and figure into the open bay.
    start = len(m.vertices)
    mechanic(m)
    for i in range(start, len(m.vertices)):
        p, n, uv, t = m.vertices[i]
        m.vertices[i] = (p * 0.37 + [0.145, 0.055, -0.068], n, uv, t)
    m.box((0.125, 0.304, 0.206), (0.573, 0.506, 0.066), "planking", 0.011)
    for x in [-0.16, 0.398]:
        for z in [-0.165, 0.203]:
            m.box((x, 0.301, z), (0.034, 0.50, 0.035), "walnut", 0.005)
    m.box((0.12, 0.519, -0.163), (0.584, 0.052, 0.043), "oak", 0.007)
    for i in range(10):
        x = -0.181 + i * 0.066
        m.box((x, 0.555, 0.008), (0.065, 0.040, 0.504), "hullgreen", 0.004, 0.002, -12)
    m.box((-0.258, 0.44, 0.050), (0.252, 0.785, 0.284), "deckcream", 0.017, 0.005)
    for h in [0.109, 0.529, 0.723, 0.823]:
        m.box((-0.258, h, 0.050), (0.278, 0.025, 0.303), "oak", 0.008)
    for side in [-1, 1]:
        x = -0.258 + side * 0.112
        m.box((x, 0.438, -0.098), (0.015, 0.64, 0.012), "planking", 0.002)
    clock(m, -0.258, 0.672, -0.101, 0.093)
    for y in [0.291, 0.414]:
        m.box((-0.258, y, -0.099), (0.079, 0.107, 0.014), "walnut", 0.006)
        m.box((-0.258, y, -0.108), (0.053, 0.082, 0.005), "amber", 0.004)
    m.box((-0.258, 0.836, 0.05), (0.295, 0.033, 0.321), "walnut", 0.012)
    m.revolve(
        -0.258,
        0.05,
        [
            (0.85, 0.138),
            (0.878, 0.136),
            (0.913, 0.125),
            (0.948, 0.092),
            (0.971, 0.046),
            (0.980, 0.014),
        ],
        "hullgreen",
        24,
    )
    m.rod((-0.258, 0.972, 0.05), (-0.258, 1.011, 0.05), 0.008, "bronze", 10)
    m.blob((-0.258, 1.014, 0.05), (0.015, 0.018, 0.015), "amber", 12, 6)
    gx, gy, gz = 0.307, 0.409, 0.157
    ring_on_side(m, gx, gy, gz, 0.072, 0.012, "brass")
    for i in range(12):
        a = i * math.tau / 12
        direction = np.array([math.cos(a), math.sin(a), 0])
        origin = np.array([gx, gy, gz])
        m.rod(origin + 0.065 * direction, origin + 0.088 * direction, 0.009, "brass", 6)
        if i % 2 == 0:
            m.rod(origin, origin + 0.064 * direction, 0.005, "brass", 6)
    for x, z in [(-0.405, -0.06), (-0.316, -0.181)]:
        m.box((x, 0.096, z), (0.098, 0.088, 0.082), "oak", 0.005)
        for dx in [-0.034, 0.034]:
            m.box((x + dx, 0.096, z - 0.042), (0.008, 0.087, 0.008), "walnut", 0.001)
    for k in range(7):
        a = k * 2.4
        m.blob(
            (
                0.391 + 0.034 * math.cos(a),
                0.140 + 0.012 * k,
                -0.168 + 0.026 * math.sin(a),
            ),
            (0.029, 0.014, 0.019),
            "leaf",
            9,
            5,
        )
    m.revolve(
        0.392, -0.17, [(0.052, 0.034), (0.121, 0.049), (0.128, 0.049)], "rust", 16
    )
    pose(m, -22)
