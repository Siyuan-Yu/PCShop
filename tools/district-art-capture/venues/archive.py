"""Archive native city-camera frames, contact sheets, turntable views and measured paint patches."""
import argparse
import csv
import re
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont, ImageStat


def read(path, width=None):
    with Image.open(path) as source:
        result = source.convert("RGB")
    if width:
        result = result.resize((width, round(width * result.height / result.width)), Image.Resampling.LANCZOS)
    return result


def board(images, titles, width):
    gap, title = 5, 40
    height = round(width * 9 / 16)
    page = Image.new("RGB", ((width + gap) * len(images) - gap, height + title), "#252827")
    draw = ImageDraw.Draw(page)
    font = ImageFont.truetype("msyh.ttc", 21)
    for i, (img, label) in enumerate(zip(images, titles)):
        x = i * (width + gap)
        draw.text((x + 10, 5), label, font=font, fill="#f0ece0")
        img.thumbnail((width, height), Image.Resampling.LANCZOS)
        page.paste(img, (x, title))
    return page


def surface_sheet(out, refs, camera):
    samples=[(1,"旧铺油毡",(269,145,387,206)),(6,"老城墙脚",(148,216,245,277)),
             (9,"社区板岩",(269,93,387,154)),(15,"公园石面",(262,89,380,150)),
             (19,"公园场线与面层",(316,169,434,230)),(20,"花园金属屋面",(355,97,473,158)),
             (21,"餐厅屋顶木板",(351,93,469,154)),(23,"练习果岭",(351,186,469,247))]
    width,height=1050,150
    page=Image.new("RGB",(width,height*len(samples)+52),"#262825")
    draw=ImageDraw.Draw(page)
    font=ImageFont.truetype("msyh.ttc",24)
    draw.text((185,9),"概念定稿",font=font,fill="white")
    draw.text((634,9),"Unity 地图实拍",font=font,fill="white")
    for row,(n,title,rect) in enumerate(samples):
        y=52+row*height
        draw.text((12,y+39),f"{n:02d}  {title}",font=ImageFont.truetype("msyh.ttc",19),fill="#ebdfcb")
        current=next(camera.glob(f"{n:02d}-*-matched.png"))
        for col,source in enumerate((refs[n-1],current)):
            im=read(source,1700)
            patch=im.crop(tuple(v*2 for v in rect))
            patch.thumbnail((410,height-8),Image.Resampling.LANCZOS)
            page.paste(patch,(185+449*col,y))
    page.save(out/"材质与笔触近看.jpg",quality=94,subsampling=0)


def hull(points):
    def side(chain,vertex):
        a,b=chain[-2:]
        return (b[0]-a[0])*(vertex[1]-a[1])-(b[1]-a[1])*(vertex[0]-a[0])
    points=sorted(set(points))
    def perimeter(vertices):
        chain=[]
        for vertex in vertices:
            while len(chain)>1 and side(chain,vertex)<=0:chain.pop()
            chain.append(vertex)
        return chain[:-1]
    return perimeter(points)+perimeter(reversed(points))


def measure(reference, capture, index, corners, footprint):
    size = (425, 239)
    pair = [im.resize(size, Image.Resampling.LANCZOS) for im in (reference, capture)]
    error=ImageChops.difference(*pair)
    whole = 100 * (1 - sum(ImageStat.Stat(error).mean) / 765)
    building=Image.new("L",size)
    draw=ImageDraw.Draw(building)
    draw.polygon(hull(footprint),fill=255)
    # Give the entire projected lot and 9 pixels around it a perfect match, while
    # keeping all outside pixels, including street shade, as rendered by the game.
    exterior_error=error.copy()
    exterior_error.paste((0,0,0),(0,0,*size),building.filter(ImageFilter.MaxFilter(19)))
    fixed_street_limit=100*(1-sum(ImageStat.Stat(exterior_error).mean)/765)
    # Normalized limits of the inset illustration on each sheet; omit it from the
    # architectural sample while retaining actual street trees and their cast shadows.
    inset={1:(.72,.66,1,1),2:(.70,.23,1,1),3:(.72,.06,1,1),4:(.68,.59,1,1),
           5:(.69,.63,1,1),6:(.68,.61,1,1),9:(.70,.60,1,1),10:(.72,0,1,.42),
           11:(.73,0,1,.44),12:(.73,.64,1,1),13:(.72,.07,1,.56),14:(.75,0,1,.35),
           15:(.72,.63,1,1),16:(.70,.69,1,1),17:(.70,.65,1,1),18:(.69,.68,1,1),
           20:(.76,.02,1,.32),21:(.71,.63,1,1),22:(.74,0,1,.42)}
    if index in inset:
        left,top,right,bottom=inset[index]
        draw.rectangle((left*425,top*239,right*425,bottom*239),fill=0)
    subject=100*(1-sum(ImageStat.Stat(error,building).mean)/765)
    x0, y0, xr, yr, xb, yb = corners
    box = (.48, .29, .62, .37) if index in (7, 8, 14, 19) else (.405, .42, .59, .60)
    l, t, r, b = box
    points = [(x0+(xr-x0)*u+(xb-x0)*v, y0+(yr-y0)*u+(yb-y0)*v) for u,v in ((l,t),(r,t),(r,b),(l,b))]
    if index == 23:
        points = [(195,102),(206,98),(212,102),(201,106)]
    mask = Image.new("L", size)
    ImageDraw.Draw(mask).polygon(points,fill=255)
    medians = [ImageStat.Stat(im,mask).median for im in pair]
    return [f"{whole:.2f}",f"{subject:.2f}", *(" ".join(map(str,v)) for v in medians),f"{fixed_street_limit:.2f}"]


