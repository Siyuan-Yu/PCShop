"""居家工作台改版概念图：用游戏自带图标（Assets/Resources/UiArt/Icons）和字体直接绘制。

所有页面共用同一个 shell()，所以顶栏、日进度带、侧栏在每一页都完全一致。
示例数值是演示数据，不是游戏真实数据。

用法：python tools/ui-mockup/render_workbench_mockup.py <输出目录>
"""
import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
ICONS = ROOT / "Assets/Resources/UiArt/Icons"
FONT = ROOT / "Assets/Resources/Fonts/NotoSansCJKsc-Regular.otf"
W, H, S = 1920, 1080, 2

PAPER = "#EFECE6"; PAPER2 = "#E2DED5"; BAND = "#E8E2D8"; CARD = "#F4EFE6"; EDGE = "#C2B8AB"
INK = "#2F2C28"; DIM = "#6B645B"; CHROME = "#3A3733"; CHROME_INK = "#FFF8EA"; GOLD = "#E0BB73"
AMBER = "#B8812A"; GOOD = "#3F5F47"; WARN = "#934638"; GREY = "#7A7268"; SEL = "#956229"

_fonts = {}
_icons = {}


def font(size):
    if size not in _fonts:
        _fonts[size] = ImageFont.truetype(str(FONT), int(size * S))
    return _fonts[size]


class Canvas:
    def __init__(self):
        self.im = Image.new("RGB", (W * S, H * S), PAPER)
        self.d = ImageDraw.Draw(self.im)

    def rect(self, x, y, w, h, fill=None, outline=None, r=8, width=1):
        self.d.rounded_rectangle([x * S, y * S, (x + w) * S, (y + h) * S], radius=r * S, fill=fill,
                                 outline=outline, width=int(width * S) if outline else 0)

    def text(self, x, y, s, size=18, fill=INK, anchor="lm", bold=False):
        self.d.text((x * S, y * S), s, font=font(size), fill=fill, anchor=anchor, stroke_width=1 if bold else 0, stroke_fill=fill)

    def text_w(self, s, size=18):
        return self.d.textlength(s, font=font(size)) / S

    def icon(self, name, x, y, size):
        key = (name, size)
        if key not in _icons:
            im = Image.open(ICONS / f"{name}.png").convert("RGBA")
            im = im.resize((int(size * S), int(size * S)), Image.LANCZOS)
            _icons[key] = im
        im = _icons[key]
        self.im.paste(im, (int(x * S), int(y * S)), im)

    def chip(self, x, y, s, color, size=15, solid=False):
        w = self.text_w(s, size) + 18
        if solid:
            self.rect(x, y, w, 26, fill=color, r=13)
            self.text(x + w / 2, y + 13, s, size, "#FFFFFF", "mm", True)
        else:
            self.rect(x, y, w, 26, fill=CARD, outline=color, r=13, width=1.2)
            self.text(x + w / 2, y + 13, s, size, color, "mm", True)
        return w

    def button(self, x, y, w, h, s, kind="sec", icon=None, size=18):
        fill = {"hot": AMBER, "sec": GREY, "light": CARD, "dark": CHROME}[kind]
        fg = INK if kind == "light" else "#FFFFFF"
        self.rect(x, y, w, h, fill=fill, outline=EDGE if kind == "light" else None, r=10)
        tw = self.text_w(s, size) + (h * .75 if icon else 0)
        cx = x + (w - tw) / 2
        if icon:
            self.icon(icon, cx, y + h * .15, h * .7)
            cx += h * .75
        self.text(cx, y + h / 2, s, size, fg, "lm", True)

    def card(self, x, y, w, h, title=None, icon=None, right=None):
        self.rect(x, y, w, h, fill=BAND, outline=EDGE, r=10)
        if title:
            tx = x + 16
            if icon:
                self.icon(icon, x + 12, y + 8, 34)
                tx = x + 54
            self.text(tx, y + 25, title, 21, INK, "lm", True)
        if right:
            self.text(x + w - 16, y + 25, right, 17, DIM, "rm")


