"""Cut every shown text of the game into chunks for the full run.

    python tools/translate/full_chunks.py            -> base_ref/run/chunks/ and base_ref/run/manifest.tsv

Order of the run (the manifest's `stage` column):
  1 names   character names, each with two of the character's lines as context    (cNNNN)
  2 data    game data by class, an object's name next to its description          (dNNNN)
  3 other   quest log, interface, books, credits and whatever else is left         (oNNNN)
  4 story   every dialogue database in play order, Remastered set first            (sNNNN)
A text is given out once: the game matches on the Chinese text, so later places show it as context.
Stages 1 to 3 go first so that their names are settled before the story is translated.
Only texts the source table marks as shown are given out. Game text stays under base_ref/.
"""
import collections
import json
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent.parent))
import bs_paths as P  # noqa: E402
import make_chunks as M  # noqa: E402

RUN = P.BASE_REF / "run"
OUT = RUN / "chunks"
NAME_FIELDS = ("_Name", "Name", "overrideName", "MapName", "_Pointname", "QiName", "_UseName")
DATA_NOTE = ("s% is a name the game fills in. A capital letter standing alone (N, K, T) is a number the game "
             "fills in. Keep [color=...] tags, {..} slots and line breaks exactly as they are.")
manifest = []


def han(s):
    return sum(1 for c in s if "一" <= c <= "鿿")


def emit(prefix, stage, title, groups, max_lines, max_han, extra=""):
    """Pack groups of rows (kept whole) into chunks."""
    cur, lines, size, n = [], 0, 0, 0

    def flush():
        nonlocal cur, lines, size, n
        if not lines:
            cur = []
            return
        n += 1
        name = f"{prefix}{len([m for m in manifest if m[0].startswith(prefix)]) + 1:04d}"
        M.write(name, title, [], cur, [], extra, out=OUT)
        manifest.append((name, stage, lines, size, title))
        cur, lines, size = [], 0, 0

    for g in groups:
        gl = sum(1 for r in g if r["key"])
        gh = sum(han(r["zh"]) for r in g if r["key"])
        if lines and (lines + gl > max_lines or size + gh > max_han):
            flush()
        cur += g
        lines += gl
        size += gh
    flush()
    return n


def names(shown, used):
    cast = {}
    path = P.BASE_REF / "pilot" / "terms" / "cast.tsv"
    if path.exists():
        with open(path, encoding="utf-8") as f:
            f.readline()
            for line in f:
                p = line.rstrip("\n").split("\t")
                cast[p[0]] = p + [""] * (7 - len(p))
    keys = {}
    with open(P.SOURCE_TSV, encoding="utf-8") as f:
        f.readline()
        for line in f:
            p = line.rstrip("\n").split("\t", 5)
            if len(p) == 6 and p[1] == "shown" and p[0] == "name" and p[4].startswith("dlg"):
                keys[p[5].replace("\\n", "\n")] = (p[4], int(p[2] or 0))
    groups = []
    for zh, (key, uses) in sorted(keys.items(), key=lambda kv: -int(cast.get(kv[0], [0, 0, 0])[2] or 0)):
        if zh in used:
            continue
        used.add(zh)
        g = [{"key": key, "who": "character name", "zh": zh}]
        c = cast.get(zh)
        if c:
            if c[4]:
                g.append({"key": None, "who": "~", "zh": "script note: " + c[4]})
            for t in (c[5], c[6]):
                if t:
                    g.append({"key": None, "who": zh, "zh": t})
        groups.append(g)
    return emit("c", 1, "character names (the two lines under a name are that character speaking, for context)",
                groups, 45, 400, "Follow the card's rule for family names. Unnamed roles are plain English in Title Case.")


def data(shown, used):
    per = collections.OrderedDict()
    objs = collections.OrderedDict()
    with open(P.SCAN / "strings.jsonl", encoding="utf-8") as f:
        for line in f:
            o = json.loads(line)
            t = o["text"]
            if t in shown and M.has_han(t):
                objs.setdefault((o["cls"], o["file"], o["id"]), []).append(o)
    for (cls, file, oid), fields in objs.items():
        fields.sort(key=lambda o: (o["field"] not in NAME_FIELDS, ))
        nice = cls.replace("DataSet", "").replace("_", " ").strip() or cls
        g, named = [], False
        for o in fields:
            t = o["text"]
            if t in used:
                continue
            used.add(t)
            kind = shown[t]
            if o["field"] in NAME_FIELDS:
                who, named = f"{nice} name", True
            else:
                who = f"{kind} of the {nice} above" if named else f"{nice} {kind}"
            g.append({"key": f"asset/{o['file']}/{o['id']}/{o['field']}", "who": who, "zh": t})
        if g:
            per.setdefault(cls, []).append(g)
    n = 0
    for cls, groups in per.items():
        n += emit("d", 2, f"game data, class {cls}: an object's name, then its other texts", groups, 35, 900, DATA_NOTE)
    return n


