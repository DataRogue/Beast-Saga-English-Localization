"""List the names and terms the glossary has to settle, with how often each one is used.

    python tools/translate/extract_terms.py      -> base_ref/pilot/terms/*.tsv

cast.tsv      speakers by number of lines (base and remastered databases counted once), with the
              script's own note on the character and two of their lines
places.tsv    map names, map points and travel points
arts.tsv      martial arts, inner arts, unique skills, with a piece of the description
system.tsv    words the interface colours in effect texts (status effects, stats), item classes
mined.tsv     frequent words that end like an organisation or a place (帮, 派, 宫, 城 ...), unfiltered
`uses` is the number of shown texts that contain the term.
"""
import collections
import json
import pathlib
import re
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent.parent))
import bs_paths as P  # noqa: E402

OUT = P.BASE_REF / "pilot" / "terms"
SUFFIX = "帮派教宫门阁寺庄城山谷楼堂会村府行坊观殿洞岛湖河江镇国族军卫院司盟寨营塔庙轩斋居"


def clean(s):
    return s.replace("\t", " ").replace("\r", "").replace("\n", "\\n")


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    texts = []
    with open(P.SOURCE_TSV, encoding="utf-8") as f:
        f.readline()
        for line in f:
            p = line.rstrip("\n").split("\t", 5)
            if len(p) == 6 and p[1] == "shown":
                texts.append(p[5])
    corpus = "\n".join(texts)

    def uses(term):
        return corpus.count(term)

    # cast
    actors, lines, said = {}, collections.Counter(), collections.defaultdict(list)
    with open(P.SCAN / "dialogue.jsonl", encoding="utf-8") as f:
        for line in f:
            o = json.loads(line)
            if o["kind"] == "actor":
                actors[(o["db"], str(o["id"]))] = o["fields"]
            elif o["kind"] == "entry":
                t = o["fields"].get("Dialogue Text", "").strip()
                if t:
                    k = (o["db"], str(o["fields"].get("Actor", "")))
                    lines[k] += 1
                    if len(said[k]) < 2 and 8 <= len(t) <= 60:
                        said[k].append(t)
    cast = {}
    for (db, a), n in lines.items():
        f = actors.get((db, a)) or actors.get(("Actor", a)) or {}
        name = f.get("Display Name") or f.get("Name") or ""
        if not name or not any("一" <= c <= "鿿" for c in name):
            continue
        c = cast.setdefault(name, {"base": 0, "dlc": 0, "note": "", "said": [], "alias": set()})
        c["dlc" if db.endswith("_DLC") else "base"] += n
        c["note"] = c["note"] or f.get("Description", "")
        if f.get("Name") and f.get("Name") != name:
            c["alias"].add(f["Name"])
        for s in said[(db, a)]:
            if s not in c["said"] and len(c["said"]) < 2:
                c["said"].append(s)
    rows = sorted(cast.items(), key=lambda kv: -max(kv[1]["base"], kv[1]["dlc"]))
    with open(OUT / "cast.tsv", "w", encoding="utf-8") as f:
        f.write("zh\tlines\tuses\tscript_name\tnote\tline1\tline2\n")
        for name, c in rows:
            s = c["said"] + ["", ""]
            f.write("\t".join([name, str(max(c["base"], c["dlc"])), str(uses(name)),
                               clean(" / ".join(sorted(c["alias"]))[:60]), clean(c["note"])[:80],
                               clean(s[0]), clean(s[1])]) + "\n")
    print("cast", len(rows))

    # asset names
    by = collections.defaultdict(dict)
    with open(P.SCAN / "strings.jsonl", encoding="utf-8") as f:
        for line in f:
            o = json.loads(line)
            by[(o["cls"], o["file"], o["id"])][o["field"]] = o["text"]
    shown = set(texts)

    def table(path, classes, name_field, desc_field, head):
        seen, out = set(), []
        for (cls, _file, _id), got in by.items():
            if cls not in classes:
                continue
            n = got.get(name_field, "").strip()
            if not n or n in seen or n not in shown:
                continue
            seen.add(n)
            out.append((n, uses(n), cls, clean(got.get(desc_field, ""))[:70] if desc_field else ""))
        out.sort(key=lambda r: -r[1])
        with open(OUT / path, "w", encoding="utf-8") as f:
            f.write(head + "\n")
            for r in out:
                f.write("\t".join(map(str, r)) + "\n")
        print(path, len(out))

    table("places.tsv", {"MapInfo"}, "MapName", None, "zh\tuses\tsource\tnote")
    with open(OUT / "places.tsv", "a", encoding="utf-8") as f:
        seen = set()
        for (cls, _file, _id), got in by.items():
            n = got.get("_Pointname", "").strip()
            if cls == "MiniMapPointActive" and n and n not in seen and n in shown:
                seen.add(n)
                f.write(f"{n}\t{uses(n)}\tmap point\t\n")
    table("arts.tsv", {"KangFuDataSet", "InKangFuDataSet", "UniqueSkillDataSet", "SkillComDataSet"},
          "Name", "Describe", "zh\tuses\tsource\tdescription")

    # words the interface colours, and item classes
    col = collections.Counter(re.findall(r"\[color=#[0-9a-fA-F]+\]([^\[\]]{1,8})\[/color\]", corpus))
    cls_words = collections.Counter()
    for (cls, _file, _id), got in by.items():
        for fld in ("_EquipChildType", "_OutPutDes", "QiName"):
            if got.get(fld, "").strip() in shown:
                cls_words[(got[fld].strip(), fld)] += 1
    with open(OUT / "system.tsv", "w", encoding="utf-8") as f:
        f.write("zh\tuses\tsource\n")
        for w, n in col.most_common():
            f.write(f"{clean(w)}\t{n}\tcoloured in effect text\n")
        for (w, fld), n in cls_words.most_common():
            f.write(f"{clean(w)}\t{n}\t{fld}\n")
    print("system", len(col) + len(cls_words))

    # mined organisation and place words
    grams = collections.Counter()
    for m in re.finditer(r"[一-鿿]+", corpus):
        run = m.group()
        for i, ch in enumerate(run):
            if ch in SUFFIX:
                for n in (2, 3, 4):
                    if i - n + 1 >= 0:
                        grams[run[i - n + 1:i + 1]] += 1
    keep = {g: n for g, n in grams.items() if n >= 12}
    # drop a word when a longer kept word explains nearly all of its uses
    out = []
    for g, n in keep.items():
        longer = max((keep[h] for h in keep if len(h) == len(g) + 1 and h.endswith(g)), default=0)
        if longer >= 0.8 * n:
            continue
        out.append((g, n))
    out.sort(key=lambda r: -r[1])
    with open(OUT / "mined.tsv", "w", encoding="utf-8") as f:
        f.write("zh\tuses\n")
        for g, n in out:
            f.write(f"{g}\t{n}\n")
    print("mined", len(out))


if __name__ == "__main__":
    main()