def shell(c, active, badges):
    # 顶栏
    c.d.rectangle([0, 0, W * S, 56 * S], fill=CHROME)
    c.icon("Workbench", 14, 7, 42)
    c.text(66, 28, "居家工作台", 24, CHROME_INK, "lm", True)
    x = 300
    for icon, s, col in (("Clock", "1月10日 周一 08:00", CHROME_INK), ("Cash", "¥3,053,518", GOLD),
                         ("Ledger", "¥2,998,795", CHROME_INK), ("Stress", "0/100", CHROME_INK)):
        c.icon(icon, x, 10, 36)
        c.text(x + 44, 28, s, 21, col, "lm", True)
        x += 44 + c.text_w(s, 21) + 40
    # 倍速：暂停 / ▶ / ▶▶ / ▶▶▶
    bx = 1470
    for i in range(4):
        sel = i == 0
        c.rect(bx, 10, 56, 36, fill=AMBER if sel else "#4B4742", r=8)
        cx, cy = bx + 28, 28
        if i == 0:
            for dx in (-6, 3):
                c.d.rectangle([(cx + dx) * S, (cy - 8) * S, (cx + dx + 4) * S, (cy + 8) * S], fill="#FFFFFF")
        else:
            for k in range(i):
                ox = cx - (i - 1) * 6 + k * 12 - 5
                c.d.polygon([(ox * S, (cy - 8) * S), ((ox + 11) * S, cy * S), (ox * S, (cy + 8) * S)], fill="#FFFFFF")
        bx += 64
    c.rect(1812, 8, 84, 40, fill="#5A554F", r=10)
    for a, b in (((1846, 18), (1862, 38)), ((1862, 18), (1846, 38))):
        c.d.line([a[0] * S, a[1] * S, b[0] * S, b[1] * S], fill="#FFFFFF", width=3 * S)
    c.text(1873, 28, "", 1)
    # 日进度带（所有页面一致）
    top, hh = 56, 22
    c.d.rectangle([0, top * S, W * S, (top + hh) * S], fill="#D8D2C7")
    prog = 8 / 24
    c.d.rectangle([0, top * S, int(W * prog) * S, (top + hh) * S], fill="#C99A4B")
    for i in range(1, 4):
        c.d.line([int(W * i / 4) * S, top * S, int(W * i / 4) * S, (top + hh) * S], fill="#A89F92", width=S)
    for i, s in enumerate(("凌晨", "上午", "下午", "夜晚")):
        c.text(W * (i + .5) / 4, top + hh / 2, s, 14, "#5A5148", "mm")
    nx = int(W * prog)
    c.d.rectangle([(nx - 1) * S, top * S, (nx + 1) * S, (top + hh) * S], fill=CHROME)
    c.rect(nx - 36, top + 1, 72, 20, fill=CHROME, r=10)
    c.text(nx, top + 11, "08:00", 14, "#FFFFFF", "mm", True)
    # 侧栏
    tabs = (("今日", "Workbench"), ("门店", "Shop"), ("投资", "Stocks"), ("财务", "Ledger"), ("联系人", "Contacts"))
    for i, (name, icon) in enumerate(tabs):
        y = 98 + i * 112
        sel = name == active
        c.rect(14, y, 112, 104, fill=CHROME if sel else CARD, outline=None if sel else EDGE, r=12)
        c.icon(icon, 14 + 28, y + 8, 56)
        c.text(70, y + 86, name, 19, CHROME_INK if sel else INK, "mm", True)
        n = badges.get(name, 0)
        if n:
            c.d.ellipse([(100) * S, (y + 4) * S, 122 * S, (y + 26) * S], fill=WARN)
            c.text(111, y + 15, str(n), 15, "#FFFFFF", "mm", True)


