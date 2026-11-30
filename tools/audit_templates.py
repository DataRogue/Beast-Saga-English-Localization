#!/usr/bin/env python3
"""Sentences the game repeats with one name changed ("使用后可以学会制作X的配方。").

For every Chinese sentence shape that occurs with five or more different names,
prints how many English shapes it has and how many rows do not use the name's
own English.  Usage: python3 tools/audit_templates.py [n] [--show <shape part>]
"""
import collections, glob, re, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
files = sorted(glob.glob(str(ROOT / "workspace" / "text" / "strings_run_*.tsv")))
files.append(str(ROOT / "workspace" / "text" / "strings_hand.tsv"))
rows = {}
for f in files:
    for line in open(f, encoding="utf-8"):
        p = line.rstrip("\n").split("\t")
        if len(p) >= 2 and p[0] and p[1]:
            rows[p[0]] = p[1]
han = re.compile(r"[一-鿿]")
names = {z: e for z, e in rows.items()
         if 2 <= len(z) <= 10 and len(han.findall(z)) == len(z) and len(e) <= 40}
by_len = collections.defaultdict(set)
for z in names:
    by_len[len(z)].add(z)
groups = collections.defaultdict(list)
for z, e in rows.items():
    if not 6 <= len(z) <= 40 or "\n" in z:
        continue
    for n in range(10, 1, -1):
        for i in range(0, len(z) - n + 1):
            x = z[i:i + n]
            if x in by_len[n] and x != z:
                groups[z[:i] + "{X}" + z[i + n:]].append((x, z, e))
out = []
for shape, g in groups.items():
    if len({x for x, _, _ in g}) < 5 or len(shape) < 7:
        continue
    shapes = collections.Counter()
    wrong = []
    for x, z, e in g:
        en = names[x]
        if en.lower() in e.lower():
            k = re.compile(re.escape(en), re.I).sub("{X}", e, 1)
        else:
            k = "?"
            wrong.append((x, en, e))
        shapes[k] += 1
    known = [k for k in shapes if k != "?"]
    if len(known) > 1 or wrong:
        out.append((len(wrong) + len(g) - shapes.most_common(1)[0][1], shape, len(g), shapes, wrong))
out.sort(key=lambda t: -t[0])
args = [a for a in sys.argv[1:] if not a.startswith("--")]
show = sys.argv[sys.argv.index("--show") + 1] if "--show" in sys.argv else None
top = int(args[0]) if args and args[0].isdigit() else 30
print(len(out), "sentence shapes with more than one English shape or a differing name")
for score, shape, n, shapes, wrong in out[:top] if not show else out:
    if show and show not in shape:
        continue
    print(f"{shape}  rows {n}, English shapes {len([k for k in shapes if k != '?'])}, other name {len(wrong)}")
    for k, c in shapes.most_common(4 if not show else 20):
        print(f"    {c:4d}  {k[:90]}")
    if show:
        for x, en, e in wrong[:40]:
            print(f"    {x}  {en}  |  {e[:90]}")
