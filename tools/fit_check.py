"""Fit pass: measure every interface text box against the English it will show.

    python fit_check.py <fgui.jsonl> <font.ttf> <report.tsv> <strings.tsv>... [--seen <seen.tsv>] [--layout <layout.json>]

fgui.jsonl is the scan of the game's FairyGUI packages (tools/fgui.py): one row per text box, and one per
placed component that carries its own title text. A box is checked with every text known to land in it:
its default text, the titles of the components placed from it, and (with --seen) what the plugin's log saw
there in the game. Texts are measured with the Latin font at the box's font size. Boxes that layout.json
already has a rule for are measured with the rule applied.

Verdicts (worst first):
  CUT       fixed box (autoSize None), the English is wider or taller than the box
  COLLIDE   growing box (autoSize Both), the English grows into a neighbouring box of the same component
  BREAK     a wrapping box is narrower than one of the English words, so the word breaks in the middle
  TINY      shrinking box, the English is drawn at under 70% of the font size
  ok        fits
The measure is an estimate (the game's own text engine is not run), so a verdict is a place to look.
"""
import collections
import json
import re
import sys

from PIL import ImageFont

GUTTER = 2          # FairyGUI keeps 2 px free on every side of a text box
LINE = 1.25         # line height as a share of the font size
TAG = re.compile(r"\[/?[a-zA-Z]+(?:=[^\]]*)?\]|</?[a-zA-Z]+(?:=[^>]*)?>")
SLOT = re.compile(r"\{[a-zA-Z0-9_]+=([^}]*)\}")
_fonts = {}


def han(s):
    return sum(1 for c in s if "一" <= c <= "鿿")


def font(path, size):
    key = (path, size)
    if key not in _fonts:
        _fonts[key] = ImageFont.truetype(path, size)
    return _fonts[key]


def plain(s):
    return TAG.sub("", SLOT.sub(lambda m: m.group(1), s))


def width(fp, size, spacing, s):
    return font(fp, size).getlength(s) + spacing * len(s)


def wrap(fp, size, spacing, text, room):
    """Lines after wrapping at `room` px, and whether a word had to be broken."""
    lines, broke = [], False
    for para in text.split("\n"):
        cur = ""
        for word in para.split(" "):
            trial = word if not cur else cur + " " + word
            if width(fp, size, spacing, trial) <= room:
                cur = trial
                continue
            if cur:
                lines.append(cur)
                cur = ""
            while width(fp, size, spacing, word) > room and len(word) > 1:
                broke = True
                k = len(word) - 1
                while k > 1 and width(fp, size, spacing, word[:k]) > room:
                    k -= 1
                lines.append(word[:k])
                word = word[k:]
            cur = word
        lines.append(cur)
    return lines, broke


def load_strings(paths):
    d = {}
    for p in paths:
        with open(p, encoding="utf-8") as f:
            for l in f:
                l = l.rstrip("\n")
                if not l or l[0] == "#" or "\t" not in l:
                    continue
                k, v = l.split("\t", 1)
                d[k.replace("\\n", "\n").replace("\\\\", "\\")] = v.replace("\\n", "\n").replace("\\\\", "\\")
    return d


