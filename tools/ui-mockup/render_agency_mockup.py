"""房产中介窗口（安居房产）改版概念图：现金一眼可见、选中态更明显、右侧结算分层。

页面：
  1-中介窗口-现金不足.png     用户截图里的场景：现金 ¥1,313.25，租金要 ¥5,318.12
  2-中介窗口-现金充足.png     同一页面，选了“全款购买”，现金够，按钮可点
  3-选中态对照.png            页签、分段按钮、列表项的“现在 / 改后”对照

地图区域直接用游戏截图裁出来，表示地图本身保持现状。示例数值是演示数据。
用法：python tools/ui-mockup/render_agency_mockup.py <输出目录> [游戏截图]
"""
import sys
from pathlib import Path
from PIL import Image, ImageFilter, ImageEnhance

sys.path.insert(0, str(Path(__file__).resolve().parent))
from render_workbench_mockup import (Canvas, W, H, S, PAPER, BAND, CARD, EDGE, INK, DIM, CHROME,
                                     CHROME_INK, GOLD, AMBER, GOOD, WARN, GREY, SEL)

WX, WY, WW, WH = 145, 50, 1630, 972


def blurred_bg(c, bg):
    if bg and Path(bg).exists():
        im = Image.open(bg).convert("RGB").resize((W * S, H * S), Image.LANCZOS).filter(ImageFilter.GaussianBlur(10 * S))
        c.im.paste(ImageEnhance.Brightness(im).enhance(.45))
        c.d = type(c.d)(c.im)


def title_bar(c, cash):
    c.rect(WX, WY, WW, WH, fill=PAPER, outline=EDGE, r=14)
    c.rect(WX, WY, WW, 56, fill=CHROME, r=14)
    c.d.rectangle([WX * S, (WY + 30) * S, (WX + WW) * S, (WY + 56) * S], fill=CHROME)
    c.icon("Agency", WX + 14, WY + 7, 42)
    c.text(WX + 68, WY + 28, "安居房产 · 旧塔店", 26, CHROME_INK, "lm", True)
    # 现金：始终在标题栏里，金色大字
    cw = 250
    cx = WX + WW - 100 - 24 - cw - 160
    c.rect(cx, WY + 8, cw, 40, fill="#4B4742", r=20)
    c.icon("Cash", cx + 6, WY + 10, 36)
    c.text(cx + 48, WY + 20, "现金", 13, "#CFC6B8", "lm")
    c.text(cx + cw - 16, WY + 28, cash, 24, GOLD, "rm", True)
    c.text(WX + WW - 124, WY + 28, "时间已暂停", 16, "#CFC6B8", "rm")
    c.rect(WX + WW - 100, WY + 8, 84, 40, fill="#5A554F", r=10)
    for a, b in (((WX + WW - 66, WY + 18), (WX + WW - 50, WY + 38)), ((WX + WW - 50, WY + 18), (WX + WW - 66, WY + 38))):
        c.d.line([a[0] * S, a[1] * S, b[0] * S, b[1] * S], fill="#FFFFFF", width=3 * S)


def seg(c, x, y, w, h, label, icon, selected, size=21):
    """分段按钮/页签：选中 = 深炭底 + 米色字 + 金色底线 + 图标；未选 = 浅底描边。"""
    if selected:
        c.rect(x, y, w, h, fill=CHROME, r=10)
        c.rect(x + 10, y + h - 5, w - 20, 4, fill=GOLD, r=2)
    else:
        c.rect(x, y, w, h, fill=CARD, outline=EDGE, r=10)
    ic = h - 14 if icon else 0
    tw = c.text_w(label, size) + (ic + 8 if icon else 0)
    cx = x + (w - tw) / 2
    if icon:
        c.icon(icon, cx, y + 5, ic)
        cx += ic + 8
    c.text(cx, y + h / 2 - 1, label, size, CHROME_INK if selected else INK, "lm", True)


