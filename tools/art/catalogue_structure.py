"""Structural replacements for catalogue props; dimensions are in local metres, front is -Z."""

from math import cos, sin, pi, atan2, degrees, hypot
import numpy as np
from scene_prop_mesh import ring


def print_panel(m, points, material, normal):
    m.face(points, material, normal, [(0, 0), (1, 0), (1, 1), (0, 1)])


def front(m, x, y, z, w, h, mat):
    print_panel(
        m,
        [
            (x - w / 2, y - h / 2, z),
            (x + w / 2, y - h / 2, z),
            (x + w / 2, y + h / 2, z),
            (x - w / 2, y + h / 2, z),
        ],
        mat,
        [0, 0, -1],
    )


def panel_art(m, tag, corners):
    # Coordinates in the 512-square catalogue proof, clockwise from the upper left via the lower left.
    return m.art(tag, [(x * 312 / 512, y * 312 / 512) for x, y in corners])


def upright(m, x, foot_z, top_z, y0, y1, width, depth, mat):
    m.box(
        (x, (y0 + y1) / 2, (foot_z + top_z) / 2),
        (width, hypot(y1 - y0, top_z - foot_z), depth),
        mat,
        0.009,
        0.004,
        degrees(atan2(top_z - foot_z, y1 - y0)),
    )


def mirror(m):
    # The rim is a single moulding with a recessed inner lip and a solid wood rear panel.
    pane = panel_art(m, "mirror landscape", [(226, 121), (248, 378), (322, 350), (300, 92)])
    m.smoothness = {"mirror landscape": 0.57, "brass": 0.35}
    axis_y = 1.01
    tilt = 0.054

    def panel(x, y, z):
        return np.array(
            [
                x,
                axis_y + (y - axis_y) * cos(tilt) - z * sin(tilt),
                (y - axis_y) * sin(tilt) + z * cos(tilt),
            ]
        )

    outlines = []
    for w, h, r, z in [
        (0.574, 1.575, 0.039, 0.028),
        (0.587, 1.588, 0.046, 0.019),
        (0.587, 1.588, 0.046, -0.020),
        (0.575, 1.576, 0.040, -0.029),
        (0.513, 1.510, 0.023, -0.029),
        (0.503, 1.500, 0.018, -0.021),
    ]:
        outlines.append([panel(x, y + 0.985, z) for x, y in ring(w, h, r)])
    for j, (a, b) in enumerate(zip(outlines, outlines[1:])):
        for i in range(len(a)):
            k = (i + 1) % len(a)
            m.face([a[i], b[i], b[k], a[k]], "oak" if j in (2, 3) else "walnut")
    for loop, z, mat, w, h in [
        (outlines[0], 0.028, "walnut", 0.574, 1.575),
        (outlines[-1], -0.021, pane, 0.503, 1.500),
    ]:
        center = panel(0, 0.985, z)
        for i, a in enumerate(loop):
            b = loop[(i + 1) % len(loop)]
            pts = [center, a, b]
            uv = [(0.5 + p[0] / w, 0.5 + (p[1] - center[1]) / (h * cos(tilt))) for p in pts]
            m.face(pts, mat, [0, 0, 1 if z > 0 else -1], uv)
    for sign in (-1, 1):
        x = sign * 0.323
        m.box((x, 0.033, 0), (0.054, 0.066, 0.25), "walnut", 0.012)
        for foot in (-0.091, 0.091):
            upright(m, x, foot, 0, 0.059, axis_y, 0.043, 0.037, "walnut")
        m.rod((sign * 0.286, axis_y, 0), (sign * 0.348, axis_y, 0), 0.040, "oak", 24)
        m.rod((sign * 0.348, axis_y, 0), (sign * 0.35, axis_y, 0), 0.016, "brass", 16)
    m.box((0, 0.104, 0.065), (0.632, 0.064, 0.041), "walnut", 0.007)


def junk(m):
    for x, y, z, w, h, d in [
        (-0.17, 0.17, 0, 0.55, 0.34, 0.43),
        (-0.19, 0.45, 0.025, 0.36, 0.22, 0.31),
    ]:
        m.box((x, y, z), (w, h, d), "paper", 0.012)
        m.box((x, y + h / 2, z), (0.066, 0.004, d), "honey", 0.001)
        front(m, x, y + h * 0.32, z - d / 2 - 0.001, 0.066, h * 0.36, "honey")
    m.revolve(
        0.24,
        -0.13,
        [
            (0, 0),
            (0, 0.14),
            (0.012, 0.143),
            (0.16, 0.185),
            (0.17, 0.189),
            (0.17, 0.172),
            (0.023, 0.131),
            (0.023, 0),
        ],
        "rust",
    )


