"""Rebuild the venue albedos from unoccluded material samples in the approved paintings."""
from pathlib import Path
from random import Random
from PIL import Image, ImageOps, ImageFilter, ImageStat, ImageEnhance, ImageDraw

root = Path(__file__).resolve().parents[3]
concepts = sorted((root / "docs/art-direction/concept/休闲场所-2026-11-29/画风重制").glob("*.png"))
surfaces = root / "Assets/Resources/OldTown/Surfaces"


def sample(number, corners, size):
    # Coordinates follow the four edges of a material in an 850-pixel-wide copy, clockwise.
    with Image.open(concepts[number - 1]) as original:
        scale = original.width / 850
        quad = tuple(v * scale for i in (0, 3, 2, 1) for v in corners[i])
        return original.convert("RGB").transform(size, Image.Transform.QUAD, quad, Image.Resampling.BICUBIC)


def pigment(name, number, corners, colour, contrast):
    patch = sample(number, corners, (128, 128))
    value = ImageOps.grayscale(patch)
    mid = ImageStat.Stat(value).mean[0]
    soft = value.filter(ImageFilter.GaussianBlur(19))
    # Remove the large light gradient. Keep the small chips and brush grouping in the source.
    channels=patch.tobytes()
    pixels=zip(value.tobytes(),soft.tobytes(),zip(channels[::3],channels[1::3],channels[2::3]))
    tile = Image.new("RGB", patch.size)
    def shade(v, broad, rgb):
        grain = max(-25,min(25,(v - broad) * contrast + (broad - mid) * .28))
        return tuple(round(max(0, min(255, c + grain + (rgb[j] - v) * .16))) for j, c in enumerate(colour))
    tile.putdata([shade(*v) for v in pixels])
    out = Image.new("RGB", (256, 256))
    for x in range(2):
        for y in range(2):
            piece = ImageOps.mirror(tile) if x else tile
            out.paste(ImageOps.flip(piece) if y else piece, (x * 128, y * 128))
    out.save(surfaces / (name + ".png"))


roof = [(219, 205), (495, 111), (542, 157), (266, 252)]
plaster = [(721, 15), (759, 52), (758, 95), (723, 69)]
court = [(400, 171), (448, 152), (474, 180), (425, 200)]
canvas = [(213, 176), (267, 157), (283, 167), (230, 186)]
wood = [(684, 400), (719, 391), (731, 422), (697, 433)]
pigment("venueBitumen", 1, roof, (97, 93, 92), .91)
pigment("venueRoughcast", 4, plaster, (201, 183, 158), .39)
pigment("venueCourtOld", 7, [(367,173),(400,162),(423,188),(389,200)], (91, 104, 95), .32)
pigment("venueCourtCivic", 19, court, (140, 156, 143), .64)
for key,seed in (("venueCourtCivic",19),("venueCourtOld",7)):
    file=surfaces/(key+".png")
    surface=Image.open(file).convert("RGB")
    draw=ImageDraw.Draw(surface);wear=Random(seed)
    for k in range(135):
        x=wear.randrange(3,250);y=wear.randrange(3,250)
        rgb=surface.getpixel((x,y))
        delta=wear.choice((-19,-12,-9,9,13))
        brush=tuple(max(0,min(255,c+delta)) for c in rgb)
        draw.line((x,y,x+wear.randrange(1,4),y+wear.choice((-1,0,1))),fill=brush,width=1)
    surface.save(file)
pigment("venueCanvas", 8, canvas, (229, 223, 207), 1.1)
pigment("venueTimber", 1, wood, (169, 131, 92), 1.25)
pigment("venueStone", 15, [(285,102),(340,81),(371,108),(315,128)], (184,170,155), .75)
pigment("venueSand", 23, [(265,259),(290,251),(298,257),(273,265)], (190,169,143), .70)
pigment("venueApron", 8, [(357,349),(388,338),(402,349),(371,360)], (163,150,135), .44)
pigment("venueFairway", 23, [(369,210),(405,198),(412,203),(376,215)], (114,132,61), .63)
pigment("venueDeck", 21, [(348,116),(404,96),(425,120),(368,141)], (191,140,111), .71)
pigment("venueMarketWall", 8, [(183,158),(274,128),(274,146),(183,177)], (74,78,82), .82)

# A single UV island covers the original flat roof. Remove its tank and associated
# shadow from the diffuse, so the real model casts its own changing shadow.
felt=sample(1,[(282,268),(638,153),(505,23),(150,138)],(512,512))
mask=Image.new("L",felt.size)
ImageDraw.Draw(mask).rounded_rectangle((293,279,474,491),radius=27,fill=255)
felt.paste(ImageOps.mirror(felt),mask=mask.filter(ImageFilter.GaussianBlur(12)))
base=ImageStat.Stat(felt).median
rgb=felt.split()
felt=Image.merge("RGB",tuple(channel.point(lambda v,k=k: max(0,min(255,(v-base[k])*.84+target)))
    for k,(channel,target) in enumerate(zip(rgb,(97,93,92)))))