def judge(fp, box, en):
    """-> (verdict, detail, needed width on one line)"""
    size, sp = box["size"], box.get("letterSpacing") or 0
    text = plain(en) if box.get("ubb") else en
    mode, single = box["autoSize"], box.get("singleLine")
    lh = size * LINE + (box.get("lineSpacing") or 0)
    room_w, room_h = box["w"] - 2 * GUTTER, box["h"] - 2 * GUTTER
    one = max(width(fp, size, sp, l) for l in text.split("\n"))
    rows = text.count("\n") + 1
    if box.get("vertical"):
        return "ok", "vertical box, not measured", one
    if mode == "Both":
        return "both", "", one
    if single or mode in ("Ellipsis",):
        need_w, need_h, broke = one, lh * rows, False
    else:
        lines, broke = wrap(fp, size, sp, text, room_w)
        need_w = max(width(fp, size, sp, l) for l in lines)
        need_h = lh * len(lines) - (box.get("lineSpacing") or 0)
    if mode == "Height":
        if broke:
            return "BREAK", f"a word is wider than the {box['w']} px box", one
        return "ok", "", one
    if mode == "None":
        if broke:
            return "BREAK", f"a word is wider than the {box['w']} px box", one
        if need_w > room_w + 1:
            return "CUT", f"needs {need_w:.0f} px on one line, box has {room_w}", one
        if need_h > box["h"] + size * 0.5:
            return "CUT", f"wraps to {need_h:.0f} px of height, box has {box['h']}", one
        return "ok", "", one
    if mode == "Shrink":
        # the game shrinks until the wrapped text fits the box's height; it wraps first, so a word wider
        # than the box is broken in the middle when the box is tall enough for two smaller lines
        if single:
            ratio, broke = min(1.0, room_w / one if one else 1.0, (box["h"] + 2) / (lh * rows)), False
        else:
            ratio, broke = 0.2, False
            for step in range(50, 9, -1):
                k = step / 50
                lines, br = wrap(fp, size, sp, text, room_w / k)
                if (lh * len(lines) - (box.get("lineSpacing") or 0)) * k <= box["h"] + 2:
                    ratio, broke = k, br
                    break
        if broke:
            return "BREAK", f"a word is wider than the {box['w']} px box and breaks at {ratio:.0%} size", one
        if ratio < 0.7:
            return "TINY", f"drawn at {ratio:.0%} of size {size} ({size * ratio:.0f} px)", one
        return "ok", f"{ratio:.0%}" if ratio < 1 else "", one
    return "ok", "", one


