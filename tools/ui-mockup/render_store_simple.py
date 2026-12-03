"""商店筛选改版（简化版）：只改筛选的逻辑和条件，商品行、购物车、窗口外观全部保持游戏原样。

做法：以游戏实机截图为底，只重画“家具回收”右边的搜索框和下面两排标签；商品行直接从实机截图里裁出来，
按新的筛选结果重新排列，所以行的样子和现在一模一样。

输入：实机截图目录（01-mall-all.png、02-mall-pet.png，1920x1080）
输出：
  家具城-开店必备.png
  家具城-家里睡眠.png
  对比.png   （上：现状；下：开店必备；再下：家里睡眠）

用法：python tools/ui-mockup/render_store_simple.py <实机截图目录> <输出目录>
"""
import sys
from pathlib import Path
from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).resolve().parent))
import render_store_overlay as ov
from render_store_overlay import (BODY, INK, DIM, BROWN, WARN, S, W, H, C_CROP, GX, GW, fchip, search_box, base_canvas)
import render_workbench_mockup as wb

ROW_X0, ROW_X1 = 329, 1197     # 商品行裁剪范围（含右侧数量框）
ROW_H = 80
ROW_PITCH = 82


def grab_rows(src, tops):
    im = Image.open(src).convert("RGB")
    return [im.crop((ROW_X0, t - 2, ROW_X1, t - 2 + ROW_H)) for t in tops]


# 01-mall-all.png（“全部”）里各行的上沿；02-mall-pet.png（宠物用品店）里各行的上沿
ALL = {"单门冰箱": 367, "双门冰箱": 449, "弹簧床": 531, "实木床": 613, "实木衣柜": 695, "落地扇": 777, "二手冷暖空调": 859}
PET = {"货架": 320, "加固货架": 402, "重型货架": 484, "收银台": 566}


def tabs(c, y, label, items, sel, badge=None):
    """一排标签；样式和游戏现有的一样（选中金底 + 琥珀描边 + 下划线），只是高度略小。"""
    c.text(GX - 6, y + 22, label, 16, DIM, "lm")
    x = GX + 52
    for i, s in enumerate(items):
        w = fchip(c, x, y, 44, s, None, i == sel, badge[1] if badge and badge[0] == s else None, bool(badge and badge[0] == s), 16)
        x += w + 4


def draw_scroll(c, y0, y1):
    c.rect(1198, y0, 7, y1 - y0, fill="#9A9684", r=3)


def page(base_src, out, shop_items, shop_sel, use_items, use_sel, hint, rows, badge=None, query="搜索家具名字"):
    c = base_canvas(base_src)
    # 搜索框放在“家具回收”右边
    search_box(c, 490, 222, 250, 32, query, typed=False)
    tabs(c, 262, "适用", shop_items, shop_sel)
    tabs(c, 312, "用途", use_items, use_sel, badge)
    if hint:
        c.text(GX + GW - 6, 292 + 0, "", 14, DIM, "rm")
    y = 372
    if hint:
        c.text(GX + 4, y + 8, hint, 15, BROWN, "lm", True)
        y += 24
    for im in rows:
        c.im.paste(im.resize((im.width * S, im.height * S), Image.LANCZOS), (ROW_X0 * S, y * S))
        y += ROW_PITCH
    draw_scroll(c, 372, 960)
    ov.save(c, out)


SHOPS = ["全部", "家里", "宠物用品店", "电脑店", "模型手办店", "服装店", "二手旧物店", "餐馆"]

if __name__ == "__main__":
    src, dst = Path(sys.argv[1]), Path(sys.argv[2])
    dst.mkdir(parents=True, exist_ok=True)
    all_png, pet_png = src / "01-mall-all.png", src / "02-mall-pet.png"
    pet_rows = dict(zip(PET, grab_rows(pet_png, PET.values())))
    all_rows = dict(zip(ALL, grab_rows(all_png, ALL.values())))

    # 1. 店里 · 宠物用品店 · 开店必备
    page(pet_png, dst / "家具城-开店必备.png", SHOPS, 2,
         ["全部", "开店必备", "货架收银", "客流", "耐心", "冷暖", "储物", "专用设备"], 1,
         "开业必须有的，还缺 2 件：收银台、货架（摆上就算齐）",
         [pet_rows["收银台"], pet_rows["货架"], pet_rows["加固货架"], pet_rows["重型货架"]],
         badge=("开店必备", 2))
    # 2. 家里 · 睡眠（按睡眠质量从高到低）
    page(all_png, dst / "家具城-家里睡眠.png", SHOPS, 1,
         ["全部", "睡眠", "冷暖", "储物", "冰箱", "装饰", "坐卧"], 1,
         "按睡眠质量从高到低排",
         [all_rows["实木床"], all_rows["弹簧床"]])
    # 3. 对比
    cur = Image.open(pet_png).convert("RGB").crop(C_CROP)
    a = Image.open(dst / "家具城-开店必备.png")
    b = Image.open(dst / "家具城-家里睡眠.png")
    bar = 64
    im = Image.new("RGB", (cur.width, (cur.height + bar) * 3), "#26231F")
    d = ImageDraw.Draw(im)
    f = wb.font(34)
    for i, (img, text, col) in enumerate(((cur, "现状（游戏实机截图）", "#9A9186"),
                                          (a, "改后：店里 → 开店必备", "#E0BB73"),
                                          (b, "改后：家里 → 睡眠", "#E0BB73"))):
        y = i * (cur.height + bar)
        d.text((24, y + bar / 2), text, font=f, fill=col, anchor="lm")
        im.paste(img, (0, y + bar))
    im.save(dst / "对比.png")
    print("ok", dst)
