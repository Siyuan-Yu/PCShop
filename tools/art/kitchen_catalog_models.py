"""Workshop drawings for the restaurant range, refrigeration and ten shelf products.
Coordinates use metres for appliances; the front of each appliance faces -Z.
"""

from math import cos, sin, pi, tau
import numpy as np
from PIL import Image, ImageDraw
import scene_prop_mesh as mesh
from scene_prop_mesh import ring

A = np.asarray


def profiles(x, z, rows):
    layers = []
    for y, width, depth, radius in rows:
        path = ring(width, depth, radius, 4)
        layers.append(np.column_stack((x + path[:, 0], np.full(len(path), y), z + path[:, 1])))
    return layers


def face_print(m, x, y, z, w, h, material, back=False):
    m.face(
        [
            (x - w / 2, y - h / 2, z),
            (x + w / 2, y - h / 2, z),
            (x + w / 2, y + h / 2, z),
            (x - w / 2, y + h / 2, z),
        ],
        material,
        [0, 0, 1 if back else -1],
        [(0, 0), (1, 0), (1, 1), (0, 1)],
    )


def transform(m, start, rotation, delta=(0, 0, 0)):
    rotation = A(rotation)
    for i in range(start, len(m.vertices)):
        p, n, uv, t = m.vertices[i]
        m.vertices[i] = (rotation @ p + delta, rotation @ n, uv, t)


def axial(m, x, y, z, profile, mat, sides=40):
    # Lens barrels and wheel rims have their axis normal to the front face.
    first = len(m.vertices)
    m.revolve(0, 0, profile, mat, sides)
    transform(m, first, [[1, 0, 0], [0, 0, 1], [0, -1, 0]], (x, y, z))


def arc_rod(m, points, radius, mat, segments=8):
    points = A(points)
    m.path(points, radius, mat, segments)
    for p in points[1:-1]:
        m.blob(p, (radius,) * 3, mat, segments, 4)


def appliance_feet(m, width, depth, height):
    for x in (-width / 2, width / 2):
        for z in (-depth / 2, depth / 2):
            m.revolve(
                x,
                z,
                [
                    (0, 0),
                    (0.004, 0.034),
                    (0.015, 0.034),
                    (0.022, 0.024),
                    (0.028, 0.019),
                    (height, 0.020),
                    (height, 0),
                ],
                "rubber",
                16,
            )
            m.rod((x, 0.022, z), (x, height, z), 0.018, "gunmetal", 12)


