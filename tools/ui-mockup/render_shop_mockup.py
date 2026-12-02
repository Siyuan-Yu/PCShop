"""经营 → 门店：改版概念图。和居家工作台共用同一套外壳与门店组件（render_workbench_mockup.py）。

页面：
  1-经营窗口-门店总览.png     经营窗口（H 键）里的“门店”：卡片总览，问题店排在前面
  2-经营窗口-单店概况.png     选中一家店：概况页（需要处理 + 常用操作），页签按店型显示
  3-居家工作台-单店概况.png   居家工作台“门店”里是同一个组件，只是外面套工作台外壳

示例数值是演示数据。用法：python tools/ui-mockup/render_shop_mockup.py <输出目录> [背景截图]
"""
import sys
from pathlib import Path
from PIL import Image, ImageFilter, ImageEnhance

sys.path.insert(0, str(Path(__file__).resolve().parent))
from render_workbench_mockup import (Canvas, shell, stat_tile, W, H, S, PAPER, BAND, CARD, EDGE, INK, DIM, CHROME,
                                     CHROME_INK, GOLD, AMBER, GOOD, WARN, GREY, SEL)

SHOPS = [
    dict(name="宠物用品店 二店", kind="宠物用品店", street="创业商业街", status=("休息", WARN), today="¥0", net="-¥2,400",
         stock="0", stock_bad=True, alerts=[("Stock", "缺货 3 种"), ("Employees", "无人值守")], btn=("补货", True)),
    dict(name="我的餐馆", kind="餐馆", street="兴业街", status=("营业中", GOOD), today="¥2,507", net="-¥5,415",
         stock="18", stock_bad=False, alerts=[("Procurement", "进货员已排")], btn=("管理", False)),
    dict(name="我的电脑店", kind="电脑店", street="新桥街", status=("营业中", GOOD), today="¥1,840", net="+¥500",
         stock="12", stock_bad=False, alerts=[("Orders", "2 单待交付")], btn=("管理", False)),
]


def window_frame(c, title, active):
    wx, wy, ww, wh = 320, 56, 1280, 968
    c.rect(wx, wy, ww, wh, fill=PAPER, outline=EDGE, r=14)
    c.rect(wx, wy, ww, 56, fill=CHROME, r=14)
    c.d.rectangle([wx * S, (wy + 30) * S, (wx + ww) * S, (wy + 56) * S], fill=CHROME)
    c.icon("Report", wx + 14, wy + 7, 42)
    c.text(wx + 68, wy + 28, title, 26, CHROME_INK, "lm", True)
    c.text(wx + ww - 120, wy + 28, "时间已暂停", 16, "#CFC6B8", "rm")
    c.rect(wx + ww - 100, wy + 8, 84, 40, fill="#5A554F", r=10)
    for a, b in (((wx + ww - 66, wy + 18), (wx + ww - 50, wy + 38)), ((wx + ww - 50, wy + 18), (wx + ww - 66, wy + 38))):
        c.d.line([a[0] * S, a[1] * S, b[0] * S, b[1] * S], fill="#FFFFFF", width=3 * S)
    for i, (name, icon) in enumerate((("门店", "Shop"), ("员工", "Employees"), ("公司", "Brand"))):
        y = wy + 70 + i * 112
        sel = name == active
        c.rect(wx + 12, y, 104, 104, fill=CHROME if sel else CARD, outline=None if sel else EDGE, r=12)
        c.icon(icon, wx + 12 + 24, y + 8, 56)
        c.text(wx + 64, y + 86, name, 19, CHROME_INK if sel else INK, "mm", True)
    return wx + 132, wy + 72, ww - 144, wh - 88


