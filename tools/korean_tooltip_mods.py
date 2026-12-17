#!/usr/bin/env python3
"""Bind official trade2 bilingual stat IDs to the editable waypoint/tablet dictionaries.

The trade API sometimes formats a negative roll as the opposite and only shows the
singular one-count example; the tooltip shows a positive number in the actual wording.
Only localized forms that keep one unambiguous numeric slot are included.
"""
import argparse
import json
import re
from pathlib import Path


def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def write(path, doc):
    path.write_text(json.dumps(doc, ensure_ascii=False, indent=1) + '\n', encoding='utf-8')


def stats(path, korean=False):
    variants = {}
    for group in read(path)['result']:
        for entry in group['entries']:
            variants.setdefault(entry['id'], set()).add(entry['text'].strip())
    result = {}
    for key, forms in variants.items():
        if len(forms) == 1:
            result[key] = next(iter(forms))
            continue
        # A tooltip on a tablet is the Map variant of a shared Area/Map stat.
        preferred = [v for v in forms if (('\uC9C0\uB3C4' in v and '\uC9C0\uC5ED' not in v) if korean
                                      else re.search(r'\bMap\b', v) and not re.search(r'\bArea\b', v))]
        if len(preferred) == 1:
            result[key] = preferred[0]
    return result


# NFC escaped strings keep this generator usable on Windows PowerShell too.
SINGULAR = re.compile(r'(?<!\d)1(?=(?:\uAC1C|\uB9C8\uB9AC|\uCD08|\uD68C)(?!\d))')
NEGATIONS = {
    "map_player_cooldown_speed_+%_final": ("\uC99D\uD3ED", "\uAC10\uD3ED"),
    "map_affliction_secondary_wave_acceleration_+%": ("\uBE60\uB974\uAC8C", "\uB290\uB9AC\uAC8C"),
    "map_ritual_defer_reward_tribute_cost_+%": ("\uC99D\uAC00", "\uAC10\uC18C"),
    "map_ritual_rewards_reroll_cost_+%_final": ("\uC99D\uAC00", "\uAC10\uC18C"),
}
TABLETS = {
    "Abyss Tablet": "\uC2EC\uC5F0 \uC11C\uD310",
    "Breach Tablet": "\uADE0\uC5F4 \uC11C\uD310",
    "Delirium Tablet": "\uD658\uC601 \uC11C\uD310",
    "Expedition Tablet": "\uD0D0\uD5D8 \uC11C\uD310",
    "Irradiated Tablet": "\uBC29\uC0AC\uB2A5 \uB178\uCD9C \uC11C\uD310",
    "Overseer Tablet": "\uAC10\uB3C5\uAD00 \uC11C\uD310",
    "Ritual Tablet": "\uC758\uC2DD \uC11C\uD310",
    "Temple Tablet": "\uC0AC\uC6D0 \uC11C\uD310",
}
USES = "\uC794\uC5EC \uC0AC\uC6A9 \uD69F\uC218 #\uD68C"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('english_stats', 'korean_stats', 'korean_items'):
        parser.add_argument(name, type=Path)
    args = parser.parse_args()
    en, ko = stats(args.english_stats), stats(args.korean_stats, korean=True)
    official_bases = {entry.get('type') for group in read(args.korean_items)['result']
                      if group['id'] == 'map' for entry in group['entries'] if not entry.get('name')}
    for kind in ('waystones', 'tablets'):
        path = Path('data') / kind / 'mods.json'
        doc = read(path)
        rows = [line for mod in doc['mods'] for line in mod['lines']]
        for line in rows:
            line.pop('ko', None)
            line.pop('koSignedAlias', None)
            en_name = en.get(line.get('trade'))
            value = ko.get(line.get('trade'))
            if not value or not re.search(r'[\uAC00-\uD7A3]', value):
                continue
            n = line['text'].count('#')
            if n > 1:
                continue
            if n == 1 and value.count('#') == 0:
                if len(SINGULAR.findall(value)) != 1:
                    print('Unsupported implicit number:', line['stat'])
                    continue
                value = SINGULAR.sub('#', value)
            elif n == 0 and value.count('#') == 1 and re.search(r'\b(an|one)\b', line['text']):
                value = value.replace('#', '1')
            if n != value.count('#'):
                print('Unsupported placeholder count:', line['stat'])
                continue
            if line.get('tradeNegated'):
                old, new = NEGATIONS[line['stat']]
                assert old in value
                line['koSignedAlias'] = value.replace('#', '-#')
                value = value.replace(old, new)
            elif '-#' in line['text'] and '-#' not in value:
                value = value.replace('#', '-#')
            line['ko'] = value
        if kind == 'tablets':
            assert set(TABLETS.values()) <= official_bases
            for k in doc['kinds']:
                k['ko'] = TABLETS[k['name']]
                implicit = [ko[tid] for tid,e in en.items() if tid.startswith('implicit.')
                            and e.split('\n')[0].strip() == k['implicit'][0]]
                assert len(implicit) == 1 and USES in implicit[0], (k['name'], implicit)
                k['implicitKo'] = [implicit[0].split(USES)[0].strip(', \r\n'), USES]
        doc['koreanSource'] = 'Official global/Kakao trade2/data/stats (same stat IDs); static trade2/data/items tablet base names'
        write(path, doc)
        print(kind, 'Korean rows', sum('ko' in l for l in rows), '/', len(rows))


if __name__ == '__main__':
    main()