felt.save(surfaces/"venueRoofSheet.png")

# The exposed masonry of the blank gable reads at the scale of an elevation.
gable=sample(6,[(140,168),(261,280),(261,367),(140,249)],(512,256))
gable=gable.crop((0,35,512,212)).resize((512,256),Image.Resampling.BICUBIC)
values=ImageStat.Stat(gable).median
gable=Image.merge("RGB",tuple(ch.point(lambda v,i=i: (v-values[i])*.88+target)
    for i,(ch,target) in enumerate(zip(gable.split(),(201,183,159)))))
gable.save(surfaces/"venueWeatheredGable.png")


def courses(name,number,quad,colour,columns,rows):
    rng=Random(number)
    reference=sample(number,quad,(512,512)).convert("L")
    mean=ImageStat.Stat(reference).mean[0]
    high=reference.filter(ImageFilter.GaussianBlur(12))
    light=[(v-blur)*.43+(blur-mean)*.23 for v,blur in zip(reference.tobytes(),high.tobytes())]
    tile=Image.new("RGB",(512,512))
    pattern=Image.new("L",(512,512),128);draw=ImageDraw.Draw(pattern)
    for row in range(rows):
        y0,y1=round(row*512/rows),round((row+1)*512/rows)-1
        offset=(row%2)*.5
        for col in range(columns):
            x0=round((col+offset)*512/columns);x1=round((col+offset+1)*512/columns)-1
            shade=128+rng.randrange(-9,10)
            for shift in (0,-512):
                l,r=x0+shift,x1+shift
                draw.rectangle((l,y0,r,y1),fill=shade)
                draw.line((l,y0,r,y0),fill=shade-20,width=2)
                draw.line((l,y0,l,y1),fill=shade-17,width=2)
                draw.line((l+2,y1,r,y1),fill=shade+7)
    tile.putdata([tuple(round(max(0,min(255,c+v+s-128))) for c in colour)
                  for v,s in zip(light,pattern.tobytes())])
    tile.save(surfaces/(name+".png"))


courses("venueSlateCourse",10,[(322,136),(404,106),(429,132),(347,162)],(86,88,82),5,10)
courses("venueStoneCourse",15,[(285,102),(340,81),(371,108),(315,128)],(187,170,155),4,7)

# The recesses behind the modelled mullions and the picture on the karaoke screen have UVs
# of their own. These are front views of the display contents only.
for name, number, quad, size in [
    ("venueAmberDisplay", 4, [(318,328),(403,301),(403,323),(318,350)], (256,80)),
    ("venueSingingScreen", 11, [(719,57),(760,44),(760,62),(719,75)], (160,80)),
    ("venueGardenScreen", 20, [(705,56),(758,36),(758,66),(705,86)], (192,100)),
    ("venueFilmScreen", 10, [(669,60),(719,43),(719,72),(669,89)], (192,100)),
    ("venueFilmPoster", 10, [(359,338),(387,328),(387,351),(359,362)], (80,100)),
    ("venueCommunityPane", 10, [(405,264),(422,258),(422,282),(405,288)], (80,105)),
    ("venueGardenPane", 20, [(365,230),(379,225),(379,246),(365,251)], (80,105)),
]:
    patch = sample(number, quad, size)
    ImageEnhance.Brightness(patch).enhance(1.12).save(surfaces / (name + ".png"))

# The three old game shops share the existing sculpt and UV layout. Keep the authored bars,
# shutters and curtains, and repaint only the plaster, bitumen and worn canvas cells.
atlas = Image.open(root / "Assets/Resources/OldQuarter/QuarterAtlas.png").convert("RGB")
atlas = ImageEnhance.Brightness(atlas).enhance(1.22)
cell = atlas.width // 8
for (column, row), tile, mix in [
    ((0, 0), "venueRoughcast", .73), ((2, 6), "venueBitumen", .86),
    ((1, 7), "venueBitumen", .44), ((1, 5), "venueCanvas", .36),
]:
    box = (column * cell, row * cell, (column + 1) * cell, (row + 1) * cell)
    pigment_tile = Image.open(surfaces / (tile + ".png")).resize((cell, cell))
    if tile=="venueRoughcast":
        weather=gable.resize((cell,cell),Image.Resampling.LANCZOS)
        weather=ImageEnhance.Contrast(weather).enhance(.78)
        pigment_tile=Image.blend(pigment_tile,weather,.72)
    atlas.paste(Image.blend(atlas.crop(box), pigment_tile, mix), box)
atlas.save(surfaces / "venueArcadeAtlas.png")
