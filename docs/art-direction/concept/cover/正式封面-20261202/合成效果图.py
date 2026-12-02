import sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = r"F:\PCShopSell"
ICONS = ROOT + r"\Assets\Resources\UiArt\Icons"
TITLE_FONT = ROOT + r"\Assets\Resources\Fonts\LXGWWenKaiLite-Regular.ttf"
UI_FONT = r"C:\Windows\Fonts\msyhbd.ttc"
UI_FONT_REG = r"C:\Windows\Fonts\msyh.ttc"

W, H = 1920, 1080
CREAM = (243, 236, 220)
CREAM_EDGE = (122, 104, 84)
INK = (47, 44, 40)
AMBER = (184, 129, 42)
AMBER_EDGE = (138, 97, 32)
AMBER_INK = (36, 24, 16)
RED = (178, 58, 50)
TITLE_FILL = (246, 236, 212)
TITLE_STROKE = (61, 46, 36)


def hexrgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def left_shade(img, color, strength, reach):
    shade = Image.new("RGBA", img.size, color + (0,))
    px = shade.load()
    edge = int(W * reach)
    for x in range(edge):
        t = 1 - x / edge
        a = int(255 * strength * (t ** 1.4))
        for y in range(H):
            px[x, y] = color + (a,)
    return Image.alpha_composite(img, shade)


def icon(name, size):
    im = Image.open(f"{ICONS}\\{name}.png").convert("RGBA")
    return im.resize((size, size), Image.LANCZOS)


def card(layer, box, fill, edge, radius=14, shadow=True, base=None):
    x0, y0, x1, y1 = box
    d = ImageDraw.Draw(layer)
    if shadow:
        sh = Image.new("RGBA", layer.size, (0, 0, 0, 0))
        ImageDraw.Draw(sh).rounded_rectangle((x0, y0 + 4, x1, y1 + 4), radius, fill=(20, 16, 12, 110))
        sh = sh.filter(ImageFilter.GaussianBlur(3))
        layer.alpha_composite(sh)
        d = ImageDraw.Draw(layer)
    if base:
        d.rounded_rectangle((x0, y0, x1, y1), radius, fill=base)
        d.rounded_rectangle((x0, y0, x1, y1 - 4), radius, fill=fill, outline=edge, width=2)
    else:
        d.rounded_rectangle(box, radius, fill=fill, outline=edge, width=2)


def text_mid(d, x, cy, s, font, fill, anchor="lm"):
    d.text((x, cy), s, font=font, fill=fill, anchor=anchor)


def compose(bg_path, out_path, shade_hex, title_y=64, strength=0.62):
    bg = Image.open(bg_path).convert("RGBA").resize((W, H), Image.LANCZOS)
    img = left_shade(bg, hexrgb(shade_hex), strength, 0.46)
    d = ImageDraw.Draw(img)

    x = 64
    f1 = ImageFont.truetype(TITLE_FONT, 92)
    f2 = ImageFont.truetype(TITLE_FONT, 150)
    fsub = ImageFont.truetype(TITLE_FONT, 38)
    for (s, f, y) in (("等我解套，", f1, title_y), ("就请你吃饭", f2, title_y + 104)):
        glow = Image.new("RGBA", img.size, (0, 0, 0, 0))
        ImageDraw.Draw(glow).text((x + 4, y + 7), s, font=f, fill=(15, 12, 10, 150),
                                  stroke_width=8, stroke_fill=(15, 12, 10, 150))
        img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(4)))
        d = ImageDraw.Draw(img)
        d.text((x, y), s, font=f, fill=TITLE_FILL, stroke_width=9, stroke_fill=TITLE_STROKE)
        d.text((x, y), s, font=f, fill=TITLE_FILL, stroke_width=2, stroke_fill=TITLE_FILL)
    line1_right = x + d.textlength("等我解套，", font=f1)
    d.text((line1_right + 8, title_y + 98), "（还没解）", font=fsub, fill=(226, 206, 168),
           anchor="ls", stroke_width=3, stroke_fill=TITLE_STROKE)

    col_w = 540
    y = 366
    card(img, (x, y, x + col_w, y + 58), CREAM, CREAM_EDGE, radius=10)
    d = ImageDraw.Draw(img)
    d.rounded_rectangle((x + 14, y + 12, x + 22, y + 46), 4, fill=AMBER)
    text_mid(d, x + 38, y + 29, "第1年1月7日 · 现金 ¥3,053,600 · 店铺 2 家", ImageFont.truetype(UI_FONT_REG, 24), INK)

    fbtn = ImageFont.truetype(UI_FONT, 38)
    rows = [("继续游戏", "Play", True), ("新游戏", "Shop", False), ("加载存档", "Folder", False), ("设置", "Settings", False)]
    y = 446
    for label, ic, hot in rows:
        h = 88
        if hot:
            card(img, (x, y, x + col_w, y + h), AMBER, AMBER_EDGE, base=AMBER_EDGE)
        else:
            card(img, (x, y, x + col_w, y + h), CREAM, CREAM_EDGE)
        d = ImageDraw.Draw(img)
        img.alpha_composite(icon(ic, 58), (x + 22, y + (h - 58) // 2 - (2 if hot else 0)))
        d = ImageDraw.Draw(img)
        text_mid(d, x + 112, y + h // 2 - (2 if hot else 0), label, fbtn, AMBER_INK if hot else INK)
        if hot:
            text_mid(d, x + col_w - 34, y + h // 2 - 2, "›", ImageFont.truetype(UI_FONT, 52), AMBER_INK, anchor="mm")
        y += h + 16

    fsm = ImageFont.truetype(UI_FONT, 28)
    y += 6
    sx = x
    for label, ic, w, fill, ink in (("帮助", "Help", 156, CREAM, INK), ("关于", "About", 156, CREAM, INK),
                                    ("退出游戏", "Door", 204, RED, (255, 255, 255))):
        card(img, (sx, y, sx + w, y + 66), fill, CREAM_EDGE if fill == CREAM else (130, 40, 34), radius=12)
        d = ImageDraw.Draw(img)
        img.alpha_composite(icon(ic, 38), (sx + 14, y + 14))
        d = ImageDraw.Draw(img)
        text_mid(d, sx + 60, y + 33, label, fsm, ink)
        sx += w + 12

    img.convert("RGB").save(out_path, quality=92)


if __name__ == "__main__":
    compose(sys.argv[1], sys.argv[2], sys.argv[3],
            strength=float(sys.argv[4]) if len(sys.argv) > 4 else 0.62)
