"""List the settled terms whose English is missing from a translated line, for the reviewer to judge.

    python check_terms.py <glossary.tsv> <chunk.json> <result.json>     one chunk, before review
    python check_terms.py <glossary.tsv> --final <final.tsv>            a whole final table

A term counts when its Chinese is in the line (longest terms first; a term inside a longer listed term
is not counted twice) and the glossary row is ruled or agreed. Its English must appear in the line,
ignoring case, a leading "the", and a plural or possessive ending. A glossary column `alt` may hold
other accepted forms separated by " | " (turn feral | turned feral).
A hit is a question, not a verdict: the Chinese can be an ordinary word there (气血 as blood, 速度 as
plain speed). The reviewer decides; this only makes sure the question is asked.
Exit code 0 always; prints `chunk n zh = en` per miss and a count.
"""
import json
import re
import sys


def load(path):
    rows = []
    with open(path, encoding="utf-8") as f:
        head = f.readline().rstrip("\n").split("\t")
        for line in f:
            p = line.rstrip("\n").split("\t")
            r = dict(zip(head, p + [""] * (len(head) - len(p))))
            if len(r["zh"]) >= 2 and r.get("status") in ("ruled", "agreed") and r["en"]:
                forms = [r["en"]] + [a for a in r.get("alt", "").split(" | ") if a]
                rows.append((r["zh"], r["en"], [core(x) for x in forms]))
    rows.sort(key=lambda r: -len(r[0]))
    return rows


def core(s):
    s = s.lower().strip()
    return s[4:] if s.startswith("the ") else s


def misses(zh, en, rows):
    low, out = en.lower(), []
    for term, shown, forms in rows:
        if term in zh:
            zh = zh.replace(term, "□" * len(term))
            if not any(re.search(re.escape(f) + r"(?:s|es|'s)?", low) for f in forms):
                out.append((term, shown))
    return out


def main(argv):
    rows = load(argv[0])
    lines = []
    if argv[1] == "--final":
        with open(argv[2], encoding="utf-8") as f:
            f.readline()
            for line in f:
                p = line.rstrip("\n").split("\t")
                lines.append((p[0], p[1], p[3], p[4]))
    else:
        chunk = json.load(open(argv[1], encoding="utf-8"))
        en = {i["n"]: i.get("en", "") for i in json.load(open(argv[2], encoding="utf-8"))["items"]}
        lines = [(chunk["chunk"], l["n"], l["zh"], en.get(l["n"], "")) for l in chunk["lines"]]
    n = 0
    for name, num, zh, en in lines:
        for term, shown in misses(zh, en, rows):
            n += 1
            print(f"{name} {num} {term} = {shown}")
    print(n, "settled terms not found")


if __name__ == "__main__":
    main(sys.argv[1:])
