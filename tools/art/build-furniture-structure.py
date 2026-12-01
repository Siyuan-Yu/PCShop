"""Build the repaired furniture meshes in the project's .pcmodel format (Python, NumPy, Pillow)."""

import math

import numpy as np

from scene_prop_mesh import Model, ring


def square_legs(m, width, depth, height, thickness, mat, feet=False):
    for side in (-1, 1):
        for end in (-1, 1):
            x, z = side * width / 2, end * depth / 2
            m.box((x, height / 2, z), (thickness, height, thickness), mat, 0.005)
            if feet:
                m.box((x, 0.018, z), (thickness + 0.004, 0.036, thickness + 0.004), "rubber", 0.005)


def bowl(m, x, y, z, radius, height, material):
    m.revolve(
        x,
        z,
        [
            (y, 0),
            (y, 0.46 * radius),
            (y + 0.12 * height, 0.59 * radius),
            (y + 0.55 * height, 0.87 * radius),
            (y + height, radius),
            (y + height, radius * 0.91),
            (y + 0.52 * height, radius * 0.76),
            (y + 0.19 * height, radius * 0.42),
            (y + 0.17 * height, 0),
        ],
        material,
    )


def folding_table(m):
    # Each end has two crossing steel struts, a hinge pin, and four separate rubber feet in total.
    for x in (-0.461, 0.461):
        for sign in (-1, 1):
            offset = 0.014 * sign
            start = np.array((x + offset, 0.014, sign * 0.263))
            end = np.array((x + offset, 0.615, -sign * 0.21))
            m.rod(start, end, 0.019, "olive", 12)
            m.rod(start, start + 0.085 * (end - start), 0.023, "rubber")
        m.rod((x - 0.031, 0.345, 0), (x + 0.031, 0.345, 0), 0.026, "nickel", 16)
    for z in (-0.18, 0.18):
        m.rod((-0.48, 0.606, z), (0.48, 0.606, z), 0.016, "olive")
    m.box((0, 0.63, 0), (1.2, 0.049, 0.60), "honey", 0.043, 0.009)
    x, z = -0.283, 0.037
    m.revolve(
        x,
        z,
        [
            (0.655, 0),
            (0.655, 0.13),
            (0.666, 0.157),
            (0.69, 0.164),
            (0.874, 0.165),
            (0.895, 0.158),
            (0.903, 0.145),
            (0.904, 0),
        ],
        "cream",
    )
    m.revolve(x, z, [(0.68, 0.161), (0.687, 0.165), (0.7, 0.165)], "olive")
    m.revolve(x, z, [(0.875, 0.161), (0.883, 0.17), (0.893, 0.168), (0.896, 0.155)], "olive")
    m.revolve(x, z, [(0.893, 0.155), (0.905, 0.157), (0.926, 0.137), (0.934, 0.09), (0.935, 0)], "cream")
    m.box((x, 0.78, z - 0.164), (0.083, 0.095, 0.014), "iron", 0.013)
    m.box((x, 0.794, z - 0.174), (0.038, 0.011, 0.005), "orange", 0.003)
    m.box((x, 0.764, z - 0.174), (0.047, 0.019, 0.007), "nickel", 0.003)
    for dx in (-0.056, 0.056):
        m.rod((x + dx, 0.924, z), (x + dx * 0.88, 0.956, z), 0.011, "olive")
    m.rod((x - 0.051, 0.956, z), (x + 0.051, 0.956, z), 0.012, "olive")
    bowl(m, 0.115, 0.655, -0.066, 0.091, 0.069, "white")
    m.revolve(0.115, -0.066, [(0.687, 0.078), (0.693, 0.081)], "cup")
    x, z = 0.385, 0.035
    m.revolve(
        x,
        z,
        [
            (0.655, 0),
            (0.655, 0.054),
            (0.66, 0.064),
            (0.779, 0.067),
            (0.782, 0.063),
            (0.778, 0.059),
            (0.67, 0.056),
            (0.669, 0),
        ],
        "cup",
        36,
    )
    pts = [
        (x + 0.055, 0.761, z),
        (x + 0.091, 0.762, z),
        (x + 0.103, 0.746, z),
        (x + 0.103, 0.71, z),
        (x + 0.094, 0.696, z),
        (x + 0.059, 0.697, z),
    ]
    for a, b in zip(pts, pts[1:]):
        m.rod(a, b, 0.009, "cup")


