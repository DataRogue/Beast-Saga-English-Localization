"""Write the list a referee reads to make sibling names agree (effects, arts, skills), from a final table.

    python harmonize_input.py <final.tsv> <chunks dir> <out file> <class word> [<class word> ...]
Lists every name line (speaker label holds "name") whose label holds one of the class words, as
`chunk n | label | zh | en`, sorted by the Chinese so siblings sit together.
"""
import glob
import json
import os
import sys


def main(final, chunks, out, *words):
    who = {}
    for path in glob.glob(os.path.join(chunks, "*.json")):
        c = json.load(open(path, encoding="utf-8"))
        for line in c["lines"]:
            who[(c["chunk"], str(line["n"]))] = line["who"]
    rows = []
    with open(final, encoding="utf-8") as f:
        f.readline()
        for l in f:
            chunk, n, key, zh, en, src = l.rstrip("\n").split("\t")
            w = who.get((chunk, n), "")
            if "name" in w and any(x in w for x in words):
                rows.append((zh, chunk, n, w, en))
    rows.sort()
    with open(out, "w", encoding="utf-8") as o:
        for zh, chunk, n, w, en in rows:
            o.write(f"{chunk} {n} | {w} | {zh} | {en}\n")
    print(len(rows), "names listed")


if __name__ == "__main__":
    main(*sys.argv[1:])