def range_model(m):
    m.smoothness = {
        "range metal": 0.54,
        "range back": 0.45,
        "range enamel": 0.24,
        "range face": 0.28,
        "steel": 0.48,
        "silver": 0.52,
        "nickel": 0.62,
        "wok": 0.3,
        "iron": 0.22,
        "honey": 0.16,
    }
    folder = mesh.ROOT / "docs/art-direction/concept/餐馆一体炒灶-20261130"
    design = Image.open(folder / "一体式炒灶概念.png").convert("RGB")
    # Continuous samples of the actual brushed metal and stove enamel, excluding hardware and shadows.
    for name, rect in [
        ("range metal", (656, 384, 798, 409)),
        ("range back", (183, 316, 323, 343)),
        ("range enamel", (716, 635, 808, 659)),
        ("range face", (664, 673, 769, 690)),
    ]:
        sample = np.asarray(design.crop(rect), dtype=float)
        base = np.median(sample.reshape(-1, 3), axis=0)
        # A material sample carries the brushwork, while room lighting supplies the broad gradients.
        if name in ("range back", "range metal"):
            base = 0.55 * base + 0.45 * np.array([195, 185, 167])
        else:
            base = 0.46 * base + 0.54 * np.array([112, 111, 103])
        rng = np.random.default_rng(200 + list(rect)[0])
        lines = rng.normal(0, 1.2, (256, 1, 1)) + rng.normal(0, 0.8, (256, 256, 1))
        m.decals[name] = Image.fromarray(np.uint8(np.clip(base + lines, 0, 255)))
    appliance_feet(m, 1.36, 0.59, 0.145)
    m.box((0, 0.49, 0), (1.49, 0.70, 0.714), "range enamel", 0.027, 0.012)
    m.box((0, 0.151, -0.002), (1.46, 0.035, 0.69), "gunmetal", 0.016)
    for x in [-0.710, 0.710]:
        for z in [-0.327, 0.327]:
            m.box((x, 0.113, z), (0.085, 0.10, 0.080), "gunmetal", 0.011)
    m.box((0, 0.847, 0), (1.55, 0.050, 0.78), "range metal", 0.038, 0.012)
    # Keep a full-depth well under the bins; the lower plate lines their bottom.
    for x0, x1, z0, z1 in [
        (-0.775, 0.775, -0.39, 0.130),
        (-0.775, -0.002, 0.130, 0.39),
        (-0.002, 0.775, 0.319, 0.39),
        (0.659, 0.775, 0.130, 0.319),
    ]:
        m.box(
            ((x0 + x1) / 2, 0.8795, (z0 + z1) / 2), (x1 - x0, 0.015, z1 - z0), "range metal", 0.007, 0.003
        )
    for xx in [0.216, 0.438]:
        m.box((xx, 0.8795, 0.2245), (0.011, 0.015, 0.189), "range metal", 0.003, 0.001)
    m.box((0, 1.015, 0.355), (1.51, 0.28, 0.045), "range back", 0.017, 0.008)
    for x in (-0.721, 0.721):
        m.box((x, 1.396, 0.349), (0.050, 0.596, 0.053), "range metal", 0.009)
        m.box((x, 1.151, 0.347), (0.070, 0.068, 0.073), "steel", 0.008)
    # Folded hood in side section; the intake occupies the downward/front-facing bevel.
    section = [
        (0.079, 1.678),
        (0.145, 1.732),
        (0.318, 1.75),
        (0.387, 1.694),
        (0.382, 1.609),
        (0.110, 1.598),
    ]
    for i in range(len(section)):
        z, y = section[i]
        zz, yy = section[(i + 1) % len(section)]
        points = [(-0.771, y, z), (0.771, y, z), (0.771, yy, zz), (-0.771, yy, zz)]
        m.face(
            points,
            "rubber" if i == 5 else "range metal",
            [0, (y + yy) / 2 - 1.671, (z + zz) / 2 - 0.245],
        )
    for sign in (-1, 1):
        for i, (z, y) in enumerate(section):
            zz, yy = section[(i + 1) % len(section)]
            m.face(
                [(sign * 0.771, 1.672, 0.246), (sign * 0.771, y, z), (sign * 0.771, yy, zz)],
                "steel",
                [sign, 0, 0],
            )
    for x in np.linspace(-0.726, 0.715, 45):
        m.face(
            [
                (x, 1.601, 0.106),
                (x + 0.010, 1.601, 0.106),
                (x + 0.042, 1.676, 0.077),
                (x + 0.030, 1.676, 0.077),
            ],
            "nickel",
            [0, -0.1, -1],
        )
    for x in [-0.745, 0.745]:
        for z, y in [(0.114, 1.662), (0.345, 1.706)]:
            m.rod((x, y, z), (x, y + 0.004, z), 0.008, "gunmetal", 8)
    # Recessed cast ring, interruptions in the amber burner, deep hollow iron wok.
    x, z = -0.370, -0.040
    m.revolve(
        x,
        z,
        [
            (0.881, 0),
            (0.882, 0.298),
            (0.897, 0.297),
            (0.912, 0.269),
            (0.922, 0.255),
            (0.924, 0.229),
            (0.896, 0.213),
            (0.894, 0),
        ],
        "steel",
        56,
    )
    m.revolve(
        x,
        z,
        [(0.894, 0), (0.9, 0.237), (0.919, 0.231), (0.920, 0.204), (0.904, 0.181), (0.904, 0)],
        "iron",
        48,
    )
    for i in range(16):
        t = tau * i / 16
        a = (x + 0.176 * cos(t), 0.909, z + 0.176 * sin(t))
        b = (x + 0.212 * cos(t), 0.917, z + 0.212 * sin(t))
        m.rod(a, b, 0.014, "amber" if i % 2 == 0 else "orange", 6)
    m.revolve(
        x,
        z,
        [
            (0.924, 0),
            (0.925, 0.063),
            (0.945, 0.117),
            (0.983, 0.169),
            (1.031, 0.205),
            (1.082, 0.231),
            (1.089, 0.229),
            (1.084, 0.222),
            (1.033, 0.196),
            (0.989, 0.159),
            (0.955, 0.111),
            (0.939, 0.055),
            (0.938, 0),
        ],
        "wok",
        64,
    )
    m.rod((x + 0.174, 1.034, z + 0.111), (x + 0.238, 1.077, z + 0.156), 0.020, "gunmetal", 16)
    m.rod((x + 0.232, 1.076, z + 0.151), (x + 0.403, 1.116, z + 0.140), 0.028, "honey", 18, 0.034)
    m.path(
        [
            (x - 0.165, 1.059, z + 0.132),
            (x - 0.196, 1.085, z + 0.169),
            (x - 0.222, 1.068, z + 0.135),
            (x - 0.197, 1.049, z + 0.105),
        ],
        0.009,
        "iron",
    )
    m.box((0.302, 0.904, -0.172), (0.36, 0.035, 0.253), "honey", 0.022, 0.006)
    # Narrow ingredient bins with rims and deep inset bottoms.
    rng = np.random.default_rng(2)
    for i, mat in enumerate(["pea", "cheese", "red"]):
        bx = 0.106 + i * 0.222
        bz = 0.225
        m.loft(
            profiles(bx, bz, [(0.874, 0.175, 0.145, 0.018), (0.890, 0.213, 0.187, 0.022)]), "steel", False
        )
        m.loft(
            profiles(bx, bz, [(0.874, 0.174, 0.143, 0.018), (0.890, 0.197, 0.168, 0.019)])[::-1],
            "steel",
            False,
            False,
        )
        loop = ring(0.206, 0.178, 0.020, 4)
        m.path([(bx + a, 0.891, bz + b) for a, b in [*loop, loop[0]]], 0.0045, "silver", 7)
        for j in range(32):
            dx, dz = rng.uniform(-0.068, 0.067), rng.uniform(-0.050, 0.047)
            m.rod(
                (bx + dx, 0.879, bz + dz),
                (bx + dx + 0.010, 0.890, bz + dz + (0.023 if i == 1 else 0.003)),
                0.0048 if i == 1 else 0.0085,
                mat,
                8,
            )
    arc_rod(
        m,
        [
            (-0.14, 1.072, 0.327),
            (-0.14, 1.145, 0.327),
            (-0.125, 1.156, 0.319),
            (0.056, 1.156, 0.272),
            (0.068, 1.141, 0.266),
            (0.068, 1.109, 0.266),
        ],
        0.013,
        "nickel",
        12,
    )
    m.revolve(
        -0.14,
        0.324,
        [(1.069, 0), (1.069, 0.025), (1.151, 0.023), (1.161, 0.027), (1.169, 0)],
        "steel",
        18,
    )
    for y in [0.339, 0.625]:
        m.box((0.350, y, -0.358), (0.675, 0.260, 0.023), "range face", 0.012)
        m.box((0.354, y + 0.049, -0.374), (0.154, 0.046, 0.010), "nickel", 0.006)
        m.box((0.354, y + 0.048, -0.381), (0.126, 0.025, 0.005), "iron", 0.004)
    m.box((-0.352, 0.465, -0.360), (0.663, 0.490, 0.023), "range face", 0.013)
    for i in range(6):
        m.box((-0.366, 0.306 + i * 0.053, -0.376), (0.433, 0.021, 0.008), "rubber", 0.004, 0.002)
    axial(m, -0.232, 0.782, -0.360, [(0, 0), (0.010, 0.052), (0.030, 0.050), (0.030, 0)], "rust", 24)
    axial(m, -0.232, 0.782, -0.386, [(0, 0.039), (0.025, 0.035), (0.026, 0)], "gunmetal", 24)
    m.box((-0.232, 0.796, -0.414), (0.006, 0.020, 0.005), "rust", 0.002)
    m.box((0.013, 0.472, 0.361), (0.874, 0.482, 0.018), "range face", 0.018)
    for xx in [-0.395, 0.425]:
        for yy in [0.263, 0.680]:
            m.rod((xx, yy, 0.37), (xx, yy, 0.375), 0.009, "brass", 8)
    for xx in [-0.748, 0.748]:
        for i in range(4):
            m.box((xx, 0.515 + i * 0.049, 0.011), (0.008, 0.021, 0.26), "iron", 0.004)


def refrigerator(m, double):
    m.smoothness = {"silver": 0.38, "enamel": 0.34, "steel": 0.4, "nickel": 0.57, "rubber": 0.13}
    w, h, d = (0.75, 1.73, 0.70) if double else (0.55, 0.90, 0.60)
    alloy = "silver" if double else "enamel"
    appliance_feet(m, w - 0.108, d - 0.125, 0.066)
    m.box((0, (h + 0.058) / 2, 0.017), (w, h - 0.058, d - 0.044), alloy, 0.027, 0.019)
    doors = [(0.093, h * 0.56 - 0.015), (h * 0.56 + 0.014, h - 0.025)] if double else [(0.083, h - 0.037)]
    for lower, upper in doors:
        cy = (lower + upper) / 2
        hh = upper - lower
        m.box((0, cy, -d / 2 + 0.024), (w - 0.020, hh + 0.013, 0.045), "gunmetal", 0.020)
        m.box((0, cy, -d / 2 + 0.006), (w - 0.012, hh, 0.044), alloy, 0.023, 0.009)
        x = -w * 0.36
        a = upper - 0.12
        b = max(lower + 0.065, a - (0.246 if double else 0.195))
        for y in [a, b]:
            m.rod((x, y, -d / 2 - 0.010), (x, y, -d / 2 - 0.049), 0.017, "gunmetal", 12)
        arc_rod(
            m,
            [
                (x, b, -d / 2 - 0.038),
                (x, b + 0.012, -d / 2 - 0.059),
                (x, a - 0.012, -d / 2 - 0.059),
                (x, a, -d / 2 - 0.038),
            ],
            0.014,
            "nickel",
            14,
        )
    for i in range(3):
        if double:
            m.box(
                (w * 0.356, h - 0.135 - i * 0.035, -d / 2 - 0.018),
                (0.095, 0.012, 0.005),
                "gunmetal",
                0.003,
            )
        else:
            m.box(
                (-w / 2 - 0.002, h - 0.119 - i * 0.026, 0.036), (0.006, 0.012, 0.201), "gunmetal", 0.003
            )
    # The back is a screwed-on service cover with a condenser; neither is a second door.
    m.box((0, 0.16, d / 2 - 0.001), (w * 0.79, 0.17, 0.017), "olive", 0.010)
    for x in [-w * 0.32, w * 0.32]:
        for y in [0.10, 0.22]:
            m.rod((x, y, d / 2 + 0.006), (x, y, d / 2 + 0.011), 0.005, "iron", 8)
    length = w * 0.65
    pts = []
    for j in range(9 if double else 6):
        y = 0.298 + j * (h - 0.43) / (8 if double else 5)
        left, right = (-length / 2, length / 2) if j % 2 == 0 else (length / 2, -length / 2)
        pts.extend([(left, y, d / 2 + 0.003), (right, y, d / 2 + 0.003)])
    m.path(pts, 0.008, "gunmetal", 8)
    for x in np.linspace(-length * 0.41, length * 0.41, 7):
        m.rod((x, pts[0][1], d / 2 + 0.01), (x, pts[-1][1], d / 2 + 0.01), 0.0025, "iron", 6)


