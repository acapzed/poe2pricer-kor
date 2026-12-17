#!/usr/bin/env python3
"""Build the Korean reward-name index from the shipped game catalogue and trade static IDs.

Pass snapshots of https://www.pathofexile.com/api/trade2/data/static and
https://poe.kakaogames.com/api/trade2/data/static, respectively. Trade item results
are intentionally not zipped by order: locales can have different entries or sorting.
"""
import argparse
from collections import defaultdict
import json
from pathlib import Path


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def static_index(path):
    texts = defaultdict(set)
    for group in load(path)["result"]:
        for entry in group["entries"]:
            if entry.get("id") and entry.get("text", "").strip():
                texts[entry["id"]].add(entry["text"].strip())
    return {key: next(iter(values)) for key, values in texts.items() if len(values) == 1}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("english", type=Path)
    parser.add_argument("korean", type=Path)
    parser.add_argument("--catalog", type=Path, default=Path("data/catalog/catalog.json"))
    parser.add_argument("--output", type=Path, default=Path("data/names/ko.json"))
    args = parser.parse_args()

    en = static_index(args.english)
    ko = static_index(args.korean)
    candidates = defaultdict(set)
    for key in en.keys() & ko.keys():
        candidates[en[key]].add(ko[key])
    names = {key: next(iter(values)) for key, values in candidates.items() if len(values) == 1}
    print(f"{len(names)} names paired by official trade ID")

    catalog = load(args.catalog)
    from_catalog = defaultdict(set)
    for item in catalog["items"]:
        if item.get("nameKo", "").strip():
            from_catalog[item["nameEn"]].add(item["nameKo"].strip())
    for key, values in from_catalog.items():
        if key not in names and len(values) == 1:
            names[key] = next(iter(values))
    print(f"{len(names)} total after adding existing game catalogue names")
    args.output.write_text(json.dumps(names, ensure_ascii=False, indent=2, sort_keys=True) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