def rug(m):
    m.box((0, 0.008, 0), (0.90, 0.016, 0.62), "linen", 0.007, 0.002)
    m.box((0, 0.016, 0), (0.89, 0.002, 0.61), "rust", 0.004, 0.0004)
    m.box((0, 0.018, 0), (0.798, 0.002, 0.519), "honey", 0.003, 0.0004)
    m.box((0, 0.020, 0), (0.782, 0.002, 0.501), "walnut", 0.003, 0.0004)
    m.box((0, 0.022, 0), (0.77, 0.002, 0.489), "cotton", 0.003, 0.0004)
    weave = panel_art(m, "woven centre", [(114, 281), (223, 343), (402, 239), (296, 175)])
    print_panel(
        m,
        [
            (-0.382, 0.0231, -0.241),
            (0.382, 0.0231, -0.241),
            (0.382, 0.0231, 0.241),
            (-0.382, 0.0231, 0.241),
        ],
        weave,
        [0, 1, 0],
    )
    for sign in (-1, 1):
        for i in range(33):
            z = (i - 16) * 0.018
            m.rod(
                (sign * 0.444, 0.007, z),
                (sign * (0.481 + 0.003 * cos(i)), 0.004, z + 0.002 * sin(i)),
                0.004,
                "linen",
                5,
            )


def poster(m):
    art = panel_art(m, "floral print", [(176, 141), (175, 449), (375, 374), (373, 77)])
    m.box((0, 0.49, 0), (0.66, 0.98, 0.006), "linen", 0.003, 0.001)
    front(m, 0, 0.49, -0.0035, 0.66, 0.98, art)
    for side in (-1, 1):
        x = side * 0.288
        m.face(
            [
                (x - 0.063, 0.962, -0.004),
                (x - 0.032, 0.916, -0.004),
                (x + 0.067, 0.982, -0.004),
                (x + 0.041, 1.024, -0.004),
            ],
            "honey",
            [0, 0, -1],
        )


def dispenser(m):
    m.smoothness = {"screen": 0.48}
    m.box((0, 0.37, 0), (0.40, 0.70, 0.38), "enamel", 0.033, 0.014)
    m.box((0, 0.035, 0), (0.37, 0.07, 0.36), "olive", 0.022)
    front(m, 0, 0.48, -0.191, 0.258, 0.28, "steel")
    m.box((0, 0.357, -0.21), (0.285, 0.025, 0.09), "nickel")
    for x, mat in [(-0.068, "rust"), (0.068, "cup")]:
        m.rod((x, 0.565, -0.187), (x, 0.565, -0.226), 0.024, "steel")
        m.box((x, 0.572, -0.232), (0.049, 0.028, 0.031), mat, 0.005)
        m.rod((x, 0.558, -0.225), (x, 0.515, -0.225), 0.012, "nickel")
    m.revolve(
        0,
        0,
        [
            (0.707, 0),
            (0.707, 0.082),
            (0.751, 0.086),
            (0.79, 0.14),
            (0.805, 0.15),
            (0.822, 0.147),
            (0.835, 0.14),
            (0.86, 0.14),
            (0.867, 0.149),
            (0.888, 0.149),
            (0.898, 0.14),
            (1.10, 0.14),
            (1.11, 0.15),
            (1.131, 0.15),
            (1.156, 0.133),
            (1.16, 0),
        ],
        "screen",
    )
    for i in range(5):
        m.box((0.201, 0.20 + i * 0.024, 0), (0.004, 0.009, 0.15), "olive", 0.002)