def other(shown, used, dbs):
    n = 0
    story = M.Story(dbs)
    groups = []
    for db in dbs:
        for q in story.quests[db]:
            f = q["fields"]
            g = []
            name = f.get("Display Name") or f.get("Name") or ""
            cand = [("Display Name", "quest name", name)]
            for i in range(1, int(f.get("Entry Count", "0") or 0) + 1):
                cand.append((f"Entry {i}", "quest step", f.get(f"Entry {i}", "").strip()))
                cand.append((f"Entry {i} ex", "quest step, longer note in the hero's voice", f.get(f"Entry {i} ex", "").strip()))
            for fld in ("Description", "Success Description", "Failure Description"):
                cand.append((fld, "quest description", f.get(fld, "").strip()))
            for fld, who, t in cand:
                if t and t in shown and t not in used and M.has_han(t):
                    used.add(t)
                    g.append({"key": f"dlg/{db}/quest/{q['id']}/{fld}", "who": who, "zh": t})
            if g:
                groups.append(g)
    n += emit("o", 3, "quest log: a quest's name, its steps and notes", groups, 35, 900,
              "Quest names are titles. Steps are short orders to the player. Notes are the hero thinking.")
    rest = collections.defaultdict(list)
    with open(P.SOURCE_TSV, encoding="utf-8") as f:
        f.readline()
        for line in f:
            p = line.rstrip("\n").split("\t", 5)
            if len(p) != 6 or p[1] != "shown" or p[0] in ("line", "choice"):
                continue
            t = p[5].replace("\\n", "\n")
            if t in used or not M.has_han(t):
                continue
            used.add(t)
            rest[p[0]].append([{"key": p[4], "who": {"ui": "interface text", "name": "name", "credits": "credits",
                                                     "book": "book text", "quest": "quest text"}.get(p[0], p[0]),
                                "zh": t}])
    titles = {"ui": "interface: buttons, labels, prompts (keep them short)", "credits": "credits screen",
              "book": "books and notes found in the world", "name": "names from the game's tables",
              "quest": "quest texts", "description": "descriptions"}
    for kind, groups in rest.items():
        groups.sort(key=lambda g: g[0]["key"])
        n += emit("o", 3, titles.get(kind, kind), groups, 45 if kind in ("ui", "name", "credits") else 35,
                  500 if kind in ("ui", "name", "credits") else 900, DATA_NOTE)
    return n


def story_all(shown, used, dbs):
    total = 0
    for db in dbs:
        st = M.Story({db})
        for conv in sorted(st.convs[db]):
            rows = st.lines(db, conv)
            for r in rows:
                if r["key"]:
                    if r["zh"] in used or r["zh"] not in shown:
                        r["key"] = None
                    else:
                        used.add(r["zh"])
            title = f"story, database {db}, conversation \"{st.convs[db].get(conv, conv)}\""
            parts = M.cut(rows, 0, 10 ** 6)
            for i, (b, body, a) in enumerate(parts):
                total += 1
                name = f"s{total:04d}"
                M.write(name, title + (f", part {i + 1} of {len(parts)}" if len(parts) > 1 else ""), b, body, a, out=OUT)
                ln = [r for r in body if r["key"]]
                manifest.append((name, 4, len(ln), sum(han(r["zh"]) for r in ln), title))
        del st
    return total


def main():
    shown = M.shown_texts()
    dbs = set()
    with open(P.SCAN / "dialogue.jsonl", encoding="utf-8") as f:
        for line in f:
            i = line.rfind('"db": "')
            if i > 0:
                dbs.add(line[i + 7:line.index('"', i + 7)])
    dbs.discard("Actor")
    order = sorted(d for d in dbs if d.endswith("_DLC")) + sorted(d for d in dbs if not d.endswith("_DLC"))
    if "xuzhang_DLC" in order:                      # the prologue first
        order.remove("xuzhang_DLC")
        order.insert(0, "xuzhang_DLC")
    used = set()
    counts = [names(shown, used), data(shown, used), other(shown, used, order), story_all(shown, used, order)]
    with open(RUN / "manifest.tsv", "w", encoding="utf-8") as f:
        f.write("chunk\tstage\tlines\than\ttitle\n")
        for m in manifest:
            f.write("\t".join(str(x) for x in m) + "\n")
    left = sum(1 for t in shown if t not in used and M.has_han(t))
    print("chunks per stage:", counts, "lines:", sum(m[2] for m in manifest), "Han:", sum(m[3] for m in manifest),
          "shown texts not given out:", left)


if __name__ == "__main__":
    main()
