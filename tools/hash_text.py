#!/usr/bin/env python3
"""Write the text tables as they ship: without the game's Chinese text.

    python tools/hash_text.py [--out DIR]      (default workspace/text_ship/)

workspace/text/strings*.tsv hold "Chinese source TAB English". Shipped like that, every package would carry
the whole script of the game. The plugin only needs to find a text, not to read it, so the shipped table
keys every row on a 64-bit FNV-1a hash of the Chinese (over its UTF-16 code units, as C# sees a string):

    hashed.tsv   h TAB hash TAB English                  a row (the files merged in name order, later wins)
                 c TAB hash TAB English                  a fragment by its text without outer spaces
                 e TAB hash of shape TAB marks TAB English    a line with [emN] marks, found by its shape
                 n TAB hash of shape TAB slots TAB English    a row with number slots (N, K, T, M)

The c, e and n rows are what TextStore.Load works out from the Chinese keys when it reads the plain files;
here they are worked out the same way, so the plugin behaves the same with either. patterns*.tsv and
ui_keys*.tsv are copied as they are (regexes of the game's formats and the game's UI keys).

A hash shared by two different texts stops the tool: the plugin could not tell them apart.
Keep this file and TextStore.cs in step.
"""
import argparse
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
TEXT = REPO / "workspace" / "text"
OUT = REPO / "workspace" / "text_ship"

MARK = "\u0001"
EM_TAG = re.compile(r"\[(/?)em(\d)\]")
NUM_SLOT = re.compile(r"(?<![A-Za-z])[NKTM](?![A-Za-z])")
NUM_EITHER = re.compile(r"(?<![A-Za-z])[NKTM](?![A-Za-z])|-?\d+(?:\.\d+)?")
# char.IsWhiteSpace in .NET
WS = set("\t\n\v\f\r \x85\xa0\u1680\u2028\u2029\u202f\u205f\u3000") | {chr(c) for c in range(0x2000, 0x200B)}


def fnv(s):
    h = 0xcbf29ce484222325
    b = s.encode("utf-16-le", "surrogatepass")
    for i in range(0, len(b), 2):
        h ^= b[i] | (b[i + 1] << 8)
        h = (h * 0x100000001b3) & 0xFFFFFFFFFFFFFFFF
    return h


def hx(s):
    return f"{fnv(s):016x}"


def trim(s):
    a, b = 0, len(s)
    while a < b and s[a] in WS:
        a += 1
    while b > a and s[b - 1] in WS:
        b -= 1
    return s[a:b]


def has_han(s):
    return any(0x4E00 <= ord(c) <= 0x9FFF or 0x3400 <= ord(c) <= 0x4DBF for c in s)


def unescape(s):
    if "\\" not in s:
        return s
    out, i = [], 0
    while i < len(s):
        c = s[i]
        if c == "\\" and i + 1 < len(s):
            i += 1
            d = s[i]
            out.append("\n" if d == "n" else "\t" if d == "t" else "\r" if d == "r" else d)
        else:
            out.append(c)
        i += 1
    return "".join(out)


def escape(s):
    return s.replace("\\", "\\\\").replace("\n", "\\n").replace("\r", "\\r").replace("\t", "\\t")


def lines(path):
    text = path.read_text(encoding="utf-8-sig")
    return re.split(r"\r\n|\r|\n", text)


def build(text_dir=TEXT):
    """{file name: bytes} of the shipped text folder."""
    files = sorted(text_dir.glob("*.tsv"), key=lambda p: p.name.lower())
    rows, em = {}, {}
    out = {}
    for f in files:
        name = f.name.lower()
        if name.startswith("patterns") or name.startswith("ui_keys"):
            out[f.name] = f.read_bytes()
            continue
        for raw in lines(f):
            if not raw or raw[0] == "#":
                continue
            tab = raw.find("\t")
            if tab <= 0:
                continue
            k, v = unescape(raw[:tab]), unescape(raw[tab + 1:])
            if not v:
                continue
            rows[k] = v
            if "[em" in k:
                em[EM_TAG.sub(MARK, k)] = k

    seen = {}
    def check(table, key, h):
        other = seen.setdefault((table, h), key)
        if other != key:
            raise SystemExit(f"hash {h:016x} is shared by two texts in table {table}: {other!r} and {key!r}")

    body = []
    for k, v in rows.items():
        h = fnv(k); check("h", k, h)
        body.append(f"h\t{h:016x}\t{escape(v)}")
    core = {}
    for k, v in rows.items():
        if 1 < len(k) <= 16 and (k[0] == " " or k[-1] == " ") and has_han(k):
            c = trim(k)
            if c and c not in rows and c not in core:
                core[c] = trim(v)
    for c, v in core.items():
        h = fnv(c); check("c", c, h)
        body.append(f"c\t{h:016x}\t{escape(v)}")
    for shape, k in em.items():
        marks = " ".join(m.group(1) + m.group(2) for m in EM_TAG.finditer(k))
        h = fnv(shape); check("e", shape, h)
        body.append(f"e\t{h:016x}\t{marks}\t{escape(rows[k])}")
    for k, v in rows.items():
        if not NUM_SLOT.search(k) or not has_han(k) or not NUM_SLOT.search(v):
            continue
        zh, e = trim(k), trim(v)
        shape = NUM_EITHER.sub(MARK, zh)
        slots = " ".join(m.group(0) for m in NUM_EITHER.finditer(zh))
        h = fnv(shape)      # many rows may share a shape: no collision check here, only across shapes
        other = seen.setdefault(("n", h), shape)
        if other != shape:
            raise SystemExit(f"hash {h:016x} is shared by two number shapes")
        body.append(f"n\t{h:016x}\t{slots}\t{escape(e)}")
    head = ("# Beast Saga English text table (made by tools/hash_text.py). Each row is found by a 64-bit FNV-1a\n"
            "# hash of the game's own text; the game's text itself is not in this file.\n")
    out["hashed.tsv"] = (head + "\n".join(body) + "\n").encode("utf-8")
    left = [n for n, b in out.items() if n != "hashed.tsv" and not n.lower().startswith(("patterns", "ui_keys"))]
    assert not left
    return out, len(rows), len(core), len(em)


def main_out(dest):
    out, n, nc, ne = build()
    dest.mkdir(parents=True, exist_ok=True)
    for old in dest.glob("*.tsv"):
        if old.name not in out:
            old.unlink()
    for name, data in out.items():
        p = dest / name
        if not p.exists() or p.read_bytes() != data:
            p.write_bytes(data)
    print(f"{dest}: {n} rows, {nc} fragments, {ne} marked lines, {len(out) - 1} pattern files")
    return 0


def main():
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--out", type=Path, default=OUT)
    return main_out(ap.parse_args().out)


if __name__ == "__main__":
    sys.exit(main())
