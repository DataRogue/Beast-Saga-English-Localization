"""Which texts of the game would the plugin leave Chinese? A check without the game.

    python3 tools/check_coverage.py [--list]

Reads every row of workspace/text/strings*.tsv and looks up, the way the plugin does (exact, without
carriage returns, without outer whitespace, line by line), every shown text of base_ref/game_source.tsv
and every line and choice of base_ref/scan/dialogue.jsonl as the game holds it (with its CR LF line ends).
Texts with [var=...] are left out: the game fills them in first, patterns_game.tsv covers them.
Prints a count per conversation; --list prints the texts too. The scenes s1316 to s1318 (conversations
jun/3669 and MobTalk/10026, 106 lines) are known to be missing.
"""
import collections
import glob
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
HAN = re.compile(r"[一-鿿]")


def unescape(s):
    if "\\" not in s:
        return s
    out, i = [], 0
    while i < len(s):
        c = s[i]
        if c == "\\" and i + 1 < len(s):
            i += 1
            out.append({"n": "\n", "t": "\t", "r": "\r"}.get(s[i], s[i]))
        else:
            out.append(c)
        i += 1
    return "".join(out)


def table():
    t = set()
    for f in sorted(glob.glob(str(ROOT / "workspace" / "text" / "strings*.tsv"))):
        for line in open(f, encoding="utf-8"):
            if line.startswith("#") or "\t" not in line:
                continue
            t.add(unescape(line.split("\t", 1)[0]))
    return t


def found(text, t):
    if text in t:
        return True
    if "\r" in text:
        return found(text.replace("\r", ""), t)
    if text.strip() in t:
        return True
    lines = text.split("\n")
    return len(lines) > 1 and all(not x.strip() or x in t or x.strip() in t for x in lines)


def main(show):
    t = table()
    miss = collections.defaultdict(list)
    for i, line in enumerate(open(ROOT / "base_ref" / "game_source.tsv", encoding="utf-8", newline="\n")):
        p = line.rstrip("\n").split("\t")
        if i == 0 or len(p) < 6 or p[1] != "shown":
            continue
        text = unescape(p[5])
        if "[var=" not in text and not found(text, t):
            miss["/".join(p[4].split("/")[:3])].append(text)
    seen = {x for v in miss.values() for x in v}
    for line in open(ROOT / "base_ref" / "scan" / "dialogue.jsonl", encoding="utf-8"):
        d = json.loads(line)
        if d.get("kind") != "entry":
            continue
        for k in ("Dialogue Text", "Menu Text"):
            text = d["fields"].get(k) or ""
            if not HAN.search(text) or "[var=" in text or found(text, t):
                continue
            plain = text.replace("\r", "")
            if plain in seen or plain.strip() in seen:
                continue
            seen.add(plain)
            miss[f"dlg/{d.get('db')}/{d.get('conv')}"].append(text)
    total = sum(len(v) for v in miss.values())
    for k, v in sorted(miss.items(), key=lambda kv: -len(kv[1])):
        print(len(v), k)
        if show:
            for x in v:
                print("   ", json.dumps(x, ensure_ascii=False)[:160])
    print(total, "texts without English;", len(t), "rows read")
    return 1 if total else 0


if __name__ == "__main__":
    sys.exit(main("--list" in sys.argv))