def leaf_blade(m, base, tip, width, mat, arch=0.045, tilt=(1, 0, 0)):
    base, tip = A(base), A(tip)
    axis = tip - base
    side = A(tilt, dtype=float)
    side -= axis * (side @ axis) / (axis @ axis)
    side /= max(0.001, np.linalg.norm(side))

    def point(t, s):
        mid = base + t * axis + np.array([0, arch * sin(pi * t), 0])
        return mid + width * sin(pi * t) ** 0.75 * s * side + [0, -0.15 * width * abs(s) * sin(pi * t), 0]

    for reverse in [False, True]:
        first = len(m.vertices)
        for j in range(7):
            a, b = j / 7, (j + 1) / 7
            for u, v in [(-1, 0), (0, 1)]:
                strip = [point(a, u), point(b, u), point(b, v), point(a, v)]
                triangles = [(0, 1, 2)] if j == 0 else [(0, 2, 3)] if j == 6 else [(0, 1, 2), (0, 2, 3)]
                for tri in triangles:
                    m.face([strip[i] for i in (tri[::-1] if reverse else tri)], mat)
        m.soften(first, 65)


def lily(m):
    rng = np.random.default_rng(64)
    m.decals["paper"] = Image.blend(mesh.swatch("paper"), Image.new("RGB", (128, 128), "#dbb67c"), 0.46)
    # Overlapping folds have individual edges and an open top around the stems.
    for i in range(9):
        angle = tau * i / 9

        def fold(t, s):
            a = angle + s * (0.49 + 0.10 * t) + 0.09 * t
            rad = 0.050 + 0.244 * t**1.45 + 0.021 * cos(2.6 * s) * t
            return (
                rad * cos(a),
                0.176 + 0.49 * t + (0.060 * cos(2.9 * s) + 0.018 * cos(i * 4)) * t * t,
                rad * sin(a),
            )

        for j in range(4):
            for k in range(5):
                t = j / 4
                u = (j + 1) / 4
                s = -1 + 2 * k / 5
                v = s + 0.4
                m.skin(
                    [fold(t, s), fold(u, s), fold(u, v), fold(t, v)],
                    "paper" if i % 3 else "honey",
                    [cos(angle), 0.1, sin(angle)],
                )
        m.skin(
            [
                fold(0, -1),
                fold(0, 1),
                (0.077 * cos(angle + 0.65), 0.019, 0.077 * sin(angle + 0.65)),
                (0.093 * cos(angle - 0.6), 0.004, 0.093 * sin(angle - 0.6)),
            ],
            "paper",
            [cos(angle), -0.1, sin(angle)],
        )
    for i in range(3):
        m.revolve(0, 0, [(0.16 + i * 0.012, 0.059), (0.166 + i * 0.012, 0.060)], "oak", 24)
    for side in [-1, 1]:
        pts = [
            (
                side * 0.056 * sin(tau * j / 18),
                0.18 + 0.030 * (1 - cos(tau * j / 18)),
                -0.060 - 0.008 * sin(tau * j / 18),
            )
            for j in range(19)
        ]
        m.path(pts, 0.007, "honey", 6)
        m.path(
            [(0, 0.18, -0.058), (side * 0.026, 0.113, -0.071), (side * 0.045, 0.076, -0.079)],
            0.006,
            "honey",
            6,
        )
    centers = [(-0.102, 0.681, -0.104), (0.105, 0.765, 0.006)]
    for j, (cx, cy, cz) in enumerate(centers):
        base = A([cx, cy, cz])
        d = A([-0.28 if j == 0 else 0.15, 0.85, -0.57])
        d /= np.linalg.norm(d)
        a = np.cross(d, [0, 0, 1])
        a /= np.linalg.norm(a)
        b = np.cross(d, a)
        m.rod((0, 0.3, 0), base, 0.009, "forest", 8)
        for k in range(6):
            radial = a * cos(tau * k / 6) + b * sin(tau * k / 6)
            orth = np.cross(d, radial)

            def petal(t, s):
                return (
                    base
                    + d * (0.136 * sin(2.92 * t) + 0.020 * t)
                    + radial * (0.170 * t**1.52)
                    + orth * (s * 0.064 * sin(pi * t) ** 0.73)
                    + d * (abs(s) * 0.016 * sin(pi * t))
                )

            for reverse in [False, True]:
                first = len(m.vertices)
                for u in range(12):
                    for v in range(4):
                        t0, t1 = u / 12, (u + 1) / 12
                        s0, s1 = v / 2 - 1, (v + 1) / 2 - 1
                        square = [(t0, s0), (t1, s0), (t1, s1), (t0, s1)]
                        for tri in [(0, 1, 2), (0, 2, 3)]:
                            tri = tri[::-1] if reverse else tri
                            coords = [square[i] for i in tri]
                            m.face(
                                [petal(t, x) for t, x in coords],
                                "ivorypetal" if k % 2 else "flower",
                                uv=[((x + 1) / 2, t) for t, x in coords],
                            )
                m.soften(first, 84)
            s0 = base + 0.025 * d
            s1 = base + 0.102 * d + 0.022 * radial
            m.rod(s0, s1, 0.0025, "vein", 6)
            m.blob(s1, (0.009, 0.005, 0.005), "amber", 7, 4)
    for j in range(17):
        t = j * 2.39996
        tip = (0.243 * cos(t), 0.720 + 0.158 * rng.random(), 0.219 * sin(t))
        leaf_blade(
            m,
            (0.036 * cos(t), 0.417, 0.035 * sin(t)),
            tip,
            0.034 + rng.random() * 0.014,
            "leaf" if j % 3 else "forest",
            0.029,
            (-sin(t), 0.22, cos(t)),
        )
    m.rod((-0.011, 0.41, 0.010), (-0.036, 0.832, 0.091), 0.010, "leaf", 9)
    m.blob((-0.036, 0.856, 0.091), (0.039, 0.080, 0.033), "ivorypetal", 18, 10)
    for x, y, z in [(-0.14, 0.832, 0.086), (0.18, 0.72, -0.115)]:
        m.rod((0, 0.414, 0), (x, y, z), 0.008, "leaf", 8)
        m.blob((x, y, z), (0.034, 0.076, 0.031), "stalk", 12, 8)


