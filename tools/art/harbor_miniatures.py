"""晨湾航行。以船首为 -X、面向货架的一舷为 -Z，在同一组放样站上建船壳与栏杆。"""

import math

import numpy as np
import scene_prop_mesh as mesh

mesh.SWATCHES.update(
    {
        "hullgreen": ("#64715e", "wood"),
        "bootstripe": ("#a15f48", "wood"),
        "deckcream": ("#e1c9a5", "wood"),
        "planking": ("#ac855e", "wood"),
        "cabinglass": ("#52646a", "glaze"),
        "canvassail": ("#e1b05d", "cloth"),
        "ropetan": ("#be9c6b", "cloth"),
        "ocean": ("#698e99", "glaze"),
        "crest": ("#e1e0c9", "glaze"),
        "stackred": ("#b97657", "metal"),
    }
)
TAU = math.tau
STATIONS = [
    (-0.5, 0.025),
    (-0.452, 0.44),
    (-0.36, 0.79),
    (-0.21, 0.96),
    (0.08, 1),
    (0.31, 0.96),
    (0.46, 0.82),
    (0.49, 0.73),
]


def pose(m, angle, first=0):
    a = math.radians(angle)
    rotation = np.array(
        [[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]]
    )
    for i in range(first, len(m.vertices)):
        p, n, uv, t = m.vertices[i]
        m.vertices[i] = (rotation @ p, rotation @ n, uv, t)


def hull(m, halfwidth, height, z=0, floor=0):
    sections = []
    for x, w in STATIONS:
        sheer = 0.043 * (abs(x) * 2) ** 2 + 0.034 * max(0, -2 * x) ** 4
        sections.append(
            [
                (x * s, floor + height * h + sheer * h, z + side * w * halfwidth)
                for s, h, side in [
                    (0.90, 0, -0.36),
                    (0.97, 0.25, -0.76),
                    (1, 0.83, -1),
                    (1, 1, -1),
                    (1, 1, 1),
                    (1, 0.83, 1),
                    (0.97, 0.25, 0.76),
                    (0.90, 0, 0.36),
                ]
            ]
        )
    materials = [
        "bootstripe",
        "hullgreen",
        "deckcream",
        "planking",
        "deckcream",
        "hullgreen",
        "bootstripe",
        "walnut",
    ]
    for a, b in zip(sections, sections[1:]):
        for j, mat in enumerate(materials):
            k = (j + 1) % 8
            normal = (
                (0, 1, 0)
                if j == 3
                else (0, -1, 0)
                if j == 7
                else (0, 0, -1 if j < 3 else 1)
            )
            m.face([a[j], b[j], b[k], a[k]], mat, normal)
        for j, k in [(1, 2), (6, 5)]:
            for h in [0.26, 0.61]:
                start = np.array(a[j]) * (1 - h) + np.array(a[k]) * h
                end = np.array(b[j]) * (1 - h) + np.array(b[k]) * h
                m.rod(start, end, 0.0019, "oak", 5)
    for section, n in [(sections[0], (-1, 0, 0)), (sections[-1], (1, 0, 0))]:
        center = np.mean(section, axis=0)
        for a, b in zip(section, section[1:] + section[:1]):
            m.face([center, a, b], "planking", n)
    return sections


def rail(m, x0, x1, y, halfwidth, height=0.073):
    for side in [-1, 1]:
        pts = []
        for x in np.linspace(x0, x1, max(3, round((x1 - x0) / 0.13) + 1)):
            w = np.interp(x, [x for x, _ in STATIONS], [w for _, w in STATIONS])
            base = (x, y + 0.02 * (2 * x) ** 2, side * w * halfwidth)
            top = (x, base[1] + height, base[2])
            m.rod(base, top, 0.0065, "walnut", 8)
            pts.append(top)
        m.path(pts, 0.0075, "oak", 8)