def tabs_row(c, y, active):
    x = WX + 14
    w = (WW - 28 - 16) / 3
    for i, (name, icon) in enumerate((("商铺", "Shop"), ("住宅", "Home"), ("我的房产", "Backpack"))):
        seg(c, x + i * (w + 8), y, w, 48, name, icon, i == active, 22)


def agent_strip(c, y):
    x, w = WX + 14, WW - 28
    c.rect(x, y, w, 72, fill=BAND, outline=EDGE, r=10)
    # 头像
    c.rect(x + 12, y + 8, 56, 56, fill=CARD, outline=EDGE, r=28)
    c.icon("Profile", x + 17, y + 13, 46)
    c.text(x + 84, y + 24, "陈启明", 24, INK, "lm", True)
    c.text(x + 84 + c.text_w("陈启明", 24) + 12, y + 25, "片区负责人", 16, DIM, "lm")
    cx = x + 84
    cx += c.chip(cx, y + 40, "熟悉度 0", GREY, 15) + 8
    cx += c.chip(cx, y + 40, "中介费减免 0%", GREY, 15) + 8
    # 负责街道
    sx = x + 560
    c.icon("Station", sx, y + 14, 44)
    c.text(sx + 54, y + 24, "本片区房源 · 旧塔片区", 20, INK, "lm", True)
    c.text(sx + 54, y + 50, "负责街道：旧塔街、兴业街、水塔花路", 16, DIM, "lm")
    # 右侧：商铺数量
    c.text(x + w - 20, y + 24, "可租 6 间", 20, GOOD, "rm", True)
    c.text(x + w - 20, y + 50, "之后可租 3 间", 16, DIM, "rm")


SEL_PIN = (581, 394)  # 截图（1280×759）里“花语花店”选中标记的位置


def apply_spotlight(im, center, r_clear=140, r_full=430, dark=.30):
    """选中房源以外的地图整体压暗一点：中心保持原亮度，向外渐暗。"""
    import numpy as np
    a = np.asarray(im).astype("float32")
    hh, ww = a.shape[:2]
    yy, xx = np.mgrid[0:hh, 0:ww]
    d = np.sqrt((xx - center[0]) ** 2 + (yy - center[1]) ** 2) / S
    t = np.clip((d - r_clear) / (r_full - r_clear), 0, 1)
    t = t * t * (3 - 2 * t)
    a *= (1 - dark * t)[..., None]
    return Image.fromarray(a.astype("uint8"))


def draw_selection(c, px, py):
    """选中的房源：楼体三层描边（白 / 炭 / 金）+ 放大的金环编号标记 + 带箭头的炭色标签。"""
    # 楼体轮廓（示意：真实实现沿楼体凸包描边并轻微呼吸）
    pts = [(px - 36, py - 24), (px + 36, py - 24), (px + 36, py + 28), (px - 36, py + 28)]
    for width, col in ((13, "#FFFFFF"), (8, CHROME), (4, GOLD)):
        c.d.line([(p[0] * S, p[1] * S) for p in pts + [pts[0]]], fill=col, width=width * S, joint="curve")
    c.d.polygon([(p[0] * S, p[1] * S) for p in pts], fill=(224, 187, 115, 70))
    # 标签：炭底 + 金边 + 箭头
    lw, lh = 352, 76
    lx, ly = px - lw / 2, py - 26 - lh
    c.d.polygon([((px - 14) * S, (ly + lh - 2) * S), ((px + 14) * S, (ly + lh - 2) * S), (px * S, (ly + lh + 16) * S)], fill=GOLD)
    c.rect(lx - 2, ly - 2, lw + 4, lh + 4, fill=GOLD, r=14)
    c.rect(lx, ly, lw, lh, fill=CHROME, r=12)
    c.d.polygon([((px - 11) * S, (ly + lh - 1) * S), ((px + 11) * S, (ly + lh - 1) * S), (px * S, (ly + lh + 12) * S)], fill=CHROME)
    c.text(lx + 16, ly + 26, "✓", 20, GOLD, "lm", True)
    c.text(lx + 44, ly + 26, "22　花语花店原址", 21, CHROME_INK, "lm", True)
    cw = c.chip(lx + 44, ly + 42, "正在出租", GOOD, 14, True)
    c.text(lx + 44 + cw + 10, ly + 55, "小型店铺 · 48㎡", 15, "#CFC6B8", "lm")
    # 放大的金环标记（外圈脉动示意）
    c.d.ellipse([(px - 34) * S, (py - 34) * S, (px + 34) * S, (py + 34) * S], outline=(224, 187, 115), width=2 * S)
    c.d.ellipse([(px - 27) * S, (py - 27) * S, (px + 27) * S, (py + 27) * S], fill="#FFFFFF")
    c.d.ellipse([(px - 23) * S, (py - 23) * S, (px + 23) * S, (py + 23) * S], fill=GOLD)
    c.d.ellipse([(px - 18) * S, (py - 18) * S, (px + 18) * S, (py + 18) * S], fill=CHROME)
    c.text(px, py, "22", 19, GOLD, "mm", True)