def row_item(c, x, y, w, icon, title, chips, btn, hot=False, rail=WARN):
    c.rect(x, y, w, 76, fill=CARD, outline=EDGE, r=10)
    c.rect(x, y + 8, 6, 60, fill=rail, r=3)
    c.icon(icon, x + 20, y + 11, 54)
    c.text(x + 92, y + 38, title, 24, INK, "lm", True)
    cx = x + 92 + c.text_w(title, 24) + 18
    for s, col, solid in chips:
        cx += c.chip(cx, y + 25, s, col, 16, solid) + 8
    c.button(x + w - 150, y + 15, 134, 46, btn, "hot" if hot else "sec", size=20)


def stat_tile(c, x, y, w, icon, value, label, color=INK):
    c.rect(x, y, w, 96, fill=CARD, outline=EDGE, r=10)
    c.icon(icon, x + 14, y + 20, 56)
    c.text(x + 84, y + 40, value, 30, color, "lm", True)
    c.text(x + 84, y + 72, label, 16, DIM, "lm")


def page_today(path):
    c = Canvas()
    shell(c, "今日", {"今日": 6, "门店": 2})
    x0, y0 = 144, 94
    # 待办
    c.card(x0, y0, 1000, 630, "待办", "Notice", "6")
    rows = [
        ("Loans", "借款到期", [("3天", WARN, True), ("¥60,000", INK, False)], "还款", True, WARN),
        ("Stocks", "做空担保", [("138%", WARN, True), ("强平线 130%", DIM, False)], "看盘", False, WARN),
        ("Shop", "二店缺货", [("库存 0", AMBER, True)], "补货", False, AMBER),
        ("Employees", "林远航", [("不满意", AMBER, True)], "查看", False, AMBER),
        ("Cooker", "托管提醒", [("缺饭食", GREY, True)], "设置", False, GREY),
        ("Calendar", "晚饭邀约", [("周五 19:30", GREY, True)], "回复", False, GREY),
    ]
    for i, (ic, t, ch, b, hot, rail) in enumerate(rows):
        row_item(c, x0 + 14, y0 + 52 + i * 94, 972, ic, t, ch, b, hot, rail)
    # 经营速览
    c.card(x0, y0 + 646, 1000, 210, "今日经营", "Report")
    tw = 312
    stat_tile(c, x0 + 14, y0 + 646 + 62, tw, "Cash", "¥1,840", "今日收入", GOOD)
    stat_tile(c, x0 + 14 + tw + 16, y0 + 646 + 62, tw, "Report", "+¥500", "近7日净额", GOOD)
    stat_tile(c, x0 + 14 + (tw + 16) * 2, y0 + 646 + 62, tw, "Shop", "1 / 2", "营业中", INK)
    # 右栏
    rx, rw = 1160, 744
    c.card(rx, y0, rw, 330, "状态", "Health")
    stats = (("Health", 100, 100, "100", GOOD), ("Energy", 52, 100, "52", AMBER), ("Hunger", 100, 100, "100", GOOD),
             ("Charm", 50, 100, "50", AMBER), ("Stress", 0, 100, "0", GOOD))
    for i, (ic, v, m, label, col) in enumerate(stats):
        y = y0 + 50 + i * 54
        c.icon(ic, rx + 16, y, 44)
        c.rect(rx + 76, y + 16, 560, 14, fill="#D8D2C7", r=7)
        c.rect(rx + 76, y + 16, max(14, 560 * v / m), 14, fill=col, r=7)
        c.text(rx + rw - 18, y + 23, label, 22, INK, "rm", True)
    c.card(rx, y0 + 346, rw, 196, "生活托管", "Home", "已开 2 / 5")
    toggles = (("Cooker", "吃饭", True), ("MealDelivery", "点饭", True), ("Sleep", "睡觉", False),
               ("Wardrobe", "换衣", False), ("Backpack", "取用", False))
    for i, (ic, s, on) in enumerate(toggles):
        x = rx + 16 + i * 142
        c.rect(x, y0 + 392, 132, 138, fill=CARD if on else "#E8E2D8", outline=GOOD if on else EDGE, r=12, width=2.4 if on else 1)
        c.icon(ic, x + 33, y0 + 400, 66)
        c.text(x + 66, y0 + 505, s, 19, INK if on else DIM, "mm", True)
        if on:
            c.d.ellipse([(x + 104) * S, (y0 + 396) * S, (x + 126) * S, (y0 + 418) * S], fill=GOOD)
            c.text(x + 115, y0 + 407, "✓", 15, "#FFFFFF", "mm", True)
    c.card(rx, y0 + 558, rw, 160, "日程", "Calendar", "全部 ›")
    for i, (t, s) in enumerate((("10:00", "看房"), ("19:30", "晚饭邀约"))):
        y = y0 + 62 + 558 + i * 44
        c.d.ellipse([(rx + 24) * S, (y + 8) * S, (rx + 38) * S, (y + 22) * S], fill=AMBER)
        c.text(rx + 56, y + 15, t, 22, INK, "lm", True)
        c.text(rx + 150, y + 15, s, 22, INK, "lm")
    c.rect(rx, y0 + 734, rw, 122, fill=BAND, outline=EDGE, r=10)
    c.icon("Home", rx + 14, y0 + 750, 64)
    c.text(rx + 92, y0 + 775, "城郊老破小出租屋", 22, INK, "lm", True)
    c.text(rx + 92, y0 + 808, "¥500 / 周  ·  步行", 18, DIM, "lm")
    c.button(rx + rw - 190, y0 + 766, 174, 52, "背包", "light", "Backpack", 21)
    c.im.resize((W, H), Image.LANCZOS).save(path)


