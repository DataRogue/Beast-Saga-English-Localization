#!/usr/bin/env python3
"""Every text inside the game's FairyGUI packages has English (GitHub issue 38). Run from the repository folder.

  python3 tools/qa_fgui_strings.py        lists the texts without English; exit 1 when there is one

The first scan took the texts of the screens from the game's own language file (resources.assets, a list its
developers export by hand) and from the text boxes of the packages. A text that sits elsewhere in a package, such
as the entries of a drop-down list ("价格" in the sort list of the bag), and was added after their last export,
was in neither. This reads the whole string table of every package in gamedata/fgui/*_fui.bytes.
Not a text for the player: the names of the package's own pictures and components, and what glossary/fgui_not_shown.tsv lists (designers' notes,
placeholders that the game overwrites).
"""
import glob, os, re, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import fgui

HAN = re.compile(r'[㐀-鿿]')

def rows():
    out = set()
    for f in glob.glob('workspace/text/strings_*.tsv'):
        for l in open(f, encoding='utf-8'):
            if l and l[0] != '#' and '\t' in l: out.add(l.split('\t', 1)[0].replace('\\n', '\n'))
    return out

def skip():
    out = set(); p = 'glossary/fgui_not_shown.tsv'
    if os.path.exists(p):
        for l in open(p, encoding='utf-8'):
            if l.strip() and l[0] != '#': out.add(l.rstrip('\n').split('\t')[0].replace('\\n', '\n'))
    return out

def main():
    have = rows(); no = skip(); missing = {}; total = 0
    for f in sorted(glob.glob('gamedata/fgui/*_fui.bytes')):
        try: pkg = fgui.read_package(open(f, 'rb').read())
        except Exception as e:
            print('cannot read', f, e); continue
        names = set()        # what a designer called a picture or a component, and its file
        for it in pkg['items']:
            for k in ('name', 'file'):
                if it.get(k): names.add(it[k]); names.add(os.path.splitext(it[k])[0])
        for s in pkg['strings']:
            if not s or not HAN.search(s) or s in names: continue
            total += 1
            t = s.replace('\r', '')
            if t in have or t.strip() in have or t in no or t.strip() in no: continue
            missing.setdefault(t, os.path.basename(f)[:-10])
    for t, f in sorted(missing.items(), key=lambda x: (x[1], x[0])):
        print(f + '\t' + t.replace('\n', '\\n'))
    print(f'fgui strings: {total} with Chinese, {len(missing)} without English')
    return 1 if missing else 0

if __name__ == '__main__':
    sys.exit(main())