def map_panel(c, x, y, w, h, bg, spotlight=True):
    c.rect(x, y, w, h, fill=BAND, outline=EDGE, r=10)
    # 工具栏
    c.text(x + 16, y + 24, "旧塔片区 · 商铺集中区", 22, INK, "lm", True)
    tx = x + 280
    # 街道人流：开关样式
    c.rect(tx, y + 8, 150, 32, fill=CHROME, r=16)
    c.rect(tx + 8, y + 14, 38, 20, fill=GOLD, r=10)
    c.d.ellipse([(tx + 28) * S, (y + 16) * S, (tx + 44) * S, (y + 32) * S], fill="#FFFFFF")
    c.text(tx + 56, y + 24, "街道人流", 17, CHROME_INK, "lm", True)
    for i, col in enumerate(("#9EB8D6", "#4F86B8", "#1F4E86")):
        c.rect(tx + 168 + i * 56, y + 14, 18, 20, fill=col, r=3)
        c.text(tx + 192 + i * 56, y + 24, ("少", "中", "多")[i], 15, DIM, "lm")
    bx = x + w - 16
    for label, bw in (("放大这间", 110), ("本片区", 84)):
        c.button(bx - bw, y + 8, bw, 32, label, "light", size=16)
        bx -= bw + 8
    # 缩放
    bx -= 6
    c.rect(bx - 150, y + 8, 150, 32, fill=CARD, outline=EDGE, r=10)
    c.text(bx - 130, y + 24, "−", 22, INK, "mm", True)
    c.text(bx - 75, y + 24, "1.0×", 16, DIM, "mm")
    c.text(bx - 20, y + 24, "+", 22, INK, "mm", True)
    bx -= 158
    c.button(bx - 110, y + 8, 110, 32, "定位中介", "light", size=16)
    # 地图：用截图裁出
    mx, my, mw, mh = x + 4, y + 48, w - 8, h - 48 - 40
    sel_pt = None
    if bg and Path(bg).exists():
        im = Image.open(bg).convert("RGB")
        sw, sh = im.size
        # 截图里地图区域占比（按 1024×607 截图标定）
        box = (int(77 / 1024 * sw), int(176 / 607 * sh), int(675 / 1024 * sw), int(545 / 607 * sh))
        crop = im.crop(box)
        scale = mw / crop.width
        # 选中的房源（花语花店）在截图里的像素位置（1280×759 原图）
        sel_pt = (mx + (SEL_PIN[0] / 1280 * sw - box[0]) * scale, my + (SEL_PIN[1] / 759 * sh - box[1]) * scale)
        crop = crop.resize((int(mw * S), int(crop.height * scale * S)), Image.LANCZOS)
        crop = crop.crop((0, 0, int(mw * S), int(mh * S)))
        if spotlight:
            crop = apply_spotlight(crop, ((sel_pt[0] - mx) * S, (sel_pt[1] - my) * S))
        c.im.paste(crop, (int(mx * S), int(my * S)))
        if spotlight:
            draw_selection(c, sel_pt[0], sel_pt[1])
    # 图例：色块 + 文字
    ly = y + h - 22
    c.text(x + 16, ly, "房源标记", 15, DIM, "lm")
    lx = x + 100
    for col, s in (("#2E7F62", "现在可租"), ("#C99A4B", "之后可租"), ("#7B4FA0", "已购"), ("#2F6BB5", "已租")):
        c.rect(lx, ly - 7, 14, 14, fill=col, r=3)
        c.text(lx + 22, ly, s, 15, INK, "lm")
        lx += 40 + c.text_w(s, 15) + 20
    c.d.ellipse([lx * S, (ly - 7) * S, (lx + 14) * S, (ly + 7) * S], fill=CHROME)
    c.text(lx + 22, ly, "当前中介", 15, INK, "lm")
    c.text(x + w - 16, ly, "点击建筑或标记查看租购条件", 15, DIM, "rm")


