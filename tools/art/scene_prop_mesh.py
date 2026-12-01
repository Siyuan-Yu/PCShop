"""Mesh and UV atlas writer shared by the scene prop generators."""

import io
import math
import struct
from pathlib import Path

import numpy as np
from PIL import Image, ImageColor

ROOT = Path(__file__).resolve().parents[2]
DEST = ROOT / "Assets/Resources/SceneProps"
TILE = 128

# Small hand-painted swatches. Each material gets its own UV island, including the hidden faces.
SWATCHES = {
    "oak": ("#ad7f52", "wood"),
    "walnut": ("#795439", "wood"),
    "endgrain": ("#926845", "wood"),
    "honey": ("#c69762", "wood"),
    "coalwood": ("#4c4842", "wood"),
    "steel": ("#b0a391", "metal"),
    "silver": ("#c2b7a7", "metal"),
    "gunmetal": ("#615b54", "metal"),
    "iron": ("#48443e", "metal"),
    "wok": ("#49443b", "metal"),
    "rubber": ("#34332e", "grain"),
    "nickel": ("#c0b59b", "metal"),
    "orange": ("#d9843d", "grain"),
    "rust": ("#a55339", "metal"),
    "cream": ("#e3d5b6", "glaze"),
    "white": ("#eadfc8", "glaze"),
    "olive": ("#777766", "metal"),
    "cup": ("#527f9b", "glaze"),
    "denim": ("#738897", "cloth"),
    "bluequilt": ("#8198ae", "quilt"),
    "teal": ("#68a39c", "cloth"),
    "linen": ("#d5c7a9", "cloth"),
    "blanket": ("#b47a5b", "quilt"),
    "red": ("#b74f3a", "plastic"),
    "rededge": ("#a64733", "plastic"),
    "laptop": ("#535356", "metal"),
    "screen": ("#55778d", "glaze"),
    "key": ("#3c3c40", "grain"),
    "enamel": ("#ded2b8", "plastic"),
    "cotton": ("#e4d8c2", "pillow"),
    "indicator": ("#92ca81", "glaze"),
    "sage": ("#728055", "metal"),
    "leaf": ("#839754", "grain"),
    "pea": ("#a6aa5d", "grain"),
    "spice": ("#b96336", "grain"),
    "piping": ("#a7b5bd", "cloth"),
}


def swatch(name):
    color, pattern = SWATCHES[name]
    base = np.array(ImageColor.getrgb(color), float)
    rng = np.random.default_rng(17 + list(SWATCHES).index(name))
    y, x = np.mgrid[:TILE, :TILE]
    broad = (
        np.asarray(
            Image.fromarray(rng.integers(50, 200, (9, 9), dtype=np.uint8)).resize(
                (TILE, TILE), Image.Resampling.BICUBIC
            ),
            float,
        )
        / 32
        - 4
    )
    noise = rng.normal(0, 1.1, (TILE, TILE)) + broad
    if pattern == "wood":
        warp = y + 3 * np.sin(x / 56 + y / 24) + 1.6 * np.sin(x / 24 + y / 13)
        noise += 3 * np.sin(warp * 0.9) + 2.1 * np.sin(warp * 0.34) + broad * 1.2
    elif pattern in ("cloth", "quilt", "pillow"):
        noise += 2 * np.sin(x * 2.8) + 2 * np.sin(y * 2.6)
        if pattern == "quilt":
            for diagonal in (x + y, x - y):
                distance = abs((diagonal + 16) % 32 - 16)
                noise -= 8 * np.exp(-(distance**2) / 1.4)
        if pattern == "pillow":
            distance = np.minimum.reduce([x, 127 - x, y, 127 - y])
            noise -= 15 * np.exp(-distance / 9) + 4 * np.sin((x + y) * 0.32) * np.exp(-distance / 22)
    elif pattern == "metal":
        noise += 1.1 * np.sin(y * 1.4) + broad * 0.6
    return Image.fromarray(np.uint8(np.clip(base + noise[:, :, None], 0, 255)))


def ring(width, depth, radius, segments=5):
    """Rounded rectangle in XZ with matching vertex order across bevel profiles."""
    r = min(radius, width * 0.49, depth * 0.49)
    xy = []
    for cx, cz, start in [(1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)]:
        for step in range(segments + 1):
            a = math.radians(start + 90 * step / segments)
            xy.append((cx * (width / 2 - r) + r * math.cos(a), cz * (depth / 2 - r) + r * math.sin(a)))
    return np.array(xy)


