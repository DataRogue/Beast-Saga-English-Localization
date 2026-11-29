"""Cut game text into chunks for the translate / review / referee passes.

A chunk is about 35 lines to translate plus the lines around them as context. Story chunks follow
the conversation's own links (the order the player can meet the lines in), not the entry ids.
Data chunks keep a name next to its description.

    python tools/translate/make_chunks.py pilot      the 20 pilot chunks -> base_ref/pilot/chunks/
    python tools/translate/make_chunks.py db <database> <prefix>
                                                     every conversation of one story database, in play
                                                     order -> base_ref/run/<database>/chunks/<prefix>NNNN
In `db` mode a text that was already given out earlier in the run is shown as context only: the game
matches on the Chinese text, so one translation serves every place it appears.

Each chunk is written twice: NAME.json (lines with their keys, for the tools) and NAME.txt (what a
translator reads). Game text stays under base_ref/, which git ignores.
"""
import collections
import json
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent.parent))
import bs_paths as P  # noqa: E402

SIZE, BEFORE, AFTER = 35, 8, 3
OUT = P.BASE_REF / "pilot" / "chunks"

HEAD = """Lines marked *N are yours. Lines marked . are context only (do not translate them).
[who] in front of a line is the speaker or the kind of text; it is not part of the text.
~ lines are stage notes from the game's script. "--" marks a jump to another branch of the scene.
"""


def has_han(s):
    return any("一" <= c <= "鿿" for c in s)


class Story:
    """The dialogue databases named in `dbs`, read from the dump."""

    def __init__(self, dbs):
        self.actors = collections.defaultdict(dict)
        self.convs = collections.defaultdict(dict)
        self.entries = collections.defaultdict(dict)
        self.quests = collections.defaultdict(list)
        want = set(dbs) | {"Actor"}
        with open(P.SCAN / "dialogue.jsonl", encoding="utf-8") as f:
            for line in f:
                o = json.loads(line)
                db = o["db"]
                if db not in want:
                    continue
                k = o["kind"]
                if k == "actor":
                    self.actors[db][str(o["id"])] = o["fields"]
                elif k == "conversation":
                    self.convs[db][o["id"]] = o["fields"].get("Title", "")
                elif k == "entry":
                    self.entries[(db, o["conv"])][o["id"]] = o
                elif k == "item":
                    self.quests[db].append(o)

    def who(self, db, actor_id):
        a = self.actors[db].get(str(actor_id)) or self.actors["Actor"].get(str(actor_id)) or {}
        name = a.get("Display Name") or a.get("Name") or ""
        desc = a.get("Description", "")
        if not name:
            return {"系统": "narration", "选项": "choice", "变量": "script"}.get(desc, desc or "?")
        return name

    def ordered(self, db, conv):
        """Entries in the order the links lead to them (depth first), each with its parent's id."""
        ents = self.entries[(db, conv)]
        out, seen = [], set()
        stack = [(0, None)] if 0 in ents else []
        while stack:
            eid, parent = stack.pop()
            if eid in seen or eid not in ents:
                continue
            seen.add(eid)
            out.append((ents[eid], parent))
            for c, d in reversed(ents[eid].get("links", [])):
                if c == conv and d not in seen:
                    stack.append((d, eid))
        for eid in sorted(ents):
            if eid not in seen:
                out.append((ents[eid], None))
        return out

    def lines(self, db, conv):
        """One record per shown text (or stage note) of a conversation, in play order."""
        rows = []
        last_entry = None
        for e, parent in self.ordered(db, conv):
            f = e["fields"]
            who = self.who(db, f.get("Actor", ""))
            texts = []
            menu, text = f.get("Menu Text", "").strip(), f.get("Dialogue Text", "").strip()
            if menu and has_han(menu):
                texts.append(("Menu Text", "choice", menu))
            if text and has_han(text) and text != menu:
                texts.append(("Dialogue Text", who, text))
            jump = parent is not None and last_entry is not None and parent != last_entry
            if not texts:
                title = f.get("Title", "").strip()
                if title and title != "START" and has_han(title):
                    rows.append({"key": None, "who": "~", "zh": title, "jump": jump, "entry": e["id"]})
                    last_entry = e["id"]
                elif e["id"] != 0:
                    last_entry = e["id"]      # silent step (camera, movement): keeps the chain
                continue
            for i, (field, w, t) in enumerate(texts):
                rows.append({"key": f"dlg/{db}/{conv}/{e['id']}/{field}", "who": w, "zh": t,
                             "jump": jump and i == 0, "entry": e["id"],
                             "cond": e.get("cond", "") if i == 0 else ""})
            last_entry = e["id"]
        return rows