def main(argv):
    scan, fp, report = argv[0], argv[1], argv[2]
    strings, seen, layout = [], None, None
    i = 3
    while i < len(argv):
        if argv[i] == "--seen":
            seen = argv[i + 1]; i += 2
        elif argv[i] == "--layout":
            layout = argv[i + 1]; i += 2
        else:
            strings.append(argv[i]); i += 1
    en = load_strings(strings)
    rows = [json.loads(l) for l in open(scan, encoding="utf-8")]
    comp_name = {(r["pkg_id"], r["comp_id"]): (r["pkg"], r["comp"]) for r in rows}
    boxes = collections.OrderedDict()
    for r in rows:
        if r["type"] != "Component":
            boxes[(r["pkg"], r["comp"], r["name"])] = dict(r, texts=collections.OrderedDict())
    rules = []
    if layout:
        raw = re.sub(r"(?m)^\s*//.*$", "", open(layout, encoding="utf-8").read())
        rules = json.loads(re.sub(r",(\s*[\]}])", r"\1", raw))["rules"]
    for key, b in boxes.items():
        path = f"<{key[0]}/{key[1]}> > {key[2]}"
        for rule in rules:
            if path.endswith(rule["path"]) or rule["path"].endswith(path):
                for f, t in (("x", "x"), ("y", "y"), ("width", "w"), ("height", "h"), ("fontSize", "size"),
                             ("autoSize", "autoSize"), ("singleLine", "singleLine")):
                    if f in rule:
                        b[t] = rule[f]
                b["rule"] = True
        if b.get("text"):
            b["texts"][b["text"]] = ("default", (0, 0))
    for r in rows:                      # titles set where a component is placed
        if r["type"] == "Component" and r.get("text"):
            src = comp_name.get((r.get("src_pkg") or r["pkg_id"], r["src"]))
            if src and (src[0], src[1], "title") in boxes:
                grow = (r["w"] - boxes[(src[0], src[1], "title")]["comp_w"], r["h"] - boxes[(src[0], src[1], "title")]["comp_h"]) if "w" in r else (0, 0)
                boxes[(src[0], src[1], "title")]["texts"].setdefault(r["text"], (f"placed in {r['pkg']}/{r['comp']} as {r['name']}", grow))
    placed = {(r["pkg"], r["comp"], r["name"]): r for r in rows if r["type"] == "Component"}
    if seen:                            # what the game showed: path ... <pkg/comp> > name, shown, source
        with open(seen, encoding="utf-8", errors="replace") as f:
            f.readline()
            for l in f:
                p = l.rstrip("\n").split("\t")
                if len(p) < 3 or p[0] != "ui":
                    continue
                m = re.search(r"<([^<>/]+)/([^<>]+)> > ([^<>]+)$", p[1])
                if m and (m.group(1), m.group(2), m.group(3)) in boxes:
                    shown = p[2].replace("\\n", "\n")
                    box = boxes[(m.group(1), m.group(2), m.group(3))]
                    grow = (0, 0)       # ... <Pkg/Parent> > Inst<Pkg/Comp> > name: the size Inst was placed at
                    up = re.search(r"<([^<>/]+)/([^<>]+)> > ([^<>]+)<[^<>]+> > [^<>]+$", p[1])
                    inst = placed.get((up.group(1), up.group(2), up.group(3))) if up else None
                    if inst and "w" in inst:
                        grow = (inst["w"] - box["comp_w"], inst["h"] - box["comp_h"])
                    box["texts"].setdefault("=" + shown, ("seen in game", grow))
    siblings = collections.defaultdict(list)
    for r in rows:
        if "w" in r and "h" in r:
            siblings[(r["pkg"], r["comp"])].append(r)
    out, count = [], collections.Counter()
    for key, b in boxes.items():
        for zh, (where, grow) in b["texts"].items():
            if zh.startswith("="):
                text, zh = zh[1:], ""
            else:
                text = en.get(zh) or en.get(zh.strip())
            if not text or han(text):
                if zh and han(zh):
                    count["no English"] += 1
                continue
            sized = dict(b, w=b["w"] + grow[0], h=b["h"] + grow[1]) if b["autoSize"] != "Both" and grow != (0, 0) else b
            verdict, detail, one = judge(fp, sized, text)
            if verdict == "both":
                verdict = "ok"
                grown = b["x"] + one + 2 * GUTTER
                for s in siblings[(key[0], key[1])]:
                    s = boxes.get((key[0], key[1], s["name"]), s)      # a sibling's own rule may have moved it
                    if s["name"] == b["name"] or s.get("w", 0) >= 600:
                        continue
                    overlap_y = min(b["y"] + b["h"], s["y"] + s["h"]) - max(b["y"], s["y"])
                    if overlap_y > 4 and s["x"] > b["x"] and grown > s["x"] + 2 and b["x"] + b["w"] <= s["x"] + 8:
                        verdict, detail = "COLLIDE", f"grows to x={grown:.0f}, {s['name']} starts at x={s['x']}"
                        break
            count[verdict] += 1
            out.append((verdict, f"<{key[0]}/{key[1]}> > {key[2]}", b["autoSize"], "1" if b.get("singleLine") else "",
                        str(b["size"]), f"{sized['w']}x{sized['h']}", f"{one:.0f}", "rule" if b.get("rule") else "",
                        where, zh.replace("\n", "\\n"), text.replace("\n", "\\n"), detail))
    order = {"CUT": 0, "COLLIDE": 1, "BREAK": 2, "TINY": 3, "ok": 4}
    out.sort(key=lambda r: (order[r[0]], r[1]))
    with open(report, "w", encoding="utf-8") as f:
        f.write("verdict\tpath\tautoSize\tsingleLine\tsize\tbox\tneeds\thas rule\twhere\tzh\ten\tdetail\n")
        for r in out:
            f.write("\t".join(r) + "\n")
    print(len(boxes), "boxes,", sum(count.values()) - count["no English"], "texts measured;",
          ", ".join(f"{k} {v}" for k, v in sorted(count.items(), key=lambda kv: order.get(kv[0], 9))))


if __name__ == "__main__":
    main(sys.argv[1:])