def ring_on_side(m, x, y, z, r, tube, mat):
    for j in range(20):
        p, q = TAU * j / 20, TAU * (j + 1) / 20
        for k in range(8):

            def point(a, b):
                return (
                    x + (r + tube * math.cos(b)) * math.cos(a),
                    y + (r + tube * math.cos(b)) * math.sin(a),
                    z + tube * math.sin(b),
                )

            b, c = TAU * k / 8, TAU * (k + 1) / 8
            normal = (math.cos(b) * math.cos(p), math.cos(b) * math.sin(p), math.sin(b))
            m.face([point(p, b), point(q, b), point(q, c), point(p, c)], mat, normal)


def liferings(m, xs, y, z):
    for x in xs:
        for side in [-1, 1]:
            depth = z * side
            ring_on_side(m, x, y, depth, 0.035, 0.011, "white")
            for j in range(4):
                a = math.pi * j / 2 + 0.55
                p = (x + 0.035 * math.cos(a), y + 0.035 * math.sin(a), depth)
                delta = np.array([-0.005 * math.sin(a), 0.005 * math.cos(a), 0])
                m.rod(p - delta * 2.4, p + delta * 2.4, 0.0125, "stackred", 10)


def cabin(m, x, y, length, width, h, roof="hullgreen", windows=4):
    m.box((x, y + h / 2, 0), (length, h, width), "deckcream", 0.017, 0.006)
    m.box(
        (x, y + h + 0.010, 0),
        (length + 0.041, 0.019, width + 0.033),
        roof,
        0.012,
        0.004,
    )
    for side in [-1, 1]:
        for j in range(windows):
            xx = x + length * ((j + 0.5) / windows - 0.5)
            m.box(
                (xx, y + 0.58 * h, side * (width / 2 + 0.001)),
                (length / windows * 0.72, h * 0.54, 0.007),
                "cabinglass",
                0.006,
                0.002,
            )
    for front in [-1, 1]:
        for z in [-width * 0.21, width * 0.21]:
            m.box(
                (x + front * (length / 2 + 0.001), y + 0.58 * h, z),
                (0.008, h * 0.55, width * 0.32),
                "cabinglass",
                0.004,
                0.002,
            )


def lantern(m, x, y, z, sz):
    m.box((x, y, z), (sz * 0.66, sz, sz * 0.66), "amber", 0.002)
    for sign in [-1, 1]:
        m.box(
            (x, y + sz * 0.53 * sign, z),
            (sz * 0.9, sz * 0.11, sz * 0.9),
            "bronze",
            0.003,
        )
        for k in [-1, 1]:
            m.rod(
                (x + sign * sz * 0.32, y - sz * 0.48, z + k * sz * 0.32),
                (x + sign * sz * 0.32, y + sz * 0.48, z + k * sz * 0.32),
                sz * 0.045,
                "bronze",
                6,
            )


