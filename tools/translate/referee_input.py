"""Collect the lines the reviewer changed into one file for the referee, and later apply the rulings.

    python referee_input.py collect <chunks dir> <out dir> <batch name>
        -> <out dir>/referee_in_<batch>.txt        (ZH, T, R and the reviewer's note per disputed line)
    python referee_input.py apply <chunks dir> <out dir> <final.tsv>
        -> final.tsv: chunk, n, key, zh, en, source (T = translator, R = reviewer, X = referee's own line)
A line the reviewer passed keeps the translator's English. A disputed line with no ruling yet keeps
the reviewer's English and is marked R?. Ruling files are read in name order and a later one wins; an "X"
ruling also applies to a line the reviewer passed (used by the name harmonizing pass).
"""
import glob
import json
import os
import sys


def load(chunks, out):
    for path in sorted(glob.glob(os.path.join(chunks, "*.json"))):
        chunk = json.load(open(path, encoding="utf-8"))
        name = chunk["chunk"]
        t = os.path.join(out, f"{name}.t.json")
        r = os.path.join(out, f"{name}.r.json")
        if not os.path.exists(t):
            continue
        tr = {i["n"]: i for i in json.load(open(t, encoding="utf-8"))["items"]}
        rv = {i["n"]: i for i in json.load(open(r, encoding="utf-8"))["items"]} if os.path.exists(r) else {}
        yield chunk, tr, rv


def esc(s):
    return s.replace("\n", "\\n")


def collect(chunks, out, batch):
    lines, n = [], 0
    for chunk, tr, rv in load(chunks, out):
        for line in chunk["lines"]:
            v = rv.get(line["n"])
            if v and v.get("verdict") == "fix":
                n += 1
                lines += [f"## {chunk['chunk']} line {line['n']}  [{line['who']}]",
                          f"ZH: {esc(line['zh'])}",
                          f"T: {esc(tr[line['n']]['en'])}",
                          f"R: {esc(v.get('en', ''))}",
                          f"note: {v.get('note', '')}", ""]
    with open(os.path.join(out, f"referee_in_{batch}.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(lines))
    print(n, "disputed lines")


def apply(chunks, out, final):
    rulings = {}
    for path in sorted(glob.glob(os.path.join(out, "referee_out_*.json"))):  # a later file wins
        for it in json.load(open(path, encoding="utf-8"))["items"]:
            rulings[(it["chunk"], it["n"])] = it
    count = {"T": 0, "R": 0, "X": 0, "R?": 0, "ok": 0}
    with open(final, "w", encoding="utf-8") as f:
        f.write("chunk\tn\tkey\tzh\ten\tsource\n")
        for chunk, tr, rv in load(chunks, out):
            for line in chunk["lines"]:
                n = line["n"]
                en, src = tr[n]["en"], "T"
                v = rv.get(n)
                if v and v.get("verdict") == "fix":
                    ruling = rulings.get((chunk["chunk"], n))
                    if not ruling:
                        en, src = v["en"], "R?"
                    elif ruling["pick"] == "R":
                        en, src = v["en"], "R"
                    elif ruling["pick"] == "X":
                        en, src = ruling["en"], "X"
                    count[src] += 1
                elif (chunk["chunk"], n) in rulings and rulings[(chunk["chunk"], n)]["pick"] == "X":
                    en, src = rulings[(chunk["chunk"], n)]["en"], "X"   # a consistency ruling on a line nobody disputed
                    count["X"] += 1
                else:
                    count["ok"] += 1
                f.write("\t".join([chunk["chunk"], str(n), line["key"], esc(line["zh"]), esc(en), src]) + "\n")
    print(count)


if __name__ == "__main__":
    {"collect": collect, "apply": apply}[sys.argv[1]](*sys.argv[2:5])
