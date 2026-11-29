"""Add the settled English of the glossary terms a chunk uses to the chunk a translator reads.

    python settle_chunks.py <glossary.tsv> <chunks dir> <out dir>

glossary.tsv columns: zh, en, category, gender, status, note. A term is listed when its Chinese occurs
in the chunk (plain text search, longest terms first; a term found only inside a longer listed term is
left out). A one-character term is listed only when it is a speaker label in the chunk. People
carry (he)/(she) when the glossary knows it.
"""
import pathlib
import sys


def load(path):
    rows = []
    with open(path, encoding="utf-8") as f:
        head = f.readline().rstrip("\n").split("\t")
        for line in f:
            p = line.rstrip("\n").split("\t")
            r = dict(zip(head, p + [""] * (len(head) - len(p))))
            if r["zh"] and r["en"]:
                rows.append(r)
    rows.sort(key=lambda r: -len(r["zh"]))
    return rows


def settled(text, rows):
    out, masked = [], text
    for r in rows:
        if len(r["zh"]) == 1 and f"[{r['zh']}]" not in text:
            continue      # a one-character name counts only where it is a speaker label
        if r["zh"] in masked:
            out.append(r)
            if len(r["zh"]) > 1:
                masked = masked.replace(r["zh"], "□" * len(r["zh"]))
    order = {"person": 0, "role": 1, "title": 2, "org": 3, "place": 4, "art": 5, "term": 6}
    out.sort(key=lambda r: (order.get(r["category"], 9), -len(r["zh"]), r["zh"]))
    return out


def main(gloss, src, dst):
    rows = load(gloss)
    dst = pathlib.Path(dst)
    dst.mkdir(parents=True, exist_ok=True)
    for p in sorted(pathlib.Path(src).glob("*.txt")):
        text = p.read_text(encoding="utf-8")
        body = text.split("\n", 6)[-1]
        lines = ["", "SETTLED ENGLISH for terms in this chunk (binding in that sense; found by text search)"]
        for r in settled(body, rows):
            g = f" ({r['gender']})" if r.get("gender") in ("he", "she") else ""
            lines.append(f"{r['zh']} = {r['en']}{g}")
        (dst / p.name).write_text(text + "\n".join(lines) + "\n", encoding="utf-8")
        print(p.name, len(lines) - 2, "terms")


if __name__ == "__main__":
    main(*sys.argv[1:4])