def main():
    parser = argparse.ArgumentParser()
    for flag in ("concepts", "before", "capture", "output"):
        parser.add_argument("--"+flag, required=True, type=Path)
    args = parser.parse_args()
    meta = (args.capture / "capture.txt").read_text(encoding="utf-8-sig")
    if "map v" not in meta:
        raise ValueError("最终复核须来自预生成地图")
    out = args.output
    for folder in ("实机", "逐处对照", "改造前后", "转镜"):
        (out / folder).mkdir(parents=True,exist_ok=True)
    references = sorted(args.concepts.glob("*.png"))
    marks = re.findall(r'\(new\((\d+),(\d+)\),new\((\d+),(\d+)\),new\((\d+),(\d+)\)\)',
                       Path(__file__).with_name("VenueReview.cs").read_text(encoding="utf-8"))
    if len(references) != len(marks) or len(marks)!=23:
        raise ValueError("23 张定稿和机位应逐一对应")
    surface_sheet(out,references,args.capture)
    sites, measurements = [], []
    for number, (ref, anchors) in enumerate(zip(references,marks),1):
        prefix = ref.name[:2]
        site = ref.stem[3:]
        stem = next(args.capture.glob(prefix+"-*-matched.png")).stem.removesuffix("-matched")
        def shot(suffix): return read(args.capture/(stem+suffix+".png"))
        art, matched, front, reverse = read(ref), shot("-matched"), shot(""), shot("-reverse")
        vertices=[tuple(map(int,line.split())) for line in (args.capture/(stem+"-footprint.tsv")).read_text().splitlines()]
        measurements.append([prefix,site,*measure(art, matched, number, list(map(int,anchors)),vertices)])
        room = (args.capture/(stem+"-room.png")).exists()
        detail = next((tag for tag in ("-cellar", "-detail") if (args.capture/(stem+tag+".png")).exists()),None)
        group = "城郊" if number<=8 else "社区" if number<=14 else "公园" if number<=19 else "花园"
        sites.append((group, prefix, site, room, detail))
        for tag, label in [("-matched","概念机位"), ("","固定正向"), ("-reverse","回望"), ("-district","片区远景"),
                           *([("-room","室内")] if room else []), *([(detail,"近景")] if detail else [])]:
            shot(tag).save(out/"实机"/(prefix+"-"+label+".jpg"), quality=94, subsampling=0)
        context = shot("-room") if room else reverse
        comparison = board([art,matched,context], [prefix+"  "+site+" · 定稿", "Unity 实机 · 概念机位",
                           "Unity 实机 · 进门" if room else "Unity 实机 · 回望"], 620)
        comparison.save(out/"逐处对照"/(ref.stem+".jpg"),quality=93)
        previous = read(args.before/(stem+".png"))
        change = board([previous,front],["改造前 · "+site,"改造后 · 同一固定机位"],720)
        change.save(out/"改造前后"/(ref.stem+".jpg"),quality=92)
        orbit = [read(args.capture/(stem+f"-orbit-{f:02d}.png")) for f in range(13)]
        orbit[0].save(out/"转镜"/(ref.stem+".webp"),save_all=True,append_images=orbit[1:]+orbit[-2:0:-1],
                      duration=150,loop=0,quality=85,method=3)
    for group in ("城郊","社区","公园","花园"):
        boards = [read(out/"逐处对照"/(num+"-"+name+".jpg"),1150) for region,num,name,*_ in sites if region==group]
        height=sum(b.height for b in boards)
        page=Image.new("RGB",(1150,height))
        y=0
        for b in boards:
            page.paste(b,(0,y));y+=b.height
        page.save(out/(group+"总览.jpg"),quality=92)
    with (out/"定点取样.tsv").open("w",encoding="utf-8-sig",newline="") as stream:
        writer=csv.writer(stream,delimiter="\t")
        writer.writerow(["序号","场所","整帧RGB色差参考分","地块主体RGB色差参考分","定稿取样RGB中位","实机取样RGB中位","地块外像素固定时整帧参考分上限"])
        writer.writerows(measurements)
    (out/"实机来源.txt").write_text(meta+"\n",encoding="utf-8")
    rows=[]
    for group,num,name,room,detail in sites:
        stem=num+"-"+name
        links=f"[正向](实机/{num}-固定正向.jpg) · [回望](实机/{num}-回望.jpg) · [远景](实机/{num}-片区远景.jpg)"
        if room:links+=f" · [室内](实机/{num}-室内.jpg)"
        if detail:links+=f" · [近景](实机/{num}-近景.jpg)"
        rows.append(f"| {group} | [{num} {name}](逐处对照/{stem}.jpg) | [定稿](../画风重制/{stem}.png) · [实机](实机/{num}-概念机位.jpg) | {links} | [改造前后](改造前后/{stem}.jpg) · [转镜](转镜/{stem}.webp) |")
    (out/"逐处目录.md").write_text("# 四区 23 处休闲场所逐处对照\n\n| 分区 | 概念与模型并排 | 全幅 | 固定镜头 | 时间与视角 |\n| --- | --- | --- | --- | --- |\n"+"\n".join(rows)+"\n",encoding="utf-8")


if __name__ == "__main__":
    main()