class Model:
    def __init__(self):
        self.vertices, self.faces, self.materials = [], [], []

    def face(self, points, material, normal=None, uv=None):
        p = np.asarray(points, dtype=float)
        n = np.cross(p[1] - p[0], p[2] - p[0])
        length = np.linalg.norm(n)
        if length < 1e-11:
            return
        n /= length
        if normal is not None and n @ normal < 0:
            p = p[::-1]
            n = -n
            if uv is not None:
                uv = uv[::-1]
        if uv is None:
            uv = ((0, 0), (0, 1), (1, 1), (1, 0))[: len(p)]
        if material not in self.materials:
            self.materials.append(material)
        tile = self.materials.index(material)
        base = len(self.vertices)
        self.vertices.extend((pos, n, tex, tile) for pos, tex in zip(p, uv))
        self.faces.extend((base, base + i, base + i + 1) for i in range(1, len(p) - 1))

    def loft(self, profiles, material, top=True, bottom=True):
        outline = profiles[len(profiles) // 2]
        perimeter = np.linalg.norm(np.roll(outline, -1, axis=0) - outline, axis=1)
        u = np.r_[0, np.cumsum(perimeter)] / perimeter.sum()
        heights = np.array([profile[:, 1].mean() for profile in profiles])
        v = (heights - heights[0]) / max(0.00001, heights[-1] - heights[0])
        for k, (lo, hi) in enumerate(zip(profiles, profiles[1:])):
            for i in range(len(lo)):
                j = (i + 1) % len(lo)
                self.face(
                    [lo[i], hi[i], hi[j], lo[j]],
                    material,
                    uv=[(u[i], v[k]), (u[i], v[k + 1]), (u[i + 1], v[k + 1]), (u[i + 1], v[k])],
                )
        for loop, enabled, direction in [(profiles[0], bottom, -1), (profiles[-1], top, 1)]:
            if not enabled:
                continue
            center = loop.mean(axis=0)
            coords = loop[:, [0, 2]]
            uv = (coords - coords.min(axis=0)) / np.maximum(np.ptp(coords, axis=0), 0.00001)
            for i in range(len(loop)):
                j = (i + 1) % len(loop)
                self.face(
                    [center, loop[i], loop[j]], material, [0, direction, 0], [(0.5, 0.5), uv[i], uv[j]]
                )

    def box(self, center, size, mat, radius=0.01, bevel=0.004, tilt=0):
        w, h, d = size
        b = min(bevel, h * 0.39, w * 0.18, d * 0.18, radius * 0.8)
        layers = []
        for dy, shrink in [(-h / 2, b), (-h / 2 + b, 0), (h / 2 - b, 0), (h / 2, b)]:
            path = ring(w - 2 * shrink, d - 2 * shrink, max(0.0001, radius - shrink), 3)
            layers.append(np.column_stack((path[:, 0], np.full(len(path), dy), path[:, 1])))
        first = len(self.vertices)
        self.loft(layers, mat)
        theta = math.radians(tilt)
        rot = np.array(
            [[1, 0, 0], [0, math.cos(theta), -math.sin(theta)], [0, math.sin(theta), math.cos(theta)]]
        )
        for i in range(first, len(self.vertices)):
            p, n, uv, t = self.vertices[i]
            self.vertices[i] = (rot @ p + center, rot @ n, uv, t)

    def revolve(self, x, z, profile, mat, count=40):
        # Profile is traced from the underside, up the outside, then down inside open vessels.
        distances = np.linalg.norm(np.diff(profile, axis=0), axis=1)
        v = np.r_[0, np.cumsum(distances)] / distances.sum()
        first = len(self.vertices)
        for k, ((y0, r0), (y1, r1)) in enumerate(zip(profile, profile[1:])):
            for i in range(count):
                a = math.tau * i / count
                b = math.tau * (i + 1) / count

                def point(y, r, angle):
                    return [x + r * math.cos(angle), y, z + r * math.sin(angle)]

                pts = [point(y0, r0, a), point(y1, r1, a), point(y1, r1, b), point(y0, r0, b)]
                uv = [
                    (i / count, v[k]),
                    (i / count, v[k + 1]),
                    ((i + 1) / count, v[k + 1]),
                    ((i + 1) / count, v[k]),
                ]
                if r0 == 0:
                    pts = pts[:3]
                    uv = uv[:3]
                if r1 == 0:
                    pts = [pts[0], pts[1], pts[3]]
                    uv = [uv[0], uv[1], uv[3]]
                self.face(pts, mat, uv=uv)
        self.soften(first, 38)

    def rod(self, start, end, r, mat, segments=12, r2=None):
        a, b = np.array(start), np.array(end)
        axis = b - a
        axis = axis / np.linalg.norm(axis)
        basis = np.eye(3)[np.argmin(abs(axis))]
        u = np.cross(axis, basis)
        u /= np.linalg.norm(u)
        v = np.cross(u, axis)
        directions = [
            u * math.cos(k * math.tau / segments) + v * math.sin(k * math.tau / segments)
            for k in range(segments)
        ]
        for i, t in enumerate(directions):
            s = directions[(i + 1) % segments]
            upper = r if r2 is None else r2
            self.face([a + r * t, b + upper * t, b + upper * s, a + r * s], mat, t + s)
            self.face([a, a + r * s, a + r * t], mat, -axis)
            self.face([b, b + upper * t, b + upper * s], mat, axis)

    def soften(self, first, angle):
        # Average only neighbouring faces at the same point and within the crease angle.
        adjacent = {}
        verts = self.vertices[first:]
        for pos, normal, _, _ in verts:
            key = tuple(np.round(pos, 7))
            adjacent.setdefault(key, {})[tuple(np.round(normal, 6))] = normal
        cutoff = math.cos(math.radians(angle))
        for i, (pos, normal, uv, tile) in enumerate(verts, first):
            neighbors = adjacent[tuple(np.round(pos, 7))].values()
            new = sum(n for n in neighbors if n @ normal >= cutoff)
            self.vertices[i] = (pos, new / np.linalg.norm(new), uv, tile)

    def surface(self, name):
        return swatch(name)

    def save(self, key, glass=None):
        tile_size = getattr(self, "tile_size", TILE)
        cols = 4
        rows = math.ceil(len(self.materials) / cols)
        atlas = Image.new("RGB", (cols * tile_size, rows * tile_size))
        for n, mat in enumerate(self.materials):
            atlas.paste(
                self.surface(mat).resize((tile_size, tile_size), Image.Resampling.LANCZOS),
                ((n % cols) * tile_size, (n // cols) * tile_size),
            )
        # Optional per-swatch gloss for painted metal appliances and optical surfaces.
        sheen = getattr(self, "smoothness", None)
        if sheen:
            channel = Image.new("L", atlas.size, 46)
            for i, name in enumerate(self.materials):
                x, y = i % cols * tile_size, i // cols * tile_size
                channel.paste(round(255 * sheen.get(name, 0.18)), (x, y, x + tile_size, y + tile_size))
            atlas.putalpha(channel)
        verts = []
        for p, n, (u, v), tile in self.vertices:
            tu = ((tile % cols) * tile_size + 3 + u * (tile_size - 6)) / atlas.width
            tv = 1 - ((tile // cols) * tile_size + 3 + (1 - v) * (tile_size - 6)) / atlas.height
            verts.append([*p, *n, tu, tv])
        if len(verts) > 65535:
            raise ValueError(f"{key} exceeds the index limit")
        buf = io.BytesIO()
        atlas.save(buf, format="PNG", optimize=True)
        faces = self.faces
        header = struct.pack("<ii", len(verts), len(faces))
        if glass is not None:
            tile = self.materials.index(glass)
            solid = [f for f in faces if self.vertices[f[0]][3] != tile]
            panes = [f for f in faces if self.vertices[f[0]][3] == tile]
            # Negative face count adds one integer: the number of opaque triangles before the glass.
            faces = solid + panes
            header = struct.pack("<iii", len(verts), -len(faces), len(solid))
        (DEST / (key + ".pcmodel")).write_bytes(
            header
            + np.array(verts, dtype="<f4").tobytes()
            + np.array(faces, dtype="<u2").tobytes()
            + buf.getvalue()
            + (b"PCSG" if sheen else b"")
        )
