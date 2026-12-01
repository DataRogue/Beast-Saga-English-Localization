#!/usr/bin/env python3
"""One thing, one English name, also inside sentences. Run from the repository folder.

  python3 tools/qa_terms.py            every text that holds a listed Chinese name must hold its English name
  python3 tools/qa_terms.py <Chinese>  how the texts with this Chinese word it now (to choose a name for the list)

The list is glossary/terms_one_name.tsv. qa_names.py compares whole names with each other; this check looks into
the sentences, where the same sword was once written five ways. Found by the context review of 2026-11-30.
Exit code 1 when a text misses its name, so the release tool can refuse to package.
"""
import collections, glob, os, re, sys

def rows():
    for f in sorted(glob.glob('workspace/text/strings_*.tsv')):
        for i, l in enumerate(open(f, encoding='utf-8', newline='').read().split('\n')):
            if l.startswith('#'): continue
            p = l.rstrip('\r').split('\t')
            if len(p) > 1 and p[1]: yield f, i, p[0], p[1]

def main():
    if len(sys.argv) > 1:
        q = sys.argv[1]; n = 0
        for f, i, z, e in rows():
            if q in z: n += 1; print('%s\n    = %s' % (z[:90], e[:200]))
        print(n, 'texts hold', q); return 0
    terms = []
    for l in open('glossary/terms_one_name.tsv', encoding='utf-8'):
        if l.startswith('#') or not l.strip(): continue
        p = l.rstrip('\n').split('\t'); terms.append((p[0], [x.lower() for x in p[1].split('|')]))
    bad = []; seen = collections.Counter()
    for f, i, z, e in rows():
        for zh, ens in terms:
            if zh in z:
                seen[zh] += 1
                if not any(x in e.lower() for x in ens): bad.append((zh, f, i, z, e))
    os.makedirs('staged/qa', exist_ok=True)
    with open('staged/qa/terms.tsv', 'w', encoding='utf-8') as o:
        for zh, f, i, z, e in bad: o.write('%s\t%s\t%d\t%s\t%s\n' % (zh, os.path.basename(f), i + 1, z, e))
    print('terms: %d names in the list, %d texts hold one, %d texts miss their English name' % (len(terms), sum(seen.values()), len(bad)))
    if bad: print('list: staged/qa/terms.tsv')
    return 1 if bad else 0

if __name__ == '__main__': sys.exit(main())