def skiff(m):
    hull(m, 0.162, 0.14)
    m.rod((0.09, 0.14, 0), (0.09, 0.81, 0), 0.014, "walnut", 12, 0.011)
    for y in [0.23, 0.43, 0.64, 0.78]:
        m.revolve(0.09, 0, [(y - 0.008, 0.017), (y + 0.008, 0.017)], "brass", 12)

    # The lugsail has three stitched cloth panels, a loose foot and a rounded belly.
    def sail(u, v):
        leading = -0.31 + 0.15 * v
        return (
            leading + (0.073 - leading) * u,
            0.228 + 0.49 * v + 0.048 * u,
            0.050 * math.sin(math.pi * u) * math.sin(math.pi * v),
        )

    for i in range(8):
        for j in range(9):
            u, v = i / 8, j / 9
            m.skin(
                [
                    sail(u, v),
                    sail(u + 1 / 8, v),
                    sail(u + 1 / 8, v + 1 / 9),
                    sail(u, v + 1 / 9),
                ],
                "canvassail",
                [0, 0, -1],
            )
    for v in [0, 1 / 3, 2 / 3, 1]:
        m.path([sail(u, v) for u in np.linspace(0, 1, 9)], 0.003, "ropetan", 6)
    m.rod(sail(0, 1), (0.095, 0.782, 0), 0.011, "oak", 8)
    m.rod((-0.45, 0.183, 0), (0.084, 0.78, 0), 0.0028, "ropetan", 6)
    for i, (x, y) in enumerate([(0.29, 0.231), (0.39, 0.216), (0.31, 0.312)]):
        m.box((x, y, 0), (0.128, 0.086, 0.147), "oak" if i != 2 else "deckcream", 0.005)
        m.box((x, y + 0.001, 0), (0.018, 0.09, 0.151), "leather", 0.001)
    for side in [-1, 1]:
        ring_on_side(m, 0.314, 0.129, 0.147 * side, 0.050, 0.014, "rubber")
    m.rod((-0.336, 0.15, 0), (-0.336, 0.237, 0), 0.012, "brass", 8)
    lantern(m, -0.336, 0.264, 0, 0.060)
    for side in [-1, 1]:
        m.path(
            [
                (-0.24, 0.169, side * 0.128),
                (-0.21, 0.108, side * 0.151),
                (-0.15, 0.094, side * 0.158),
                (-0.09, 0.145, side * 0.164),
            ],
            0.005,
            "ropetan",
            8,
        )
    for side in [-1, 1]:
        for u in [0.02, 0.33, 0.67, 0.97]:
            px, py, pz = sail(u, 0.66)
            m.blob((px, py, pz + side * 0.003), (0.006, 0.007, 0.004), "brass", 8, 4)
    pose(m, -33)


def beacon(m):
    hull(m, 0.192, 0.206)
    rail(m, -0.43, 0.445, 0.232, 0.18, 0.066)
    cabin(m, 0.042, 0.224, 0.431, 0.291, 0.225, "deckcream", 3)
    for x in [-0.14, 0.32]:
        for side in [-1, 1]:
            ring_on_side(m, x, 0.173, side * 0.194, 0.056, 0.014, "rubber")
    liferings(m, [0.118], 0.34, 0.156)
    m.box((0.13, 0.49, 0), (0.104, 0.074, 0.092), "bronze", 0.007)
    m.rod((0.21, 0.47, 0), (0.21, 0.62, 0), 0.008, "brass", 8)
    m.rod((-0.103, 0.462, 0), (-0.103, 0.517, 0), 0.012, "bronze", 10)
    m.rod((-0.067, 0.546, 0), (-0.145, 0.546, 0), 0.046, "gunmetal", 18)
    m.rod((-0.146, 0.546, 0), (-0.151, 0.546, 0), 0.036, "amber", 18)
    m.revolve(
        0.21,
        0,
        [(0.603, 0.010), (0.611, 0.018), (0.624, 0.014), (0.638, 0.005)],
        "bronze",
        12,
    )
    for x in [-0.27, 0.30]:
        for z in [-0.11, 0.11]:
            m.revolve(
                x, z, [(0.232, 0.016), (0.257, 0.010), (0.267, 0.017)], "brass", 10
            )
    pose(m, -35)


def tide(m):
    for z in [-0.127, 0.127]:
        hull(m, 0.080, 0.174, z)
    m.box((0.026, 0.179, 0), (0.865, 0.045, 0.388), "deckcream", 0.018)
    for x in [-0.213, 0.083, 0.315]:
        for z in [-0.133, 0.133]:
            m.box((x, 0.304, z), (0.024, 0.211, 0.024), "deckcream", 0.004)
    m.box((0.045, 0.414, 0), (0.706, 0.034, 0.366), "hullgreen", 0.009)
    cabin(m, 0.119, 0.432, 0.437, 0.279, 0.130, "hullgreen", 4)
    rail(m, -0.416, 0.423, 0.208, 0.196, 0.074)
    liferings(m, [0.04, 0.325], 0.252, 0.204)
    m.rod((0.064, 0.576, 0), (0.064, 0.658, 0), 0.011, "brass", 10)
    lantern(m, 0.064, 0.672, 0, 0.035)
    for x in [-0.07, 0.18]:
        for z in [-0.071, 0.071]:
            m.box((x, 0.244, z), (0.118, 0.016, 0.042), "oak", 0.006)
            for dx in [-0.037, 0.037]:
                m.box((x + dx, 0.221, z), (0.011, 0.032, 0.027), "deckcream", 0.002)
    pose(m, -35)


