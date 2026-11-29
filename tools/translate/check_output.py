"""Check a translator or reviewer file against its chunk before it is used.

    python check_output.py <chunk.json> <result.json> [translate|review|referee]

Reports: numbers missing or repeated, Chinese left in the English, a tag or placeholder lost or added,
a different count of line breaks, full-width punctuation, empty lines. Exit code 1 when anything is wrong.
"""
import json
import re
import sys

TAG = re.compile(r"\[/?em\d+\]|</?size(?:=\d+)?>|</?color(?:=[^>]*)?>|\[/?color(?:=[^\]]*)?\]|\[/?size(?:=\d+)?\]"
                 r"|\[var=[^\]]*\]|\{t\d+=[^}]*\}|s%|\{\d+\}")
LETTER = re.compile(r"(?<![A-Za-z])[NKTX](?![A-Za-z])")
WIDE = re.compile(r"[，。！？：；（）【】“”‘’、《》「」『』…—]")


def problems(zh, en):
    out = []
    if not en or not en.strip():
        return ["empty"]
    if re.search(r"[一-鿿]", TAG.sub("", en)):
        out.append("Chinese left in")
    a, b = sorted(TAG.findall(zh)), sorted(TAG.findall(en))
    if a != b:
        out.append(f"tags differ: {a} vs {b}")
    if TAG.search(zh) or LETTER.search(zh) and re.search(r"[NKTX] |[NKTX]%| [NKTX]", zh):
        la, lb = sorted(LETTER.findall(TAG.sub("", zh))), sorted(LETTER.findall(TAG.sub("", en)))
        if la and la != lb and not re.search(r"[A-Za-z]{2}", zh):
            out.append(f"number letters differ: {la} vs {lb}")
    if zh.count("\n") != en.count("\n"):
        out.append(f"line breaks {zh.count(chr(10))} vs {en.count(chr(10))}")
    m = WIDE.search(TAG.sub("", en).replace("—", ""))
    if m:
        out.append("full-width punctuation " + m.group())
    # A text may begin or end with line breaks (the game pads some labels that way): the English keeps
    # exactly those, and has no other space at its ends.
    za, zb = len(zh) - len(zh.lstrip("\n")), len(zh) - len(zh.rstrip("\n"))
    ea, eb = len(en) - len(en.lstrip("\n")), len(en) - len(en.rstrip("\n"))
    core = en.strip("\n")
    if (za, zb) != (ea, eb):
        out.append(f"line breaks at the ends: Chinese {za} before and {zb} after, English {ea} and {eb}")
    elif core != core.strip():
        out.append("leading or trailing space")
    return out


def main(chunk_path, result_path, mode="translate"):
    chunk = json.load(open(chunk_path, encoding="utf-8"))
    res = json.load(open(result_path, encoding="utf-8"))
    want = {r["n"]: r for r in chunk["lines"]}
    seen, bad = set(), []
    for it in res.get("items", []):
        n = it.get("n")
        if n not in want:
            bad.append(f"{n}: not a line of this chunk")
            continue
        if n in seen:
            bad.append(f"{n}: repeated")
        seen.add(n)
        if mode == "translate" or it.get("verdict") == "fix" or it.get("pick") == "X":
            for p in problems(want[n]["zh"], it.get("en", "")):
                bad.append(f"{n}: {p}")
        if mode == "review" and it.get("verdict") not in ("ok", "fix"):
            bad.append(f"{n}: verdict {it.get('verdict')!r}")
    if mode != "referee":
        for n in sorted(set(want) - seen):
            bad.append(f"{n}: missing")
    for b in bad:
        print(chunk["chunk"], b)
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main(*sys.argv[1:4]))
