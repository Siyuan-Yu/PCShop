"""从四区公共服务原画中的局部取色，重建场景使用的共用图集。"""
import argparse
import json
import math
from functools import lru_cache
from io import BytesIO
from pathlib import Path

from PIL import Image, ImageEnhance, ImageOps, ImageStat


PROJECT = Path(__file__).resolve().parents[3]
CONCEPTS = PROJECT / "docs/art-direction/concept/公共服务设施-2026-11-29/概念"
SURFACES = PROJECT / "Assets/Resources/OldTown/Surfaces"
PLACES = {p["id"]: p for p in json.loads(
    (PROJECT / "Assets/Resources/Data/city_layout.json").read_text("utf-8-sig"))["places"]}
# Concept filename, plate height, orthographic size and focus match the original review camera.
SITES = {
    "hospital_outskirts": (1, 16), "agency": (2, 4.5), "metro_b": (3, 3.45), "city_bank": (4, 4.5),
    "hospital_community": (5, 16), "agency_s_services": (6, 4.5), "metro_center": (8, 3.45),
    "life_service": (9, 6.5), "enterprise_service_center": (10, 16), "hospital_park": (11, 16),
    "agency_s_sports": (12, 4.5), "metro_expo": (14, 3.45), "hospital_garden": (15, 16),
    "agency_s_night": (16, 4.5), "metro_luxury": (17, 3.45),
}


@lru_cache(None)
def elevation(site, roof):
    number, h = SITES[site]
    w, d = PLACES[site]["width"], PLACES[site]["depth"]
    with Image.open(next(CONCEPTS.glob(f"{number:02}-*.jpg"))) as source:
        scale = source.height / (2 * (13.8 if h == 16 else max(w, d) * .60 + 1.1))
        yc = 7.5 if h == 16 else 2.35
        c, s = math.cos(math.radians(32)), math.sin(math.radians(32))

        def project(x, y, z):
            z -= d * .45
            return (source.width / 2 + scale * (x*c - z*s),
                    source.height / 2 - scale * (x*s*s + z*c*s + (y-yc)*c))

        points = [(-w/2, h, 0), (w/2, h, 0), (-w/2, 0, 0)]
        if roof:
            points = [(-w/2, h+.39, d), (w/2, h+.39, d), (-w/2, h+.39, 0)]
        dest = (448, round(448 * (d if roof else h) / w))
        origin, right, bottom = [project(*p) for p in points]
        transform = [v for a, b, end in zip(origin, right, bottom)
                     for v in ((b-a)/dest[0], (end-a)/dest[1], a)]
        result = source.convert("RGB").transform(dest, Image.Transform.AFFINE, transform, Image.Resampling.BICUBIC)
    # Match the JPEG working elevation used to select the pigment rectangles.
    buf = BytesIO()
    result.save(buf, format="JPEG", quality=97)
    buf.seek(0)
    with Image.open(buf) as plate:
        return plate.convert("RGB")


def crop(site, rect, roof=False):
    im = elevation(site, roof)
    return im.crop(tuple(round(v * im.size[i % 2]) for i, v in enumerate(rect)))


def repeat(patch, nx, ny):
    tile = patch.resize((math.ceil(252/nx), math.ceil(252/ny)), Image.Resampling.LANCZOS)
    result = Image.new("RGB", (252, 252))
    for x in range(nx):
        for y in range(ny):
            part = ImageOps.mirror(tile) if x % 2 else tile
            result.paste(ImageOps.flip(part) if y % 2 else part, (x*tile.width, y*tile.height))
    return result