def bottles(m, kind):
    cola = kind == "soda"
    label_points = {
        "wine": [(184, 285), (184, 381), (252, 369), (252, 275)],
        "baijiu": [(158, 286), (166, 399), (235, 397), (247, 281)],
        "soda": [(205, 231), (205, 299), (323, 298), (323, 228)],
    }
    label = panel_art(m, kind + " label", label_points[kind])
    for x in ([0] if cola else [-0.107, 0.107]):
        mat = {"wine": "forest", "baijiu": "white", "soda": "coalwood"}[kind]
        if cola:
            profile = [
                (0, 0),
                (0, 0.088),
                (0.026, 0.103),
                (0.09, 0.093),
                (0.14, 0.08),
                (0.24, 0.098),
                (0.36, 0.096),
                (0.411, 0.07),
                (0.45, 0.039),
                (0.49, 0.036),
                (0.49, 0),
            ]
        elif kind == "wine":
            profile = [
                (0, 0),
                (0, 0.081),
                (0.014, 0.096),
                (0.27, 0.096),
                (0.31, 0.090),
                (0.353, 0.054),
                (0.382, 0.04),
                (0.485, 0.037),
                (0.485, 0),
            ]
        else:
            profile = [
                (0, 0),
                (0, 0.079),
                (0.025, 0.09),
                (0.22, 0.105),
                (0.255, 0.10),
                (0.286, 0.067),
                (0.306, 0.042),
                (0.37, 0.042),
                (0.37, 0),
            ]
        m.revolve(x, 0, profile, mat)
        top = profile[-1][0]
        m.revolve(
            x,
            0,
            [(top - 0.019, 0.042), (top - 0.012, 0.047), (top + 0.035, 0.047), (top + 0.041, 0)],
            "rust",
        )
        low, high = (0.16, 0.32) if cola else (0.07, 0.25) if kind == "wine" else (0.075, 0.21)
        rad = 0.101 if cola else 0.098 if kind == "wine" else 0.105
        m.revolve(
            x,
            0,
            [(low, rad - 0.004), (low, rad), (high, rad), (high, rad - 0.004)],
            "red" if cola else "cream",
        )
        for i in range(12):
            u, v = i / 12, (i + 1) / 12

            def point(t, y):
                theta = (t - 0.5) * 2.35
                return (x + (rad + 0.001) * sin(theta), y, -(rad + 0.001) * cos(theta))

            m.face(
                [point(u, low), point(v, low), point(v, high), point(u, high)],
                label,
                [0, 0, -1],
                [(u, 0), (v, 0), (v, 1), (u, 1)],
            )
        for height in [low + 0.012, high - 0.012]:
            m.revolve(
                x,
                0,
                [(height, rad + 0.001), (height + 0.006, rad + 0.001)],
                "honey" if kind != "baijiu" else "cup",
            )


def bin_tray(m, x, z, w, d, h, mat):
    layers = []
    for y, pad in [(0, 0.022), (h - 0.02, 0), (h, 0), (h, 0.018), (0.025, 0.035)]:
        pts = ring(w - pad * 2, d - pad * 2, 0.04)
        layers.append(np.column_stack((pts[:, 0] + x, np.full(len(pts), y), pts[:, 1] + z)))
    # The lip returns down to the inside floor. Give each strip its own bounded UVs.
    for lower, upper in zip(layers, layers[1:]):
        for i in range(len(lower)):
            j = (i + 1) % len(lower)
            m.face([lower[i], upper[i], upper[j], lower[j]], mat)
    for loop, normal in [(layers[0], [0, -1, 0]), (layers[-1], [0, 1, 0])]:
        center = loop.mean(axis=0)
        for i, p in enumerate(loop):
            m.face([center, p, loop[(i + 1) % len(loop)]], mat, normal)


def litter(m):
    bin_tray(m, 0, 0, 0.52, 0.39, 0.125, "olive")
    m.box((0, 0.079, 0), (0.459, 0.061, 0.328), "sand", 0.028)
    rng = np.random.default_rng(140)
    for _ in range(115):
        x, z = rng.uniform([-0.213, -0.15], [0.213, 0.15])
        m.blob((x, 0.110, z), (0.009, 0.005, 0.011), rng.choice(["cotton", "cream", "sand"]), 6, 3)


def fries(m):
    bin_tray(m, 0, 0, 0.25, 0.147, 0.201, "red")
    rng = np.random.default_rng(94)
    for row in range(3):
        for col in range(6):
            x = (col - 2.5) * 0.034
            z = (row - 1) * 0.037
            h = rng.uniform(0.11, 0.18)
            m.box(
                (x, 0.238 + h * 0.14, z), (0.031, h, 0.032), "amber", 0.003, 0.002, rng.uniform(-8, 8)
            )
    m.face(
        [
            (-0.108, 0.045, -0.073),
            (0.108, 0.132, -0.073),
            (0.108, 0.159, -0.074),
            (-0.108, 0.074, -0.074),
        ],
        "cream",
        [0, 0, -1],
    )


