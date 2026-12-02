"""Rebuild reviewed props in game coordinates. Front faces point toward -Z."""

import math
import sys

import numpy as np
from PIL import Image, ImageFilter
import scene_prop_mesh as mesh
from scene_prop_mesh import Model, ring

TAU = math.tau
sin, cos, pi = math.sin, math.cos, math.pi
A = np.asarray
REFERENCE = mesh.ROOT / "docs/art-direction/concept/全物件逐项概念图-20261129/单件图"
COLORS = {
    "drape": ("#a56558", "cloth"),
    "band": ("#d3b8a0", "cloth"),
    "brass": ("#92714b", "metal"),
    "leather": ("#976a4c", "cloth"),
    "seam": ("#8a5e45", "cloth"),
    "soil": ("#67523b", "grain"),
    "pot": ("#c5b79a", "grain"),
    "sprout": ("#9aab53", "grain"),
    "forest": ("#5d7338", "grain"),
    "vein": ("#d4cd7e", "grain"),
    "glass": ("#b1caca", "glaze"),
    "stone": ("#aa9980", "grain"),
    "amber": ("#edb547", "glaze"),
    "crust": ("#c38136", "grain"),
    "bun": ("#e0a04d", "grain"),
    "crumb": ("#ab6429", "grain"),
    "cheese": ("#e7ba52", "grain"),
    "waxpaper": ("#f1dcc2", "grain"),
    "bowl": ("#ddcda6", "glaze"),
    "moss": ("#82905e", "glaze"),
    "bronze": ("#867650", "metal"),
    "patina": ("#69765b", "metal"),
    "stalk": ("#ced18b", "grain"),
    "cabbage": ("#718a43", "grain"),
    "ballgreen": ("#87916a", "cloth"),
    "ballcream": ("#dfccb0", "cloth"),
    "logo": ("#846c4c", "grain"),
    "console": ("#aa9d89", "plastic"),
    "consoleedge": ("#8c816f", "plastic"),
    "sand": ("#cda25e", "grain"),
    "goldwrap": ("#c79a51", "grain"),
    "tread": ("#514b43", "grain"),
    "shell": ("#c9ad82", "metal"),
    "fishfin": ("#918672", "grain"),
    "flesh": ("#cd8278", "grain"),
    "fat": ("#ecd2b5", "grain"),
    "paper": ("#bd8f57", "grain"),
    "botsuit": ("#747952", "cloth"),
    "parasol": ("#b46b50", "cloth"),
    "flower": ("#ebe2bf", "grain"),
    "copper": ("#b09166", "metal"),
    "plantbox": ("#937047", "wood"),
}
mesh.SWATCHES.update(COLORS)


class Prop(Model):
    tile_size = 256

    def __init__(self, number):
        super().__init__()
        self.decals = {}
        self.concept = Image.open(next(REFERENCE.glob(f"{number:03}-*.jpg"))).convert("RGB")

    def artwork(self, corners):
        # Sample artwork for printed surfaces only; positions are measured on a 312-unit proof.
        w, h = self.concept.size
        quad = [v for x, y in corners for v in (x * w / 312, y * h / 312)]
        return self.concept.transform((256, 256), Image.Transform.QUAD, quad, Image.Resampling.BICUBIC)

    def art(self, name, corners):
        self.decals[name] = self.artwork(corners)
        return name

    def grain(self, target, corners, strength):
        sample = np.array(self.artwork(corners).convert("L"), float)
        sample -= np.asarray(
            Image.fromarray(sample.astype(np.uint8)).filter(ImageFilter.GaussianBlur(14)), float
        )
        base = np.asarray(mesh.swatch(target).resize((256, 256)), float)
        self.decals[target] = Image.fromarray(
            np.uint8(np.clip(base + sample[:, :, None] * strength, 0, 255))
        )

    def surface(self, name):
        if name in self.decals:
            return self.decals[name]
        return super().surface(name)

    def skin(self, pts, mat, normal, uv=None):
        self.face(pts, mat, normal, uv)
        self.face(pts, mat, -A(normal), uv)

    def blob(self, center, radii, mat, steps=16, bands=9):
        cx, cy, cz = center
        rx, ry, rz = radii
        first = len(self.vertices)
        for j in range(bands):
            for k in range(steps):
                coords = [(j, k), (j + 1, k), (j + 1, k + 1), (j, k + 1)]
                if j == 0:
                    coords = coords[:3]
                elif j == bands - 1:
                    coords = [coords[0], coords[1], coords[3]]
                p = []
                uv = []
                for b, t in coords:
                    a = pi * (b / bands - 0.5)
                    theta = TAU * t / steps
                    p.append(
                        (cx + rx * cos(a) * cos(theta), cy + ry * sin(a), cz + rz * cos(a) * sin(theta))
                    )
                    uv.append((t / steps, b / bands))
                self.face(p, mat, A(p).mean(axis=0) - center, uv)
        self.soften(first, 68)

    def path(self, points, radius, mat, segments=8):
        for p, q in zip(points, points[1:]):
            self.rod(p, q, radius, mat, segments)

    def finish(self, key):
        pos = np.array([p for p, *_ in self.vertices])
        lo = pos.min(0)
        hi = pos.max(0)
        shift = np.array([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])
        scale = (hi - lo).max()
        self.vertices = [((p - shift) / scale, n, uv, t) for p, n, uv, t in self.vertices]
        self.save(key, "glass" if "glass" in self.materials else None)


def rectangle(m, x0, x1, y0, y1, z, mat, back=False):
    m.face(
        [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)],
        mat,
        [0, 0, 1 if back else -1],
        [(0, 0), (1, 0), (1, 1), (0, 1)],
    )


def curtain(m):
    m.grain("drape", [(105, 116), (105, 213), (143, 195), (141, 99)], 0.63)
    m.rod((-0.735, 1.37, 0.005), (0.735, 1.37, 0.005), 0.018, "brass", 20)
    for x in [-0.57, 0.57]:
        m.rod((x, 1.37, 0.011), (x, 1.37, 0.173), 0.012, "brass", 10)
        m.rod((x, 1.37, 0.163), (x, 1.37, 0.178), 0.038, "walnut", 16)
    for side in [-1, 1]:
        m.blob((side * 0.759, 1.37, 0.005), (0.037, 0.04, 0.037), "walnut")
        for x in (0.22, 0.33, 0.44, 0.55, 0.66):
            rr = 0.024
            cx = side * x
            loop = [
                (cx, 1.368 + rr * cos(i * TAU / 12), 0.005 + rr * sin(i * TAU / 12)) for i in range(13)
            ]
            m.path(loop, 0.005, "brass", 6)
        levels = [(0, 0), (0.09, 0), (0.20, 0), (0.215, 0), (0.90, 0), (1.315, 0), (1.35, 0)]

        def point(t, y, back):
            x = side * (0.178 + 0.52 * t + 0.027 * (1 - y / 1.35) * cos(t * pi))
            fold = cos(t * TAU * 3.8)
            return (
                x,
                y + 0.012 * (1 - y / 1.35) * fold,
                0.037 * fold + back + 0.009 * sin(y * 2 + t * 5),
            )

        for k, ((lo, _), (hi, _)) in enumerate(zip(levels, levels[1:])):
            mat = "band" if k == 1 else "drape"
            first = len(m.vertices)
            for i in range(38):
                a, b = i / 38, (i + 1) / 38
                for dz, n in ((-0.004, -1), (0.004, 1)):
                    m.face(
                        [point(a, lo, dz), point(b, lo, dz), point(b, hi, dz), point(a, hi, dz)],
                        mat,
                        [0, 0, n],
                        [(a, lo / 1.35), (b, lo / 1.35), (b, hi / 1.35), (a, hi / 1.35)],
                    )
                if k == 0 or hi == 1.35:
                    y = 0 if k == 0 else hi
                    m.face(
                        [
                            point(a, y, -0.004),
                            point(b, y, -0.004),
                            point(b, y, 0.004),
                            point(a, y, 0.004),
                        ],
                        mat,
                        [0, -1 if k == 0 else 1, 0],
                    )
            m.soften(first, 60)
            for t in [0, 1]:
                m.face(
                    [
                        point(t, lo, -0.004),
                        point(t, hi, -0.004),
                        point(t, hi, 0.004),
                        point(t, lo, 0.004),
                    ],
                    mat,
                    [side * (2 * t - 1), 0, 0],
                )