def stool(m):
    # A single moulded shell. Each wall follows the arch down to two feet;
    # the handle, arches and interior are holes from every viewing direction.
    path = ring(0.312, 0.307, 0.039, 7)
    points = []
    for i, start in enumerate(path):
        end = path[(i + 1) % len(path)]
        steps = max(1, math.ceil(np.linalg.norm(end - start) / 0.009))
        points.extend(start + (end - start) * j / steps for j in range(steps))
    path = np.array(points)
    lower = []
    for x, z in path:
        along = min(abs(x), abs(z))
        if along < 0.086:
            h = 0.309 - 0.007 * (along / 0.086) ** 2
        elif along < 0.11:
            h = 0.302 - 0.025 * ((along - 0.086) / 0.024) ** 2
        elif along < 0.118:
            h = 0.277 * (0.118 - along) / 0.008
        else:
            h = 0.001
        lower.append(h)
    lower = np.array(lower)

    def contour(y, inset=0):
        levels = np.broadcast_to(y, len(path))
        scale = 1 + 0.25 * (0.389 - levels) / 0.389 - inset
        return np.column_stack((path[:, 0] * scale, levels, path[:, 1] * scale))

    edge = contour(0.388)
    rim = contour(0.398, 0.022)
    root = contour(lower)
    inside = contour(lower, 0.053)
    inner_top = contour(0.379, 0.056)
    for i in range(len(path)):
        j = (i + 1) % len(path)
        m.face([root[i], edge[i], edge[j], root[j]], "red")
        m.face([edge[i], rim[i], rim[j], edge[j]], "red")
        m.face([inside[j], inner_top[j], inner_top[i], inside[i]], "rededge")
        m.face([root[j], inside[j], inside[i], root[i]], "rededge", [0, -1, 0])
    # Map the outer rounded contour to a rounded slot, keeping continuous top and underside faces.
    slot = path * np.array([0.092 / 0.312, 0.034 / 0.307])
    upper_slot = np.column_stack((slot[:, 0], np.full(len(path), 0.398), slot[:, 1]))
    lower_slot = upper_slot.copy()
    lower_slot[:, 1] = 0.379
    # A shallow rounded bead traces the recessed panel pressed into the seat.
    outer_bead = contour(0.398, 0.23)
    inner_bead = contour(0.396, 0.242)

    def seat_quad(a, b, material, i, j):
        quad = [a[i], a[j], b[j], b[i]]
        m.face(quad, material, [0, 1, 0], [(p[0] / 0.32 + 0.5, p[2] / 0.32 + 0.5) for p in quad])

    for i in range(len(path)):
        j = (i + 1) % len(path)
        seat_quad(rim, outer_bead, "red", i, j)
        seat_quad(outer_bead, inner_bead, "rededge", i, j)
        seat_quad(inner_bead, upper_slot, "red", i, j)
        m.face([upper_slot[j], upper_slot[i], lower_slot[i], lower_slot[j]], "rededge")
        m.face([inner_top[i], inner_top[j], lower_slot[j], lower_slot[i]], "rededge", [0, -1, 0])
    for side in (-1, 1):
        m.box((side * 0.18, 0.058, 0), (0.017, 0.037, 0.291), "red", 0.007)
    m.soften(0, 38)