def cola_cup(m):
    m.revolve(0, 0, [(0, 0), (0, 0.080), (0.015, 0.082), (0.23, 0.105), (0.23, 0)], "red")
    for i in range(48):
        a = i * 2 * pi / 48
        b = (i + 1) * 2 * pi / 48

        def p(t, h):
            r = 0.081 + 0.025 * h / 0.23
            return (r * cos(t), h, r * sin(t))

        lo = lambda t: 0.091 + 0.044 * cos(t)
        m.face([p(a, lo(a)), p(a, lo(a) + 0.036), p(b, lo(b) + 0.036), p(b, lo(b))], "cream")
    m.revolve(
        0,
        0,
        [
            (0.226, 0.108),
            (0.234, 0.111),
            (0.244, 0.111),
            (0.248, 0.104),
            (0.253, 0.099),
            (0.256, 0.07),
            (0.256, 0),
        ],
        "cream",
    )
    m.rod((0, 0.255, 0), (0.036, 0.36, 0.010), 0.010, "cream")
    for i in range(3):
        u = i / 3
        m.rod(
            (0.036 * u, 0.255 + 0.105 * u, 0.01 * u),
            (0.036 * (u + 0.14), 0.255 + 0.105 * (u + 0.14), 0.01 * (u + 0.14)),
            0.0104,
            "rust",
        )


def vintage_radio(m):
    m.box((0, 0.25, 0), (0.70, 0.49, 0.22), "sage", 0.028)
    m.box((0, 0.245, -0.116), (0.655, 0.423, 0.019), "honey", 0.012)
    for i in range(9):
        m.box((0, 0.079 + i * 0.028, -0.129), (0.593, 0.010, 0.009), "walnut", 0.002)
    front(m, -0.056, 0.382, -0.127, 0.457, 0.072, "coalwood")
    for i in range(24):
        front(m, -0.27 + i * 0.018, 0.381, -0.128, 0.003, 0.023 if i % 5 == 0 else 0.011, "cream")
    m.rod((0.25, 0.387, -0.125), (0.25, 0.387, -0.150), 0.039, "brass", 22)
    for x in (-0.277, 0.277):
        m.box((x, 0.519, 0), (0.035, 0.11, 0.035), "brass")
    m.box((0, 0.571, 0), (0.585, 0.034, 0.037), "brass", 0.01)
    m.box((0, 0.573, 0), (0.39, 0.039, 0.047), "rubber", 0.014)


def record_case(m):
    m.box((0, 0.09, 0), (0.57, 0.18, 0.395), "leather", 0.014)
    m.box((0, 0.181, 0), (0.569, 0.010, 0.394), "walnut", 0.012)
    m.box((0, 0.208, 0), (0.576, 0.046, 0.398), "leather", 0.016)
    for x in (-0.255, 0.255):
        m.box((x, 0.232, 0), (0.005, 0.002, 0.346), "brass", 0.001)
    for z in (-0.171, 0.171):
        m.box((0, 0.232, z), (0.515, 0.002, 0.005), "brass", 0.001)
    m.box((0, 0.176, -0.202), (0.060, 0.056, 0.010), "brass", 0.005)
    front(m, 0, 0.17, -0.208, 0.018, 0.012, "coalwood")


BUILDERS = {
    21: ("fitting_mirror", mirror),
    26: ("junk", junk),
    35: ("rug", rug),
    39: ("poster", poster),
    43: ("shop_dispenser", dispenser),
    56: ("wine", lambda m: bottles(m, "wine")),
    57: ("baijiu", lambda m: bottles(m, "baijiu")),
    60: ("soda", lambda m: bottles(m, "soda")),
    94: ("fast_fries", fries),
    95: ("fast_cola", cola_cup),
    140: ("pet_litter", litter),
    178: ("oldmarket_radio", vintage_radio),
    183: ("oldmarket_record", record_case),
}


def crate(m, w, d, h, mat):
    m.box((0, 0.018, 0), (w, 0.036, d), mat, 0.009)
    for x in [-w / 2 + 0.017, w / 2 - 0.017]:
        for z in [-d / 2 + 0.017, d / 2 - 0.017]:
            m.box((x, h / 2, z), (0.031, h, 0.031), mat, 0.004)
    for y in (0.26 * h, 0.72 * h):
        for z in (-d / 2, d / 2):
            m.box((0, y, z), (w, 0.39 * h, 0.017), mat, 0.005)
        for x in (-w / 2, w / 2):
            m.box((x, y, 0), (0.017, 0.39 * h, d), mat, 0.005)