def page_shops(path):
    c = Canvas()
    shell(c, "门店", {"今日": 6, "门店": 2})
    x0, y0 = 144, 94
    c.card(x0, y0, 270, 960, "门店", "Shop", "2")
    c.rect(x0 + 12, y0 + 52, 246, 70, fill=CARD, outline=EDGE, r=10)
    c.icon("Report", x0 + 22, y0 + 62, 50)
    c.text(x0 + 84, y0 + 87, "总览", 22, INK, "lm", True)
    for i, (name, dot, money, sel) in enumerate((("宠物用品店", GOOD, "¥1,840", True), ("宠物用品店 二店", WARN, "缺货", False))):
        y = y0 + 136 + i * 96
        c.rect(x0 + 12, y, 246, 86, fill=CARD, outline=SEL if sel else EDGE, r=10, width=2.4 if sel else 1)
        c.icon("Shop", x0 + 22, y + 14, 58)
        c.text(x0 + 92, y + 30, name, 19, INK, "lm", True)
        c.d.ellipse([(x0 + 92) * S, (y + 52) * S, (x0 + 104) * S, (y + 64) * S], fill=dot)
        c.text(x0 + 112, y + 58, money, 18, GOOD if dot == GOOD else WARN, "lm", True)
    mx, mw = x0 + 286, 1466
    c.text(mx, y0 + 26, "宠物用品店", 32, INK, "lm", True)
    c.chip(mx + 200, y0 + 12, "营业中", GOOD, 16, True)
    tw = 360
    for i, (ic, v, l, col) in enumerate((("Cash", "¥1,840", "今日", GOOD), ("Report", "+¥500", "近7日", GOOD),
                                          ("Stock", "12", "库存", INK), ("Notice", "0", "待办", INK))):
        stat_tile(c, mx + i * (tw + 16), y0 + 56, tw, ic, v, l, col)
    ty = y0 + 168
    for i, (ic, s) in enumerate((("Pricing", "定价"), ("Procurement", "采购"), ("Employees", "员工"), ("Orders", "订单"))):
        sel = i == 0
        x = mx + i * 160
        c.rect(x, ty, 150, 64, fill=CHROME if sel else CARD, outline=None if sel else EDGE, r=12)
        c.icon(ic, x + 12, ty + 8, 48)
        c.text(x + 70, ty + 33, s, 22, CHROME_INK if sel else INK, "lm", True)
    # 营业时间 / 加价
    hx = mx + 700
    c.icon("Clock", hx, ty + 10, 44)
    for k, s in enumerate(("08:00", "22:00")):
        c.rect(hx + 54 + k * 112, ty + 12, 100, 40, fill=CARD, outline=EDGE, r=8)
        c.text(hx + 104 + k * 112, ty + 32, s, 18, INK, "mm", True)
    c.rect(hx + 282, ty + 12, 88, 40, fill=CARD, outline=EDGE, r=8)
    c.text(hx + 326, ty + 32, "全天", 18, DIM, "mm", True)
    c.icon("Pricing", hx + 390, ty + 10, 44)
    for k, (s, w_) in enumerate((("−", 40), ("1.15×", 84), ("+", 40))):
        xx = hx + 440 + [0, 46, 136][k]
        c.rect(xx, ty + 12, w_, 40, fill=CARD, outline=EDGE, r=8)
        c.text(xx + w_ / 2, ty + 32, s, 20, INK, "mm", True)
    # 价格表
    py = ty + 80
    c.rect(mx, py, mw, 590, fill=BAND, outline=EDGE, r=10)
    c.text(mx + 20, py + 28, "商品", 17, DIM, "lm")
    c.text(mx + 560, py + 28, "陈列 / 库存", 17, DIM, "mm")
    for k, s in enumerate(("±1", "±5", "±10")):
        sel = k == 1
        xx = mx + 700 + k * 66
        c.rect(xx, py + 10, 58, 36, fill=AMBER if sel else CARD, outline=None if sel else EDGE, r=8)
        c.text(xx + 29, py + 28, s, 18, "#FFFFFF" if sel else INK, "mm", True)
    c.text(mx + 1240, py + 28, "购买欲望", 17, DIM, "mm")
    rows = (("基础猫粮", "3 / 3", 76, .9, GOOD, "高"), ("基础狗粮", "3 / 3", 84, .85, GOOD, "高"),
            ("膨润土猫砂", "3 / 3", 64, .6, AMBER, "中"), ("逗猫棒", "1 / 1", 38, .55, AMBER, "中"),
            ("宠物软球", "1 / 1", 32, .2, WARN, "低"))
    for i, (n, st, p, it, col, lab) in enumerate(rows):
        y = py + 60 + i * 104
        c.rect(mx + 12, y, mw - 24, 92, fill=CARD, outline=EDGE, r=10)
        c.icon("Shelves", mx + 24, y + 16, 60)
        c.text(mx + 100, y + 46, n, 26, INK, "lm", True)
        c.text(mx + 560, y + 46, st, 24, INK, "mm")
        c.rect(mx + 700, y + 20, 56, 52, fill=GREY, r=10); c.text(mx + 728, y + 46, "−", 30, "#FFFFFF", "mm", True)
        c.text(mx + 828, y + 46, f"¥{p}", 30, INK, "mm", True)
        c.rect(mx + 900, y + 20, 56, 52, fill=GREY, r=10); c.text(mx + 928, y + 46, "+", 30, "#FFFFFF", "mm", True)
        c.rect(mx + 1100, y + 38, 300, 16, fill="#D8D2C7", r=8)
        c.rect(mx + 1100, y + 38, 300 * it, 16, fill=col, r=8)
        c.text(mx + 1440, y + 46, lab, 22, col, "rm", True)
    c.button(mx + mw - 220, y0 + 960 - 62, 220, 56, "采购", "hot", "Procurement", 24)
    c.im.resize((W, H), Image.LANCZOS).save(path)