def flagship(m):
    m.box((0, 0.021, 0), (1.08, 0.042, 0.405), "ocean", 0.076, 0.01)
    hull(m, 0.154, 0.184, floor=0.032)
    for side in [-1, 1]:
        for row in range(2):
            for i in range(7):
                x = -0.48 + i * 0.145
                m.path(
                    [
                        (
                            x + k * 0.018,
                            0.059 + 0.037 * math.sin(math.pi * k / 8),
                            side * (0.166 + row * 0.012 + 0.009 * math.sin(k / 3)),
                        )
                        for k in range(9)
                    ],
                    0.012 if row else 0.014,
                    "crest" if row else "ocean",
                    8,
                )
    cabin(m, 0.044, 0.216, 0.793, 0.279, 0.117, "deckcream", 9)
    cabin(m, 0.088, 0.351, 0.610, 0.245, 0.100, "deckcream", 7)
    cabin(m, -0.103, 0.462, 0.213, 0.205, 0.073, "planking", 3)
    rail(m, -0.43, 0.44, 0.235, 0.151, 0.055)
    rail(m, -0.19, 0.369, 0.465, 0.116, 0.046)
    liferings(m, [-0.178, 0.278], 0.228, 0.152)
    for y, h, mat in [
        (0.465, 0.058, "deckcream"),
        (0.523, 0.116, "stackred"),
        (0.639, 0.028, "gunmetal"),
    ]:
        m.revolve(0.203, 0, [(y, 0.046), (y + h, 0.043)], mat, 24)
    for x, h in [(-0.25, 0.641), (0.046, 0.716)]:
        m.rod((x, 0.424, 0), (x, h, 0), 0.008, "walnut", 10, 0.005)
        m.skin(
            [(x, h, 0), (x + 0.070, h - 0.014, 0.004), (x, h - 0.041, 0)],
            "stackred" if x < 0 else "amber",
            [0, 0, -1],
        )
    for a, b in [
        ((-0.44, 0.295, 0), (-0.25, 0.621, 0)),
        ((-0.25, 0.62, 0), (0.046, 0.686, 0)),
        ((0.046, 0.683, 0), (0.42, 0.315, 0)),
    ]:
        m.rod(a, b, 0.002, "ropetan", 6)
        a, b = np.array(a), np.array(b)
        for j in range(1, 5):
            p = a + (b - a) * j / 5
            m.skin(
                [p, p + [0.024, 0.007, 0], p + [0.012, -0.022, 0]],
                ["amber", "hullgreen", "stackred", "cream"][j - 1],
                [0, 0, -1],
            )
    for side in [-1, 1]:
        for j in range(5):
            x = -0.40 + j * 0.155
            pts = [
                (
                    x + k * 0.018,
                    0.071 + 0.016 * k + 0.025 * math.sin(math.pi * k / 6),
                    side * (0.167 + 0.014 * k),
                )
                for k in range(7)
            ]
            m.path(pts, 0.009, "crest", 8)
    pose(m, -32)


BUILDERS = {
    98: ("model_harbor_skiff", skiff),
    99: ("model_harbor_beacon", beacon),
    100: ("model_harbor_tide", tide),
    110: ("model_harbor_flagship", flagship),
}
