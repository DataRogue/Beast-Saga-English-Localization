#!/usr/bin/env python3
"""Show a dialogue line or a choice in its place: the nodes that lead to it, the choices offered beside it
and the nodes that follow, each with its current English. Run from the repository folder.

  python3 tools/dialogue_context.py <Chinese text or a part of it> [--depth 2] [--max 3] [--exact]

The owner's rule of 2026-11-30: a line or a choice is never translated or reworded alone; read what comes
before it, what comes after it and every choice beside it first. Reads base_ref/scan/dialogue.jsonl (the
conversations, by their links) and workspace/text/strings_*.tsv (the English).
"""
import glob, json, sys, collections

def english():
    en = {}
    for f in sorted(glob.glob('workspace/text/strings_*.tsv')):
        for l in open(f, encoding='utf-8', newline='').read().split('\n'):
            if l.startswith('#'): continue
            p = l.split('\t')
            if len(p) > 1: en[p[0].replace('\\n', '\n')] = p[1]; en[p[0]] = p[1]
    return en

def load():
    ents, actors, convs = {}, {}, {}
    for l in open('base_ref/scan/dialogue.jsonl', encoding='utf-8'):
        j = json.loads(l)
        if j['kind'] == 'entry': ents[(j['db'], j['conv'], j['id'])] = j
        elif j['kind'] == 'actor': actors[(j['db'], str(j['id']))] = j['fields'].get('Display Name') or j['fields'].get('Name', '')
        elif j['kind'] == 'conversation': convs[(j['db'], j['id'])] = j['fields'].get('Title', '')
    parents = collections.defaultdict(list)
    for k, e in ents.items():
        for c, d in e.get('links', []): parents[(k[0], c, d)].append(k)
    return ents, actors, convs, parents

def text(e):
    f = e['fields']
    return f.get('Dialogue Text') or f.get('Menu Text') or ''

def show(k, ents, actors, en, mark='  '):
    e = ents.get(k)
    if e is None: print(mark, k, '(missing)'); return
    t = text(e); who = actors.get((k[0], e['fields'].get('Actor', '')), '?')
    cond = (' if ' + e['cond']) if e.get('cond') else ''
    print('%s[%s] %s: %s%s' % (mark, k[2], who, t.replace('\n', '\\n') or '(no text)', cond))
    if t: print('%s      = %s' % (mark, en.get(t, en.get(t.replace('\n', '\\n'), '(no row)'))))

def walk(k, ents, nxt, depth, seen):
    out = []
    for n in nxt(k):
        if n in seen: continue
        seen.add(n)
        # a node without text is a junction: look through it without spending depth
        d = depth if not text(ents.get(n, {'fields': {}})) else depth - 1
        out.append(n)
        if d > 0: out += walk(n, ents, nxt, d, seen)
    return out

def main():
    a = [x for x in sys.argv[1:] if not x.startswith('--')]
    depth = int(sys.argv[sys.argv.index('--depth') + 1]) if '--depth' in sys.argv else 2
    mx = int(sys.argv[sys.argv.index('--max') + 1]) if '--max' in sys.argv else 3
    if '--depth' in sys.argv: a.remove(str(depth))
    if '--max' in sys.argv: a.remove(str(mx))
    if not a: print(__doc__); return
    q = a[0].replace('\\n', '\n')
    ents, actors, convs, parents = load(); en = english()
    hits = [k for k, e in ents.items() if (text(e) == q if '--exact' in sys.argv else q in text(e))]
    print('%d places hold this text' % len(hits))
    done = set()
    for k in hits:
        sig = (text(ents[k]), tuple(text(ents[p]) for p in parents[k] if p in ents), tuple(text(ents.get((k[0], c, d), {'fields': {}})) for c, d in ents[k].get('links', [])))
        if sig in done: continue          # the same place in another copy of the database
        done.add(sig)
        if len(done) > mx: print('... more places, raise --max'); break
        print('\n== %s, conversation %s "%s"' % (k[0], k[1], convs.get((k[0], k[1]), '')))
        before = walk(k, ents, lambda x: parents[x], depth, {k})
        print(' before:')
        for b in reversed(before): show(b, ents, actors, en, '   ')
        sib = []
        for p in parents[k]:
            for c, d in ents[p].get('links', []):
                s = (k[0], c, d)
                if s != k and s not in sib: sib.append(s)
        print(' the line:')
        show(k, ents, actors, en, ' > ')
        print(' beside it (%d):' % len(sib))
        for s in sib: show(s, ents, actors, en, '   ')
        print(' after:')
        for n in walk(k, ents, lambda x: [(x[0], c, d) for c, d in ents[x].get('links', [])] if x in ents else [], depth, {k}): show(n, ents, actors, en, '   ')

if __name__ == '__main__': main()