def shop_card(c, x, y, w, shop):
    c.rect(x, y, w, 206, fill=CARD, outline=WARN if shop["btn"][1] else EDGE, r=12, width=2 if shop["btn"][1] else 1)
    c.icon("Shop", x + 16, y + 16, 72)
    c.text(x + 104, y + 36, shop["name"], 27, INK, "lm", True)
    cx = x + 104
    cx += c.chip(cx, y + 62, shop["kind"], GREY, 15) + 8
    cx += c.chip(cx, y + 62, shop["status"][0], shop["status"][1], 15, True) + 8
    c.text(cx + 2, y + 75, shop["street"], 15, DIM, "lm")
    tw = (w - 32 - 24) / 3
    for i, (ic, v, l, col) in enumerate((("Cash", shop["today"], "今日", INK),
                                          ("Report", shop["net"], "近7日", GOOD if shop["net"].startswith("+") else WARN),
                                          ("Stock", shop["stock"], "库存", WARN if shop["stock_bad"] else INK))):
        x0 = x + 16 + i * (tw + 12)
        c.icon(ic, x0, y + 100, 44)
        c.text(x0 + 52, y + 114, v, 23, col, "lm", True)
        c.text(x0 + 52, y + 140, l, 15, DIM, "lm")
    ax = x + 16
    for ic, s in shop["alerts"]:
        bad = ic in ("Stock", "Employees")
        c.icon(ic, ax, y + 160, 34)
        c.text(ax + 40, y + 177, s, 16, WARN if bad else DIM, "lm", True)
        ax += 40 + c.text_w(s, 16) + 22
    b, hot = shop["btn"]
    c.button(x + w - 140, y + 150, 124, 44, b, "hot" if hot else "sec", size=19)


