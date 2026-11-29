"""Run several chunks in one agent run: build one input file per batch, then split and check one answer file.

    python batch.py make <role> <name> <card.md> <glossary.tsv> <chunk json dir> <chunk text dir> <out dir> <chunk> [<chunk> ...]
    python batch.py check <role> <name> <chunk json dir> <out dir>

role is translate or review. `make` writes <out dir>/<name>.<role>.in.txt: the house card, then each chunk's text.
For review it adds, after each chunk, the translator's lines and what check_terms.py found, so the reviewer needs
no other file. The agent answers in <out dir>/<name>.<role>.json:
    {"chunks": [{"chunk": "p01", "items": [...]}, ...]}
`check` splits that into <out dir>/<chunk>.t.json or .r.json (the same files the one-chunk flow writes) and runs
check_output.py on each. It prints every problem and ends with a count; 0 means the batch is clean.
"""
import json
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).parent))
import check_output  # noqa: E402
import check_terms  # noqa: E402

EXT = {"translate": "t", "review": "r"}


def make(role, name, card, glossary, cjson, ctext, out, *chunks):
    out = pathlib.Path(out)
    out.mkdir(parents=True, exist_ok=True)
    parts = ["=" * 20 + " HOUSE CARD (binding) " + "=" * 20, pathlib.Path(card).read_text(encoding="utf-8")]
    rows = check_terms.load(glossary) if role == "review" else None
    for c in chunks:
        parts.append("=" * 20 + f" CHUNK {c} " + "=" * 20)
        parts.append((pathlib.Path(ctext) / f"{c}.txt").read_text(encoding="utf-8"))
        if role != "review":
            continue
        zh = {x["n"]: x["zh"] for x in json.loads((pathlib.Path(cjson) / f"{c}.json").read_text(encoding="utf-8"))["lines"]}
        res = json.loads((out / f"{c}.t.json").read_text(encoding="utf-8"))
        parts.append(f"--- TRANSLATOR'S ENGLISH for {c} ---")
        hits = []
        for it in res["items"]:
            note = f"   (translator's note: {it['note']})" if it.get("note") else ""
            parts.append(f"{it['n']}: {json.dumps(it['en'], ensure_ascii=False)}{note}")
            for term, shown in check_terms.misses(zh.get(it["n"], ""), it["en"], rows):
                hits.append(f"{it['n']}: {term} = {shown}")
        parts.append(f"--- TERM CHECK for {c}: settled terms whose English was not found (each is a question for you) ---")
        parts.extend(hits or ["none"])
    path = out / f"{name}.{role}.in.txt"
    path.write_text("\n".join(parts) + "\n", encoding="utf-8")
    print(path, path.stat().st_size, "bytes")


def check(role, name, cjson, out):
    out = pathlib.Path(out)
    data = json.loads((out / f"{name}.{role}.json").read_text(encoding="utf-8"))
    bad = 0
    for part in data["chunks"]:
        c = part["chunk"]
        p = out / f"{c}.{EXT[role]}.json"
        p.write_text(json.dumps({"chunk": c, "items": part["items"]}, ensure_ascii=False, indent=1), encoding="utf-8")
        bad += check_output.main(str(pathlib.Path(cjson) / f"{c}.json"), str(p), role) or 0
    print(bad, "chunks with problems" if bad else "problems: the batch is clean")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit({"make": make, "check": check}[sys.argv[1]](*sys.argv[2:]) or 0)