def timber_bed(m, kind):
    width, depth, h = {
        "bed_board": (2.0, 1.0, 0.70),
        "bed_spring": (2.0, 1.1, 0.82),
        "bed_good": (2.1, 1.3, 0.91),
    }[kind]
    if kind == "bed_board":
        square_legs(m, width - 0.13, depth - 0.12, 0.36, 0.057, "coalwood")
        m.box((0, 0.348, 0), (width, 0.077, depth), "walnut", 0.022, 0.009)
        m.box((0, 0.391, 0), (width - 0.036, 0.026, depth - 0.036), "honey", 0.02)
        m.box((-width * 0.48, 0.481, 0), (0.067, 0.438, depth), "walnut", 0.023, 0.01)
        m.box((-width * 0.50, 0.487, 0), (0.014, 0.419, depth - 0.018), "coalwood", 0.01)
        m.box((0.037, 0.425, 0), (width - 0.14, 0.054, depth - 0.039), "linen", 0.036, 0.015)
        m.box((0.451, 0.471, 0.006), (1.01, 0.058, depth - 0.061), "blanket", 0.051, 0.016)
        return
    spring = kind == "bed_spring"
    surface = 0.58 if spring else 0.64
    square_legs(m, width - 0.145, depth - 0.15, 0.202, 0.091, "walnut")
    m.box((0, 0.185, 0), (width, 0.211, depth), "walnut", 0.021, 0.01)
    m.box((0, 0.291, 0), (width - 0.018, 0.032, depth - 0.012), "honey", 0.014)
    m.box((-width * 0.482, (h + 0.051) / 2, 0), (0.075, h - 0.051, depth), "walnut", 0.023, 0.01)
    mx = 0.031
    mw = width - 0.105
    md = depth - 0.054
    m.box(
        (mx, (surface + 0.303) / 2, 0),
        (mw, surface - 0.303, md),
        "bluequilt" if spring else "teal",
        0.073,
        0.029,
    )
    for level in (0.322, surface - 0.017):
        m.box(
            (mx, level, 0), (mw + 0.007, 0.014, md + 0.009), "piping" if spring else "teal", 0.069, 0.004
        )
    if spring:
        for i in range(6):
            for j in range(3):
                m.revolve(
                    -0.72 + i * 0.276,
                    -0.332 + j * 0.32,
                    [(surface, 0.011), (surface + 0.002, 0.009), (surface + 0.002, 0)],
                    "denim",
                    10,
                )
    # The separate pillow has a narrower crown and side seam instead of a rectangular block.
    first = len(m.vertices)
    loops = []
    for y, w, d in [
        (0, 0.283, 0.53),
        (0.02, 0.351, 0.611),
        (0.043, 0.369, 0.622),
        (0.064, 0.354, 0.609),
        (0.083, 0.327, 0.59),
        (0.093, 0.289, 0.544),
        (0.101, 0.221, 0.44),
        (0.108, 0.132, 0.31),
    ]:
        outline = ring(w, d, 0.064, 6)
        loops.append(
            np.column_stack(
                (width * 0.333 + outline[:, 0], np.full(len(outline), surface + y), outline[:, 1])
            )
        )
    m.loft(loops, "cotton")
    m.soften(first, 58)


def desk(m):
    square_legs(m, 1.103, 0.511, 0.716, 0.044, "iron", True)
    m.box((0, 0.708, 0), (1.142, 0.045, 0.54), "walnut", 0.009)
    m.box((0, 0.749, 0), (1.20, 0.052, 0.6), "oak", 0.026, 0.008)
    m.box((0.043, 0.788, 0.023), (0.43, 0.026, 0.285), "laptop", 0.012)
    for row in range(4):
        for col in range(12):
            m.box(
                (-0.119 + col * 0.029, 0.803, 0.014 + row * 0.025),
                (0.022, 0.004, 0.018),
                "key",
                0.003,
                0.001,
            )
    m.box((0.043, 0.804, -0.064), (0.115, 0.003, 0.049), "gunmetal", 0.005, 0.001)
    m.rod((-0.155, 0.803, 0.155), (0.242, 0.803, 0.155), 0.012, "iron")
    angle = 13
    m.box((0.043, 0.938, 0.184), (0.429, 0.279, 0.016), "key", 0.012, 0.004, angle)
    m.box((0.043, 0.939, 0.174), (0.397, 0.245, 0.004), "screen", 0.005, 0.001, angle)


