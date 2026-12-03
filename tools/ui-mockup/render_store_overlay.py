"""商店筛选概念图的公共部分：以游戏实机截图为底，擦掉商品区后重画筛选标签。

配色从实机截图取样，标签样式和游戏现有的 `ShopTabs` 一致（选中：金底 + 琥珀描边 + 下划线）。
由 render_store_simple.py 调用，不单独运行。
"""
import sys
from pathlib import Path
from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).resolve().parent))
import render_workbench_mockup as wb
from render_workbench_mockup import Canvas, W, H, S

# ---- 贴合实机的配色（从截图取样）
BODY = (215, 214, 212)
ROWBG = "#DAD8D4"
ROWEDGE = "#C4BEB5"
TILEBG = "#CDC9C2"
CARTBG = (213, 211, 207)
TABEDGE = "#B3A998"
TABFILL = "#DCDAD6"
SELFILL = "#D6CAA8"
SELEDGE = "#9D7037"
INK = "#3A342D"
DIM = "#7B7165"
BROWN = "#7E5023"
GOOD = "#43643F"
WARN = "#A5302B"
AMBER = "#B8812A"
PALE_AMBER = "#EBDDB8"
GREY = "#7A7268"
for k, v in dict(PAPER="#D6D6D3", BAND="#D2D0CC", CARD=TABFILL, EDGE=TABEDGE, INK=INK, DIM=DIM, GOOD=GOOD, WARN=WARN,
                 AMBER=AMBER, GREY=GREY, SEL=BROWN).items():
    setattr(wb, k, v)

GX, GW = 333, 858          # 商品列（和实机一致）
CX, CY, CW, CH = 1222, 185, 520, 740
C_CROP = (130, 52, 1790, 1046)


def fchip(c, x, y, h, label, icon=None, selected=False, count=None, alert=False, size=17, minw=0):
    ic = h - 14 if icon else 0
    cnt_w = (c.text_w(str(count), 14) + 12) if count is not None else 0
    w = max(minw, 12 + (ic + 5 if icon else 0) + c.text_w(label, size) + (cnt_w + 6 if count is not None else 0) + 10)
    if selected:
        c.rect(x, y, w, h, fill=SELFILL, outline=SELEDGE, r=10, width=1.8)
        c.rect(x + 12, y + h - 6, w - 24, 3, fill=SELEDGE, r=2)
    else:
        c.rect(x, y, w, h, fill=TABFILL, outline=TABEDGE, r=10, width=1.8)
    cx = x + 11
    if icon:
        c.icon(icon, cx, y + 7, ic)
        cx += ic + 5
    c.text(cx, y + h / 2 - 1, label, size, INK, "lm", selected)
    cx += c.text_w(label, size) + 6
    if count is not None:
        if alert:
            c.rect(cx, y + h / 2 - 10, cnt_w, 20, fill=WARN, r=10)
            c.text(cx + cnt_w / 2, y + h / 2, str(count), 13, "#FFFFFF", "mm", True)
        else:
            c.text(cx + cnt_w / 2, y + h / 2, str(count), 14, BROWN if selected else DIM, "mm")
    return w


def search_box(c, x, y, w, h, text, typed=False):
    c.rect(x, y, w, h, fill="#E4E2DE", outline=TABEDGE, r=h // 2, width=1.5)
    cx, cy = x + 18, y + h / 2 - 1
    c.d.ellipse([(cx - 7) * S, (cy - 7) * S, (cx + 5) * S, (cy + 5) * S], outline=GREY, width=2 * S)
    c.d.line([(cx + 3) * S, (cy + 3) * S, (cx + 9) * S, (cy + 9) * S], fill=GREY, width=2 * S)
    c.text(x + 36, y + h / 2, text, 15, INK if typed else "#9A9186", "lm")


def base_canvas(src):
    im = Image.open(src).convert("RGB").resize((W * S, H * S), Image.LANCZOS)
    c = Canvas()
    c.im = im
    c.d = ImageDraw.Draw(im)
    # 擦掉商品区（含滚动条）和购物车内容
    c.d.rectangle([322 * S, 254 * S, 1214 * S, 972 * S], fill=BODY)
    c.d.rectangle([(CX - 4) * S, (CY - 4) * S, (CX + CW + 4) * S, (CY + CH + 4) * S], fill=BODY)
    return c


def save(c, out):
    im = c.im.resize((W, H), Image.LANCZOS).crop(C_CROP)
    im.save(out)