def drink_crate(m):
    crate(m, 0.48, 0.36, 0.21, "sage")
    for x in [-0.175, -0.058, 0.058, 0.175]:
        for z in [-0.114, 0, 0.114]:
            m.revolve(
                x,
                z,
                [
                    (0.033, 0),
                    (0.033, 0.047),
                    (0.18, 0.047),
                    (0.221, 0.032),
                    (0.248, 0.023),
                    (0.269, 0.023),
                    (0.269, 0),
                ],
                "amber",
                16,
            )
            m.revolve(x, z, [(0.258, 0.025), (0.273, 0.025), (0.275, 0)], "sand", 16)


def fruit_crate(m):
    crate(m, 0.48, 0.34, 0.195, "oak")
    for x, z, mat in [
        (-0.146, -0.055, "orange"),
        (0.006, -0.07, "orange"),
        (-0.143, 0.07, "rust"),
        (-0.012, 0.065, "rust"),
    ]:
        m.blob((x, 0.18, z), (0.070, 0.065, 0.067), mat)
        m.rod((x, 0.236, z), (x + 0.004, 0.256, z), 0.004, "walnut", 6)
    for i in range(26):
        m.blob(
            (0.135 + 0.048 * sin(2.4 * i), 0.171 + 0.033 * (i // 9), 0.087 * cos(1.64 * i)),
            (0.027, 0.029, 0.027),
            "leather",
            9,
            6,
        )


def hamper(m):
    m.box((0, 0.16, 0), (0.48, 0.32, 0.255), "rust", 0.015)
    for z in [-0.129, 0.129]:
        m.box((0, 0.155, z), (0.476, 0.203, 0.003), "cream")
    for x in [-0.135, 0.135]:
        for z in [-0.131, 0.131]:
            m.box((x, 0.16, z), (0.017, 0.32, 0.005), "honey", 0.002)
        pts = [(x, 0.316 + 0.133 * sin(t), 0.124 * cos(t)) for t in np.linspace(0, pi, 15)]
        m.path(pts, 0.009, "honey", 8)


def pet_bed(m):
    bin_tray(m, 0, 0, 0.46, 0.38, 0.13, "sage")
    m.box((0, 0.095, 0), (0.404, 0.088, 0.324), "sand", 0.065, 0.018)
    for x in [-0.10, 0.10]:
        for z in [-0.079, 0.079]:
            m.blob((x, 0.121, z), (0.104, 0.038, 0.085), "honey", 16, 8)


def watch(m, kind):
    table = kind == "clock"
    pocket = kind == "pocket"
    metal = "nickel" if kind in ("steel", "pocket") else "bronze"
    x = 0
    y = 0.22 if table else 0.16
    z = -0.024
    r = 0.13 if table else 0.095
    if table:
        m.box((0, 0.032, 0.03), (0.405, 0.064, 0.16), "walnut", 0.016)
        m.box((0, 0.136, 0.03), (0.345, 0.17, 0.134), "walnut", 0.014)
        m.rod((0, y, 0.096), (0, y, -0.043), 0.164, "walnut", 56)
        z = -0.047
    elif not pocket:
        # Closed band around the wrist, including the inside wall and metal links.
        for i in range(36):
            a = i * 2 * pi / 36
            b = (i + 1) * 2 * pi / 36

            def band(t, radius, offset):
                return (offset, 0.14 + radius * cos(t), 0.111 + radius * 0.84 * sin(t))

            mat = "leather" if kind == "leather" else ("steel" if i % 2 else "nickel")
            for radius, sgn in [(0.132, 1), (0.118, -1)]:
                m.face(
                    [
                        band(a, radius, -0.054),
                        band(b, radius, -0.054),
                        band(b, radius, 0.054),
                        band(a, radius, 0.054),
                    ],
                    mat,
                    [0, sgn * cos(a), sgn * sin(a)],
                )
            for xx in [-0.054, 0.054]:
                m.face(
                    [band(a, 0.132, xx), band(b, 0.132, xx), band(b, 0.118, xx), band(a, 0.118, xx)],
                    mat,
                    [xx, 0, 0],
                )
    m.rod((x, y, z + 0.029), (x, y, z), r, metal, 56)
    m.rod((x, y, z), (x, y, z - 0.004), r * 0.91, "cream", 56)
    for i in range(12):
        a = i * pi / 6
        m.rod(
            (r * 0.73 * sin(a), y + r * 0.73 * cos(a), z - 0.005),
            (r * 0.83 * sin(a), y + r * 0.83 * cos(a), z - 0.005),
            r * 0.017,
            "coalwood",
            6,
        )
    for a, length in [(-0.80, 0.56), (1.12, 0.77)]:
        m.rod(
            (0, y, z - 0.008),
            (r * length * sin(a), y + r * length * cos(a), z - 0.008),
            r * 0.025,
            "coalwood",
            8,
        )
    if pocket:
        pts = [
            (0.032 * cos(a), y + r + 0.026 + 0.029 * sin(a), z + 0.011)
            for a in np.linspace(0, 2 * pi, 19)
        ]
        m.path(pts, 0.006, metal)


def folk(m):
    art = panel_art(m, "guitar sleeve", [(174, 224), (218, 431), (423, 361), (379, 155)])
    for x, z, y, mat in [(-0.075, 0.05, 0.246, "cup"), (0.055, -0.02, 0.209, art)]:
        m.box((x, y, z), (0.402, 0.410, 0.015), "paper", 0.005)
        front(m, x, y, z - 0.008, 0.389, 0.398, mat)


def album(m):
    cover = panel_art(m, "bound album", [(91, 191), (192, 387), (454, 292), (347, 105)])
    m.box((0, 0.053, 0), (0.42, 0.085, 0.32), "cream", 0.012)
    for y in [0.008, 0.101]:
        m.box((0, y, 0), (0.437, 0.015, 0.335), "olive", 0.009)
    print_panel(
        m,
        [
            (-0.216, 0.109, 0.164),
            (0.216, 0.109, 0.164),
            (0.216, 0.109, -0.164),
            (-0.216, 0.109, -0.164),
        ],
        cover,
        [0, 1, 0],
    )
    m.box((-0.208, 0.054, 0), (0.031, 0.10, 0.336), "olive", 0.012)
    for z in [-0.11, 0, 0.11]:
        m.box((-0.204, 0.055, z), (0.045, 0.112, 0.008), "honey", 0.004)


def pen_set(m):
    bin_tray(m, 0, 0, 0.52, 0.226, 0.066, "coalwood")
    m.box((0, 0.048, 0), (0.475, 0.032, 0.188), "sand")
    m.box((0, 0.145, 0.106), (0.518, 0.179, 0.020), "coalwood", 0.009, 0.005, 6)
    front(m, 0, 0.147, 0.100, 0.48, 0.148, "sand")
    for x1, x2, r, mat in [
        (-0.215, -0.19, 0.009, "brass"),
        (-0.19, -0.05, 0.018, "coalwood"),
        (-0.05, -0.04, 0.020, "brass"),
        (-0.04, 0.062, 0.021, "coalwood"),
        (0.062, 0.076, 0.021, "brass"),
    ]:
        m.rod((x1, 0.086, 0), (x2, 0.086, 0), r, mat, 14)
    m.box((0.157, 0.091, 0), (0.09, 0.057, 0.083), "coalwood")
    m.revolve(0.157, 0, [(0.118, 0.035), (0.139, 0.035), (0.142, 0)], "brass", 22)


def cassette(m):
    m.box((0, 0.185, 0), (0.47, 0.37, 0.135), "consoleedge", 0.022)
    front(m, 0, 0.185, -0.068, 0.42, 0.311, "console")
    m.box((0, 0.162, -0.074), (0.31, 0.164, 0.019), "gunmetal", 0.008)
    front(m, 0, 0.162, -0.085, 0.26, 0.097, "walnut")
    for x in [-0.078, 0.078]:
        m.rod((x, 0.163, -0.087), (x, 0.163, -0.09), 0.029, "iron", 20)
    for i in range(4):
        m.box(
            (-0.133 + i * 0.082, 0.377, 0), (0.071, 0.022, 0.060), "rust" if i == 3 else "cream", 0.005
        )
    m.path(
        [
            (-0.225, 0.16, 0),
            (-0.29, 0.117, 0),
            (-0.305, 0.029, -0.058),
            (-0.22, 0.012, -0.11),
            (0.08, 0.014, -0.144),
        ],
        0.005,
        "rubber",
    )
    for x in [0.088, 0.132]:
        m.blob((x, 0.017, -0.15), (0.023, 0.013, 0.016), "iron", 12, 6)


def leash(m):
    # A broad woven ribbon, wound on the ground, with a separate wrist loop and snap hook.
    for j in range(2):
        r = 0.113 + j * 0.026
        pts = [(r * cos(a), 0.025, r * 0.77 * sin(a)) for a in np.linspace(0.15, 2 * pi + 0.16, 38)]
        for p, q in zip(pts, pts[1:]):
            x, y, z = p
            X, Y, Z = q
            m.skin([(x, 0.006, z), (X, 0.006, Z), (X, 0.049, Z), (x, 0.049, z)], "cup", [x, 0, z])
    pts = [(0.185 + 0.099 * cos(a), 0.026, -0.085 + 0.054 * sin(a)) for a in np.linspace(0, 2 * pi, 28)]
    for p, q in zip(pts, pts[1:]):
        m.skin(
            [(p[0], 0.009, p[2]), (q[0], 0.009, q[2]), (q[0], 0.043, q[2]), (p[0], 0.043, p[2])],
            "cup",
            [p[0] - 0.185, 0, p[2] + 0.085],
        )
    m.box((0.135, 0.027, -0.037), (0.085, 0.039, 0.033), "brass", 0.004)
    pts = [
        (-0.132 - 0.038 * (1 - cos(a)), 0.022, -0.042 + 0.017 * sin(a))
        for a in np.linspace(0, 2 * pi, 18)
    ]
    m.path(pts, 0.005, "nickel")


def lamp(m):
    m.box((0, 0.020, 0), (0.196, 0.041, 0.157), "sage", 0.016)
    m.rod((0, 0.043, 0), (0.07, 0.219, 0), 0.012, "sage")
    m.rod((0.07, 0.219, 0), (-0.069, 0.295, 0), 0.011, "sage")
    for x, y in [(0, 0.045), (0.07, 0.219), (-0.069, 0.295)]:
        m.rod((x, y, -0.016), (x, y, 0.016), 0.018, "brass")
    m.rod((-0.069, 0.294, 0), (-0.109, 0.258, -0.02), 0.041, "sage", 24, r2=0.065)
    m.rod((-0.109, 0.258, -0.02), (-0.11, 0.257, -0.021), 0.057, "cream", 24)


def shelf_stereo(m):
    for x in [-0.22, 0.22]:
        m.box((x, 0.148, 0.014), (0.135, 0.296, 0.18), "walnut")
        front(m, x, 0.148, -0.077, 0.117, 0.264, "iron")
        for y, r in [(0.11, 0.047), (0.219, 0.029)]:
            m.rod((x, y, -0.077), (x, y, -0.079), r, "gunmetal", 24)
            m.rod((x, y, -0.080), (x, y, -0.084), r * 0.40, "rubber", 18)
    m.box((0, 0.084, 0), (0.283, 0.169, 0.196), "steel")
    for i in range(9):
        m.box((0, 0.169, -0.045 + i * 0.011), (0.211, 0.002, 0.004), "gunmetal", 0.001)
    for x, r in [(-0.092, 0.010), (-0.053, 0.011), (0.081, 0.035)]:
        m.rod((x, 0.089, -0.099), (x, 0.089, -0.111), r, "nickel", 20)


def topiary(m):
    from kitchen_catalog_models import leaf_blade

    m.revolve(
        0,
        0,
        [
            (0, 0),
            (0, 0.123),
            (0.024, 0.129),
            (0.27, 0.163),
            (0.28, 0.176),
            (0.315, 0.176),
            (0.315, 0.151),
            (0.286, 0.151),
            (0.286, 0),
        ],
        "rust",
        32,
    )
    m.revolve(0, 0, [(0.289, 0), (0.289, 0.15), (0.294, 0.15), (0.294, 0)], "soil", 28)
    m.rod((0, 0.288, 0), (0, 0.86, 0), 0.022, "walnut", 10, 0.006)
    for tier in range(9):
        h = 0.38 + tier * 0.055
        spread = 0.148 * (1 - (tier / 10) ** 1.5)
        count = 12 - tier // 2
        for i in range(count):
            a = (i / count + tier * 0.383) * 2 * pi
            point = np.array([spread * cos(a), h, spread * sin(a)])
            m.rod((0, h - 0.044, 0), point, 0.005, "forest", 6, 0.003)
            for turn in [-0.65, 0.47]:
                delta = np.array([0.048 * cos(a + turn), 0.038, 0.048 * sin(a + turn)])
                leaf_blade(
                    m,
                    point - delta * 0.38,
                    point + delta,
                    0.027,
                    "leaf" if (i + tier) % 3 else "sprout",
                    0.010,
                )


def model_kit(m):
    bin_tray(m, 0, 0, 0.64, 0.41, 0.112, "paper")
    m.box((0, 0.247, 0.19), (0.634, 0.287, 0.024), "paper", 0.006, 0.003, 9)
    for z in [-0.143, 0.143]:
        m.rod((-0.267, 0.094, z), (0.267, 0.094, z), 0.011, "cream", 8)
    for x in [-0.267, 0, 0.267]:
        m.rod((x, 0.094, -0.143), (x, 0.094, 0.143), 0.011, "cream", 8)
    for x in [-0.135, 0.129]:
        m.box((x, 0.092, -0.07), (0.112, 0.031, 0.079), "cream", 0.012)
        m.rod((x, 0.094, -0.143), (x, 0.094, -0.105), 0.007, "cream", 8)
    m.blob((-0.144, 0.098, 0.078), (0.107, 0.026, 0.046), "cream", 18, 6)
    m.rod((-0.144, 0.094, 0.110), (-0.144, 0.094, 0.143), 0.006, "cream", 8)
    m.skin([(0.075, 0.10, 0.043), (0.232, 0.10, 0.055), (0.208, 0.10, 0.128)], "cream", [0, 1, 0])
    m.rod((0.209, 0.096, 0.122), (0.209, 0.096, 0.143), 0.007, "cream", 8)


def combo(m):
    bin_tray(m, 0, 0, 0.78, 0.44, 0.148, "paper")
    m.box((0, 0.287, 0.213), (0.772, 0.32, 0.024), "paper", 0.014, 0.004, 12)
    front(m, 0, 0.080, -0.219, 0.69, 0.085, "rust")
    for y, r, h, mat in [
        (0.126, 0.149, 0.048, "bun"),
        (0.166, 0.151, 0.025, "leaf"),
        (0.183, 0.142, 0.026, "rust"),
        (0.208, 0.142, 0.035, "walnut"),
        (0.245, 0.153, 0.063, "bun"),
    ]:
        m.blob((-0.19, y, -0.038), (r, h, r), mat, 22, 9)
    rng = np.random.default_rng(97)
    for _ in range(17):
        x, z = rng.uniform(-0.098, 0.098, 2)
        m.blob(
            (-0.19 + x, 0.244 + 0.063 * (max(0, 1 - (x * x + z * z) / 0.153**2)) ** 0.5, -0.038 + z),
            (0.005, 0.002, 0.008),
            "cream",
            6,
            4,
        )
    for x, z in [(0.106, -0.094), (0.212, -0.057), (0.274, 0.007)]:
        m.blob((x, 0.156, z), (0.064, 0.060, 0.065), "crust", 11, 6)
    start = len(m.vertices)
    cola_cup(m)
    for index in range(start, len(m.vertices)):
        position, normal, uv, material = m.vertices[index]
        m.vertices[index] = (position * 0.86 + (0.138, 0.084, 0.092), normal, uv, material)


EXTRA = {
    41: ("shop_plant", topiary),
    97: ("fast_combo", combo),
    155: ("model_starlight_company", model_kit),
    58: ("drink", drink_crate),
    61: ("fruit", fruit_crate),
    62: ("visit_hamper", hamper),
    144: ("pet_leash", leash),
    154: ("pet_high_bed", pet_bed),
    175: ("oldmarket_watch", lambda m: watch(m, "leather")),
    176: ("oldmarket_clock", lambda m: watch(m, "clock")),
    177: ("oldmarket_pocket", lambda m: watch(m, "pocket")),
    179: ("oldmarket_cassette", cassette),
    182: ("oldmarket_folk", folk),
    184: ("oldmarket_book", album),
    185: ("oldmarket_pen", pen_set),
    187: ("used_0", lamp),
    189: ("used_2", lambda m: watch(m, "steel")),
    194: ("used_7", shelf_stereo),
}
BUILDERS.update(EXTRA)
