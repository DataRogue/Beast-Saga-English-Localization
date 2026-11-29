"""Turn a finished table of names into a glossary proposal file, so later chunks get them as settled English.

    python feed_glossary.py <final.tsv> <proposals out.tsv> [who filter ...]

final.tsv is what referee_input.py apply writes (chunk, n, key, zh, en, source). Only lines whose speaker
label in the chunk says they are a name are taken (the label holds the word "name"); pass other words to
widen that. A name keeps the first English it got. Names of one character and longer than 12 characters
are left out (they are sentences or labels, not terms).
"""
import glob
import json
import os
import sys


def main(final, out, *words):
    words = words or ("name",)
    cdir = os.path.join(os.path.dirname(os.path.abspath(final)), "cj")
    who = {}
    for path in glob.glob(os.path.join(cdir, "*.json")):
        c = json.load(open(path, encoding="utf-8"))
        for line in c["lines"]:
            who[line["key"]] = line["who"]
    seen, n = set(), 0
    with open(final, encoding="utf-8") as f, open(out, "w", encoding="utf-8") as o:
        f.readline()
        o.write("zh\ten\tcategory\tgender\tconfidence\tquestion\tnote\n")
        for line in f:
            chunk, num, key, zh, en, src = line.rstrip("\n").split("\t")
            w = who.get(key, "")
            if not any(x in w for x in words) or zh in seen or not (2 <= len(zh) <= 12) or "\\n" in zh:
                continue
            seen.add(zh)
            cat = "person" if w == "character name" else "term"
            o.write("\t".join([zh, en, cat, "", "high", "", f"from the run: {w}; {chunk}"]) + "\n")
            n += 1
    print(n, "names written to", out)


if __name__ == "__main__":
    main(*sys.argv[1:])
