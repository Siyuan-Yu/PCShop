"""Validate the game catalogs and look for Chinese fallback in Unity QA reports."""

import argparse
from collections import Counter
import csv
import json
from pathlib import Path
import re
from string import Formatter


ROOT = Path(__file__).resolve().parents[2]
RESOURCES = ROOT / "Assets" / "Resources"
FIELDS = ("zh", "en", "ja", "ko", "es", "ptBR", "fr", "zhTW")
CATALOGS = ("menu", "gameplay", "district", "conversation", "events", "shop", "world")
LANGUAGES = ("Chinese", "English", "Japanese", "Korean", "Spanish", "BrazilianPortuguese", "French", "TraditionalChinese")
SIMPLIFIED_IN_JAPANESE = "荫桥云宁顾兰话营设还时吗请队这让进场边气辆产钱闲开门饥饭际档层图页补"
SIMPLIFIED_IN_TRADITIONAL = "荫桥旧云宁顾钞兰话营点设画万买卖厂还时吗请队长这楼让会馆进场县边气团辆产钱闲开门饥饭际档册层与图页补"
HAN = re.compile(r"[\u3400-\u9fff\uf900-\ufaff\U00020000-\U000323af]")
EMPTY_MENU_FIELDS = {"menu_title_line1", "menu_title_aside"}


def placeholders(text):
    return Counter((index, spec) for _, index, spec, _ in Formatter().parse(text) if index is not None)


def check_catalogs(check_fonts):
    keys = set()
    sources = set()
    entries = []
    for catalog in CATALOGS:
        path = RESOURCES / "Localization" / f"{catalog}.json"
        rows = json.loads(path.read_text(encoding="utf-8-sig"))["entries"]
        for row in rows:
            key = row["key"]
            source = row["zh"]
            if key in keys:
                raise ValueError(f"{path.name}: duplicate key {key}")
            keys.add(key)
            if catalog != "menu":
                if source in sources:
                    raise ValueError(f"{path.name}: duplicate runtime source {source!r}")
                sources.add(source)
            expected = placeholders(source)
            for field in FIELDS:
                copy = row[field]
                if not copy and (catalog != "menu" or key not in EMPTY_MENU_FIELDS):
                    raise ValueError(f"{path.name}: empty variant {key}.{field}")
                if placeholders(copy) != expected:
                    raise ValueError(f"{path.name}: mismatched placeholders for {key}.{field}")
        entries.extend(rows)
        print(f"{catalog}: {len(rows)} entries")

    if check_fonts:
        from fontTools.ttLib import TTFont

        for name, fields in (("jp", ("en", "ja", "es", "ptBR", "fr")), ("sc", ("zh", "zhTW", "ko"))):
            with TTFont(RESOURCES / "Fonts" / f"NotoSansCJK{name}-Regular.otf") as font:
                supported = font.getBestCmap()
                for field in fields:
                    missing = {char for row in entries for char in row[field]
                               if not char.isspace() and ord(char) not in supported}
                    if missing:
                        raise ValueError(f"Missing glyphs for {field}: {''.join(sorted(missing))}")


def check_capture(folder):
    misses = []
    patterns = {
        "Chinese": None,
        "Japanese": re.compile(f"[{SIMPLIFIED_IN_JAPANESE}]"),
        "TraditionalChinese": re.compile(f"[{SIMPLIFIED_IN_TRADITIONAL}]"),
    }
    reports = [("events", "slot", "field"), ("stories", "person", "field"), ("ui", "screen", "object")]
    if (folder / "dates.tsv").is_file():
        reports.append(("dates", "chapter", "field"))
    if (folder / "people.tsv").is_file():
        reports.append(("people", "person", "field"))
    for name, context, field in reports:
        with (folder / f"{name}.tsv").open(encoding="utf-8-sig", newline="") as source:
            rows = list(csv.DictReader(source, delimiter="\t", quoting=csv.QUOTE_NONE))
        counts = Counter(row["language"] for row in rows)
        if set(counts) != set(LANGUAGES):
            raise ValueError(f"{name}: expected all eight languages, got {', '.join(counts)}")
        print(f"{name}: {len(rows)} rows from {len({row[context] for row in rows})} sections")
        sections_by_language = {lang: {row[context] for row in rows if row["language"] == lang}
                                for lang in LANGUAGES}
        if any(sections != sections_by_language["Chinese"] for sections in sections_by_language.values()):
            raise ValueError(f"{name}: incomplete section coverage between languages")
        if name == "dates" and len(sections_by_language["Chinese"]) != 50:
            raise ValueError("dates: expected 50 chapters")
        for row in rows:
            language = row["language"]
            pattern = patterns.get(language, HAN)
            text = row["copy"]
            if row[field] == "error" or text == "no-new-visible-text" or pattern is not None and pattern.search(text):
                misses.append((name, row[context], language, text))
    for name, context, language, copy in dict.fromkeys(misses):
        print(f"{name}/{context} [{language}] {copy}")
    return bool(misses)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", type=Path, help="Unity LocalizationRuntimeCapture report directory")
    parser.add_argument("--check-fonts", action="store_true", help="Check bundled font coverage (requires fonttools)")
    args = parser.parse_args()
    check_catalogs(args.check_fonts)
    return int(bool(args.capture and check_capture(args.capture)))


if __name__ == "__main__":
    raise SystemExit(main())
