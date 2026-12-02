"""按运行时成就定义导出 Steam CSV、徽章和总表。需要 Pillow。"""

import csv
import json
import re
from functools import lru_cache
from pathlib import Path

from PIL import Image, ImageDraw, ImageOps


ROOT = Path(__file__).resolve().parent.parent
ASSETS = ROOT / "Assets/Resources"
OUT = ROOT / "docs/steam-achievements"
DEFINITIONS = ROOT / "Assets/Scripts/Core/Session/AchievementCatalog.cs"
VENUE_UI = ROOT / "Assets/Scripts/Game/UI/GameUi.VenueServices.cs"
RULE = re.compile(
    r'new\("(ACH_[A-Z0-9_]+)", AchievementDifficulty\.(\w+), "([^"]+)", "([^"]+)",'
    r'\s*"([^"]+)", "([^"]+)", "([^"]+)", '
)
CATEGORY = re.compile(r'new AchievementCategory\("([^"]+)", "([^"]+)",')
LEVELS = {
    "Easy": ("容易", 1, "#789080"),
    "Progress": ("进阶", 2, "#bc8850"),
    "Rare": ("稀有", 3, "#b47659"),
}
STEAM_LANGUAGES = {
    "english": "en",
    "schinese": "zh",
    "tchinese": "zhTW",
    "japanese": "ja",
    "koreana": "ko",
    "spanish": "es",
    "brazilian": "ptBR",
    "french": "fr",
}
SIZE = 256
DRAW_SIZE = SIZE * 2


def read_groups():
    template = DEFINITIONS.read_text(encoding="utf-8")
    groups = []
    matches = list(CATEGORY.finditer(template))
    for index, match in enumerate(matches):
        end = matches[index + 1].start() if index + 1 < len(matches) else len(template)
        groups.append((match[1], RULE.findall(template[match.end():end])))
    ids = [rule[0] for _, rules in groups for rule in rules]
    if len(ids) != 100 or len(set(ids)) != 100 or any(len(rules) != 10 for _, rules in groups):
        raise ValueError("预期 10 组各 10 个唯一 API 名")
    return groups