def paint(output):
    atlas = Image.new("RGB", (1024, 1024))

    def insert(patch, x, y, size):
        inner = patch.resize((size-4, size-4), Image.Resampling.LANCZOS)
        atlas.paste(inner.resize((size, size)), (x, y))
        atlas.paste(inner, (x+2, y+2))

    faces = [
        ("hospital_outskirts", (.128,.080,.240,.156)), ("hospital_community", (.064,.048,.202,.123)),
        ("hospital_park", (.057,.030,.219,.117)), ("hospital_garden", (.069,.110,.236,.178)),
        ("agency", (.074,.446,.312,.797)), ("agency_s_services", (.101,.442,.36,.881)),
        ("agency_s_sports", (.704,.588,.938,.889)), ("agency_s_night", (.248,.558,.456,.89)),
        ("hospital_outskirts", (.33,.825,.684,.977)), ("hospital_community", (.388,.892,.692,.998)),
        ("hospital_park", (.438,.872,.670,.995)), ("hospital_garden", (.343,.878,.675,.998)),
        ("city_bank", (.866,.51,.972,.982)), ("life_service", (.125,.762,.326,.962)),
        ("life_service", (.76,.772,.96,.927)),
    ]
    for i, (site, rect) in enumerate(faces):
        insert(ImageEnhance.Brightness(crop(site, rect)).enhance(1.10), i%8*128, i//8*128, 128)
    # Keep the lobby glazing separate from the two flanking waiting-room windows.
    waiting = [(.064,.815,.151,.904), (.203,.826,.29,.929), (.123,.861,.257,.957), (.876,.881,.952,.962)]
    for district, rect in enumerate(waiting):
        x = district*128
        entrance = atlas.crop((x,128,x+128,256)).resize((88,128), Image.Resampling.LANCZOS)
        atlas.paste(entrance, (x,128))
        seat = crop(faces[8+district][0], rect).resize((40,128), Image.Resampling.LANCZOS)
        atlas.paste(seat, (x+88,128))
    for i, (site, rect) in enumerate([("enterprise_service_center", (.034,.047,.159,.116)),
                                     ("life_service", (.098,.14,.244,.32))]):
        atlas.paste(crop(site, rect).resize((64, 128), Image.Resampling.LANCZOS), (896+i*64, 128))
    roofs = [
        ("hospital_outskirts", (.07,.63,.91,.912), 1, 3), ("agency", (.07,.05,.92,.95), 1, 1),
        ("city_bank", (.13,.60,.88,.885), 1, 3), ("metro_b", (.436,.17,.469,.48), 6, 2),
        ("metro_center", (.388,.36,.843,.445), 2, 3), ("metro_expo", (.50,.16,.87,.75), 3, 2),
        ("metro_luxury", (.084,.32,.255,.62), 5, 3), ("hospital_community", (.10,.18,.58,.76), 2, 2),
    ]
    for i, (site, rect, nx, ny) in enumerate(roofs):
        swatch = repeat(crop(site, rect, roof=True), nx, ny)
        insert(ImageEnhance.Brightness(swatch).enhance(1.07), i%4*256, 256+i//4*256, 256)
    garden = atlas.crop((512,512,768,768)).resize((192,256), Image.Resampling.LANCZOS)
    atlas.paste(garden, (512,512))
    # Rectify the surface of one mounted PV module to preserve its fine cell dividers.
    solar = elevation("metro_luxury", True).transform((64,256), Image.Transform.QUAD,
                      (144,9, 149,252, 184,258, 178,16), Image.Resampling.BICUBIC)
    atlas.paste(solar, (704,512))
    walls = [("suburbPlaster",(187,160,129)), ("buffBrick",(183,155,132)),
             ("ivoryPlaster",(196,191,180)), ("pearlCeramic",(195,191,179))]
    for i, (name, rgb) in enumerate(walls):
        with Image.open(SURFACES / (name+".png")) as source:
            value = source.convert("L")
        mid = ImageStat.Stat(value).median[0]
        contrast = .67 if i == 1 else .72
        channels = [value.point(lambda x, c=c: max(0,min(255,round(c+(x-mid)*contrast)))) for c in rgb]
        swatch = repeat(Image.merge("RGB", channels), 3 if i==1 else 2, 4 if i==1 else 2)
        insert(swatch, i*256, 768, 256)
    atlas.save(output, quality=94, subsampling=0)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=SURFACES/"serviceFronts.jpg")
    paint(parser.parse_args().output)
