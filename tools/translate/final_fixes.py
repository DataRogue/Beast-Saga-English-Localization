"""Hand fixes of the final pass, written as referee "X" rulings so that referee_input.py apply carries them.

    python final_fixes.py <final.tsv> <fixes.tsv> <out json>
fixes.tsv: chunk, n, old, new, why (tab separated; old must occur in the line's English exactly once, or the
line is reported and skipped). Rows for the same line are applied in order. A row whose `new` is already in
the line and whose `old` is gone counts as done.
"""
import collections
import json
import sys


def main(final, fixes, out):
    rows = {}
    with open(final, encoding="utf-8") as f:
        f.readline()
        for l in f:
            p = l.rstrip("\n").split("\t")
            rows[(p[0], p[1])] = p[4].replace("\\n", "\n")
    items = collections.OrderedDict()
    bad = 0
    for l in open(fixes, encoding="utf-8"):
        l = l.rstrip("\n")
        if not l or l.startswith("#"):
            continue
        chunk, n, old, new, why = (l.split("\t") + [""])[:5]
        key = (chunk, n)
        cur = items[key]["en"] if key in items else rows.get(key)
        if cur is None:
            print("NO LINE", chunk, n); bad += 1; continue
        if cur.count(old) != 1:
            if old not in cur and new in cur:
                items.setdefault(key, {"chunk": chunk, "n": int(n), "pick": "X", "en": cur, "reason": why})
                continue
            print("NOT ONCE", chunk, n, repr(old), cur.count(old)); bad += 1; continue
        en = cur.replace(old, new)
        if key in items:
            items[key]["en"] = en
            items[key]["reason"] += "; " + why
        else:
            items[key] = {"chunk": chunk, "n": int(n), "pick": "X", "en": en, "reason": why}
    json.dump({"items": list(items.values())}, open(out, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print(len(items), "lines fixed,", bad, "problems")


if __name__ == "__main__":
    main(*sys.argv[1:4])
