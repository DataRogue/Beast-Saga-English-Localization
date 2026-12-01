#!/usr/bin/env python3
"""Texts a script command of a conversation hands to the screen (GitHub issue 35). Run from the repository folder.

  python3 tools/qa_script_names.py        lists the ones without English; exit 1 when there is one

A dialogue entry can carry a script. Two of its commands take a text the player reads, and no table of the game
holds that text, so the scan of names never met it:
  ChangeActorName("old name", "new name")   the speaker's name from that line on
  SaveNoteData("name")                       the name of a story save
Every other command with Chinese in it takes a key (an item, a quest, a shop, a map); `--all` lists them with the
count of keys that are no row, to look through when the game gets a new command.
"""
import json, glob, re, sys, collections

SHOWN = {'ChangeActorName': 1, 'SaveNoteData': 0}       # command: which text argument is shown
HAN = re.compile(r'[一-鿿]')
CALL = re.compile(r'([A-Za-z_]\w*)\s*\(([^()]*)\)')

def rows():
    out = set()
    for f in glob.glob('workspace/text/strings_*.tsv'):
        for l in open(f, encoding='utf-8'):
            if l and l[0] != '#' and '\t' in l: out.add(l.split('\t', 1)[0])
    return out

def main():
    have = rows()
    known = lambda t: t in have or t.strip() in have
    seen = collections.defaultdict(collections.Counter)
    for l in open('base_ref/scan/dialogue.jsonl', encoding='utf-8'):
        if '"script": ""' in l: continue
        d = json.loads(l)
        s = d.get('script') or ''
        if not HAN.search(s): continue
        for m in CALL.finditer(s):
            for i, a in enumerate(re.findall(r'"([^"]*)"', m.group(2))):
                if HAN.search(a): seen[(m.group(1), i)][a] += 1
    if '--all' in sys.argv:
        for (name, i), c in sorted(seen.items(), key=lambda x: -sum(x[1].values())):
            print(f'{name} arg {i}: {len(c)} texts, {sum(1 for a in c if not known(a))} are no row' + ('   SHOWN' if SHOWN.get(name) == i else ''))
        return 0
    missing = [(name, a) for (name, i), c in seen.items() if SHOWN.get(name) == i for a in c if not known(a)]
    total = sum(len(c) for (name, i), c in seen.items() if SHOWN.get(name) == i)
    for name, a in sorted(missing): print(f'{name}\t{a}')
    print(f'script names: {total} texts, {len(missing)} without English')
    return 1 if missing else 0

if __name__ == '__main__':
    sys.exit(main())