def dotted_row(c, x, y, w, label, value, note=None, vcol=INK, minus=False):
    c.text(x, y + 14, label, 18, DIM, "lm")
    lw = c.text_w(label, 18)
    vw = c.text_w(value, 20)
    dot_w = c.text_w("·", 14)
    n = int((w - lw - vw - 36) // max(dot_w, 1))
    c.text(x + lw + 12, y + 20, "·" * max(n, 0), 14, "#C2B8AB", "lm")
    c.text(x + w, y + 14, value, 20, vcol, "rm", True)
    if note:
        c.text(x, y + 36, note, 14, WARN, "lm")


def property_card(c, x, y, w):
    h = 236
    c.rect(x, y, w, h, fill=CARD, outline=EDGE, r=12)
    c.rect(x + 16, y + 14, 56, 56, fill=CHROME, r=12)
    c.text(x + 44, y + 42, "22", 30, GOLD, "mm", True)
    c.text(x + 88, y + 30, "花语花店原址", 28, INK, "lm", True)
    c.chip(x + 88, y + 46, "正在出租", GOOD, 15, True)
    # 户型图
    c.rect(x + 16, y + 82, 128, 84, fill="#FBF8F2", outline=EDGE, r=8)
    c.rect(x + 34, y + 94, 92, 60, fill=None, outline=GREY, r=3, width=2)
    c.rect(x + 78, y + 94, 48, 22, fill=None, outline=GREY, r=2, width=1.5)
    c.text(x + 80, y + 136, "48㎡", 18, DIM, "mm", True)
    c.text(x + 164, y + 96, "小型店铺", 28, SEL, "lm", True)
    c.icon("Shelves", x + 164, y + 118, 34)
    c.text(x + 202, y + 136, "6 个货架", 18, INK, "lm")
    c.icon("Employees", x + 164 + 150, y + 118, 34)
    c.text(x + 202 + 150, y + 136, "4 名员工", 18, INK, "lm")
    # 预计入店
    c.rect(x + 16, y + 176, w - 32, 48, fill=BAND, r=10)
    c.icon("Walk", x + 24, y + 182, 36)
    c.text(x + 68, y + 200, "预计每日入店", 17, DIM, "lm")
    c.text(x + 68 + c.text_w("预计每日入店", 17) + 10, y + 200, "19 人", 24, GOOD, "lm", True)
    c.button(x + w - 16 - 150, y + 182, 150, 36, "商圈详情与试算", "light", size=16)
    return h


def settlement(c, x, y, w, h, cash, due, mode, kind):
    """kind: short = 现金不足；ok = 现金充足"""
    c.rect(x, y, w, h, fill=CARD, outline=EDGE, r=12)
    c.icon("Ledger", x + 12, y + 8, 38)
    c.text(x + 58, y + 27, "办理结算", 22, INK, "lm", True)
    sw = (w - 32 - 8) / 2
    seg(c, x + 16, y + 54, sw, 42, "办理租赁", None, mode == 0, 19)
    seg(c, x + 24 + sw, y + 54, sw, 42, "全款购买", None, mode == 1, 19)
    iw = w - 40
    ix = x + 20
    yy = y + 106
    if mode == 0:
        rows = [("首周租金", "¥2,127.56", None), ("押金（主动退租不退）", "¥2,127.56", None),
                ("中介费（熟悉度 0 · 减免 0%）", "¥1,063", None)]
    else:
        rows = [("全款售价", "¥86,400", None), ("交易费", "¥1,728", None), ("抵扣押金", "− ¥2,127.56", None)]
    for label, val, note in rows:
        dotted_row(c, ix, yy, iw, label, val, note)
        yy += 36
    c.d.line([ix * S, (yy + 2) * S, (ix + iw) * S, (yy + 2) * S], fill="#BDB4A8", width=S)
    yy += 8
    c.text(ix, yy + 22, "本次实付", 22, SEL, "lm", True)
    c.text(ix + iw, yy + 22, due, 34, SEL, "rm", True)
    yy += 52
    # 现金对比块
    cash_v, due_v = float(cash.replace("¥", "").replace(",", "")), float(due.replace("¥", "").replace(",", ""))
    bad = cash_v < due_v
    c.rect(ix, yy, iw, 88, fill="#F1DFD8" if bad else "#E1EADF", outline=WARN if bad else GOOD, r=10, width=1.5)
    c.icon("Cash", ix + 10, yy + 6, 40)
    c.text(ix + 58, yy + 20, "你的现金", 17, DIM, "lm")
    c.text(ix + iw - 14, yy + 20, cash, 24, INK, "rm", True)
    # 进度条
    ratio = min(cash_v / due_v, 1)
    c.rect(ix + 14, yy + 42, iw - 28, 12, fill="#D9CFC0", r=6)
    c.rect(ix + 14, yy + 42, max((iw - 28) * ratio, 12), 12, fill=WARN if bad else GOOD, r=6)
    if bad:
        c.text(ix + 14, yy + 68, "现金还差", 18, WARN, "lm", True)
        c.text(ix + iw - 14, yy + 68, f"¥{due_v - cash_v:,.2f}", 24, WARN, "rm", True)
    else:
        c.text(ix + 14, yy + 68, "办理后余额", 18, GOOD, "lm", True)
        c.text(ix + iw - 14, yy + 68, f"¥{cash_v - due_v:,.2f}", 24, GOOD, "rm", True)
    yy += 100
    if bad:
        c.rect(ix, yy, iw, 50, fill="#D9D3C8", r=10)
        c.text(ix + iw / 2, yy + 25, "现金不足，暂时不能办理", 20, "#6B645B", "mm", True)
    else:
        c.button(ix, yy, iw, 50, "确认全款购买" if mode else "确认租赁", "hot", size=21)


def page(path, bg, cash, due, mode, kind):
    c = Canvas()
    blurred_bg(c, bg)
    title_bar(c, cash)
    tabs_row(c, WY + 64, 0)
    agent_strip(c, WY + 64 + 48 + 8)
    by = WY + 64 + 48 + 8 + 72 + 10
    bh = 700
    map_panel(c, WX + 14, by, 1120, bh, bg)
    dx = WX + 14 + 1120 + 12
    dw = WW - 28 - 1120 - 12
    ph = property_card(c, dx, by, dw)
    settlement(c, dx, by + ph + 10, dw, bh - ph - 10, cash, due, mode, kind)
    # 离开：次级深灰，不再是整条红色
    ey = by + bh + 12
    c.rect(WX + 14, ey, WW - 28, 46, fill=GREY, r=12)
    c.icon("Door", WX + WW / 2 - 130, ey + 5, 36)
    c.text(WX + WW / 2 - 86, ey + 23, "离开 安居房产 · 旧塔店", 20, "#FFFFFF", "lm", True)
    c.im.resize((W, H), Image.LANCZOS).save(path)


def page_compare(path):
    c = Canvas()
    c.rect(0, 0, W, H, fill=PAPER, r=0)
    c.text(60, 50, "选中态：现在 / 改后", 34, INK, "lm", True)
    c.text(60, 90, "现在：选中只比未选中多一点点黄；改后：选中 = 深炭底 + 米色字 + 金色底线，一眼能分出来", 18, DIM, "lm")
    # 左：现在
    for col, (title, x) in enumerate((("现在", 60), ("改后", 990))):
        c.rect(x, 130, 870, 880, fill=BAND, outline=EDGE, r=14)
        c.text(x + 24, 164, title, 28, INK if col else WARN, "lm", True)
        # 页签
        c.text(x + 24, 214, "页签（商铺 / 住宅 / 我的房产）", 17, DIM, "lm")
        w3 = (870 - 48 - 16) / 3
        for i, name in enumerate(("商铺", "住宅", "我的房产")):
            if col == 0:
                sel = i == 0
                c.rect(x + 24 + i * (w3 + 8), 230, w3, 50, fill="#EDD298" if sel else CARD, outline="#956229" if sel else EDGE, r=10)
                c.text(x + 24 + i * (w3 + 8) + w3 / 2, 255, name, 21, INK, "mm", True)
            else:
                seg(c, x + 24 + i * (w3 + 8), 230, w3, 50, name, ("Shop", "Home", "Backpack")[i], i == 0, 22)
        # 分段
        c.text(x + 24, 332, "分段按钮（办理租赁 / 全款购买）", 17, DIM, "lm")
        sw = (870 - 48 - 8) / 2
        for i, name in enumerate(("办理租赁", "全款购买")):
            if col == 0:
                sel = i == 0
                c.rect(x + 24 + i * (sw + 8), 348, sw, 46, fill="#EDD298" if sel else CARD, outline="#956229" if sel else EDGE, r=10)
                c.text(x + 24 + i * (sw + 8) + sw / 2, 371, name, 19, INK, "mm", True)
            else:
                seg(c, x + 24 + i * (sw + 8), 348, sw, 46, name, None, i == 0, 19)
        # 列表选中
        c.text(x + 24, 446, "列表行（选中的店 / 房源）", 17, DIM, "lm")
        for i, (name, st, sc) in enumerate((("宠物用品店 二店", "缺货", WARN), ("我的餐馆", "营业中", GOOD), ("我的电脑店", "营业中", GOOD))):
            y = 466 + i * 84
            sel = i == 0
            if col == 0:
                c.rect(x + 24, y, 822, 72, fill="#E5EBDD" if sel else CARD, outline="#956229" if sel else EDGE, r=10)
            else:
                c.rect(x + 24, y, 822, 72, fill="#F7EBCB" if sel else CARD, outline=AMBER if sel else EDGE, r=10, width=3 if sel else 1)
                if sel:
                    c.rect(x + 24, y + 8, 8, 56, fill=AMBER, r=4)
            c.icon("Shop", x + 46, y + 10, 52)
            c.text(x + 112, y + 36, name, 24, INK, "lm", True)
            c.chip(x + 112 + c.text_w(name, 24) + 14, y + 23, st, sc, 15, True)
            if col == 1 and sel:
                c.text(x + 822, y + 36, "已选中 ›", 18, AMBER, "rm", True)
        # 说明
        notes = ("选中只靠一层很浅的颜色变化，页签和未选页签几乎同色。",) if col == 0 else (
            "页签 / 分段：深炭底；列表行：琥珀边 + 左侧色条 + 浅金底。同一套规则用在所有窗口。",)
        c.text(x + 24, 790, notes[0], 17, WARN if col == 0 else GOOD, "lm", True)
        # 现金
        c.text(x + 24, 850, "现金显示", 17, DIM, "lm")
        if col == 0:
            c.text(x + 24, 890, "旧塔片区 · 本片区房源　现金 ¥1,313.25", 18, INK, "lm")
            c.text(x + 24, 920, "（夹在小字里、与页签重叠，看不清）", 16, WARN, "lm")
        else:
            c.rect(x + 24, 868, 330, 52, fill=CHROME, r=26)
            c.icon("Cash", x + 30, 872, 44)
            c.text(x + 84, 884, "现金", 14, "#CFC6B8", "lm")
            c.text(x + 340, 894, "¥1,313.25", 28, GOLD, "rm", True)
            c.text(x + 380, 894, "标题栏常驻，结算处再列一次", 17, GOOD, "lm", True)
    c.im.resize((W, H), Image.LANCZOS).save(path)


def page_map_compare(path, bg):
    """地图选中态：现在 / 改后（同一张地图截图裁出，同比例）。"""
    c = Canvas()
    c.rect(0, 0, W, H, fill=PAPER, r=0)
    c.text(60, 50, "地图选中态：现在 / 改后", 34, INK, "lm", True)
    c.text(60, 90, "现在：选中的房源只有一个和别的标记同样大小的圆点，还被相邻标记压住，标签也只是普通绿底小字", 18, DIM, "lm")
    im = Image.open(bg).convert("RGB")
    sw, sh = im.size
    scale = 1112 / ((675 - 77) / 1024 * sw)
    pw, ph = 880, 400
    ox = min(SEL_PIN[0] - (pw / 2) / scale, 844 - pw / scale - 2)
    oy = SEL_PIN[1] - 200 / scale
    crop = im.crop((int(ox), int(oy), int(ox + pw / scale), int(oy + ph / scale)))
    crop = crop.resize((pw * S, ph * S), Image.LANCZOS)
    pin = ((SEL_PIN[0] - int(ox)) * scale, (SEL_PIN[1] - int(oy)) * scale)
    for i, (title, x) in enumerate((("现在", 50), ("改后", 990))):
        c.text(x, 150, title, 28, WARN if i == 0 else GOOD, "lm", True)
        img = crop
        if i == 1:
            img = apply_spotlight(crop, (pin[0] * S, pin[1] * S), 150, 430, .30)
        c.im.paste(img, (x * S, 180 * S))
        c.rect(x, 180, pw, ph, fill=None, outline=EDGE, r=2, width=2)
        if i == 1:
            draw_selection(c, x + pin[0], 180 + pin[1])
    notes = (
        ("1", "楼体", "白 / 炭 / 金三层描边 + 浅金底，轮廓轻微呼吸；原来只是比未选中粗 1.5 像素的绿线"),
        ("2", "标记", "选中的标记放大到 44，金环 + 炭底 + 房源编号“22”（和右栏编号一致），点选时弹一下；其余标记缩到 24、略透明"),
        ("3", "标签", "炭底金边，带指向标记的箭头；第一行编号 + 房源名，第二行状态标签 + 面积，一眼能读完"),
        ("4", "周围", "选中房源以外的地图整体压暗约 30%，离选中点越远越暗，选中的楼自然成为画面的亮点"),
    )
    for i, (n, head, text) in enumerate(notes):
        y = 640 + i * 78
        c.rect(50, y, 1820, 66, fill=CARD, outline=EDGE, r=10)
        c.rect(64, y + 13, 40, 40, fill=CHROME, r=20)
        c.text(84, y + 33, n, 22, GOLD, "mm", True)
        c.text(124, y + 33, head, 24, INK, "lm", True)
        c.text(224, y + 33, text, 20, DIM, "lm")
    c.im.resize((W, H), Image.LANCZOS).save(path)


if __name__ == "__main__":
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(".")
    out.mkdir(parents=True, exist_ok=True)
    bg = sys.argv[2] if len(sys.argv) > 2 else None
    page(out / "1-中介窗口-现金不足.png", bg, "¥1,313.25", "¥5,318.12", 0, "short")
    page(out / "2-中介窗口-现金充足.png", bg, "¥128,640.00", "¥88,128.00", 1, "ok")
    page_compare(out / "3-页签与列表选中态对照.png")
    if bg:
        page_map_compare(out / "4-地图选中态对照.png", bg)
    print("ok", out)