def broad_leaf(m, base, tip, width, mat, variant=0, heart=True):
    base, tip = A(base), A(tip)
    delta = tip - base
    side = np.cross(delta, [0, 1, 0])
    side /= max(np.linalg.norm(side), 1e-6)
    axis = delta / max(np.linalg.norm(delta), 1e-6)
    normal = np.cross(side, axis)
    if normal[1] < 0:
        normal = -normal

    def point(i, j):
        t = i / 10
        s = j / 3
        power = 0.66 if heart else 0.70
        profile = max(0, sin(pi * t)) ** power * (1.48 - 0.88 * t if heart else 0.77 + 0.50 * t)
        pos = base + delta * t + side * (width * s * profile)
        hump = width * (0.66 if heart else 0.35) * sin(pi * t)
        pos = pos + np.array([0, hump, 0]) + normal * (width * 0.18 * profile * (1 - abs(s)))
        if heart:
            pos -= axis * (width * 0.53 * abs(s) * sin(pi * min(1, t * 2.1)) * max(0, 1 - 2 * t))
        return pos

    for i in range(10):
        for j in range(-3, 3):
            indices = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            if i == 0:
                indices = indices[:3]
            if i == 9:
                indices = [indices[0], indices[1], indices[3]]
            pts = [point(*v) for v in indices]
            uv = [((b + 3) / 6, a / 10) for a, b in indices]
            m.skin(pts, mat, normal, uv)
    m.path(
        [point(i, 0) + normal * 0.001 for i in range(0, 11, 2)],
        width * (0.016 if heart else 0.034),
        "sprout" if heart else "stalk",
        5,
    )


def plant(m):
    m.grain("pot", [(138, 216), (141, 239), (181, 241), (184, 216)], 0.75)
    m.art("vine leaf 0", [(144, 113), (149, 147), (167, 146), (165, 114)])
    m.art("vine leaf 1", [(129, 100), (128, 117), (146, 121), (145, 104)])
    m.art("vine leaf 2", [(174, 82), (178, 99), (195, 98), (191, 83)])
    for name in ("vine leaf 0", "vine leaf 1", "vine leaf 2"):
        rgb = np.asarray(m.decals[name], float)
        pale = np.clip((rgb[:, :, 0] - rgb[:, :, 1] + 2) / 17, 0, 1) * np.clip(
            (rgb[:, :, 1] - 140) / 45, 0, 1
        )
        m.decals[name] = Image.fromarray(
            np.uint8(rgb * (1 - pale[:, :, None]) + np.array([151, 165, 77]) * pale[:, :, None])
        )
    m.revolve(
        0,
        0,
        [(0, 0), (0, 0.13), (0.015, 0.14), (0.28, 0.185), (0.303, 0.186), (0.31, 0.176), (0.28, 0.166)],
        "pot",
        28,
    )
    m.revolve(0, 0, [(0.277, 0), (0.278, 0.172), (0.284, 0)], "soil", 20)
    rng = np.random.default_rng(36)
    for i in range(45):
        a = i * 2.40
        rad = 0.18 + 0.15 * rng.random()
        h = 0.34 + 0.19 * rng.random()
        if i < 16:
            h += 0.09
            rad *= 0.74
        d = np.array([cos(a), 0, sin(a)])
        base = d * rad * 0.60 + [0, h, 0]
        tip = d * (rad + 0.038) + [0, h - (0.038 + 0.082 * rng.random()), 0]
        m.path([(d * 0.04 + [0, 0.28, 0]), (d * 0.065 + [0, h - 0.08, 0]), base], 0.006, "forest", 6)
        broad_leaf(m, base, tip, 0.068 + 0.030 * rng.random(), "vine leaf " + str(i % 3), i)
    for k in range(3):
        a = 0.7 + k * 2.23
        d = np.array([cos(a), 0, sin(a)])
        pts = [
            d * 0.09 + [0, 0.39, 0],
            d * 0.18 + [0, 0.32, 0],
            d * 0.209 + [0, 0.18, 0],
            d * 0.238 + [0, 0.082, 0],
        ]
        m.path(pts, 0.007, "forest", 6)
        for i, p in enumerate(pts[1:]):
            dda = d * 0.075 + np.cross(d, [0, 1, 0]) * (0.05 * (-1) ** i)
            broad_leaf(m, p, p + dda + [0, -0.065, 0], 0.049, "leaf", i)


def poster(m):
    m.art("coffee print", [(119, 78), (119, 256), (215, 217), (215, 43)])
    m.box((0, 0.65, 0.003), (0.94, 1.29, 0.031), "coalwood", 0.004)
    for x in [-0.456, 0.456]:
        m.box((x, 0.65, -0.012), (0.041, 1.30, 0.045), "walnut", 0.005)
    for y in [0.023, 1.277]:
        m.box((0, y, -0.012), (0.886, 0.045, 0.046), "walnut", 0.004)
    rectangle(m, -0.435, 0.435, 0.047, 1.251, -0.0155, "coffee print")
    m.box((0, 0.65, 0.021), (0.85, 1.18, 0.006), "oak", 0.002)
    for x in [-0.35, 0.35]:
        m.blob((x, 1.13, 0.025), (0.009, 0.009, 0.003), "brass", 8, 4)


def sofa(m):
    m.grain("leather", [(167, 87), (170, 125), (205, 113), (202, 74)], 0.85)
    m.grain("seam", [(82, 180), (82, 198), (117, 184), (117, 169)], 0.65)

    def cushion(x, y, z, w, h, d, angle):
        rings = []
        for t, shrink in [
            (0, 0.049),
            (0.08, 0.020),
            (0.24, 0.004),
            (0.58, 0),
            (0.83, 0.008),
            (0.95, 0.026),
            (1, 0.048),
        ]:
            path = ring(w - shrink * 2, d - shrink * 2, 0.048, 6)
            rings.append(np.column_stack((path[:, 0], np.full(len(path), h * t - h * 0.5), path[:, 1])))
        first = len(m.vertices)
        m.loft(rings, "leather")
        m.soften(first, 55)
        a = math.radians(angle)
        rot = np.array([[1, 0, 0], [0, cos(a), -sin(a)], [0, sin(a), cos(a)]])
        for i in range(first, len(m.vertices)):
            pt, n, uv, mat = m.vertices[i]
            m.vertices[i] = (rot @ pt + [x, y, z], rot @ n, uv, mat)

    for x in [-0.69, 0.69]:
        for z in [-0.315, 0.315]:
            m.box((x, 0.066, z), (0.128, 0.132, 0.135), "coalwood", 0.014)
    m.box((0, 0.214, 0), (1.53, 0.255, 0.74), "seam", 0.045, 0.023)
    m.box((0, 0.56, 0.313), (1.45, 0.59, 0.162), "leather", 0.047, 0.024, 6)
    for x in [-0.70, 0.70]:
        m.box((x, 0.402, -0.015), (0.194, 0.57, 0.778), "leather", 0.048, 0.028)
        m.box((x, 0.683, -0.015), (0.158, 0.015, 0.697), "seam", 0.048, 0.005)
    for x in [-0.302, 0.302]:
        cushion(x, 0.398, -0.072, 0.598, 0.194, 0.573, 0)

        cushion(x, 0.679, 0.221, 0.605, 0.431, 0.19, 8)


def blooms(m, x, y, z, r, seed):
    rng = np.random.default_rng(seed)
    for i in range(6):
        a = i * 2.4
        rr = r * (0.36 + 0.5 * rng.random())
        tip = (x + rr * cos(a), y + r * (0.40 + 0.6 * rng.random()), z + rr * sin(a))
        m.rod((x, y, z), tip, r * 0.039, "forest", 5)
        leaf_center = (0.4 * x + 0.6 * tip[0], 0.4 * y + 0.6 * tip[1], 0.4 * z + 0.6 * tip[2])
        m.blob(leaf_center, (r * 0.25, r * 0.135, r * 0.18), "leaf", 7, 4)
        for j in range(5):
            b = TAU * j / 5
            m.blob(
                (tip[0] + r * 0.105 * cos(b), tip[1], tip[2] + r * 0.105 * sin(b)),
                (r * 0.127, r * 0.067, r * 0.128),
                "flower" if i % 3 else "pea",
                6,
                3,
            )
        m.blob(tip, (r * 0.083, r * 0.082, r * 0.083), "amber", 6, 3)


