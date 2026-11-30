"""Chunks for story lines the run only ever showed as context (round 14): each line with the scene around it.

    python tools/hole_chunks.py <holes.json> <strings_run_4_story.tsv> <first chunk number>
Writes ct/hNNNN.txt and cj/hNNNN.json (about 22 lines a chunk) and prints the chunk names.
"""
import glob, json, pathlib, re, sys
ROOT = pathlib.Path(__file__).resolve().parent.parent
holes = json.load(open(sys.argv[1], encoding="utf-8"))
EN = {}
for l in open(sys.argv[2], encoding="utf-8"):
    if l.startswith("#") or "\t" not in l: continue
    a, b = l.rstrip("\n").split("\t", 1); EN[a] = b
texts = {p: open(p, encoding="utf-8").read().split("\n") for p in sorted(glob.glob(str(ROOT / "ct" / "s*.txt")))}
LINE = re.compile(r"^(\*\d+|\.) (\[[^\]]*\]) (.*)$")
def esc(t): return t.replace("\\", "\\\\").replace("\n", "\\n").replace("\t", "\\t")
def sq(t): return re.sub(r"\\n|\\t|\\|\s|\xa0", "", t.split("   (only if:")[0])
scenes = []
for h in holes:
    db = h["key"].split("/")[1]
    want = esc(h["text"])
    best = None
    for p, ls in texts.items():
        for i, l in enumerate(ls):
            m = LINE.match(l)
            if m and m.group(1) == "." and sq(m.group(3)) == sq(want):
                score = (('database ' + db + ',') in ls[1], -abs(i - len(ls) // 2))
                if best is None or score > best[0]: best = (score, p, i, m.group(2))
    if best is None:
        print("NOT FOUND", h["key"], want[:30]); continue
    scenes.append((best[1], best[2], best[3], h))
scenes.sort(key=lambda s: (s[0], s[1]))
# holes of one chunk that lie close together share a window
groups = []
for p, i, who, h in scenes:
    if groups and groups[-1]["p"] == p and i - groups[-1]["items"][-1][0] <= 10: groups[-1]["items"].append((i, who, h))
    else: groups.append({"p": p, "items": [(i, who, h)]})
chunks, cur, count = [], [], 0
for g in groups:
    if count and count + len(g["items"]) > 24: chunks.append(cur); cur, count = [], 0
    cur.append(g); count += len(g["items"])
if cur: chunks.append(cur)
num = int(sys.argv[3])
for ci, gs in enumerate(chunks):
    name = f"h{num + ci:04d}"
    out = [f"CHUNK {name}", f"SOURCE: story, single lines from {len(gs)} scenes that were left out of the run. Each scene is its own piece.", "",
           "Lines marked *N are yours. Lines marked . are context only (do not translate them).",
           "[who] in front of a line is the speaker or the kind of text; it is not part of the text.",
           "~ lines are stage notes from the game's script. \"--\" marks a jump to another branch of the scene.",
           "Under a context line, \"= ...\" is its English as it already stands in the game: match its names, voice and terms.",
           "Keep a leading or trailing \\n of a line exactly as in the Chinese, and a \\t inside a line; leave out spaces at the ends.", ""]
    lines, n = [], 0
    for g in gs:
        ls = texts[g["p"]]
        mine = {i: (who, h) for i, who, h in g["items"]}
        lo, hi = max(6, min(mine) - 9), min(len(ls), max(mine) + 7)
        out.append("=" * 8 + " SCENE: " + ls[1].replace("SOURCE: ", "") + " " + "=" * 8)
        for i in range(lo, hi):
            l = ls[i]
            if l.startswith("SETTLED ENGLISH"): break
            if i in mine:
                n += 1; who, h = mine[i]
                out.append(f"*{n} {who} {esc(h['text'])}")
                lines.append({"n": n, "key": h["key"], "who": who.strip("[]"), "zh": h["text"]})
                continue
            m = LINE.match(l)
            if m:
                out.append(f". {m.group(2)} {m.group(3)}")
                en = EN.get(m.group(3)) or EN.get(m.group(3).strip())
                if en: out.append(f"      = {en}")
            else:
                out.append(l)
        out.append("")
    (ROOT / "ct" / f"{name}.txt").write_text("\n".join(out) + "\n", encoding="utf-8")
    (ROOT / "cj" / f"{name}.json").write_text(json.dumps({"chunk": name, "title": "story lines left out of the run", "lines": lines}, ensure_ascii=False, indent=1), encoding="utf-8")
    print(name, len(lines), "lines", sum(len(re.findall(r"[\u4e00-\u9fff]", x["zh"])) for x in lines), "han")
