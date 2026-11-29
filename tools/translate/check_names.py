"""List names whose English does not carry the English of a shorter name they contain (same stage), for the referee.

    python check_names.py <chunks dir> <out dir> <batch name> [min term length 2]
        -> <out dir>/referee_in_<batch>.txt in the referee's format (T = the line as it stands, note = the term it contains)
    python check_names.py --final <final.tsv> <chunks dir> <out file> [min term length 2]
        the same check on a finished table (after the referee's rulings)
Only lines whose speaker label holds "name" are compared. The line's English is the reviewer's when the reviewer
changed it, else the translator's. A hit is a question for the referee, not a verdict.
"""
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import referee_input  # noqa: E402


def norm(s):
    return re.sub(r"[^a-z0-9]+", " ", s.lower().replace("'s", "")).strip()


def from_final(final, chunks):
    import glob
    import json
    who = {}
    for path in glob.glob(os.path.join(chunks, "*.json")):
        c = json.load(open(path, encoding="utf-8"))
        for line in c["lines"]:
            who[(c["chunk"], str(line["n"]))] = line["who"]
    names = []
    with open(final, encoding="utf-8") as f:
        f.readline()
        for l in f:
            chunk, n, key, zh, en, src = l.rstrip("\n").split("\t")
            w = who.get((chunk, n), "")
            if "name" in w:
                names.append((chunk, int(n), w, zh.strip(), en.strip(), False))
    return names


def main(chunks, out, batch, minlen="2"):
    if chunks == "--final":
        names, target, minlen = from_final(out, batch), minlen, "2"
        if len(sys.argv) > 5:
            minlen = sys.argv[5]
    else:
        target = os.path.join(out, f"referee_in_{batch}.txt")
        names = []
        for chunk, tr, rv in referee_input.load(chunks, out):
            for line in chunk["lines"]:
                if "name" not in line["who"]:
                    continue
                n = line["n"]
                v = rv.get(n)
                en = v["en"] if v and v.get("verdict") == "fix" else tr[n]["en"]
                names.append((chunk["chunk"], n, line["who"], line["zh"].strip(), en.strip(), False))
    minlen = int(minlen)
    first = {}
    for c, n, who, zh, en, fixed in names:
        first.setdefault(zh, (c, n, en))
    terms = sorted((z for z in first if len(z) >= minlen), key=len, reverse=True)
    lines, hits = [], 0
    for c, n, who, zh, en, fixed in names:
        rest, found = zh, []
        for t in terms:
            if t != zh and t in rest:
                found.append(t)
                rest = rest.replace(t, " ")
        miss = []
        for t in found:
            ten = norm(first[t][2])
            ten = re.sub(r"^the ", "", ten)
            if ten and ten not in norm(en):
                miss.append(t)
        if miss:
            hits += 1
            lines += [f"## {c} line {n}  [{who}]", f"ZH: {zh}", f"T: {en}", "R: ",
                      "note: contains " + "; ".join(f"{t} = {first[t][2]} ({first[t][0]} line {first[t][1]})" for t in miss), ""]
    with open(target, "w", encoding="utf-8") as f:
        f.write("\n".join(lines))
    print(len(names), "names,", hits, "with a contained name whose English is missing")


if __name__ == "__main__":
    main(*sys.argv[1:5])