def page_overview(path, bg):
    c = Canvas()
    if bg and Path(bg).exists():
        im = Image.open(bg).convert("RGB").resize((W * S, H * S), Image.LANCZOS).filter(ImageFilter.GaussianBlur(10 * S))
        c.im.paste(ImageEnhance.Brightness(im).enhance(.45))
        c.d = type(c.d)(c.im)
    x, y, w, h = window_frame(c, "经营", "门店")
    # 汇总条 + 全店按钮
    tw = 250
    stat_tile(c, x, y, tw, "Cash", "¥4,347", "今日收入", GOOD)
    stat_tile(c, x + tw + 12, y, tw, "Report", "-¥7,315", "近7日净额", WARN)
    stat_tile(c, x + (tw + 12) * 2, y, tw, "Shop", "2 / 3", "营业中", INK)
    c.button(x + w - 180, y + 4, 180, 44, "全店补货预算", "light", "Procurement", 17)
    c.button(x + w - 180, y + 52, 180, 44, "直供协议账款", "light", "Loans", 17)
    # 卡片：问题店在前
    cw = (w - 16) / 2
    for i, s in enumerate(SHOPS):
        shop_card(c, x + (i % 2) * (cw + 16), y + 116 + (i // 2) * 222, cw, s)
    c.text(x + w / 2, y + h - 38, "点任意一张卡片进入这家店；店再多，卡片按 2 列排，一屏放 8 家，超过后改为 3 列", 15, DIM, "mm")
    c.im.resize((W, H), Image.LANCZOS).save(path)


def shop_detail(c, x, y, w, h, shop, back_label="全部门店"):
    """单店概况：页头 + 页签 + 数字 + 需要处理 + 常用操作。经营窗口和工作台共用。"""
    c.button(x, y, 150, 46, "‹ " + back_label, "light", None, 18)
    c.icon("Shop", x + 166, y - 6, 62)
    c.text(x + 242, y + 22, shop["name"], 30, INK, "lm", True)
    cx = x + 242 + c.text_w(shop["name"], 30) + 14
    cx += c.chip(cx, y + 9, shop["kind"], GREY, 15) + 8
    c.chip(cx, y + 9, shop["status"][0], shop["status"][1], 15, True)
    # 页签：按店型显示（宠物用品店没有订单页）
    ty = y + 66
    tabs = (("Workbench", "概况"), ("Pricing", "定价"), ("Procurement", "采购"), ("Employees", "员工"))
    for i, (ic, s) in enumerate(tabs):
        sel = i == 0
        tx = x + i * 150
        c.rect(tx, ty, 140, 58, fill=CHROME if sel else CARD, outline=None if sel else EDGE, r=12)
        c.icon(ic, tx + 10, ty + 5, 48)
        c.text(tx + 66, ty + 30, s, 21, CHROME_INK if sel else INK, "lm", True)
    c.text(x + 4 * 150 + 16, ty + 30, "订单页只在电脑店、模型店出现", 15, DIM, "lm")
    # 数字
    ky = ty + 78
    n = 4
    tw = (w - 12 * (n - 1)) / n
    for i, (ic, v, l, col) in enumerate((("Cash", shop["today"], "今日收入", INK),
                                          ("Report", shop["net"], "近7日净额", GOOD if shop["net"].startswith("+") else WARN),
                                          ("Stock", shop["stock"], "库存", WARN if shop["stock_bad"] else INK),
                                          ("Walk", "0 / 0", "客流 / 流失", INK))):
        stat_tile(c, x + i * (tw + 12), ky, tw, ic, v, l, col)
    # 需要处理
    ny = ky + 112
    c.card(x, ny, w, 258, "需要处理", "Notice", "3")
    items = (("Stock", "缺货 3 种", [("库存 0", WARN, True)], "补货", True),
             ("Employees", "营业时段无人值守", [("08:00–22:00", GREY, False)], "排班", False),
             ("Procurement", "未安排进货员", [], "安排", False))
    for i, (ic, t, chips, b, hot) in enumerate(items):
        yy = ny + 50 + i * 68
        c.rect(x + 12, yy, w - 24, 60, fill=CARD, outline=EDGE, r=10)
        c.rect(x + 12, yy + 6, 6, 48, fill=WARN if i == 0 else AMBER, r=3)
        c.icon(ic, x + 28, yy + 6, 48)
        c.text(x + 92, yy + 30, t, 22, INK, "lm", True)
        cc = x + 92 + c.text_w(t, 22) + 14
        for s, col, solid in chips:
            cc += c.chip(cc, yy + 17, s, col, 15, solid) + 8
        c.button(x + w - 140, yy + 8, 116, 44, b, "hot" if hot else "sec", size=19)
    # 常用操作
    oy = ny + 274
    c.card(x, oy, w, 232, "常用操作", "Quests")
    acts = (("Clock", "营业时间", "08:00–22:00"), ("Employees", "员工排班", "0 人在岗"), ("Procurement", "本店采购", "缺货 3 种"),
            ("Pricing", "货架定价", "加价 1.15×"), ("Ledger", "收支明细", "近7日 -¥2,400"))
    gw = (w - 24 - 12 * 4) / 5
    for i, (ic, t, sub) in enumerate(acts):
        ax = x + 12 + i * (gw + 12)
        hot = i == 2
        c.rect(ax, oy + 52, gw, 168, fill=CARD, outline=AMBER if hot else EDGE, r=12, width=2.4 if hot else 1)
        c.icon(ic, ax + gw / 2 - 36, oy + 62, 72)
        c.text(ax + gw / 2, oy + 158, t, 22, INK, "mm", True)
        c.text(ax + gw / 2, oy + 190, sub, 16, WARN if hot else DIM, "mm")


def page_window_detail(path, bg):
    c = Canvas()
    if bg and Path(bg).exists():
        im = Image.open(bg).convert("RGB").resize((W * S, H * S), Image.LANCZOS).filter(ImageFilter.GaussianBlur(10 * S))
        c.im.paste(ImageEnhance.Brightness(im).enhance(.45))
        c.d = type(c.d)(c.im)
    x, y, w, h = window_frame(c, "经营", "门店")
    shop_detail(c, x, y, w, h, SHOPS[0])
    c.im.resize((W, H), Image.LANCZOS).save(path)


def page_workbench_detail(path):
    c = Canvas()
    shell(c, "门店", {"今日": 6, "门店": 2})
    x0, y0 = 144, 94
    c.card(x0, y0, 270, 960, "门店", "Shop", "3")
    for i, s in enumerate(SHOPS):
        yy = y0 + 56 + i * 96
        sel = i == 0
        c.rect(x0 + 12, yy, 246, 86, fill=CARD, outline=SEL if sel else EDGE, r=10, width=2.4 if sel else 1)
        c.icon("Shop", x0 + 22, yy + 14, 58)
        c.text(x0 + 92, yy + 30, s["name"], 19, INK, "lm", True)
        c.d.ellipse([(x0 + 92) * S, (yy + 52) * S, (x0 + 104) * S, (yy + 64) * S], fill=s["status"][1])
        c.text(x0 + 112, yy + 58, "缺货" if s["stock_bad"] else s["status"][0], 17, WARN if s["stock_bad"] else GOOD, "lm", True)
    shop_detail(c, x0 + 286, y0 + 6, 1466, 900, SHOPS[0], "总览")
    c.im.resize((W, H), Image.LANCZOS).save(path)


if __name__ == "__main__":
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(".")
    bg = sys.argv[2] if len(sys.argv) > 2 else None
    out.mkdir(parents=True, exist_ok=True)
    page_overview(out / "1-经营窗口-门店总览.png", bg)
    page_window_detail(out / "2-经营窗口-单店概况.png", bg)
    page_workbench_detail(out / "3-居家工作台-单店概况.png")
    print("ok", out)
