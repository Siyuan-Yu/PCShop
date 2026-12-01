"""Import generated animation atlases and analyse bidirectional pose displacement for Unity.

The artwork is produced by ImageGen. This tool leaves its pixels unchanged and stores
only numerical motion fields so intermediate poses can be rendered without a camera zoom.
"""
import argparse
import filecmp
import json
import shutil
import struct
import sys
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "work/date-motion-tools"))
import cv2
import numpy as np


def meta(path):
    metadata = Path(str(path) + ".meta")
    if not metadata.exists():
        extra = "folderAsset: yes\n" if path.is_dir() else ""
        if path.suffix.lower() == ".png":
            extra = "TextureImporter:\n  textureType: 0\n  textureShape: 1\n  npotScale: 0\n  mipmaps:\n    enableMipMap: 0\n"
        metadata.write_text("fileFormatVersion: 2\nguid: " + uuid.uuid4().hex + "\n" + extra, encoding="utf-8")


def import_motion(item):
    target = ROOT / "Assets/Resources/EventCg/DateMotion" / (item["id"] + ".png")
    target.parent.mkdir(parents=True, exist_ok=True)
    meta(target.parent)
    binary = target.with_name(item["id"] + "_flow.bytes")
    if target.exists() and binary.exists() and filecmp.cmp(item["source"], target, shallow=False):
        return
    shutil.copyfile(item["source"], target)
    meta(target)
    painting = cv2.imread(str(target))
    if painting is None:
        raise ValueError("Unreadable generated atlas: " + str(target))
    height, width = painting.shape[:2]
    if width % 4 or height % 4:
        raise ValueError("Atlas dimensions must divide into 4x4 cells: " + item["id"])
    fw, fh = width // 4, height // 4
    sw, sh = 192, 128
    cells = [cv2.cvtColor(cv2.resize(painting[(i // 4)*fh:(i // 4+1)*fh,
                                                    (i % 4)*fw:(i % 4+1)*fw], (sw, sh)), cv2.COLOR_BGR2GRAY)
             for i in range(16)]
    fields = np.full((sh * 4, sw * 4, 4), 128, dtype=np.uint8)
    for i in range(16):
        if i in (7, 15):
            continue
        forward = cv2.calcOpticalFlowFarneback(cells[i], cells[i+1], None, .5, 4, 23, 5, 7, 1.5, 0)
        backward = cv2.calcOpticalFlowFarneback(cells[i+1], cells[i], None, .5, 4, 23, 5, 7, 1.5, 0)
        forward *= (fw / sw, -fh / sh)
        backward *= (fw / sw, -fh / sh)
        encoded = np.clip((np.concatenate((forward, backward), axis=2) / 96 + 1) * 127.5, 0, 255).astype(np.uint8)
        fields[(i // 4)*sh:(i // 4+1)*sh, (i % 4)*sw:(i % 4+1)*sw] = encoded
    binary.write_bytes(struct.pack("<4i", sw * 4, sh * 4, fw, fh) + fields[::-1].tobytes())
    meta(binary)
    print(json.dumps({"person": item["id"], "atlas": [width, height], "poses": 16, "field_bytes": binary.stat().st_size}))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("manifest", type=Path)
    args = parser.parse_args()
    for item in json.loads(args.manifest.read_text(encoding="utf-8-sig")):
        import_motion(item)