def page_finance(path):
    c = Canvas()
    shell(c, "财务", {"今日": 6, "门店": 2})
    x0, y0 = 144, 94
    tw = 430
    for i, (ic, v, l, col) in enumerate((("Cash", "¥3,053,518", "现金", INK), ("Home", "¥0", "物业", INK),
                                          ("Report", "+¥500", "本周结余", GOOD), ("Loans", "¥60,000", "债务", WARN))):
        stat_tile(c, x0 + i * (tw + 16), y0, tw, ic, v, l, col)
    # 收支图
    c.card(x0, y0 + 112, 940, 700, "收支", "Report")
    for i, s in enumerate(("昨日", "近7日", "本月")):
        sel = i == 1
        c.rect(x0 + 640 + i * 96, y0 + 124, 88, 38, fill=CHROME if sel else CARD, outline=None if sel else EDGE, r=10)
        c.text(x0 + 684 + i * 96, y0 + 143, s, 18, CHROME_INK if sel else INK, "mm", True)
    data = ((420, 260), (380, 300), (0, 40), (520, 360), (610, 420), (450, 380), (1840, 1340))
    base = y0 + 112 + 610
    for i, (inc, exp) in enumerate(data):
        x = x0 + 70 + i * 120
        hi = 380 * inc / 1840
        he = 380 * exp / 1840
        c.rect(x, base - hi, 36, hi, fill=GOOD, r=4)
        c.rect(x + 42, base - he, 36, he, fill=WARN, r=4)
        c.text(x + 18, base - hi - 14, f"{inc}", 15, GOOD, "mm", True)
        c.text(x + 60, base - he - 14, f"{exp}", 15, WARN, "mm", True)
        c.text(x + 40, base + 20, f"1/{4 + i}", 16, DIM, "mm")
    c.icon("Ledger", x0 + 16, y0 + 112 + 640 + 30 - 4, 0.1) if False else None
    c.button(x0 + 700, y0 + 112 + 640 - 40 - 0, 220, 46, "账本", "light", "Ledger", 19) if False else None
    c.button(x0 + 16, y0 + 112 + 640, 224, 46, "完整账本", "light", "Ledger", 20)
    # 资产与借款
    rx, rw = x0 + 956, 796
    c.card(rx, y0 + 112, rw, 360, "资产", "Home")
    for i, (ic, n, v) in enumerate((("Shop", "宠物用品店", "租赁 ¥2,000/周"), ("Shop", "宠物用品店 二店", "租赁 ¥2,400/周"),
                                    ("Home", "城郊老破小出租屋", "住处 ¥500/周"))):
        y = y0 + 112 + 54 + i * 88
        c.rect(rx + 12, y, rw - 24, 78, fill=CARD, outline=EDGE, r=10)
        c.icon(ic, rx + 22, y + 10, 58)
        c.text(rx + 96, y + 39, n, 23, INK, "lm", True)
        c.text(rx + rw - 28, y + 39, v, 20, DIM, "rm")
    c.card(rx, y0 + 488, rw, 324, "借款", "Loans")
    c.rect(rx + 12, y0 + 488 + 56, rw - 24, 100, fill=CARD, outline=WARN, r=10, width=2)
    c.icon("Loans", rx + 24, y0 + 488 + 72, 66)
    c.text(rx + 108, y0 + 488 + 90, "借款 #1", 24, INK, "lm", True)
    c.chip(rx + 220, y0 + 488 + 77, "3天", WARN, 16, True)
    c.text(rx + 108, y0 + 488 + 126, "应还 ¥60,000", 20, DIM, "lm")
    c.button(rx + rw - 170, y0 + 488 + 76, 146, 60, "还款", "hot", None, 24)
    c.card(x0, y0 + 828, 1752, 130, None)
    for i, (ic, s) in enumerate((("Wholesale", "物业与资产"), ("Car", "载具"), ("Racing", "更多资产"))):
        c.button(x0 + 16 + i * 250, y0 + 850, 236, 84, s, "light", ic, 21)
    c.im.resize((W, H), Image.LANCZOS).save(path)


if __name__ == "__main__":
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(".")
    out.mkdir(parents=True, exist_ok=True)
    page_today(out / "1-今日页.png")
    page_shops(out / "2-门店页.png")
    page_finance(out / "3-财务页.png")
    print("ok", out)