def bream(m):
    m.decals["bream scales"] = m.concept
    # Coordinates follow the bream plate (312 square), including its high shoulder behind the head.
    sections = [
        (44, 166, 172, 0.004),
        (49, 158, 178, 0.035),
        (60, 149, 186, 0.060),
        (76, 135, 194, 0.076),
        (96, 116, 199, 0.086),
        (118, 105, 204, 0.096),
        (141, 101, 205, 0.102),
        (164, 101, 201, 0.098),
        (189, 111, 192, 0.084),
        (213, 123, 175, 0.058),
        (232, 132, 160, 0.032),
        (240, 132, 155, 0.015),
    ]
    mat = "bream scales"

    def pt(x, y, z):
        return A([(x - 158) / 246, (205 - y) / 246, z])

    def uv(x, y):
        return (x / 312, 1 - y / 312)

    start = len(m.vertices)
    for l, r in zip(sections, sections[1:]):
        for i in range(24):
            pts = []
            tex = []
            for (x, top, bot, rad), j in [(l, i), (r, i), (r, i + 1), (l, i + 1)]:
                a = j * tau / 24
                y = (bot + top) / 2 + (bot - top) * cos(a) / 2
                pts.append(pt(x, y, rad * sin(a)))
                tex.append(uv(x, y))
            a = (i + 0.5) * tau / 24
            m.face(pts, mat, [0, -cos(a), sin(a)], tex)
    m.soften(start, 66)
    for x, top, bot, rad in [sections[0], sections[-1]]:
        for j in range(24):
            t = j * tau / 24
            u = (j + 1) * tau / 24
            y = (bot + top) / 2
            dy = (bot - top) / 2
            m.face(
                [pt(x, y, 0), pt(x, y + dy * cos(t), rad * sin(t)), pt(x, y + dy * cos(u), rad * sin(u))],
                mat,
                [-1 if x < 100 else 1, 0, 0],
                [uv(x, y), uv(x, y + dy * cos(t)), uv(x, y + dy * cos(u))],
            )

    def fin(outline, depth=0):
        mid = A(outline).mean(axis=0)
        for s in [-1, 1]:
            for a, b in zip(outline, outline[1:] + outline[:1]):
                m.face(
                    [pt(*mid, depth + s * 0.009), pt(*a, depth), pt(*b, depth)],
                    mat,
                    [0, 0, s],
                    [uv(*mid), uv(*a), uv(*b)],
                )

    fin([(135, 102), (153, 84), (170, 71), (182, 67), (187, 83), (201, 108), (192, 110)])
    fin(
        [
            (231, 136),
            (246, 121),
            (263, 106),
            (281, 99),
            (276, 119),
            (262, 146),
            (277, 176),
            (280, 189),
            (265, 185),
            (246, 169),
            (231, 157),
        ]
    )
    fin([(171, 198), (200, 179), (222, 163), (207, 201), (205, 214), (192, 213)])
    fin([(120, 202), (143, 199), (155, 225), (142, 224)])
    for side in [-1, 1]:
        fin([(102, 183), (121, 183), (139, 188), (127, 197), (107, 195)], side * 0.078)
    a = pi * 0.19
    transform(m, 0, [[1, 0, 0], [0, cos(a), -sin(a)], [0, sin(a), cos(a)]])


def tray(m, center, width, depth, height, outer, inner, flared=0.04):
    x, y, z = center
    layers = profiles(
        x,
        z,
        [
            (y, width - 2 * flared, depth - 2 * flared, 0.036),
            (y + height * 0.12, width - 1.8 * flared, depth - 1.8 * flared, 0.039),
            (y + height, width, depth, 0.047),
        ],
    )
    m.loft(layers, outer, False)
    inner_layers = profiles(
        x,
        z,
        [
            (y + 0.015, width - 2 * flared - 0.014, depth - 2 * flared - 0.014, 0.027),
            (y + height, width - 0.019, depth - 0.019, 0.038),
        ],
    )
    m.loft(inner_layers[::-1], inner, False, False)
    for j in range(len(layers[-1])):
        k = (j + 1) % len(layers[-1])
        m.face([layers[-1][j], layers[-1][k], inner_layers[-1][k], inner_layers[-1][j]], inner, [0, 1, 0])
    m.box(
        (x, y + 0.020, z), (width - 2 * flared - 0.021, 0.016, depth - 2 * flared - 0.021), inner, 0.031
    )


def fried_chicken(m):
    tray(m, (0, 0, 0), 0.72, 0.55, 0.325, "waxpaper", "paper", 0.060)
    loops = profiles(0, 0, [(0.093, 0.640, 0.470, 0.039), (0.151, 0.662, 0.492, 0.040)])
    m.loft(loops, "red", False, False)
    for z, h in [(0.274, 0.14), (-0.274, 0.040)]:
        s = 1 if z > 0 else -1
        m.skin(
            [
                (-0.309, 0.323, z),
                (0.308, 0.323, z),
                (0.260, 0.325 + h, z + s * 0.022),
                (-0.248, 0.325 + h, z + s * 0.019),
            ],
            "paper" if s == 1 else "waxpaper",
            [0, 0.12, s],
        )
    sample = m.artwork([(152, 143), (143, 169), (180, 169), (192, 141)])
    # Keep the concept's golden facets at scale across each whole drumstick.
    m.decals["breading"] = Image.fromarray(np.tile(np.asarray(sample), (2, 3, 1))).resize(
        (256, 256), Image.Resampling.LANCZOS
    )

    def drumstick(foot, tip, width):
        first = len(m.vertices)
        foot, tip = A(foot), A(tip)
        axis = tip - foot
        side = np.cross(axis, [0, 0, 1])
        side /= np.linalg.norm(side)
        lateral = np.cross(axis / np.linalg.norm(axis), side)

        def point(t, a):
            radius = np.interp(
                t,
                [0, 0.07, 0.23, 0.39, 0.55, 0.70, 0.83, 0.90, 0.97, 1],
                [0.06, 0.65, 0.98, 1, 0.82, 0.53, 0.42, 0.53, 0.34, 0.08],
            )
            ridge = (
                1
                + 0.055 * sin(9 * a + 14 * t)
                + 0.050 * cos(14 * a - 36 * t)
                + 0.035 * sin(5 * a + 57 * t)
            )
            offset = (side * cos(a) * width + lateral * sin(a) * width * 0.87) * radius * ridge
            return foot + t * axis + offset

        for j in range(22):
            for i in range(32):
                t, u = j / 22, (j + 1) / 22
                a, b = i * tau / 32, (i + 1) * tau / 32
                pts = [point(t, a), point(u, a), point(u, b), point(t, b)]
                normal = side * cos((a + b) / 2) + lateral * sin((a + b) / 2)
                m.face(
                    pts,
                    "breading",
                    normal,
                    [(i / 32, t), (i / 32, u), ((i + 1) / 32, u), ((i + 1) / 32, t)],
                )
        for t in [0, 1]:
            for i in range(32):
                m.face(
                    [foot + t * axis, point(t, i * tau / 32), point(t, (i + 1) * tau / 32)],
                    "breading",
                    axis * (2 * t - 1),
                )

        m.soften(first, 82)

    drumstick((-0.19, 0.236, -0.118), (-0.032, 0.368, 0.151), 0.112)
    drumstick((0.013, 0.218, -0.143), (0.151, 0.463, 0.134), 0.138)
    m.blob((0.223, 0.239, 0.083), (0.075, 0.064, 0.071), "breading", 14, 8)


