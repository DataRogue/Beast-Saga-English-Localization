"""Cut the texts the source table marks "unsure" into chunks: stage 5 of the full run.

    python tools/unsure_chunks.py <game_source.tsv> <work dir> [final.tsv ...]
        -> <work dir>/cj/uNNNN.json, ct/uNNNN.txt, rows added to manifest.tsv and batches.tsv

The first four stages gave out only the texts marked "shown". The in-game check found unsure texts
on screen (attribute tooltips), so they are translated too. A text one of the final tables already
holds is skipped: the game matches on the Chinese text, so one translation serves every place.
Texts from the code keep their order in the code, so messages that belong together stay together;
game data keeps the fields of one object together.
"""
import collections
import json
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import plan_batches  # noqa: E402

HEAD = ("Lines marked *N are yours. Lines marked . are context only (do not translate them).\n"
        "[who] in front of a line is the speaker or the kind of text; it is not part of the text.\n"
        "~ lines are stage notes from the game's script. \"--\" marks a jump to another branch of the scene.\n")
NOTE = ("s% is a name the game fills in. A capital letter standing alone (N, K, T) is a number the game "
        "fills in. {0}, {1} are slots the game fills in. Keep them, [color=...] tags, {..} slots and line "
        "breaks exactly as they are. Some of these texts are notes for the game's own developers that a "
        "player never sees: translate them plainly all the same.")
KINDS = [
    ("code", "text from the game's code",
     "texts from the game's code: tooltips, messages, labels the game puts together while it runs"),
    ("description", "description", "game data: descriptions the first pass was unsure about"),
    ("quest", "quest text", "quest log texts the first pass was unsure about"),
    ("asset_other", "game data text", "game data the first pass could not classify: names, recipes, tips"),
    ("name", "name", "names the first pass was unsure about"),
    ("ui", "interface text", "interface texts the first pass was unsure about"),
]


def han(s):
    return sum(1 for c in s if "一" <= c <= "鿿")


def main(source, work, *finals):
    work = pathlib.Path(work)
    done = set()
    for f in finals:
        with open(f, encoding="utf-8") as fh:
            fh.readline()
            for l in fh:
                p = l.rstrip("\n").split("\t")
                if len(p) > 4:
                    done.add(p[3].replace("\\n", "\n"))
    rows = collections.OrderedDict((k[0], []) for k in KINDS)
    seen = set()
    with open(source, encoding="utf-8", errors="replace") as fh:
        for l in fh:
            p = l.rstrip("\n").split("\t")
            if len(p) != 6 or p[1] != "unsure" or p[0] not in rows:
                continue
            t = p[5].replace("\\n", "\n")
            if not han(t) or t in done or t in seen:
                continue
            seen.add(t)
            rows[p[0]].append((p[4], t))
    manifest, n = [], 0
    for kind, who, title in KINDS:
        got = rows[kind]
        if kind == "code":
            got.sort(key=lambda r: int(r[0].split("/")[1]))
        groups = collections.OrderedDict()
        for key, t in got:
            obj = key if kind == "code" else key.rsplit("/", 1)[0]
            groups.setdefault(obj, []).append((key, t))
        cur, size = [], 0

        def flush():
            nonlocal cur, size, n
            if not cur:
                return
            n += 1
            name = f"u{n:04d}"
            lines = [{"n": i, "key": k, "who": who, "zh": t} for i, (k, t) in enumerate(cur, 1)]
            text = [f"CHUNK {name}", f"SOURCE: {title}", "", HEAD, NOTE, ""]
            text += [f"*{x['n']} [{who}] " + x["zh"].replace("\r", "").replace("\n", "\\n") for x in lines]
            (work / "cj" / f"{name}.json").write_text(
                json.dumps({"chunk": name, "title": title, "lines": lines}, ensure_ascii=False, indent=1), encoding="utf-8")
            (work / "ct" / f"{name}.txt").write_text("\n".join(text) + "\n", encoding="utf-8")
            manifest.append((name, "5", str(len(lines)), str(size), title))
            cur, size = [], 0

        for g in groups.values():
            gh = sum(han(t) for _, t in g)
            if cur and (len(cur) + len(g) > 35 or size + gh > 900):
                flush()
            cur += g
            size += gh
        flush()
    old = [l for l in open(work / "manifest.tsv", encoding="utf-8").read().split("\n") if l and not l.startswith("u")]
    (work / "manifest.tsv").write_text("\n".join(old + ["\t".join(m) for m in manifest]) + "\n", encoding="utf-8")
    # batches: plan the new chunks alone, then number them after the last batch of the run
    tmp_m, tmp_b = work / "manifest_s5.tsv", work / "batches_s5.tsv"
    tmp_m.write_text("chunk\tstage\tlines\than\ttitle\n" + "\n".join("\t".join(m) for m in manifest) + "\n", encoding="utf-8")
    plan_batches.main(str(tmp_m), str(tmp_b))
    kept = [l for l in open(work / "batches.tsv", encoding="utf-8").read().split("\n") if l and l.split("\t")[1] != "5"]
    last = int(kept[-1].split("\t")[0][1:])
    new = []
    for i, l in enumerate(open(tmp_b, encoding="utf-8").read().split("\n")[1:]):
        if l:
            p = l.split("\t")
            p[0] = f"b{last + 1 + len(new):04d}"
            new.append("\t".join(p))
    (work / "batches.tsv").write_text("\n".join(kept + new) + "\n", encoding="utf-8")
    print(len(seen), "texts,", sum(han(t) for t in seen), "Han,", len(manifest), "chunks,", len(new), "batches",
          new[0].split("\t")[0], "to", new[-1].split("\t")[0])


if __name__ == "__main__":
    main(*sys.argv[1:])