def greenhouse(m):
    m.box((0, 0.052, 0), (0.81, 0.104, 0.70), "stone", 0.016)
    m.box((0, 0.093, -0.375), (0.22, 0.05, 0.13), "pot", 0.012)
    for x in [-0.373, 0.373]:
        for z in [-0.314, 0, 0.314]:
            m.box((x, 0.365, z), (0.027, 0.526, 0.025), "honey", 0.003)
        for y in [0.128, 0.60]:
            m.box((x, y, 0), (0.031, 0.032, 0.66), "oak", 0.004)
        for z0, z1 in [(-0.314, 0), (0, 0.314)]:
            m.face([(x, 0.144, z0), (x, 0.144, z1), (x, 0.589, z1), (x, 0.589, z0)], "glass", [x, 0, 0])
    for z in [-0.314, 0.314]:
        for x in [-0.151, 0.151]:
            m.box((x, 0.362, z), (0.026, 0.51, 0.028), "oak", 0.002)
        m.box((0, 0.605, z), (0.77, 0.029, 0.036), "honey", 0.004)
        for x0, x1 in [(-0.372, -0.151), (-0.151, 0.151), (0.151, 0.372)]:
            m.face([(x0, 0.137, z), (x1, 0.137, z), (x1, 0.595, z), (x0, 0.595, z)], "glass", [0, 0, z])
        m.face([(-0.372, 0.605, z), (0.372, 0.605, z), (0, 0.854, z)], "glass", [0, 0, z])
    for z in [-0.33, -0.11, 0.11, 0.33]:
        for side in [-1, 1]:
            m.rod((side * 0.389, 0.602, z), (0, 0.861, z), 0.014, "honey", 8)
    for side in [-1, 1]:
        x = side * 0.382
        m.face(
            [(x, 0.609, -0.328), (x, 0.609, 0.328), (0, 0.857, 0.328), (0, 0.857, -0.328)],
            "glass",
            [side, 0.6, 0],
        )
    m.box((0, 0.859, 0), (0.034, 0.03, 0.695), "honey", 0.006)
    m.box((0, 0.215, -0.325), (0.268, 0.174, 0.028), "plantbox", 0.005)
    m.box((0, 0.474, -0.329), (0.277, 0.018, 0.023), "oak", 0.005)
    m.blob((0.098, 0.356, -0.352), (0.011, 0.011, 0.012), "brass", 8, 4)
    for i, (x, y, z) in enumerate(
        [(-0.26, 0.104, -0.18), (0.23, 0.104, -0.15), (-0.21, 0.104, 0.16), (0.22, 0.104, 0.19)]
    ):
        m.revolve(x, z, [(y, 0.062), (y + 0.105, 0.082), (y + 0.108, 0)], "rust", 12)
        blooms(m, x, y + 0.109, z, 0.135, i + 100)
    for i in range(6):
        x = -0.27 if i % 2 == 0 else 0.24
        z = -0.20 + 0.15 * (i // 2)
        for j in range(5):
            a = j * 2.4 + i
            base = np.array([x, 0.163, z])
            tip = base + [0.080 * cos(a), 0.095 + 0.055 * cos(j), 0.078 * sin(a)]
            m.rod(base, tip, 0.004, "forest", 5)
            m.blob(tip, (0.046, 0.02, 0.032), "forest" if j % 2 else "leaf", 8, 4)
    for i in range(13):
        a = 2.4 * i
        x = -0.366 + 0.019 * cos(a)
        y = 0.17 + 0.035 * i
        z = -0.307 + 0.018 * sin(a)
        m.blob((x, y, z), (0.044, 0.028, 0.039), "sprout" if i % 3 == 0 else "leaf", 8, 4)
    for i in range(16):
        z = -0.32 + 0.041 * i
        m.blob(
            (0.032 * sin(2.4 * i), 0.856 + 0.012 * cos(i), z),
            (0.04, 0.021, 0.033),
            "sprout" if i % 3 == 0 else "leaf",
            8,
            4,
        )
    m.revolve(
        0.221,
        -0.37,
        [(0.05, 0), (0.05, 0.044), (0.126, 0.047), (0.138, 0.035), (0.139, 0.023)],
        "olive",
        14,
    )
    m.rod((0.253, 0.076, -0.38), (0.292, 0.128, -0.397), 0.011, "olive", 8)
    m.path(
        [(0.19, 0.123, -0.37), (0.167, 0.15, -0.37), (0.182, 0.163, -0.37), (0.218, 0.141, -0.37)],
        0.006,
        "olive",
        7,
    )
    m.box((-0.27, 0.084, -0.377), (0.20, 0.146, 0.136), "plantbox", 0.007)
    blooms(m, -0.27, 0.157, -0.38, 0.118, 10)
    vine = [
        (-0.388, 0.13, 0.24),
        (-0.392, 0.34, 0.17),
        (-0.385, 0.6, 0.16),
        (-0.23, 0.725, 0.14),
        (-0.02, 0.866, 0.15),
        (0.14, 0.785, 0.14),
    ]
    m.path(vine, 0.012, "forest", 6)
    for i, (a, b) in enumerate(zip(vine, vine[1:])):
        for j in range(4):
            t = j / 4
            p = A(a) * (1 - t) + A(b) * t
            m.blob(
                p + [0.006, 0.008, 0.029 * (-1) ** j],
                (0.038, 0.019, 0.036),
                ["forest", "leaf", "pea"][(i + j) % 3],
                8,
                4,
            )


def railing(m, p, q, base, high, posts=4):
    p, q = A(p), A(q)
    for t in np.linspace(0, 1, posts):
        x, z = p + (q - p) * t
        m.rod((x, base, z), (x, high, z), 0.009, "gunmetal", 6)
    for y in [high, (base + high) / 2]:
        m.rod((p[0], y, p[1]), (q[0], y, q[1]), 0.008, "gunmetal", 6)


def tower(m):
    m.box((0, 0.035, 0), (0.55, 0.07, 0.51), "stone", 0.014)
    m.box((-0.027, 0.407, 0.025), (0.23, 0.70, 0.235), "pot", 0.012)
    m.box((-0.084, 0.148, -0.153), (0.144, 0.171, 0.088), "gunmetal", 0.009)
    for x, y, ww in [(0, 0.737, 0.44), (-0.076, 0.52, 0.329), (0.105, 0.301, 0.302)]:
        m.box((x, y, -0.015), (ww, 0.034, 0.345), "oak", 0.006)
        for z in [-0.177, 0.147]:
            if y == 0.737 or z > 0:
                railing(m, (x - ww * 0.48, z), (x + ww * 0.48, z), y + 0.012, y + 0.103, 4)
        for dx in [-0.48, 0.48]:
            railing(m, (x + ww * dx, -0.175), (x + ww * dx, 0.144), y + 0.012, y + 0.103, 3)
    for i in range(9):
        x = -0.161 + i * 0.032
        y = 0.512 - i * 0.0252
        m.box((x, y, -0.185), (0.043, 0.019, 0.118), "stone", 0.003)
        if i % 2 == 0:
            m.rod((x, y, -0.235), (x, y + 0.084, -0.235), 0.007, "gunmetal", 6)
    m.rod((-0.161, 0.596, -0.235), (0.095, 0.394, -0.235), 0.008, "gunmetal", 7)
    for x in [0.194, 0.238]:
        m.box((x, 0.184, 0.097), (0.025, 0.243, 0.028), "iron", 0.003)
    for y in [0.775, 0.922]:
        m.revolve(0, 0, [(y, 0), (y, 0.143), (y + 0.015, 0.145), (y + 0.018, 0)], "brass", 12)
    for i in range(8):
        a = TAU * i / 8
        m.rod(
            (0.127 * cos(a), 0.78, 0.127 * sin(a)),
            (0.127 * cos(a), 0.93, 0.127 * sin(a)),
            0.007,
            "walnut",
            6,
        )
    m.blob((0, 0.848, 0), (0.082, 0.085, 0.082), "amber", 14, 9)
    for y in [0.803, 0.845, 0.888]:
        m.revolve(0, 0, [(y, 0), (y, 0.091), (y + 0.007, 0.091), (y + 0.008, 0)], "goldwrap", 18)
    m.revolve(0, 0, [(0.931, 0), (0.931, 0.18), (0.943, 0.18), (1.018, 0.048), (1.026, 0.012)], "sage", 8)
    m.rod((0, 1.019, 0), (0, 1.15, 0), 0.007, "brass", 8)
    m.rod((0.15, 0.75, 0.13), (0.192, 0.89, 0.143), 0.009, "walnut", 8)
    m.rod((0.19, 0.876, 0.14), (0.215, 0.91, 0.125), 0.054, "pot", 16, 0.013)
    m.box((0.137, 0.58, 0.138), (0.092, 0.174, 0.009), "denim", 0.005)
    blooms(m, -0.207, 0.069, 0.157, 0.085, 109)


def dish(m, center, r, mat):
    x, y, z = center
    m.revolve(
        x,
        z,
        [
            (y, 0),
            (y + 0.015, r * 0.38),
            (y + 0.056, r),
            (y + 0.063, r * 0.98),
            (y + 0.025, r * 0.40),
            (y + 0.009, 0),
        ],
        mat,
        22,
    )


def rover(m):
    for x in [-0.265, 0.265]:
        for z in [-0.221, 0.221]:
            end = x + math.copysign(0.069, x)
            m.rod((x - 0.073, 0.159, z), (x + 0.073, 0.159, z), 0.151, "tread", 16)
            for i in range(14):
                a = i * TAU / 14
                y = 0.159 + 0.146 * cos(a)
                zz = z + 0.146 * sin(a)
                m.box((x, y, zz), (0.136, 0.028, 0.058), "rubber", 0.008, 0.004, i * 360 / 14)
            m.rod((end, 0.159, z), (end + math.copysign(0.015, x), 0.159, z), 0.089, "brass", 20)
            m.rod((end, 0.159, z), (end + math.copysign(0.021, x), 0.159, z), 0.062, "sand", 16)
    m.box((0, 0.221, 0), (0.50, 0.118, 0.66), "gunmetal", 0.02)
    for x in [-0.243, 0.243]:
        m.box((x, 0.284, 0.033), (0.037, 0.047, 0.613), "brass", 0.004)
    for x in [-0.139, 0.139]:
        m.box((x, 0.369, -0.274), (0.062, 0.074, 0.162), "honey", 0.008)
    m.box((0, 0.339, -0.012), (0.433, 0.149, 0.672), "shell", 0.027, 0.012)
    for x in [-0.16, 0.16]:
        m.box((x, 0.349, -0.351), (0.093, 0.091, 0.024), "brass", 0.007)
        m.box((x, 0.352, -0.367), (0.068, 0.064, 0.011), "amber", 0.005)
    m.box((0, 0.448, 0.18), (0.38, 0.14, 0.207), "shell", 0.012)
    for x in [-0.183, 0.183]:
        m.box((x, 0.451, -0.082), (0.024, 0.114, 0.291), "walnut", 0.006)
    for z in [-0.225, 0.061]:
        m.box((0, 0.451, z), (0.371, 0.114, 0.024), "oak", 0.004)
    m.blob((0, 0.457, -0.079), (0.105, 0.106, 0.102), "copper", 9, 6)
    for i in range(8):
        a = i * 2.4
        m.blob(
            (0.085 * cos(a), 0.496 + 0.04 * sin(i * 2), -0.079 + 0.075 * sin(a)),
            (0.014, 0.014, 0.014),
            "amber",
            7,
            4,
        )
    for x in [-0.156, 0.156]:
        m.box((x, 0.48, 0.175), (0.077, 0.105, 0.141), "honey", 0.007)
    for z in [-0.194, -0.115, -0.036, 0.036]:
        for x in [-0.199, 0.199]:
            m.box((x, 0.443, z), (0.014, 0.067, 0.011), "brass", 0.002)
    m.rod((0.12, 0.51, 0.216), (0.12, 0.613, 0.216), 0.023, "iron", 8)
    dish(m, (0.12, 0.606, 0.216), 0.105, "pot")
    m.rod((0.12, 0.616, 0.216), (0.12, 0.709, 0.216), 0.008, "brass", 7)
    pts = [(-0.12, 0.515, 0.20), (-0.12, 0.688, 0.186), (-0.14, 0.772, 0.008), (-0.148, 0.71, -0.143)]
    m.path(pts, 0.033, "goldwrap", 8)
    for x, y, z in pts:
        m.rod((x - 0.038, y, z), (x + 0.038, y, z), 0.038, "gunmetal", 12)
    for sign in [-1, 1]:
        m.path(
            [pts[-1], (-0.148 + sign * 0.045, 0.684, -0.158), (-0.148 + sign * 0.038, 0.635, -0.166)],
            0.012,
            "gunmetal",
            7,
        )


def burger(m):
    m.grain("bun", [(161, 106), (150, 127), (181, 129), (179, 104)], 0.75)
    m.grain("crumb", [(135, 178), (135, 193), (162, 183), (167, 166)], 1.2)
    rng = np.random.default_rng(92)
    m.revolve(
        0,
        0,
        [(0.042, 0), (0.042, 0.23), (0.066, 0.29), (0.115, 0.30), (0.145, 0.28), (0.148, 0)],
        "bun",
        40,
    )
    m.revolve(
        0,
        0,
        [(0.14, 0), (0.14, 0.252), (0.165, 0.29), (0.22, 0.292), (0.24, 0.267), (0.24, 0)],
        "crumb",
        32,
    )
    for i in range(64):
        a = i * 2.4
        rad = 0.275 + 0.012 * rng.random()
        m.blob(
            (rad * cos(a), 0.17 + 0.058 * rng.random(), rad * sin(a)),
            (0.028, 0.021, 0.027),
            ["crust", "crumb", "crust"][i % 3],
            7,
            4,
        )
    loops = []
    for r, y in [(0.04, 0.246), (0.23, 0.247), (0.31, 0.254)]:
        loops.append(
            np.array(
                [
                    [
                        (r + 0.011 * cos(i * 1.9)) * cos(TAU * i / 50),
                        y + (0.006 if r < 0.3 else 0.021) * sin(i * 1.33),
                        (r + 0.013 * sin(i * 2.3)) * sin(TAU * i / 50),
                    ]
                    for i in range(50)
                ]
            )
        )
    for a, b in zip(loops, loops[1:]):
        for i in range(50):
            j = (i + 1) % 50
            m.skin([a[i], b[i], b[j], a[j]], "leaf" if i % 4 else "sprout", [0, 1, 0])
    m.box((0, 0.255, 0), (0.412, 0.012, 0.432), "cheese", 0.016)
    m.revolve(
        0,
        0,
        [
            (0.262, 0),
            (0.262, 0.25),
            (0.277, 0.295),
            (0.295, 0.301),
            (0.331, 0.291),
            (0.379, 0.257),
            (0.422, 0.19),
            (0.452, 0.105),
            (0.46, 0),
        ],
        "bun",
        44,
    )
    for i in range(53):
        a = i * 2.40
        r = 0.271 * math.sqrt((i + 0.5) / 53)
        y = 0.282 + 0.182 * math.sqrt(max(0, 1 - (r / 0.301) ** 2))
        m.blob((r * cos(a), y, r * sin(a)), (0.009, 0.003, 0.017), "cream", 7, 4)
    # An open-ended paper sleeve wraps the rear and base. Its opening follows the bun.
    hoops = []
    for row, z in enumerate([-0.15, -0.065, 0.025, 0.105, 0.195, 0.29]):
        ringpts = []
        for j in range(24):
            a = TAU * j / 24
            zz = z + (0.107 * sin(a) if row == 0 else 0.015 * sin(j * 2.3 + row))
            x = (0.325 + 0.007 * sin(j * 1.5 + row)) * cos(a)
            y = 0.24 + (0.236 + 0.007 * sin(j * 1.5 + row)) * sin(a)
            ringpts.append((x, y, zz))
        hoops.append(ringpts)
    for k, (lo, hi) in enumerate(zip(hoops, hoops[1:])):
        for i in range(24):
            j = (i + 1) % 24
            n = [lo[i][0], lo[i][1] - 0.24, 0]
            m.skin([lo[i], lo[j], hi[j], hi[i]], "red" if k in [1, 4] else "waxpaper", n)
    # A folded rectangular rear seam, with left and right gussets creased toward it.
    boundary = hoops[-1]
    for i in range(24):
        j = (i + 1) % 24

        def crease(k):
            x, y, z = boundary[k]
            return (x * 0.76, 0.235, 0.308 + 0.008 * abs(x / 0.33))

        a, b = crease(i), crease(j)
        m.skin([boundary[i], boundary[j], b], "waxpaper", [0, 0, 1])
        m.skin([boundary[i], b, a], "waxpaper", [0, 0, 1])
    m.box((0, 0.235, 0.315), (0.478, 0.014, 0.013), "waxpaper", 0.004)


def paw(m, center, scale, mat):
    x, y, z = center
    for dx, dy, rx, ry in [
        (0, -0.06, 0.27, 0.20),
        (-0.31, 0.13, 0.105, 0.144),
        (-0.1, 0.29, 0.102, 0.151),
        (0.12, 0.29, 0.10, 0.15),
        (0.31, 0.115, 0.101, 0.136),
    ]:
        m.blob((x + dx * scale, y + dy * scale, z), (rx * scale, ry * scale, 0.017 * scale), mat, 10, 5)


def slow_bowl(m):
    m.revolve(
        0,
        0,
        [(0.02, 0), (0.014, 0.422), (0.022, 0.445), (0.056, 0.449), (0.075, 0.436), (0.075, 0)],
        "moss",
        48,
    )
    m.revolve(
        0,
        0,
        [
            (0.055, 0),
            (0.055, 0.437),
            (0.089, 0.434),
            (0.238, 0.373),
            (0.25, 0.359),
            (0.249, 0.337),
            (0.231, 0.328),
            (0.104, 0.294),
            (0.087, 0.275),
            (0.086, 0),
        ],
        "bowl",
        56,
    )
    for rr, a0, a1 in [(0.235, -32, 110), (0.235, 144, 302), (0.12, 50, 277)]:
        ps = []
        for a in np.linspace(math.radians(a0), math.radians(a1), 22):
            rad = rr * (0.96 + 0.04 * cos(a))
            ps.append((rad * cos(a), rad * sin(a)))
        outline = []
        for k in [1, -1]:
            side = []
            for j, p in enumerate(ps):
                tangent = np.subtract(ps[min(j + 1, len(ps) - 1)], ps[max(j - 1, 0)])
                tangent /= np.linalg.norm(tangent)
                side.append(A(p) + np.array([-tangent[1], tangent[0]]) * 0.024 * k)
            outline += side if k == 1 else side[::-1]
        for j in range(len(ps) - 1):
            p, r = outline[j], outline[j + 1]
            q, s = outline[-1 - j], outline[-2 - j]
            for a, b in [(p, r), (q, s)]:
                d = A(b) - a
                n = np.cross([d[0], 0, d[1]], [0, 1, 0])
                n *= 1 if np.dot(n, [a[0], 0, a[1]]) > 0 else -1
                isouter = np.linalg.norm(a) > np.linalg.norm((p + q) / 2)
                if not isouter:
                    n = -n
                m.face(
                    [(a[0], 0.084, a[1]), (b[0], 0.084, b[1]), (b[0], 0.205, b[1]), (a[0], 0.205, a[1])],
                    "bowl",
                    n,
                )
            m.face(
                [(p[0], 0.205, p[1]), (r[0], 0.205, r[1]), (s[0], 0.205, s[1]), (q[0], 0.205, q[1])],
                "bowl",
                [0, 1, 0],
            )
        for j in [0, -1]:
            x, z = ps[j]
            m.revolve(
                x, z, [(0.084, 0), (0.084, 0.024), (0.198, 0.024), (0.205, 0.021), (0.205, 0)], "bowl", 12
            )
    # Lay the painted emblem on the sloping ceramic wall.
    start = len(m.vertices)
    paw(m, (0, 0.135, 0), 0.172, "moss")
    for j in range(start, len(m.vertices)):
        p, n, uv, t = m.vertices[j]
        x, y, z = p
        r = 0.469 - 0.397 * y
        m.vertices[j] = (np.array([x, y, z - math.sqrt(max(0, r * r - x * x)) - 0.001]), n, uv, t)


def ding(m):
    m.grain("bronze", [(143, 127), (142, 157), (175, 162), (175, 132)], 1.35)
    m.grain("patina", [(161, 158), (160, 182), (189, 175), (189, 154)], 1.1)
    m.revolve(
        0,
        0,
        [
            (0.197, 0),
            (0.205, 0.164),
            (0.25, 0.275),
            (0.314, 0.31),
            (0.403, 0.32),
            (0.499, 0.295),
            (0.509, 0.307),
            (0.535, 0.306),
            (0.54, 0.265),
            (0.507, 0.258),
            (0.407, 0.277),
            (0.32, 0.256),
            (0.253, 0.174),
            (0.24, 0),
        ],
        "bronze",
        40,
    )
    for y, r in [(0.29, 0.301), (0.466, 0.308), (0.495, 0.297)]:
        m.revolve(0, 0, [(y - 0.006, r - 0.006), (y, r + 0.003), (y + 0.008, r - 0.003)], "patina", 40)
    for i in range(3):
        a = -pi / 2 + i * TAU / 3
        m.rod(
            (0.216 * cos(a), 0.04, 0.216 * sin(a)),
            (0.177 * cos(a), 0.245, 0.177 * sin(a)),
            0.047,
            "bronze",
            12,
            0.068,
        )
        m.blob((0.218 * cos(a), 0.035, 0.218 * sin(a)), (0.049, 0.035, 0.049), "bronze", 12, 5)
    for side in [-1, 1]:
        x = side * 0.253
        for z in [-0.074, 0.074]:
            m.box((x, 0.593, z), (0.054, 0.138, 0.040), "bronze", 0.01, 0.005)
        m.box((x, 0.662, 0), (0.056, 0.048, 0.188), "bronze", 0.016, 0.006)
    for i in range(16):
        points = []
        for da, y in [
            (0, 0.337),
            (0, 0.43),
            (0.277, 0.43),
            (0.277, 0.367),
            (0.115, 0.367),
            (0.115, 0.397),
            (0.196, 0.397),
        ]:
            a = TAU * i / 16 + da
            r = 0.321 - (y - 0.40) * 0.04
            points.append((r * cos(a), y, r * sin(a)))
        m.path(points, 0.0065, "patina", 6)


def cabbage(m):
    # Leaf blades and their pale ribs meet at the knot; the rounded bases remain individually visible.
    m.art("bok leaf", [(148, 84), (126, 142), (152, 147), (179, 82)])
    m.art("bok leaf dark", [(185, 65), (165, 124), (188, 134), (210, 79)])
    for i in range(9):
        a = i * 2.399
        d = np.array([cos(a), 0, sin(a)])
        radial = 0.055 + 0.017 * (i % 3)
        at = d * radial
        base = at + [0, 0.074, 0]
        neck = at + d * 0.04 + [0, 0.178, 0.036]
        shoulder = at + d * 0.072 + [0, 0.263, 0.068]
        tip = at + d * (0.157 + 0.032 * (i % 3)) + [0, 0.456 + 0.067 * (i % 3), 0.15]
        m.blob(base, (0.067, 0.074, 0.061), "stalk", 14, 8)
        m.rod(base, neck, 0.053, "stalk", 12, 0.028)
        m.rod(neck, shoulder, 0.028, "stalk", 12, 0.013)
        broad_leaf(
            m, neck, tip, 0.073 + 0.012 * (i % 3), "bok leaf dark" if i % 3 == 0 else "bok leaf", i, False
        )
    for y in [0.155, 0.164, 0.174]:
        m.revolve(0, 0.025, [(y, 0.140), (y + 0.004, 0.142), (y + 0.008, 0.14)], "sand", 28)


def soft_ball(m):
    m.grain("ballcream", [(125, 111), (119, 140), (136, 144), (145, 118)], 1.35)
    m.grain("ballgreen", [(96, 155), (99, 186), (118, 184), (116, 154)], 1.2)
    cx, cy, cz = 0, 0.245, 0
    r = 0.245

    def vertex(t, a, lobe):
        radial = r * (1 - 0.025 * (abs(cos(pi * lobe)) ** 14) * cos(t) ** 2)
        return np.array([radial * cos(t) * cos(a), cy + r * sin(t), radial * cos(t) * sin(a)])

    for panel in range(6):
        first = len(m.vertices)
        material = "ballgreen" if panel % 2 else "ballcream"
        for i in range(14):
            for j in range(6):
                coords = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
                if i == 0:
                    coords = coords[:3]
                elif i == 13:
                    coords = [coords[0], coords[1], coords[3]]
                pts = [
                    vertex(
                        pi * (u / 14 - 0.5),
                        TAU * (panel + v / 6) / 6 - pi / 6 + 0.13 * sin(2 * pi * (u / 14 - 0.5)),
                        v / 6,
                    )
                    for u, v in coords
                ]
                m.face(
                    pts, material, A(pts).mean(axis=0) - [0, cy, 0], [(v / 6, u / 14) for u, v in coords]
                )
        m.soften(first, 55)
        for j in range(17):
            t = pi * ((j + 0.5) / 17 - 0.5)
            a = TAU * panel / 6 - pi / 6 + 0.13 * sin(2 * t)
            p = vertex(t, a, 0)
            q = vertex(t + 0.049, a + 0.017, 0.017)
            m.rod(p, q, 0.0024, "linen", 5)
    first = len(m.vertices)
    paw(m, (0, cy, 0), 0.19, "logo")
    for j in range(first, len(m.vertices)):
        p, n, uv, t = m.vertices[j]
        x, y, z = p
        a = pi / 6
        rot = np.array([[cos(a), 0, sin(a)], [0, 1, 0], [-sin(a), 0, cos(a)]])
        painted = np.array([x, y, z - math.sqrt(max(0, r * r - x * x - (y - cy) ** 2)) - 0.001])
        m.vertices[j] = (rot @ painted, rot @ n, uv, t)


def console(m):
    m.box((0, 0.091, 0.092), (0.67, 0.159, 0.45), "console", 0.031, 0.016)
    m.box((0, 0.042, 0.093), (0.65, 0.055, 0.436), "consoleedge", 0.026)
    m.revolve(
        0, 0.112, [(0.169, 0), (0.169, 0.196), (0.179, 0.198), (0.19, 0.19), (0.19, 0)], "consoleedge", 36
    )
    m.revolve(0, 0.113, [(0.187, 0), (0.188, 0.186), (0.195, 0.182), (0.195, 0)], "console", 40)
    for x in [-0.207, 0.207]:
        m.box((x, 0.171, 0.09), (0.006, 0.003, 0.405), "consoleedge", 0.001)
    for x, z, rad in [(-0.257, -0.033, 0.034), (-0.257, 0.055, 0.022), (0.257, -0.033, 0.034)]:
        m.revolve(
            x,
            z,
            [(0.168, 0), (0.169, rad), (0.178, rad), (0.18, rad * 0.88), (0.18, 0)],
            "consoleedge",
            18,
        )
    for x in [-0.337, 0.337]:
        for i in range(12):
            m.box((x, 0.095, -0.054 + i * 0.025), (0.003, 0.065, 0.009), "gunmetal", 0.002)
    for x in [-0.132, 0.131]:
        m.box((x, 0.083, -0.134), (0.098, 0.039, 0.012), "rubber", 0.006)
    for x in [-0.21, 0.05, 0.19]:
        m.box((x, 0.088, 0.319), (0.076, 0.034, 0.009), "gunmetal", 0.004)
    for x in [-0.244, 0.244]:
        for z in [-0.066, 0.257]:
            m.box((x, 0.014, z), (0.082, 0.028, 0.056), "rubber", 0.005)
    m.box((0, 0.069, -0.379), (0.381, 0.075, 0.121), "console", 0.049, 0.018)
    for side in [-1, 1]:
        x = side * 0.148
        m.blob((x, 0.071, -0.397), (0.094, 0.05, 0.089), "console", 16, 8)
        m.rod((x, 0.066, -0.396), (side * 0.193, 0.048, -0.502), 0.077, "console", 16, 0.045)
        m.blob((side * 0.193, 0.048, -0.502), (0.047, 0.04, 0.055), "console", 12, 7)
    m.box((-0.147, 0.123, -0.393), (0.072, 0.009, 0.026), "gunmetal", 0.004)
    m.box((-0.147, 0.122, -0.393), (0.025, 0.009, 0.074), "gunmetal", 0.004)
    for i, mat in enumerate(["sage", "rust", "denim", "gunmetal"]):
        a = i * pi / 2
        m.blob(
            (0.145 + 0.039 * cos(a), 0.123, -0.394 + 0.038 * sin(a)), (0.016, 0.007, 0.016), mat, 10, 5
        )
    for x in [-0.026, 0.025]:
        m.box((x, 0.112, -0.376), (0.029, 0.009, 0.014), "gunmetal", 0.004)
    m.path(
        [
            (-0.131, 0.081, -0.136),
            (-0.13, 0.062, -0.173),
            (-0.10, 0.021, -0.216),
            (-0.027, 0.018, -0.238),
            (0, 0.043, -0.287),
            (0, 0.071, -0.324),
        ],
        0.008,
        "rubber",
        8,
    )


def treat(m):
    m.art("treat label", [(103, 105), (104, 158), (210, 154), (215, 116)])
    m.art("pouch base", [(99, 217), (99, 240), (207, 253), (208, 234)])
    # An extruded silhouette pinches inward at the sealed neck but stands on a box gusset.
    levels = [
        (0, 0.43, 0.17),
        (0.05, 0.48, 0.185),
        (0.126, 0.48, 0.177),
        (0.41, 0.452, 0.13),
        (0.59, 0.453, 0.092),
        (0.645, 0.46, 0.048),
    ]
    profiles = []
    for y, w, d in levels:
        shape = ring(w, d, 0.028, 3)
        profiles.append(np.column_stack((shape[:, 0], np.full(len(shape), y), shape[:, 1])))
    m.loft(profiles[:3], "goldwrap")
    for k in range(2, len(profiles) - 1):
        a, b = profiles[k : k + 2]
        for i in range(len(a)):
            j = (i + 1) % len(a)
            mat = "glass" if k == 2 and (a[i, 2] + a[j, 2]) / 2 < -0.065 else "sand"
            m.face([a[i], b[i], b[j], a[j]], mat)
    for y, wide in [(0.594, 0.453), (0.62, 0.457)]:
        m.box((0, y, 0), (wide, 0.015, 0.101), "goldwrap", 0.009)
    # The die-cut handle has a true opening. Matching front/back surfaces and inner walls.
    outer = ring(0.46, 0.127, 0.014, 6)
    inner = ring(0.111, 0.031, 0.015, 6)
    for i in range(len(outer)):
        j = (i + 1) % len(outer)
        pairs = []
        for shape, z in [(outer, -0.02), (inner, -0.02), (outer, 0.02), (inner, 0.02)]:
            pairs.append([(shape[k, 0], 0.69 + shape[k, 1], z) for k in (i, j)])
        of, inf, ob, inb = pairs
        for a, b, normal in [(of, inf, [0, 0, -1]), (ob, inb, [0, 0, 1])]:
            m.face([a[0], a[1], b[1], b[0]], "goldwrap", normal)
        m.face([of[0], ob[0], ob[1], of[1]], "sand", [outer[i, 0], outer[i, 1], 0])
        m.face([inf[0], inb[0], inb[1], inf[1]], "sand", [-inner[i, 0], -inner[i, 1], 0])
    m.face(
        [
            (-0.196, 0.405, -0.066),
            (0.196, 0.405, -0.066),
            (0.203, 0.585, -0.048),
            (-0.203, 0.585, -0.048),
        ],
        "treat label",
        [0, 0, -1],
        [(0, 0), (1, 0), (1, 1), (0, 1)],
    )
    m.face(
        [(-0.204, 0.012, -0.087), (0.204, 0.012, -0.087), (0.213, 0.121, -0.09), (-0.213, 0.121, -0.09)],
        "pouch base",
        [0, 0, -1],
        [(0, 0), (1, 0), (1, 1), (0, 1)],
    )
    for i, (x, y, a) in enumerate(
        [(-0.10, 0.232, 0.36), (0.04, 0.207, -0.48), (0.068, 0.319, 0.39), (-0.086, 0.327, -0.46)]
    ):
        dx = 0.051 * cos(a)
        dy = 0.051 * sin(a)
        m.rod((x - dx, y - dy, -0.044), (x + dx, y + dy, -0.044), 0.024, "crust", 12)
        for s in [-1, 1]:
            for t in [-1, 1]:
                m.blob(
                    (x + s * dx - t * 0.013 * sin(a), y + s * dy + t * 0.013 * cos(a), -0.046),
                    (0.029, 0.024, 0.020),
                    "crust",
                    10,
                    5,
                )
    for sign in [-1, 1]:
        points = [
            (sign * 0.215, 0.018, 0),
            (sign * 0.238, 0.09, 0),
            (sign * 0.225, 0.36, 0),
            (sign * 0.219, 0.582, 0),
        ]
        m.path(points, 0.003, "goldwrap", 5)
    m.box((0, 0.363, 0.077), (0.012, 0.461, 0.009), "goldwrap", 0.004)


def fish(m):
    m.decals["carp skin"] = m.concept
    # Trace successive cross sections from mouth to tail. Both flanks use the same anatomical landmarks.
    sections = [
        (30, 176, 185, 0.004),
        (36, 166, 190, 0.027),
        (53, 152, 198, 0.054),
        (78, 141, 200, 0.082),
        (102, 134, 201, 0.099),
        (131, 129, 200, 0.106),
        (153, 127, 198, 0.102),
        (181, 132, 189, 0.085),
        (206, 140, 178, 0.057),
        (224, 141, 168, 0.033),
        (241, 133, 167, 0.019),
        (251, 128, 166, 0.004),
    ]

    def coord(x, y, z):
        return np.array([(x - 155) / 250, (215 - y) / 250, z])

    def uv(x, y):
        return (x / 312, 1 - y / 312)

    first = len(m.vertices)
    for (x, a, b, r), (xx, c, d, rr) in zip(sections, sections[1:]):
        for j in range(32):
            pts = []
            tex = []
            for xx0, t, bot, rad, jj in [
                (x, a, b, r, j),
                (xx, c, d, rr, j),
                (xx, c, d, rr, j + 1),
                (x, a, b, r, j + 1),
            ]:
                angle = TAU * jj / 32
                y = (t + bot) / 2 + (bot - t) * cos(angle) / 2
                z = rad * sin(angle)
                pts.append(coord(xx0, y, z))
                tex.append(uv(xx0, y))
            ang = TAU * (j + 0.5) / 32
            m.face(pts, "carp skin", [0, -cos(ang), sin(ang)], tex)
    m.soften(first, 55)
    for x, top, bot, r in [sections[0], sections[-1]]:
        for j in range(32):
            t = TAU * j / 32
            tt = TAU * (j + 1) / 32
            pts = [
                (x, (top + bot) / 2, 0),
                (x, (top + bot) / 2 + (bot - top) * cos(t) / 2, r * sin(t)),
                (x, (top + bot) / 2 + (bot - top) * cos(tt) / 2, r * sin(tt)),
            ]
            m.face(
                [coord(*p) for p in pts],
                "carp skin",
                [(-1 if x < 100 else 1), 0, 0],
                [uv(p[0], p[1]) for p in pts],
            )

    def fin(outline, z0=0, z1=0.012):
        mid = np.array(outline).mean(0)
        for sign in [-1, 1]:
            center = (mid[0], mid[1], z0 + sign * z1)
            for i, p in enumerate(outline):
                q = outline[(i + 1) % len(outline)]
                m.face(
                    [coord(*center), coord(*p, z0), coord(*q, z0)],
                    "carp skin",
                    [0, 0, sign],
                    [uv(*mid), uv(*p), uv(*q)],
                )

    fin([(136, 133), (152, 116), (171, 104), (174, 104), (180, 121), (187, 133)])
    fin(
        [
            (222, 149),
            (250, 132),
            (273, 117),
            (283, 115),
            (279, 133),
            (271, 151),
            (280, 170),
            (284, 185),
            (273, 184),
            (245, 174),
            (224, 162),
        ]
    )
    fin([(164, 192), (183, 186), (202, 181), (202, 207), (190, 207)])
    for sign in [-1, 1]:
        root = coord(100, 185, sign * 0.055)
        fan = [
            (96, 183, 0.050),
            (107, 185, 0.064),
            (130, 198, 0.096),
            (146, 216, 0.118),
            (131, 212, 0.102),
            (108, 199, 0.065),
        ]

        def pectoral(x, y, z):
            if sign > 0:
                # The fin on the supporting flank folds back along the belly.
                return coord(x, 183 + (y - 183) * 0.24, min(z, 0.078))
            return coord(x, y, -z)

        for i, (x, y, z) in enumerate(fan):
            xx, yy, zz = fan[(i + 1) % len(fan)]
            m.skin(
                [root, pectoral(x, y, z), pectoral(xx, yy, zz)],
                "carp skin",
                [0, 0, sign],
                [uv(100, 185), uv(x, y), uv(xx, yy)],
            )
        m.blob((-0.382, 0.154, sign * 0.058), (0.018, 0.018, 0.007), "brass", 12, 7)
        m.blob((-0.382, 0.155, sign * 0.064), (0.011, 0.012, 0.005), "rubber", 10, 6)
    # The merchandised fish rests on one flank; both pectoral fins grow out of the body.
    a = math.radians(42)
    rot = np.array([[1, 0, 0], [0, cos(a), -sin(a)], [0, sin(a), cos(a)]])
    m.vertices = [(rot @ pt, rot @ n, uv, t) for pt, n, uv, t in m.vertices]


def speaker(m):
    m.art("speaker trim", [(134, 230), (134, 252), (225, 228), (225, 207)])
    m.box((0, 0.504, 0), (0.538, 0.933, 0.45), "oak", 0.033, 0.015)
    for x in [-0.2, 0.2]:
        for z in [-0.157, 0.157]:
            m.revolve(x, z, [(0, 0), (0, 0.04), (0.045, 0.044), (0.047, 0)], "rubber", 14)
    m.box((0, 0.514, -0.222), (0.48, 0.844, 0.019), "iron", 0.009)
    rectangle(m, -0.234, 0.234, 0.094, 0.234, -0.234, "speaker trim")
    for x in [-0.204, 0.204]:
        for y in [0.266, 0.89]:
            m.blob((x, y, -0.235), (0.009, 0.009, 0.004), "rubber", 8, 4)
    for y, r in [(0.711, 0.079), (0.427, 0.153)]:
        # Concentric rubber roll, recessed cone and central dust cap.
        for rad, depth, mat in [
            (r, 0.008, "rubber"),
            (r * 0.9, 0.012, "gunmetal"),
            (r * 0.73, 0.015, "iron"),
            (r * 0.39, 0.018, "gunmetal"),
        ]:
            m.rod((0, y, -0.233 - depth + 0.004), (0, y, -0.233 - depth), rad, mat, 32)
        m.blob((0, y, -0.253), (r * 0.30, r * 0.30, r * 0.18), "iron", 20, 9)
    m.rod((0.123, 0.176, -0.234), (0.123, 0.176, -0.266), 0.045, "brass", 20)
    m.box((0, 0.43, 0.229), (0.354, 0.47, 0.013), "coalwood", 0.008)
    for x in [-0.071, 0.071]:
        m.rod((x, 0.321, 0.235), (x, 0.321, 0.248), 0.021, "gunmetal", 12)
    m.rod((0, 0.592, 0.234), (0, 0.592, 0.243), 0.059, "rubber", 20)


def pork(m):
    m.art("marbling", [(68, 137), (122, 169), (245, 110), (197, 80)])
    m.art("cut long", [(125, 175), (125, 211), (244, 157), (245, 119)])
    m.art("cut end", [(68, 141), (68, 176), (117, 210), (117, 171)])
    layers = []
    for y, w, d in [
        (0, 0.864, 0.488),
        (0.019, 0.888, 0.506),
        (0.113, 1, 0.593),
        (0.125, 0.986, 0.579),
        (0.029, 0.855, 0.475),
    ]:
        path = ring(w, d, 0.035, 3)
        layers.append(np.column_stack((path[:, 0], np.full(len(path), y), path[:, 1])))
    for k, (a, b) in enumerate(zip(layers, layers[1:])):
        for i in range(len(a)):
            j = (i + 1) % len(a)
            p = [a[i], b[i], b[j], a[j]]
            n = A(p).mean(0)
            n[1] = 0.15 if k >= 2 else -0.15
            if k == 3:
                n[[0, 2]] *= -1
            m.face(p, "paper", n)
    m.box((0, 0.025, 0), (0.87, 0.035, 0.483), "paper", 0.015)
    profiles = [
        (0.038, 0.783, 0.435, "fat"),
        (0.068, 0.799, 0.448, "flesh"),
        (0.105, 0.804, 0.454, "fat"),
        (0.148, 0.801, 0.448, "flesh"),
        (0.189, 0.80, 0.449, "fat"),
        (0.215, 0.793, 0.444, "flesh"),
        (0.274, 0.78, 0.434, "flesh"),
    ]
    pathlist = []
    for y, w, d, _ in profiles:
        path = ring(w, d, 0.022, 4)
        pathlist.append(np.array([(x, y + 0.007 * sin(13 * x + z * 9), z) for x, z in path]))
    for k, (lo, hi) in enumerate(zip(pathlist, pathlist[1:])):
        for i in range(len(lo)):
            j = (i + 1) % len(lo)
            p = [lo[i], hi[i], hi[j], lo[j]]
            c = A(p).mean(0)
            long = abs(c[2]) > 0.21
            tex = [
                ((v[0] + 0.40) / 0.80 if long else (v[2] + 0.228) / 0.456, (v[1] - 0.038) / 0.236)
                for v in p
            ]
            m.face(p, "cut long" if long else "cut end", [c[0], 0, c[2]], np.clip(tex, 0, 1))
    loop = pathlist[-1]
    for i in range(len(loop)):
        j = (i + 1) % len(loop)
        p = [np.array([0, 0.278, 0]), loop[i], loop[j]]
        m.face(p, "marbling", [0, 1, 0], [(v[0] / 0.80 + 0.5, v[2] / 0.455 + 0.5) for v in p])


def courier(m):
    for side in [-1, 1]:
        x = side * 0.061
        m.box((x, 0.039, -0.018), (0.091, 0.075, 0.122), "coalwood", 0.013)
        m.box((x, 0.118, 0), (0.071, 0.116, 0.072), "brass", 0.008)
    profiles = []
    for y, w, d in [
        (0.134, 0.252, 0.17),
        (0.151, 0.25, 0.167),
        (0.327, 0.191, 0.135),
        (0.355, 0.186, 0.123),
    ]:
        path = ring(w, d, 0.029, 3)
        profiles.append(np.column_stack((path[:, 0], np.full(len(path), y), path[:, 1])))
    m.loft(profiles, "botsuit")
    m.box((0, 0.349, 0), (0.099, 0.052, 0.10), "brass", 0.008)
    m.box((-0.01, 0.443, 0), (0.254, 0.181, 0.182), "shell", 0.031, 0.016, -5)
    m.box((-0.008, 0.453, -0.094), (0.204, 0.133, 0.018), "gunmetal", 0.013, 0.007, -5)
    for x in [-0.060, 0.043]:
        m.box((x, 0.461, -0.105), (0.023, 0.049, 0.008), "amber", 0.005)
    for x in [-0.146, 0.125]:
        m.rod((x, 0.442, 0), (x + math.copysign(0.02, x), 0.442, 0), 0.055, "sage", 16)
    m.box((-0.025, 0.547, 0.003), (0.282, 0.079, 0.194), "botsuit", 0.033, 0.018, -5)
    m.box((-0.016, 0.537, -0.076), (0.305, 0.022, 0.153), "brass", 0.03, 0.009, -7)
    shoulders = [(-0.115, 0.306, 0), (0.107, 0.315, 0)]
    elbows = [(-0.145, 0.218, -0.021), (0.17, 0.271, -0.024)]
    hands = [(-0.144, 0.193, -0.063), (0.219, 0.308, -0.053)]
    for a, b, c in zip(shoulders, elbows, hands):
        m.rod(a, b, 0.044, "botsuit", 12, 0.033)
        m.blob(b, (0.038, 0.035, 0.035), "brass", 12, 6)
        m.rod(b, c, 0.027, "brass", 10)
        m.blob(c, (0.036, 0.031, 0.032), "gunmetal", 12, 6)
    m.box((-0.14, 0.183, -0.073), (0.142, 0.144, 0.096), "walnut", 0.015, 0.008)
    m.box((-0.14, 0.210, -0.121), (0.146, 0.069, 0.013), "oak", 0.008)
    m.box((-0.14, 0.194, -0.131), (0.019, 0.035, 0.009), "brass", 0.003)
    for i in range(9):
        t0, t1 = i / 9, (i + 1) / 9

        def strap(t, w):
            return (0.093 - 0.232 * t + w, 0.346 - 0.147 * t, -0.072 - 0.044 * t)

        m.skin(
            [strap(t0, -0.013), strap(t1, -0.013), strap(t1, 0.013), strap(t0, 0.013)],
            "honey",
            [0, 0, -1],
        )
    m.box((0.251, 0.355, -0.069), (0.118, 0.094, 0.015), "cream", 0.003)
    m.path([(0.195, 0.395, -0.078), (0.25, 0.352, -0.079), (0.308, 0.395, -0.078)], 0.0025, "brass", 5)
    m.blob((0.251, 0.35, -0.081), (0.012, 0.012, 0.004), "rust", 9, 5)
    canopy = np.array([-0.018, 0.766, 0.012])
    top = canopy + [0, 0.035, 0]
    m.rod((0.233, 0.229, -0.044), top, 0.011, "walnut", 10)

    def umbrella(a, r):
        return canopy + np.array(
            [r * cos(a), 0.026 - 0.42 * r + 0.30 * r * cos(a) - 0.28 * r * sin(a), r * sin(a)]
        )

    rng = np.random.default_rng(101)
    for i in range(14):
        a = i * TAU / 14
        b = (i + 1) * TAU / 14
        strips = [0.019, 0.13, 0.25, 0.32]
        m.rod(umbrella(a, 0.012), umbrella(a, 0.326), 0.004, "walnut", 6)
        for lo, hi in zip(strips, strips[1:]):
            for j in range(3):
                u = a + (b - a) * j / 3
                v = a + (b - a) * (j + 1) / 3
                pts = [umbrella(u, lo), umbrella(v, lo), umbrella(v, hi), umbrella(u, hi)]
                for k, theta in enumerate([u, v, v, u]):
                    pts[k][1] += 0.009 * sin((theta - a) / (b - a) * pi)
                m.skin(pts, "parasol", [0, 1, 0])
        if i % 3 != 0:
            ang = (a + b) / 2
            rad = 0.22 + 0.055 * rng.random()
            c = umbrella(ang, rad) + [0, 0.01, 0]
            for j in range(5):
                t = TAU * j / 5
                dx = 0.015 * cos(t)
                dz = 0.015 * sin(t)
                m.blob(
                    c + [dx, -0.42 * (dx * cos(ang) + dz * sin(ang)) + 0.30 * dx - 0.28 * dz, dz],
                    (0.011, 0.003, 0.008),
                    "flower",
                    6,
                    4,
                )
    m.blob(top, (0.021, 0.021, 0.021), "brass", 12, 7)


BUILDERS = {
    34: ("curtain", curtain),
    36: ("plant", plant),
    38: ("sofa", sofa),
    44: ("shop_poster", poster),
    68: ("produce_veg", cabbage),
    71: ("produce_pork", pork),
    83: ("produce_fish_silver_carp", fish),
    92: ("fast_burger", burger),
    101: ("model_rainbot_courier", courier),
    106: ("model_garden_greenhouse", greenhouse),
    108: ("model_starlight_rover", rover),
    109: ("model_starlight_tower", tower),
    141: ("pet_treat", treat),
    143: ("pet_ball", soft_ball),
    148: ("pet_mid_bowl", slow_bowl),
    180: ("oldmarket_speaker", speaker),
    191: ("used_4", ding),
    193: ("used_6", console),
}

from kitchen_catalog_models import BUILDERS as KITCHEN_AND_SHELF
from catalogue_structure import BUILDERS as STRUCTURAL_REPAIRS
from harbor_miniatures import BUILDERS as HARBOR, pose
from rain_alley_miniatures import nightwatch, workshop

BUILDERS.update(KITCHEN_AND_SHELF)
BUILDERS.update(STRUCTURAL_REPAIRS)
BUILDERS.update(HARBOR)


def courier_in_display_pose(model):
    courier(model)
    # Domed fabric cap, with the bill and mail strap still visible below the canopy.
    model.blob((-0.019, 0.548, 0.012), (0.130, 0.049, 0.093), "botsuit", 20, 8)
    pose(model, -23)


def repairer_in_display_pose(model):
    mechanic(model)
    pose(model, -26)


mechanic = BUILDERS[102][1]
BUILDERS.update(
    {
        101: ("model_rainbot_courier", courier_in_display_pose),
        102: ("model_rainbot_repairer", repairer_in_display_pose),
        103: ("model_rainbot_nightwatch", nightwatch),
        111: ("model_rainbot_workshop", lambda model: workshop(model, mechanic)),
    }
)


def miniature_surfaces(model):
    # Warm, worn paint and canvas weave from the corresponding painted concept.
    for mat in model.materials:
        if mat in model.decals or mat in {"glass", "cabinglass", "rubber"}:
            continue
        model.grain(mat, [(124, 132), (121, 174), (162, 167), (165, 128)], 0.74)
        tile = np.asarray(model.decals[mat], dtype=float)
        yy, xx = np.mgrid[:256, :256]
        edge = np.minimum.reduce([xx, yy, 255 - xx, 255 - yy])
        patina = 13 * np.exp(-edge / 7) - 5 * np.exp(-(((edge - 13) / 8) ** 2))
        model.decals[mat] = Image.fromarray(
            np.uint8(np.clip(tile + patina[:, :, None], 0, 255))
        )


if __name__ == "__main__":
    for number in [int(arg) for arg in sys.argv[1:]] or BUILDERS:
        key, build = BUILDERS[number]
        model = Prop(number)
        build(model)
        if number in {98, 99, 100, 101, 102, 103, 110, 111}:
            miniature_surfaces(model)
        model.finish(key)
        print(f"{number:03} {key}: {len(model.faces)} triangles", flush=True)