def sofa(m):
    square_legs(m, 1.48, 0.66, 0.562, 0.084, "oak")
    for x in (-0.738, 0.738):
        m.box((x, 0.585, 0), (0.113, 0.074, 0.8), "honey", 0.032, 0.015)
        m.box((x, 0.248, 0), (0.069, 0.082, 0.68), "oak", 0.011)
    for z in (-0.326, 0.326):
        m.box((0, 0.22, z), (1.49, 0.082, 0.064), "oak", 0.008)
    for x in (-0.347, 0.347):
        first = len(m.vertices)
        m.box((x, 0.351, -0.057), (0.683, 0.201, 0.618), "denim", 0.07, 0.045)
        m.box((x, 0.351, -0.057), (0.686, 0.006, 0.621), "denim", 0.068, 0.003)
        m.box((x, 0.605, 0.267), (0.684, 0.513, 0.149), "denim", 0.069, 0.045, 9)
        m.soften(first, 54)


def aircon(m):
    # Two extruded profiles leave an actual recessed outlet below the front shell.
    def panel(x0, x1, profile, mat):
        left = [(x0, y, z) for y, z in profile]
        right = [(x1, y, z) for y, z in profile]
        c = np.mean(profile, axis=0)
        for i in range(len(profile)):
            j = (i + 1) % len(profile)
            normal = np.array(
                [
                    0,
                    (profile[i][0] + profile[j][0]) / 2 - c[0],
                    (profile[i][1] + profile[j][1]) / 2 - c[1],
                ]
            )
            m.face([left[i], right[i], right[j], left[j]], mat, normal)
            m.face([(x0, *c), left[i], left[j]], mat, [-1, 0, 0])
            m.face([(x1, *c), right[j], right[i]], mat, [1, 0, 0])

    outer = [
        (0.04, 0.146),
        (0.012, 0.09),
        (0.012, -0.107),
        (0.054, -0.164),
        (0.102, -0.174),
        (0.321, -0.174),
        (0.371, -0.121),
        (0.38, -0.086),
        (0.38, 0.12),
        (0.348, 0.15),
    ]
    face = [
        (0.091, -0.122),
        (0.106, -0.175),
        (0.323, -0.175),
        (0.372, -0.120),
        (0.38, -0.086),
        (0.38, 0.121),
        (0.345, 0.15),
        (0.05, 0.15),
        (0.032, 0.067),
        (0.055, -0.115),
    ]
    panel(-0.65, 0.65, face, "enamel")
    for x in [-0.7, 0.654]:
        panel(x, x + 0.046, outer, "white")
    m.box((0, 0.06, -0.116), (1.304, 0.082, 0.028), "iron", 0.007)
    m.box((0, 0.034, -0.139), (1.30, 0.012, 0.075), "steel", 0.006, 0.003, -13)
    for x in (-0.48, -0.24, 0, 0.24, 0.48):
        m.box((x, 0.060, -0.136), (0.008, 0.048, 0.052), "gunmetal", 0.002)
    m.box((0.552, 0.165, -0.177), (0.085, 0.032, 0.004), "indicator", 0.007, 0.001)


def main():
    builders = {
        "table_cooker": folding_table,
        "stool": stool,
        "desk": desk,
        "shop_sofa": sofa,
        "aircon_large": aircon,
    }
    for key in ("bed_board", "bed_spring", "bed_good"):
        model = Model()
        timber_bed(model, key)
        model.save(key)
    for key, build in builders.items():
        model = Model()
        build(model)
        model.save(key)


if __name__ == "__main__":
    main()