def rice(m):
    tray(m, (0, 0, 0), 0.91, 0.73, 0.174, "rust", "wheat", 0.049)
    m.box((0.141, 0.105, 0), (0.021, 0.136, 0.661), "wheat", 0.009)
    m.box((0.287, 0.103, -0.028), (0.281, 0.127, 0.020), "wheat", 0.009)
    rng = np.random.default_rng(96)
    m.box((-0.126, 0.113, 0), (0.502, 0.079, 0.645), "white", 0.036, 0.021)
    # Only the crown of each rice grain is exposed above the bed of rice.
    # A six-sided dome gives the shelf the same silhouette without rendering buried geometry.
    for col in range(15):
        for row in range(19):
            x = -0.370 + col * 0.032 + rng.uniform(-0.009, 0.009)
            z = -0.296 + row * 0.032 + rng.uniform(-0.009, 0.009)
            y = 0.153 + rng.uniform(-0.002, 0.006)
            if -0.213 < x < -0.091 and abs(z) < 0.197:
                continue
            mat = "white" if (row + col) % 4 else "cream"
            angle = rng.uniform(0, pi)
            for j in range(6):
                a = angle + tau * j / 6
                b = angle + tau * (j + 1) / 6

                def crown(t, fraction, height):
                    return (x + 0.022 * fraction * cos(t), y + height, z + 0.020 * fraction * sin(t))

                m.face(
                    [
                        crown(a, 1, -0.004),
                        crown(b, 1, -0.004),
                        crown(b, 0.72, 0.009),
                        crown(a, 0.72, 0.009),
                    ],
                    mat,
                    [cos(a + 0.52), 0.65, sin(a + 0.52)],
                )
                m.face([crown(a, 0.72, 0.009), crown(b, 0.72, 0.009), (x, y + 0.014, z)], mat, [0, 1, 0])

    # Register the food against the four corners of the meal plate. Each cut is a closed
    # sculpted volume, with its own arched crown, cut face, sides and lower edge.
    m.decals["meal painting"] = m.concept
    inv = np.linalg.inv([[189, -123], [-89, -118]])

    def surface(outline, base, peak, side, texture_scale=0):
        outline = np.array(outline, float)
        centre = outline.mean(axis=0)

        def point(px, py, h):
            x, z = inv @ np.array([px - 149, py - 140 + 195 * (h - 0.174)])
            return np.array([x, h, z])

        def vertex(k, t):
            px, py = centre + (outline[k] - centre) * t
            ripple = texture_scale * sin(px * 1.2 + py * 0.3) * cos(py * 0.8)
            h = base + (peak - base) * (1 - t**2) ** 0.68 + ripple * (1 - t) * t
            return point(px, py, h), (px / 312, 1 - py / 312)

        first = len(m.vertices)
        for j in range(8):
            t = j / 8
            u = (j + 1) / 8
            for k in range(len(outline)):
                l = (k + 1) % len(outline)
                coords = [(k, t), (k, u), (l, u)] if j == 0 else [(k, t), (k, u), (l, u), (l, t)]
                pts, uv = zip(*(vertex(i, r) for i, r in coords))
                m.face(pts, "meal painting", [0, 1, 0], uv)
        m.soften(first, 68)
        middle = point(*centre, base)
        for k in range(len(outline)):
            l = (k + 1) % len(outline)
            v, uv = vertex(k, 1)
            w, uw = vertex(l, 1)
            low = v.copy()
            low[1] = base - 0.018
            bottom = w.copy()
            bottom[1] = low[1]
            normal = (v + w) / 2 - middle
            normal[1] = 0
            m.face([v, w, bottom, low], side, normal)
            m.face([middle - [0, 0.018, 0], low, bottom], side, [0, -1, 0])

    surface(
        [
            (64, 161),
            (63, 151),
            (71, 139),
            (84, 128),
            (96, 120),
            (121, 113),
            (132, 115),
            (140, 119),
            (144, 126),
            (141, 132),
            (128, 136),
            (114, 142),
            (98, 154),
            (81, 161),
            (69, 165),
        ],
        0.169,
        0.228,
        "chickencut",
    )
    surface(
        [
            (77, 177),
            (78, 167),
            (85, 156),
            (96, 146),
            (108, 138),
            (126, 131),
            (141, 130),
            (154, 133),
            (160, 140),
            (160, 147),
            (154, 153),
            (140, 157),
            (124, 164),
            (110, 176),
            (96, 185),
            (85, 185),
        ],
        0.170,
        0.240,
        "chickencut",
    )
    surface(
        [
            (100, 193),
            (101, 181),
            (109, 171),
            (119, 162),
            (136, 155),
            (150, 152),
            (161, 153),
            (172, 158),
            (174, 165),
            (168, 172),
            (155, 178),
            (145, 181),
            (138, 190),
            (122, 196),
            (109, 199),
            (103, 197),
        ],
        0.171,
        0.236,
        "chickencut",
    )
    surface(
        [
            (141, 96),
            (151, 85),
            (164, 79),
            (178, 74),
            (187, 75),
            (197, 81),
            (209, 91),
            (218, 103),
            (217, 109),
            (202, 116),
            (181, 124),
            (172, 126),
            (157, 117),
            (148, 109),
        ],
        0.113,
        0.165,
        "cabbage",
        0.026,
    )
    surface(
        [
            (188, 137),
            (200, 129),
            (213, 124),
            (225, 121),
            (236, 121),
            (249, 126),
            (257, 133),
            (265, 141),
            (262, 147),
            (246, 155),
            (226, 164),
            (212, 165),
            (199, 155),
        ],
        0.114,
        0.165,
        "cheese",
        0.025,
    )


