"""Refine remaining textured catalogue meshes from an unmodified source directory.

Usage: python tools/art/refine_catalogue_surfaces.py SOURCE_SCENEPROPS
Rebuilds only the listed legacy products. Retains their painted UV islands.
"""

import argparse
import struct
from pathlib import Path

import numpy as np
from scipy.sparse import coo_matrix

from scene_prop_mesh import DEST

PRODUCTS = (
    "flower_pot flower_rose flower_sun model_garden_conservatory model_garden_mushroom "
    "model_garden_sprout model_harbor_beacon model_harbor_flagship model_harbor_skiff "
    "model_harbor_tide model_rainbot_nightwatch model_rainbot_workshop model_starlight_lamp "
    "model_starlight_observatory used_3"
).split()
FISH = (
    "bass bighead_carp bitterling black_carp carp catfish crucian culter farmed_sturgeon "
    "grass_carp loach mandarin snakehead swamp_eel topmouth_gudgeon white_stripe yellowtail yellow_catfish"
).split()


def unit(vectors):
    return vectors / np.maximum(np.linalg.norm(vectors, axis=1, keepdims=True), 1e-12)


def refine(source, key):
    filename = key + ".pcmodel"
    raw = (source / filename).read_bytes()
    count, faces = struct.unpack_from("<ii", raw)
    if faces not in (1800, 3200):
        raise ValueError(f"Expected an original textured model for {key}")
    end = 8 + 32 * count
    data = np.frombuffer(raw, "<f4", count * 8, 8).reshape(-1, 8).copy()
    indices = np.frombuffer(raw, "<u2", faces * 3, end).reshape(-1, 3)
    atlas = raw[end + faces * 6 :]
    # UV borders duplicate positions. Moving all copies together keeps the colour seams closed.
    pos, inverse = np.unique(data[:, :3], axis=0, return_inverse=True)
    inverse = inverse.ravel()
    pos = pos.astype(float)
    original = pos.copy()
    tri = inverse[indices]
    edges = np.unique(
        np.sort(np.column_stack((tri.ravel(), np.roll(tri, -1, axis=1).ravel())), axis=1), axis=0
    )
    edges = edges[edges[:, 0] != edges[:, 1]]
    i, j = edges.T
    lengths = np.linalg.norm(pos[i] - pos[j], axis=1)
    spacing = np.median(lengths)
    weights = 1 / np.maximum(lengths, spacing * 0.35)
    adjacency = coo_matrix(
        (np.r_[weights, weights], (np.r_[i, j], np.r_[j, i])), shape=(len(pos), len(pos))
    ).tocsr()
    divisor = np.maximum(1e-9, np.asarray(adjacency.sum(axis=1)))
    # Bounded fairing removes local dents without erasing fin tips, petals or roof lines.
    for step in (0.43, -0.20, 0.43, -0.20):
        shift = adjacency @ pos / divisor - pos
        pos += (
            step
            * unit(shift)
            * np.minimum(np.linalg.norm(shift, axis=1, keepdims=True), spacing * 0.42)
        )
    if key.startswith("produce_fish_"):
        # Display the long body across the shelf, as in the catalogue plates.
        flat = pos[:, [0, 2]]
        _, axes = np.linalg.eigh(np.cov(flat.T))
        axis = axes[:, -1]
        if axis[0] < 0:
            axis = -axis
        pos[:, [0, 2]] = flat @ np.array([[axis[0], -axis[1]], [axis[1], axis[0]]])
    center = (pos.min(0) + pos.max(0)) * 0.5
    center[1] = pos[:, 1].min()
    pos = (pos - center) * np.ptp(original, axis=0).max() / np.ptp(pos, axis=0).max()
    tris = pos[tri]
    crosses = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
    keep = np.linalg.norm(crosses, axis=1) > 1e-10
    normals = np.zeros_like(pos)
    for corner in range(3):
        np.add.at(normals, tri[keep, corner], crosses[keep])
    data[:, :3] = pos[inverse]
    missing = np.linalg.norm(normals, axis=1) < 1e-12
    for corner in range(3):
        vertices = tri[keep, corner]
        replace = missing[vertices]
        normals[vertices[replace]] = crosses[keep][replace]
    data[:, 3:6] = unit(normals)[inverse]
    used, remapped = np.unique(indices[keep], return_inverse=True)
    (DEST / filename).write_bytes(
        struct.pack("<ii", len(used), int(keep.sum()))
        + data[used].tobytes()
        + remapped.astype("<u2").tobytes()
        + atlas
    )


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    source = parser.parse_args().source.resolve()
    if source == DEST.resolve():
        parser.error("Use the unmodified source assets in a separate directory")
    for key in PRODUCTS + ["produce_fish_" + species for species in FISH]:
        refine(source, key)