def read_item_regions():
    catalog = json.loads((ASSETS / "ItemPortraits/catalog.json").read_text(encoding="utf-8-sig"))
    regions = {}
    for sheet in catalog["sheets"]:
        for index, key in enumerate(sheet["items"]):
            if not key:
                continue
            coordinates = sheet.get("regions", [])
            if index < len(coordinates):
                pos = coordinates[index]
                region = (pos["x"], 1 - pos["y"] - pos["height"], pos["width"], pos["height"])
            else:
                region = (index % 5 / 5, index // 5 / 5, .2, .2)
            regions[key] = (sheet["texture"], region)
    return regions


@lru_cache(maxsize=None)
def load_image(relative_path):
    with Image.open(ASSETS / relative_path) as img:
        return img.convert("RGBA")


@lru_cache(maxsize=1)
def venue_icons():
    source = VENUE_UI.read_text(encoding="utf-8")
    block = re.search(r"enum VenueActivityIcon\s*\{([^}]+)\}", source)[1]
    return [name.strip() for name in block.split(",")]


def emblem(art, item_regions):
    if art.startswith("item:"):
        sheet, (x, y, w, h) = item_regions[art[5:]]
        image = load_image(f"ItemPortraits/{sheet}.png")
        width, height = image.size
        pixels = (round(x * width), round(y * height), round((x + w) * width), round((y + h) * height))
        image = image.crop(pixels)
    elif art.startswith("venue:"):
        index = venue_icons().index(art[6:])
        atlas = load_image("UiArt/VenueActivities.png")
        w, h = atlas.width // 4, atlas.height // 4
        x, y = index % 4 * w, index // 4 * h
        image = atlas.crop((x, y, x + w, y + h))
    else:
        image = load_image(f"UiArt/Icons/{art}.png")
    bounds = image.getchannel("A").point(lambda value: 255 if value > 24 else 0).getbbox()
    if bounds is None:
        raise ValueError(f"图标为空 {art}")
    return image.crop(bounds)


def badge(art, difficulty, item_regions):
    _, diamonds, accent = LEVELS[difficulty]
    canvas = Image.new("RGBA", (DRAW_SIZE, DRAW_SIZE), "#39362f")
    draw = ImageDraw.Draw(canvas)
    draw.rounded_rectangle((19, 18, 492, 493), radius=67, fill="#574d3d", outline="#a98f67", width=5)
    draw.rounded_rectangle((30, 29, 481, 482), radius=58, fill="#e9dfc8", outline="#faf1df", width=4)
    draw.rounded_rectangle((43, 42, 468, 429), radius=50, fill=accent, outline="#6e5339", width=4)
    draw.rounded_rectangle((52, 51, 459, 420), radius=43, fill="#e9dec4")
    art_image = emblem(art, item_regions)
    limit = (352, 310) if ":" in art else (378, 343)
    art_image = ImageOps.contain(art_image, limit, Image.Resampling.LANCZOS)
    canvas.alpha_composite(art_image, ((DRAW_SIZE - art_image.width) // 2, 237 - art_image.height // 2))
    draw.rounded_rectangle((171, 397, 340, 470), radius=26, fill="#453d32", outline="#beab87", width=4)
    for i in range(diamonds):
        x = 256 + 34 * i - 17 * (diamonds - 1)
        draw.polygon(((x, 420), (x + 13, 433), (x, 446), (x - 13, 433)), fill=accent, outline="#f5e6c2", width=2)
    return canvas.convert("RGB").resize((SIZE, SIZE), Image.Resampling.LANCZOS)


def write_csv(name, header, rows):
    with (OUT / name).open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(header)
        writer.writerows(rows)


def export_localization(rows):
    catalog = json.loads((ASSETS / "Localization/gameplay.json").read_text(encoding="utf-8-sig"))
    entries = {entry["key"]: entry for entry in catalog["entries"]}
    localized = []
    for api, _, _, name, description, *_ in rows:
        for field, chinese in (("name", name), ("description", description)):
            key = f"achievement.{api[4:].lower()}.{field}"
            entry = entries[key]
            if entry["zh"] != chinese or any(not entry[code] for code in STEAM_LANGUAGES.values()):
                raise ValueError(f"成就文案缺失或与运行时不一致：{key}")
            localized.append([api, field, *(entry[code] for code in STEAM_LANGUAGES.values())])
    write_csv("achievements-localization.csv", ["api_name", "field", *STEAM_LANGUAGES], localized)


def export():
    groups = read_groups()
    item_regions = read_item_regions()
    icons = OUT / "icons"
    icons.mkdir(parents=True, exist_ok=True)
    sheet = Image.new("RGB", (1024, 1024), "#e9dfc8")
    rows = [rule for _, rules in groups for rule in rules]
    for index, (api, difficulty, art, *_) in enumerate(rows):
        unlocked = badge(art, difficulty, item_regions)
        unlocked.save(icons / f"{api}_ACHIEVED.png", optimize=True)
        ImageOps.grayscale(unlocked).convert("RGB").save(icons / f"{api}_UNACHIEVED.png", optimize=True)
        sheet.paste(unlocked.resize((94, 94), Image.Resampling.LANCZOS), (index % 10 * 102 + 6, index // 10 * 102 + 6))
    sheet.save(OUT / "徽章总览.png", optimize=True)
    write_csv("achievements-definitions.csv",
              ["api_name", "setid", "permission", "spoiler", "archived",
               "progress_stat_name", "progress_stat_min", "progress_stat_max"],
              [(api, "", "Client", "false", "false", "", "", "") for api, *_ in rows])
    export_localization(rows)
    table = ["# 首发成就明细", "", "难度为项目设计分级。Steam 的稀有标记由玩家实际解锁率决定。", "",
             "徽章总览按下表顺序从左到右、从上到下排列。", "",
             "| 玩法 | 容易 | 进阶 | 稀有 | 合计 |",
             "| --- | ---: | ---: | ---: | ---: |"]
    for title, rules in groups:
        counts = [sum(row[1] == level for row in rules) for level in LEVELS]
        table.append(f"| {title} | {counts[0]} | {counts[1]} | {counts[2]} | {len(rules)} |")
    totals = [sum(row[1] == level for row in rows) for level in LEVELS]
    table.append(f"| 合计 | {totals[0]} | {totals[1]} | {totals[2]} | {len(rows)} |")
    for title, rules in groups:
        table.extend(["", f"## {title}", "", "| 成就 | 难度 | 解锁条件 | Steam API 名 |",
                      "| --- | --- | --- | --- |"])
        for api, difficulty, _, name, desc, *_ in rules:
            table.append(f"| [{name}](icons/{api}_ACHIEVED.png) | {LEVELS[difficulty][0]} | {desc} | `{api}` |")
    (OUT / "首发成就明细.md").write_text("\n".join(table) + "\n", encoding="utf-8")


if __name__ == "__main__":
    export()