def repairer(m):
    m.smoothness = {
        "shell": 0.28,
        "brass": 0.46,
        "nickel": 0.55,
        "smokelens": 0.76,
        "botsuit": 0.14,
        "oak": 0.23,
    }

    def upright(x, z, height, material, r=0.030):
        m.box((x, height / 2, z), (2 * r, height, 2 * r), material, 0.006)

    for name, colour in [("botsuit", "#90916b"), ("shell", "#d7bf93")]:
        m.decals[name] = Image.blend(mesh.swatch(name), Image.new("RGB", (128, 128), colour), 0.54)
    # A separate workbench, a stool and a tool tote; leave the gaps between every foot open.
    for x in (0.063, 0.355):
        for z in (-0.196, 0.039):
            upright(x, z, 0.312, "walnut")
        m.box((x, 0.103, -0.078), (0.042, 0.038, 0.226), "oak", 0.006)
    m.box((0.211, 0.325, -0.079), (0.39, 0.055, 0.307), "oak", 0.012)
    m.box((0.211, 0.289, -0.191), (0.306, 0.067, 0.037), "walnut", 0.005)
    for x in (-0.313, -0.166):
        for z in (0.090, 0.235):
            m.rod((x, 0.01, z), (x, 0.294, z), 0.024, "walnut", 8)
    m.box((-0.242, 0.296, 0.163), (0.228, 0.04, 0.233), "oak", 0.022)
    for x in [-0.258, -0.116]:
        m.box((x, 0.042, 0.026), (0.102, 0.077, 0.148), "leather", 0.026, 0.013)
        m.rod((x, 0.069, 0.044), (x, 0.242, 0.052), 0.042, "botsuit", 12, 0.043)
    m.box((-0.184, 0.329, 0.068), (0.241, 0.256, 0.171), "botsuit", 0.023)
    m.box((-0.184, 0.396, -0.020), (0.213, 0.133, 0.018), "moss", 0.012)
    for x in [-0.246, -0.121]:
        m.box((x, 0.48, -0.023), (0.031, 0.120, 0.014), "leather", 0.005)
    m.blob((-0.179, 0.457, 0.077), (0.143, 0.132, 0.112), "shell", 16, 8)
    m.rod((-0.181, 0.521, 0.072), (-0.181, 0.569, 0.072), 0.049, "bronze", 14)
    m.box((-0.182, 0.696, 0.069), (0.321, 0.271, 0.239), "shell", 0.054, 0.023)
    m.box((-0.182, 0.686, -0.054), (0.257, 0.180, 0.019), "bronze", 0.033, 0.012)
    m.box((-0.178, 0.657, -0.067), (0.172, 0.073, 0.015), "rubber", 0.016)
    for x in [-0.230, -0.133]:
        m.box((x, 0.659, -0.076), (0.020, 0.036, 0.007), "amber", 0.004)
    for x in [-0.268, -0.099]:
        axial(
            m,
            x,
            0.771,
            -0.055,
            [(0, 0.052), (0.035, 0.061), (0.059, 0.060), (0.062, 0.048), (0.052, 0)],
            "brass",
            20,
        )
        axial(
            m, x, 0.771, -0.108, [(0, 0.046), (0.010, 0.040), (0.018, 0.022), (0.019, 0)], "smokelens", 20
        )
    for x in [-0.268, -0.099]:
        axial(
            m,
            x,
            0.771,
            -0.112,
            [(0, 0.048), (0.007, 0.047), (0.008, 0.040), (0.002, 0.038)],
            "nickel",
            24,
        )
        m.blob((x - 0.012, 0.785, -0.124), (0.013, 0.009, 0.003), "lenslight", 10, 6)
    m.box((-0.181, 0.330, -0.026), (0.107, 0.077, 0.010), "botsuit", 0.010)
    for xx in [-0.246, -0.121]:
        axial(m, xx, 0.433, -0.025, [(0, 0.009), (0.004, 0.009), (0.005, 0)], "brass", 10)
    for sign in [-1, 1]:
        x = -0.182 + 0.160 * sign
        m.rod((x, 0.686, 0.062), (x + 0.024 * sign, 0.686, 0.062), 0.056, "patina", 20)
    for a, b, c in [
        ((-0.297, 0.457, 0.032), (-0.324, 0.384, -0.019), (-0.118, 0.413, -0.078)),
        ((-0.061, 0.464, 0.030), (-0.044, 0.402, -0.041), (0.071, 0.414, -0.064)),
    ]:
        m.rod(a, b, 0.055, "cream", 12, 0.044)
        m.blob(b, (0.045, 0.046, 0.042), "bronze", 12, 6)
        m.rod(b, c, 0.040, "patina", 10, 0.031)
        m.blob(c, (0.039, 0.033, 0.037), "gunmetal", 10, 6)
    m.rod((-0.133, 0.415, -0.080), (0.103, 0.367, -0.109), 0.009, "honey", 8)
    m.rod((0.047, 0.380, -0.100), (0.131, 0.361, -0.111), 0.004, "steel", 7)
    m.box((0.252, 0.390, 0.01), (0.152, 0.070, 0.081), "walnut", 0.016)
    m.box((0.251, 0.470, 0.011), (0.128, 0.167, 0.062), "oak", 0.024)
    axial(m, 0.25, 0.480, -0.026, [(0, 0.073), (0.017, 0.072), (0.022, 0.062), (0.020, 0)], "bronze", 28)
    axial(m, 0.25, 0.480, -0.046, [(0, 0.061), (0.003, 0.061), (0.004, 0)], "cream", 32)
    for j in range(12):
        a = tau * j / 12
        xx = 0.25 + 0.052 * cos(a)
        yy = 0.48 + 0.052 * sin(a)
        m.rod(
            (xx, yy, -0.052), (0.25 + 0.045 * cos(a), 0.48 + 0.045 * sin(a), -0.052), 0.002, "walnut", 5
        )
    m.path([(0.222, 0.506, -0.055), (0.25, 0.480, -0.055), (0.281, 0.494, -0.055)], 0.003, "iron", 6)
    for x, z, r in [(0.129, -0.118, 0.048), (0.211, -0.147, 0.034), (0.309, -0.103, 0.019)]:
        m.revolve(
            x,
            z,
            [(0.354, r * 0.43), (0.356, r), (0.365, r), (0.365, r * 0.43), (0.354, r * 0.43)],
            "brass",
            20,
        )
        for j in range(8):
            a = tau * j / 8
            m.blob((x + r * cos(a), 0.359, z + r * sin(a)), (0.008, 0.005, 0.008), "brass", 6, 4)
    bx = -0.361
    bz = -0.211
    tray(m, (bx, 0, bz), 0.155, 0.12, 0.094, "patina", "olive", 0.005)
    for i in range(3):
        a = (bx - 0.048 + 0.040 * i, 0.053, bz)
        b = (a[0] - 0.032 + i * 0.012, 0.170 - i * 0.018, bz + 0.012)
        m.rod(a, b, 0.009, "oak" if i != 1 else "nickel", 8)
    m.box((-0.179, 0.704, 0.194), (0.243, 0.173, 0.010), "cream", 0.025)
    for x in [-0.266, -0.089]:
        for y in [0.647, 0.758]:
            m.rod((x, y, 0.196), (x, y, 0.203), 0.005, "brass", 8)


def wand(m):
    start = A([-0.346, 0.019, -0.061])
    end = A([0.266, 0.690, 0.043])
    axis = end - start
    for t, u, r, rr, mat in [
        (0, 0.215, 0.027, 0.025, "ballgreen"),
        (0.213, 0.975, 0.016, 0.013, "honey"),
        (0.948, 1, 0.022, 0.023, "oak"),
    ]:
        m.rod(start + t * axis, start + u * axis, r, mat, 14, rr)
    for t in [0.016, 0.194, 0.945, 0.967]:
        m.rod(
            start + t * axis,
            start + (t + 0.010) * axis,
            0.027 if t < 0.3 else 0.022,
            "moss" if t < 0.3 else "brass",
            12,
        )
    pts = [
        end + [0, -0.005, 0],
        (0.274, 0.645, 0.046),
        (0.276, 0.592, 0.039),
        (0.267, 0.529, 0.035),
        (0.263, 0.466, 0.033),
        (0.260, 0.417, 0.034),
    ]
    m.path(pts, 0.005, "seam", 8)
    m.blob(pts[-1], (0.023, 0.028, 0.022), "amber", 14, 7)
    rng = np.random.default_rng(142)
    for j, (dx, dy, dz, mat) in enumerate(
        [
            (-0.112, -0.245, -0.036, "drape"),
            (0.019, -0.277, -0.040, "ivorypetal"),
            (0.105, -0.224, 0.024, "moss"),
        ]
    ):
        base = A(pts[-1]) - [0, 0.017, 0]
        v = A([dx, dy, dz])
        side = A([1, 0.18, -0.21])
        side -= v * (side @ v) / (v @ v)
        side /= np.linalg.norm(side)

        def shaft(t):
            return (
                base
                + t * v
                + A([0.018 * sin(pi * t) * (j - 1), 0.005 * sin(pi * t), -0.025 * sin(pi * t)])
            )

        m.path([shaft(t) for t in np.linspace(0, 1, 12)], 0.0028, "wheat", 6)
        for i in range(19):
            t = i / 20
            width = 0.034 * sin(pi * (t + 0.043)) ** 0.68
            for s in [-1, 1]:
                u = min(1, t + 0.135)
                off = s * side * width * (0.86 + 0.14 * rng.random())
                m.skin(
                    [
                        shaft(t),
                        shaft(u) + off,
                        shaft(min(1, u + 0.040)) + off * 0.88,
                        shaft(min(1, t + 0.064)),
                    ],
                    mat,
                    [0, 0, -1],
                )


