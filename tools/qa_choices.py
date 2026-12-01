#!/usr/bin/env python3
"""Choices are written in sentence case (the owner's ruling; GitHub issue 27 asked for a sweep). Run from the repository folder.

  python3 tools/qa_choices.py            lists the choices in square brackets that still hold a word in Title Case
  python3 tools/qa_choices.py --apply    writes those words small, list in staged/qa/choices_applied.tsv

A choice is a text among two or more answers of the player in the dialogue scan (base_ref/scan/dialogue.jsonl), or a
text whose Chinese starts with a square bracket. Inside "[...]" every word after the first is small, except
  - a name: the English of a glossary entry whose Chinese stands in the same text,
  - what glossary/choice_case_keep.tsv allows: "word<TAB>Fox" (capital words that are names), "name<TAB>Little Black Rabbit" (a name
    of several words), "rx<TAB>regex" (a text that is a title, a line of verse, a notice or a menu entry and stays).
The list of what is left goes to staged/qa/choices.tsv; exit 1 when it is not empty.
"""
import json, glob, os, re, sys, collections

FILES = sorted(glob.glob('workspace/text/strings_run_*.tsv')) + ['workspace/text/strings_proof.tsv', 'workspace/text/strings_hand.tsv']
SMALL = set('a an the of to in on at for and or but with from by as is be it into over than then so if not no'.split())

def choices():
    ents = {}; actors = {}
    for l in open('base_ref/scan/dialogue.jsonl', encoding='utf-8'):
        d = json.loads(l)
        if d['kind'] == 'actor': actors[(d['db'], str(d['id']))] = d['fields'].get('IsPlayer') == 'True'
        elif d['kind'] == 'entry': ents[(d['db'], d['conv'], d['id'])] = d
    text = lambda e: e['fields'].get('Dialogue Text') or e['fields'].get('Menu Text') or ''
    out = set()
    for k, e in ents.items():
        kids = [x for x in ((k[0], c, d) for c, d in e.get('links', [])) if x in ents and text(ents[x])]
        if len(kids) >= 2:
            for x in kids:
                if actors.get((x[0], str(ents[x]['fields'].get('Actor', '')))): out.add(text(ents[x]).replace('\n', '\\n'))
    return out

def keep():
    words = set(); rx = []; phrases = []
    for l in open('glossary/choice_case_keep.tsv', encoding='utf-8'):
        p = l.rstrip('\n').split('\t')
        if l.startswith('#') or len(p) < 2: continue
        if p[0] == 'word': words.update(p[1].split())
        elif p[0] == 'rx': rx.append(re.compile(p[1]))
        elif p[0] == 'name': phrases.append(p[1])
    return words, rx, phrases

def names():
    gl = []
    for l in open('glossary/glossary.tsv', encoding='utf-8'):
        p = l.rstrip('\n').split('\t')
        if len(p) > 1 and p[0] and re.search(r'[A-Z]', p[1]): gl.append((p[0], p[1]))
    for l in open('glossary/terms_one_name.tsv', encoding='utf-8'):
        p = l.rstrip('\n').split('\t')
        if len(p) > 1 and not l.startswith('#'): gl += [(p[0], x) for x in p[1].split('|')]
    by = collections.defaultdict(list)
    for zh, e in gl: by[zh[0]].append((zh, e))
    return by

def flagged(z, e, by, words, phrases):
    """(start, end) of every word in Title Case inside the square brackets of e."""
    cover = [False] * len(e)
    for i in range(len(z)):
        for zh, x in by.get(z[i], ()):
            if z.startswith(zh, i):
                for m in re.finditer(re.escape(x), e):
                    for j in range(m.start(), m.end()): cover[j] = True
    for x in phrases:
        for m in re.finditer(re.escape(x), e):
            for j in range(m.start(), m.end()): cover[j] = True
    for m in re.finditer(r"'[^']*'|\"[^\"]*\"|“[^”]*”", e):
        for j in range(m.start(), m.end()): cover[j] = True
    out = []
    for seg in re.finditer(r'\[([^\[\]]{4,})\]', e):
        if re.fullmatch(r'/?[a-z]+\d*(=.*)?', seg.group(1)): continue
        for part in re.finditer(r'[^.!?:;()]+', seg.group(1)):
            ws = list(re.finditer(r"[A-Za-z][A-Za-z'-]*", part.group(0)))
            off = seg.start(1) + part.start()
            for w in ws[1:]:
                t = w.group(0)
                if t[0].isupper() and not cover[off + w.start()] and t not in words and t != 'I' and not t.startswith("I'") and not t.isupper():
                    out.append((off + w.start(), off + w.end()))
    return out

def main():
    apply = '--apply' in sys.argv
    ch = choices(); by = names(); words, rx, phrases = keep()
    os.makedirs('staged/qa', exist_ok=True)
    left = []; log = []
    for f in FILES:
        lines = open(f, encoding='utf-8', newline='').read().split('\n'); changed = False
        for i, l in enumerate(lines):
            if l.startswith('#'): continue
            p = l.split('\t')
            if len(p) < 2 or '[' not in p[1]: continue
            z, e = p[0], p[1]
            if not (z in ch or z[:1] in '【[' or re.search(r'【[^】]*】', z) and z in ch): continue
            if any(r.search(e) for r in rx): continue
            fl = flagged(z, e, by, words, phrases)
            if not fl: continue
            if apply:
                o = list(e)
                for a, b in fl: o[a:b] = e[a:b].lower()
                p[1] = ''.join(o); lines[i] = '\t'.join(p); changed = True
                log.append('%s\t%d\t%s\t%s\t%s' % (os.path.basename(f), i + 1, z, e, p[1]))
            else: left.append('%s\t%d\t%s\t%s\t%s' % (os.path.basename(f), i + 1, z, e, ' '.join(e[a:b] for a, b in fl)))
        if changed: open(f, 'w', encoding='utf-8', newline='').write('\n'.join(lines))
    if apply:
        open('staged/qa/choices_applied.tsv', 'w', encoding='utf-8').write('\n'.join(log) + '\n')
        print('choices: wrote', len(log), 'texts in sentence case'); return 0
    open('staged/qa/choices.tsv', 'w', encoding='utf-8').write('\n'.join(left) + ('\n' if left else ''))
    print('choices', len(ch), '| bracket choices with a word in Title Case', len(left), '| list: staged/qa/choices.tsv')
    return 1 if left else 0

if __name__ == '__main__': sys.exit(main())