def cut(rows, first, count, size=SIZE):
    """`count` chunks of `size` translatable rows, starting at translatable row number `first`."""
    idx = [i for i, r in enumerate(rows) if r["key"]]
    chunks = []
    for c in range(count):
        mine = idx[first + c * size: first + (c + 1) * size]
        if not mine:
            break
        lo, hi = mine[0], mine[-1]
        chunks.append((rows[max(0, lo - BEFORE):lo], rows[lo:hi + 1], rows[hi + 1:hi + 1 + AFTER]))
    return chunks


def render(name, title, before, body, after, extra=""):
    out = [f"CHUNK {name}", f"SOURCE: {title}", "", HEAD]
    if extra:
        out += [extra, ""]
    lines, n = [], 0

    def show(r, mark):
        if r.get("jump"):
            out.append("--")
        cond = f"   (only if: {r['cond'][:110]})" if r.get("cond") and has_han(r["cond"]) else ""
        zh = r["zh"].replace("\r", "").replace("\n", "\\n")
        if r["who"] == "~":
            out.append(f". ~ {zh}")
        else:
            out.append(f"{mark} [{r['who']}] {zh}{cond}")

    for r in before:
        show(r, ".")
    for r in body:
        if r["key"]:
            n += 1
            lines.append({"n": n, "key": r["key"], "who": r["who"], "zh": r["zh"]})
            show(r, f"*{n}")
        else:
            show(r, ".")
    if after:
        out.append("(what comes next)")
        for r in after:
            show(r, ".")
    return {"chunk": name, "title": title, "lines": lines}, "\n".join(out) + "\n"


def write(name, title, before, body, after, extra="", out=None):
    out = out or OUT
    data, text = render(name, title, before, body, after, extra)
    out.mkdir(parents=True, exist_ok=True)
    (out / f"{name}.json").write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
    (out / f"{name}.txt").write_text(text, encoding="utf-8")
    han = sum(1 for r in data["lines"] for c in r["zh"] if "一" <= c <= "鿿")
    print(f"{name}  {len(data['lines']):3d} lines  {han:5d} Han  {title}")


def shown_texts():
    """Texts the source table marks as shown, with their kind."""
    shown = {}
    with open(P.SOURCE_TSV, encoding="utf-8") as f:
        f.readline()
        for line in f:
            p = line.rstrip("\n").split("\t", 5)
            if len(p) == 6 and p[1] == "shown":
                shown[p[5].replace("\\n", "\n")] = p[0]
    return shown


def data_rows(cls, fields, labels, shown, skip=0, take=SIZE, need=None):
    """Rows from the asset strings of one class: objects in file order, their fields in `fields`
    order (name before description). Only texts the source table calls shown."""
    objs = collections.OrderedDict()
    with open(P.SCAN / "strings.jsonl", encoding="utf-8") as f:
        for line in f:
            o = json.loads(line)
            if o["cls"] == cls and o["field"] in fields:
                objs.setdefault((o["file"], o["id"]), {})[o["field"]] = o
    rows, used = [], set()
    for key, got in objs.items():
        if need and need not in got:
            continue
        mine = []
        for fld in fields:
            o = got.get(fld)
            if o and o["text"].strip() and o["text"] in shown and o["text"] not in used and has_han(o["text"]):
                used.add(o["text"])
                mine.append({"key": f"asset/{o['file']}/{o['id']}/{fld}", "who": labels[fld], "zh": o["text"]})
        if len(mine) == (2 if need else 1) or (mine and not need):
            rows += mine
    return rows[skip:skip + take]


def quest_rows(story, db, group_names):
    rows = []
    for q in story.quests[db]:
        f = q["fields"]
        if f.get("Display Name", f.get("Name")) not in group_names and f.get("Name") not in group_names:
            continue
        rows.append({"key": f"dlg/{db}/quest/{q['id']}/Display Name", "who": "quest name",
                     "zh": f.get("Display Name") or f.get("Name")})
        for i in range(1, int(f.get("Entry Count", "0") or 0) + 1):
            for suffix, label in (("", "quest step"), (" ex", "quest step, longer note in the hero's voice")):
                t = f.get(f"Entry {i}{suffix}", "").strip()
                if t and has_han(t):
                    rows.append({"key": f"dlg/{db}/quest/{q['id']}/Entry {i}{suffix}", "who": label, "zh": t})
    return rows