def brush(m):
    # XZ outline of a paddle handle, widening toward its end.
    outline = [
        (-0.061, 0.059),
        (-0.064, -0.011),
        (-0.056, -0.080),
        (-0.061, -0.151),
        (-0.077, -0.254),
        (-0.078, -0.323),
        (-0.059, -0.372),
        (-0.025, -0.393),
        (0.014, -0.395),
        (0.054, -0.377),
        (0.077, -0.338),
        (0.078, -0.283),
        (0.061, -0.162),
        (0.057, -0.082),
        (0.068, 0.007),
        (0.067, 0.059),
    ]
    # The lanyard bore goes all the way through both faces.
    hole = A([0.0, -0.321])
    start = 0.010
    top = 0.064
    for i, p in enumerate(outline):
        q = outline[(i + 1) % len(outline)]

        def inner(p):
            v = A(p) - hole
            return hole + 0.023 * v / np.linalg.norm(v)

        a, b = inner(p), inner(q)
        for h, sign in [(start, -1), (top, 1)]:
            m.face(
                [(p[0], h, p[1]), (q[0], h, q[1]), (b[0], h, b[1]), (a[0], h, a[1])],
                "honey",
                [0, sign, 0],
            )
        m.face(
            [(p[0], start, p[1]), (q[0], start, q[1]), (q[0], top, q[1]), (p[0], top, p[1])],
            "oak",
            [p[0], 0, p[1] - hole[1]],
        )
        m.face(
            [(a[0], start, a[1]), (b[0], start, b[1]), (b[0], top, b[1]), (a[0], top, a[1])],
            "walnut",
            [hole[0] - a[0], 0, hole[1] - a[1]],
        )
    m.blob((0, 0.062, -0.178), (0.043, 0.007, 0.090), "moss", 16, 7)
    m.box((0, 0.068, 0.170), (0.364, 0.080, 0.293), "olive", 0.060, 0.020)
    m.box((0, 0.108, 0.170), (0.343, 0.031, 0.272), "wheat", 0.047, 0.013)
    for j in range(7):
        for i in range(9):
            x = (i - 4) * 0.032
            z = 0.17 + (j - 3) * 0.034
            if (i in [0, 8]) and j in [0, 6]:
                continue
            h = 0.204 + 0.006 * cos(i + j)
            m.rod((x, 0.120, z), (x - 0.003, h, z + 0.003), 0.0035, "nickel", 7, 0.0029)
            m.blob((x - 0.003, h, z + 0.003), (0.0053, 0.0053, 0.0053), "brass", 7, 4)
    m.box((0, 0.024, 0.172), (0.273, 0.011, 0.179), "moss", 0.048, 0.004)

    ang = 1.48
    transform(m, 0, [[cos(ang), 0, sin(ang)], [0, 1, 0], [-sin(ang), 0, cos(ang)]])


def jazz(m):
    m.smoothness = {"vinyl grooves": 0.55, "record": 0.5, "jazz jacket": 0.19, "jazz liner": 0.12}
    m.art("jazz jacket", [(76, 114), (99, 258), (220, 223), (199, 77)])
    # A different unillustrated liner and typeset track list on the back cover.
    back = Image.new("RGB", (256, 256), "#b6a179")
    d = ImageDraw.Draw(back)
    d.rectangle((9, 10, 246, 246), outline="#615947", width=2)
    d.text((23, 22), "EVENING SESSIONS", fill="#4d493b")
    for side, x in [("A", 23), ("B", 140)]:
        d.text((x, 89), side, fill="#65583e")
        for i, title in enumerate(["After Hours", "Side Street", "Slow Walk", "Night Train"]):
            d.text((x, 110 + i * 19), str(i + 1) + "  " + title, fill="#544e40")
    m.decals["jazz liner"] = back
    cx = -0.102
    cy = 0.363
    w = 0.714
    h = 0.717
    m.box((cx, cy, -0.013), (w, h, 0.015), "paper", 0.006, 0.003)
    m.box((cx, cy, 0.016), (w, h, 0.015), "oak", 0.006, 0.003)
    face_print(m, cx, cy, -0.022, w - 0.003, h - 0.003, "jazz jacket")
    face_print(m, cx, cy, 0.025, w - 0.003, h - 0.003, "jazz liner", True)
    for y in [0.010, 0.715]:
        m.box((cx, y, 0), (w, 0.008, 0.032), "wheat", 0.003, 0.001)
    x = 0.265
    y = 0.358
    z = 0.008
    axial(
        m, x, y, z, [(0, 0.010), (0, 0.340), (0.011, 0.342), (0.015, 0.337), (0.015, 0.010)], "record", 80
    )
    for face in [-0.009, 0.009]:
        m.rod((x, y, face - 0.002), (x, y, face), 0.088, "rust", 36)
        m.rod((x, y, face - 0.003), (x, y, face + 0.001), 0.009, "rubber", 14)
    # Printed microgrooves on the actual disc on both sides.
    disc = Image.new("RGB", (256, 256))
    pix = disc.load()
    for j in range(256):
        for i in range(256):
            dx = (i - 127.5) / 127.5
            dy = (j - 127.5) / 127.5
            r = (dx * dx + dy * dy) ** 0.5
            a = np.arctan2(dy, dx)
            light = 6 + 10 * cos(a - 0.5) ** 10 + 2 * cos(r * 385)
            if r < 0.245:
                base = (149, 80, 54)
                light *= 0.5
            elif r < 0.28:
                base = (42, 38, 32)
            else:
                base = (39, 37, 32)
            pix[i, j] = tuple(int(v + light) for v in base)
    m.decals["vinyl grooves"] = disc
    for zz, normal in [(z - 0.0155, -1), (z + 0.0005, 1)]:
        for j in range(80):
            a = tau * j / 80
            b = tau * (j + 1) / 80
            m.face(
                [
                    (x, y, zz),
                    (x + 0.337 * cos(a), y + 0.337 * sin(a), zz),
                    (x + 0.337 * cos(b), y + 0.337 * sin(b), zz),
                ],
                "vinyl grooves",
                [0, 0, normal],
                [
                    (0.5, 0.5),
                    (0.5 + 0.5 * cos(a), 0.5 + 0.5 * sin(a)),
                    (0.5 + 0.5 * cos(b), 0.5 + 0.5 * sin(b)),
                ],
            )
    angle = 0.09
    transform(m, 0, [[1, 0, 0], [0, cos(angle), -sin(angle)], [0, sin(angle), cos(angle)]])


