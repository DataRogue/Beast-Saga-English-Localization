"""Read the Dialogue System databases out of sharedassets0.assets (no type tree, so by layout).

The game uses Pixel Crushers' Dialogue System for Unity. Each database is one MonoBehaviour whose
assets (actors, items/quests, variables, conversations, dialogue entries) are lists of fields:
    string title, string value, int type, string typeString ("CustomFieldType_...")
preceded by `int id, int fieldCount`. A dialogue entry's fields are followed by its conversation id.

Output: base_ref/scan/dialogue.jsonl, one object per asset:
    {"db": name, "db_id": path id, "kind": actor|item|variable|conversation|entry|other,
     "id": n, "conv": conversation id (entries), "fields": {title: value}, "types": {title: typeString},
     "links": [[conversation id, entry id]], "cond": condition, "script": script (entries)}
"""
import json
import struct
import sys

import UnityPy

import bs_paths as P

MARK = b"CustomFieldType_"
# A field title is short ("Entry 3 State"), but the writers sometimes pasted a whole line into one
# ("Entry 1 我在官府旁看到一个可怜的小女孩在哭泣，..." in the quest 支线咩咩咩, 134 bytes). A limit of 128
# dropped that quest whole, title and steps (issue 47), so the limit is far above any real title.
TITLE_MAX = 4096


def read_string(d, i, max_len):
    if i + 4 > len(d):
        return None
    ln = struct.unpack_from("<i", d, i)[0]
    if ln < 0 or ln > max_len or i + 4 + ln > len(d):
        return None
    try:
        s = d[i + 4:i + 4 + ln].decode("utf-8")
    except UnicodeDecodeError:
        return None
    return s, i + 4 + ((ln + 3) & ~3)


def read_field(d, i):
    a = read_string(d, i, TITLE_MAX)
    if not a or not a[0].isprintable():
        return None       # blank titles exist: fields the writers added and left empty
    b = read_string(d, a[1], 4_000_000)
    if not b:
        return None
    j = b[1]
    if j + 8 > len(d):
        return None
    ftype = struct.unpack_from("<i", d, j)[0]
    if not 0 <= ftype <= 32:
        return None
    c = read_string(d, j + 4, 64)
    if not c or (c[0] and not c[0].startswith("CustomFieldType_")):
        return None       # the type string is empty on fields the template never touched
    return a[0], b[0], c[0], c[1]


def read_entry_tail(d, i):
    """What follows an entry's conversation id: five ints of flags, the false-condition action,
    the condition priority, the outgoing links (six ints each: from conversation, from entry,
    to conversation, to entry, connector flag, priority), the condition and the script.
    Returns (links as [to conversation, to entry], condition, script) or None if the layout differs."""
    i += 20
    a = read_string(d, i, 32)
    if not a or a[0] not in ("Block", "Passthrough", ""):
        return None
    i = a[1] + 4
    if i + 4 > len(d):
        return None
    count = struct.unpack_from("<i", d, i)[0]
    i += 4
    if not 0 <= count <= 200 or i + 24 * count > len(d):
        return None
    links = []
    for k in range(count):
        v = struct.unpack_from("<6i", d, i + 24 * k)
        links.append([v[2], v[3]])
    i += 24 * count
    cond = read_string(d, i, 100_000)
    if not cond:
        return links, "", ""
    script = read_string(d, cond[1], 100_000)
    return links, cond[0], script[0] if script else ""


def kind_of(fields):
    t = set(fields)
    if "Dialogue Text" in t or "Menu Text" in t or "Sequence" in t:
        return "entry"
    if "Title" in t and ("Actor" in t or "Conversant" in t):
        return "conversation"
    if "IsPlayer" in t:
        return "actor"
    if "Initial Value" in t:
        return "variable"
    if "Is Item" in t or "State" in t:
        return "item"
    return "other"


def parse_database(d):
    """Yield assets in file order: an `int id, int count` header and exactly `count` valid fields."""
    i = 0
    n = len(d)
    unpack = struct.unpack_from
    while i + 16 <= n:
        asset_id, count, tlen = unpack("<iii", d, i)
        if not (0 < count <= 400 and 0 < tlen <= TITLE_MAX and asset_id >= -1) or d[i + 12:i + 28] == MARK:
            i += 4
            continue
        j = i + 8
        fields, types = {}, {}
        ok = True
        marked = 0
        for k in range(count):
            f = read_field(d, j)
            if not f:
                ok = False
                break
            title = f[0] if f[0] not in fields else f"{f[0]}#{k}"
            fields[title] = f[1]
            types[title] = f[2][len("CustomFieldType_"):]
            marked += bool(f[2])
            j = f[3]
        if not ok or (not marked and count < 3):
            i += 4
            continue
        rec = {"kind": kind_of(fields), "id": asset_id, "fields": fields, "types": types}
        if rec["kind"] == "entry" and j + 4 <= n:
            rec["conv"] = unpack("<i", d, j)[0]
            tail = read_entry_tail(d, j + 4)
            if tail:
                rec["links"], rec["cond"], rec["script"] = tail
        yield rec
        i = j


def main():
    env = UnityPy.load(str(P.DATA / "sharedassets0.assets"))
    P.SCAN.mkdir(parents=True, exist_ok=True)
    out = open(P.SCAN / "dialogue.jsonl", "w", encoding="utf-8")
    dbs = 0
    for obj in env.objects:
        if obj.type.name != "MonoBehaviour" or obj.byte_size < 4096:
            continue
        d = obj.get_raw_data()
        if d.count(MARK) < 20 or b"Dialogue Text" not in d:
            continue
        name = read_string(d, 28, 256)
        name = name[0] if name else ""
        dbs += 1
        n = 0
        for rec in parse_database(d):
            rec["db"] = name
            rec["db_id"] = obj.path_id
            out.write(json.dumps(rec, ensure_ascii=False) + "\n")
            n += 1
        print(f"{name:30s} id {obj.path_id:6d} {len(d):9d} bytes {n:7d} assets", flush=True)
    print(dbs, "databases")


if __name__ == "__main__":
    sys.exit(main())