PILOT_STORY = [
    # name, database, conversation, first translatable row, chunks
    ("p01", "xuzhang_DLC", 47, 0, 3),           # the opening, contiguous: p01 p02 p03
    ("p04", "FengMui_DLC", 1012, 300, 1),       # chapter 2 main line
    ("p05", "wang_DLC", 4541, 400, 1),          # murder case in Longju
    ("p06", "chapter5_DLC", 555555, 700, 1),    # chapter 5 main line
    ("p07", "chapter6_DLC", 666669, 600, 1),    # chapter 6 main line
    ("p08", "FriendLove_DLC", 4009, 100, 1),    # companion affection talk
    ("p09", "bailingyu_DLC", 84, 500, 1),       # sect storyline
    ("p10", "Mui0428_DLC", 10028, 1200, 1),     # temple storyline (Buddhist register)
    ("p11", "MobTalk_DLC", 10026, 100, 1),      # street barks
    ("p12", "shangpu_DLC", 25003, 60, 1),       # shopkeepers
]


def pilot():
    story = Story({p[1] for p in PILOT_STORY} | {"FengMui_DLC"})
    for name, db, conv, first, count in PILOT_STORY:
        rows = story.lines(db, conv)
        title = f"story, database {db}, conversation \"{story.convs[db].get(conv, conv)}\""
        for i, (b, body, a) in enumerate(cut(rows, first, count)):
            nm = f"p{int(name[1:]) + i:02d}"
            write(nm, title + (f", part {i + 1}" if count > 1 else ""), b, body, a)
    shown = shown_texts()
    q = quest_rows(story, "FengMui_DLC", {"第二章"})
    write("p13", "quest log: one main quest, its steps and notes", [], q[:45], [],
          "Quest names are titles. Steps are short orders to the player. Notes are the hero thinking.")
    sets = [
        ("p14", "martial arts: name, then its description", "KangFuDataSet", ["Name", "Describe"],
         {"Name": "martial art name", "Describe": "description of the art above"}, 120, 36, "Describe"),
        ("p15", "inner arts: name, then its description", "InKangFuDataSet", ["Name", "Describe"],
         {"Name": "inner art name", "Describe": "description of the art above"}, 20, 30, "Describe"),
        ("p16", "items: name, then its description", "ItemDataSet", ["_Name", "_ItemDes"],
         {"_Name": "item name", "_ItemDes": "description of the item above"}, 300, 36, "_ItemDes"),
        ("p17", "equipment: name, then its description", "EquipDataSet", ["_Name", "_Des"],
         {"_Name": "equipment name", "_Des": "description of the equipment above"}, 200, 36, "_Des"),
        ("p18", "skill effects: name, effect text, explanation", "SkillDataSet", ["Name", "DesUI", "Explain"],
         {"Name": "skill or effect name", "DesUI": "effect text (N and K are numbers the game fills in)",
          "Explain": "longer explanation"}, 400, 40, None),
        ("p20", "books and notes found in the world", "BookContentDataSet", ["_Contant"],
         {"_Contant": "book text"}, 20, 10, None),
    ]
    for name, title, cls, fields, labels, skip, take, need in sets:
        write(name, title, [], data_rows(cls, fields, labels, shown, skip, take, need), [])
    ui = [{"key": f"ui/{i}", "who": "interface text", "zh": t}
          for i, (t, k) in enumerate(sorted(shown.items())) if k == "ui"]
    write("p19", "interface: buttons, labels, prompts (keep them short)", [], ui[200:245], [],
          "s% is a name the game fills in. N and K are numbers. Keep [color=...] tags and {..} slots as they are.")


def whole_db(db, prefix):
    """Cut every conversation of one database. Returns (chunks, lines, repeated texts left as context)."""
    story = Story({db})
    out = P.BASE_REF / "run" / db / "chunks"
    seen, n, lines, repeats = set(), 0, 0, 0
    for conv in sorted(story.convs[db]):
        rows = story.lines(db, conv)
        for r in rows:
            if r["key"]:
                if r["zh"] in seen:
                    r["key"] = None
                    repeats += 1
                else:
                    seen.add(r["zh"])
        title = f"story, database {db}, conversation \"{story.convs[db].get(conv, conv)}\""
        parts = cut(rows, 0, 10 ** 6)
        for i, (b, body, a) in enumerate(parts):
            n += 1
            lines += sum(1 for r in body if r["key"])
            write(f"{prefix}{n:04d}", title + (f", part {i + 1} of {len(parts)}" if len(parts) > 1 else ""),
                  b, body, a, out=out)
    print(n, "chunks,", lines, "lines,", repeats, "repeated texts left as context ->", out)


if __name__ == "__main__":
    if sys.argv[1:] == ["pilot"]:
        pilot()
    elif len(sys.argv) == 4 and sys.argv[1] == "db":
        whole_db(sys.argv[2], sys.argv[3])
    else:
        sys.exit(__doc__)