def camera(m, digital):
    m.smoothness = {
        "silver": 0.49,
        "steel": 0.4,
        "nickel": 0.54,
        "smokelens": 0.83,
        "lenslight": 0.73,
        "lcd": 0.55,
        "cameraleather": 0.16,
    }
    width, height, depth = (0.71, 0.455, 0.17) if digital else (0.75, 0.474, 0.225)
    z = -depth / 2
    if digital:
        m.box((0, 0.235, 0), (width, height, depth), "steel", 0.045, 0.024)
        m.box((0, 0.235, -0.055), (width - 0.022, height - 0.015, 0.076), "silver", 0.037, 0.021)
        m.box((0.019, 0.232, 0.084), (0.643, 0.406, 0.017), "steel", 0.026)
        m.box((-0.067, 0.231, 0.096), (0.395, 0.287, 0.015), "gunmetal", 0.018)
        m.box((-0.067, 0.233, 0.106), (0.361, 0.253, 0.009), "lcd", 0.012)
        m.box((0.233, 0.312, 0.099), (0.097, 0.025, 0.018), "gunmetal", 0.008)
        for a in range(5):
            xx = 0.229 + 0.046 * cos(a * tau / 5)
            yy = 0.212 + 0.046 * sin(a * tau / 5)
            m.rod((xx, yy, 0.091), (xx, yy, 0.110), 0.012, "nickel", 10)
        for xx in [0.185, 0.260]:
            m.rod((xx, 0.119, 0.091), (xx, 0.119, 0.105), 0.013, "gunmetal", 12)
        m.box((0.213, 0.395, z - 0.017), (0.119, 0.057, 0.014), "brass", 0.009)
        m.box((0.213, 0.395, z - 0.028), (0.100, 0.039, 0.007), "cream", 0.006)
        m.box((-0.104, 0.408, z - 0.017), (0.062, 0.024, 0.012), "rubber", 0.005)
        for xx, rr in [(-0.19, 0.047), (-0.077, 0.017)]:
            m.revolve(
                xx,
                -0.010,
                [(0.456, 0), (0.456, rr), (0.468, rr), (0.473, 0.8 * rr), (0.473, 0)],
                "nickel",
                18,
            )
        x = 0.058
        y = 0.228
        axial(
            m,
            x,
            y,
            z - 0.015,
            [
                (0, 0),
                (0, 0.167),
                (0.021, 0.166),
                (0.037, 0.152),
                (0.049, 0.143),
                (0.052, 0.125),
                (0.076, 0.120),
                (0.107, 0.112),
                (0.111, 0.098),
                (0.113, 0),
            ],
            "silver",
            48,
        )
        m.box((x, y, z - 0.131), (0.137, 0.121, 0.018), "gunmetal", 0.022)
        axial(
            m, x, y, z - 0.138, [(0, 0.051), (0.011, 0.048), (0.014, 0.039), (0.012, 0)], "smokelens", 28
        )
        m.box((0.220, 0.018, 0.033), (0.187, 0.009, 0.073), "gunmetal", 0.007)
    else:
        m.box((0, height / 2, 0), (width, height, depth), "silver", 0.050, 0.024)
        m.box((0, 0.227, 0), (width + 0.004, 0.299, depth + 0.009), "cameraleather", 0.048, 0.012)
        m.box((0, 0.370, 0), (width + 0.006, 0.047, depth + 0.013), "brass", 0.045, 0.009)
        m.box((0, 0.417, 0), (width + 0.008, 0.089, depth + 0.014), "steel", 0.047, 0.012)
        m.box((-0.095, 0.472, 0), (0.074, 0.025, 0.069), "gunmetal", 0.009)
        for xx, rr in [(-0.285, 0.056), (-0.173, 0.031), (0.265, 0.066)]:
            m.revolve(
                xx,
                0,
                [
                    (0.458, 0),
                    (0.458, rr),
                    (0.471, rr),
                    (0.496, rr * 0.95),
                    (0.499, rr * 0.84),
                    (0.499, 0),
                ],
                "nickel",
                28,
            )
            for k in range(16):
                t = tau * k / 16
                m.rod(
                    (xx + rr * 0.97 * cos(t), 0.470, rr * 0.97 * sin(t)),
                    (xx + rr * 0.97 * cos(t), 0.491, rr * 0.97 * sin(t)),
                    0.0025,
                    "brass",
                    5,
                )
        m.box((0.162, 0.414, z - 0.012), (0.116, 0.062, 0.019), "gunmetal", 0.007)
        m.box((0.162, 0.415, z - 0.024), (0.094, 0.046, 0.009), "smokelens", 0.005)
        x, y = 0.057, 0.220
        axial(
            m,
            x,
            y,
            z - 0.005,
            [
                (0, 0),
                (0, 0.177),
                (0.021, 0.176),
                (0.027, 0.16),
                (0.052, 0.156),
                (0.059, 0.144),
                (0.108, 0.143),
                (0.113, 0.131),
                (0.119, 0.132),
                (0.143, 0.126),
                (0.146, 0.116),
                (0.122, 0.106),
                (0.110, 0),
            ],
            "nickel",
            52,
        )
        axial(
            m, x, y, z - 0.099, [(0, 0.127), (0.026, 0.128), (0.028, 0.118), (0.026, 0)], "gunmetal", 48
        )
        for j in range(36):
            t = tau * j / 36
            xx = x + 0.144 * cos(t)
            yy = y + 0.144 * sin(t)
            m.rod((xx, yy, z - 0.063), (xx, yy, z - 0.109), 0.0025, "brass", 6)
        axial(
            m, x, y, z - 0.128, [(0, 0.105), (0.010, 0.092), (0.017, 0.063), (0.018, 0)], "smokelens", 40
        )
        m.blob((x - 0.031, y + 0.038, z - 0.146), (0.028, 0.018, 0.002), "lenslight", 12, 5)
        m.box((-0.015, 0.227, depth / 2 + 0.010), (0.59, 0.256, 0.016), "cameraleather", 0.021)
        m.box((0.161, 0.410, depth / 2 + 0.002), (0.097, 0.055, 0.030), "rubber", 0.008)
        m.box((0.161, 0.410, depth / 2 + 0.020), (0.072, 0.034, 0.004), "smokelens", 0.005)
        m.box((-0.262, 0.232, depth / 2 + 0.024), (0.010, 0.232, 0.012), "gunmetal", 0.003)
        m.rod((-0.003, 0.000, 0.021), (-0.003, 0.005, 0.021), 0.018, "iron", 14)
    # A continuous wrist strap returns through the same real metal eyelet.
    x = -width / 2
    y = height * 0.70
    loop = [
        (x, y + 0.023, 0.017),
        (x - 0.024, y + 0.023, 0.017),
        (x - 0.030, y - 0.012, 0.018),
        (x, y - 0.018, 0.018),
    ]
    m.path(loop, 0.009, "brass", 8)
    pts = [
        (x - 0.020, y + 0.010, 0.018),
        (x - 0.044, y - 0.045, 0.014),
        (x - 0.109, 0.095, 0.019),
        (x - 0.132, 0.044, 0.035),
        (x - 0.123, 0.027, 0.052),
        (x - 0.104, 0.029, 0.063),
        (x - 0.075, 0.077, 0.059),
        (x - 0.037, 0.222, 0.045),
        (x - 0.020, y + 0.010, 0.018),
    ]
    arc_rod(m, pts, 0.010 if digital else 0.016, "leather" if not digital else "coalwood", 9)
    for xx in [-0.286, 0.282]:
        m.rod((xx, 0.046, z - 0.006), (xx, 0.046, z - 0.011), 0.004, "iron", 7)


mesh.SWATCHES.update(
    {
        "ivorypetal": ("#fff4cf", "grain"),
        "wheat": ("#debf8d", "grain"),
        "chickencut": ("#e7ba82", "grain"),
        "record": ("#322e2a", "plastic"),
        "smokelens": ("#4b5154", "glaze"),
        "lenslight": ("#899394", "glaze"),
        "lcd": ("#3c5058", "glaze"),
        "cameraleather": ("#56493b", "grain"),
    }
)

BUILDERS = {
    2: ("restaurant_stove", range_model),
    27: ("fridge_small", lambda m: refrigerator(m, False)),
    28: ("fridge", lambda m: refrigerator(m, True)),
    64: ("flower_lily", lily),
    85: ("produce_fish_bream", bream),
    93: ("fast_chicken", fried_chicken),
    96: ("fast_rice", rice),
    102: ("model_rainbot_repairer", repairer),
    142: ("pet_wand", wand),
    149: ("pet_mid_brush", brush),
    181: ("oldmarket_jazz", jazz),
    186: ("oldmarket_camera", lambda m: camera(m, False)),
    192: ("used_5", lambda m: camera(m, True)),
}
